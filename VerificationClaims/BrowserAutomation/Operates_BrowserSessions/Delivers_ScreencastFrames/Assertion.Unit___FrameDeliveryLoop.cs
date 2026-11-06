//◆ Tests one delivery activity: cadence selection, the final repaint, offers outside the queue gate, Stop and drain.
//◆ Best-known arts: deterministic concurrency testing; controlled logical time; explicit resource ownership.
//◇ Minimal sufficiency: The real thread and queue need only one recording sink and one controlled clock.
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
    public sealed class FrameDeliveryLoopUnitTest : IDisposable
    {
        private static readonly TimeSpan WaitBound = TimeSpan.FromSeconds(10);
        //◆ the bound the gate oracle rests on: a queue operation attempted from another thread while a sink
        //◆  call is acting has this long to complete, and this value is deliberately not raised to pass a case.
        private static readonly TimeSpan ProbeBound = TimeSpan.FromSeconds(5);
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly FrameIngressQueue _queue;
        private readonly FrameDeliveryLoop _loop;
        private readonly RecordingFrameSink _sink = new RecordingFrameSink();

        public FrameDeliveryLoopUnitTest()
        {
            _queue = new FrameIngressQueue(_clock);
            _loop = new FrameDeliveryLoop(_queue);
            Assert.Equal(BindAnswer.Bound, _queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds()));
            _queue.Activate();
        }

        //◆ cleanup whatever the case did: release any held sink call, latch the cutoff, let the activity finish
        //◆  its pending selection so the queue can seal, then stop the delivery thread and confirm its join within
        //◆  the bound; an unjoined thread fails the case visibly.
        public void Dispose()
        {
            _sink.Dispose();
            _queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000000));
            _loop.Notify();
            SealWithinBound();
            FrameDeliveryStop stop = StopUntilJoined();
            if (!stop.Joined) throw new InvalidOperationException("cleanup: the delivery thread did not join within the bound");
        }

        //◆ hands one sample to ingress as a provider callback would and wakes the activity, as the stream does.
        private void Buffer(FrameEvent frame)
        {
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(frame));
            _loop.Notify();
        }

        private void Seal()
        {
            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000000)));
            _loop.Notify();
            Assert.True(SealWithinBound(), "the queue did not seal within the bound");
        }

        //◆ bounded polling of the seal: a waiting candidate or an acting claim withholds it until the
        //◆  activity's own pending selection has finished.
        private bool SealWithinBound()
        {
            var elapsed = Stopwatch.StartNew();
            while (true)
            {
                _queue.Close();
                if (_queue.IsClosed || elapsed.Elapsed > WaitBound) return _queue.IsClosed;
                Thread.Sleep(5);
            }
        }

        //◆ bounded polling of the queue's own discard count, so a case can wait for a selection the activity
        //◆  refused instead of racing the next sample against it.
        private bool AwaitDiscarded(long count)
        {
            var elapsed = Stopwatch.StartNew();
            while (_queue.Discarded < count)
            {
                if (elapsed.Elapsed > WaitBound) return false;
                Thread.Sleep(5);
            }
            return true;
        }

        //◆ bounded polling of the activity's own end: Stop is a nonblocking status read.
        private FrameDeliveryStop StopUntilJoined()
        {
            var elapsed = Stopwatch.StartNew();
            while (true)
            {
                FrameDeliveryStop stop = _loop.Stop();
                if (stop.Joined || elapsed.Elapsed > WaitBound) return stop;
                Thread.Sleep(5);
            }
        }

        [Fact]
        public void Start_OffersEachSelectedFrameOnceInSequence_EvenWhenTheSinkRefuses()
        {
            _sink.Answer = SinkAnswer.OverBound;
            Assert.Equal(FrameDeliveryStart.Started, _loop.Start(_sink, FrameSamples.Bounds()));
            FrameEvent held = FrameSamples.Held(100, 40);
            FrameEvent fresh = FrameSamples.Frame(110);
            Buffer(held);
            Assert.True(_sink.AwaitOffers(1), "the first selected frame was not offered");
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(1, 90, 95), 105, null)));
            _loop.Notify();
            _clock.Advance(FrameSamples.Cadence);
            Buffer(fresh);
            Assert.True(_sink.AwaitOffers(2), "the next cadence point's frame was not offered");
            using (var other = new RecordingFrameSink())
            {
                Assert.Equal(FrameDeliveryStart.AlreadyStarted, _loop.Start(other, FrameSamples.Bounds()));
                Seal();
                FrameDeliveryStop joined = StopUntilJoined();
                Assert.True(joined.Joined && joined.Delivered == 2, "joined " + joined.Joined + " delivered " + joined.Delivered);
                Assert.Empty(other.Offers);
            }

            FrameOffer[] offers = _sink.Offers;
            Assert.Equal(2, offers.Length);
            Assert.True(offers[0].Sequence == 1 && offers[0].Kind == FrameOfferKind.HeldFrame && ReferenceEquals(offers[0].Source, held.Source), "first offer");
            Assert.True(offers[1].Sequence == 2 && offers[1].Kind == FrameOfferKind.Frame && ReferenceEquals(offers[1].Source, fresh.Source), "second offer");
            Assert.True(offers[0].ExecutionId == FrameSamples.Execution && ReferenceEquals(offers[0].Session, held.Session)
                && offers[0].Jpeg.Length == FrameSamples.SampleBytes && offers[0].Width == 100 && offers[0].Height == 100, "offer tuple");
            Assert.Equal("Provider|Ordinary|8|1|True|1|0|1|True|90/90|95/95|105/105|105/105|0;", FrameSamples.Describe(_queue.Losses()));
            Assert.Equal(1, _sink.MostActing);
            Assert.Equal(FrameDeliveryStart.Stopped, _loop.Start(_sink, FrameSamples.Bounds()));
        }

        //◇ Chrome repaints far faster than the requested cadence, so this is the ordinary case: the newest sample
        //◇ of an interval is the one delivered, and the samples between two cadence points were never requested
        //◇ evidence, so no summary may claim them as lost.
        [Fact]
        public void Start_DeliversTheNewestSampleOfACadenceInterval_AndReportsNoLossForTheOversampledOnes()
        {
            Assert.Equal(FrameDeliveryStart.Started, _loop.Start(_sink, FrameSamples.Bounds()));
            Buffer(FrameSamples.Frame(100));
            Assert.True(_sink.AwaitOffers(1), "the first selected frame was not offered");
            FrameEvent superseded = FrameSamples.Frame(110);
            FrameEvent newest = FrameSamples.Frame(120);
            Buffer(superseded);
            Buffer(newest);
            Assert.Equal(1, _sink.Offers.Length);

            _clock.Advance(FrameSamples.Cadence);
            _loop.Notify();
            Assert.True(_sink.AwaitOffers(2), "the interval's newest sample was not offered");
            Assert.Same(newest.Source, _sink.Offers[1].Source);
            Assert.Equal(new long[] { 1, 2 }, _sink.Offers.Select(o => o.Sequence).ToArray());
            Assert.Empty(_queue.Losses());
            Assert.Equal(1, _queue.Discarded);
        }

        //◇ A page that has stopped repainting sends no further callback, so without the cutoff ending the last
        //◇ interval the final state of the page would never be offered; the clock is deliberately not advanced here.
        [Fact]
        public void Start_OffersTheWaitingCandidateAtTheCutoff_WhenNoFurtherCallbackArrives()
        {
            Assert.Equal(FrameDeliveryStart.Started, _loop.Start(_sink, FrameSamples.Bounds()));
            Buffer(FrameSamples.Frame(100));
            Assert.True(_sink.AwaitOffers(1), "the first selected frame was not offered");
            FrameEvent repaint = FrameSamples.Frame(200);
            Buffer(repaint);
            Assert.Equal(1, _sink.Offers.Length);

            Seal();
            Assert.True(_sink.AwaitOffers(2), "the final repaint was not offered");
            FrameDeliveryStop joined = StopUntilJoined();
            Assert.True(joined.Joined && joined.Delivered == 2, "joined " + joined.Joined + " delivered " + joined.Delivered);
            Assert.Same(repaint.Source, _sink.Offers[1].Source);
            Assert.Equal(2, _sink.Offers[1].Sequence);
            Assert.Empty(_queue.Losses());
            Assert.Equal(2, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Equal(0, _queue.Discarded);
        }

        [Fact]
        public void Stop_ReturnsAtOnceWhileASinkCallIsHeld_AndJoinsOnlyAfterTheDrain()
        {
            Assert.Equal(FrameDeliveryStart.Started, _loop.Start(_sink, FrameSamples.Bounds()));
            _sink.HoldNext();
            try
            {
                Buffer(FrameSamples.Frame(100));
                Assert.True(_sink.AwaitOffers(1), "the first frame was not offered");
                _clock.Advance(FrameSamples.Cadence);
                Buffer(FrameSamples.Frame(110));
                Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000000)));
                Task<FrameDeliveryStop> stopping = Task.Run(() => _loop.Stop());
                Assert.True(stopping.Wait(WaitBound), "Stop waited for a held sink call");
                Assert.True(!stopping.Result.Joined && stopping.Result.Delivered == 0, "joined " + stopping.Result.Joined + " delivered " + stopping.Result.Delivered);
                Assert.False(_loop.Stop().Joined);
                Assert.Equal(0, _loop.ReadDelivered());
            }
            finally
            {
                _sink.Release();
            }
            FrameDeliveryStop joined = StopUntilJoined();
            Assert.True(joined.Joined && joined.Delivered == 2, "joined " + joined.Joined + " delivered " + joined.Delivered);
            Assert.Equal(new long[] { 1, 2 }, _sink.Offers.Select(o => o.Sequence).ToArray());
            Assert.Equal(2, _loop.ReadDelivered());
            Assert.Equal(1, _sink.MostActing);
            Assert.True(_queue.IsClosed || SealWithinBound(), "the queue sealed after the drain");
        }

        //◆ The oracle is the probe's own finite bound: another thread must complete a queue operation while
        //◆  this sink call is acting, so a delivery that held the queue gate across the offer would leave the probe
        //◆  unfinished at ProbeBound and fail the case. AwaitOffers answers at the offer's ENTRY, before the
        //◆  callback runs, so the case waits for the callback's own completion signal before it reads the probe's
        //◆  result; without that it would race its own observation instead of the product.
        //◆ The probe task is joined within the bound whether it finished or not, so no spawned queue work
        //◆  outlives the case. A probe still unfinished at that point is itself the failure this case reports.
        [Fact]
        public void Start_CallsTheSinkOutsideTheQueueGate()
        {
            bool probed = false;
            IngressAnswer probe = IngressAnswer.NotStarted;
            Task<IngressAnswer> probing = null;
            bool observed = false;
            using (var finished = new ManualResetEventSlim(false))
            {
                _sink.DuringNextOffer = () =>
                {
                    try
                    {
                        probing = Task.Run(() => _queue.TryEnqueue(FrameSamples.Frame(120)));
                        probed = probing.Wait(ProbeBound);
                        if (probed) probe = probing.Result;
                    }
                    finally
                    {
                        finished.Set();
                    }
                };
                try
                {
                    Assert.Equal(FrameDeliveryStart.Started, _loop.Start(_sink, FrameSamples.Bounds()));
                    Buffer(FrameSamples.Frame(100));
                    Assert.True(_sink.AwaitOffers(1), "the first frame was not offered");
                    observed = finished.Wait(WaitBound);
                }
                finally
                {
                    _sink.DuringNextOffer = null;
                }
                Task<IngressAnswer> spawned = probing;
                if (spawned != null) spawned.Wait(WaitBound);
            }
            Assert.True(observed, "the probe inside the sink call never reported its own completion");
            Assert.True(probed, "a queue operation could not complete during a sink call");
            Assert.Equal(IngressAnswer.Buffered, probe);
            _clock.Advance(FrameSamples.Cadence);
            _loop.Notify();
            Assert.True(_sink.AwaitOffers(2), "the frame buffered during the offer was not offered");
            Seal();
            FrameDeliveryStop joined = StopUntilJoined();
            Assert.True(joined.Joined && joined.Delivered == 2, "joined " + joined.Joined + " delivered " + joined.Delivered);
        }

        [Fact]
        public void Stop_JoinsAtOnceWhenIdle_AndALaterStartIsStopped()
        {
            Seal();
            FrameDeliveryStop stop = _loop.Stop();
            Assert.True(stop.Joined && stop.Delivered == 0, "joined " + stop.Joined + " delivered " + stop.Delivered);
            Assert.Equal(FrameDeliveryStart.Stopped, _loop.Start(_sink, FrameSamples.Bounds()));
            Assert.Empty(_sink.Offers);
        }

        [Fact]
        public void Start_ContinuesTheDrain_WhenASinkCallThrows()
        {
            _sink.FaultOn(1);
            Assert.Equal(FrameDeliveryStart.Started, _loop.Start(_sink, FrameSamples.Bounds()));
            Buffer(FrameSamples.Frame(100));
            Assert.True(_sink.AwaitOffers(1), "the faulted offer did not reach the sink");
            _clock.Advance(FrameSamples.Cadence);
            Buffer(FrameSamples.Frame(110));
            Assert.True(_sink.AwaitOffers(2), "the drain stopped at the faulted offer");
            Seal();
            FrameDeliveryStop joined = StopUntilJoined();
            Assert.True(joined.Joined && joined.Delivered == 2, "joined " + joined.Joined + " delivered " + joined.Delivered);
            Assert.Equal(new long[] { 1, 2 }, _sink.Offers.Select(o => o.Sequence).ToArray());
        }

        [Fact]
        public void Start_RecordsNoIngressLoss_WhenTheSinkAnswersUnavailable()
        {
            _sink.Answer = SinkAnswer.Unavailable;
            Assert.Equal(FrameDeliveryStart.Started, _loop.Start(_sink, FrameSamples.Bounds()));
            Buffer(FrameSamples.Frame(100));
            Assert.True(_sink.AwaitOffers(1), "the first frame was not offered");
            _clock.Advance(FrameSamples.Cadence);
            Buffer(FrameSamples.Frame(110));
            Assert.True(_sink.AwaitOffers(2), "the frames were not offered");
            Seal();
            FrameDeliveryStop joined = StopUntilJoined();
            Assert.True(joined.Joined && joined.Delivered == 2, "joined " + joined.Joined + " delivered " + joined.Delivered);
            Assert.Equal(new long[] { 1, 2 }, _sink.Offers.Select(o => o.Sequence).ToArray());
            Assert.Empty(_queue.Losses());
        }

        //◇ The decode belongs to the activity now, so a sample that cannot be decoded is refused there; the drain
        //◇ must continue and the refusal must be the sample's own ingress loss, not a strand.
        [Fact]
        public void Start_RefusesAnUndecodableSelectedSample_AndKeepsDelivering()
        {
            Assert.Equal(FrameDeliveryStart.Started, _loop.Start(_sink, FrameSamples.Bounds()));
            Buffer(FrameSamples.Unreadable(100));
            Assert.True(AwaitDiscarded(1), "the undecodable sample was not refused at its selection point");
            _clock.Advance(FrameSamples.Cadence);
            Buffer(FrameSamples.Frame(110));
            Assert.True(_sink.AwaitOffers(1), "the next sample was not offered after the refused one");
            Seal();
            FrameDeliveryStop joined = StopUntilJoined();
            Assert.True(joined.Joined && joined.Delivered == 1, "joined " + joined.Joined + " delivered " + joined.Delivered);
            Assert.Equal(1, Assert.Single(_sink.Offers).Sequence);
            Assert.Equal("Ingress|Ordinary|0|1|True|1|0|1|True|100/100|100/100|100/100|100/100|0;", FrameSamples.Describe(_queue.Losses()));
        }
    }
}
