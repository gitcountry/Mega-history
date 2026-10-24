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
    // [Constraint] Admit takes the next sequence as the identity adm-<sequence>. The same AuthoredId with an equal
    //   frozen meaning and classification is NoChange and uses no slot; a changed meaning is Refused(Conflict). A NEW
    //   admission is Refused(CommandLimitReached) at the positive Bound and Refused(Closed) after a terminal; a Bound
    //   of zero or less is Refused(Invalid). A terminal closes new Admit and Issue only; Complete and MarkUncertain
    //   still record outstanding work.
    // [Constraint] Issue and Complete validate the whole command reference first. Issue compares the binding even
    //   for an established or same-attempt retry (any difference is OperationMismatch); another attempt on an Issued
    //   command needs reason ConclusiveBeforeEffect or ProvenIdempotent and a recorded justification (REQ-021).
    // [Constraint] The first established result is immutable: an equal retry is NoChange, a different result is
    //   Refused(Conflict) and another attempt Refused(Foreign). An Uncertain command gains no result: the same
    //   attempt is Refused(Conflict) while recording is open and Refused(RecordingClosed) after, and its uncertainty
    //   stays as committed. MarkUncertain returns the existing result for a same-attempt request on a Completed
    //   command; a changed uncertainty kind is Refused(Conflict); kind None and a never-issued command are
    //   Refused(Invalid).
    public interface ICommandRules
    {
        CommandDecision Admit(CommandsView commands, CutView cut, ProtectedCommandMeaning meaning, EffectiveClassification classification, ObservationTime started);
        CommandDecision Issue(CommandsView commands, CutView cut, CommandReference command, string attemptId, EffectReason reason, string justification, OperationBinding actual);
        CommandDecision Complete(CommandsView commands, CommandReference command, string attemptId, ObjectiveResult result);
        CommandDecision MarkUncertain(CommandsView commands, CommandReference command, string attemptId, UncertaintyKind kind);
    }
}
