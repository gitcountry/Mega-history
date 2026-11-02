//◆ Readiness from recorded source standing, terminal, work and publication; never an external runner verdict.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public enum ReadinessKind { Running, TerminalPendingWork, Published, FinalizationFailed, ActivationAbsent, Unavailable, NotLocated }
    public enum ReadinessUnavailable { None, ReadFailed, Changing, ExpectedRecordMissing, Corrupt, Incomplete, AcceptanceUnknown, PolicyResolutionFailed }
    public enum PendingWorkReason { HandoffOwed, CaptureOwed, JobsPending, CleanupOwed, FinalizeOwed, PublishOwed }

    public sealed class PendingJob
    {
        public PendingJob(
            string jobId,
            JobStanding standing,
            string reason)
        {
            JobId = jobId;
            Standing = standing;
            Reason = reason;
        }
        public string JobId { get; }
        public JobStanding Standing { get; }
        public string Reason { get; }
    }
    public sealed class ReadinessFacts
    {
        public ReadinessFacts(
            RecordReadStatus commandsStatus,
            RecordFault commandsFault,
            RecordReadStatus evidenceStatus,
            RecordFault evidenceFault,
            ActivationSnapshot activation,
            TerminalSnapshot terminal,
            HandoffFact handoff,
            CaptureClosure captureClosed,
            ImmutableArray<PendingJob> pendingJobs,
            CompletenessAssessment completeness,
            FinalizedFact finalized,
            PublicationFact localPublication,
            PublicationFact configuredPublication,
            ObservedEffect cleanup,
            //◆ The canonical physical root this read was actually served from, which is NOT provenance: the
            //◆  binding inside these facts carries the original persisted root the record's own head frame
            //◆  authenticates against. The two differ exactly when this is a portable copy being read without
            //◆  its origin, which is the one situation where a missing publication fact is unknown rather than
            //◆  owed. Null leaves every answer exactly as it was.
            StorageRoot readRoot = null)
        {
            CommandsStatus = commandsStatus;
            CommandsFault = commandsFault;
            EvidenceStatus = evidenceStatus;
            EvidenceFault = evidenceFault;
            Activation = activation;
            Terminal = terminal;
            Handoff = handoff;
            CaptureClosed = captureClosed;
            PendingJobs = pendingJobs;
            Completeness = completeness;
            Finalized = finalized;
            LocalPublication = localPublication;
            ConfiguredPublication = configuredPublication;
            Cleanup = cleanup;
            ReadRoot = readRoot;
        }
        public RecordReadStatus CommandsStatus { get; }
        public RecordFault CommandsFault { get; }
        public RecordReadStatus EvidenceStatus { get; }
        public RecordFault EvidenceFault { get; }
        public ActivationSnapshot Activation { get; }
        public TerminalSnapshot Terminal { get; }
        public HandoffFact Handoff { get; }
        public CaptureClosure CaptureClosed { get; }
        public ImmutableArray<PendingJob> PendingJobs { get; }
        public CompletenessAssessment Completeness { get; }
        public FinalizedFact Finalized { get; }
        public PublicationFact LocalPublication { get; }
        public PublicationFact ConfiguredPublication { get; }
        public ObservedEffect Cleanup { get; }
        public StorageRoot ReadRoot { get; }
    }
    public sealed class Readiness
    {
        public Readiness(
            ReadinessKind kind,
            ImmutableArray<PendingWorkReason> pending,
            ImmutableArray<PendingJob> pendingJobs,
            ReadinessUnavailable unavailable,
            string reason,
            CompletenessAssessment completeness)
        {
            Kind = kind;
            Pending = pending;
            PendingJobs = pendingJobs;
            Unavailable = unavailable;
            Reason = reason;
            Completeness = completeness;
        }
        public ReadinessKind Kind { get; }
        public ImmutableArray<PendingWorkReason> Pending { get; }
        public ImmutableArray<PendingJob> PendingJobs { get; }
        public ReadinessUnavailable Unavailable { get; }
        public string Reason { get; }
        public CompletenessAssessment Completeness { get; }
    }
}
