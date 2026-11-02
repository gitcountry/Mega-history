//◆ One exact unconfirmed Commands payload and pure decision, plus the result of a rare exact command lookup.
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal enum PendingCommandKind { Activation, Admission, Result, Uncertainty, Lifecycle, RecordingClosed, Handoff, UnassignedDiagnostics }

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
            UnassignedDiagnostics diagnostics,
            ExecutionDecision decision)
        {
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
            Diagnostics = diagnostics;
            Decision = decision;
        }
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
        internal UnassignedDiagnostics Diagnostics { get; }
        internal ExecutionDecision Decision { get; }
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
