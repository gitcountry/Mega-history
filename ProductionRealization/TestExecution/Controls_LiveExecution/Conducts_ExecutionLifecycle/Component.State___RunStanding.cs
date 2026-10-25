// ◆ Starting, Admitting, Ending, Abandoning, Released; this host's startup; the authored line in progress; live grant;
//   owed facts; delivery standing (class L, never held across a call).
using System;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Abandoning: startup ended with nothing more this host may write (nothing durable, a refused
    //   activation, or a grant that is stale or foreign); evidence faults never lead here. This private host serves no
    //   other invocation and only retires its timer and releases. Released is terminal: no transition leaves it, and
    //   every later request is refused (Closed).
    internal enum RunPhase { Starting, Admitting, Ending, Abandoning, Released }

    // [Constraint] why startup was abandoned, which decides what this host may later answer for it. NothingDurable: no
    //   activation exists for this invocation (Activate Refused(Invalid), or D4 read it Absent while holding the
    //   lifecycle attempt slot); after its Release, AwaitRelease may answer Released. OtherTenure: an activation this
    //   host did not freeze holds the binding (Refused(OriginalTenureEnded) or Refused(Conflict), or D4 read another
    //   original epoch). Fenced: this host's grant is stale or foreign. For the last two the execution may be durable
    //   and is a later writer's to settle, so AwaitRelease answers Refused and the runner gate stays closed.
    internal enum AbandonCause { NothingDurable, OtherTenure, Fenced }

    internal sealed class RunStanding
    {
        // [Constraint] time is the process TimeProvider, read only inside TryReceiveEnd's gate.
        internal RunStanding(TimeProvider time) { throw new NotImplementedException(); }
        internal RunPhase Phase { get { throw new NotImplementedException(); } }
        // [Constraint] null until this host acquires for an invocation; then the one startup this host may resume. A
        //   second invocation is always refused (one execution per private host), during and after this one.
        // [Constraint] one consistent immutable snapshot under this State's short gate; old snapshots never change.
        internal StartupStanding Startup { get { throw new NotImplementedException(); } }
        // [Constraint] each startup write below succeeds only while the phase is Starting (and, once held, the deadline
        //   cut has not lapsed); false means the caller stops startup. TryHoldInputs and TryReach also refuse once
        //   RunnerLost; TryBeginStartup and TryHoldDeadline never do, so an acquired grant is always held with a
        //   running deadline and released through it. They are only called by the startup attempt holding the lifecycle
        //   attempt slot, so no two callers ever acquire, stamp or hold inputs for one startup.
        internal bool TryBeginStartup(ExecutionBinding binding, WriterGrant grant, ProcessRef runner) { throw new NotImplementedException(); }
        internal bool TryHoldDeadline(MonotonicCut deadline) { throw new NotImplementedException(); }
        internal bool TryHoldInputs(ActivateRequest inputs) { throw new NotImplementedException(); }
        // [Constraint] records `stage` only while the phase is still Starting; Complete also moves Starting to
        //   Admitting in the same step. False once the phase has left Starting (Ending, Abandoning, Released): nothing
        //   is recorded, nothing becomes Admitting, and the caller stops live setup. A late S3 or S4 return therefore
        //   never revives an ended lifecycle.
        internal bool TryReach(StartupStage stage) { throw new NotImplementedException(); }
        // [Constraint] Precondition: from Ending, the lifecycle's pre-activation ReadExecution, made while holding the
        //   lifecycle attempt slot (so no startup call that could freeze an activation is in flight), has definitively
        //   established no activation for this tenure (absent, or another original epoch). An unknown read never
        //   permits abandonment.
        // [Constraint] Starting, or that pre-activation Ending, to Abandoning, once, with its cause. Records the state
        //   only; ExecutionLifecycle retires the timer and settles release. False from Admitting, Abandoning or
        //   Released; a durable activation of this tenure follows the ending course instead. This permits D1 Ending ->
        //   D4 absent -> Abandoning without reviving it.
        internal bool TryEnterAbandoning(AbandonCause cause) { throw new NotImplementedException(); }
        internal AbandonCause Abandoned { get { throw new NotImplementedException(); } }
        // [Constraint] a line begins only while Admitting. LineInProgress is true from TryBeginLine until that line's
        //   Run has returned (EndLine in its finally), whatever its facts' durability: a result, uncertainty or closing
        //   boundary that Run could not make durable stays owed in the line unit (ILineExecution.SettleOwed), never in
        //   this flag, so an ending never waits on a settlement it drives itself. Each ending step that needs a line's
        //   facts (the normal end's terminal step, CloseCommandRecording) waits for LineInProgress false, then runs
        //   SettleOwed itself and proceeds only on None.
        internal bool TryBeginLine() { throw new NotImplementedException(); }
        internal void EndLine() { throw new NotImplementedException(); }
        internal bool LineInProgress { get { throw new NotImplementedException(); } }
        // [Constraint] Starting or Admitting to Ending, once; D1 takes it without the lifecycle attempt slot or
        //   storage.
        internal bool TryEnterEnding(string cause) { throw new NotImplementedException(); }
        // [Constraint] the normal end's receipt, class L like D1 (no slot, no storage), End's first act. Inside the
        //   short gate D1's TryEnterEnding also takes, it reads the receipt timestamp and compares it, elapsed first,
        //   with the held execution cut: Admitting to Ending, once, freezing that timestamp as the normal end, only
        //   when the cut had not lapsed at it and no ending was entered; false otherwise, with nothing changed (a
        //   lapsed receipt is the deadline's). Because the reading is taken under the gate, whoever holds the gate
        //   first also holds the earlier reading: a pre-lapse End can never lose to D1 by a preemption between reading
        //   and latch. Neither undoes the other.
        internal bool TryReceiveEnd() { throw new NotImplementedException(); }
        // [Constraint] the frozen receipt timestamp of the normal end (the NormalEnd fact's Observed and the capture
        //   cutoff are built from it), 0 unless TryReceiveEnd held; never replaced by a later reading or commit time.
        internal long NormalEndReceipt { get { throw new NotImplementedException(); } }
        // [Constraint] the lifecycle attempt slot. At most one lifecycle attempt runs at a time: a whole startup
        //   attempt (S1 to S4: acquisition, deadline stamp and arming, policy resolution and held inputs, Activate,
        //   StartCapture, and every continuation after them), or an ending or abandonment attempt, whoever starts it
        //   (End, AwaitRelease, the deadline callback's D4 onward, OwedEndingProgress, ObserveBoundary, Retire). D1 to
        //   D3 never take it. A caller that cannot take it performs nothing and answers from current standing (Owed;
        //   for a startup retry, Uncertain). The holder keeps it until its last call has returned, including a store
        //   call that overran its cut (A32), so no attempt ever overlaps another's native work. False once Released.
        internal bool TryBeginLifecycleAttempt() { throw new NotImplementedException(); }
        internal void EndLifecycleAttempt(bool established) { throw new NotImplementedException(); }
        internal bool LifecycleAttemptInProgress { get { throw new NotImplementedException(); } }
        // [Constraint] Delivered only from an AwaitRelease naming the reported terminal; Undeliverable only from an
        //   observed runner exit or an observed channel loss (a Runner Disconnected observation). A timeout or an
        //   unobserved silence is neither.
        internal void RecordDelivery(TerminalDeliveryStanding delivery) { throw new NotImplementedException(); }
        // [Constraint] the first observed runner channel loss for this host's one invocation (class L, like D1: set
        //   without the lifecycle attempt slot and without storage, never lost to a busy slot). It is latched by
        //   invocation id even before any startup is held or any binding answered, and a startup acquired later for
        //   that invocation inherits it. One value, not a queue: a later loss report is a duplicate. It is a real
        //   Disconnected observation (a Retire frame or a transport loss seen by the authenticated server), never an
        //   inferred process death. The durable TerminalDelivery(Undeliverable) fact is written later by ending step 5,
        //   under the slot, from this latch.
        internal bool TryLatchRunnerLoss(string invocationId, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime observed) { throw new NotImplementedException(); }
        internal bool RunnerLost { get { throw new NotImplementedException(); } }
        internal void MarkReleased() { throw new NotImplementedException(); }
    }
}
