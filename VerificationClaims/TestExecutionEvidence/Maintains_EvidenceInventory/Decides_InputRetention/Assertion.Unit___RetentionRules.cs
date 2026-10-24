// ◆ Owed unit cases for RetentionRules: each Fact fails as owed until implemented; nameof subjects are compile-bound
//   intent, not coverage.

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention
{
    public sealed class RetentionRulesUnitTest
    {
        [global::Xunit.Fact]
        public void Decide_KeepsInput_WhenAnotherAcceptedJobStillNeedsIt()
        {
            _ = nameof(global::Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention.IRetentionRules.Decide);
            throw new global::System.NotImplementedException("owed: retention obligation: an input still required by an accepted use is kept (pure rule; not storage or box wiring)");
        }
    }
}
