//◆ Scope: Carries why this shared-worker process ended its drain course.
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    //◆ Scope:
    //◆   Covers:     The standing of this worker's course.
    //◆   Excludes:   Native retirement and any job's expiry, abandonment or reclassification. Durable owed work stays
    //◆               with its folder for a later Run holder.
    //◆ BoundInference:
    //◆   From:       Drained.
    //◆   Warrants:   A complete trustworthy census reaches no owed work, matches the preceding whole census and
    //◆               reaches the inactivity bound. A queued place cannot count as drained before acquiring Run.
    //◆ BoundInference:
    //◆   From:       Coalesced.
    //◆   Warrants:   Another worker holds Run and a third holds the queued place. This worker holds neither and owes no
    //◆               dispatch.
    //◆ BoundInference:
    //◆   From:       Unavailable.
    //◆   Warrants:   The dispatcher could not act or acquire exclusion, or a complete trustworthy traversal reached
    //◆               only durably blocked work. It leaves blocked work unsettled and the exit course still owns native
    //◆               retirement.
    internal enum WorkerDrain { Drained, Coalesced, Unavailable }
}
