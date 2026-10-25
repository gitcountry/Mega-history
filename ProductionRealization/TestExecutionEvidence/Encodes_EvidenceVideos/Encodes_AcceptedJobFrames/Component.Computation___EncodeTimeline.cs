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
        // [Constraint] Windows stay in the given order, each tiling its own [From, To] exactly: a Gap from From to the
        //   first represented frame when that frame starts later, or over the whole window when no frame falls in it;
        //   a frame received before From is shown from From until the next frame; frames at or after To, and frames
        //   whose clipped interval is empty (an equal next ReceiptTick), are not shown. Between successive windows: a
        //   positive interval from the earlier window's To to the next window's From that exceeds the two bounds'
        //   combined Precision (an established order, ObservedDuration) is its own Between segment with that actual
        //   span; an overlap, a touching pair or an unestablished order adds nothing, so no time is invented, merged or
        //   rewound and each window keeps its own duration. Bounds and frames are compared at their ReceiptTick, the
        //   represented sample point, all in one nonempty clock domain. Missing (default) answers inputs that cannot be
        //   represented: missing windows or frames, a null window, bound or occurrence, mixed or empty domains, or To
        //   before From. No windows gives Empty.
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
                capacity += window.Frames.Length + 2;
            }
            var built = new TimelineInterval[capacity];
            int count = 0;
            for (int w = 0; w < windows.Length; w++)
            {
                JobWindow window = windows[w];
                long from = window.From.ReceiptTick;
                long to = window.To.ReceiptTick;
                if (w > 0)
                {
                    ObservationTime earlier = windows[w - 1].To;
                    long tolerance = earlier.Precision.Ticks + window.From.Precision.Ticks;
                    if (from - earlier.ReceiptTick > tolerance) built[count++] = new TimelineInterval(w, window.WindowId, TimelineSegment.Between, -1, earlier.ReceiptTick, from, false);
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
                    if (!shown && start > from) built[count++] = new TimelineInterval(w, window.WindowId, TimelineSegment.Gap, -1, from, start, false);
                    built[count++] = new TimelineInterval(w, window.WindowId, TimelineSegment.Frame, order[i], start, end, frame.Occurrence.Held);
                    shown = true;
                }
                if (!shown && to > from) built[count++] = new TimelineInterval(w, window.WindowId, TimelineSegment.Gap, -1, from, to, false);
            }
            var exact = new TimelineInterval[count];
            for (int i = 0; i < count; i++) exact[i] = built[i];
            return ImmutableArray.Create(exact);
        }

        // [Constraint] the represented intervals quantized to the decoded container's TimescaleHz with the rounding the
        //   real sink is observed to apply (the rule below), then compared sample by sample; equal count and total with
        //   different interior timing is TimingDiffers. No tolerance or grid is invented here.
        // [Constraint] The observed sink rule (MediaFoundationEncoderUnitTest.Sink_RoundsEachSampleDurationHalfUp):
        //   each sample lasts round-half-up(d_i x TimescaleHz / 10^7), d_i its represented duration in 100 ns units,
        //   and presents at the sum of the earlier samples' rounded durations. Observation scope, profile by profile
        //   and nothing beyond it: this one host's software H.264 baseline encoder with NV12 input into the MPEG-4 sink
        //   (Windows 11 10.0.26200), timescale 1000 per frame per second, exercised at 4 fps 320x200 and 960x600 and
        //   at 1, 10 and 30 fps 320x200, intervals from below one timescale unit to 1.2 s. Known exception: at 1 fps
        //   several consecutive sub-unit intervals were observed to carry their remainder into the next sample (334
        //   where this rule gives 333), so such a correct encode answers TimingDiffers. Every other host, encoder,
        //   size and rate remains owed. A disagreement can only make the verdict TimingDiffers or CountDiffers, never
        //   a false Matches.
        //   Decoded samples are compared in order on both presentation and duration. ExcessSamples answers an
        //   ExcessSamples decode; a missing timeline, a decode that is not Decoded, a non-positive timescale, or a
        //   sample or decoded frame count unequal to the intervals answers CountDiffers; any differing sample answers
        //   TimingDiffers.
        internal static TimelineVerdict Compare(ImmutableArray<TimelineInterval> represented, DecodeBackOutcome decoded)
        {
            if (decoded != null && decoded.Status == DecodeBackStatus.ExcessSamples) return TimelineVerdict.ExcessSamples;
            if (represented.IsDefault || decoded == null || decoded.Status != DecodeBackStatus.Decoded || decoded.Samples.IsDefault || decoded.TimescaleHz <= 0) return TimelineVerdict.CountDiffers;
            if (decoded.Samples.Length != represented.Length || decoded.DecodedFrames != represented.Length) return TimelineVerdict.CountDiffers;
            long point = 0;
            for (int i = 0; i < represented.Length; i++)
            {
                TimelineInterval interval = represented[i];
                DecodedSample sample = decoded.Samples[i];
                if (interval == null || sample == null || interval.End <= interval.Start) return TimelineVerdict.CountDiffers;
                long duration = Rounded(interval.End - interval.Start, decoded.TimescaleHz);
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
