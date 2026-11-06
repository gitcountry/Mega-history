//◆ Derives represented intervals and compares them with decoded samples.
//◆ Best-known arts: interval partitioning; pure reduction.
//◇ Minimal sufficiency: one union timeline; no per-window duplicate output.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class EncodeTimeline
    {
        //◆ Coordinate union, once per clock domain, split at accepted membership, image and Missing
        //◆  boundaries. Domains keep first-encounter presentation order; no cross-domain duration is invented.
        //◆  Latest applicable ReceiptTick supplies the image ONLY inside its original clipped window/sample span.
        //◆  All covering windows and equal-tick alternatives remain compact source indices. Equal coordinates use
        //◆  last recorded array order for rendering, never as inferred occurrence chronology. Nonidentical candidates
        //◆  within combined precision disclose image-selection uncertainty independently of timing uncertainty.
        //◆  Unrequested separations beyond bound precision are Between; shorter separations have no invented duration
        //◆  and mark the next displayed interval. Missing/invalid within-window time or unrepresentable duration is
        //◆  default, so Begin follows its existing pre-native Failed path (with original cut precedence).
        //◆ Borrow immutable source graphs instead of copying them per cell; bound interval/contributor allocation.
        //◇ One body, with read-only helpers: a pure kind writes no out/ref parameter, so the coordinate,
        //◇  mark and interval working sets stay fresh locals here.
        internal static ImmutableArray<TimelineInterval> Represented(ImmutableArray<WindowFact> windows)
        {
            var unrepresentable = default(ImmutableArray<TimelineInterval>);
            if (windows.IsDefault) return unrepresentable;
            int all = windows.Length;
            for (int i = 0; i < all; i++) if (!Representable(windows[i])) return unrepresentable;
            if (all == 0) return ImmutableArray<TimelineInterval>.Empty;

            int room = 0;
            int frameRoom = 0;
            for (int i = 0; i < all; i++)
            {
                WindowFact window = windows[i];
                int extents = window.Missing.IsDefault ? 0 : window.Missing.Length;
                room += 2 + window.Frames.Length + 2 * extents;
                frameRoom += window.Frames.Length + 1;
            }
            var coords = new long[room];
            var marked = new bool[room];
            var shown = new TimelineInterval[room];
            var own = new int[all];
            var slots = new TimelineContributor[frameRoom];
            int count = 0;
            long total = 0;
            bool earlierDomain = false;

            for (int lead = 0; lead < all; lead++)
            {
                string domain = windows[lead].From.ClockDomain;
                bool seen = false;
                for (int before = 0; before < lead; before++)
                    if (string.Equals(windows[before].From.ClockDomain, domain)) seen = true;
                if (seen) continue;

                int ownCount = 0;
                for (int i = 0; i < all; i++)
                    if (string.Equals(windows[i].From.ClockDomain, domain))
                    {
                        own[ownCount] = i;
                        ownCount++;
                    }

                int loose = 0;
                for (int o = 0; o < ownCount; o++)
                {
                    WindowFact window = windows[own[o]];
                    long from = window.From.ReceiptTick;
                    long to = window.To.ReceiptTick;
                    coords[loose] = from;
                    loose++;
                    coords[loose] = to;
                    loose++;
                    for (int f = 0; f < window.Frames.Length; f++)
                    {
                        long clipped = Clipped(window, window.Frames[f]);
                        if (clipped == NotApplicable) continue;
                        coords[loose] = clipped;
                        loose++;
                    }
                    if (window.Missing.IsDefault) continue;
                    for (int m = 0; m < window.Missing.Length; m++)
                    {
                        MissingExtent extent = window.Missing[m];
                        if (!Established(extent, domain)) continue;
                        long begins = extent.From.ReceiptTick;
                        if (begins > from && begins < to)
                        {
                            coords[loose] = begins;
                            loose++;
                        }
                        if (extent.To.ReceiptTick == long.MaxValue) continue;
                        long resumes = extent.To.ReceiptTick + 1;
                        if (resumes > from && resumes < to)
                        {
                            coords[loose] = resumes;
                            loose++;
                        }
                    }
                }
                for (int i = 1; i < loose; i++)
                {
                    long value = coords[i];
                    int at = i - 1;
                    while (at >= 0 && coords[at] > value)
                    {
                        coords[at + 1] = coords[at];
                        at--;
                    }
                    coords[at + 1] = value;
                }
                int unique = 0;
                for (int i = 0; i < loose; i++)
                {
                    if (unique != 0 && coords[i] == coords[unique - 1]) continue;
                    coords[unique] = coords[i];
                    unique++;
                }

                for (int i = 0; i < unique; i++) marked[i] = false;
                for (int a = 0; a < ownCount; a++)
                    for (int b = 0; b < ownCount; b++)
                    {
                        if (a == b) continue;
                        ObservationTime ends = windows[own[a]].To;
                        ObservationTime starts = windows[own[b]].From;
                        if (!Near(ends.ReceiptTick, starts.ReceiptTick, Allowance(ends, starts))) continue;
                        long later = Math.Max(ends.ReceiptTick, starts.ReceiptTick);
                        for (int i = 0; i < unique; i++) if (coords[i] == later) marked[i] = true;
                    }

                int produced = 0;
                for (int k = 0; k + 1 < unique; k++)
                {
                    long begins = coords[k];
                    long ends = coords[k + 1];
                    int first = -1;
                    int winnerWindow = -1;
                    int winnerFrame = -1;
                    long winnerTick = 0;
                    int filled = 0;
                    for (int o = 0; o < ownCount; o++)
                    {
                        int index = own[o];
                        WindowFact window = windows[index];
                        if (window.From.ReceiptTick > begins || window.To.ReceiptTick <= begins) continue;
                        if (first < 0) first = index;
                        long best = NotApplicable;
                        bool any = false;
                        for (int f = 0; f < window.Frames.Length; f++)
                        {
                            long clipped = Clipped(window, window.Frames[f]);
                            if (clipped == NotApplicable || clipped > begins) continue;
                            if (any && clipped <= best) continue;
                            best = clipped;
                            any = true;
                        }
                        if (!any)
                        {
                            slots[filled] = new TimelineContributor(index, -1);
                            filled++;
                            continue;
                        }
                        for (int f = 0; f < window.Frames.Length; f++)
                        {
                            if (Clipped(window, window.Frames[f]) != best) continue;
                            slots[filled] = new TimelineContributor(index, f);
                            filled++;
                            if (winnerWindow >= 0 && best < winnerTick) continue;
                            winnerWindow = index;
                            winnerFrame = f;
                            winnerTick = best;
                        }
                    }

                    if (first < 0)
                    {
                        if (Separated(windows, own, ownCount, begins, ends)) continue;
                        int nearest = Next(windows, own, ownCount, begins, ends);
                        if (nearest < 0) return unrepresentable;
                        if (Overflows(begins, ends, total)) return unrepresentable;
                        total += ends - begins;
                        shown[count + produced] = new TimelineInterval(nearest, windows[nearest].WindowId,
                            TimelineSegment.Between, -1, begins, ends, false, marked[k]);
                        produced++;
                        continue;
                    }

                    bool unsettled = false;
                    if (winnerWindow >= 0)
                    {
                        FrameReference chosen = windows[winnerWindow].Frames[winnerFrame];
                        for (int i = 0; i < filled; i++)
                        {
                            if (slots[i].Frame < 0) continue;
                            WindowFact holder = windows[slots[i].Window];
                            FrameReference other = holder.Frames[slots[i].Frame];
                            if (string.Equals(other.Identity, chosen.Identity)) continue;
                            if (!Near(Clipped(holder, other), winnerTick,
                                Allowance(other.Represented, chosen.Represented))) continue;
                            unsettled = true;
                        }
                    }
                    var contributors = new TimelineContributor[filled];
                    for (int i = 0; i < filled; i++) contributors[i] = slots[i];
                    int at = winnerWindow >= 0 ? winnerWindow : first;
                    if (Overflows(begins, ends, total)) return unrepresentable;
                    total += ends - begins;
                    shown[count + produced] = new TimelineInterval(at, windows[at].WindowId,
                        winnerWindow >= 0 ? TimelineSegment.Frame : TimelineSegment.Gap,
                        winnerWindow >= 0 ? winnerFrame : -1, begins, ends,
                        winnerWindow >= 0 && windows[winnerWindow].Frames[winnerFrame].Representation
                            == FrameRepresentation.Held,
                        marked[k], ImmutableArray.Create(contributors), unsettled);
                    produced++;
                }

                for (int i = 0; i < unique; i++)
                {
                    if (!marked[i]) continue;
                    bool disclosed = false;
                    for (int j = count; j < count + produced; j++) if (shown[j].Start == coords[i]) disclosed = true;
                    if (!disclosed) return unrepresentable;
                }
                if (produced == 0) continue;
                if (earlierDomain)
                {
                    TimelineInterval head = shown[count];
                    shown[count] = new TimelineInterval(head.Window, head.WindowId, head.Segment, head.Frame,
                        head.Start, head.End, head.Held, true, head.Contributors, head.UnestablishedSelection);
                }
                earlierDomain = true;
                count += produced;
            }

            var timeline = new TimelineInterval[count];
            for (int i = 0; i < count; i++) timeline[i] = shown[i];
            return ImmutableArray.Create(timeline);
        }

        //◆ No frame's clipped coordinate: a window's own From is a real coordinate, so this cannot be one.
        private const long NotApplicable = long.MinValue;

        //◆ Every bound and frame coordinate of one clock domain, ordered, with the window's own frames
        //◆  present: an absent window, bound, frame list or frame, a bound or frame of another domain, an empty
        //◆  domain and a To before its From leave the whole timeline unrepresentable.
        private static bool Representable(WindowFact window)
        {
            if (window == null || window.From == null || window.To == null) return false;
            if (string.IsNullOrEmpty(window.From.ClockDomain)) return false;
            if (!string.Equals(window.From.ClockDomain, window.To.ClockDomain)) return false;
            if (window.To.ReceiptTick < window.From.ReceiptTick) return false;
            if (window.Frames.IsDefault) return false;
            for (int f = 0; f < window.Frames.Length; f++)
            {
                FrameReference frame = window.Frames[f];
                if (frame == null || frame.Represented == null) return false;
                if (!string.Equals(frame.Represented.ClockDomain, window.From.ClockDomain)) return false;
            }
            return true;
        }

        //◆ An extent whose own ReceiptTick coordinates this window can compare at all, so a boundary may be
        //◆  split there; ReceiptTick is this process's own received time and is meaningful independently of
        //◆  SourceKnown, so SourceKnown is never consulted here. Any other extent discloses the whole window
        //◆  instead (FrameDisclosure).
        private static bool Established(MissingExtent extent, string domain)
        {
            if (extent == null || extent.From == null || extent.To == null) return false;
            return string.Equals(extent.From.ClockDomain, domain) && string.Equals(extent.To.ClockDomain, domain);
        }

        //◆ Where this window shows the frame: its ReceiptTick, from From for an earlier one; NotApplicable
        //◆  at or after To, so no footage trails the window.
        private static long Clipped(WindowFact window, FrameReference frame)
        {
            long tick = frame.Represented.ReceiptTick;
            if (tick >= window.To.ReceiptTick) return NotApplicable;
            return tick < window.From.ReceiptTick ? window.From.ReceiptTick : tick;
        }

        //◆ The combined bound precision of two coordinates, each counted as at least nothing and never
        //◆  overflowing: beyond it, their separation is established.
        private static long Allowance(ObservationTime one, ObservationTime other)
        {
            long first = one.Precision.Ticks < 0 ? 0 : one.Precision.Ticks;
            long second = other.Precision.Ticks < 0 ? 0 : other.Precision.Ticks;
            if (second > long.MaxValue - first) return long.MaxValue;
            return first + second;
        }

        //◆ True when the two coordinates are no further apart than `allowance`, so their order and the
        //◆  duration between them are not established; a separation the arithmetic cannot represent is established.
        private static bool Near(long one, long other, long allowance)
        {
            long low = Math.Min(one, other);
            long high = Math.Max(one, other);
            if (low < 0 && high > long.MaxValue + low) return false;
            return high - low <= allowance;
        }

        //◆ True when one window's To and another's From bound exactly this unrequested span and their
        //◆  separation is within their combined precision, so it has no established duration to show.
        private static bool Separated(ImmutableArray<WindowFact> windows, int[] own, int ownCount, long begins, long ends)
        {
            for (int a = 0; a < ownCount; a++)
                for (int b = 0; b < ownCount; b++)
                {
                    if (a == b) continue;
                    ObservationTime closed = windows[own[a]].To;
                    ObservationTime opens = windows[own[b]].From;
                    if (closed.ReceiptTick != begins || opens.ReceiptTick != ends) continue;
                    if (Near(begins, ends, Allowance(closed, opens))) return true;
                }
            return false;
        }

        //◆ The requested window this unrequested span runs up to: the first recorded one starting exactly
        //◆  at its end, otherwise the earliest-starting recorded window after its beginning.
        private static int Next(ImmutableArray<WindowFact> windows, int[] own, int ownCount, long begins, long ends)
        {
            for (int o = 0; o < ownCount; o++) if (windows[own[o]].From.ReceiptTick == ends) return own[o];
            int nearest = -1;
            for (int o = 0; o < ownCount; o++)
            {
                int index = own[o];
                if (windows[index].From.ReceiptTick <= begins) continue;
                if (nearest >= 0 && windows[index].From.ReceiptTick >= windows[nearest].From.ReceiptTick) continue;
                nearest = index;
            }
            return nearest;
        }

        //◆ True when this interval's own duration, or the timeline's running total with it, cannot be
        //◆  represented, so no invented or wrapped elapsed time can reach a consumer.
        private static bool Overflows(long begins, long ends, long total)
        {
            if (begins < 0 && ends > long.MaxValue + begins) return true;
            return ends - begins > long.MaxValue - total;
        }

        //◆ the represented intervals quantized to the decoded container's TimescaleHz with the one
        //◆  observed conversion model below, then compared sample by sample on presentation and duration, interior and
        //◆  accumulated timing included; equal count and total with different interior timing is TimingDiffers. No
        //◆  tolerance, per-rate table or total-only comparison.
        //◆ Current conversion model: each sample's duration is round-half-up(d_i x TimescaleHz / 10^7),
        //◆  d_i its represented duration in 100 ns units. Correct by one unit when the running written total would
        //◆  otherwise differ from the exact running total by strictly more than one unit: one less ahead, one more
        //◆  behind. Exactly one unit is kept. The last sample is never corrected and keeps plain round-half-up;
        //◆  presentations sum earlier written durations.
        //◇ This conversion model is observed behavior of this host's software H.264 baseline/NV12 MPEG-4 provider,
        //◇  not a universal provider/profile guarantee. Saved observations cover the product 960x600 at 4 fps and
        //◇  320x200 at 1/4/10/30 fps, with targeted drift and held-out product-shaped series. Exact experiment inputs,
        //◇  output tables, counts and raw evidence belong to the freeze evidence, not this rule.
        //◆ A mismatch disproves verification under this model; it does not prove irrecoverable accepted work.
        //◆  ExcessSamples answers an ExcessSamples decode; a decoded sample or decoded frame count unequal to
        //◆  the intervals answers CountDiffers. Unestablished answers whatever no comparison can be made for, so
        //◆  nothing is verified or contradicted: a missing timeline or decode, a decode that is not Decoded (nothing
        //◆  was counted), missing samples, a non-positive timescale, an empty timeline with no decoded sample (nothing
        //◆  to compare), a missing or empty interval or sample, or a running total x TimescaleHz the exact integer
        //◆  arithmetic cannot represent. Any sample that differs from the conversion answers TimingDiffers.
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

        //◆ round-half-up(units x timescale / 10^7) for positive units, without intermediate overflow.
        private static long Rounded(long units, long timescale)
        {
            return units / ObservedDuration.UnitsPerSecond * timescale + (units % ObservedDuration.UnitsPerSecond * timescale + ObservedDuration.UnitsPerSecond / 2) / ObservedDuration.UnitsPerSecond;
        }

    }
}
