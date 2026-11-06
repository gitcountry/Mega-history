//◆ Checks disclosure cards, borders and uncertainty bands on literal inputs.
//◆ Best-known arts: pure-function boundary tests; independent expected values.
//◇ Minimal sufficiency: decoded pixels are checked in real encoder cases, not inferred here.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.SharedPrimitives.Binds_ContentBytes;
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
            WindowFact window = Window(default(ImmutableArray<MissingExtent>));
            Disclosures between = FrameDisclosure.For(new TimelineInterval(0, "w", TimelineSegment.Between, -1, 0, 10, false, false), window, true);
            AssertDisclosures(between, DisclosureCard.Between, false, false, DisclosureBoundary.None);
            Disclosures flagged = FrameDisclosure.For(new TimelineInterval(0, "w", TimelineSegment.Between, -1, 0, 10, false, true), window, true);
            AssertDisclosures(flagged, DisclosureCard.Between, false, false, DisclosureBoundary.Unestablished);
        }

        [Fact]
        public void For_GapAndFrame_CarryHeldMissingAndBoundaryAsTheirFactsSay()
        {
            WindowFact known = Window(ImmutableArray.Create(Gap(100, 200, true)));
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Frame, 0, 100, true, false), known, false), DisclosureCard.None, true, false, DisclosureBoundary.None);
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Frame, 150, 300, false, false), known, true), DisclosureCard.None, false, true, DisclosureBoundary.Window);
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Gap, 200, 250, false, true), known, true), DisclosureCard.Gap, false, true, DisclosureBoundary.Unestablished);
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Gap, 300, 400, true, false), known, false), DisclosureCard.Gap, false, false, DisclosureBoundary.None);
            WindowFact unestablished = Window(ImmutableArray.Create(Gap(100, 200, false)));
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

        //◆ root-gap-final-15 ("Fix both source-shaped media extent predicates"): ReceiptTick is this
        //◆  process's own received time and is meaningful regardless of SourceKnown, so an extent whose SOURCE
        //◆  coordinate is unestablished is still usable on the receipt axis it actually compares on.
        //◇ Red until Missing stops requiring From/To.SourceKnown: today ANY extent that fails that check
        //◇  makes every interval of the window Missing, so the nonoverlapping interval below wrongly discloses
        //◇  Missing even though this extent's own established receipt span does not reach it.
        [Fact]
        public void For_AnExtentWithUnestablishedSourceButAnEstablishedSameDomainReceiptSpan_IsUsableOnTheReceiptAxis()
        {
            WindowFact window = Window(ImmutableArray.Create(Gap(600, 700, false)));
            Disclosures outside = FrameDisclosure.For(Interval(TimelineSegment.Frame, 0, 500, false, false), window, false);
            Assert.False(outside.MissingBand, "an extent's established receipt span [600,700) does not reach "
                + "interval [0,500); SourceKnown being false must not force a conservative Missing here");
            Disclosures inside = FrameDisclosure.For(Interval(TimelineSegment.Frame, 600, 700, false, false), window, false);
            Assert.True(inside.MissingBand, "the same extent must still disclose Missing for the interval its "
                + "own established receipt span actually covers");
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

        private static WindowFact Window(ImmutableArray<MissingExtent> missing)
        {
            return new WindowFact("w", new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", Point(0, true), Point(1000, true), false, Point(0, true), ImmutableArray<FrameReference>.Empty, missing);
        }

        private static MissingExtent Gap(long from, long to, bool known)
        {
            var obligation = new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            return new MissingExtent(Point(from, known), Point(to, known), "test extent");
        }

        private static ObservationTime Point(long tick, bool known)
        {
            return new ObservationTime(Domain, known, tick, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }
    }
}
