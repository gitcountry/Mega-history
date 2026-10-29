// ◆ Pure continuation and terminal election over frozen views.
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    // [Constraint] Precondition: LifecycleSettings are the activation's frozen, validated settings (SoftFailureMaximum
    //   0 through 4) and are not interpreted further. Required lifecycle/command views must be established complete;
    //   unestablished input is Refused(Invalid), never a partial ledger.
    public interface IOutcomeRules
    {
        // [Constraint] fold one raw latest distinct command into complete-policy aggregates. The caller supplies
        //   every latest disposition once and marks Established only after full-prefix validation. This operation
        //   preserves the fold's query/candidates, never elects a terminal or confers read/write/effect authority.
        CommandOutcomeView ObserveCommand(CommandOutcomeView prior, CommandDisposition command);
        // [Constraint] Guarantee [REQ-020, REQ-023, REQ-042]: a Blocking Failed or WaitExpired result, and a Neutral
        //   Failed result, stop at once and elect Failed (basis: that command) without using the counter. A
        //   ContinuationPermitted Failed or WaitExpired result is the next soft failure of one execution-wide
        //   cumulative counter that success, a Neutral wait expiry and an Unobservable result neither count nor reset:
        //   failures 1 through SoftFailureMaximum continue and failure N+1 stops and elects Failed. A terminal already
        //   elected is never replaced and the answer is Stop, yet a newly accepted counted result still counts; a
        //   command already Completed in the view counts once, so an exact retry never counts twice. A recording
        //   closure refuses a new result with RecordingClosed.
        EndingDecision OnResult(EndingView ending, CommandOutcomeView commands, CommandAdmission admission, ObjectiveResult result, LifecycleSettings settings);
        // [Constraint] a caller-supplied fact whose observation is LiveAuthorityEnded is Refused(Invalid); that fact
        //   comes only from OnLiveAuthorityEnded. An Encoder boundary observation is recorded but never elects a
        //   terminal or becomes a basis.
        // [Constraint] Guarantee [REQ-021, REQ-042]: a fact whose Identity is recorded is NoChange when every field
        //   but the writer-stamped Revision is equal and Refused(Conflict) when any differs; a Participant already
        //   recorded by exact process and a Cleanup equal in effect to the last Cleanup are NoChange. A fact after
        //   the terminal, also after recording closes, appends and leaves the winner. Only NormalEnd, Deadline and a
        //   necessary established loss (Disconnected, StopObserved) of a required boundary (RuntimeHost, Chrome,
        //   PageLifecycle) elect, and only under a Live grant with no terminal; Runner and Encoder observations and
        //   Unknown or Ambiguous ones never elect. Unless it is an exact retry of a recorded fact, a Recovery grant
        //   cannot record a NormalEnd or Deadline (Refused); its boundary facts append.
        // [Constraint] Guarantee [REQ-042, REQ-021]: a supported failure is a Completed Failed result (also a Neutral
        //   one), a non-Neutral WaitExpired result, or a recorded Deadline fact. A Deadline elects Failed. A NormalEnd
        //   elects Failed when a supported failure exists or any line is unfinished (Admitted, Issued or Uncertain)
        //   without the positive fact that its own provider path was lost (Uncertain with ProviderLost): an ordinary
        //   unknown delivery stays Unknown, is never replayed and is Failed. Otherwise it elects Interrupted when a
        //   command is prevented (Uncertain with ProviderLost, or a non-Neutral Unobservable result: a required
        //   observation lost), else Succeeded. ProviderLost comes from the command's own fact alone: no earlier loss
        //   need coexist and none is searched for, and a generic unavailability never supplies it. A recorded loss
        //   fact is not itself an input to that choice.
        // [Constraint] Guarantee [REQ-015, REQ-019, REQ-042]: an established loss of a required boundary is always kept
        //   as the objective fact exactly as presented (kind, boundary, observation, Source, closure scope and target,
        //   Session, Command), whether or not it elects; a boundary observation is evidence, not an outcome. It elects
        //   only from the committed typed facts, in this order: an existing terminal is kept and the fact appended; a
        //   supported failure (as defined above, so a non-Neutral WaitExpired result and a recorded Deadline count)
        //   elects Failed and a loss never replaces it; an expected stop (below) is appended; else the loss is
        //   necessary, and elects Interrupted, only when its Command resolves by its whole reference (ExecutionId by
        //   the ASCII-case rule, AdmissionId and Sequence exactly) to a committed command that the loss prevented: one
        //   that is Admitted, Issued or Uncertain, whatever its classification and a Neutral wait included, or a
        //   non-Neutral command Completed with an Unobservable result. A loss with no Command, or whose Command
        //   resolves to no committed command (a foreign execution or a wrong admission with the same sequence
        //   included), is appended without electing, because nothing attributes it to a command; ER never infers one
        //   from the loss's session, its time order, the active command or a participant's role. Every other outcome
        //   then comes from the next result, NormalEnd, the Deadline or lost-host recovery under their own rules.
        // [Constraint] LifecycleFact.Command, for a BoundaryObservation, is the owning box's attribution (the
        //   operation's own answer names the loss that ended its provider call) copied by the producer from the line's
        //   own CommandReference. The producer records a command's own facts before any loss that names it: an issued
        //   operation or session line without an established result is Uncertain (ProviderLost). A verification,
        //   including a verification wait, keeps its returned evidence as Completed Unobservable. An unfinished Neutral
        //   standalone wait is Uncertain (ProviderLost), with no attempt or issuance. The narrow read-only uncertainty
        //   route also permits a genuinely result-less positive loss fact; it never discards verification evidence.
        //   A Neutral command is not outcome-irrelevant while unfinished, because a standalone wait can still conclude
        //   Failed.
        // [Constraint] The categories stay distinct: a known failed wait (a supported failure); a Completed Neutral
        //   WaitExpired or Unobservable result, or a Succeeded command named by a loss (an established neutral or
        //   ordinary result, so the loss is appended; the producer never creates such a Neutral result from a loss); an
        //   unknown required observation (an unfinished command, or a non-Neutral Unobservable result, named by the
        //   loss); an expected stop (Session equals an EndedSession); and a generic Unknown or Ambiguous observation,
        //   which never elects.
        // [Constraint] Guarantee [REQ-015, REQ-019, REQ-042]: a loss is an expected session stop, appended without
        //   electing, only when the fact's Session is, exactly (session id and occurrence), the EndedSession of a
        //   command in the view (a Succeeded authored EndSession). A null Session, another occurrence, a RuntimeHost
        //   loss, and a ClosureScope, ClosureTarget or OwnClosureBegan that merely falls near an EndSession are never
        //   expected; they elect only through an attributed Command as above, so a stop is not necessary merely
        //   because an EndSession is unfinished. Expected-ness changes only the election, never the recorded fact.
        EndingDecision OnLifecycle(EndingView ending, CommandOutcomeView commands, LifecycleFact fact, GrantPurpose purpose);
        // [Constraint] Guarantee [REQ-042, REQ-034, REQ-025]: an existing terminal: NoChange (answered
        //   ExistingTerminal), nothing appended. A grant that is not Recovery, or whose epoch is not above LiveEpoch:
        //   Refused(UnsupportedLoss), nothing appended. Otherwise Proposed: append one LifecycleFact
        //   (BoundaryObservation, RuntimeHost, LiveAuthorityEnded, effect Unknown, observed = Established, AuthorityEnd
        //   = {LiveEpoch, GrantEpoch}; Source and OwnClosureBegan Unavailable, meaning SourceKnown false, an empty
        //   ClockDomain and UTC Unavailable, so no source-clock order or duration is derived from them) and elect
        //   Failed when the committed facts already establish a supported failure (a failed command result, blocking,
        //   threshold, deadline), else Interrupted, with that fact as basis. Succeeded needs evidence of actual normal
        //   completion, a committed NormalEnd fact in the events; the absence of a loss, completed lines, a closed
        //   recording or a clean command view is not that evidence, so without it the election is Failed or
        //   Interrupted. Never a death, stop or disconnect; never a replayed or completed command. An exact retry
        //   finds the terminal and answers NoChange.
        EndingDecision OnLiveAuthorityEnded(EndingView ending, CommandOutcomeView commands, LiveTenureView tenure);
        // [Constraint] an existing closure is NoChange; closing before the terminal is Refused(Invalid); otherwise the
        //   closure is proposed at the next revision with the supplied observation.
        EndingDecision OnRecordingClosed(EndingView ending, ObservationTime observed);
    }
}
