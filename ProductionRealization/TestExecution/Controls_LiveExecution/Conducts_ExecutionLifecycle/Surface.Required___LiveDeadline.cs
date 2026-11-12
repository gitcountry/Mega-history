//◆ Scope: Owns the original deadline callback, nonblocking stop and bounded retirement.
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
