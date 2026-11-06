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

        //◆ The established "none observed" loss answer, stated by every case here that is not itself about
        //◆  the attempt-level loss array; it is a value, not a convenience entry point into the subject.
        private static readonly ImmutableArray<MissingExtent> NoLosses = ImmutableArray<MissingExtent>.Empty;

        //◆ Every case here calls the one production entry point, with the covering-window array and the
        //◆  attempt-level loss array the renderer itself is given, so each answer is reached through the actual
        //◆  Contributors lookup rather than a shape only a test could construct.
        [Fact]
        public void For_BetweenIsNeverMissingHeldOrAWindowStart_ItCarriesOnlyAnUnestablishedBoundary()
        {
            ImmutableArray<WindowFact> windows = ImmutableArray.Create(Window(default(ImmutableArray<MissingExtent>)));
            //◇ The covering window's own extents are unestablished, so nothing but the Between segment itself
            //◇  keeps this card clear: a body that banded unrequested time would fail here.
            Disclosures between = FrameDisclosure.For(new TimelineInterval(0, "w", TimelineSegment.Between, -1, 0, 10, false, false), windows, NoLosses, true);
            AssertDisclosures(between, DisclosureCard.Between, false, false, DisclosureBoundary.None);
            Disclosures flagged = FrameDisclosure.For(new TimelineInterval(0, "w", TimelineSegment.Between, -1, 0, 10, false, true), windows, NoLosses, true);
            AssertDisclosures(flagged, DisclosureCard.Between, false, false, DisclosureBoundary.Unestablished);
        }

        [Fact]
        public void For_GapAndFrame_CarryHeldMissingAndBoundaryAsTheirFactsSay()
        {
            ImmutableArray<WindowFact> known = ImmutableArray.Create(Window(ImmutableArray.Create(Gap(100, 200, true))));
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Frame, 0, 100, true, false), known, NoLosses, false), DisclosureCard.None, true, false, DisclosureBoundary.None);
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Frame, 150, 300, false, false), known, NoLosses, true), DisclosureCard.None, false, true, DisclosureBoundary.Window);
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Gap, 200, 250, false, true), known, NoLosses, true), DisclosureCard.Gap, false, true, DisclosureBoundary.Unestablished);
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Gap, 300, 400, true, false), known, NoLosses, false), DisclosureCard.Gap, false, false, DisclosureBoundary.None);
            //◇ root-gap-final-15: SourceKnown=false here does not make this extent uncomparable, because the
            //◇  comparison below is on ReceiptTick alone; [900,1000) is honestly clear since the extent's own
            //◇  receipt span [100,200) does not reach it.
            ImmutableArray<WindowFact> sourceUnknown = ImmutableArray.Create(Window(ImmutableArray.Create(Gap(100, 200, false))));
            AssertDisclosures(FrameDisclosure.For(Interval(TimelineSegment.Frame, 900, 1000, false, false), sourceUnknown, NoLosses, false), DisclosureCard.None, false, false, DisclosureBoundary.None);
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
        [Fact]
        public void For_AnExtentWithUnestablishedSourceButAnEstablishedSameDomainReceiptSpan_IsUsableOnTheReceiptAxis()
        {
            ImmutableArray<WindowFact> windows = ImmutableArray.Create(Window(ImmutableArray.Create(Gap(600, 700, false))));
            Disclosures outside = FrameDisclosure.For(Interval(TimelineSegment.Frame, 0, 500, false, false), windows, NoLosses, false);
            Assert.False(outside.MissingBand, "an extent's established receipt span [600,700) does not reach "
                + "interval [0,500); SourceKnown being false must not force a conservative Missing here");
            Disclosures inside = FrameDisclosure.For(Interval(TimelineSegment.Frame, 600, 700, false, false), windows, NoLosses, false);
            Assert.True(inside.MissingBand, "the same extent must still disclose Missing for the interval its "
                + "own established receipt span actually covers");
        }

        //◆ root-gap-final-15: an attempt's own authored Losses discloses the Missing WARNING band on a
        //◆  covering interval even while that window's own Missing stays empty; coverage of that span is not
        //◆  established as complete, which is distinct from asserting the footage is absent.
        [Fact]
        public void For_AJobLevelLoss_DisclosesMissingOnTheOverlappingIntervalEvenWithEmptyWindowMissing()
        {
            ImmutableArray<WindowFact> windows = ImmutableArray.Create(Window(ImmutableArray<MissingExtent>.Empty));
            ImmutableArray<MissingExtent> losses = ImmutableArray.Create(Gap(600, 700, true));
            Disclosures outside = FrameDisclosure.For(Interval(TimelineSegment.Frame, 0, 500, false, false), windows, losses, false);
            Assert.False(outside.MissingBand, "window.Missing is empty and the job loss [600,700) does not "
                + "reach interval [0,500)");
            Disclosures inside = FrameDisclosure.For(Interval(TimelineSegment.Frame, 600, 700, false, false), windows, losses, false);
            Assert.True(inside.MissingBand, "the job's own frozen loss must disclose Missing on the interval "
                + "it covers, even though window.Missing is empty");
        }

        //◆ root-gap-final-15: the envelope's REACH is the discriminating claim. A loss aligned to no
        //◆  represented boundary warns across the whole interval it reaches - the envelope's own granularity -
        //◆  and leaves the neighbouring intervals it does not reach clear, so a body that painted the whole
        //◆  timeline conservatively, or that narrowed the band to the literal overlap, fails here.
        [Fact]
        public void For_AJobLevelLossThatOnlyPartiallyOverlapsOneInterval_DisclosesMissingForTheWholeIntervalNotJustTheOverlap()
        {
            ImmutableArray<WindowFact> windows = ImmutableArray.Create(Window(ImmutableArray<MissingExtent>.Empty));
            ImmutableArray<MissingExtent> losses = ImmutableArray.Create(Gap(400, 600, true));
            Assert.False(FrameDisclosure.For(Interval(TimelineSegment.Frame, 0, 400, false, false), windows, losses, false).MissingBand,
                "the envelope begins at 400, which is interval [0,400)'s own exclusive end, so it reaches no "
                + "part of that interval and the interval is honestly clear");
            Assert.True(FrameDisclosure.For(Interval(TimelineSegment.Frame, 400, 700, false, false), windows, losses, false).MissingBand,
                "a loss covering only [400,600] of the represented [400,700) interval still discloses Missing "
                + "for the whole interval; no partial-interval precision is invented from the envelope");
            Assert.False(FrameDisclosure.For(Interval(TimelineSegment.Frame, 700, 1000, false, false), windows, losses, false).MissingBand,
                "the envelope does not reach interval [700,1000) at all, so the band must not spread to it");
        }

        //◆ root-gap-final-15: an envelope that surrounds the whole window reaches every one of its
        //◆  represented intervals, so every one warns - which is exactly what that envelope says, and the
        //◆  opposite end of the reach rule from the case above.
        [Fact]
        public void For_AJobLevelLossSurroundingTheWindow_WarnsEveryRepresentedIntervalItReaches()
        {
            ImmutableArray<WindowFact> windows = ImmutableArray.Create(Window(ImmutableArray<MissingExtent>.Empty));
            ImmutableArray<MissingExtent> losses = ImmutableArray.Create(Gap(0, 1000, true));
            Assert.True(FrameDisclosure.For(Interval(TimelineSegment.Frame, 0, 400, false, false), windows, losses, false).MissingBand);
            Assert.True(FrameDisclosure.For(Interval(TimelineSegment.Frame, 400, 700, false, false), windows, losses, false).MissingBand);
            Assert.True(FrameDisclosure.For(Interval(TimelineSegment.Gap, 700, 1000, false, false), windows, losses, false).MissingBand);
        }

        //◆ root-gap-final-15: the binding difference between an UNESTABLISHED loss array and an observed
        //◆  EMPTY one, on identical intervals and windows. Default cannot say whether any loss was observed, so
        //◆  every interval of a covering window warns; empty is the established "none of those" and warns
        //◆  nothing. A body that treated the two alike fails one direction or the other.
        [Fact]
        public void For_AnUnestablishedLossArray_WarnsEveryIntervalWhileTheObservedEmptyAnswerWarnsNone()
        {
            ImmutableArray<WindowFact> windows = ImmutableArray.Create(Window(ImmutableArray<MissingExtent>.Empty));
            var unestablished = default(ImmutableArray<MissingExtent>);
            Assert.True(FrameDisclosure.For(Interval(TimelineSegment.Frame, 0, 400, false, false), windows, unestablished, false).MissingBand);
            Assert.True(FrameDisclosure.For(Interval(TimelineSegment.Frame, 400, 700, false, false), windows, unestablished, false).MissingBand);
            Assert.True(FrameDisclosure.For(Interval(TimelineSegment.Gap, 700, 1000, false, false), windows, unestablished, false).MissingBand);
            Assert.False(FrameDisclosure.For(Interval(TimelineSegment.Frame, 0, 400, false, false), windows, NoLosses, false).MissingBand);
            Assert.False(FrameDisclosure.For(Interval(TimelineSegment.Frame, 400, 700, false, false), windows, NoLosses, false).MissingBand);
            Assert.False(FrameDisclosure.For(Interval(TimelineSegment.Gap, 700, 1000, false, false), windows, NoLosses, false).MissingBand);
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
