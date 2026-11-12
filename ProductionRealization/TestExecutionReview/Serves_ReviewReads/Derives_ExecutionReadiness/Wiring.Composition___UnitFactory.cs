//◆ Scope: Construct the pure coverage and readiness offers.
namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    public static class UnitFactory
    {
        public static void Create(out IEvidenceCompleteness completeness, out IReadinessRules readiness)
        {
            EvidenceAssessment shared = new EvidenceAssessment();
            completeness = shared;
            readiness = shared;
        }
    }
}
