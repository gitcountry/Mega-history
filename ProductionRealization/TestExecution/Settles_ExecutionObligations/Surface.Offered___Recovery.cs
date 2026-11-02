//◆ Reconcile accepted work as the exclusive later writer without replaying browser effects.
//◆ Best-known arts: crash recovery; idempotent append; exact ownership-based reclamation.
//◇ Minimal sufficiency: one fold per actual course; no historical tracking or projection registry.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public interface IRecovery
    {
        ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation);
        //◆ Only actual unclosed native courses/attempts remain; this is not discovered history or a scheduler registry.
        ImmutableArray<ExecutionBinding> ReadRetainedBindings();
        //◆ Shutdown observes every retained course's Close; unfinished native ownership stays retained and disclosed.
        ReconcileAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
