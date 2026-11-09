//◆ Scope: Locate execution occurrences from their validated activation and ordinary execution folders.
//◆ Best-known arts: bounded keyset pagination; read-only observation.
//◇ Minimal sufficiency: no catalogue, cursor registry or test-name substitution across runs.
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
        //◆   From:       A valid header with no activation.
        //◆   Warrants:   It matches exact execution selection only and preserves clean traversal.
        LocateAnswer LocateExecutions(LocateRequest request, CancellationToken cancellation);
    }
}
