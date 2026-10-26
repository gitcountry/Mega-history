// ◆ The encode timeline: represented intervals from the accepted windows, and its comparison with the decoded samples.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class EncodeTimeline
    {
        // [Constraint] each window clipped to [From, To]; frames ordered by ReceiptTick; each shown until the next
        //   frame's ReceiptTick, the last until To; lead-in gaps, empty and duplicate windows preserved; no fabricated
        //   occurrence and no trailing footage.
        // [Constraint] Windows stay in the given presentation order, never merged or reordered, each tiling its own
        //   [From, To] exactly: a Gap from From to the first represented frame when that frame starts later, or over
        //   the whole window when no frame falls in it; a frame received before From is shown from From until the
        //   next frame; frames at or after To, and frames whose clipped interval is empty (an equal next ReceiptTick),
        //   are not shown. Each transition from the previous window's To to the next window's From is judged against
        //   the two bounds' combined Precision (ObservedDuration's order rule):
        //   - established backward (an overlap or a revisit): nothing is added; the next window simply starts;
        //   - established forward: the transition minus the union of every accepted window's [From, To] (all of
        //     them, in any position, internal Gaps included as requested time). Walking the union in From order,
        //     each boundary inside the transition (its start or end against a covering window's bound, or one
        //     covering window's To against the next one's From) is judged by the same rule against its own two
        //     bounds' combined Precision: a separation beyond it is a Between segment with its actual span; an
        //     overlap beyond it adds nothing; anything within it (a touch, a nominal sliver or a nominal overlap)
        //     is an unestablished boundary;
        //   - within the combined Precision, or an unestablished boundary inside the union: no duration is invented
        //     (no zero, touch, overlap or shorter gap is claimed) and the next displayed interval after that
        //     boundary carries UnestablishedBoundary: a later Between of the same transition, or else the next
        //     window's first Frame or Gap.
        //   Bounds and frames are compared at their ReceiptTick, the represented sample point, never by SourceTick, all
        //   in one nonempty clock domain. Missing (default) answers inputs that cannot be represented: missing windows
        //   or frames, a null window, bound or occurrence, mixed or empty domains, To before From, or an unestablished
        //   boundary with no later displayed interval to disclose it on. No windows gives Empty.
        internal static ImmutableArray<TimelineInterval> Represented(ImmutableArray<JobWindow> windows)
        {
            if (windows.IsDefault) return default(ImmutableArray<TimelineInterval>);
            string domain = windows.Length > 0 && windows[0] != null && windows[0].From != null ? windows[0].From.ClockDomain : null;
            int capacity = 0;
            for (int w = 0; w < windows.Length; w++)
            {
                JobWindow window = windows[w];
                if (window == null || window.From == null || window.To == null || window.Frames.IsDefault) return default(ImmutableArray<TimelineInterval>);
                if (!InDomain(domain, window.From) || !InDomain(domain, window.To) || window.To.ReceiptTick < window.From.ReceiptTick) return default(ImmutableArray<TimelineInterval>);
                for (int f = 0; f < window.Frames.Length; f++)
                {
                    JobFrame frame = window.Frames[f];
                    if (frame == null || frame.Occurrence == null || frame.Occurrence.Captured == null || !InDomain(domain, frame.Occurrence.Captured)) return default(ImmutableArray<TimelineInterval>);
                }
                capacity += window.Frames.Length + 2 + windows.Length + 1;
            }
            var coverage = new int[windows.Length];
            for (int i = 0; i < coverage.Length; i++)
            {
                long tick = windows[i].From.ReceiptTick;
                int at = i;
                while (at > 0 && windows[coverage[at - 1]].From.ReceiptTick > tick)
                {
                    coverage[at] = coverage[at - 1];
                    at--;
                }
                coverage[at] = i;
            }
            var built = new TimelineInterval[capacity];
            int count = 0;
            bool pending = false;
            for (int w = 0; w < windows.Length; w++)
            {
                JobWindow window = windows[w];
                long from = window.From.ReceiptTick;
                long to = window.To.ReceiptTick;
                if (w > 0)
                {
                    ObservationTime earlier = windows[w - 1].To;
                    long delta = from - earlier.ReceiptTick;
                    long tolerance = earlier.Precision.Ticks + window.From.Precision.Ticks;
                    if (delta > tolerance)
                    {
                        ObservationTime cursor = earlier;
                        for (int k = 0; k < coverage.Length; k++)
                        {
                            JobWindow covering = windows[coverage[k]];
                            if (covering.To.ReceiptTick <= covering.From.ReceiptTick || covering.To.ReceiptTick <= cursor.ReceiptTick) continue;
                            if (covering.From.ReceiptTick >= from) break;
                            long separation = covering.From.ReceiptTick - cursor.ReceiptTick;
                            long precision = cursor.Precision.Ticks + covering.From.Precision.Ticks;
                            if (separation > precision)
                            {
                                built[count++] = new TimelineInterval(w, window.WindowId, TimelineSegment.Between, -1, cursor.ReceiptTick, covering.From.ReceiptTick, false, pending);
                                pending = false;
                            }
                            else if (separation >= -precision) pending = true;
                            cursor = covering.To;
                        }
                        long residual = from - cursor.ReceiptTick;
                        long residualPrecision = cursor.Precision.Ticks + window.From.Precision.Ticks;
                        if (residual > residualPrecision)
                        {
                            built[count++] = new TimelineInterval(w, window.WindowId, TimelineSegment.Between, -1, cursor.ReceiptTick, from, false, pending);
                            pending = false;
                        }
                        else if (residual >= -residualPrecision) pending = true;
                    }
                    else if (delta >= -tolerance) pending = true;
                }
                int[] order = ByReceipt(window.Frames);
                bool shown = false;
                for (int i = 0; i < order.Length; i++)
                {
                    JobFrame frame = window.Frames[order[i]];
                    long received = frame.Occurrence.Captured.ReceiptTick;
                    long next = i + 1 < order.Length ? window.Frames[order[i + 1]].Occurrence.Captured.ReceiptTick : to;
                    long start = received < from ? from : received;
                    long end = next > to ? to : next;
                    if (end <= start) continue;
                    if (!shown && start > from)
                    {
                        built[count++] = new TimelineInterval(w, window.WindowId, TimelineSegment.Gap, -1, from, start, false, pending);
                        pending = false;
                    }
                    built[count++] = new TimelineInterval(w, window.WindowId, TimelineSegment.Frame, order[i], start, end, frame.Occurrence.Held, pending);
                    pending = false;
                    shown = true;
                }
                if (!shown && to > from)
                {
                    built[count++] = new TimelineInterval(w, window.WindowId, TimelineSegment.Gap, -1, from, to, false, pending);
                    pending = false;
                }
            }
            if (pending) return default(ImmutableArray<TimelineInterval>);
            var exact = new TimelineInterval[count];
            for (int i = 0; i < count; i++) exact[i] = built[i];
            return ImmutableArray.Create(exact);
        }

        // [Constraint] the represented intervals quantized to the decoded container's TimescaleHz with the one
        //   evidenced conversion below, then compared sample by sample on presentation and duration, interior and
        //   accumulated timing included; equal count and total with different interior timing is TimingDiffers. No
        //   tolerance, per-rate table or total-only comparison.
        // [Constraint] The evidenced conversion: each sample's duration is round-half-up(d_i x TimescaleHz / 10^7),
        //   d_i its represented duration in 100 ns units, corrected by one unit when the running total of written
        //   durations would otherwise differ from the exact running total (sum of d_i x TimescaleHz / 10^7) by
        //   strictly more than one unit: one less when it would run ahead, one more when it would lag. A difference
        //   of exactly one unit is kept. The last sample is never corrected: it keeps its plain round-half-up
        //   duration whatever the drift. Each sample presents at the sum of the earlier written durations.
        //   Evidence for the last sample (encoding-attempt/qj2-sink/, probe-1-out.txt and probe-2-out.txt): 230
        //   real encodes at 960x600 4 fps: 8 short targeted series and 186 distinct product-shaped series (a lead-in
        //   gap, 43 intervals of 250-283 ms at 100 ns resolution and a tail; gap cards and real JPEG frames), 222
        //   product-shaped encodes counting re-encodes. In 8 of those 186 distinct series, and in two short series
        //   ending 2500000 then 3750 x3 (a run-ahead of 1.5) or 625 x5 (a lag of 1.25), the drift on the last
        //   sample is beyond one unit and the sink leaves it uncorrected (4 run-ahead, 6 lag in all); the same
        //   drift on any earlier sample is corrected (2500000 then 3750 x4 gives 1000, 2, 2, 1, 2). A last sample of
        //   1.5 and 2.5 units is written 2 and 3: half-up, neither floor nor half-to-even (2500000 then 6250 gives
        //   1000, 3). Every series encoded again from the same input (11 series 3 more times each, and 3 series
        //   in both probes) was written identically. This rule reproduces all 230 encodes and the 14 below. A
        //   real-sink case rechecks both short series, the half-up 2.5, the corrected earlier sample and two recorded
        //   product-shaped series on each run, and a real attempt encodes one of them (ShapedLag) as JPEG frames at
        //   320x200 4 fps.
        //   The last-sample behaviour is evidenced at 4 fps only; at the other rates below no saved series drifts
        //   beyond one unit on its last sample.
        //   Evidence (C4 video-encoder/sink-observation/): 14 saved raw series, six.txt (inputs A and B: a-4, b-4,
        //   a-10, b-30, b-1) and probe-dev16.txt (Tiny, Quarter and Jitter at 4 fps 960x600, 30 fps and 1 fps
        //   320x200). The rule reproduces all 14 exactly, sample by sample. The real-sink case rechecks 12 on each
        //   run: a-4, a-10, b-30, b-1, a-4 and b-4 at 960x600 (a-4 at 960x600 has no saved raw copy), the three
        //   4 fps product series, Jitter at 30 fps, and Quarter and Jitter at 1 fps; Tiny and Quarter at 30 fps and
        //   Tiny at 1 fps are saved raw only. Discrimination: plain per-sample rounding fails 7 saved series (b-1,
        //   the three 4 fps product series, Quarter and Jitter at 30 fps, Tiny at 1 fps) and fits the other 7,
        //   including Jitter at 1 fps, where no correction occurs; flooring cumulative starts fails 8 (b-30, the
        //   three 4 fps product series, Quarter and Jitter at 30 fps, Tiny and Jitter at 1 fps). Exactly +1 is kept
        //   in Tiny at 4 and 1 fps and Quarter at 30 fps, exactly -1 in Quarter at 4 fps; a lag is corrected in b-1
        //   and Tiny at 1 fps. Provider/profile scope of that evidence, and nothing beyond it: this one host's
        //   software H.264 baseline encoder with NV12 input into the MPEG-4 sink (Windows 11 10.0.26200),
        //   timescale 1000 per frame per second, at 4 fps for 960x600 (the product size) and 320x200, and at 1, 10
        //   and 30 fps for 320x200. Every other host, encoder, size and rate remains owed.
        //   ExcessSamples answers an ExcessSamples decode; a decoded sample or decoded frame count unequal to the
        //   intervals answers CountDiffers. Unestablished answers whatever no comparison can be made for, so nothing is
        //   verified or contradicted: a missing timeline or decode, a decode that is not Decoded (nothing was counted),
        //   missing samples, a non-positive timescale, an empty timeline with no decoded sample (nothing to compare),
        //   a missing or empty interval or sample, or a running total x TimescaleHz the exact integer arithmetic
        //   cannot represent. Any sample that differs from the conversion answers TimingDiffers.
        internal static TimelineVerdict Compare(ImmutableArray<TimelineInterval> represented, DecodeBackOutcome decoded)
        {
            if (decoded != null && decoded.Status == DecodeBackStatus.ExcessSamples) return TimelineVerdict.ExcessSamples;
            if (represented.IsDefault || decoded == null || decoded.Status != DecodeBackStatus.Decoded || decoded.Samples.IsDefault || decoded.TimescaleHz <= 0) return TimelineVerdict.Unestablished;
            if (decoded.Samples.Length != represented.Length || decoded.DecodedFrames != represented.Length) return TimelineVerdict.CountDiffers;
            if (represented.Length == 0) return TimelineVerdict.Unestablished;
            long timescale = decoded.TimescaleHz;
            long total = 0;
            for (int i = 0; i < represented.Length; i++)
            {
                TimelineInterval interval = represented[i];
                if (interval == null || interval.End <= interval.Start) return TimelineVerdict.Unestablished;
                if (interval.End - interval.Start > long.MaxValue - total) return TimelineVerdict.Unestablished;
                total += interval.End - interval.Start;
            }
            if (timescale > long.MaxValue / ObservedDuration.UnitsPerSecond || total / ObservedDuration.UnitsPerSecond + 1 > long.MaxValue / timescale) return TimelineVerdict.Unestablished;
            long point = 0;
            long cumulative = 0;
            for (int i = 0; i < represented.Length; i++)
            {
                TimelineInterval interval = represented[i];
                DecodedSample sample = decoded.Samples[i];
                if (interval == null || sample == null || interval.End <= interval.Start) return TimelineVerdict.Unestablished;
                long units = interval.End - interval.Start;
                long duration = Rounded(units, timescale);
                cumulative += units;
                long whole = cumulative / ObservedDuration.UnitsPerSecond * timescale + cumulative % ObservedDuration.UnitsPerSecond * timescale / ObservedDuration.UnitsPerSecond;
                bool fractional = cumulative % ObservedDuration.UnitsPerSecond * timescale % ObservedDuration.UnitsPerSecond != 0;
                long ahead = point + duration - whole;
                if (i < represented.Length - 1)
                {
                    if (ahead >= 2) duration -= 1;
                    else if (ahead <= (fractional ? -1 : -2)) duration += 1;
                }
                if (sample.Presentation != point || sample.Duration != duration) return TimelineVerdict.TimingDiffers;
                point += duration;
            }
            return TimelineVerdict.Matches;
        }

        // [Constraint] round-half-up(units x timescale / 10^7) for positive units, without intermediate overflow.
        private static long Rounded(long units, long timescale)
        {
            return units / ObservedDuration.UnitsPerSecond * timescale + (units % ObservedDuration.UnitsPerSecond * timescale + ObservedDuration.UnitsPerSecond / 2) / ObservedDuration.UnitsPerSecond;
        }

        private static bool InDomain(string domain, ObservationTime time)
        {
            return !string.IsNullOrEmpty(domain) && string.Equals(domain, time.ClockDomain);
        }

        // [Constraint] a stable order: frames with equal ReceiptTick keep their given order.
        private static int[] ByReceipt(ImmutableArray<JobFrame> frames)
        {
            var order = new int[frames.Length];
            for (int i = 0; i < order.Length; i++)
            {
                long tick = frames[i].Occurrence.Captured.ReceiptTick;
                int at = i;
                while (at > 0 && frames[order[at - 1]].Occurrence.Captured.ReceiptTick > tick)
                {
                    order[at] = order[at - 1];
                    at--;
                }
                order[at] = i;
            }
            return order;
        }
    }
}
