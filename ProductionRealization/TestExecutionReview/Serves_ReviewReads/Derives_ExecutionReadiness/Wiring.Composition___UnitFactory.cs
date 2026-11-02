//◆ Construct the pure coverage and readiness offers.
//◆ Best-known arts: dependency inversion; construction without effects.
//◇ Minimal sufficiency: the two calculations share one pure owner and no private unit type escapes.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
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
