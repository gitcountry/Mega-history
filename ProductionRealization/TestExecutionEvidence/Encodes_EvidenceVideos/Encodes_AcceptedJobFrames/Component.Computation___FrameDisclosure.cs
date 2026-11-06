//◆ Derives visible disclosure cards, borders and bands for represented intervals.
//◆ Best-known arts: pure presentation policy; explicit provenance.
//◇ Minimal sufficiency: disclosures follow the timeline; no separate rendering state.
using System.Collections.Immutable;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class FrameDisclosure
    {
        //◆ The presentation policy: a Between interval is a plain near-black card with no held border and
        //◆  no Missing band (unrequested time is not lost footage); a Gap is the striped no-footage card; a held Frame
        //◆  keeps an amber border; a Frame or Gap that a known Missing extent of ANY covering window, or an attempt's
        //◆  own authored loss, overlaps (compared at ReceiptTick, inclusive end, regardless of SourceKnown), and every
        //◆  Frame or Gap covered by a window with an uncomparable extent (absent, another clock domain) or missing
        //◆  (default) extents, carries the red Missing band; any interval with UnestablishedBoundary, a Between
        //◆  included, carries the magenta boundary band, and otherwise the first Frame or Gap after a membership
        //◆  transition carries the blue boundary band. Separate cyan marks unestablished image selection; it never
        //◆  claims a temporal boundary. No text and no fabricated image.
        internal static Disclosures For(TimelineInterval interval, WindowFact window, bool firstOfWindow)
        {
            return For(interval, window, ImmutableArray<MissingExtent>.Empty, firstOfWindow);
        }

        //◆ `losses` is this attempt's own frozen ProcessVideoRequest.Losses: the observed envelopes of known
        //◆  BrowserFrames losses (GapKind.Missing, so counted and sourced), retained with the job and not filtered
        //◆  to any window. An envelope discloses the Missing band on every represented interval its own receipt
        //◆  span reaches. The band WARNS that this displayed span's coverage is not established as complete; it
        //◆  never asserts that the footage shown is absent, and it never asserts that every time in the interval
        //◆  was lost. Unlike a window's own Missing extent, a loss envelope inserts no boundary into the
        //◆  represented timeline (EncodeTimeline.Represented takes windows only), so a partially overlapping
        //◆  envelope warns across the whole interval it reaches: that is the envelope's own granularity, not a
        //◆  narrower claim withheld. A default `losses` is unestablished and conservatively Missing everywhere,
        //◆  exactly like a default window.Missing; empty is an observed "none of those" and discloses nothing.
        //◇ Not split because the verification route recomputes this same represented timeline from windows
        //◇  alone and compares its length with the decoded sample count; a losses-driven split would have to
        //◇  reach that route too, not just these three call sites.
        internal static Disclosures For(TimelineInterval interval, WindowFact window, ImmutableArray<MissingExtent> losses, bool firstOfWindow)
        {
            return Shown(interval, Missing(interval, window, losses), firstOfWindow);
        }

        internal static Disclosures For(TimelineInterval interval, ImmutableArray<WindowFact> windows, bool firstOfWindow)
        {
            return For(interval, windows, ImmutableArray<MissingExtent>.Empty, firstOfWindow);
        }

        internal static Disclosures For(TimelineInterval interval, ImmutableArray<WindowFact> windows,
            ImmutableArray<MissingExtent> losses, bool firstOfWindow)
        {
            bool missing = false;
            if (!windows.IsDefault && !interval.Contributors.IsDefault)
                for (int i = 0; i < interval.Contributors.Length; i++)
                {
                    int at = interval.Contributors[i].Window;
                    if (at < 0 || at >= windows.Length) continue;
                    if (Missing(interval, windows[at], losses)) missing = true;
                }
            return Shown(interval, missing, firstOfWindow);
        }

        //◆ One mapping from the interval's own facts and that one Missing answer, so every overload
        //◆  discloses the same thing for the same interval: only the covering windows and losses they are given differ.
        private static Disclosures Shown(TimelineInterval interval, bool missing, bool firstOfWindow)
        {
            DisclosureBoundary unestablished = interval.UnestablishedBoundary
                ? DisclosureBoundary.Unestablished : DisclosureBoundary.None;
            if (interval.Segment == TimelineSegment.Between)
                return new Disclosures(DisclosureCard.Between, false, false, unestablished, interval.UnestablishedSelection);
            return new Disclosures(interval.Segment == TimelineSegment.Gap ? DisclosureCard.Gap : DisclosureCard.None,
                interval.Segment == TimelineSegment.Frame && interval.Held, missing,
                interval.UnestablishedBoundary ? DisclosureBoundary.Unestablished
                    : firstOfWindow ? DisclosureBoundary.Window : DisclosureBoundary.None,
                interval.UnestablishedSelection);
        }

        //◆ A known extent of this window, or an attempt's own authored loss, overlaps the interval when the
        //◆  interval begins at or before the extent's last covered ReceiptTick and ends after its first; an extent
        //◆  this window cannot compare at all (absent, another clock domain) or missing (default) extents cover the
        //◆  whole window instead. ReceiptTick is this process's own received time and is meaningful independently of
        //◆  SourceKnown, so SourceKnown is never consulted here.
        private static bool Missing(TimelineInterval interval, WindowFact window, ImmutableArray<MissingExtent> losses)
        {
            if (window == null) return true;
            if (window.Missing.IsDefault) return true;
            string domain = window.From == null ? null : window.From.ClockDomain;
            for (int i = 0; i < window.Missing.Length; i++)
                if (Overlaps(interval, window.Missing[i], domain)) return true;
            if (losses.IsDefault) return true;
            for (int i = 0; i < losses.Length; i++)
                if (Overlaps(interval, losses[i], domain)) return true;
            return false;
        }

        //◆ True when `extent` is comparable in `domain` and its own ReceiptTick span reaches `interval`;
        //◆  an extent this comparison cannot make at all (absent, another clock domain) answers true (conservative),
        //◆  never false.
        private static bool Overlaps(TimelineInterval interval, MissingExtent extent, string domain)
        {
            if (extent == null || extent.From == null || extent.To == null) return true;
            if (!string.Equals(extent.From.ClockDomain, domain)) return true;
            if (!string.Equals(extent.To.ClockDomain, domain)) return true;
            return interval.Start <= extent.To.ReceiptTick && interval.End > extent.From.ReceiptTick;
        }

        //◆ For each interval: whether it is the first Frame or Gap of its window after a transition (a
        //◆  different covering-window membership, or a Between, precedes it); never the timeline's first interval.
        internal static ImmutableArray<bool> FirstOfWindow(ImmutableArray<TimelineInterval> timeline)
        {
            var first = new bool[timeline.Length];
            for (int i = 1; i < timeline.Length; i++)
                first[i] = timeline[i].Segment != TimelineSegment.Between && (!SameMembership(timeline[i - 1], timeline[i]) || timeline[i - 1].Segment == TimelineSegment.Between);
            return ImmutableArray.Create(first);
        }

        private static bool SameMembership(TimelineInterval a, TimelineInterval b)
        {
            int x = 0, y = 0;
            while (x < a.Contributors.Length && y < b.Contributors.Length)
            {
                int first = a.Contributors[x].Window, second = b.Contributors[y].Window;
                if (first != second) return false;
                while (x < a.Contributors.Length && a.Contributors[x].Window == first) x++;
                while (y < b.Contributors.Length && b.Contributors[y].Window == second) y++;
            }
            return x == a.Contributors.Length && y == b.Contributors.Length;
        }
    }
}
