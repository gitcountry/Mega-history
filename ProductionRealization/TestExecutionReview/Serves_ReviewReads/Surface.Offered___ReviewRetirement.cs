//◆ Scope: Close review admission and observe actual reader and payload activity retirement.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IReviewRetirement
    {
        //◆ Duty:
        //◆   Actor:      The retirement owner.
        //◆   Do:         Close admission even after the caller's cut ends.
        //◆ BoundInference:
        //◆   From:       Retired.
        //◆   Warrants:   The native readers and callbacks actually joined.
        ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
