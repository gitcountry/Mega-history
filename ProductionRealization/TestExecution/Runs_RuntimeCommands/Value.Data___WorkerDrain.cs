//◆ Why one shared-worker process's own drain course ended, as a product-neutral value.
using System;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    //◆ Why this worker's own course ended, and nothing about any job: no standing here expires, abandons or
    //◆  reclassifies durable owed work, which stays in its folder for whichever worker next holds Run.
    //◆ Drained: one whole traversal of the root was positively complete and trustworthy, nothing it reached
    //◆  was still owed, its census equalled the previous whole census, and the frozen idle bound had elapsed
    //◆  since the last census that differed. There is deliberately no standing for giving up a queued place:
    //◆  a successor keeps it until it actually takes Run.
    //◆ Coalesced: another worker holds Run and a third already holds the queued place, so this worker holds
    //◆  neither and nothing is owed to it.
    //◆ Unavailable: the dispatcher could not act or take an exclusion, or a complete trustworthy traversal
    //◆  reached only blocked work. This ends the launch without settling that work; native custody is retired.
    //◆ CustodyOwed: the course ended, but at least one pass disclosed owed native custody or a release that
    //◆  did not observe its own close, so this answer is reported instead of a clean one.
    internal enum WorkerDrain { Drained, Coalesced, Unavailable, CustodyOwed }
}
