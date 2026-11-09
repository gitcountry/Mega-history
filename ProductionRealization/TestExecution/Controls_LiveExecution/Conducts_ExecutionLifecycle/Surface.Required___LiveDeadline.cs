//◆ Scope:        Owns the original deadline callback, nonblocking stop and bounded retirement.
//◆ Best-known arts: explicit lifetime; monotonic time; stop distinct from join.
//◇ Minimal sufficiency: one actual callback owner replaces restamped deadlines or a scheduler service.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;


namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal interface ILiveDeadline
    {
        void Arm(MonotonicCut executionCut, Action onLapse);
        void RequestStop();
        RunRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
