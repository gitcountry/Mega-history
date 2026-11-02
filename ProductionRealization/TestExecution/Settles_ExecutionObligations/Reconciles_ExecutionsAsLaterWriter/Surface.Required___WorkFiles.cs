//◆ Publish verified output and a staged execution namespace without replacement, and observe safe deletion.
//◆ Best-known arts: verify before publication; same-volume no-replace; staged directory transaction.
//◇ Minimal sufficiency: ordinary named files and one owned stage replace a publication store or ledger.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal interface IWorkFiles
    {
        //◆ AlreadyPresent is not verified; resume the same native verify-existing course, never overwrite or re-encode.
        OutputPublicationAnswer PublishNoReplace(ActivationSnapshot activation, VideoJob job, string attemptId,
            VerifiedVideoCandidate verifiedScratch, MonotonicCut cut, CancellationToken cancellation);
        InputAbsence RemoveCompletedInput(ActivationSnapshot activation, FrameReference frame,
            JobProgress acceptedCompletion, MonotonicCut cut, CancellationToken cancellation);
        //◆ Copy one accepted Jpeg or Mp4 qualified payload into this execution's stage and verify the copy
        //◆  against the artifact's own accepted Length and SHA-256 while streaming it.
        //◆ Published means that exact byte binding now stands in the stage; it is no publication claim.
        //◆ Only an admitted qualification rule is copied, so a temporary frame or an unqualified still is
        //◆  Refused rather than published as a qualified payload.
        OutputPublicationAnswer CopyRetainedArtifact(ActivationSnapshot activation, QualifiedArtifact artifact,
            StorageRoot stage, MonotonicCut cut, CancellationToken cancellation);
        //◆ Make the whole filled stage visible at once as the execution's namespace under destination, by one
        //◆  same-volume no-replace directory rename. Nothing is overwritten, merged or repaired in place.
        //◆ AlreadyPresent is an existing namespace and is NOT verified: only the caller may compare the raw
        //◆  prefix pair and every required payload binding before it claims a configured publication.
        OutputPublicationAnswer PublishStagedNamespace(ActivationSnapshot activation, StorageRoot stage,
            string destination, MonotonicCut cut, CancellationToken cancellation);
        //◆ Remove this execution's own exact stage so a failed source or payload copy can be retried.
        //◆ Absent is the observed gone stage, Observed means it remains, Unavailable means unestablished: a
        //◆  refused request, an ended cut, a stage still being written, or an indeterminate removal.
        Disposition RemovePublicationStage(ActivationSnapshot activation, StorageRoot stage, string destination,
            MonotonicCut cut, CancellationToken cancellation);
    }
}
