//◆ Close review admission and observe actual reader and payload activity retirement.
//◆ Best-known arts: owned resources; explicit shutdown.
//◇ Minimal sufficiency: one retirement covers the existing read owners, not a background monitor.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IReviewRetirement
    {
        //◆ Close admission even after the caller cut ends; Retired requires actual native readers and callbacks joined.
        ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
