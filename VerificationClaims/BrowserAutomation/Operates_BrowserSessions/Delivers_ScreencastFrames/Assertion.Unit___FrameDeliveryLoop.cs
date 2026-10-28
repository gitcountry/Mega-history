// ◆ Unit cases for the delivery Lifetime on a real thread over its real queue State and a recording sink: one
//   activity, each admitted Sequence offered once outside the queue gate, a nonblocking Stop and the joined drain.
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public sealed class FrameDeliveryLoopUnitTest : IDisposable
    {
        private static readonly TimeSpan WaitBound = TimeSpan.FromSeconds(10);
        private readonly FrameIngressQueue _queue = new FrameIngressQueue();
        private readonly FrameDeliveryLoop _loop;
        private readonly RecordingFrameSink _sink = new RecordingFrameSink();

        public FrameDeliveryLoopUnitTest()
        {
            _loop = new FrameDeliveryLoop(_queue);
            Assert.Equal(BindAnswer.Bound, _queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds()));
            _queue.Activate();
        }

        // [Constraint] cleanup whatever the case did: release any held sink call, seal the queue and stop the
        //   delivery thread, then confirm its join within the bound; an unjoined thread fails the case visibly.
        public void Dispose()
        {
            _sink.Dispose();
            _queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000000));
            _queue.Close();
            FrameDeliveryStop stop = StopUntilJoined();
            if (!stop.Joined) throw new InvalidOperationException("cleanup: the delivery thread did not join within the bound");
        }

        private void Admit(FrameEvent frame)
        {
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(frame));
            _loop.Notify();
        }

        private void Seal()
        {
            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000000)));
            Assert.True(_queue.Close());
        }

        // [Constraint] bounded polling of the activity's own end: Stop is a nonblocking status read.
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

        // [Constraint] each admitted frame reaches the sink once, in Sequence, as the same JPEG/session/source tuple
        //   (Held kept), even when the sink's own store answers OverBound, which adds no ingress loss; an admitted
        //   provider report is never offered; a second Start is AlreadyStarted and its sink is never offered; after the
        //   joined drain Start answers Stopped.
        [Fact]
        public void Start_OffersEachAdmittedFrameOnceInSequence_EvenWhenTheSinkRefuses()
        {
            _sink.Answer = SinkAnswer.OverBound;
            Assert.Equal(FrameDeliveryStart.Started, _loop.Start(_sink, FrameSamples.Bounds()));
            FrameEvent held = FrameSamples.Held(100, 40);
            FrameEvent fresh = FrameSamples.Frame(110);
            Admit(held);
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(1, 90, 95), 105, null)));
            _loop.Notify();
            Admit(fresh);
            Assert.True(_sink.AwaitOffers(2), "the admitted frames were not offered");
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
            Assert.True(offers[0].ExecutionId == FrameSamples.Execution && ReferenceEquals(offers[0].Session, held.Session) && offers[0].Jpeg == held.Jpeg
                && offers[0].Width == held.Width && offers[0].Height == held.Height, "offer tuple");
            Assert.Equal("Provider|Ordinary|8|1|True|1|0|1|True|90/90|95/95|105/105|105/105|0;", FrameSamples.Describe(_queue.Losses()));
            Assert.Equal(1, _sink.MostActing);
            Assert.Equal(FrameDeliveryStart.Stopped, _loop.Start(_sink, FrameSamples.Bounds()));
        }

        // [Constraint] with a sink call held, Stop returns at once, not joined, and ReadDelivered counts nothing yet;
        //   the activity then drains the frame admitted behind it and only afterwards reports Joined with both
        //   counted, never overlapping offers.
        [Fact]
        public void Stop_ReturnsAtOnceWhileASinkCallIsHeld_AndJoinsOnlyAfterTheDrain()
        {
            Assert.Equal(FrameDeliveryStart.Started, _loop.Start(_sink, FrameSamples.Bounds()));
            _sink.HoldNext();
            try
            {
                Admit(FrameSamples.Frame(100));
                Assert.True(_sink.AwaitOffers(1), "the first frame was not offered");
                Admit(FrameSamples.Frame(110));
                Seal();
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
        }

        // [Constraint] while the sink is inside an offer, another thread completes a queue operation within the bound:
        //   the activity holds no queue gate across the sink call.
        [Fact]
        public void Start_CallsTheSinkOutsideTheQueueGate()
        {
            bool probed = false;
            IngressAnswer probe = IngressAnswer.NotStarted;
            _sink.DuringNextOffer = () =>
            {
                Task<IngressAnswer> other = Task.Run(() => _queue.TryEnqueue(FrameSamples.Frame(120)));
                probed = other.Wait(TimeSpan.FromSeconds(5));
                if (probed) probe = other.Result;
            };
            Assert.Equal(FrameDeliveryStart.Started, _loop.Start(_sink, FrameSamples.Bounds()));
            Admit(FrameSamples.Frame(100));
            Assert.True(_sink.AwaitOffers(2), "the frame admitted during the offer was not offered");
            Seal();
            FrameDeliveryStop joined = StopUntilJoined();
            Assert.True(probed, "a queue operation could not complete during a sink call");
            Assert.Equal(IngressAnswer.Accepted, probe);
            Assert.True(joined.Joined && joined.Delivered == 2, "joined " + joined.Joined + " delivered " + joined.Delivered);
        }

        // [Constraint] a Stop before any Start ends the activity at once (Joined, nothing offered) and a later Start
        //   answers Stopped without calling the sink.
        [Fact]
        public void Stop_JoinsAtOnceWhenIdle_AndALaterStartIsStopped()
        {
            Seal();
            FrameDeliveryStop stop = _loop.Stop();
            Assert.True(stop.Joined && stop.Delivered == 0, "joined " + stop.Joined + " delivered " + stop.Delivered);
            Assert.Equal(FrameDeliveryStart.Stopped, _loop.Start(_sink, FrameSamples.Bounds()));
            Assert.Empty(_sink.Offers);
        }

        // [Constraint] a sink call that throws counts as offered and the drain continues to the next Sequence, so
        //   the activity still joins.
        [Fact]
        public void Start_ContinuesTheDrain_WhenASinkCallThrows()
        {
            _sink.FaultOn(1);
            Assert.Equal(FrameDeliveryStart.Started, _loop.Start(_sink, FrameSamples.Bounds()));
            Admit(FrameSamples.Frame(100));
            Admit(FrameSamples.Frame(110));
            Assert.True(_sink.AwaitOffers(2), "the drain stopped at the faulted offer");
            Seal();
            FrameDeliveryStop joined = StopUntilJoined();
            Assert.True(joined.Joined && joined.Delivered == 2, "joined " + joined.Joined + " delivered " + joined.Delivered);
            Assert.Equal(new long[] { 1, 2 }, _sink.Offers.Select(o => o.Sequence).ToArray());
        }

        // [Constraint] a sink answering Unavailable (retention failed or unestablished, recorded by the consumer) still
        //   receives each queued Sequence once, both count as delivered, and the queue records no ingress loss.
        [Fact]
        public void Start_RecordsNoIngressLoss_WhenTheSinkAnswersUnavailable()
        {
            _sink.Answer = SinkAnswer.Unavailable;
            Assert.Equal(FrameDeliveryStart.Started, _loop.Start(_sink, FrameSamples.Bounds()));
            Admit(FrameSamples.Frame(100));
            Admit(FrameSamples.Frame(110));
            Assert.True(_sink.AwaitOffers(2), "the frames were not offered");
            Seal();
            FrameDeliveryStop joined = StopUntilJoined();
            Assert.True(joined.Joined && joined.Delivered == 2, "joined " + joined.Joined + " delivered " + joined.Delivered);
            Assert.Equal(new long[] { 1, 2 }, _sink.Offers.Select(o => o.Sequence).ToArray());
            Assert.Empty(_queue.Losses());
        }
    }
}
