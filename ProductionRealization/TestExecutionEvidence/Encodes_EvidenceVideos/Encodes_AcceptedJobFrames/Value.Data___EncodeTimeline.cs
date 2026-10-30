// ◆ Represented frame intervals of an encode and the timeline comparison verdict.
using System;
using System.Collections.Immutable;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Frame shows an applicable accepted image. Gap is requested time without an applicable image;
    //   Between is established unrequested time within ONE clock domain, outside every accepted window.
    internal enum TimelineSegment { Frame, Gap, Between }

    // [Constraint] Source indices, not duplicated accepted graphs. Frame=-1 means that this covering window has
    //   no applicable accepted image. Several entries for a window preserve distinct equal-tick alternatives.
    internal readonly struct TimelineContributor
    {
        internal TimelineContributor(int window, int frame) { Window = window; Frame = frame; }
        internal int Window { get; }
        internal int Frame { get; }
    }

    // [Constraint] Positive represented ReceiptTick interval in ONE domain. Window/Frame select the rendered image
    //   (Gap: one covering window; Between: next requested window). Contributors retains every covering window and
    //   its applicable occurrences; the original bounds/Missing/Clamped/full provenance stay in the immutable job.
    //   UnestablishedBoundary concerns timing. UnestablishedSelection separately concerns nonidentical images whose
    //   order is not established by precision. Stable array order is a rendering convention, not source chronology.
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

    // [Constraint] Matches: every sample equals the evidenced conversion (EncodeTimeline.Compare). TimingDiffers:
    //   some sample's presentation or duration contradicts that conversion. Unestablished: no comparison could be
    //   made (no counted decode, a missing or empty timeline, a missing sample, an unusable timescale, or arithmetic
    //   the conversion cannot represent); it is neither verified timing nor evidence of corruption, and a consumer
    //   must keep it as "not verified". CountDiffers: the decoded sample count differs from the intervals.
    //   ExcessSamples: the file holds more samples than expected. Unestablished is the default value, so a verdict
    //   that was never assigned can never read as Matches; the values are not persisted.
    internal enum TimelineVerdict { Unestablished, Matches, CountDiffers, TimingDiffers, ExcessSamples }
}
