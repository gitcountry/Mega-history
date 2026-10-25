// ◆ The frame queue of fixed capacity two, its bound, closed flag, discard counts and acting ingress callbacks (no I/O
//   under it).
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    internal enum BindAnswer { Bound, AlreadyBound, OtherExecution, Closed }

    // [Constraint] fixed two JPEG slots plus three fixed-size summaries: Provider Ordinary, Ingress Ordinary and
    //   Ingress Cutoff. UnorderedCutoff contributes only to Cutoff, never widens an earlier Full/Oversize loss
    //   envelope. Provider Apply IngressAnswer's classification/order. Degradation merges even when the JPEG queue is
    //   full and consumes no JPEG slot. Full/Oversize carry the represented sample point (FrameOffer.Source), not old
    //   image provenance; countless reports stay unknown. No loss record is emitted/recounted out of FIFO order: only
    //   the immutable final summaries travel in RetireFrames. Discarded also counts intentional closed offers and is
    //   NOT a loss count. A foreign execution/pre-bind offer is counted refusal only, never attributed to this run's
    //   coverage. Bind once for one execution. Each accepted JPEG gets the next admission Sequence. BeginClosing
    //   latches the terminal cutoff: no new subscription is admitted, but already-owned callbacks ordered at/before
    //   cutoff may still enqueue. Known after-cutoff represented frame samples are intentional closed, not losses;
    //   unordered ones are Cutoff facts. A provider report is excluded only by its complete wholly trailing LOSS
    //   extent; late/crossing/unknown reports retain their actual facts in Provider Ordinary. Notification
    //   receipt/source never decides report relevance. BeginSubscription reserves before SDK registration and refuses
    //   after closure; EndSubscription occurs only after all its setup/callbacks/disposal joined. Only with zero
    //   reservations and zero ingress callbacks may Close seal the queue, delivery drain/join and Losses become final.
    //   Never infer provider quiescence solely from ingress callback counts.
    // [Constraint] State: one private gate guards every field; no call is made under it except pure ordering and
    //   Value construction, so every member answers at once.
    internal sealed class FrameIngressQueue
    {
        internal const int Capacity = 2;

        private readonly object _gate = new object();
        private readonly List<QueuedFrame> _frames = new List<QueuedFrame>();
        private readonly Tally _provider = new Tally(FrameLossStage.Provider, FrameLossGroup.Ordinary);
        private readonly Tally _ingress = new Tally(FrameLossStage.Ingress, FrameLossGroup.Ordinary);
        private readonly Tally _cutoffLoss = new Tally(FrameLossStage.Ingress, FrameLossGroup.Cutoff);
        private ExecutionBinding _binding;
        private FrameBounds _bounds;
        private ObservationTime _cutoff;
        private bool _active;
        private bool _closing;
        private bool _closed;
        private int _subscriptions;
        private int _callbacks;
        private long _admitted;
        private long _discarded;

        // [Constraint] binds once, before any closing; the exact binding (root, execution and activation ids) is kept
        //   for ReadAdmitted and its ExecutionId for ingress. A later Bind changes nothing: AlreadyBound for the exact
        //   binding, OtherExecution otherwise; Closed once BeginClosing latched, bound or not.
        //   Every comparison follows ExecutionBinding: ExecutionId ignores ASCII letter case; Root identity and
        //   ActivationId are exact.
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

        // [Constraint] opens ingress once the stream's delivery activity has started; until then a bound queue answers
        //   NotStarted (refusal only), so a start that delivery refused leaves no admitted frame stranded.
        internal void Activate()
        {
            lock (_gate)
            {
                if (_binding != null) _active = true;
            }
        }

        // [Constraint] IFrameSubscription.Read's answer: Retired once closing latched, NotConfigured before Bind,
        //   OtherExecution for another execution id, otherwise Active with the bound FrameBounds.
        internal FrameSubscriptionReading Reading(string executionId)
        {
            lock (_gate)
            {
                if (_closing) return new FrameSubscriptionReading(FrameSubscriptionStatus.Retired, null);
                if (_binding == null) return new FrameSubscriptionReading(FrameSubscriptionStatus.NotConfigured, null);
                if (!SameExecution(_binding.ExecutionId, executionId)) return new FrameSubscriptionReading(FrameSubscriptionStatus.OtherExecution, null);
                return new FrameSubscriptionReading(FrameSubscriptionStatus.Active, _bounds);
            }
        }

        // [Constraint] the summaries that received at least one contribution, in the fixed order Provider Ordinary,
        //   Ingress Ordinary, Ingress Cutoff; empty when none did. Final once Close sealed the queue.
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

        // [Constraint] monotonic during this once-bound execution; Close/Stop/drain/retirement never clears it or the
        //   binding needed to read it. After Close it is the immutable final mark, still observable by late decisions.
        //   Zero unless `binding` is the bound one (see Bind for the comparison).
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

        // [Constraint] false, changing nothing, for an end without an admitted reservation (or callback below), so
        //   a caller defect never drives a count negative or seals the queue early.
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

        // [Constraint] false, latching nothing, when the queue is bound and `binding` is another; an unbound queue
        //   latches for any binding. The first latch holds. At that latch the frames still queued are judged against
        //   the cutoff by the ingress rule (IngressAnswer step 2): strictly after are removed as intentional trailing,
        //   unordered are removed as Ingress Cutoff facts, ordered before are retained for delivery. A frame the
        //   delivery activity already took is not recalled.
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
                for (int i = _frames.Count - 1; i >= 0; i--)
                {
                    FrameEvent frame = _frames[i].Frame;
                    ObservationTime represented = Represented(frame.Source);
                    OccurrenceOrder order = Order(represented, cutoff);
                    if (order == OccurrenceOrder.Before) continue;
                    if (order == OccurrenceOrder.Unordered) _cutoffLoss.AddSample(FrameLossReason.UnorderedCutoff, represented);
                    _frames.RemoveAt(i);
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

        // [Constraint] IngressAnswer's order, decided under the gate; before Activate a bound queue counts as never
        //   started. A JPEG with a missing or empty image or a non-positive dimension is outside the bounds (Oversize).
        internal IngressAnswer TryEnqueue(FrameEvent frame)
        {
            if (frame == null) throw new ArgumentNullException(nameof(frame));
            lock (_gate)
            {
                if (_binding == null || !_active || !SameExecution(_binding.ExecutionId, frame.ExecutionId)) return Discard(IngressAnswer.NotStarted);
                if (_closed) return Discard(IngressAnswer.Closed);
                bool degradation = frame.Kind == FrameEventKind.Degradation;
                ObservationTime represented = degradation ? null : Represented(frame.Source);
                if (_closing)
                {
                    if (degradation)
                    {
                        if (WhollyTrailing(frame.Loss, _cutoff)) return Discard(IngressAnswer.Closed);
                    }
                    else
                    {
                        OccurrenceOrder order = Order(represented, _cutoff);
                        if (order == OccurrenceOrder.Unordered) _cutoffLoss.AddSample(FrameLossReason.UnorderedCutoff, represented);
                        if (order != OccurrenceOrder.Before) return Discard(IngressAnswer.Closed);
                    }
                }
                if (degradation)
                {
                    _provider.AddReport(frame.Loss, frame.Source, frame.DegradationStage);
                    return IngressAnswer.Accepted;
                }
                if (OutsideBounds(frame, _bounds))
                {
                    _ingress.AddSample(FrameLossReason.Oversize, represented);
                    return Discard(IngressAnswer.Oversize);
                }
                if (_frames.Count >= Capacity)
                {
                    _ingress.AddSample(FrameLossReason.Full, represented);
                    return Discard(IngressAnswer.Full);
                }
                _admitted++;
                _frames.Add(new QueuedFrame(frame, _admitted));
                return IngressAnswer.Accepted;
            }
        }

        // [Constraint] FIFO: the oldest retained frame with its admission Sequence.
        internal bool TryTake(out QueuedFrame frame)
        {
            lock (_gate)
            {
                if (_frames.Count == 0)
                {
                    frame = null;
                    return false;
                }
                frame = _frames[0];
                _frames.RemoveAt(0);
                return true;
            }
        }

        // [Constraint] seals the queue only once closing is latched with zero reservations and zero ingress callbacks;
        //   true only for the call that sealed it.
        internal bool Close()
        {
            lock (_gate)
            {
                if (_closed || !_closing || _subscriptions != 0 || _callbacks != 0) return false;
                _closed = true;
                return true;
            }
        }

        internal bool IsClosed { get { lock (_gate) return _closed; } }

        internal long Discarded { get { lock (_gate) return _discarded; } }

        private IngressAnswer Discard(IngressAnswer answer)
        {
            _discarded++;
            return answer;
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

        private static bool OutsideBounds(FrameEvent frame, FrameBounds bounds)
        {
            ImmutableArray<byte> jpeg = frame.Jpeg;
            if (jpeg.IsDefault || jpeg.Length == 0 || jpeg.Length > bounds.MaxBytes) return true;
            return frame.Width <= 0 || frame.Height <= 0 || frame.Width > bounds.MaxWidth || frame.Height > bounds.MaxHeight;
        }

        // [Constraint] FrameOffer.Source's sample point: the receipt tick as a known source in the same domain and
        //   precision, with no UTC; null when the event carries no observation.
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

        // [Constraint] one fixed-size summary. Counts saturate and then lose CountComplete. A source joins the
        //   envelope only when comparable (known, same non-empty domain); any other contribution clears
        //   SourceComplete. Receipts bracket by ReceiptTick within one domain; an ingress loss's receipt is its
        //   represented sample point, a report's its own receipts or else its notification.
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

            // [Constraint] a missing typed loss is one report of unknown count and source.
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

            // [Constraint] a saturating count: an overflow clears CountComplete.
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

            // [Constraint] the UTF-8 length of the omitted stage text; a lone surrogate counts as its 3-byte
            //   replacement.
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
