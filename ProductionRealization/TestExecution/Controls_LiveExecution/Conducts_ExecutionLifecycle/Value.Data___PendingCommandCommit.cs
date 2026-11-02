//◆ One exact unconfirmed Commands payload and pure decision, plus the result of a rare exact command lookup.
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
        //◆ The original browser loss sequence this retained write observes, or 0 when it observes no loss. It
        //◆ travels with the payload so the acknowledgement that finally accepts this exact write is what moves
        //◆ that loss's cursor, however many unknown replies came first.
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

    //◆ One exact unacknowledged session-diagnostics batch and the producer sequence it covers through.
    //◆ It lives beside PendingCommandCommit but is deliberately a separate value in its own slot: these events
    //◆  are optional Evidence-stream activity with no command attribution, so they must never occupy the
    //◆  mandatory Commands commit slot nor borrow its BoundarySequence acknowledgement.
    //◆ LastSequence is the highest producer sequence inside Payload, and it is the cursor this owner may claim
    //◆  only once the record answered Committed or Existing for this exact payload.
    //◆ One exact unacknowledged Evidence row of this owner's optional diagnostics course: either a diagnostics
    //◆ payload or the one gap that discloses an unestablished observer reading. Exactly one of the two is set.
    //◇ Deliberately the same slot and the same value for both, so the unknown disclosure waits behind a held
    //◇  event row and settles through the one acknowledgement rule, without a second queue or course.
    internal sealed class PendingSessionDiagnostics
    {
        internal PendingSessionDiagnostics(UnassignedDiagnostics payload, long lastSequence)
        { Payload = payload; LastSequence = lastSequence; }
        internal PendingSessionDiagnostics(GapFact gap)
        { Gap = gap; }
        internal UnassignedDiagnostics Payload { get; }
        internal GapFact Gap { get; }
        //◆ The highest producer sequence inside Payload, or 0 when this row carries no event at all and so
        //◆ acknowledges no span: a counter-only coverage disclosure and a gap must never move the cursor.
        internal long LastSequence { get; }
    }

    //◆ The browser observer's own collection coverage at one reading: its running totals, whether those totals
    //◆ are exact, how many callbacks were still acting then, and the collection standing of the span.
    //◆ These are observer-wide cumulative values, never counts owned by any one session, and CallbacksActing is
    //◆  a live gauge rather than a total. Two readings are never added together.
    //◇ Deliberately only these six values. It is retained as the last acknowledged coverage so an unchanged
    //◇  reading writes nothing, and retaining the batch's events for that purpose would hold a megabyte of
    //◇  console text alive to answer a question about five numbers.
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
