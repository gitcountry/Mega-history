// ◆ Owed cases for Register's exit observation: actual Protocol and State; only the native port and time are
//   controlled. The observation must run under the caller's original cut and token, never a fresh cut, and only an
//   explicit StillRunning admits.
using System;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    public sealed class OwnedProcessExitObservationUnitTest
    {

        [Fact]
        public void Register_ObservesExit_UnderTheCallersOriginalCutAndToken() { throw new global::System.NotImplementedException("owed"); }

        // [Constraint] A port that keeps its contract answers Expired once the cut it was given has lapsed; a live
        //   process under an open caller cut is then still admitted.
        [Fact]
        public void Register_AdmitsALiveProcess_WhenTheObservationHonoursItsCut() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Register_LapseBeforeObservation_AnswersExpired_WithoutObserving_AndReleasesThePin() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Register_WithdrawalBeforeObservation_AnswersCancelled_WithoutObserving_AndReleasesThePin() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Register_AnObservationAnsweringExpired_NeverAdmits_AndRetryCanSucceed() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Register_AnObservationAnsweringCancelledOrFailed_NeverAdmits_AndReleasesWithoutTermination() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Register_AnObservedExit_AnswersAlreadyExited_AndReleasesTheNeverOwnedPin() { throw new global::System.NotImplementedException("owed"); }
    }
}
