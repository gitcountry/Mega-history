// ◆ Starting, Admitting, Ending, Abandoning, Released; this host's startup; the authored line in progress; live grant;
//   owed facts; delivery standing (class L, never held across a call).
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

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

    // [Constraint] the ending course's established steps, each recorded once by the attempt that established it (the
    //   Stop order's retirements also by the slotless step-2 callers); none is ever cleared.
    internal enum EndingStep { DeadlineRetired, InterventionRecorded, CaptureStopped, CaptureRetired, BrowserRetired, ProcessesRetired, ClassResolved, DeliveryRecorded, RecordingClosed, HandoffBound, Kicked }

    // [Constraint] State: one private gate guards every field. No call is made under it except reading the received
    //   TimeProvider (TryReceiveEnd's receipt, TryEnterDeadline's lapse reading and the startup writes' elapsed-first
    //   lapse check), so every member answers at once and none is ever held across a collaborator call.
    internal sealed class RunStanding
    {
        // [Constraint] the ending cause TryReceiveEnd latches; D1 and the loss election pass their own.
        internal const string NormalEndCause = "NormalEnd";

        private readonly object _gate = new object();
        private readonly TimeProvider _time;
        private RunPhase _phase = RunPhase.Starting;
        private string _invocationId;
        private ExecutionBinding _acquisition;
        private StartupStanding _startup;
        private AbandonCause? _abandoned;
        private bool _endedFromStarting;
        private string _endingCause;
        private long? _normalEndReceipt;
        private bool _lineInProgress;
        private bool _attemptInProgress;
        private TerminalDeliveryStanding _delivery = TerminalDeliveryStanding.None;
        private bool _runnerLost;
        private ObservationTime _runnerLossObserved;
        // [Constraint] the ending memory below: written by the lifecycle attempt slot's holder, or by the slotless
        //   ending entries (D1, the normal end's receipt, a loss election, the runner-loss latch) for the cutoff, the
        //   stop contract, the Stop order's step-2 standings and delivery; each read is one consistent value.
        private bool _attemptRequested;
        private long? _lineFaultTimestamp;
        private IScriptStop _stop;
        private string _outstandingRequest;
        private long? _lapseTimestamp;
        private ObservationTime _cutoff;
        private ObservationTime _deliveryObserved;
        private BrowserInterveneAnswer _deadlineIntervention;
        private bool _deadlineIntervened;
        private TerminalSnapshot _terminal;
        private bool _fenced;
        private int _steps;
        private TriggerClass? _endingClass;
        private bool _temporaryFramesRemoved;
        private long _lossesRead;
        private readonly List<PendingLoss> _pendingLosses = new List<PendingLoss>();
        private readonly Dictionary<string, LifecycleFact> _frozenFacts = new Dictionary<string, LifecycleFact>();
        private readonly Dictionary<string, bool> _recordedFacts = new Dictionary<string, bool>();
        private LifecycleFact _hostAssociation;
        private LifecycleFact _runnerObservation;
        private ObservationTime _runnerFinding;
        private ObservationTime _closureObserved;
        private LifecycleFact _pendingCleanup;
        private ObservedEffect? _lastCleanup;
        private int _cleanups;
        private ImmutableArray<ReleaseBlocker> _blockers = ImmutableArray<ReleaseBlocker>.Empty;
        private LifecycleFaultObservation _lastFault;

        // [Constraint] time is the process TimeProvider, read only inside this State's gate: TryReceiveEnd's receipt,
        //   TryEnterDeadline's reading and the startup writes' elapsed-first lapse check of the held execution cut.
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
        //   held, or another invocation is this host's (a runner loss latched it), it answers false. A runner loss
        //   already latched for this same invocation is inherited (TryHoldInputs and TryReach then refuse).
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
                return true;
            }
        }

        // [Constraint] the cause TryEnterAbandoning recorded, kept after Released; null while nothing was abandoned.
        internal AbandonCause? Abandoned { get { lock (_gate) return _abandoned; } }

        // [Constraint] a line begins only while Admitting. LineInProgress is true from TryBeginLine until that line's
        //   Run has returned (EndLine in its finally), whatever its facts' durability: a result, uncertainty or closing
        //   boundary that Run could not make durable stays owed in the line unit (ILineExecution.SettleOwed), never in
        //   this flag, so an ending never waits on a settlement it drives itself. Each ending step that needs a line's
        //   facts (the normal end's terminal step, CloseCommandRecording) waits for LineInProgress false, then runs
        //   SettleOwed itself and proceeds only on None.
        // [Constraint] one line at a time, and none once the runner loss or a line fault latched (each closes
        //   admission); EndLine clears the flag in any phase, so a line begun while Admitting still ends after the run
        //   entered Ending.
        internal bool TryBeginLine()
        {
            lock (_gate)
            {
                if (_phase != RunPhase.Admitting || _lineInProgress || _runnerLost || _lineFaultTimestamp.HasValue) return false;
                _lineInProgress = true;
                return true;
            }
        }

        // [Constraint] the line fault latch, class L like the runner-loss latch (no slot, no storage): a line whose
        //   Run ended by an exception closes line admission for good, with one timestamp read inside the gate frozen as
        //   the fault's reading (the source stop's cutoff). It changes no phase and elects nothing: the run ends by its
        //   existing normal end or deadline course. True only for the first latch.
        internal bool TryLatchLineFault()
        {
            lock (_gate)
            {
                if (_lineFaultTimestamp.HasValue || _phase == RunPhase.Released) return false;
                _lineFaultTimestamp = _time.GetTimestamp();
                return true;
            }
        }

        // [Constraint] the frozen fault reading; null while no line fault latched.
        internal long? LineFaultTimestamp { get { lock (_gate) return _lineFaultTimestamp; } }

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
        //   loss election passed); null until then, and for an abandonment from Starting. A string for now; owed: a
        //   typed cause once the ending course maps causes to terminal classes, so no spelling can drift.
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
        //   cutoff are built from it); null unless TryReceiveEnd held, so a clock whose readings start at 0 still
        //   holds a receipt of 0; never replaced by a later reading or commit time.
        internal long? NormalEndReceipt { get { lock (_gate) return _normalEndReceipt; } }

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
        // [Constraint] a taker refused because the slot is held (never because Released) leaves a request that the
        //   holder's FinishAttempt reads, so an ending step owed by a caller that found the slot busy is scheduled.
        internal bool TryBeginLifecycleAttempt()
        {
            lock (_gate)
            {
                if (_phase == RunPhase.Released) return false;
                if (_attemptInProgress)
                {
                    _attemptRequested = true;
                    return false;
                }
                _attemptInProgress = true;
                return true;
            }
        }

        internal void EndLifecycleAttempt(bool established)
        {
            lock (_gate) _attemptInProgress = false;
        }

        // [Constraint] the holder's last act, decided in one gate step with the phase so no request is lost between
        //   the holder's last reading and the slot's release: true keeps the slot and means "schedule one wake-up now,
        //   then ask again" (the phase is Ending or Abandoning and this is the holder's first ask, or another caller
        //   found the slot held since); false frees the slot. A caller that takes the slot after it is freed runs its
        //   own attempt, so a step owed in Ending or Abandoning always has a scheduled or running attempt.
        internal bool FinishAttempt(bool first)
        {
            lock (_gate)
            {
                bool owed = _phase == RunPhase.Ending || _phase == RunPhase.Abandoning;
                if (owed && (first || _attemptRequested))
                {
                    _attemptRequested = false;
                    return true;
                }
                _attemptRequested = false;
                _attemptInProgress = false;
                return false;
            }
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

        // [Constraint] the ending cause D1 latches.
        internal const string DeadlineCause = "Deadline";
        // [Constraint] the ending cause a loss election latches through TryEnterEnding.
        internal const string LossCause = "Loss";

        // [Constraint] D1, class L like TryReceiveEnd and inside the same gate: reads one timestamp and compares it,
        //   elapsed first, with the held execution cut; Starting or Admitting to Ending, once, freezing that reading
        //   as the lapse, only when the cut had lapsed at it; false otherwise with nothing changed (no startup or no
        //   held deadline, not lapsed, or an ending already entered). Whoever takes the gate first holds the earlier
        //   reading, so an End received before the lapse always wins and a lapsed End never does.
        internal bool TryEnterDeadline()
        {
            lock (_gate)
            {
                if (_phase != RunPhase.Starting && _phase != RunPhase.Admitting) return false;
                if (_startup == null || !_startup.DeadlineHeld) return false;
                long reading = _time.GetTimestamp();
                MonotonicCut cut = _startup.DeadlineCut;
                if (!cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp, reading))) return false;
                _endedFromStarting = _phase == RunPhase.Starting;
                _phase = RunPhase.Ending;
                _endingCause = DeadlineCause;
                _lapseTimestamp = reading;
                return true;
            }
        }

        // [Constraint] the frozen lapse reading of D1 (the Deadline fact, the timeout notice and the source cutoff
        //   are built from it); null unless TryEnterDeadline held.
        internal long? LapseTimestamp { get { lock (_gate) return _lapseTimestamp; } }

        // [Constraint] this host's one invocation (a begun acquisition's, a held startup's or a latched runner loss's);
        //   null until then.
        internal string InvocationId { get { lock (_gate) return _invocationId; } }

        // [Constraint] false only when another invocation than `invocationId` is already this host's (a begun
        //   acquisition's, a held startup's or a latched runner loss's), so nothing is acquired for a second
        //   invocation.
        internal bool AdmitsInvocation(string invocationId)
        {
            if (invocationId == null) throw new ArgumentNullException(nameof(invocationId));
            lock (_gate) return _invocationId == null || string.Equals(_invocationId, invocationId, StringComparison.Ordinal);
        }

        // [Constraint] the acquisition-attempt fact, published by the startup attempt holding the lifecycle attempt
        //   slot before it calls Acquire, in one gate step with the invocation check: from then on `invocationId` is
        //   this host's one invocation and `binding` the one execution whose acquisition may have begun here, while
        //   Acquire is still in flight and after it returned, granted or not (an unknown or refused answer never
        //   proves its effect did not happen). It is never cleared or replaced: one value, not a queue. False, with
        //   nothing published, when another invocation is already this host's.
        internal bool TryBeginAcquisition(string invocationId, ExecutionBinding binding)
        {
            if (invocationId == null) throw new ArgumentNullException(nameof(invocationId));
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            lock (_gate)
            {
                if (_invocationId != null && !string.Equals(_invocationId, invocationId, StringComparison.Ordinal)) return false;
                _invocationId = invocationId;
                if (_acquisition == null) _acquisition = binding;
                return true;
            }
        }

        // [Constraint] whether `binding` names the execution TryBeginAcquisition published (by the binding identity
        //   StartupStanding.Names uses); false before any acquisition began and for every other binding.
        internal bool AcquisitionMayHaveBegun(ExecutionBinding binding)
        {
            lock (_gate) return StartupStanding.SameBinding(_acquisition, binding);
        }

        // [Constraint] the stop contract the first Activate of this host's startup supplied, held until release.
        internal void HoldStop(IScriptStop stop)
        {
            if (stop == null) throw new ArgumentNullException(nameof(stop));
            lock (_gate)
            {
                if (_stop == null) _stop = stop;
            }
        }

        internal IScriptStop Stop { get { lock (_gate) return _stop; } }

        // [Constraint] the runner's Execute request outstanding while its line is being admitted or runs, the one a
        //   timeout notice answers: held only while no other request is outstanding (a concurrent Execute never
        //   replaces the request actually blocked); DropRequest clears only that same request.
        internal bool TryHoldRequest(string requestId)
        {
            lock (_gate)
            {
                if (_outstandingRequest != null) return false;
                _outstandingRequest = requestId;
                return true;
            }
        }

        internal void DropRequest(string requestId)
        {
            lock (_gate)
            {
                if (string.Equals(_outstandingRequest, requestId, StringComparison.Ordinal)) _outstandingRequest = null;
            }
        }

        internal string OutstandingRequest { get { lock (_gate) return _outstandingRequest; } }

        // [Constraint] the ending's frozen source cutoff (the normal end's receipt, the lapse, the election's
        //   observation); the first frozen value is kept and never moves.
        internal void FreezeCutoff(ObservationTime cutoff)
        {
            if (cutoff == null) throw new ArgumentNullException(nameof(cutoff));
            lock (_gate)
            {
                if (_cutoff == null) _cutoff = cutoff;
            }
        }

        internal ObservationTime Cutoff { get { lock (_gate) return _cutoff; } }

        // [Constraint] RecordDelivery with the observation the TerminalDelivery fact carries; the first recorded
        //   standing and its observation are kept together.
        internal void RecordDelivery(TerminalDeliveryStanding delivery, ObservationTime observed)
        {
            if (delivery == TerminalDeliveryStanding.None) throw new ArgumentException("None is no delivery", nameof(delivery));
            if (observed == null) throw new ArgumentNullException(nameof(observed));
            lock (_gate)
            {
                if (_delivery != TerminalDeliveryStanding.None) return;
                _delivery = delivery;
                _deliveryObserved = observed;
            }
        }

        // [Constraint] null until RecordDelivery(delivery, observed) recorded the standing.
        internal ObservationTime DeliveryObserved { get { lock (_gate) return _deliveryObserved; } }

        // [Constraint] the deadline course's own Intervene answer (D2), kept for its intervention fact the moment
        //   Intervene returned (null when it answered nothing or threw); DeadlineIntervened says D2's request is
        //   settled, so D4 never decides the intervention fact before it.
        internal void HoldDeadlineIntervention(BrowserInterveneAnswer answer)
        {
            lock (_gate)
            {
                if (_deadlineIntervened) return;
                _deadlineIntervened = true;
                _deadlineIntervention = answer;
            }
        }

        internal bool DeadlineIntervened { get { lock (_gate) return _deadlineIntervened; } }

        internal BrowserInterveneAnswer DeadlineIntervention { get { lock (_gate) return _deadlineIntervention; } }

        // [Constraint] the durable terminal as the record answered it; the first one kept (the record never
        //   replaces its winner).
        internal void HoldTerminal(TerminalSnapshot terminal)
        {
            if (terminal == null) return;
            lock (_gate)
            {
                if (_terminal == null) _terminal = terminal;
            }
        }

        internal TerminalSnapshot Terminal { get { lock (_gate) return _terminal; } }

        // [Constraint] the record or capture answered StaleAuthority to this host's grant during the ending: no
        //   further durable step is this host's; physical retirement and release still proceed.
        internal void MarkFenced()
        {
            lock (_gate) _fenced = true;
        }

        internal bool Fenced { get { lock (_gate) return _fenced; } }

        internal bool Has(EndingStep step)
        {
            lock (_gate) return (_steps & (1 << (int)step)) != 0;
        }

        internal void Establish(EndingStep step)
        {
            lock (_gate) _steps |= 1 << (int)step;
        }

        // [Constraint] the trigger class of the ending's terminal, resolved once (null when nothing qualifies), with
        //   ClassResolved established in the same step.
        internal void ResolveClass(TriggerClass? endingClass)
        {
            lock (_gate)
            {
                if ((_steps & (1 << (int)EndingStep.ClassResolved)) != 0) return;
                _endingClass = endingClass;
                _steps |= 1 << (int)EndingStep.ClassResolved;
            }
        }

        internal TriggerClass? EndingClass { get { lock (_gate) return _endingClass; } }

        // [Constraint] CaptureRetired with the bit OfferLiveHandoff passes, established in one step.
        internal void CaptureRetired(bool temporaryFramesRemoved)
        {
            lock (_gate)
            {
                if ((_steps & (1 << (int)EndingStep.CaptureRetired)) != 0) return;
                _temporaryFramesRemoved = temporaryFramesRemoved;
                _steps |= 1 << (int)EndingStep.CaptureRetired;
            }
        }

        internal bool TemporaryFramesRemoved { get { lock (_gate) return _temporaryFramesRemoved; } }

        // [Constraint] losses read from ReadBoundary, frozen with their attribution in first-observed order and kept
        //   until recorded: `beforeTerminal` marks one that precedes the ending's own terminal fact (read before the
        //   ending, or at the normal end received before its receipt). LossesRead is the last sequence read; a loss
        //   at or below it is never added again, so no loss is read, attributed or recorded twice.
        internal void AddLoss(long sequence, LifecycleFact fact, bool beforeTerminal)
        {
            if (fact == null) throw new ArgumentNullException(nameof(fact));
            lock (_gate)
            {
                if (sequence <= _lossesRead) return;
                _lossesRead = sequence;
                _pendingLosses.Add(new PendingLoss(fact, beforeTerminal));
            }
        }

        internal long LossesRead { get { lock (_gate) return _lossesRead; } }

        // [Constraint] the oldest loss not yet recorded; with `beforeTerminalOnly`, null once the oldest one follows
        //   the terminal.
        internal LifecycleFact NextLoss(bool beforeTerminalOnly)
        {
            lock (_gate)
            {
                if (_pendingLosses.Count == 0) return null;
                PendingLoss next = _pendingLosses[0];
                if (beforeTerminalOnly && !next.BeforeTerminal) return null;
                return next.Fact;
            }
        }

        // [Constraint] the oldest loss is durable: it leaves the pending order.
        internal void LossRecorded()
        {
            lock (_gate)
            {
                if (_pendingLosses.Count > 0) _pendingLosses.RemoveAt(0);
            }
        }

        // [Constraint] supplemental process facts keep their first complete candidate before any write. A later
        //   ending/startup turn resends that same value, never a fresh Self/finding under the same identity.
        internal LifecycleFact HostAssociation { get { lock (_gate) return _hostAssociation; } }
        internal LifecycleFact RunnerObservation { get { lock (_gate) return _runnerObservation; } }
        // [Constraint] the actual supplied finding, distinct from an explicit unavailable record-time wrapper.
        //   Delivery keeps its existing rule; a missing finding is not made known by constructing that wrapper.
        internal ObservationTime RunnerFinding { get { lock (_gate) return _runnerFinding; } }

        internal LifecycleFact HoldHostAssociation(LifecycleFact candidate)
        {
            lock (_gate)
            {
                if (_hostAssociation == null) _hostAssociation = candidate;
                return _hostAssociation;
            }
        }

        internal LifecycleFact HoldRunnerObservation(LifecycleFact candidate, ObservationTime finding)
        {
            lock (_gate)
            {
                if (_runnerObservation == null && candidate != null)
                {
                    _runnerObservation = candidate;
                    _runnerFinding = finding;
                }
                return _runnerObservation;
            }
        }

        // [Constraint] one frozen value per fact identity: the first candidate is kept and every resend of that
        //   identity uses it unchanged, so an exact retry is ExistingFact and never a conflicting second fact.
        internal LifecycleFact Freeze(LifecycleFact candidate)
        {
            if (candidate == null) throw new ArgumentNullException(nameof(candidate));
            lock (_gate)
            {
                LifecycleFact frozen;
                if (_frozenFacts.TryGetValue(candidate.Identity, out frozen)) return frozen;
                _frozenFacts.Add(candidate.Identity, candidate);
                return candidate;
            }
        }

        internal void MarkRecorded(string identity)
        {
            if (identity == null) throw new ArgumentNullException(nameof(identity));
            lock (_gate) _recordedFacts[identity] = true;
        }

        internal bool Recorded(string identity)
        {
            if (identity == null) throw new ArgumentNullException(nameof(identity));
            lock (_gate) return _recordedFacts.ContainsKey(identity);
        }

        // [Constraint] the closing observation CloseCommandRecording carries, frozen once and resent unchanged.
        internal ObservationTime FreezeClosure(ObservationTime observed)
        {
            if (observed == null) throw new ArgumentNullException(nameof(observed));
            lock (_gate)
            {
                if (_closureObserved == null) _closureObserved = observed;
                return _closureObserved;
            }
        }

        internal ObservationTime ClosureObserved { get { lock (_gate) return _closureObserved; } }

        // [Constraint] the Cleanup fact in flight (resent unchanged until durable), the effect of the last durable
        //   one, and how many were frozen (each new effect gets the next identity, so one fact per change).
        internal LifecycleFact PendingCleanup { get { lock (_gate) return _pendingCleanup; } }

        internal ObservedEffect? LastCleanup { get { lock (_gate) return _lastCleanup; } }

        internal int Cleanups { get { lock (_gate) return _cleanups; } }

        internal void HoldCleanup(LifecycleFact fact)
        {
            if (fact == null) throw new ArgumentNullException(nameof(fact));
            lock (_gate)
            {
                if (_pendingCleanup != null) return;
                _pendingCleanup = fact;
                _cleanups++;
            }
        }

        internal void CleanupRecorded()
        {
            lock (_gate)
            {
                if (_pendingCleanup == null) return;
                _lastCleanup = _pendingCleanup.Effect;
                _pendingCleanup = null;
            }
        }

        // [Constraint] what the latest lifecycle attempt left owed, in the release vocabulary; End and AwaitRelease
        //   report it when they cannot take the slot.
        internal void ReportBlockers(ImmutableArray<ReleaseBlocker> blockers)
        {
            lock (_gate) _blockers = blockers.IsDefault ? ImmutableArray<ReleaseBlocker>.Empty : blockers;
        }

        internal ImmutableArray<ReleaseBlocker> Blockers { get { lock (_gate) return _blockers; } }

        internal void ObserveFault(LifecycleFaultObservation fault)
        {
            lock (_gate) _lastFault = fault;
        }

        internal LifecycleFaultObservation LastFault { get { lock (_gate) return _lastFault; } }

        private sealed class PendingLoss
        {
            internal PendingLoss(LifecycleFact fact, bool beforeTerminal) { Fact = fact; BeforeTerminal = beforeTerminal; }
            internal LifecycleFact Fact { get; }
            internal bool BeforeTerminal { get; }
        }

        private bool LapsedLocked()
        {
            if (!_startup.DeadlineHeld) return false;
            MonotonicCut cut = _startup.DeadlineCut;
            return cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp));
        }
    }
}
