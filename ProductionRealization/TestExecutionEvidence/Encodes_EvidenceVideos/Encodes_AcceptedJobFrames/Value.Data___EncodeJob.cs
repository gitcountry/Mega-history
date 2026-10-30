// ◆ One accepted job as EncodingAttempt hands it to the encoder: its binding, exact job, accepted windows, frozen
//   specification and capture terms, and its scratch locator.
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal sealed class EncodeJob
    {
        internal EncodeJob(ExecutionBinding binding, JobRef job, ImmutableArray<JobWindow> windows, VideoSpecification specification, CaptureTerms capture, string scratchLocator) { Binding = binding; Job = job; Windows = windows; Specification = specification; Capture = capture; ScratchLocator = scratchLocator; }
        // [Constraint] ProcessVideoRequest.Grant.Binding copied unchanged by EncodingAttempt; the encoder uses it only
        //   for ReadPayload of this job's frame references. Its ExecutionId must equal the job's and every frame
        //   item's, otherwise nothing is read. A session belongs to this exact binding and job: another binding or
        //   attempt never inherits its acting call or late completion because the job id matches.
        internal ExecutionBinding Binding { get; }
        internal JobRef Job { get; }
        // [Constraint] the job's accepted windows unchanged and in their accepted order (From, To, Clamped, frames
        //   with their occurrences and Missing extents), from the JobSummary. The encoder represents them as
        //   EncodeTimeline.Represented states (REQ-027 actual elapsed duration, nothing fabricated) and discloses held
        //   frames, gaps, missing extents and boundaries as FrameDisclosure decides. Bytes are read through
        //   Maintains_EvidenceInventory's ReadPayload as the slices need them; the job holds references only.
        internal ImmutableArray<JobWindow> Windows { get; }
        internal VideoSpecification Specification { get; }
        // [Constraint] the accepted job's frozen CaptureTerms, copied by EncodingAttempt from the policy the job was
        //   accepted under: each frame item must be at most MaxJpegBytes and decode to at most FrameWidth x
        //   FrameHeight, both checked before any decoded image is allocated.
        internal CaptureTerms Capture { get; }
        internal string ScratchLocator { get; }
    }
}
