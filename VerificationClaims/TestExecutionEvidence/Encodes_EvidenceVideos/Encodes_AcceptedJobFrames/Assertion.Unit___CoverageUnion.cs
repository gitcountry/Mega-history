//◆ Scope:        Checks literal coverage-union boundaries, empty tails and unrelated clocks.
//◆ Best-known arts: set-algebra boundary tests; independent examples.
//◇ Minimal sufficiency: finite input intervals only; no capture or codec claim.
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
    public sealed class CoverageUnionUnitTest
    {
        [Fact]
        public void Represented_OverlappingDistinctWindowsSplitAtMembershipAndUseTheLatestApplicableImageOnce()
        {
            WindowFact first = Window("w1", "domain", 100, 600, Frame("a", "domain", 100), Frame("b", "domain", 500));
            WindowFact second = Window("w2", "domain", 250, 500, Frame("c", "domain", 300));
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
            WindowFact first = Window("a", "domain", 0, 100, Frame("image", "domain", 50));
            WindowFact empty = Window("b", "domain", 75, 200);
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
            WindowFact first = Window("a", "clock-a", 0, 100, Frame("a", "clock-a", 50));
            WindowFact second = Window("b", "clock-b", -9000, -8900, Frame("b", "clock-b", -8990));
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
            WindowFact first = Window("w1", "domain", 100, 600, Frame("a", "domain", 100), Frame("b", "domain", 500));
            var gap = new MissingExtent(Time("domain", 260), Time("domain", 270), "literal missing extent");
            var second = new WindowFact("w2", new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", Time("domain", 250), Time("domain", 500), true, Time("domain", 250), ImmutableArray.Create(Frame("c", "domain", 300)), ImmutableArray.Create(gap));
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
            FrameReference earlier = Frame("same-bytes-first", "domain", 100);
            FrameReference later = Frame("same-bytes-second", "domain", 100);
            var window = Window("w", "domain", 0, 300, earlier, later);
            ImmutableArray<TimelineInterval> actual = EncodeTimeline.Represented(ImmutableArray.Create(window));
            Assert.Equal(new long[] { 0, 100 }, actual.Select(i => i.Start));
            //◆ Meaning:
            //◆   From:       The equal-coordinate presentation order in this test.
            //◆   Warrants:   A deterministic rendering convention.
            //◆   Excludes:   An inferred occurrence sequence.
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
            WindowFact repeated = Window("again", "domain", 0, 300, later);
            actual = EncodeTimeline.Represented(ImmutableArray.Create(Window("first", "domain", 0, 300, later), repeated));
            Assert.False(actual[1].UnestablishedSelection);
            Assert.Equal(new[] { 0, 1 }, actual[1].Contributors.Select(c => c.Window));
        }

        [Fact]
        public void Represented_PrecisionDoesNotEstablishCompetingImageOrder_AndNoMidpointIsInvented()
        {
            var windows = ImmutableArray.Create(Window("a", "domain", 0, 300, Frame("a", "domain", 100)),
                Window("b", "domain", 0, 300, Frame("b", "domain", 101)));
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
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(Window("overflow", "domain", long.MinValue, long.MaxValue))).IsDefault);
            Assert.True(EncodeTimeline.Represented(ImmutableArray.Create(Window("a", "a", 0, long.MaxValue), Window("b", "b", 0, 1))).IsDefault);
            ImmutableArray<TimelineInterval> healthy = EncodeTimeline.Represented(ImmutableArray.Create(Window("a", "a", 0, long.MaxValue - 1), Window("b", "b", 0, 1)));
            Assert.False(healthy.IsDefault);
            Assert.Equal(long.MaxValue - 1, healthy[0].End);
            Assert.True(healthy[1].UnestablishedBoundary);
        }

        private static WindowFact Window(string id, string domain, long from, long to, params FrameReference[] frames)
        { return new WindowFact(id, new CommandReference("exec-1", "admission", 1), TriggerClass.BlockingFailure, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), "profile-test", Time(domain, from), Time(domain, to), false, Time(domain, from), ImmutableArray.Create(frames), ImmutableArray<MissingExtent>.Empty); }

        private static FrameReference Frame(string id, string domain, long receipt)
        {
            return new FrameReference("occurrence-" + id, "frames/frame.jpg", new ContentBinding(10, "aa"), null, Time(domain, receipt), Time(domain, receipt), FrameRepresentation.Observed, 1);
        }

        private static ObservationTime Time(string domain, long receipt)
        { return new ObservationTime(domain, true, receipt - 77, receipt, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1)); }
    }
}
