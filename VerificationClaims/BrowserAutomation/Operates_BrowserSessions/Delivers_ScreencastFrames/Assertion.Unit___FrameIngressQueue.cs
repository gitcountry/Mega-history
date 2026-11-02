//◆ Tests binding/order, three loss summaries, represented-point cutoff, seal and exact marks.
//◆ Best-known arts: state-transition testing; boundary-value testing.
//◇ Minimal sufficiency: Queue state can be tested without a provider or delivery thread.
using System;
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public sealed class FrameIngressQueueUnitTest
    {
        private readonly FrameIngressQueue _queue = new FrameIngressQueue();

        private void Bind()
        {
            Assert.Equal(BindAnswer.Bound, _queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds()));
            _queue.Activate();
        }

        [Fact]
        public void TryEnqueue_RefusesWithoutLossOrMark_WhenNeverBoundOrForeign()
        {
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Frame(100)));
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(3, 50, 60), 100, "stage")));
            Bind();
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Frame("execution-2", 110)));
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Degradation("execution-2", FrameSamples.Reported(3, 50, 60), 110, "stage")));

            Assert.Empty(_queue.Losses());
            Assert.Equal(4, _queue.Discarded);
            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding()));
            QueuedFrame none;
            Assert.False(_queue.TryTake(out none));

            FrameEvent first = FrameSamples.Frame(120);
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(first));
            QueuedFrame taken;
            Assert.True(_queue.TryTake(out taken));
            Assert.Same(first, taken.Frame);
            Assert.Equal(1, taken.Sequence);
        }

        //◇ The held image time (10) differs from the represented sample point (receipt 200..500), so an envelope
        //◇ taken from the image would differ.
        [Fact]
        public void TryEnqueue_KeepsTwoInFifo_AndRecordsFullAndOversizeAtTheSamplePoint()
        {
            Bind();
            FrameEvent held = FrameSamples.Held(100, 40);
            FrameEvent fresh = FrameSamples.Frame(110);
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(held));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(fresh));
            Assert.Equal(IngressAnswer.Full, _queue.TryEnqueue(FrameSamples.Held(300, 10)));
            Assert.Equal(IngressAnswer.Oversize, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 200, 5, 65, 100, 100)));
            Assert.Equal(IngressAnswer.Oversize, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 400, 5, 10, 641, 100)));
            Assert.Equal(IngressAnswer.Invalid, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 500, 5, -1, 100, 100)));

            QueuedFrame first, second, none;
            Assert.True(_queue.TryTake(out first));
            Assert.True(_queue.TryTake(out second));
            Assert.False(_queue.TryTake(out none));
            Assert.True(ReferenceEquals(held, first.Frame) && first.Sequence == 1, "first slot");
            Assert.True(ReferenceEquals(fresh, second.Frame) && second.Sequence == 2, "second slot");
            Assert.Equal(2, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Equal(4, _queue.Discarded);

            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Ingress|Ordinary|3|4|True|4|0|4|True|200/200|500/500|200/200|500/500|0", FrameSamples.Describe(loss));
            Assert.True(loss.FirstSource.SourceKnown && loss.FirstSource.ClockDomain == FrameSamples.Domain && loss.FirstSource.Precision == TimeSpan.FromTicks(1), "represented point");
            Assert.Equal(Disposition.Unavailable, loss.FirstSource.UtcDisposition);
            Assert.Equal(Disposition.Unavailable, loss.LastSource.UtcDisposition);
        }

        [Fact]
        public void Degradation_MergesIntoProviderOrdinary_WithoutSlotOrSequence_WhenQueueIsFull()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(100)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(110)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(3, 50, 80), 300, "screencast ack was lost")));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Countless(), 310, "é")));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Degradation(null, 320, null)));

            Assert.Equal(2, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Equal(0, _queue.Discarded);
            QueuedFrame first, second, none;
            Assert.True(_queue.TryTake(out first));
            Assert.True(_queue.TryTake(out second));
            Assert.False(_queue.TryTake(out none));
            Assert.Equal(new long[] { 1, 2 }, new[] { first.Sequence, second.Sequence });

            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Provider|Ordinary|8|3|False|3|2|3|False|50/50|80/80|300/300|320/320|25", FrameSamples.Describe(loss));
        }

        //◇ The same old image (50) is sampled at 2000 and at 600, so only the sample point can decide its fate.
        [Fact]
        public void TryEnqueue_ClassifiesBySamplePoint_AndKeepsCutoffUncertaintySeparate_WhenClosing()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(100)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(110)));
            Assert.Equal(IngressAnswer.Full, _queue.TryEnqueue(FrameSamples.Frame(120)));
            QueuedFrame drained;
            Assert.True(_queue.TryTake(out drained));
            Assert.True(_queue.TryTake(out drained));

            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Held(2000, 50)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 500, null, 10, 100, 100)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Held(600, 50)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(1001)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, (ObservationTime)null, 10, 100, 100)));

            Assert.Equal(4, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Equal(4, _queue.Discarded);
            ImmutableArray<FrameLoss> losses = _queue.Losses();
            Assert.Equal(2, losses.Length);
            Assert.Equal("Ingress|Ordinary|1|1|True|1|0|1|True|120/120|120/120|120/120|120/120|0", FrameSamples.Describe(losses[0]));
            Assert.Equal("Ingress|Cutoff|64|2|True|2|0|1|False|1001/1001|1001/1001|1001/1001|1001/1001|0", FrameSamples.Describe(losses[1]));
        }

        //◇ Roles after the 1000 cutoff: crossing (800..1500), earlier but late-notified (500..600, received at
        //◇ 3000), partial, unknown and unordered (1001..1002); none is a complete extent wholly after the cutoff.
        [Fact]
        public void TryEnqueue_ExcludesOnlyACompleteWhollyTrailingProviderLoss_WhenClosing()
        {
            Bind();
            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(2, 1500, 1800), 1900, null)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(2, 800, 1500), 1900, null)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(1, 500, 600), 3000, null)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.PartlyReported(1, 1500, 1800), 3010, null)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Countless(), 3020, null)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(1, 1001, 1002), 3030, null)));

            Assert.Equal(1, _queue.Discarded);
            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Provider|Ordinary|8|5|False|5|1|5|False|500/500|1800/1800|1900/1900|3030/3030|0", FrameSamples.Describe(loss));
        }

        [Fact]
        public void BeginClosing_KeepsEveryAdmittedFrameAndTheMark_AndJudgesOnlyLaterArrivals()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(1001)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(3000)));
            long published = _queue.AdmittedFor(FrameSamples.Binding());
            Assert.Equal(2, published);
            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.Equal(published, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Empty(_queue.Losses());
            QueuedFrame first, second;
            Assert.True(_queue.TryTake(out first));
            Assert.True(_queue.TryTake(out second));
            Assert.True(first.Sequence == 1 && first.Frame.Source.ReceiptTick == 1001, "the unordered admitted frame");
            Assert.True(second.Sequence == 2 && second.Frame.Source.ReceiptTick == 3000, "the trailing admitted frame");

            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(500)));
            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(5000)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(2000)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(1002)));
            QueuedFrame third;
            Assert.True(_queue.TryTake(out third));
            Assert.Equal(3, third.Sequence);
            Assert.Equal(3, _queue.AdmittedFor(FrameSamples.Binding()));

            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Ingress|Cutoff|64|1|True|1|0|1|True|1002/1002|1002/1002|1002/1002|1002/1002|0", FrameSamples.Describe(loss));
        }

        [Fact]
        public void TryEnqueue_RefusesMalformedSamplesAndUnknownKindsAsInvalid_AfterNotStartedPrecedence()
        {
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 90, null, -1, 100, 100)));
            Bind();
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Frame("execution-2", FrameEventKind.Frame, 95, null, -1, 100, 100)));
            Assert.Equal(IngressAnswer.Invalid, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, (FrameEventKind)7, 99, null, 10, 100, 100)));
            Assert.Equal(IngressAnswer.Invalid, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 100, null, 0, 100, 100)));
            Assert.Equal(IngressAnswer.Invalid, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.HeldFrame, 110, 40, 10, 100, 0)));
            Assert.Equal(IngressAnswer.Invalid, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, (ObservationTime)null, -1, 100, 100)));
            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding()));
            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Ingress|Ordinary|0|3|True|3|0|2|False|100/100|110/110|100/100|110/110|0", FrameSamples.Describe(loss));

            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 2000, null, -1, 100, 100)));
            Assert.True(_queue.Close());
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 500, null, -1, 100, 100)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, (FrameEventKind)7, 500, null, 10, 100, 100)));
            Assert.Equal("Ingress|Ordinary|0|3|True|3|0|2|False|100/100|110/110|100/100|110/110|0;", FrameSamples.Describe(_queue.Losses()));
            Assert.Equal(9, _queue.Discarded);
        }

        [Fact]
        public void Close_SealsOnlyAtProviderQuiescence_AndFreezesTheFinalFacts()
        {
            Bind();
            Assert.True(_queue.BeginSubscription());
            _queue.EnterCallback();
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(100)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(110)));
            Assert.Equal(IngressAnswer.Full, _queue.TryEnqueue(FrameSamples.Frame(120)));
            Assert.False(_queue.Close());

            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.False(_queue.BeginSubscription());
            Assert.False(_queue.Close());
            Assert.True(_queue.ExitCallback());
            Assert.False(_queue.Close());
            _queue.EnterCallback();
            Assert.True(_queue.EndSubscription());
            Assert.False(_queue.Close());
            _queue.ExitCallback();
            Assert.True(_queue.Close());
            Assert.False(_queue.Close());
            Assert.True(_queue.IsClosed);

            string final = FrameSamples.Describe(_queue.Losses());
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(500)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(1, 500, 600), 700, null)));
            Assert.Equal(final, FrameSamples.Describe(_queue.Losses()));
            Assert.Equal(2, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.False(_queue.BeginSubscription());
            Assert.False(_queue.EndSubscription());
            Assert.False(_queue.ExitCallback());
            Assert.Equal(0, _queue.SubscriptionsActing);
            Assert.Equal(0, _queue.CallbacksActing);
        }

        [Fact]
        public void AdmittedFor_ReadsTheMarkOnlyForTheExactBinding_AndBindHappensOnce()
        {
            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding()));
            Bind();
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(100)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(110)));
            Assert.Equal(2, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding("root-1", FrameSamples.Execution, "activation-2")));
            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding("root-2", FrameSamples.Execution, FrameSamples.Activation)));
            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding("root-1", "execution-2", FrameSamples.Activation)));
            Assert.Equal(0, _queue.AdmittedFor(null));

            Assert.Equal(BindAnswer.AlreadyBound, _queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds()));
            Assert.Equal(BindAnswer.OtherExecution, _queue.Bind(FrameSamples.Binding("root-1", FrameSamples.Execution, "activation-2"), FrameSamples.Bounds()));
            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.True(_queue.Close());
            Assert.Equal(BindAnswer.Closed, _queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds()));
            Assert.Equal(2, _queue.AdmittedFor(FrameSamples.Binding()));
        }

        [Fact]
        public void Binding_TreatsExecutionIdLetterCaseAsOneExecution_AndKeepsRootAndActivationExact()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame("EXECUTION-1", 100)));
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Frame("execution-10", 110)));
            Assert.Equal(1, _queue.AdmittedFor(FrameSamples.Binding("root-1", "Execution-1", FrameSamples.Activation)));
            Assert.Equal(BindAnswer.AlreadyBound, _queue.Bind(FrameSamples.Binding("root-1", "EXECUTION-1", FrameSamples.Activation), FrameSamples.Bounds()));
            Assert.Equal(FrameSubscriptionStatus.Active, _queue.Reading("Execution-1").Status);

            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding("ROOT-1", FrameSamples.Execution, FrameSamples.Activation)));
            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding("root-1", FrameSamples.Execution, "Activation-1")));
            Assert.Equal(BindAnswer.OtherExecution, _queue.Bind(FrameSamples.Binding("root-1", FrameSamples.Execution, "Activation-1"), FrameSamples.Bounds()));
            Assert.False(_queue.BeginClosing(FrameSamples.Binding("root-1", FrameSamples.Execution, "Activation-1"), FrameSamples.Point(1000)));
            Assert.True(_queue.BeginSubscription(), "a refused latch must leave admission open");
            Assert.True(_queue.EndSubscription());

            Assert.True(_queue.BeginClosing(FrameSamples.Binding("root-1", "EXECUTION-1", FrameSamples.Activation), FrameSamples.Point(1000)));
            Assert.False(_queue.BeginSubscription());
            Assert.Equal(1, _queue.AdmittedFor(FrameSamples.Binding()));
        }

        [Fact]
        public void TryEnqueue_RefusesWithoutLossOrMark_UntilActivated()
        {
            _queue.Activate();
            Assert.Equal(BindAnswer.Bound, _queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds()));
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Frame(100)));
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(1, 50, 60), 100, null)));
            Assert.Equal(FrameSubscriptionStatus.Active, _queue.Reading(FrameSamples.Execution).Status);
            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Empty(_queue.Losses());
            Assert.Equal(2, _queue.Discarded);

            _queue.Activate();
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(110)));
            QueuedFrame taken;
            Assert.True(_queue.TryTake(out taken));
            Assert.Equal(1, taken.Sequence);
        }

        [Fact]
        public void TryEnqueue_AdmitsExactlyAtTheBounds_AndRefusesBeyondThem()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 100, null, 64, 640, 480)));
            Assert.Equal(IngressAnswer.Oversize, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 200, null, 10, 640, 481)));
            Assert.Equal(IngressAnswer.Invalid, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 300, null, 10, 0, 100)));
            QueuedFrame taken;
            Assert.True(_queue.TryTake(out taken));
            Assert.True(taken.Sequence == 1 && taken.Frame.Jpeg.Length == 64 && taken.Frame.Width == 640 && taken.Frame.Height == 480, "the at-bound frame");
            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Ingress|Ordinary|2|2|True|2|0|2|True|200/200|300/300|200/200|300/300|0", FrameSamples.Describe(loss));
        }
    }
}
