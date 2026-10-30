// ◆ Readiness derived from owners' durable facts; no view store.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    // [Constraint] ActivationAbsent: an indexed invocation whose history reads Absent; unresolved, because its startup
    //   may still freeze (or never will), so it is never terminal. FinalizationFailed: the publication owner recorded a
    //   PublicationFailure; finalization, never the test result.
    // [Constraint] NotIndexed: produced only by the final wait, for a selected binding that a complete clean catalog
    //   traversal (TraversalComplete) did not list; it maps to exit 2.
    //   Locate, Review and ReadinessRules never produce it. It rests on one traversal at wait time: an activation
    //   indexed during that traversal can read NotIndexed.
    public enum ReadinessKind { Running, TerminalPendingWork, Published, FinalizationFailed, ActivationAbsent, Unavailable, NotIndexed }

    // [Constraint] why a readiness is Unavailable. ReadFailed: a read failed or expired. ExpectedRecordMissing: a
    //   surviving reference pins exactly the record that is absent (O88): a frozen activation pins the history only
    //   (never the evidence inventory: a host can die after the freeze and before StartCapture), a sealed entry pins
    //   its payload, and a publication record pins its source manifest and so the inventory. AcceptanceUnknown: a
    //   terminal exists and the inventory is absent with no inventory-specific reference (no publication record), so
    //   whether evidence or a handoff was ever accepted is unknown; neither never accepted nor lost is claimed.
    // [Constraint] Changing: a write of that record in this process is still acting (ER ReadExecution), never evidence
    //   of Running. IncompatibleFormat/Corrupt: typed refusals of a damaged or old-format record;
    //   PublicationIncomplete: an observed incomplete publication (a read result, not a durable finalization outcome);
    //   PolicyResolutionFailed: the frozen policy could not be resolved.
    public enum ReadinessUnavailable { None, ReadFailed, Changing, ExpectedRecordMissing, IncompatibleFormat, Corrupt, PublicationIncomplete, AcceptanceUnknown, PolicyResolutionFailed }

    public sealed class PendingJob
    {
        public PendingJob(JobRef job, PendingReason reason) { Job = job; Reason = reason; }
        public JobRef Job { get; }
        public PendingReason Reason { get; }
    }
    public enum PendingWorkReason { HandoffNotBound, JobsPending, SealOwed, PublishOwed }

    public sealed class Readiness
    {
        public Readiness(ReadinessKind kind, ImmutableArray<PendingWorkReason> pending, ImmutableArray<PendingJob> pendingJobs, Mega.TestExecutionReview.Publishes_SealedReviewBundles.PublicationFailure failure, ReadinessUnavailable unavailable, string unavailableWhat)
        { Kind = kind; Pending = pending; PendingJobs = pendingJobs; Failure = failure; Unavailable = unavailable; UnavailableWhat = unavailableWhat; }
        public ReadinessKind Kind { get; }
        public ImmutableArray<PendingWorkReason> Pending { get; }
        // [Constraint] each pending job with its own reason (one CpuBusy and one DiskInsufficient both show).
        public ImmutableArray<PendingJob> PendingJobs { get; }
        public Mega.TestExecutionReview.Publishes_SealedReviewBundles.PublicationFailure Failure { get; }
        public ReadinessUnavailable Unavailable { get; }
        public string UnavailableWhat { get; }
    }
}
