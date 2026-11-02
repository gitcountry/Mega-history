//◆ Publish verified output without replacement and observe safe actual frame deletion or destination copy.
//◆ Best-known arts: verify before publication; same-volume no-replace; commit before reclamation.
//◇ Minimal sufficiency: ordinary named files and one staged copy replace a publication store or deletion ledger.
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
        PublicationFact PublishSources(ActivationSnapshot activation, RecordPrefix commands, RecordPrefix evidence,
            PublicationScope scope, string destination, MonotonicCut cut, CancellationToken cancellation);
    }
}
