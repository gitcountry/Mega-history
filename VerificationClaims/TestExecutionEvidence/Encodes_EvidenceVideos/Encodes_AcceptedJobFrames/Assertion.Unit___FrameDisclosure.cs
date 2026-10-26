// ◆ FrameDisclosure and JpegFrameSize on literal inputs: which card, border and bands an interval carries, and the
//   size a JPEG frame header declares; the decoded-pixel oracle for the same policy is the encoder's real case.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    public sealed class FrameDisclosureUnitTest
    {
        private const string Domain = "mega-clock-disclosure";

        [Fact]
        public void For_BetweenIsNeverMissingHeldOrAWindowStart_ItCarriesOnlyAnUnestablishedBoundary()
        {
            JobWindow window = Window(default(ImmutableArray<EvidenceGap>));
            Disclosures between = FrameDisclosure.For(new TimelineInterval(0, "w", TimelineSegment.Between, -1, 0, 10, false, false), window, true);
            AssertDisclosures(between, DisclosureCard.Between, false, false, DisclosureBoundary.None);
            Disclosures flagged = FrameDisclosure.For(new TimelineInterval(0, "w", TimelineSegment.Between, -1, 0, 10, false, true), window, true);
            AssertDisclosures(flagged, DisclosureCard.Between, false, false, DisclosureBoundary.Unestablished);
        }

        [Fact]
        public void For_GapAndFrame_CarryHeldMissingAndBoundaryAsTheirFactsSay()
        {
            JobWindow known = Window(ImmutableArray.Create(Gap(100, 200, true)));
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Frame, 0, 100, true, false), known, false), DisclosureCard.None, true, false, DisclosureBoundary.None);
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Frame, 150, 300, false, false), known, true), DisclosureCard.None, false, true, DisclosureBoundary.Window);
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Gap, 200, 250, false, true), known, true), DisclosureCard.Gap, false, true, DisclosureBoundary.Unestablished);
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Gap, 300, 400, true, false), known, false), DisclosureCard.Gap, false, false, DisclosureBoundary.None);
            JobWindow unestablished = Window(ImmutableArray.Create(Gap(100, 200, false)));
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Frame, 900, 1000, false, false), unestablished, false), DisclosureCard.None, false, true, DisclosureBoundary.None);
        }

        [Fact]
        public void FirstOfWindow_MarksTheFirstFrameOrGapAfterEachTransition_NeverTheFirstOrABetween()
        {
            ImmutableArray<bool> first = FrameDisclosure.FirstOfWindow(ImmutableArray.Create(
                new TimelineInterval(0, "a", TimelineSegment.Frame, 0, 0, 10, false, false),
                new TimelineInterval(0, "a", TimelineSegment.Frame, 1, 10, 20, false, false),
                new TimelineInterval(1, "b", TimelineSegment.Between, -1, 20, 30, false, false),
                new TimelineInterval(1, "b", TimelineSegment.Gap, -1, 30, 40, false, false),
                new TimelineInterval(2, "c", TimelineSegment.Frame, 0, 35, 45, false, false)));
            Assert.Equal(new[] { false, false, false, true, true }, first.ToArray());
        }

        [Fact]
        public void JpegFrameSize_ReadsTheFirstFrameHeader_RefusesAnythingElse()
        {
            byte[] header = { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00, 0xFF, 0xC0, 0x00, 0x08, 0x08, 0x00, 0xC8, 0x01, 0x40, 0x03 };
            JpegSize size = JpegFrameSize.Read(header);
            Assert.True(size.Found);
            Assert.Equal(320, size.Width);
            Assert.Equal(200, size.Height);
            Assert.False(JpegFrameSize.Read(new byte[] { 0x00, 0xD8, 0xFF, 0xC0 }).Found);
            Assert.False(JpegFrameSize.Read(new byte[] { 0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x08, 0, 0, 0, 0, 0, 0 }).Found);
            Assert.False(JpegFrameSize.Read(new byte[] { 0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x11, 0x08 }).Found);
            Assert.False(JpegFrameSize.Read(null).Found);
        }

        private static void AssertDisclosures(Disclosures actual, DisclosureCard card, bool held, bool missing, DisclosureBoundary boundary)
        {
            Assert.Equal(card, actual.Card);
            Assert.Equal(held, actual.HeldBorder);
            Assert.Equal(missing, actual.MissingBand);
            Assert.Equal(boundary, actual.Boundary);
        }

        private static TimelineInterval Interval(TimelineSegment segment, long start, long end, bool held, bool unestablished)
        {
            return new TimelineInterval(0, "w", segment, segment == TimelineSegment.Frame ? 0 : -1, start, end, held, unestablished);
        }

        private static JobWindow Window(ImmutableArray<EvidenceGap> missing)
        {
            return new JobWindow("w", Point(0, true), Point(1000, true), false, ImmutableArray<JobFrame>.Empty, missing);
        }

        private static EvidenceGap Gap(long from, long to, bool known)
        {
            var obligation = new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            return new EvidenceGap("g", obligation, EvidenceRequirement.Required, GapKind.CaptureMissing, "window", Point(from, known), Point(to, known), "test extent");
        }

        private static ObservationTime Point(long tick, bool known)
        {
            return new ObservationTime(Domain, known, tick, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }
    }
}
