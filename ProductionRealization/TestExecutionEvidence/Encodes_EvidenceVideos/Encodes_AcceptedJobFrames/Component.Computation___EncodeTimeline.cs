// ◆ The encode timeline: represented intervals from the accepted windows, and its comparison with the decoded samples.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class EncodeTimeline
    {
        // [Constraint] Coordinate union, once per clock domain, split at accepted membership, image and Missing
        //   boundaries. Domains keep first-encounter presentation order; no cross-domain duration is invented.
        //   Latest applicable ReceiptTick supplies the image ONLY inside its original clipped window/sample span.
        //   All covering windows and equal-tick alternatives remain compact source indices. Equal coordinates use
        //   last recorded array order for rendering, never as inferred occurrence chronology. Nonidentical candidates
        //   within combined precision disclose image-selection uncertainty independently of timing uncertainty.
        //   Unrequested separations beyond bound precision are Between; shorter separations have no invented duration
        //   and mark the next displayed interval. Missing/invalid within-window time or unrepresentable duration is
        //   default, so Begin follows its existing pre-native Failed path (with original cut precedence).
        // [Constraint] Two passes count exact interval/contributor arrays before constructing them; source graphs
        //   are borrowed, not copied per cell. Structural representability is not owner byte-capacity admission.
        internal static ImmutableArray<TimelineInterval> Represented(ImmutableArray<JobWindow> windows)
        {
            if (windows.IsDefault) return default(ImmutableArray<TimelineInterval>);
            long events = 0;
            for (int w = 0; w < windows.Length; w++)
            {
                JobWindow window = windows[w];
                if (window == null || window.From == null || window.To == null || window.Frames.IsDefault ||
                    !InDomain(window.From.ClockDomain, window.To) || string.IsNullOrEmpty(window.From.ClockDomain) ||
                    window.From.Precision.Ticks < 1 || window.To.Precision.Ticks < 1 || window.To.ReceiptTick < window.From.ReceiptTick)
                    return default(ImmutableArray<TimelineInterval>);
                for (int f = 0; f < window.Frames.Length; f++)
                {
                    JobFrame frame = window.Frames[f];
                    if (frame == null || frame.Occurrence == null || frame.Occurrence.Captured == null ||
                        !InDomain(window.From.ClockDomain, frame.Occurrence.Captured) || frame.Occurrence.Captured.Precision.Ticks < 1)
                        return default(ImmutableArray<TimelineInterval>);
                }
                events += 2L + window.Frames.Length + (window.Missing.IsDefault ? 0 : 2L * window.Missing.Length);
                if (events > int.MaxValue) return default(ImmutableArray<TimelineInterval>);
            }
            if (windows.Length == 0) return ImmutableArray<TimelineInterval>.Empty;
            return Arrange(windows, (int)events, 0, false);
        }

        private static ImmutableArray<TimelineInterval> Arrange(ImmutableArray<JobWindow> windows, int events, int capacity, bool filling)
        {
            var points = new long[events];
            var done = new bool[windows.Length];
            var built = new TimelineInterval[capacity];
            long intervals = 0, contributors = 0, duration = 0;
            {
                int output = 0;
                for (int first = 0; first < windows.Length; first++)
                {
                    if (done[first]) continue;
                    string domain = windows[first].From.ClockDomain;
                    int length = 0;
                    for (int w = first; w < windows.Length; w++)
                    {
                        JobWindow window = windows[w];
                        if (!InDomain(domain, window.From)) continue;
                        done[w] = true;
                        points[length++] = window.From.ReceiptTick;
                        points[length++] = window.To.ReceiptTick;
                        for (int f = 0; f < window.Frames.Length; f++)
                        {
                            long tick = window.Frames[f].Occurrence.Captured.ReceiptTick;
                            if (tick > window.From.ReceiptTick && tick < window.To.ReceiptTick) points[length++] = tick;
                        }
                        if (!window.Missing.IsDefault)
                            for (int m = 0; m < window.Missing.Length; m++)
                            {
                                EvidenceGap gap = window.Missing[m];
                                if (KnownGap(domain, gap))
                                {
                                    if (gap.From.ReceiptTick > window.From.ReceiptTick && gap.From.ReceiptTick < window.To.ReceiptTick) points[length++] = gap.From.ReceiptTick;
                                    // [Constraint] Missing's accepted end is inclusive; the first unaffected
                                    //   represented unit follows it.
                                    if (gap.To.ReceiptTick < long.MaxValue && gap.To.ReceiptTick + 1 > window.From.ReceiptTick && gap.To.ReceiptTick + 1 < window.To.ReceiptTick) points[length++] = gap.To.ReceiptTick + 1;
                                }
                            }
                    }
                    // In-place heapsort of locally allocated event coordinates, O(E log E), no source mutation.
                    int root = length / 2, limit = length;
                    while (limit > 1)
                    {
                        if (root > 0) root--;
                        else
                        {
                            limit--;
                            long exchanged = points[0]; points[0] = points[limit]; points[limit] = exchanged;
                        }
                        int at = root;
                        while (at * 2L + 1 < limit)
                        {
                            int child = at * 2 + 1;
                            if (child + 1 < limit && points[child] < points[child + 1]) child++;
                            if (points[at] >= points[child]) break;
                            long exchanged = points[at]; points[at] = points[child]; points[child] = exchanged;
                            at = child;
                        }
                    }
                    int unique = 0;
                    for (int i = 0; i < length; i++) if (i == 0 || points[i] != points[i - 1]) points[unique++] = points[i];
                    bool pending = output > 0;
                    for (int i = 0; i + 1 < unique; i++)
                    {
                        long start = points[i], end = points[i + 1];
                        decimal span = (decimal)end - start;
                        if (span > long.MaxValue) return default(ImmutableArray<TimelineInterval>);
                        int members = ContributorCount(windows, domain, start, end);
                        int selectedWindow = NextWindow(windows, domain, end, first), selectedFrame = -1;
                        TimelineSegment segment = members == 0 ? TimelineSegment.Between : TimelineSegment.Gap;
                        bool uncertainBoundary = pending || BoundaryUncertain(windows, domain, start);
                        if (members == 0 && span <= BoundaryPrecision(windows, domain, start, end)) { pending = true; continue; }
                        if (!filling)
                        {
                            intervals++;
                            contributors += members;
                            if (intervals > int.MaxValue || contributors > int.MaxValue || duration > long.MaxValue - (long)span) return default(ImmutableArray<TimelineInterval>);
                            duration += (long)span;
                            output++;
                        }
                        else
                        {
                            var covering = new TimelineContributor[members];
                            int at = 0;
                            long chosenTick = long.MinValue;
                            for (int w = 0; w < windows.Length; w++)
                            {
                                JobWindow window = windows[w];
                                if (!Covers(window, domain, start, end)) continue;
                                if (at == 0 && selectedFrame < 0) selectedWindow = w;
                                int latest = Latest(window, start);
                                if (latest < 0) covering[at++] = new TimelineContributor(w, -1);
                                else
                                {
                                    long tick = window.Frames[latest].Occurrence.Captured.ReceiptTick;
                                    for (int f = 0; f < window.Frames.Length; f++)
                                        if (window.Frames[f].Occurrence.Captured.ReceiptTick == tick)
                                        {
                                            covering[at++] = new TimelineContributor(w, f);
                                            if (selectedFrame < 0 || tick >= chosenTick) { selectedWindow = w; selectedFrame = f; chosenTick = tick; }
                                        }
                                }

                            }
                            if (selectedFrame >= 0) segment = TimelineSegment.Frame;
                            bool selection = false;
                            JobFrame chosen = selectedFrame < 0 ? null : windows[selectedWindow].Frames[selectedFrame];
                            for (int c = 0; c < covering.Length && chosen != null; c++)
                            {
                                TimelineContributor other = covering[c];
                                if (other.Frame < 0) continue;
                                JobFrame frame = windows[other.Window].Frames[other.Frame];
                                decimal distance = (decimal)chosen.Occurrence.Captured.ReceiptTick - frame.Occurrence.Captured.ReceiptTick;
                                decimal precision = (decimal)chosen.Occurrence.Captured.Precision.Ticks + frame.Occurrence.Captured.Precision.Ticks;
                                if (distance <= precision && !SameImage(chosen, frame)) selection = true;
                            }
                            built[output++] = new TimelineInterval(selectedWindow, windows[selectedWindow].WindowId, segment, selectedFrame, start, end,
                                chosen != null && chosen.Occurrence.Held, uncertainBoundary, ImmutableArray.Create(covering), selection);
                        }
                        pending = false;
                    }
                    // [Constraint] a zero-width trailing request still cannot establish a touch that has no displayed
                    //   disclosure.
                    if (unique == 1 && output > 0) pending = true;
                    if (unique > 0 && BoundaryUncertain(windows, domain, points[unique - 1])) pending = true;
                    if (pending) return default(ImmutableArray<TimelineInterval>);
                }

            }
            return filling ? ImmutableArray.Create(built) : Arrange(windows, events, (int)intervals, true);
        }

        private static bool Covers(JobWindow window, string domain, long start, long end)
        { return InDomain(domain, window.From) && window.From.ReceiptTick <= start && window.To.ReceiptTick >= end && window.To.ReceiptTick > window.From.ReceiptTick; }

        private static int Latest(JobWindow window, long start)
        {
            int result = -1;
            for (int f = 0; f < window.Frames.Length; f++)
                if (window.Frames[f].Occurrence.Captured.ReceiptTick <= start && (result < 0 || window.Frames[f].Occurrence.Captured.ReceiptTick >= window.Frames[result].Occurrence.Captured.ReceiptTick)) result = f;
            return result;
        }

        private static int ContributorCount(ImmutableArray<JobWindow> windows, string domain, long start, long end)
        {
            int count = 0;
            for (int w = 0; w < windows.Length; w++)
            {
                JobWindow window = windows[w];
                if (!Covers(window, domain, start, end)) continue;
                int latest = Latest(window, start);
                if (latest < 0) count++;
                else for (int f = 0; f < window.Frames.Length; f++)
                    if (window.Frames[f].Occurrence.Captured.ReceiptTick == window.Frames[latest].Occurrence.Captured.ReceiptTick) count++;
            }
            return count;
        }

        private static int NextWindow(ImmutableArray<JobWindow> windows, string domain, long end, int fallback)
        {
            int result = fallback;
            bool found = false;
            for (int w = 0; w < windows.Length; w++)
                if (InDomain(domain, windows[w].From) && windows[w].From.ReceiptTick >= end && (!found || windows[w].From.ReceiptTick < windows[result].From.ReceiptTick)) { result = w; found = true; }
            return result;
        }

        private static decimal BoundaryPrecision(ImmutableArray<JobWindow> windows, string domain, long start, long end)
        {
            long a = 0, b = 0;
            for (int w = 0; w < windows.Length; w++)
            {
                if (!InDomain(domain, windows[w].From)) continue;
                if (windows[w].To.ReceiptTick == start) a = Math.Max(a, windows[w].To.Precision.Ticks);
                if (windows[w].From.ReceiptTick == end) b = Math.Max(b, windows[w].From.Precision.Ticks);
            }
            return (decimal)a + b;
        }

        private static bool BoundaryUncertain(ImmutableArray<JobWindow> windows, string domain, long start)
        {
            for (int a = 0; a < windows.Length; a++)
            {
                if (!InDomain(domain, windows[a].From)) continue;
                for (int b = 0; b < windows.Length; b++)
                {
                    if (a == b || !InDomain(domain, windows[b].From)) continue;
                    long from = windows[a].From.ReceiptTick, to = windows[b].To.ReceiptTick;
                    decimal delta = (decimal)from - to;
                    decimal precision = (decimal)windows[a].From.Precision.Ticks + windows[b].To.Precision.Ticks;
                    if ((start == Math.Max(from, to)) && delta >= -precision && delta <= precision) return true;
                }
            }
            return false;
        }

        private static bool KnownGap(string domain, EvidenceGap gap)
        { return gap != null && gap.From != null && gap.To != null && gap.From.SourceKnown && gap.To.SourceKnown && InDomain(domain, gap.From) && InDomain(domain, gap.To) && gap.To.ReceiptTick >= gap.From.ReceiptTick; }

        private static bool SameImage(JobFrame a, JobFrame b)
        {
            if (ReferenceEquals(a, b)) return true;
            EvidenceReference x = a.Item, y = b.Item;
            SourceOccurrence p = a.Occurrence, q = b.Occurrence;
            if (x == null || y == null || p.Binding == null || q.Binding == null || x.ExecutionId != y.ExecutionId || x.ItemId != y.ItemId ||
                x.InventoryRevision != y.InventoryRevision || x.Generation != y.Generation || x.Length != y.Length || x.Sha256 != y.Sha256 ||
                p.OccurrenceId != q.OccurrenceId || p.Held != q.Held || p.Binding.Length != q.Binding.Length || p.Binding.Sha256 != q.Binding.Sha256) return false;
            if (!ReferenceEquals(p.Session, q.Session) && (p.Session == null || q.Session == null || p.Session.SessionId != q.Session.SessionId || p.Session.Occurrence != q.Session.Occurrence)) return false;
            ObservationTime t = p.Captured, u = q.Captured;
            return t.ClockDomain == u.ClockDomain && t.SourceKnown == u.SourceKnown && t.SourceTick == u.SourceTick && t.ReceiptTick == u.ReceiptTick &&
                t.UtcDisposition == u.UtcDisposition && t.UtcBefore == u.UtcBefore && t.UtcAfter == u.UtcAfter && t.Shape == u.Shape && t.Precision == u.Precision;
        }

        // [Constraint] the represented intervals quantized to the decoded container's TimescaleHz with the one
        //   observed conversion model below, then compared sample by sample on presentation and duration, interior and
        //   accumulated timing included; equal count and total with different interior timing is TimingDiffers. No
        //   tolerance, per-rate table or total-only comparison.
        // [Constraint] Current conversion model: each sample's duration is round-half-up(d_i x TimescaleHz / 10^7),
        //   d_i its represented duration in 100 ns units. Correct by one unit when the running written total would
        //   otherwise differ from the exact running total by strictly more than one unit: one less ahead, one more
        //   behind. Exactly one unit is kept. The last sample is never corrected and keeps plain round-half-up;
        //   presentations sum earlier written durations. This is observed behavior of this host's software H.264
        //   baseline/NV12 MPEG-4 provider, not a universal provider/profile guarantee. Saved observations cover the
        //   product 960x600 at 4 fps and 320x200 at 1/4/10/30 fps, with targeted drift and held-out product-shaped
        //   series. Exact experiment inputs, output tables, counts and raw evidence belong to the freeze evidence, not
        //   this rule. A mismatch disproves verification under this model; it does not prove irrecoverable accepted
        //   work. ExcessSamples answers an ExcessSamples decode; a decoded sample or decoded frame count unequal to
        //   the intervals answers CountDiffers. Unestablished answers whatever no comparison can be made for, so
        //   nothing is verified or contradicted: a missing timeline or decode, a decode that is not Decoded (nothing
        //   was counted), missing samples, a non-positive timescale, an empty timeline with no decoded sample (nothing
        //   to compare), a missing or empty interval or sample, or a running total x TimescaleHz the exact integer
        //   arithmetic cannot represent. Any sample that differs from the conversion answers TimingDiffers.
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

    }
}
