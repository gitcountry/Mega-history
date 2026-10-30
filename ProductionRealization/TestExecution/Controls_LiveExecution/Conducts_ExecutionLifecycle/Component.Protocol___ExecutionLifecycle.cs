// ◆ Owns one run's lifecycle from activation to release: standing, the deadline, every terminal source into one ending
//   course, delivery then release.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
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
    //   is a new operation: Execute takes one ReadClock reading the moment it arrives and passes its Timestamp and its
    //   Observed in LineContext (never a second arrival read); the line owner (Executes_AuthoredLines) stamps the
    //   line's one cut from that timestamp and its own budget snapshot (REQ-021), so this unit never reads or
    //   duplicates the authored timeout. The execution deadline bounds the line independently. An ending attempt
    //   started by the deadline callback or an OwedEndingProgress wake-up is its own operation with a fixed bound of
    //   10 s (the REQ-021 default, not the authored setting), stamped when that attempt starts.
    // [Constraint] Protocol: Activation: one startup attempt, holding the lifecycle attempt slot from before its first
    //   stage to after its last continuation (Startup fence). Before the slot, LifecycleTranslation.Settings gives
    //   the effective settings, the only ones stamped, compared on a retry and frozen: the REQ-021 and REQ-020
    //   defaults where not overridden; an override out of range is Refused(Invalid), nothing acquired, never
    //   clamped. A call that cannot take the slot performs nothing:
    //   Refused(Conflict) for another invocation than this host's (that request only: the held or acquiring startup
    //   is untouched), Uncertain while the phase is Starting (another attempt is running), otherwise the phase answer
    //   below. With an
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
    //   attempt without further writes: S1 Acquired: TryBeginAcquisition publishes the acquisition-attempt fact (false:
    //   another invocation is this host's, Refused(Conflict), nothing acquired), then Acquire(that binding, Live);
    //   Acquired or Existing: TryBeginStartup
    //   holds the grant. Busy or Refused: answer Refused; Unavailable, Expired or Cancelled: answer it; nothing held,
    //   so the retry acquires again. S2 Prepared: right after S1 holds the grant, in the same attempt and before any
    //   cancellation, cut check or external call (so a held grant always has a running deadline and an idle host can
    //   always end), stamp the execution's MonotonicCut once from the process TimeProvider (bound = the effective
    //   execution duration), TryHoldDeadline, and ExecutionDeadline.Arm(binding, that cut) at once, so a blocking
    //   ResolvePolicy or Activate is already bounded (A34: the stop contract is held from this call). Then ResolvePolicy once; derive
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
    // [Constraint] Protocol: Activation binding. BindInvocation only derives an identity, no evidence of acquisition.
    //   An answer names that binding only once its execution's acquisition may have begun: S1 publishes the
    //   acquisition-attempt fact in RunStanding, inside the slot and before crossing Acquire, and never clears it, so
    //   a no-slot Activate of the same invocation keeps that possible work while Acquire is in flight and after it
    //   returned, granted, refused or unknown. Before the fact every answer carries a null binding and Policy: the
    //   predecessor read's PredecessorUnsettled, Expired and Cancelled and an invalid or conflicting precondition
    //   included. After the fact a same-invocation retry names it on every answer, the predecessor read's included
    //   (a retry with no held startup reads the gate again). Null never proves the invocation did not activate. A
    //   conflicting invocation never receives this host's binding or frozen Policy. Activated and Existing carry the
    //   completed startup's exact binding.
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
    // [Constraint] Protocol: Runner channel loss (L1). ObserveBoundary's one producer is the authenticated runner
    //   channel (RuntimeChannelServer: a Retire frame or a transport loss of the authenticated peer). An accepted
    //   Runner Disconnected first calls RunStanding.TryLatchRunnerLoss(invocation id, observed), without the lifecycle
    //   attempt slot and without storage, so the report is never lost to a busy slot or to S1 still in flight, and
    //   answers Recorded once latched (a duplicate report answers Recorded too). It never answers Owed: the latch's
    //   durable consequence, TerminalDelivery(Undeliverable), is ending step 5's. Unsupported input and one for
    //   another invocation or binding are Ignored. Then: - S1 still in flight, or no startup held yet: the latch waits;
    //   a startup acquired for that invocation inherits it. An acquired grant is still held (TryBeginStartup) and S2
    //   still stamps and arms its deadline at once, so no grant leaks. - Starting, any stage: no further startup stage
    //   runs (TryHoldInputs and TryReach refuse once RunnerLost). The stage alone never proves nothing durable
    //   (Prepared may follow an S3 whose unknown reply froze an activation), so no abandonment is inferred from it. The
    //   startup ends by its original deadline: D4 reads ReadExecution under the slot (Found under this tenure: the
    //   Failed deadline terminal; Absent: Abandon(NothingDurable); unknown: owed). - Admitting: no line can arrive;
    //   the latch runs the Stop order's steps 1 and 2 at once (a line still in progress does not delay them) as
    //   requests only, with a zero wait bound, so the report is answered without waiting for any join (later attempts
    //   re-drive and join), and the run ends by its own deadline course (J5), whose terminal is the deadline's. -
    //   Ending: the normal end or the deadline already holds; only delivery changes. The latch leaves that change to an
    //   attempt (the slot holder's or a scheduled wake-up), never one run on the reporting thread; ending step 5 then
    //   records TerminalDelivery(Undeliverable) from the latch, under the slot, even while the runner process is
    //   alive. Owed progress then reaches Release and the controller answers Retired; the runner gate stays closed
    //   until settled.
    // [Constraint] Protocol: Retirement (this host's process lifetime, owned here; the entry owns process exit):
    //   Retire(cut) answers from standing and writes no record: - Released: no slot is needed (none can be taken any
    //   more), but the releasing attempt may still be finishing its kick, so Owed while it holds the slot; then
    //   retire OwedEndingProgress and ExecutionDeadline (bounded joins; any Owed join answers Owed), then
    //   Retired; - no startup held (PredecessorUnsettled; an S1 answer without a grant, whose possible acquisition
    //   the answer's binding still names (Activation binding); or no Activate at all): take the lifecycle attempt
    //   slot within the cut (Owed if a call still holds it), MarkReleased so no later call can start a startup,
    //   retire both Workers as above, then Retired; - a held startup, Admitting,
    //   Ending or Abandoning: Owed. Nothing is started, elected or delivered to end it sooner: a startup or an admitted
    //   run left by its runner ends by its own deadline course, and an owed ending or abandonment progresses through
    //   Owed progress, so this answer becomes Retired by itself. Retired is about this process only: it never opens the
    //   runner gate, never asserts the execution settled, and a binding this host holds no startup for stays the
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
    //   caller's cut and answers Owed otherwise. Release waits for Retired, asked by the releasing attempt itself: an
    //   answer from inside the callback counts only for a release that callback makes, so a release by any other
    //   thread joins a callback still running its D2 or D3. A retry, late callback or re-check never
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
    //   while it answers anything else Execute answers Refused and records no loss. At the normal end a refused result
    //   or uncertainty holds the losses received before the receipt together with NormalEnd. A refused Participant
    //   alone (OwedLineFacts.RefusedParticipantOnly, consumed as Executes_AuthoredLines declares it with SettleOwed's
    //   offered Constraint) holds no terminal election: those losses and NormalEnd follow, while new admission and
    //   close, handoff and release stay held (LineFactRefused). So every stop is recorded after its EndSession's
    //   result is committed, or after a terminal, and the record needs no exemption for an EndSession still pending.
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
    //   current standing on retry, except that a definitive line-fact refusal at step 2 does not gate the physical
    //   steps 3 to 5 (step 6's own settlement check holds close, handoff and release). Re-drive capture and browser
    //   retirement on later attempts; no handoff or release before capture and owned processes are Retired. No step
    //   of this course waits on a browser retirement still Owed (it is reported and re-driven: step 4), but release
    //   is still held by the handoff owner while cleanup is unobserved; this never creates a sibling construction
    //   edge:
    //   1 terminal durable (normal end: as Normal end above; deadline: D4; loss: its election) 2 late facts: SettleOwed
    //   again, then the losses received after the receipt or the lapse (append) 3 RetireCapture, once no authored line
    //   is in progress, so that line's frozen closing boundary is admitted first (source cutoff = the frozen cutoff,
    //   which never moves; Terminal = the actual TerminalSnapshot, Succeeded included, and the TerminalClass step 3
    //   translates from its selected basis; capture maps that basis to its trigger source; with no terminal see
    //   Normal end's no-terminal retirement), re-driving RetireBrowser (closes
    //   every page and owned Chrome process and joins outstanding operation/cancellation tails; its Owed, also with
    //   zero page uses/processes, is reported, never a gate (step 4); no authored EndSession after the terminal) and
    //   Controls_OwnedProcesses Retire until Retired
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
    //   RunStanding.RunnerLost (the latched channel retirement/loss) records Undeliverable; an independently found
    //   Exited held Runner with an actual supplied finding also records Undeliverable. Alive, Unknown or NotPresent
    //   leaves delivery owed (a runner still connected still owes AwaitRelease). The neutral process probe runs on
    //   each existing ending turn until its first conclusive standing, independently of both latch and delivery;
    //   its optional record never adds a blocker or grants cleanup ownership. - Steps are records, retirements and release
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
    // [Constraint] Calls that carry no cut: Execute's entry steps (SettleOwed, ReadBoundary and the loss records
    //   before its line) run within the held execution cut, which already bounds every line (REQ-021); an ending
    //   step started by Execute, ObserveBoundary, the deadline callback or a wake-up runs as its own attempt with the
    //   fixed 10 s ending-attempt bound (Time).
    // [Constraint] Clock absence (IHostObservation.ReadClock answers null only when no raw reading was established;
    //   a returned reading always carries its actual raw Timestamp): Execute and AwaitRelease each take their one
    //   reading on arrival, and S2 one for the activation's observation and DeadlineCoordinates. A null reading
    //   manufactures no 0, endpoint reading, domain or effect budget and issues no new effect; the facts actually known
    //   stay on their unestablished or owed course: Execute answers Refused and runs nothing, S2 answers Unavailable
    //   before ResolvePolicy, AwaitRelease records no delivery, and a Cleanup or closing observation stays owed. A
    //   reading whose domain is unestablished is passed on unchanged, never compared as established.
    // [Constraint] Line fault (Root's line-fault ruling 1): a line that ends with no truthful final answer, whether its
    //   Run threw (no answer to freeze) or the line owner answered Unestablished (its result, uncertainty, admission
    //   or retry read-back could not be settled into one), leaves its admission, attempt and facts in the line
    //   owner's custody, settled by ILineExecution.SettleOwed's exact read-back, which the normal end and the ending
    //   course consume. The lifecycle latches line admission closed (RunStanding.TryLatchLineFault, class L),
    //   requests the Stop order's step 2 at once as requests only, before any storage call or wait, from the fault's
    //   own frozen reading (the source cutoff only, never a NormalEnd receipt or a terminal cause), and answers
    //   Unestablished with Stop: a thrown Run gets the lifecycle's own answer, a returned one keeps the line owner's
    //   (both as in Line answer below). It invents no terminal, result, NotPerformed or ProviderLost, adds no
    //   line-fault elector and replays nothing: the run ends by a real End's normal end or, without one, by the
    //   original execution deadline; every later Execute is refused, as the line owner itself refuses every later Run
    //   after a thrown exit.
    // [Constraint] Line answer (D2): the runner gets the line owner's own status and message, never rewritten to
    //   Terminal, which stays reserved for a terminal this line's own command elected (an owner answer carrying one
    //   is kept whole). An actual terminal established independently of the line (the deadline's while the line ran,
    //   a loss election, another command's election) is carried with that status: Terminal its durable snapshot,
    //   Durable, Continuation Stop, since the run has ended and no further line can follow. Once the ending has begun
    //   with no durable terminal yet, the answer is Stop and Unconfirmed with no snapshot; otherwise it is unchanged.
    //   Rewriting the status would erase the line's own established result and claim its command elected the end;
    //   dropping the terminal would hide an established fact the runner needs for its End and AwaitRelease exit.
    // [Constraint] Collaborator exceptions: one thrown inside an ending or abandonment attempt leaves that step owed
    //   with its frozen facts kept, and the holder schedules a wake-up as for any owed step; one thrown by a Stop order
    //   step-2 request skips only that request, which later attempts re-drive. An Execute entry step that throws
    //   admits no line (Refused); its frozen losses stay pending.
    internal sealed class ExecutionLifecycle : IRunControl
    {
        private static readonly TimeSpan EndingAttemptBound = TimeSpan.FromSeconds(10);
        private const string NotThisRun = "not this host's run";
        private const string NotAdmitting = "the run is not admitting lines";
        private const string NoArrivalReading = "no arrival clock reading was established";
        private const string AttemptBusy = "another lifecycle attempt holds the run";
        private const string LineFactsHeld = "an earlier line's facts are not yet durable";
        private const string BoundaryOwed = "the browser boundary reading or a loss record is owed";
        private const string RunEnded = "the run has ended";
        private const string LineRunning = "another authored line is in progress";
        private const string EntryFailed = "an entry step failed before the line was admitted";
        private const string AdmissionClosed = "line admission is closed after a line ended without an answer";
        private const string LineEnded = "the line ended without an answer; its outcome is not established and the run is stopping";

        private readonly ILineExecution _lines;
        private readonly IExecutionAuthority _authority;
        private readonly IExecutionActivation _activation;
        private readonly IExecutionHistoryRecord _history;
        private readonly IExecutionRead _read;
        private readonly IPolicyResolutionRead _policy;
        private readonly IBrowserSessions _sessions;
        private readonly IBrowserEffects _effects;
        private readonly ICaptureControl _capture;
        private readonly ILiveHandoff _handoff;
        private readonly IWorkKick _kick;
        private readonly IOwnedProcessControl _processes;
        private readonly IOwnedProcessRead _processRead;
        private readonly IHostObservation _observation;
        private readonly IExecutionDeadline _deadline;
        private readonly IOwedEndingProgress _progress;
        private readonly string _holder;
        private readonly TimeProvider _time;
        private readonly ExecutionReadPageBudget _readPageBudget;
        private readonly ExecutionReadWorkBudget _readWorkBudget;
        private readonly RunStanding _standing;

        internal ExecutionLifecycle(ILineExecution lines, IExecutionAuthority authority, IExecutionActivation activation, IExecutionHistoryRecord history, IExecutionRead read, IPolicyResolutionRead policy, IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, ILiveHandoff handoff, IWorkKick kick, IOwnedProcessControl processes, IOwnedProcessRead processRead, IHostObservation observation, IExecutionDeadline deadline, IOwedEndingProgress progress, string holder, TimeProvider time, ExecutionReadPageBudget readPageBudget, ExecutionReadWorkBudget readWorkBudget)
        {
            if (lines == null) throw new ArgumentNullException(nameof(lines));
            if (authority == null) throw new ArgumentNullException(nameof(authority));
            if (activation == null) throw new ArgumentNullException(nameof(activation));
            if (history == null) throw new ArgumentNullException(nameof(history));
            if (read == null) throw new ArgumentNullException(nameof(read));
            if (policy == null) throw new ArgumentNullException(nameof(policy));
            if (sessions == null) throw new ArgumentNullException(nameof(sessions));
            if (effects == null) throw new ArgumentNullException(nameof(effects));
            if (capture == null) throw new ArgumentNullException(nameof(capture));
            if (handoff == null) throw new ArgumentNullException(nameof(handoff));
            if (kick == null) throw new ArgumentNullException(nameof(kick));
            if (processes == null) throw new ArgumentNullException(nameof(processes));
            if (processRead == null) throw new ArgumentNullException(nameof(processRead));
            if (observation == null) throw new ArgumentNullException(nameof(observation));
            if (deadline == null) throw new ArgumentNullException(nameof(deadline));
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            if (holder == null) throw new ArgumentNullException(nameof(holder));
            if (time == null) throw new ArgumentNullException(nameof(time));
            _lines = lines;
            _authority = authority;
            _activation = activation;
            _history = history;
            _read = read;
            _policy = policy;
            _sessions = sessions;
            _effects = effects;
            _capture = capture;
            _handoff = handoff;
            _kick = kick;
            _processes = processes;
            _processRead = processRead;
            _observation = observation;
            _deadline = deadline;
            _progress = progress;
            _holder = holder;
            _time = time;
            _readPageBudget = readPageBudget;
            _readWorkBudget = readWorkBudget;
            _standing = new RunStanding(time);
        }

        public RunActivationAnswer Activate(RunActivationRequest request, IScriptStop stop, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (string.IsNullOrEmpty(request.InvocationId) || request.Predecessor == null || stop == null) return Activation(RunActivationStatus.Refused, null, RefusalExplanation.Invalid);
            ExecutionBinding binding = _activation.BindInvocation(request.InvocationId);
            LifecycleSettings settings = LifecycleTranslation.Settings(request);
            if (settings == null) return Activation(RunActivationStatus.Refused, binding, RefusalExplanation.Invalid);
            if (!_standing.TryBeginLifecycleAttempt()) return Unstarted(request.InvocationId, binding);
            var attempt = new Attempt(request.Cut, cancellation);
            try
            {
                return Startup(request, stop, binding, settings, attempt);
            }
            finally
            {
                Finish(attempt);
            }
        }

        public LineAnswer Execute(ExecuteRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            ClockReading arrival = _observation.ReadClock();
            return Line(request, arrival, cancellation);
        }

        public ObservationAnswer ObserveBoundary(BoundaryObservationRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (request.Boundary != BoundaryKind.Runner || request.Observation != BoundaryObservationKind.Disconnected || request.Observed == null) return ObservationAnswer.Ignored;
            StartupStanding held = _standing.Startup;
            if (request.Binding != null && held != null && !held.Names(request.Binding)) return ObservationAnswer.Ignored;
            string invocation = request.InvocationId;
            if (invocation == null)
            {
                if (held == null || !held.Names(request.Binding)) return ObservationAnswer.Ignored;
                invocation = _standing.InvocationId;
                if (invocation == null) return ObservationAnswer.Ignored;
            }
            bool duplicate = _standing.RunnerLost;
            if (!_standing.TryLatchRunnerLoss(invocation, request.Observed)) return ObservationAnswer.Ignored;
            if (duplicate) return ObservationAnswer.Recorded;
            held = _standing.Startup;
            RunPhase phase = _standing.Phase;
            if (held != null && phase == RunPhase.Admitting) StopSources(held, request.Observed, RequestOnlyCut(), CancellationToken.None);
            else if (phase == RunPhase.Ending) Nudge();
            return ObservationAnswer.Recorded;
        }

        public EndAnswer End(EndRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            StartupStanding held = _standing.Startup;
            if (held == null || !held.Names(request.Binding)) return new EndAnswer(EndStatus.Refused, null, true, ImmutableArray<ReleaseBlocker>.Empty, null);
            if (_standing.TryReceiveEnd())
            {
                ObservationTime receipt = Cutoff(held);
                RetireDeadline(held.Binding, request.Cut, cancellation);
                StopSources(held, receipt, request.Cut, cancellation);
            }
            else EnterDeadline(request.Cut, cancellation);
            if (_standing.Phase == RunPhase.Ending) RunAttempt(request.Cut, cancellation);
            return EndReport();
        }

        public ReleaseAnswer AwaitRelease(AwaitReleaseRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            ClockReading arrival = _observation.ReadClock();
            StartupStanding held = _standing.Startup;
            if (held == null || !held.Names(request.Binding)) return new ReleaseAnswer(ReleaseStatus.Refused, ImmutableArray<ReleaseBlocker>.Empty, null);
            AbandonCause? abandoned = _standing.Abandoned;
            if (abandoned.HasValue)
            {
                if (abandoned.Value != AbandonCause.NothingDurable) return new ReleaseAnswer(ReleaseStatus.Refused, ImmutableArray<ReleaseBlocker>.Empty, _standing.LastFault);
                if (_standing.Phase != RunPhase.Released) RunAttempt(request.Cut, cancellation);
                return ReleaseReport();
            }
            if (_standing.Fenced) return new ReleaseAnswer(ReleaseStatus.Refused, ImmutableArray<ReleaseBlocker>.Empty, _standing.LastFault);
            RunPhase phase = _standing.Phase;
            if (phase != RunPhase.Ending && phase != RunPhase.Released) return new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.TerminalOwed), _standing.LastFault);
            if (phase == RunPhase.Ending && _standing.Terminal == null) RunAttempt(request.Cut, cancellation);
            TerminalSnapshot terminal = _standing.Terminal;
            if (terminal == null) return new ReleaseAnswer(ReleaseStatus.Owed, TerminalBlockers(), _standing.LastFault);
            if (!string.Equals(terminal.Identity, request.TerminalIdentity, StringComparison.Ordinal)) return new ReleaseAnswer(ReleaseStatus.Refused, ImmutableArray<ReleaseBlocker>.Empty, null);
            if (_standing.Delivery == TerminalDeliveryStanding.None && arrival != null && arrival.Observed != null) _standing.RecordDelivery(TerminalDeliveryStanding.Delivered, arrival.Observed);
            if (_standing.Phase != RunPhase.Released) RunAttempt(request.Cut, cancellation);
            return ReleaseReport();
        }

        public RunRetireAnswer Retire(RunRetireRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (cancellation.IsCancellationRequested) return new RunRetireAnswer(RunRetireStatus.Cancelled);
            if (_standing.Phase != RunPhase.Released)
            {
                if (_standing.Startup != null || _standing.Phase != RunPhase.Starting) return new RunRetireAnswer(RunRetireStatus.Owed);
                if (!_standing.TryBeginLifecycleAttempt()) return new RunRetireAnswer(RunRetireStatus.Owed);
                bool unheld;
                try
                {
                    unheld = _standing.Startup == null && _standing.Phase == RunPhase.Starting;
                    if (unheld) _standing.MarkReleased();
                }
                finally
                {
                    _standing.EndLifecycleAttempt(false);
                }
                if (!unheld) return new RunRetireAnswer(RunRetireStatus.Owed);
            }
            else if (_standing.LifecycleAttemptInProgress) return new RunRetireAnswer(RunRetireStatus.Owed);
            StartupStanding held = _standing.Startup;
            ExecutionBinding binding = held == null ? null : held.Binding;
            WorkerRetireAnswer progress = _progress.Retire(binding, request.Cut, cancellation);
            WorkerRetireAnswer deadline = _deadline.Retire(binding, request.Cut, cancellation);
            bool retired = progress == WorkerRetireAnswer.Retired && deadline == WorkerRetireAnswer.Retired;
            return new RunRetireAnswer(retired ? RunRetireStatus.Retired : RunRetireStatus.Owed);
        }

        // [Constraint] S1 to S4 and their continuation, holding the slot: the predecessor gate only before any
        //   startup is held, then the acquisition-attempt fact for BindInvocation's binding, Acquire, and at once the
        //   cut stamp, TryHoldDeadline and the stop contract; then Continue.
        private RunActivationAnswer Startup(RunActivationRequest request, IScriptStop stop, ExecutionBinding binding, LifecycleSettings settings, Attempt attempt)
        {
            StartupStanding held = _standing.Startup;
            if (held != null) return Resume(request, binding, held, settings, attempt);
            if (_standing.Phase != RunPhase.Starting) return Activation(RunActivationStatus.Refused, binding, RefusalExplanation.Closed);
            RunnerPredecessor predecessor = request.Predecessor;
            if (predecessor.Standing == PredecessorStanding.Unreleased)
            {
                ExecutionBinding earlier = predecessor.Execution;
                if (earlier == null)
                {
                    if (string.IsNullOrEmpty(predecessor.InvocationId)) return Activation(RunActivationStatus.Refused, binding, RefusalExplanation.Invalid);
                    earlier = _activation.BindInvocation(predecessor.InvocationId);
                }
                SettlementAnswer settlement = _handoff.ReadSettlement(new SettlementRequest(earlier, predecessor.ReportedTerminalIdentity, predecessor.ActivationAcknowledged, predecessor.Host, request.Cut), attempt.Cancellation);
                if (settlement == null || settlement.Status != SettlementStatus.Settled)
                {
                    if (settlement != null && settlement.Status == SettlementStatus.Expired) return Activation(RunActivationStatus.Expired, binding, RefusalExplanation.None);
                    if (settlement != null && settlement.Status == SettlementStatus.Cancelled) return Activation(RunActivationStatus.Cancelled, binding, RefusalExplanation.None);
                    return Activation(RunActivationStatus.PredecessorUnsettled, binding, RefusalExplanation.None);
                }
            }
            if (!_standing.TryBeginAcquisition(request.InvocationId, binding)) return Activation(RunActivationStatus.Refused, binding, RefusalExplanation.Conflict);
            AcquireResult acquired = _authority.Acquire(new AcquireRequest(binding, _holder, GrantPurpose.Live, request.Cut), attempt.Cancellation);
            if (acquired == null) return Activation(RunActivationStatus.Unavailable, binding, RefusalExplanation.None);
            switch (acquired.Status)
            {
                case AcquireStatus.Acquired:
                case AcquireStatus.Existing:
                    break;
                case AcquireStatus.Busy: return Activation(RunActivationStatus.Refused, binding, RefusalExplanation.None);
                case AcquireStatus.Refused: return Activation(RunActivationStatus.Refused, binding, LifecycleTranslation.Explain(acquired.Refusal));
                case AcquireStatus.Expired: return Activation(RunActivationStatus.Expired, binding, RefusalExplanation.None);
                case AcquireStatus.Cancelled: return Activation(RunActivationStatus.Cancelled, binding, RefusalExplanation.None);
                default: return Activation(RunActivationStatus.Unavailable, binding, RefusalExplanation.None);
            }
            WriterGrant grant = acquired.Grant;
            if (grant == null) return Activation(RunActivationStatus.Unavailable, binding, RefusalExplanation.None);
            if (!_standing.TryBeginStartup(request.InvocationId, binding, grant, request.Runner))
            {
                _authority.Release(new ReleaseRequest(grant, request.Cut), attempt.Cancellation);
                return Activation(RunActivationStatus.Refused, binding, RefusalExplanation.Conflict);
            }
            _standing.TryHoldDeadline(new MonotonicCut(_time.GetTimestamp(), settings.ExecutionDuration));
            _standing.HoldStop(stop);
            attempt.Established = true;
            return Continue(request, binding, settings, attempt, false);
        }

        private RunActivationAnswer Resume(RunActivationRequest request, ExecutionBinding binding, StartupStanding held, LifecycleSettings settings, Attempt attempt)
        {
            if (!held.Names(binding)) return Activation(RunActivationStatus.Refused, binding, RefusalExplanation.Conflict);
            switch (_standing.Phase)
            {
                case RunPhase.Admitting: return Activation(RunActivationStatus.Existing, binding, RefusalExplanation.None);
                case RunPhase.Ending: return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
                case RunPhase.Starting: break;
                default: return Activation(RunActivationStatus.Refused, binding, RefusalExplanation.Closed);
            }
            if (held.DeadlineHeld && !held.StampedFor(settings.ExecutionDuration)) return Activation(RunActivationStatus.Refused, binding, RefusalExplanation.Conflict);
            if (held.Inputs != null && !held.AgreesWith(request.ExternalReferences, settings.DurationOverridden, settings.ExecutionDuration, settings.SoftFailureOverridden, settings.SoftFailureMaximum))
                return Activation(RunActivationStatus.Refused, binding, RefusalExplanation.Conflict);
            return Continue(request, binding, settings, attempt, true);
        }

        // [Constraint] An Arm that throws (its timer could not be armed) can only be the first arming, before
        //   anything is resolved or sent to the record, so nothing is durable: Abandon(NothingDurable) retires the
        //   deadline and releases the grant within this attempt, and the startup answers Refused; a held grant never
        //   waits for a caller retry to gain a running deadline.
        private RunActivationAnswer Continue(RunActivationRequest request, ExecutionBinding binding, LifecycleSettings settings, Attempt attempt, bool retry)
        {
            if (EnterDeadline(attempt.Cut, attempt.Cancellation)) return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
            StartupStanding held = _standing.Startup;
            if (!held.DeadlineHeld) return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
            bool armed;
            try
            {
                armed = _deadline.Arm(binding, held.DeadlineCut, OnDeadlineExpiry);
            }
            catch (Exception)
            {
                return Abandoned(AbandonCause.NothingDurable, binding, RefusalExplanation.None, attempt);
            }
            if (!armed || _standing.RunnerLost) return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
            if (held.Inputs == null)
            {
                ClockReading reading = _observation.ReadClock();
                if (reading == null || reading.Observed == null) return Activation(RunActivationStatus.Unavailable, binding, RefusalExplanation.None);
                PolicyResolutionResult resolved = _policy.ResolvePolicy(new PolicyResolutionRequest(EvidenceSettingsSchema.Current, request.Cut), attempt.Cancellation);
                if (resolved == null) return Activation(RunActivationStatus.Unavailable, binding, RefusalExplanation.None);
                if (!LifecycleTranslation.Resolution(resolved.Status)) return Activation(resolved.Status == PolicyResolutionStatus.Expired ? RunActivationStatus.Expired : RunActivationStatus.Cancelled, binding, RefusalExplanation.None);
                var frozen = new LifecycleSettings(held.DeadlineCut.Bound, settings.DurationOverridden, settings.SoftFailureMaximum, settings.SoftFailureOverridden);
                DeadlineCoordinates coordinates = LifecycleTranslation.Coordinates(held.DeadlineCut, _time.TimestampFrequency, reading.Observed.ClockDomain, held.DeadlineCut.Bound);
                var inputs = new ActivateRequest(held.Grant, request.InvocationId, request.ExternalReferences, frozen, LifecycleTranslation.Frozen(resolved), coordinates, reading.Observed, request.Cut);
                if (!_standing.TryHoldInputs(inputs) || !_standing.TryReach(StartupStage.Prepared)) return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
                attempt.Established = true;
            }
            held = _standing.Startup;
            if (held.Stage == StartupStage.Prepared)
            {
                RunActivationAnswer unfinished = ActivateDurably(request, binding, held, attempt);
                if (unfinished != null) return unfinished;
            }
            held = _standing.Startup;
            if (held.Stage == StartupStage.ActivationDurable)
            {
                ObserveHostAssociation(held, attempt);
                if (_standing.Fenced)
                {
                    Abandon(AbandonCause.Fenced, attempt);
                    return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
                }
                if (EnterDeadline(attempt.Cut, attempt.Cancellation)) return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
                CaptureAnswer capture = _capture.StartCapture(new StartCaptureRequest(held.Grant, Scope(binding), held.DeadlineCut, request.Cut), attempt.Cancellation);
                if (capture == null) return Activation(RunActivationStatus.Unavailable, binding, RefusalExplanation.None);
                switch (capture.Status)
                {
                    case CaptureStatus.Started:
                    case CaptureStatus.Degraded:
                        if (!_standing.TryReach(StartupStage.Complete)) return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
                        attempt.Established = true;
                        break;
                    case CaptureStatus.Cancelled: return Activation(RunActivationStatus.Cancelled, binding, RefusalExplanation.None);
                    default:
                        if (Abandon(AbandonCause.Fenced, attempt)) _kick.Kick(new KickRequest(binding));
                        return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
                }
            }
            if (_standing.Startup.Stage != StartupStage.Complete) return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
            return Activation(retry ? RunActivationStatus.Existing : RunActivationStatus.Activated, binding, RefusalExplanation.None);
        }

        // [Constraint] S3: null once ActivationDurable is reached, otherwise the answer that ends this attempt.
        private RunActivationAnswer ActivateDurably(RunActivationRequest request, ExecutionBinding binding, StartupStanding held, Attempt attempt)
        {
            ActivateRequest inputs = held.Inputs;
            var envelope = new ActivateRequest(inputs.Grant, inputs.InvocationId, inputs.ExternalReferences, inputs.Settings, inputs.Policy, inputs.Deadline, inputs.Observed, request.Cut);
            ActivateResult activated = _activation.Activate(envelope, attempt.Cancellation);
            if (activated == null) return Activation(RunActivationStatus.Unavailable, binding, RefusalExplanation.None);
            switch (activated.Status)
            {
                case ActivateStatus.Accepted: break;
                case ActivateStatus.Existing:
                    if (activated.Activation == null || activated.Activation.LiveEpoch != inputs.Grant.Epoch) return Abandoned(AbandonCause.OtherTenure, binding, RefusalExplanation.Conflict, attempt);
                    break;
                case ActivateStatus.Uncertain: return Activation(RunActivationStatus.Uncertain, binding, RefusalExplanation.None);
                case ActivateStatus.Expired: return Activation(RunActivationStatus.Expired, binding, RefusalExplanation.None);
                case ActivateStatus.Cancelled: return Activation(RunActivationStatus.Cancelled, binding, RefusalExplanation.None);
                case ActivateStatus.Refused:
                    if (activated.Refusal == RefusalExplanation.Invalid) return Abandoned(AbandonCause.NothingDurable, binding, RefusalExplanation.Invalid, attempt);
                    return Abandoned(AbandonCause.OtherTenure, binding, activated.Refusal, attempt);
                case ActivateStatus.StaleAuthority:
                    Abandon(AbandonCause.Fenced, attempt);
                    return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
                default: return Activation(RunActivationStatus.Unavailable, binding, RefusalExplanation.None);
            }
            if (!_standing.TryReach(StartupStage.ActivationDurable)) return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
            attempt.Established = true;
            return null;
        }

        private RunActivationAnswer Abandoned(AbandonCause cause, ExecutionBinding binding, RefusalExplanation refusal, Attempt attempt)
        {
            if (!Abandon(cause, attempt)) return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
            return Activation(RunActivationStatus.Refused, binding, refusal);
        }

        // [Constraint] Abandon(cause): TryEnterAbandoning, then the abandonment course in this same attempt; false
        //   when the phase no longer permits abandonment (the ending course follows instead).
        private bool Abandon(AbandonCause cause, Attempt attempt)
        {
            if (!_standing.TryEnterAbandoning(cause)) return false;
            attempt.Established = true;
            Abandonment(attempt);
            return true;
        }

        // [Constraint] the phase answer of an Activate that could not take the slot; it performs nothing. Another
        //   invocation than this host's (a held startup's, a begun acquisition's or a latched loss's) is
        //   Refused(Conflict), as the slot holder would answer it.
        private RunActivationAnswer Unstarted(string invocationId, ExecutionBinding binding)
        {
            StartupStanding held = _standing.Startup;
            if ((held != null && !held.Names(binding)) || !_standing.AdmitsInvocation(invocationId)) return Activation(RunActivationStatus.Refused, binding, RefusalExplanation.Conflict);
            switch (_standing.Phase)
            {
                case RunPhase.Starting: return Activation(RunActivationStatus.Uncertain, binding, RefusalExplanation.None);
                case RunPhase.Admitting: return Activation(RunActivationStatus.Existing, binding, RefusalExplanation.None);
                case RunPhase.Ending: return Activation(RunActivationStatus.Failed, binding, RefusalExplanation.None);
                default: return Activation(RunActivationStatus.Refused, binding, RefusalExplanation.Closed);
            }
        }

        // [Constraint] every activation answer, from one matching-invocation view: `binding` (this call's own
        //   BindInvocation) is named only when the held startup names it or RunStanding's acquisition-attempt fact
        //   does (its acquisition may have begun, by this or a concurrent attempt of the same startup), else null;
        //   Policy only from a held startup that names it. The view cannot mix invocations: the fact is published
        //   before any startup is held, never cleared, and both only ever name this host's one invocation.
        private RunActivationAnswer Activation(RunActivationStatus status, ExecutionBinding binding, RefusalExplanation refusal)
        {
            StartupStanding held = _standing.Startup;
            bool matching = held != null && held.Names(binding);
            if (!matching && !_standing.AcquisitionMayHaveBegun(binding)) return new RunActivationAnswer(status, null, null, refusal);
            FrozenPolicyKind? policy = null;
            if (matching && held.Inputs != null && held.Inputs.Policy != null) policy = held.Inputs.Policy.Kind;
            return new RunActivationAnswer(status, binding, policy, refusal);
        }

        // [Constraint] one authored line: the arrival reading first, then the phase and the lapse at that reading
        //   (elapsed first; a lapsed arrival enters D1 itself and answers the terminal), then the entry steps under
        //   the slot, then the line outside it, and on its return the ending it may be holding is nudged. One line at a
        //   time: the running-line check is made only under the slot, where it is stable (TryBeginLine happens only
        //   there), so an Execute arriving before or during another line runs no entry step and is refused
        //   (LineRunning). The request id is held only by the Execute that passed that check and is being admitted,
        //   from there until its line ends; it is dropped under the slot when that Execute is refused, so another
        //   Execute never holds, replaces or clears the id a timeout notice names.
        private LineAnswer Line(ExecuteRequest request, ClockReading arrival, CancellationToken cancellation)
        {
            StartupStanding held = _standing.Startup;
            if (held == null || request.Line == null || !held.Names(request.Binding)) return Refused(NotThisRun);
            RunPhase phase = _standing.Phase;
            if (phase == RunPhase.Starting) return Refused(NotAdmitting);
            if (phase != RunPhase.Admitting) return Ended();
            if (_standing.LineFaultTimestamp.HasValue) return Refused(AdmissionClosed);
            if (arrival == null || arrival.Observed == null) return Refused(NoArrivalReading);
            MonotonicCut execution = held.DeadlineCut;
            if (execution.Lapsed(_time.GetElapsedTime(execution.EntryTimestamp, arrival.Timestamp)))
            {
                if (EnterDeadline(EndingCut(), CancellationToken.None)) Nudge();
                return Ended();
            }
            if (!_standing.TryBeginLifecycleAttempt()) return Refused(AttemptBusy);
            var attempt = new Attempt(execution, cancellation);
            bool holds = false;
            LineAnswer refused = null;
            try
            {
                if (_standing.LineInProgress) refused = Refused(LineRunning);
                else
                {
                    holds = _standing.TryHoldRequest(request.RequestId);
                    refused = Entry(held, attempt);
                    if (refused == null && execution.Lapsed(_time.GetElapsedTime(execution.EntryTimestamp)))
                    {
                        EnterDeadline(EndingCut(), CancellationToken.None);
                        refused = Ended();
                    }
                    if (refused == null && !_standing.TryBeginLine()) refused = _standing.Phase == RunPhase.Admitting ? Refused(NotAdmitting) : Ended();
                }
            }
            catch (Exception)
            {
                refused = Refused(EntryFailed);
            }
            finally
            {
                if (refused != null && holds) _standing.DropRequest(request.RequestId);
                Finish(attempt);
            }
            if (refused != null) return refused;
            try
            {
                var context = new LineContext(held.Binding, held.Grant, Scope(held.Binding), held.Inputs.Settings, arrival.Timestamp, arrival.Observed);
                LineAnswer answer = _lines.Run(context, request.Line, cancellation);
                if (answer == null) return LineFault(held);
                if (answer.Status == LineStatus.Unestablished) CloseUnanswered(held);
                return Answered(answer);
            }
            catch (Exception)
            {
                return LineFault(held);
            }
            finally
            {
                if (holds) _standing.DropRequest(request.RequestId);
                _standing.EndLine();
                RunPhase after = _standing.Phase;
                if (after == RunPhase.Ending || after == RunPhase.Abandoning) Nudge();
            }
        }

        // [Constraint] the caught exceptional exit of a line, or a null answer (Line fault above): it closes as a
        //   returned Unestablished does and answers the lifecycle's own Unestablished; it claims nothing.
        private LineAnswer LineFault(StartupStanding held)
        {
            CloseUnanswered(held);
            return Answered(new LineAnswer(LineStatus.Unestablished, LineEnded, ContinuationKind.Stop, null, TerminalPersistence.NotApplicable));
        }

        // [Constraint] a line with no truthful final answer (Line fault above): the latch first, then every stop
        //   requested at once with a request-only bound from the fault's own frozen reading.
        private void CloseUnanswered(StartupStanding held)
        {
            _standing.TryLatchLineFault();
            long? fault = _standing.LineFaultTimestamp;
            ObservationTime cutoff = fault.HasValue ? LifecycleTranslation.Reading(fault.Value, _time.TimestampFrequency, Domain(held)) : null;
            StopSources(held, cutoff, RequestOnlyCut(), CancellationToken.None);
        }

        // [Constraint] the runner's answer for a line that returned or faulted (Line answer above).
        private LineAnswer Answered(LineAnswer answer)
        {
            if (answer.Terminal != null) return answer;
            TerminalSnapshot terminal = _standing.Terminal;
            if (terminal != null) return new LineAnswer(answer.Status, answer.Message, ContinuationKind.Stop, terminal, TerminalPersistence.Durable);
            if (_standing.Phase == RunPhase.Ending) return new LineAnswer(answer.Status, answer.Message, ContinuationKind.Stop, null, TerminalPersistence.Unconfirmed);
            return answer;
        }

        // [Constraint] Execute's entry, under the slot: SettleOwed first; only on None the new losses are read
        //   (attributed now, recorded before the line) and recorded in order. Null admits the line; otherwise the
        //   answer. A loss whose record elects the terminal is the loss election: TryEnterEnding(Loss), the timer
        //   retired, the Stop order's step 2 from the election's observation, and the terminal answered.
        private LineAnswer Entry(StartupStanding held, Attempt attempt)
        {
            if (_lines.SettleOwed(attempt.Cut, attempt.Cancellation) != OwedLineFacts.None) return Refused(LineFactsHeld);
            if (!ReadLosses(held, attempt, LossOrder.BeforeTerminal, null)) return Refused(BoundaryOwed);
            LifecycleFact elected;
            bool recorded = RecordLosses(held, attempt, false, out elected);
            if (elected != null && _standing.TryEnterEnding(RunStanding.LossCause))
            {
                if (elected.Observed != null) _standing.FreezeCutoff(elected.Observed);
                MonotonicCut cut = EndingCut();
                RetireDeadline(held.Binding, cut, CancellationToken.None);
                StopSources(held, _standing.Cutoff, cut, CancellationToken.None);
            }
            if (_standing.Phase != RunPhase.Admitting) return Ended();
            if (!recorded) return Refused(BoundaryOwed);
            return null;
        }

        // [Constraint] D1 to D3 (A34), slotless and storage-free: TryEnterDeadline, the timer retired within `cut`
        //   (at once from inside its own callback), the Stop order's step 2 with the lapse as cutoff (D2), then the
        //   timeout notice (D3) naming the outstanding Execute request, its stop Unknown when Intervene threw or
        //   answered nothing. False when D1 did not latch now.
        private bool EnterDeadline(MonotonicCut cut, CancellationToken cancellation)
        {
            if (!_standing.TryEnterDeadline()) return false;
            StartupStanding held = _standing.Startup;
            ObservationTime lapse = Cutoff(held);
            PublishDeadlineRetired(held.Binding, cut, cancellation);
            RequestCaptureStop(held, lapse);
            BrowserInterveneAnswer intervened = Intervene(held, cut, cancellation);
            _standing.HoldDeadlineIntervention(intervened);
            RetirePhysical(held, cut, cancellation);
            IScriptStop stop = _standing.Stop;
            if (stop == null) return true;
            TerminalSnapshot terminal = _standing.Terminal;
            var notice = new TimeoutNotice(lapse, LifecycleTranslation.Stop(intervened), terminal != null ? TerminalPersistence.Durable : TerminalPersistence.Unconfirmed, terminal);
            try
            {
                stop.AnswerTimeout(new ScriptStopRequest(held.Binding, _standing.OutstandingRequest, notice));
            }
            catch (Exception)
            {
                // [Workaround] the notice is best effort: a throwing stop contract delivers nothing more, and the run
                //   still ends through D4 and its course.
            }
            return true;
        }

        // [Constraint] the Stop order's step 2: StopCaptureSources, Intervene, RetireBrowser, then owned-process
        //   Retire, slotless and storage-free, each request made whatever the cut or token; the last two wait only
        //   within `cut`. A retirement already Retired is not asked again; a request that throws skips only itself.
        private BrowserInterveneAnswer StopSources(StartupStanding held, ObservationTime cutoff, MonotonicCut cut, CancellationToken cancellation)
        {
            RequestCaptureStop(held, cutoff);
            BrowserInterveneAnswer intervened = Intervene(held, cut, cancellation);
            RetirePhysical(held, cut, cancellation);
            return intervened;
        }

        private BrowserInterveneAnswer Intervene(StartupStanding held, MonotonicCut cut, CancellationToken cancellation)
        {
            try
            {
                return _effects.Intervene(new BrowserInterveneRequest(held.Binding, cut), cancellation);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void RequestCaptureStop(StartupStanding held, ObservationTime cutoff)
        {
            if (cutoff == null || _standing.Has(EndingStep.CaptureStopped)) return;
            try
            {
                CaptureStopAnswer stopped = _capture.StopCaptureSources(new StopCaptureSourcesRequest(held.Binding, cutoff));
                if (stopped != null && stopped.Status == CaptureStopStatus.Stopped) _standing.Establish(EndingStep.CaptureStopped);
            }
            catch (Exception)
            {
                return;
            }
        }

        // [Constraint] false when a retirement threw: it stays unestablished and later attempts re-drive it.
        private bool RetirePhysical(StartupStanding held, MonotonicCut cut, CancellationToken cancellation)
        {
            OwnedScope scope = Scope(held.Binding);
            bool browserThrew = false;
            bool processesThrew = false;
            if (!_standing.Has(EndingStep.BrowserRetired))
            {
                try
                {
                    BrowserRetireAnswer browser = _sessions.RetireBrowser(new RetireBrowserRequest(held.Binding, scope, cut), cancellation);
                    if (browser != null && browser.Status == BrowserRetireStatus.Retired) _standing.Establish(EndingStep.BrowserRetired);
                }
                catch (Exception)
                {
                    browserThrew = true;
                }
            }
            if (!_standing.Has(EndingStep.ProcessesRetired))
            {
                try
                {
                    RetireOwnedResult owned = _processes.Retire(new RetireOwnedRequest(scope, cut), cancellation);
                    if (owned != null && owned.Status == RetireOwnedStatus.Retired) _standing.Establish(EndingStep.ProcessesRetired);
                }
                catch (Exception)
                {
                    processesThrew = true;
                }
            }
            return !browserThrew && !processesThrew;
        }

        // [Constraint] publishes the deadline's Retired at once (no further callback acts) without counting it as
        //   the join: an answer from inside the callback says only that the caller is that callback's own work.
        private void PublishDeadlineRetired(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            _deadline.Retire(binding, cut, cancellation);
        }

        // [Constraint] the deadline's join as the asking attempt sees it: Retired is kept only from this answer, so
        //   the release step's own ask decides whether a callback still runs (from inside that callback it is the
        //   callback's own end; from any other thread a bounded join).
        private bool RetireDeadline(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            if (_standing.Has(EndingStep.DeadlineRetired)) return true;
            if (_deadline.Retire(binding, cut, cancellation) != WorkerRetireAnswer.Retired) return false;
            _standing.Establish(EndingStep.DeadlineRetired);
            return true;
        }

        private void OnDeadlineExpiry()
        {
            MonotonicCut cut = EndingCut();
            if (!EnterDeadline(cut, CancellationToken.None)) return;
            RunAttempt(cut, CancellationToken.None);
        }

        private void OnProgressWake()
        {
            RunAttempt(EndingCut(), CancellationToken.None);
        }

        // [Constraint] a caller that left an ending owed (a returned line, a lapsed Execute) takes the slot only to
        //   schedule a wake-up, or leaves its request to the holder.
        private void Nudge()
        {
            if (!_standing.TryBeginLifecycleAttempt()) return;
            var attempt = new Attempt(EndingCut(), CancellationToken.None);
            attempt.Established = true;
            Finish(attempt);
        }

        private void RunAttempt(MonotonicCut cut, CancellationToken cancellation)
        {
            if (!_standing.TryBeginLifecycleAttempt()) return;
            var attempt = new Attempt(cut, cancellation);
            try
            {
                RunPhase phase = _standing.Phase;
                if (phase == RunPhase.Ending) Ending(attempt);
                else if (phase == RunPhase.Abandoning) Abandonment(attempt);
            }
            catch (Exception fault)
            {
                ObserveFault(fault, attempt);
                attempt.Reported = true;
                attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.LifecycleFault);
            }
            finally
            {
                Finish(attempt);
            }
        }

        // [Constraint] the holder's last act: report what is owed, schedule while FinishAttempt asks, then the slot
        //   is free.
        private void Finish(Attempt attempt)
        {
            if (attempt.Reported) _standing.ReportBlockers(attempt.Blockers);
            StartupStanding held = _standing.Startup;
            bool first = true;
            while (_standing.FinishAttempt(first))
            {
                first = false;
                if (held != null) _progress.Schedule(held.Binding, attempt.Established, OnProgressWake);
            }
        }

        // [Constraint] the caught failure is this attempt's current inability, replacing stale blockers. Observe
        //   once here; an unreadable clock leaves time unknown and never replaces the original category. This makes
        //   no release or retry decision, and retains neither exception text nor the exception object.
        private void ObserveFault(Exception fault, Attempt attempt)
        {
            LifecycleFaultCategory category = fault is ArgumentException ? LifecycleFaultCategory.Argument
                : fault is InvalidOperationException ? LifecycleFaultCategory.InvalidOperation
                : fault is OperationCanceledException ? LifecycleFaultCategory.Cancellation : LifecycleFaultCategory.Unexpected;
            LifecycleFaultPhase? phase = FaultPhase(_standing.Phase);
            ObservationTime observed = null;
            try
            {
                ClockReading reading = _observation.ReadClock();
                if (reading != null) observed = reading.Observed;
            }
            catch (Exception) { }
            _standing.ObserveFault(new LifecycleFaultObservation(category, phase, attempt.Step, observed));
        }

        private static LifecycleFaultPhase? FaultPhase(RunPhase phase)
        {
            switch (phase)
            {
                case RunPhase.Starting: return LifecycleFaultPhase.Starting;
                case RunPhase.Admitting: return LifecycleFaultPhase.Admitting;
                case RunPhase.Ending: return LifecycleFaultPhase.Ending;
                case RunPhase.Abandoning: return LifecycleFaultPhase.Abandoning;
                case RunPhase.Released: return LifecycleFaultPhase.Released;
                default: return null;
            }
        }

        // [Constraint] one ending attempt: re-drive the physical retirements, then steps 1 to 9 in order, stopping at
        //   the first owed one; a fenced grant leaves only physical retirement, release and the kick.
        private void Ending(Attempt attempt)
        {
            attempt.Reported = true;
            StartupStanding held = _standing.Startup;
            attempt.Step = LifecycleFaultStep.CaptureStopRequest;
            RequestCaptureStop(held, Cutoff(held));
            attempt.Step = LifecycleFaultStep.PhysicalRetirement;
            RetirePhysical(held, attempt.Cut, attempt.Cancellation);
            if (!_standing.Fenced && Course(held, attempt)) return;
            if (!_standing.Has(EndingStep.BrowserRetired)) attempt.Blockers = LifecycleTranslation.With(attempt.Blockers, ReleaseBlocker.BrowserOwed);
            if (_standing.Phase == RunPhase.Abandoning)
            {
                Abandonment(attempt);
                return;
            }
            if (_standing.Fenced) FencedCourse(held, attempt);
        }

        // [Constraint] durable facts and physical cleanup stay separate (Root's window ruling 3): once the terminal is
        //   durable and step 2 has run SettleOwed with no line in progress, a definitive refusal (Refused or
        //   RefusedParticipantOnly) no longer gates step 3's RetireCapture with the actual terminal, class and cutoff,
        //   step 4 or step 5's TerminalDelivery fact (which does not depend on line facts); step 6's own settlement
        //   check then holds recording close, and so handoff and release, on LineFactRefused. A transient Owed holds
        //   before step 3, keeping the frozen endpoints and the admitted-call joins unraced; losses still owed after
        //   the terminal hold before step 5, keeping their order.
        private bool Course(StartupStanding held, Attempt attempt)
        {
            attempt.Step = LifecycleFaultStep.HostAssociation;
            ObserveHostAssociation(held, attempt);
            attempt.Step = LifecycleFaultStep.RunnerObservation;
            ObserveRunnerProcess(held, attempt);
            if (_standing.Fenced) return false;
            if (!TerminalStep(held, attempt)) return false;
            LateStanding late = LateFacts(held, attempt);
            if (late == LateStanding.Owed) return false;
            ImmutableArray<ReleaseBlocker> lateBlockers = attempt.Blockers;
            bool retired = Retirement(held, attempt);
            bool cleaned = CleanupStep(held, attempt, retired);
            if (late == LateStanding.LossesOwed)
            {
                attempt.Blockers = cleaned ? lateBlockers : LifecycleTranslation.With(attempt.Blockers, lateBlockers);
                return false;
            }
            bool refused = late == LateStanding.Refused;
            if (!cleaned || !DeliveryStep(held, attempt))
            {
                if (refused) attempt.Blockers = LifecycleTranslation.With(attempt.Blockers, ReleaseBlocker.LineFactRefused);
                return false;
            }
            if (!CloseStep(held, attempt)) return false;
            if (!HandoffStep(held, attempt)) return false;
            if (!ReleaseStep(held, attempt)) return false;
            Kick(held, attempt);
            attempt.Blockers = ImmutableArray<ReleaseBlocker>.Empty;
            return true;
        }

        // [Constraint] step 1: the terminal durable, by the ending's cause.
        private bool TerminalStep(StartupStanding held, Attempt attempt)
        {
            attempt.Step = LifecycleFaultStep.Terminal;
            string cause = _standing.EndingCause;
            if (string.Equals(cause, RunStanding.NormalEndCause, StringComparison.Ordinal)) return NormalEndStep(held, attempt);
            if (string.Equals(cause, RunStanding.DeadlineCause, StringComparison.Ordinal)) return DeadlineStep(held, attempt);
            if (_standing.Terminal != null) return true;
            attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.TerminalOwed);
            return false;
        }

        // [Constraint] the normal end's terminal step: the returned line, SettleOwed None, the losses received before
        //   the receipt, then the frozen NormalEnd; any owed input keeps NormalEnd unrecorded (never an assumed
        //   no-loss), and a refused result or uncertainty holds it for good (LineFactRefused) while capture is still
        //   physically retired with no terminal (Root's no-terminal course, below); a Participant-only refusal does
        //   not hold it (the later steps hold release). No deadline workaround follows a real pre-lapse
        //   End (Root's ending ruling): that End froze the winning receipt and retired the timer, and D1 latches only
        //   from Starting or Admitting, so a permanently refused result keeps the original cutoff and refused facts,
        //   TerminalOwed with LineFactRefused, and the recording-close, handoff and release hold; it never becomes an
        //   ExecutionTimeout, a success or a new loss. Without a real End the original deadline still elects.
        private bool NormalEndStep(StartupStanding held, Attempt attempt)
        {
            if (_standing.Recorded(LifecycleTranslation.NormalEndIdentity) && _standing.Terminal != null) return true;
            if (_standing.LineInProgress)
            {
                attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.TerminalOwed);
                return false;
            }
            LineFacts facts = Settle(attempt);
            if (facts == LineFacts.Owed)
            {
                attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.TerminalOwed, ReleaseBlocker.LineFactsOwed);
                return false;
            }
            if (facts == LineFacts.Refused)
            {
                bool retired = RetireCaptureWithoutTerminal(held, attempt);
                attempt.Blockers = retired ? ImmutableArray.Create(ReleaseBlocker.TerminalOwed, ReleaseBlocker.LineFactRefused) : ImmutableArray.Create(ReleaseBlocker.TerminalOwed, ReleaseBlocker.LineFactRefused, ReleaseBlocker.CaptureOwed);
                return false;
            }
            ObservationTime receipt = Cutoff(held);
            LifecycleFact elected;
            if (!ReadLosses(held, attempt, LossOrder.ByReceipt, receipt) || !RecordLosses(held, attempt, true, out elected))
            {
                attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.TerminalOwed);
                return false;
            }
            LifecycleFact end = _standing.Freeze(LifecycleTranslation.NormalEnd(receipt));
            if (!RecordFact(held, end, attempt) || _standing.Terminal == null)
            {
                attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.TerminalOwed);
                return false;
            }
            return true;
        }

        // [Constraint] D4 under the slot: before ActivationDurable, one ReadExecution decides (this tenure's frozen
        //   activation: the normal course; another epoch: Abandon(OtherTenure); none: Abandon(NothingDurable);
        //   anything unread: owed); then the Deadline fact (electing Failed) and, once D2's own Intervene has settled,
        //   the intervention fact: none for NothingOutstanding, Unknown when Intervene threw or answered nothing.
        private bool DeadlineStep(StartupStanding held, Attempt attempt)
        {
            if (!_standing.Recorded(LifecycleTranslation.DeadlineIdentity))
            {
                if (held.Stage < StartupStage.ActivationDurable)
                {
                    ReadExecutionResult read = ReadActivationSummary(held, attempt);
                    ExecutionSummary summary = read != null && read.Status == ReadExecutionStatus.Ready && read.Page != null ? read.Page.Summary : null;
                    bool absent = read != null && (read.Status == ReadExecutionStatus.ExecutionAbsent || summary != null && summary.Activation == null
                        && summary.Terminal == null && summary.RecordingClosure == null && summary.DistinctCommandCount == 0 && summary.LifecycleCount == 0);
                    if (absent)
                    {
                        if (_standing.TryEnterAbandoning(AbandonCause.NothingDurable)) attempt.Established = true;
                        return false;
                    }
                    if (summary == null || summary.Activation == null)
                    {
                        attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.TerminalOwed);
                        return false;
                    }
                    if (summary.Activation.LiveEpoch != held.Grant.Epoch)
                    {
                        if (_standing.TryEnterAbandoning(AbandonCause.OtherTenure)) attempt.Established = true;
                        return false;
                    }
                }
                LifecycleFact deadline = _standing.Freeze(LifecycleTranslation.Deadline(Cutoff(held)));
                if (!RecordFact(held, deadline, attempt))
                {
                    attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.TerminalOwed);
                    return false;
                }
            }
            if (!_standing.Has(EndingStep.InterventionRecorded))
            {
                if (!_standing.DeadlineIntervened)
                {
                    attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.WritersOwed);
                    return false;
                }
                BrowserInterveneAnswer intervened = _standing.DeadlineIntervention;
                if (intervened == null || intervened.Status != BrowserInterveneStatus.NothingOutstanding)
                {
                    LifecycleFact intervention = _standing.Freeze(LifecycleTranslation.Intervention(intervened, Cutoff(held)));
                    if (!RecordFact(held, intervention, attempt))
                    {
                        attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.WritersOwed);
                        return false;
                    }
                }
                _standing.Establish(EndingStep.InterventionRecorded);
            }
            if (_standing.Terminal != null) return true;
            attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.TerminalOwed);
            return false;
        }

        // [Constraint] step 2: SettleOwed again once no line is in progress (a line still running settles at step
        //   6), then every loss read after the terminal's own, appended in order. A transient Owed answers Owed and
        //   records no loss; a definitive refusal, Participant-only included, still records the losses (the line owner
        //   sends the values after a refused one) and answers Refused; an owed loss record answers LossesOwed, naming
        //   LineFactRefused too when the line facts were refused.
        private LateStanding LateFacts(StartupStanding held, Attempt attempt)
        {
            attempt.Step = LifecycleFaultStep.LateFacts;
            bool refused = false;
            if (!_standing.LineInProgress)
            {
                LineFacts facts = Settle(attempt);
                if (facts == LineFacts.Owed)
                {
                    attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.LineFactsOwed);
                    return LateStanding.Owed;
                }
                refused = facts != LineFacts.Settled;
            }
            LifecycleFact elected;
            if (!ReadLosses(held, attempt, LossOrder.AfterTerminal, null) || !RecordLosses(held, attempt, false, out elected))
            {
                attempt.Blockers = refused ? ImmutableArray.Create(ReleaseBlocker.LineFactRefused, ReleaseBlocker.WritersOwed) : ImmutableArray.Create(ReleaseBlocker.WritersOwed);
                return LateStanding.LossesOwed;
            }
            return refused ? LateStanding.Refused : LateStanding.Settled;
        }

        // [Constraint] the line owner's settlement answer (OwedLineFacts as Executes_AuthoredLines declares it) as the
        //   course uses it: None settled; Owed transient; Refused a definitive refusal of the result or uncertainty
        //   (it holds the normal terminal); RefusedParticipantOnly every other promised fact established and only a
        //   Participant refused (Root's B/C decision 1), so the normal terminal is evaluated while admission, close,
        //   handoff and release stay held. It is never read as None, and a value appended later holds as Refused. The
        //   course relies on the owner's declared precedence: Owed while any value is still owed, even beside a value
        //   refused for good; Refused, then RefusedParticipantOnly, only once nothing is owed. So a refusal never
        //   stands for an unsettled closing boundary, and step 3 may retire capture after one (Root's window ruling 3).
        private LineFacts Settle(Attempt attempt)
        {
            switch (_lines.SettleOwed(attempt.Cut, attempt.Cancellation))
            {
                case OwedLineFacts.None: return LineFacts.Settled;
                case OwedLineFacts.Owed: return LineFacts.Owed;
                case OwedLineFacts.RefusedParticipantOnly: return LineFacts.RefusedParticipantOnly;
                default: return LineFacts.Refused;
            }
        }

        // [Constraint] step 3: RetireCapture once no line is in progress, with the frozen source cutoff, the actual
        //   TerminalSnapshot (Succeeded included) and its TerminalClass, plus the browser and owned-process retirements
        //   re-driven at the attempt's start; true once all three are Retired. The class is a translation this contract
        //   owns of the elected terminal's selected committed basis, read once from the record's own revision, never a
        //   fresh classification or election (Root's TerminalClass ruling): a command classified ContinuationPermitted
        //   gives ContinuationThreshold and any other electing command BlockingFailure; a Deadline gives
        //   ExecutionTimeout; an electing required-boundary or loss observation gives InterruptionOrBoundaryLoss;
        //   NormalEnd and Succeeded give none. While the selected basis cannot be read back no class is asserted, and
        //   RetireCapture waits. Limit: capture has one physical retirement, so after a no-terminal retirement (below)
        //   a terminal established later never reaches capture: no basis or class is applied to its windows, and
        //   capture accounts for those protections as Unresolved.
        private bool Retirement(StartupStanding held, Attempt attempt)
        {
            attempt.Step = LifecycleFaultStep.CaptureRetirement;
            if (!_standing.Has(EndingStep.CaptureRetired) && !_standing.LineInProgress)
            {
                if (!_standing.Has(EndingStep.ClassResolved)) ResolveClass(held, attempt);
                if (_standing.Has(EndingStep.ClassResolved)) RetireCapture(held, attempt, _standing.Terminal, _standing.EndingClass);
            }
            return _standing.Has(EndingStep.CaptureRetired) && _standing.Has(EndingStep.BrowserRetired) && _standing.Has(EndingStep.ProcessesRetired);
        }

        // [Constraint] the one physical RetireCapture request, as the capture owner declares it: the actual source
        //   cutoff kept on its own, the actual TerminalSnapshot (non-null exactly when the record established it,
        //   Succeeded included; null when it is not established, never success) and the TerminalClass translated from
        //   that terminal's selected basis, always null without one. Its Retired answer, or a stale grant, is kept.
        private bool RetireCapture(StartupStanding held, Attempt attempt, TerminalSnapshot terminal, TriggerClass? terminalClass)
        {
            RetireCaptureAnswer retired = _capture.RetireCapture(new RetireCaptureRequest(held.Grant, Cutoff(held), terminal, terminalClass, attempt.Cut), attempt.Cancellation);
            if (retired != null && retired.Status == RetireCaptureStatus.Retired)
            {
                _standing.CaptureRetired(retired.TemporaryFilesDeferred == 0 && retired.TemporaryOperationsActing == 0);
                attempt.Established = true;
                return true;
            }
            if (retired != null && retired.Status == RetireCaptureStatus.StaleAuthority) _standing.MarkFenced();
            return false;
        }

        // [Constraint] Root's no-terminal capture course: with no authored line in progress and SettleOwed attempted,
        //   a definitive Refused that keeps NormalEnd from being recorded still has capture physically retired, with
        //   Terminal null, no TerminalClass and End's frozen receipt as the source cutoff (the stop the lifecycle
        //   actually latched). Capture joins its admitted boundary calls and keeps every settled endpoint; a transient
        //   Owed never reaches here. It releases nothing: TerminalOwed and LineFactRefused still hold recording close,
        //   handoff and release, and an Owed retirement adds CaptureOwed. It is the one physical retirement: a terminal
        //   established afterwards never reaches capture (step 3's limit).
        private bool RetireCaptureWithoutTerminal(StartupStanding held, Attempt attempt)
        {
            if (_standing.Has(EndingStep.CaptureRetired)) return true;
            return RetireCapture(held, attempt, null, null);
        }

        private void ResolveClass(StartupStanding held, Attempt attempt)
        {
            TerminalSnapshot terminal = _standing.Terminal;
            if (terminal.Outcome == TerminalOutcome.Succeeded || terminal.Basis == null)
            {
                _standing.ResolveClass(null);
                return;
            }
            bool commands = terminal.Basis.Kind == BasisKind.Command;
            ExecutionReadSelection selection = commands ? ExecutionReadSelection.ForCommands() : ExecutionReadSelection.ForLifecycle(null);
            ExecutionReadCursor cursor = null;
            ExecutionHistoryPin captured = null;
            long passes = -1, offset = -1;
            try
            {
                while (attempt.Cut.End(_time.GetElapsedTime(attempt.Cut.EntryTimestamp), attempt.Cancellation.IsCancellationRequested) == CutEnd.None)
                {
                    ReadExecutionResult read = _read.ReadExecution(new ReadExecutionRequest(held.Binding,
                        new ExecutionReadExpectation(null, 0, terminal.Identity), selection, _readPageBudget, _readWorkBudget,
                        cursor, attempt.Cut), attempt.Cancellation);
                    ExecutionReadProgress progress = read == null ? null : read.Progress;
                    if (progress != null && progress.Continuation != null) cursor = progress.Continuation;
                    ExecutionReadPage page = read == null ? null : read.Page;
                    if (page != null && page.Commands != null && page.Commands.Continuation != null) cursor = page.Commands.Continuation;
                    if (page != null && page.Lifecycle != null && page.Lifecycle.Continuation != null) cursor = page.Lifecycle.Continuation;
                    if (attempt.Cut.End(_time.GetElapsedTime(attempt.Cut.EntryTimestamp), attempt.Cancellation.IsCancellationRequested) != CutEnd.None) return;
                    if (read == null) return;
                    if (read.Status == ReadExecutionStatus.Scanning)
                    {
                        if (!Progresses(progress, captured, held.Binding, passes, offset)) return;
                        captured = progress.CapturedPin;
                        passes = progress.CompletedPasses;
                        offset = progress.NextOffset;
                        continue;
                    }
                    if (read.Status != ReadExecutionStatus.Ready || page == null || page.Selection == null || page.Selection.Kind != selection.Kind
                        || !ReadPinFor(page.Pin, held.Binding) || captured != null && !SameReadPin(captured, page.Pin)) return;
                    captured = page.Pin;
                    ExecutionPageEnd end;
                    ExecutionReadCursor next;
                    bool empty;
                    if (commands)
                    {
                        CommandReadPage rows = page.Commands;
                        if (rows == null || rows.Items.IsDefault) return;
                        foreach (CommandFact command in rows.Items)
                        {
                            if (command == null || command.Admission == null || command.Admission.Reference == null
                                || !string.Equals(command.Admission.Reference.AdmissionId, terminal.Basis.FactId, StringComparison.Ordinal)) continue;
                            _standing.ResolveClass(LifecycleTranslation.CommandClass(command));
                            return;
                        }
                        end = rows.End; next = rows.Continuation; empty = rows.Items.Length == 0;
                    }
                    else
                    {
                        LifecycleReadPage rows = page.Lifecycle;
                        if (rows == null || rows.Items.IsDefault) return;
                        foreach (LifecycleFact recorded in rows.Items)
                        {
                            if (recorded == null || !string.Equals(recorded.Identity, terminal.Basis.FactId, StringComparison.Ordinal)) continue;
                            _standing.ResolveClass(LifecycleTranslation.LifecycleClass(recorded));
                            return;
                        }
                        end = rows.End; next = rows.Continuation; empty = rows.Items.Length == 0;
                    }
                    if (end != ExecutionPageEnd.More || next == null || string.IsNullOrEmpty(next.Token) || empty) return;
                    cursor = next;
                    passes = -1; offset = -1;
                }
            }
            finally { if (cursor != null) _read.ReleaseRead(cursor); }
        }

        // [Constraint] D4 may abandon only established activation absence. Scan state is local to this original
        //   attempt; unknown, capacity, stale or ended reads cannot become absence or a different tenure.
        private ReadExecutionResult ReadActivationSummary(StartupStanding held, Attempt attempt)
        {
            ExecutionReadCursor cursor = null;
            ExecutionHistoryPin captured = null;
            long passes = -1, offset = -1;
            try
            {
                while (attempt.Cut.End(_time.GetElapsedTime(attempt.Cut.EntryTimestamp), attempt.Cancellation.IsCancellationRequested) == CutEnd.None)
                {
                    ReadExecutionResult read = _read.ReadExecution(new ReadExecutionRequest(held.Binding, null,
                        ExecutionReadSelection.ForSummary(), _readPageBudget, _readWorkBudget, cursor, attempt.Cut), attempt.Cancellation);
                    ExecutionReadProgress progress = read == null ? null : read.Progress;
                    if (progress != null && progress.Continuation != null) cursor = progress.Continuation;
                    if (attempt.Cut.End(_time.GetElapsedTime(attempt.Cut.EntryTimestamp), attempt.Cancellation.IsCancellationRequested) != CutEnd.None) return null;
                    if (read == null) return null;
                    if (read.Status == ReadExecutionStatus.Scanning)
                    {
                        if (!Progresses(progress, captured, held.Binding, passes, offset)) return null;
                        captured = progress.CapturedPin;
                        passes = progress.CompletedPasses;
                        offset = progress.NextOffset;
                        continue;
                    }
                    if (read.Status == ReadExecutionStatus.Ready && (read.Page == null || read.Page.Summary == null
                        || read.Page.Selection == null || read.Page.Selection.Kind != ExecutionReadKind.Summary || !ReadPinFor(read.Page.Pin, held.Binding)
                        || captured != null && !SameReadPin(captured, read.Page.Pin))) return null;
                    if (read.Status == ReadExecutionStatus.ExecutionAbsent && captured != null && captured.Revision != 0) return null;
                    return read;
                }
                return null;
            }
            finally { if (cursor != null) _read.ReleaseRead(cursor); }
        }

        private static bool Progresses(ExecutionReadProgress progress, ExecutionHistoryPin captured, ExecutionBinding binding, long passes, long offset)
        {
            return progress != null && progress.Continuation != null && !string.IsNullOrEmpty(progress.Continuation.Token)
                && ReadPinFor(progress.CapturedPin, binding) && (captured == null || SameReadPin(captured, progress.CapturedPin))
                && progress.CompletedPasses >= 0 && progress.NextOffset >= 0 && progress.NextOffset <= progress.CapturedPin.CommittedEndOffset
                && (progress.CompletedPasses > passes || progress.CompletedPasses == passes && progress.NextOffset > offset);
        }

        private static bool ReadPinFor(ExecutionHistoryPin pin, ExecutionBinding binding)
        {
            return pin != null && pin.Revision >= 0 && pin.CommittedEndOffset >= 0 && !string.IsNullOrEmpty(pin.TailDigest)
                && pin.Binding != null && binding != null && pin.Binding.Root != null && binding.Root != null
                && string.Equals(pin.Binding.Root.Identity, binding.Root.Identity) && string.Equals(pin.Binding.ActivationId, binding.ActivationId)
                && SameExecutionId(pin.Binding.ExecutionId, binding.ExecutionId);
        }

        private static bool SameExecutionId(string a, string b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                char x = a[i], y = b[i];
                if (x >= 'A' && x <= 'Z') x = (char)(x + ('a' - 'A'));
                if (y >= 'A' && y <= 'Z') y = (char)(y + ('a' - 'A'));
                if (x != y) return false;
            }
            return true;
        }

        private static bool SameReadPin(ExecutionHistoryPin a, ExecutionHistoryPin b)
        { return ReadPinFor(a, b == null ? null : b.Binding) && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset && string.Equals(a.TailDigest, b.TailDigest); }

        // [Constraint] step 4: one Cleanup fact per change of effect (Observed once capture, browser and owned
        //   processes are all Retired, otherwise Unknown), each frozen and resent unchanged until durable. The later
        //   steps need capture and owned processes Retired and the fact for the current effect durable. The lifecycle
        //   itself gates nothing on RetireBrowser: an active browser/provider/profile tail remains reported honestly
        //   (BrowserOwed, Cleanup Unknown) and is re-driven each attempt. Browser Retired includes joined profile
        //   attempts; a settled Retained directory is separately disclosed operational residue, not running work.
        //   Cleanup Observed establishes this physical-end conjunction, never profile absence. Release is still
        //   held: ILiveHandoff binds
        //   only once cleanup is observed from durable facts, so while Cleanup is Unknown the handoff owner answers
        //   Owed (CleanupNotObserved) and release waits until the browser retirement is established or Root changes
        //   that rule.
        private bool CleanupStep(StartupStanding held, Attempt attempt, bool retired)
        {
            attempt.Step = LifecycleFaultStep.Cleanup;
            ObservedEffect effect = retired ? ObservedEffect.Observed : ObservedEffect.Unknown;
            for (int round = 0; round < 2; round++)
            {
                LifecycleFact pending = _standing.PendingCleanup;
                if (pending == null)
                {
                    ObservedEffect? last = _standing.LastCleanup;
                    if (last.HasValue && last.Value == effect) break;
                    ClockReading now = _observation.ReadClock();
                    if (now == null || now.Observed == null) return Cleanup(attempt, retired);
                    _standing.HoldCleanup(LifecycleTranslation.Cleanup(_standing.Cleanups + 1, effect, now.Observed, Cutoff(held)));
                    pending = _standing.PendingCleanup;
                }
                if (!RecordFact(held, pending, attempt)) return Cleanup(attempt, retired);
                _standing.CleanupRecorded();
            }
            if (_standing.Has(EndingStep.CaptureRetired) && _standing.Has(EndingStep.ProcessesRetired)) return true;
            return Cleanup(attempt, retired);
        }

        private bool Cleanup(Attempt attempt, bool retired)
        {
            bool capture = _standing.Has(EndingStep.CaptureRetired);
            bool browser = _standing.Has(EndingStep.BrowserRetired) && _standing.Has(EndingStep.ProcessesRetired);
            if (!capture && !browser) attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.CaptureOwed, ReleaseBlocker.BrowserOwed, ReleaseBlocker.CleanupNotObserved);
            else if (!capture) attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.CaptureOwed, ReleaseBlocker.CleanupNotObserved);
            else if (!browser) attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.BrowserOwed, ReleaseBlocker.CleanupNotObserved);
            else attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.CleanupNotObserved);
            return false;
        }

        // [Constraint] Supplemental facts run only on already owned startup/ending turns and under this attempt's
        //   unchanged cut/token. No optional failure schedules another turn or holds capture, result or release.
        //   An established StaleAuthority still applies the existing fence through RecordFact/Record.
        private void ObserveHostAssociation(StartupStanding held, Attempt attempt)
        {
            if (_standing.Fenced || held.Stage < StartupStage.ActivationDurable) return;
            LifecycleFact fact = _standing.HostAssociation;
            if (fact == null)
            {
                ProcessRef self = null;
                try
                {
                    if (!Within(attempt)) return;
                    OwnedMembers members = _processRead.ReadMembers(Scope(held.Binding));
                    if (members != null) self = members.Self;
                }
                catch (Exception) { return; }
                if (self == null || self.Pid <= 0 || self.StartTime == default(DateTimeOffset)) return;
                ObservationTime finding = LifecycleTranslation.Unavailable();
                try
                {
                    if (Within(attempt))
                    {
                        ClockReading reading = _observation.ReadClock();
                        if (reading != null && reading.Observed != null) finding = reading.Observed;
                    }
                }
                catch (Exception) { }
                fact = _standing.HoldHostAssociation(LifecycleTranslation.HostAssociation(held.Binding, self, finding));
            }
            RecordProcessFact(held, fact, attempt);
        }

        private void ObserveRunnerProcess(StartupStanding held, Attempt attempt)
        {
            if (_standing.Fenced || held.Stage < StartupStage.ActivationDurable || held.Runner == null) return;
            LifecycleFact fact = _standing.RunnerObservation;
            if (fact == null)
            {
                try
                {
                    if (!Within(attempt)) return;
                    ObserveProcessesResult seen = _observation.ObserveProcesses(
                        new ObserveProcessesRequest(ImmutableArray.Create(held.Runner), attempt.Cut), attempt.Cancellation);
                    ProcessStanding runner = LifecycleTranslation.StandingOf(seen, held.Runner);
                    LifecycleFact candidate = LifecycleTranslation.RunnerObservation(held.Binding, runner);
                    if (candidate != null) fact = _standing.HoldRunnerObservation(candidate, runner.Observed);
                }
                catch (Exception) { return; }
            }
            RecordProcessFact(held, fact, attempt);
        }

        private void RecordProcessFact(StartupStanding held, LifecycleFact fact, Attempt attempt)
        {
            if (fact == null || _standing.Fenced || _standing.Recorded(fact.Identity)) return;
            try
            {
                if (Within(attempt) && RecordFact(held, fact, attempt)) attempt.Established = true;
            }
            catch (Exception) { }
        }

        private bool Within(Attempt attempt)
        {
            return !attempt.Cancellation.IsCancellationRequested && !attempt.Cut.Lapsed(_time.GetElapsedTime(attempt.Cut.EntryTimestamp));
        }

        // [Constraint] step 5: Delivered from an AwaitRelease naming the terminal; Undeliverable from the runner-loss
        //   latch or an observed exit of the held runner; Alive or Unknown leaves delivery owed.
        private bool DeliveryStep(StartupStanding held, Attempt attempt)
        {
            attempt.Step = LifecycleFaultStep.Delivery;
            if (_standing.Has(EndingStep.DeliveryRecorded)) return true;
            if (_standing.Delivery == TerminalDeliveryStanding.None)
            {
                if (_standing.RunnerLost) _standing.RecordDelivery(TerminalDeliveryStanding.Undeliverable, _standing.RunnerLossObserved);
                else
                {
                    LifecycleFact runner = _standing.RunnerObservation;
                    ObservationTime finding = _standing.RunnerFinding;
                    if (runner != null && runner.Observation == BoundaryObservationKind.ProcessExitObserved && finding != null)
                        _standing.RecordDelivery(TerminalDeliveryStanding.Undeliverable, finding);
                }
            }
            TerminalDeliveryStanding delivery = _standing.Delivery;
            ObservationTime observed = _standing.DeliveryObserved;
            if (delivery == TerminalDeliveryStanding.None || observed == null)
            {
                attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.HandoffOwed);
                return false;
            }
            LifecycleFact fact = _standing.Freeze(LifecycleTranslation.Delivery(delivery, observed, Cutoff(held)));
            if (!RecordFact(held, fact, attempt))
            {
                attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.HandoffOwed);
                return false;
            }
            _standing.Establish(EndingStep.DeliveryRecorded);
            return true;
        }

        // [Constraint] step 6: CloseCommandRecording once the line has returned and SettleOwed answers None, with one
        //   frozen closing observation.
        private bool CloseStep(StartupStanding held, Attempt attempt)
        {
            attempt.Step = LifecycleFaultStep.RecordingClose;
            if (_standing.Has(EndingStep.RecordingClosed)) return true;
            if (_standing.LineInProgress)
            {
                attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.WritersOwed);
                return false;
            }
            LineFacts facts = Settle(attempt);
            if (facts != LineFacts.Settled)
            {
                attempt.Blockers = ImmutableArray.Create(facts == LineFacts.Owed ? ReleaseBlocker.LineFactsOwed : ReleaseBlocker.LineFactRefused);
                return false;
            }
            ObservationTime observed = _standing.ClosureObserved;
            if (observed == null)
            {
                ClockReading now = _observation.ReadClock();
                if (now == null || now.Observed == null)
                {
                    attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.WritersOwed);
                    return false;
                }
                observed = _standing.FreezeClosure(now.Observed);
            }
            CloseRecordingAnswer closed = _history.CloseCommandRecording(new CloseRecordingRequest(held.Grant, observed, attempt.Cut), attempt.Cancellation);
            if (closed != null && closed.Status == CloseRecordingStatus.Closed)
            {
                _standing.Establish(EndingStep.RecordingClosed);
                attempt.Established = true;
                return true;
            }
            if (closed != null && closed.Status == CloseRecordingStatus.StaleAuthority) _standing.MarkFenced();
            attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.WritersOwed);
            return false;
        }

        // [Constraint] step 7: OfferLiveHandoff with step 3's TemporaryFramesRemoved.
        private bool HandoffStep(StartupStanding held, Attempt attempt)
        {
            attempt.Step = LifecycleFaultStep.Handoff;
            if (_standing.Has(EndingStep.HandoffBound)) return true;
            LiveHandoffAnswer handoff = _handoff.OfferLiveHandoff(new LiveHandoffRequest(held.Grant, _standing.TemporaryFramesRemoved, attempt.Cut), attempt.Cancellation);
            if (handoff != null && handoff.Status == LiveHandoffStatus.HandoffBound)
            {
                _standing.Establish(EndingStep.HandoffBound);
                attempt.Established = true;
                return true;
            }
            if (handoff != null && handoff.Status == LiveHandoffStatus.StaleAuthority) _standing.MarkFenced();
            attempt.Blockers = LifecycleTranslation.Blockers(handoff == null ? default(ImmutableArray<HandoffBlocker>) : handoff.Blockers);
            return false;
        }

        // [Constraint] step 8 (and the abandonment's release): the timer retired first, then Release; Released or
        //   an already stale grant publishes Released, then OwedEndingProgress is retired. Owed, Retained, Expired or
        //   Cancelled keep authority held (AuthorityOwed).
        private bool ReleaseStep(StartupStanding held, Attempt attempt)
        {
            attempt.Step = LifecycleFaultStep.DeadlineRetirement;
            if (!RetireDeadline(held.Binding, attempt.Cut, attempt.Cancellation))
            {
                attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.AuthorityOwed);
                return false;
            }
            attempt.Step = LifecycleFaultStep.AuthorityRelease;
            ReleaseResult released = _authority.Release(new ReleaseRequest(held.Grant, attempt.Cut), attempt.Cancellation);
            if (released == null || released.Status != AuthorityReleaseStatus.Released && released.Status != AuthorityReleaseStatus.StaleAuthority)
            {
                attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.AuthorityOwed);
                return false;
            }
            _standing.MarkReleased();
            attempt.Established = true;
            attempt.Step = LifecycleFaultStep.ProgressRetirement;
            _progress.Retire(held.Binding, attempt.Cut, attempt.Cancellation);
            attempt.Blockers = ImmutableArray<ReleaseBlocker>.Empty;
            return true;
        }

        // [Constraint] step 9, once: non-blocking; Enqueued, Busy or Closed is never awaited or retried here.
        private void Kick(StartupStanding held, Attempt attempt)
        {
            attempt.Step = LifecycleFaultStep.Kick;
            if (_standing.Has(EndingStep.Kicked)) return;
            _standing.Establish(EndingStep.Kicked);
            _kick.Kick(new KickRequest(held.Binding));
        }

        private void Abandonment(Attempt attempt)
        {
            attempt.Reported = true;
            ReleaseStep(_standing.Startup, attempt);
        }

        // [Constraint] a fenced ending writes nothing more: once owned processes are Retired the timer is retired, the
        //   stale grant released and the later writer kicked. It offers no handoff, so a browser retirement still Owed
        //   holds nothing here; a stale grant's release is not a next-test release.
        private void FencedCourse(StartupStanding held, Attempt attempt)
        {
            if (!_standing.Has(EndingStep.ProcessesRetired))
            {
                attempt.Blockers = ImmutableArray.Create(ReleaseBlocker.BrowserOwed);
                return;
            }
            if (ReleaseStep(held, attempt)) Kick(held, attempt);
        }

        // [Constraint] ReadBoundary after the last sequence read; every new loss is attributed now
        //   (AttributedCommand of its sequence, copied whole) and frozen into the pending order. An unreadable
        //   reading reads nothing and is owed, never no loss.
        private bool ReadLosses(StartupStanding held, Attempt attempt, LossOrder order, ObservationTime receipt)
        {
            BrowserBoundaryReading reading = _sessions.ReadBoundary(new ReadBoundaryRequest(held.Binding, _standing.LossesRead, attempt.Cut), attempt.Cancellation);
            if (reading == null || reading.Status != BoundaryReadingStatus.Read || reading.Losses.IsDefault) return false;
            foreach (BrowserLoss loss in reading.Losses)
            {
                if (loss == null || loss.Sequence <= _standing.LossesRead) continue;
                bool before = order == LossOrder.BeforeTerminal || order == LossOrder.ByReceipt && LifecycleTranslation.ReceivedBefore(loss.Received, receipt);
                _standing.AddLoss(loss.Sequence, LifecycleTranslation.Loss(loss, _lines.AttributedCommand(loss.Sequence)), before);
            }
            return true;
        }

        // [Constraint] records the pending losses in order (with `beforeTerminalOnly`, up to the first one that
        //   follows the terminal); false at the first one not durable, which stays first. `elected` is the first loss
        //   whose own record elected the terminal (its basis names it).
        private bool RecordLosses(StartupStanding held, Attempt attempt, bool beforeTerminalOnly, out LifecycleFact elected)
        {
            elected = null;
            while (true)
            {
                LifecycleFact loss = _standing.NextLoss(beforeTerminalOnly);
                if (loss == null) return true;
                LifecycleAnswer answer = Record(held, loss, attempt);
                if (answer == null || !LifecycleTranslation.Established(answer.Status)) return false;
                TerminalSnapshot terminal = answer.Terminal;
                bool electedNow = _standing.Terminal == null && terminal != null && terminal.Basis != null && terminal.Basis.Kind == BasisKind.Lifecycle && string.Equals(terminal.Basis.FactId, loss.Identity, StringComparison.Ordinal);
                if (electedNow && elected == null) elected = loss;
                _standing.HoldTerminal(terminal);
                _standing.LossRecorded();
                attempt.Established = true;
            }
        }

        private bool RecordFact(StartupStanding held, LifecycleFact fact, Attempt attempt)
        {
            LifecycleAnswer answer = Record(held, fact, attempt);
            if (answer == null || !LifecycleTranslation.Established(answer.Status)) return false;
            _standing.MarkRecorded(fact.Identity);
            _standing.HoldTerminal(answer.Terminal);
            attempt.Established = true;
            return true;
        }

        private LifecycleAnswer Record(StartupStanding held, LifecycleFact fact, Attempt attempt)
        {
            LifecycleAnswer answer = _history.RecordLifecycle(new LifecycleRequest(held.Grant, fact, attempt.Cut), attempt.Cancellation);
            if (answer != null && answer.Status == LifecycleStatus.StaleAuthority) _standing.MarkFenced();
            return answer;
        }

        private EndAnswer EndReport()
        {
            if (_standing.Abandoned.HasValue || _standing.Fenced) return new EndAnswer(EndStatus.Refused, null, true, ImmutableArray<ReleaseBlocker>.Empty, _standing.LastFault);
            TerminalSnapshot terminal = _standing.Terminal;
            if (terminal != null) return new EndAnswer(EndStatus.TerminalReported, terminal, true, ImmutableArray<ReleaseBlocker>.Empty, _standing.LastFault);
            return new EndAnswer(EndStatus.Owed, null, true, TerminalBlockers(), _standing.LastFault);
        }

        private ReleaseAnswer ReleaseReport()
        {
            if (_standing.Phase == RunPhase.Released) return new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, _standing.LastFault);
            if (_standing.Fenced) return new ReleaseAnswer(ReleaseStatus.Refused, ImmutableArray<ReleaseBlocker>.Empty, _standing.LastFault);
            return new ReleaseAnswer(ReleaseStatus.Owed, _standing.Terminal == null ? TerminalBlockers() : _standing.Blockers, _standing.LastFault);
        }

        // [Constraint] the latest attempt's terminal blockers or caught inability; otherwise TerminalOwed alone.
        private ImmutableArray<ReleaseBlocker> TerminalBlockers()
        {
            ImmutableArray<ReleaseBlocker> blockers = _standing.Blockers;
            for (int i = 0; i < blockers.Length; i++)
            {
                if (blockers[i] == ReleaseBlocker.TerminalOwed || blockers[i] == ReleaseBlocker.LifecycleFault) return blockers;
            }
            return ImmutableArray.Create(ReleaseBlocker.TerminalOwed);
        }

        // [Constraint] the ending's frozen cutoff: the receipt or lapse reading in the held clock domain, frozen on
        //   first use; a loss election froze its own observation.
        private ObservationTime Cutoff(StartupStanding held)
        {
            ObservationTime cutoff = _standing.Cutoff;
            if (cutoff != null) return cutoff;
            long? receipt = _standing.NormalEndReceipt;
            long? lapse = _standing.LapseTimestamp;
            string domain = held.Inputs != null && held.Inputs.Deadline != null ? held.Inputs.Deadline.ClockDomain : null;
            if (receipt.HasValue) _standing.FreezeCutoff(LifecycleTranslation.Reading(receipt.Value, _time.TimestampFrequency, domain));
            else if (lapse.HasValue) _standing.FreezeCutoff(LifecycleTranslation.Reading(lapse.Value, _time.TimestampFrequency, domain));
            return _standing.Cutoff;
        }

        private MonotonicCut EndingCut()
        {
            return new MonotonicCut(_time.GetTimestamp(), EndingAttemptBound);
        }

        // [Constraint] a request-only bound for the Stop order's step 2 made on a reporting or answering thread
        //   (the runner-loss latch, a line fault): RetireBrowser and owned-process Retire make their closure and stop
        //   requests whatever the cut and wait for no join; later attempts re-drive and join them.
        private MonotonicCut RequestOnlyCut()
        {
            return new MonotonicCut(_time.GetTimestamp(), TimeSpan.Zero);
        }

        private static string Domain(StartupStanding held)
        {
            return held.Inputs != null && held.Inputs.Deadline != null ? held.Inputs.Deadline.ClockDomain : null;
        }

        private LineAnswer Ended()
        {
            TerminalSnapshot terminal = _standing.Terminal;
            if (terminal != null) return new LineAnswer(LineStatus.Terminal, RunEnded, ContinuationKind.Stop, terminal, TerminalPersistence.Durable);
            return new LineAnswer(LineStatus.Terminal, RunEnded, ContinuationKind.Stop, null, TerminalPersistence.Unconfirmed);
        }

        private static LineAnswer Refused(string message)
        {
            return new LineAnswer(LineStatus.Refused, message, ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
        }

        // [Constraint] the execution's OwnedScope, derived and never allocated: (execution id, Execution).
        private static OwnedScope Scope(ExecutionBinding binding)
        {
            return new OwnedScope(binding.ExecutionId, OwnedScopeKind.Execution);
        }

        private enum LossOrder { BeforeTerminal, ByReceipt, AfterTerminal }

        private enum LineFacts { Settled, Owed, Refused, RefusedParticipantOnly }

        private enum LateStanding { Settled, Owed, Refused, LossesOwed }

        // [Constraint] one lifecycle attempt's own operation: its cut and token, whether it established a step
        //   (OwedEndingProgress's input) and what it left owed.
        private sealed class Attempt
        {
            internal Attempt(MonotonicCut cut, CancellationToken cancellation) { Cut = cut; Cancellation = cancellation; }
            internal MonotonicCut Cut { get; }
            internal CancellationToken Cancellation { get; }
            internal bool Established;
            internal bool Reported;
            internal LifecycleFaultStep? Step;
            internal ImmutableArray<ReleaseBlocker> Blockers = ImmutableArray<ReleaseBlocker>.Empty;
        }
    }
}
