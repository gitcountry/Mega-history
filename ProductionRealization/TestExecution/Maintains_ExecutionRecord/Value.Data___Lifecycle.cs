// ◆ Lifecycle facts, the one terminal and the closing of command recording.
using System;
using System.Collections.Generic;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    // [Constraint] Participant: an owned process joined the execution's scope, by exact identity (recorded by the live
    //   host when the browser reports its members; never inferred). The later writer retires exactly these, so a
    //   recovered Cleanup is grounded in observed exits of named processes.
    public enum LifecycleFactKind { NormalEnd, Deadline, BoundaryObservation, Cleanup, Intervention, TerminalDelivery, Participant }
    public enum BoundaryKind { None, Runner, RuntimeHost, PageLifecycle, Chrome, Encoder }
    // [Constraint] LiveAuthorityEnded: the original live authority of this execution is established as ended by a
    //   validated later Recovery grant; it says nothing about the host process (death, stop or disconnect stay Unknown
    //   unless observed). Only RecordBoundaryLoss records it; a caller-supplied fact with it is refused.
    // [Constraint] the appended process observations are neutral facts, not established live-control losses:
    //   association alone asserts no health or death; an exit needs an actual exact-identity Exited standing;
    //   NotPresent asserts no prior exit, occurrence or cause. None grants ownership or elects an outcome/trigger.
    public enum BoundaryObservationKind { None, Disconnected, StopObserved, Unknown, Ambiguous, LiveAuthorityEnded, ProcessIdentityObserved, ProcessExitObserved, ProcessNotPresent }

    // [Constraint] the ownership evidence of a LiveAuthorityEnded fact: the activation's frozen LiveEpoch and the epoch
    //   of the validated Recovery grant that superseded it.
    public sealed class LiveAuthorityEnd
    {
        public LiveAuthorityEnd(long originalEpoch, long supersedingEpoch) { OriginalEpoch = originalEpoch; SupersedingEpoch = supersedingEpoch; }
        public long OriginalEpoch { get; }
        public long SupersedingEpoch { get; }
    }
    public enum ObservedEffect { None, Observed, Failed, Unknown }
    // [Constraint] Delivered: the runner demonstrably received the terminal (it asked for release after the terminal
    //   answer). Undeliverable: the runner was observed gone first.
    public enum TerminalDeliveryStanding { None, Delivered, Undeliverable }
    public enum TerminalOutcome { Succeeded, Failed, Interrupted }

    // [Constraint] neutral exact process identity: PID and start time exclude PID reuse; Role is a string, whose closed spellings
    //   are Chrome, BrowserMember, RuntimeHost, Runner and SharedVideoWorker. Only Kind=Participant asserts owned
    //   cleanup/adoption; a BoundaryObservation association grants neither, including for the originating host/runner.
    public sealed class ParticipantIdentity
    {
        public ParticipantIdentity(int pid, DateTimeOffset startTime, string role) { Pid = pid; StartTime = startTime; Role = role; }
        public int Pid { get; }
        public DateTimeOffset StartTime { get; }
        public string Role { get; }
    }

    // [Constraint] the scope Mega was itself closing, independently of loss/cause/outcome. Session names its exact
    //   target; Execution has no session target; None means no closure was established. Unknown time remains unknown.
    public enum OwnClosureScope { None, Session, Execution }

    public sealed class LifecycleFact
    {
        public LifecycleFact(string identity, LifecycleFactKind kind, BoundaryKind boundary, BoundaryObservationKind observation, ObservedEffect effect, TerminalDeliveryStanding delivery, string participantId, ParticipantIdentity participant, CommandReference command, ObservationTime observed, ObservationTime source, ObservationTime ownClosureBegan, OwnClosureScope closureScope, ObservedSession closureTarget, ObservedSession session, LiveAuthorityEnd authorityEnd, long revision)
        { Identity = identity; Kind = kind; Boundary = boundary; Observation = observation; Effect = effect; Delivery = delivery; ParticipantId = participantId; Participant = participant; Command = command; Observed = observed; Source = source; OwnClosureBegan = ownClosureBegan; ClosureScope = closureScope; ClosureTarget = closureTarget; Session = session; AuthorityEnd = authorityEnd; Revision = revision; }
        // [Constraint] for BoundaryObservation, the source event time when the observer established it (a process's own
        //   exit time), otherwise Unavailable; never the receipt time. A later finding of exited state alone supplies
        //   no occurrence; preserve an independently supplied SourceTime in full, otherwise Unavailable. NotPresent
        //   carries no occurrence.
        public ObservationTime Source { get; }
        // [Constraint] when Mega had itself begun closing what this fact concerns, or Unavailable. Context for review
        //   ordering (SharedPrimitives ObservedOrder); it grants or removes no outcome authority and suppresses no
        //   trigger.
        public ObservationTime OwnClosureBegan { get; }
        public OwnClosureScope ClosureScope { get; }
        // [Constraint] non-null exactly for Session; the record's neutral session id and occurrence, never a browser
        //   type.
        public ObservedSession ClosureTarget { get; }
        // [Constraint] the exact session whose member or control connection a BoundaryObservation concerns (the
        //   browser box's loss session, mapped by id and occurrence): an observed identity, so it alone can tell the
        //   stop of an ended session from the loss of a current one. Null when the observation named none, and for
        //   every other kind. ClosureScope, ClosureTarget and OwnClosureBegan are context only and never stand in
        //   for it.
        // [Constraint] stored under history format version 2 (after the closure target in the lifecycle-fact frame); a
        //   fact read from a version 1 frame has Session null, meaning unknown. Two facts under one Identity are equal
        //   only if their Session is equal (both null, or the same id and occurrence).
        public ObservedSession Session { get; }
        public string Identity { get; }
        public LifecycleFactKind Kind { get; }
        public BoundaryKind Boundary { get; }
        public BoundaryObservationKind Observation { get; }
        public ObservedEffect Effect { get; }
        public TerminalDeliveryStanding Delivery { get; }
        public string ParticipantId { get; }
        // [Constraint] the exact process a Participant fact names, or the established process association supplied
        //   by a BoundaryObservation's source. A boundary association grants no ownership or cleanup authority.
        //   Null when that source established no process, and for every other kind.
        public ParticipantIdentity Participant { get; }
        // [Constraint] for a BoundaryObservation, the command whose operation's completion this loss made unknown, as
        //   its owning box attributed it (the box's operation answer names the loss that ended its provider call, and
        //   the producer copies the line's own CommandReference); ER resolves the whole committed reference:
        //   ExecutionId by the ASCII-case rule, AdmissionId and Sequence exactly. Null when no operation's completion
        //   was made unknown by this loss; never inferred from session,
        //   time order or the active command. A reference that resolves to no committed command is treated as absent.
        //   The meaning for every other kind is unchanged. It is stored, measured and compared as before.
        public CommandReference Command { get; }
        // [Constraint] when the fact was observed or, for LiveAuthorityEnded, first established by the recovery; never
        //   the unknown moment the authority was actually lost.
        public ObservationTime Observed { get; }
        // [Constraint] present only for LiveAuthorityEnded; null otherwise.
        public LiveAuthorityEnd AuthorityEnd { get; }
        // [Constraint] the history revision that committed this fact, stamped by the writer (any caller value is
        //   ignored); with a command's Admission.Revision it is the timeline's one merge key. Observed stays the
        //   original observation time.
        public long Revision { get; }
    }

    public enum BasisKind { Command, Lifecycle }

    // [Constraint] a typed reference to the one fact a terminal was elected from, in the record's own timeline: a
    //   command (FactId = its AdmissionId) or a lifecycle fact (FactId = its Identity). A Failed terminal elected at
    //   normal end (continued soft failures, or an unestablished command, REQ-042) has the NormalEnd fact as basis; the
    //   failures stay their own triggers. Never an evidence fact: evidence degradation, an Encoder boundary included,
    //   is never an automation basis (REQ-047).
    public sealed class TerminalBasis
    {
        public TerminalBasis(BasisKind kind, string factId) { Kind = kind; FactId = factId; }
        public BasisKind Kind { get; }
        public string FactId { get; }
    }

    public sealed class TerminalSnapshot
    {
        public TerminalSnapshot(string identity, TerminalOutcome outcome, long admittedThroughSequence, long revision, ObservationTime observed, TerminalBasis basis)
        { Identity = identity; Outcome = outcome; AdmittedThroughSequence = admittedThroughSequence; Revision = revision; Observed = observed; Basis = basis; }
        public string Identity { get; }
        public TerminalOutcome Outcome { get; }
        // [Constraint] the maximum command sequence admitted when this terminal was first elected: inclusive, zero
        //   when none, frozen with the terminal. It is not the last completed command, an elapsed-time bound or
        //   permission to issue an effect. Election is based on the committed command high water; later completions
        //   do not move it, and no admission follows the terminal.
        public long AdmittedThroughSequence { get; }
        public long Revision { get; }
        public ObservationTime Observed { get; }
        public TerminalBasis Basis { get; }
    }

    public sealed class LifecycleRequest
    {
        public LifecycleRequest(WriterGrant grant, LifecycleFact fact, MonotonicCut cut) { Grant = grant; Fact = fact; Cut = cut; }
        public WriterGrant Grant { get; }
        public LifecycleFact Fact { get; }
        public MonotonicCut Cut { get; }
    }

    public enum LifecycleStatus { Accepted, ExistingFact, AppendedAfterTerminal, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    public sealed class LifecycleAnswer
    {
        public LifecycleAnswer(LifecycleStatus status, LifecycleFact fact, TerminalSnapshot terminal, long revision, RefusalExplanation refusal) { Status = status; Fact = fact; Terminal = terminal; Revision = revision; Refusal = refusal; }
        public LifecycleStatus Status { get; }
        public LifecycleFact Fact { get; }
        public TerminalSnapshot Terminal { get; }
        public long Revision { get; }
        public RefusalExplanation Refusal { get; }
    }

    public sealed class BoundaryLossRequest
    {
        // [Constraint] no caller-supplied loss sources: the record elects only from its own committed facts plus what
        //   it verifies itself (the grant through BeginTail, the LiveEpoch from the frozen activation). Observed is
        //   when the recovery establishes the loss.
        public BoundaryLossRequest(WriterGrant recoveryGrant, ObservationTime observed, MonotonicCut cut) { RecoveryGrant = recoveryGrant; Observed = observed; Cut = cut; }
        public WriterGrant RecoveryGrant { get; }
        public ObservationTime Observed { get; }
        public MonotonicCut Cut { get; }
    }

    public enum BoundaryLossStatus { Elected, ExistingTerminal, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    public sealed class BoundaryLossAnswer
    {
        public BoundaryLossAnswer(BoundaryLossStatus status, TerminalSnapshot terminal, RefusalExplanation refusal) { Status = status; Terminal = terminal; Refusal = refusal; }
        public BoundaryLossStatus Status { get; }
        public TerminalSnapshot Terminal { get; }
        public RefusalExplanation Refusal { get; }
    }

    // [Constraint] the durable fact that this execution's command recording is closed: from Revision on, no command is
    //   admitted, issued, completed or marked uncertain. There is one live command stream per execution; a later writer
    //   never replays commands, so one closure fact is enough and no writer identity is kept.
    public sealed class CommandRecordingClosure
    {
        public CommandRecordingClosure(long revision, ObservationTime observed) { Revision = revision; Observed = observed; }
        public long Revision { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class CloseRecordingRequest
    {
        public CloseRecordingRequest(WriterGrant grant, ObservationTime observed, MonotonicCut cut) { Grant = grant; Observed = observed; Cut = cut; }
        public WriterGrant Grant { get; }
        public ObservationTime Observed { get; }
        public MonotonicCut Cut { get; }
    }

    public enum CloseRecordingStatus { Closed, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    public sealed class CloseRecordingAnswer
    {
        public CloseRecordingAnswer(CloseRecordingStatus status, CommandRecordingClosure closure) { Status = status; Closure = closure; }
        public CloseRecordingStatus Status { get; }
        public CommandRecordingClosure Closure { get; }
    }
}
