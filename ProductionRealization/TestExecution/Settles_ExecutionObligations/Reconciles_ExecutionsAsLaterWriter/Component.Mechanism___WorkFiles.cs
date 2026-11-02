//◆ Publish verified same-volume output and observe eligible input deletion or configured source copy.
//◆ Best-known arts: no-replace publication; exact content binding; crash-consistent reclamation.
//◇ Minimal sufficiency: direct files; no database, deletion ledger or same-root source copy.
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
    internal sealed class WorkFiles : IWorkFiles
    {
        internal WorkFiles(StorageRoot root, TimeProvider time)
        { throw new System.NotImplementedException(); }
        public OutputPublicationAnswer PublishNoReplace(ActivationSnapshot activation, VideoJob job, string attemptId,
            VerifiedVideoCandidate verifiedScratch, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public InputAbsence RemoveCompletedInput(ActivationSnapshot activation, FrameReference frame,
            JobProgress acceptedCompletion, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public PublicationFact PublishSources(ActivationSnapshot activation,
            RecordPrefix commands,
            RecordPrefix evidence,
            PublicationScope scope, string destination, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
    }
}
