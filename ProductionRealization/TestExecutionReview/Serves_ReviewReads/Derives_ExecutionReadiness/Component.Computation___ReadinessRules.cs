// ◆ Running, TerminalPendingWork (including zero jobs and before handoff), Published, FinalizationFailed,
//   ActivationAbsent (unresolved), or Unavailable with its reason (read failed, expected record missing, acceptance
//   unknown).
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    internal sealed class ReadinessRules : IReadinessRules
    {
        public Readiness Derive(ReadExecutionResult history, EvidenceAnswer evidence, PublicationAnswer publication)
        {
            if (history == null) throw new ArgumentNullException(nameof(history));
            if (evidence == null) throw new ArgumentNullException(nameof(evidence));
            if (publication == null) throw new ArgumentNullException(nameof(publication));

            // A found or failed publication outranks every other read: the bundle stays readable after its source is
            // gone, and a durable finalization failure is finalization only, never the test result.
            if (publication.Status == PublicationReadStatus.Found) return Settled(ReadinessKind.Published, null);
            if (publication.Status == PublicationReadStatus.Failed) return Settled(ReadinessKind.FinalizationFailed, publication.Failure);

            if (history.Status == ReadExecutionStatus.Absent) return Settled(ReadinessKind.ActivationAbsent, null);
            if (history.Status != ReadExecutionStatus.Found) return HistoryUnavailable(history);
            ExecutionSnapshot snapshot = history.Snapshot;
            if (snapshot == null) return Unavailable(ReadinessUnavailable.ReadFailed, "history read Found without a snapshot");
            if (snapshot.Terminal == null) return Settled(ReadinessKind.Running, null);

            // A terminal exists. Publication standing is read before the inventory is judged: an unreadable or
            // incomplete publication may be the very record that would have taken precedence.
            switch (publication.Status)
            {
                case PublicationReadStatus.Incomplete:
                    return Unavailable(ReadinessUnavailable.PublicationIncomplete, "publication observed incomplete");
                case PublicationReadStatus.Absent:
                    break;
                default:
                    return Unavailable(ReadinessUnavailable.ReadFailed, "publication read " + publication.Status);
            }

            FrozenPolicyResolution policy = snapshot.Activation == null ? null : snapshot.Activation.Policy;
            if (policy != null && (policy.Kind == FrozenPolicyKind.Invalid || policy.Kind == FrozenPolicyKind.Incompatible || policy.Kind == FrozenPolicyKind.Unavailable))
                return Unavailable(ReadinessUnavailable.PolicyResolutionFailed, "frozen policy resolution " + policy.Kind);

            switch (evidence.Status)
            {
                case EvidenceReadStatus.Found:
                    if (evidence.Snapshot == null) return Unavailable(ReadinessUnavailable.ReadFailed, "evidence read Found without a snapshot");
                    return PendingWork(evidence.Snapshot);
                case EvidenceReadStatus.Absent:
                    // No inventory-specific reference survives (the frozen activation pins only the history, and no
                    // publication record exists), so acceptance is unknown, neither never-accepted nor lost.
                    return Unavailable(ReadinessUnavailable.AcceptanceUnknown, "terminal recorded and no evidence inventory record or publication record");
                case EvidenceReadStatus.Changing:
                    return Unavailable(ReadinessUnavailable.Changing, "evidence inventory write in progress");
                default:
                    return Unavailable(ReadinessUnavailable.ReadFailed, "evidence read " + evidence.Status);
            }
        }

        private static Readiness HistoryUnavailable(ReadExecutionResult history)
        {
            switch (history.Status)
            {
                case ReadExecutionStatus.Changing:
                    return Unavailable(ReadinessUnavailable.Changing, "history write in progress");
                case ReadExecutionStatus.Refused:
                    if (history.Refusal == RefusalExplanation.IncompatibleFormat) return Unavailable(ReadinessUnavailable.IncompatibleFormat, "history record has an incompatible format");
                    if (history.Refusal == RefusalExplanation.Corrupt) return Unavailable(ReadinessUnavailable.Corrupt, "history record is corrupt");
                    return Unavailable(ReadinessUnavailable.ReadFailed, "history read refused: " + history.Refusal);
                case ReadExecutionStatus.Unavailable:
                    // The history owner names a missing record only when its own surviving reference pins it.
                    if (history.Unavailable == ReadUnavailableReason.ExpectedRecordMissing) return Unavailable(ReadinessUnavailable.ExpectedRecordMissing, "expected history record missing");
                    return Unavailable(ReadinessUnavailable.ReadFailed, "history read unavailable");
                default:
                    return Unavailable(ReadinessUnavailable.ReadFailed, "history read " + history.Status);
            }
        }

        private static Readiness PendingWork(EvidenceSnapshot inventory)
        {
            int pendingCount = 0;
            if (!inventory.Jobs.IsDefault)
                foreach (JobSummary job in inventory.Jobs)
                    if (IsPending(job)) pendingCount++;
            var pendingJobs = new PendingJob[pendingCount];
            int next = 0;
            if (!inventory.Jobs.IsDefault)
                foreach (JobSummary job in inventory.Jobs)
                    if (IsPending(job)) pendingJobs[next++] = new PendingJob(job.Job, job.Pending);

            // A bound handoff always owes Seal and Publish; before the handoff they are not yet owed work, and once
            // sealed only Publish remains (publication is Absent here, or Found/Failed would have answered above).
            bool handoffNotBound = inventory.Stage == EvidenceStage.Open;
            bool jobsPending = pendingCount > 0;
            bool sealOwed = inventory.Stage == EvidenceStage.HandoffBound;
            bool publishOwed = inventory.Stage != EvidenceStage.Open;
            var reasons = new PendingWorkReason[(handoffNotBound ? 1 : 0) + (jobsPending ? 1 : 0) + (sealOwed ? 1 : 0) + (publishOwed ? 1 : 0)];
            int at = 0;
            if (handoffNotBound) reasons[at++] = PendingWorkReason.HandoffNotBound;
            if (jobsPending) reasons[at++] = PendingWorkReason.JobsPending;
            if (sealOwed) reasons[at++] = PendingWorkReason.SealOwed;
            if (publishOwed) reasons[at++] = PendingWorkReason.PublishOwed;

            return new Readiness(ReadinessKind.TerminalPendingWork, ImmutableArray.Create(reasons), ImmutableArray.Create(pendingJobs), null, ReadinessUnavailable.None, "");
        }

        private static bool IsPending(JobSummary job)
        {
            return job.Disposition == JobDisposition.Pending || job.Disposition == JobDisposition.Processing;
        }

        private static Readiness Settled(ReadinessKind kind, PublicationFailure failure)
        {
            return new Readiness(kind, ImmutableArray.Create<PendingWorkReason>(), ImmutableArray.Create<PendingJob>(), failure, ReadinessUnavailable.None, "");
        }

        private static Readiness Unavailable(ReadinessUnavailable reason, string what)
        {
            return new Readiness(ReadinessKind.Unavailable, ImmutableArray.Create<PendingWorkReason>(), ImmutableArray.Create<PendingJob>(), null, reason, what);
        }
    }
}
