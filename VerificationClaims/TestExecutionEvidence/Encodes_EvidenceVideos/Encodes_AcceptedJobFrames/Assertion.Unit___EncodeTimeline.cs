//◆ Checks clipping, receipt order, held frames, gaps, window union and sink-rounded timelines.
//◆ Best-known arts: literal golden examples; independent sink observations.
//◇ Minimal sufficiency: no encoder simulation substitutes for observed rounding tables.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◇ Every expected interval is written out as (window index, window id, segment, frame index or -1,
    //◇  start, end, held, UnestablishedBoundary) in persisted units; none is computed from the subject's arithmetic.
    //◇  Bounds carry a Precision of one unit unless a case names another.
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
            //◇ With no image, the representative is the first recorded covering-window index: b=1, c=2.
            //◇  This is presentation metadata only; BOTH memberships and their Missing facts still control disclosure.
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

        //◆ root-gap-final-15 ("Fix both source-shaped media extent predicates"): an extent's own From/To
        //◆  ReceiptTick is always this process's received time, meaningful regardless of SourceKnown, so a
        //◆  same-domain extent whose SOURCE coordinate is unestablished must still split the window at its own
        //◆  established receipt boundary, exactly as the source-known extent in
        //◆  Assertion.Unit___CoverageUnion.cs's Represented_UnselectedWindowKeepsItsMissingClampedAndMembershipFacts
        //◆  already splits [250,500) at 260 and 271.
        [Fact]
        public void Represented_AnExtentWithUnestablishedSourceButAnEstablishedSameDomainReceiptSpan_StillSplitsTheWindowAtItsOwnBoundary()
        {
            var extent = new MissingExtent(PointUnknownSource(300), PointUnknownSource(601), "receipt-established extent");
            var window = new WindowFact("w1", new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure,
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                "profile-test", Point(Domain, 0), Point(Domain, 1000), false, Point(Domain, 0),
                ImmutableArray<FrameReference>.Empty, ImmutableArray.Create(extent));
            //◇ To=601 is the inclusive last missing tick, so the resumed split sits at its exclusive
            //◇  successor 602, the same closed-to-exclusive rule the CoverageUnion case named above shows.
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(window)),
                G(0, "w1", 0, 300), G(0, "w1", 300, 602), G(0, "w1", 602, 1000));
        }

        [Fact]
        public void Represented_UnrepresentableInputs_AreMissing_NoWindowsIsEmpty()
        {
            Assert.True(EncodeTimeline.Represented(default(ImmutableArray<WindowFact>)).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new WindowFact[] { null })).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(Window("w1", 500, 400, Frame(450, false)))).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new WindowFact("w1", new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", Point(Domain, 0), Point(Domain, 100), false, Point(Domain, 0), default(ImmutableArray<FrameReference>), ImmutableArray<MissingExtent>.Empty))).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new WindowFact("w1", new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", null, Point(Domain, 100), false, null, ImmutableArray<FrameReference>.Empty, ImmutableArray<MissingExtent>.Empty))).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new WindowFact("w1", new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", Point("", 0), Point("", 100), false, Point("", 0), ImmutableArray<FrameReference>.Empty, ImmutableArray<MissingExtent>.Empty))).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new WindowFact("w2", new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", Point(Domain, 0), Point("mega-clock-other", 100), false, Point(Domain, 0), ImmutableArray<FrameReference>.Empty, ImmutableArray<MissingExtent>.Empty))).IsDefault);
            var foreignFrame = new FrameReference("o", "frames/frame.jpg", new ContentBinding(1, "00"), null, Point("mega-clock-other", 50), Point("mega-clock-other", 50), FrameRepresentation.Observed, 1);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new WindowFact("w1", new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", Point(Domain, 0), Point(Domain, 100), false, Point(Domain, 0), ImmutableArray.Create(foreignFrame), ImmutableArray<MissingExtent>.Empty))).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new WindowFact("w1", new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", Point(Domain, 0), Point(Domain, 100), false, Point(Domain, 0), ImmutableArray.Create(new FrameReference[] { null }), ImmutableArray<MissingExtent>.Empty))).IsDefault);

            ImmutableArray<TimelineInterval> none = EncodeTimeline.Represented(ImmutableArray<WindowFact>.Empty);
            Assert.False(none.IsDefault);
            Assert.Empty(none);
        }

        //◇ Literal presentations/durations distinguish plain per-sample rounding and cumulative flooring from sink
        //◇ correction.
        //◆ The 30 fps row follows recorded per-sample rules; that ordering was not itself encoded.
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

        //◇ The final sample is uncorrected: ShapedLag/Ahead reject either adjacent duration; earlier samples still
        //◇ correct drift.
        //◇ Exact 2.5 units must round to 3, not half-to-even 2. Literal rows below retain every discriminating expected
        //◇ value.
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

        //◇ Unestablished is kept for what is actually not established: when the conversion's exact
        //◇  integer arithmetic cannot represent the running total or the timescale, nothing is verified or
        //◇  contradicted. A counted, representable comparison never answers Unestablished (the evidenced rows above
        //◇  do not).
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

        //◆ F, G and B after a boundary whose order or duration is unestablished (UnestablishedBoundary).
        private static TimelineInterval FU(int window, string id, int frame, long start, long end) { return new TimelineInterval(window, id, TimelineSegment.Frame, frame, start, end, false, true); }

        private static TimelineInterval GU(int window, string id, long start, long end) { return new TimelineInterval(window, id, TimelineSegment.Gap, -1, start, end, false, true); }

        private static TimelineInterval BU(int window, string id, long start, long end) { return new TimelineInterval(window, id, TimelineSegment.Between, -1, start, end, false, true); }

        private static WindowFact WindowWithPrecision(string id, long from, long to, long precision, params FrameReference[] frames)
        {
            return new WindowFact(id, new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", Point(Domain, from, precision), Point(Domain, to, precision), false, Point(Domain, from, precision), ImmutableArray.Create(frames), ImmutableArray<MissingExtent>.Empty);
        }

        private static WindowFact Window(string id, long from, long to, params FrameReference[] frames)
        {
            return new WindowFact(id, new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", Point(Domain, from), Point(Domain, to), false, Point(Domain, from), ImmutableArray.Create(frames), ImmutableArray<MissingExtent>.Empty);
        }

        //◇ SourceTick differs from ReceiptTick on purpose (as for a held image), so a body that read the
        //◇  source time would be caught.
        private static FrameReference Frame(long receipt, bool held)
        {
            var captured = new ObservationTime(Domain, true, receipt - 77, receipt, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            return new FrameReference("occ-" + receipt, "frames/frame.jpg", new ContentBinding(10, "ab"), null, captured, captured, held ? FrameRepresentation.Held : FrameRepresentation.Observed, 1);
        }

        private static ObservationTime Point(string domain, long tick, long precision = 1)
        {
            return new ObservationTime(domain, true, tick + 33, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(precision));
        }

        //◇ SourceKnown is false; ReceiptTick is still an ordinary established value in this domain.
        private static ObservationTime PointUnknownSource(long tick)
        {
            return new ObservationTime(Domain, false, tick + 33, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }
    }
}
