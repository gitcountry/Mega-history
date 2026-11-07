//◆ Order source start/stop/join and append exact windows, stills and closed capture.
//◆ Best-known arts: imperative shell; interface segregation; durable promise before reclamation.
//◇ Minimal sufficiency: necessary submissions only; no producer registry, batch or generic queue.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal sealed class CaptureLifecycle : ICaptureControl, ISampleAdmission
    {
        private readonly IRecordCapture _record;
        private readonly IFrameStreamControl _stream;
        //◆ The pool's own sink, handed to the frame stream and never called here: frames travel from the stream
        //◆  to the pool, so this unit holds no frame bytes and keeps no second catalogue of them.
        private readonly IFrameSink _sink;
        private readonly IFrameProtection _protection;
        private readonly IWindowFrames _frames;
        private readonly IFramePoolRetirement _pool;
        private readonly ISeriesControl _samples;
        private readonly IWindowRules _bounds;
        private readonly CapturePending _state;
        //◆ Supplied clock, read only to decide whether an operation's own cut has already ended before this
        //◆  unit submits or answers.
        private readonly TimeProvider _time;

        internal CaptureLifecycle(IRecordCapture record, IFrameStreamControl stream, IFrameSink sink,
            IFrameProtection protection, IWindowFrames frames, IFramePoolRetirement pool, ISeriesControl samples,
            IWindowRules bounds, CapturePending state, TimeProvider time)
        {
            _record = record;
            _stream = stream;
            _sink = sink;
            _protection = protection;
            _frames = frames;
            _pool = pool;
            _samples = samples;
            _bounds = bounds;
            _state = state;
            _time = time;
        }

        //◇ NoConfiguredCoverage is intentional absence; other missing frozen terms mean unknown coverage.
        public CaptureAnswer StartCapture(ActivationSnapshot activation, MonotonicCut executionCut, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (activation == null || activation.Binding == null)
                return Refused("the activation names no execution binding");
            CaptureAnswer ended = Ended(executionCut, cancellation, "this capture could start")
                ?? Ended(cut, cancellation, "this capture could start");
            if (ended != null) return ended;
            if (!_state.Begin(activation, executionCut))
                return Refused("this capture is already started or retired");
            try { return StartSources(activation, executionCut, cut, cancellation); }
            catch (System.IO.IOException) { return Contained(); }
            catch (UnauthorizedAccessException) { return Contained(); }
        }

        private CaptureAnswer StartSources(ActivationSnapshot activation, MonotonicCut executionCut,
            MonotonicCut cut, CancellationToken cancellation)
        {
            CaptureAnswer series = _samples.Start(activation, this, executionCut, cancellation);
            bool sampling = series != null && series.Standing == CaptureStanding.Started;
            CaptureTerms terms = _state.Terms;
            bool wantsFrames = terms != null && FrameObligation() != null;
            if (!wantsFrames)
            {
                if (terms == null && activation.Policy != null
                    && activation.Policy.Kind != FrozenPolicyKind.NoConfiguredCoverage)
                    return Degraded("this activation froze no capture terms, so no frame source could start");
                return sampling ? Started() : Degraded("the resource series did not start");
            }
            ProtectionAnswer begun = _protection.Begin(activation, executionCut);
            if (begun == null || begun.Standing != ProtectionStanding.Protected)
                return Degraded("the temporary frame pool did not begin for this execution");
            var bounds = new FrameBounds(terms.MaxJpegBytes, terms.FrameWidth, terms.FrameHeight,
                terms.FrameCadence, terms.JpegQuality);
            FrameControlAnswer started = _stream.StartFrames(
                new StartFramesRequest(activation.Binding, bounds, cut), _sink, cancellation);
            if (started == null || started.Status != FrameControlStatus.Started)
                return Degraded("the browser frame source did not start for this execution");
            _state.MarkFramesStarted();
            return sampling ? Started() : Degraded("the resource series did not start");
        }

        //◆ Protects an authored line's extent at its Start and settles it at its ending. An ending qualifies
        //◆  for itself whether footage is actually requested: a FailureVideo obligation of the frozen policy
        //◆  scoped to THIS boundary's trigger class asks for a window, so a NotPerformed with a blocking
        //◆  failure asks for footage, while a null trigger class is the stored-result presentation and asks for
        //◆  none. A null trigger and a healthy EndSucceeded therefore release the extent without invoking the
        //◆  window rule at all.
        //◆ Outcomes: Protected (an extent now stands), Recorded (a window or still was appended), Owed (an
        //◆  append is unknown, or refused Busy while its cut runs, so the frames stay protected), Degraded (this
        //◆  policy asked for footage this capture could not establish), Refused (no running capture, or a
        //◆  second extent for one command), Expired/Cancelled (the caller's own cut ended first).
        //◆ Started here is a STANDING, not an event: this capture's own sources stand, and this boundary
        //◆  appended nothing and owes nothing, which is what a released extent and a capture asked for no
        //◆  footage both are. It claims no appended fact; Recorded is the only standing that does.
        //◆ A known operational storage failure of a received port is contained and answered Degraded with its
        //◆  truthful fault, never thrown into the authored line (REQ-047). Containment loses no custody: the
        //◆  pending value was owned before its submission and an unknown append's extent is left standing.
        //◆ The requested failure extent is never narrowed here. The window keeps the pure rule's own
        //◆  coordinates and the pool's own Missing carries whatever could not be borrowed, including a whole
        //◆  wanted extent nothing covered (PRODUCT:732); no capture-start floor or first-frame clip exists.
        public CaptureAnswer RecordCommandBoundary(CommandReference command,
            BoundaryPhase phase,
            TriggerClass? triggerClass,
            bool verification, TimeSpan lineTimeout, ObservationTime observed, MonotonicCut cut,
            CancellationToken cancellation)
        {
            string key = Key(command);
            if (key == null) return Refused("the boundary names no command");
            if (!_state.Started || _state.Retired) return Refused("this capture is not running");
            CaptureAnswer ended = Ended(cut, cancellation, "this boundary could be recorded");
            if (ended != null) return ended;
            try
            {
                if (phase == BoundaryPhase.Start) return BeginProtection(command, key, lineTimeout, observed);
                return EndBoundary(command, key, phase, triggerClass, verification, observed, cut, cancellation);
            }
            catch (System.IO.IOException) { return Contained(); }
            catch (UnauthorizedAccessException) { return Contained(); }
        }

        //◆ One evidence window for an execution-level boundary no authored command caused. The cause is the
        //◆  caller's own already-owned LifecycleFact: this records a window that REFERENCES its Identity and
        //◆  takes its observed time from that same fact, so no command is fabricated, no cause is minted and
        //◆  no second time parameter can disagree with it.
        //◆ Only an actually qualifying cause is accepted: a recorded deadline, or an original boundary loss
        //◆  whose own closure scope is None and whose boundary and observation both confirm one. Anything else
        //◆  is Refused rather than turned into footage, and the frozen policy still decides whether this
        //◆  class asks for a window at all.
        //◆ A stopped-but-unretired capture still admits this window, because the sources were only asked to
        //◆  stop; a never-started, retired or cut-ended capture refuses truthfully. The reservation, the
        //◆  unknown-reply custody and the closure barrier are the same ones a command window uses, so a
        //◆  CaptureClosed can never overtake this window's own unsettled reservation.
        //◆ Repeating one cause while this capture runs is answered from what that cause's window already IS:
        //◆  still owed answers Owed with the original retained, already accepted answers Recorded, and neither
        //◆  reads a protection, asks for an extent, borrows a frame or appends. Only after an original that
        //◆  settled as not appended is the window built and submitted again, and one that lands withdraws that
        //◆  loss. A caller whose own acknowledgement was lost may therefore repeat safely. After retirement the
        //◆  refusal above still governs, because a closed capture is not reopened to re-answer anything.
        public CaptureAnswer RecordExecutionBoundary(LifecycleFact cause, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (cause == null || string.IsNullOrEmpty(cause.Identity))
                return Refused("the execution boundary names no identified cause");
            if (!_state.Started || _state.Retired) return Refused("this capture is not running");
            CaptureAnswer ended = Ended(cut, cancellation, "this execution boundary could be recorded");
            if (ended != null) return ended;
            try { return BoundaryWindow(cause, cut, cancellation); }
            catch (System.IO.IOException) { return Contained(); }
            catch (UnauthorizedAccessException) { return Contained(); }
        }

        private CaptureAnswer BoundaryWindow(LifecycleFact cause, MonotonicCut cut, CancellationToken cancellation)
        {
            FlushOwed(cancellation);
            TriggerClass? triggerClass = QualifyingCause(cause);
            if (triggerClass == null)
                return Refused("this lifecycle fact establishes no qualifying execution boundary");
            ObservationTime observed = cause.Observed;
            if (observed == null)
                return Degraded("this cause carries no observation, so no extent could be established");
            EvidenceObligation footage = FirstMatching(EvidenceSourceKind.FailureVideo, triggerClass, false);
            if (footage == null)
                return Started("this boundary's class asks for no footage, so no window was recorded");
            if (!_state.FramesStarted)
                return Degraded("no frame source runs for this capture, so no footage could be promised");
            //◆ This window's identity is its own global scope, derived from the cause's own identity and class:
            //◆  deterministic for a retry, distinct from any command window's scope, and minting nothing.
            string windowId = BoundaryWindowId(cause, triggerClass.Value);
            if (!_state.ClaimBoundarySubmission(windowId, null))
            {
                if (_state.Retired) return Refused("this capture is not running");
                return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.Busy,
                    "this boundary submission is already acting");
            }
            try { return SubmitBoundaryWindow(cause, triggerClass.Value, footage, observed, windowId, cut, cancellation); }
            finally { _state.ReleaseBoundarySubmission(windowId); }
        }

        private CaptureAnswer SubmitBoundaryWindow(LifecycleFact cause, TriggerClass triggerClass,
            EvidenceObligation footage, ObservationTime observed, string windowId, MonotonicCut cut,
            CancellationToken cancellation)
        {
            //◆ A retry of the SAME cause whose original is still owed recomputes nothing at all: that original
            //◆  value, its own extent and its own cut stay the only thing any flush resubmits, so no selection,
            //◆  no held-protection reading and no content of this window can be rebuilt behind it.
            if (OwedUnder(windowId))
                return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.Unestablished,
                    "this boundary window's identity is already owed, so its original stays the one retried");
            //◆ And a retry of a cause this capture ALREADY ACCEPTED answers that accepted window's own standing
            //◆  rather than rebuilding it. This is not the same question as the owed one: the FlushOwed above
            //◆  can settle this very window's original into the accepted membership and free its owed slot
            //◆  within this call, after which it is no longer owed but is established, promised and already
            //◆  named by the closure. Asking only whether it is owed would then let a second extent, a second
            //◆  admitted mark and a second actual frame borrow produce a DIFFERENT value under the same
            //◆  identity and submit it over accepted evidence, leaving those borrowed frames promised to
            //◆  nobody. Nothing below this line may run for an identity that already stands.
            if (_state.HasWindow(windowId))
                return new CaptureAnswer(CaptureStanding.Recorded, null, RecordFault.None,
                    "this boundary window already stands for this cause, so nothing was recomputed or resubmitted");
            //◆ The extent is the shared pure rule's, over exactly the extents this capture holds now: no
            //◆  fabricated execution start. Its own protection uses that exact extent.
            WindowDecision extent = _bounds.OnExecutionBoundary(_state.Terms, _state.HeldProtections(), observed);
            if (extent == null || extent.Kind != WindowDecisionKind.Window || extent.From == null
                || extent.To == null)
                return Degraded("the window rule established no extent for this execution boundary");
            ProtectionAnswer protection = _protection.ProtectBoundary(windowId, extent);
            bool held = protection != null && protection.Standing == ProtectionStanding.Protected;
            bool selectable = held || (protection != null && protection.Standing == ProtectionStanding.EvictionClosed);
            bool owed = false;
            ProtectionStanding ending = ProtectionStanding.Released;
            try
            {
                WindowFrames selected = selectable
                    ? _frames.Select(extent, _stream.ReadAdmitted(_state.Activation.Binding), cut, cancellation)
                    : null;
                bool borrowed = selected != null && selected.Standing == ProtectionStanding.Selected
                    && !selected.Frames.IsDefault;
                var window = new WindowFact(windowId, null, triggerClass, footage, ProfileDigest(),
                    extent.From, extent.To, extent.Clamped, observed,
                    borrowed ? selected.Frames : ImmutableArray<FrameReference>.Empty, Missing(selected, extent),
                    cause.Identity);
                string refusal = ClaimOptionalFrames(footage, window.Frames);
                if (refusal != null)
                {
                    _state.PendGap(WindowLossGap(window, refusal, admission: true));
                    return Degraded(refusal);
                }
                if (!_state.OweWindow(window, cut))
                {
                    const string reason = "the frozen owed bound is full, so this boundary window was not submitted";
                    ReleaseOptional(window);
                    if (footage.Requirement == EvidenceRequirement.Optional)
                        _state.PendGap(WindowLossGap(window, reason, admission: true));
                    return Degraded(reason);
                }

                owed = true;
                FactWriteAnswer wrote = _record.RecordWindow(window, cut, cancellation);
                if (Landed(wrote) && Promised(window.Frames))
                {
                    _state.RetainWindow(window);
                    if (_state.SettleOwedWindow(window)) ReleaseOptional(window);
                    owed = false;
                    ending = ProtectionStanding.Selected;
                    return new CaptureAnswer(CaptureStanding.Recorded, null, RecordFault.None, null);
                }
                if (wrote == null || Landed(wrote) || wrote.Status == FactWriteStatus.Uncertain)
                    return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.Unestablished,
                        "this boundary window's append or custody is unestablished");

                if (_state.SettleOwedWindow(window)) ReleaseOptional(window);
                owed = false;
                _state.PendGap(WindowLossGap(window, Answered(wrote)));
                return Degraded("this boundary window was not appended to the record");
            }
            finally
            {
                if (held && !owed) _protection.EndBoundaryProtection(windowId, ending);
            }
        }

        //◆ The established qualifying causes, read from the cause's own recorded fields: a recorded deadline is
        //◆  the execution timeout, and an original Runner/RuntimeHost/PageLifecycle/Chrome loss qualifies only
        //◆  where its own closure scope is None and its boundary and observation both confirm a real
        //◆  disconnection or process exit. An own closure, an unknown, ambiguous or identity-only observation,
        //◆  and an encoder or shared-worker exit are each not a confirmed source loss, and nothing is inferred
        //◆  from the order of timestamps.
        //◇ The same rule the review reader already applies to these same shared facts; this owner refuses a
        //◇ cause it cannot qualify rather than trusting that its caller already did.
        private static TriggerClass? QualifyingCause(LifecycleFact cause)
        {
            if (cause.Kind == LifecycleFactKind.Deadline) return TriggerClass.ExecutionTimeout;
            if (cause.Kind != LifecycleFactKind.BoundaryObservation) return null;
            if (cause.ClosureScope != OwnClosureScope.None || cause.OwnClosureBegan != null) return null;
            if (cause.Boundary != BoundaryKind.Runner && cause.Boundary != BoundaryKind.RuntimeHost
                && cause.Boundary != BoundaryKind.PageLifecycle && cause.Boundary != BoundaryKind.Chrome)
                return null;
            if (cause.Observation != BoundaryObservationKind.Disconnected
                && cause.Observation != BoundaryObservationKind.StopObserved
                && cause.Observation != BoundaryObservationKind.ProcessExitObserved
                && cause.Observation != BoundaryObservationKind.ProcessNotPresent) return null;
            return TriggerClass.InterruptionOrBoundaryLoss;
        }

        private static string BoundaryWindowId(LifecycleFact cause, TriggerClass triggerClass)
        {
            return "window-boundary-" + cause.Identity + "-" + triggerClass;
        }

        //◆ A request only: it latches this capture's source cutoff, asks the frame stream and the series to
        //◆  stop, and returns at once. No record append, no collaborator join, no clock or cancellation
        //◆  decision takes part, and the State monitor is released before any port is reached.
        //◆ The first latched cutoff holds, so a later stop or retirement cannot move the boundary the sources
        //◆  were already given. The series' stop answer carries its own gap, which is deliberately NOT appended
        //◆  here: the one appended series gap is the final frozen snapshot its retirement hands back, so the
        //◆  record never receives a mutated second version of the same event.
        //◆ EVERY source this capture started is asked, even after a first fault: the frame request and the
        //◆  series stop are contained independently, so one known operational failure can never leave the
        //◆  other source unasked. Both receive the same latched cutoff, and the answer is StopRequested only
        //◆  when every such request was actually made; otherwise it is the truthful contained degradation.
        //◇ This path's only caller requests the stop once and never retries, so a source skipped after a
        //◇ first fault would never be asked again at all; the later retirement join would then mask it.
        public CaptureAnswer StopCaptureSources(ObservationTime sourceCutoff)
        {
            if (_state.CloseUnusedAdmission()) return Refused("this capture never started");
            ObservationTime latched = _state.LatchStop(sourceCutoff);
            bool asked = true;
            if (_state.FramesStarted)
            {
                try { _stream.RetireFrames(new RetireFramesRequest(_state.Activation.Binding, latched)); }
                catch (System.IO.IOException) { asked = false; }
                catch (UnauthorizedAccessException) { asked = false; }
            }
            try { _samples.Stop(latched); }
            catch (System.IO.IOException) { asked = false; }
            catch (UnauthorizedAccessException) { asked = false; }
            if (!asked) return Contained();
            return new CaptureAnswer(CaptureStanding.StopRequested, null, RecordFault.None, null);
        }

        //◆ Retires this capture in one order: retry owed appends, JOIN the actual source owners, read the final
        //◆  losses and the series gap, answer Owed while any applicable gap or member is unestablished,
        //◆  then freeze and append CaptureClosed once membership is stable.
        //◆ Recovery forms jobs from that closed membership.
        //◆ Only accepted windows ever feed recovery's union, and they feed it only after the closed membership is
        //◆  stable, so no job can name an identity its closure does not contain.
        //◆ A source owner that has not ended answers Owed with that fact: no final loss is read, no snapshot is
        //◆  frozen, no closure is appended and nothing is deleted while any source can still act. The closure
        //◆  is frozen once, so every later attempt appends the identical value.
        //◆ Outcomes: Retired (sources joined, closure established, nothing owed), Owed (named work unestablished,
        //◆  retryable and never a deletion permit), Degraded (a known operational port failure was contained),
        //◆  Refused,
        //◆  Expired/Cancelled.
        //◆ Retired under a live cut also states two settled shapes: a never-started capture, whose same step
        //◆  atomically closes start admission and invents no terminal or closure, and a fully completed one,
        //◆  which reports its frozen closure again and redoes nothing. An incomplete retirement still retries
        //◆  its identical values, and a call whose own cut ended reports that end, with no effect and no loss.
        //◆ The closure's reason is Ended for EVERY actual terminal outcome: it states that this capture owner
        //◆  actually ended its own capture at that terminal, and never restates the execution's automation
        //◆  outcome, whose cause stays owned by TerminalBasis and the lifecycle facts. An interrupted terminal
        //◆  therefore closes as Ended and is never Owed for an absent cause, and Deadline, LostOwner or
        //◆  Withdrawn would need this capture closure's own specific cause to be actually established.
        public CaptureAnswer RetireCapture(TerminalSnapshot terminal, ObservationTime sourceCutoff, MonotonicCut cut,
            CancellationToken cancellation)
        {
            //◆ This call's own original cut is read before every branch below, because each one either closes
            //◆  start admission or answers for this owner's retirement, and an operation whose own cut has
            //◆  already ended may do neither: it reports that end and changes nothing. A later call with a
            //◆  live cut answers the same established facts, so nothing known is lost by ending here.
            CaptureAnswer ended = Ended(cut, cancellation, "this capture could be retired");
            if (ended != null) return ended;
            //◆ A settled retirement is reported, not redone: no source is touched, no fact is re-appended and
            //◆  the already frozen closure travels again unchanged.
            if (_state.Completed)
                return new CaptureAnswer(CaptureStanding.Retired, _state.Closure, RecordFault.None, null);
            //◆ Nothing ever started here, so there is nothing to join, freeze, close or delete, and this same
            //◆  step refuses every later start. A terminal is neither required nor invented for it.
            if (_state.CloseUnusedAdmission())
                return new CaptureAnswer(CaptureStanding.Retired, null, RecordFault.None, null);
            if (terminal == null) return Refused("the retirement names no accepted terminal");
            try { return Retire(sourceCutoff, cut, cancellation); }
            catch (System.IO.IOException) { return Contained(); }
            catch (UnauthorizedAccessException) { return Contained(); }
        }

        private CaptureAnswer Retire(ObservationTime sourceCutoff, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (!_state.StopRequested) StopCaptureSources(sourceCutoff);
            FlushOwed(cancellation);
            FrameRetireAnswer frames;
            SeriesStopAnswer series;
            string joining = JoinSources(cut, cancellation, out frames, out series);
            if (joining != null) return new CaptureAnswer(CaptureStanding.Owed, _state.Closure,
                RecordFault.Busy, joining);
            if (!_state.TryMarkRetired())
                return new CaptureAnswer(CaptureStanding.Owed, _state.Closure, RecordFault.Busy,
                    "a boundary submission is still acting");
            RecordFault gapFault = AppendGapDisclosure(cut, cancellation);
            if (gapFault == RecordFault.None) gapFault = AppendFinalGaps(frames, series, cut, cancellation);
            if (gapFault != RecordFault.None)
                return new CaptureAnswer(CaptureStanding.Owed, _state.Closure, gapFault,
                    "a final capture gap is not established");
            //◆ Membership before closure: this capture neither freezes nor commits its closed membership while
            //◆  a membership-bearing original of its own can still JOIN that set. An owed window or still whose
            //◆  append or promise has not settled may land on a later retirement, and a membership frozen
            //◆  without its identity would leave it outside the closed set for good, so recovery could not form
            //◆  a job that includes it. Answering Owed first is this capture's honest
            //◆  conditional retirement: the sources are already joined and stopped, so nothing waits or spins
            //◆  on them, and a later attempt settles the promise and then closes one stable membership.
            if (OwesMembership())
                return new CaptureAnswer(CaptureStanding.Owed, _state.Closure, RecordFault.PrerequisiteMissing,
                    "a window or still of this capture's own membership has not settled, so its closed"
                        + " membership is not frozen yet");
            gapFault = AppendLosses(cut, cancellation);
            if (gapFault != RecordFault.None)
                return new CaptureAnswer(CaptureStanding.Owed, _state.Closure, gapFault,
                    "a capture member gap is not established");
            CaptureClosure closure = _state.Closure;
            if (closure == null)
            {
                closure = new CaptureClosure(ClosureIdentity(), AdmissionMark(), _state.SourceCutoff,
                    CaptureClosureReason.Ended, _state.WindowIds(), _state.StillIds(), _state.GapIds());
                _state.RetainClosure(closure);
            }
            FactWriteAnswer closed = _record.CloseCapture(closure, cut, cancellation);
            if (!Landed(closed)) return new CaptureAnswer(CaptureStanding.Owed, closure, Fault(closed),
                "this capture's closure is not established");
            if (_state.OwedCount > 0) return new CaptureAnswer(CaptureStanding.Owed, closure,
                RecordFault.Unestablished, "this capture is closed and an append's outcome is still unknown");
            //◆ Everything this retirement owes is established here and only here, so this is the one place
            //◆  that may settle it. Every earlier return left real work named and retryable.
            _state.MarkCompleted();
            return new CaptureAnswer(CaptureStanding.Retired, closure, RecordFault.None, null);
        }

        //◆ One inline sample: a short state-only priority decision, then the record append OUTSIDE that
        //◆  monitor, so a held append never blocks the next command's own capture decision. The one frozen
        //◆  original uncertain sample is retried first, under its own original cut and with its exact value, so
        //◆  no replacement sample, time, identity or batch sequence is ever invented for it.
        //◆ Outcomes: Written (durably appended), Owed (submitted and not established: unknown, an established
        //◆  negative answer, or a contained known operational failure; the port's own answer travels in Write
        //◆  and is null when the port gave none), Deferred (the frozen owed bound is held by required windows
        //◆  and stills, so this optional sample is declined and nothing is owed for it), Refused (no admitting
        //◆  capture, no sample, or the sample's own original cut has ended).
        //◆ Custody precedes the submission: the one frozen original is taken BEFORE the record is reached, so
        //◆  an unknown or contained outcome keeps that exact value and cut, and a landed append settles it. An
        //◆  already frozen original is kept, so this sample is submitted without custody rather than replacing
        //◆  the first unknown value, which stays the one every retry resubmits.
        //◇ A sample is deliberately still submitted in that case, unlike a window or still that cannot be
        //◇ owned: a sample bears no closure membership and reaches no merged job, the record admits samples
        //◇ and resource gaps after a closure, and an unlanded sample is disclosed by the series' own gap. So
        //◇ submitting it can neither leave a membership outside its closure nor evict the frozen original.
        public SampleAdmissionAnswer Admit(ResourceSample sample, MonotonicCut originalCut,
            CancellationToken cancellation)
        {
            if (sample == null) return new SampleAdmissionAnswer(SampleAdmissionStanding.Refused, null);
            if (!_state.Started || _state.Retired)
                return new SampleAdmissionAnswer(SampleAdmissionStanding.Refused, null);
            try { return Submit(sample, originalCut, cancellation); }
            catch (System.IO.IOException) { return Owed(); }
            catch (UnauthorizedAccessException) { return Owed(); }
        }

        private SampleAdmissionAnswer Submit(ResourceSample sample, MonotonicCut originalCut,
            CancellationToken cancellation)
        {
            FlushOwed(cancellation);
            if (!_state.MayAdmitSample())
                return new SampleAdmissionAnswer(SampleAdmissionStanding.Deferred, null);
            if (!Live(originalCut, cancellation))
                return new SampleAdmissionAnswer(SampleAdmissionStanding.Refused, null);
            bool frozen = _state.FreezeUncertainSample(sample, originalCut);
            FactWriteAnswer wrote = _record.RecordSample(sample, originalCut, cancellation);
            if (Landed(wrote))
            {
                if (frozen) _state.SettleUncertainSample();
                return new SampleAdmissionAnswer(SampleAdmissionStanding.Written, wrote);
            }
            if (wrote != null && wrote.Status == FactWriteStatus.Uncertain)
                return new SampleAdmissionAnswer(SampleAdmissionStanding.Owed, wrote);
            //◆ An established negative answer is not an unknown one: this capture keeps no custody for it and
            //◆  the port's own answer is what the series' own gap discloses.
            if (frozen) _state.SettleUncertainSample();
            return new SampleAdmissionAnswer(SampleAdmissionStanding.Owed, wrote);
        }

        //◆ A contained known operational failure gives no port answer, so none is invented: the standing says
        //◆  the submission is not established, and the original stays frozen for its own later retry.
        private static SampleAdmissionAnswer Owed()
        {
            return new SampleAdmissionAnswer(SampleAdmissionStanding.Owed, null);
        }

        //◆ Holds this command's extent here before the pool is asked to protect it, so a second Start for one
        //◆  command is refused without touching the pool and the first extent keeps its coordinates. A refusal
        //◆  holds nothing: the retained extent is dropped again, leaving the unprotected span honestly unknown.
        private CaptureAnswer BeginProtection(CommandReference command, string key, TimeSpan lineTimeout,
            ObservationTime observed)
        {
            if (!_state.FramesStarted)
                return Started("no frame source runs for this capture, so this boundary protects nothing");
            ProtectionSpec protection = _bounds.OnStart(_state.Terms, lineTimeout, observed);
            if (protection == null || protection.From == null)
                return Degraded("the window rule established no protected extent for this command");
            if (!_state.RetainProtection(key, protection))
                return Refused("this command already holds a protected extent");
            ProtectionAnswer answer = _protection.Protect(command, protection);
            if (answer == null || answer.Standing != ProtectionStanding.Protected)
            {
                _state.DropProtection(key);
                return Degraded("the frame pool refused this command's protected extent");
            }
            return new CaptureAnswer(CaptureStanding.Protected, null, RecordFault.None, null);
        }

        //◆ Settles one ending: owed appends are retried first, then this boundary's own requested footage and
        //◆  verification still are promised, and only then is the extent ended. An unknown append leaves it
        //◆  standing (Unresolved), because frames whose record acceptance is unknown must stay protected.
        //◆ The boundary holds its extent's claim throughout, so a flush that lands one of its items meanwhile
        //◆  cannot end the extent before the next item is selected. An extent its own ending left standing is
        //◆  settled here afterwards, for the case that such a flush already settled every owed item. A refused
        //◆  claim means another caller is ending this extent right now, so none stands for this boundary.
        private CaptureAnswer EndBoundary(CommandReference command, string key, BoundaryPhase phase,
            TriggerClass? triggerClass, bool verification, ObservationTime observed, MonotonicCut cut,
            CancellationToken cancellation)
        {
            FlushOwed(cancellation);
            bool claimed = _state.ClaimEnding(key);
            bool standing = false;
            CaptureAnswer answer;
            try
            {
                answer = PromiseAndEndExtent(command, key, phase, triggerClass, verification,
                    claimed ? _state.ProtectionOf(key) : null, observed, cut, cancellation, out standing);
            }
            finally
            {
                if (claimed) _state.ReleaseEnding(key);
            }
            if (standing) SettleExtent(command);
            return answer;
        }

        private CaptureAnswer PromiseAndEndExtent(CommandReference command, string key, BoundaryPhase phase,
            TriggerClass? triggerClass, bool verification, ProtectionSpec protection, ObservationTime observed,
            MonotonicCut cut, CancellationToken cancellation, out bool standing)
        {
            standing = false;
            EvidenceObligation footage = phase == BoundaryPhase.EndSucceeded ? null
                : FirstMatching(EvidenceSourceKind.FailureVideo, triggerClass, false);
            EvidenceObligation stills = verification
                ? FirstMatching(EvidenceSourceKind.VerificationStills, triggerClass, true) : null;
            if (footage == null && stills == null)
            {
                if (!EndExtent(command, key, ProtectionStanding.Released, protection)) return Unended();
                return Started("this boundary asks for no footage, so its protected extent is released");
            }
            if (!_state.FramesStarted || protection == null)
            {
                if (!EndExtent(command, key, ProtectionStanding.Released, protection)) return Unended();
                return Degraded("no protected frame source stands for this command, so none was promised");
            }
            long mark = _stream.ReadAdmitted(_state.Activation.Binding);
            bool appended = false;
            bool unknown = false;
            string shortfall = null;
            if (footage != null)
                shortfall = PromiseWindow(command, protection, phase, triggerClass.Value, footage, observed,
                    mark, cut, cancellation, ref appended, ref unknown);
            if (stills != null)
            {
                string still = PromiseStill(command, protection, stills, phase, observed, mark, cut, cancellation,
                    ref appended, ref unknown);
                if (shortfall == null) shortfall = still;
            }
            bool ended = EndExtent(command, key, unknown ? ProtectionStanding.Unresolved
                : appended ? ProtectionStanding.Selected : ProtectionStanding.Released, protection);
            standing = ended && unknown;
            //◆ Unresolved custody governs the answer, because it is what keeps the frames protected; a
            //◆  declined promise says so in its own shortfall instead of the generic unknown wording.
            if (unknown) return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.Unestablished,
                shortfall ?? (_state.OwesCommand(command)
                    ? "this boundary's append outcome is unknown, so its frames stay protected"
                    : "this boundary's append outcome is unknown and beyond the frozen owed bound"));
            if (!ended) return Unended();
            if (appended) return new CaptureAnswer(CaptureStanding.Recorded, null, RecordFault.None, shortfall);
            return Degraded(shortfall);
        }

        //◆ One window promise: the rule's own candidate extent selects exactly the frames the pool can
        //◆  actually lend, and what it could not lend stays declared in this window's own Missing. The promise
        //◆  is marked on the pool BEFORE the extent ends.
        //◆ Nothing here synthesizes frame membership: an unresolved selection yields an empty membership and a
        //◆  declared missing extent, never an invented frame, and never a separate appended gap for a shortage
        //◆  this window already states.
        //◆ The requested extent is kept whole, deliberately: the pure rule assumes no capture start and the
        //◆  pool preserves the request and declares what it could not borrow, so a window whose lead-in or
        //◆  whose whole wanted extent precedes any captured frame is recorded with that full extent and a
        //◆  visible Missing, never clipped, floored to another event's coordinate, or dropped for a bare
        //◆  Degraded. Narrowing it here would relocate the rule and destroy the disclosure PRODUCT:732 needs.
        private string PromiseWindow(CommandReference command, ProtectionSpec protection, BoundaryPhase phase,
            TriggerClass triggerClass, EvidenceObligation obligation, ObservationTime observed, long mark,
            MonotonicCut cut, CancellationToken cancellation, ref bool appended, ref bool unknown)
        {
            WindowDecision extent = _bounds.OnEnd(_state.Terms, protection, phase, observed);
            if (extent == null || extent.Kind != WindowDecisionKind.Window || extent.From == null
                || extent.To == null)
                return "the window rule established no window for this boundary";
            WindowFrames selected = _frames.Select(extent, mark, cut, cancellation);
            bool borrowed = selected != null && selected.Standing == ProtectionStanding.Selected
                && !selected.Frames.IsDefault;
            var window = new WindowFact(WindowId(command, triggerClass), command, triggerClass, obligation,
                ProfileDigest(), extent.From, extent.To, extent.Clamped, observed,
                borrowed ? selected.Frames : ImmutableArray<FrameReference>.Empty,
                Missing(selected, extent));
            //◆ Reserve before the effect: this exact value and this exact cut are owned BEFORE the record is
            //◆  reached, so an unknown or contained outcome can never become a known absence, and the promise
            //◆  settles that custody again only once the append actually landed.
            //◆ What cannot be owned is NOT submitted. Nothing here submits a membership-bearing original it
            //◆  could not take custody of first, because that custody is the only thing that can retry it and
            //◆  the only thing retirement's membership gate can see; and an unknown fact already owned is
            //◆  never evicted to fund a newer one, whatever its priority.
            string refusal = ClaimOptionalFrames(obligation, window.Frames);
            if (refusal != null || !_state.OweWindow(window, cut))
            {
                if (refusal == null) ReleaseOptional(window);
                if (OwedUnder(window.WindowId))
                {
                    unknown = true;
                    return "this window's identity is already owed, so its original stays the one retried";
                }
                string reason = refusal ?? "the frozen owed bound is full, so this window was not submitted at all";
                if (obligation.Requirement == EvidenceRequirement.Optional)
                    _state.PendGap(WindowLossGap(window, reason, admission: true));
                return reason;
            }
            FactWriteAnswer wrote = _record.RecordWindow(window, cut, cancellation);
            if (Landed(wrote))
            {
                //◆ A DECLINED promise is not a landed one. The record append may already stand, so this owed
                //◆  record and this command's extent are both kept and a later flush resubmits the same value,
                //◆  which that record answers as the existing one: the retry converges without a second window
                //◆  or a second job. Nothing enters the accepted membership until the pool actually protected
                //◆  the frames, so no merged job can name frames the pool declined to keep.
                if (!Promised(window.Frames))
                {
                    unknown = true;
                    return "the frame pool declined this window's promise, so it stays owed and protected";
                }
                _state.RetainWindow(window);
                if (_state.SettleOwedWindow(window)) ReleaseOptional(window);
                appended = true;
                return null;
            }
            if (Contended(wrote))
            {
                _state.CountOwedWindowUnwritten(window);
                unknown = true;
                return "the record's evidence slot was busy, so this window stays owed for its retry";
            }
            if (wrote != null && wrote.Status == FactWriteStatus.Uncertain)
            {
                unknown = true;
                return null;
            }
            //◆ One established refusal cannot settle a window while another submission may still land it.
            _state.CountOwedWindowUnwritten(window);
            if (!_state.SettleOwedWindow(window, requireUnwritten: true))
            {
                unknown = true;
                return "another submission may still establish this window";
            }
            ReleaseOptional(window);
            _state.PendGap(WindowLossGap(window, Answered(wrote)));
            return "this window was not appended to the record";
        }

        //◆ One verification still: the nearest borrowable frame at or before the observed ending, taken from
        //◆  this command's own protected extent, which is the only extent a frame may be borrowed from. The
        //◆  extent's end is the observed point and the pool lends only what a standing extent actually covers,
        //◆  so no still comes from outside the protected span and no coordinate is invented for it. No frame to
        //◆  lend means no still: a missing still is completeness, not an appended event here.
        private string PromiseStill(CommandReference command, ProtectionSpec protection,
            EvidenceObligation obligation, BoundaryPhase phase, ObservationTime observed, long mark, MonotonicCut cut,
            CancellationToken cancellation, ref bool appended, ref bool unknown)
        {
            if (protection.From == null || observed == null)
                return "this verification still has no comparable extent";
            var extent = new WindowDecision(WindowDecisionKind.Window, protection.From, observed, false);
            WindowFrames selected = _frames.Select(extent, mark, cut, cancellation);
            if (selected == null || selected.Standing != ProtectionStanding.Selected
                || selected.Frames.IsDefaultOrEmpty)
                return "no borrowable frame covers this verification still";
            FrameReference nearest = selected.Frames[selected.Frames.Length - 1];
            var still = new StillFact(StillId(command), command, obligation, nearest);
            ImmutableArray<FrameReference> frames = ImmutableArray.Create(nearest);
            string refusal = phase == BoundaryPhase.EndSucceeded
                && obligation.Requirement == EvidenceRequirement.Optional && _state.HasUndecidedBoundaryWindow()
                ? "an undecided execution-boundary window has priority over this optional success still"
                : ClaimOptionalFrames(obligation, frames);
            if (refusal != null || !_state.OweStill(still, cut))
            {
                if (refusal == null) ReleaseOptional(still);
                if (OwedStillUnder(still.StillId))
                {
                    unknown = true;
                    return "this still's identity is already owed, so its original stays the one retried";
                }
                string reason = refusal ?? "the frozen owed bound is full, so this still was not submitted at all";
                if (obligation.Requirement == EvidenceRequirement.Optional)
                    _state.PendGap(StillLossGap(still, reason, admission: true));
                return reason;
            }
            FactWriteAnswer wrote = _record.RecordStill(still, cut, cancellation);
            if (Landed(wrote))
            {
                if (!Promised(frames))
                {
                    unknown = true;
                    return "the frame pool declined this still's promise, so it stays owed and protected";
                }
                _state.RetainStill(still);
                if (_state.SettleOwedStill(still)) ReleaseOptional(still);
                appended = true;
                return null;
            }
            if (Contended(wrote))
            {
                _state.CountOwedStillUnwritten(still);
                unknown = true;
                return "the record's evidence slot was busy, so this still stays owed for its retry";
            }
            if (wrote != null && wrote.Status == FactWriteStatus.Uncertain)
            {
                unknown = true;
                return null;
            }
            _state.CountOwedStillUnwritten(still);
            if (!_state.SettleOwedStill(still, requireUnwritten: true))
            {
                unknown = true;
                return "another submission may still establish this verification still";
            }
            ReleaseOptional(still);
            _state.PendGap(StillLossGap(still, Answered(wrote)));
            return "this verification still was not appended to the record";
        }

        private string ClaimOptionalFrames(EvidenceObligation obligation, ImmutableArray<FrameReference> frames)
        {
            if (obligation.Requirement != EvidenceRequirement.Optional) return null;
            ProtectionAnswer claim = _protection.ClaimOptional(frames);
            return claim?.Standing == ProtectionStanding.Protected ? null
                : claim?.Reason ?? "the optional frame claim could not be established";
        }

        private void ReleaseOptional(StillFact still)
        {
            if (still.Obligation.Requirement == EvidenceRequirement.Optional)
                _protection.ReleaseOptional(ImmutableArray.Create(still.Frame));
        }

        private void ReleaseOptional(WindowFact window)
        {
            if (window.Obligation.Requirement == EvidenceRequirement.Optional)
                _protection.ReleaseOptional(window.Frames);
        }

        //◆ This window's own missing extents: exactly what the pool declared unborrowable, preserved as it
        //◆  declared it. An unresolved selection established nothing, so the whole extent is missing rather
        //◆  than a healthy empty membership. This owner adds no extent of its own invention here.
        private static ImmutableArray<MissingExtent> Missing(WindowFrames selected, WindowDecision window)
        {
            bool established = selected != null && selected.Standing == ProtectionStanding.Selected
                && !selected.Missing.IsDefault;
            if (!established)
                return ImmutableArray.Create(new MissingExtent(window.From, window.To,
                    "no frame of this window could be borrowed from a standing protected extent"));
            return selected.Missing;
        }

        //◆ Retries every owed append under its OWN original cut and exact original value, so an unknown
        //◆  outcome is settled before new work is admitted. A record whose original cut has ended, or whose
        //◆  caller has withdrawn, is resubmitted by nobody here: an unknown one keeps its place and its value,
        //◆  because re-stamping it would invent an observation and dropping it would retire a real obligation.
        //◆ One whose every submission was refused before writing, by Busy or any other established negative, is
        //◆  a known non-write: once that cut has elapsed, and never on a withdrawal, it settles as not appended.
        //◆ Every such settle keeps the loss as a gap for retirement, which holds a live cut; this flush has none.
        //◇ The original cancellation token is not retained, so the current caller's withdrawal is what is
        //◇ checked beside that original cut.
        private void FlushOwed(CancellationToken cancellation)
        {
            ResourceSample sample;
            MonotonicCut sampleCut;
            if (_state.PeekUncertainSample(out sample, out sampleCut) && Live(sampleCut, cancellation)
                && Landed(_record.RecordSample(sample, sampleCut, cancellation)))
                _state.SettleUncertainSample();
            int skipped = 0;
            WindowFact window;
            MonotonicCut windowCut;
            while (_state.PeekOwedWindow(skipped, out window, out windowCut))
            {
                bool boundary = window.Command == null;
                if (boundary && !_state.ClaimBoundarySubmission(window.WindowId, window))
                {
                    skipped++;
                    continue;
                }
                try
                {
                    bool settled = false;
                    if (Live(windowCut, cancellation))
                    {
                        if (!_state.TryCountOwedWindowSubmission(window)) continue;
                        FactWriteAnswer wrote = _record.RecordWindow(window, windowCut, cancellation);
                        //◆ A boundary submission without an answer retains its custody.
                        if ((!boundary || wrote != null) && Unwritten(wrote))
                            _state.CountOwedWindowUnwritten(window);
                        if (Landed(wrote) && Promised(window.Frames))
                        {
                            _state.RetainWindow(window);
                            if (_state.SettleOwedWindow(window)) ReleaseOptional(window);
                            settled = true;
                        }
                    }
                    else if (Lapsed(windowCut) && _state.SettleOwedWindow(window, requireUnwritten: true))
                    {
                        ReleaseOptional(window);
                        _state.PendGap(WindowLossGap(window, LapsedUnwritten));
                        settled = true;
                    }
                    if (settled)
                    {
                        if (boundary) _protection.EndBoundaryProtection(window.WindowId,
                            _state.HasWindow(window.WindowId) ? ProtectionStanding.Selected : ProtectionStanding.Released);
                        else SettleExtent(window.Command);
                        continue;
                    }
                }
                finally
                {
                    if (boundary) _state.ReleaseBoundarySubmission(window.WindowId);
                }
                skipped++;
            }
            skipped = 0;
            StillFact still;
            MonotonicCut stillCut;
            while (_state.PeekOwedStill(skipped, out still, out stillCut))
            {
                bool settled = false;
                if (Live(stillCut, cancellation))
                {
                    if (!_state.TryCountOwedStillSubmission(still)) continue;
                    FactWriteAnswer wrote = _record.RecordStill(still, stillCut, cancellation);
                    if (Unwritten(wrote)) _state.CountOwedStillUnwritten(still);
                    if (Landed(wrote) && Promised(ImmutableArray.Create(still.Frame)))
                    {
                        _state.RetainStill(still);
                        if (_state.SettleOwedStill(still)) ReleaseOptional(still);
                        settled = true;
                    }
                }
                else if (Lapsed(stillCut) && _state.SettleOwedStill(still, requireUnwritten: true))
                {
                    ReleaseOptional(still);
                    _state.PendGap(StillLossGap(still, LapsedUnwritten));
                    settled = true;
                }
                if (settled)
                {
                    SettleExtent(still.Command);
                    continue;
                }
                skipped++;
            }
        }

        //◆ True while an owed window of this exact identity is unsettled, and the same for a still: a
        //◆  saturated bound and a reused identity are different facts, so they are never answered alike. Both
        //◆  are asked of the owed queues this capture already keeps; no second copy or registry exists.
        private bool OwedUnder(string windowId)
        {
            WindowFact owed;
            MonotonicCut owedCut;
            for (int skip = 0; _state.PeekOwedWindow(skip, out owed, out owedCut); skip++)
                if (owed.WindowId == windowId) return true;
            return false;
        }

        private bool OwedStillUnder(string stillId)
        {
            StillFact owed;
            MonotonicCut owedCut;
            for (int skip = 0; _state.PeekOwedStill(skip, out owed, out owedCut); skip++)
                if (owed.StillId == stillId) return true;
            return false;
        }

        //◆ True while a membership-bearing original can still join this capture's accepted set: an owed window
        //◆  or still whose append or promise has not settled. It is asked of the owed queues this capture
        //◆  already keeps, so no second ledger exists that could disagree with them.
        //◆ Because nothing membership-bearing is ever submitted without being owned first, this question now
        //◆  sees every such original there is: a value that reached the record but not this queue cannot exist.
        //◆ The one frozen uncertain sample is deliberately NOT asked. The record admits samples and resource
        //◆  gaps after a closure, so that optional tail stays owed in the answer without freezing out a
        //◆  required membership, and a closed capture with an unsettled sample is Owed, not blocked.
        private bool OwesMembership()
        {
            WindowFact window;
            MonotonicCut windowCut;
            StillFact still;
            MonotonicCut stillCut;
            return _state.PeekOwedWindow(0, out window, out windowCut)
                || _state.PeekOwedStill(0, out still, out stillCut);
        }

        //◆ Joins this capture's actual source owners before any final loss, snapshot or closure: the frame
        //◆  delivery, then this pool's own native custody, then the resource series. A stage that has not ended
        //◆  answers its own owed reason, and nothing is read as final, appended or removed while it can act.
        private string JoinSources(MonotonicCut cut, CancellationToken cancellation, out FrameRetireAnswer frames,
            out SeriesStopAnswer series)
        {
            frames = null;
            series = null;
            if (_state.FramesStarted)
            {
                frames = _stream.RetireFrames(
                    new RetireFramesRequest(_state.Activation.Binding, _state.SourceCutoff));
                if (frames == null || frames.Status != FrameRetireStatus.Retired)
                    return "the browser frame delivery has not ended";
                CaptureAnswer pool = _pool.Finish(cut, cancellation);
                if (pool == null || pool.Standing != CaptureStanding.Retired)
                    return "this capture's temporary frame custody has not ended";
            }
            series = _samples.Retire(cut, cancellation);
            if (series == null || series.Standing != CaptureStanding.Retired)
                return "the resource series has not ended";
            return null;
        }

        //◆ Appends each ACTUALLY OBSERVED final loss once, after the actual join: the frame stream's own final
        //◆  summaries, this pool's temporary-storage summaries, and the series' single final frozen gap. An
        //◆  empty summary set is an observation of none and appends nothing; a default (missing) set is no
        //◆  observation and appends nothing either. A window's own frame shortage is never appended here.
        private RecordFault AppendFinalGaps(FrameRetireAnswer frames, SeriesStopAnswer series, MonotonicCut cut,
            CancellationToken cancellation)
        {
            EvidenceObligation obligation = FrameObligation();
            if (obligation != null && frames != null && !frames.Losses.IsDefault)
                for (int i = 0; i < frames.Losses.Length; i++)
                {
                    RecordFault fault = AppendGap(FrameLossGap(frames.Losses[i], obligation), cut, cancellation);
                    if (fault != RecordFault.None) return fault;
                }
            if (obligation != null && _state.FramesStarted)
            {
                ImmutableArray<FrameLoss> stored = _pool.ReadLosses();
                if (!stored.IsDefault)
                    for (int i = 0; i < stored.Length; i++)
                    {
                        RecordFault fault = AppendGap(FrameLossGap(stored[i], obligation), cut, cancellation);
                        if (fault != RecordFault.None) return fault;
                    }
            }
            return series == null ? RecordFault.None : AppendGap(series.Gap, cut, cancellation);
        }

        //◆ Appends each kept loss of a window or still settled as not appended, once membership has settled,
        //◆  and never one whose item a later attempt landed after all; one that cannot land stays kept.
        private RecordFault AppendLosses(MonotonicCut cut, CancellationToken cancellation)
        {
            ImmutableArray<GapFact> lost = _state.PendingGaps();
            ImmutableArray<string> windows = _state.WindowIds();
            ImmutableArray<string> stills = _state.StillIds();
            for (int i = 0; i < lost.Length; i++)
                if (!NamesLoss(windows, lost[i].Identity) && !NamesLoss(stills, lost[i].Identity))
                {
                    RecordFault fault = AppendGap(lost[i], cut, cancellation);
                    if (fault != RecordFault.None) return fault;
                }
            return RecordFault.None;
        }

        //◆ True when one of these accepted members is the item that loss was kept for.
        private static bool NamesLoss(ImmutableArray<string> members, string loss)
        {
            for (int i = 0; i < members.Length; i++) if (LossIdentity(members[i]) == loss) return true;
            return false;
        }

        //◆ Once: a gap this capture already appended is not appended again by a retried retirement, while one
        //◆  whose own append never landed still is, because an unestablished append observed nothing.
        private RecordFault AppendGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
        {
            GapFact original = _state.PendGap(gap);
            if (original == null) return RecordFault.None;
            FactWriteAnswer answer = _record.RecordGap(original, cut, cancellation);
            if (PermanentGapRefusal(answer))
            {
                var disclosure = new GapFact(CapturePending.GapDisclosureIdentity(original.Identity),
                    original.Source, DisclosedOrigin(original.Origin), original.Kind,
                    "capture gap not recordable: " + Answered(answer),
                    null, original.WindowId, original.Extent, original.Obligation, original.Observed);
                _state.KeepGapDisclosure(original.Identity, disclosure);
                return AppendGapDisclosure(cut, cancellation);
            }
            if (!Landed(answer))
            {
                RecordFault fault = Fault(answer);
                return fault == RecordFault.None ? RecordFault.Unestablished : fault;
            }
            _state.RetainGap(original);
            return RecordFault.None;
        }

        private RecordFault AppendGapDisclosure(MonotonicCut cut, CancellationToken cancellation)
        {
            GapFact disclosure = _state.GapDisclosure;
            if (disclosure == null) return RecordFault.None;
            FactWriteAnswer answer = _record.RecordGap(disclosure, cut, cancellation);
            if (Landed(answer))
            {
                _state.AcceptGapDisclosure();
                return RecordFault.None;
            }
            RecordFault fault = Fault(answer);
            return fault == RecordFault.None ? RecordFault.Unestablished : fault;
        }

        //◆ The refused row's own origin, carried through to the disclosure of its refusal, so the disclosure says
        //◆  which source was degraded. An origin outside the declared set is the reason that row was refused, so it
        //◆  becomes an explicit unestablished origin here: keeping it would make this disclosure refusable in turn,
        //◆  and substituting a source would attribute the degradation to one that was never observed.
        private static EvidenceSourceKind? DisclosedOrigin(EvidenceSourceKind? origin)
        {
            return origin.HasValue && origin.Value >= EvidenceSourceKind.BrowserFrames
                && origin.Value <= EvidenceSourceKind.FailureVideo ? origin : null;
        }

        private static bool PermanentGapRefusal(FactWriteAnswer answer)
        {
            return answer != null && (answer.Status == FactWriteStatus.Conflict
                || (answer.Status == FactWriteStatus.Refused && (answer.Fault == RecordFault.Invalid
                    || answer.Fault == RecordFault.ForeignBinding || answer.Fault == RecordFault.Capacity)));
        }

        //◆ One observed frame-loss summary as this capture's gap. Missing only when every contribution was
        //◆  counted and carries a comparable observed source, which is what makes the envelope an observation
        //◆  of lost samples; anything else stays Unknown and never upgrades to Missing. The extent is that
        //◆  envelope, or the reports' receipt bracket when no source extent is established, and its reason says
        //◆  which it is. Identity is this cause's stage and group, so a retried retirement appends it once.
        private static GapFact FrameLossGap(FrameLoss loss, EvidenceObligation obligation)
        {
            if (loss == null) return null;
            bool sourced = loss.SourceComplete && loss.FirstSource != null && loss.LastSource != null;
            bool counted = loss.CountComplete && loss.KnownCount > 0;
            MissingExtent extent = sourced
                ? new MissingExtent(loss.FirstSource, loss.LastSource,
                    "the observed envelope of this cause's lost frames, not an exact missing interval")
                : new MissingExtent(loss.FirstReceipt, loss.LastReceipt,
                    "the receipt bracket of this cause's reports; its source extent is unestablished");
            return new GapFact("gap-frames-" + loss.Stage + "-" + loss.Group,
                nameof(EvidenceSourceKind.BrowserFrames), EvidenceSourceKind.BrowserFrames,
                sourced && counted ? GapKind.Missing : GapKind.Unknown,
                "the " + loss.Stage + " stage reported " + loss.Reasons, null, null, extent, obligation,
                loss.LastReceipt ?? loss.FirstReceipt);
        }

        private const string LapsedUnwritten =
            "the original cut elapsed and every submission was established unwritten";

        //◆ Missing over the requested extent at its own boundary, distinguishing admission from record append.
        private static GapFact WindowLossGap(WindowFact window, string answer, bool admission = false)
        {
            return new GapFact(LossIdentity(window.WindowId), nameof(EvidenceSourceKind.FailureVideo),
                EvidenceSourceKind.FailureVideo, GapKind.Missing,
                LossReason("this window", answer, admission), window.Command,
                window.WindowId, new MissingExtent(window.From, window.To,
                    "this window's whole requested extent, which no record holds"), window.Obligation, window.Mark);
        }

        //◆ The same for a verification still, which belongs to no window: its one named frame is its extent and
        //◆  its observation, because a still keeps no boundary observation of its own.
        private static GapFact StillLossGap(StillFact still, string answer, bool admission = false)
        {
            ObservationTime frame = still.Frame == null ? null : still.Frame.Source;
            return new GapFact(LossIdentity(still.StillId), nameof(EvidenceSourceKind.VerificationStills),
                EvidenceSourceKind.VerificationStills,
                GapKind.Missing, LossReason("this verification still", answer, admission),
                still.Command, null, new MissingExtent(frame, frame,
                    "the one frame this verification still named, which no record holds"), still.Obligation, frame);
        }

        private static string LossReason(string member, string answer, bool admission)
        {
            return (admission ? "capture admission: " + member + " was declined"
                : "record append: " + member + " was not appended") + " (" + answer + "); not recovered";
        }

        //◆ A lost window's or still's own gap identity: its id already names its kind, so one prefix suffices.
        private static string LossIdentity(string lostId)
        {
            return "gap-" + lostId;
        }

        //◆ The record's own established answer to a first submission, as its status and fault.
        private static string Answered(FactWriteAnswer wrote)
        {
            return wrote == null ? "no answer" : wrote.Status + "/" + wrote.Fault;
        }

        //◆ Ends an extent through the pool and forgets a positively resolved one here ONLY once the pool
        //◆  actually ended it: the pool repeats the standing it accepted, and anything else is not an ending.
        //◆  Unresolved deliberately keeps both, because an unknown record acceptance must stay protected and
        //◆  promisable. False means the pool declined, and then this owner keeps the extent it is holding, so
        //◆  no protection is forgotten here while the pool may still hold one, and its caller is told.
        private bool EndExtent(CommandReference command, string key, ProtectionStanding standing,
            ProtectionSpec protection)
        {
            if (protection == null) return true;
            ProtectionAnswer answer = _protection.EndProtection(command, standing);
            if (answer == null || answer.Standing != standing) return false;
            if (standing != ProtectionStanding.Unresolved) _state.DropProtection(key);
            return true;
        }

        //◆ Ends a command's extent once its last owed append has settled, and not before: another unknown
        //◆  append of the same command still needs those frames borrowable. A declined ending keeps this
        //◆  owner's own extent, for the same reason EndExtent does.
        //◆ The ending is EndBoundary's own rule: Selected once the command has accepted membership, Released
        //◆  when every append of it settled as not appended.
        //◆ It ends nothing while another caller holds the extent's claim: that command's own running boundary
        //◆  ends it or settles it afterwards, and another settle is already ending it.
        private void SettleExtent(CommandReference command)
        {
            string key = Key(command);
            if (key == null || !_state.ClaimSettle(key, command)) return;
            try
            {
                EndExtent(command, key, Accepted(command) ? ProtectionStanding.Selected : ProtectionStanding.Released,
                    _state.ProtectionOf(key));
            }
            finally
            {
                _state.ReleaseEnding(key);
            }
        }

        //◆ True once a window or still of this command joined this capture's accepted membership.
        private bool Accepted(CommandReference command)
        {
            string key = Key(command);
            ImmutableArray<WindowFact> windows = _state.Windows();
            for (int i = 0; i < windows.Length; i++) if (Key(windows[i].Command) == key) return true;
            string stillId = StillId(command);
            ImmutableArray<string> stills = _state.StillIds();
            for (int i = 0; i < stills.Length; i++) if (stills[i] == stillId) return true;
            return false;
        }

        //◆ The pool's own answer to a promise: Protected means that accepted membership is now protected
        //◆  retention. The pool promises all or nothing and refuses a membership naming a frame it does not
        //◆  retain or whose own file removal is owed, so anything else is a declined promise and is never
        //◆  treated here as one that landed.
        private bool Promised(ImmutableArray<FrameReference> frames)
        {
            ProtectionAnswer answer = _protection.MarkPromised(frames);
            return answer != null && answer.Standing == ProtectionStanding.Protected;
        }

        //◆ The frame-consuming obligation this capture runs under: the failure-video coverage a frame loss
        //◆  shortens, or else the verification stills. A frame source runs only when one of them is frozen, so
        //◆  a frame-loss gap always names an actual obligation and never an invented browser-frames one, which
        //◆  the settings support in no scope.
        private EvidenceObligation FrameObligation()
        {
            EvidenceObligation video = FirstOfSource(EvidenceSourceKind.FailureVideo);
            if (video != null) return video;
            return FirstOfSource(EvidenceSourceKind.VerificationStills);
        }

        //◆ Any frozen obligation of this source, whatever trigger class scopes it. Whether a frame source runs
        //◆  at all, and which obligation a frame loss concerns, follows from this execution having
        //◆  frame-consuming coverage at all, never from one boundary's own class.
        private EvidenceObligation FirstOfSource(EvidenceSourceKind source)
        {
            ImmutableArray<EvidenceObligation> obligations = Obligations();
            if (obligations.IsDefault) return null;
            for (int i = 0; i < obligations.Length; i++)
            {
                EvidenceObligation obligation = obligations[i];
                if (obligation != null && obligation.Source == source) return obligation;
            }
            return null;
        }

        //◆ The first frozen obligation of this source that applies to THIS boundary: one scoped to its own
        //◆  trigger class, or, where the caller admits a per-run obligation, one that no class scopes. A null
        //◆  trigger class matches no scoped obligation, and no class's requirement is upgraded by another's.
        private EvidenceObligation FirstMatching(EvidenceSourceKind source, TriggerClass? triggerClass,
            bool perRun)
        {
            ImmutableArray<EvidenceObligation> obligations = Obligations();
            if (obligations.IsDefault) return null;
            for (int i = 0; i < obligations.Length; i++)
            {
                EvidenceObligation obligation = obligations[i];
                if (obligation == null || obligation.Source != source) continue;
                bool scoped = obligation.TriggerClass.HasValue;
                if (scoped && triggerClass.HasValue && obligation.TriggerClass.Value == triggerClass.Value)
                    return obligation;
                if (!scoped && perRun) return obligation;
            }
            return null;
        }

        //◆ The frozen obligation set, or a default (missing) array when this activation froze no terms: no
        //◆  empty obligation set is ever invented for unknown coverage.
        private ImmutableArray<EvidenceObligation> Obligations()
        {
            ActivationSnapshot activation = _state.Activation;
            if (activation == null || activation.Policy == null || activation.Policy.Terms == null)
                return default(ImmutableArray<EvidenceObligation>);
            return activation.Policy.Terms.Obligations;
        }

        //◆ This capture's closure identity and its windows' identities are derived from the execution and the
        //◆  authored command the record already names, with the trigger class that asked for the window. A
        //◆  later writer rebuilding the same facts therefore reaches the same identities without a registry.
        private string ClosureIdentity()
        {
            return "capture-closed-" + _state.Activation.Binding.ExecutionId;
        }

        private static string WindowId(CommandReference command, TriggerClass triggerClass)
        {
            return "window-" + command.AdmissionId + "-" + triggerClass;
        }

        private static string StillId(CommandReference command)
        {
            return "still-" + command.AdmissionId;
        }

        private static string Key(CommandReference command)
        {
            if (command == null || string.IsNullOrEmpty(command.ExecutionId)
                || string.IsNullOrEmpty(command.AdmissionId)) return null;
            return command.ExecutionId + "/" + command.AdmissionId;
        }

        private string ProfileDigest()
        {
            ActivationSnapshot activation = _state.Activation;
            return activation.Policy == null ? null : activation.Policy.Digest;
        }

        //◆ The stream's immutable final admission mark, read only once its delivery has actually ended; a
        //◆  capture that started no frame source admitted no frame and says so.
        private long AdmissionMark()
        {
            if (!_state.FramesStarted) return 0L;
            return _stream.ReadAdmitted(_state.Activation.Binding);
        }

        //◆ A durable fact: Committed, or Existing for an exact retry of the same value. Every other status
        //◆  leaves the append unestablished and is never reported as a promise.
        private static bool Landed(FactWriteAnswer wrote)
        {
            if (wrote == null) return false;
            return wrote.Status == FactWriteStatus.Committed || wrote.Status == FactWriteStatus.Existing;
        }

        private static RecordFault Fault(FactWriteAnswer wrote)
        {
            return wrote == null ? RecordFault.Unestablished : wrote.Fault;
        }

        //◆ A Busy refusal means the Evidence slot was held by another Evidence operation and nothing was written:
        //◆  a command's required window or still stays owed while its original cut runs, and FlushOwed retries it.
        private static bool Contended(FactWriteAnswer wrote)
        {
            return wrote != null && wrote.Status == FactWriteStatus.Refused && Fault(wrote) == RecordFault.Busy;
        }

        //◆ The record wrote nothing for this submission: Busy, or any other answer a first submission settles
        //◆  as not appended. Landed and Uncertain are not such answers; a thrown submission gives no answer.
        private static bool Unwritten(FactWriteAnswer wrote)
        {
            return !Landed(wrote) && (wrote == null || wrote.Status != FactWriteStatus.Uncertain);
        }

        //◆ Elapsed time is read first, so a lapsed cut answers Expired even when the caller also withdrew.
        private CaptureAnswer Ended(MonotonicCut cut, CancellationToken cancellation, string what)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.None) return null;
            return new CaptureAnswer(end == CutEnd.Expired ? CaptureStanding.Expired : CaptureStanding.Cancelled,
                null, RecordFault.None, "the caller's own cut ended before " + what);
        }

        private bool Live(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested)
                == CutEnd.None;
        }

        //◆ The cut's own elapsed reading alone: the current caller's withdrawal is not that cut's expiry.
        private bool Lapsed(MonotonicCut cut)
        {
            return cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp));
        }

        private static CaptureAnswer Started()
        {
            return new CaptureAnswer(CaptureStanding.Started, null, RecordFault.None, null);
        }

        private static CaptureAnswer Started(string reason)
        {
            return new CaptureAnswer(CaptureStanding.Started, null, RecordFault.None, reason);
        }

        //◆ The pool declined to end an extent this owner still holds. Nothing is discarded here and nothing is
        //◆  claimed released: the extent stays in both owners until an ending is actually accepted, and the
        //◆  caller is told rather than left with a protection capture had silently forgotten.
        private static CaptureAnswer Unended()
        {
            return new CaptureAnswer(CaptureStanding.Degraded, null, RecordFault.Unestablished,
                "the frame pool declined to end this command's extent, which this capture still holds");
        }

        private static CaptureAnswer Degraded(string reason)
        {
            return new CaptureAnswer(CaptureStanding.Degraded, null, RecordFault.Unestablished, reason);
        }

        private static CaptureAnswer Refused(string reason)
        {
            return new CaptureAnswer(CaptureStanding.Refused, null, RecordFault.Invalid, reason);
        }

        //◆ A known operational storage failure of a received port, contained here so that evidence degradation
        //◆  never reaches automation as a thrown failure (REQ-047), and reported with the record vocabulary's
        //◆  own IoFailure because that is what it is. It is never reported as success and never as an absence:
        //◆  the original pending value was owned BEFORE its submission, and the extent of an append whose
        //◆  outcome is unknown is deliberately left standing, so its frames stay protected and that exact
        //◆  value is resubmitted unchanged by a later flush.
        //◇ Exactly the two known operational storage failures are contained. A caller or configuration defect
        //◇ and a fatal condition such as OutOfMemory are never turned into a healthy or a degraded answer:
        //◇ they keep propagating, because reporting them as contained degradation would hide a real defect.
        private static CaptureAnswer Contained()
        {
            return new CaptureAnswer(CaptureStanding.Degraded, null, RecordFault.IoFailure,
                "a known operational storage failure of a received port was contained by this capture");
        }
    }
}
