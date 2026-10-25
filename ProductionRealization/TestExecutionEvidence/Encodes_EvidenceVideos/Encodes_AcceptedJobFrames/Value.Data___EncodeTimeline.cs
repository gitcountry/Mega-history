// ◆ Represented frame intervals of an encode and the timeline comparison verdict.
using System;
using System.Collections.Immutable;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Frame: an accepted frame of the window is shown. Gap: a part of the window that no accepted
    //   frame represents (a lead-in gap or an empty window). Between: the established positive elapsed time from the
    //   latest To of all earlier windows to a later window's From, which no earlier window requested; it is neither
    //   footage nor missing footage.
    internal enum TimelineSegment { Frame, Gap, Between }

    // [Constraint] one represented interval in persisted monotonic units, Start..End. Window is the index of its
    //   window in the job's Windows (for Between, the window that follows it) and WindowId that window's id. Frame is
    //   the shown frame's index in that window's Frames, -1 for Gap and Between. Held when the source image is an
    //   earlier occurrence repeated (its advancing ReceiptTick is used, not its unchanged SourceTick); only for Frame.
    internal sealed class TimelineInterval
    {
        internal TimelineInterval(int window, string windowId, TimelineSegment segment, int frame, long start, long end, bool held) { Window = window; WindowId = windowId; Segment = segment; Frame = frame; Start = start; End = end; Held = held; }
        internal int Window { get; }
        internal string WindowId { get; }
        internal TimelineSegment Segment { get; }
        internal int Frame { get; }
        internal long Start { get; }
        internal long End { get; }
        internal bool Held { get; }
    }

    internal enum TimelineVerdict { Matches, CountDiffers, TimingDiffers, ExcessSamples }
}
