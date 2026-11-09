//◆ Scope: Derives visible disclosure cards, borders and bands for represented intervals.
//◆ Best-known arts: pure presentation policy; explicit provenance.
//◇ Minimal sufficiency: disclosures follow the timeline; no separate rendering state.
using System.Collections.Immutable;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class FrameDisclosure
    {
        //◆ Invariant:    Between uses a near-black card and carries no held or Missing mark. Gap uses the striped
        //◆               no-footage card. A held Frame keeps its amber border.
        //◆ Invariant:    Every interval with UnestablishedBoundary gets magenta, including Between. Otherwise blue
        //◆               marks the first Frame or Gap after a membership transition. Cyan marks unestablished image
        //◆               selection separately. The presentation carries no text or fabricated image.
        //◆ BoundInference:
        //◆   From:       A red Missing band on a Frame or Gap.
        //◆   Warrants:   Some established window or attempt loss reaches that interval, or extent comparison is
        //◆               unestablished. Coverage may be incomplete at the interval's granularity while accepted footage
        //◆               remains visible.
        //◆   LeavesOpen: Whether footage is absent or every point in the interval was lost.
        //◆ BoundInference:
        //◆   From:       Default or empty loss extents for a covered window.
        //◆   Warrants:   Default warns conservatively. Empty means no established extent of this kind and adds no
        //◆               warning.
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

        //◆ Invariant:    For every covering window and the attempt's own authored loss, a known extent overlaps when
        //◆               the interval starts at or before the last covered ReceiptTick and ends after the first. The
        //◆               receipt axis remains comparable regardless of SourceKnown.
        //◆ BoundInference:
        //◆   From:       Missing, absent or another-domain extents that cannot be compared.
        //◆   Warrants:   A conservative Missing warning throughout the covering window.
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

        private static bool Overlaps(TimelineInterval interval, MissingExtent extent, string domain)
        {
            if (extent == null || extent.From == null || extent.To == null) return true;
            if (!string.Equals(extent.From.ClockDomain, domain)) return true;
            if (!string.Equals(extent.To.ClockDomain, domain)) return true;
            return interval.Start <= extent.To.ReceiptTick && interval.End > extent.From.ReceiptTick;
        }

        //◆ BoundInference:
        //◆   From:       The first Frame or Gap after changed covering-window membership or a Between interval.
        //◆   Warrants:   A membership transition. The timeline's first interval has no preceding transition.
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
