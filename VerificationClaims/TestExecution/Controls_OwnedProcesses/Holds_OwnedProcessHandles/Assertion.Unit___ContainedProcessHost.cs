//◆ Scope: Checks exact descendants and observed-empty termination in fresh Windows Jobs.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Duty:
    //◆   Actor:      The test arrangement
    //◆   Do:         Every pin and containment a case receives leaves through the port (Release, ReleaseContainment);
    //◆               Dispose does the same for whatever a failed case left, after writing every release file. A root
    //◆               is removed only once every pin this class tracked was joined, since those pins are the creators
    //◆               of its trees; an unjoined creator keeps its root, named, with its release and identity.
    public sealed class ContainedProcessHostUnitTest : IDisposable
    {
        private const int KillExitCode = 137;
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(15);
        private readonly NativeProcessHost _cleanup = new NativeProcessHost(TimeProvider.System);
        private readonly List<ChildRoot> _roots = new List<ChildRoot>();
        private readonly List<PinnedProcess> _pins = new List<PinnedProcess>();
        private readonly List<ContainmentJob> _jobs = new List<ContainmentJob>();

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare the child’s first managed observation with an uncontained launch.
        //◇   Because:    First managed act must find the child, not this host, in its immediate Job; uncontained Create
        //◇               is the control.
        //◆ Invariant:    Membership before the first instruction rests on CreateProcess's Job-list attribute, not this
        //◆               observation.
        //◆ Duty:
        //◆   Actor:      This case, the only creator of an uncontained tree here
        //◆   Do:         Establish that the uncontained tree actually started its descendant before releasing the
        //◆               parent, since no Job reclaims that one and the parent's own 29 is what accounts for it.
        [Fact]
        public void CreateContained_RootIsListedByItsFreshJobAtItsFirstAct_WhereAnUncontainedCreateIsNot()
        {
            ChildRoot contained = Root("tree-"), plain = Root("tree-");
            var host = new NativeProcessHost(TimeProvider.System);
            int self = host.ObserveSelf().Pid;

            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(contained.Path), SystemCut(), CancellationToken.None);
            ContainmentJob job = launch.Containment;
            PinnedProcess root = launch.Process;
            if (job != null) TrackJob(job);
            if (root != null) Track(root);
            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            Assert.NotNull(job);
            Assert.NotNull(root);

            NativeLaunchOutcome uncontained = host.Create(LaunchedChild.TreeWorkerSpec(plain.Path), SystemCut(), CancellationToken.None);
            PinnedProcess plainRoot = uncontained.Process;
            if (plainRoot != null) Track(plainRoot);
            Assert.Equal(NativeLaunchStatus.Created, uncontained.Status);
            Assert.NotNull(plainRoot);
            int[] containedFirst = LaunchedChild.ReadFirstJobPids(contained.Path);
            int[] plainFirst = LaunchedChild.ReadFirstJobPids(plain.Path);
            Assert.NotNull(containedFirst);
            Assert.NotNull(plainFirst);
            Assert.True(OnlyItsOwnJob(containedFirst, root.Pid, self), "the contained root's first act ran in a Job listing [" + string.Join(",", containedFirst) + "]");
            Assert.False(OnlyItsOwnJob(plainFirst, plainRoot.Pid, self), "the probe cannot tell an uncontained root from a contained one");
            int plainGrandPid;
            DateTimeOffset plainGrandBirth;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(plain.Path), Watchdog, out plainGrandPid, out plainGrandBirth), "the uncontained tree's grandchild published nothing");

            contained.Release();
            plain.Release();
            Assert.Equal(LaunchedChild.WorkerExitCode, AwaitExit(host, root).ExitCode);
            Assert.Equal(LaunchedChild.WorkerExitCode, AwaitExit(host, plainRoot).ExitCode);
            ReleaseAll(host);
            host.ReleaseContainment(Untrack(job));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe the real grandchild pin and the Job’s post-stop accounting.
        //◇   Because:    An accepted stop or closed handle cannot establish the Job was empty.
        [Fact]
        public void CreateContained_PinsTheRealGrandchildExactly_AndTerminationIsReadEmptyBeforeAnyRelease()
        {
            ChildRoot tree = Root("tree-");
            var host = new NativeProcessHost(TimeProvider.System);
            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(tree.Path), SystemCut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            ContainmentJob job = TrackJob(launch.Containment);
            PinnedProcess root = Track(launch.Process);
            Assert.NotNull(root.StartTime);
            int grandPid;
            DateTimeOffset grandStart;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(tree.Path), Watchdog, out grandPid, out grandStart), "the grandchild published nothing");

            NativeMembership members = AwaitPinned(host, job, root, grandPid);

            Assert.Equal(NativeMembershipStatus.Observed, members.Status);
            Assert.Equal(MembershipCoverage.Partial, members.Coverage);
            Assert.Equal(1, members.Held);
            Assert.Equal(members.Listed, members.Held + members.Pinned.Length + members.Gone + members.Outside + members.Unestablished);
            PinnedProcess grandchild = members.Pinned.Single(pin => pin.Pid == grandPid);
            Assert.Equal(grandStart, grandchild.StartTime.Value);

            NativeContainmentEnd ended = host.TerminateContainment(job, SystemCut(), CancellationToken.None);

            Assert.Equal(ContainmentEndStatus.Empty, ended.Status);
            Assert.Equal(0, ended.Last.ActiveProcesses);
            Assert.True(ended.Last.TotalProcesses >= members.After.TotalProcesses, "the emptiness reading counts fewer processes ever associated (" + ended.Last.TotalProcesses + ") than the earlier round (" + members.After.TotalProcesses + ")");
            Assert.Equal(KillExitCode, AwaitExit(host, root).ExitCode);
            Assert.Equal(KillExitCode, AwaitExit(host, grandchild).ExitCode);
            ReleaseAll(host);
            host.ReleaseContainment(Untrack(job));
            Assert.True(root.Handle.IsClosed && grandchild.Handle.IsClosed && job.Handle.IsClosed);
        }

        [Fact]
        public void CreateContained_HealthyTreeEndsByItself_IsReadEmptyWithoutAKill_AndEveryPinLeavesThroughThePort()
        {
            ChildRoot tree = Root("tree-");
            var host = new NativeProcessHost(TimeProvider.System);
            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(tree.Path), SystemCut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            ContainmentJob job = TrackJob(launch.Containment);
            PinnedProcess root = Track(launch.Process);
            int grandPid;
            DateTimeOffset grandStart;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(tree.Path), Watchdog, out grandPid, out grandStart), "the grandchild published nothing");
            NativeMembership members = AwaitPinned(host, job, root, grandPid);
            PinnedProcess grandchild = members.Pinned.Single(pin => pin.Pid == grandPid);

            tree.Release();

            Assert.Equal(LaunchedChild.WorkerExitCode, AwaitExit(host, root).ExitCode);
            Assert.Equal(LaunchedChild.WorkerExitCode, AwaitExit(host, grandchild).ExitCode);
            NativeMembership after = AwaitNoneActive(host, job);
            Assert.Equal(NativeMembershipStatus.Observed, after.Status);
            Assert.Equal(0, after.After.ActiveProcesses);
            Assert.True(after.After.TotalProcesses >= members.After.TotalProcesses);
            ReleaseAll(host);
            host.ReleaseContainment(Untrack(job));
            Assert.True(root.Handle.IsClosed && grandchild.Handle.IsClosed && job.Handle.IsClosed);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the pinned grandchild, then read the parent's own exit code.
        //◇   Because:    The parent's code is the whole claim: a tree worker that could not establish its child's end
        //◇               must not answer the normal 29, which every neighbour reads as that tree having finished.
        //◇               Writing the hold before the parent's release makes the child alive by order, not by timing,
        //◇               and this tree is contained so its Job owns both processes even if this case fails. The code
        //◇               is read through an assertion that names the child it deliberately held, so a failure here
        //◇               identifies that exact participant instead of reporting two bare numbers.
        //◆ BoundInference:
        //◆   From:       The parent's distinct not-joined code while its pinned grandchild is read still running, then
        //◆               that same pin's own exit 29 once the hold ends, and a membership round with no active
        //◆               process.
        //◆   Warrants:   The parent did not report normal completion while its own descendant still ran, and the
        //◆               containment still accounted for that descendant after the parent failed its join.
        //◆   LeavesOpen: What a parent answers for a child that ends with an unexpected code, which no case arranges.
        [Fact]
        public void CreateContained_AParentThatCannotJoinItsHeldGrandchild_AnswersTheNotJoinedCode_AndTheJobStillAccountsForIt()
        {
            ChildRoot tree = Root("tree-");
            var host = new NativeProcessHost(TimeProvider.System);
            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(tree.Path), SystemCut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            ContainmentJob job = TrackJob(launch.Containment);
            PinnedProcess root = Track(launch.Process);
            string folder = LaunchedChild.GrandchildOf(tree.Path);
            int grandPid;
            DateTimeOffset grandBirth;
            Assert.True(ChildRoot.ReadPublished(folder, Watchdog, out grandPid, out grandBirth), "the grandchild published nothing");
            PinnedProcess grandchild = AwaitPinned(host, job, root, grandPid).Pinned.Single(pin => pin.Pid == grandPid);
            Assert.Equal(grandBirth, grandchild.StartTime.Value);
            try
            {
                ChildRoot.Hold(folder);

                tree.Release();

                NativeExitOutcome ended = AwaitExit(host, root);
                Assert.Equal(NativeExitStatus.Exited, ended.Status);
                Assert.Equal(NativeExitStatus.StillRunning, host.ObserveExit(grandchild, SystemCut(), CancellationToken.None).Status);
                Assert.True(ended.ExitCode == LaunchedChild.UnjoinedChildExitCode, "the parent of grandchild pid " + grandchild.Pid
                    + " born " + grandBirth.UtcDateTime.ToString("o") + " in " + folder + ", read still running, answered "
                    + ended.ExitCode + " instead of the not-joined code " + LaunchedChild.UnjoinedChildExitCode);
            }
            finally
            {
                ChildRoot.EndHold(folder);
            }

            Assert.Equal(LaunchedChild.WorkerExitCode, AwaitExit(host, grandchild).ExitCode);
            Assert.Equal(0, AwaitNoneActive(host, job).After.ActiveProcesses);
            ReleaseAll(host);
            host.ReleaseContainment(Untrack(job));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Place the cut stop at the second listed member.
        //◇   Because:    Readings 1-3 cover entry/open/listing; 4-6 pin the first member. Reading 7 stops at the second
        //◇               member's open. The first exact pin remains open/owed until Release; the incomplete round must
        //◇               answer Expired/Unknown.
        [Fact]
        public void ObserveMembers_LapseAtTheSecondMember_ReturnsTheFirstPinOwed_AndDisclosesUnknown()
        {
            ChildRoot tree = Root("tree-");
            var host = new NativeProcessHost(TimeProvider.System);
            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(tree.Path), SystemCut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            ContainmentJob job = TrackJob(launch.Containment);
            PinnedProcess root = Track(launch.Process);
            int grandPid;
            DateTimeOffset grandStart;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(tree.Path), Watchdog, out grandPid, out grandStart), "the grandchild published nothing");
            NativeMembership settled = AwaitPinned(host, job, root, grandPid);
            foreach (PinnedProcess pin in settled.Pinned) host.Release(Untrack(pin));
            var clock = new SteppingClock();
            var stepping = new NativeProcessHost(clock);
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
            clock.LapseAt(clock.Reads + 7);

            NativeMembership lapsed = stepping.ObserveMembers(job, ImmutableArray<PinnedProcess>.Empty, cut, CancellationToken.None);

            foreach (PinnedProcess pin in lapsed.Pinned) Track(pin);
            Assert.Equal(NativeMembershipStatus.Expired, lapsed.Status);
            Assert.Equal(MembershipCoverage.Unknown, lapsed.Coverage);
            Assert.True(lapsed.Listed >= 2, "the round listed " + lapsed.Listed + " members");
            Assert.True(lapsed.Pinned.Length >= 1, "the round stopped before its first pin");
            Assert.True(lapsed.Unestablished >= 1, "the round never reached the lapse");
            Assert.Equal(lapsed.Listed, lapsed.Held + lapsed.Pinned.Length + lapsed.Gone + lapsed.Outside + lapsed.Unestablished);
            Assert.Null(lapsed.After);
            foreach (PinnedProcess pin in lapsed.Pinned)
            {
                Assert.False(pin.Handle.IsClosed);
                Assert.Equal(pin.Pid == root.Pid ? root.StartTime : grandStart, pin.StartTime);
                stepping.Release(Untrack(pin));
                Assert.True(pin.Handle.IsClosed);
            }
            Assert.Equal(ContainmentEndStatus.Empty, host.TerminateContainment(job, SystemCut(), CancellationToken.None).Status);
            ReleaseAll(host);
            host.ReleaseContainment(Untrack(job));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Stop at the read before the second listing query.
        //◇   Because:    Reading 3 precedes the second listing query. Stopping there must return Listed 0/Unknown and
        //◇               no new pin. The healthy twin lists every member, so an unchecked extra query cannot pass as
        //◇               the stopped course.
        [Fact]
        public void ObserveMembers_StopBeforeALaterListingQuery_SubmitsNoFurtherQuery_AndCountsNoListing()
        {
            ChildRoot tree = Root("tree-");
            var host = new NativeProcessHost(TimeProvider.System);
            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(tree.Path), SystemCut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            ContainmentJob job = TrackJob(launch.Containment);
            PinnedProcess root = Track(launch.Process);
            int grandPid;
            DateTimeOffset grandStart;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(tree.Path), Watchdog, out grandPid, out grandStart), "the grandchild published nothing");
            NativeMembership healthy = AwaitPinned(host, job, root, grandPid);
            Assert.True(healthy.Listed >= 2, "the healthy twin listed " + healthy.Listed + " members");
            var clock = new SteppingClock();
            var stepping = new NativeProcessHost(clock);
            ImmutableArray<PinnedProcess> held = ImmutableArray.Create(root);

            var lapsedCut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
            clock.LapseAt(clock.Reads + 3);
            NativeMembership lapsed = stepping.ObserveMembers(job, held, lapsedCut, CancellationToken.None);
            Unscript(clock);
            AssertStoppedWithNoListing(lapsed, NativeMembershipStatus.Expired);
            using (var withdrawal = new CancellationTokenSource())
            {
                var liveCut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
                clock.WithdrawAt(clock.Reads + 3, withdrawal);
                NativeMembership withdrawn = stepping.ObserveMembers(job, held, liveCut, withdrawal.Token);
                Unscript(clock);
                AssertStoppedWithNoListing(withdrawn, NativeMembershipStatus.Cancelled);
            }
            Assert.Equal(ContainmentEndStatus.Empty, host.TerminateContainment(job, SystemCut(), CancellationToken.None).Status);
            ReleaseAll(host);
            host.ReleaseContainment(Untrack(job));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     End the cut after the closing accounting read.
        //◇   Because:    A returned-late reading is kept but cannot establish an in-time observation.
        [Fact]
        public void ObserveMembers_AClosingReadingReturnedAfterTheCut_AnswersTheStopKeepingIt_WhileItsTimelyTwinIsObserved()
        {
            var host = new NativeProcessHost(TimeProvider.System);
            ContainmentJob job = EndedTreeJob(host);
            var clock = new SteppingClock();
            var stepping = new NativeProcessHost(clock);
            ImmutableArray<PinnedProcess> held = ImmutableArray<PinnedProcess>.Empty;

            var membersCut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
            clock.LapseAt(clock.Reads + 4);
            NativeMembership lateRound = stepping.ObserveMembers(job, held, membersCut, CancellationToken.None);
            Unscript(clock);
            AssertLateRound(lateRound, NativeMembershipStatus.Expired);
            using (var withdrawal = new CancellationTokenSource())
            {
                var liveCut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
                clock.WithdrawAt(clock.Reads + 4, withdrawal);
                NativeMembership withdrawnRound = stepping.ObserveMembers(job, held, liveCut, withdrawal.Token);
                Unscript(clock);
                AssertLateRound(withdrawnRound, NativeMembershipStatus.Cancelled);
            }
            NativeMembership timelyRound = stepping.ObserveMembers(job, held, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1)), CancellationToken.None);
            Assert.Equal(NativeMembershipStatus.Observed, timelyRound.Status);
            Assert.Equal(MembershipCoverage.Partial, timelyRound.Coverage);
            Assert.Equal(0, timelyRound.After.ActiveProcesses);
            ReleaseAll(host);
            host.ReleaseContainment(Untrack(job));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     End the cut after reading zero active processes.
        //◇   Because:    A late zero survives in Last without establishing Empty.
        [Fact]
        public void TerminateContainment_AReadingReturnedAfterTheCut_AnswersTheStopKeepingIt_WhileItsTimelyTwinIsEmpty()
        {
            var host = new NativeProcessHost(TimeProvider.System);
            ContainmentJob job = EndedTreeJob(host);
            var clock = new SteppingClock();
            var stepping = new NativeProcessHost(clock);

            var endCut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
            clock.LapseAt(clock.Reads + 3);
            NativeContainmentEnd lateEnd = stepping.TerminateContainment(job, endCut, CancellationToken.None);
            Unscript(clock);
            AssertLateEnd(lateEnd, ContainmentEndStatus.Expired);
            using (var withdrawal = new CancellationTokenSource())
            {
                var liveCut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
                clock.WithdrawAt(clock.Reads + 3, withdrawal);
                NativeContainmentEnd withdrawnEnd = stepping.TerminateContainment(job, liveCut, withdrawal.Token);
                Unscript(clock);
                AssertLateEnd(withdrawnEnd, ContainmentEndStatus.Cancelled);
            }
            NativeContainmentEnd timelyEnd = stepping.TerminateContainment(job, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1)), CancellationToken.None);
            Assert.Equal(ContainmentEndStatus.Empty, timelyEnd.Status);
            Assert.Equal(0, timelyEnd.Last.ActiveProcesses);
            ReleaseAll(host);
            host.ReleaseContainment(Untrack(job));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Place the stop's lapse at each reading in turn until a placement falls after the call's last
        //◇               reading, and withdraw one call before entry.
        //◇   Because:    A cut that ends at any check before submission must submit nothing: the live member keeps
        //◇               running until the first unlapsed call ends it with the kill's code.
        [Fact]
        public void RequestContainmentStop_ACutEndedBeforeSubmission_SubmitsNothing_UntilAnInTimeCallStopsTheMember()
        {
            ChildRoot worker = Root("worker-");
            var host = new NativeProcessHost(TimeProvider.System);
            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.WorkerSpec(worker.Path), SystemCut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            ContainmentJob job = TrackJob(launch.Containment);
            PinnedProcess root = Track(launch.Process);
            var clock = new SteppingClock();
            var stepping = new NativeProcessHost(clock);
            using (var withdrawal = new CancellationTokenSource())
            {
                withdrawal.Cancel();
                Assert.False(stepping.RequestContainmentStop(job, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1)), withdrawal.Token));
            }
            Assert.Equal(NativeExitStatus.StillRunning, host.ObserveExit(root, SystemCut(), CancellationToken.None).Status);

            bool stopped = false;
            int placements = 0;
            for (int reading = 1; reading <= 64 && !stopped; reading++)
            {
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
                clock.LapseAt(clock.Reads + reading);
                stopped = stepping.RequestContainmentStop(job, cut, CancellationToken.None);
                Unscript(clock);
                if (stopped) break;
                placements++;
                Assert.Equal(NativeExitStatus.StillRunning, host.ObserveExit(root, SystemCut(), CancellationToken.None).Status);
            }

            Assert.True(stopped, "no placement fell after the stop's last reading");
            Assert.True(placements >= 2, "the stop read its cut " + placements + " times before submission");
            Assert.Equal(KillExitCode, AwaitExit(host, root).ExitCode);
            Assert.Equal(ContainmentEndStatus.Empty, host.TerminateContainment(job, SystemCut(), CancellationToken.None).Status);
            ReleaseAll(host);
            host.ReleaseContainment(Untrack(job));
        }

        //◆ Invariant:    A contained tree that ended by itself (exit 29 for root and grandchild), observed with no
        //◆               active process and nothing listed, its Job still held; every pin so far is tracked for
        //◆               Release.
        private ContainmentJob EndedTreeJob(NativeProcessHost host)
        {
            ChildRoot tree = Root("tree-");
            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(tree.Path), SystemCut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            ContainmentJob job = TrackJob(launch.Containment);
            PinnedProcess root = Track(launch.Process);
            int grandPid;
            DateTimeOffset grandStart;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(tree.Path), Watchdog, out grandPid, out grandStart), "the grandchild published nothing");
            PinnedProcess grandchild = AwaitPinned(host, job, root, grandPid).Pinned.Single(pin => pin.Pid == grandPid);
            tree.Release();
            Assert.Equal(LaunchedChild.WorkerExitCode, AwaitExit(host, root).ExitCode);
            Assert.Equal(LaunchedChild.WorkerExitCode, AwaitExit(host, grandchild).ExitCode);
            Assert.Equal(0, AwaitNoneActive(host, job).Listed);
            return job;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Exercise both cut boundaries around Job creation and submission.
        //◇   Because:    Readings 3/4 are after Job creation/before limits and after Job-list setup/before
        //◇               CreateProcess respectively. Lapse/withdrawal must free setup without a capability or first
        //◇               child act; 300 repetitions expose handle growth.
        [Fact]
        public void CreateContained_LapseOrWithdrawalAfterTheJobExists_IssuesNothing_ClosesTheJob_AndRunsNothing()
        {
            var roots = new List<ChildRoot>();
            var clock = new SteppingClock();
            var host = new NativeProcessHost(clock);
            foreach (int reading in new[] { 3, 4 })
            {
                ChildRoot lapsedRoot = Root("lapsed-");
                roots.Add(lapsedRoot);
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
                clock.LapseAt(clock.Reads + reading);
                AssertNothingIssued(host.CreateContained(LaunchedChild.TreeWorkerSpec(lapsedRoot.Path), cut, CancellationToken.None), NativeLaunchStatus.Expired);
                using (var withdrawal = new CancellationTokenSource())
                {
                    ChildRoot withdrawnRoot = Root("withdrawn-");
                    roots.Add(withdrawnRoot);
                    var live = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
                    clock.WithdrawAt(clock.Reads + reading, withdrawal);
                    NativeContainedLaunch withdrawn = host.CreateContained(LaunchedChild.TreeWorkerSpec(withdrawnRoot.Path), live, withdrawal.Token);
                    Unscript(clock);
                    AssertNothingIssued(withdrawn, NativeLaunchStatus.Cancelled);
                }
            }
            int before = HandleCount();
            foreach (int reading in new[] { 3, 4 })
            {
                for (int attempt = 0; attempt < 300; attempt++)
                {
                    var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
                    clock.LapseAt(clock.Reads + reading);
                    AssertNothingIssued(host.CreateContained(LaunchedChild.TreeWorkerSpec(roots[0].Path), cut, CancellationToken.None), NativeLaunchStatus.Expired);
                }
            }
            int after = HandleCount();
            Assert.True(after - before < 300, "lapsed setups left handles open: " + before + " before, " + after + " after");
            Thread.Sleep(TimeSpan.FromSeconds(5));
            foreach (ChildRoot root in roots) Assert.False(LaunchedChild.FirstJobRecorded(root.Path), "a lapsed setup ran its child: " + root.Path);
        }

        //◆ Invariant:    Shows only refusal without a capability: unsupported stdio and a malformed environment answer
        //◆               Failed before any Job exists, and a missing image answers Failed with its OS error; none
        //◆               issues a Containment or Process. A missing image fails uncontained too, so this case does not
        //◆               discriminate a fallback; no-fallback rests on the contained course calling no uncontained
        //◆               creation (code-read).
        [Fact]
        public void CreateContained_RefusedRequestsAndAFailedCreation_AnswerFailedWithNoCapability()
        {
            ChildRoot tree = Root("tree-");
            var host = new NativeProcessHost(TimeProvider.System);
            ImmutableArray<string> arguments = ImmutableArray.Create("tree-worker", tree.Path);

            NativeContainedLaunch pipes = host.CreateContained(new NativeLaunchSpec(LaunchedChild.Executable, arguments, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.OwnedPipes, ConsoleAttachment.Ordinary), SystemCut(), CancellationToken.None);
            NativeContainedLaunch malformed = host.CreateContained(LaunchedChild.Overlay(arguments, new EnvironmentEntry("", "x")), SystemCut(), CancellationToken.None);
            NativeContainedLaunch unknownConsole = host.CreateContained(new NativeLaunchSpec(LaunchedChild.Executable, arguments, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, (ConsoleAttachment)7), SystemCut(), CancellationToken.None);
            NativeContainedLaunch missing = host.CreateContained(new NativeLaunchSpec(System.IO.Path.Combine(tree.Path, "absent.exe"), ImmutableArray.Create("x"), ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ConsoleAttachment.Ordinary), SystemCut(), CancellationToken.None);

            AssertNothingIssued(pipes, NativeLaunchStatus.Failed);
            Assert.Equal(50, pipes.Win32Error);
            AssertNothingIssued(malformed, NativeLaunchStatus.Failed);
            Assert.Equal(87, malformed.Win32Error);
            AssertNothingIssued(unknownConsole, NativeLaunchStatus.Failed);
            Assert.Equal(87, unknownConsole.Win32Error);
            AssertNothingIssued(missing, NativeLaunchStatus.Failed);
            Assert.Equal(2, missing.Win32Error);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Lapse before reading the start identity of a created contained root.
        //◇   Because:    Partial failure: a lapse at the fifth reading after the stamp (the check before the start-time
        //◇               read) leaves the root Created but unidentified; both capabilities are still issued, the root
        //◇               is still listed by its own fresh Job at its first act, and the Job is still killable to an
        //◇               observed Empty.
        [Fact]
        public void CreateContained_LapseBeforeTheStartTimeRead_StillIssuesBothCapabilitiesOwed()
        {
            ChildRoot tree = Root("tree-");
            var clock = new SteppingClock();
            var host = new NativeProcessHost(clock);
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
            clock.LapseAt(clock.Reads + 5);

            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(tree.Path), cut, CancellationToken.None);

            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            ContainmentJob job = TrackJob(launch.Containment);
            PinnedProcess root = Track(launch.Process);
            Assert.Null(root.StartTime);
            Assert.False(root.Handle.IsClosed);
            int[] first = LaunchedChild.ReadFirstJobPids(tree.Path);
            Assert.NotNull(first);
            Assert.True(OnlyItsOwnJob(first, root.Pid, host.ObserveSelf().Pid), "the unidentified root's first act ran outside its own Job");
            NativeContainmentEnd ended = host.TerminateContainment(job, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1)), CancellationToken.None);
            Assert.Equal(ContainmentEndStatus.Empty, ended.Status);
            Assert.Equal(KillExitCode, AwaitExit(_cleanup, root).ExitCode);
            host.Release(Untrack(root));
            host.ReleaseContainment(Untrack(job));
            Assert.True(root.Handle.IsClosed && job.Handle.IsClosed);
        }

        public void Dispose()
        {
            var problems = new List<Exception>();
            foreach (ChildRoot root in _roots)
            {
                OwnedProcessCase.CleanupStep(problems, root.Release);
                OwnedProcessCase.CleanupStep(problems, () => LaunchedChild.ReleaseGrandchild(root.Path));
            }
            foreach (PinnedProcess pin in _pins.ToArray())
            {
                if (pin.Handle.IsClosed) continue;
                try
                {
                    OwnedProcessCase.CleanupStep(problems, () =>
                    {
                        if (AwaitExitQuietly(pin).Status != NativeExitStatus.Exited)
                            problems.Add(new InvalidOperationException("pid " + pin.Pid
                                + " did not end after its release"));
                    });
                }
                finally { OwnedProcessCase.CleanupStep(problems, () => _cleanup.Release(pin)); }
            }
            foreach (ContainmentJob job in _jobs.ToArray())
                if (!job.Handle.IsClosed)
                    OwnedProcessCase.CleanupStep(problems, () => _cleanup.ReleaseContainment(job));
            bool creatorsJoined = problems.Count == 0;
            foreach (ChildRoot root in _roots)
            {
                if (!creatorsJoined)
                {
                    if (Directory.Exists(root.Path)) problems.Add(new InvalidOperationException(
                        "this root is kept because a creator of its tree was not joined: " + root.Path));
                    continue;
                }
                OwnedProcessCase.CleanupStep(problems, root.Dispose);
            }
            if (problems.Count > 0) throw new AggregateException("cleanup refused", problems);
        }

        private static bool OnlyItsOwnJob(int[] listed, int root, int self)
        {
            return listed.Contains(root) && !listed.Contains(self);
        }

        //◆ Duty:
        //◆   Actor:      The test arrangement
        //◆   Do:         Ends a scripted lapse or withdrawal once its own call returned, so it can never reach a later
        //◆               call (Guide.Procedure___ChangeProofAndReview.md, test standard S5).
        private static void Unscript(SteppingClock clock)
        {
            clock.LapseAt(long.MaxValue);
            clock.WithdrawAt(long.MaxValue, null);
        }

        private void AssertStoppedWithNoListing(NativeMembership stopped, NativeMembershipStatus status)
        {
            foreach (PinnedProcess pin in stopped.Pinned) Track(pin);
            Assert.Equal(status, stopped.Status);
            Assert.Equal(MembershipCoverage.Unknown, stopped.Coverage);
            Assert.Equal(0, stopped.Listed);
            Assert.Equal(0, stopped.Held + stopped.Gone + stopped.Outside + stopped.Unestablished);
            Assert.Empty(stopped.Pinned);
            Assert.NotNull(stopped.Before);
            Assert.Null(stopped.After);
        }

        private void AssertLateRound(NativeMembership late, NativeMembershipStatus status)
        {
            foreach (PinnedProcess pin in late.Pinned) Track(pin);
            Assert.Equal(status, late.Status);
            Assert.Equal(MembershipCoverage.Unknown, late.Coverage);
            Assert.NotNull(late.After);
            Assert.Equal(0, late.After.ActiveProcesses);
        }

        private static void AssertLateEnd(NativeContainmentEnd late, ContainmentEndStatus status)
        {
            Assert.Equal(status, late.Status);
            Assert.NotNull(late.Last);
            Assert.Equal(0, late.Last.ActiveProcesses);
        }

        private static void AssertNothingIssued(NativeContainedLaunch launch, NativeLaunchStatus status)
        {
            Assert.Equal(status, launch.Status);
            Assert.Null(launch.Containment);
            Assert.Null(launch.Process);
        }

        //◆ Duty:
        //◆   Actor:      The test arrangement
        //◆   Do:         Polls one membership round until the real grandchild is pinned, bounded by this test's
        //◆               watchdog. The deciding round's pins are tracked; earlier rounds' pins leave through Release at
        //◆               once.
        private NativeMembership AwaitPinned(NativeProcessHost host, ContainmentJob job, PinnedProcess root, int grandPid)
        {
            var waited = Stopwatch.StartNew();
            ImmutableArray<PinnedProcess> held = ImmutableArray.Create(root);
            while (true)
            {
                NativeMembership members = host.ObserveMembers(job, held, SystemCut(), CancellationToken.None);
                if (members.Status == NativeMembershipStatus.Observed && members.Pinned.Any(pin => pin.Pid == grandPid))
                {
                    foreach (PinnedProcess pin in members.Pinned) Track(pin);
                    return members;
                }
                foreach (PinnedProcess pin in members.Pinned) host.Release(pin);
                Assert.True(waited.Elapsed < Watchdog, "the grandchild was never pinned a member");
                Thread.Sleep(20);
            }
        }

        //◆ Duty:
        //◆   Actor:      The test arrangement
        //◆   Do:         Membership rounds holding every tracked pin, until one reads no active process; any new pin is
        //◆               tracked so it leaves through Release with the rest.
        private NativeMembership AwaitNoneActive(NativeProcessHost host, ContainmentJob job)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                NativeMembership round = host.ObserveMembers(job, _pins.Where(pin => !pin.Handle.IsClosed).ToImmutableArray(), SystemCut(), CancellationToken.None);
                foreach (PinnedProcess pin in round.Pinned) Track(pin);
                if (round.Status == NativeMembershipStatus.Observed && round.After != null && round.After.ActiveProcesses == 0) return round;
                Assert.True(waited.Elapsed < Watchdog, "the ended tree was never read with no active process");
                Thread.Sleep(20);
            }
        }

        //◆ Duty:
        //◆   Actor:      The test arrangement
        //◆   Do:         Polls the pin's own exit, bounded by this test's watchdog; never kills.
        private static NativeExitOutcome AwaitExit(NativeProcessHost host, PinnedProcess pin)
        {
            NativeExitOutcome observed = Poll(host, pin);
            Assert.True(observed.Status == NativeExitStatus.Exited, "pid " + pin.Pid + " did not end: " + observed.Status);
            return observed;
        }

        private NativeExitOutcome AwaitExitQuietly(PinnedProcess pin)
        {
            return Poll(_cleanup, pin);
        }

        private static NativeExitOutcome Poll(NativeProcessHost host, PinnedProcess pin)
        {
            var waited = Stopwatch.StartNew();
            NativeExitOutcome observed = host.ObserveExit(pin, SystemCut(), CancellationToken.None);
            while (observed.Status != NativeExitStatus.Exited && waited.Elapsed < Watchdog)
            {
                Thread.Sleep(20);
                observed = host.ObserveExit(pin, SystemCut(), CancellationToken.None);
            }
            return observed;
        }

        private void ReleaseAll(NativeProcessHost host)
        {
            foreach (PinnedProcess pin in _pins.ToArray())
            {
                if (!pin.Handle.IsClosed) host.Release(pin);
                _pins.Remove(pin);
            }
        }

        private static int HandleCount()
        {
            using (Process self = Process.GetCurrentProcess()) return self.HandleCount;
        }

        private ChildRoot Root(string prefix)
        {
            var root = new ChildRoot(prefix);
            _roots.Add(root);
            return root;
        }

        private PinnedProcess Track(PinnedProcess pin)
        {
            Assert.NotNull(pin);
            _pins.Add(pin);
            return pin;
        }

        private PinnedProcess Untrack(PinnedProcess pin)
        {
            _pins.Remove(pin);
            return pin;
        }

        private ContainmentJob TrackJob(ContainmentJob job)
        {
            Assert.NotNull(job);
            _jobs.Add(job);
            return job;
        }

        private ContainmentJob Untrack(ContainmentJob job)
        {
            _jobs.Remove(job);
            return job;
        }

        private static MonotonicCut SystemCut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Generous);
        }
    }
}
