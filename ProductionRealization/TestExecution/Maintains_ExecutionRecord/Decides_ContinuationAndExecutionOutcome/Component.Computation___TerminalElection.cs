// ◆ Soft counter, N+1 stop, blocking, normal end with unestablished command, necessary-boundary loss and recovery
//   election.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    internal sealed class TerminalElection : IOutcomeRules
    {
        public EndingDecision OnResult(EndingView ending, CommandOutcomeView commands, CommandAdmission admission, ObjectiveResult result, LifecycleSettings settings) { throw new NotImplementedException(); }
        public EndingDecision OnLifecycle(EndingView ending, CommandOutcomeView commands, LifecycleFact fact, GrantPurpose purpose) { throw new NotImplementedException(); }
        public EndingDecision OnRecordingClosed(EndingView ending, ObservationTime observed) { throw new NotImplementedException(); }
        public EndingDecision OnLiveAuthorityEnded(EndingView ending, CommandOutcomeView commands, LiveTenureView tenure) { throw new NotImplementedException(); }
    }
}
