//◆ Scope: Carries an exact pending Commands payload and decision, diagnostic row and exact lookup result.
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal enum PendingCommandKind { Activation, Admission, Result, Uncertainty, Lifecycle, RecordingClosed, Handoff }

    internal sealed class PendingCommandCommit
    {
        internal PendingCommandCommit(
            PendingCommandKind kind,
            ActivationSnapshot activation,
            CommandAdmission admission,
            CommandReference command,
            string attemptId,
            ObjectiveResult result,
            UncertaintyKind uncertainty,
            CommandObservations observations,
            LifecycleFact lifecycle,
            RecordingClosure recordingClosed,
            HandoffFact handoff,
            ExecutionDecision decision,
            long boundarySequence)
        {
            BoundarySequence = boundarySequence;
            Kind = kind;
            Activation = activation;
            Admission = admission;
            Command = command;
            AttemptId = attemptId;
            Result = result;
            Uncertainty = uncertainty;
            Observations = observations;
            Lifecycle = lifecycle;
            RecordingClosed = recordingClosed;
            Handoff = handoff;
            Decision = decision;
        }
        //◆ BoundInference:
        //◆   From:       A nonzero BoundarySequence.
        //◆   Warrants:   This retained write observes that original loss. Its eventual acceptance advances only that
        //◆               loss's cursor.
        internal long BoundarySequence { get; }
        internal PendingCommandKind Kind { get; }
        internal ActivationSnapshot Activation { get; }
        internal CommandAdmission Admission { get; }
        internal CommandReference Command { get; }
        internal string AttemptId { get; }
        internal ObjectiveResult Result { get; }
        internal UncertaintyKind Uncertainty { get; }
        internal CommandObservations Observations { get; }
        internal LifecycleFact Lifecycle { get; }
        internal RecordingClosure RecordingClosed { get; }
        internal HandoffFact Handoff { get; }
        internal ExecutionDecision Decision { get; }
    }

    //◆ Scope:
    //◆   Covers:     One exact unacknowledged optional Evidence row, either a diagnostics payload or the
    //◆               unknown-collection gap. Both settle by the same acknowledgement rule.
    //◆   Excludes:   Command attribution, the mandatory Commands slot and its BoundarySequence acknowledgement.
    internal sealed class PendingSessionDiagnostics
    {
        internal PendingSessionDiagnostics(UnassignedDiagnostics payload, long lastSequence)
        { Payload = payload; LastSequence = lastSequence; }
        internal PendingSessionDiagnostics(GapFact gap)
        { Gap = gap; }
        internal UnassignedDiagnostics Payload { get; }
        internal GapFact Gap { get; }
        //◆ BoundInference:
        //◆   From:       The highest producer sequence in Payload, or zero.
        //◆   Warrants:   An accepted row permits acknowledgement through its positive sequence. Counter-only
        //◆               coverage and gaps advance no event cursor.
        internal long LastSequence { get; }
    }

    //◆ BoundInference:
    //◆   From:       One browser diagnostics coverage reading.
    //◆   Warrants:   The totals, exactness and collection standing are observer-wide. CallbacksActing is a live gauge.
    //◆               Keep each reading separate from other readings and per-session counts.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Keep six values from the last acknowledged coverage.
    //◇   Because:    They detect unchanged coverage without retaining diagnostic event text.
    internal sealed class SessionDiagnosticsCoverage
    {
        internal SessionDiagnosticsCoverage(DiagnosticsCollection collection, long received, long dropped,
            long droppedBytes, bool countsExact, int callbacksActing)
        {
            Collection = collection;
            Received = received;
            Dropped = dropped;
            DroppedBytes = droppedBytes;
            CountsExact = countsExact;
            CallbacksActing = callbacksActing;
        }
        internal DiagnosticsCollection Collection { get; }
        internal long Received { get; }
        internal long Dropped { get; }
        internal long DroppedBytes { get; }
        internal bool CountsExact { get; }
        internal int CallbacksActing { get; }

        internal bool Matches(SessionDiagnosticsCoverage other)
        {
            return other != null && other.Collection == Collection && other.Received == Received
                && other.Dropped == Dropped && other.DroppedBytes == DroppedBytes
                && other.CountsExact == CountsExact && other.CallbacksActing == CallbacksActing;
        }
    }

    internal sealed class NamedCommandProbe
    {
        internal NamedCommandProbe(
            RecordReadStatus status,
            OutcomeCommand command)
        {
            Status = status;
            Command = command;
        }
        internal RecordReadStatus Status { get; }
        internal OutcomeCommand Command { get; }
    }
}
