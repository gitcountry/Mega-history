// ◆ Owns one run's lifecycle from activation to release: standing, the deadline, every terminal source into one ending
//   course, delivery then release.
using System;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Owns: RunStanding (phase, live grant, owed facts, delivery standing), the one execution deadline and
    //   the ordering below.
    // [Constraint] Excludes: decide command stages or outcomes (Maintains_ExecutionRecord rules), command semantics
    //   (Executes_AuthoredLines), windows (Collects_BrowserFramesAndResourceSamples).
    // [Constraint] Protocol: Time: Activate, End and AwaitRelease use the incoming MonotonicCut unchanged. Only a line
    //   is a new operation: Execute takes one ReadClock reading the moment it arrives and passes its raw timestamp and
    //   the persisted observation of that same reading in LineContext (never a second arrival read); the line owner
    //   (Executes_AuthoredLines) stamps the line's one cut from that timestamp and its own budget snapshot (REQ-021),
    //   so this unit never reads or duplicates the authored timeout. The execution deadline
    //   bounds the line independently. An ending attempt started by the deadline callback or an OwedEndingProgress
    //   wake-up is its own operation with a fixed bound of
    //   10 s (the REQ-021 default, not the authored setting), stamped when that attempt starts.
    // [Constraint] Protocol: Activation: one startup attempt, holding the lifecycle attempt slot from before its first
    //   stage to after its last continuation (Startup fence). A call that cannot take the slot performs nothing:
    //   Uncertain while the phase is Starting (another attempt is running), otherwise the phase answer below. With an
    //   Unreleased predecessor (named by binding, or by invocation id when its binding was never learned:
    //   BindInvocation of that id), ReadSettlement(predecessor, its reported terminal, its ActivationAcknowledged,
    //   its OriginalHost), each passed unchanged into SettlementRequest, before acquiring anything (Settled on either
    //   basis passes); then BindInvocation(invocation id) (the record's pure,
    //   stable binding). If RunStanding holds a startup: another binding is Refused(Conflict); for the same binding the
    //   phase decides. Starting, deadline not lapsed: resume after the last established stage with the held grant and
    //   inputs, without re-reading the predecessor gate it already passed (external references or overrides that differ
    //   from the held inputs are Refused(Conflict)). Ending (the deadline course has begun): no startup stage runs;
    //   answer Failed with the binding (the startup-failure delivery exit below). Abandoning or Released:
    //   Refused(Closed). Otherwise, in order, each stage recorded through the guarded RunStanding writes
    //   (TryBeginStartup, TryHoldDeadline, TryHoldInputs, TryReach); a false guard after any external call stops the
    //   attempt without further writes: S1 Acquired: Acquire(that binding, Live); Acquired or Existing: TryBeginStartup
    //   holds the grant. Busy or Refused: answer Refused; Unavailable, Expired or Cancelled: answer it; nothing held,
    //   so the retry acquires again. S2 Prepared: right after S1 holds the grant, in the same attempt and before any
    //   cancellation, cut check or external call (so a held grant always has a running deadline and an idle host can
    //   always end), stamp the execution's MonotonicCut once from the process TimeProvider (bound = the execution
    //   duration), TryHoldDeadline, and ExecutionDeadline.Arm(binding, that cut) at once, so a blocking ResolvePolicy
    //   or Activate is already bounded (A34: the stop contract is held from this call). Then ResolvePolicy once; derive
    //   DeadlineCoordinates from the same stamp (ObservedDuration.ToPersistedUnits of its entry timestamp, ClockDomain
    //   from ReadClock, this clock's context): history only, never a live bound; build the ActivateRequest and
    //   TryHoldInputs. The execution's OwnedScope is derived, never allocated: (execution id, Execution), used by
    //   lines, capture and retirement. If the deadline course began while ResolvePolicy ran, TryHoldInputs is false: no
    //   inputs are held, no Activate is sent, the answer is Failed with the binding, and D4 later reads the activation
    //   Absent. From here the deadline course is the only timer; no retry restamps it and no later writer runs it. S3
    //   ActivationDurable, inside the startup fence: Activate(held inputs, this call's cut). Accepted, or Existing
    //   whose LiveEpoch is the held grant's epoch: durable. Uncertain or Unavailable: answer it, stage stays Prepared;
    //   the retry resends a new ActivateRequest envelope with all held semantic fields unchanged and this retry's
    //   incoming operation Cut (never a restamped execution deadline), and its owner (ActivatesAndIndexes_Executions)
    //   settles and compares it idempotently (Existing, Accepted or Refused). This unit holds no activation digest and
    //   runs no settlement read of its own. Expired or Cancelled: answer it, stage unchanged. Refused(Invalid) (nothing
    //   frozen): Abandon(NothingDurable), answer Refused. Refused(Conflict) (an earlier activation with another meaning
    //   holds this binding) or Refused(OriginalTenureEnded) (another host froze it): Abandon(OtherTenure), answer
    //   Refused; the execution is a later writer's to reconcile, and its commands are never replayed. StaleAuthority:
    //   Abandon(Fenced), answer Failed; the epoch fenced this host and the later writer holding it reconciles whatever
    //   is durable. S4 Complete, inside the startup fence: StartCapture(held grant, the held execution cut from S2
    //   unchanged as ExecutionCut, this call's cut); that cut also closes the resource series' sampling. Started or
    //   Degraded:
    //   TryReach(Complete) moves Starting to Admitting; answer Activated (Existing on a retry). Evidence faults never
    //   hold or fail startup: capture answers Degraded with its owed stages and retries them at later boundaries.
    //   Cancelled: answer it, stage unchanged. StaleAuthority or Refused (a stale or foreign grant; authority, not
    //   evidence): Abandon(Fenced) without a write, Kick, answer Failed with the binding. The later writer holding the
    //   newer epoch reconciles from recorded facts and the established end of the original live tenure, whose cause is
    //   unobserved; nothing here claims a host death, stop or disconnect. The runner gate keeps this binding as the
    //   unreleased predecessor until it reads Settled.
    // [Constraint] Protocol: Startup fence (one lifecycle, no resurrection): the whole startup attempt (S1 to S4 and
    //   every continuation) runs only while holding the lifecycle attempt slot, taken only while the phase is Starting
    //   and, once held, the deadline cut has not lapsed (elapsed first); the slot is kept until the last call has
    //   returned, including a store call that overran its cut (A32). So two Activate calls never both acquire, stamp,
    //   resolve policy or hold inputs. After each external call the guarded write decides: false (the deadline course
    //   moved the phase to Ending meanwhile) means no live setup follows: no further stage, no Admitting, answer Failed
    //   with the binding. What the late call established stays where its owner put it: a frozen activation is read by
    //   D4 (Found under this tenure: the Deadline fact and Failed terminal through the normal course), and a started
    //   capture is retired by ending step 2. Because D4 also needs the slot, its Absent or other-tenure reading can
    //   never overlap a startup call that could still freeze an activation, and once it has entered Abandoning no
    //   startup call can start: no activation is created after an absent read was used to abandon. D1 to D3 never take
    //   the slot and never wait for it. No line is admitted before Complete; nothing browser-side happens before
    //   capture starts. If the deadline lapses before Complete, the deadline course runs; before ActivationDurable its
    //   D4, holding the slot, first calls IExecutionRead.ReadExecution(binding): Found with a frozen activation whose
    //   LiveEpoch is the held grant's epoch: the normal course; Found with another LiveEpoch: Abandon(OtherTenure);
    //   Absent, or Found without an activation: Abandon(NothingDurable); Changing, Unavailable or Expired: D4 stays
    //   owed and the next attempt retries it (Owed progress). While a startup call holds the slot, D4 is likewise owed.
    //   No line is ever admitted after the deadline.
    // [Constraint] Protocol: Startup-failure delivery exit. A startup that ends Failed, Expired or by the deadline may
    //   still have a durable execution; its terminal is delivered on the same channel as any other. End before Complete
    //   never elects a terminal of its own and never a normal Succeeded: Starting answers Owed (the deadline course or
    //   an abandonment decides); Ending reports the terminal the deadline course established, or Owed until D4 is
    //   durable; Abandoning answers Refused with the cause. AwaitRelease{binding, reported terminal} records Delivered
    //   and runs the ending course as usual (Released once the handoff is bound and authority released). For
    //   Abandoning: NothingDurable answers Released once Release is established (there is nothing to settle);
    //   OtherTenure or Fenced answers Refused, and the runner gate stays closed for a later writer's settlement.
    // [Constraint] Protocol: Runner channel loss (L1). ObserveBoundary(Runner, Disconnected) from RuntimeChannelServer
    //   (a Retire frame or a transport loss of the authenticated peer) first calls
    //   RunStanding.TryLatchRunnerLoss(invocation id, observed), without the lifecycle attempt slot and without
    //   storage, so the report is never lost to a busy slot or to S1 still in flight, and answers Recorded once latched
    //   (a duplicate report answers Recorded too). Owed is answered only for an accepted observation whose durable work
    //   is still owed, never for a dropped one. Then: - S1 still in flight, or no startup held yet: the latch waits; a
    //   startup acquired for that invocation inherits it. An acquired grant is still held (TryBeginStartup) and S2
    //   still stamps and arms its deadline at once, so no grant leaks. - Starting, any stage: no further startup stage
    //   runs (TryHoldInputs and TryReach refuse once RunnerLost). The stage alone never proves nothing durable
    //   (Prepared may follow an S3 whose unknown reply froze an activation), so no abandonment is inferred from it. The
    //   startup ends by its original deadline: D4 reads ReadExecution under the slot (Found under this tenure: the
    //   Failed deadline terminal; Absent: Abandon(NothingDurable); unknown: owed). - Admitting: no line can arrive;
    //   the latch runs the Stop order's steps 1 and 2 at once (a line still in progress does not delay them) and the
    //   run ends by its own deadline course (J5), whose terminal is the deadline's. - Ending: the normal end or the
    //   deadline already holds; only delivery changes. Ending step 5 records TerminalDelivery(Undeliverable) from the
    //   latch, under the slot, even while the runner process is alive. Owed progress then reaches Release and the
    //   controller answers Retired; the runner gate stays closed until settled.
    // [Constraint] Protocol: Retirement (this host's process lifetime, owned here; the entry owns process exit):
    //   Retire(cut) answers from standing and writes no record: - Released: no slot is needed (none can be taken any
    //   more); retire OwedEndingProgress and ExecutionDeadline (bounded joins; any Owed join answers Owed), then
    //   Retired; - nothing acquired (no startup held: PredecessorUnsettled, S1 Busy, Refused or Unavailable, or no
    //   Activate at all): take the lifecycle attempt slot within the cut (Owed if a call still holds it), MarkReleased
    //   so no later call can start a startup, retire both Workers as above, then Retired; - a held startup, Admitting,
    //   Ending or Abandoning: Owed. Nothing is started, elected or delivered to end it sooner: a startup or an admitted
    //   run left by its runner ends by its own deadline course, and an owed ending or abandonment progresses through
    //   Owed progress, so this answer becomes Retired by itself. Retired is about this process only: it never opens the
    //   runner gate, never asserts the execution settled, and a binding this host acquired nothing for stays the
    //   operator's exact recovery when the gate names it.
    // [Constraint] Protocol: Abandon(cause) (startup ended with nothing more this host may write):
    //   RunStanding.TryEnterAbandoning(cause); then ExecutionDeadline.Retire within the operation's cut; then, once
    //   Retire has answered Retired, the release step of Owed progress (Release while holding the lifecycle attempt
    //   slot) if a grant is held. Retire Owed or Release Owed (a store or temporary tail still acting) is repeated by
    //   the next attempt; the grant already stale counts as released. This private host then serves no other
    //   invocation: every later Activate answers Refused(Closed), and nothing after Release writes.
    // [Constraint] Protocol: Timer lifetime: one IExecutionDeadline (received from this unit's composition) per
    //   lifecycle, armed only at S2 with the held execution cut. It is retired when the run enters Ending (any cause:
    //   the normal end's receipt, the deadline lapse or a loss election; a lapse during the ending course is no second
    //   terminal source) or Abandoning: Retire publishes Retired at once;
    //   from inside the deadline callback it never waits; from any other caller it joins a running callback within that
    //   caller's cut and answers Owed otherwise. Release waits for Retired. A retry, late callback or re-check never
    //   re-arms it: Arm after Retire answers false. Retire is never called while RunStanding is held (class L, never
    //   held across a call), so the callback can always reach RunStanding and finish.
    // [Constraint] Protocol: Losses: at each Execute entry, End and the deadline course, read Operates_BrowserSessions
    //   ReadBoundary after the last sequence and record each new loss as a BoundaryObservation with the loss's own
    //   received and source times, closure scope and closure start. ControlDisconnected maps to Chrome / Disconnected,
    //   MemberExited to Chrome / StopObserved and PageClosed to PageLifecycle / StopObserved. The fact's Command is the
    //   full CommandReference ILineExecution.AttributedCommand(the loss's sequence) answers, copied whole (execution
    //   id, admission id and sequence as that line's admission answered them): the returned line whose own answer's
    //   EndedByLoss named this loss, else null; never the active, latest or same-session command, and a loss recorded
    //   before an answer attributes it (read by the deadline course while the line ran, or received with nothing
    //   outstanding) is never rewritten. The loss's own session (id and occurrence) is kept on the fact, an ended
    //   session's exits included, so the record decides expected from necessary from typed facts. Session
    //   ClosureTarget maps by exact id/occurrence to ObservedSession; Execution has no session target and None claims
    //   no closure. Facts from the execution's own ending use Execution. Never derive context from timing proximity.
    //   At the normal end, the losses this box received before the End receipt (receipt ticks of one clock domain:
    //   an order of receipts, never of occurrence) are recorded before the frozen NormalEnd, and later ones append
    //   after the terminal, so stops the ending itself requested elect nothing; Operates_BrowserSessions publishes a
    //   loss that makes an operation's completion unknown before that operation answers, so a causal loss is always
    //   received before the End. The deadline course records its Deadline first; losses then append. An unreadable
    //   ReadBoundary keeps the reading owed (End Owed, TerminalOwed); it never stands for no loss. Chrome losses enter
    //   only through ReadBoundary at these three points (Execute entry, the normal end, the deadline course), never
    //   through ObserveBoundary in the middle of a line. A line's facts precede any loss: at Execute entry
    //   ILineExecution.SettleOwed runs first, and a loss is recorded and a line admitted only after it answers None;
    //   while it answers Owed, or Refused for a result or uncertainty, Execute answers Refused and records no loss. At
    //   the normal end a refused result or uncertainty holds the losses received before the receipt together with
    //   NormalEnd; a refused Participant alone holds nothing, since the result is recorded after it. So every stop is
    //   recorded after its EndSession's result is committed, or after a terminal, and the record needs no exemption
    //   for an EndSession still pending.
    // [Constraint] Protocol: Deadline course (A34). Steps D1 to D3 never wait for storage, for the lifecycle attempt
    //   slot or for any durable terminal work: D1 lapse detected, elapsed first; standing Ending (TryEnterEnding, from
    //   Starting or Admitting); no new admission and no further startup stage. D2 Intervene by the exact execution
    //   binding (the browser owns its outstanding operation; bounded, no storage; the stop is Requested, then Observed,
    //   Failed or Unknown in memory), as part of the Stop order's step 2, which D2 runs whole with the lapse as the
    //   cutoff. An operation still waiting for issuance never starts. D3
    //   IScriptStop.AnswerTimeout with a TimeoutNotice: Persistence Unconfirmed unless the terminal is already durable.
    //   D4, holding the lifecycle attempt slot (owed while a startup call or another attempt holds it):
    //   RecordLifecycle(Deadline) electing Failed, and the intervention fact. Then the shared ending course. Release
    //   still requires the durable terminal (OfferLiveHandoff reads it). The deadline callback is one operation: its
    //   cut is stamped when the callback starts, with the fixed 10 s ending-attempt bound (Time), and D4 plus the
    //   ending course make one bounded attempt within it. A step not established by then is left Owed in RunStanding,
    //   never retried in a loop; the next attempt resumes it from current standing (Owed progress: a public call or an
    //   OwedEndingProgress wake-up), each with its own cut. A store call already inside native work can still return
    //   after the cut (A32): the callback then stays running, a non-self Retire answers Owed, and Release waits for it.
    // [Constraint] Protocol: Stop order, shared by the normal end, the deadline, a loss election and runner loss. 1
    //   Close admission (class L in RunStanding: TryReceiveEnd, D1's TryEnterEnding, the loss election's
    //   TryEnterEnding, or the runner-loss latch). 2 Request every source and browser stop, storage-free and without
    //   the lifecycle attempt slot, before any wait: ICaptureControl.StopCaptureSources(binding, the frozen cutoff: the
    //   normal end's receipt, the lapse, the election's or the latch's observation), a nonblocking request and status
    //   with no cut or token that only calls the nonblocking ISeriesControl.Stop and IFrameStreamControl.RetireFrames;
    //   then IBrowserEffects.Intervene for an outstanding operation, which makes its closure and stop request first
    //   and returns with its observation, never waiting for a provider callback; then IBrowserSessions.RetireBrowser,
    //   which makes its closure and stop requests before it waits, then Controls_OwnedProcesses Retire; the last two
    //   are the first calls that may wait, only to observe joins, each within its own cut. By design the forced
    //   owned-process kill comes after RetireBrowser's wait (graceful close first), so "before any wait" holds for
    //   every capture and browser stop request, not for that kill. No step-2 call takes the
    //   slot, storage or a source's gate across a collaborator, so a sample read or its hand-off, a provider callback,
    //   an old store call (A32) or the slot, each held elsewhere, delays none of these requests, and step 2 never
    //   waits for a line in progress, whose provider stop it may need; on a store call's return the slot holder
    //   schedules owed progress (Ending). Closing admission and issuing the requests are not physical completion: a
    //   late completion of admitted work (an acting tick's sample, a frame before the cutoff, an opened protection's
    //   end, an A32 store answer) is kept, and the caller's lapse or cancellation never skips or cancels the requested
    //   cleanup, which each owner's own lifetime carries on. 3 Drain: an authored line still in progress, admitted
    //   boundary calls, an acting store call (A32) and every native tail are joined by their owners and stay Owed
    //   until actually joined, read from their status; later attempts re-drive the step-2 calls, which are
    //   idempotent. 4 Settle and finalise the known facts under the slot (the ending course). 5 Release only when its
    //   durable and physical obligations are established.
    // [Constraint] Protocol: Normal end. End's first act, with neither slot nor storage, is RunStanding.TryReceiveEnd,
    //   which reads the receipt timestamp and compares it, elapsed first, with the original execution cut inside its
    //   class-L gate, the gate D1 also takes, so whoever holds the gate first also holds the earlier reading. Held:
    //   Ending, the timer retired, the NormalEnd fact frozen with Observed = the receipt observation (built from that
    //   frozen timestamp in the held clock domain, UTC unavailable), and the Stop order from step 2, whatever the
    //   boundary reading or persistence later does.
    //   Lapsed at receipt: no normal end; End enters the deadline course itself (D1) when the timer callback is late,
    //   and reports that course. The normal end's terminal step (ending course step 1) waits for the line still in
    //   progress, if any, to return, then records SettleOwed's owed line facts, the losses received before the
    //   receipt, then the frozen NormalEnd; while any is owed, End answers Owed with blockers (TerminalOwed,
    //   LineFactsOwed), never an assumed no-loss or Succeeded. A permanently refused owed line result or uncertainty
    //   (LineFactRefused) keeps NormalEnd and the losses received before the receipt unrecorded: no false terminal;
    //   authority and release stay held, visible as End's and AwaitRelease's blockers and as host Retire Owed, until
    //   the operator acts.
    // [Constraint] Protocol: Ending course, shared by the normal end, the deadline and an established loss once the
    //   Stop order's step 2 has been requested; each step needs its predecessors established and is re-read from
    //   current standing on retry. Re-drive capture and browser retirement on later attempts; no cleanup, handoff or
    //   release before capture AND browser are Retired; this never creates a sibling construction edge:
    //   1 terminal durable (normal end: as Normal end above; deadline: D4; loss: its election) 2 late facts: SettleOwed
    //   again, then the losses received after the receipt or the lapse (append) 3 RetireCapture, once no authored line
    //   is in progress, so that line's frozen closing boundary is admitted first (terminal boundary = the frozen
    //   cutoff, which never moves; TerminalBasis = the terminal's Basis, null for Succeeded, and the class of that
    //   ending: Deadline ExecutionTimeout, boundary loss InterruptionOrBoundaryLoss, a blocking or threshold command
    //   its class, NormalEnd none; capture maps the basis to its trigger source), re-driving RetireBrowser (closes
    //   every page and owned Chrome process and joins outstanding operation/cancellation tails; Owed blocks release
    //   even with zero page uses/processes; no authored EndSession after the terminal) and Controls_OwnedProcesses
    //   Retire until Retired
    //   4 RecordLifecycle(Cleanup: Observed, Failed or Unknown); while Cleanup is not Observed, each later attempt
    //   re-drives step 3's retirement (closing and retiring are idempotent) and step 4, whose equal effect is
    //   ExistingFact, so the record holds one fact per change, not per attempt; the existing 60 s wake-up bound
    //   applies, and a host that dies first leaves it to the later writer
    //   5 RecordLifecycle(TerminalDelivery: Delivered on AwaitRelease; Undeliverable on an observed runner exit or
    //   channel loss)
    //   6 CloseCommandRecording, once the authored line in progress (if any) has returned and SettleOwed, run again
    //   here, answers None (a fact Run could not make durable is owed there, never in LineInProgress)   7
    //   OfferLiveHandoff, passing
    //   TemporaryFramesRemoved from step 3's RetireCapture answer (Retired with no deferred file and no temporary
    //   operation acting)
    //   8 Release, once ExecutionDeadline.Retire has answered Retired: the release step of Owed progress
    //   9 Kick (non-blocking): Enqueued or Busy is reported, never awaited. Busy means this host's one launch attempt
    //   is still acting; the handoff bound at step 7 stays durably owed for that worker's census or a later trigger.
    //   The launch tail is not this owner's: the entry retires the kick. An Owed step stops the later steps and is
    //   reported; nothing after Release writes.
    // [Constraint] Protocol: Owed progress (ending and abandonment), owned here, within this private host: - Every
    //   attempt, whoever starts it (End, AwaitRelease, the deadline callback, an OwedEndingProgress wake-up,
    //   ObserveBoundary's durable recording, host retirement), first takes RunStanding.TryBeginLifecycleAttempt;
    //   without it, it performs nothing durable, answers Owed from current standing and relies on the slot holder's
    //   Schedule, so public calls, startup calls and wake-ups never duplicate a step or overlap native work. A runner
    //   channel loss is latched before this and never depends on the slot. - An attempt is one operation with its own
    //   cut (a public call's incoming cut; a callback or wake-up: the fixed 10 s ending-attempt bound). It re-reads
    //   standing, runs the owed steps in order and stops at the first one still Owed. - When it returns with a step
    //   owed in Ending or Abandoning (the startup attempt included, when the deadline course began while it held the
    //   slot), it calls OwedEndingProgress.Schedule(binding, established, attempt), where `established` is the bit this
    //   attempt passes to EndLifecycleAttempt: true when it established at least one step. One wake-up after a bounded
    //   backoff; the wake-up runs one attempt; no loop, no busy wait. - Delivery owed with no AwaitRelease:
    //   RunStanding.RunnerLost (the latched channel loss) records Undeliverable; otherwise the attempt reads
    //   IHostObservation.ObserveProcesses for the held Runner: Exited records Undeliverable; Alive or Unknown leaves
    //   delivery owed (a runner still connected still owes AwaitRelease). - Steps are records, retirements and release
    //   only: no browser or authored effect is retried (RetireBrowser only closes), and the handoff never waits for
    //   video. - Storage that never recovers stays Owed: at most one wake-up per 60 s and one attempt at a time, the
    //   blockers reported to any later call, authority kept because no durable terminal exists. A later writer sees
    //   Busy, which is true. - Release step, always inside an attempt that holds the slot: IExecutionAuthority.Release.
    //   Owed or Retained (a temporary or store tail still acting, A32 included; Retained: the release could not be
    //   confirmed): the phase is unchanged, AwaitRelease never answers Released, and the attempt schedules a wake-up
    //   like any owed step, so progress survives every Owed release with no caller. Released (or the grant already
    //   stale): RunStanding.MarkReleased publishes the terminal phase, then OwedEndingProgress.Retire (from inside a
    //   wake-up it does not wait for itself; otherwise bounded, and Owed only means a wake-up that cannot act is still
    //   unwinding), then the slot is dropped. TryBeginLifecycleAttempt answers false once Released, Schedule and Arm
    //   answer false after their Retire, and authority admission is already closed, so a wake-up or callback that was
    //   queued earlier finds nothing it may do. Host retirement retires both received wakes within its cut (their
    //   Retired includes disposing their timers); the kick's launch attempt is retired by the entry through
    //   IKickRetirement, never here.
    internal sealed class ExecutionLifecycle : IRunControl
    {
        internal ExecutionLifecycle(ILineExecution lines, IExecutionAuthority authority, IExecutionActivation activation, IExecutionHistoryRecord history, IExecutionRead read, IPolicyResolutionRead policy, IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, ILiveHandoff handoff, IWorkKick kick, IOwnedProcessControl processes, IHostObservation observation, IExecutionDeadline deadline, IOwedEndingProgress progress, string holder, TimeProvider time) { throw new NotImplementedException(); }
        public RunActivationAnswer Activate(RunActivationRequest request, IScriptStop stop, CancellationToken cancellation) { throw new NotImplementedException(); }
        public LineAnswer Execute(ExecuteRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ObservationAnswer ObserveBoundary(BoundaryObservationRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public EndAnswer End(EndRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ReleaseAnswer AwaitRelease(AwaitReleaseRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public RunRetireAnswer Retire(RunRetireRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
