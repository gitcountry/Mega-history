//◆ A scoped scratch or already-published file for one exact execution, job and native attempt.
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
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
        internal string Locator { get; }
    }
}
