//◆ Scope: Encode and verify one ordinary selected frame set without a record or catalog capability.
//◆ Best-known arts: interface segregation; exact content binding; owned asynchronous native lifetime.
//◇ Minimal sufficiency: one actual attempt slot replaces retained-job registries and estimated managed-memory gates.
using System.Threading;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public interface IVideoProcessing
    {
        //◆ BoundInference:
        //◆   From:       Verified from ProcessVideo or VerifyExisting.
        //◆   Warrants:   A verified candidate. This answer records no publication or durable completion and authorizes
        //◆               no accepted-input deletion.
        //◆ Duty:
        //◆   When:       Before reclaiming accepted inputs.
        //◆   Actor:      The accepting worker.
        //◆   Do:         Publish without replacement and commit Completed before deleting accepted inputs.
        //◆ BoundInference:
        //◆   From:       Pending from processing.
        //◆   Warrants:   Deferred or unsettled work. Its reason and scratch outcome identify what remains owed.
        //◆ BoundInference:
        //◆   From:       A definite contradiction in the accepted bytes.
        //◆   Warrants:   Irrecoverable.
        //◆ Invariant:    One attempt acts at a time. A matching execution, activation, job and attempt resumes its
        //◆               retained inputs and scratch locator. Other work waits while the attempt acts.
        //◆ Precondition: Fresh measured machine observations are judged against this execution's own frozen admission
        //◆               terms. Absent terms remain unknown.
        VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation);
        //◆ Scope:
        //◆   Covers:     Verification of already-published output after publication and before a possible Completed
        //◆               record.
        //◆   Excludes:   Encoding, overwriting the file, inferring a saved digest and requiring reclaimed inputs.
        //◆ Duty:
        //◆   Actor:      The accepting, publication or recovery caller.
        //◆   Do:         Select the exact accepted job and attempt's published candidate. Reuse its execution-relative
        //◆               path and frozen byte limit on retry.
        //◆ Invariant:    A retained verification uses its original windows, path and byte limit. An admitted retry
        //◆               with a different path or byte limit is refused without dropping that verification.
        //◆ Meaning:
        //◆   From:       A verification of the execution-relative path.
        //◆   Warrants:   The offered verification reads the named bytes and reports the resulting candidate facts.
        //◆   LeavesOpen: Whether a particular producer wrote those bytes.
        VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request, CancellationToken cancellation);
    }
}
