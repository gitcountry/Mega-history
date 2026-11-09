//◆ Reconcile accepted work as the exclusive later writer without replaying browser effects.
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
        //◆ Before every arm that may defer, and on a record already finalized, the later writer completes the
        //◆  ending its stopped owner left open: the logical recording closure, then the handoff [REQ-017,
        //◆  REQ-034] — the exact accepted terminal basis, that terminal's own observation and the durable
        //◆  activation's host, with this writer's unobserved foreground cleanup, terminal delivery and own
        //◆  Evidence extent left unclaimed rather than guessed. A handoff this prefix already holds, from any
        //◆  writer, is preserved. It releases nothing: whatever this pass still owes stays named in its answer.
        //◆ It releases nothing until that ending is durable, nothing of its own is left unacknowledged and the
        //◆  only arm it still owes is accepted materialization or the capture closure it just appended; and
        //◆  then it releases ONLY the record course, so the next caller's own exclusion witness can succeed in
        //◆  ordinary progress [REQ-017, REQ-034]. Any held media attempt stays held and stays disclosed, and
        //◆  the course is reacquired, unchanged, by the next pass that has something to append.
        ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation);
        //◆ Only actual unclosed native courses/attempts remain; this is not discovered history or a scheduler registry.
        ImmutableArray<ExecutionBinding> ReadRetainedBindings();
        //◆ Shutdown observes every retained course's Close; unfinished native ownership stays retained and disclosed.
        ReconcileAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
