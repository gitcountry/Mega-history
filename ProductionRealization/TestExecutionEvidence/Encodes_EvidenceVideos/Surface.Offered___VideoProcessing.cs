// ◆ One exact accepted job's processing attempt.
using System.Threading;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public interface IVideoProcessing
    {
        // [Constraint] ProcessVideo [REQ-028, REQ-007, REQ-017]: Encode one accepted job into this box's scratch under
        //   resource admission, decode it back to bind length and digest, and hand the candidate to
        //   Maintains_EvidenceInventory's acceptance; scarcity stays Pending and accepted work is never dropped.
        VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation);
    }
}
