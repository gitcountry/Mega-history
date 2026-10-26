// ◆ Real Windows cases for IProcessHost containment: the actual NativeProcessHost creating a tree worker inside a
//   fresh B1-owned Job, observing its real grandchild as an exact pinned member, and killing to observed empty
//   ownership. Time is the system clock except where a case controls only the cut. Nesting under the acceptance
//   watchdog's Job is reported, not claimed as Chrome/Pair proof.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    public sealed class ContainedProcessHostUnitTest : IDisposable
    {
        private const int KillExitCode = 137;
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(15);
        private readonly List<ChildRoot> _roots = new List<ChildRoot>();
        private readonly List<PinnedProcess> _pins = new List<PinnedProcess>();
        private readonly List<ContainmentJob> _jobs = new List<ContainmentJob>();

        // [Constraint] The whole containment cycle on real processes: the root is created already a member of the fresh
        //   Job (its own first-act record proves a Job was around it before it ran), its real grandchild is pinned with
        //   its exact published identity, the disclosure is explicit (coverage Partial, every count defined), and
        //   TerminateContainment observes empty ownership (ActiveProcesses == 0) before anything is released. Every
        //   issued resource then exits through the port.
        [Fact]
        public void CreateContained_PinsTheRealGrandchildExactly_AndKillLeavesObservedEmptyOwnership()
        {
            ChildRoot root = Root("tree-");
            var host = new NativeProcessHost(TimeProvider.System);

            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(root.Path), SystemCut(), CancellationToken.None);

            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            ContainmentJob job = TrackJob(launch.Containment);
            PinnedProcess rootPin = Track(launch.Process);
            Assert.NotNull(rootPin.StartTime);

            int grandPid;
            DateTimeOffset grandStart;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(root.Path), Watchdog, out grandPid, out grandStart), "the grandchild published nothing");
            Assert.NotNull(LaunchedChild.ReadFirstJob(root.Path));
            Assert.StartsWith("job ", LaunchedChild.ReadFirstJob(root.Path));

            NativeMembership members = AwaitPinned(host, job, rootPin, grandPid);
            Assert.Equal(NativeMembershipStatus.Observed, members.Status);
            Assert.Equal(MembershipCoverage.Partial, members.Coverage);
            Assert.Equal(1, members.Held);
            PinnedProcess grandPin = members.Pinned.Single(p => p.Pid == grandPid);
            foreach (PinnedProcess pin in members.Pinned) Track(pin);
            Assert.Equal(grandStart, grandPin.StartTime.Value);
            Assert.Equal(members.Listed, members.Held + members.Pinned.Length + members.Gone + members.Outside + members.Unestablished);

            NativeContainmentEnd ended = host.TerminateContainment(job, SystemCut(), CancellationToken.None);

            Assert.Equal(ContainmentEndStatus.Empty, ended.Status);
            Assert.Equal(0, ended.Last.ActiveProcesses);
            Assert.Equal(NativeExitStatus.Exited, host.ObserveExit(rootPin, SystemCut(), CancellationToken.None).Status);
            Assert.Equal(KillExitCode, host.ObserveExit(grandPin, SystemCut(), CancellationToken.None).ExitCode);
            foreach (PinnedProcess pin in new[] { rootPin, grandPin }) host.Release(pin);
            host.ReleaseContainment(job);
            Assert.True(rootPin.Handle.IsClosed);
            Assert.True(job.Handle.IsClosed);
        }

        // [Constraint] Healthy progress: the root and its grandchild end by themselves (exit 29) on release, so the
        //   containment is observed empty without a kill, and every issued resource still exits through the port.
        [Fact]
        public void CreateContained_HealthyProgress_EndsByItself_AndCleansUpThroughThePort()
        {
            ChildRoot root = Root("tree-");
            var host = new NativeProcessHost(TimeProvider.System);
            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(root.Path), SystemCut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            ContainmentJob job = TrackJob(launch.Containment);
            PinnedProcess rootPin = Track(launch.Process);
            int grandPid;
            DateTimeOffset grandStart;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(root.Path), Watchdog, out grandPid, out grandStart), "the grandchild published nothing");
            NativeMembership members = AwaitPinned(host, job, rootPin, grandPid);
            PinnedProcess grandPin = Track(members.Pinned.Single(p => p.Pid == grandPid));

            root.Release();

            Assert.Equal(LaunchedChild.WorkerExitCode, AwaitExit(host, rootPin).ExitCode);
            Assert.Equal(LaunchedChild.WorkerExitCode, AwaitExit(host, grandPin).ExitCode);
            host.Release(rootPin);
            host.Release(grandPin);
            host.ReleaseContainment(job);
            Assert.True(job.Handle.IsClosed);
        }

        // [Constraint] A lapse during the membership round: the pins taken before it are still returned (and owed to
        //   Release), the disclosure is explicit (status Expired, coverage Unknown), and the containment is still
        //   killable to observed empty ownership afterwards. The stepping clock lapses the cut at the reading right
        //   after the opening accounting, so the round stops before it can establish every listed member.
        [Fact]
        public void ObserveMembers_LapseDuringTheRound_ReturnsItsPinsOwed_AndDisclosesUnknown()
        {
            ChildRoot root = Root("tree-");
            var systemHost = new NativeProcessHost(TimeProvider.System);
            NativeContainedLaunch launch = systemHost.CreateContained(LaunchedChild.TreeWorkerSpec(root.Path), SystemCut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            ContainmentJob job = TrackJob(launch.Containment);
            PinnedProcess rootPin = Track(launch.Process);
            int grandPid;
            DateTimeOffset grandStart;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(root.Path), Watchdog, out grandPid, out grandStart), "the grandchild published nothing");
            AwaitPinned(systemHost, job, rootPin, grandPid);

            var clock = new SteppingClock();
            var steppingHost = new NativeProcessHost(clock);
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
            clock.LapseAt(clock.Reads + 2);

            NativeMembership lapsed = steppingHost.ObserveMembers(job, ImmutableArray.Create(rootPin), cut, CancellationToken.None);

            Assert.Equal(NativeMembershipStatus.Expired, lapsed.Status);
            Assert.Equal(MembershipCoverage.Unknown, lapsed.Coverage);
            foreach (PinnedProcess pin in lapsed.Pinned) Track(pin);
            Assert.Equal(ContainmentEndStatus.Empty, systemHost.TerminateContainment(job, SystemCut(), CancellationToken.None).Status);
            Release(systemHost);
            systemHost.ReleaseContainment(Untrack(job));
        }

        // [Constraint] Failed setup creates nothing, so nothing runs uncontained: an unsupported stdio and a malformed
        //   environment each answer Failed before CreateProcess, with no Containment and no Process, and a bad image
        //   answers Failed with the OS error and still issues neither capability. The worker folder stays empty.
        [Fact]
        public void CreateContained_FailedSetup_IssuesNoCapability_AndNeverRunsUncontained()
        {
            ChildRoot root = Root("tree-");
            var host = new NativeProcessHost(TimeProvider.System);
            ImmutableArray<string> arguments = ImmutableArray.Create("tree-worker", root.Path);

            NativeContainedLaunch pipes = host.CreateContained(new NativeLaunchSpec(LaunchedChild.Executable, arguments, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.OwnedPipes), SystemCut(), CancellationToken.None);
            NativeContainedLaunch malformed = host.CreateContained(LaunchedChild.Overlay(arguments, new EnvironmentEntry("", "x")), SystemCut(), CancellationToken.None);
            NativeContainedLaunch badImage = host.CreateContained(new NativeLaunchSpec("Z:\\no\\such\\image.exe", ImmutableArray.Create("x"), ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled), SystemCut(), CancellationToken.None);

            foreach (NativeContainedLaunch refused in new[] { pipes, malformed, badImage })
            {
                Assert.Equal(NativeLaunchStatus.Failed, refused.Status);
                Assert.Null(refused.Containment);
                Assert.Null(refused.Process);
            }
            Assert.NotEqual(0, badImage.Win32Error);
            Assert.False(LaunchedChild.FirstJobRecorded(root.Path));
        }

        // [Constraint] Partial failure: a lapse right before the start-time read leaves the root Created but
        //   unidentified, yet both capabilities are issued and owed. The containment is still killable to observed
        //   empty ownership, and both capabilities exit through the port. CreateContained reads the cut on entry,
        //   before the Job is created, before its limits are set, before CreateProcess, then before the start-time
        //   read, so the fifth reading after the stamp is that last check.
        [Fact]
        public void CreateContained_LapseBeforeTheStartTimeRead_StillIssuesBothCapabilitiesOwed()
        {
            ChildRoot root = Root("tree-");
            var clock = new SteppingClock();
            var host = new NativeProcessHost(clock);
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
            clock.LapseAt(clock.Reads + 5);

            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(root.Path), cut, CancellationToken.None);

            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            ContainmentJob job = TrackJob(launch.Containment);
            PinnedProcess rootPin = Track(launch.Process);
            Assert.Null(rootPin.StartTime);
            Assert.False(rootPin.Handle.IsClosed);
            int grandPid;
            DateTimeOffset grandStart;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(root.Path), Watchdog, out grandPid, out grandStart), "the grandchild published nothing");

            NativeContainmentEnd ended = host.TerminateContainment(job, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1)), CancellationToken.None);
            Assert.Equal(ContainmentEndStatus.Empty, ended.Status);
            host.Release(Untrack(rootPin));
            host.ReleaseContainment(Untrack(job));
            Assert.True(rootPin.Handle.IsClosed);
        }

        public void Dispose()
        {
            var problems = new List<string>();
            foreach (ChildRoot root in _roots) { root.Release(); LaunchedChild.ReleaseGrandchild(root.Path); }
            foreach (ContainmentJob job in _jobs)
            {
                try { if (!job.Handle.IsClosed) new NativeProcessHost(TimeProvider.System).ReleaseContainment(job); }
                catch (Exception failure) { problems.Add(failure.Message); }
            }
            foreach (PinnedProcess pin in _pins)
            {
                if (!pin.Handle.IsClosed) pin.Handle.Dispose();
            }
            foreach (ChildRoot root in _roots)
            {
                try { root.Dispose(); }
                catch (InvalidOperationException failure) { problems.Add(failure.Message); }
            }
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
        }

        // [Constraint] Polls one membership round until the real grandchild is pinned, bounded by this test's watchdog;
        //   the pins of rounds before it are released so only the deciding round's pins are tracked.
        private NativeMembership AwaitPinned(NativeProcessHost host, ContainmentJob job, PinnedProcess root, int grandPid)
        {
            var waited = Stopwatch.StartNew();
            ImmutableArray<PinnedProcess> held = ImmutableArray.Create(root);
            while (true)
            {
                NativeMembership members = host.ObserveMembers(job, held, SystemCut(), CancellationToken.None);
                if (members.Status == NativeMembershipStatus.Observed && members.Pinned.Any(p => p.Pid == grandPid)) return members;
                foreach (PinnedProcess pin in members.Pinned) host.Release(pin);
                Assert.True(waited.Elapsed < Watchdog, "the grandchild was never pinned a member");
                Thread.Sleep(20);
            }
        }

        // [Constraint] Polls the pin's own exit, bounded by this test's watchdog; never kills.
        private NativeExitOutcome AwaitExit(NativeProcessHost host, PinnedProcess pin)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                NativeExitOutcome observed = host.ObserveExit(pin, SystemCut(), CancellationToken.None);
                if (observed.Status == NativeExitStatus.Exited) return observed;
                Assert.True(waited.Elapsed < Watchdog, "pid " + pin.Pid + " did not end: " + observed.Status);
                Thread.Sleep(20);
            }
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

        private void Release(NativeProcessHost host)
        {
            foreach (PinnedProcess pin in _pins.ToArray())
            {
                if (!pin.Handle.IsClosed) host.Release(pin);
                _pins.Remove(pin);
            }
        }

        private static MonotonicCut SystemCut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Generous);
        }
    }
}
