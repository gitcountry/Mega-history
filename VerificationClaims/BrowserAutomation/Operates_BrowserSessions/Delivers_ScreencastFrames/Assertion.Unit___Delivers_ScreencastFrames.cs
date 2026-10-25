// ◆ Unit cases for the composed screencast unit (its own UnitFactory: stream, queue and real delivery thread) through
//   its offered ingress, subscription and frame-stream control, with a recording sink and a controlled clock.
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    // [Constraint] Proof limit: provider callbacks are driven by the test; real Chrome source/cutoff ordering and the
    //   page lifecycle's subscription are commissioning, not substituted here.
    public sealed class Delivers_ScreencastFramesUnitTest : IDisposable
    {
        private static readonly TimeSpan WaitBound = TimeSpan.FromSeconds(10);
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly RecordingFrameSink _sink = new RecordingFrameSink();
        private readonly IFrameIngress _ingress;
        private readonly IFrameSubscription _subscription;
        private readonly IFrameStreamControl _control;

        public Delivers_ScreencastFramesUnitTest()
        {
            UnitFactory.Create(_clock, out _ingress, out _subscription, out _control);
        }

        private int _reservations;

        // [Constraint] cleanup whatever the case did: release any held sink call, end the reservations the case still
        //   holds, retire the stream and confirm Retired (delivery thread joined) within the bound; otherwise the case
        //   fails visibly.
        public void Dispose()
        {
            _sink.Dispose();
            while (_reservations > 0) EndReservation();
            FrameRetireAnswer retired = RetireUntil(1000, a => a.Status == FrameRetireStatus.Retired);
            if (retired.Status != FrameRetireStatus.Retired) throw new InvalidOperationException("cleanup: the stream did not retire within the bound");
        }

        private bool Reserve()
        {
            bool reserved = _ingress.BeginSubscription();
            if (reserved) _reservations++;
            return reserved;
        }

        private void EndReservation()
        {
            _reservations--;
            _ingress.EndSubscription();
        }

        // [Constraint] bounded polling of RetireFrames, a nonblocking and repeatable status read, until `reached`.
        private FrameRetireAnswer RetireUntil(long cutoff, Func<FrameRetireAnswer, bool> reached)
        {
            var elapsed = Stopwatch.StartNew();
            while (true)
            {
                FrameRetireAnswer answer = _control.RetireFrames(FrameSamples.Retire(cutoff));
                if (reached(answer) || elapsed.Elapsed > WaitBound) return answer;
                Thread.Sleep(5);
            }
        }

        private FrameRetireAnswer RetireUntilRetired(long cutoff) { return RetireUntil(cutoff, a => a.Status == FrameRetireStatus.Retired); }

        // [Constraint] healthy stream: Active subscription, each admitted frame delivered once in Sequence,
        //   Owed(Callbacks) with both counted as delivered while the reservation is held, then (after EndSubscription
        //   alone) Retired with all delivered, observed-empty summaries, the final mark retained and identical answers
        //   on retry.
        [Fact]
        public void Stream_DeliversEveryAdmittedFrame_AndRetiresWithEmptySummaries_WhenHealthy()
        {
            Assert.Equal(FrameControlStatus.Started, _control.StartFrames(FrameSamples.Start(_clock), _sink, CancellationToken.None).Status);
            Assert.Equal(FrameSubscriptionStatus.Active, _subscription.Read(FrameSamples.Execution).Status);
            Assert.True(Reserve());
            Assert.Equal(IngressAnswer.Accepted, _ingress.Enqueue(FrameSamples.Frame(100)));
            Assert.True(_sink.AwaitOffers(1), "the first frame was not delivered");
            Assert.Equal(IngressAnswer.Accepted, _ingress.Enqueue(FrameSamples.Held(200, 100)));
            Assert.True(_sink.AwaitOffers(2), "the held frame was not delivered");
            Assert.Equal(2, _control.ReadAdmitted(FrameSamples.Binding()));

            FrameRetireAnswer owed = RetireUntil(1000, a => a.Delivered == 2);
            Assert.True(owed.Status == FrameRetireStatus.Owed && owed.Owed == FrameOwedStage.Callbacks && owed.Delivered == 2,
                owed.Status + " " + owed.Owed + " delivered " + owed.Delivered);
            EndReservation();

            FrameRetireAnswer retired = RetireUntilRetired(1000);
            Assert.True(retired.Status == FrameRetireStatus.Retired && retired.Owed == FrameOwedStage.None && retired.Delivered == 2 && retired.Discarded == 0,
                retired.Status + " " + retired.Owed + " delivered " + retired.Delivered);
            Assert.False(retired.Losses.IsDefault);
            Assert.Empty(retired.Losses);
            FrameRetireAnswer again = _control.RetireFrames(FrameSamples.Retire(1000));
            Assert.True(again.Status == FrameRetireStatus.Retired && again.Delivered == 2 && again.Losses.IsEmpty, "retry");
            Assert.Equal(new long[] { 1, 2 }, _sink.Offers.Select(o => o.Sequence).ToArray());
            Assert.Equal(new[] { FrameOfferKind.Frame, FrameOfferKind.HeldFrame }, _sink.Offers.Select(o => o.Kind).ToArray());
            Assert.Equal(2, _control.ReadAdmitted(FrameSamples.Binding()));
            Assert.Equal(FrameSubscriptionStatus.Retired, _subscription.Read(FrameSamples.Execution).Status);
            Assert.False(_ingress.BeginSubscription());
        }

        // [Constraint] with the sink held inside an offer: RetireFrames returns at once as Owed(Delivery) once the
        //   last reservation ended. Every sequence admitted before the past-dated latch, the one sampled after the
        //   cutoff (3000) included, drains once inside the mark already published (3), which never shrinks; no loss
        //   is invented, and Retired follows the sink's return. Trailing exclusion is the consumer's window membership.
        [Fact]
        public void Stream_IsOwedDeliveryWhileTheSinkIsHeld_AndDrainsEveryAdmittedSequenceOfThePublishedMark()
        {
            Assert.Equal(FrameControlStatus.Started, _control.StartFrames(FrameSamples.Start(_clock), _sink, CancellationToken.None).Status);
            Assert.True(Reserve());
            _sink.HoldNext();
            try
            {
                Assert.Equal(IngressAnswer.Accepted, _ingress.Enqueue(FrameSamples.Frame(500)));
                Assert.True(_sink.AwaitOffers(1), "the first frame was not offered");
                Assert.Equal(IngressAnswer.Accepted, _ingress.Enqueue(FrameSamples.Frame(600)));
                Assert.Equal(IngressAnswer.Accepted, _ingress.Enqueue(FrameSamples.Frame(3000)));
                Assert.Equal(3, _control.ReadAdmitted(FrameSamples.Binding()));
                EndReservation();
                Task<FrameRetireAnswer> retiring = Task.Run(() => _control.RetireFrames(FrameSamples.Retire(1000)));
                Assert.True(retiring.Wait(WaitBound), "RetireFrames waited for a held sink call");
                Assert.True(retiring.Result.Status == FrameRetireStatus.Owed && retiring.Result.Owed == FrameOwedStage.Delivery, retiring.Result.Status + " " + retiring.Result.Owed);
            }
            finally
            {
                _sink.Release();
            }

            FrameRetireAnswer retired = RetireUntilRetired(1000);
            Assert.True(retired.Status == FrameRetireStatus.Retired && retired.Delivered == 3, retired.Status + " delivered " + retired.Delivered);
            Assert.Equal(new long[] { 1, 2, 3 }, _sink.Offers.Select(o => o.Sequence).ToArray());
            Assert.False(retired.Losses.IsDefault);
            Assert.Empty(retired.Losses);
            Assert.Equal(3, _control.ReadAdmitted(FrameSamples.Binding()));
        }
    }
}
