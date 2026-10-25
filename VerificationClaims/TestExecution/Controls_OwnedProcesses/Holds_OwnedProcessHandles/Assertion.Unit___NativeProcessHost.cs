// ◆ Real Windows cases: the actual NativeProcessHost over live and exited owned children (Controls_TestProcesses
//   Job) and this process. Separate from the controlled-port cases; time is the system clock except where a case says
//   it controls only the cut. No case here launches through the host or kills anything.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    public sealed class NativeProcessHostUnitTest
    {
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);

        // [Constraint] Release is not exit: a released pin is never observed again, and the child ran on until it ended
        //   by itself.
        [Fact]
        public void Pin_LeasesOwnOsHandle_WhenProcessLive()
        {
            using (var child = new OwnedChildSetup())
            {
                var host = new NativeProcessHost(TimeProvider.System);

                PinnedProcess pin = host.Pin(child.Pid, SystemCut(), CancellationToken.None);

                Assert.NotNull(pin);
                Assert.Equal(child.Pid, pin.Pid);
                Assert.Equal(child.IndependentStartTime, pin.StartTime);
                Assert.False(pin.Handle.IsInvalid);
                Assert.Equal(NativeExitStatus.StillRunning, host.ObserveExit(pin, SystemCut(), CancellationToken.None).Status);
                host.Release(pin);
                Assert.True(pin.Handle.IsClosed);

                JobLaunchResult finished = child.Finish();
                Assert.Equal(OwnedChildSetup.ExitCode, finished.ExitCode);
                Assert.Equal(child.IndependentStartTime.UtcDateTime, finished.ChildCreatedUtc);
            }
        }

        // [Constraint] The held pin keeps the exited process object: the same pid still opens to the same start time
        //   and observes Exited.
        [Fact]
        public void ObserveExit_AnswersExited_WithTheExitCode_OnceTheProcessEnded_WhilePinned()
        {
            using (var child = new OwnedChildSetup())
            {
                var host = new NativeProcessHost(TimeProvider.System);
                PinnedProcess pin = host.Pin(child.Pid, SystemCut(), CancellationToken.None);
                Assert.NotNull(pin);
                child.Finish();

                NativeExitOutcome exited = host.ObserveExit(pin, SystemCut(), CancellationToken.None);
                PinnedProcess again = host.Pin(child.Pid, SystemCut(), CancellationToken.None);

                Assert.Equal(NativeExitStatus.Exited, exited.Status);
                Assert.Equal(OwnedChildSetup.ExitCode, exited.ExitCode);
                Assert.NotNull(again);
                Assert.Equal(pin.StartTime, again.StartTime);
                NativeExitOutcome againExited = host.ObserveExit(again, SystemCut(), CancellationToken.None);
                Assert.Equal(NativeExitStatus.Exited, againExited.Status);
                Assert.Equal(OwnedChildSetup.ExitCode, againExited.ExitCode);
                host.Release(again);
                host.Release(pin);
            }
        }

        // [Constraint] Real handles; only the cut's clock is controlled, and no timer is ever armed or delivered.
        [Fact]
        public void ObserveExitAndPin_LapseOrWithdrawal_AnswerBeforeNativeWork_ElapsedFirst()
        {
            using (var child = new OwnedChildSetup())
            using (var withdrawal = new CancellationTokenSource())
            {
                var clock = new UndeliveredTimerClock();
                var host = new NativeProcessHost(clock);
                withdrawal.Cancel();
                PinnedProcess pin = host.Pin(child.Pid, LiveCut(clock), CancellationToken.None);
                Assert.NotNull(pin);
                var lapsed = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                clock.Advance(TimeSpan.FromSeconds(2));

                Assert.Null(host.Pin(child.Pid, lapsed, CancellationToken.None));
                Assert.Null(host.Pin(child.Pid, LiveCut(clock), withdrawal.Token));
                Assert.Equal(NativeExitStatus.Expired, host.ObserveExit(pin, lapsed, CancellationToken.None).Status);
                Assert.Equal(NativeExitStatus.Cancelled, host.ObserveExit(pin, LiveCut(clock), withdrawal.Token).Status);
                Assert.Equal(NativeExitStatus.StillRunning, host.ObserveExit(pin, LiveCut(clock), CancellationToken.None).Status);
                child.Finish();

                Assert.Equal(NativeExitStatus.Expired, host.ObserveExit(pin, lapsed, CancellationToken.None).Status);
                Assert.Equal(NativeExitStatus.Cancelled, host.ObserveExit(pin, LiveCut(clock), withdrawal.Token).Status);
                Assert.Equal(NativeExitStatus.Expired, host.ObserveExit(pin, lapsed, withdrawal.Token).Status);
                Assert.Equal(NativeExitStatus.Exited, host.ObserveExit(pin, LiveCut(clock), CancellationToken.None).Status);
                host.Release(pin);
            }
        }

        // [Constraint] Use pid 0x7FFFFFFE, which Windows never issues (pids are multiples of four and far below
        //   this), so the open itself is refused.
        [Fact]
        public void Pin_AnswersNull_ForAPidThatCannotBeOpened()
        {
            var host = new NativeProcessHost(TimeProvider.System);

            Assert.Null(host.Pin(0x7FFFFFFE, SystemCut(), CancellationToken.None));
        }

        // [Constraint] A leak of one handle per call would add a thousand to the count; other cases running in
        //   parallel move it by far less.
        [Fact]
        public void ObserveSelf_MatchesAPinOfThisProcess_AndIssuesNoHandle()
        {
            var host = new NativeProcessHost(TimeProvider.System);
            int handlesBefore;
            DateTime independent;
            using (Process self = Process.GetCurrentProcess())
            {
                handlesBefore = self.HandleCount;
                independent = self.StartTime.ToUniversalTime();
            }

            NativeSelf observed = host.ObserveSelf();
            for (int call = 0; call < 1000; call++) Assert.Equal(NativeSelfStatus.Observed, host.ObserveSelf().Status);

            int handlesAfter;
            using (Process self = Process.GetCurrentProcess()) handlesAfter = self.HandleCount;
            Assert.Equal(NativeSelfStatus.Observed, observed.Status);
            Assert.Equal(Process.GetCurrentProcess().Id, observed.Pid);
            Assert.Equal(independent, observed.StartTime.UtcDateTime);
            Assert.True(handlesAfter - handlesBefore < 500, "ObserveSelf left handles open: " + handlesBefore + " before, " + handlesAfter + " after");
            PinnedProcess pin = host.Pin(observed.Pid, SystemCut(), CancellationToken.None);
            Assert.NotNull(pin);
            Assert.Equal(observed.StartTime, pin.StartTime);
            host.Release(pin);
        }

        private static MonotonicCut SystemCut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Generous);
        }

        private static MonotonicCut LiveCut(TimeProvider clock)
        {
            return new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
        }
    }

    // [Constraint] Register over the actual host and system clock. Retire's native Terminate is still owed, so this
    //   composition's Terminate is an observation-only stand-in: it kills nothing and answers the host's real
    //   ObserveExit; the test ends each child itself first. Every other call, Release included, is the real host.
    public sealed class NativeOwnedProcessesUnitTest
    {

        [Fact]
        public void Register_RealLiveChild_RegistersUnderItsOriginalCut_AndRetirementReleasesOnlyAfterObservedExit() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Register_RealExitedChildStillPinned_AnswersAlreadyExited_AndReleasesItsOwnPin() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Register_RealForeignStartTime_IsRefused_AndTheProcessRunsOnUntouched() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Register_RealSelf_IsRefusedInvalid_AndAnUnopenablePid_IsUnavailable() { throw new global::System.NotImplementedException("owed"); }
    }

    internal sealed class ObservationOnlyRetirementHost : IProcessHost
    {
        internal ObservationOnlyRetirementHost(NativeProcessHost inner) { throw new global::System.NotImplementedException("owed"); }
        internal IReadOnlyList<PinnedProcess> Released { get { throw new global::System.NotImplementedException("owed"); } }
        internal int Terminations { get { throw new global::System.NotImplementedException("owed"); } }
        public NativeLaunchOutcome Create(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation) { throw new global::System.NotImplementedException("owed"); }
        public PinnedProcess Pin(int pid, MonotonicCut cut, CancellationToken cancellation) { throw new global::System.NotImplementedException("owed"); }
        public NativeExitOutcome Terminate(PinnedProcess process, InterventionKind kind, MonotonicCut cut, CancellationToken cancellation) { throw new global::System.NotImplementedException("owed"); }
        public NativeExitOutcome ObserveExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation) { throw new global::System.NotImplementedException("owed"); }
        public void Release(PinnedProcess process) { throw new global::System.NotImplementedException("owed"); }
        public NativeSelf ObserveSelf() { throw new global::System.NotImplementedException("owed"); }
    }
}
