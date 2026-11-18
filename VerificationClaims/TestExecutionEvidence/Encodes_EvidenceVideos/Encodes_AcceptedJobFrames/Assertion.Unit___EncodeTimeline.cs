//◆ Scope: Checks clipping, receipt order, held frames, gaps, coverage unions, alternatives and sink rounding.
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
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use literal expected window, segment, frame, bounds, hold and uncertainty fields in persisted
    //◇               units.
    //◇   Because:    The expected intervals are independent of the subject's arithmetic. Bound precision is one unit
    //◇               unless a case says otherwise.
    public sealed class EncodeTimelineUnitTest
    {
        private const string Domain = "mega-clock-timeline";

        [Fact]
        public void Represented_OneWindow_GapUntilTheFirstFrame_EachFrameUntilTheNext_TheLastUntilTo()
        {
            WindowFact window = Window("w1", 100, 1000, Frame(200, false), Frame(500, true));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(window)),
                G(0, "w1", 100, 200), F(0, "w1", 0, 200, 500, false), F(0, "w1", 1, 500, 1000, true));
        }

        [Fact]
        public void Represented_FramesGivenOutOfOrder_AreShownInReceiptTickOrder_WithTheirOwnIndex()
        {
            WindowFact window = Window("w1", 100, 1000, Frame(700, false), Frame(300, true), Frame(100, false));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(window)),
                F(0, "w1", 2, 100, 300, false), F(0, "w1", 1, 300, 700, true), F(0, "w1", 0, 700, 1000, false));
        }

        [Fact]
        public void Represented_ClipsToTheWindow_EarlierFrameShownFromFrom_NoTrailingFootageAtOrAfterTo()
        {
            WindowFact window = Window("w1", 100, 1000, Frame(20, false), Frame(60, false), Frame(400, false), Frame(1000, false), Frame(1200, false));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(window)),
                F(0, "w1", 1, 100, 400, false), F(0, "w1", 2, 400, 1000, false));
        }

        [Fact]
        public void Represented_EmptyWindow_IsOneGap_AZeroLengthEmptyWindowShowsNothing()
        {
            WindowFact empty = Window("empty", 100, 900);
            WindowFact instant = Window("instant", 950, 950);
            WindowFact beyond = Window("beyond", 1000, 1500, Frame(1500, false), Frame(1600, false));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(empty, instant, beyond)),
                G(0, "empty", 100, 900), B(1, "instant", 900, 950), B(2, "beyond", 950, 1000), G(2, "beyond", 1000, 1500));
        }

        [Fact]
        public void Represented_DuplicateAndOverlappingWindows_KeepAllContributors_WhileElapsedTimeIsShownOnce()
        {
            WindowFact first = Window("w1", 100, 600, Frame(100, false), Frame(300, false));
            WindowFact again = Window("w1", 100, 600, Frame(100, false), Frame(300, false));
            WindowFact overlapping = Window("w2", 250, 500, Frame(100, false), Frame(300, false));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(first, again, overlapping)),
                F(1, "w1", 0, 100, 250, false), F(2, "w2", 0, 250, 300, false),
                F(2, "w2", 1, 300, 500, false), F(1, "w1", 1, 500, 600, false));
        }

        [Fact]
        public void Represented_PositiveGapBetweenWindows_IsItsOwnSegment_OverlapAddsNothing_TouchingAndUnestablishedAreDisclosed()
        {
            WindowFact a = Window("a", 0, 1000, Frame(0, false));
            WindowFact b = Window("b", 1500, 2000, Frame(1500, false));
            WindowFact c = Window("c", 1800, 2500, Frame(1800, false));
            WindowFact d = Window("d", 2500, 2600);
            WindowFact e = new WindowFact("e", new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", Point(Domain, 2610, 10), Point(Domain, 2700, 10), false, Point(Domain, 2610, 10), ImmutableArray<FrameReference>.Empty, ImmutableArray<MissingExtent>.Empty);
            WindowFact f = Window("f", 2712, 2800);
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(a, b, c, d, e, f)),
                F(0, "a", 0, 0, 1000, false), B(1, "b", 1000, 1500), F(1, "b", 0, 1500, 1800, false),
                F(2, "c", 0, 1800, 2000, false), F(2, "c", 0, 2000, 2500, false), GU(3, "d", 2500, 2600), GU(4, "e", 2610, 2700), B(5, "f", 2700, 2712), G(5, "f", 2712, 2800));
        }

        [Fact]
        public void Represented_NestedEarlierWindow_IsSubtractedFromTheNextTransition_NoRequestedTimeBecomesBetween()
        {
            WindowFact a = Window("a", 0, 1000, Frame(0, false));
            WindowFact b = Window("b", 100, 200, Frame(100, false));
            WindowFact c = Window("c", 1100, 1500);
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(a, b, c)),
                F(0, "a", 0, 0, 100, false), F(1, "b", 0, 100, 200, false), F(0, "a", 0, 200, 1000, false), B(2, "c", 1000, 1100), G(2, "c", 1100, 1500));
        }

        [Fact]
        public void Represented_BetweenIsTheUnrequestedPartOfTheCoordinateUnionOfAllAcceptedWindows()
        {
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 100), Window("b", 20, 30), Window("c", 60, 70))),
                G(0, "a", 0, 20), G(0, "a", 20, 30), G(0, "a", 30, 60), G(0, "a", 60, 70), G(0, "a", 70, 100));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 100, 110), Window("b", 0, 10), Window("c", 20, 30))),
                G(1, "b", 0, 10), B(2, "c", 10, 20), G(2, "c", 20, 30), B(0, "a", 30, 100), G(0, "a", 100, 110));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 10), Window("b", 20, 30), Window("c", 10, 20))),
                G(0, "a", 0, 10), GU(2, "c", 10, 20), GU(1, "b", 20, 30));
        }

        [Fact]
        public void Represented_BoundariesInsideTheUnion_WithinPrecision_AreUnestablished_ClearOnesAreBetweenOrNothing()
        {
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 10, 100))),
                G(0, "a", 0, 10), GU(2, "c", 10, 100), GU(1, "b", 100, 110));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 9, 90))),
                G(0, "a", 0, 9), G(0, "a", 9, 10), GU(2, "c", 10, 90), B(1, "b", 90, 100), G(1, "b", 100, 110));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 20, 90))),
                G(0, "a", 0, 10), B(2, "c", 10, 20), G(2, "c", 20, 90), B(1, "b", 90, 100), G(1, "b", 100, 110));
            //◆ BoundInference:
            //◆   From:       A gap with no image and overlapping windows b and c.
            //◆   Warrants:   The first recorded covering window represents the gap for presentation; both memberships
            //◆               and their Missing facts still govern disclosure.
            var overlapping = ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 5, 105));
            ImmutableArray<TimelineInterval> represented = EncodeTimeline.Represented(overlapping);
            Assert.Equal(2, represented[3].Contributors.Length);
            Assert.Equal(1, represented[3].Contributors[0].Window);
            Assert.Equal(2, represented[3].Contributors[1].Window);
            Assert.Equal(-1, represented[3].Contributors[0].Frame);
            Assert.Equal(-1, represented[3].Contributors[1].Frame);
            Assert.Empty(overlapping[1].Missing);
            Assert.Empty(overlapping[2].Missing);
            Assert.False(FrameDisclosure.For(represented[3], overlapping, ImmutableArray<MissingExtent>.Empty, false).MissingBand);
            long duration = 0;
            foreach (TimelineInterval interval in represented) duration += interval.End - interval.Start;
            Assert.Equal(110, duration);
            AssertIntervals(represented,
                G(0, "a", 0, 5), G(0, "a", 5, 10), G(2, "c", 10, 100), G(1, "b", 100, 105), G(1, "b", 105, 110));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 20, 100))),
                G(0, "a", 0, 10), B(2, "c", 10, 20), G(2, "c", 20, 100), GU(1, "b", 100, 110));
            var nearEnd = ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 20, 101));
            ImmutableArray<TimelineInterval> nearEndTimeline = EncodeTimeline.Represented(nearEnd);
            Assert.Equal(2, nearEndTimeline[3].Contributors.Length);
            Assert.Equal(1, nearEndTimeline[3].Contributors[0].Window);
            Assert.Equal(2, nearEndTimeline[3].Contributors[1].Window);
            Assert.Equal(-1, nearEndTimeline[3].Contributors[0].Frame);
            Assert.Equal(-1, nearEndTimeline[3].Contributors[1].Frame);
            Assert.False(FrameDisclosure.For(nearEndTimeline[3], nearEnd, ImmutableArray<MissingExtent>.Empty, false).MissingBand);
            AssertIntervals(nearEndTimeline,
                G(0, "a", 0, 10), B(2, "c", 10, 20), G(2, "c", 20, 100), G(1, "b", 100, 101), GU(1, "b", 101, 110));
        }

        [Fact]
        public void Represented_UnestablishedBoundaryIsDisclosedAtItsCoordinate_NotRepeatedByPresentationOrder()
        {
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 12, 50))),
                G(0, "a", 0, 10), GU(2, "c", 12, 50), B(1, "b", 50, 100), G(1, "b", 100, 110));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 40, 99))),
                G(0, "a", 0, 10), B(2, "c", 10, 40), G(2, "c", 40, 99), GU(1, "b", 100, 110));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 12, 50), Window("d", 60, 70))),
                G(0, "a", 0, 10), GU(2, "c", 12, 50), B(3, "d", 50, 60), G(3, "d", 60, 70), B(1, "b", 70, 100), G(1, "b", 100, 110));
        }

        [Fact]
        public void Represented_CoordinateUnionCanLeaveSeveralUnrequestedParts_InternalGapsStayRequested()
        {
            WindowFact a = Window("a", 0, 10, Frame(0, false));
            WindowFact b = Window("b", 100, 110, Frame(100, false));
            WindowFact c = Window("c", 40, 50);
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(a, b, c)),
                F(0, "a", 0, 0, 10, false), B(2, "c", 10, 40), G(2, "c", 40, 50), B(1, "b", 50, 100), F(1, "b", 0, 100, 110, false));
        }

        [Fact]
        public void Represented_UnestablishedBoundaries_AreDisclosedOnTheNextDisplayedInterval_NeverAsInventedTime()
        {
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(WindowWithPrecision("a", 0, 1000, 100, Frame(0, false)), WindowWithPrecision("b", 1050, 2000, 100, Frame(1050, false)))),
                F(0, "a", 0, 0, 1000, false), FU(1, "b", 0, 1050, 2000));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 12, 100))),
                G(0, "a", 0, 10), GU(2, "c", 12, 100), GU(1, "b", 100, 110));
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 100), Window("b", 100, 100))).IsDefault);
        }

        [Fact]
        public void Represented_EqualLastFrameTimes_WithDifferentWindowEnds_GiveDifferentFinalDurations()
        {
            WindowFact shorter = Window("a", 0, 700, Frame(0, false), Frame(400, false));
            WindowFact longer = Window("b", 0, 1300, Frame(0, false), Frame(400, false));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(shorter, longer)),
                F(1, "b", 0, 0, 400, false), F(1, "b", 1, 400, 700, false), F(1, "b", 1, 700, 1300, false));
        }

        [Fact]
        public void Represented_EqualReceiptTicks_TheEarlierGivenFrameHasNoDuration_AndIsNotShown()
        {
            WindowFact window = Window("w1", 0, 1000, Frame(300, false), Frame(300, true));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(window)),
                G(0, "w1", 0, 300), F(0, "w1", 1, 300, 1000, true));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a same-domain missing extent with SourceKnown false.
        //◇   Because:    Its established ReceiptTick still splits the window, so the case rejects a predicate that
        //◇               wrongly requires source time.
        [Fact]
        public void Represented_AnExtentWithUnestablishedSourceButAnEstablishedSameDomainReceiptSpan_StillSplitsTheWindowAtItsOwnBoundary()
        {
            var extent = new MissingExtent(PointUnknownSource(300), PointUnknownSource(601), "receipt-established extent");
            var window = new WindowFact("w1", new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure,
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                "profile-test", Point(Domain, 0), Point(Domain, 1000), false, Point(Domain, 0),
                ImmutableArray<FrameReference>.Empty, ImmutableArray.Create(extent));
            //◆ BoundInference:
            //◆   From:       To equals 601 for the closed missing extent.
            //◆   Warrants:   Tick 602 is its exclusive successor and the next represented boundary.
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(window)),
                G(0, "w1", 0, 300), G(0, "w1", 300, 602), G(0, "w1", 602, 1000));
        }

        [Fact]
        public void Represented_UnrepresentableInputs_AreMissing_NoWindowsIsEmpty()
        {
            Assert.True(EncodeTimeline.Represented(default(ImmutableArray<WindowFact>)).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new WindowFact[] { null })).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(Window("w1", 500, 400, Frame(450, false)))).IsDefault);
            Assert.True(Unrepresentable("w1", Point(Domain, 0), Point(Domain, 100),
                default(ImmutableArray<FrameReference>)));
            Assert.True(Unrepresentable("w1", null, Point(Domain, 100), ImmutableArray<FrameReference>.Empty));
            Assert.True(Unrepresentable("w1", Point("", 0), Point("", 100), ImmutableArray<FrameReference>.Empty));
            Assert.True(Unrepresentable("w2", Point(Domain, 0), Point("mega-clock-other", 100),
                ImmutableArray<FrameReference>.Empty));
            var foreignFrame = new FrameReference("o", "frames/frame.jpg", new ContentBinding(1, "00"), null, Point("mega-clock-other", 50), Point("mega-clock-other", 50), FrameRepresentation.Observed, 1);
            Assert.True(Unrepresentable("w1", Point(Domain, 0), Point(Domain, 100),
                ImmutableArray.Create(foreignFrame)));
            Assert.True(Unrepresentable("w1", Point(Domain, 0), Point(Domain, 100),
                ImmutableArray.Create(new FrameReference[] { null })));

            ImmutableArray<TimelineInterval> none = EncodeTimeline.Represented(ImmutableArray<WindowFact>.Empty);
            Assert.False(none.IsDefault);
            Assert.Empty(none);
        }

        [Fact]
        public void Represented_OverlappingDistinctWindowsSplitAtMembershipAndUseTheLatestApplicableImageOnce()
        {
            WindowFact first = WindowIn("w1", "domain", 100, 600, FrameIn("a", "domain", 100), FrameIn("b", "domain", 500));
            WindowFact second = WindowIn("w2", "domain", 250, 500, FrameIn("c", "domain", 300));
            ImmutableArray<TimelineInterval> actual = EncodeTimeline.Represented(ImmutableArray.Create(first, second));
            Assert.False(actual.IsDefault);
            Assert.Equal(new long[] { 100, 250, 300, 500 }, actual.Select(i => i.Start));
            Assert.Equal(new long[] { 250, 300, 500, 600 }, actual.Select(i => i.End));
            Assert.Equal(new[] { 0, 0, 1, 0 }, actual.Select(i => i.Window));
            Assert.Equal(new[] { 0, 0, 0, 1 }, actual.Select(i => i.Frame));
            Assert.All(actual, i => Assert.Equal(TimelineSegment.Frame, i.Segment));
            Assert.Equal(500, actual.Sum(i => i.End - i.Start));
        }

        [Fact]
        public void Represented_AnEmptyOverlappingWindowDoesNotStretchAnImagePastItsSupplyingWindow()
        {
            WindowFact first = WindowIn("a", "domain", 0, 100, FrameIn("image", "domain", 50));
            WindowFact empty = WindowIn("b", "domain", 75, 200);
            ImmutableArray<TimelineInterval> actual = EncodeTimeline.Represented(ImmutableArray.Create(first, empty));
            Assert.False(actual.IsDefault);
            Assert.Equal(new long[] { 0, 50, 75, 100 }, actual.Select(i => i.Start));
            Assert.Equal(new long[] { 50, 75, 100, 200 }, actual.Select(i => i.End));
            Assert.Equal(new[] { TimelineSegment.Gap, TimelineSegment.Frame, TimelineSegment.Frame, TimelineSegment.Gap }, actual.Select(i => i.Segment));
            Assert.Equal(200, actual.Sum(i => i.End - i.Start));
        }

        [Fact]
        public void Represented_IndependentDomainsKeepTheirOwnDurationsAndDiscloseTheJunction()
        {
            WindowFact first = WindowIn("a", "clock-a", 0, 100, FrameIn("a", "clock-a", 50));
            WindowFact second = WindowIn("b", "clock-b", -9000, -8900, FrameIn("b", "clock-b", -8990));
            ImmutableArray<TimelineInterval> actual = EncodeTimeline.Represented(ImmutableArray.Create(first, second));
            Assert.False(actual.IsDefault);
            Assert.Equal(new long[] { 0, 50, -9000, -8990 }, actual.Select(i => i.Start));
            Assert.Equal(new long[] { 50, 100, -8990, -8900 }, actual.Select(i => i.End));
            Assert.Equal(200, actual.Sum(i => i.End - i.Start));
            Assert.True(actual[2].UnestablishedBoundary);
            Assert.DoesNotContain(actual, i => i.Segment == TimelineSegment.Between);
        }

        [Fact]
        public void Represented_UnselectedWindowKeepsItsMissingClampedAndMembershipFacts()
        {
            WindowFact first = WindowIn("w1", "domain", 100, 600, FrameIn("a", "domain", 100), FrameIn("b", "domain", 500));
            var gap = new MissingExtent(TimeIn("domain", 260), TimeIn("domain", 270), "literal missing extent");
            var second = new WindowFact("w2", new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", TimeIn("domain", 250), TimeIn("domain", 500), true, TimeIn("domain", 250), ImmutableArray.Create(FrameIn("c", "domain", 300)), ImmutableArray.Create(gap));
            var windows = ImmutableArray.Create(first, second);
            ImmutableArray<TimelineInterval> actual = EncodeTimeline.Represented(windows);
            Assert.Equal(new long[] { 100, 250, 260, 271, 300, 500 }, actual.Select(i => i.Start));
            Assert.Equal(new[] { 0, 0, 0, 0, 1, 0 }, actual.Select(i => i.Window));
            Assert.Equal(new[] { 0, 1 }, actual[1].Contributors.Select(c => c.Window));
            Assert.Equal(new[] { 0, -1 }, actual[1].Contributors.Select(c => c.Frame));
            ImmutableArray<bool> starts = FrameDisclosure.FirstOfWindow(actual);
            Assert.True(starts[1]);
            Assert.False(starts[2]);
            ImmutableArray<MissingExtent> noLosses = ImmutableArray<MissingExtent>.Empty;
            Assert.False(FrameDisclosure.For(actual[1], windows, noLosses, starts[1]).MissingBand);
            Assert.True(FrameDisclosure.For(actual[2], windows, noLosses, starts[2]).MissingBand);
            Assert.False(FrameDisclosure.For(actual[3], windows, noLosses, starts[3]).MissingBand);
            Assert.Equal(DisclosureBoundary.Window, FrameDisclosure.For(actual[1], windows, noLosses, starts[1]).Boundary);
            Assert.Same(second, windows[1]);
            Assert.True(windows[1].Clamped);
            Assert.Same(gap, windows[1].Missing[0]);
        }

        [Fact]
        public void Represented_EqualCoordinatesUseRecordedOrderAndRetainDistinctAlternatives_NotDigestIdentity()
        {
            FrameReference earlier = FrameIn("same-bytes-first", "domain", 100);
            FrameReference later = FrameIn("same-bytes-second", "domain", 100);
            var window = WindowIn("w", "domain", 0, 300, earlier, later);
            ImmutableArray<TimelineInterval> actual = EncodeTimeline.Represented(ImmutableArray.Create(window));
            Assert.Equal(new long[] { 0, 100 }, actual.Select(i => i.Start));
            //◆ BoundInference:
            //◆   From:       The equal-coordinate presentation order in this test.
            //◆   Warrants:   Recorded order chooses the rendered frame. The occurrence order stays unestablished.
            Assert.Equal(1, actual[1].Frame);
            Assert.Equal(new[] { 0, 1 }, actual[1].Contributors.Select(c => c.Frame));
            Assert.True(actual[1].UnestablishedSelection);
            Assert.False(actual[1].UnestablishedBoundary);
            Assert.True(FrameDisclosure.For(actual[1], ImmutableArray.Create(window),
                ImmutableArray<MissingExtent>.Empty, false).UnestablishedSelection);
            Assert.Equal(earlier.Content.Sha256, later.Content.Sha256);
            Assert.NotEqual(earlier.Identity, later.Identity);
            Assert.Same(earlier, window.Frames[actual[1].Contributors[0].Frame]);
            Assert.Same(later, window.Frames[actual[1].Contributors[1].Frame]);
            WindowFact repeated = WindowIn("again", "domain", 0, 300, later);
            actual = EncodeTimeline.Represented(ImmutableArray.Create(WindowIn("first", "domain", 0, 300, later), repeated));
            Assert.False(actual[1].UnestablishedSelection);
            Assert.Equal(new[] { 0, 1 }, actual[1].Contributors.Select(c => c.Window));
        }

        [Fact]
        public void Represented_PrecisionDoesNotEstablishCompetingImageOrder_AndNoMidpointIsInvented()
        {
            var windows = ImmutableArray.Create(WindowIn("a", "domain", 0, 300, FrameIn("a", "domain", 100)),
                WindowIn("b", "domain", 0, 300, FrameIn("b", "domain", 101)));
            ImmutableArray<TimelineInterval> actual = EncodeTimeline.Represented(windows);
            Assert.Equal(new long[] { 0, 100, 101 }, actual.Select(i => i.Start));
            Assert.Equal(new long[] { 100, 101, 300 }, actual.Select(i => i.End));
            Assert.Equal(1, actual[2].Window);
            Assert.True(actual[2].UnestablishedSelection);
            Assert.Equal(new[] { 0, 1 }, actual[2].Contributors.Select(c => c.Window));
            Assert.Equal(24, windows[1].Frames[0].Source.SourceTick);
            Assert.Equal(101, windows[1].Frames[0].Represented.ReceiptTick);
        }

        [Fact]
        public void Represented_ImmutableDurationOverflowIsUnrepresentable_HealthyWideAndIndependentDurationsRemainValid()
        {
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(WindowIn("overflow", "domain", long.MinValue, long.MaxValue))).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(WindowIn("a", "a", 0, long.MaxValue), WindowIn("b", "b", 0, 1))).IsDefault);
            ImmutableArray<TimelineInterval> healthy = EncodeTimeline.Represented(ImmutableArray.Create(WindowIn("a", "a", 0, long.MaxValue - 1), WindowIn("b", "b", 0, 1)));
            Assert.False(healthy.IsDefault);
            Assert.Equal(long.MaxValue - 1, healthy[0].End);
            Assert.True(healthy[1].UnestablishedBoundary);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use literal presentation and duration rows, including the saved 30 fps observations.
        //◇   Because:    They discriminate sink drift correction from plain rounding or cumulative flooring. This case
        //◇               does not itself run the 30 fps encode.
        [Fact]
        public void Compare_TheObservedDriftCorrectedRounding_Matches_AnyOtherTimingDiffers()
        {
            ImmutableArray<TimelineInterval> represented = Intervals(2500000, 3333333, 3333334, 1666667);
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Decoded, 4, 4000, S(0, 1000), S(1000, 1333), S(2333, 1333), S(3666, 667))));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Decoded, 4, 4000, S(0, 1000), S(1000, 1333), S(2333, 1334), S(3667, 666))));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Decoded, 4, 4000, S(0, 1000), S(1000, 1333), S(2333, 667), S(3000, 1333))));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Decoded, 4, 4000, S(0, 1000), S(1000, 1334), S(2334, 1333), S(3667, 666))));
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(Intervals(2500000, 3333333, 1000), Decoded(DecodeBackStatus.Decoded, 3, 30000, S(0, 7500), S(7500, 10000), S(17500, 3))));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(Intervals(2500000, 3333333, 1000), Decoded(DecodeBackStatus.Decoded, 3, 30000, S(0, 7500), S(7500, 9999), S(17499, 3))));

            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(Intervals(SinkObservationsTestData.Tiny), Recorded(4000, SinkObservationsTestData.ProductTinyObserved)));
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(Intervals(SinkObservationsTestData.Quarter), Recorded(4000, SinkObservationsTestData.ProductQuarterObserved)));
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(Intervals(SinkObservationsTestData.Jitter()), Recorded(4000, SinkObservationsTestData.ProductJitterObserved)));
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(Intervals(SinkObservationsTestData.Quarter), Recorded(1000, SinkObservationsTestData.Fps1QuarterObserved)));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(Intervals(SinkObservationsTestData.Tiny), Recorded(4000, new long[] { 1000, 2, 2, 2, 1000, 3, 3, 3, 1000 })));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(Intervals(SinkObservationsTestData.Tiny), Recorded(4000, new long[] { 1000, 1, 2, 1, 1000, 3, 2, 3, 1000 })));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep literal final durations from the ShapedLag and ShapedAhead rows and a 2.5-unit sample.
        //◇   Because:    The final duration has no drift correction. The exact half must round up to 3 rather than to
        //◇               even.
        [Fact]
        public void Compare_TheLastSample_KeepsItsPlainRounding_BeyondOneUnitOfDrift_EarlierSamplesAreStillCorrected()
        {
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(Intervals(SinkObservationsTestData.ShapedLag), Recorded(4000, SinkObservationsTestData.ShapedLagObserved)));
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(Intervals(SinkObservationsTestData.ShapedAhead), Recorded(4000, SinkObservationsTestData.ShapedAheadObserved)));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(Intervals(SinkObservationsTestData.ShapedLag), Recorded(4000, LastChanged(SinkObservationsTestData.ShapedLagObserved, 1064))));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(Intervals(SinkObservationsTestData.ShapedLag), Recorded(4000, LastChanged(SinkObservationsTestData.ShapedLagObserved, 1062))));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(Intervals(SinkObservationsTestData.ShapedAhead), Recorded(4000, LastChanged(SinkObservationsTestData.ShapedAheadObserved, 750))));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(Intervals(SinkObservationsTestData.ShapedAhead), Recorded(4000, LastChanged(SinkObservationsTestData.ShapedAheadObserved, 752))));

            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(Intervals(2500000, 3750, 3750, 3750), Recorded(4000, new long[] { 1000, 2, 2, 2 })));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(Intervals(2500000, 3750, 3750, 3750), Recorded(4000, new long[] { 1000, 2, 2, 1 })));
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(Intervals(2500000, 625, 625, 625, 625, 625), Recorded(4000, new long[] { 1000, 0, 0, 0, 0, 0 })));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(Intervals(2500000, 625, 625, 625, 625, 625), Recorded(4000, new long[] { 1000, 0, 0, 0, 0, 1 })));
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(Intervals(2500000, 3750, 3750, 3750, 3750), Recorded(4000, new long[] { 1000, 2, 2, 1, 2 })));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(Intervals(2500000, 3750, 3750, 3750, 3750), Recorded(4000, new long[] { 1000, 2, 2, 2, 2 })));
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(Intervals(2500000, 6250), Recorded(4000, new long[] { 1000, 3 })));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(Intervals(2500000, 6250), Recorded(4000, new long[] { 1000, 2 })));
        }

        private static long[] LastChanged(long[] durations, long last)
        {
            var changed = (long[])durations.Clone();
            changed[changed.Length - 1] = last;
            return changed;
        }

        private static DecodeBackOutcome Recorded(long timescale, long[] durations)
        {
            var samples = new DecodedSample[durations.Length];
            long at = 0;
            for (int i = 0; i < durations.Length; i++)
            {
                samples[i] = new DecodedSample(at, durations[i]);
                at += durations[i];
            }
            return Decoded(DecodeBackStatus.Decoded, durations.Length, timescale, samples);
        }

        [Fact]
        public void Compare_UnequalCounts_CountDiffers_AnUncountedDecodeIsUnestablished_AnExcessDecodeIsExcessSamples()
        {
            ImmutableArray<TimelineInterval> represented = Intervals(2500000, 2500000);
            Assert.Equal(TimelineVerdict.CountDiffers, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Decoded, 2, 4000, S(0, 1000))));
            Assert.Equal(TimelineVerdict.CountDiffers, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Decoded, 1, 4000, S(0, 1000), S(1000, 1000))));
            Assert.Equal(TimelineVerdict.Unestablished, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Undecodable, 2, 4000, S(0, 1000), S(1000, 1000))));
            Assert.Equal(TimelineVerdict.Unestablished, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Decoded, 2, 0, S(0, 1000), S(1000, 1000))));
            Assert.Equal(TimelineVerdict.Unestablished, EncodeTimeline.Compare(default(ImmutableArray<TimelineInterval>), Decoded(DecodeBackStatus.Decoded, 2, 4000, S(0, 1000), S(1000, 1000))));
            Assert.Equal(TimelineVerdict.Unestablished, EncodeTimeline.Compare(represented, null));
            Assert.Equal(TimelineVerdict.Unestablished, EncodeTimeline.Compare(ImmutableArray<TimelineInterval>.Empty, Decoded(DecodeBackStatus.Decoded, 0, 4000)));
            Assert.Equal(TimelineVerdict.CountDiffers, EncodeTimeline.Compare(ImmutableArray<TimelineInterval>.Empty, Decoded(DecodeBackStatus.Decoded, 1, 4000, S(0, 1000))));
            Assert.Equal(TimelineVerdict.ExcessSamples, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.ExcessSamples, 3, 4000, S(0, 1000), S(1000, 1000), S(2000, 1000))));
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Decoded, 2, 4000, S(0, 1000), S(1000, 1000))));
        }

        [Fact]
        public void Verdict_TheDefaultValue_IsUnestablished_NeverMatches()
        {
            Assert.Equal(TimelineVerdict.Unestablished, default(TimelineVerdict));
            Assert.Equal(TimelineVerdict.Unestablished, (new TimelineVerdict[1])[0]);
        }

        //◆ BoundInference:
        //◆   From:       The exact timing arithmetic cannot represent the running total or timescale.
        //◆   Warrants:   Timing is Unestablished, so neither agreement nor contradiction is established.
        [Fact]
        public void Compare_AConversionItsExactArithmeticCannotRepresent_IsUnestablished_NotTimingDiffers()
        {
            var huge = new TimelineInterval(0, "w", TimelineSegment.Gap, -1, 0, 4700000000000000000, false, false);
            var again = new TimelineInterval(1, "w", TimelineSegment.Gap, -1, 0, 4700000000000000000, false, false);
            Assert.Equal(TimelineVerdict.Unestablished, EncodeTimeline.Compare(ImmutableArray.Create(huge, again), Decoded(DecodeBackStatus.Decoded, 2, 4000, S(0, 1), S(1, 1))));
            Assert.Equal(TimelineVerdict.Unestablished, EncodeTimeline.Compare(Intervals(2500000), Decoded(DecodeBackStatus.Decoded, 1, long.MaxValue / 10000000 + 1, S(0, 1))));
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(Intervals(2500000), Decoded(DecodeBackStatus.Decoded, 1, 4000, S(0, 999))));
        }

        private static ImmutableArray<TimelineInterval> Intervals(params long[] durations)
        {
            var built = new TimelineInterval[durations.Length];
            long at = 5000;
            for (int i = 0; i < durations.Length; i++)
            {
                built[i] = new TimelineInterval(i, "w" + i, TimelineSegment.Gap, -1, at, at + durations[i], false, false);
                at += durations[i];
            }
            return ImmutableArray.Create(built);
        }

        private static DecodedSample S(long presentation, long duration) { return new DecodedSample(presentation, duration); }

        private static DecodeBackOutcome Decoded(DecodeBackStatus status, int frames, long timescale, params DecodedSample[] samples)
        {
            return new DecodeBackOutcome(status, frames, new ContentBinding(1, "00"), ImmutableArray.Create(samples), timescale);
        }

        private static void AssertIntervals(ImmutableArray<TimelineInterval> actual, params TimelineInterval[] expected)
        {
            Assert.False(actual.IsDefault, "the windows were refused as unrepresentable");
            Assert.True(expected.Length == actual.Length, "expected " + Describe(ImmutableArray.Create(expected)) + " got " + Describe(actual));
            for (int i = 0; i < expected.Length; i++)
            {
                TimelineInterval e = expected[i];
                TimelineInterval a = actual[i];
                Assert.True(e.Window == a.Window && e.WindowId == a.WindowId && e.Segment == a.Segment && e.Frame == a.Frame && e.Start == a.Start && e.End == a.End && e.Held == a.Held && e.UnestablishedBoundary == a.UnestablishedBoundary, "interval " + i + ": expected " + Describe(ImmutableArray.Create(expected)) + " got " + Describe(actual));
            }
        }

        private static string Describe(ImmutableArray<TimelineInterval> intervals)
        {
            var text = new System.Text.StringBuilder("[");
            foreach (TimelineInterval i in intervals) text.Append(" (").Append(i.Window).Append(',').Append(i.WindowId).Append(',').Append(i.Segment).Append(',').Append(i.Frame).Append(',').Append(i.Start).Append(',').Append(i.End).Append(i.Held ? ",held" : "").Append(i.UnestablishedBoundary ? ",unestablished" : "").Append(')');
            return text.Append(" ]").ToString();
        }

        private static TimelineInterval F(int window, string id, int frame, long start, long end, bool held) { return new TimelineInterval(window, id, TimelineSegment.Frame, frame, start, end, held, false); }

        private static TimelineInterval G(int window, string id, long start, long end) { return new TimelineInterval(window, id, TimelineSegment.Gap, -1, start, end, false, false); }

        private static TimelineInterval B(int window, string id, long start, long end) { return new TimelineInterval(window, id, TimelineSegment.Between, -1, start, end, false, false); }

        //◆ BoundInference:
        //◆   From:       F, G and B variants with an unestablished boundary.
        //◆   Warrants:   The order or duration at that boundary remains unestablished.
        private static TimelineInterval FU(int window, string id, int frame, long start, long end) { return new TimelineInterval(window, id, TimelineSegment.Frame, frame, start, end, false, true); }

        private static TimelineInterval GU(int window, string id, long start, long end) { return new TimelineInterval(window, id, TimelineSegment.Gap, -1, start, end, false, true); }

        private static WindowFact WindowWithPrecision(string id, long from, long to, long precision, params FrameReference[] frames)
        {
            return new WindowFact(id, new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", Point(Domain, from, precision), Point(Domain, to, precision), false, Point(Domain, from, precision), ImmutableArray.Create(frames), ImmutableArray<MissingExtent>.Empty);
        }

        private static WindowFact Window(string id, long from, long to, params FrameReference[] frames)
        {
            return new WindowFact(id, new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", Point(Domain, from), Point(Domain, to), false, Point(Domain, from), ImmutableArray.Create(frames), ImmutableArray<MissingExtent>.Empty);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give SourceTick and ReceiptTick different values.
        //◇   Because:    A predicate using the source axis fails the case.
        private static FrameReference Frame(long receipt, bool held)
        {
            var captured = new ObservationTime(Domain, true, receipt - 77, receipt, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            return new FrameReference("occ-" + receipt, "frames/frame.jpg", new ContentBinding(10, "ab"), null, captured, captured, held ? FrameRepresentation.Held : FrameRepresentation.Observed, 1);
        }

        private static ObservationTime Point(string domain, long tick, long precision = 1)
        {
            return new ObservationTime(domain, true, tick + 33, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(precision));
        }

        private static ObservationTime PointUnknownSource(long tick)
        {
            return new ObservationTime(Domain, false, tick + 33, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Build the refusal rows through one local helper.
        //◇   Because:    Those rows differ only in the window's own times or its frame array, and the rest of the
        //◇               authored window is the same literal in every row.
        private static bool Unrepresentable(string id, ObservationTime from, ObservationTime to,
            ImmutableArray<FrameReference> frames)
        {
            return EncodeTimeline.Represented(ImmutableArray.Create(new WindowFact(id,
                new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure,
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure), "profile-test", from, to, false, from, frames,
                ImmutableArray<MissingExtent>.Empty))).IsDefault;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep a second window, frame and point builder that names its clock domain.
        //◇   Because:    The union cases need more than one producing clock and a source tick 77 units behind its
        //◇               receipt, which the single-domain builders above cannot express.
        private static WindowFact WindowIn(string id, string domain, long from, long to,
            params FrameReference[] frames)
        { return new WindowFact(id, new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", TimeIn(domain, from), TimeIn(domain, to), false, TimeIn(domain, from), ImmutableArray.Create(frames), ImmutableArray<MissingExtent>.Empty); }

        private static FrameReference FrameIn(string id, string domain, long receipt)
        {
            return new FrameReference("occurrence-" + id, "frames/frame.jpg", new ContentBinding(10, "aa"), null, TimeIn(domain, receipt), TimeIn(domain, receipt), FrameRepresentation.Observed, 1);
        }

        private static ObservationTime TimeIn(string domain, long receipt)
        { return new ObservationTime(domain, true, receipt - 77, receipt, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1)); }
    }
}
