// ◆ Real Windows cases for IProcessHost containment: the actual NativeProcessHost creating a tree worker inside a
//   fresh B1-owned Job, pinning its real grandchild exactly and ending to observed empty ownership. Acceptance nests
//   these Jobs inside its watchdog Job; that nesting is reported, never claimed as Chrome or Pair proof.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] Every pin and containment a case receives leaves through the port (Release, ReleaseContainment);
    //   Dispose does the same for whatever a failed case left, after writing every release file.
    public sealed class ContainedProcessHostUnitTest : IDisposable
    {
        private const int KillExitCode = 137;
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(15);
        private readonly NativeProcessHost _cleanup = new NativeProcessHost(TimeProvider.System);
        private readonly List<ChildRoot> _roots = new List<ChildRoot>();
        private readonly List<PinnedProcess> _pins = new List<PinnedProcess>();
        private readonly List<ContainmentJob> _jobs = new List<ContainmentJob>();

        // [Constraint] Proves the root is a member of its fresh Job at its first managed act: the Job it is immediately
        //   in lists the root and not this test host, which every ambient Job around this host (the acceptance watchdog
        //   included) lists. The calibration is an uncontained Create of the same tree worker, whose first act never
        //   satisfies that test. That the root was a member before its first instruction rests on the Job-list
        //   attribute given to CreateProcess (code-read), not on this case.
        [Fact]
        public void CreateContained_RootIsListedByItsFreshJobAtItsFirstAct_WhereAnUncontainedCreateIsNot()
        {
            ChildRoot contained = Root("tree-"), plain = Root("tree-");
            var host = new NativeProcessHost(TimeProvider.System);
            int self = host.ObserveSelf().Pid;

            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(contained.Path), SystemCut(), CancellationToken.None);
            NativeLaunchOutcome uncontained = host.Create(LaunchedChild.TreeWorkerSpec(plain.Path), SystemCut(), CancellationToken.None);

            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            ContainmentJob job = TrackJob(launch.Containment);
            PinnedProcess root = Track(launch.Process);
            Assert.Equal(NativeLaunchStatus.Created, uncontained.Status);
            PinnedProcess plainRoot = Track(uncontained.Process);
            int[] containedFirst = LaunchedChild.ReadFirstJobPids(contained.Path);
            int[] plainFirst = LaunchedChild.ReadFirstJobPids(plain.Path);
            Assert.NotNull(containedFirst);
            Assert.NotNull(plainFirst);
            Assert.True(OnlyItsOwnJob(containedFirst, root.Pid, self), "the contained root's first act ran in a Job listing [" + string.Join(",", containedFirst) + "]");
            Assert.False(OnlyItsOwnJob(plainFirst, plainRoot.Pid, self), "the probe cannot tell an uncontained root from a contained one");

            contained.Release();
            plain.Release();
            Assert.Equal(LaunchedChild.WorkerExitCode, AwaitExit(host, root).ExitCode);
            Assert.Equal(LaunchedChild.WorkerExitCode, AwaitExit(host, plainRoot).ExitCode);
            ReleaseAll(host);
            host.ReleaseContainment(Untrack(job));
        }

        // [Constraint] The kill course on real processes: the real grandchild is pinned with its exact published
        //   identity, the round is disclosed Partial with every count accounted for, and TerminateContainment answers
        //   Empty only from a reading after the kill: no active process, and a cumulative TotalProcesses no lower than
        //   the round's own closing reading (a fabricated reading cannot meet both). Both members then show the kill's
        //   exit code, and every pin and the Job leave through the port.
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

        // [Constraint] Healthy progress: released, the root and its grandchild end by themselves (exit 29); a later
        //   membership round, which kills nothing, then reads no active process and no lower cumulative count, and
        //   every pin and the Job leave through the port.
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

        // [Constraint] With nothing held and two or more members, the round's readings after the stamp (the Nth is
        //   LapseAt(Reads + N)) are: 1 entry, 2 after the opening reading, 3 before the second listing query (the
        //   first has room for one pid), then per member its open, membership and start-time checks (4-6 for the
        //   first). A lapse at the seventh stops the round at the second member's open, after the first was pinned:
        //   that pin comes back open, owed, an exact member, and leaves through Release; the round is Expired, Unknown.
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

        // [Constraint] With the root held and two or more members listed, the third reading after the stamp is the
        //   check before the listing's second query (the first has room for one pid). A lapse or withdrawal there
        //   submits no further query: the round answers the stop with no listing counted (Listed 0, Unknown) and no
        //   pin, never a listing it did not complete. Its healthy twin under a live cut lists every member. A body
        //   that queried again unchecked would reach the members and count them.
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

        // [Constraint] Late and healthy twins of ObserveMembers' final classification, on a tree that already ended by
        //   itself (an empty Job, so the reading counts are fixed): readings after the stamp are 1 entry, 2 after the
        //   opening reading, 3 before the closing reading, 4 after it. A lapse or withdrawal at the fourth answers the
        //   stop, never Observed, while keeping the real closing reading (no active process); the twin under a live
        //   cut answers Observed and Partial from the same kind of reading.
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

        // [Constraint] Late and healthy twins of TerminateContainment's final classification, on a tree that already
        //   ended by itself (an empty Job, so the reading counts are fixed): readings after the stamp are 1 entry,
        //   2 before its first reading, 3 after it. A lapse or withdrawal at the third answers the stop, never Empty,
        //   while keeping that real reading (no active process) as Last; the twin under a live cut answers Empty from
        //   the same kind of reading.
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

        // [Constraint] A contained tree that ended by itself (exit 29 for root and grandchild), observed with no
        //   active process and nothing listed, its Job still held; every pin so far is tracked for Release.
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

        // [Constraint] CreateContained reads the cut on entry, before the Job is created, before its limits are set,
        //   after the Job-list setup immediately before CreateProcess, and before the start-time read. A lapse or
        //   withdrawal at the third or fourth reading after the stamp lands after the Job exists (the fourth after the
        //   attribute setup too): Expired or Cancelled with no capability, the Job and its setup freed by the
        //   call itself (three hundred repetitions of each leave no handle growth near their count), and no tree worker
        //   ever records a first act, as every other case shows the same spec does once created.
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

        // [Constraint] Shows only refusal without a capability: unsupported stdio and a malformed environment answer
        //   Failed before any Job exists, and a missing image answers Failed with its OS error; none issues a
        //   Containment or Process. A missing image fails uncontained too, so this case does not discriminate a
        //   fallback; no-fallback rests on the contained course calling no uncontained creation (code-read).
        [Fact]
        public void CreateContained_RefusedRequestsAndAFailedCreation_AnswerFailedWithNoCapability()
        {
            ChildRoot tree = Root("tree-");
            var host = new NativeProcessHost(TimeProvider.System);
            ImmutableArray<string> arguments = ImmutableArray.Create("tree-worker", tree.Path);

            NativeContainedLaunch pipes = host.CreateContained(new NativeLaunchSpec(LaunchedChild.Executable, arguments, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.OwnedPipes), SystemCut(), CancellationToken.None);
            NativeContainedLaunch malformed = host.CreateContained(LaunchedChild.Overlay(arguments, new EnvironmentEntry("", "x")), SystemCut(), CancellationToken.None);
            NativeContainedLaunch missing = host.CreateContained(new NativeLaunchSpec(System.IO.Path.Combine(tree.Path, "absent.exe"), ImmutableArray.Create("x"), ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled), SystemCut(), CancellationToken.None);

            AssertNothingIssued(pipes, NativeLaunchStatus.Failed);
            Assert.Equal(50, pipes.Win32Error);
            AssertNothingIssued(malformed, NativeLaunchStatus.Failed);
            Assert.Equal(87, malformed.Win32Error);
            AssertNothingIssued(missing, NativeLaunchStatus.Failed);
            Assert.Equal(2, missing.Win32Error);
        }

        // [Constraint] Partial failure: a lapse at the fifth reading after the stamp (the check before the start-time
        //   read) leaves the root Created but unidentified; both capabilities are still issued, the root is still
        //   listed by its own fresh Job at its first act, the Job is still killable to an observed Empty, and both
        //   capabilities leave through the port.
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
            var problems = new List<string>();
            foreach (ChildRoot root in _roots)
            {
                root.Release();
                LaunchedChild.ReleaseGrandchild(root.Path);
            }
            foreach (PinnedProcess pin in _pins.ToArray())
            {
                if (pin.Handle.IsClosed) continue;
                if (AwaitExitQuietly(pin).Status != NativeExitStatus.Exited) problems.Add("pid " + pin.Pid + " did not end after its release");
                _cleanup.Release(pin);
            }
            foreach (ContainmentJob job in _jobs.ToArray())
            {
                if (!job.Handle.IsClosed) _cleanup.ReleaseContainment(job);
            }
            foreach (ChildRoot root in _roots)
            {
                try { root.Dispose(); }
                catch (InvalidOperationException failure) { problems.Add(failure.Message); }
            }
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
        }

        // [Constraint] The contained root's first-act test: its immediate Job lists it and not this host.
        private static bool OnlyItsOwnJob(int[] listed, int root, int self)
        {
            return listed.Contains(root) && !listed.Contains(self);
        }

        // [Constraint] Ends a scripted lapse or withdrawal once its own call returned, so it can never reach a later
        //   call (TEST-STANDARDS S5).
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

        // [Constraint] Polls one membership round until the real grandchild is pinned, bounded by this test's
        //   watchdog. The deciding round's pins are tracked; earlier rounds' pins leave through Release at once.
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

        // [Constraint] Membership rounds holding every tracked pin, until one reads no active process; any new pin
        //   is tracked so it leaves through Release with the rest.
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

        // [Constraint] Polls the pin's own exit, bounded by this test's watchdog; never kills.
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
