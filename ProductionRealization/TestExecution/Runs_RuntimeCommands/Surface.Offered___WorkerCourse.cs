//◆ Scope: Drains this process's owed background work under its frozen idle terms.
//◆ Best-known arts: caller-owned pacing; explicit idle decision.
//◇ Minimal sufficiency: one bounded loop over the existing dispatcher replaces a resident worker service.
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IWorkerCourse
    {
        //◆ Drain [REQ-017, REQ-028]
        //◆ Precondition:
        //◆   Requires:   This course is the only paced caller of the dispatcher in this process. The idle bound is the
        //◆               launch's frozen value and comes from no setting.
        //◆   By:         The caller.
        //◆ Duty:
        //◆   Actor:      Worker course.
        //◆   Do:         Run repeated bounded RunDispatch passes on fresh cuts of the root's configured pass budget.
        //◆               Pace between passes, with no wait inside a pass. Retain the Run place across passes and leave
        //◆               dispatcher retirement to its owner.
        //◆ Invariant:    No idle exit over reached pending work, an untrusted observation or this worker's queued
        //◆               place.
        //◆ BoundInference:
        //◆   From:       Unavailable after a complete trustworthy traversal whose unsettled work is all durably
        //◆               blocked.
        //◆   Warrants:   No pass of this launch advances that work. The answer does not drain, abandon or reclassify
        //◆               it.
        WorkerDrain Drain();
    }
}
