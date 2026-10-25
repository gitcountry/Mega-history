// ◆ Pure continuation and terminal election over frozen views.
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    // [Constraint] Precondition: LifecycleSettings are the activation's frozen, validated settings (SoftFailureMaximum
    //   0 through 4) and are not interpreted further. A missing (default) Events or Commands array is Refused(Invalid).
    public interface IOutcomeRules
    {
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
        //   elects Failed when any line is unfinished (Admitted, Issued or Uncertain; it stays Unknown and is never
        //   replayed) or a supported failure exists, else Interrupted when a required observation was lost (an
        //   Unobservable result of a non-Neutral command), else Succeeded; a recorded loss fact is not itself an
        //   input to that choice.
        // [Constraint] Guarantee [REQ-015, REQ-019, REQ-042]: an established loss of a required boundary is always kept
        //   as the objective fact exactly as presented (kind, boundary, observation, Source, closure scope and target),
        //   whether or not it elects; a boundary observation is evidence, not an outcome. It is a necessary loss, and
        //   elects, only from the committed typed facts: first a supported failure elects Failed and a loss never
        //   replaces it; else Interrupted when the loss prevents an outcome-determining result or a required
        //   observation, meaning a non-Neutral command is unfinished (Admitted, Issued or Uncertain) or completed
        //   Unobservable; else the fact is appended without electing, because every relevant ordinary result is
        //   already established, no outcome is manufactured from the observation alone, and a later truthful NormalEnd
        //   can still be Succeeded. An unfinished Neutral command never makes a loss necessary.
        // [Constraint] Guarantee [REQ-015, REQ-019, REQ-042]: a loss is an expected session stop, appended without
        //   electing, only when its ClosureScope is Session and its ClosureTarget is, exactly (session id and
        //   occurrence), the EndedSession of a command in the view (a Succeeded authored EndSession), or matches the
        //   pending exemption below. A RuntimeHost loss, a ClosureScope of None or Execution, another occurrence of an
        //   ended session, and a fact whose time order, OwnClosureBegan or closure flag merely falls near an EndSession
        //   are never expected: such a current loss stays necessary under the rule above. Expected-ness changes only
        //   the election, never the recorded fact.
        // [Constraint] the pending exemption, exactly: while an authored EndSession line is unfinished (Admitted,
        //   Issued or Uncertain) a Session-scoped loss whose ClosureTarget session id equals that line's EndSessionId
        //   is appended without electing, because the line names no occurrence before its result. It can therefore
        //   exempt a same-id stop of another occurrence, and a real loss of that session during its own ending (Mega
        //   had begun closing it); it never exempts ClosureScope None or Execution, another session id or RuntimeHost,
        //   and it ends when the line is Completed. It hides nothing: the fact is kept and the unfinished line decides
        //   (NormalEnd with it unfinished and a Deadline elect Failed, a Completed Failed result elects Failed, a
        //   Completed Unobservable result is decided at NormalEnd, and recovery elects Failed or Interrupted).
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
