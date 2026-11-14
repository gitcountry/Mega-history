//◆ Scope: Offers later-writer recovery and retirement of retained courses without replaying browser effects.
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
        //◆ Precondition: Release at every pass boundary whose custody is reproducible: no read cursor, no
        //◆               unacknowledged closure, artifact or completion of this pass's own, and no owed close. A
        //◆               held media attempt moves to a fresh unopened course, except after a concluded pass, where
        //◆               it ends with the observed close.
        //◆ BoundInference:
        //◆   From:       A released pass.
        //◆   Warrants:   Only the record course was given back. A held media attempt stays held on a fresh unopened
        //◆               course, except after a concluded pass. A later pass reopens the course and folds afresh
        //◆               before it acts.
        //◆ BoundInference:
        //◆   From:       Settled with no native custody owed.
        //◆   Warrants:   This worker concluded the execution and gave its course back. Its frame sweep stays owed
        //◆               until this worker retires. A later pass whose discovered activation host is the released
        //◆               one answers from that fact without reopening.
        ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation);
        //◆ Scope:
        //◆   Covers:     only actual unclosed native courses and attempts.
        //◆   Excludes:   discovered history and a scheduler registry.
        ImmutableArray<ExecutionBinding> ReadRetainedBindings();
        //◆ Duty:
        //◆   Actor:      Shutdown.
        //◆   Do:         Leave a reserved pass its course and readers and report the owed join. Observe each course's
        //◆               Close after its pass leaves. Retain and disclose unfinished native ownership.
        ReconcileAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
