// ◆ Closed owner answers for one binding in the states the box cases need: running, pending work, published (with a
//   foundation), finalization failed and never activated.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    internal static class OwnerStates
    {
        internal static readonly StorageRoot Root = new StorageRoot("root-box");

        private static readonly DateTimeOffset Utc = new DateTimeOffset(2026, 10, 26, 11, 0, 0, TimeSpan.Zero);

        internal static ExecutionBinding Binding(string executionId)
        {
            return new ExecutionBinding(Root, executionId, "act-" + executionId);
        }

        private static ObservationTime At(long tick)
        {
            return new ObservationTime("clock-box", true, tick, tick, Disposition.Observed, Utc, Utc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        private static string Hex(char digit)
        {
            return new string(digit, 64);
        }

        private static ReadExecutionResult History(ExecutionBinding binding, bool terminal)
        {
            var command = new CommandFact(new CommandAdmission(new CommandReference(binding.ExecutionId, "adm-1", 1), null, EffectiveClassification.Neutral, At(10), 3), CommandStage.Admitted, null, null, UncertaintyKind.None, null, ContinuationKind.Continue, 0, 3);
            TerminalSnapshot end = terminal ? new TerminalSnapshot("terminal-" + binding.ExecutionId, TerminalOutcome.Failed, 1, 9, At(90), new TerminalBasis(BasisKind.Lifecycle, "life-1")) : null;
            var snapshot = new ExecutionSnapshot(null, 9, ImmutableArray.Create(command), ImmutableArray<LifecycleFact>.Empty, end, null);
            return new ReadExecutionResult(ReadExecutionStatus.Found, snapshot, ReadUnavailableReason.None, RefusalExplanation.None);
        }

        private static EvidenceAnswer Inventory(ExecutionBinding binding, EvidenceStage stage)
        {
            Handoff handoff = stage == EvidenceStage.Open ? null : new Handoff("terminal-" + binding.ExecutionId, 0, ImmutableArray.Create(new OwedWork(OwedWorkKind.Seal, null, ImmutableArray<EvidenceReference>.Empty), new OwedWork(OwedWorkKind.Publish, null, ImmutableArray<EvidenceReference>.Empty)), 5, 2);
            var snapshot = new EvidenceSnapshot(6, stage, ImmutableArray<ProducerSummary>.Empty, ImmutableArray<ItemSummary>.Empty, ImmutableArray<EvidenceGap>.Empty, null, ImmutableArray<JobSummary>.Empty, handoff, null, Completeness.Unknown, ImmutableArray<string>.Empty, ImmutableArray<CleanupDuty>.Empty);
            return new EvidenceAnswer(EvidenceReadStatus.Found, snapshot, EvidenceRefusal.None);
        }

        private static readonly PublicationAnswer NotPublished = new PublicationAnswer(PublicationReadStatus.Absent, null, null);

        internal static OwnerState Running(ExecutionBinding binding)
        {
            return new OwnerState(History(binding, false), Inventory(binding, EvidenceStage.Open), NotPublished, null);
        }

        // [Constraint] a terminal whose handoff is bound with zero jobs: the readiness rules derive
        //   TerminalPendingWork(SealOwed, PublishOwed).
        internal static OwnerState PendingWork(ExecutionBinding binding)
        {
            return new OwnerState(History(binding, true), Inventory(binding, EvidenceStage.HandoffBound), NotPublished, null);
        }

        internal static OwnerState NeverActivated(ExecutionBinding binding)
        {
            return new OwnerState(new ReadExecutionResult(ReadExecutionStatus.Absent, null, ReadUnavailableReason.None, RefusalExplanation.None), new EvidenceAnswer(EvidenceReadStatus.Absent, null, EvidenceRefusal.None), NotPublished, null);
        }

        // [Constraint] published, with the history and inventory gone: the bundle outlives its source.
        internal static OwnerState Published(ExecutionBinding binding)
        {
            string manifest = "manifest-" + binding.ExecutionId;
            var publication = new PublicationAnswer(PublicationReadStatus.Found, new PublicationRef(binding.ExecutionId, "ns-" + binding.ExecutionId, manifest, "foundation-" + binding.ExecutionId, ImmutableArray<PublishedFile>.Empty), null);
            var spine = new ExecutionSpine(binding.ExecutionId, null, null, null, null, Completeness.Complete, ImmutableArray<string>.Empty);
            var command = History(binding, true).Snapshot.Commands[0];
            var foundation = new ReviewFoundation(ContentKind.FailureOrInterruption, spine, ImmutableArray.Create(new TimelineEntry(TimelineEntryKind.Command, command, null)), ImmutableArray<IndexEntry>.Empty,
                ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty, ImmutableArray<EvidenceGap>.Empty, manifest);
            return new OwnerState(new ReadExecutionResult(ReadExecutionStatus.Unavailable, null, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None), new EvidenceAnswer(EvidenceReadStatus.Absent, null, EvidenceRefusal.None), publication, new FoundationAnswer(PublicationReadStatus.Found, foundation));
        }

        internal static OwnerState FinalizationFailed(ExecutionBinding binding)
        {
            var failure = new PublicationFailure(PublicationFailureReason.SourcePayloadLost, ImmutableArray<EvidenceReference>.Empty, Hex('9'));
            return new OwnerState(History(binding, true), Inventory(binding, EvidenceStage.Sealed), new PublicationAnswer(PublicationReadStatus.Failed, null, failure), null);
        }
    }
}
