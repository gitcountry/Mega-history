// ◆ The visible disclosures of represented intervals: which card, border and bands each encoded sample carries, and
//   which interval begins a window.
using System.Collections.Immutable;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class FrameDisclosure
    {
        // [Constraint] The presentation policy: a Between interval is a plain near-black card with no held border and
        //   no Missing band (unrequested time is not lost footage); a Gap is the striped no-footage card; a held Frame
        //   keeps an amber border; a Frame or Gap that a known Missing extent of ANY covering window overlaps (compared
        //   at ReceiptTick, inclusive end), and every Frame or Gap covered by a window with an unestablished extent or
        //   missing (default) extents, carries the red Missing band; any interval with UnestablishedBoundary, a Between
        //   included, carries the magenta boundary band, and otherwise the first Frame or Gap after a membership
        //   transition carries the blue boundary band. Separate cyan marks unestablished image selection; it never
        //   claims a temporal boundary. No text and no fabricated image.
        internal static Disclosures For(TimelineInterval interval, JobWindow window, bool firstOfWindow)
        { return For(interval, ImmutableArray.Create(window), firstOfWindow, true); }

        internal static Disclosures For(TimelineInterval interval, ImmutableArray<JobWindow> windows, bool firstOfWindow)
        { return For(interval, windows, firstOfWindow, false); }

        private static Disclosures For(TimelineInterval interval, ImmutableArray<JobWindow> windows, bool firstOfWindow, bool singleWindow)
        {
            DisclosureBoundary boundary = interval.UnestablishedBoundary ? DisclosureBoundary.Unestablished : firstOfWindow ? DisclosureBoundary.Window : DisclosureBoundary.None;
            if (interval.Segment == TimelineSegment.Between) return new Disclosures(DisclosureCard.Between, false, false, interval.UnestablishedBoundary ? DisclosureBoundary.Unestablished : DisclosureBoundary.None);
            DisclosureCard card = interval.Segment == TimelineSegment.Gap ? DisclosureCard.Gap : DisclosureCard.None;
            bool missing = false;
            for (int c = 0; c < interval.Contributors.Length; c++)
                if (MissingOver(windows[singleWindow ? 0 : interval.Contributors[c].Window], interval)) missing = true;
            return new Disclosures(card, interval.Segment == TimelineSegment.Frame && interval.Held, missing, boundary, interval.UnestablishedSelection);
        }

        // [Constraint] For each interval: whether it is the first Frame or Gap of its window after a transition (a
        //   different covering-window membership, or a Between, precedes it); never the timeline's first interval.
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

        private static bool MissingOver(JobWindow window, TimelineInterval interval)
        {
            if (window.Missing.IsDefault) return true;
            for (int i = 0; i < window.Missing.Length; i++)
            {
                EvidenceGap gap = window.Missing[i];
                if (gap == null || gap.From == null || gap.To == null || !gap.From.SourceKnown || !gap.To.SourceKnown ||
                    gap.From.ClockDomain != window.From.ClockDomain || gap.To.ClockDomain != window.From.ClockDomain || gap.To.ReceiptTick < gap.From.ReceiptTick) return true;
                if (gap.From.ReceiptTick < interval.End && interval.Start <= gap.To.ReceiptTick) return true;
            }
            return false;
        }
    }
}
