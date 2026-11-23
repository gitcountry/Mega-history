//◆ Scope: Holds pending capture work, protection claims, gaps, uncertain samples and retirement state.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal sealed class CapturePending
    {
        //◆ Invariant:    The gate protects the representation. No collaborator call, clock read, Record or native
        //◆               submission occurs under it.
        private readonly object _gate = new object();
        private readonly List<string> _boundarySubmissions = new List<string>();
        private readonly List<WindowFact> _windows = new List<WindowFact>();
        private readonly List<string> _stillIds = new List<string>();
        private readonly List<string> _gapIds = new List<string>();
        //◆ Invariant:    A settled nonappend leaves its loss gap pending until the gap lands or the member lands after
        //◆               all.
        private readonly List<GapFact> _pendingGaps = new List<GapFact>();
        private GapFact _gapDisclosure;
        private string _disclosedGapIdentity;
        //◆ Invariant:    An owed row keeps its original fact and cut. Only its unknown-submission count can change
        //◆               under the gate.
        private readonly struct OwedItem<TFact>
        {
            internal OwedItem(TFact fact, MonotonicCut cut, int unknown)
            { Fact = fact; Cut = cut; Unknown = unknown; }
            internal TFact Fact { get; }
            internal MonotonicCut Cut { get; }
            internal int Unknown { get; }
        }
        //◆ Invariant:    Unknown appends and Busy command window or still appends retain one row per item. Retry uses
        //◆               the same fact and cut.
        //◆ BoundInference:
        //◆   From:       Zero unknown submissions.
        //◆   Warrants:   Every submission was positively refused before writing. Unanswered, uncertain, landed and
        //◆               thrown submissions prevent that conclusion.
        //◆ Invariant:    An owed command item retains its own protection. A boundary window holds no protection of its
        //◆               own.
        private readonly List<OwedItem<WindowFact>> _owedWindows = new List<OwedItem<WindowFact>>();
        private readonly List<OwedItem<StillFact>> _owedStills = new List<OwedItem<StillFact>>();
        //◆ BoundInference:
        //◆   From:       A retained extent.
        //◆   Warrants:   The command's ending uses the original rule-issued coordinates.
        //◆   LeavesOpen: Confirmation that the pool accepted the extent.
        private readonly struct HeldProtection
        {
            internal HeldProtection(string key, ProtectionSpec spec, bool accepted, FailureTailWindow tail = null)
            { Key = key; Spec = spec; Accepted = accepted; Tail = tail; }
            internal string Key { get; }
            internal ProtectionSpec Spec { get; }
            internal bool Accepted { get; }
            internal FailureTailWindow Tail { get; }
        }

        private readonly List<HeldProtection> _protections = new List<HeldProtection>();
        //◆ Invariant:    Only the caller that holds the ending claim can end that command's extent.
        private readonly List<string> _endingKeys = new List<string>();
        //◆ Invariant:    Uncertain sample custody keeps a single original value and cut.
        private ResourceSample _uncertainSample;
        private MonotonicCut _uncertainSampleCut;
        private bool _sampleHeld;
        private CaptureClosure _closure;
        private ActivationSnapshot _activation;
        private CaptureTerms _terms;
        private MonotonicCut _executionCut;
        private ObservationTime _sourceCutoff;
        private ObservationTime _frameCutoff;
        private int _owedBound;
        private bool _started;
        private bool _framesStarted;
        private bool _stopRequested;
        private bool _frameStopDeferred;
        private bool _frameStopLatched;
        private bool _retired;
        //◆ BoundInference:
        //◆   From:       Completed.
        //◆   Warrants:   The sources joined, all appends settled, and the frozen closure landed. Source retirement
        //◆               alone cannot establish completion.
        private bool _completed;

        //◆ Invariant:    The first Begin binds the activation, frozen terms and execution cut. A second Begin or one
        //◆               after retirement is refused.
        internal bool Begin(ActivationSnapshot activation, MonotonicCut executionCut)
        {
            lock (_gate)
            {
                if (_started || _retired) return false;
                _started = true;
                _activation = activation;
                _executionCut = executionCut;
                _terms = FrozenTerms(activation);
                int bound = _terms == null ? 0 : _terms.MaxOwedRecords;
                _owedBound = bound < 1 ? 1 : bound;
                return true;
            }
        }

        internal bool Started { get { lock (_gate) { return _started; } } }

        internal bool Retired { get { lock (_gate) { return _retired; } } }

        internal ActivationSnapshot Activation { get { lock (_gate) { return _activation; } } }

        //◆ BoundInference:
        //◆   From:       Null capture terms.
        //◆   Warrants:   The activation froze no terms, through unknown or deliberately absent coverage. This owner
        //◆               supplies no default cadence or bound.
        internal CaptureTerms Terms { get { lock (_gate) { return _terms; } } }

        internal MonotonicCut ExecutionCut { get { lock (_gate) { return _executionCut; } } }

        internal void MarkFramesStarted() { lock (_gate) { _framesStarted = true; } }

        internal bool FramesStarted { get { lock (_gate) { return _framesStarted; } } }

        internal bool StopRequested { get { lock (_gate) { return _stopRequested; } } }

        //◆ Invariant:    The first source cutoff stays fixed across later stop and retirement requests.
        internal ObservationTime LatchStop(ObservationTime sourceCutoff, bool permitFailureTail)
        {
            lock (_gate)
            {
                if (!_stopRequested)
                {
                    _stopRequested = true;
                    _sourceCutoff = sourceCutoff;
                    _frameStopDeferred = permitFailureTail && HasFutureFailureTail(sourceCutoff);
                }
                return _sourceCutoff;
            }
        }

        //◆ Invariant:    Only an actually deferred frame stop may move past the admission cutoff. Repeated stops
        //◆               and source joins all use the same frozen frame cutoff.
        internal ObservationTime LatchFrameStop(ObservationTime observed)
        {
            lock (_gate)
            {
                if (!_frameStopLatched)
                {
                    _frameStopLatched = true;
                    _frameCutoff = _frameStopDeferred ? observed ?? _sourceCutoff : _sourceCutoff;
                    _frameStopDeferred = false;
                }
                return _frameCutoff;
            }
        }

        internal ObservationTime SourceCutoff
        {
            get { lock (_gate) { return _frameStopLatched ? _frameCutoff : _sourceCutoff; } }
        }

        //◆ BoundInference:
        //◆   From:       This read returning true.
        //◆   Warrants:   The frame stop is latched with the returned cutoff, which may be unestablished.
        //◆               A source stop deferred for a failure tail does not establish a frame stop.
        internal bool TryReadFrameStop(out ObservationTime cutoff)
        {
            lock (_gate)
            {
                cutoff = _frameCutoff;
                return _frameStopLatched;
            }
        }

        internal bool FinishingFailureTail(ObservationTime observed)
        {
            lock (_gate) { return _frameStopDeferred && HasFutureFailureTail(observed); }
        }

        private bool HasFutureFailureTail(ObservationTime observed)
        {
            if (observed == null) return false;
            for (int i = 0; i < _protections.Count; i++)
            {
                ObservationTime end = _protections[i].Tail?.Extent.To;
                if (end != null && observed.ClockDomain == end.ClockDomain && observed.ReceiptTick < end.ReceiptTick)
                    return true;
            }
            return false;
        }

        internal bool TryMarkRetired()
        {
            lock (_gate)
            {
                if (_boundarySubmissions.Count != 0) return false;
                for (int i = 0; i < _protections.Count; i++)
                    if (_protections[i].Tail != null) return false;
                _retired = true;
                return true;
            }
        }

        //◆ BoundInference:
        //◆   From:       TryCloseBlockedAdmission returns true.
        //◆   Warrants:   No boundary submission and no command ending claim was acting, and fresh admission is now
        //◆               closed under this same gate. A tail no owner holds is inert by these facts alone, and every
        //◆               held tail, unsettled row and protection is left exactly as it stands.
        //◆   LeavesOpen: Whether any of those rows can ever settle.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Admit a held tail here, unlike TryMarkRetired.
        //◇   Because:    The caller of this gate may not materialize a tail, so requiring a settled one would hold
        //◇               the capture owed for the rest of the process.
        internal bool TryCloseBlockedAdmission()
        {
            lock (_gate)
            {
                if (_boundarySubmissions.Count != 0 || _endingKeys.Count != 0) return false;
                _retired = true;
                return true;
            }
        }

        //◆ Invariant:    The first submitter claims the identity before borrowing. A retry claims only its exact owed
        //◆               value.
        internal bool ClaimBoundarySubmission(string windowId, WindowFact retry)
        {
            lock (_gate)
            {
                int at = IndexOfOwedWindow(windowId);
                if (retry == null ? _retired : at < 0 || !ReferenceEquals(_owedWindows[at].Fact, retry))
                    return false;
                if (_boundarySubmissions.Contains(windowId)) return false;
                _boundarySubmissions.Add(windowId);
                return true;
            }
        }

        internal void ReleaseBoundarySubmission(string windowId)
        {
            lock (_gate) { _boundarySubmissions.Remove(windowId); }
        }

        //◆ Invariant:    An undecided boundary window takes precedence over new optional success evidence.
        internal bool HasUndecidedBoundaryWindow()
        {
            lock (_gate)
            {
                foreach (string windowId in _boundarySubmissions)
                    if (IndexOfOwedWindow(windowId) < 0 && IndexOfWindow(windowId) < 0) return true;
                return false;
            }
        }

        internal bool Completed { get { lock (_gate) { return _completed; } } }

        internal void MarkCompleted() { lock (_gate) { _completed = true; } }

        //◆ BoundInference:
        //◆   From:       CloseUnusedAdmission returns true.
        //◆   Warrants:   It observed no start and sealed future start admission under the same gate. An already
        //◆               started capture must retire through its ordinary path.
        internal bool CloseUnusedAdmission()
        {
            lock (_gate)
            {
                if (_started) return false;
                _retired = true;
                return true;
            }
        }

        //◆ Invariant:    The first extent is retained before asking the pool. A second extent for the command cannot
        //◆               replace it.
        internal bool RetainProtection(string key, ProtectionSpec protection)
        {
            lock (_gate)
            {
                if (IndexOfProtection(key) >= 0) return false;
                _protections.Add(new HeldProtection(key, protection, false));
                return true;
            }
        }

        internal void ConfirmProtection(string key, ProtectionSpec protection)
        {
            lock (_gate)
            {
                int at = IndexOfProtection(key);
                if (at >= 0 && ReferenceEquals(_protections[at].Spec, protection))
                    _protections[at] = new HeldProtection(key, protection, true);
            }
        }

        //◆ Invariant:    While the ending owner moves the physical extent, an execution-boundary snapshot cannot
        //◆               borrow either description as confirmed. The original stays owned for keyed settlement.
        internal bool BeginProtectionMove(string key, ProtectionSpec current)
        {
            lock (_gate)
            {
                int at = IndexOfProtection(key);
                if (at < 0 || !_endingKeys.Contains(key)) return false;
                HeldProtection held = _protections[at];
                if (!held.Accepted || !ReferenceEquals(held.Spec, current)) return false;
                _protections[at] = new HeldProtection(key, current, false);
                return true;
            }
        }

        internal void FinishProtectionMove(string key, ProtectionSpec current, ProtectionSpec confirmed)
        {
            lock (_gate)
            {
                int at = IndexOfProtection(key);
                if (at >= 0 && ReferenceEquals(_protections[at].Spec, current))
                    _protections[at] = new HeldProtection(key, confirmed, true);
            }
        }

        //◆ BoundInference:
        //◆   From:       ProtectionOf returns an extent.
        //◆   Warrants:   This owner retains the rule-issued extent for that command.
        //◆   LeavesOpen: Confirmation from the pool.
        internal ProtectionSpec ProtectionOf(string key)
        {
            lock (_gate)
            {
                int at = IndexOfProtection(key);
                return at < 0 ? null : _protections[at].Spec;
            }
        }

        //◆ BoundInference:
        //◆   From:       HeldProtections.
        //◆   Warrants:   A snapshot in retention order of extents already confirmed by the pool and still retained.
        internal ImmutableArray<ProtectionSpec> HeldProtections()
        {
            lock (_gate)
            {
                int count = 0;
                for (int i = 0; i < _protections.Count; i++)
                    if (_protections[i].Accepted) count++;
                if (count == 0) return ImmutableArray<ProtectionSpec>.Empty;
                var held = new ProtectionSpec[count];
                int next = 0;
                for (int i = 0; i < _protections.Count; i++)
                    if (_protections[i].Accepted) held[next++] = _protections[i].Spec;
                return ImmutableArray.Create(held);
            }
        }

        //◆ Invariant:    An extent owed for an unknown append stays retained. Only a positively ended extent is
        //◆               forgotten.
        internal void DropProtection(string key)
        {
            lock (_gate)
            {
                int at = IndexOfProtection(key);
                if (at < 0) return;
                _protections.RemoveAt(at);
            }
        }

        //◆ BoundInference:
        //◆   From:       ClaimEnding returns false.
        //◆   Warrants:   Another caller already holds the ending claim.
        internal bool ClaimEnding(string key)
        {
            lock (_gate)
            {
                int at = IndexOfProtection(key);
                if (_endingKeys.Contains(key) || (at >= 0 && _protections[at].Tail != null)) return false;
                _endingKeys.Add(key);
                return true;
            }
        }

        //◆ BoundInference:
        //◆   From:       ClaimSettle returns true.
        //◆   Warrants:   This caller alone may end the extent. No competing end or unsettled command window or still
        //◆               remains. False grants no ending authority.
        internal bool ClaimSettle(string key, CommandReference command)
        {
            lock (_gate)
            {
                int at = IndexOfProtection(key);
                if (_endingKeys.Contains(key) || at < 0 || _protections[at].Tail != null || OwesCommand(command))
                    return false;
                _endingKeys.Add(key);
                return true;
            }
        }

        internal void ReleaseEnding(string key)
        {
            lock (_gate) { _endingKeys.Remove(key); }
        }

        internal bool HoldFailureTail(string key, FailureTailWindow tail)
        {
            lock (_gate)
            {
                int at = IndexOfProtection(key);
                if (_stopRequested || _retired || at < 0 || !_endingKeys.Contains(key)) return false;
                HeldProtection held = _protections[at];
                if (!held.Accepted || held.Tail != null) return false;
                _protections[at] = new HeldProtection(key, held.Spec, true, tail);
                return true;
            }
        }

        internal FailureTailWindow ClaimReadyFailureTail(ObservationTime observed, bool retiring)
        {
            lock (_gate)
            {
                for (int i = 0; i < _protections.Count; i++)
                {
                    HeldProtection held = _protections[i];
                    if (held.Tail == null || _endingKeys.Contains(held.Key)) continue;
                    ObservationTime end = held.Tail.Extent.To;
                    if (!retiring && (observed == null || observed.ClockDomain != end.ClockDomain
                        || observed.ReceiptTick < end.ReceiptTick)) continue;
                    _endingKeys.Add(held.Key);
                    return held.Tail;
                }
                return null;
            }
        }

        internal void ReleaseFailureTail(string key, bool materialized)
        {
            lock (_gate)
            {
                int at = IndexOfProtection(key);
                if (materialized && at >= 0)
                {
                    HeldProtection held = _protections[at];
                    _protections[at] = new HeldProtection(key, held.Spec, held.Accepted);
                }
                _endingKeys.Remove(key);
            }
        }

        //◆ Invariant:    An accepted window identity joins the closure membership once.
        internal void RetainWindow(WindowFact window)
        {
            lock (_gate)
            {
                if (window == null || IndexOfWindow(window.WindowId) >= 0) return;
                _windows.Add(window);
            }
        }

        //◆ Duty:
        //◆   When:       HasWindow is true.
        //◆   Actor:      Capture caller.
        //◆   Do:         Use the accepted window and its membership without recomputing or resubmitting its identity.
        internal bool HasWindow(string windowId)
        {
            lock (_gate) { return IndexOfWindow(windowId) >= 0; }
        }

        internal void RetainStill(StillFact still)
        {
            lock (_gate)
            {
                if (still == null || IndexOfStill(still.StillId) >= 0) return;
                _stillIds.Add(still.StillId);
            }
        }

        internal void RetainGap(GapFact gap)
        {
            lock (_gate)
            {
                if (gap == null || IndexOfGap(gap.Identity) >= 0) return;
                _gapIds.Add(gap.Identity);
                int pending = IndexOfPendingGap(gap.Identity);
                if (pending >= 0) _pendingGaps.RemoveAt(pending);
            }
        }

        //◆ Invariant:    The first gap payload for an identity is retained until its append is established.
        internal GapFact PendGap(GapFact gap)
        {
            lock (_gate)
            {
                if (gap == null || IndexOfGap(gap.Identity) >= 0 || IndexOfGap(GapDisclosureIdentity(gap.Identity)) >= 0)
                    return null;
                int pending = IndexOfPendingGap(gap.Identity);
                if (pending >= 0) return _pendingGaps[pending];
                _pendingGaps.Add(gap);
                return gap;
            }
        }

        //◆ Invariant:    The capture gap-disclosure prefix is reserved apart from source and member gap identities.
        internal static string GapDisclosureIdentity(string original) { return "capture-gap-disclosure:" + original; }

        internal GapFact GapDisclosure { get { lock (_gate) { return _gapDisclosure; } } }

        internal void KeepGapDisclosure(string original, GapFact disclosure)
        {
            lock (_gate)
            {
                _disclosedGapIdentity = original;
                _gapDisclosure = disclosure;
            }
        }

        //◆ Invariant:    An accepted disclosure replaces the rejected gap in closure membership.
        internal void AcceptGapDisclosure()
        {
            lock (_gate)
            {
                _gapIds.Add(_gapDisclosure.Identity);
                int pending = IndexOfPendingGap(_disclosedGapIdentity);
                if (pending >= 0) _pendingGaps.RemoveAt(pending);
                _gapDisclosure = null;
                _disclosedGapIdentity = null;
            }
        }

        internal ImmutableArray<GapFact> PendingGaps()
        {
            lock (_gate)
            {
                if (_pendingGaps.Count == 0) return ImmutableArray<GapFact>.Empty;
                return ImmutableArray.Create(_pendingGaps.ToArray());
            }
        }

        //◆ BoundInference:
        //◆   From:       OwesCommand returns true.
        //◆   Warrants:   An unsettled window or still of this exact command still needs its extent kept.
        internal bool OwesCommand(CommandReference command)
        {
            lock (_gate)
            {
                for (int i = 0; i < _owedWindows.Count; i++)
                    if (SameCommand(_owedWindows[i].Fact.Command, command)) return true;
                for (int i = 0; i < _owedStills.Count; i++)
                    if (SameCommand(_owedStills[i].Fact.Command, command)) return true;
                return false;
            }
        }

        //◆ BoundInference:
        //◆   From:       MayAdmitSample returns true.
        //◆   Warrants:   Capture is running and has room in its frozen owed bound without displacing an owed required
        //◆               item.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep at least one owed slot in the frozen bound.
        //◇   Because:    The per-run resource series in O75 needs custody of its one uncertain sample.
        internal bool MayAdmitSample()
        {
            lock (_gate)
            {
                if (!_started || _retired) return false;
                int owed = _owedWindows.Count + _owedStills.Count + (_sampleHeld ? 1 : 0);
                return owed < _owedBound;
            }
        }

        //◆ Invariant:    The first uncertain sample and its original cut are retained unchanged for retry.
        internal bool FreezeUncertainSample(ResourceSample sample, MonotonicCut originalCut)
        {
            lock (_gate)
            {
                if (_sampleHeld || sample == null) return false;
                _sampleHeld = true;
                _uncertainSample = sample;
                _uncertainSampleCut = originalCut;
                return true;
            }
        }

        internal bool PeekUncertainSample(out ResourceSample sample, out MonotonicCut originalCut)
        {
            lock (_gate)
            {
                sample = _uncertainSample;
                originalCut = _uncertainSampleCut;
                return _sampleHeld;
            }
        }

        internal void SettleUncertainSample()
        {
            lock (_gate)
            {
                _sampleHeld = false;
                _uncertainSample = null;
                _uncertainSampleCut = default(MonotonicCut);
            }
        }

        //◆ BoundInference:
        //◆   From:       OweWindow returns false.
        //◆   Warrants:   This call retained no new row. The value was absent, already owed, or the bound was full.
        //◆   LeavesOpen: Whether any other submission settled the append.
        internal bool OweWindow(WindowFact window, MonotonicCut originalCut)
        {
            lock (_gate)
            {
                if (window == null || IndexOfOwedWindow(window.WindowId) >= 0) return false;
                if (!HasOwedSlot()) return false;
                _owedWindows.Add(new OwedItem<WindowFact>(window, originalCut, 1));
                return true;
            }
        }

        //◆ Invariant:    Owed windows retain their order and original cuts until they settle.
        internal bool PeekOwedWindow(int skip, out WindowFact window, out MonotonicCut originalCut)
        {
            lock (_gate)
            {
                window = null;
                originalCut = default(MonotonicCut);
                if (skip < 0 || skip >= _owedWindows.Count) return false;
                OwedItem<WindowFact> item = _owedWindows[skip];
                window = item.Fact;
                originalCut = item.Cut;
                return true;
            }
        }

        //◆ Duty:
        //◆   Actor:      Caller.
        //◆   Do:         Release the optional pool claim only after removing the exact original owed window.
        internal bool SettleOwedWindow(WindowFact window, bool requireUnwritten = false)
        {
            lock (_gate)
            {
                int at = IndexOfOwedWindow(window.WindowId);
                if (at < 0 || !ReferenceEquals(_owedWindows[at].Fact, window)) return false;
                if (requireUnwritten && _owedWindows[at].Unknown != 0) return false;
                _owedWindows.RemoveAt(at);
                return true;
            }
        }

        //◆ Invariant:    A retry counts before Record submission and only while its exact original is owed.
        internal bool TryCountOwedWindowSubmission(WindowFact window)
        {
            lock (_gate)
            {
                int at = IndexOfOwedWindow(window.WindowId);
                if (at < 0 || !ReferenceEquals(_owedWindows[at].Fact, window)) return false;
                OwedItem<WindowFact> item = _owedWindows[at];
                _owedWindows[at] = new OwedItem<WindowFact>(item.Fact, item.Cut, item.Unknown + 1);
                return true;
            }
        }

        internal void CountOwedWindowUnwritten(WindowFact window)
        {
            lock (_gate)
            {
                int at = IndexOfOwedWindow(window.WindowId);
                if (at >= 0 && ReferenceEquals(_owedWindows[at].Fact, window))
                {
                    OwedItem<WindowFact> item = _owedWindows[at];
                    _owedWindows[at] = new OwedItem<WindowFact>(item.Fact, item.Cut, item.Unknown - 1);
                }
            }
        }

        internal bool OweStill(StillFact still, MonotonicCut originalCut)
        {
            lock (_gate)
            {
                if (still == null || IndexOfOwedStill(still.StillId) >= 0) return false;
                if (!HasOwedSlot()) return false;
                _owedStills.Add(new OwedItem<StillFact>(still, originalCut, 1));
                return true;
            }
        }

        internal bool PeekOwedStill(int skip, out StillFact still, out MonotonicCut originalCut)
        {
            lock (_gate)
            {
                still = null;
                originalCut = default(MonotonicCut);
                if (skip < 0 || skip >= _owedStills.Count) return false;
                OwedItem<StillFact> item = _owedStills[skip];
                still = item.Fact;
                originalCut = item.Cut;
                return true;
            }
        }

        //◆ Duty:
        //◆   Actor:      Caller.
        //◆   Do:         Release the pool claim only after removing the exact original owed still.
        internal bool SettleOwedStill(StillFact still, bool requireUnwritten = false)
        {
            lock (_gate)
            {
                int at = IndexOfOwedStill(still.StillId);
                if (at < 0 || !ReferenceEquals(_owedStills[at].Fact, still)) return false;
                if (requireUnwritten && _owedStills[at].Unknown != 0) return false;
                _owedStills.RemoveAt(at);
                return true;
            }
        }

        internal bool TryCountOwedStillSubmission(StillFact still)
        {
            lock (_gate)
            {
                int at = IndexOfOwedStill(still.StillId);
                if (at < 0 || !ReferenceEquals(_owedStills[at].Fact, still)) return false;
                OwedItem<StillFact> item = _owedStills[at];
                _owedStills[at] = new OwedItem<StillFact>(item.Fact, item.Cut, item.Unknown + 1);
                return true;
            }
        }

        internal void CountOwedStillUnwritten(StillFact still)
        {
            lock (_gate)
            {
                int at = IndexOfOwedStill(still.StillId);
                if (at >= 0 && ReferenceEquals(_owedStills[at].Fact, still))
                {
                    OwedItem<StillFact> item = _owedStills[at];
                    _owedStills[at] = new OwedItem<StillFact>(item.Fact, item.Cut, item.Unknown - 1);
                }
            }
        }

        internal int OwedCount
        {
            get
            {
                lock (_gate)
                {
                    return _owedWindows.Count + _owedStills.Count + (_sampleHeld ? 1 : 0);
                }
            }
        }

        //◆ Invariant:    Every later retirement submission uses the original frozen closure value.
        internal void RetainClosure(CaptureClosure closure)
        {
            lock (_gate)
            {
                if (_closure == null) _closure = closure;
            }
        }

        internal CaptureClosure Closure { get { lock (_gate) { return _closure; } } }

        //◆ BoundInference:
        //◆   From:       Windows returns an empty array.
        //◆   Warrants:   No window was accepted. The membership is known and empty.
        internal ImmutableArray<WindowFact> Windows()
        {
            lock (_gate)
            {
                if (_windows.Count == 0) return ImmutableArray<WindowFact>.Empty;
                return ImmutableArray.Create(_windows.ToArray());
            }
        }

        internal ImmutableArray<string> WindowIds()
        {
            lock (_gate)
            {
                if (_windows.Count == 0) return ImmutableArray<string>.Empty;
                var ids = new string[_windows.Count];
                for (int i = 0; i < _windows.Count; i++) ids[i] = _windows[i].WindowId;
                return ImmutableArray.Create(ids);
            }
        }

        internal ImmutableArray<string> StillIds()
        {
            lock (_gate)
            {
                if (_stillIds.Count == 0) return ImmutableArray<string>.Empty;
                return ImmutableArray.Create(_stillIds.ToArray());
            }
        }

        internal ImmutableArray<string> GapIds()
        {
            lock (_gate)
            {
                if (_gapIds.Count == 0) return ImmutableArray<string>.Empty;
                return ImmutableArray.Create(_gapIds.ToArray());
            }
        }

        private bool HasOwedSlot()
        {
            return _owedWindows.Count + _owedStills.Count + (_sampleHeld ? 1 : 0) < _owedBound;
        }

        //◆ Invariant:    Only a Resolved activation supplies frozen capture terms. The state owner supplies no
        //◆               substitute terms.
        private static CaptureTerms FrozenTerms(ActivationSnapshot activation)
        {
            if (activation == null || activation.Policy == null) return null;
            if (activation.Policy.Kind != FrozenPolicyKind.Resolved || activation.Policy.Terms == null) return null;
            return activation.Policy.Terms.Capture;
        }

        private static bool SameCommand(CommandReference left, CommandReference right)
        {
            if (left == null || right == null) return false;
            return left.ExecutionId == right.ExecutionId && left.AdmissionId == right.AdmissionId;
        }

        private int IndexOfStill(string stillId)
        {
            for (int i = 0; i < _stillIds.Count; i++) if (_stillIds[i] == stillId) return i;
            return -1;
        }

        private int IndexOfGap(string identity)
        {
            for (int i = 0; i < _gapIds.Count; i++) if (_gapIds[i] == identity) return i;
            return -1;
        }

        private int IndexOfPendingGap(string identity)
        {
            for (int i = 0; i < _pendingGaps.Count; i++) if (_pendingGaps[i].Identity == identity) return i;
            return -1;
        }

        private int IndexOfProtection(string key)
        {
            for (int i = 0; i < _protections.Count; i++) if (_protections[i].Key == key) return i;
            return -1;
        }

        private int IndexOfWindow(string windowId)
        {
            for (int i = 0; i < _windows.Count; i++) if (_windows[i].WindowId == windowId) return i;
            return -1;
        }

        private int IndexOfOwedWindow(string windowId)
        {
            for (int i = 0; i < _owedWindows.Count; i++) if (_owedWindows[i].Fact.WindowId == windowId) return i;
            return -1;
        }

        private int IndexOfOwedStill(string stillId)
        {
            for (int i = 0; i < _owedStills.Count; i++) if (_owedStills[i].Fact.StillId == stillId) return i;
            return -1;
        }
    }
}
