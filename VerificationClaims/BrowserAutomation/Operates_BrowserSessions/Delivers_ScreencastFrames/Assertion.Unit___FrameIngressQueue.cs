// ◆ Unit cases for the screencast ingress queue State: binding, admission order, the three fixed loss summaries,
//   cutoff classification by the represented sample point, quiescent sealing and the exact admitted mark.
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

        // [Constraint] never-bound and foreign offers (JPEG and report) are NotStarted, counted refusals only: no loss,
        //   no slot, no mark; after Bind the first accepted JPEG has Sequence 1.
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

        // [Constraint] two JPEG slots in FIFO order with consecutive Sequences; beyond the bounds (bytes, width)
        //   answers Oversize and a missing image Invalid, both before Full; all are Ingress Ordinary losses (Invalid
        //   adds no reason flag) whose envelope is the represented
        //   sample point (receipt 200..500), not the old held image time (10), with no image UTC carried over.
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

        // [Constraint] with both JPEG slots full, typed provider reports are Accepted into Provider Ordinary with no
        //   slot, Sequence or mark; a countless report and a report with no typed loss keep count and source unknown
        //   (CountComplete/SourceComplete false), the known extent 50..80 stays, and stage text is omitted as its
        //   UTF-8 byte count (23 + 2).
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

        // [Constraint] once closing latched (cutoff 1000) a JPEG is judged by its sample point: a held old image (50)
        //   sampled at 2000 is trailing Closed with no loss while the same old image sampled at 600 is admitted; an
        //   unknown-provenance image sampled at 500 is admitted;
        //   1001 (unordered) and a sample with no observation are Closed and recorded only as Ingress Cutoff; the
        //   earlier Full envelope (120) is not widened.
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

        // [Constraint] after the cutoff latch (1000) a provider report is Closed only when its complete source extent
        //   lies wholly after the cutoff (1500..1800); a crossing, earlier-but-late-notified, partial, unknown or
        //   unordered (1001..1002) report merges, with its actual extent kept and completeness lost.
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

        // [Constraint] a past-dated latch (1000) keeps every already admitted frame, unordered (1001) and trailing
        //   (3000) alike, queued in Sequence inside the published mark, with no Cutoff fact; it judges only later
        //   arrivals (500 admitted, 2000 Closed, 1002 Closed as a Cutoff fact), and a later latch (5000) changes
        //   nothing.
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

        // [Constraint] a malformed sample (missing or empty image, nonpositive dimension) is Invalid only after the
        //   NotStarted precedence and before Full, as one Ingress Ordinary loss at its represented point or with
        //   unknown extent, adding no reason flag; an unknown event kind is an Invalid refusal with no loss; once
        //   closing, a trailing malformed sample is Closed, and after sealing every offer is Closed.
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

        // [Constraint] Close seals only with closing latched, zero reservations and zero ingress callbacks: neither a
        //   reservation without callbacks nor a callback without reservations is quiescence. Only the sealing call
        //   answers true; afterwards offers are Closed, the summaries and mark stay identical, and no reservation is
        //   admitted. Unmatched ends answer false and change nothing.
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

        // [Constraint] the mark is read only for the exact binding (root, execution, activation); a never-bound queue
        //   and any other binding read 0. Bind is once: the exact binding again is AlreadyBound, another
        //   OtherExecution, and after closing Closed; the mark survives sealing.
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

        // [Constraint] ExecutionBinding makes ids differing only in ASCII letter case one execution: the case variant
        //   of the bound id is admitted, reads the mark, is AlreadyBound, reads Active and may latch the cutoff. Root
        //   identity and ActivationId stay exact: their case variants read 0, are OtherExecution and latch nothing.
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

        // [Constraint] a bound queue admits nothing until Activate: frames and reports are NotStarted refusals with no
        //   loss or mark while Read already answers Active; Activate before any Bind opens nothing.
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

        // [Constraint] exactly at the bounds (64 bytes, 640 x 480) is admitted; one row beyond (height 481) is Oversize
        //   and a zero width Invalid, both Ingress Ordinary losses at their sample points (200, 300).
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
