// ◆ Verified portable copy of the sealed source with its one review foundation.
using System.Threading;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles
{
    public interface IReviewPublication
    {
        // [Constraint] PublishReview [REQ-043, REQ-044, REQ-038]: Stage, verify by length and digest against the sealed
        //   manifest, and rename into the execution-unique namespace with the derived foundation; stream the complete
        //   qualified EI source through bounded rows into owned staging, never a whole foundation graph. Idempotent;
        //   staging never masquerades as finalized; never changes the outcome or replaces the sealed source pin.
        //   SRB globally orders the timeline by ascending command Admission.Revision and lifecycle Revision; equal keys
        //   keep commands first and each input's stable order. Unsorted legacy input requires bounded processing,
        //   additional passes or owned staging; EI source order and original source digests remain unchanged.
        PublicationResult PublishReview(PublishRequest request, CancellationToken cancellation);
    }
}
