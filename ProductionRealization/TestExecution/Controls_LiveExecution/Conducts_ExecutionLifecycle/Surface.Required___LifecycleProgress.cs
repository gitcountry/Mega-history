//◆ Scope: Continues the execution's live evidence drain and foreground ending.
//◆ Best-known arts: owner-driven completion; explicit lifetime; stop independent from native waits.
//◇ Minimal sufficiency: one owned activity replaces a persistent service, queue or periodic probe framework.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal interface ILifecycleAdvance
    {
        //◆ BoundInference:
        //◆   From:       A live autonomous pass.
        //◆   Warrants:   New diagnostic acknowledgement can report progress. A live pass does not report foreground
        //◆               release.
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
