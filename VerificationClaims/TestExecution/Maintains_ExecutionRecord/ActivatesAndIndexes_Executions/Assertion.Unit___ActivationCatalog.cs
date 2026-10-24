// ◆ Owed unit cases for ActivationCatalog: each Fact fails as owed until implemented; nameof subjects are compile-bound
//   intent, not coverage.

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    public sealed class ActivationCatalogUnitTest
    {
        [global::Xunit.Fact]
        public void Activate_NeverAcknowledgesNewActivation_WhenRequiredCatalogEntryWriteFails()
        {
            _ = nameof(global::Mega.TestExecution.Maintains_ExecutionRecord.IExecutionActivation.Activate);
            _ = nameof(global::Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions.ICatalogStore);
            throw new global::System.NotImplementedException("owed: U04 fresh invocation; the required catalog entry cannot be written, so no Accepted or Existing acknowledgement. Deterministic own-unit fault through ICatalogStore; no Uncertain-specific claim and no old index-after-freeze ordering");
        }
    }
}
