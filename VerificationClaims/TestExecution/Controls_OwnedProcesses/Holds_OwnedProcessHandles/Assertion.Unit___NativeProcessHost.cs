// ◆ Owed real Windows cases: the actual NativeProcessHost over live and exited owned children (Controls_TestProcesses
//   Job) and this process. Separate from the controlled-port cases; time is the system clock except where a case says
//   it controls only the cut. No case here launches through the host or kills anything.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    public sealed class NativeProcessHostUnitTest
    {

        // [Constraint] Release is not exit: a released pin is never observed again, and the child ran on until it ended
        //   by itself.
        [Fact]
        public void Pin_LeasesOwnOsHandle_WhenProcessLive() { throw new global::System.NotImplementedException("owed"); }

        // [Constraint] The held pin keeps the exited process object: the same pid still opens to the same start time
        //   and observes Exited.
        [Fact]
        public void ObserveExit_AnswersExited_WithTheExitCode_OnceTheProcessEnded_WhilePinned() { throw new global::System.NotImplementedException("owed"); }

        // [Constraint] Real handles; only the cut's clock is controlled, and no timer is ever armed or delivered.
        [Fact]
        public void ObserveExitAndPin_LapseOrWithdrawal_AnswerBeforeNativeWork_ElapsedFirst() { throw new global::System.NotImplementedException("owed"); }

        // [Constraint] Use pid 0x7FFFFFFE, which Windows never issues (pids are multiples of four and far below
        //   this), so the open itself is refused.
        [Fact]
        public void Pin_AnswersNull_ForAPidThatCannotBeOpened() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void ObserveSelf_MatchesAPinOfThisProcess_AndIssuesNoHandle() { throw new global::System.NotImplementedException("owed"); }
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
