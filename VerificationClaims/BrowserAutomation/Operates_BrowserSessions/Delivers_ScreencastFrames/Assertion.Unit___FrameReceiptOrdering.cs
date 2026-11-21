//◆ Scope: Check receipt ordering at candidate replacement, admission, decode refusal and the capture cutoff.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public sealed class FrameReceiptOrderingUnitTest
    {
        [Fact]
        public void WaitingCandidate_KeepsTheNewestComparableReceipt_WithoutLossAfterItsAdmission()
        {
            foreach (long tick in new[] { 150L, 200L, 300L })
            {
                var clock = new UndeliveredTimerClock();
                FrameIngressQueue queue = Started(clock, FrameSamples.Domain);
                FrameEvent waiting = FrameSamples.Frame(200L);
                FrameEvent arriving = FrameSamples.Frame(tick);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(waiting));
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(arriving));
                clock.Advance(FrameSamples.Cadence);
                QueuedFrame selected = Selected(queue);
                Assert.Same(tick < 200L ? waiting : arriving, selected.Frame);
                Assert.Equal(2L, selected.Sequence);
                Assert.Equal(1L, queue.Discarded);
                Assert.Empty(queue.Losses());
            }
        }

        [Fact]
        public void Admit_ReleasesTheOlderCandidateOnlyAfterTheNewerClaimAcquiresANumber()
        {
            foreach (string outcome in new[] { "accepted", "decode-refused", "cutoff-refused" })
            {
                var clock = new UndeliveredTimerClock();
                FrameIngressQueue queue = Started(clock, FrameSamples.Domain);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(200L)));
                clock.Advance(FrameSamples.Cadence);
                Assert.True(queue.TryClaimDue(out FrameEvent claim, out _));
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(140L)));
                if (outcome == "cutoff-refused")
                    Assert.True(queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(150L)));
                IngressAnswer answer = queue.Admit(claim,
                    outcome == "decode-refused" ? null : EncodedFrameSample.Decoded(claim.Encoded));
                if (outcome == "accepted")
                {
                    Assert.Equal(IngressAnswer.Accepted, answer);
                    Assert.True(queue.TryTake(out QueuedFrame taken));
                    Assert.Equal(200L, taken.Frame.Source.ReceiptTick);
                    Assert.Equal(2L, taken.Sequence);
                    Assert.False(queue.TryClaimDue(out _, out _));
                    Assert.False(queue.AdmissionFor(FrameSamples.Binding()).UnnumberedImageMayRemain);
                    FullLossAt(queue, 140L);
                }
                else
                {
                    Assert.Equal(outcome == "decode-refused" ? IngressAnswer.Invalid : IngressAnswer.Closed,
                        answer);
                    Assert.True(queue.AdmissionFor(FrameSamples.Binding()).UnnumberedImageMayRemain);
                    clock.Advance(FrameSamples.Cadence);
                    QueuedFrame taken = Selected(queue);
                    Assert.Equal(140L, taken.Frame.Source.ReceiptTick);
                    Assert.Equal(2L, taken.Sequence);
                    if (outcome == "decode-refused")
                    {
                        FrameLoss loss = Assert.Single(queue.Losses());
                        Assert.Equal(FrameLossReason.None, loss.Reasons);
                        Assert.Equal(1L, loss.KnownCount);
                        Assert.Equal(200L, loss.FirstSource.ReceiptTick);
                        Assert.Equal(200L, loss.LastSource.ReceiptTick);
                    }
                    else Assert.Empty(queue.Losses());
                }
            }
        }

        [Fact]
        public void AdmissionFrontier_SurvivesUnknownAndForeignDomains_RejectsOneTickEarlierAndAcceptsEqual()
        {
            foreach (bool boundDomain in new[] { false, true })
            foreach (bool unknown in new[] { false, true })
            {
                var clock = new UndeliveredTimerClock();
                FrameIngressQueue queue = Started(clock, boundDomain ? FrameSamples.Domain : null);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(200L)));
                clock.Advance(FrameSamples.Cadence);
                Assert.Equal(2L, Selected(queue).Sequence);
                ObservationTime foreign = unknown ? null : new ObservationTime("foreign-domain", true, 300L,
                    300L, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset),
                    TimeShape.Point, TimeSpan.FromTicks(1));
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution,
                    FrameEventKind.Frame, foreign, FrameSamples.SampleBytes, 100, 100)));
                clock.Advance(FrameSamples.Cadence);
                Assert.Equal(3L, Selected(queue).Sequence);
                Assert.Equal(IngressAnswer.Full, queue.TryEnqueue(FrameSamples.Frame(199L)));
                Assert.False(queue.AdmissionFor(FrameSamples.Binding()).UnnumberedImageMayRemain);
                Assert.Equal(3L, queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
                FullLossAt(queue, 199L);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(200L)));
                clock.Advance(FrameSamples.Cadence);
                Assert.Equal(4L, Selected(queue).Sequence);
                FullLossAt(queue, 199L);
            }
        }

        [Fact]
        public void Closing_AdmitsAnEligibleEarlierReceipt_AfterDroppingAnUnadmittedTrailingCandidate()
        {
            var clock = new UndeliveredTimerClock();
            FrameIngressQueue queue = Started(clock, FrameSamples.Domain);
            Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(200L)));
            Assert.True(queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(150L)));
            Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(140L)));
            QueuedFrame taken = Selected(queue);
            Assert.Equal(140L, taken.Frame.Source.ReceiptTick);
            Assert.Equal(2L, taken.Sequence);
            Assert.Equal(1L, queue.Discarded);
            Assert.Empty(queue.Losses());
            Assert.True(queue.Close());
            FrameAdmissionSnapshot final = queue.AdmissionFor(FrameSamples.Binding());
            Assert.Equal(2L, final.AdmittedThrough);
            Assert.False(final.UnnumberedImageMayRemain);
        }

        private static FrameIngressQueue Started(UndeliveredTimerClock clock, string domain)
        {
            var queue = new FrameIngressQueue(clock);
            Assert.Equal(BindAnswer.Bound, queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds(), domain));
            queue.Activate();
            Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(FrameSamples.Frame(100L)));
            Assert.Equal(1L, Selected(queue).Sequence);
            return queue;
        }

        private static QueuedFrame Selected(FrameIngressQueue queue)
        {
            Assert.True(queue.TryClaimDue(out FrameEvent claim, out _));
            Assert.Equal(IngressAnswer.Accepted, queue.Admit(claim, EncodedFrameSample.Decoded(claim.Encoded)));
            Assert.True(queue.TryTake(out QueuedFrame selected));
            return selected;
        }

        private static void FullLossAt(FrameIngressQueue queue, long tick)
        {
            FrameLoss loss = Assert.Single(queue.Losses());
            Assert.Equal(FrameLossStage.Ingress, loss.Stage);
            Assert.Equal(FrameLossGroup.Ordinary, loss.Group);
            Assert.Equal(FrameLossReason.Full, loss.Reasons);
            Assert.Equal(1L, loss.KnownCount);
            Assert.True(loss.CountComplete);
            Assert.True(loss.SourceComplete);
            Assert.Equal(tick, loss.FirstSource.ReceiptTick);
            Assert.Equal(tick, loss.LastSource.ReceiptTick);
        }
    }
}
