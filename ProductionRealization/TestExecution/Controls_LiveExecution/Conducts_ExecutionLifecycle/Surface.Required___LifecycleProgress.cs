//◆ Continue this execution's own autonomous work: live evidence drain, then entered foreground ending.
//◆ Best-known arts: owner-driven completion; explicit lifetime; stop independent from native waits.
//◇ Minimal sufficiency: one owned activity replaces a persistent service, queue or periodic probe framework.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal interface ILifecycleAdvance
    {
        //◆ One autonomous pass. It covers the live phase too, where the only work is the optional session
        //◆  diagnostics pull, so a live pass that found nothing reports no progress and NEVER reports release.
        LifecycleAdvanceAnswer AdvanceLifecycle();
    }

    internal interface ILifecycleProgress
    {
        //◆ Nonblocking; the deadline and stop callback never wait for this activity or its collaborator I/O.
        void RequestAdvance(ILifecycleAdvance owner);
        RunRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
