//◆ Locate execution occurrences from their validated activation and ordinary execution folders.
//◆ Best-known arts: bounded keyset pagination; read-only observation.
//◇ Minimal sufficiency: no catalogue, cursor registry or test-name substitution across runs.
using System.Threading;
namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface ILocateExecutions
    {
        //◆ Clean observed traversal is not a snapshot; new folders behind After may be missed and unreadable folders
        //◆ disclose Partial.
        //◆ Valid no-Activation headers match exact execution selection only and do not poison clean traversal.
        LocateAnswer LocateExecutions(LocateRequest request, CancellationToken cancellation);
    }
}
