//◆ Derive readiness from already observed facts without reading or modifying a source.
//◆ Best-known arts: functional core; explicit state classification.
//◇ Minimal sufficiency: one calculation reports running, pending, published or unknown without another view store.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IReadinessRules
    {
        //◆ Only typed Local Failed establishes finalization failure; missing or damaged source is not that outcome.
        //◆ Configured-copy failure stays visible but cannot erase a verified local final result.
        Readiness Derive(ReadinessFacts facts);
    }
}
