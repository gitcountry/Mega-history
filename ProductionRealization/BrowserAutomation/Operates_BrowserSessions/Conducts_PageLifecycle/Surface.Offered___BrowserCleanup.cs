//◆ Close browser admission and observe actual cleanup progress.
//◆ Best-known arts: monotone shutdown; resource ownership.
//◇ Minimal sufficiency: one cleanup course retains late work without a retry service.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal interface IBrowserCleanup
    {
        //◆ Retains the exact context before any setup/effect. False once closed or for a conflicting
        //◆  context. A root retirement sees this duty even if a later observation or first request throws.
        bool Admit(ExecutionBinding binding, OwnedScope scope);
        //◆ Closes admission and requests every independent stop, failure isolated, before returning.
        //◆  Starts one retained activity regardless of any caller cut/token. Conflicting context throws first.
        //◆  Answers the first activity-attempt ticket including this request; finishing that attempt unsettled may
        //◆  end this caller's wait as Owed while the activity continues autonomously.
        long Request(ExecutionBinding binding, OwnedScope scope);
        //◆ Calls B1 once under this caller's original cut/token, then observes the owned activity.
        //◆  Already-joined Retired wins; otherwise elapsed precedes cancellation. Cleanup never uses this token.
        BrowserRetireAnswer Await(long ticket, MonotonicCut cut, CancellationToken cancellation);
    }
}
