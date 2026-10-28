// ◆ Represented frame intervals of an encode and the timeline comparison verdict.
using System;
using System.Collections.Immutable;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Frame: an accepted frame of the window is shown. Gap: a part of the window that no accepted
    //   frame represents (a lead-in gap or an empty window); it is requested time whose footage is missing. Between:
    //   an established positive part of a forward transition between presented windows that no accepted window
    //   requested at all (outside the union of every accepted window's [From, To]); it is neither footage nor
    //   missing footage.
    internal enum TimelineSegment { Frame, Gap, Between }

    // [Constraint] one represented interval in persisted monotonic units, Start..End. Window is the index of its
    //   window in the job's Windows (for Between, the window whose transition it lies in) and WindowId that window's
    //   id. Frame is the shown frame's index in that window's Frames, -1 for Gap and Between. Held when the source
    //   image is an earlier occurrence repeated (its advancing ReceiptTick is used, not its unchanged SourceTick);
    //   only for Frame. UnestablishedBoundary marks the first displayed interval after a boundary whose order or
    //   duration the bounds' combined Precision does not establish (a window transition, or a boundary inside the
    //   union a forward transition is measured against): a later Between of the same transition, or else the next
    //   window's first Frame or Gap. The bounds themselves stay in the job's windows, and no duration is invented
    //   for it.
    internal sealed class TimelineInterval
    {
        internal TimelineInterval(int window, string windowId, TimelineSegment segment, int frame, long start, long end, bool held, bool unestablishedBoundary) { Window = window; WindowId = windowId; Segment = segment; Frame = frame; Start = start; End = end; Held = held; UnestablishedBoundary = unestablishedBoundary; }
        internal int Window { get; }
        internal string WindowId { get; }
        internal TimelineSegment Segment { get; }
        internal int Frame { get; }
        internal long Start { get; }
        internal long End { get; }
        internal bool Held { get; }
        internal bool UnestablishedBoundary { get; }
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
