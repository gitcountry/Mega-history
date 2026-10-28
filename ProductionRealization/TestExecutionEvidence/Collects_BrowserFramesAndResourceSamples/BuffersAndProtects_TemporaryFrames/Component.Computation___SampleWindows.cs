// ◆ Represented sample points and reading precision, window and span membership, fixed loss envelopes and a window's
//   Missing extents.
using System;
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Membership is containment of a represented sample point's tick between two endpoints known in its
    //   own domain (inclusive); an endpoint unknown or of another domain contains nothing. Wholly Before/After and
    //   "observed Before" use ObservedOrder, so a precision-unordered relation is never treated as established.
    internal static class SampleWindows
    {
        // [Constraint] FrameOffer.Source's represented local sample point: SourceKnown, SourceTick = ReceiptTick, the
        //   same domain and precision, a point with UTC Unavailable. Null when there is no source or no domain.
        internal static ObservationTime SamplePoint(ObservationTime source)
        {
            if (source == null || string.IsNullOrEmpty(source.ClockDomain)) return null;
            return new ObservationTime(source.ClockDomain, true, source.ReceiptTick, source.ReceiptTick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, source.Precision);
        }

        // [Constraint] this buffer's own reading in persisted units: known, it is a represented point in `domain`;
        //   otherwise a receipt-only reading with SourceKnown false (an empty domain when none is established).
        internal static ObservationTime Reading(string domain, long units, long precisionUnits, bool known)
        {
            return new ObservationTime(domain ?? "", known, known ? units : 0, units, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, new TimeSpan(precisionUnits < 1 ? 1 : precisionUnits));
        }

        // [Constraint] ObservedDuration's floor: never finer than max(1 unit, 1 / timestampFrequency), rounded up.
        internal static long PrecisionUnits(long timestampFrequency)
        {
            if (timestampFrequency <= 0) return 1;
            long units = 10000000L / timestampFrequency;
            if (10000000L % timestampFrequency != 0) units++;
            return units < 1 ? 1 : units;
        }

        internal static bool Known(ObservationTime time, string domain)
        {
            return time != null && time.SourceKnown && !string.IsNullOrEmpty(time.ClockDomain) && string.Equals(time.ClockDomain, domain);
        }

        internal static bool Inside(ObservationTime point, ObservationTime from, ObservationTime to)
        {
            if (point == null || !Known(from, point.ClockDomain) || !Known(to, point.ClockDomain)) return false;
            return from.SourceTick <= point.SourceTick && point.SourceTick <= to.SourceTick;
        }

        // [Constraint] an Open protection's span: from its From through From plus Cap.
        internal static bool InsideSpan(ObservationTime point, ObservationTime from, TimeSpan cap)
        {
            if (point == null || !Known(from, point.ClockDomain) || cap < TimeSpan.Zero) return false;
            if (point.SourceTick < from.SourceTick) return false;
            ulong offset = unchecked((ulong)point.SourceTick - (ulong)from.SourceTick);
            return offset <= (ulong)cap.Ticks;
        }

        internal static LossEnvelope NoLoss()
        {
            return new LossEnvelope(0, true, 0, FrameLossReason.None, 0, true, null, null, null, null, 0);
        }

        // [Constraint] folds one contribution: a represented sample point (null when not comparable), the receipt
        //   reading of its observation, its Sequence and reason.
        internal static LossEnvelope Fold(LossEnvelope envelope, ObservationTime point, ObservationTime receipt, long sequence, FrameLossReason reason)
        {
            bool saturated = envelope.Count == long.MaxValue;
            long count = saturated ? envelope.Count : envelope.Count + 1;
            long reports = envelope.Reports == long.MaxValue ? envelope.Reports : envelope.Reports + 1;
            ObservationTime first = envelope.FirstSource, last = envelope.LastSource;
            long known = envelope.KnownSourceCount;
            bool complete = envelope.SourceComplete;
            if (point == null) complete = false;
            else if (first == null)
            {
                first = point;
                last = point;
                known++;
            }
            else if (string.Equals(first.ClockDomain, point.ClockDomain))
            {
                if (point.SourceTick < first.SourceTick) first = point;
                if (point.SourceTick > last.SourceTick) last = point;
                known++;
            }
            else complete = false;
            return new LossEnvelope(count, envelope.CountComplete && !saturated, reports, envelope.Reasons | reason, known, complete, first, last,
                envelope.FirstReceipt ?? receipt, receipt ?? envelope.LastReceipt, Math.Max(envelope.GreatestSequence, sequence));
        }

        // [Constraint] JobWindow.Missing's extent for one absence source: none for no contribution, or for a complete
        //   comparable envelope wholly Before From or wholly After To; the KNOWN envelope only when every contribution
        //   is established as a member (comparable, inside From..To, Sequence at/below the mark); otherwise the
        //   unestablished receipt bracket with both ends SourceKnown false.
        internal static FrameWindow EnvelopeExtent(LossEnvelope envelope, FrameWindow window, long mark)
        {
            if (envelope == null || envelope.Count == 0) return null;
            bool comparable = envelope.SourceComplete && envelope.CountComplete && envelope.FirstSource != null && envelope.KnownSourceCount == envelope.Count;
            if (comparable && Known(window.From, envelope.FirstSource.ClockDomain) && Known(window.To, envelope.FirstSource.ClockDomain))
            {
                if (ObservedOrder.Compare(envelope.LastSource, window.From) == OccurrenceOrder.Before) return null;
                if (ObservedOrder.Compare(window.To, envelope.FirstSource) == OccurrenceOrder.Before) return null;
                if (envelope.GreatestSequence <= mark && Inside(envelope.FirstSource, window.From, window.To) && Inside(envelope.LastSource, window.From, window.To))
                    return new FrameWindow(window.WindowId, envelope.FirstSource, envelope.LastSource, false);
            }
            return new FrameWindow(window.WindowId, Unestablished(envelope.FirstReceipt), Unestablished(envelope.LastReceipt), false);
        }

        // [Constraint] the not-yet-begun extent: with Begin's domain established, uncontradicted and equal to From's,
        //   From..Begin (clipped to To) only when From is observed Before Begin, otherwise none; with the mapping
        //   unestablished, From..Begin's receipt-only reading, never a time inferred from a sample.
        internal static FrameWindow BeginExtent(BeginReading begin, FrameWindow window)
        {
            if (begin == null) return null;
            bool established = begin.Domain != null && !begin.Contradicted && Known(window.From, begin.Domain);
            if (!established) return new FrameWindow(window.WindowId, window.From, Reading("", begin.Units, begin.PrecisionUnits, false), false);
            ObservationTime began = Reading(begin.Domain, begin.Units, begin.PrecisionUnits, true);
            if (ObservedOrder.Compare(window.From, began) != OccurrenceOrder.Before) return null;
            ObservationTime end = Known(window.To, begin.Domain) && window.To.SourceTick < began.SourceTick ? window.To : began;
            return new FrameWindow(window.WindowId, window.From, end, false);
        }

        // [Constraint] JobWindow.Missing for one window's first established read: with no member, exactly the decided
        //   From..To; otherwise at most (1) not yet begun, (2) evicted before the protection began, (3) members never
        //   stored, in that order. WindowId is the window's, Clamped false.
        internal static ImmutableArray<FrameWindow> Missing(FrameWindow window, long mark, bool anyMember, BeginReading begin, LossEnvelope evicted, LossEnvelope unstored)
        {
            if (!anyMember) return ImmutableArray.Create(new FrameWindow(window.WindowId, window.From, window.To, false));
            FrameWindow first = BeginExtent(begin, window);
            FrameWindow second = EnvelopeExtent(evicted, window, mark);
            FrameWindow third = EnvelopeExtent(unstored, window, mark);
            int count = (first == null ? 0 : 1) + (second == null ? 0 : 1) + (third == null ? 0 : 1);
            var extents = new FrameWindow[count];
            int next = 0;
            if (first != null) extents[next++] = first;
            if (second != null) extents[next++] = second;
            if (third != null) extents[next] = third;
            return ImmutableArray.Create(extents);
        }

        // [Constraint] the fixed TemporaryStorage Ordinary summary of an envelope; null when nothing was lost.
        internal static FrameLoss Summary(LossEnvelope envelope)
        {
            if (envelope == null || envelope.Count == 0) return null;
            bool sourceComplete = envelope.SourceComplete && envelope.CountComplete && envelope.KnownSourceCount == envelope.Count;
            return new FrameLoss(FrameLossStage.TemporaryStorage, FrameLossGroup.Ordinary, envelope.Reasons, envelope.Count, envelope.CountComplete, envelope.Reports,
                0, envelope.KnownSourceCount, sourceComplete, envelope.FirstSource, envelope.LastSource, envelope.FirstReceipt, envelope.LastReceipt, 0);
        }

        private static ObservationTime Unestablished(ObservationTime receipt)
        {
            if (receipt == null) return null;
            return new ObservationTime(receipt.ClockDomain, false, 0, receipt.ReceiptTick, receipt.UtcDisposition, receipt.UtcBefore, receipt.UtcAfter, receipt.Shape, receipt.Precision);
        }
    }
}
