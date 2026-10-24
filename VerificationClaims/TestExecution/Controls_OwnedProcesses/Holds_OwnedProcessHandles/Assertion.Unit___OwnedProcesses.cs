// ◆ Owed cases for OwnedProcesses over its own-unit IProcessHost substitute: controlled ownership order, never OS or
//   handle behavior. Time is the neutral UndeliveredTimerClock: readings move only when a test moves them and no timer
//   callback ever runs.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    public sealed class OwnedProcessesUnitTest
    {

        [Fact]
        public void Construction_CallsNoPort() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Launch_AnswersLaunched_WhenAdmittedWithinTheCut() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void ReadMembers_ObservesSelfAtEachRead_AndListsMembersWithoutRetiringThem() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void ReadMembers_SelfAbsent_WhenOwnStartTimeUnreadable_MembersStillListed() { throw new global::System.NotImplementedException("owed"); }

        // [Constraint] The cut lapses while Create is in progress and the clock's timers are held: the answer reads
        //   elapsed time, never a timer.
        [Fact]
        public void Launch_AnswersExpired_WhenCreateReturnsAfterTheCut_WithTimerCallbacksHeld() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Launch_AnswersCancelled_WhenTheCallerCancelsDuringCreate() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Launch_RetainsTheUnpublishedProcess_WhenCleanupObservesNoExit_ThenRetireSettlesItOnce() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Retire_ClosesHeldHandleOnce_WhenExitObserved() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Retire_KeepsAnUnexitedMemberOwed_AndNeverReleasesIt() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Launch_RefusesAClosedScope_BeforeCreate() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Register_ReleasesALatePin_WithoutTerminatingIt() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Register_ReleasesAForeignStartTime_WithoutTerminatingIt() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Register_AdmitsTheExactProcess_IntoItsScopeOnly() { throw new global::System.NotImplementedException("owed"); }

    }
}
