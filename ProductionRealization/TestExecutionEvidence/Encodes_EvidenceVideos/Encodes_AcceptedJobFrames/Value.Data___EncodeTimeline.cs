// ◆ Represented frame intervals of an encode and the timeline comparison verdict.
using System;
using System.Collections.Immutable;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] one represented interval in persisted monotonic units: Start..End within its clipped window. Frame
    //   is the index of the shown frame in that window's Frames, or -1 for a segment of the window that no accepted
    //   frame represents (a lead-in gap or an empty window), which shows no image. Held when the source image is an
    //   earlier occurrence repeated (its advancing ReceiptTick is used, not its unchanged SourceTick); never for a gap.
    internal sealed class TimelineInterval
    {
        internal TimelineInterval(string windowId, int frame, long start, long end, bool held) { WindowId = windowId; Frame = frame; Start = start; End = end; Held = held; }
        internal string WindowId { get; }
        internal int Frame { get; }
        internal long Start { get; }
        internal long End { get; }
        internal bool Held { get; }
    }

    internal enum TimelineVerdict { Matches, CountDiffers, TimingDiffers, ExcessSamples }
}
