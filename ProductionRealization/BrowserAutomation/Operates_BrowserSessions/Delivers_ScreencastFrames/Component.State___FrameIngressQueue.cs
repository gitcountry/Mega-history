//◆ Scope: Own frame selection, ingress custody and loss summaries.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    internal enum BindAnswer { Bound, AlreadyBound, OtherExecution, Closed }

    //◆ Invariant:    One gate guards two slots, one decode claim and fixed loss tallies. A claim is neither buffered,
    //◆               admitted nor lost until answered. One received clock reading per arrival or selection precedes the
    //◆               gate; only pure work runs under it.
    internal sealed class FrameIngressQueue
    {
        private readonly object _gate = new object();
        private readonly TimeProvider _time;
        private readonly Tally _provider = new Tally(FrameLossStage.Provider, FrameLossGroup.Ordinary);
        private readonly Tally _ingress = new Tally(FrameLossStage.Ingress, FrameLossGroup.Ordinary);
        private readonly Tally _cutoffLoss = new Tally(FrameLossStage.Ingress, FrameLossGroup.Cutoff);
        private ExecutionBinding _binding;
        private FrameBounds _bounds;
        private string _clockDomain;
        private ObservationTime _cutoff;
        private FrameEvent _candidate;
        //◆ Invariant:    A wait's earliest point follows candidate, claim and comparable admission custody. Keep only
        //◆               the last two comparable admissions; an older retroactive cutoff remains uncertain.
        private ObservationTime _candidateStart;
        private ObservationTime _claimStart;
        private ObservationTime _admittedPoint;
        private ObservationTime _previousAdmittedPoint;
        private ObservationTime _admittedStart;
        private QueuedFrame _selected;
        private long _lastSelection;
        private bool _selectedEver;
        //◆ Invariant:    The highest provider restart ordinal that has claimed a point. It only grows.
        private long _pointedRestart;
        private long _chargedPoints;
        private int _claims;
        private bool _active;
        private bool _closing;
        private bool _closed;
        private int _subscriptions;
        private int _callbacks;
        private ObservationTime _firstFrameActivity;
        private bool _frameActivityTimingUnknown;
        private long _admitted;
        private long _discarded;

        internal FrameIngressQueue(TimeProvider time)
        {
            if (time == null) throw new ArgumentNullException(nameof(time));
            _time = time;
        }

        //◆ Invariant:    Latch one binding until close. Compare ExecutionId ordinally without case, root and activation
        //◆               exactly. Later Bind changes nothing.
        internal BindAnswer Bind(ExecutionBinding binding, FrameBounds bounds, string clockDomain)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (bounds == null) throw new ArgumentNullException(nameof(bounds));
            lock (_gate)
            {
                if (_closing) return BindAnswer.Closed;
                if (_binding != null) return Same(_binding, binding) ? BindAnswer.AlreadyBound : BindAnswer.OtherExecution;
                _binding = binding;
                _bounds = bounds;
                _clockDomain = clockDomain;
                return BindAnswer.Bound;
            }
        }

        internal void Activate()
        {
            lock (_gate)
            {
                if (_binding != null) _active = true;
            }
        }

        //◆ Invariant:    Closing is Retired before any other read decision. An existing foreign binding is distinct
        //◆               from an inactive local configuration.
        internal FrameSubscriptionReading Reading(string executionId)
        {
            lock (_gate)
            {
                if (_closing) return new FrameSubscriptionReading(FrameSubscriptionStatus.Retired, null);
                if (_binding == null) return new FrameSubscriptionReading(FrameSubscriptionStatus.NotConfigured, null);
                if (!SameExecution(_binding.ExecutionId, executionId)) return new FrameSubscriptionReading(FrameSubscriptionStatus.OtherExecution, null);
                if (!_active) return new FrameSubscriptionReading(FrameSubscriptionStatus.NotConfigured, null);
                return new FrameSubscriptionReading(FrameSubscriptionStatus.Active, _bounds);
            }
        }

        //◆ Invariant:    Emit nonempty summaries in Provider Ordinary, Ingress Ordinary, Ingress Cutoff order. Closing
        //◆               the queue freezes them.
        internal ImmutableArray<FrameLoss> Losses()
        {
            lock (_gate)
            {
                int count = (_provider.Any ? 1 : 0) + (_ingress.Any ? 1 : 0) + (_cutoffLoss.Any ? 1 : 0);
                var losses = new FrameLoss[count];
                int next = 0;
                if (_provider.Any) losses[next++] = _provider.Summary();
                if (_ingress.Any) losses[next++] = _ingress.Summary();
                if (_cutoffLoss.Any) losses[next++] = _cutoffLoss.Summary();
                return ImmutableArray.Create(losses);
            }
        }

        internal FrameAdmissionSnapshot AdmissionFor(ExecutionBinding binding)
        {
            lock (_gate)
            {
                if (_binding == null || !Same(_binding, binding)) return new FrameAdmissionSnapshot(0L, false);
                return new FrameAdmissionSnapshot(_admitted,
                    !_closed && (_callbacks != 0 || _candidate != null || _claims != 0));
            }
        }

        internal bool TryReadFirstFrameActivity(ExecutionBinding binding, out ObservationTime first)
        {
            lock (_gate)
            {
                first = null;
                if (_binding == null || !_active || !Same(_binding, binding) || _frameActivityTimingUnknown)
                    return false;
                first = _firstFrameActivity;
                return true;
            }
        }

        internal bool BeginSubscription()
        {
            lock (_gate)
            {
                if (_closing || _closed) return false;
                _subscriptions++;
                return true;
            }
        }

        //◆ Invariant:    An unmatched End changes nothing and cannot make the count negative or seal early.
        internal bool EndSubscription()
        {
            lock (_gate)
            {
                if (_subscriptions == 0) return false;
                _subscriptions--;
                return true;
            }
        }

        internal int SubscriptionsActing { get { lock (_gate) return _subscriptions; } }

        //◆ Invariant:    Foreign bound closure changes nothing. First cutoff judges later arrivals, waiting work and
        //◆               the last comparable admissions; it cannot lower the admitted mark.
        internal bool BeginClosing(ExecutionBinding binding, ObservationTime cutoff)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (cutoff == null) throw new ArgumentNullException(nameof(cutoff));
            lock (_gate)
            {
                if (_binding != null && !Same(_binding, binding)) return false;
                if (_closing) return true;
                _closing = true;
                _cutoff = cutoff;
                if (_candidate != null && !JudgeWaitAtCutoff(_candidate, _candidateStart))
                {
                    _candidate = null;
                    _candidateStart = null;
                    _discarded++;
                }
                if (_admittedPoint != null && Order(_admittedPoint, cutoff) != OccurrenceOrder.Before)
                {
                    if (_previousAdmittedPoint != null
                        && Order(_previousAdmittedPoint, cutoff) != OccurrenceOrder.Before)
                        _cutoffLoss.AddUncertainty();
                    else DiscloseDisplacedWait(_admittedStart, _admittedPoint);
                }
                return true;
            }
        }

        internal void EnterCallback() { lock (_gate) _callbacks++; }

        internal bool ExitCallback()
        {
            lock (_gate)
            {
                if (_callbacks == 0) return false;
                _callbacks--;
                return true;
            }
        }

        internal int CallbacksActing { get { lock (_gate) return _callbacks; } }

        internal int ClaimsActing { get { lock (_gate) return _claims; } }

        internal bool CandidateWaiting { get { lock (_gate) return _candidate != null; } }

        internal IngressAnswer TryEnqueue(FrameEvent frame)
        {
            if (frame == null) throw new ArgumentNullException(nameof(frame));
            long now = _time.GetTimestamp();
            lock (_gate)
            {
                if (_binding == null || !_active || !SameExecution(_binding.ExecutionId, frame.ExecutionId)) return Discard(IngressAnswer.NotStarted);
                if (_closed) return Discard(IngressAnswer.Closed);
                if (frame.Kind != FrameEventKind.Frame && frame.Kind != FrameEventKind.HeldFrame && frame.Kind != FrameEventKind.Degradation) return Discard(IngressAnswer.Invalid);
                bool degradation = frame.Kind == FrameEventKind.Degradation;
                if (_closing)
                {
                    if (degradation)
                    {
                        if (WhollyTrailing(frame.Loss, _cutoff)) return Discard(IngressAnswer.Closed);
                    }
                    else if (!Eligible(frame, _cutoff)) return Discard(IngressAnswer.Closed);
                }
                NoteFrameActivity(frame);
                if (degradation)
                {
                    _provider.AddReport(frame.Loss, frame.Source, frame.DegradationStage);
                    return IngressAnswer.Accepted;
                }
                ObservationTime represented = Represented(frame.Source);
                long bytes = EncodedFrameSample.DecodedByteCountAtMost(frame.Encoded);
                if (bytes <= 0)
                {
                    _ingress.AddSample(FrameLossReason.None, represented);
                    return Discard(IngressAnswer.Invalid);
                }
                if (bytes > _bounds.MaxBytes)
                {
                    _ingress.AddSample(FrameLossReason.Oversize, represented);
                    return Discard(IngressAnswer.Oversize);
                }
                if (Behind(represented, _admittedPoint))
                {
                    _ingress.AddSample(FrameLossReason.Full, represented);
                    return Discard(IngressAnswer.Full);
                }
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Keep a same-session candidate from a higher restart ordinal or later receipt.
                //◇               Answer Buffered for the sampled-out arrival and charge overdue cadence exactly as a
                //◇               normal supersede.
                //◇   Because:    A late older callback must not replace that candidate or take its cadence point.
                if (_candidate != null && SameSession(_candidate.Session, frame.Session)
                    && (frame.Restart < _candidate.Restart || Behind(represented, Represented(_candidate.Source))))
                {
                    _candidateStart = Earliest(_candidateStart, represented);
                    ChargeOverdue(now);
                    _discarded++;
                    return IngressAnswer.Buffered;
                }
                if (_candidate != null) Supersede(frame, now);
                else _candidateStart = represented;
                _candidate = frame;
                return IngressAnswer.Buffered;
            }
        }

        //◆ Invariant:    Observe activity before admission or decoding. A comparable loss already reported to
        //◆               ingress can move the first point earlier. Unknown timing withholds the bound.
        private void NoteFrameActivity(FrameEvent frame)
        {
            if (_frameActivityTimingUnknown) return;
            ObservationTime point = frame.Source;
            if (frame.Kind == FrameEventKind.Degradation)
            {
                FrameLoss loss = frame.Loss;
                ObservationTime start = loss == null ? null : loss.FirstSource;
                if (point == null || start == null || !loss.SourceComplete || start.ClockDomain != point.ClockDomain)
                    point = null;
                else if (start.ReceiptTick < point.ReceiptTick)
                    point = start;
            }
            if (point == null || string.IsNullOrEmpty(point.ClockDomain)
                || (_firstFrameActivity != null && point.ClockDomain != _firstFrameActivity.ClockDomain))
                _frameActivityTimingUnknown = true;
            else if (_firstFrameActivity == null || point.ReceiptTick < _firstFrameActivity.ReceiptTick)
                _firstFrameActivity = point;
        }

        //◆ Invariant:    Claiming spends one cadence point before decode and retains custody until Admit. An occupied
        //◆               selected slot needs a wake, not a clock wait. Unselected and superseded candidates are never
        //◆               decoded.
        internal bool TryClaimDue(out FrameEvent candidate, out TimeSpan untilDue)
        {
            long now = _time.GetTimestamp();
            lock (_gate)
            {
                candidate = null;
                untilDue = TimeSpan.Zero;
                if (_candidate == null || _selected != null || _claims != 0) return false;
                TimeSpan left = Remaining(now);
                if (left > TimeSpan.Zero)
                {
                    untilDue = left;
                    return false;
                }
                candidate = _candidate;
                _claimStart = _candidateStart;
                _candidate = null;
                _candidateStart = null;
                _claims++;
                _lastSelection = now;
                if (candidate.Restart > _pointedRestart) _pointedRestart = candidate.Restart;
                _selectedEver = true;
                _chargedPoints = 0;
                return true;
            }
        }

        //◆ Invariant:    Every Admit releases its claim, including refusal. Apply the IFrameIngress classification at
        //◆               the represented point.
        internal IngressAnswer Admit(FrameEvent candidate, DecodedFrameSample sample)
        {
            if (candidate == null) throw new ArgumentNullException(nameof(candidate));
            lock (_gate)
            {
                if (_claims > 0) _claims--;
                ObservationTime start = _claimStart;
                _claimStart = null;
                if (_closing && !JudgeWaitAtCutoff(candidate, start)) return Discard(IngressAnswer.Closed);
                ObservationTime represented = Represented(candidate.Source);
                if (Behind(represented, _admittedPoint))
                {
                    _ingress.AddSample(FrameLossReason.Full, start, represented);
                    return Discard(IngressAnswer.Full);
                }
                if (sample == null || sample.Image.IsDefault || sample.Image.Length == 0 || sample.Width <= 0 || sample.Height <= 0)
                {
                    _ingress.AddSample(FrameLossReason.None, start, represented);
                    return Discard(IngressAnswer.Invalid);
                }
                if (BeyondBounds(sample, _bounds))
                {
                    _ingress.AddSample(FrameLossReason.Oversize, start, represented);
                    return Discard(IngressAnswer.Oversize);
                }
                if (_selected != null)
                {
                    _ingress.AddSample(FrameLossReason.Full, start, represented);
                    return Discard(IngressAnswer.Full);
                }
                _admitted++;
                _selected = new QueuedFrame(candidate, sample, _admitted);
                if (Comparable(represented))
                {
                    _previousAdmittedPoint = _admittedPoint;
                    _admittedPoint = represented;
                    _admittedStart = start;
                }
                if (_candidate != null && Behind(Represented(_candidate.Source), _admittedPoint))
                {
                    _ingress.AddSample(FrameLossReason.Full, _candidateStart, Represented(_candidate.Source));
                    _candidate = null;
                    _candidateStart = null;
                    _discarded++;
                }
                return IngressAnswer.Accepted;
            }
        }

        internal bool TryTake(out QueuedFrame frame)
        {
            lock (_gate)
            {
                frame = _selected;
                _selected = null;
                return frame != null;
            }
        }

        //◆ Invariant:    Seal only after the cutoff latch, zero reservations and callbacks, no waiting candidate and no
        //◆               acting claim. Already selected work still drains.
        internal bool Close()
        {
            lock (_gate)
            {
                if (_closed || !_closing || _subscriptions != 0 || _callbacks != 0 || _candidate != null || _claims != 0) return false;
                _closed = true;
                return true;
            }
        }

        internal bool IsClosed { get { lock (_gate) return _closed; } }

        internal long Discarded { get { lock (_gate) return _discarded; } }

        //◆ Invariant:    A waiting frame with a higher ordinal than any that has claimed a point is due at once; the
        //◆               cadence then runs from its claim.
        private TimeSpan Remaining(long now)
        {
            if (_closing || !_selectedEver || _candidate.Restart > _pointedRestart) return TimeSpan.Zero;
            TimeSpan since = _time.GetElapsedTime(_lastSelection, now);
            return since >= _bounds.Cadence ? TimeSpan.Zero : _bounds.Cadence - since;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Charge only a superseded missed cadence point.
        //◇   Because:    A late claim can still serve its pending point; this bounds loss to observed samples instead
        //◇               of repaints or elapsed intervals without samples.
        private void Supersede(FrameEvent arriving, long now)
        {
            ObservationTime arrivingPoint = Represented(arriving.Source);
            if (!SameSession(_candidate.Session, arriving.Session))
            {
                _ingress.AddSample(FrameLossReason.Full, _candidateStart, Represented(_candidate.Source));
                _candidateStart = arrivingPoint;
            }
            else
            {
                ChargeOverdue(now);
                _candidateStart = Earliest(_candidateStart, arrivingPoint);
            }
            _discarded++;
        }

        //◆ Invariant:    A mixed or unknown wait keeps no comparable start. Later arrivals cannot make it known again.
        private static ObservationTime Earliest(ObservationTime first, ObservationTime next)
        {
            if (first == null || next == null || string.IsNullOrEmpty(first.ClockDomain)
                || first.ClockDomain != next.ClockDomain) return null;
            return first.ReceiptTick <= next.ReceiptTick ? first : next;
        }

        private bool Comparable(ObservationTime point)
        {
            if (point == null || string.IsNullOrEmpty(point.ClockDomain)) return false;
            string domain = string.IsNullOrEmpty(_clockDomain) ? _admittedPoint?.ClockDomain : _clockDomain;
            return string.IsNullOrEmpty(domain) || point.ClockDomain == domain;
        }

        //◆ Invariant:    Raw receipt ticks order admissions in the bound domain, or the first admitted known domain.
        private bool Behind(ObservationTime point, ObservationTime frontier)
        {
            return Comparable(point) && Comparable(frontier) && point.ClockDomain == frontier.ClockDomain
                && point.ReceiptTick < frontier.ReceiptTick;
        }

        //◆ Duty:
        //◆   Actor:      Ingress
        //◆   Do:         Judge the head once. Keep an eligible wait, otherwise record its cutoff loss or uncertainty.
        private bool JudgeWaitAtCutoff(FrameEvent head, ObservationTime start)
        {
            ObservationTime point = Represented(head.Source);
            OccurrenceOrder order = Order(point, _cutoff);
            if (order == OccurrenceOrder.Before) return true;
            if (order == OccurrenceOrder.Unordered)
                _cutoffLoss.AddSample(FrameLossReason.UnorderedCutoff, start, point);
            else DiscloseDisplacedWait(start, point);
            return false;
        }

        //◆ BoundInference:
        //◆   From:       A wait's head cannot represent its final eligible sample at the cutoff.
        //◆   Warrants:   One failed final selection, with an envelope ending at the cutoff, not a sampled-out count.
        private void DiscloseDisplacedWait(ObservationTime start, ObservationTime head)
        {
            if (start == head || (start != null && head != null && start.ClockDomain == head.ClockDomain
                && start.ReceiptTick == head.ReceiptTick)) return;
            OccurrenceOrder order = Order(start, _cutoff);
            if (order == OccurrenceOrder.Unordered || Order(head, _cutoff) == OccurrenceOrder.Unordered)
                _cutoffLoss.AddSample(FrameLossReason.UnorderedCutoff, start);
            else if (order == OccurrenceOrder.Before)
                _ingress.AddSample(FrameLossReason.Full, start, Represented(_cutoff));
        }

        //◆ Invariant:    Charge a same-session cadence point the pending claim cannot serve once, at the waiting
        //◆               candidate's represented point. Closing bounds elapsed cadence by the actual cutoff only in
        //◆               the associated producing domain. Unestablished accounting adds uncertainty without claiming
        //◆               that the still-eligible candidate was lost or changing an established ordinary charge.
        private void ChargeOverdue(long now)
        {
            long missing = OverdueCadencePoints(now) - 1;
            if (missing <= _chargedPoints) return;
            if (_closing)
            {
                if (string.IsNullOrEmpty(_clockDomain) || _cutoff == null
                    || !string.Equals(_clockDomain, _cutoff.ClockDomain))
                {
                    _cutoffLoss.AddUncertainty();
                    return;
                }
                try
                {
                    long frequency = _time.TimestampFrequency;
                    long previous = ObservedDuration.ToPersistedUnits(_lastSelection, frequency);
                    long through = Math.Min(ObservedDuration.ToPersistedUnits(now, frequency), _cutoff.ReceiptTick);
                    if (through <= previous) return;
                    missing = checked(through - previous) / _bounds.Cadence.Ticks - 1;
                }
                catch (OverflowException)
                {
                    _cutoffLoss.AddUncertainty();
                    return;
                }
            }
            if (missing > _chargedPoints)
            {
                _chargedPoints = missing;
                _ingress.AddSample(FrameLossReason.Full, Represented(_candidate.Source));
            }
        }

        //◆ Invariant:    Compute elapsed cadences from the received clock, without a provider timestamp. Before the
        //◆               first claim or whole cadence there is no missed point.
        private long OverdueCadencePoints(long now)
        {
            if (!_selectedEver) return 0;
            long cadence = _bounds.Cadence.Ticks;
            if (cadence <= 0) return 0;
            return _time.GetElapsedTime(_lastSelection, now).Ticks / cadence;
        }

        private IngressAnswer Discard(IngressAnswer answer)
        {
            _discarded++;
            return answer;
        }

        private bool Eligible(FrameEvent sample, ObservationTime cutoff)
        {
            ObservationTime represented = Represented(sample.Source);
            OccurrenceOrder order = Order(represented, cutoff);
            if (order == OccurrenceOrder.Unordered) _cutoffLoss.AddSample(FrameLossReason.UnorderedCutoff, represented);
            return order == OccurrenceOrder.Before;
        }

        private static bool Same(ExecutionBinding bound, ExecutionBinding other)
        {
            if (other == null) return false;
            string boundRoot = bound.Root == null ? null : bound.Root.Identity;
            string otherRoot = other.Root == null ? null : other.Root.Identity;
            return string.Equals(boundRoot, otherRoot) && SameExecution(bound.ExecutionId, other.ExecutionId) && string.Equals(bound.ActivationId, other.ActivationId);
        }

        private static bool SameExecution(string bound, string other)
        {
            return string.Equals(bound, other, StringComparison.OrdinalIgnoreCase);
        }

        //◆ Invariant:    Unknown session identities never establish equal session.
        private static bool SameSession(SessionRef sampled, SessionRef arriving)
        {
            if (sampled == null || arriving == null) return false;
            return sampled.Occurrence == arriving.Occurrence && string.Equals(sampled.SessionId, arriving.SessionId)
                && SameExecution(sampled.ExecutionId, arriving.ExecutionId);
        }

        private static bool BeyondBounds(DecodedFrameSample sample, FrameBounds bounds)
        {
            return sample.Image.Length > bounds.MaxBytes || sample.Width > bounds.MaxWidth || sample.Height > bounds.MaxHeight;
        }

        private static ObservationTime Represented(ObservationTime source)
        {
            if (source == null) return null;
            return new ObservationTime(source.ClockDomain, true, source.ReceiptTick, source.ReceiptTick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, source.Precision);
        }

        private static OccurrenceOrder Order(ObservationTime represented, ObservationTime cutoff)
        {
            if (represented == null) return OccurrenceOrder.Unordered;
            return ObservedOrder.Compare(represented, cutoff);
        }

        private static bool WhollyTrailing(FrameLoss loss, ObservationTime cutoff)
        {
            if (loss == null || !loss.SourceComplete || loss.FirstSource == null || loss.LastSource == null) return false;
            return ObservedOrder.Compare(loss.FirstSource, cutoff) == OccurrenceOrder.After
                && ObservedOrder.Compare(loss.LastSource, cutoff) == OccurrenceOrder.After;
        }

        //◆ Invariant:    Merge source envelopes only within a known comparable domain. An unknown contribution clears
        //◆               SourceComplete. Merge receipts independently by local tick; a provider report uses its
        //◆               receipts or notification, never the notification as source.
        private sealed class Tally
        {
            private readonly FrameLossStage _stage;
            private readonly FrameLossGroup _group;
            private FrameLossReason _reasons;
            private long _knownCount;
            private bool _countComplete = true;
            private long _reports;
            private long _unknownCountReports;
            private long _knownSourceCount;
            private bool _sourceComplete = true;
            private ObservationTime _firstSource;
            private ObservationTime _lastSource;
            private ObservationTime _firstReceipt;
            private ObservationTime _lastReceipt;
            private long _omittedStageBytes;
            private bool _any;

            internal Tally(FrameLossStage stage, FrameLossGroup group)
            {
                _stage = stage;
                _group = group;
            }

            internal bool Any { get { return _any; } }

            internal void AddSample(FrameLossReason reason, ObservationTime represented)
            {
                AddSample(reason, represented, represented);
            }

            internal void AddSample(FrameLossReason reason, ObservationTime first, ObservationTime last)
            {
                _any = true;
                _reasons |= reason;
                _knownCount = Add(_knownCount, 1);
                _reports = Add(_reports, 1);
                if (Known(first) && Known(last) && first.ClockDomain == last.ClockDomain)
                    _knownSourceCount = Add(_knownSourceCount, 1);
                WidenSource(first, last);
                WidenReceipt(first, last);
            }

            //◆ Invariant: Unknown accounting supplies neither a counted lost frame nor an invented source point.
            internal void AddUncertainty()
            {
                _any = true;
                _reasons |= FrameLossReason.UnorderedCutoff;
                _countComplete = false;
                _sourceComplete = false;
                _reports = Add(_reports, 1);
                _unknownCountReports = Add(_unknownCountReports, 1);
            }

            internal void AddReport(FrameLoss loss, ObservationTime notification, string stage)
            {
                _any = true;
                _reasons |= FrameLossReason.Provider;
                _omittedStageBytes = Sum(_omittedStageBytes, Utf8Bytes(stage));
                if (loss == null)
                {
                    _countComplete = false;
                    _sourceComplete = false;
                    _reports = Add(_reports, 1);
                    _unknownCountReports = Add(_unknownCountReports, 1);
                    WidenReceipt(notification, notification);
                    return;
                }
                _reasons |= loss.Reasons;
                if (loss.KnownCount < 0) _countComplete = false;
                else _knownCount = Add(_knownCount, loss.KnownCount);
                if (!loss.CountComplete) _countComplete = false;
                _reports = Add(_reports, loss.Reports < 1 ? 1 : loss.Reports);
                if (loss.UnknownCountReports > 0) _unknownCountReports = Add(_unknownCountReports, loss.UnknownCountReports);
                if (loss.KnownSourceCount > 0) _knownSourceCount = Add(_knownSourceCount, loss.KnownSourceCount);
                if (!loss.SourceComplete) _sourceComplete = false;
                if (loss.FirstSource != null || loss.LastSource != null) WidenSource(loss.FirstSource, loss.LastSource);
                WidenReceipt(loss.FirstReceipt ?? notification, loss.LastReceipt ?? notification);
                if (loss.OmittedStageBytes > 0) _omittedStageBytes = Sum(_omittedStageBytes, loss.OmittedStageBytes);
            }

            internal FrameLoss Summary()
            {
                return new FrameLoss(_stage, _group, _reasons, _knownCount, _countComplete, _reports, _unknownCountReports, _knownSourceCount,
                    _sourceComplete, _firstSource, _lastSource, _firstReceipt, _lastReceipt, _omittedStageBytes);
            }

            private void WidenSource(ObservationTime first, ObservationTime last)
            {
                if (!Known(first) || !Known(last) || !string.Equals(first.ClockDomain, last.ClockDomain))
                {
                    _sourceComplete = false;
                    return;
                }
                if (_firstSource == null)
                {
                    _firstSource = first;
                    _lastSource = last;
                    return;
                }
                if (!string.Equals(_firstSource.ClockDomain, first.ClockDomain))
                {
                    _sourceComplete = false;
                    return;
                }
                if (first.SourceTick < _firstSource.SourceTick) _firstSource = first;
                if (last.SourceTick > _lastSource.SourceTick) _lastSource = last;
            }

            private void WidenReceipt(ObservationTime first, ObservationTime last)
            {
                if (first == null || last == null || string.IsNullOrEmpty(first.ClockDomain) || !string.Equals(first.ClockDomain, last.ClockDomain)) return;
                if (_firstReceipt == null)
                {
                    _firstReceipt = first;
                    _lastReceipt = last;
                    return;
                }
                if (!string.Equals(_firstReceipt.ClockDomain, first.ClockDomain)) return;
                if (first.ReceiptTick < _firstReceipt.ReceiptTick) _firstReceipt = first;
                if (last.ReceiptTick > _lastReceipt.ReceiptTick) _lastReceipt = last;
            }

            private static bool Known(ObservationTime time)
            {
                return time != null && time.SourceKnown && !string.IsNullOrEmpty(time.ClockDomain);
            }

            private long Add(long total, long more)
            {
                if (more > long.MaxValue - total)
                {
                    _countComplete = false;
                    return long.MaxValue;
                }
                return total + more;
            }

            private static long Sum(long total, long more)
            {
                return more > long.MaxValue - total ? long.MaxValue : total + more;
            }

            //◇ CiteReliedOnFact:
            //◇   Source:     UTF-8 encoder
            //◇   Fact:       A lone surrogate contributes its three-byte replacement to omitted stage text.
            private static long Utf8Bytes(string text)
            {
                if (text == null) return 0;
                long bytes = 0;
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (c < 0x80) bytes += 1;
                    else if (c < 0x800) bytes += 2;
                    else if (c >= 0xD800 && c <= 0xDBFF && i + 1 < text.Length && text[i + 1] >= 0xDC00 && text[i + 1] <= 0xDFFF)
                    {
                        bytes += 4;
                        i++;
                    }
                    else bytes += 3;
                }
                return bytes;
            }
        }
    }
}
