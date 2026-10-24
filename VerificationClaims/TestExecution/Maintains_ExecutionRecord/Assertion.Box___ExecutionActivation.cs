// ◆ Owed Box cases for ExecutionActivation: each Fact fails as owed until implemented; nameof subjects are
//   compile-bound intent, not coverage.

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    public sealed class ExecutionActivationBoxTest
    {
        [global::Xunit.Fact]
        public void Activate_AcknowledgesOnlyDurablyDiscoverableExecution()
        {
            _ = nameof(global::Mega.TestExecution.Maintains_ExecutionRecord.IExecutionActivation.Activate);
            _ = nameof(global::Mega.TestExecution.Maintains_ExecutionRecord.IInvocationRead.EnumerateExecutions);
            throw new global::System.NotImplementedException("owed: REQ-001/033; acceptance is acknowledged only with frozen discoverable history. Exact catalog fault schedules belong to the owning unit, not private paths in this Box test");
        }

        [global::Xunit.Fact]
        public void EnumerateExecutions_IncludesAcceptedExecution_WhenOpenedByFreshBoxInstance()
        {
            _ = nameof(global::Mega.TestExecution.Maintains_ExecutionRecord.IInvocationRead.EnumerateExecutions);
            throw new global::System.NotImplementedException("owed: use real storage and public activation/enumeration after fresh reconstruction; no old catalog file-name knowledge");
        }

        [global::Xunit.Fact]
        public void ReadActivation_AnswersFound_WhenAcceptedExecutionReopenedByIdentity()
        {
            _ = nameof(global::Mega.TestExecution.Maintains_ExecutionRecord.IInvocationRead.ReadActivation);
            _ = nameof(global::Mega.TestExecution.Maintains_ExecutionRecord.ReadActivationStatus.Found);
            throw new global::System.NotImplementedException("owed: the accepted activation stays readable by identity after reconstruction; exact catalog faults are an own-unit case");
        }
    }
}
