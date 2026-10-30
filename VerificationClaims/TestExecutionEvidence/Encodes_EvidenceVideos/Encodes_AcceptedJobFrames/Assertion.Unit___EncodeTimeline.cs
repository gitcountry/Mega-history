// ◆ EncodeTimeline on literal inputs: Represented clipping, ReceiptTick order, held frames, explicit gaps, unioned
//   windows and refused inputs; Compare against rows of the real sink's observed rounding (no owed case here).
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Every expected interval is written out as (window index, window id, segment, frame index or -1,
    //   start, end, held, UnestablishedBoundary) in persisted units; none is computed from the subject's arithmetic.
    //   Bounds carry a Precision of one unit unless a case names another.
    public sealed class EncodeTimelineUnitTest
    {
        private const string Domain = "mega-clock-timeline";

        [Fact]
        public void Represented_OneWindow_GapUntilTheFirstFrame_EachFrameUntilTheNext_TheLastUntilTo()
        {
            JobWindow window = Window("w1", 100, 1000, Frame(200, false), Frame(500, true));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(window)),
                G(0, "w1", 100, 200), F(0, "w1", 0, 200, 500, false), F(0, "w1", 1, 500, 1000, true));
        }

        [Fact]
        public void Represented_FramesGivenOutOfOrder_AreShownInReceiptTickOrder_WithTheirOwnIndex()
        {
            JobWindow window = Window("w1", 100, 1000, Frame(700, false), Frame(300, true), Frame(100, false));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(window)),
                F(0, "w1", 2, 100, 300, false), F(0, "w1", 1, 300, 700, true), F(0, "w1", 0, 700, 1000, false));
        }

        [Fact]
        public void Represented_ClipsToTheWindow_EarlierFrameShownFromFrom_NoTrailingFootageAtOrAfterTo()
        {
            JobWindow window = Window("w1", 100, 1000, Frame(20, false), Frame(60, false), Frame(400, false), Frame(1000, false), Frame(1200, false));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(window)),
                F(0, "w1", 1, 100, 400, false), F(0, "w1", 2, 400, 1000, false));
        }

        [Fact]
        public void Represented_EmptyWindow_IsOneGap_AZeroLengthEmptyWindowShowsNothing()
        {
            JobWindow empty = Window("empty", 100, 900);
            JobWindow instant = Window("instant", 950, 950);
            JobWindow beyond = Window("beyond", 1000, 1500, Frame(1500, false), Frame(1600, false));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(empty, instant, beyond)),
                G(0, "empty", 100, 900), B(1, "instant", 900, 950), B(2, "beyond", 950, 1000), G(2, "beyond", 1000, 1500));
        }

        // [Constraint] Distinct windows 100..600 and 250..500 represent their union once: 500 units, not 750. A
        //   duplicate WindowId is a separate invalid input refused at acceptance (Decides_VideoJobTransitions), never
        //   part of this overlap oracle.
        [Fact]
        public void Represented_DistinctOverlappingWindows_KeepAllContributors_WhileElapsedTimeIsShownOnce()
        {
            JobWindow first = Window("w1", 100, 600, Frame(100, false), Frame(300, false));
            JobWindow overlapping = Window("w2", 250, 500, Frame(100, false), Frame(300, false));
            ImmutableArray<TimelineInterval> actual = EncodeTimeline.Represented(ImmutableArray.Create(first, overlapping));
            AssertIntervals(actual,
                F(0, "w1", 0, 100, 250, false), F(1, "w2", 0, 250, 300, false),
                F(1, "w2", 1, 300, 500, false), F(0, "w1", 1, 500, 600, false));
            long total = 0;
            foreach (TimelineInterval interval in actual) total += interval.End - interval.Start;
            Assert.Equal(500, total);
        }

        // [Constraint] Literal coordinate-union rows: every requested membership boundary remains, footage is
        //   represented once, and only established unrequested spans become Between. Touch/precision ambiguity
        //   is disclosed at the next represented coordinate without inventing its missing duration.
        [Fact]
        public void Represented_PositiveGapBetweenWindows_IsItsOwnSegment_OverlapAddsNothing_TouchingAndUnestablishedAreDisclosed()
        {
            JobWindow a = Window("a", 0, 1000, Frame(0, false));
            JobWindow b = Window("b", 1500, 2000, Frame(1500, false));
            JobWindow c = Window("c", 1800, 2500, Frame(1800, false));
            JobWindow d = Window("d", 2500, 2600);
            JobWindow e = new JobWindow("e", Point(Domain, 2610, 10), Point(Domain, 2700, 10), false, ImmutableArray<JobFrame>.Empty, ImmutableArray<EvidenceGap>.Empty);
            JobWindow f = Window("f", 2712, 2800);
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(a, b, c, d, e, f)),
                F(0, "a", 0, 0, 1000, false), B(1, "b", 1000, 1500), F(1, "b", 0, 1500, 1800, false),
                F(2, "c", 0, 1800, 2000, false), F(2, "c", 0, 2000, 2500, false), GU(3, "d", 2500, 2600), GU(4, "e", 2610, 2700), B(5, "f", 2700, 2712), G(5, "f", 2712, 2800));
        }

        // [Constraint] Literal coordinate-union rows: every requested membership boundary remains, footage is
        //   represented once, and only established unrequested spans become Between. Touch/precision ambiguity
        //   is disclosed at the next represented coordinate without inventing its missing duration.
        [Fact]
        public void Represented_NestedEarlierWindow_IsSubtractedFromTheNextTransition_NoRequestedTimeBecomesBetween()
        {
            JobWindow a = Window("a", 0, 1000, Frame(0, false));
            JobWindow b = Window("b", 100, 200, Frame(100, false));
            JobWindow c = Window("c", 1100, 1500);
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(a, b, c)),
                F(0, "a", 0, 0, 100, false), F(1, "b", 0, 100, 200, false), F(0, "a", 0, 200, 1000, false), B(2, "c", 1000, 1100), G(2, "c", 1100, 1500));
        }

        // [Constraint] Literal coordinate-union rows: every requested membership boundary remains, footage is
        //   represented once, and only established unrequested spans become Between. Touch/precision ambiguity
        //   is disclosed at the next represented coordinate without inventing its missing duration.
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

        // [Constraint] Literal coordinate-union rows: every requested membership boundary remains, footage is
        //   represented once, and only established unrequested spans become Between. Touch/precision ambiguity
        //   is disclosed at the next represented coordinate without inventing its missing duration.
        [Fact]
        public void Represented_BoundariesInsideTheUnion_WithinPrecision_AreUnestablished_ClearOnesAreBetweenOrNothing()
        {
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 10, 100))),
                G(0, "a", 0, 10), GU(2, "c", 10, 100), GU(1, "b", 100, 110));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 9, 90))),
                G(0, "a", 0, 9), G(0, "a", 9, 10), GU(2, "c", 10, 90), B(1, "b", 90, 100), G(1, "b", 100, 110));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 20, 90))),
                G(0, "a", 0, 10), B(2, "c", 10, 20), G(2, "c", 20, 90), B(1, "b", 90, 100), G(1, "b", 100, 110));
            // With no image, the representative is the first recorded covering-window index: b=1, c=2.
            // This is presentation metadata only; BOTH memberships and their Missing facts still control disclosure.
            var overlapping = ImmutableArray.Create(Window("a", 0, 10), Window("b", 100, 110), Window("c", 5, 105));
            ImmutableArray<TimelineInterval> represented = EncodeTimeline.Represented(overlapping);
            Assert.Equal(2, represented[3].Contributors.Length);
            Assert.Equal(1, represented[3].Contributors[0].Window);
            Assert.Equal(2, represented[3].Contributors[1].Window);
            Assert.Equal(-1, represented[3].Contributors[0].Frame);
            Assert.Equal(-1, represented[3].Contributors[1].Frame);
            Assert.Empty(overlapping[1].Missing);
            Assert.Empty(overlapping[2].Missing);
            Assert.False(FrameDisclosure.For(represented[3], overlapping, false).MissingBand);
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
            Assert.False(FrameDisclosure.For(nearEndTimeline[3], nearEnd, false).MissingBand);
            AssertIntervals(nearEndTimeline,
                G(0, "a", 0, 10), B(2, "c", 10, 20), G(2, "c", 20, 100), G(1, "b", 100, 101), GU(1, "b", 101, 110));
        }

        // [Constraint] Literal coordinate-union rows: every requested membership boundary remains, footage is
        //   represented once, and only established unrequested spans become Between. Touch/precision ambiguity
        //   is disclosed at the next represented coordinate without inventing its missing duration.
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

        // [Constraint] Literal coordinate-union rows: every requested membership boundary remains, footage is
        //   represented once, and only established unrequested spans become Between. Touch/precision ambiguity
        //   is disclosed at the next represented coordinate without inventing its missing duration.
        [Fact]
        public void Represented_CoordinateUnionCanLeaveSeveralUnrequestedParts_InternalGapsStayRequested()
        {
            JobWindow a = Window("a", 0, 10, Frame(0, false));
            JobWindow b = Window("b", 100, 110, Frame(100, false));
            JobWindow c = Window("c", 40, 50);
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(a, b, c)),
                F(0, "a", 0, 0, 10, false), B(2, "c", 10, 40), G(2, "c", 40, 50), B(1, "b", 50, 100), F(1, "b", 0, 100, 110, false));
        }

        // [Constraint] Literal coordinate-union rows: every requested membership boundary remains, footage is
        //   represented once, and only established unrequested spans become Between. Touch/precision ambiguity
        //   is disclosed at the next represented coordinate without inventing its missing duration.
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
            JobWindow shorter = Window("a", 0, 700, Frame(0, false), Frame(400, false));
            JobWindow longer = Window("b", 0, 1300, Frame(0, false), Frame(400, false));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(shorter, longer)),
                F(1, "b", 0, 0, 400, false), F(1, "b", 1, 400, 700, false), F(1, "b", 1, 700, 1300, false));
        }

        [Fact]
        public void Represented_EqualReceiptTicks_TheEarlierGivenFrameHasNoDuration_AndIsNotShown()
        {
            JobWindow window = Window("w1", 0, 1000, Frame(300, false), Frame(300, true));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(window)),
                G(0, "w1", 0, 300), F(0, "w1", 1, 300, 1000, true));
        }

        [Fact]
        public void Represented_UnrepresentableInputs_AreMissing_NoWindowsIsEmpty()
        {
            Assert.True(EncodeTimeline.Represented(default(ImmutableArray<JobWindow>)).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new JobWindow[] { null })).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(Window("w1", 500, 400, Frame(450, false)))).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new JobWindow("w1", Point(Domain, 0), Point(Domain, 100), false, default(ImmutableArray<JobFrame>), ImmutableArray<EvidenceGap>.Empty))).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new JobWindow("w1", null, Point(Domain, 100), false, ImmutableArray<JobFrame>.Empty, ImmutableArray<EvidenceGap>.Empty))).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new JobWindow("w1", Point("", 0), Point("", 100), false, ImmutableArray<JobFrame>.Empty, ImmutableArray<EvidenceGap>.Empty))).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new JobWindow("w2", Point(Domain, 0), Point("mega-clock-other", 100), false, ImmutableArray<JobFrame>.Empty, ImmutableArray<EvidenceGap>.Empty))).IsDefault);
            var foreignFrame = new JobFrame(Reference(), new SourceOccurrence("o", null, Point("mega-clock-other", 50), false, new ContentBinding(1, "00")));
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new JobWindow("w1", Point(Domain, 0), Point(Domain, 100), false, ImmutableArray.Create(foreignFrame), ImmutableArray<EvidenceGap>.Empty))).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(new JobWindow("w1", Point(Domain, 0), Point(Domain, 100), false, ImmutableArray.Create(new JobFrame[] { null }), ImmutableArray<EvidenceGap>.Empty))).IsDefault);

            ImmutableArray<TimelineInterval> none = EncodeTimeline.Represented(ImmutableArray<JobWindow>.Empty);
            Assert.False(none.IsDefault);
            Assert.Empty(none);
        }

        // [Constraint] Compare's literal rows. Durations 0.25 s, 1/3 s, 1/3 s and 1/6 s at the observed 4000 Hz sink
        //   give presentations 0, 1000, 2333, 3666 and durations 1000, 1333, 1333, 667. The 30 fps row is a row of
        //   the observed rule (its per-sample values come from the real 30 fps table; this order was not encoded).
        //   The recorded real-sink tables (SinkObservationsTestData) match, while the same Tiny input written by plain
        //   per-sample half-up (1000, 2, 2, 2, ...) or by flooring cumulative starts (1000, 1, 2, 1, ...) does not.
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

        // [Constraint] Compare's last-sample rows (EncodeTimeline.Compare: the last sample is never drift-corrected).
        //   The two recorded product-shaped series (SinkObservationsTestData.ShapedLag and ShapedAhead) match as the
        //   sink wrote them, while the drift-corrected last sample (1064, 750) or one off the other way (1062, 752)
        //   differs. Short rows: 2500000 then 3750 x3 is written 1000, 2, 2, 2 (a run-ahead of 1.5 kept) and 2500000
        //   then 625 x5 is 1000, 0, 0, 0, 0, 0 (a lag of 1.25 kept), the corrected forms differ; one more 3750 makes
        //   the fourth sample an earlier one, whose drift is still corrected (1000, 2, 2, 1, 2), so leaving every
        //   sample uncorrected (1000, 2, 2, 2, 2) differs. A last sample of exactly 2.5 units (2500000 then 6250) is
        //   written 1000, 3: half-up, so the half-to-even 2 differs.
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

        // [Constraint] A decoded outcome whose samples last the given durations and present at their running sum.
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

        // [Constraint] A verdict that was never assigned (a defaulted field or array element) reads as Unestablished,
        //   never as Matches.
        [Fact]
        public void Verdict_TheDefaultValue_IsUnestablished_NeverMatches()
        {
            Assert.Equal(TimelineVerdict.Unestablished, default(TimelineVerdict));
            Assert.Equal(TimelineVerdict.Unestablished, (new TimelineVerdict[1])[0]);
        }

        // [Constraint] Unestablished is kept for what is actually not established: when the conversion's exact
        //   integer arithmetic cannot represent the running total or the timescale, nothing is verified or
        //   contradicted. A counted, representable comparison never answers Unestablished (the evidenced rows above
        //   do not).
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

        // [Constraint] F, G and B after a boundary whose order or duration is unestablished (UnestablishedBoundary).
        private static TimelineInterval FU(int window, string id, int frame, long start, long end) { return new TimelineInterval(window, id, TimelineSegment.Frame, frame, start, end, false, true); }

        private static TimelineInterval GU(int window, string id, long start, long end) { return new TimelineInterval(window, id, TimelineSegment.Gap, -1, start, end, false, true); }

        private static TimelineInterval BU(int window, string id, long start, long end) { return new TimelineInterval(window, id, TimelineSegment.Between, -1, start, end, false, true); }

        private static JobWindow WindowWithPrecision(string id, long from, long to, long precision, params JobFrame[] frames)
        {
            return new JobWindow(id, Point(Domain, from, precision), Point(Domain, to, precision), false, ImmutableArray.Create(frames), ImmutableArray<EvidenceGap>.Empty);
        }

        private static JobWindow Window(string id, long from, long to, params JobFrame[] frames)
        {
            return new JobWindow(id, Point(Domain, from), Point(Domain, to), false, ImmutableArray.Create(frames), ImmutableArray<EvidenceGap>.Empty);
        }

        // [Constraint] SourceTick differs from ReceiptTick on purpose (as for a held image), so a body that read the
        //   source time would be caught.
        private static JobFrame Frame(long receipt, bool held)
        {
            var captured = new ObservationTime(Domain, true, receipt - 77, receipt, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            return new JobFrame(Reference(), new SourceOccurrence("occ-" + receipt, null, captured, held, new ContentBinding(10, "ab")));
        }

        private static ObservationTime Point(string domain, long tick, long precision = 1)
        {
            return new ObservationTime(domain, true, tick + 33, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(precision));
        }

        private static EvidenceReference Reference() { return new EvidenceReference("exec-1", "item", 1, "g1", 10, "ab"); }
    }
}
