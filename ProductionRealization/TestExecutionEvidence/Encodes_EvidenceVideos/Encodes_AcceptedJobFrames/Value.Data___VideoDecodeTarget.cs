//◆ Scope: A scoped scratch or already-published file for one exact execution, job and native attempt.
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Invariant:    Location selects scratch owned by the encoder or published output under the execution's own
    //◆               directory.
    internal enum VideoFileLocation { Scratch, PublishedOutput }

    internal sealed class VideoDecodeTarget
    {
        internal VideoDecodeTarget(ExecutionBinding binding, string jobId, string attemptId,
            VideoFileLocation location, string locator)
        { Binding = binding; JobId = jobId; AttemptId = attemptId; Location = location; Locator = locator; }
        internal ExecutionBinding Binding { get; }
        internal string JobId { get; }
        internal string AttemptId { get; }
        internal VideoFileLocation Location { get; }
        //◆ BoundInference:
        //◆   From:       A Scratch locator.
        //◆   Warrants:   An absolute path strictly below the scratch root, taken from the accepted job's retained
        //◆               EncodeJob.ScratchLocator and reused on retry.
        //◆ BoundInference:
        //◆   From:       A PublishedOutput locator.
        //◆   Warrants:   The required form is relative to the lowercased execution folder under the configured root.
        //◆               Absolute, drive-relative, rooted-relative, stream and traversal forms are refused.
        //◆               The process current directory is never used to resolve this locator.
        //◆ BoundInference:
        //◆   From:       The job and attempt named in the target.
        //◆   Warrants:   Identity of the retained verification.
        //◆   LeavesOpen: Who originally produced the named bytes.
        internal string Locator { get; }
    }
}
