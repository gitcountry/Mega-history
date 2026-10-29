// ◆ Declared closed-empty ER neighbour and unused qualification; the actual Pair remains SRB-to-EI, never ER.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles
{
    internal sealed class NoPayloadQualification : IRepresentationQualification
    {
        public QualificationResult QualifyRepresentation(QualificationRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("The empty-source Pair must not qualify a payload."); }
    }

    internal sealed class FrozenEmptyHistory : IExecutionRead
    {
        private readonly ExecutionSummary _summary;
        private readonly ExecutionHistoryPin _pin;
        private readonly TimeProvider _time;
        internal FrozenEmptyHistory(ExecutionBinding binding, long liveEpoch, TimeProvider time)
        {
            _time = time;
            var observed = new ObservationTime("alias-history-clock", false, 0, 1, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.Zero);
            var activation = new ActivationSnapshot(binding, "invocation-alias", new ExternalReferences("run", "script", "attempt"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false),
                new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None),
                null, observed, 1, "meaning-alias", liveEpoch);
            _summary = new ExecutionSummary(activation, new TerminalSnapshot("normal-end", TerminalOutcome.Succeeded, 0, 2, observed, null),
                new CommandRecordingClosure(3, observed), 0, 0, 0, null, false);
            // [Constraint] this is a declared neighbour pin, not a real ER byte-prefix or an ER interoperability claim.
            _pin = new ExecutionHistoryPin(binding, 3, 512, new string('a', 64));
        }
        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Binding.Root == null || request.Selection == null
                || request.PageBudget == null || request.PageBudget.MaxItems < 1 || request.PageBudget.MaxPayloadBytes < 1
                || request.WorkBudget == null || request.WorkBudget.MaxInputBytes < 1 || request.WorkBudget.MaxRevisions < 1)
                return Refused(RefusalExplanation.Invalid);
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end != CutEnd.None) return new ReadExecutionResult(end == CutEnd.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Cancelled, ReadUnavailableReason.None, RefusalExplanation.None);
            if (request.Continuation != null) return new ReadExecutionResult(ReadExecutionStatus.StaleContinuation, ReadUnavailableReason.None, RefusalExplanation.None);
            if (!Same(request.Binding, _pin.Binding)) return Refused(RefusalExplanation.Foreign);
            ExecutionReadExpectation expected = request.Expectation;
            if (expected != null)
            {
                ExecutionHistoryPin exact = expected.ExactPin;
                if (exact != null && (!Same(exact.Binding, _pin.Binding) || exact.Revision != _pin.Revision
                    || exact.CommittedEndOffset != _pin.CommittedEndOffset || !string.Equals(exact.TailDigest, _pin.TailDigest, StringComparison.Ordinal)))
                    return Refused(RefusalExplanation.DigestMismatch);
                if (expected.MinimumRevision > _pin.Revision || !string.IsNullOrEmpty(expected.TerminalIdentity)
                    && !string.Equals(expected.TerminalIdentity, _summary.Terminal.Identity, StringComparison.Ordinal))
                    return new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None);
            }
            switch (request.Selection.Kind)
            {
                case ExecutionReadKind.Summary: return new ReadExecutionResult(new ExecutionReadPage(_pin, request.Selection, _summary));
                case ExecutionReadKind.CommandsPage: return new ReadExecutionResult(new ExecutionReadPage(_pin, request.Selection, new CommandReadPage(ImmutableArray<CommandFact>.Empty, ExecutionPageEnd.Complete, null)));
                case ExecutionReadKind.LifecyclePage: case ExecutionReadKind.ParticipantsPage:
                    return new ReadExecutionResult(new ExecutionReadPage(_pin, request.Selection, new LifecycleReadPage(ImmutableArray<LifecycleFact>.Empty, ExecutionPageEnd.Complete, null)));
                default: throw new InvalidOperationException("The closed-empty ER neighbour did not arrange this selector.");
            }
        }
        public void ReleaseRead(ExecutionReadCursor cursor) { }
        private static ReadExecutionResult Refused(RefusalExplanation reason)
        { return new ReadExecutionResult(ReadExecutionStatus.Refused, ReadUnavailableReason.None, reason); }
        private static bool Same(ExecutionBinding first, ExecutionBinding second)
        { return first != null && second != null && first.Root != null && second.Root != null
            && string.Equals(first.Root.Identity, second.Root.Identity, StringComparison.Ordinal)
            && string.Equals(first.ExecutionId, second.ExecutionId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(first.ActivationId, second.ActivationId, StringComparison.Ordinal); }
    }
}
