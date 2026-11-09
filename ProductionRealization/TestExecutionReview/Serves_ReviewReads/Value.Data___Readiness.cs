//◆ Scope: Readiness from recorded source, terminal, work and publication facts, separate from runner verdict.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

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
            //◆ BoundInference:
            //◆   From:       ReadRoot.
            //◆   Warrants:   This is the canonical physical root that served the read. The binding retains the original
            //◆               root authenticated by the Record head. For a portable copy read away from its origin, a
            //◆               missing local publication fact leaves acceptance unknown. A null ReadRoot does not
            //◆               establish that the source was read away from its origin.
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
