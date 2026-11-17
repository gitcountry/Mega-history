//◆ Scope: Check delivery cadence, final repaint, queue-gate isolation and joined drain.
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
        //◆ Invariant:    The queue probe has an independent fixed watchdog while a sink call is held.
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

        //◆ Duty:
        //◆   Actor:      Arrangement
        //◆   Do:         Release a held sink, latch cutoff, allow pending selection to finish, then verify the owned
        //◆               thread joins.
        public void Dispose()
        {
            _sink.Release();
            _queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000000));
            _loop.Notify();
            SealWithinBound();
            FrameDeliveryStop stop = StopUntilJoined();
            _sink.Dispose();
            if (!stop.Joined) throw new InvalidOperationException("cleanup: the delivery thread did not join within the bound");
        }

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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Await the discard count before arranging the next sample.
        //◇   Because:    It positively witnesses a selected refusal rather than racing its delivery.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the clock still after the last repaint.
        //◇   Because:    Cutoff alone makes that final sample due.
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
                Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(110)));
                FrameEvent due;
                TimeSpan untilDue;
                Assert.True(_queue.TryClaimDue(out due, out untilDue));
                Assert.Equal(IngressAnswer.Accepted, _queue.Admit(due, EncodedFrameSample.Decoded(due.Encoded)));
                Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000000)));
                Assert.True(_queue.Close());
                Assert.True(_queue.IsClosed, "Stop requires the queue to be sealed");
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
            Assert.True(_queue.IsClosed, "the selected drain does not reopen the sealed queue");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Probe queue access while the offer is held.
        //◇   Because:    AwaitOffers sees entry. A cross-thread probe that cannot finish exposes a held queue lock;
        //◇               timeout requests cleanup but proves no join.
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
                    Task<IngressAnswer> spawned = probing;
                    if (spawned != null) spawned.Wait(WaitBound);
                }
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
