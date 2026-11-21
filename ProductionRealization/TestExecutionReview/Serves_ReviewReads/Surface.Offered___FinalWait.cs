//◆ Scope: Wait for explicit executions under one original budget without starting recovery or evidence work.
using System.Threading;
namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IFinalWait
    {
        //◆ BoundInference:
        //◆   From:       Exit 0.
        //◆   Warrants:   Every selected execution has verified local final review, or the selection was explicitly
        //◆               empty.
        //◆   LeavesOpen: Whether automation succeeded or all promised evidence is present.
        //◆ BoundInference:
        //◆   From:       Exit 1.
        //◆   Warrants:   At least one execution has terminal finalization failure.
        //◆ BoundInference:
        //◆   From:       Exit 2.
        //◆   Warrants:   Selection, discovery or report failed.
        //◆ BoundInference:
        //◆   From:       Exit 3.
        //◆   Warrants:   The deadline or cancellation left the selection unresolved. A zero-budget nonempty selection
        //◆               is unresolved.
        //◆ Invariant:    Mixed selection uses precedence 2, 1, 3, 0. Expiry leaves automation outcome and pending work
        //◆               intact.
        //◆ Duty:
        //◆   When:       A review's fault is Incomplete, with or without an overview.
        //◆   Actor:      Final wait.
        //◆   Do:         Re-read under the original cut. If it never becomes readable, return unresolved, not a report
        //◆               failure. Other failed or partial reviews, including complete-frame damage, remain failures.
        //◆ Invariant:    Each non-lapsed read replaces the reported readiness. An incomplete read can therefore
        //◆               replace an earlier Running observation with Unavailable (Incomplete), without ending the wait.
        FinalWaitAnswer Wait(FinalWaitRequest request, CancellationToken cancellation);
    }
}
