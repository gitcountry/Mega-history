// ◆ Pure command-stage decisions over frozen views; returns proposals only this unit can construct.
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    // [Constraint] once RecordingClosed, nothing new is admitted, issued, completed or marked uncertain:
    //   Refused(RecordingClosed). An exact retry of an already established result or uncertainty answers NoChange with
    //   the existing fact, never a fresh effect permission.
    // [Constraint] Issue compares the actual OperationBinding with the admitted meaning (intent, session, authored
    //   target, protected-input digest) and refuses any difference with Refused(OperationMismatch); only a fresh
    //   attempt, or a repeat with a recorded justification, is Proposed. A command whose intent needs no provider
    //   effect (SetOperationTimeout, ResetOperationTimeout) and a read-only verification or wait complete with no
    //   issuance and a null attempt.
    public interface ICommandRules
    {
        CommandDecision Admit(CommandsView commands, CutView cut, ProtectedCommandMeaning meaning, EffectiveClassification classification, ObservationTime started);
        CommandDecision Issue(CommandsView commands, CutView cut, CommandReference command, string attemptId, EffectReason reason, string justification, OperationBinding actual);
        CommandDecision Complete(CommandsView commands, CommandReference command, string attemptId, ObjectiveResult result);
        CommandDecision MarkUncertain(CommandsView commands, CommandReference command, string attemptId, UncertaintyKind kind);
    }
}
