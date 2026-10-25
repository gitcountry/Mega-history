// ◆ Starting, Admitting, Ending, Abandoning, Released; this host's startup; the authored line in progress; live grant;
//   owed facts; delivery standing (class L, never held across a call).
using System;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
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

    // [Constraint] State: one private gate guards every field. No call is made under it except reading the received
    //   TimeProvider (TryReceiveEnd's receipt and the startup writes' elapsed-first lapse check), so every member
    //   answers at once and none is ever held across a collaborator call.
    internal sealed class RunStanding
    {
        // [Constraint] the ending cause TryReceiveEnd latches; D1 and the loss election pass their own.
        internal const string NormalEndCause = "NormalEnd";

        private readonly object _gate = new object();
        private readonly TimeProvider _time;
        private RunPhase _phase = RunPhase.Starting;
        private string _invocationId;
        private StartupStanding _startup;
        private bool _abandonedSet;
        private AbandonCause _abandoned;
        private bool _endedFromStarting;
        private string _endingCause;
        private long _normalEndReceipt;
        private bool _lineInProgress;
        private bool _attemptInProgress;
        private TerminalDeliveryStanding _delivery = TerminalDeliveryStanding.None;
        private bool _runnerLost;
        private ObservationTime _runnerLossObserved;

        // [Constraint] time is the process TimeProvider, read only inside this State's gate: TryReceiveEnd's receipt
        //   and the startup writes' elapsed-first lapse check of the held execution cut.
        internal RunStanding(TimeProvider time)
        {
            if (time == null) throw new ArgumentNullException(nameof(time));
            _time = time;
        }

        internal RunPhase Phase { get { lock (_gate) return _phase; } }
        // [Constraint] null until this host acquires for an invocation; then the one startup this host may resume. A
        //   second invocation is always refused (one execution per private host), during and after this one.
        // [Constraint] one consistent immutable snapshot under this State's short gate; old snapshots never change.
        internal StartupStanding Startup { get { lock (_gate) return _startup; } }
        // [Constraint] each startup write below succeeds only while the phase is Starting (and, once held, the deadline
        //   cut has not lapsed); false means the caller stops startup. TryHoldInputs and TryReach also refuse once
        //   RunnerLost; TryBeginStartup and TryHoldDeadline never do, so an acquired grant is always held with a
        //   running deadline and released through it. They are only called by the startup attempt holding the lifecycle
        //   attempt slot, so no two callers ever acquire, stamp or hold inputs for one startup.
        // [Constraint] TryBeginStartup holds the first startup only, for the invocation it names: once a startup is
        //   held, or a runner loss latched another invocation, it answers false. A runner loss already latched for
        //   this same invocation is inherited (TryHoldInputs and TryReach then refuse).
        internal bool TryBeginStartup(string invocationId, ExecutionBinding binding, WriterGrant grant, ProcessRef runner)
        {
            if (invocationId == null) throw new ArgumentNullException(nameof(invocationId));
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (grant == null) throw new ArgumentNullException(nameof(grant));
            lock (_gate)
            {
                if (_phase != RunPhase.Starting || _startup != null) return false;
                if (_invocationId != null && !string.Equals(_invocationId, invocationId, StringComparison.Ordinal)) return false;
                _invocationId = invocationId;
                _startup = new StartupStanding(binding, grant, runner, false, default(MonotonicCut), null, StartupStage.Acquired);
                return true;
            }
        }

        // [Constraint] holds the execution cut once, right after TryBeginStartup; a second hold answers false and
        //   never restamps it.
        internal bool TryHoldDeadline(MonotonicCut deadline)
        {
            lock (_gate)
            {
                if (_phase != RunPhase.Starting || _startup == null || _startup.DeadlineHeld) return false;
                StartupStanding held = _startup;
                _startup = new StartupStanding(held.Binding, held.Grant, held.Runner, true, deadline, held.Inputs, held.Stage);
                return true;
            }
        }

        // [Constraint] holds the inputs once, after the deadline, only when they name this host's invocation.
        internal bool TryHoldInputs(ActivateRequest inputs)
        {
            if (inputs == null) throw new ArgumentNullException(nameof(inputs));
            lock (_gate)
            {
                if (_phase != RunPhase.Starting || _startup == null || !_startup.DeadlineHeld) return false;
                if (LapsedLocked() || _runnerLost || _startup.Inputs != null) return false;
                if (!string.Equals(inputs.InvocationId, _invocationId, StringComparison.Ordinal)) return false;
                StartupStanding held = _startup;
                _startup = new StartupStanding(held.Binding, held.Grant, held.Runner, true, held.DeadlineCut, inputs, held.Stage);
                return true;
            }
        }

        // [Constraint] records `stage` only while the phase is still Starting; Complete also moves Starting to
        //   Admitting in the same step. False once the phase has left Starting (Ending, Abandoning, Released): nothing
        //   is recorded, nothing becomes Admitting, and the caller stops live setup. A late S3 or S4 return therefore
        //   never revives an ended lifecycle.
        // [Constraint] stages advance one at a time: Prepared needs the deadline and inputs held, each later stage the
        //   one before it; a stage already reached answers true and changes nothing; a skipped stage answers false.
        internal bool TryReach(StartupStage stage)
        {
            lock (_gate)
            {
                if (_phase != RunPhase.Starting || _startup == null) return false;
                if (LapsedLocked() || _runnerLost) return false;
                StartupStanding held = _startup;
                if (stage <= held.Stage) return true;
                if (stage != held.Stage + 1) return false;
                if (stage == StartupStage.Prepared && (!held.DeadlineHeld || held.Inputs == null)) return false;
                _startup = new StartupStanding(held.Binding, held.Grant, held.Runner, held.DeadlineHeld, held.DeadlineCut, held.Inputs, stage);
                if (stage == StartupStage.Complete) _phase = RunPhase.Admitting;
                return true;
            }
        }

        // [Constraint] Precondition: from Ending, the lifecycle's pre-activation ReadExecution, made while holding the
        //   lifecycle attempt slot (so no startup call that could freeze an activation is in flight), has definitively
        //   established no activation for this tenure (absent, or another original epoch). An unknown read never
        //   permits abandonment.
        // [Constraint] Starting, or that pre-activation Ending, to Abandoning, once, with its cause. Records the state
        //   only; ExecutionLifecycle retires the timer and settles release. False from Admitting, Abandoning or
        //   Released; a durable activation of this tenure follows the ending course instead. This permits D1 Ending ->
        //   D4 absent -> Abandoning without reviving it.
        // [Constraint] an Ending is pre-activation only when it was entered from Starting before ActivationDurable was
        //   reached; an Ending entered from Admitting, or after ActivationDurable, never abandons.
        internal bool TryEnterAbandoning(AbandonCause cause)
        {
            lock (_gate)
            {
                bool fromStarting = _phase == RunPhase.Starting;
                bool preActivationEnding = _phase == RunPhase.Ending && _endedFromStarting
                    && (_startup == null || _startup.Stage < StartupStage.ActivationDurable);
                if (!fromStarting && !preActivationEnding) return false;
                _phase = RunPhase.Abandoning;
                _abandoned = cause;
                _abandonedSet = true;
                return true;
            }
        }

        // [Constraint] the cause TryEnterAbandoning recorded, kept after Released; reading it when nothing was
        //   abandoned is a caller defect (InvalidOperationException).
        internal AbandonCause Abandoned
        {
            get
            {
                lock (_gate)
                {
                    if (!_abandonedSet) throw new InvalidOperationException("nothing was abandoned");
                    return _abandoned;
                }
            }
        }

        // [Constraint] a line begins only while Admitting. LineInProgress is true from TryBeginLine until that line's
        //   Run has returned (EndLine in its finally), whatever its facts' durability: a result, uncertainty or closing
        //   boundary that Run could not make durable stays owed in the line unit (ILineExecution.SettleOwed), never in
        //   this flag, so an ending never waits on a settlement it drives itself. Each ending step that needs a line's
        //   facts (the normal end's terminal step, CloseCommandRecording) waits for LineInProgress false, then runs
        //   SettleOwed itself and proceeds only on None.
        // [Constraint] one line at a time, and none once the runner loss latched (it closes admission); EndLine clears
        //   the flag in any phase, so a line begun while Admitting still ends after the run entered Ending.
        internal bool TryBeginLine()
        {
            lock (_gate)
            {
                if (_phase != RunPhase.Admitting || _lineInProgress || _runnerLost) return false;
                _lineInProgress = true;
                return true;
            }
        }

        internal void EndLine()
        {
            lock (_gate) _lineInProgress = false;
        }

        internal bool LineInProgress { get { lock (_gate) return _lineInProgress; } }

        // [Constraint] Starting or Admitting to Ending, once; D1 takes it without the lifecycle attempt slot or
        //   storage.
        internal bool TryEnterEnding(string cause)
        {
            if (cause == null) throw new ArgumentNullException(nameof(cause));
            lock (_gate)
            {
                if (_phase != RunPhase.Starting && _phase != RunPhase.Admitting) return false;
                _endedFromStarting = _phase == RunPhase.Starting;
                _phase = RunPhase.Ending;
                _endingCause = cause;
                return true;
            }
        }

        // [Constraint] the cause the first ending latched (NormalEndCause for TryReceiveEnd, else the one D1 or the
        //   loss election passed); null until then, and for an abandonment from Starting.
        internal string EndingCause { get { lock (_gate) return _endingCause; } }

        // [Constraint] the normal end's receipt, class L like D1 (no slot, no storage), End's first act. Inside the
        //   short gate D1's TryEnterEnding also takes, it reads the receipt timestamp and compares it, elapsed first,
        //   with the held execution cut: Admitting to Ending, once, freezing that timestamp as the normal end, only
        //   when the cut had not lapsed at it and no ending was entered; false otherwise, with nothing changed (a
        //   lapsed receipt is the deadline's). Because the reading is taken under the gate, whoever holds the gate
        //   first also holds the earlier reading: a pre-lapse End can never lose to D1 by a preemption between reading
        //   and latch. Neither undoes the other.
        internal bool TryReceiveEnd()
        {
            lock (_gate)
            {
                if (_phase != RunPhase.Admitting || _startup == null || !_startup.DeadlineHeld) return false;
                long receipt = _time.GetTimestamp();
                MonotonicCut cut = _startup.DeadlineCut;
                if (cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp, receipt))) return false;
                _phase = RunPhase.Ending;
                _endingCause = NormalEndCause;
                _normalEndReceipt = receipt;
                return true;
            }
        }

        // [Constraint] the frozen receipt timestamp of the normal end (the NormalEnd fact's Observed and the capture
        //   cutoff are built from it), 0 unless TryReceiveEnd held; never replaced by a later reading or commit time.
        internal long NormalEndReceipt { get { lock (_gate) return _normalEndReceipt; } }

        // [Constraint] the lifecycle attempt slot. At most one lifecycle attempt runs at a time: a whole startup
        //   attempt (S1 to S4: acquisition, deadline stamp and arming, policy resolution and held inputs, Activate,
        //   StartCapture, and every continuation after them), or an ending or abandonment attempt, whoever starts it
        //   (End, AwaitRelease, the deadline callback's D4 onward, OwedEndingProgress, ObserveBoundary, Retire). D1 to
        //   D3 never take it. A caller that cannot take it performs nothing and answers from current standing (Owed;
        //   for a startup retry, Uncertain). The holder keeps it until its last call has returned, including a store
        //   call that overran its cut (A32), so no attempt ever overlaps another's native work. False once Released.
        // [Constraint] occupancy is independent of the phase: no phase change takes or drops it, MarkReleased only
        //   stops new takers, and only EndLifecycleAttempt frees it. `established` is OwedEndingProgress's input,
        //   passed there by the holder; this State keeps no copy.
        internal bool TryBeginLifecycleAttempt()
        {
            lock (_gate)
            {
                if (_phase == RunPhase.Released || _attemptInProgress) return false;
                _attemptInProgress = true;
                return true;
            }
        }

        internal void EndLifecycleAttempt(bool established)
        {
            lock (_gate) _attemptInProgress = false;
        }

        internal bool LifecycleAttemptInProgress { get { lock (_gate) return _attemptInProgress; } }

        // [Constraint] Delivered only from an AwaitRelease naming the reported terminal; Undeliverable only from an
        //   observed runner exit or an observed channel loss (a Runner Disconnected observation). A timeout or an
        //   unobserved silence is neither.
        // [Constraint] the first recorded standing is kept; None is no delivery (ArgumentException).
        internal void RecordDelivery(TerminalDeliveryStanding delivery)
        {
            if (delivery == TerminalDeliveryStanding.None) throw new ArgumentException("None is no delivery", nameof(delivery));
            lock (_gate)
            {
                if (_delivery == TerminalDeliveryStanding.None) _delivery = delivery;
            }
        }

        internal TerminalDeliveryStanding Delivery { get { lock (_gate) return _delivery; } }

        // [Constraint] the first observed runner channel loss for this host's one invocation (class L, like D1: set
        //   without the lifecycle attempt slot and without storage, never lost to a busy slot). It is latched by
        //   invocation id even before any startup is held or any binding answered, and a startup acquired later for
        //   that invocation inherits it. One value, not a queue: a later loss report is a duplicate. It is a real
        //   Disconnected observation (a Retire frame or a transport loss seen by the authenticated server), never an
        //   inferred process death. The durable TerminalDelivery(Undeliverable) fact is written later by ending step 5,
        //   under the slot, from this latch.
        // [Constraint] true when latched now or a duplicate for the latched invocation; false for another invocation
        //   than this host's, and once Released when nothing was latched. It changes no phase and closes line
        //   admission.
        internal bool TryLatchRunnerLoss(string invocationId, ObservationTime observed)
        {
            if (invocationId == null) throw new ArgumentNullException(nameof(invocationId));
            if (observed == null) throw new ArgumentNullException(nameof(observed));
            lock (_gate)
            {
                if (_runnerLost) return string.Equals(_invocationId, invocationId, StringComparison.Ordinal);
                if (_phase == RunPhase.Released) return false;
                if (_invocationId != null && !string.Equals(_invocationId, invocationId, StringComparison.Ordinal)) return false;
                _invocationId = invocationId;
                _runnerLost = true;
                _runnerLossObserved = observed;
                return true;
            }
        }

        internal bool RunnerLost { get { lock (_gate) return _runnerLost; } }

        // [Constraint] the latched loss's own observation (the Undeliverable fact's Observed); null until latched.
        internal ObservationTime RunnerLossObserved { get { lock (_gate) return _runnerLossObserved; } }

        internal void MarkReleased()
        {
            lock (_gate) _phase = RunPhase.Released;
        }

        private bool LapsedLocked()
        {
            if (!_startup.DeadlineHeld) return false;
            MonotonicCut cut = _startup.DeadlineCut;
            return cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp));
        }
    }
}
