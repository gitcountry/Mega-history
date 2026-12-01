//◆ Scope: Coordinates capture source lifetime and records windows, stills, samples, gaps and capture closure.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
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
        //◆ Scope:        Passes the pool's sink to the frame stream. The pool owns frame bytes and their inventory.
        private readonly IFrameSink _sink;
        private readonly IFrameProtection _protection;
        private readonly IWindowFrames _frames;
        private readonly IFramePoolRetirement _pool;
        private readonly ISeriesControl _samples;
        private readonly IWindowRules _bounds;
        private readonly CapturePending _state;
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

        //◆ BoundInference:
        //◆   From:       NoConfiguredCoverage.
        //◆   Warrants:   No coverage is configured. Missing terms in other resolution states leave coverage unknown.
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

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Protect a command's extent at Start and settle it at the ending. Ask for a window only for the
        //◆               ending's matching frozen FailureVideo trigger class.
        //◆ BoundInference:
        //◆   From:       Protected.
        //◆   Warrants:   This command's extent now stands.
        //◆ BoundInference:
        //◆   From:       Recorded.
        //◆   Warrants:   A window or still append was established.
        //◆ BoundInference:
        //◆   From:       Started.
        //◆   Warrants:   Sources stand. This boundary appended no fact and owes none.
        //◆ BoundInference:
        //◆   From:       Owed at an authored boundary.
        //◆   Warrants:   Protection remains for a pending failure tail or for exact append work that is not settled.
        //◆   LeavesOpen: Whether an unknown append landed.
        //◆ BoundInference:
        //◆   From:       Degraded.
        //◆   Warrants:   Requested footage was unestablished or a known operational port fault was contained.
        //◆ BoundInference:
        //◆   From:       Refused.
        //◆   Warrants:   Capture is not running or this command already has an extent.
        //◆ Invariant:    The boundary's own elapsed cut or cancellation is reported as Expired or Cancelled.
        //◆ Invariant:    Only capture's actual boundary trigger class can ask for footage. Null trigger and healthy
        //◆               EndSucceeded skip the window rule and release the extent.
        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Contain the known operational storage fault as truthful degradation under REQ-047. Keep the
        //◆               owned pending value and its extent while the append is unknown.
        //◆ Invariant:    Keep the established extent and the pool's Missing disclosure, including a wholly missing
        //◆               request.
        public CaptureAnswer RecordCommandBoundary(CommandReference command,
            BoundaryPhase phase,
            TriggerClass? triggerClass,
            bool verification, ObservationTime observed, MonotonicCut cut,
            CancellationToken cancellation, TimeSpan? admittedOperationBudget = null)
        {
            string key = Key(command);
            if (key == null) return Refused("the boundary names no command");
            if (!_state.Started || _state.Retired) return Refused("this capture is not running");
            CaptureAnswer ended = Ended(cut, cancellation, "this boundary could be recorded");
            if (ended != null) return ended;
            try
            {
                if (phase == BoundaryPhase.Start)
                    return BeginProtection(command, key, observed, admittedOperationBudget);
                return EndBoundary(command, key, phase, triggerClass, verification, observed, cut, cancellation);
            }
            catch (System.IO.IOException) { return Contained(); }
            catch (UnauthorizedAccessException) { return Contained(); }
        }

        //◆ Precondition: The caller supplies its already-owned LifecycleFact: a recorded deadline, failed policy end
        //◆               or original qualifying boundary loss with closure scope None.
        //◆ Invariant:    The window references the cause identity and uses the same observation. It creates no command,
        //◆               cause or separate time.
        //◆ Invariant:    The frozen policy decides whether the qualifying class asks for footage. A stopped capture can
        //◆               still admit it until retirement.
        //◆ Invariant:    Unstarted, retired and ended calls admit no window. An unsettled reservation prevents capture
        //◆               closure.
        //◆ BoundInference:
        //◆   From:       A repeat of an owed or accepted cause window during a running capture.
        //◆   Warrants:   Owed retains the original. Recorded returns the accepted window. Neither result rebuilds or
        //◆               reborrows that window. The owed flush may retry its original append.
        //◆ Invariant:    Rebuild only after the original settled as not appended. A later landed member withdraws that
        //◆               loss.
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
            //◆ Invariant:    Execution-window identity derives from the cause identity and trigger class, in its own
            //◆               scope distinct from command windows.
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
            if (OwedUnder(windowId))
                return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.Unestablished,
                    "this boundary window's identity is already owed, so its original stays the one retried");
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Check accepted membership after flushing owed work.
            //◇   Because:    The flush can land this original. Reborrowing would then rebuild different content under
            //◇               its accepted identity.
            if (_state.HasWindow(windowId))
                return new CaptureAnswer(CaptureStanding.Recorded, null, RecordFault.None,
                    "this boundary window already stands for this cause, so nothing was recomputed or resubmitted");
            //◆ Invariant:    A reserved command extent can extend the boundary window only after the pool confirms
            //◆               its hold. The boundary uses the rule's returned extent for its own protection.
            WindowDecision extent = _bounds.OnExecutionBoundary(_state.Terms, _state.HeldProtections(), observed,
                KnownFirstFrameActivity());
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
                //◆ BoundInference:
                //◆   From:       The actual frame stop read before selecting this past boundary.
                //◆   Warrants:   Its latched cutoff limits availability. A deferred source stop does not.
                //◆   LeavesOpen: A later stop; selection still uses its own admission snapshot and pool loss rules.
                bool stopped = _state.TryReadFrameStop(out ObservationTime cutoff);
                bool comparable = cutoff != null && !string.IsNullOrEmpty(cutoff.ClockDomain)
                    && cutoff.ClockDomain == extent.From.ClockDomain && cutoff.ClockDomain == extent.To.ClockDomain;
                bool shortened = stopped && (!comparable || cutoff.ReceiptTick < extent.To.ReceiptTick);
                bool unavailable = shortened && (!comparable || cutoff.ReceiptTick < extent.From.ReceiptTick);
                WindowDecision available = shortened && !unavailable
                    ? new WindowDecision(WindowDecisionKind.Window, extent.From, cutoff, extent.Clamped) : extent;
                WindowFrames selected = selectable && !unavailable
                    ? _frames.Select(available, _stream.ReadAdmission(_state.Activation.Binding), cut, cancellation)
                    : null;
                bool borrowed = selected != null && selected.Standing == ProtectionStanding.Selected
                    && !selected.Frames.IsDefault;
                bool stopExplainsMissing = shortened && selectable
                    && (unavailable || (borrowed && !selected.Missing.IsDefault));
                string stopReason = comparable ? "frame capture stopped before this boundary window ended"
                    : "the frame cutoff was not established for this boundary window";
                var window = new WindowFact(windowId, null, triggerClass, footage, ProfileDigest(),
                    extent.From, extent.To, extent.Clamped, observed,
                    borrowed ? selected.Frames : ImmutableArray<FrameReference>.Empty,
                    stopExplainsMissing ? TailMissing(selected, available, extent, stopReason)
                        : Missing(selected, extent),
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
                if (Contended(wrote))
                {
                    _state.CountOwedWindowUnwritten(window);
                    return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.Busy,
                        "the record's evidence slot was busy, so this boundary window stays owed for its retry");
                }
                if (Withdrawn(wrote))
                {
                    //◆ Duty:
                    //◆   Actor:      Capture.
                    //◆   Do:         Count this withdrawn ask as the established unwritten submission it is before
                    //◆               keeping the original owed, so a later lapse of that original cut can settle its
                    //◆               known loss. The command window and still branches owe the same accounting.
                    _state.CountOwedWindowUnwritten(window);
                    return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.Unestablished,
                        "this boundary window's ask was withdrawn, so its original stays owed under its own cut");
                }
                if (!Unwritten(wrote))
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

        //◆ BoundInference:
        //◆   From:       A qualifying execution cause.
        //◆   Warrants:   A deadline, failed response-policy end or original automation loss. A policy end uses its
        //◆               ending observation, not the denied request's time, and takes no authored failure tail.
        //◆               Unknown closure, identity-only facts and encoder or shared-worker exit do not qualify.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Apply the shared fact classification at this boundary.
        //◇   Because:    The same recorded shape governs review, and capture cannot rely on a caller's unverified
        //◇               classification.
        private static TriggerClass? QualifyingCause(LifecycleFact cause)
        {
            if (cause.Kind == LifecycleFactKind.Deadline) return TriggerClass.ExecutionTimeout;
            if (LifecycleFact.IsFailedResponsePolicyEnd(cause)) return TriggerClass.BlockingFailure;
            return LifecycleFact.IsUnplannedAutomationLoss(cause) ? TriggerClass.InterruptionOrBoundaryLoss : (TriggerClass?)null;
        }

        private static string BoundaryWindowId(LifecycleFact cause, TriggerClass triggerClass)
        {
            return "window-boundary-" + cause.Identity + "-" + triggerClass;
        }

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Latch the first cutoff and request stop from every source started, with independent fault
        //◆               containment for each request.
        //◆ BoundInference:
        //◆   From:       StopRequested.
        //◆   Warrants:   Sampling was asked to stop with the first cutoff. Frame stop was requested unless the
        //◆               first normal close permitted a still-future protected failure tail.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Ask the second source even after a known fault from the first.
        //◇   Because:    The stop caller issues one request, so a skipped source would only be reached by later
        //◇               retirement.
        public CaptureAnswer StopCaptureSources(ObservationTime sourceCutoff, bool permitFailureTail = false)
        {
            if (_state.CloseUnusedAdmission()) return Refused("this capture never started");
            ObservationTime latched = _state.LatchStop(sourceCutoff, permitFailureTail);
            bool asked = true;
            if (_state.FramesStarted && (!permitFailureTail || !_state.FinishingFailureTail(sourceCutoff)))
            {
                try { RequestFrameStop(sourceCutoff); }
                catch (System.IO.IOException) { asked = false; }
                catch (UnauthorizedAccessException) { asked = false; }
            }
            try { _samples.Stop(latched); }
            catch (System.IO.IOException) { asked = false; }
            catch (UnauthorizedAccessException) { asked = false; }
            if (!asked) return Contained();
            return new CaptureAnswer(CaptureStanding.StopRequested, null, RecordFault.None, null);
        }

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Retry owed appends, join source owners, read and append final losses, then freeze and append
        //◆               CaptureClosed when membership is stable.
        //◆ BoundInference:
        //◆   From:       Owed retirement.
        //◆   Warrants:   Named work remains unestablished and retryable. Acting sources leave final loss and closure
        //◆               unfrozen. Owed grants no deletion permit.
        //◆ BoundInference:
        //◆   From:       Retired with a completed capture.
        //◆   Warrants:   The sources joined, its closure is established and nothing remains owed. A live-cut retry
        //◆               returns the same frozen closure.
        //◆ BoundInference:
        //◆   From:       Retired before any start.
        //◆   Warrants:   Start admission is closed atomically. No terminal or closure is required or fabricated.
        //◆ Invariant:    A call with an ended cut returns that standing before effects. An incomplete retirement
        //◆               retries the original values and the frozen closure unchanged.
        //◆ BoundInference:
        //◆   From:       Degraded retirement.
        //◆   Warrants:   A known operational port failure was contained.
        //◆ BoundInference:
        //◆   From:       Refused retirement after a start.
        //◆   Warrants:   No accepted terminal was supplied.
        //◆ Invariant:    Capture closes accepted membership. Recovery owns any later job formation from that
        //◆               membership.
        //◆ BoundInference:
        //◆   From:       An Ended closure.
        //◆   Warrants:   Capture ended at the terminal, whatever the automation outcome. Ended establishes no new
        //◆               deadline, owner loss or withdrawal.
        public CaptureAnswer RetireCapture(TerminalSnapshot terminal, ObservationTime sourceCutoff, MonotonicCut cut,
            CancellationToken cancellation, ObservationTime frameDecisionObserved = null)
        {
            CaptureAnswer ended = Ended(cut, cancellation, "this capture could be retired");
            if (ended != null) return ended;
            if (_state.Completed)
                return new CaptureAnswer(CaptureStanding.Retired, _state.Closure, RecordFault.None, null);
            if (_state.CloseUnusedAdmission())
                return new CaptureAnswer(CaptureStanding.Retired, null, RecordFault.None, null);
            if (terminal == null) return Refused("the retirement names no accepted terminal");
            if (_state.FinishingFailureTail(frameDecisionObserved) && terminal.Outcome != TerminalOutcome.Interrupted
                && !Lapsed(_state.ExecutionCut))
                return new CaptureAnswer(CaptureStanding.FinishingFailureTail, null, RecordFault.None, null);
            try { return Retire(sourceCutoff, frameDecisionObserved, cut, cancellation); }
            catch (System.IO.IOException) { return Contained(); }
            catch (UnauthorizedAccessException) { return Contained(); }
        }

        private CaptureAnswer Retire(ObservationTime sourceCutoff, ObservationTime frameDecisionObserved,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (!_state.StopRequested) StopCaptureSources(sourceCutoff);
            //◆ Duty:
            //◆   Actor:      Capture.
            //◆   Do:         Read the Record's Evidence-end witness before the retries and again after the actual
            //◆               source join. The first read bypasses retries and tail materialization that a blocked
            //◆               course cannot settle; the second read is the one the answer rests on.
            //◆ Invariant:    A witness that only appears during the retries leaves that pass's own results standing.
            if (!_record.IsEvidenceEndUnestablished()) FlushOwed(cancellation);
            FrameRetireAnswer frames;
            SeriesStopAnswer series;
            string joining = JoinSources(frameDecisionObserved, cut, cancellation, out frames, out series);
            if (joining != null) return new CaptureAnswer(CaptureStanding.Owed, _state.Closure,
                RecordFault.Busy, joining);
            if (_record.IsEvidenceEndUnestablished()) return BlockedEvidence(cut, cancellation);
            SettleFailureTails(null, true, cut, cancellation);
            if (!_state.TryMarkRetired())
                return new CaptureAnswer(CaptureStanding.Owed, _state.Closure, RecordFault.Busy,
                    "a boundary submission or failure window is still unsettled");
            RecordFault gapFault = AppendGapDisclosure(cut, cancellation);
            if (gapFault == RecordFault.None) gapFault = AppendFinalGaps(frames, series, cut, cancellation);
            if (gapFault != RecordFault.None)
                return new CaptureAnswer(CaptureStanding.Owed, _state.Closure, gapFault,
                    "a final capture gap is not established");
            //◆ Invariant:    A member whose append or pool promise is unsettled can still join the closed set.
            //◆               Retirement reports Owed until that membership is decided.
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
                closure = new CaptureClosure(ClosureIdentity(), ReadFrameAdmission().AdmittedThrough, _state.SourceCutoff,
                    CaptureClosureReason.Ended, _state.WindowIds(), _state.StillIds(), _state.GapIds());
                _state.RetainClosure(closure);
            }
            FactWriteAnswer closed = _record.CloseCapture(closure, cut, cancellation);
            if (!Landed(closed)) return new CaptureAnswer(CaptureStanding.Owed, closure, Fault(closed),
                "this capture's closure is not established");
            SettleLapsedSample(series);
            if (_state.OwedCount > 0) return new CaptureAnswer(CaptureStanding.Owed, closure,
                RecordFault.Unestablished, "this capture is closed and an append's outcome is still unknown");
            _state.MarkCompleted();
            return new CaptureAnswer(CaptureStanding.Retired, closure, RecordFault.None, null);
        }

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Close fresh admission under the one state gate, then report the standing that
        //◆               ICaptureControl.RetireCapture states for an unestablished Evidence end. Leave every held
        //◆               tail, unsettled membership row, protection and file exactly as it stands.
        //◆ Invariant:    The retirement call's own cut is rechecked here, so a cut that ended during the join reports
        //◆               its own standing and closes nothing.
        //◆ BoundInference:
        //◆   From:       Owed from this branch.
        //◆   Warrants:   A boundary submission or command ending claim of this capture is still acting, so this
        //◆               branch closed no admission and reports no closure of its own.
        private CaptureAnswer BlockedEvidence(MonotonicCut cut, CancellationToken cancellation)
        {
            CaptureAnswer ended = Ended(cut, cancellation, "this capture could report its unestablished evidence");
            if (ended != null) return ended;
            if (!_state.TryCloseBlockedAdmission())
                return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.Busy,
                    "a boundary submission or command ending claim of this capture is still acting");
            return Degraded("this capture's Record course can no longer establish the end of an Evidence append");
        }

        //◆ BoundInference:
        //◆   From:       A held sample whose original cut elapsed, with this joined series' own final gap or its
        //◆               disclosure recorded, reached after this call's closure was accepted.
        //◆   Warrants:   Capture may never submit that value again and that tick's uncertainty is durably disclosed,
        //◆               so this sample is no longer retryable named work (O75).
        //◆   LeavesOpen: Whether that row was appended before the fault.
        private void SettleLapsedSample(SeriesStopAnswer series)
        {
            if (series == null || series.Gap == null) return;
            ImmutableArray<string> recorded = _state.GapIds();
            string disclosure = CapturePending.GapDisclosureIdentity(series.Gap.Identity);
            bool disclosed = false;
            for (int at = 0; at < recorded.Length && !disclosed; at++)
                disclosed = recorded[at] == series.Gap.Identity || recorded[at] == disclosure;
            ResourceSample sample;
            MonotonicCut sampleCut;
            if (disclosed && _state.PeekUncertainSample(out sample, out sampleCut) && Lapsed(sampleCut))
                _state.SettleUncertainSample();
        }

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Retry the one frozen sample under its original cut, decide admission under the state monitor
        //◆               and append outside that monitor.
        //◆ BoundInference:
        //◆   From:       Written.
        //◆   Warrants:   The sample append was established.
        //◆ BoundInference:
        //◆   From:       Owed.
        //◆   Warrants:   The sample submission was not established. Write carries the port's own answer when it gave
        //◆               one.
        //◆ BoundInference:
        //◆   From:       Deferred.
        //◆   Warrants:   The owed bound is held by required windows or stills and this new sample is not owed.
        //◆ BoundInference:
        //◆   From:       Refused.
        //◆   Warrants:   No admitting capture or sample stands, or the sample's original cut ended.
        //◆ Invariant:    Reserve the original sample and cut before submission when the single uncertain slot is free.
        //◆               A later sample cannot replace an occupied slot.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     An admissible later sample can still submit without replacing the frozen original.
        //◇   Because:    Samples are outside closure membership, Record accepts them after closure, and the series
        //◇               discloses unlanded samples in its own gap.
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
            //◆ BoundInference:
            //◆   From:       An established negative answer.
            //◆   Warrants:   Capture releases that sample's uncertain custody and the series owns its gap.
            if (frozen) _state.SettleUncertainSample();
            return new SampleAdmissionAnswer(SampleAdmissionStanding.Owed, wrote);
        }

        //◆ BoundInference:
        //◆   From:       Owed with no Write after a contained failure.
        //◆   Warrants:   No port answer was established and the frozen original remains available for retry.
        private static SampleAdmissionAnswer Owed()
        {
            return new SampleAdmissionAnswer(SampleAdmissionStanding.Owed, null);
        }

        //◆ BoundInference:
        //◆   From:       A known-present first frame activity.
        //◆   Warrants:   Frame ingress began there, so no footage of this execution stands before it. A known-empty
        //◆               or unestablished answer supplies no floor, which keeps an execution boundary's full
        //◆               requested lead-in rather than collapsing it onto the loss point.
        private ObservationTime KnownFirstFrameActivity()
        {
            ObservationTime first;
            return _stream.TryReadFirstFrameActivity(_state.Activation.Binding, out first) ? first : null;
        }

        //◆ Invariant:    Retain the command's first extent before asking the pool. A duplicate touches no pool, and
        //◆               refusal drops the unconfirmed row.
        private CaptureAnswer BeginProtection(CommandReference command, string key, ObservationTime observed,
            TimeSpan? admittedOperationBudget)
        {
            if (!_state.FramesStarted)
                return Started("no frame source runs for this capture, so this boundary protects nothing");
            ObservationTime floor = _stream.TryReadFirstFrameActivity(_state.Activation.Binding,
                out ObservationTime first) ? first ?? observed : null;
            ProtectionSpec protection = _bounds.OnStart(_state.Terms, observed, floor, admittedOperationBudget);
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
            _state.ConfirmProtection(key, protection);
            return new CaptureAnswer(CaptureStanding.Protected, null, RecordFault.None, null);
        }

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Claim the command extent, retry owed appends, promise this ending's window and still, then end
        //◆               or settle the extent.
        //◆ Invariant:    The boundary keeps the claim through selection. An unknown append leaves the extent standing
        //◆               and a concurrent flush cannot end it prematurely.
        //◆ BoundInference:
        //◆   From:       A declined ending claim.
        //◆   Warrants:   Another caller holds the claim. This boundary ends no extent.
        private CaptureAnswer EndBoundary(CommandReference command, string key, BoundaryPhase phase,
            TriggerClass? triggerClass, bool verification, ObservationTime observed, MonotonicCut cut,
            CancellationToken cancellation)
        {
            FlushOwed(cancellation);
            SettleFailureTails(observed, false, cut, cancellation);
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
            ProtectionSpec original = protection;
            WindowDecision basis = protection.PermitsTerminalWindow && phase == BoundaryPhase.EndFailed
                ? _bounds.OnEnd(_state.Terms, protection, phase, observed) : null;
            bool late = basis?.EndAnchored == true;
            ProtectionStanding moved = late ? MoveFailureProtection(command, key, basis, ref protection)
                : ProtectionStanding.Protected;
            bool selectable = moved == ProtectionStanding.Protected || moved == ProtectionStanding.EvictionClosed;
            ObservationTime cutoff = null;
            bool stopped = late && _state.TryReadFrameStop(out cutoff);
            if (stopped && (cutoff == null || cutoff.ClockDomain != basis.To.ClockDomain))
                selectable = false;

            FrameAdmissionSnapshot mark = _stream.ReadAdmission(_state.Activation.Binding);
            bool appended = false;
            bool unknown = false;
            string shortfall = null;
            bool tailHeld = false;
            if (footage != null)
            {
                bool withTail = (triggerClass == TriggerClass.ContinuedFailure
                    || triggerClass == TriggerClass.BlockingFailure) && _state.Terms.FailureTail > TimeSpan.Zero;
                WindowDecision extent = !withTail && basis != null ? basis
                    : _bounds.OnEnd(_state.Terms, original, phase, observed, withTail);
                ObservationTime availableThrough = cutoff;
                string tailShortfall = cutoff != null ? "frame capture stopped before this window ended" : null;
                if (withTail && IsWindow(extent) && observed != null && extent.To.ReceiptTick > observed.ReceiptTick)
                {
                    tailHeld = selectable && !stopped && moved == ProtectionStanding.Protected
                        && !extent.Clamped && HoldFailureTail(command, key, triggerClass.Value, footage, observed, extent);
                    if (!tailHeld)
                    {
                        basis = basis ?? _bounds.OnEnd(_state.Terms, original, phase, observed);
                        ObservationTime baseEnd = IsWindow(basis) ? basis.To : observed;
                        if (availableThrough == null || availableThrough.ReceiptTick > baseEnd.ReceiptTick)
                        {
                            availableThrough = baseEnd;
                            tailShortfall = extent.Clamped ? "the active protection bound ended before the failure tail"
                                : "the failure tail could not retain the command's frame protection";
                        }
                    }
                }
                if (!tailHeld)
                    shortfall = PromiseWindow(command, triggerClass.Value, footage, observed, extent, mark, cut,
                        cancellation, ref appended, ref unknown, availableThrough, tailShortfall, selectable);
            }
            VerificationStillNeed stillNeed = null;
            if (stills != null)
            {
                string still = PromiseStill(command, protection, stills, phase, observed, mark, cut, cancellation,
                    ref appended, ref unknown, out stillNeed, selectable && (!stopped
                        || cutoff.ReceiptTick >= observed.ReceiptTick));
                if (shortfall == null) shortfall = still;
            }
            if (tailHeld) return new CaptureAnswer(CaptureStanding.Owed, null,
                unknown ? RecordFault.Unestablished : RecordFault.None, shortfall ?? "the failure tail is still open",
                unknown ? null : stillNeed);
            bool ended = EndExtent(command, key, unknown ? ProtectionStanding.Unresolved
                : appended ? ProtectionStanding.Selected : ProtectionStanding.Released, protection);
            standing = ended && unknown;
            //◆ Invariant:    Unresolved frame custody governs the answer. A declined promise carries its own shortfall.
            if (unknown) return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.Unestablished,
                shortfall ?? (_state.OwesCommand(command)
                    ? "this boundary's append outcome is unknown, so its frames stay protected"
                    : "this boundary's append outcome is unknown and beyond the frozen owed bound"));
            if (!ended) return Unended();
            return new CaptureAnswer(appended ? CaptureStanding.Recorded : CaptureStanding.Degraded,
                null, RecordFault.None, shortfall, stillNeed);
        }

        private ProtectionStanding MoveFailureProtection(CommandReference command, string key,
            WindowDecision terminal, ref ProtectionSpec protection)
        {
            ProtectionSpec original = protection;
            var terminalSpec = new ProtectionSpec(terminal.From,
                TimeSpan.FromTicks(terminal.To.ReceiptTick - terminal.From.ReceiptTick));
            if (!_state.BeginProtectionMove(key, original)) return ProtectionStanding.Refused;
            ProtectionStanding standing = ProtectionStanding.Refused;
            try
            {
                standing = _protection.ReanchorFailure(command, terminal)?.Standing ?? ProtectionStanding.Refused;
                if (standing == ProtectionStanding.Protected || standing == ProtectionStanding.EvictionClosed)
                    protection = terminalSpec;
                return standing;
            }
            finally
            {
                _state.FinishProtectionMove(key, original,
                    standing == ProtectionStanding.Protected ? terminalSpec : original);
            }
        }

        private bool HoldFailureTail(CommandReference command, string key, TriggerClass trigger,
            EvidenceObligation footage, ObservationTime observed, WindowDecision extent)
        {
            ProtectionAnswer held = _protection.HoldFailureTail(command, extent.To);
            return held != null && held.Standing == ProtectionStanding.Protected
                && _state.HoldFailureTail(key, new FailureTailWindow(command, trigger, footage,
                    observed, extent));
        }

        //◆ Invariant:    First materialization uses the later live cut. Once reserved, retries use the exact fact
        //◆               and cut even if another ending can now see more frames.
        private void SettleFailureTails(ObservationTime observed, bool retiring, MonotonicCut cut,
            CancellationToken cancellation)
        {
            CaptureTerms terms = _state.Terms;
            if (terms == null || terms.FailureTail <= TimeSpan.Zero) return;
            while (Live(cut, cancellation))
            {
                FailureTailWindow tail = _state.ClaimReadyFailureTail(observed, retiring);
                if (tail == null) return;
                string key = Key(tail.Command);
                string identity = WindowId(tail.Command, tail.Trigger);
                bool appended = false;
                bool unknown = false;
                bool materialized = false;
                bool protectionOwed = false;
                try
                {
                    ObservationTime cutoff = retiring ? _state.SourceCutoff : null;
                    string shortfall = "frame capture stopped before the requested failure tail ended";
                    ObservationTime deadline = TailDeadline(tail.Extent.To);
                    if (deadline != null && (cutoff == null || cutoff.ClockDomain != deadline.ClockDomain
                        || deadline.ReceiptTick <= cutoff.ReceiptTick))
                    {
                        cutoff = deadline;
                        shortfall = "the execution deadline ended frame capture before the requested failure tail";
                    }
                    PromiseWindow(tail.Command, tail.Trigger, tail.Obligation, tail.Observed, tail.Extent,
                        ReadFrameAdmission(), cut, cancellation, ref appended, ref unknown, cutoff, shortfall);
                    materialized = true;
                    protectionOwed = unknown || _state.OwesCommand(tail.Command);
                    EndExtent(tail.Command, key, protectionOwed ? ProtectionStanding.Unresolved
                        : appended || Accepted(tail.Command) ? ProtectionStanding.Selected
                        : ProtectionStanding.Released, _state.ProtectionOf(key));
                }
                finally
                {
                    _state.ReleaseFailureTail(key, materialized || OwedUnder(identity) || _state.HasWindow(identity));
                }
                if (protectionOwed) SettleExtent(tail.Command);
            }
        }

        //◆ Invariant:    This historical coordinate clips selection only. The live cut independently stops the hold.
        private ObservationTime TailDeadline(ObservationTime requested)
        {
            DeadlineCoordinates deadline = _state.Activation.Deadline;
            if (deadline == null || deadline.ClockDomain != requested.ClockDomain || deadline.Duration.Ticks <= 0
                || deadline.ArmedMonotonicTick > long.MaxValue - deadline.Duration.Ticks) return null;
            long end = deadline.ArmedMonotonicTick + deadline.Duration.Ticks;
            return end < requested.ReceiptTick
                ? new ObservationTime(requested.ClockDomain, false, 0L, end, Disposition.Unavailable,
                    default, default, requested.Shape, requested.Precision)
                : null;
        }

        private static bool IsWindow(WindowDecision extent)
        {
            return extent != null && extent.Kind == WindowDecisionKind.Window && extent.From != null
                && extent.To != null;
        }

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Use the rule's full extent and the pool's exact lendable membership. Promise before ending the
        //◆               extent.
        //◆ BoundInference:
        //◆   From:       An unresolved selection.
        //◆   Warrants:   Membership is empty and the full request is visibly missing. This shortage creates neither
        //◆               a replacement frame nor a separate gap.
        //◆ Invariant:    Promise the rule's full request. A later selection cannot erase a gap inside it, even
        //◆               when its first usable frame arrives later.
        private string PromiseWindow(CommandReference command, TriggerClass triggerClass, EvidenceObligation obligation,
            ObservationTime observed, WindowDecision extent, FrameAdmissionSnapshot mark, MonotonicCut cut,
            CancellationToken cancellation, ref bool appended, ref bool unknown,
            ObservationTime availableThrough = null, string tailShortfall = null, bool selectable = true)
        {
            if (!IsWindow(extent)) return "the window rule established no window for this boundary";
            bool shortened = availableThrough != null && availableThrough.ClockDomain == extent.To.ClockDomain
                && availableThrough.ReceiptTick < extent.To.ReceiptTick;
            WindowDecision available = shortened
                ? new WindowDecision(WindowDecisionKind.Window, extent.From, availableThrough, extent.Clamped) : extent;
            WindowFrames selected = selectable && (!shortened || available.To.ReceiptTick >= available.From.ReceiptTick)
                ? _frames.Select(available, mark, cut, cancellation) : null;
            bool borrowed = selected != null && selected.Standing == ProtectionStanding.Selected
                && !selected.Frames.IsDefault;
            var window = new WindowFact(WindowId(command, triggerClass), command, triggerClass, obligation,
                ProfileDigest(), extent.From, extent.To, extent.Clamped, observed,
                borrowed ? selected.Frames : ImmutableArray<FrameReference>.Empty,
                shortened ? TailMissing(selected, available, extent, tailShortfall) : Missing(selected, extent));
            //◆ Precondition: Before submitting a membership-bearing fact, own its exact original value and cut in the
            //◆               bounded pending state.
            //◆ Invariant:    Unknown custody is never evicted. If the new original cannot be owned, do not submit it.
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
                //◆ Invariant:    A declined pool promise keeps the original owed and its command extent standing, even
                //◆               when the Record append already landed.
                //◆ Duty:
                //◆   Actor:      Capture.
                //◆   Do:         Retry the same value and admit it to accepted membership only after the pool promises
                //◆               it.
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
            //◆ Duty:
            //◆   When:       This ask was withdrawn.
            //◆   Actor:      Capture.
            //◆   Do:         Keep the exact original and its own cut owed for a later ask, as for a busy slot. One
            //◆               withdrawn ask establishes no elapsed original cut and no settled loss.
            if (Withdrawn(wrote))
            {
                _state.CountOwedWindowUnwritten(window);
                unknown = true;
                return "this window's ask was withdrawn, so its original stays owed under its own cut";
            }
            if (!Unwritten(wrote))
            {
                unknown = true;
                return null;
            }
            //◆ Invariant:    One established refusal cannot settle a window while another submission may still land it.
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

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Borrow the nearest eligible frame at or before the observed ending from the command's own
        //◆               protected span, only when the pool establishes coverage at that ending. Otherwise request
        //◆               the existing bounded screenshot when eligible.
        //◆ BoundInference:
        //◆   From:       No eligible frame.
        //◆   Warrants:   Capture appends no still and invents no coordinate or separate event.
        private string PromiseStill(CommandReference command, ProtectionSpec protection,
            EvidenceObligation obligation, BoundaryPhase phase, ObservationTime observed, FrameAdmissionSnapshot mark, MonotonicCut cut,
            CancellationToken cancellation, ref bool appended, ref bool unknown, out VerificationStillNeed stillNeed,
            bool selectable)
        {
            stillNeed = null;
            if (protection.From == null || observed == null)
                return "this verification still has no comparable extent";
            var extent = new WindowDecision(WindowDecisionKind.Window, protection.From, observed, false);
            WindowFrames selected = selectable ? _frames.Select(extent, mark, cut, cancellation) : null;
            if (selectable && (selected == null || selected.Standing != ProtectionStanding.Selected
                || selected.Frames.IsDefault))
                return "frame selection for this verification still is unestablished";
            if (selected != null && selected.Frames.Length > 0 && EndingCovered(selected, observed))
            {
                FrameReference nearest = selected.Frames[selected.Frames.Length - 1];
                if (nearest.Represented != null && nearest.Represented.ReceiptTick >= protection.From.ReceiptTick)
                    return RecordPendingStill(new StillFact(StillId(command), command, obligation, nearest),
                        phase, cut, cancellation, ref appended, ref unknown);
            }
            if (OptionalSuccessYields(phase, obligation))
                return "an undecided execution-boundary window has priority over this optional success still";
            if (phase != BoundaryPhase.NotPerformed && !OwedStillUnder(StillId(command))
                && !AcceptedStill(StillId(command)))
                stillNeed = new VerificationStillNeed(command, obligation, phase, observed);
            return "no borrowable frame covers this verification still";
        }

        //◆ BoundInference:
        //◆   From:       True.
        //◆   Warrants:   The pool's declared missing extents leave the observed ending covered. Earlier lead-in loss
        //◆               does not disqualify an in-span still. Default or incomparable extents leave it unestablished.
        private static bool EndingCovered(WindowFrames selection, ObservationTime ending)
        {
            if (selection.Missing.IsDefault) return false;
            for (int i = 0; i < selection.Missing.Length; i++)
            {
                MissingExtent span = selection.Missing[i];
                if (span?.From == null || span.To == null || span.From.ClockDomain != ending.ClockDomain
                    || span.To.ClockDomain != ending.ClockDomain) return false;
                if (span.From.ReceiptTick <= ending.ReceiptTick && span.To.ReceiptTick >= ending.ReceiptTick)
                    return false;
            }
            return true;
        }

        public void CompleteVerificationStill(VerificationStillNeed need, VerificationStillImage image,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (need?.Command == null || need.Ending == null || !_state.Started || _state.Retired
                || _state.Activation.Binding.ExecutionId != need.Command.ExecutionId) return;
            string stillId = StillId(need.Command);
            if (AcceptedStill(stillId) || OwedStillUnder(stillId)) return;
            FrameReference frame = null;
            if (image?.Absence == null && image?.Session != null && image.Observed != null
                && image.Observed.ClockDomain == need.Ending.ClockDomain
                && image.Observed.ReceiptTick >= need.Ending.ReceiptTick && Live(cut, cancellation))
                frame = _protection.RetainVerificationImage(need.Command, image, cut, cancellation);
            if (frame != null)
            {
                bool appended = false;
                bool unknown = false;
                try
                {
                    RecordPendingStill(new StillFact(stillId, need.Command, need.Obligation, frame),
                        need.Phase, cut, cancellation, ref appended, ref unknown);
                }
                finally
                {
                    if (!AcceptedStill(stillId) && !OwedStillUnder(stillId))
                        _protection.ReleaseVerificationImage(frame, cut, cancellation);
                }
                return;
            }
            GapKind gap = image?.Absence ?? GapKind.Unknown;
            string reason = gap == GapKind.Missing ? "the verification screenshot was not answered in time"
                : gap == GapKind.Unavailable ? "the verification page was unavailable for its screenshot"
                : "the verification screenshot could not be established";
            _state.PendGap(new GapFact(LossIdentity(stillId), nameof(EvidenceSourceKind.VerificationStills),
                EvidenceSourceKind.VerificationStills, gap, reason, need.Command, null, null, need.Obligation,
                need.Ending));
        }

        private string RecordPendingStill(StillFact still, BoundaryPhase phase, MonotonicCut cut,
            CancellationToken cancellation, ref bool appended, ref bool unknown)
        {
            EvidenceObligation obligation = still.Obligation;
            ImmutableArray<FrameReference> frames = ImmutableArray.Create(still.Frame);
            string refusal = OptionalSuccessYields(phase, obligation)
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
            if (Withdrawn(wrote))
            {
                _state.CountOwedStillUnwritten(still);
                unknown = true;
                return "this verification still's ask was withdrawn, so its original stays owed under its own cut";
            }
            if (!Unwritten(wrote))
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

        private bool OptionalSuccessYields(BoundaryPhase phase, EvidenceObligation obligation)
        {
            return phase == BoundaryPhase.EndSucceeded && obligation.Requirement == EvidenceRequirement.Optional
                && _state.HasUndecidedBoundaryWindow();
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

        private static ImmutableArray<MissingExtent> TailMissing(WindowFrames selected, WindowDecision available,
            WindowDecision requested, string reason)
        {
            if (selected == null || selected.Standing != ProtectionStanding.Selected || selected.Missing.IsDefault)
                return ImmutableArray.Create(new MissingExtent(requested.From, requested.To, reason));
            var missing = new MissingExtent[selected.Missing.Length + 1];
            for (int i = 0; i < selected.Missing.Length; i++) missing[i] = selected.Missing[i];
            missing[missing.Length - 1] = new MissingExtent(available.To, requested.To, reason);
            return ImmutableArray.Create(missing);
        }

        //◆ Invariant:    Keep the pool's missing extents as stated. If selection was unresolved, report the whole
        //◆               request missing.
        private static ImmutableArray<MissingExtent> Missing(WindowFrames selected, WindowDecision window)
        {
            bool established = selected != null && selected.Standing == ProtectionStanding.Selected
                && !selected.Missing.IsDefault;
            if (!established)
                return ImmutableArray.Create(new MissingExtent(window.From, window.To,
                    "no frame of this window could be borrowed from a standing protected extent"));
            return selected.Missing;
        }

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Retry the original value under its own cut, using the current caller's cancellation token.
        //◆               Keep its position and payload while unknown.
        //◆ BoundInference:
        //◆   From:       All submissions positively refused before writing and the original cut elapsed.
        //◆   Warrants:   The item can settle as not appended and leave a loss for retirement. Withdrawal alone does
        //◆               not establish expiry. Flush retains the loss. Retirement appends it under its own live cut.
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
                        if (Unwritten(wrote))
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

        //◆ BoundInference:
        //◆   From:       OwedUnder.
        //◆   Warrants:   This exact identity remains unsettled. A full owed bound alone does not establish that.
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

        //◆ BoundInference:
        //◆   From:       OwesMembership.
        //◆   Warrants:   An owed window or still can still join closure membership. An uncertain sample remains owed
        //◆               without blocking closure membership.
        //◆ Invariant:    Every membership-bearing submission was reserved before Record, so the existing owed queues
        //◆               cover the unsettled set.
        private bool OwesMembership()
        {
            WindowFact window;
            MonotonicCut windowCut;
            StillFact still;
            MonotonicCut stillCut;
            return _state.PeekOwedWindow(0, out window, out windowCut)
                || _state.PeekOwedStill(0, out still, out stillCut);
        }

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Join frame delivery, pool custody and the resource series in order before reading final losses
        //◆               or closing.
        //◆ BoundInference:
        //◆   From:       An owed source stage.
        //◆   Warrants:   That owner can still act. Capture does not read or append its final loss or permit removal.
        private string JoinSources(ObservationTime frameDecisionObserved, MonotonicCut cut,
            CancellationToken cancellation, out FrameRetireAnswer frames, out SeriesStopAnswer series)
        {
            frames = null;
            series = null;
            if (_state.FramesStarted)
            {
                frames = RequestFrameStop(frameDecisionObserved);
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

        private FrameRetireAnswer RequestFrameStop(ObservationTime observed)
        {
            ObservationTime cutoff = _state.LatchFrameStop(observed);
            return _stream.RetireFrames(new RetireFramesRequest(_state.Activation.Binding, cutoff));
        }

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         After joined retirement, append each observed source summary and the series' final gap once.
        //◆ BoundInference:
        //◆   From:       An empty or missing summary set.
        //◆   Warrants:   Neither produces a gap append. Empty establishes none and missing establishes no summary.
        //◆ Invariant:    A window's own frame shortage stays in that window.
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

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Append retained loss gaps after membership settles. Skip the loss when its member landed, and
        //◆               keep an unlanded gap.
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

        private static bool NamesLoss(ImmutableArray<string> members, string loss)
        {
            for (int i = 0; i < members.Length; i++) if (LossIdentity(members[i]) == loss) return true;
            return false;
        }

        //◆ Invariant:    A retried retirement resubmits an unestablished gap and never appends an already accepted gap
        //◆               again.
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

        //◆ Invariant:    A refusal disclosure keeps the original valid source. An out-of-vocabulary source stays
        //◆               unestablished rather than being replaced.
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

        //◆ BoundInference:
        //◆   From:       Missing frame loss.
        //◆   Warrants:   Every contribution was counted and has a comparable observed source. The extent is their
        //◆               observed envelope.
        //◆ BoundInference:
        //◆   From:       Unknown frame loss.
        //◆   Warrants:   Source envelope or count was unestablished. An available source envelope is retained.
        //◆               Otherwise the report keeps any receipt bracket or says no extent was established.
        //◆ Invariant:    The gap identity comes from the loss stage and group so retirement retries the same gap.
        private static GapFact FrameLossGap(FrameLoss loss, EvidenceObligation obligation)
        {
            if (loss == null) return null;
            bool sourced = loss.SourceComplete && loss.FirstSource != null && loss.LastSource != null;
            bool counted = loss.CountComplete && loss.KnownCount > 0;
            MissingExtent extent = sourced
                ? new MissingExtent(loss.FirstSource, loss.LastSource,
                    "the observed envelope of this cause's lost frames, not an exact missing interval")
                : new MissingExtent(loss.FirstReceipt, loss.LastReceipt,
                    loss.FirstReceipt == null && loss.LastReceipt == null
                        ? "no source extent or receipt bracket was established for this cause"
                        : "the receipt bracket of this cause's reports; its source extent is unestablished");
            return new GapFact("gap-frames-" + loss.Stage + "-" + loss.Group,
                nameof(EvidenceSourceKind.BrowserFrames), EvidenceSourceKind.BrowserFrames,
                sourced && counted ? GapKind.Missing : GapKind.Unknown,
                "the " + loss.Stage + " stage reported " + loss.Reasons, null, null, extent, obligation,
                loss.LastReceipt ?? loss.FirstReceipt);
        }

        private const string LapsedUnwritten =
            "the original cut elapsed and every submission was established unwritten";

        //◆ Invariant:    A window loss keeps the full requested extent and distinguishes admission from Record append.
        private static GapFact WindowLossGap(WindowFact window, string answer, bool admission = false)
        {
            return new GapFact(LossIdentity(window.WindowId), nameof(EvidenceSourceKind.FailureVideo),
                EvidenceSourceKind.FailureVideo, GapKind.Missing,
                LossReason("this window", answer, admission), window.Command,
                window.WindowId, new MissingExtent(window.From, window.To,
                    "this window's whole requested extent, which no record holds"), window.Obligation, window.Mark);
        }

        //◆ Invariant:    A still loss uses its own named frame as extent and observation. It belongs to no window and
        //◆               has no separate boundary observation.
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

        private static string LossIdentity(string lostId)
        {
            return "gap-" + lostId;
        }

        private static string Answered(FactWriteAnswer wrote)
        {
            return wrote == null ? "no answer" : wrote.Status + "/" + wrote.Fault;
        }

        //◆ Invariant:    Forget the extent only after the pool positively ended it. Unresolved and declined endings
        //◆               leave the extent standing.
        //◆ BoundInference:
        //◆   From:       A declined ending.
        //◆   Warrants:   Capture still holds the extent and reports refusal. Release and discard remain unauthorized.
        private bool EndExtent(CommandReference command, string key, ProtectionStanding standing,
            ProtectionSpec protection)
        {
            if (protection == null) return true;
            ProtectionAnswer answer = _protection.EndProtection(command, standing);
            if (answer == null || answer.Standing != standing) return false;
            if (standing != ProtectionStanding.Unresolved) _state.DropProtection(key);
            return true;
        }

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         After the exact command's last owed append settles, claim its extent and end it as Selected if
        //◆               membership landed or Released otherwise.
        //◆ Invariant:    A competing ending claim or a declined end leaves the extent retained.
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

        private bool Accepted(CommandReference command)
        {
            string key = Key(command);
            ImmutableArray<WindowFact> windows = _state.Windows();
            for (int i = 0; i < windows.Length; i++) if (Key(windows[i].Command) == key) return true;
            return AcceptedStill(StillId(command));
        }

        private bool AcceptedStill(string stillId)
        {
            ImmutableArray<string> stills = _state.StillIds();
            for (int i = 0; i < stills.Length; i++) if (stills[i] == stillId) return true;
            return false;
        }

        //◆ BoundInference:
        //◆   From:       Protected from the pool's membership promise.
        //◆   Warrants:   The entire accepted membership is protected. Missing retained frames or owed removals refuse
        //◆               the whole promise.
        private bool Promised(ImmutableArray<FrameReference> frames)
        {
            ProtectionAnswer answer = _protection.MarkPromised(frames);
            return answer != null && answer.Standing == ProtectionStanding.Protected;
        }

        //◆ Invariant:    A frame-loss gap names the frozen failure-video obligation or verification stills, never an
        //◆               invented browser-frames obligation.
        private EvidenceObligation FrameObligation()
        {
            EvidenceObligation video = FirstOfSource(EvidenceSourceKind.FailureVideo);
            if (video != null) return video;
            return FirstOfSource(EvidenceSourceKind.VerificationStills);
        }

        //◆ Invariant:    Frame-source operation and attribution use the execution's frame-consuming obligations,
        //◆               regardless of a particular boundary's trigger.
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

        //◆ Invariant:    A scoped obligation matches only its own class. A per-run obligation matches only where the
        //◆               caller admits it.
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

        //◆ BoundInference:
        //◆   From:       A missing obligation array.
        //◆   Warrants:   This activation froze no terms. Missing obligations do not establish empty coverage.
        private ImmutableArray<EvidenceObligation> Obligations()
        {
            ActivationSnapshot activation = _state.Activation;
            if (activation == null || activation.Policy == null || activation.Policy.Terms == null)
                return default(ImmutableArray<EvidenceObligation>);
            return activation.Policy.Terms.Obligations;
        }

        //◆ Invariant:    Closure and command-window identities are deterministic from existing execution and command
        //◆               identities and the applicable class.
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

        //◆ Invariant:    Retirement reads this mark after the frame-delivery join, so the membership it freezes is
        //◆               final. A failure tail that comes due mid-run reads the live mark instead. No started frame
        //◆               source means zero admitted frames.
        private FrameAdmissionSnapshot ReadFrameAdmission()
        {
            if (!_state.FramesStarted) return new FrameAdmissionSnapshot(0L, false);
            return _stream.ReadAdmission(_state.Activation.Binding);
        }

        //◆ BoundInference:
        //◆   From:       Committed or Existing for the exact retry.
        //◆   Warrants:   The append landed durably. An unestablished reply cannot authorize a promise.
        private static bool Landed(FactWriteAnswer wrote)
        {
            if (wrote == null) return false;
            return wrote.Status == FactWriteStatus.Committed || wrote.Status == FactWriteStatus.Existing;
        }

        private static RecordFault Fault(FactWriteAnswer wrote)
        {
            return wrote == null ? RecordFault.Unestablished : wrote.Fault;
        }

        //◆ BoundInference:
        //◆   From:       A Busy refusal.
        //◆   Warrants:   The other Evidence operation held the slot and this call wrote nothing.
        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Keep the exact window or still owed and retry while its original cut runs.
        private static bool Contended(FactWriteAnswer wrote)
        {
            return wrote != null && wrote.Status == FactWriteStatus.Refused && Fault(wrote) == RecordFault.Busy;
        }

        //◆ BoundInference:
        //◆   From:       A Cancelled reply.
        //◆   Warrants:   This ask wrote nothing because its own token was withdrawn. The original value's cut has
        //◆               not been observed to end, so a later ask under that same cut can still establish the fact.
        //◆   LeavesOpen: Whether any later ask will reach the Record at all.
        private static bool Withdrawn(FactWriteAnswer wrote)
        {
            return wrote != null && wrote.Status == FactWriteStatus.Cancelled;
        }

        //◆ BoundInference:
        //◆   From:       An established unwritten reply.
        //◆   Warrants:   This submission wrote nothing. A landed, uncertain, unanswered or thrown submission cannot
        //◆               establish that result.
        private static bool Unwritten(FactWriteAnswer wrote)
        {
            if (wrote == null) return false;
            switch (wrote.Status)
            {
                case FactWriteStatus.Conflict:
                case FactWriteStatus.Refused:
                case FactWriteStatus.Unavailable:
                case FactWriteStatus.Expired:
                case FactWriteStatus.Cancelled:
                    return true;
                default:
                    return false;
            }
        }

        //◆ Invariant:    Elapsed wins over cancellation when both have ended.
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

        //◆ BoundInference:
        //◆   From:       Unended.
        //◆   Warrants:   The pool declined the end. Both owners retain the extent and deletion remains unauthorized.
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

        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Contain the two known operational storage exceptions as IoFailure degradation under REQ-047.
        //◆               Keep an unknown pending value and extent for exact retry.
        //◆ BoundInference:
        //◆   From:       Contained degradation.
        //◆   Warrants:   The original append outcome remains unknown. Caller defects, configuration defects and fatal
        //◆               conditions are outside this operational fault containment.
        private static CaptureAnswer Contained()
        {
            return new CaptureAnswer(CaptureStanding.Degraded, null, RecordFault.IoFailure,
                "a known operational storage failure of a received port was contained by this capture");
        }
    }
}
