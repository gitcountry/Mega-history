//◆ Scope:        A scoped scratch or already-published file for one exact execution, job and native attempt.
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
        //◆ Meaning:
        //◆   From:       A Scratch locator.
        //◆   Warrants:   An absolute path strictly below the scratch root, taken from the accepted job's retained
        //◆               EncodeJob.ScratchLocator and reused on retry.

        //◆ Meaning:
        //◆   From:       A PublishedOutput locator.
        //◆   Warrants:   An execution-relative path under the configured source root and the lowercased execution
        //◆               folder.
        //◆   Excludes:   Absolute, drive-relative, rooted-relative, stream and traversal forms, and resolution against
        //◆               the process current directory.

        //◆ Meaning:
        //◆   From:       The job and attempt named in the target.
        //◆   Warrants:   Identity of the retained verification.
        //◆   Excludes:   Historical authorship. The accepting protocol and publication or recovery owner select the
        //◆               right candidate.
        internal string Locator { get; }
    }
}
