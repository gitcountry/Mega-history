//◆ A scoped scratch or already-published file for one exact execution, job and native attempt.
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Scratch names a file the encoder itself wrote under the configured scratch root; PublishedOutput names
    //◆  an already published output under the execution's own folder. Location decides how Locator is read.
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
        //◆ Two representations, one per Location, each matching the producer that actually supplies it:
        //◆  - Scratch: an ABSOLUTE path, strictly under the configured scratch root. Its producer is the accepted
        //◆    job's own retained EncodeJob.ScratchLocator; a retry selects that same path and never a new one.
        //◆  - PublishedOutput: an EXECUTION-RELATIVE path, as VideoVerificationRequest.OutputRelativePath already
        //◆    declares it. It is resolved only under the configured source root and that execution's own
        //◆    lowercased folder. Absolute, drive-relative, rooted-relative, stream and traversal forms are
        //◆    refused, and the process current directory is never consulted, so no locator escapes its execution.
        //◆ Naming the job and attempt fixes which retained verification this target owns. It does not assert,
        //◆  and the encoder does not check, that the named file was historically produced by them: selecting the
        //◆  right candidate belongs to the accepted job's protocol and its publication or recovery owner.
        internal string Locator { get; }
    }
}
