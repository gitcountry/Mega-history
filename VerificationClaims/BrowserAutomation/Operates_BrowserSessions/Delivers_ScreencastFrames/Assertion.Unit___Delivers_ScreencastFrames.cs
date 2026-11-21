//◆ Scope: Check real frame stream, queue and delivery thread through UnitFactory.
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
    //◆ Scope:
    //◆   Covers:     Real composed delivery and queue with test-driven callbacks and cadence.
    //◆   Excludes:   Real Chrome, wall-clock cadence or native page subscription.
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
            UnitFactory.Create(_clock, new FrameClockObservation(_clock), out _ingress, out _subscription, out _control);
        }

        private int _reservations;

        //◆ Duty:
        //◆   Actor:      Arrangement
        //◆   Do:         Release held sink calls, end owned reservations and require the delivery thread to join within
        //◆               the bound.
        public void Dispose()
        {
            _sink.Release();
            Exception failure = null;
            try
            {
                while (_reservations > 0) EndReservation();
                FrameRetireAnswer retired = RetireUntil(1000, a => a.Status == FrameRetireStatus.Retired);
                if (retired.Status != FrameRetireStatus.Retired) throw new InvalidOperationException("cleanup: the stream did not retire within the bound");
            }
            catch (Exception cleanup) { failure = cleanup; }
            try { _sink.Dispose(); }
            catch (Exception cleanup)
            {
                failure = failure == null ? cleanup : new AggregateException("stream and sink cleanup failed", failure, cleanup);
            }
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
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

        [Fact]
        public void Stream_DeliversOneFramePerCadencePoint_AndRetiresWithEmptySummaries_WhenHealthy()
        {
            Assert.Equal(FrameControlStatus.Started, _control.StartFrames(FrameSamples.Start(_clock), _sink, CancellationToken.None).Status);
            Assert.Equal(FrameSubscriptionStatus.Active, _subscription.Read(FrameSamples.Execution).Status);
            Assert.True(Reserve());
            Assert.Equal(IngressAnswer.Buffered, _ingress.Enqueue(FrameSamples.Frame(100)));
            Assert.True(_sink.AwaitOffers(1), "the first frame was not delivered");
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Buffered, _ingress.Enqueue(FrameSamples.Held(200, 100)));
            Assert.True(_sink.AwaitOffers(2), "the held frame was not delivered");
            Assert.Equal(2, _control.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);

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
            Assert.Equal(2, _control.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
            Assert.Equal(FrameSubscriptionStatus.Retired, _subscription.Read(FrameSamples.Execution).Status);
            Assert.False(_ingress.BeginSubscription());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Admit the trailing sample before latching the cutoff.
        //◇   Because:    It must still drain; excluding it from frozen footage membership belongs to Capture.
        [Fact]
        public void Stream_IsOwedDeliveryWhileTheSinkIsHeld_AndDrainsEveryAdmittedSequenceOfThePublishedMark()
        {
            Assert.Equal(FrameControlStatus.Started, _control.StartFrames(FrameSamples.Start(_clock), _sink, CancellationToken.None).Status);
            Assert.True(Reserve());
            Assert.Equal(IngressAnswer.Buffered, _ingress.Enqueue(FrameSamples.Frame(500)));
            Assert.True(_sink.AwaitOffers(1), "the first frame was not offered");
            _clock.Advance(FrameSamples.Cadence);
            _sink.HoldNext();
            try
            {
                Assert.Equal(IngressAnswer.Buffered, _ingress.Enqueue(FrameSamples.Frame(3000)));
                Assert.True(_sink.AwaitOffers(2), "the trailing frame was not offered");
                Assert.Equal(2, _control.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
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
            Assert.True(retired.Status == FrameRetireStatus.Retired && retired.Delivered == 2, retired.Status + " delivered " + retired.Delivered);
            Assert.Equal(new long[] { 1, 2 }, _sink.Offers.Select(o => o.Sequence).ToArray());
            Assert.False(retired.Losses.IsDefault);
            Assert.Empty(retired.Losses);
            Assert.Equal(2, _control.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the sink beyond a second cadence point.
        //◇   Because:    One witnessed overdue point is lost, whereas extra repaints within one point are not.
        [Fact]
        public void Stream_RecordsAnHonestGap_WhenASlowSinkLetsADueSelectionGoBy()
        {
            Assert.Equal(FrameControlStatus.Started, _control.StartFrames(FrameSamples.Start(_clock), _sink, CancellationToken.None).Status);
            Assert.True(Reserve());
            Assert.Equal(IngressAnswer.Buffered, _ingress.Enqueue(FrameSamples.Frame(100)));
            Assert.True(_sink.AwaitOffers(1), "the first frame was not offered");
            _clock.Advance(FrameSamples.Cadence);
            _sink.HoldNext();
            try
            {
                Assert.Equal(IngressAnswer.Buffered, _ingress.Enqueue(FrameSamples.Frame(200)));
                Assert.True(_sink.AwaitOffers(2), "the second frame was not offered");
                _clock.Advance(FrameSamples.Cadence);
                _clock.Advance(FrameSamples.Cadence);
                Assert.Equal(IngressAnswer.Buffered, _ingress.Enqueue(FrameSamples.Frame(300)));
                Assert.Equal(IngressAnswer.Buffered, _ingress.Enqueue(FrameSamples.Frame(400)));
            }
            finally
            {
                _sink.Release();
            }
            Assert.True(_sink.AwaitOffers(3), "the newest sample was not offered after the sink was released");
            EndReservation();

            FrameRetireAnswer retired = RetireUntilRetired(1000);
            Assert.True(retired.Status == FrameRetireStatus.Retired && retired.Delivered == 3 && retired.Discarded == 1,
                retired.Status + " delivered " + retired.Delivered + " discarded " + retired.Discarded);
            Assert.Equal(new long[] { 1, 2, 3 }, _sink.Offers.Select(o => o.Sequence).ToArray());
            Assert.Equal("Ingress|Ordinary|1|1|True|1|0|1|True|300/300|300/300|300/300|300/300|0;", FrameSamples.Describe(retired.Losses));
            Assert.Equal(3, _control.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Send no more callback or time advance.
        //◇   Because:    Only cutoff can select the quiet page’s last repaint.
        [Fact]
        public void Stream_DeliversTheFinalRepaintAtRetirement_WhenNoFurtherCallbackArrives()
        {
            Assert.Equal(FrameControlStatus.Started, _control.StartFrames(FrameSamples.Start(_clock), _sink, CancellationToken.None).Status);
            Assert.True(Reserve());
            Assert.Equal(IngressAnswer.Buffered, _ingress.Enqueue(FrameSamples.Frame(100)));
            Assert.True(_sink.AwaitOffers(1), "the first frame was not offered");
            FrameEvent repaint = FrameSamples.Frame(200);
            Assert.Equal(IngressAnswer.Buffered, _ingress.Enqueue(repaint));
            Assert.Equal(1, _sink.Offers.Length);
            Assert.Equal(1, _control.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
            EndReservation();

            FrameRetireAnswer retired = RetireUntilRetired(1000);
            Assert.True(retired.Status == FrameRetireStatus.Retired && retired.Delivered == 2 && retired.Discarded == 0,
                retired.Status + " delivered " + retired.Delivered + " discarded " + retired.Discarded);
            Assert.Equal(2, _sink.Offers.Length);
            Assert.Same(repaint.Source, _sink.Offers[1].Source);
            Assert.Equal(2, _sink.Offers[1].Sequence);
            Assert.Empty(retired.Losses);
            Assert.Equal(2, _control.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
        }
    }
}
