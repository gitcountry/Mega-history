//◆ Scope: Publish verified output and a staged namespace without replacement, and observe safe deletion.
//◆ Best-known arts: verify before publication; same-volume no-replace; staged directory transaction.
//◇ Minimal sufficiency: ordinary named files and one owned stage replace a publication store or ledger.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal interface IWorkFiles
    {
        //◆ Duty:
        //◆   Actor:      WorkFiles.
        //◆   Do:         Name the same absolute scratch for the binding, job and attempt beneath the root accepted
        //◆               by PublishNoReplace, enabling a same-volume rename. Create only its parent. The encoder
        //◆               owns creating and writing the file.
        //◆ BoundInference:
        //◆   From:       A null scratch result.
        //◆   Warrants:   No locator was established.
        //◆   LeavesOpen: Whether an owned native file still stands.
        string VideoScratch(ActivationSnapshot activation, VideoJob job, string attemptId, MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      The recovery caller.
        //◆   Do:         On AlreadyPresent, verify the returned exact path in the same native course. Never overwrite
        //◆               or re-encode.
        OutputPublicationAnswer PublishNoReplace(ActivationSnapshot activation, VideoJob job, string attemptId,
            VerifiedVideoCandidate verifiedScratch, MonotonicCut cut, CancellationToken cancellation);
        InputAbsence RemoveCompletedInput(ActivationSnapshot activation, FrameReference frame,
            JobProgress acceptedCompletion, MonotonicCut cut, CancellationToken cancellation);
        //◆ Scope:
        //◆   Covers:     A contained candidate path for this execution.
        //◆   Excludes:   File reads, observations or producer binding checks.
        string CandidateLocator(ActivationSnapshot activation, FrameReference frame);
        //◆ Precondition: The configured destination is at most 44 characters.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Serve that configured path profile.
        //◇   Because:    The 64-character execution ID occurs twice, adding 215 characters under the ordinary platform
        //◇               bound.
        //◆ Duty:
        //◆   Actor:      WorkFiles.
        //◆   Do:         Stream a payload under its admitted Jpeg or Mp4 rule, placing it under the stage's execution
        //◆               directory at its recorded relative path. Validate its accepted length and SHA-256.
        //◆ BoundInference:
        //◆   From:       Published from the copy.
        //◆   Warrants:   The exact accepted binding stands in the stage.
        //◆   LeavesOpen: Whether the configured namespace was published.
        OutputPublicationAnswer CopyRetainedArtifact(ActivationSnapshot activation, QualifiedArtifact artifact,
            StorageRoot stage, MonotonicCut cut, CancellationToken cancellation);
        //◆ Scope:
        //◆   Covers:     Naming the execution's exact stage beneath destination.
        //◆   Excludes:   Creation or observation of that stage.
        StorageRoot PublicationStage(ActivationSnapshot activation, string destination);
        //◆ Duty:
        //◆   Actor:      WorkFiles.
        //◆   Do:         Rename the filled execution directory, under its validated sibling stage, to the destination
        //◆               namespace in one same-volume no-replace step. Leave the outer shell for removal.
        //◆ Duty:
        //◆   Actor:      The recovery caller.
        //◆   Do:         Bind the destination parent when reading. On AlreadyPresent, verify both raw prefixes and
        //◆               every required payload before claiming configured publication.
        OutputPublicationAnswer PublishStagedNamespace(ActivationSnapshot activation, StorageRoot stage,
            string destination, MonotonicCut cut, CancellationToken cancellation);
        //◆ BoundInference:
        //◆   From:       Observed, Absent or Unavailable from VerifyPublishedPayload.
        //◆   Warrants:   Observed establishes the exact accepted bytes. Absent establishes missing or different bytes.
        //◆               Unavailable leaves them unestablished. This verification does not create, write, enumerate or
        //◆               repair.
        Disposition VerifyPublishedPayload(ActivationSnapshot activation, QualifiedArtifact artifact,
            string destination, MonotonicCut cut, CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      The recovery caller.
        //◆   Do:         Remove only this execution's exact stage, including the shell after publication. Retain
        //◆               cleanup when the removal is unestablished.
        //◆ BoundInference:
        //◆   From:       Absent, Observed or Unavailable from stage removal.
        //◆   Warrants:   Absent establishes the stage is gone. Observed establishes it remains. Unavailable leaves that
        //◆               unestablished. This operation cannot remove the published namespace.
        Disposition RemovePublicationStage(ActivationSnapshot activation, StorageRoot stage, string destination,
            MonotonicCut cut, CancellationToken cancellation);
    }
}
