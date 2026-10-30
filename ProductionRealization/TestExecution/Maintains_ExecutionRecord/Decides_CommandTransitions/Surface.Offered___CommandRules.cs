//◆ Pure command-stage decisions over frozen views; returns proposals only this unit can construct.
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    //◆ Precondition: the views are the committed facts under the history gate; every comparison is
    //◆  ordinal. An unestablished view or negative distinct count is Refused(Invalid), and no sequence or revision is
    //◆  proposed past long.MaxValue (Refused(Invalid)). The view carries complete aggregates and one exact candidate,
    //◆  never partial history arrays; the caller establishes absence and membership over its committed prefix.
    //◆ once RecordingClosed, nothing new is admitted, issued, completed or marked uncertain:
    //◆  Refused(RecordingClosed). An exact retry of an already established admission, result or uncertainty answers
    //◆  NoChange with the existing fact, never a fresh effect permission, also after closure or a terminal.
    //◆ Issue compares the actual OperationBinding with the admitted meaning (intent, session, authored
    //◆  target, protected-input digest) and, on an admitted effect intent, refuses any difference with
    //◆  Refused(OperationMismatch); only a fresh attempt, or a repeat with a recorded justification, is Proposed. A
    //◆  command whose intent needs no provider effect (SetOperationTimeout, ResetOperationTimeout) and a read-only
    //◆  verification or wait complete with no issuance and a null attempt.
    //◆ Admit takes the next sequence as the identity adm-<sequence>. The same AuthoredId with an equal
    //◆  frozen meaning and classification is NoChange and uses no slot; a changed meaning is Refused(Conflict). A NEW
    //◆  admission is Refused(CommandLimitReached) at the positive Bound and Refused(Closed) after a terminal; a Bound
    //◆  of zero or less is Refused(Invalid). A terminal closes new Admit and Issue only; Complete and MarkUncertain
    //◆  still record outstanding work.
    //◆ Issue and Complete validate the whole command reference first. Issue compares the binding even
    //◆  for an established or same-attempt retry (any difference on an effect intent is OperationMismatch); another
    //◆  attempt on an Issued command needs reason ConclusiveBeforeEffect or ProvenIdempotent and a recorded
    //◆  justification (REQ-021).
    //◆ Issue's Invalid refusals below apply within a valid view and after the retry, closure and terminal handling
    //◆  above (NoChange, Refused(RecordingClosed), Refused(Closed)). A fresh issuance request for one of the non-effect
    //◆  intents above (local settings, read-only verifications and waits) is Refused(Invalid). A state-changing
    //◆  Completed command with no issuance, its binding matching, cannot obtain a fresh issuance and is
    //◆  Refused(Invalid). A command that already holds an issuance, asked under another attempt once Completed or
    //◆  Uncertain, is Refused(Foreign) instead.
    //◆ The first established result is immutable: an equal retry is NoChange, a different result is
    //◆  Refused(Conflict) and another attempt Refused(Foreign). Results are equal by Kind and every observation
    //◆  (CommandObservations, ordinal text, missing and empty arrays distinct, every coordinate exactly); a result
    //◆  without observations is Refused(Invalid). An Uncertain command gains no result: the same attempt is
    //◆  Refused(Conflict) while recording is open and Refused(RecordingClosed) after, and its uncertainty stays as
    //◆  committed.
    //◆ Complete of an Admitted state-changing command (it needs a provider effect: actions and session
    //◆  lines) with a null attempt is the one narrow pre-issuance route: a Failed result whose observations report no
    //◆  provider start (EffectStarted null), no delivery (EffectObserved false) and no completion (CompletionObserved
    //◆  false) becomes Completed with no issuance. Those reports are consistency conditions, not evidence that no
    //◆  effect happened: the committed Admitted stage with no issuance is the ground (the views' precondition), so an
    //◆  issuance that landed shows as Issued and keeps its own attempt. Another kind (success above all), a reported
    //◆  start, delivery or completion, or a non-null attempt on an Admitted command is Refused(Invalid); an Issued
    //◆  command completes only under its own attempt (Refused(Foreign) otherwise), and Completed and Uncertain
    //◆  neighbours keep the rules above. It grants no effect permission: Issue refuses a Completed command.
    //◆ Issue, Complete and MarkUncertain keep the existing continuation and cumulative soft-failure count on every
    //◆  route. Issue and MarkUncertain change issuance, stage and uncertainty facts, elect no continuation and consume
    //◆  no count: an unknown result is not a newly established soft failure. The writer then commits Complete's two
    //◆  from IOutcomeRules.OnResult.
    //◆ MarkUncertain stores the request's observations with the uncertainty (null: none returned). An
    //◆  exact retry is the same attempt, kind and observations (NoChange); a changed kind or changed observations is
    //◆  Refused(Conflict). It returns the existing result for a same-attempt request on a Completed command; kind
    //◆  None and a never-issued command are Refused(Invalid), except one narrow route: an Admitted read-only browser
    //◆  command (WaitCondition, VerifyProperty, VerifyCollection) with a null attempt becomes Uncertain with no
    //◆  issuance and no result, for kind ProviderLost (its operation's positive loss) or kind CompletionUnobserved
    //◆  with non-null observations (a returned unknown or withdrawn response, kept without claiming loss, delivery,
    //◆  observability or success). Its exact retry is NoChange, a changed kind or changed observations is
    //◆  Refused(Conflict), a non-null attempt is Refused(Foreign) once Uncertain and Refused(Invalid) while Admitted,
    //◆  and every other kind or intent (local configuration included), or CompletionUnobserved with no observations,
    //◆  stays Refused(Invalid). A Completed read-only command keeps its result (Refused(Invalid)), and an Uncertain
    //◆  one never gains a result or a replay.
    public interface ICommandRules
    {
        CommandDecision Admit(CommandsView commands, CutView cut, ProtectedCommandMeaning meaning, EffectiveClassification classification, ObservationTime started);
        CommandDecision Issue(CommandsView commands, CutView cut, CommandReference command, string attemptId, EffectReason reason, string justification, OperationBinding actual);
        CommandDecision Complete(CommandsView commands, CommandReference command, string attemptId, ObjectiveResult result);
        CommandDecision MarkUncertain(CommandsView commands, CommandReference command, string attemptId, UncertaintyKind kind, CommandObservations observations);
    }
}
