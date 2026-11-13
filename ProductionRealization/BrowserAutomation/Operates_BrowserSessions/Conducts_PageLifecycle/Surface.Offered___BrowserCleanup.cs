//◆ Scope: Close browser admission and observe actual cleanup progress.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal interface IBrowserCleanup
    {
        //◆ BoundInference:
        //◆   From:       RetainContext
        //◆   Warrants:   Keep the exact duty before setup or effect, visible to root retirement even if a later request
        //◆               fails. False means admission closed or a conflicting context.
        bool Admit(ExecutionBinding binding, OwnedScope scope);
        //◆ Duty:
        //◆   Actor:      Cleanup owner
        //◆   Do:         Refuse conflicting context first. Close admission and request every independent stop with
        //◆               isolated failures. Start one retained activity regardless of caller cut or token.
        //◆ BoundInference:
        //◆   From:       Attempt ticket
        //◆   Warrants:   First activity attempt including this request. An unsettled attempt may end this caller’s wait
        //◆               as Owed while the activity continues.
        long Request(ExecutionBinding binding, OwnedScope scope);
        //◆ Duty:
        //◆   Actor:      Cleanup owner
        //◆   Do:         Call B1 once with the caller’s original cut and token, then observe the owned activity. Report
        //◆               an actual join first, else lapse before cancellation. The caller’s token cannot cancel
        //◆               cleanup. Only releaseEligibilityEndsWait passes B1 its ending flag and ends the wait Owed at
        //◆               release eligibility. Once that is latched, it skips the page join, B1 and the activity join.
        BrowserRetireAnswer Await(long ticket, MonotonicCut cut, CancellationToken cancellation, bool releaseEligibilityEndsWait);
    }
}
