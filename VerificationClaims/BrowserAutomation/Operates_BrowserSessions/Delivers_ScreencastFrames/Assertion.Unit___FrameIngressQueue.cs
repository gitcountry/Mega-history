//◆ Scope: Check exact frame admission, cadence, loss summaries, cutoff and sealing.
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
            Assert.Equal(BindAnswer.Bound, _queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds(), FrameSamples.Domain));
            _queue.Activate();
        }

        //◆ Scope:        Read admission and unnumbered arrival/candidate/decode work as one snapshot through sealing.
        [Fact]
        public void AdmissionSnapshot_TracksUnnumberedWork_AndStaysFinalAfterSealing()
        {
            Bind();
            void Expect(long admitted, bool pending)
            {
                FrameAdmissionSnapshot read = _queue.AdmissionFor(FrameSamples.Binding());
                Assert.Equal(admitted, read.AdmittedThrough);
                Assert.Equal(pending, read.UnnumberedImageMayRemain);
            }
            Expect(0L, false);
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Taken();
            Expect(1L, false);
            _queue.EnterCallback();
            try
            {
                Expect(1L, true);
                Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(110)));
            }
            finally { _queue.ExitCallback(); }
            Expect(1L, true);
            FrameAdmissionSnapshot foreign = _queue.AdmissionFor(FrameSamples.Binding("other", FrameSamples.Execution, "activation-other"));
            Assert.Equal(0L, foreign.AdmittedThrough);
            Assert.False(foreign.UnnumberedImageMayRemain);
            Assert.False(_queue.TryClaimDue(out _, out _));
            _clock.Advance(FrameSamples.Cadence);
            Assert.True(_queue.TryClaimDue(out FrameEvent claimed, out _));
            Expect(1L, true);
            Assert.Equal(IngressAnswer.Accepted, _queue.Admit(claimed, EncodedFrameSample.Decoded(claimed.Encoded)));
            Expect(2L, false);
            Assert.Equal(2L, Taken().Sequence);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(120)));
            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(200)));
            Expect(2L, true);
            Assert.Equal(IngressAnswer.Accepted, Select());
            Assert.Equal(3L, Taken().Sequence);
            Assert.True(_queue.Close());
            _queue.EnterCallback();
            try { Expect(3L, false); }
            finally { _queue.ExitCallback(); }
            Expect(3L, false);
        }

        //◆ Scope:        An older arrival stays pending, then is lost instead of numbered after a later receipt.
        [Fact]
        public void AdmissionSnapshot_KeepsAnEarlierArrivalPending_ThenDisclosesItsRejectionBehindALaterNumber()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Taken();
            _queue.EnterCallback();
            try
            {
                _queue.EnterCallback();
                try { Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(200))); }
                finally { _queue.ExitCallback(); }
                _clock.Advance(FrameSamples.Cadence);
                Assert.Equal(IngressAnswer.Accepted, Select());
                Assert.Equal(2L, Taken().Sequence);
                FrameAdmissionSnapshot overlapping = _queue.AdmissionFor(FrameSamples.Binding());
                Assert.Equal(2L, overlapping.AdmittedThrough);
                Assert.True(overlapping.UnnumberedImageMayRemain);
                Assert.Equal(IngressAnswer.Full, _queue.TryEnqueue(FrameSamples.Frame(150)));
                Assert.True(_queue.AdmissionFor(FrameSamples.Binding()).UnnumberedImageMayRemain);
            }
            finally { _queue.ExitCallback(); }
            Assert.False(_queue.TryClaimDue(out _, out _));
            Assert.Equal(2L, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.False(_queue.AdmissionFor(FrameSamples.Binding()).UnnumberedImageMayRemain);
            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal(FrameLossReason.Full, loss.Reasons);
            Assert.Equal(1L, loss.KnownCount);
            Assert.Equal(150L, loss.FirstSource.ReceiptTick);
            Assert.Equal(150L, loss.LastSource.ReceiptTick);
        }

        [Fact]
        public void ClosingCadence_UsesTheActualCutoffThroughBothEnqueueRoutesAndLatchTimes_OnAThreeKhzClock()
        {
            foreach (bool olderStart in new[] { false, true })
            foreach (bool earlyLatch in new[] { false, true })
            foreach (int cutoffMs in new[] { 50, 230 })
            {
                var clock = new FrameCadenceClock();
                var queue = CadenceQueue(clock, FrameSamples.Domain);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(CadenceFrame(0)));
                Assert.Equal(1, CadenceTaken(queue).Sequence);
                clock.AdvanceMilliseconds(40);
                FrameEvent pending = CadenceFrame(40, olderStart ? 1 : 0);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(pending));
                int latchMs = earlyLatch ? cutoffMs : 240;
                clock.AdvanceMilliseconds(latchMs - 40);
                Assert.True(queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(10000000L + cutoffMs * 10000L)));
                clock.AdvanceMilliseconds(250 - latchMs);
                FrameEvent arriving = CadenceFrame(olderStart ? 20 : 45);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(arriving));

                if (cutoffMs == 50) Assert.Empty(queue.Losses());
                else
                {
                    FrameLoss loss = Assert.Single(queue.Losses());
                    Assert.Equal(FrameLossGroup.Ordinary, loss.Group);
                    Assert.Equal(FrameLossReason.Full, loss.Reasons);
                    Assert.Equal(1, loss.KnownCount);
                    Assert.Equal(10400000L, loss.FirstSource.ReceiptTick);
                }
                QueuedFrame selected = CadenceTaken(queue);
                Assert.Equal(2, selected.Sequence);
                Assert.Same(olderStart ? pending : arriving, selected.Frame);
                Assert.True(queue.Close());
            }
        }

        [Fact]
        public void ClosingCadence_PreservesAnEarlierChargeWithoutChargingPostCutoffDelayAgain()
        {
            foreach (bool olderStart in new[] { false, true })
            {
                var clock = new FrameCadenceClock();
                var queue = CadenceQueue(clock, FrameSamples.Domain);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(CadenceFrame(0)));
                CadenceTaken(queue);
                clock.AdvanceMilliseconds(40);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(CadenceFrame(40, olderStart ? 1 : 0)));
                clock.AdvanceMilliseconds(210);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(CadenceFrame(olderStart ? 20 : 45)));
                Assert.Equal(1, Assert.Single(queue.Losses()).KnownCount);
                clock.AdvanceMilliseconds(10);
                Assert.True(queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(12300000L)));
                clock.AdvanceMilliseconds(190);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(CadenceFrame(olderStart ? 20 : 46)));
                FrameLoss kept = Assert.Single(queue.Losses());
                Assert.Equal(FrameLossReason.Full, kept.Reasons);
                Assert.Equal(1, kept.KnownCount);
                Assert.Equal(10400000L, kept.FirstSource.ReceiptTick);
                CadenceTaken(queue);
                Assert.True(queue.Close());
            }
        }

        [Fact]
        public void ClosingCadence_DisclosesUnorderedAccountingInsteadOfANewFullCharge_WhenClockAssociationIsMissingOrForeign()
        {
            foreach (string domain in new[] { null, "another-producing-clock" })
            foreach (bool olderStart in new[] { false, true })
            foreach (bool earlierCharge in new[] { false, true })
            {
                var clock = new FrameCadenceClock();
                var queue = CadenceQueue(clock, domain);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(CadenceFrame(0)));
                CadenceTaken(queue);
                clock.AdvanceMilliseconds(40);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(CadenceFrame(40, olderStart ? 1 : 0)));
                if (earlierCharge)
                {
                    clock.AdvanceMilliseconds(210);
                    Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(CadenceFrame(olderStart ? 20 : 45)));
                    Assert.Equal(1, Assert.Single(queue.Losses()).KnownCount);
                    clock.AdvanceMilliseconds(10);
                }
                else clock.AdvanceMilliseconds(200);
                Assert.True(queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(12300000L)));
                clock.AdvanceMilliseconds(earlierCharge ? 190 : 10);
                Assert.Equal(IngressAnswer.Buffered, queue.TryEnqueue(CadenceFrame(olderStart ? 20 : 46)));
                Assert.Equal(earlierCharge ? 2 : 1, queue.Losses().Length);
                FrameLoss uncertain = Assert.Single(queue.Losses(), loss => loss.Group == FrameLossGroup.Cutoff);
                Assert.Equal(FrameLossGroup.Cutoff, uncertain.Group);
                Assert.Equal(FrameLossReason.UnorderedCutoff, uncertain.Reasons);
                Assert.Equal(0, uncertain.KnownCount);
                Assert.False(uncertain.CountComplete);
                Assert.False(uncertain.SourceComplete);
                Assert.Equal(1, uncertain.Reports);
                Assert.Equal(1, uncertain.UnknownCountReports);
                Assert.Null(uncertain.FirstSource);
                Assert.Null(uncertain.FirstReceipt);
                if (earlierCharge)
                {
                    FrameLoss known = Assert.Single(queue.Losses(), loss => loss.Group == FrameLossGroup.Ordinary);
                    Assert.Equal(FrameLossReason.Full, known.Reasons);
                    Assert.Equal(1, known.KnownCount);
                    Assert.True(known.CountComplete && known.SourceComplete);
                    Assert.Equal(10400000L, known.FirstSource.ReceiptTick);
                }
                CadenceTaken(queue);
                Assert.True(queue.Close());
            }
        }

        private static FrameIngressQueue CadenceQueue(FrameCadenceClock clock, string domain)
        {
            var queue = new FrameIngressQueue(clock);
            Assert.Equal(BindAnswer.Bound, queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds(), domain));
            queue.Activate();
            return queue;
        }

        private static FrameEvent CadenceFrame(int milliseconds, long restart = 0)
        {
            return new FrameEvent(FrameEventKind.Frame, FrameSamples.Execution, FrameSamples.Session,
                FrameSamples.Image(FrameSamples.SampleBytes, 100, 100),
                FrameSamples.Point(10000000L + milliseconds * 10000L), null, null, restart);
        }

        private static QueuedFrame CadenceTaken(FrameIngressQueue queue)
        {
            FrameEvent due;
            TimeSpan wait;
            Assert.True(queue.TryClaimDue(out due, out wait));
            Assert.Equal(IngressAnswer.Accepted, queue.Admit(due, EncodedFrameSample.Decoded(due.Encoded)));
            QueuedFrame taken;
            Assert.True(queue.TryTake(out taken));
            return taken;
        }

        //◆ Invariant:    Run one selection without a delivery thread. No due candidate fails the arrangement rather
        //◆               than being counted as refusal.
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
        public void FirstFrameActivity_UsesReportedLossBeforeTheFirstPictureAndRefusesUnknownTiming()
        {
            Assert.False(_queue.TryReadFirstFrameActivity(FrameSamples.Binding(), out _));
            Bind();
            Assert.True(_queue.TryReadFirstFrameActivity(FrameSamples.Binding(), out ObservationTime empty));
            Assert.Null(empty);
            Assert.False(_queue.TryReadFirstFrameActivity(
                FrameSamples.Binding("other-root", FrameSamples.Execution, FrameSamples.Activation), out _));

            Assert.Equal(IngressAnswer.Invalid, _queue.TryEnqueue(FrameSamples.Ragged(80)));
            Assert.Equal(0L, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.True(_queue.TryReadFirstFrameActivity(FrameSamples.Binding(), out ObservationTime invalid));
            Assert.Equal(80L, invalid.ReceiptTick);

            Assert.Equal(IngressAnswer.Accepted,
                _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(2, 50, 60), 90, "provider")));
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Assert.Equal(1L, Taken().Sequence);
            Assert.True(_queue.TryReadFirstFrameActivity(FrameSamples.Binding(), out ObservationTime first));
            Assert.Equal(50L, first.ReceiptTick);

            Assert.Equal(IngressAnswer.Accepted,
                _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.PartlyReported(2, 35, 120), 150, "provider")));
            Assert.False(_queue.TryReadFirstFrameActivity(FrameSamples.Binding(), out _));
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
            Assert.Equal(0, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Separate held image time from receipt.
        //◇   Because:    A wrong loss envelope based on image production can no longer pass.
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

            Assert.Equal(2, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.Equal(3, _queue.Discarded);
            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Ingress|Ordinary|2|3|True|3|0|3|True|200/200|400/400|200/200|400/400|0", FrameSamples.Describe(loss));
            Assert.True(loss.FirstSource.SourceKnown && loss.FirstSource.ClockDomain == FrameSamples.Domain && loss.FirstSource.Precision == TimeSpan.FromTicks(1), "represented point");
            Assert.Equal(Disposition.Unavailable, loss.FirstSource.UtcDisposition);
            Assert.Equal(Disposition.Unavailable, loss.LastSource.UtcDisposition);
        }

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

            Assert.Equal(2, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Ingress|Ordinary|1|2|True|2|0|2|True|120/120|150/150|120/120|150/150|0", FrameSamples.Describe(loss));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Freeze time during the repaint burst after two cadences.
        //◇   Because:    One witnessed missed point can be charged once, independent of repaint count.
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
            Assert.Equal(2, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.Equal(onePoint, FrameSamples.Describe(Assert.Single(_queue.Losses())));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let one more cadence pass before the next supersede.
        //◇   Because:    The second charge must carry a genuinely replaced sample, rather than be arithmetic.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Select between the two lags.
        //◇   Because:    A single permanent already-charged flag would hide the later gap.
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
            Assert.Equal(3, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.Equal("Ingress|Ordinary|1|2|True|2|0|2|True|200/200|400/400|200/200|400/400|0",
                FrameSamples.Describe(Assert.Single(_queue.Losses())));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Latch without advancing time.
        //◇   Because:    Only cutoff can make the final candidate due. An ordinary same-session replacement is
        //◇               oversampling; a different session’s lost place still matters.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Claim late but within the pending interval.
        //◇   Because:    It still serves that point, so a loss would hide real coverage.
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
            Assert.Equal(2, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.Equal(2, _queue.Discarded);
            Assert.Empty(_queue.Losses());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Show a multi-cadence lag with only one supersede.
        //◇   Because:    Charging elapsed intervals alone invents losses without samples.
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

        [Fact]
        public void Supersede_ChargesNothingBeforeTheFirstSelection_AndTheSurvivorServesThatPoint()
        {
            Bind();
            FrameEvent survivor = FrameSamples.Frame(110);
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(FrameSamples.Frame(100)));
            Assert.Equal(IngressAnswer.Buffered, _queue.TryEnqueue(survivor));
            Assert.Equal(1, _queue.Discarded);
            Assert.Empty(_queue.Losses());
            Assert.Equal(0, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);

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
            Assert.Equal(2, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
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
            Assert.Equal(0, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.True(_queue.Close());

            var unordered = new FrameIngressQueue(_clock);
            Assert.Equal(BindAnswer.Bound, unordered.Bind(FrameSamples.Binding(), FrameSamples.Bounds(), FrameSamples.Domain));
            unordered.Activate();
            Assert.Equal(IngressAnswer.Buffered, unordered.TryEnqueue(FrameSamples.Frame(1001)));
            Assert.True(unordered.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.False(unordered.CandidateWaiting);
            Assert.Equal("Ingress|Cutoff|64|1|True|1|0|1|True|1001/1001|1001/1001|1001/1001|1001/1001|0", FrameSamples.Describe(Assert.Single(unordered.Losses())));
            Assert.Equal(0, unordered.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
        }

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
            Assert.Equal(1, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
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

            Assert.Equal(1, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.Equal(0, _queue.Discarded);
            Assert.True(_queue.CandidateWaiting, "a report never takes the candidate's place");
            Assert.Equal(1, Taken().Sequence);
            FrameLoss loss = Assert.Single(_queue.Losses());
            Assert.Equal("Provider|Ordinary|8|3|False|3|2|3|False|50/50|80/80|300/300|320/320|25", FrameSamples.Describe(loss));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Assert StartUnconfirmed survives as a typed reason.
        //◇   Because:    Stage text is omitted and contributes only a byte count.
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
            Assert.Equal(0, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.Equal(0, _queue.Discarded);
        }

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

            Assert.Equal(4, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.Equal(4, _queue.Discarded);
            ImmutableArray<FrameLoss> losses = _queue.Losses();
            Assert.Equal(2, losses.Length);
            Assert.Equal("Ingress|Ordinary|1|1|True|1|0|1|True|110/110|110/110|110/110|110/110|0", FrameSamples.Describe(losses[0]));
            Assert.Equal("Ingress|Cutoff|64|2|True|2|0|1|False|1001/1001|1001/1001|1001/1001|1001/1001|0", FrameSamples.Describe(losses[1]));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Cover early, crossing, partial, unknown and unordered envelopes.
        //◇   Because:    Only a complete extent strictly after cutoff can be dismissed.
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
        public void BeginClosing_KeepsEveryAdmittedFrameAndTheMark_AndDisclosesUncertaintyAcrossEarlierAdmissions()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(1001)));
            Assert.Equal(1, Taken().Sequence);
            _clock.Advance(FrameSamples.Cadence);
            FrameEvent trailing = FrameSamples.Frame(3000);
            Assert.Equal(IngressAnswer.Accepted, Deliver(trailing));
            long published = _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough;
            Assert.Equal(2, published);

            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.Equal(published, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.Equal("Ingress|Cutoff|64|0|False|1|1|0|False|-|-|-|-|0",
                FrameSamples.Describe(Assert.Single(_queue.Losses())));
            QueuedFrame kept = Taken();
            Assert.True(kept.Sequence == 2 && kept.Frame.Source.ReceiptTick == 3000, "the trailing admitted frame still drains");

            Assert.Equal(IngressAnswer.Full, _queue.TryEnqueue(FrameSamples.Frame(500)));
            Assert.False(_queue.CandidateWaiting);
            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(5000)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(2000)));
            Assert.Equal(IngressAnswer.Closed, _queue.TryEnqueue(FrameSamples.Frame(1002)));
            Assert.Equal(2, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);

            ImmutableArray<FrameLoss> losses = _queue.Losses();
            Assert.Equal(2, losses.Length);
            Assert.Equal("Ingress|Ordinary|1|1|True|1|0|1|True|500/500|500/500|500/500|500/500|0",
                FrameSamples.Describe(losses[0]));
            Assert.Equal("Ingress|Cutoff|64|1|False|2|1|1|False|1002/1002|1002/1002|1002/1002|1002/1002|0",
                FrameSamples.Describe(losses[1]));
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
            Assert.Equal(0, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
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
            Assert.Equal(1, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.False(_queue.BeginSubscription());
            Assert.False(_queue.EndSubscription());
            Assert.False(_queue.ExitCallback());
            Assert.Equal(0, _queue.SubscriptionsActing);
            Assert.Equal(0, _queue.CallbacksActing);
        }

        [Fact]
        public void AdmittedFor_ReadsTheMarkOnlyForTheExactBinding_AndBindHappensOnce()
        {
            Assert.Equal(0, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(100)));
            Taken();
            _clock.Advance(FrameSamples.Cadence);
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(110)));
            Assert.Equal(2, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.Equal(0, _queue.AdmissionFor(FrameSamples.Binding("root-1", FrameSamples.Execution, "activation-2")).AdmittedThrough);
            Assert.Equal(0, _queue.AdmissionFor(FrameSamples.Binding("root-2", FrameSamples.Execution, FrameSamples.Activation)).AdmittedThrough);
            Assert.Equal(0, _queue.AdmissionFor(FrameSamples.Binding("root-1", "execution-2", FrameSamples.Activation)).AdmittedThrough);
            Assert.Equal(0, _queue.AdmissionFor(null).AdmittedThrough);

            Assert.Equal(BindAnswer.AlreadyBound, _queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds(), FrameSamples.Domain));
            Assert.Equal(BindAnswer.OtherExecution, _queue.Bind(FrameSamples.Binding("root-1", FrameSamples.Execution, "activation-2"), FrameSamples.Bounds(), FrameSamples.Domain));
            Assert.True(_queue.BeginClosing(FrameSamples.Binding(), FrameSamples.Point(1000)));
            Assert.True(_queue.Close());
            Assert.Equal(BindAnswer.Closed, _queue.Bind(FrameSamples.Binding(), FrameSamples.Bounds(), FrameSamples.Domain));
            Assert.Equal(2, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
        }

        [Fact]
        public void Binding_TreatsExecutionIdLetterCaseAsOneExecution_AndKeepsRootAndActivationExact()
        {
            Bind();
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame("EXECUTION-1", 100)));
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Frame("execution-10", 110)));
            Assert.Equal(1, _queue.AdmissionFor(FrameSamples.Binding("root-1", "Execution-1", FrameSamples.Activation)).AdmittedThrough);
            Assert.Equal(BindAnswer.AlreadyBound, _queue.Bind(FrameSamples.Binding("root-1", "EXECUTION-1", FrameSamples.Activation), FrameSamples.Bounds(), FrameSamples.Domain));
            Assert.Equal(FrameSubscriptionStatus.Active, _queue.Reading("Execution-1").Status);

            Assert.Equal(0, _queue.AdmissionFor(FrameSamples.Binding("ROOT-1", FrameSamples.Execution, FrameSamples.Activation)).AdmittedThrough);
            Assert.Equal(0, _queue.AdmissionFor(FrameSamples.Binding("root-1", FrameSamples.Execution, "Activation-1")).AdmittedThrough);
            Assert.Equal(BindAnswer.OtherExecution, _queue.Bind(FrameSamples.Binding("root-1", FrameSamples.Execution, "Activation-1"), FrameSamples.Bounds(), FrameSamples.Domain));
            Assert.False(_queue.BeginClosing(FrameSamples.Binding("root-1", FrameSamples.Execution, "Activation-1"), FrameSamples.Point(1000)));
            Assert.True(_queue.BeginSubscription(), "a refused latch must leave admission open");
            Assert.True(_queue.EndSubscription());

            Assert.True(_queue.BeginClosing(FrameSamples.Binding("root-1", "EXECUTION-1", FrameSamples.Activation), FrameSamples.Point(1000)));
            Assert.False(_queue.BeginSubscription());
            Assert.Equal(1, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
        }

        [Fact]
        public void TryEnqueue_RefusesWithoutLossOrMark_UntilActivated()
        {
            _queue.Activate();
            FrameBounds bounds = FrameSamples.Bounds();
            Assert.Equal(BindAnswer.Bound, _queue.Bind(FrameSamples.Binding(), bounds, FrameSamples.Domain));
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Frame(100)));
            Assert.Equal(IngressAnswer.NotStarted, _queue.TryEnqueue(FrameSamples.Degradation(FrameSamples.Reported(1, 50, 60), 100, null)));
            FrameSubscriptionReading inactive = _queue.Reading(FrameSamples.Execution);
            Assert.Equal(FrameSubscriptionStatus.NotConfigured, inactive.Status);
            Assert.Null(inactive.Bounds);
            FrameSubscriptionReading foreign = _queue.Reading("execution-2");
            Assert.Equal(FrameSubscriptionStatus.OtherExecution, foreign.Status);
            Assert.Null(foreign.Bounds);
            Assert.Equal(0, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
            Assert.Empty(_queue.Losses());
            Assert.Equal(2, _queue.Discarded);

            _queue.Activate();
            FrameSubscriptionReading active = _queue.Reading(FrameSamples.Execution);
            Assert.Equal(FrameSubscriptionStatus.Active, active.Status);
            Assert.Same(bounds, active.Bounds);
            Assert.Equal(FrameSubscriptionStatus.OtherExecution, _queue.Reading("execution-2").Status);
            Assert.Equal(IngressAnswer.Accepted, Deliver(FrameSamples.Frame(110)));
            Assert.Equal(1, Taken().Sequence);
            Assert.Equal(1, _queue.AdmissionFor(FrameSamples.Binding()).AdmittedThrough);
        }

        [Fact]
        public void FrameIngressQueue_RefusesConstructionWithoutAClock()
        {
            Assert.Throws<ArgumentNullException>(() => new FrameIngressQueue(null));
        }
    }
}
