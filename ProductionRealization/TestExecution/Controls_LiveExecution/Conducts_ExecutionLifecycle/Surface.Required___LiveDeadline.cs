//◆ Own the one original deadline callback, its nonblocking stop and actual bounded retirement.
//◆ Best-known arts: explicit lifetime; monotonic time; stop distinct from join.
//◇ Minimal sufficiency: one actual callback owner replaces restamped deadlines or a scheduler service.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;


namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal interface ILiveDeadline
    {
        void Arm(MonotonicCut executionCut, Action onLapse);
        void RequestStop();
        RunRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
