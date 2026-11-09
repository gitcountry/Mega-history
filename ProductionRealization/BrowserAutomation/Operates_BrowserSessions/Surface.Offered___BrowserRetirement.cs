//◆ Scope: Observe actual browser activity and native cleanup retirement.
//◆ Best-known arts: resource ownership; explicit shutdown.
//◇ Minimal sufficiency: one retirement keeps late work owned separately from authored operations.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IBrowserRetirement
    {
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Close setup admission and request retirement of every admitted duty even if no RetireBrowser
        //◆               succeeded. Apply the cut and token only to the wait.
        //◆ BoundInference:
        //◆   From:       Retired
        //◆   Warrants:   The activity actually joined and every profile attempt settled. Retained describes passive
        //◆               residue.
        //◆   LeavesOpen: Whether a retained leaf is absent.
        //◆ Duty:
        //◆   Actor:      Process root
        //◆   Do:         Keep the host alive while cleanup is Owed. Report a settled retained leaf and its reason
        //◆               before exit.
        BrowserRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
