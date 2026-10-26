// ◆ Closed, contract-valid answers of the history, inventory and publication owners for one binding, per round of
//   the final wait, each with the readiness IReadinessRules derives from them (Derives_ExecutionReadiness contract).
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    internal sealed class RoundAnswers
    {
        internal RoundAnswers(ReadExecutionResult history, EvidenceAnswer evidence, PublicationAnswer publication, Readiness derived) { History = history; Evidence = evidence; Publication = publication; Derived = derived; }
        internal ReadExecutionResult History { get; }
        internal EvidenceAnswer Evidence { get; }
        internal PublicationAnswer Publication { get; }
        internal Readiness Derived { get; }
    }

    internal static class RecordAnswers
    {
        internal static readonly StorageRoot Root = new StorageRoot("root-fw");

        private static readonly DateTimeOffset Utc = new DateTimeOffset(2026, 10, 26, 8, 15, 0, TimeSpan.Zero);

        internal static ExecutionBinding Binding(string executionId, string activationId)
        {
            return new ExecutionBinding(Root, executionId, activationId);
        }

        private static ObservationTime At(long tick)
        {
            return new ObservationTime("clock-final-wait", true, tick, tick + 2, Disposition.Observed, Utc, Utc.AddSeconds(1), TimeShape.Point, TimeSpan.FromTicks(10));
        }

        private static string Hex(char digit)
        {
            return new string(digit, 64);
        }

        private static ActivationSnapshot Activation(ExecutionBinding binding)
        {
            return new ActivationSnapshot(binding, "invocation-" + binding.ExecutionId, new ExternalReferences("run-4", "test-" + binding.ExecutionId, null),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false), null,
                new DeadlineCoordinates(700, "clock-final-wait", TimeSpan.FromMinutes(20)), At(50), 2, Hex('7'), 3);
        }

        private static ReadExecutionResult HistoryRunning(ExecutionBinding binding)
        {
            return new ReadExecutionResult(ReadExecutionStatus.Found, new ExecutionSnapshot(Activation(binding), 9, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty, null, null), ReadUnavailableReason.None, RefusalExplanation.None);
        }

        private static ReadExecutionResult HistoryTerminal(ExecutionBinding binding)
        {
            var terminal = new TerminalSnapshot("terminal-" + binding.ExecutionId, TerminalOutcome.Failed, 5, 33, At(800), new TerminalBasis(BasisKind.Lifecycle, "life-6"));
            return new ReadExecutionResult(ReadExecutionStatus.Found, new ExecutionSnapshot(Activation(binding), 33, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty, terminal, new CommandRecordingClosure(32, At(790))), ReadUnavailableReason.None, RefusalExplanation.None);
        }

        private static ReadExecutionResult HistoryRead(ReadExecutionStatus status)
        {
            return new ReadExecutionResult(status, null, ReadUnavailableReason.None, RefusalExplanation.None);
        }

        private static EvidenceAnswer EvidenceRead(EvidenceReadStatus status)
        {
            return new EvidenceAnswer(status, null, EvidenceRefusal.None);
        }

        private static EvidenceAnswer EvidenceHandoffBound(ExecutionBinding binding)
        {
            var work = ImmutableArray.Create(new OwedWork(OwedWorkKind.Seal, null, ImmutableArray<EvidenceReference>.Empty), new OwedWork(OwedWorkKind.Publish, null, ImmutableArray<EvidenceReference>.Empty));
            var snapshot = new EvidenceSnapshot(21, EvidenceStage.HandoffBound, ImmutableArray<ProducerSummary>.Empty, ImmutableArray<ItemSummary>.Empty, ImmutableArray<EvidenceGap>.Empty,
                new SampleSeriesReference(4, Hex('8'), 17), ImmutableArray<JobSummary>.Empty, new Handoff("terminal-" + binding.ExecutionId, 0, work, 19, 3),
                null, Completeness.Unknown, ImmutableArray<string>.Empty, ImmutableArray<CleanupDuty>.Empty);
            return new EvidenceAnswer(EvidenceReadStatus.Found, snapshot, EvidenceRefusal.None);
        }

        private static Readiness OfKind(ReadinessKind kind, PublicationFailure failure)
        {
            return new Readiness(kind, ImmutableArray<PendingWorkReason>.Empty, ImmutableArray<PendingJob>.Empty, failure, ReadinessUnavailable.None, "");
        }

        private static Readiness Unavailable(ReadinessUnavailable reason, string what)
        {
            return new Readiness(ReadinessKind.Unavailable, ImmutableArray<PendingWorkReason>.Empty, ImmutableArray<PendingJob>.Empty, null, reason, what);
        }

        private static PublicationAnswer PublicationRead(PublicationReadStatus status)
        {
            return new PublicationAnswer(status, null, null);
        }

        internal static RoundAnswers Running(ExecutionBinding binding)
        {
            return new RoundAnswers(HistoryRunning(binding), EvidenceRead(EvidenceReadStatus.Absent), PublicationRead(PublicationReadStatus.Absent), OfKind(ReadinessKind.Running, null));
        }

        // [Constraint] a terminal whose handoff is bound with zero jobs: TerminalPendingWork(SealOwed, PublishOwed).
        internal static RoundAnswers PendingWork(ExecutionBinding binding)
        {
            return new RoundAnswers(HistoryTerminal(binding), EvidenceHandoffBound(binding), PublicationRead(PublicationReadStatus.Absent), new Readiness(ReadinessKind.TerminalPendingWork, ImmutableArray.Create(PendingWorkReason.SealOwed, PendingWorkReason.PublishOwed), ImmutableArray<PendingJob>.Empty, null, ReadinessUnavailable.None, ""));
        }

        internal static RoundAnswers ActivationAbsent(ExecutionBinding binding)
        {
            return new RoundAnswers(HistoryRead(ReadExecutionStatus.Absent), EvidenceRead(EvidenceReadStatus.Absent), PublicationRead(PublicationReadStatus.Absent), OfKind(ReadinessKind.ActivationAbsent, null));
        }

        internal static RoundAnswers HistoryChanging(ExecutionBinding binding)
        {
            return new RoundAnswers(HistoryRead(ReadExecutionStatus.Changing), EvidenceRead(EvidenceReadStatus.Absent), PublicationRead(PublicationReadStatus.Absent), Unavailable(ReadinessUnavailable.Changing, "history write in progress"));
        }

        // [Constraint] every owner read failed: whatever readiness an earlier round settled, this one is Unavailable.
        internal static RoundAnswers Unreadable(ExecutionBinding binding)
        {
            return new RoundAnswers(HistoryRead(ReadExecutionStatus.Unavailable), EvidenceRead(EvidenceReadStatus.Unavailable), PublicationRead(PublicationReadStatus.Unavailable), Unavailable(ReadinessUnavailable.ReadFailed, "history read unavailable"));
        }

        internal static RoundAnswers Published(ExecutionBinding binding)
        {
            var published = new PublicationRef(binding.ExecutionId, "ns-" + binding.ExecutionId, Hex('2'), Hex('3'), ImmutableArray.Create(new PublishedFile("foundation.json", 2048, Hex('4'))));
            return new RoundAnswers(HistoryTerminal(binding), EvidenceRead(EvidenceReadStatus.Absent), new PublicationAnswer(PublicationReadStatus.Found, published, null), OfKind(ReadinessKind.Published, null));
        }

        internal static RoundAnswers FinalizationFailed(ExecutionBinding binding)
        {
            var failure = new PublicationFailure(PublicationFailureReason.SourcePayloadMismatch, ImmutableArray<EvidenceReference>.Empty, Hex('5'));
            return new RoundAnswers(HistoryTerminal(binding), EvidenceHandoffBound(binding), new PublicationAnswer(PublicationReadStatus.Failed, null, failure), OfKind(ReadinessKind.FinalizationFailed, failure));
        }
    }
}
