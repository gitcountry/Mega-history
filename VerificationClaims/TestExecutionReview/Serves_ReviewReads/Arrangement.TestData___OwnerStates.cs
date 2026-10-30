// ◆ Closed owner answers for one binding in the states the box cases need: running, pending work, published (with a
//   foundation), finalization failed and never activated.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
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
            var policy = new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None);
            var activation = new ActivationSnapshot(binding, "invocation-" + binding.ExecutionId, null,
                new LifecycleSettings(TimeSpan.FromMinutes(1), false, 3, false), policy,
                new DeadlineCoordinates(1, "clock-box", TimeSpan.FromMinutes(1)), At(1), 1, Hex('5'), 2);
            TerminalSnapshot end = terminal ? new TerminalSnapshot("terminal-" + binding.ExecutionId, TerminalOutcome.Failed, 1, 9, At(90), new TerminalBasis(BasisKind.Command, "adm-1")) : null;
            CommandRecordingClosure closure = terminal ? new CommandRecordingClosure(8, At(80)) : null;
            return new ReadExecutionResult(new ExecutionReadPage(new ExecutionHistoryPin(binding, 9, 900, Hex('1')),
                ExecutionReadSelection.ForSummary(), new ExecutionSummary(activation, end, closure, 1, 1, 0, null, false)));
        }

        private static EvidenceAnswer Inventory(ExecutionBinding binding, EvidenceStage stage)
        {
            Handoff handoff = stage == EvidenceStage.Open ? null : new Handoff("terminal-" + binding.ExecutionId, 0, 5, 2);
            return new EvidenceAnswer(EvidenceReadStatus.Ready,
                new EvidenceReadPage(new InventoryReadPin(binding, 6, 600, Hex('2')), EvidenceReadSelection.ForSummary(),
                    new EvidenceSummary(stage, null, handoff, null, Completeness.Unknown, new EvidenceReadCounts(0, 0, 0, 0, 0, 0))),
                null, null, SourceReadIssue.None);
        }

        private static readonly PublicationAnswer NotPublished = new PublicationAnswer(PublicationReadStatus.Absent, null, null, null, PublicationReadIssue.None);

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
            return new OwnerState(new ReadExecutionResult(ReadExecutionStatus.ExecutionAbsent, ReadUnavailableReason.None, RefusalExplanation.None),
                new EvidenceAnswer(EvidenceReadStatus.Absent, null, null, null, SourceReadIssue.None), NotPublished, null);
        }

        // [Constraint] published, with the history and inventory gone: the bundle outlives its source.
        internal static OwnerState Published(ExecutionBinding binding)
        {
            string manifest = "manifest-" + binding.ExecutionId;
            var publication = new PublicationAnswer(PublicationReadStatus.Found,
                new PublicationRef(binding.ExecutionId, "ns-" + binding.ExecutionId, manifest,
                    new PublishedFile("foundation-" + binding.ExecutionId, 900, Hex('3')), 1, 4), null, null, PublicationReadIssue.None);
            var spine = new ExecutionSpine(binding.ExecutionId, null, null, null, null, Completeness.Complete);
            var command = new CommandFact(new CommandAdmission(new CommandReference(binding.ExecutionId, "adm-1", 1), null,
                EffectiveClassification.Neutral, At(10), 3), CommandStage.Admitted, null, null, UncertaintyKind.None, null, ContinuationKind.Continue, 0, 3);
            var header = new ReviewHeader(publication.Publication, ContentKind.FailureOrInterruption, spine,
                new PublishedReviewCounts(1, 0, 0, 0, 0, 0), null, null);
            return new OwnerState(new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None),
                new EvidenceAnswer(EvidenceReadStatus.Absent, null, null, null, SourceReadIssue.None), publication,
                new FoundationAnswer(PublicationReadStatus.Found, header, null, PublicationReadIssue.None),
                ImmutableArray.Create(new TimelineEntry(TimelineEntryKind.Command, command, null)));
        }

        internal static OwnerState FinalizationFailed(ExecutionBinding binding)
        {
            var failure = new PublicationFailure(PublicationFailureReason.SourcePayloadLost, Hex('9'), 0,
                new PublishedFile("failure", 100, Hex('8')), 2);
            return new OwnerState(History(binding, true), Inventory(binding, EvidenceStage.Sealed),
                new PublicationAnswer(PublicationReadStatus.Failed, null, failure, null, PublicationReadIssue.None), null);
        }
    }
}
