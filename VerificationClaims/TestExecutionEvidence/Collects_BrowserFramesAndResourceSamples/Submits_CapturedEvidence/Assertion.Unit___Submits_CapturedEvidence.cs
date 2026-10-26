// ◆ Unit cases for the non-window submission members over a source-checking scripted intake and controlled time:
//   producer routing, batch identity, sampling-gap conversion, the shared bound, grants and retirement disclosure.
//   SubmitWindow/SubmitStill take the buffer's BufferedFrame/FramesRead, which only the real buffer issues, so their
//   cases run at the box level (Assertion.Box___CaptureControl) over the real buffer.
using System;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence.SubmissionValues;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    public sealed class Submits_CapturedEvidenceUnitTest
    {
        private readonly FakeTimeProvider _clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 25, 11, 0, 0, TimeSpan.Zero));
        private readonly SourceCheckingIntake _intake = new SourceCheckingIntake(3);
        private readonly EvidenceSubmissionFromRegistrationToRetirement _submission;

        public Submits_CapturedEvidenceUnitTest()
        {
            _submission = new EvidenceSubmissionFromRegistrationToRetirement(_intake, null, null, _clock);
        }

        private MonotonicCut Cut() { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        private SubmissionStatus Register(ProducerRef producer) { return _submission.Register(Grant(producer.Generation), producer, Cut(), CancellationToken.None).Status; }

        private SubmissionAnswer RecordGap(ProducerRef producer, EvidenceGap gap) { return _submission.RecordGap(Grant(3), producer, gap, Cut(), CancellationToken.None); }

        private ProducerRetirement Retire(ProducerRef producer) { return _submission.RetireProducer(Grant(producer.Generation), producer, Cut(), CancellationToken.None); }

        // [Constraint] each formed batch takes the next BatchSequence of ResourceProducer (0 first) and every attempt
        //   for it carries that sequence and its frozen samples: a lost reply's retry sends batch 1 again and answers
        //   Existing, samples queued meanwhile join batch 2, never batch 1; each attempt's cut is stamped at its entry
        //   and bounded by one cadence, under the scope's grant.
        [Fact]
        public void SampleBatches_TakeTheNextSequenceUnderResourceProducer_AndRetryWithTheSameIdentity()
        {
            SubmissionScope scope = Scope(3, 100);
            _submission.Begin(scope);
            Assert.Equal(SubmissionStatus.Done, Register(Resource(3)));
            long entry = _clock.GetTimestamp();
            _submission.QueueSamples(One(Sample(1)));
            _intake.FaultNextSamples(IntakeFault.LoseReply);
            _clock.Advance(Cadence);
            _submission.QueueSamples(One(Sample(2)));
            _submission.QueueSamples(One(Sample(3)));
            _submission.QueueSamples(One(Sample(4)));

            var sent = _intake.SampleRequests;
            Assert.Equal(new long[] { 0, 1, 1, 2 }, sent.Select(r => r.BatchSequence).ToArray());
            Assert.All(sent, r => Assert.True(SourceCheckingIntake.Same(Resource(3), r.Producer), "a batch went under " + r.Producer.Source));
            Assert.All(sent, r => Assert.Same(scope.Grant, r.Grant));
            Assert.True(sent[0].Cut.EntryTimestamp == entry && sent[0].Cut.Bound == Cadence, "batch cut");
            Assert.Equal(sent[1].Samples.ToArray(), sent[2].Samples.ToArray());
            Assert.Equal(new[] { 1000L + 3, 1000L + 4 }, sent[3].Samples.Select(s => s.Observed.ReceiptTick).ToArray());
            Assert.Equal(2, _intake.StoredBatch(Resource(3), 2).Samples.Length);
        }

        // [Constraint] before ResourceProducer's registration is established (each course's and the caller's attempt
        //   answered unavailable), samples stay pending and nothing is sent; the media producer's registration
        //   authorizes nothing for the series, and an unknown resource registration neither; once it is established,
        //   the first batch is sequence 0 with every pending sample.
        [Fact]
        public void SamplesBeforeResourceRegistration_StayPending_AndTheFrameRegistrationAuthorizesNothing()
        {
            _submission.Begin(Scope(3, 100));
            Assert.Equal(SubmissionStatus.Done, Register(Frames(3)));
            _intake.FaultNextRegister(IntakeFault.Unavailable);
            _submission.QueueSamples(One(Sample(1)));
            _intake.FaultNextRegister(IntakeFault.Unavailable);
            _submission.QueueSamples(One(Sample(2)));
            _intake.FaultNextRegister(IntakeFault.Unavailable);
            Assert.Equal(SubmissionStatus.Owed, Register(Resource(3)));
            _intake.FaultNextRegister(IntakeFault.Unavailable);
            _submission.QueueSamples(One(Sample(3)));
            Assert.Empty(_intake.SampleRequests);
            Assert.Equal(SubmissionStatus.Owed, RecordGap(Resource(3), Gap("resource-gap", EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null)).Status);
            Assert.Empty(_intake.GapRequests);

            Assert.Equal(SubmissionStatus.Done, Register(Resource(3)));
            _submission.QueueSamples(One(Sample(4)));
            SamplesRequest first = Assert.Single(_intake.SampleRequests);
            Assert.Equal(0, first.BatchSequence);
            Assert.Equal(new[] { 1001L, 1002L, 1003L, 1004L }, first.Samples.Select(s => s.Observed.ReceiptTick).ToArray());
        }

        // [Constraint] a new resource producer generation, begun once both earlier producers are retired, restarts its
        //   own sequence at 0; a scope of other producers before that, or a scope whose producers are not their
        //   sources, is refused.
        [Fact]
        public void NewResourceGeneration_RestartsItsSequenceAtZero_OnlyAfterBothProducersRetired()
        {
            _submission.Begin(Scope(3, 100));
            Register(Frames(3));
            Register(Resource(3));
            _submission.QueueSamples(One(Sample(1)));
            _submission.QueueSamples(One(Sample(2)));
            Assert.Throws<ArgumentException>(() => _submission.Begin(Scope(4, 100)));
            Assert.Equal(ProducerRetirementStatus.Retired, Retire(Resource(3)).Status);
            Assert.Throws<ArgumentException>(() => _submission.Begin(Scope(4, 100)));
            Assert.Equal(ProducerRetirementStatus.Retired, Retire(Frames(3)).Status);
            Assert.Throws<ArgumentException>(() => _submission.Begin(new SubmissionScope(Frames(4), Frames(4), 100, EvidenceRequirement.Required, Grant(4), Cadence, null)));

            _intake.LiveEpoch = 4;
            _submission.Begin(Scope(4, 100));
            Assert.Equal(SubmissionStatus.Done, Register(Resource(4)));
            _submission.QueueSamples(One(Sample(3)));
            SamplesRequest last = _intake.SampleRequests.Last();
            Assert.True(last.BatchSequence == 0 && SourceCheckingIntake.Same(Resource(4), last.Producer), "generation 4 batch " + last.BatchSequence);
            Assert.NotNull(_intake.StoredBatch(Resource(3), 1));
        }

        // [Constraint] QueueSamplingGap converts a fact once into one Degraded gap of the frozen resource-series
        //   obligation under ResourceProducer, its GapId the declared one, its endpoints unchanged (unknown stays
        //   null); handing the same fact again while it is owed adds nothing, its admission sends nothing itself, and
        //   after it was recorded the same fact is sent again with the same bytes and answered Existing, adding no
        //   second record.
        [Fact]
        public void SamplingGap_ConvertsOnceToTheResourceSeriesDegradedGap_UnderResourceProducer()
        {
            _submission.Begin(Scope(3, 100));
            Register(Resource(3));
            var missed = new ResourceSamplingGap(SamplingGapCause.MissedScheduledInterval, 3, 2, Sample(1).Observed, Sample(2).Observed);
            var unread = new ResourceSamplingGap(SamplingGapCause.SampleReadUnestablished, 6, 1, null, null);
            _submission.QueueSamplingGap(missed);
            _submission.QueueSamplingGap(missed);
            _submission.QueueSamplingGap(unread);
            Assert.Empty(_intake.GapRequests);

            Assert.Equal(SubmissionStatus.Done, _submission.Flush(Grant(3), Cut(), CancellationToken.None).Status);
            Assert.Equal(2, _intake.GapRequests.Count);
            GapRequest first = _intake.GapRequests[0];
            Assert.True(SourceCheckingIntake.Same(Resource(3), first.Producer), "gap producer " + first.Producer.Source);
            Assert.Equal(SamplingGapId(Resource(3), SamplingGapCause.MissedScheduledInterval, 3), first.Gap.GapId);
            Assert.True(first.Gap.Kind == GapKind.Degraded && first.Gap.Requirement == EvidenceRequirement.Required, first.Gap.Kind + " " + first.Gap.Requirement);
            Assert.True(first.Gap.Obligation.Source == EvidenceSourceKind.ResourceSeries && first.Gap.Obligation.Requirement == EvidenceRequirement.Required && !first.Gap.Obligation.TriggerClass.HasValue, "obligation");
            Assert.Equal("MissedScheduledInterval", first.Gap.Stage);
            Assert.Same(missed.From, first.Gap.From);
            Assert.Same(missed.Finding, first.Gap.To);
            GapRequest second = _intake.GapRequests[1];
            Assert.Equal(SamplingGapId(Resource(3), SamplingGapCause.SampleReadUnestablished, 6), second.Gap.GapId);
            Assert.True(second.Gap.From == null && second.Gap.To == null, "an unknown endpoint was invented");

            _submission.QueueSamplingGap(missed);
            Assert.Equal(SubmissionStatus.Done, _submission.Flush(Grant(3), Cut(), CancellationToken.None).Status);
            Assert.Equal(3, _intake.GapRequests.Count);
            Assert.True(SourceCheckingIntake.SameGap(first.Gap, _intake.GapRequests[2].Gap), "the repeated fact changed its bytes");
        }

        // [Constraint] RecordGap's closed pairing: ResourceSeries gaps under ResourceProducer, FailureVideo and
        //   VerificationStills gaps and the four final frame-loss summaries in their exact form under FrameProducer;
        //   every other producer or form is refused with nothing sent; an exact retry of a recorded gap sends the
        //   same bytes again and is Done (Existing), and a lost reply is retried with the same GapId.
        [Fact]
        public void RecordGap_PairsEachGapWithItsProducer_AndRefusesEveryOtherForm()
        {
            _submission.Begin(Scope(3, 100));
            Register(Frames(3));
            Register(Resource(3));
            EvidenceGap still = Gap("still-gap", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null);
            EvidenceGap video = Gap("video-gap", EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            EvidenceGap series = Gap("series-gap", EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null);
            EvidenceGap loss = FrameLoss(Frames(3), FrameLossStage.Provider, FrameLossGroup.Ordinary, EvidenceRequirement.Optional);
            Assert.Equal(SubmissionStatus.Done, RecordGap(Frames(3), still).Status);
            Assert.Equal(SubmissionStatus.Done, RecordGap(Frames(3), video).Status);
            Assert.Equal(SubmissionStatus.Done, RecordGap(Resource(3), series).Status);
            Assert.Equal(SubmissionStatus.Done, RecordGap(Frames(3), loss).Status);
            Assert.Equal(new[] { EvidenceSourceKind.BrowserFrames, EvidenceSourceKind.BrowserFrames, EvidenceSourceKind.ResourceSeries, EvidenceSourceKind.BrowserFrames }, _intake.GapRequests.Select(r => r.Producer.Source).ToArray());

            Assert.Equal(SubmissionStatus.Refused, RecordGap(Frames(3), Gap("series-under-frames", EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null)).Status);
            Assert.Equal(SubmissionStatus.Refused, RecordGap(Resource(3), Gap("still-under-series", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null)).Status);
            Assert.Equal(SubmissionStatus.Refused, RecordGap(Frames(9), Gap("unbound", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null)).Status);
            Assert.Equal(SubmissionStatus.Refused, RecordGap(Frames(3), Gap("diagnostics", EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Optional, null)).Status);
            EvidenceGap arbitrary = new EvidenceGap("frames-gap", new EvidenceObligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional, null), EvidenceRequirement.Optional, GapKind.Degraded, "FrameLoss", null, null, null);
            Assert.Equal(SubmissionStatus.Refused, RecordGap(Frames(3), arbitrary).Status);
            Assert.Equal(SubmissionStatus.Refused, RecordGap(Frames(3), FrameLoss(Frames(3), FrameLossStage.Ingress, FrameLossGroup.Ordinary, EvidenceRequirement.Required)).Status);
            Assert.Equal(SubmissionStatus.Refused, RecordGap(Frames(3), FrameLoss(Frames(4), FrameLossStage.Ingress, FrameLossGroup.Ordinary, EvidenceRequirement.Optional)).Status);
            Assert.Equal(SubmissionStatus.Refused, RecordGap(Frames(3), FrameLoss(Frames(3), FrameLossStage.Provider, FrameLossGroup.Cutoff, EvidenceRequirement.Optional)).Status);
            Assert.Equal(SubmissionStatus.Refused, RecordGap(Resource(3), FrameLoss(Resource(3), FrameLossStage.Ingress, FrameLossGroup.Cutoff, EvidenceRequirement.Optional)).Status);
            Assert.Equal(4, _intake.GapRequests.Count);

            Assert.Equal(SubmissionStatus.Done, RecordGap(Frames(3), still).Status);
            Assert.Equal(SubmissionStatus.Done, RecordGap(Frames(3), loss).Status);
            Assert.Equal(6, _intake.GapRequests.Count);
            Assert.Equal(2, _intake.GapRequests.Count(r => r.Gap.GapId == still.GapId));

            EvidenceGap cutoff = FrameLoss(Frames(3), FrameLossStage.Ingress, FrameLossGroup.Cutoff, EvidenceRequirement.Optional);
            _intake.FaultNextGap(IntakeFault.LoseReply);
            Assert.Equal(SubmissionStatus.Owed, RecordGap(Frames(3), cutoff).Status);
            Assert.Equal(SubmissionStatus.Done, RecordGap(Frames(3), cutoff).Status);
            Assert.Equal(new[] { cutoff.GapId, cutoff.GapId }, _intake.GapRequests.Skip(6).Select(r => r.Gap.GapId).ToArray());
            Assert.True(_intake.IsRecorded(cutoff.GapId));
        }

        // [Constraint] the one MaxOwedRecords bound: the oldest pending samples are dropped first and disclosed at
        //   retirement as one Degraded interval from the earliest to the latest dropped sample; only the samples
        //   still held form the batch.
        [Fact]
        public void SampleOverflow_DropsTheOldestSamples_AndDisclosesThemAtRetirement()
        {
            _submission.Begin(new SubmissionScope(null, Resource(3), 2, EvidenceRequirement.Required, Grant(3), Cadence, null));
            for (int n = 1; n <= 4; n++)
            {
                _intake.FaultNextRegister(IntakeFault.Unavailable);
                _submission.QueueSamples(One(Sample(n)));
            }
            Register(Resource(3));
            _submission.QueueSamples(One(Sample(5)));
            SamplesRequest batch = Assert.Single(_intake.SampleRequests);
            Assert.Equal(new[] { 1004L, 1005L }, batch.Samples.Select(s => s.Observed.ReceiptTick).ToArray());

            Assert.Equal(3, _submission.Flush(Grant(3), Cut(), CancellationToken.None).Dropped);
            ProducerRetirement retired = Retire(Resource(3));
            Assert.True(retired.Status == ProducerRetirementStatus.Retired && retired.FinalGaps == 1, retired.Status + " " + retired.FinalGaps);
            EvidenceGap disclosed = Assert.Single(_intake.Retirements.Single().FinalGaps);
            Assert.True(disclosed.Kind == GapKind.Degraded && disclosed.Stage == "SamplesNotStored" && disclosed.Obligation.Source == EvidenceSourceKind.ResourceSeries, disclosed.Kind + " " + disclosed.Stage);
            Assert.Equal(1001L, disclosed.From.ReceiptTick);
            Assert.Equal(1003L, disclosed.To.ReceiptTick);
            Assert.Equal("samples 3", disclosed.Diagnostics);
        }

        // [Constraint] the bound is shared by both producers and keeps Required before Optional: a Required sampling
        //   gap evicts an Optional media gap, an Optional gap arriving at a full Required bound is dropped itself, and
        //   each producer discloses its own drops at its own retirement, counted per obligation and requirement.
        [Fact]
        public void SharedBound_KeepsRequiredBeforeOptional_AndEachProducerDisclosesItsOwnDrops()
        {
            _submission.Begin(Scope(3, 1));
            EvidenceGap optional = Gap("still-1", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null);
            Assert.Equal(SubmissionStatus.Owed, RecordGap(Frames(3), optional).Status);
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SelfUnestablished, 2, 1, null, null));
            SubmissionAnswer dropped = RecordGap(Frames(3), Gap("still-2", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null));
            Assert.True(dropped.Pending == 1 && dropped.Dropped == 2, dropped.Pending + " pending, " + dropped.Dropped + " dropped");

            Retire(Frames(3));
            Retire(Resource(3));
            RetireProducerRequest frames = _intake.Retirements[0], resource = _intake.Retirements[1];
            Assert.True(SourceCheckingIntake.Same(Frames(3), frames.Producer) && SourceCheckingIntake.Same(Resource(3), resource.Producer), "retirement order");
            EvidenceGap disclosure = Assert.Single(frames.FinalGaps);
            string key = "VerificationStills||Optional";
            string expected = ValueDigest.Of(System.Collections.Immutable.ImmutableArray.Create(Execution, "capture", "BrowserFrames", "3", "owed-records-dropped", key, "Optional"));
            Assert.Equal(expected, disclosure.GapId);
            Assert.True(disclosure.Stage == "OwedRecordsDropped" && disclosure.Diagnostics == "records 2" && disclosure.Requirement == EvidenceRequirement.Optional, disclosure.Stage + " " + disclosure.Diagnostics);
            Assert.True(disclosure.Obligation.Source == EvidenceSourceKind.VerificationStills && disclosure.From == null && disclosure.To == null, "disclosure obligation/endpoints");
            EvidenceGap kept = Assert.Single(resource.FinalGaps);
            Assert.Equal(SamplingGapId(Resource(3), SamplingGapCause.SelfUnestablished, 2), kept.GapId);
        }

        // [Constraint] Flush delivers under the grant it is given: a grant of another execution is refused with
        //   nothing sent, a stale one ends at its first answer, and the live one registers each owed producer and
        //   delivers the owed gap with that same grant.
        [Fact]
        public void Flush_DeliversUnderTheActualGrant_AndRefusesAForeignOrStaleOne()
        {
            _submission.Begin(Scope(3, 100));
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.MissedScheduledInterval, 1, 1, null, null));
            Assert.Equal(SubmissionStatus.Refused, _submission.Flush(Grant("execution-8", 3), Cut(), CancellationToken.None).Status);
            Assert.Empty(_intake.Registrations);

            _intake.LiveEpoch = 4;
            Assert.Equal(SubmissionStatus.StaleAuthority, _submission.Flush(Grant(3), Cut(), CancellationToken.None).Status);
            Assert.Single(_intake.Registrations);
            Assert.Empty(_intake.GapRequests);

            WriterGrant live = Grant(4);
            Assert.Equal(SubmissionStatus.Done, _submission.Flush(live, Cut(), CancellationToken.None).Status);
            Assert.Equal(3, _intake.Registrations.Count);
            Assert.All(_intake.Registrations.Skip(1), r => Assert.Same(live, r.Grant));
            Assert.Same(live, Assert.Single(_intake.GapRequests).Grant);
        }

        // [Constraint] RetireProducer fences only the producer it names: with no registration ever established it
        //   still sends the unflushed sampling gap (same GapId) and the never-stored samples as final gaps; a lost
        //   reply is retried with the same final gaps and answers Existing, a later call sends nothing more; the other
        //   producer stays unretired until its own call, and a producer that is not Begin-bound is refused.
        [Fact]
        public void RetireProducer_DisclosesUnflushedGapsAndSamples_PerProducer_WithStableRetryIdentity()
        {
            _submission.Begin(Scope(3, 100));
            _intake.FaultNextRegister(IntakeFault.Unavailable);
            Assert.Equal(SubmissionStatus.Owed, Register(Resource(3)));
            for (int i = 0; i < 4; i++) _intake.FaultNextRegister(IntakeFault.Unavailable);
            _submission.QueueSamples(One(Sample(1)));
            _submission.QueueSamples(One(Sample(2)));
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SampleReadUnestablished, 2, 1, Sample(2).Observed, null));
            EvidenceGap still = Gap("still-gap", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null);
            Assert.Equal(SubmissionStatus.Owed, RecordGap(Frames(3), still).Status);

            _intake.FaultNextRetire(IntakeFault.LoseReply);
            ProducerRetirement lost = Retire(Resource(3));
            Assert.True(lost.Status == ProducerRetirementStatus.Uncertain && lost.FinalGaps == 2, lost.Status + " " + lost.FinalGaps);
            RetireProducerRequest first = _intake.Retirements[0];
            Assert.Equal(SamplingGapId(Resource(3), SamplingGapCause.SampleReadUnestablished, 2), first.FinalGaps[0].GapId);
            Assert.True(first.FinalGaps[1].Stage == "SamplesNotStored" && first.FinalGaps[1].From.ReceiptTick == 1001 && first.FinalGaps[1].To.ReceiptTick == 1002, "samples disclosure");
            Assert.False(_intake.IsRetired(Frames(3)));

            Assert.Equal(ProducerRetirementStatus.Existing, Retire(Resource(3)).Status);
            Assert.Equal(first.FinalGaps.ToArray(), _intake.Retirements[1].FinalGaps.ToArray());
            Assert.Equal(ProducerRetirementStatus.Existing, Retire(Resource(3)).Status);
            Assert.Equal(2, _intake.Retirements.Count);
            Assert.Empty(_intake.SampleRequests);

            Assert.Equal(ProducerRetirementStatus.Refused, Retire(Frames(9)).Status);
            Assert.Equal(ProducerRetirementStatus.Retired, Retire(Frames(3)).Status);
            Assert.Equal(new[] { still }, _intake.Retirements[2].FinalGaps.ToArray());
        }

        // [Constraint] the converted sampling gap takes the scope's frozen series requirement, here Optional, for
        //   both its requirement and its obligation's; never a hard-coded Required.
        [Fact]
        public void SamplingGap_TakesTheScopesSeriesRequirement_WhenItIsOptional()
        {
            _submission.Begin(Scope(3, 100, EvidenceRequirement.Optional));
            Register(Resource(3));
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SelfUnestablished, 4, 1, null, null));
            _submission.Flush(Grant(3), Cut(), CancellationToken.None);

            EvidenceGap gap = Assert.Single(_intake.GapRequests).Gap;
            Assert.True(gap.Requirement == EvidenceRequirement.Optional && gap.Obligation.Requirement == EvidenceRequirement.Optional, gap.Requirement + " / " + gap.Obligation.Requirement);
            Assert.Equal(EvidenceSourceKind.ResourceSeries, gap.Obligation.Source);
            Assert.Equal(SamplingGapId(Resource(3), SamplingGapCause.SelfUnestablished, 4), gap.GapId);
        }

        // [Constraint] all four final frame-loss groups are recognized under FrameProducer (Provider/Ordinary,
        //   Ingress/Ordinary, Ingress/Cutoff, TemporaryStorage/Ordinary); the same canonical id with another kind or
        //   with a trigger class on its obligation is refused with nothing sent.
        [Fact]
        public void FrameLossSummaries_AllFourGroupsAreRecognized_AndAnyOtherShapeIsRefused()
        {
            _submission.Begin(Scope(3, 100));
            Register(Frames(3));
            EvidenceGap[] groups =
            {
                FrameLoss(Frames(3), FrameLossStage.Provider, FrameLossGroup.Ordinary, EvidenceRequirement.Optional),
                FrameLoss(Frames(3), FrameLossStage.Ingress, FrameLossGroup.Ordinary, EvidenceRequirement.Optional),
                FrameLoss(Frames(3), FrameLossStage.Ingress, FrameLossGroup.Cutoff, EvidenceRequirement.Optional),
                FrameLoss(Frames(3), FrameLossStage.TemporaryStorage, FrameLossGroup.Ordinary, EvidenceRequirement.Optional),
            };
            foreach (EvidenceGap group in groups) Assert.Equal(SubmissionStatus.Done, RecordGap(Frames(3), group).Status);
            Assert.Equal(groups.Select(g => g.GapId).ToArray(), _intake.GapRequests.Select(r => r.Gap.GapId).ToArray());

            EvidenceGap storage = FrameLoss(Frames(3), FrameLossStage.TemporaryStorage, FrameLossGroup.Ordinary, EvidenceRequirement.Optional);
            var wrongKind = new EvidenceGap(storage.GapId, storage.Obligation, EvidenceRequirement.Optional, GapKind.CaptureMissing, storage.Stage, null, null, storage.Diagnostics);
            var classed = new EvidenceGap(storage.GapId, new EvidenceObligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional, TriggerClass.BlockingFailure), EvidenceRequirement.Optional, GapKind.Degraded, storage.Stage, null, null, storage.Diagnostics);
            Assert.Equal(SubmissionStatus.Refused, RecordGap(Frames(3), wrongKind).Status);
            Assert.Equal(SubmissionStatus.Refused, RecordGap(Frames(3), classed).Status);
            Assert.Equal(4, _intake.GapRequests.Count);
        }

        // [Constraint] once a producer's first RetireProducer fixed its final gaps (answered Uncertain here, so it is
        //   closed but not retired), a new RecordGap for it is Refused with nothing sent or kept, never Owed.
        [Fact]
        public void RecordGap_AfterItsProducerClosedForRetirement_IsRefusedWithNothingKept()
        {
            _submission.Begin(Scope(3, 100));
            Register(Frames(3));
            _intake.FaultNextRetire(IntakeFault.LoseReply);
            Assert.Equal(ProducerRetirementStatus.Uncertain, Retire(Frames(3)).Status);

            SubmissionAnswer late = RecordGap(Frames(3), Gap("late-still", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null));
            Assert.True(late.Status == SubmissionStatus.Refused && late.Pending == 0, late.Status + " pending " + late.Pending);
            Assert.Empty(_intake.GapRequests);
            Assert.Equal(ProducerRetirementStatus.Existing, Retire(Frames(3)).Status);
            Assert.Empty(_intake.Retirements[1].FinalGaps);
        }

        // [Constraint] a definitive refusal of one producer's registration holds only that producer's records: the
        //   series registers and flows, while the media gap stays owed and unsent.
        [Fact]
        public void RefusedFrameRegistration_HoldsOnlyItsOwnRecords_WhileTheSeriesFlows()
        {
            _submission.Begin(Scope(3, 100));
            _intake.FaultNextRegister(IntakeFault.Refuse);
            Assert.Equal(SubmissionStatus.Refused, Register(Frames(3)));
            Assert.Equal(SubmissionStatus.Done, Register(Resource(3)));
            _submission.QueueSamples(One(Sample(1)));
            Assert.Equal(SubmissionStatus.Owed, RecordGap(Frames(3), Gap("still-gap", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null)).Status);

            Assert.Equal(0, Assert.Single(_intake.SampleRequests).BatchSequence);
            Assert.Empty(_intake.GapRequests);
        }

        // [Constraint] an intake exception on the sampling thread's attempt propagates out of QueueSamples and leaves
        //   the batch owed with its identity: the next call resends sequence 0 with the same samples first.
        [Fact]
        public void IntakeFaultOnABatch_Propagates_AndTheNextCallResendsTheSameBatch()
        {
            _submission.Begin(Scope(3, 100));
            Register(Resource(3));
            _intake.ThrowNextSamples();
            Assert.Throws<InvalidOperationException>(() => _submission.QueueSamples(One(Sample(1))));
            _submission.QueueSamples(One(Sample(2)));
            _submission.QueueSamples(One(Sample(3)));

            var sent = _intake.SampleRequests;
            Assert.Equal(new long[] { 0, 0, 1 }, sent.Select(r => r.BatchSequence).ToArray());
            Assert.Equal(sent[0].Samples.ToArray(), sent[1].Samples.ToArray());
            Assert.Equal(new[] { 1002L, 1003L }, sent[2].Samples.Select(s => s.Observed.ReceiptTick).ToArray());
        }

        // [Constraint] the sampling thread's batch still in flight while the lifecycle thread runs Flush and then
        //   RetireProducer: Flush makes no second attempt for it (one in flight), retirement closes it as
        //   DeliveryUnconfirmed, and its late answer changes neither the fixed final gaps nor their retry.
        [Fact]
        public void BatchInFlightOnTheSamplingThread_IsNotResentByFlush_AndRetiresAsDeliveryUnconfirmed()
        {
            _submission.Begin(Scope(3, 100));
            Register(Frames(3));
            Register(Resource(3));
            _intake.HoldNextSamples();
            Exception sampling = null;
            var thread = new Thread(() => { try { _submission.QueueSamples(One(Sample(1))); } catch (Exception e) { sampling = e; } }) { IsBackground = true };
            thread.Start();
            Assert.True(_intake.AwaitSamplesHeld(), "the sampling thread's batch never reached intake");

            Assert.Equal(SubmissionStatus.Owed, _submission.Flush(Grant(3), Cut(), CancellationToken.None).Status);
            Assert.Single(_intake.SampleRequests);
            Assert.Equal(ProducerRetirementStatus.Retired, Retire(Resource(3)).Status);
            _intake.ReleaseSamples();
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "the sampling thread never returned");
            Assert.Null(sampling);

            EvidenceGap unconfirmed = Assert.Single(_intake.Retirements.Single().FinalGaps);
            Assert.True(unconfirmed.Kind == GapKind.DeliveryUnconfirmed && unconfirmed.From.ReceiptTick == 1001, unconfirmed.Kind + " " + unconfirmed.Stage);
            _submission.QueueSamples(One(Sample(2)));
            Assert.Single(_intake.SampleRequests);
            Assert.Equal(ProducerRetirementStatus.Existing, Retire(Resource(3)).Status);
            Assert.Single(_intake.Retirements);
        }

        // [Constraint] at the smallest bound (1), healthy storage and a missing-Self fact every tick: each tick's
        //   QueueSamples first delivers the earlier fact in-run, so every machine sample is still stored, every fact
        //   recorded, nothing dropped, and Flush delivers the last fact.
        [Fact]
        public void PersistentSelfFacts_AtBoundOne_NeverStarveTheStoredSeries()
        {
            _submission.Begin(Scope(3, 1));
            Register(Resource(3));
            for (int k = 0; k < 5; k++)
            {
                _submission.QueueSamples(One(Sample(k)));
                _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SelfUnestablished, k, 1, k == 0 ? null : Sample(k - 1).Observed, Sample(k).Observed));
            }
            Assert.Equal(new long[] { 0, 1, 2, 3, 4 }, _intake.SampleRequests.Select(r => r.BatchSequence).ToArray());
            Assert.Equal(4, _intake.GapRequests.Count);
            SubmissionAnswer flushed = _submission.Flush(Grant(3), Cut(), CancellationToken.None);
            Assert.True(flushed.Status == SubmissionStatus.Done && flushed.Dropped == 0 && flushed.Pending == 0, flushed.Status + " dropped " + flushed.Dropped);
            Assert.Equal(Enumerable.Range(0, 5).Select(k => SamplingGapId(Resource(3), SamplingGapCause.SelfUnestablished, k)).ToArray(), _intake.GapRequests.Select(r => r.Gap.GapId).ToArray());
            Assert.All(Enumerable.Range(0, 5), k => Assert.NotNull(_intake.StoredBatch(Resource(3), k)));
        }

        // [Constraint] never-attempted facts coalesce only when contiguous and of the same cause: Self 3 and Self 4
        //   become one fact (FirstDue 3, DueCount 2, first From, newest Finding, the same GapId); a changed cause, a
        //   Self fact after it, and a Self fact after a healthy due time each stay their own fact.
        [Fact]
        public void NeverAttemptedFacts_CoalesceOnlyWhenContiguousAndOfTheSameCause()
        {
            _submission.Begin(Scope(3, 100));
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SelfUnestablished, 3, 1, Sample(2).Observed, Sample(3).Observed));
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SelfUnestablished, 4, 1, Sample(3).Observed, Sample(4).Observed));
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.MissedScheduledInterval, 5, 1, Sample(4).Observed, Sample(6).Observed));
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SelfUnestablished, 6, 1, Sample(4).Observed, Sample(6).Observed));
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SelfUnestablished, 8, 1, Sample(7).Observed, Sample(8).Observed));
            Register(Resource(3));
            Assert.Equal(SubmissionStatus.Done, _submission.Flush(Grant(3), Cut(), CancellationToken.None).Status);

            var gaps = _intake.GapRequests.Select(r => r.Gap).ToArray();
            Assert.Equal(new[]
            {
                SamplingGapId(Resource(3), SamplingGapCause.SelfUnestablished, 3),
                SamplingGapId(Resource(3), SamplingGapCause.MissedScheduledInterval, 5),
                SamplingGapId(Resource(3), SamplingGapCause.SelfUnestablished, 6),
                SamplingGapId(Resource(3), SamplingGapCause.SelfUnestablished, 8),
            }, gaps.Select(g => g.GapId).ToArray());
            Assert.True(gaps[0].From.ReceiptTick == 1002 && gaps[0].To.ReceiptTick == 1004 && gaps[0].Diagnostics == "due 3 count 2", "merged " + gaps[0].Diagnostics);
            Assert.Equal("due 6 count 1", gaps[2].Diagnostics);
        }

        // [Constraint] a fact whose in-run attempt lost its reply is frozen: the continuing interval becomes a new
        //   fact, and the next course retries the first one with exactly the bytes it sent before (answered Existing).
        [Fact]
        public void AttemptedFact_IsFrozen_AndItsRetrySendsTheSameBytes()
        {
            _submission.Begin(Scope(3, 100));
            Register(Resource(3));
            _submission.QueueSamples(One(Sample(0)));
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SelfUnestablished, 0, 1, null, Sample(0).Observed));
            _intake.FaultNextGap(IntakeFault.LoseReply);
            _submission.QueueSamples(One(Sample(1)));
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SelfUnestablished, 1, 1, Sample(0).Observed, Sample(1).Observed));
            _submission.QueueSamples(One(Sample(2)));

            var sent = _intake.GapRequests;
            Assert.Equal(3, sent.Count);
            Assert.True(SourceCheckingIntake.SameGap(sent[0].Gap, sent[1].Gap) && sent[1].Gap.Diagnostics == "due 0 count 1", "the retried fact changed: " + sent[1].Gap.Diagnostics);
            Assert.Equal(SamplingGapId(Resource(3), SamplingGapCause.SelfUnestablished, 1), sent[2].Gap.GapId);
            Assert.Equal(3, _intake.SampleRequests.Count);
        }

        // [Constraint] an intake exception during the in-run gap attempt propagates, yet that call's sample is still
        //   admitted (owed, never silently lost), and the next call retries the frozen gap and sends the sample.
        [Fact]
        public void IntakeFaultOnAnInRunGap_KeepsTheSample_AndTheNextCallRetriesBoth()
        {
            _submission.Begin(Scope(3, 100));
            Register(Resource(3));
            _submission.QueueSamples(One(Sample(0)));
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SelfUnestablished, 0, 1, null, Sample(0).Observed));
            _intake.ThrowNextGap();
            Assert.Throws<InvalidOperationException>(() => _submission.QueueSamples(One(Sample(1))));
            Assert.Single(_intake.SampleRequests);
            _submission.QueueSamples(One(Sample(2)));

            Assert.Equal(2, _intake.GapRequests.Count);
            Assert.True(SourceCheckingIntake.SameGap(_intake.GapRequests[0].Gap, _intake.GapRequests[1].Gap), "the retried gap changed");
            SamplesRequest batch = _intake.SampleRequests.Last();
            Assert.Equal(new[] { 1001L, 1002L }, batch.Samples.Select(s => s.Observed.ReceiptTick).ToArray());
        }

        // [Constraint] a gap whose attempt began is never evicted: while an Optional series gap is being sent, a
        //   Required media gap arriving at a full bound of 1 is itself dropped and disclosed, and the series gap,
        //   then stored, is neither disclosed as dropped nor sent again.
        [Fact]
        public void GapUnderAttempt_IsNeverEvicted_SoItsDropDisclosureStaysExact()
        {
            _submission.Begin(Scope(3, 1, EvidenceRequirement.Optional));
            Register(Resource(3));
            _intake.FaultNextRegister(IntakeFault.Unavailable);
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SelfUnestablished, 0, 1, null, null));
            EvidenceGap video = Gap("video-gap", EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            SubmissionAnswer during = null;
            _intake.ActOnNextGap(() => during = RecordGap(Frames(3), video));
            _submission.QueueSamples(One(Sample(1)));

            Assert.True(during.Status == SubmissionStatus.Owed && during.Dropped == 1, during.Status + " dropped " + during.Dropped);
            Assert.Equal(SamplingGapId(Resource(3), SamplingGapCause.SelfUnestablished, 0), Assert.Single(_intake.GapRequests).Gap.GapId);
            Retire(Resource(3));
            Retire(Frames(3));
            Assert.Empty(_intake.Retirements[0].FinalGaps);
            EvidenceGap disclosed = Assert.Single(_intake.Retirements[1].FinalGaps);
            Assert.True(disclosed.Stage == "OwedRecordsDropped" && disclosed.Obligation.Source == EvidenceSourceKind.FailureVideo && disclosed.Diagnostics == "records 1", disclosed.Stage + " " + disclosed.Diagnostics);
        }

        // [Constraint] an owed gap whose Flush attempt loses its reply after retirement closed its producer still
        //   travels in that producer's fixed final gaps, so Flush answers Owed for it, never Refused.
        [Fact]
        public void OwedGapLostAfterRetirementClosed_StaysAFinalGap_AndFlushAnswersOwed()
        {
            _submission.Begin(Scope(3, 100));
            Register(Frames(3));
            EvidenceGap still = Gap("still-gap", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null);
            _intake.FaultNextGap(IntakeFault.LoseReply);
            Assert.Equal(SubmissionStatus.Owed, RecordGap(Frames(3), still).Status);
            _intake.FaultNextGap(IntakeFault.Unavailable);
            ProducerRetirement retired = null;
            _intake.ActOnNextGap(() => retired = Retire(Frames(3)));
            SubmissionAnswer flushed = _submission.Flush(Grant(3), Cut(), CancellationToken.None);

            Assert.Equal(SubmissionStatus.Owed, flushed.Status);
            Assert.Equal(ProducerRetirementStatus.Retired, retired.Status);
            Assert.Equal(new[] { still.GapId }, _intake.Retirements.Single().FinalGaps.Select(g => g.GapId).ToArray());
        }

        // [Constraint] one cut per QueueSamples course: the in-run gap attempts carry that course's cut (stamped at its
        //   entry, bounded by one cadence), the same one as the batch attempt; once it lapses inside the course no
        //   further gap or batch is attempted, and the next course carries them under its own cut.
        [Fact]
        public void InRunCourse_UsesOneCadenceCut_AndStopsAttemptingOnceItLapses()
        {
            _submission.Begin(Scope(3, 100));
            Register(Resource(3));
            _submission.QueueSamples(One(Sample(0)));
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SelfUnestablished, 0, 1, null, Sample(0).Observed));
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SampleReadUnestablished, 1, 1, Sample(0).Observed, null));
            long firstCourse = _clock.GetTimestamp();
            _intake.ActOnNextGap(() => _clock.Advance(TimeSpan.FromSeconds(2)));
            _submission.QueueSamples(One(Sample(1)));

            GapRequest attempted = Assert.Single(_intake.GapRequests);
            Assert.True(attempted.Cut.EntryTimestamp == firstCourse && attempted.Cut.Bound == Cadence, "gap cut");
            Assert.Single(_intake.SampleRequests);

            long secondCourse = _clock.GetTimestamp();
            _submission.QueueSamples(One(Sample(2)));
            Assert.Equal(2, _intake.GapRequests.Count);
            Assert.Equal(SamplingGapId(Resource(3), SamplingGapCause.SampleReadUnestablished, 1), _intake.GapRequests[1].Gap.GapId);
            Assert.True(_intake.GapRequests[1].Cut.EntryTimestamp == secondCourse && _intake.SampleRequests[1].Cut.EntryTimestamp == secondCourse, "course cut");
            Assert.Equal(new[] { 1001L, 1002L }, _intake.SampleRequests[1].Samples.Select(s => s.Observed.ReceiptTick).ToArray());
        }

        // [Constraint] at bound 1 a ResourceProducer registration whose first reply was unavailable is retried by the
        //   next course before the batch, so samples resume once storage answers; a FrameProducer registration that
        //   keeps failing holds none of that progress and is retried again by the following course.
        [Fact]
        public void OwedRegistrations_AreRetriedInRun_AndOneProducersFailureHoldsNotTheOther()
        {
            _submission.Begin(Scope(3, 1));
            _intake.FaultNextRegister(IntakeFault.Unavailable);
            Assert.Equal(SubmissionStatus.Owed, Register(Resource(3)));
            _intake.FaultNextRegister(IntakeFault.None);
            _intake.FaultNextRegister(IntakeFault.Unavailable);
            _submission.QueueSamples(One(Sample(0)));

            Assert.Equal(0, Assert.Single(_intake.SampleRequests).BatchSequence);
            Assert.Equal(new[] { EvidenceSourceKind.ResourceSeries, EvidenceSourceKind.ResourceSeries, EvidenceSourceKind.BrowserFrames }, _intake.Registrations.Select(r => r.Producer.Source).ToArray());
            _submission.QueueSamples(One(Sample(1)));
            Assert.Equal(4, _intake.Registrations.Count);
            Assert.Equal(EvidenceSourceKind.BrowserFrames, _intake.Registrations[3].Producer.Source);
            Assert.Equal(2, _intake.SampleRequests.Count);
        }

        // [Constraint] at bound 1 one lost reply on a media gap no longer holds the series until Flush: the next
        //   course retries the frozen media gap (Existing), which frees the slot for that tick's sample.
        [Fact]
        public void OwedMediaGap_AtBoundOne_IsRetriedInRun_SoSamplesResume()
        {
            _submission.Begin(Scope(3, 1));
            Register(Frames(3));
            Register(Resource(3));
            EvidenceGap video = Gap("video-gap", EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            _intake.FaultNextGap(IntakeFault.LoseReply);
            Assert.Equal(SubmissionStatus.Owed, RecordGap(Frames(3), video).Status);
            _submission.QueueSamples(One(Sample(0)));

            Assert.Equal(new[] { video.GapId, video.GapId }, _intake.GapRequests.Select(r => r.Gap.GapId).ToArray());
            Assert.Equal(0, Assert.Single(_intake.SampleRequests).BatchSequence);
            Assert.Equal(0, _submission.Flush(Grant(3), Cut(), CancellationToken.None).Dropped);
        }

        // [Constraint] at a full bound a new record evicts the oldest eligible record of the lowest class present when
        //   that class is not above its own: a third Required media gap at bound 2 evicts the oldest one, which is
        //   disclosed as dropped, never the newcomer.
        [Fact]
        public void FullBound_EvictsTheOldestEligibleRecord_NotTheNewcomer()
        {
            _submission.Begin(Scope(3, 2));
            EvidenceGap first = Gap("video-1", EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            EvidenceGap second = Gap("video-2", EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            EvidenceGap third = Gap("video-3", EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            RecordGap(Frames(3), first);
            RecordGap(Frames(3), second);
            Assert.Equal(1, RecordGap(Frames(3), third).Dropped);

            Retire(Frames(3));
            var finals = _intake.Retirements.Single().FinalGaps;
            Assert.Equal(new[] { "video-2", "video-3" }, finals.Take(2).Select(g => g.GapId).ToArray());
            Assert.True(finals.Length == 3 && finals[2].Stage == "OwedRecordsDropped" && finals[2].Diagnostics == "records 1", "dropped disclosure");
        }

        // [Constraint] after closure an identity the producer already owes answers Owed (it travels in the fixed final
        //   gaps) and a new one is Refused, neither sent; after an established retirement a RecordGap is only checked
        //   against the inventory: the recorded identity converges as Done, a new one is refused there.
        [Fact]
        public void RecordGapAfterClosureAndRetirement_ConvergesKnownIdentities_AndRefusesNewOnes()
        {
            _submission.Begin(Scope(3, 100));
            Register(Frames(3));
            EvidenceGap owed = Gap("owed-still", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null);
            _intake.FaultNextGap(IntakeFault.LoseReply);
            RecordGap(Frames(3), owed);
            _intake.FaultNextRetire(IntakeFault.LoseReply);
            Retire(Frames(3));
            Assert.Equal(SubmissionStatus.Owed, RecordGap(Frames(3), owed).Status);
            Assert.Equal(SubmissionStatus.Refused, RecordGap(Frames(3), Gap("new-still", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null)).Status);
            Assert.Single(_intake.GapRequests);

            Assert.Equal(ProducerRetirementStatus.Existing, Retire(Frames(3)).Status);
            Assert.Equal(SubmissionStatus.Done, RecordGap(Frames(3), owed).Status);
            Assert.Equal(SubmissionStatus.Refused, RecordGap(Frames(3), Gap("late-still", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null)).Status);
            Assert.Equal(3, _intake.GapRequests.Count);
        }

        // [Constraint] an owed record settled by another attempt after Flush took its snapshot is not sent again: Flush
        //   sends only what its atomic claim returns, never its stale snapshot.
        [Fact]
        public void OwedRecordSettledElsewhere_IsNotSentAgainFromAStaleSnapshot()
        {
            _submission.Begin(Scope(3, 100));
            Register(Resource(3));
            EvidenceGap first = Gap("still-1", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null);
            EvidenceGap second = Gap("still-2", EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null);
            Assert.Equal(SubmissionStatus.Owed, RecordGap(Frames(3), first).Status);
            Assert.Equal(SubmissionStatus.Owed, RecordGap(Frames(3), second).Status);
            Register(Frames(3));
            _intake.ActOnNextGap(() => RecordGap(Frames(3), second));
            Assert.Equal(SubmissionStatus.Done, _submission.Flush(Grant(3), Cut(), CancellationToken.None).Status);

            Assert.Equal(new[] { "still-2", "still-1" }, _intake.GapRequests.Select(r => r.Gap.GapId).ToArray());
        }

        // [Constraint] a definitively refused batch becomes the Degraded interval of its samples; a batch still
        //   unknown after Flush's one last same-identity attempt becomes DeliveryUnconfirmed (its samples may exist);
        //   both travel as ResourceProducer's final gaps.
        [Fact]
        public void Flush_TurnsAStillUnknownBatchIntoDeliveryUnconfirmed_AndARefusedOneIntoDegraded()
        {
            _submission.Begin(Scope(3, 100));
            Register(Resource(3));
            _intake.FaultNextSamples(IntakeFault.Refuse);
            _submission.QueueSamples(One(Sample(1)));
            _intake.FaultNextSamples(IntakeFault.Unavailable);
            _submission.QueueSamples(One(Sample(2)));
            _intake.FaultNextSamples(IntakeFault.Unavailable);
            Assert.Equal(SubmissionStatus.Done, _submission.Flush(Grant(3), Cut(), CancellationToken.None).Status);
            Assert.Equal(new long[] { 0, 1, 1 }, _intake.SampleRequests.Select(r => r.BatchSequence).ToArray());
            Assert.Equal(_intake.SampleRequests[1].Samples.ToArray(), _intake.SampleRequests[2].Samples.ToArray());

            Retire(Resource(3));
            var finals = _intake.Retirements.Single().FinalGaps;
            Assert.Equal(2, finals.Length);
            Assert.True(finals[0].Kind == GapKind.Degraded && finals[0].From.ReceiptTick == 1001 && finals[0].To.ReceiptTick == 1001, "refused batch " + finals[0].Kind);
            Assert.True(finals[1].Kind == GapKind.DeliveryUnconfirmed && finals[1].Stage == "BatchReplyUnknown" && finals[1].From.ReceiptTick == 1002, "unknown batch " + finals[1].Kind);
        }
    }
}
