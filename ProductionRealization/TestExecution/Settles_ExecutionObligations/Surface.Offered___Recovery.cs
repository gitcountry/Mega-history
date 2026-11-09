//◆ Scope:        Reconcile accepted work as the exclusive later writer without replaying browser effects.
//◆ Best-known arts: crash recovery; idempotent append; exact ownership-based reclamation.
//◇ Minimal sufficiency: one fold per actual course; no historical tracking or projection registry.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public interface IRecovery
    {
        ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation);
        //◆ Scope:
        //◆   Owns:       only actual unclosed native courses and attempts.
        //◆   Excludes:   discovered history and a scheduler registry.
        ImmutableArray<ExecutionBinding> ReadRetainedBindings();
        //◆ Duty:
        //◆   Actor:      Shutdown.
        //◆   Do:         observe every retained course's Close; unfinished native ownership stays retained and
        //◆               disclosed.
        ReconcileAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
