//◆ Scope: Represented frame intervals of an encode and the timeline comparison verdict.
using System.Collections.Immutable;
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ BoundInference:
    //◆   From:       Frame, Gap or Between.
    //◆   Warrants:   Frame shows an applicable accepted image. Gap is requested time without one. Between is
    //◆               established unrequested time outside every accepted window within one clock domain.
    internal enum TimelineSegment { Frame, Gap, Between }

    //◆ BoundInference:
    //◆   From:       Frame = -1 in a contributor.
    //◆   Warrants:   The covering window has no applicable accepted image. Multiple entries preserve distinct
    //◆               equal-tick alternatives by source index.
    internal readonly struct TimelineContributor
    {
        internal TimelineContributor(int window, int frame) { Window = window; Frame = frame; }
        internal int Window { get; }
        internal int Frame { get; }
    }

    //◆ Invariant:    An interval has a positive represented ReceiptTick span in one domain. Window and Frame select the
    //◆               rendered source, a covering window for Gap or the next requested window for Between. Contributors
    //◆               retains all covering windows and applicable occurrences by reference to the immutable job's
    //◆               bounds, missing extents, clamping and provenance.
    //◆ BoundInference:
    //◆   From:       UnestablishedBoundary or UnestablishedSelection.
    //◆   Warrants:   The first marks timing uncertainty. The second marks nonidentical images whose order is unresolved
    //◆               at available precision. Stable array order is a rendering convention.
    //◆   LeavesOpen: The source chronology of those alternatives.
    internal sealed class TimelineInterval
    {
        internal TimelineInterval(int window, string windowId, TimelineSegment segment, int frame, long start, long end, bool held, bool unestablishedBoundary)
            : this(window, windowId, segment, frame, start, end, held, unestablishedBoundary,
                segment == TimelineSegment.Between ? ImmutableArray<TimelineContributor>.Empty : ImmutableArray.Create(new TimelineContributor(window, frame)), false) { }
        internal TimelineInterval(int window, string windowId, TimelineSegment segment, int frame, long start, long end, bool held, bool unestablishedBoundary, ImmutableArray<TimelineContributor> contributors, bool unestablishedSelection)
        { Window = window; WindowId = windowId; Segment = segment; Frame = frame; Start = start; End = end; Held = held; UnestablishedBoundary = unestablishedBoundary; Contributors = contributors; UnestablishedSelection = unestablishedSelection; }
        internal int Window { get; }
        internal string WindowId { get; }
        internal TimelineSegment Segment { get; }
        internal int Frame { get; }
        internal long Start { get; }
        internal long End { get; }
        internal bool Held { get; }
        internal bool UnestablishedBoundary { get; }
        internal ImmutableArray<TimelineContributor> Contributors { get; }
        internal bool UnestablishedSelection { get; }
    }

    //◆ BoundInference:
    //◆   From:       Matches.
    //◆   Warrants:   Every sample matches EncodeTimeline.Compare's evidenced conversion.
    //◆ BoundInference:
    //◆   From:       TimingDiffers.
    //◆   Warrants:   A sample's presentation or duration contradicts that conversion.
    //◆ BoundInference:
    //◆   From:       Unestablished.
    //◆   Warrants:   No comparison was possible because of missing decode, timeline or sample, unusable timescale or
    //◆               unrepresentable arithmetic.
    //◆   LeavesOpen: Whether the candidate meets the timing rule or is corrupt.
    //◆ BoundInference:
    //◆   From:       CountDiffers or ExcessSamples.
    //◆   Warrants:   CountDiffers means the count contradicts the interval count. ExcessSamples means the file contains
    //◆               more samples than expected.
    //◆ Invariant:    Unestablished is the default verdict and cannot imply Matches. Verdicts are transient.
    internal enum TimelineVerdict { Unestablished, Matches, CountDiffers, TimingDiffers, ExcessSamples }
}
