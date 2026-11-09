//◆ Scope:        Close review admission and observe actual reader and payload activity retirement.
//◆ Best-known arts: owned resources; explicit shutdown.
//◇ Minimal sufficiency: one retirement covers the existing read owners, not a background monitor.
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
        //◆ Meaning:
        //◆   From:       Retired.
        //◆   Warrants:   The native readers and callbacks actually joined.
        ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
