// ◆ The bounded pause between final-wait rounds, received by BoundedFinalWait from this unit's composition.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    internal interface IPollPause
    {
        // [Constraint] returns once the interval, or the cut's smaller remainder, has elapsed on the supplied clock, the
        //   cut has lapsed or the caller withdrew, whichever comes first; it decides nothing and never extends the cut,
        //   and the caller checks elapsed time again before its next read.
        void Pause(MonotonicCut cut, TimeSpan interval, CancellationToken cancellation);
    }
}
