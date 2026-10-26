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
        //   keeps an amber border; a Frame or Gap that a known Missing extent of its window overlaps (compared at
        //   ReceiptTick, inclusive end), and every Frame or Gap of a window with an unestablished extent or missing
        //   (default) extents, carries the red Missing band; any interval with UnestablishedBoundary, a Between
        //   included, carries the magenta boundary band, and otherwise the first Frame or Gap of a window after a
        //   transition carries the blue boundary band. No text and no fabricated image.
        internal static Disclosures For(TimelineInterval interval, JobWindow window, bool firstOfWindow)
        {
            DisclosureBoundary boundary = interval.UnestablishedBoundary ? DisclosureBoundary.Unestablished : firstOfWindow ? DisclosureBoundary.Window : DisclosureBoundary.None;
            if (interval.Segment == TimelineSegment.Between) return new Disclosures(DisclosureCard.Between, false, false, interval.UnestablishedBoundary ? DisclosureBoundary.Unestablished : DisclosureBoundary.None);
            DisclosureCard card = interval.Segment == TimelineSegment.Gap ? DisclosureCard.Gap : DisclosureCard.None;
            return new Disclosures(card, interval.Segment == TimelineSegment.Frame && interval.Held, MissingOver(window, interval), boundary);
        }

        // [Constraint] For each interval: whether it is the first Frame or Gap of its window after a transition (a
        //   different window, or a Between, precedes it); never the timeline's first interval.
        internal static ImmutableArray<bool> FirstOfWindow(ImmutableArray<TimelineInterval> timeline)
        {
            var first = new bool[timeline.Length];
            for (int i = 1; i < timeline.Length; i++)
                first[i] = timeline[i].Segment != TimelineSegment.Between && (timeline[i - 1].Window != timeline[i].Window || timeline[i - 1].Segment == TimelineSegment.Between);
            return ImmutableArray.Create(first);
        }

        private static bool MissingOver(JobWindow window, TimelineInterval interval)
        {
            if (window.Missing.IsDefault) return true;
            for (int i = 0; i < window.Missing.Length; i++)
            {
                EvidenceGap gap = window.Missing[i];
                if (gap == null || gap.From == null || gap.To == null || !gap.From.SourceKnown || !gap.To.SourceKnown) return true;
                if (gap.From.ReceiptTick < interval.End && interval.Start <= gap.To.ReceiptTick) return true;
            }
            return false;
        }
    }
}
