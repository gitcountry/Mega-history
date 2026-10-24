// ◆ Verified portable copy of the sealed source with its one review foundation.
using System.Threading;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles
{
    public interface IReviewPublication
    {
        // [Constraint] PublishReview [REQ-043, REQ-044, REQ-038]: Stage, verify by length and digest against the sealed
        //   manifest, and rename into the execution-unique namespace with the derived foundation; idempotent; staging
        //   never masquerades as finalized; never changes the outcome.
        PublicationResult PublishReview(PublishRequest request, CancellationToken cancellation);
    }
}
