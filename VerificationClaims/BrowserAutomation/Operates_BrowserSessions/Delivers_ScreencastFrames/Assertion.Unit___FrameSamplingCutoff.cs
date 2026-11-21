//◆ Scope: Check sampled-wait loss at cutoff, refusal and replacement without retaining frame history.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public sealed class FrameSamplingCutoffUnitTest
    {
        [Fact]
        public void Closing_ReportsUncertainty_WhenAnAdmittedWaitsHeadIsUnorderedAgainstTheCutoff()
        {
            var clock = new UndeliveredTimerClock();
            FrameIngressQueue queue = Started(clock);
            Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(140L)));
            Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(151L)));
            clock.Advance(FrameSamples.Cadence);
            Assert.True(queue.TryClaimDue(out FrameEvent claim, out _));
            AdmitAndTake(queue, claim);
            Assert.True(queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(150L)));
            Assert.True(queue.Close());
            FrameLoss loss = Assert.Single(queue.Losses());
            Assert.Equal(FrameLossGroup.Cutoff, loss.Group);
            Assert.Equal(FrameLossReason.UnorderedCutoff, loss.Reasons);
            Assert.Equal(1L, loss.KnownCount);
            Assert.Equal(2L, queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
        }

        [Fact]
        public void Closing_DisclosesASampledOutEligibleFinalSelection_AndKeepsRepresentedOrTrailingWaitsQuiet()
        {
            (string route, long[] ticks, long cutoff, long missingFrom, long mark)[] rows =
            {
                ("waiting", new long[] { 140, 200 }, 150L, 140L, 1L),
                ("waiting", new long[] { 140, 160, 200 }, 150L, 140L, 1L),
                ("waiting", new long[] { 140, 160, 200 }, 170L, 140L, 1L),
                ("waiting", new long[] { 160, 200 }, 150L, 0L, 1L),
                ("waiting", new long[] { 140, 160, 200 }, 250L, 0L, 2L),
                ("waiting", new long[] { 200, 140 }, 150L, 140L, 1L),
                ("claimed", new long[] { 140, 200 }, 150L, 140L, 1L),
                ("admitted", new long[] { 140, 200 }, 150L, 140L, 2L),
                ("admitted", new long[] { 140, 160, 200 }, 250L, 0L, 2L)
            };
            foreach (var row in rows)
            {
                var clock = new UndeliveredTimerClock();
                FrameIngressQueue queue = Started(clock);
                foreach (long tick in row.ticks)
                    Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(tick)));
                FrameEvent claim = null;
                if (row.route != "waiting")
                {
                    clock.Advance(FrameSamples.Cadence);
                    Assert.True(queue.TryClaimDue(out claim, out _));
                    if (row.route == "admitted") AdmitAndTake(queue, claim);
                }
                Assert.True(queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(row.cutoff)));
                if (row.route == "claimed")
                    Assert.Equal(IngressAnswer.Closed, queue.Admit(claim, EncodedFrameSample.Decoded(claim.Encoded)));
                else if (queue.CandidateWaiting)
                {
                    Assert.True(queue.TryClaimDue(out FrameEvent final, out _));
                    AdmitAndTake(queue, final);
                }
                Assert.True(queue.Close());
                FrameAdmissionSnapshot snapshot = queue.AdmissionFor(FrameSamples.Binding());
                Assert.False(snapshot.UnnumberedImageMayRemain);
                Assert.Equal(row.mark, snapshot.AdmittedThrough);
                if (row.missingFrom == 0L) Assert.Empty(queue.Losses());
                else FullLoss(queue, row.missingFrom, row.cutoff);
            }
        }

        [Fact]
        public void DecodeRefusal_DisclosesTheWaitsEnvelope_AndCountsOneFailedSelection()
        {
            foreach (bool sampled in new[] { false, true })
            {
                var clock = new UndeliveredTimerClock();
                FrameIngressQueue queue = Started(clock);
                if (sampled) Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(140L)));
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(200L)));
                clock.Advance(FrameSamples.Cadence);
                Assert.True(queue.TryClaimDue(out FrameEvent claim, out _));
                Assert.Equal(IngressAnswer.Invalid, queue.Admit(claim, null));
                FrameLoss loss = Assert.Single(queue.Losses());
                Assert.Equal(FrameLossReason.None, loss.Reasons);
                Assert.Equal(1L, loss.KnownCount);
                Assert.True(loss.CountComplete && loss.SourceComplete);
                Assert.Equal(sampled ? 140L : 200L, loss.FirstSource.ReceiptTick);
                Assert.Equal(200L, loss.LastSource.ReceiptTick);
                Assert.False(queue.AdmissionFor(FrameSamples.Binding()).UnnumberedImageMayRemain);
            }
        }

        [Fact]
        public void CrossSessionReplacement_DisclosesTheEndedWait_AndStartsAnIndependentWait()
        {
            var clock = new UndeliveredTimerClock();
            FrameIngressQueue queue = Started(clock);
            Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(140L)));
            Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(160L)));
            Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.FrameOfOtherSession(300L)));
            FullLoss(queue, 140L, 160L);
            Assert.True(queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(250L)));
            Assert.True(queue.Close());
            FullLoss(queue, 140L, 160L);
            Assert.Equal(1L, queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
        }

        [Fact]
        public void Admission_ReleasesTheWholeStaleWait_AndOnlyOneDecodeClaimActsAtATime()
        {
            var clock = new UndeliveredTimerClock();
            FrameIngressQueue queue = Started(clock);
            Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(200L)));
            clock.Advance(FrameSamples.Cadence);
            Assert.True(queue.TryClaimDue(out FrameEvent claim, out _));
            Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(140L)));
            Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(150L)));
            clock.Advance(FrameSamples.Cadence);
            Assert.False(queue.TryClaimDue(out _, out _));
            AdmitAndTake(queue, claim);
            FullLoss(queue, 140L, 150L);
            Assert.False(queue.TryClaimDue(out _, out _));
            Assert.False(queue.AdmissionFor(FrameSamples.Binding()).UnnumberedImageMayRemain);
            Assert.Equal(2L, queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.True(queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(300L)));
            Assert.True(queue.Close());
        }

        [Fact]
        public void Closing_UsesThePreviousAdmissionToDistinguishOneTrailingWait_FromUnknownOlderSampling()
        {
            foreach (bool twoBeyond in new[] { false, true })
            {
                var clock = new UndeliveredTimerClock();
                FrameIngressQueue queue = Started(clock);
                if (twoBeyond)
                    Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(140L)));
                else
                {
                    Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(140L)));
                    clock.Advance(FrameSamples.Cadence);
                    Assert.True(queue.TryClaimDue(out FrameEvent before, out _));
                    AdmitAndTake(queue, before);
                }
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(200L)));
                clock.Advance(FrameSamples.Cadence);
                Assert.True(queue.TryClaimDue(out FrameEvent firstBeyond, out _));
                AdmitAndTake(queue, firstBeyond);
                if (twoBeyond)
                {
                    Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(450L)));
                    clock.Advance(FrameSamples.Cadence);
                    Assert.True(queue.TryClaimDue(out FrameEvent next, out _));
                    AdmitAndTake(queue, next);
                }
                Assert.True(queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(150L)));
                Assert.True(queue.Close());
                if (!twoBeyond) Assert.Empty(queue.Losses());
                else
                {
                    FrameLoss loss = Assert.Single(queue.Losses());
                    Assert.Equal(FrameLossGroup.Cutoff, loss.Group);
                    Assert.Equal(FrameLossReason.UnorderedCutoff, loss.Reasons);
                    Assert.Equal(0L, loss.KnownCount);
                    Assert.False(loss.CountComplete);
                    Assert.False(loss.SourceComplete);
                    Assert.Null(loss.FirstSource);
                    Assert.Null(loss.LastSource);
                }
            }
        }

        [Fact]
        public void Closing_DoesNotInventAnOrdinaryLossEnvelope_ForAnIncomparableMemberOfTheWait()
        {
            foreach (bool unknown in new[] { false, true })
            {
                var clock = new UndeliveredTimerClock();
                FrameIngressQueue queue = Started(clock);
                ObservationTime source = unknown ? null : new ObservationTime("other-domain", true, 140L, 140L,
                    Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point,
                    TimeSpan.FromTicks(1));
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution,
                    FrameEventKind.Frame, source, FrameSamples.SampleBytes, 100, 100)));
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(200L)));
                Assert.True(queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(150L)));
                Assert.True(queue.Close());
                FrameLoss loss = Assert.Single(queue.Losses());
                Assert.Equal(FrameLossGroup.Cutoff, loss.Group);
                Assert.Equal(FrameLossReason.UnorderedCutoff, loss.Reasons);
                Assert.Equal(1L, loss.KnownCount);
                Assert.Equal(1L, queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            }
        }

        private static FrameIngressQueue Started(UndeliveredTimerClock clock)
        {
            var queue = new FrameIngressQueue(clock);
            Assert.Equal(BindAnswer.Bound, queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds(), FrameSamples.Domain));
            queue.Activate();
            Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(100L)));
            Assert.True(queue.TryClaimDue(out FrameEvent first, out _));
            AdmitAndTake(queue, first);
            return queue;
        }

        private static void AdmitAndTake(FrameIngressQueue queue, FrameEvent claim)
        {
            Assert.Equal(IngressAnswer.Accepted, queue.Admit(claim, EncodedFrameSample.Decoded(claim.Encoded)));
            Assert.True(queue.TryTake(out QueuedFrame selected));
            Assert.Same(claim, selected.Frame);
        }

        private static void FullLoss(FrameIngressQueue queue, long from, long through)
        {
            FrameLoss loss = Assert.Single(queue.Losses());
            Assert.Equal(FrameLossGroup.Ordinary, loss.Group);
            Assert.Equal(FrameLossReason.Full, loss.Reasons);
            Assert.Equal(1L, loss.KnownCount);
            Assert.True(loss.CountComplete && loss.SourceComplete);
            Assert.Equal(from, loss.FirstSource.ReceiptTick);
            Assert.Equal(through, loss.LastSource.ReceiptTick);
        }
    }
}
