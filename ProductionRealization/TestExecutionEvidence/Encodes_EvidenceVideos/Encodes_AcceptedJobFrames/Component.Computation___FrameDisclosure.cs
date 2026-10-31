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
        { throw new System.NotImplementedException(); }

        internal static Disclosures For(TimelineInterval interval, ImmutableArray<WindowFact> windows, bool firstOfWindow)
        { throw new System.NotImplementedException(); }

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
