//◆ Tests binding/order, predecode admission, cadence selection, the three loss summaries, cutoff and seal.
//◆ Best-known arts: state-transition testing; boundary-value testing; controlled logical time.
//◇ Minimal sufficiency: Queue state and its selection step can be tested without a provider or delivery thread.
using System;
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public sealed class FrameIngressQueueUnitTest
    {
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly FrameIngressQueue _queue;

        public FrameIngressQueueUnitTest()
        {
            _queue = new FrameIngressQueue(_clock);
        }

        private void Bind()
        {
            Assert.Equal(BindAnswer.Bound, _queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds()));
            _queue.Activate();
        }

        //◆ one selection point of the delivery activity, without its thread: claim the due candidate, decode
        //◆  exactly it and admit it. It fails the case when nothing is due, so a missed selection is never read as a
        //◆  refusal.
        private IngressAnswer Select()
        {
            FrameEvent due;
            TimeSpan untilDue;
            Assert.True(_queue.TryClaimDue(out due, out untilDue), "no candidate was due for selection");
            return _queue.Admit(due, EncodedFrameSample.Decoded(due.Encoded));
        }

        private IngressAnswer Deliver(FrameEvent frame)
        {
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(frame));
            return Select();
        }

        private QueuedFrame Taken()
        {
            QueuedFrame taken;
            Assert.True(_queue.TryTake(out taken), "no selected frame was waiting");
            return taken;
        }

        private bool Claimable()
        {
            FrameEvent due;
            TimeSpan untilDue;
            bool claimed = _queue.TryClaimDue(out due, out untilDue);
            if (claimed) _queue.Admit(due, EncodedFrameSample.Decoded(due.Encoded));
            return claimed;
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
            Assert.False(_queue.CandidateWaiting);
            QueuedFrame none;
            Assert.False(_queue.TryTake(out none));

            FrameEvent first = FrameSamples.Frame(120);
            Assert.Equal(IngressAnswer.Accepted, Deliver(first));
            QueuedFrame taken = Taken();
            Assert.Same(first, taken.Frame);
            Assert.Equal(1, taken.Sequence);
            Assert.True(taken.Sample.Image.Length == FrameSamples.SampleBytes && taken.Sample.Width == 100 && taken.Sample.Height == 100, "the decoded sample");
        }

        //◇ The held image time (10) differs from the represented sample point (receipt 200..400), so an envelope
        //◇ taken from the image would differ.
        [Fact]
        public void TryEnqueue_BuffersOneCandidateBesideTheSelectedFrame_AndRecordsBoundRefusalsAtTheSamplePoint()
        {
            Bind();
            FrameEvent held = FrameSamples.Held(100, 40);
            FrameEvent fresh = FrameSamples.Frame(110);
            Assert.Equal(IngressAnswer.Accepted, Deliver(held));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(fresh));
            Assert.True(_queue.CandidateWaiting, "the second sample waits as the candidate");
            Assert.False(Claimable(), "a candidate is not claimed while the selected slot is occupied");

            QueuedFrame first = Taken();
            Assert.True(ReferenceEquals(held, first.Frame) && first.Sequence == 1, "the selected frame");
            Assert.False(Claimable(), "the next selection waits for its cadence point");
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Accepted, Select());
            QueuedFrame second = Taken();
            Assert.True(ReferenceEquals(fresh, second.Frame) && second.Sequence == 2, "the next cadence point's frame");

            Assert.Equal(IngressAnswer.Oversize, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 200, 5, 65, 100, 100)));
            Assert.Equal(IngressAnswer.Invalid, _queue.TryEnqueue(FrameSamples.Ragged(300)));
            Assert.Equal(IngressAnswer.Invalid, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 400, 5, 0, 100, 100)));
            Assert.False(_queue.CandidateWaiting, "a refused sample is never buffered");

            Assert.Equal(2, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Equal(3, _queue.Discarded);
            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Ingress|Ordinary|2|3|True|3|0|3|True|200/200|400/400|200/200|400/400|0", FrameSamples.Describe(loss));
            Assert.True(loss.FirstSource.SourceKnown && loss.FirstSource.ClockDomain == FrameSamples.Domain && loss.FirstSource.Precision == TimeSpan.FromTicks(1), "represented point");
            Assert.Equal(Disposition.Unavailable, loss.FirstSource.UtcDisposition);
            Assert.Equal(Disposition.Unavailable, loss.LastSource.UtcDisposition);
        }

        //◇ Discriminates the two reasons a candidate can give way: inside one session's served interval the
        //◇ consumer asked for no second sample, while a point left behind the pending claim's own, or a sample of
        //◇ another session, had its own owed place in the evidence. A superseded sample is also never the one a
        //◇ claim answers, so nothing ever decodes it.
        [Fact]
        public void TryEnqueue_DiscardsOversamplingWithoutLoss_AndRecordsAFullLossForADueOrForeignSupersededSample()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Taken();

            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(110)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(120)));
            Assert.Empty(_queue.Losses());
            Assert.Equal(1, _queue.Discarded);

            _clock.Advance(FrameSamples.Cadence);
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(130)));
            Assert.Equal(2, _queue.Discarded);
            Assert.Equal(IngressAnswer.Accepted, Select());
            Assert.Equal(130, Taken().Frame.Source.ReceiptTick);

            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(150)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.FrameOfOtherSession(160)));
            Assert.Equal(3, _queue.Discarded);

            Assert.Equal(2, _queue.AdmittedFor(FrameSamples.Binding()));
            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Ingress|Ordinary|1|2|True|2|0|2|True|120/120|150/150|120/120|150/150|0", FrameSamples.Describe(loss));
        }

        //◇ One cadence point has one owed place and one sample can hold it, so the repaints superseding each
        //◇ other while one point is already missing are oversampling: a charge per superseded sample would
        //◇ publish lost evidence that scales with the repaint rate (Chrome paints far faster than the cadence)
        //◇ where one promised frame was owed. The lag runs two cadences so exactly one point is behind the
        //◇ pending claim's own, and the clock stands still across the burst, so the count cannot come from
        //◇ elapsed time.
        [Fact]
        public void Supersede_ChargesTheOverdueCadencePointOnce_WhateverTheRepaintRate()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Assert.Equal(1, Taken().Sequence);
            _clock.Advance(FrameSamples.Cadence);
            _clock.Advance(FrameSamples.Cadence);

            FrameEvent owed = FrameSamples.Frame(200);
            FrameEvent newest = FrameSamples.Frame(230);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(owed));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(210)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(220)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(newest));
            Assert.Equal(3, _queue.Discarded);

            const string onePoint = "Ingress|Ordinary|1|1|True|1|0|1|True|200/200|200/200|200/200|200/200|0";
            Assert.Equal(onePoint, FrameSamples.Describe(Assert.Single(_queue.Losses())));

            Assert.Equal(IngressAnswer.Accepted, Select());
            QueuedFrame served = Taken();
            Assert.True(served.Sequence == 2 && ReferenceEquals(served.Frame, newest) && served.Frame.Source.ReceiptTick == 230,
                "the interval's newest sample serves the overdue point with its own receipt");
            Assert.Equal(2, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Equal(onePoint, FrameSamples.Describe(Assert.Single(_queue.Losses())));
        }

        //◇ A lag that outlasts a further cadence point leaves that point behind the pending claim's own too,
        //◇ so the charge grows with the points left behind, not with the arrivals: two missing points here over
        //◇ a three-cadence lag, whatever the three supersedes. Each charge keeps a really dropped sample's own
        //◇ represented point, so the envelope stays an observation rather than arithmetic.
        [Fact]
        public void Supersede_ChargesEachFurtherOverdueCadencePointOnce_WhenTheLagSpansMoreThanOne()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Assert.Equal(1, Taken().Sequence);
            _clock.Advance(FrameSamples.Cadence);
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(200)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(210)));
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(300)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(310)));
            Assert.Equal(3, _queue.Discarded);

            const string twoPoints = "Ingress|Ordinary|1|2|True|2|0|2|True|200/200|210/210|200/200|210/210|0";
            Assert.Equal(twoPoints, FrameSamples.Describe(Assert.Single(_queue.Losses())));

            Assert.Equal(IngressAnswer.Accepted, Select());
            Assert.Equal(2, Taken().Sequence);
            Assert.Equal(twoPoints, FrameSamples.Describe(Assert.Single(_queue.Losses())));
        }

        //◇ The companion that keeps the correction honest in the other direction: each selection serves its
        //◇ point and starts a new interval, so a later lag is a new missed point and must be charged again. A
        //◇ fix that only remembered "already charged once" would hide this second gap, and this case passes
        //◇ before the correction as well as after it.
        [Fact]
        public void Supersede_ChargesAgainAfterASelection_WhenTheLagReturnsInALaterInterval()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Assert.Equal(1, Taken().Sequence);
            _clock.Advance(FrameSamples.Cadence);
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(200)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(210)));
            Assert.Equal(IngressAnswer.Accepted, Select());
            Assert.Equal(2, Taken().Sequence);

            _clock.Advance(FrameSamples.Cadence);
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(400)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(410)));
            Assert.Equal(IngressAnswer.Accepted, Select());
            Assert.Equal(3, Taken().Sequence);

            Assert.Equal(2, _queue.Discarded);
            Assert.Equal(3, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Equal("Ingress|Ordinary|1|2|True|2|0|2|True|200/200|400/400|200/200|400/400|0",
                FrameSamples.Describe(Assert.Single(_queue.Losses())));
        }

        //◇ The closing latch shortens the last interval so its waiting candidate is selectable at once and the
        //◇ final repaint is not stranded. That is not a point coming due unserved, so ordinary replacements inside
        //◇ it are oversampling, while another session's sample there is still its own lost place. The clock never
        //◇ moves in this case, so only the latch could make a candidate look due.
        [Fact]
        public void Supersede_ChargesNoCadencePointInsideTheShortenedClosingInterval_AndStillChargesAnotherSession()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Assert.Equal(1, Taken().Sequence);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(200)));
            Assert.False(Claimable(), "the cadence point has not been reached");

            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            FrameEvent repaint = FrameSamples.Frame(220);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(210)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(repaint));
            Assert.Empty(_queue.Losses());
            Assert.Equal(2, _queue.Discarded);

            Assert.Equal(IngressAnswer.Accepted, Select());
            QueuedFrame last = Taken();
            Assert.True(last.Sequence == 2 && ReferenceEquals(last.Frame, repaint), "the final repaint is still selected");
            Assert.Empty(_queue.Losses());

            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(230)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.FrameOfOtherSession(240)));
            Assert.Equal(3, _queue.Discarded);
            Assert.Equal("Ingress|Ordinary|1|1|True|1|0|1|True|230/230|230/230|230/230|230/230|0",
                FrameSamples.Describe(Assert.Single(_queue.Losses())));
        }

        //◇ A claim later than the due point but still inside that interval serves that point late, and late is
        //◇ not missing: a loss published here would become a record gap over a moment a frame actually covers.
        //◇ The lag is expressed as the claim's own instant on the controlled clock, so no sink is involved.
        [Fact]
        public void Supersede_FabricatesNoLoss_WhenTheLateClaimStillServesTheDuePoint()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Assert.Equal(1, Taken().Sequence);

            _clock.Advance(FrameSamples.Cadence);
            FrameEvent newest = FrameSamples.Frame(220);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(200)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(210)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(newest));
            _clock.Advance(TimeSpan.FromMilliseconds(60));

            Assert.Equal(IngressAnswer.Accepted, Select());
            QueuedFrame served = Taken();
            Assert.True(served.Sequence == 2 && ReferenceEquals(served.Frame, newest), "the late claim serves that point");
            QueuedFrame none;
            Assert.False(_queue.TryTake(out none), "one selected frame at a time");
            Assert.False(_queue.CandidateWaiting, "the candidate left the buffer");
            Assert.Equal(2, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Equal(2, _queue.Discarded);
            Assert.Empty(_queue.Losses());
        }

        //◇ The charge follows witnesses, not arithmetic: a lag of several cadences seen by exactly one
        //◇ supersede may charge only that one sample. A rule that charged the whole elapsed difference per call
        //◇ would invent records for points where no sample was ever dropped, and it would pass every other case
        //◇ in this file.
        [Fact]
        public void Supersede_ChargesOnlyTheOneWitness_WhenTheLagSpansSeveralCadencePoints()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Assert.Equal(1, Taken().Sequence);

            _clock.Advance(FrameSamples.Cadence);
            _clock.Advance(FrameSamples.Cadence);
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(300)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(310)));
            Assert.Equal(1, _queue.Discarded);

            const string oneWitness = "Ingress|Ordinary|1|1|True|1|0|1|True|300/300|300/300|300/300|300/300|0";
            Assert.Equal(oneWitness, FrameSamples.Describe(Assert.Single(_queue.Losses())));
            Assert.Equal(IngressAnswer.Accepted, Select());
            Assert.Equal(2, Taken().Sequence);
            Assert.Equal(oneWitness, FrameSamples.Describe(Assert.Single(_queue.Losses())));
        }

        //◇ Before any selection there is no cadence point to miss and the surviving sample serves the first
        //◇ one, so a stream-start burst on a loaded host must not be published as loss. This pins a behaviour
        //◇ this owner changed when the point rule arrived, and that no case covered.
        [Fact]
        public void Supersede_ChargesNothingBeforeTheFirstSelection_AndTheSurvivorServesThatPoint()
        {
            Bind();
            FrameEvent survivor = FrameSamples.Frame(110);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(100)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(survivor));
            Assert.Equal(1, _queue.Discarded);
            Assert.Empty(_queue.Losses());
            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding()));

            Assert.Equal(IngressAnswer.Accepted, Select());
            QueuedFrame first = Taken();
            Assert.True(first.Sequence == 1 && ReferenceEquals(first.Frame, survivor), "the survivor is the first admitted frame");
            Assert.Empty(_queue.Losses());
        }

        [Fact]
        public void TryClaimDue_ReportsTheTimeLeftUntilTheNextSelectionPoint_AndClaimsNothingBeforeIt()
        {
            Bind();
            FrameEvent due;
            TimeSpan untilDue;
            Assert.False(_queue.TryClaimDue(out due, out untilDue));
            Assert.True(due == null && untilDue == TimeSpan.Zero, "an empty buffer needs a wake, not a timed wait");

            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Taken();

            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(110)));
            Assert.False(_queue.TryClaimDue(out due, out untilDue));
            Assert.Equal(FrameSamples.Cadence, untilDue);
            _clock.Advance(TimeSpan.FromMilliseconds(40));
            Assert.False(_queue.TryClaimDue(out due, out untilDue));
            Assert.Equal(TimeSpan.FromMilliseconds(60), untilDue);
            _clock.Advance(TimeSpan.FromMilliseconds(60));
            Assert.True(_queue.TryClaimDue(out due, out untilDue));
            Assert.Equal(1, _queue.ClaimsActing);
            Assert.False(_queue.CandidateWaiting, "a claimed candidate has left the buffer");
            Assert.Equal(IngressAnswer.Accepted, _queue.Admit(due, EncodedFrameSample.Decoded(due.Encoded)));
            Assert.Equal(0, _queue.ClaimsActing);
            Assert.Equal(2, Taken().Sequence);
            Assert.Empty(_queue.Losses());
        }

        //◇ A page that stops repainting sends no further callback, so only the cutoff can end the last interval;
        //◇ without that the final repaint would wait for a cadence point its own source never reaches.
        [Fact]
        public void BeginClosing_MakesAWaitingCandidateSelectableAtOnce_AndKeepsItsOwnReceiptAsSource()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Taken();
            FrameEvent last = FrameSamples.Frame(500);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(last));
            Assert.False(Claimable(), "the cadence point has not been reached");

            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.Equal(IngressAnswer.Accepted, Select());
            QueuedFrame repaint = Taken();
            Assert.True(repaint.Sequence == 2 && ReferenceEquals(repaint.Frame, last), "the final repaint");
            Assert.Same(last.Source, repaint.Frame.Source);
            Assert.Equal(2, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Empty(_queue.Losses());
            Assert.Equal(0, _queue.Discarded);
            Assert.True(_queue.Close());
        }

        [Fact]
        public void BeginClosing_DiscardsATrailingWaitingCandidateWithoutLoss_AndKeepsUnorderedUncertaintyOnly()
        {
            Bind();
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(2000)));
            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.False(_queue.CandidateWaiting, "a trailing candidate is not delivered");
            Assert.Empty(_queue.Losses());
            Assert.Equal(1, _queue.Discarded);
            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.True(_queue.Close());

            var unordered = new FrameIngressQueue(_clock);
            Assert.Equal(BindAnswer.Bound, unordered.Bind(FrameSamples.Binding(), FrameSamples.Bounds()));
            unordered.Activate();
            Assert.Equal(IngressAnswer.Buffered, unordered.TryEnqueue(FrameSamples.Frame(1001)));
            Assert.True(unordered.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.False(unordered.CandidateWaiting);
            Assert.Equal("Ingress|Cutoff|64|1|True|1|0|1|True|1001/1001|1001/1001|1001/1001|1001/1001|0", FrameSamples.Describe(Assert.Single(unordered.Losses())));
            Assert.Equal(0, unordered.AdmittedFor(FrameSamples.Binding()));
        }

        //◇ Only a decoded image can answer these: the pixel size is read from the bytes, and an encoded text of
        //◇ whole-quad length can still fail to decode.
        [Fact]
        public void Admit_RefusesAnUndecodableOrOutOfBoundSelectedSample_AsThatSamplesOwnIngressLoss()
        {
            Bind();
            Assert.Equal(IngressAnswer.Invalid, Deliver(FrameSamples.Unreadable(100)));
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Invalid, Deliver(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 200, null, 8, 100, 100)));
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Oversize, Deliver(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 300, null, 16, 641, 100)));
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 400, null, 64, 640, 480)));

            QueuedFrame admitted = Taken();
            Assert.True(admitted.Sequence == 1 && admitted.Sample.Image.Length == 64 && admitted.Sample.Width == 640 && admitted.Sample.Height == 480, "the at-bound frame");
            Assert.Equal(1, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Equal(3, _queue.Discarded);
            Assert.Equal(0, _queue.ClaimsActing);
            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Ingress|Ordinary|2|3|True|3|0|3|True|100/100|300/300|100/100|300/300|0", FrameSamples.Describe(loss));
        }

        [Fact]
        public void Degradation_MergesIntoProviderOrdinary_WithoutSlotOrSequence_WhileBothFrameSlotsAreTaken()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(110)));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(3, 50, 80), 300, "screencast ack was lost")));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Countless(), 310, "é")));
            Assert.Equal(IngressAnswer.Accepted, _queue.TryEnqueue(FrameSamples.Degradation(null, 320, null)));

            Assert.Equal(1, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Equal(0, _queue.Discarded);
            Assert.True(_queue.CandidateWaiting, "a report never takes the candidate's place");
            Assert.Equal(1, Taken().Sequence);
            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Provider|Ordinary|8|3|False|3|2|3|False|50/50|80/80|300/300|320/320|25", FrameSamples.Describe(loss));
        }

        //◆ A provider report's own typed reason is merged into the summary this queue publishes, while its
        //◆  stage text stays omitted and only counted: that is why the distinction has to travel as a reason.
        //◆  Here the exact shape the provider emits for an attachment it could not establish - Provider with
        //◆  StartUnconfirmed, unknown count, no extent, one unknown-count report - comes back with both bits
        //◆  set, no known count, no source envelope, and the stage text's bytes counted and nothing more.
        [Fact]
        public void Degradation_MergesAProviderReportsOwnTypedReason_WhileItsStageTextStaysOmitted()
        {
            Bind();
            var unconfirmed = new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary,
                FrameLossReason.Provider | FrameLossReason.StartUnconfirmed, 0, false, 1, 1, 0, false,
                null, null, null, null, 0);
            Assert.Equal(IngressAnswer.Accepted,
                _queue.TryEnqueue(FrameSamples.Degradation(unconfirmed, 400, "subscribe-unconfirmed")));

            FrameLoss summary = Assert.Single(_queue.Losses());
            Assert.Equal("Provider, StartUnconfirmed", summary.Reasons.ToString());
            Assert.Equal(FrameLossReason.Provider | FrameLossReason.StartUnconfirmed, summary.Reasons);
            Assert.Equal(0, summary.KnownCount);
            Assert.False(summary.CountComplete);
            Assert.Equal(1, summary.Reports);
            Assert.Equal(1, summary.UnknownCountReports);
            Assert.Null(summary.FirstSource);
            Assert.Null(summary.LastSource);
            Assert.Equal(21, summary.OmittedStageBytes);
            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Equal(0, _queue.Discarded);
        }

        //◇ The same old image (50) is sampled at 2000 and at 600, so only the sample point can decide its fate.
        [Fact]
        public void TryEnqueue_ClassifiesBySamplePoint_AndKeepsCutoffUncertaintySeparate_WhenClosing()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Taken();
            _clock.Advance(FrameSamples.Cadence);
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(110)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(120)));
            Assert.Equal(IngressAnswer.Accepted, Select());
            Taken();

            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Held(2000, 50)));
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 500, null, 16, 100, 100)));
            Taken();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Held(600, 50)));
            Taken();
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(1001)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, (ObservationTime)null, 16, 100, 100)));

            Assert.Equal(4, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Equal(4, _queue.Discarded);
            ImmutableArray<FrameLoss> losses = _queue.Losses();
            Assert.Equal(2, losses.Length);
            Assert.Equal("Ingress|Ordinary|1|1|True|1|0|1|True|110/110|110/110|110/110|110/110|0", FrameSamples.Describe(losses[0]));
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
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(1001)));
            Assert.Equal(1, Taken().Sequence);
            _clock.Advance(FrameSamples.Cadence);
            FrameEvent trailing = FrameSamples.Frame(3000);
            Assert.Equal(IngressAnswer.Accepted, Deliver(trailing));
            long published = _queue.AdmittedFor(FrameSamples.Binding());
            Assert.Equal(2, published);

            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.Equal(published, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Empty(_queue.Losses());
            QueuedFrame kept = Taken();
            Assert.True(kept.Sequence == 2 && kept.Frame.Source.ReceiptTick == 3000, "the trailing admitted frame still drains");

            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(500)));
            Assert.Equal(3, Taken().Sequence);
            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(5000)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(2000)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(1002)));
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
            Assert.Equal(IngressAnswer.Invalid, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, (FrameEventKind)7, 99, null, 16, 100, 100)));
            Assert.Equal(IngressAnswer.Invalid, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 100, null, 0, 100, 100)));
            Assert.Equal(IngressAnswer.Invalid, _queue.TryEnqueue(FrameSamples.Ragged(110)));
            Assert.Equal(IngressAnswer.Invalid, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, (ObservationTime)null, -1, 100, 100)));
            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.False(_queue.CandidateWaiting);
            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Ingress|Ordinary|0|3|True|3|0|2|False|100/100|110/110|100/100|110/110|0", FrameSamples.Describe(loss));

            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 2000, null, -1, 100, 100)));
            Assert.True(_queue.Close());
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 500, null, -1, 100, 100)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(FrameSamples.Execution, (FrameEventKind)7, 500, null, 16, 100, 100)));
            Assert.Equal("Ingress|Ordinary|0|3|True|3|0|2|False|100/100|110/110|100/100|110/110|0;", FrameSamples.Describe(_queue.Losses()));
            Assert.Equal(9, _queue.Discarded);
        }

        //◇ Both new reasons to withhold the seal are exercised here: the candidate still waiting, and the claim the
        //◇ selection holds while it decodes, each of which could still change the mark or a summary.
        [Fact]
        public void Close_SealsOnlyAtProviderQuiescenceWithNothingPending_AndFreezesTheFinalFacts()
        {
            Bind();
            Assert.True(_queue.BeginSubscription());
            _queue.EnterCallback();
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(100)));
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
            Assert.False(_queue.Close(), "a waiting candidate withholds the seal");

            FrameEvent due;
            TimeSpan untilDue;
            Assert.True(_queue.TryClaimDue(out due, out untilDue));
            Assert.False(_queue.Close(), "an acting claim withholds the seal");
            Assert.Equal(IngressAnswer.Accepted, _queue.Admit(due, EncodedFrameSample.Decoded(due.Encoded)));
            Assert.True(_queue.Close());
            Assert.False(_queue.Close());
            Assert.True(_queue.IsClosed);
            Assert.Equal(1, Taken().Sequence);

            string final = FrameSamples.Describe(_queue.Losses());
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(500)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(1, 500, 600), 700, null)));
            Assert.Equal(final, FrameSamples.Describe(_queue.Losses()));
            Assert.Equal(1, _queue.AdmittedFor(FrameSamples.Binding()));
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
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Taken();
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(110)));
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
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame("EXECUTION-1", 100)));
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

        //◆ A bound queue whose ingress was never opened has no active configuration to publish: Reading
        //◆  answers NotConfigured with no bounds, exactly as it does before any Bind, because what a reader of
        //◆  that answer decides is whether to hand those bounds on. It is not a claim that no start was
        //◆  attempted, and it hides nothing: the capture owner records its own failed start and the provider is
        //◆  never asked while this stands, so no unconfirmed native event is invented anywhere.
        //◆ The earlier answers keep their precedence over this one: a latched closing still answers Retired,
        //◆  and another execution's id still answers OtherExecution whether or not ingress was ever opened.
        //◇ Activate before Bind does nothing (it needs the binding), which is what the first call here
        //◇  establishes; the second one opens ingress for the binding that exists by then.
        [Fact]
        public void TryEnqueue_RefusesWithoutLossOrMark_UntilActivated()
        {
            _queue.Activate();
            FrameBounds bounds = FrameSamples.Bounds();
            Assert.Equal(BindAnswer.Bound, _queue.Bind(FrameSamples.Binding(), bounds));
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Frame(100)));
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(1, 50, 60), 100, null)));
            FrameSubscriptionReading inactive = _queue.Reading(FrameSamples.Execution);
            Assert.Equal(FrameSubscriptionStatus.NotConfigured, inactive.Status);
            Assert.Null(inactive.Bounds);
            FrameSubscriptionReading foreign = _queue.Reading("execution-2");
            Assert.Equal(FrameSubscriptionStatus.OtherExecution, foreign.Status);
            Assert.Null(foreign.Bounds);
            Assert.Equal(0, _queue.AdmittedFor(FrameSamples.Binding()));
            Assert.Empty(_queue.Losses());
            Assert.Equal(2, _queue.Discarded);

            _queue.Activate();
            FrameSubscriptionReading active = _queue.Reading(FrameSamples.Execution);
            Assert.Equal(FrameSubscriptionStatus.Active, active.Status);
            Assert.Same(bounds, active.Bounds);
            Assert.Equal(FrameSubscriptionStatus.OtherExecution, _queue.Reading("execution-2").Status);
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(110)));
            Assert.Equal(1, Taken().Sequence);
            Assert.Equal(1, _queue.AdmittedFor(FrameSamples.Binding()));
        }

        [Fact]
        public void FrameIngressQueue_RefusesConstructionWithoutAClock()
        {
            Assert.Throws<ArgumentNullException>(() => new FrameIngressQueue(null));
        }
    }
}
