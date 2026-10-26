// ◆ Cases for a created process the host could not issue (Create's fault course): the actual NativeProcessHost keeps
//   it and settles it by course on real processes, and the slot holds the owned launch's reservation owed until then.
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

        public void Dispose()
        {
            var problems = new List<string>();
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

        private static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Generous);
        }
    }
}
