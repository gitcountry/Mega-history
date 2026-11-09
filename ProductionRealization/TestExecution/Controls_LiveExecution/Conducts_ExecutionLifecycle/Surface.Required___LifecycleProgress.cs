//◆ Scope:        Continues the execution's live evidence drain and foreground ending.
//◆ Best-known arts: owner-driven completion; explicit lifetime; stop independent from native waits.
//◇ Minimal sufficiency: one owned activity replaces a persistent service, queue or periodic probe framework.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal interface ILifecycleAdvance
    {
        //◇ Meaning:
        //◇   From:       An autonomous pass during live execution.
        //◇   Warrants:   Progress only when the optional session diagnostics pull established something new.
        //◇   Excludes:   Foreground release.
        LifecycleAdvanceAnswer AdvanceLifecycle();
    }

    internal interface ILifecycleProgress
    {
        //◆ Duty:
        //◆   Actor:      Progress owner.
        //◆   Do:         Return from a request without waiting for the activity or its collaborator I/O, including from
        //◆               deadline and stop callbacks.
        void RequestAdvance(ILifecycleAdvance owner);
        RunRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
