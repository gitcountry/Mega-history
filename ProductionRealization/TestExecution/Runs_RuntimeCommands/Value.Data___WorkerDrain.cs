//◆ Scope:        Carries why this shared-worker process ended its drain course.
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    //◆ Scope:
    //◆   Owns:       The standing of this worker's course.
    //◆   Excludes:   Expiry, abandonment or reclassification of any job. Durable owed work stays with its folder for a
    //◆               later Run holder.
    //◆ Meaning:
    //◆   From:       Drained.
    //◆   Warrants:   A complete trustworthy census reached no owed work, matched the preceding whole census and reached
    //◆               the frozen inactivity bound.
    //◆   Excludes:   Relinquishing a queued place before acquiring Run.
    //◆ Meaning:
    //◆   From:       Coalesced.
    //◆   Warrants:   Another worker holds Run and a third holds the queued place. This worker holds neither and owes no
    //◆               dispatch.
    //◆ Meaning:
    //◆   From:       Unavailable.
    //◆   Warrants:   The dispatcher could not act or acquire exclusion, or a complete trustworthy traversal reached
    //◆               only durably blocked work.
    //◆   Excludes:   Settling blocked work. The exit course still owns native retirement.
    //◆ Meaning:
    //◆   From:       CustodyOwed.
    //◆   Warrants:   A pass disclosed owed native custody or a release whose own close was unobserved.
    //◆   Excludes:   A clean drain.
    internal enum WorkerDrain { Drained, Coalesced, Unavailable, CustodyOwed }
}
