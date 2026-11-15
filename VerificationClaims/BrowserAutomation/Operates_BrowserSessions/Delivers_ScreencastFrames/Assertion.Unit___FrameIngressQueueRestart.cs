//◆ Scope: Check the cadence point a restarted cast's first frame takes, beside an older cast's late frame.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Let 40 ms of the 100 ms cadence pass after the first selection before the restart's frames.
    //◇   Because:    The old cadence point is then 60 ms away, so a frame that waits for it is told apart from one
    //◇               that is due at once.
    public sealed class FrameIngressQueueRestartUnitTest
    {
        private static readonly TimeSpan IntoTheCadence = TimeSpan.FromMilliseconds(40);
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly FrameIngressQueue _queue;

        public FrameIngressQueueRestartUnitTest()
        {
            _queue = new FrameIngressQueue(_clock);
            Assert.Equal(BindAnswer.Bound, _queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds()));
            _queue.Activate();
        }

        //◆ Scope:
        //◆   Covers:     The first frame of a restarted cast is due at once; the next frame of that cast waits a
        //◆               whole cadence from that claim.
        [Fact]
        public void TryClaimDue_GivesARestartedCastsFirstFrameItsPointAtOnce_AndTheNextFrameKeepsTheCadence()
        {
            FirstSelection();
            FrameEvent first = Restarted(110, 1);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(first));
            Assert.Same(first, DueNow());
            Assert.Equal(2, Taken().Sequence);

            FrameEvent next = Restarted(120, 1);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(next));
            FrameEvent due;
            TimeSpan untilDue;
            Assert.False(_queue.TryClaimDue(out due, out untilDue), "the restarted cast's second frame took a point"
                + " of its own");
            Assert.Equal(FrameSamples.Cadence, untilDue);
            _clock.Advance(FrameSamples.Cadence);
            Assert.Same(next, DueNow());
            Assert.Equal(3, Taken().Sequence);
            Assert.Equal(0, _queue.Discarded);
            Assert.Empty(_queue.Losses());
        }

        //◆ Scope:
        //◆   Covers:     An older cast's frame that arrives late beside the restarted cast's waiting first frame
        //◆               neither takes that frame's place nor its point, and is not charged as a loss.
        [Fact]
        public void TryEnqueue_KeepsTheRestartedCastsFirstFrame_WhenAnOlderCastsFrameArrivesLateBesideIt()
        {
            FirstSelection();
            FrameEvent first = Restarted(120, 1);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(first));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(110)));
            Assert.Same(first, DueNow());
            Assert.Equal(2, Taken().Sequence);
            Assert.False(_queue.CandidateWaiting, "the older cast's late frame was kept as a candidate");
            Assert.Equal(1, _queue.Discarded);
            Assert.Empty(_queue.Losses());
        }

        //◆ Scope:
        //◆   Covers:     The restarted cast's first frame waits unclaimed until 250 ms after the last claim (100 ms
        //◆               cadence), then an older cast's frame arrives behind it. The point the pending claim cannot
        //◆               serve is charged once, exactly as an ordinary supersede charges it, at the waiting frame's
        //◆               represented point; the restarted frame is still the one claimed, at once.
        [Fact]
        public void TryEnqueue_ChargesTheMissedPointLikeSupersede_AndKeepsTheRestartedCastsFirstFrame_WhenAnOlderCastsFrameArrivesOverdue()
        {
            FirstSelection();
            FrameEvent first = Restarted(140, 1);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(first));
            _clock.Advance(TimeSpan.FromMilliseconds(250) - IntoTheCadence);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(350)));

            const string onePoint = "Ingress|Ordinary|1|1|True|1|0|1|True|140/140|140/140|140/140|140/140|0";
            Assert.Equal(onePoint, FrameSamples.Describe(_queue.Losses()).TrimEnd(';'));
            Assert.Same(first, DueNow());
            Assert.Equal(2, Taken().Sequence);
            Assert.False(_queue.CandidateWaiting, "the older cast's late frame was kept as a candidate");
            Assert.Equal(1, _queue.Discarded);
            Assert.Equal(onePoint, FrameSamples.Describe(Assert.Single(_queue.Losses())));
        }

        //◆ Scope:
        //◆   Covers:     The restarted cast's first frame waits unclaimed, with delivery held, from 40 ms after the
        //◆               last claim (100 ms cadence). The cutoff latches at 50 ms, before any point was missed. An
        //◆               older cast's frame represented at 20 ms arrives at 250 ms. It is discarded beside the waiting
        //◆               frame and no loss is recorded: a delay after the cutoff makes no missed point.
        [Fact]
        public void TryEnqueue_ChargesNoPoint_WhenAnOlderCastsPreCutoffFrameArrivesLateAfterTheCutoffLatched()
        {
            FirstSelection();
            FrameEvent first = Restarted(140, 1);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(first));
            _clock.Advance(TimeSpan.FromMilliseconds(50) - IntoTheCadence);
            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(150)));
            _clock.Advance(TimeSpan.FromMilliseconds(200));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(120)));

            Assert.Empty(_queue.Losses());
            Assert.Same(first, DueNow());
            Assert.Equal(2, Taken().Sequence);
            Assert.Equal(1, _queue.Discarded);
            Assert.Empty(_queue.Losses());
        }

        //◆ Scope:
        //◆   Covers:     The restarted cast's first frame waits unclaimed from 40 ms after the last claim (100 ms
        //◆               cadence). A cutoff is captured at 230 ms, after two cadences passed. An older cast's frame
        //◆               arrives at 250 ms, before the latch, and the missed point is charged once at the waiting
        //◆               frame's point. The cutoff latches at 260 ms; another older-start frame arrives at 280 ms, in
        //◆               the same interval. The charge stands, nothing more is charged, and the waiting frame is still
        //◆               claimed at once.
        [Fact]
        public void TryEnqueue_KeepsThePointChargedBeforeTheLatch_WhenTheCutoffLatchesAndAnotherOlderFrameArrives()
        {
            FirstSelection();
            FrameEvent first = Restarted(140, 1);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(first));
            _clock.Advance(TimeSpan.FromMilliseconds(230) - IntoTheCadence);
            var cutoff = FrameSamples.Point(330);
            _clock.Advance(TimeSpan.FromMilliseconds(20));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(120)));
            const string onePoint = "Ingress|Ordinary|1|1|True|1|0|1|True|140/140|140/140|140/140|140/140|0";
            Assert.Equal(onePoint, FrameSamples.Describe(Assert.Single(_queue.Losses())));

            _clock.Advance(TimeSpan.FromMilliseconds(10));
            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), cutoff));
            _clock.Advance(TimeSpan.FromMilliseconds(20));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(125)));
            Assert.Equal(onePoint, FrameSamples.Describe(Assert.Single(_queue.Losses())));
            Assert.Same(first, DueNow());
            Assert.Equal(2, Taken().Sequence);
            Assert.Equal(2, _queue.Discarded);
            Assert.Equal(onePoint, FrameSamples.Describe(Assert.Single(_queue.Losses())));
        }

        //◆ Scope:
        //◆   Covers:     An older cast's frame already waiting for the old cadence point is superseded by the
        //◆               restarted cast's first frame, which is due at once; no point was missed, so no loss.
        [Fact]
        public void TryEnqueue_LetsTheRestartedCastsFirstFrameReplaceAnOlderWaitingFrame_AndTakeThePointAtOnce()
        {
            FirstSelection();
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(110)));
            FrameEvent due;
            TimeSpan untilDue;
            Assert.False(_queue.TryClaimDue(out due, out untilDue), "the older cast's frame took a point early");
            Assert.Equal(FrameSamples.Cadence - IntoTheCadence, untilDue);

            FrameEvent first = Restarted(120, 1);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(first));
            Assert.Same(first, DueNow());
            Assert.Equal(2, Taken().Sequence);
            Assert.Equal(1, _queue.Discarded);
            Assert.Empty(_queue.Losses());
        }

        private void FirstSelection()
        {
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(100)));
            Assert.Equal(0, DueNow().Restart);
            Assert.Equal(1, Taken().Sequence);
            _clock.Advance(IntoTheCadence);
        }

        //◆ Invariant:    Claim and admit at the current reading; a candidate that must wait fails the case with the
        //◆               time it was told to wait.
        private FrameEvent DueNow()
        {
            FrameEvent due;
            TimeSpan untilDue;
            Assert.True(_queue.TryClaimDue(out due, out untilDue), "the waiting frame was not due; it was told to wait "
                + untilDue.TotalMilliseconds + " ms");
            Assert.Equal(IngressAnswer.Accepted, _queue.Admit(due, EncodedFrameSample.Decoded(due.Encoded)));
            return due;
        }

        private QueuedFrame Taken()
        {
            QueuedFrame taken;
            Assert.True(_queue.TryTake(out taken), "no selected frame was waiting");
            return taken;
        }

        private static FrameEvent Restarted(long receiptTick, long restart)
        {
            return new FrameEvent(FrameEventKind.Frame, FrameSamples.Execution, FrameSamples.Session,
                FrameSamples.Image(FrameSamples.SampleBytes, 100, 100), FrameSamples.Sampled(receiptTick, null), null,
                null, restart);
        }
    }
}
