// ◆ Cases for a created process the host could not issue (Create's and CreateContained's fault course): the actual
//   NativeProcessHost keeps it, settles it by course on real processes, and the slot holds the reservation until then.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Microsoft.Win32.SafeHandles;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] The allocation fault itself is not forced: KeepUnissued (internal for this unit's own test) places
    //   a real process exactly where Create's fault course leaves it, through a handle the case opened, so the kept
    //   course after the fault runs on real processes. Each child's own Job tells a kill (137) from its own end (23).
    public sealed class UnissuedCreationUnitTest : IDisposable
    {
        private const int KillExitCode = 137;
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private readonly List<OwnedChildSetup> _children = new List<OwnedChildSetup>();
        private readonly List<ChildRoot> _trees = new List<ChildRoot>();
        private readonly List<SafeWaitHandle> _watched = new List<SafeWaitHandle>();

        [Fact]
        public void SettleUnissued_Stop_KillsAKeptOwnedCreation_ObservesItsExit_AndOnlyThenClosesItsHandle()
        {
            OwnedChildSetup child = Child();
            var host = new NativeProcessHost(TimeProvider.System);
            PinnedProcess pin = host.Pin(child.Pid, Cut(), CancellationToken.None);
            Assert.NotNull(pin);
            host.KeepUnissued(pin.Handle, IntPtr.Zero);
            Assert.False(pin.Handle.IsClosed);

            UnissuedSettlement stopped = host.SettleUnissued(UnissuedCourse.Stop, Cut(), CancellationToken.None);

            Assert.Equal(UnissuedStatus.Settled, stopped.Status);
            Assert.Equal(0, stopped.Kept);
            Assert.True(pin.Handle.IsClosed);
            JobLaunchResult job = child.Join();
            Assert.True(job.NormalCompletion, job.Describe());
            Assert.Equal(KillExitCode, job.ExitCode);
        }

        // [Constraint] The decisive case: a kill refused through the kept handle never closes it while the process may
        //   live. Stop and Continue answer Owed with the handle open; only after the process ended by itself (23, not a
        //   kill) does Continue observe the exit and close the handle.
        [Fact]
        public void SettleUnissued_ARefusedKill_KeepsTheLiveProcessOwnedAndOpen_UntilItsExitIsObserved()
        {
            OwnedChildSetup child = Child();
            var host = new NativeProcessHost(TimeProvider.System);
            SafeWaitHandle limited = LaunchedChild.OpenWithoutTerminate(child.Pid);
            Assert.False(limited.IsInvalid);
            host.KeepUnissued(limited, IntPtr.Zero);

            UnissuedSettlement stopped = host.SettleUnissued(UnissuedCourse.Stop, Cut(), CancellationToken.None);
            UnissuedSettlement again = host.SettleUnissued(UnissuedCourse.Continue, Cut(), CancellationToken.None);

            Assert.Equal(UnissuedStatus.Owed, stopped.Status);
            Assert.Equal(1, stopped.Kept);
            Assert.Equal(UnissuedStatus.Owed, again.Status);
            Assert.False(limited.IsClosed);
            Assert.Equal(OwnedChildSetup.ExitCode, child.Finish().ExitCode);
            UnissuedSettlement settled = host.SettleUnissued(UnissuedCourse.Continue, Cut(), CancellationToken.None);
            Assert.Equal(UnissuedStatus.Settled, settled.Status);
            Assert.True(limited.IsClosed);
        }

        // [Constraint] An independent creation's kept process is released, never killed: its handle closes at once and
        //   it ends by itself (23). A process already claimed for stopping is untouched by that Release.
        [Fact]
        public void SettleUnissued_Release_ClosesAKeptIndependentCreation_NeverKillsIt_AndLeavesAStoppingOneKept()
        {
            OwnedChildSetup stopping = Child(), independent = Child();
            var host = new NativeProcessHost(TimeProvider.System);
            SafeWaitHandle refused = LaunchedChild.OpenWithoutTerminate(stopping.Pid);
            host.KeepUnissued(refused, IntPtr.Zero);
            Assert.Equal(UnissuedStatus.Owed, host.SettleUnissued(UnissuedCourse.Stop, Cut(), CancellationToken.None).Status);
            PinnedProcess pin = host.Pin(independent.Pid, Cut(), CancellationToken.None);
            Assert.NotNull(pin);
            host.KeepUnissued(pin.Handle, IntPtr.Zero);

            UnissuedSettlement released = host.SettleUnissued(UnissuedCourse.Release, Cut(), CancellationToken.None);

            Assert.Equal(UnissuedStatus.Owed, released.Status);
            Assert.Equal(1, released.Kept);
            Assert.True(pin.Handle.IsClosed);
            Assert.False(refused.IsClosed);
            Assert.Equal(OwnedChildSetup.ExitCode, independent.Finish().ExitCode);
            Assert.Equal(OwnedChildSetup.ExitCode, stopping.Finish().ExitCode);
            Assert.Equal(UnissuedStatus.Settled, host.SettleUnissued(UnissuedCourse.Continue, Cut(), CancellationToken.None).Status);
            Assert.True(refused.IsClosed);
        }

        // [Constraint] The slot over the scripted port: an owned Create that throws after creation propagates that
        //   exact fault; the port's Stop answers Owed, so the reservation stays owed (the scope's Retire is Owed) and
        //   root retirement answers Owed while Continue is Owed. Once a later Continue settles, root retirement is
        //   Retired and ends the reservation, and the scope retires.
        [Fact]
        public void Launch_FaultAfterCreation_KeepsTheReservationOwed_UntilRootRetirementObservesTheKeptProcessEnded()
        {
            var o = new ControlledOwnedProcesses();
            var fault = new InvalidOperationException("allocation failed after creation");
            o.Host.OnCreate = (spec, cut, token) => { throw fault; };
            UnissuedStatus continued = UnissuedStatus.Owed;
            o.Host.OnSettleUnissued = (course, cut, token) => new UnissuedSettlement(course == UnissuedCourse.Continue ? continued : UnissuedStatus.Owed, continued == UnissuedStatus.Settled && course == UnissuedCourse.Continue ? 0 : 1);

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => o.LaunchNow());

            Assert.Same(fault, thrown);
            Assert.Equal(RetireOwnedStatus.Owed, o.Retire().Status);
            Assert.Equal(AcquisitionRetirementStatus.Owed, o.Quiesce());
            continued = UnissuedStatus.Settled;
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(new[] { "SettleUnissued:Stop", "SettleUnissued:Continue", "SettleUnissued:Continue" }, Courses(o));
        }

        [Fact]
        public void Launch_FaultAfterCreation_StoppedAtOnce_EndsTheReservation_AndTheScopeRetires()
        {
            var o = new ControlledOwnedProcesses();
            var fault = new InvalidOperationException("allocation failed after creation");
            o.Host.OnCreate = (spec, cut, token) => { throw fault; };

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => o.LaunchNow());

            Assert.Same(fault, thrown);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(new[] { "SettleUnissued:Stop", "SettleUnissued:Continue" }, Courses(o));
        }

        // [Constraint] An independent creation's fault takes Release, never Stop: its process is never killed.
        [Fact]
        public void LaunchIndependent_FaultAfterCreation_ReleasesTheKeptProcess_AndNeverStopsIt()
        {
            var o = new ControlledOwnedProcesses(ControlledOwnedProcesses.Image);
            var fault = new InvalidOperationException("allocation failed after creation");
            o.Host.OnCreate = (spec, cut, token) => { throw fault; };

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => o.Processes.LaunchIndependent(new IndependentLaunchRequest(System.Collections.Immutable.ImmutableArray.Create("worker"), o.Cut()), CancellationToken.None));

            Assert.Same(fault, thrown);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(new[] { "SettleUnissued:Release", "SettleUnissued:Continue" }, Courses(o));
        }

        // [Constraint] A Pin that throws owns no process: the reservation ends with no SettleUnissued.
        [Fact]
        public void Register_PinFault_EndsTheReservation_WithoutSettlingAnyCreation()
        {
            var o = new ControlledOwnedProcesses();
            var fault = new InvalidOperationException("allocation failed while pinning");
            o.Host.OnPin = (pid, cut, token) => { throw fault; };

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => o.Processes.Register(o.Register(4242, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None));

            Assert.Same(fault, thrown);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(new[] { "SettleUnissued:Continue" }, Courses(o));
        }

        // [Constraint] The contained fault course on a real tree: a created root kept with its Job is never released
        //   (Release leaves both kept and open, the tree running); Stop terminates the Job, reads it empty, observes
        //   the root's exit through its kept handle and only then closes both; the root and its grandchild show 137.
        [Fact]
        public void SettleUnissued_AKeptContainedRoot_IsNeverReleased_AndStopEndsItsJobBeforeClosingBoth()
        {
            ChildRoot tree = Tree();
            var host = new NativeProcessHost(TimeProvider.System);
            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(tree.Path), Cut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            int grandPid;
            DateTimeOffset grandStart;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(tree.Path), Generous, out grandPid, out grandStart), "the grandchild published nothing");
            SafeWaitHandle root = Watch(launch.Process.Pid), grandchild = Watch(grandPid);
            host.KeepUnissued(launch.Process.Handle, IntPtr.Zero, launch.Containment.Handle);

            UnissuedSettlement released = host.SettleUnissued(UnissuedCourse.Release, Cut(), CancellationToken.None);

            Assert.Equal(UnissuedStatus.Owed, released.Status);
            Assert.Equal(1, released.Kept);
            Assert.False(launch.Containment.Handle.IsClosed || launch.Process.Handle.IsClosed);
            Assert.Null(LaunchedChild.ExitCodeWithin(root, TimeSpan.Zero));
            Assert.Null(LaunchedChild.ExitCodeWithin(grandchild, TimeSpan.Zero));

            UnissuedSettlement stopped = host.SettleUnissued(UnissuedCourse.Stop, Cut(), CancellationToken.None);

            Assert.True(stopped.Status == UnissuedStatus.Settled, "Stop answered " + stopped.Status + " with " + stopped.Kept + " kept; root exit " + LaunchedChild.ExitCodeWithin(root, TimeSpan.Zero) + ", grandchild exit " + LaunchedChild.ExitCodeWithin(grandchild, TimeSpan.Zero));
            Assert.Equal(0, stopped.Kept);
            Assert.True(launch.Containment.Handle.IsClosed && launch.Process.Handle.IsClosed);
            Assert.Equal(KillExitCode, LaunchedChild.ExitCodeWithin(root, Generous));
            Assert.Equal(KillExitCode, LaunchedChild.ExitCodeWithin(grandchild, Generous));
        }

        // [Constraint] The slot over the scripted port: a CreateContained that throws after creation propagates that
        //   exact fault and takes Stop; while the host answers Owed, the contained reservation stays pending: a second
        //   OwnedJob is refused Invalid, observation is Unknown, the scope's Retire and root retirement answer Owed.
        //   Once a later Continue settles, root retirement is Retired, settles the reservation with no Job, and the
        //   scope retires.
        [Fact]
        public void LaunchOwnedJob_FaultAfterCreation_KeepsTheContainedReservationPending_UntilTheKeptRootIsObservedEnded()
        {
            var o = new ControlledOwnedProcesses();
            var fault = new InvalidOperationException("allocation failed after contained creation");
            o.Host.OnCreateContained = (spec, cut, token) => { throw fault; };
            UnissuedStatus continued = UnissuedStatus.Owed;
            o.Host.OnSettleUnissued = (course, cut, token) => new UnissuedSettlement(course == UnissuedCourse.Continue ? continued : UnissuedStatus.Owed, continued == UnissuedStatus.Settled && course == UnissuedCourse.Continue ? 0 : 1);

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => o.LaunchContainedNow());

            Assert.Same(fault, thrown);
            Assert.Equal(ContainedMembersStatus.Unknown, o.Observe().Status);
            LaunchResult second = o.LaunchContainedNow();
            Assert.Equal(LaunchStatus.Refused, second.Status);
            Assert.Equal(OwnedRefusal.Invalid, second.Refusal);
            Assert.Equal(1, o.Host.Count("CreateContained"));
            Assert.Equal(RetireOwnedStatus.Owed, o.Retire().Status);
            Assert.Equal(AcquisitionRetirementStatus.Owed, o.Quiesce());
            continued = UnissuedStatus.Settled;
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(new[] { "SettleUnissued:Stop", "SettleUnissued:Continue", "SettleUnissued:Continue" }, Courses(o));
        }

        public void Dispose()
        {
            var problems = new List<string>();
            foreach (ChildRoot tree in _trees)
            {
                tree.Release();
                LaunchedChild.ReleaseGrandchild(tree.Path);
            }
            foreach (SafeWaitHandle watched in _watched) watched.Dispose();
            foreach (ChildRoot tree in _trees)
            {
                try { tree.Dispose(); }
                catch (InvalidOperationException failure) { problems.Add(failure.Message); }
            }
            foreach (OwnedChildSetup child in _children)
            {
                try { child.Dispose(); }
                catch (InvalidOperationException failure) { problems.Add(failure.Message); }
            }
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
        }

        private static string[] Courses(ControlledOwnedProcesses o)
        {
            return o.Host.Calls.Where(call => call.Name.StartsWith("SettleUnissued", StringComparison.Ordinal)).Select(call => call.Name).ToArray();
        }

        private OwnedChildSetup Child()
        {
            var child = new OwnedChildSetup();
            _children.Add(child);
            return child;
        }

        private ChildRoot Tree()
        {
            var tree = new ChildRoot("tree-");
            _trees.Add(tree);
            return tree;
        }

        // [Constraint] A handle that only waits and reads the exit code (never terminates), opened while it is alive.
        private SafeWaitHandle Watch(int pid)
        {
            SafeWaitHandle watched = LaunchedChild.OpenWithoutTerminate(pid);
            _watched.Add(watched);
            Assert.False(watched.IsInvalid, "pid " + pid + " could not be watched");
            return watched;
        }

        private static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Generous);
        }
    }
}
