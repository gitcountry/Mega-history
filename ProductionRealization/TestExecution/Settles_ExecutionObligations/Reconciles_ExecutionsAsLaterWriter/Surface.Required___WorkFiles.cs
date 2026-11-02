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
        //◆ This execution's own absolute scratch locator for that exact job attempt, under the same owned root
        //◆  the publication accepts, so the no-replace publication of it is one same-volume rename.
        //◆ Only the locator's parent folder is created, under the original cut. The locator's own name is left
        //◆  free: nothing is created, truncated, opened or reserved there, and no scratch is catalogued.
        //◆ Null establishes no scratch: an incomplete or uncontained request, another storage root, an owned
        //◆  root that is not there, an ended cut, or a parent folder that could not be created.
        //◆ The same binding, job and attempt always name the same locator, so a retained native attempt
        //◆  resumes onto the one file it already holds instead of a second one.
        string VideoScratch(ActivationSnapshot activation, VideoJob job, string attemptId, MonotonicCut cut,
            CancellationToken cancellation);
        //◆ AlreadyPresent is not verified; resume the same native verify-existing course, never overwrite or re-encode.
        OutputPublicationAnswer PublishNoReplace(ActivationSnapshot activation, VideoJob job, string attemptId,
            VerifiedVideoCandidate verifiedScratch, MonotonicCut cut, CancellationToken cancellation);
        InputAbsence RemoveCompletedInput(ActivationSnapshot activation, FrameReference frame,
            JobProgress acceptedCompletion, MonotonicCut cut, CancellationToken cancellation);
        //◆ The absolute path of one frame candidate beneath that same execution's own folder, named only.
        //◆ Null names no contained candidate: an incomplete reference, a relative path that is not one
        //◆  ordinary contained file, an escaping path, or another storage root than the owned one.
        //◆ Nothing is observed, opened or read, and no producer binding is authenticated: whether those bytes
        //◆  are the represented candidate is the qualification's own fact.
        string CandidateLocator(ActivationSnapshot activation, FrameReference frame);
        //◆ Copy one accepted Jpeg or Mp4 qualified payload into this execution's stage and verify the copy
        //◆  against the artifact's own accepted Length and SHA-256 while streaming it.
        //◆ Published means that exact byte binding now stands in the stage; it is no publication claim.
        //◆ A stage is a physical storage ROOT, so the payload is placed at this execution's own directory
        //◆  within it and then at the artifact's recorded relative path — the same addressing the record's own
        //◆  stable prefix copy uses, so one execution-relative meaning holds across everything staged.
        //◇ Composed budget: a staged payload path carries this execution's 64-character id twice, once in the
        //◇ stage name and once as the execution directory inside it, so it adds 215 characters to the
        //◇ configured destination. A destination of at most 44 characters is therefore served. That is an
        //◇ explicit supported profile under the ordinary platform limit, not a universal path claim.
        //◆ Only an admitted qualification rule is copied, so a temporary frame or an unqualified still is
        //◆  Refused rather than published as a qualified payload.
        OutputPublicationAnswer CopyRetainedArtifact(ActivationSnapshot activation, QualifiedArtifact artifact,
            StorageRoot stage, MonotonicCut cut, CancellationToken cancellation);
        //◆ This execution's own stage root under destination, exactly as this unit names it, so the caller
        //◆  copies into and removes the one stage the staged publication will actually accept.
        //◆ Null means no stage can be named for the request: an incomplete request, an uncontained execution
        //◆  name, or a destination that is not a rooted path. It creates nothing and observes nothing.
        StorageRoot PublicationStage(ActivationSnapshot activation, string destination);
        //◆ Make the filled stage's own EXECUTION DIRECTORY visible at once as that execution's namespace under
        //◆  destination, by one same-volume no-replace directory rename. The outer stage root is not what is
        //◆  published; it is emptied by this and removed by RemovePublicationStage, which never touches a
        //◆  published namespace. Nothing is overwritten, merged or repaired in place.
        //◆ So the namespace holds this execution's streams and payloads at their own execution-relative paths,
        //◆  with no second execution segment inside it: a receiving reader binds the DESTINATION as its
        //◆  physical read root and its own original binding supplies the execution.
        //◆ AlreadyPresent is an existing namespace and is NOT verified: only the caller may compare the raw
        //◆  prefix pair and every required payload binding before it claims a configured publication.
        OutputPublicationAnswer PublishStagedNamespace(ActivationSnapshot activation, StorageRoot stage,
            string destination, MonotonicCut cut, CancellationToken cancellation);
        //◆ Observe, WITHOUT WRITING, whether one already-published payload in this execution's namespace is
        //◆  exactly the accepted bytes its own recorded artifact names, by that artifact's own Length and
        //◆  SHA-256. Its only purpose is to let a caller whose rename acknowledgement was lost establish that
        //◆  the namespace standing there is its own finished work.
        //◆ Observed is exactly those bytes; Absent is definitely not them or not there; Unavailable could not
        //◆  be established. The destination is the configured PARENT, as every published path here is.
        //◇ It creates nothing, writes nothing, removes nothing and enumerates nothing: it reads the ONE path
        //◇ that artifact names, so it can never fill a missing payload or repair a differing one.
        Disposition VerifyPublishedPayload(ActivationSnapshot activation, QualifiedArtifact artifact,
            string destination, MonotonicCut cut, CancellationToken cancellation);
        //◆ Remove this execution's own exact stage so a failed source or payload copy can be retried, and the
        //◆  emptied shell a publication leaves behind. The CALLER owns that removal: a publication renames the
        //◆  execution directory out of the stage and reports only what it renamed, never the shell's fate.
        //◆ Absent is the observed gone stage, Observed means it remains, Unavailable means unestablished: a
        //◆  refused request, an ended cut, a stage still being written, or an indeterminate removal.
        Disposition RemovePublicationStage(ActivationSnapshot activation, StorageRoot stage, string destination,
            MonotonicCut cut, CancellationToken cancellation);
    }
}
