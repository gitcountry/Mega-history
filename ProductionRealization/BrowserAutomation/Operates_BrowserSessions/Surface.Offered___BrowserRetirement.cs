// ◆ The live root's browser tail, separate from authored sessions and effects.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IBrowserRetirement
    {
        // [Constraint] Closes setup admission and requests retirement of all admitted browser duties, even when
        //   no RetireBrowser call succeeded. The cut/token bound only this wait. Retired requires actual activity
        //   join and settled profile attempts; Retained is passive disclosed residue, never established absence.
        //   The process root keeps the host alive while Owed and reports settled retained leaf/reason before exit.
        BrowserRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
