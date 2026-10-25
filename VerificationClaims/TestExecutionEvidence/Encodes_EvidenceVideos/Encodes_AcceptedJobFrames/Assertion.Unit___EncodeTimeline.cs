// ◆ EncodeTimeline on literal inputs: Represented clipping, ReceiptTick order, held frames, explicit gaps, duplicate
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
    //   start, end, held) in persisted units; none is computed from the subject's arithmetic. Bounds carry a
    //   Precision of one unit unless a case names another.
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

        [Fact]
        public void Represented_DuplicateAndOverlappingWindows_AreEachPreserved_InTheGivenOrder()
        {
            JobWindow first = Window("w1", 100, 600, Frame(100, false), Frame(300, false));
            JobWindow again = Window("w1", 100, 600, Frame(100, false), Frame(300, false));
            JobWindow overlapping = Window("w2", 250, 500, Frame(100, false), Frame(300, false));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(first, again, overlapping)),
                F(0, "w1", 0, 100, 300, false), F(0, "w1", 1, 300, 600, false),
                F(1, "w1", 0, 100, 300, false), F(1, "w1", 1, 300, 600, false),
                F(2, "w2", 0, 250, 300, false), F(2, "w2", 1, 300, 500, false));
        }

        // [Constraint] The explicit-gap decision: a positive established gap between successive windows is its own
        //   Between segment of exactly that span; an overlap, a touching pair and a gap within the bounds' combined
        //   Precision add nothing and keep each window's own duration.
        [Fact]
        public void Represented_PositiveGapBetweenWindows_IsItsOwnSegment_OverlapTouchingAndUnestablishedAddNothing()
        {
            JobWindow a = Window("a", 0, 1000, Frame(0, false));
            JobWindow b = Window("b", 1500, 2000, Frame(1500, false));
            JobWindow c = Window("c", 1800, 2500, Frame(1800, false));
            JobWindow d = Window("d", 2500, 2600);
            JobWindow e = new JobWindow("e", Point(Domain, 2610, 10), Point(Domain, 2700, 10), false, ImmutableArray<JobFrame>.Empty, ImmutableArray<EvidenceGap>.Empty);
            JobWindow f = Window("f", 2712, 2800);
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(a, b, c, d, e, f)),
                F(0, "a", 0, 0, 1000, false), B(1, "b", 1000, 1500), F(1, "b", 0, 1500, 2000, false),
                F(2, "c", 0, 1800, 2500, false), G(3, "d", 2500, 2600), G(4, "e", 2610, 2700), B(5, "f", 2700, 2712), G(5, "f", 2712, 2800));
        }

        // [Constraint] A later window nested inside an earlier one adds no gap, and the next gap is measured from the
        //   latest end of all earlier windows, so no requested time is disclosed again as unrequested.
        [Fact]
        public void Represented_NestedEarlierWindow_TheNextGapIsMeasuredFromTheLatestEarlierEnd()
        {
            JobWindow a = Window("a", 0, 1000, Frame(0, false));
            JobWindow b = Window("b", 100, 200, Frame(100, false));
            JobWindow c = Window("c", 1100, 1500);
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(a, b, c)),
                F(0, "a", 0, 0, 1000, false), F(1, "b", 0, 100, 200, false), B(2, "c", 1000, 1100), G(2, "c", 1100, 1500));
        }

        [Fact]
        public void Represented_EqualLastFrameTimes_WithDifferentWindowEnds_GiveDifferentFinalDurations()
        {
            JobWindow shorter = Window("a", 0, 700, Frame(0, false), Frame(400, false));
            JobWindow longer = Window("b", 0, 1300, Frame(0, false), Frame(400, false));
            AssertIntervals(EncodeTimeline.Represented(ImmutableArray.Create(shorter, longer)),
                F(0, "a", 0, 0, 400, false), F(0, "a", 1, 400, 700, false),
                F(1, "b", 0, 0, 400, false), F(1, "b", 1, 400, 1300, false));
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
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(Window("w1", 0, 100), new JobWindow("w2", Point("mega-clock-other", 0), Point("mega-clock-other", 100), false, ImmutableArray<JobFrame>.Empty, ImmutableArray<EvidenceGap>.Empty))).IsDefault);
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
        public void Compare_UnequalCountsOrAnUnusableDecode_CountDiffers_AnExcessDecodeIsExcessSamples()
        {
            ImmutableArray<TimelineInterval> represented = Intervals(2500000, 2500000);
            Assert.Equal(TimelineVerdict.CountDiffers, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Decoded, 2, 4000, S(0, 1000))));
            Assert.Equal(TimelineVerdict.CountDiffers, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Decoded, 1, 4000, S(0, 1000), S(1000, 1000))));
            Assert.Equal(TimelineVerdict.CountDiffers, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Undecodable, 2, 4000, S(0, 1000), S(1000, 1000))));
            Assert.Equal(TimelineVerdict.CountDiffers, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Decoded, 2, 0, S(0, 1000), S(1000, 1000))));
            Assert.Equal(TimelineVerdict.CountDiffers, EncodeTimeline.Compare(default(ImmutableArray<TimelineInterval>), Decoded(DecodeBackStatus.Decoded, 2, 4000, S(0, 1000), S(1000, 1000))));
            Assert.Equal(TimelineVerdict.CountDiffers, EncodeTimeline.Compare(represented, null));
            Assert.Equal(TimelineVerdict.ExcessSamples, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.ExcessSamples, 3, 4000, S(0, 1000), S(1000, 1000), S(2000, 1000))));
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(represented, Decoded(DecodeBackStatus.Decoded, 2, 4000, S(0, 1000), S(1000, 1000))));
        }

        private static ImmutableArray<TimelineInterval> Intervals(params long[] durations)
        {
            var built = new TimelineInterval[durations.Length];
            long at = 5000;
            for (int i = 0; i < durations.Length; i++)
            {
                built[i] = new TimelineInterval(i, "w" + i, TimelineSegment.Gap, -1, at, at + durations[i], false);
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
                Assert.True(e.Window == a.Window && e.WindowId == a.WindowId && e.Segment == a.Segment && e.Frame == a.Frame && e.Start == a.Start && e.End == a.End && e.Held == a.Held, "interval " + i + ": expected " + Describe(ImmutableArray.Create(expected)) + " got " + Describe(actual));
            }
        }

        private static string Describe(ImmutableArray<TimelineInterval> intervals)
        {
            var text = new System.Text.StringBuilder("[");
            foreach (TimelineInterval i in intervals) text.Append(" (").Append(i.Window).Append(',').Append(i.WindowId).Append(',').Append(i.Segment).Append(',').Append(i.Frame).Append(',').Append(i.Start).Append(',').Append(i.End).Append(i.Held ? ",held" : "").Append(')');
            return text.Append(" ]").ToString();
        }

        private static TimelineInterval F(int window, string id, int frame, long start, long end, bool held) { return new TimelineInterval(window, id, TimelineSegment.Frame, frame, start, end, held); }

        private static TimelineInterval G(int window, string id, long start, long end) { return new TimelineInterval(window, id, TimelineSegment.Gap, -1, start, end, false); }

        private static TimelineInterval B(int window, string id, long start, long end) { return new TimelineInterval(window, id, TimelineSegment.Between, -1, start, end, false); }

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
