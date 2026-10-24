// ◆ Represented frame intervals of an encode and the timeline comparison verdict.
using System;
using System.Collections.Immutable;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] one represented frame interval in persisted monotonic units: Start..End within its clipped window,
    //   Held when the source image is an earlier occurrence repeated (its advancing ReceiptTick is used, not its
    //   unchanged SourceTick).
    internal sealed class TimelineInterval
    {
        internal TimelineInterval(string windowId, long start, long end, bool held) { WindowId = windowId; Start = start; End = end; Held = held; }
        internal string WindowId { get; }
        internal long Start { get; }
        internal long End { get; }
        internal bool Held { get; }
    }

    internal enum TimelineVerdict { Matches, CountDiffers, TimingDiffers, ExcessSamples }
}
