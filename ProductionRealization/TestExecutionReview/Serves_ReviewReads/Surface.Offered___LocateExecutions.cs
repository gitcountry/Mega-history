//◆ Scope: Locate execution occurrences from their validated activation and ordinary execution folders.
using System.Threading;
namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface ILocateExecutions
    {
        //◆ BoundInference:
        //◆   From:       A clean traversal.
        //◆   Warrants:   Only the observed traversal is clean. New folders behind After may be missed.
        //◆ BoundInference:
        //◆   From:       Unreadable folders.
        //◆   Warrants:   The traversal discloses Partial.
        //◆ BoundInference:
        //◆   From:       Partial with a continuation.
        //◆   Warrants:   A source or output allowance can end a clean traversal; Partial alone proves no source damage.
        //◆ BoundInference:
        //◆   From:       A valid header with no activation.
        //◆   Warrants:   It matches exact execution selection only and preserves clean traversal.
        LocateAnswer LocateExecutions(LocateRequest request, CancellationToken cancellation);
    }
}
