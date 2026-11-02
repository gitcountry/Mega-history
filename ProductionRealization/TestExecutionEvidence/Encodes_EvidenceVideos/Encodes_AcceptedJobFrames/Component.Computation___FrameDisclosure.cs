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
        //◆  keeps an amber border; a Frame or Gap that a known Missing extent of ANY covering window overlaps (compared
        //◆  at ReceiptTick, inclusive end), and every Frame or Gap covered by a window with an unestablished extent or
        //◆  missing (default) extents, carries the red Missing band; any interval with UnestablishedBoundary, a Between
        //◆  included, carries the magenta boundary band, and otherwise the first Frame or Gap after a membership
        //◆  transition carries the blue boundary band. Separate cyan marks unestablished image selection; it never
        //◆  claims a temporal boundary. No text and no fabricated image.
        internal static Disclosures For(TimelineInterval interval, WindowFact window, bool firstOfWindow)
        {
            return Shown(interval, Missing(interval, window), firstOfWindow);
        }

        internal static Disclosures For(TimelineInterval interval, ImmutableArray<WindowFact> windows, bool firstOfWindow)
        {
            bool missing = false;
            if (!windows.IsDefault && !interval.Contributors.IsDefault)
                for (int i = 0; i < interval.Contributors.Length; i++)
                {
                    int at = interval.Contributors[i].Window;
                    if (at < 0 || at >= windows.Length) continue;
                    if (Missing(interval, windows[at])) missing = true;
                }
            return Shown(interval, missing, firstOfWindow);
        }

        //◆ One mapping from the interval's own facts and that one Missing answer, so both overloads
        //◆  disclose the same thing for the same interval: only the covering windows they are given differ.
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

        //◆ A known extent of this window overlaps the interval when the interval begins at or before the
        //◆  extent's last covered ReceiptTick and ends after its first; an extent this window cannot establish
        //◆  (absent, not SourceKnown, another clock domain) or missing extents cover the whole window instead.
        private static bool Missing(TimelineInterval interval, WindowFact window)
        {
            if (window == null) return true;
            if (window.Missing.IsDefault) return true;
            string domain = window.From == null ? null : window.From.ClockDomain;
            for (int i = 0; i < window.Missing.Length; i++)
            {
                MissingExtent extent = window.Missing[i];
                if (extent == null || extent.From == null || extent.To == null) return true;
                if (!extent.From.SourceKnown || !extent.To.SourceKnown) return true;
                if (!string.Equals(extent.From.ClockDomain, domain)) return true;
                if (!string.Equals(extent.To.ClockDomain, domain)) return true;
                if (interval.Start <= extent.To.ReceiptTick && interval.End > extent.From.ReceiptTick) return true;
            }
            return false;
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
