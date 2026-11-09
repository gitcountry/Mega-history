//◆ Scope:        Own the final wait's bounded pause activity and its join.
//◆ Best-known arts: cooperative cancellation; owned activity.
//◇ Minimal sufficiency: one supplied-clock pause is sufficient; no scheduler or recurring watcher.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    public interface IPollPause
    {
        bool Pause(TimeSpan poll, MonotonicCut cut, CancellationToken cancellation);
        ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
