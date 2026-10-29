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
        public Readiness Derive(ReadExecutionResult history, EvidenceAnswer evidence, PublicationAnswer publication, ImmutableArray<PendingJob> pendingJobs)
        {
            if (history == null) throw new ArgumentNullException(nameof(history));
            if (evidence == null) throw new ArgumentNullException(nameof(evidence));
            if (publication == null) throw new ArgumentNullException(nameof(publication));

            if (publication.Status == PublicationReadStatus.Found) return Settled(ReadinessKind.Published, null);
            if (publication.Status == PublicationReadStatus.Failed) return Settled(ReadinessKind.FinalizationFailed, publication.Failure);

            if (history.Status == ReadExecutionStatus.ExecutionAbsent) return Settled(ReadinessKind.ActivationAbsent, null);
            if (history.Status != ReadExecutionStatus.Ready) return HistoryUnavailable(history);
            ExecutionSummary snapshot = history.Page == null ? null : history.Page.Summary;
            if (snapshot == null) return Unavailable(ReadinessUnavailable.ReadFailed, "history read Ready without a summary");
            if (snapshot.Terminal == null) return Settled(ReadinessKind.Running, null);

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
                case EvidenceReadStatus.Ready:
                    if (evidence.Page == null || evidence.Page.Summary == null) return Unavailable(ReadinessUnavailable.ReadFailed, "evidence read Ready without a summary");
                    return PendingWork(evidence.Page.Summary, pendingJobs);
                case EvidenceReadStatus.Absent:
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
                    if (history.Unavailable == ReadUnavailableReason.ExpectedRecordMissing) return Unavailable(ReadinessUnavailable.ExpectedRecordMissing, "expected history record missing");
                    return Unavailable(ReadinessUnavailable.ReadFailed, "history read unavailable");
                default:
                    return Unavailable(ReadinessUnavailable.ReadFailed, "history read " + history.Status);
            }
        }

        private static Readiness PendingWork(EvidenceSummary inventory, ImmutableArray<PendingJob> pendingJobs)
        {
            if (inventory.Counts == null || !inventory.Counts.PendingJobs.HasValue || pendingJobs.IsDefault ||
                inventory.Counts.PendingJobs.Value != pendingJobs.Length)
                return Unavailable(ReadinessUnavailable.ReadFailed, "complete pending-job details are unestablished");
            foreach (PendingJob pending in pendingJobs)
                if (pending == null || pending.Job == null)
                    return Unavailable(ReadinessUnavailable.ReadFailed, "pending-job identity is unestablished");

            bool handoffNotBound = inventory.Stage == EvidenceStage.Open;
            bool jobsPending = pendingJobs.Length > 0;
            bool sealOwed = inventory.Stage == EvidenceStage.HandoffBound;
            bool publishOwed = inventory.Stage != EvidenceStage.Open;
            var reasons = new PendingWorkReason[(handoffNotBound ? 1 : 0) + (jobsPending ? 1 : 0) + (sealOwed ? 1 : 0) + (publishOwed ? 1 : 0)];
            int at = 0;
            if (handoffNotBound) reasons[at++] = PendingWorkReason.HandoffNotBound;
            if (jobsPending) reasons[at++] = PendingWorkReason.JobsPending;
            if (sealOwed) reasons[at++] = PendingWorkReason.SealOwed;
            if (publishOwed) reasons[at++] = PendingWorkReason.PublishOwed;

            return new Readiness(ReadinessKind.TerminalPendingWork, ImmutableArray.Create(reasons), pendingJobs, null, ReadinessUnavailable.None, "");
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
