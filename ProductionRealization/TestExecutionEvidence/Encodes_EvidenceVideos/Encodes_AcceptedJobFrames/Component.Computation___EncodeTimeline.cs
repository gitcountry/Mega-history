//◆ Scope: Derives represented intervals and compares them with decoded samples.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class EncodeTimeline
    {
        //◆ Invariant:    Represented forms one coordinate union per clock domain, split at membership, image and
        //◆               Missing boundaries. Domains follow first-encounter order without cross-domain duration.
        //◆ Invariant:    The latest applicable ReceiptTick supplies the image only inside its original clipped window
        //◆               and sample span. Compact source indices keep all covering windows and equal-tick alternatives.
        //◆ BoundInference:
        //◆   From:       Equal image coordinates or nonidentical candidates within combined precision.
        //◆   Warrants:   Last recorded order renders equal coordinates. Nonidentical candidates within precision
        //◆               disclose image-selection uncertainty separately from timing.
        //◆ BoundInference:
        //◆   From:       An unrequested separation.
        //◆   Warrants:   Between when it exceeds bound precision. A shorter separation has no established duration and
        //◆               marks the next displayed interval.
        //◆ BoundInference:
        //◆   From:       Missing or invalid within-window time, or unrepresentable duration.
        //◆   Warrants:   The default timeline. Begin refuses before native work, with the original cut taking
        //◆               precedence.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep compact indices into immutable source graphs and bounded fresh working sets.
        //◇   Because:    Repeated graph copies per cell would duplicate the accepted observations.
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

        //◆ BoundInference:
        //◆   From:       The NotApplicable coordinate.
        //◆   Warrants:   No frame applies. A window's actual From remains a valid coordinate.
        private const long NotApplicable = long.MinValue;

        //◆ Precondition: Every window, bound, frame list and frame is present. Bounds and frame coordinates share one
        //◆               nonempty clock domain, and To follows or equals From.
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

        //◆ Invariant:    Comparable ReceiptTick bounds split the window even if SourceKnown is false. An uncomparable
        //◆               extent warns over the whole window in FrameDisclosure.
        private static bool Established(MissingExtent extent, string domain)
        {
            if (extent == null || extent.From == null || extent.To == null) return false;
            return string.Equals(extent.From.ClockDomain, domain) && string.Equals(extent.To.ClockDomain, domain);
        }

        //◆ BoundInference:
        //◆   From:       A frame's ReceiptTick relative to the window.
        //◆   Warrants:   Earlier frames can apply at From. At or after To the frame is NotApplicable, with no trailing
        //◆               footage.
        private static long Clipped(WindowFact window, FrameReference frame)
        {
            long tick = frame.Represented.ReceiptTick;
            if (tick >= window.To.ReceiptTick) return NotApplicable;
            return tick < window.From.ReceiptTick ? window.From.ReceiptTick : tick;
        }

        //◆ Invariant:    Combined precision adds nonnegative allowances without overflow. Separation beyond the
        //◆               allowance is established.
        private static long Allowance(ObservationTime one, ObservationTime other)
        {
            long first = one.Precision.Ticks < 0 ? 0 : one.Precision.Ticks;
            long second = other.Precision.Ticks < 0 ? 0 : other.Precision.Ticks;
            if (second > long.MaxValue - first) return long.MaxValue;
            return first + second;
        }

        //◆ BoundInference:
        //◆   From:       Coordinates within allowance.
        //◆   Warrants:   Their ordering and separation duration are unestablished. An arithmetically unrepresentable
        //◆               separation exceeds the allowance.
        private static bool Near(long one, long other, long allowance)
        {
            long low = Math.Min(one, other);
            long high = Math.Max(one, other);
            if (low < 0 && high > long.MaxValue + low) return false;
            return high - low <= allowance;
        }

        //◆ BoundInference:
        //◆   From:       A window To and another window From bound the unrequested span within combined precision.
        //◆   Warrants:   There is no established duration to display.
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

        //◆ Invariant:    An unrequested span points to the first recorded window starting exactly at its end, or the
        //◆               earliest-starting recorded window after its beginning.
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

        //◆ BoundInference:
        //◆   From:       The interval duration or its addition to the running total cannot be represented.
        //◆   Warrants:   The timeline must refuse rather than publish invented elapsed time.
        private static bool Overflows(long begins, long ends, long total)
        {
            if (begins < 0 && ends > long.MaxValue + begins) return true;
            return ends - begins > long.MaxValue - total;
        }

        //◆ Invariant:    A final interval over one second reserves up to one nominal period for a closing sample.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Leave ordinary samples of one second or less as drawn.
        //◇   Because:    The early-end behavior is already confined to the last second in those files.
        //◇ CiteReliedOnFact:
        //◇   Source:     Local Chrome and Edge playback of the archived GIGA failure video.
        //◇   Fact:       Seeking inside a long final sample can end playback immediately. A following sample
        //◇               allows playback to continue through the hold.
        internal static long ClosingSampleDuration(ImmutableArray<TimelineInterval> represented, int framesPerSecond)
        {
            if (represented.IsDefaultOrEmpty || framesPerSecond <= 0) return 0;
            long period = ObservedDuration.UnitsPerSecond / framesPerSecond;
            TimelineInterval last = represented[represented.Length - 1];
            long duration = last.End - last.Start;
            return duration > ObservedDuration.UnitsPerSecond ? Math.Min(period, duration / 2) : 0;
        }

        //◆ Invariant:    Compare checks each sample's quantized presentation and duration, including any closing
        //◆               sample. Equal totals or counts cannot substitute for interior timing.
        //◆ Invariant:    The conversion rounds half up from represented 100 ns units. Adjust one unit toward the exact
        //◆               running total only when the difference would exceed one unit. The last duration keeps plain
        //◆               rounding, and presentation sums earlier written durations.
        //◇ CiteReliedOnFact:
        //◇   Source:     Recorded software H.264 Baseline/NV12 MPEG-4 sink observations.
        //◇   Fact:       The observed product 960x600 at 4 fps and 320x200 at 1/4/10/30 fps, including targeted drift
        //◇               and held-out series, support this model for the observed host. The saved sink rows and freeze
        //◇               evidence preserve the exact inputs and results.
        //◆ BoundInference:
        //◆   From:       A differing presentation or duration under this conversion.
        //◆   Warrants:   TimingDiffers and verification is unestablished.
        //◆   LeavesOpen: Whether the accepted work is irrecoverable.
        //◆ BoundInference:
        //◆   From:       An excess decode or count that contradicts the interval and closing sample count.
        //◆   Warrants:   ExcessSamples for the excess decode, otherwise CountDiffers for a counted mismatch.
        //◆ BoundInference:
        //◆   From:       A missing or empty timeline, interval or sample, unavailable counted decode, invalid timescale
        //◆               or arithmetic beyond representation.
        //◆   Warrants:   Unestablished without verified timing or a positive contradiction.
        internal static TimelineVerdict Compare(ImmutableArray<TimelineInterval> represented, DecodeBackOutcome decoded,
            long closingSampleDuration = 0)
        {
            if (decoded != null && decoded.Status == DecodeBackStatus.ExcessSamples) return TimelineVerdict.ExcessSamples;
            if (represented.IsDefault || decoded == null || decoded.Status != DecodeBackStatus.Decoded || decoded.Samples.IsDefault || decoded.TimescaleHz <= 0) return TimelineVerdict.Unestablished;
            int expected = represented.Length + (closingSampleDuration > 0 ? 1 : 0);
            if (decoded.Samples.Length != expected || decoded.DecodedFrames != expected) return TimelineVerdict.CountDiffers;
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
            int last = represented.Length - 1;
            for (int i = 0; i < expected; i++)
            {
                TimelineInterval interval = represented[Math.Min(i, last)];
                DecodedSample sample = decoded.Samples[i];
                if (sample == null) return TimelineVerdict.Unestablished;
                long units = i > last ? closingSampleDuration
                    : interval.End - interval.Start - (i == last ? closingSampleDuration : 0);
                long duration = Rounded(units, timescale);
                cumulative += units;
                long whole = cumulative / ObservedDuration.UnitsPerSecond * timescale + cumulative % ObservedDuration.UnitsPerSecond * timescale / ObservedDuration.UnitsPerSecond;
                bool fractional = cumulative % ObservedDuration.UnitsPerSecond * timescale % ObservedDuration.UnitsPerSecond != 0;
                long ahead = point + duration - whole;
                if (i < expected - 1)
                {
                    if (ahead >= 2) duration -= 1;
                    else if (ahead <= (fractional ? -1 : -2)) duration += 1;
                }
                if (sample.Presentation != point || sample.Duration != duration) return TimelineVerdict.TimingDiffers;
                point += duration;
            }
            return TimelineVerdict.Matches;
        }

        //◆ Invariant:    Positive units are converted by round-half-up(units x timescale / 10^7) without intermediate
        //◆               overflow.
        private static long Rounded(long units, long timescale)
        {
            return units / ObservedDuration.UnitsPerSecond * timescale + (units % ObservedDuration.UnitsPerSecond * timescale + ObservedDuration.UnitsPerSecond / 2) / ObservedDuration.UnitsPerSecond;
        }

    }
}
