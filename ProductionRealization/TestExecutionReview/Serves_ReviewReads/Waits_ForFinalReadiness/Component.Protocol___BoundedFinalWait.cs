//◆ Observe selected execution readiness under one original final-wait cut.
//◆ Best-known arts: bounded polling; explicit result classification.
//◇ Minimal sufficiency: reads never initiate encoding, recovery or publication.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    internal sealed class BoundedFinalWait : IFinalWait, IReviewRetirement
    {
        public BoundedFinalWait(IReviewRead review, IPollPause pause, TimeProvider time)
        { throw new NotImplementedException(); }
        public FinalWaitAnswer Wait(FinalWaitRequest request, CancellationToken cancellation)
        { throw new NotImplementedException(); }
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new NotImplementedException(); }
    }
}
