//◆ Owns the two frame slots, the cadence selection schedule, ingress custody and loss summaries.
//◆ Best-known arts: bounded buffer; latest-sample selection; explicit backpressure.
//◇ Minimal sufficiency: two slots with loss accounting; no unbounded backlog and no second schedule owner.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    internal enum BindAnswer { Bound, AlreadyBound, OtherExecution, Closed }

    //◆ exactly two JPEG slots, the one unadmitted candidate and the one selected frame awaiting its sink
    //◆  offer, plus three fixed-size summaries: Provider Ordinary, Ingress Ordinary and Ingress Cutoff. A claimed
    //◆  candidate occupies neither slot and is accounted as a claim: it is neither buffered, admitted nor lost until
    //◆  Admit answers. The classification, selection and custody duties have their home at IFrameIngress;
    //◆  UnorderedCutoff contributes only to Cutoff and never widens an earlier Full/Oversize loss envelope. Only with
    //◆  zero reservations, zero ingress callbacks, no waiting candidate and no acting claim may Close seal the queue,
    //◆  so the admitted mark and the summaries a sealed queue publishes are already complete and only the selected
    //◆  frame's drain remains.
    //◆ State: one private gate guards every field; no call is made under it except pure ordering,
    //◆  encoded-length arithmetic and Value construction, so every member answers at once. Each arrival and selection
    //◆  reads the received clock once before taking the gate, so it decides on one instant.
    internal sealed class FrameIngressQueue
    {
        private readonly object _gate = new object();
        private readonly TimeProvider _time;
        private readonly Tally _provider = new Tally(FrameLossStage.Provider, FrameLossGroup.Ordinary);
        private readonly Tally _ingress = new Tally(FrameLossStage.Ingress, FrameLossGroup.Ordinary);
        private readonly Tally _cutoffLoss = new Tally(FrameLossStage.Ingress, FrameLossGroup.Cutoff);
        private ExecutionBinding _binding;
        private FrameBounds _bounds;
        private ObservationTime _cutoff;
        private FrameEvent _candidate;
        private QueuedFrame _selected;
        private long _lastSelection;
        private bool _selectedEver;
        private long _chargedPoints;
        private int _claims;
        private bool _active;
        private bool _closing;
        private bool _closed;
        private int _subscriptions;
        private int _callbacks;
        private long _admitted;
        private long _discarded;

        internal FrameIngressQueue(TimeProvider time)
        {
            if (time == null) throw new ArgumentNullException(nameof(time));
            _time = time;
        }

        //◆ binds once, before any closing; the exact binding (root, execution and activation ids) is kept
        //◆  for ReadAdmitted and its ExecutionId for ingress, and the bounds supply both the admission limits and the
        //◆  selection cadence. A later Bind changes nothing: AlreadyBound for the exact binding, OtherExecution
        //◆  otherwise; Closed once BeginClosing latched, bound or not.
        //◆  Every comparison follows ExecutionBinding: ExecutionId ignores ASCII letter case; Root identity and
        //◆  ActivationId are exact.
        internal BindAnswer Bind(ExecutionBinding binding, FrameBounds bounds)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (bounds == null) throw new ArgumentNullException(nameof(bounds));
            lock (_gate)
            {
                if (_closing) return BindAnswer.Closed;
                if (_binding != null) return Same(_binding, binding) ? BindAnswer.AlreadyBound : BindAnswer.OtherExecution;
                _binding = binding;
                _bounds = bounds;
                return BindAnswer.Bound;
            }
        }

        //◆ opens ingress once the stream's delivery activity has started; until then a bound queue answers
        //◆  NotStarted (refusal only), so a start that delivery refused leaves no admitted frame stranded.
        internal void Activate()
        {
            lock (_gate)
            {
                if (_binding != null) _active = true;
            }
        }

        //◆ IFrameSubscription.Read's answer, in this order: Retired once closing latched, NotConfigured
        //◆  before Bind, OtherExecution for another execution id, NotConfigured again while this binding's ingress
        //◆  was never opened, otherwise Active with the bound FrameBounds.
        //◆ Only an opened ingress is an active configuration: a bound queue Activate never reached can admit
        //◆  nothing, and a reader of this answer decides from it whether to hand these bounds on. NotConfigured
        //◆  says no such configuration stands and nothing about why; an owner whose start failed records that
        //◆  failure itself, and none is invented here.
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

        //◆ the summaries that received at least one contribution, in the fixed order Provider Ordinary,
        //◆  Ingress Ordinary, Ingress Cutoff; empty when none did. Final once Close sealed the queue.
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

        //◆ monotonic during this once-bound execution; Close/Stop/drain/retirement never clears it or the
        //◆  binding needed to read it. After Close it is the immutable final mark, still observable by late decisions.
        //◆  Zero unless `binding` is the bound one (see Bind for the comparison).
        internal long AdmittedFor(ExecutionBinding binding)
        {
            lock (_gate)
            {
                if (_binding == null || !Same(_binding, binding)) return 0;
                return _admitted;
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

        //◆ false, changing nothing, for an end without an admitted reservation (or callback below), so
        //◆  a caller defect never drives a count negative or seals the queue early.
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

        //◆ false, latching nothing, when the queue is bound and `binding` is another; an unbound queue
        //◆  latches for any binding. The first latch holds. It judges only later arrivals (IngressAnswer step 3) and
        //◆  the one candidate still waiting, by the same rule and at once: a candidate before the cutoff becomes
        //◆  eligible for selection whatever the cadence (the cutoff ends the last interval, so a quiet page's final
        //◆  repaint is still selected), and a trailing or unordered one is discarded here instead of being delivered.
        //◆  Frames already Accepted stay queued, keep their Sequence inside the published mark and drain to the sink.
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
                if (_candidate != null && !Eligible(_candidate, cutoff))
                {
                    _candidate = null;
                    _discarded++;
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

        //◆ the candidates this activity has claimed for selection and not yet admitted or refused.
        internal int ClaimsActing { get { lock (_gate) return _claims; } }

        //◆ true while one encoded candidate waits for selection; it is retained evidence, not an admitted
        //◆  frame, so it is neither counted in the admitted mark nor readable as a loss.
        internal bool CandidateWaiting { get { lock (_gate) return _candidate != null; } }

        //◆ IngressAnswer's order, decided under the gate on the encoded sample's length alone.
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
                if (_candidate != null) Supersede(frame, now);
                _candidate = frame;
                return IngressAnswer.Buffered;
            }
        }

        //◆ claims the waiting candidate for this cadence point, for the delivery activity alone: true with
        //◆  that candidate, which leaves the buffer and is accounted as a claim until Admit answers. False when none
        //◆  waits or the selected slot is still occupied (untilDue zero: only a wake can change that), and false
        //◆  while the candidate is not yet due (untilDue the time left to its selection point). The schedule advances
        //◆  on the claim, so one cadence point costs at most one decode even if that sample turns out unusable, and
        //◆  such a refusal is disclosed as its own Ingress loss, never silently retried. A superseded candidate is
        //◆  never claimed, so nothing ever decodes it.
        internal bool TryClaimDue(out FrameEvent candidate, out TimeSpan untilDue)
        {
            long now = _time.GetTimestamp();
            lock (_gate)
            {
                candidate = null;
                untilDue = TimeSpan.Zero;
                if (_candidate == null || _selected != null) return false;
                TimeSpan left = Remaining(now);
                if (left > TimeSpan.Zero)
                {
                    untilDue = left;
                    return false;
                }
                candidate = _candidate;
                _candidate = null;
                _claims++;
                _lastSelection = now;
                _selectedEver = true;
                _chargedPoints = 0;
                return true;
            }
        }

        //◆ the claimed candidate's admission on the decoded image its claimer supplies (IFrameIngress's
        //◆  selection order): Accepted takes the next Sequence into the selected slot, and every refusal records that
        //◆  sample's one Ingress/Ordinary loss at its represented point (Cutoff keeps only ordering uncertainty). The
        //◆  claim is released whatever the answer, so a refused selection can never strand retirement.
        internal IngressAnswer Admit(FrameEvent candidate, DecodedFrameSample sample)
        {
            if (candidate == null) throw new ArgumentNullException(nameof(candidate));
            lock (_gate)
            {
                if (_claims > 0) _claims--;
                if (_closing && !Eligible(candidate, _cutoff)) return Discard(IngressAnswer.Closed);
                ObservationTime represented = Represented(candidate.Source);
                if (sample == null || sample.Image.IsDefault || sample.Image.Length == 0 || sample.Width <= 0 || sample.Height <= 0)
                {
                    _ingress.AddSample(FrameLossReason.None, represented);
                    return Discard(IngressAnswer.Invalid);
                }
                if (BeyondBounds(sample, _bounds))
                {
                    _ingress.AddSample(FrameLossReason.Oversize, represented);
                    return Discard(IngressAnswer.Oversize);
                }
                if (_selected != null)
                {
                    _ingress.AddSample(FrameLossReason.Full, represented);
                    return Discard(IngressAnswer.Full);
                }
                _admitted++;
                _selected = new QueuedFrame(candidate, sample, _admitted);
                return IngressAnswer.Accepted;
            }
        }

        //◆ the selected frame with its admission Sequence; at most one is ever held.
        internal bool TryTake(out QueuedFrame frame)
        {
            lock (_gate)
            {
                frame = _selected;
                _selected = null;
                return frame != null;
            }
        }

        //◆ seals the queue only once closing is latched with zero reservations, zero ingress callbacks, no
        //◆  waiting candidate and no acting claim; true only for the call that sealed it. A sealed queue therefore
        //◆  admits nothing further, and its mark and summaries are final while the selected frame still drains.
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

        //◆ under the gate: the time left until the waiting candidate may be claimed. Zero once a cadence
        //◆  has passed since the last claim, for the first selection of a binding, and from the closing latch on.
        private TimeSpan Remaining(long now)
        {
            if (_closing || !_selectedEver) return TimeSpan.Zero;
            TimeSpan since = _time.GetElapsedTime(_lastSelection, now);
            return since >= _bounds.Cadence ? TimeSpan.Zero : _bounds.Cadence - since;
        }

        //◆ under the gate: the waiting candidate gives way to `arriving`. A sample of another session is a
        //◆  Full Ingress/Ordinary loss at its own represented point whatever the schedule. Of one session, only a
        //◆  cadence point left behind the pending due point is missing: the claim still owed can serve that due
        //◆  point late, and late is not missing. Each such earlier point is charged once, at the represented point
        //◆  of the sample really superseded then, however many further repaints replace each other inside it,
        //◆  because one point has one owed place and one sample can hold it; the rest is oversampling, discarded
        //◆  without a loss. Charging only a point this queue really saw superseded keeps the count at or below the
        //◆  samples it actually lost, and a source that simply stopped repainting is charged nothing.
        private void Supersede(FrameEvent arriving, long now)
        {
            if (!SameSession(_candidate.Session, arriving.Session)) _ingress.AddSample(FrameLossReason.Full, Represented(_candidate.Source));
            else
            {
                long missing = OverdueCadencePoints(now) - 1;
                if (missing > _chargedPoints)
                {
                    _chargedPoints = missing;
                    _ingress.AddSample(FrameLossReason.Full, Represented(_candidate.Source));
                }
            }
            _discarded++;
        }

        //◆ under the gate: how many whole cadences have passed since the last selection, so the latest of
        //◆  them is the point the pending claim can still serve and the ones before it are the missing samples.
        //◆  Zero before the first selection, when the cadence is not configured, and until a whole cadence has
        //◆  passed. Both terms are TimeSpan ticks of the one received clock, so no provider timestamp enters
        //◆  the arithmetic.
        //◇ The closing latch is deliberately not read here: it shortens the final interval so the waiting
        //◇  candidate can be selected at once, which leaves no point behind.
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

        //◆ under the gate: this sample's represented point is ordered strictly before `cutoff`; an unordered
        //◆  comparison also records that uncertainty once, as it does for a later arrival.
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

        //◆ one provider session: the same execution (letter case as everywhere), session id and occurrence.
        //◆  Two samples of unknown sessions are not one session.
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

        //◆ FrameOffer.Source's sample point: the receipt tick as a known source in the same domain and
        //◆  precision, with no UTC; null when the event carries no observation.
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

        //◆ one fixed-size summary. Counts saturate and then lose CountComplete. A source joins the
        //◆  envelope only when comparable (known, same non-empty domain); any other contribution clears
        //◆  SourceComplete. Receipts bracket by ReceiptTick within one domain; an ingress loss's receipt is its
        //◆  represented sample point, a report's its own receipts or else its notification.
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
                _any = true;
                _reasons |= reason;
                _knownCount = Add(_knownCount, 1);
                _reports = Add(_reports, 1);
                if (Known(represented)) _knownSourceCount = Add(_knownSourceCount, 1);
                WidenSource(represented, represented);
                WidenReceipt(represented, represented);
            }

            //◆ a missing typed loss is one report of unknown count and source.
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

            //◆ a saturating count: an overflow clears CountComplete.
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

            //◆ the UTF-8 length of the omitted stage text; a lone surrogate counts as its 3-byte
            //◆  replacement.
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
