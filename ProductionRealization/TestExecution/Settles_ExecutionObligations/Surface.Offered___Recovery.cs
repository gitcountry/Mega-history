//◆ Scope: Reconcile accepted work as the exclusive later writer without replaying browser effects.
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
        //◆ RecoveredEnding [REQ-017, REQ-034]
        //◆ Duty:
        //◆   When:       A durable terminal stands and this prefix holds no handoff, including on a record
        //◆               already finalized.
        //◆   Actor:      The later writer.
        //◆   Do:         Complete the ending its stopped owner left open, before every arm that may defer:
        //◆               the logical recording closure, then the handoff, naming the exact accepted terminal
        //◆               basis, that terminal's own observation and the durable activation's host.
        //◆ Invariant:    This writer's unobserved foreground cleanup, terminal delivery and own Evidence
        //◆               extent stay unclaimed rather than guessed, and a handoff this prefix already holds,
        //◆               from any writer, is preserved.
        //◆ CourseRelease [REQ-017, REQ-034]
        //◆ Precondition: Release only once that ending is durable, nothing of this pass's own is left
        //◆               unacknowledged, and the one arm still owed is accepted materialization or the
        //◆               capture closure this pass just appended.
        //◆ Meaning:
        //◆   From:       A released pass.
        //◆   Warrants:   Only the record course was given back, so the next caller's own exclusion witness
        //◆               can succeed in ordinary progress. A held media attempt stays held and disclosed,
        //◆               and the next pass with something to append reacquires the course unchanged.
        //◆   Excludes:   Any release of this execution's frames, attempts or stage, and any claim that what
        //◆               this pass still owes is finished: its answer still names it.
        ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation);
        //◆ Scope:
        //◆   Covers:     only actual unclosed native courses and attempts.
        //◆   Excludes:   discovered history and a scheduler registry.
        ImmutableArray<ExecutionBinding> ReadRetainedBindings();
        //◆ Duty:
        //◆   Actor:      Shutdown.
        //◆   Do:         observe every retained course's Close; unfinished native ownership stays retained and
        //◆               disclosed.
        ReconcileAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
