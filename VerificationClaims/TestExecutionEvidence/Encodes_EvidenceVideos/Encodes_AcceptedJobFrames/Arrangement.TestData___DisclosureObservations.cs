//◆ Scope:        The independent fifteen-sample disclosure oracle from the real 320x240 native case.

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class DisclosureObservationsTestData
    {
        internal const int Width = 320;
        internal const int Height = 240;
        internal static long[] Durations()
        { return new long[] { 4000, 4000, 4000, 6000, 2000, 4000, 4000, 4000, 4000, 4000, 4000, 4000, 4000, 4000, 1800 }; }
        internal static bool[] Between()
        { return new[] { false, false, false, true, false, false, true, false, true, false, false, false, true, false, false }; }
        internal static bool[] GapCard()
        { return new[] { false, false, false, false, true, false, false, false, false, true, false, false, false, false, false }; }
        internal static bool[] Held()
        { return new[] { false, false, true, false, false, false, false, false, false, false, false, false, false, false, false }; }
        internal static bool[] Missing()
        { return new[] { false, true, false, false, true, true, false, true, false, false, false, false, false, false, false }; }
        internal static bool[] WindowBoundary()
        { return new[] { false, false, false, false, true, false, false, true, false, true, true, false, false, true, true }; }
        internal static bool[] UnestablishedBoundary()
        { return new[] { false, false, false, false, false, false, false, false, false, false, false, true, true, false, false }; }

        //◆ Invariant:    Measurement regions and thresholds come from independent observations rather than
        //◆               FrameDisclosure or its renderer.
        internal const int CentreXFrom = 120, CentreXTo = 200, CentreYFrom = 100, CentreYTo = 140;
        internal const int BorderPlane = 0, BorderXFrom = 0, BorderXTo = 2, BorderYFrom = 20, BorderYTo = 100;
        internal const int TopPlane = 1, TopXFrom = 10, TopXTo = 150, TopYFrom = 2, TopYTo = 3;
        internal const int BottomXFrom = 10, BottomXTo = 150, BottomYFrom = 117, BottomYTo = 118;
        internal const double BetweenYBelow = 45, GapYBelow = 150, HeldUBelow = 90, MissingVAbove = 170;
        internal const double WindowUAbove = 160, WindowVBelow = 128, UnestablishedVAbove = 150;
    }
}
