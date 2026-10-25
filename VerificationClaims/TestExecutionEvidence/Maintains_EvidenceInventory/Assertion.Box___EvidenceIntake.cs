// ◆ Box cases for EvidenceIntake through the public box factory: registration, candidate acceptance against the
//   qualification and the frozen terms, retirement, gaps, restart, lapses after each blocking step, and admission.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] Expectations come from the IEvidenceIntake Constraints, the committer's protocol Constraints and
    //   IIntakeRules.Accept. Collaborators of other boxes are scripted (controlled evidence, not the M2 Pair): the
    //   qualification echoes the request, so these cases prove what the inventory sends, checks and records, not
    //   the real decoder. Every case runs on its own owned root.
    public sealed class EvidenceIntakeBoxTest : IDisposable
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private static readonly byte[] Frame = { 0xFF, 0xD8, 1, 2, 3, 4, 5, 0xFF, 0xD9 };
        private readonly MaintainsEvidenceInventorySetup _box = new MaintainsEvidenceInventorySetup();

        public void Dispose() { _box.Dispose(); }

        private EvidenceInventoryOffer Registered()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            Assert.Equal(ProducerStatus.Registered, offer.Intake.RegisterProducer(new RegisterProducerRequest(_box.Grant, _box.Producer(), _box.Cut()), CancellationToken.None).Status);
            return offer;
        }

        private EvidenceSnapshot Read(EvidenceInventoryOffer offer)
        {
            EvidenceAnswer read = offer.Read.ReadEvidence(new ReadEvidenceRequest(_box.Binding, null, _box.Cut()), CancellationToken.None);
            Assert.Equal(EvidenceReadStatus.Found, read.Status);
            return read.Snapshot;
        }

        [Fact]
        public void AcceptCandidate_CommitsTheQualifiedFrame_AndAFreshBoxReadsTheItemAndItsExactBytes()
        {
            EvidenceInventoryOffer offer = Registered();

            AcceptAnswer accepted = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            EvidenceInventoryOffer fresh = _box.Compose();
            EvidenceSnapshot snapshot = Read(fresh);
            PayloadAnswer payload = fresh.Read.ReadPayload(new PayloadRequest(_box.Binding, accepted.Item, 0, 1000, _box.Cut()), CancellationToken.None);

            Assert.Equal(AcceptStatus.Accepted, accepted.Status);
            Assert.Equal(EvidenceRequirement.Required, accepted.Requirement);
            Assert.Equal(Frame.Length, accepted.Item.Length);
            Assert.Equal(MaintainsEvidenceInventorySetup.Sha(Frame), accepted.Item.Sha256);
            Assert.Single(snapshot.Items);
            Assert.Equal(accepted.Item.ItemId, snapshot.Items[0].Item.ItemId);
            Assert.Equal("frame-1", snapshot.Items[0].Occurrence.OccurrenceId);
            Assert.Equal(EvidenceStage.Open, snapshot.Stage);
            Assert.Equal(Completeness.Unknown, snapshot.Completeness);
            Assert.Equal(PayloadStatus.Bytes, payload.Status);
            Assert.Equal(Frame, payload.Bytes.ToArray());
            Assert.Equal(0, _box.Tail.Held);
        }

        [Fact]
        public void AcceptCandidate_AsksForTheJpegV1RuleWithTheFrozenBoundsAndTheExactBytes()
        {
            EvidenceInventoryOffer offer = Registered();

            offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            QualificationRequest asked = _box.Qualification.Last;

            Assert.Equal(RepresentationKind.Jpeg, asked.Kind);
            Assert.Equal(RepresentationRules.JpegV1Version, asked.Version);
            Assert.Equal(RepresentationRules.JpegV1RuleId, asked.RuleId);
            Assert.Equal(CandidateSourceKind.InlineBytes, asked.Source.Kind);
            Assert.Equal(Frame, asked.Source.InlineBytes.ToArray());
            Assert.Equal(Frame.Length, asked.Binding.Length);
            Assert.Equal(MaintainsEvidenceInventorySetup.Sha(Frame), asked.Binding.Sha256);
            Assert.Equal(196608, asked.Bounds.MaxBytes);
            Assert.Equal(960, asked.Bounds.MaxWidth);
            Assert.Equal(600, asked.Bounds.MaxHeight);
        }

        [Fact]
        public void AcceptCandidate_AnswersExistingForAnExactRetry_WithoutASecondPayloadOrRevision()
        {
            EvidenceInventoryOffer offer = Registered();
            AcceptAnswer first = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            long log = _box.LogLength;

            AcceptAnswer retry = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            AcceptAnswer afterRestart = _box.Compose().Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(first.Item.ItemId, retry.Item.ItemId);
            Assert.Equal(AcceptStatus.Existing, afterRestart.Status);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(1, _box.PayloadCount);
        }

        [Fact]
        public void AcceptCandidate_WritesNothing_WhenTheQualificationRefuses_AndKeepsItsReason()
        {
            EvidenceInventoryOffer offer = Registered();
            long log = _box.LogLength;
            _box.Qualification.Answer = QualificationStatus.Refused;
            _box.Qualification.Refusal = QualificationRefusal.Truncated;

            AcceptAnswer refused = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(AcceptStatus.Refused, refused.Status);
            Assert.Equal(EvidenceRefusal.QualificationRefused, refused.Refusal);
            Assert.Equal(CandidateRejection.Truncated, refused.Rejection);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(0, _box.PayloadCount);
            Assert.Empty(Read(offer).Items);
        }

        [Fact]
        public void AcceptCandidate_RefusesAQualifiedAnswerOfAnotherRuleOrLength_AndAcceptsTheExactOne()
        {
            EvidenceInventoryOffer offer = Registered();

            _box.Qualification.RuleIdOverride = RepresentationRules.Mp4V1RuleId;
            AcceptAnswer otherRule = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            _box.Qualification.RuleIdOverride = null;
            _box.Qualification.LengthDelta = 1;
            AcceptAnswer otherLength = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            _box.Qualification.LengthDelta = 0;
            AcceptAnswer exact = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(EvidenceRefusal.QualificationRefused, otherRule.Refusal);
            Assert.Equal(CandidateRejection.BindingMismatch, otherRule.Rejection);
            Assert.Equal(EvidenceRefusal.QualificationRefused, otherLength.Refusal);
            Assert.Equal(AcceptStatus.Accepted, exact.Status);
            Assert.Equal(1, _box.PayloadCount);
        }

        [Fact]
        public void AcceptCandidate_RefusesANonJpegKind_BeforeAnyReadOrQualification()
        {
            EvidenceInventoryOffer offer = Registered();

            AcceptAnswer text = offer.Intake.AcceptCandidate(_box.Candidate(Frame, kind: CandidateKind.Utf8Text), CancellationToken.None);
            AcceptAnswer video = offer.Intake.AcceptCandidate(_box.Candidate(Frame, kind: CandidateKind.Mp4), CancellationToken.None);

            Assert.Equal(EvidenceRefusal.Invalid, text.Refusal);
            Assert.Equal(EvidenceRefusal.Invalid, video.Refusal);
            Assert.Equal(0, _box.Qualification.Calls);
            Assert.Equal(0, _box.History.Reads);
        }

        [Fact]
        public void AcceptCandidate_RefusesInvalidUnqualified_WhenTheFrozenPolicyIsNotResolved()
        {
            EvidenceInventoryOffer offer = Registered();
            _box.History.Policy = new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None);

            AcceptAnswer refused = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(AcceptStatus.Refused, refused.Status);
            Assert.Equal(EvidenceRefusal.Invalid, refused.Refusal);
            Assert.Equal(0, _box.Qualification.Calls);
        }

        [Fact]
        public void AcceptCandidate_ReadsTheFrozenTermsOncePerActivation_AndAnswersUnavailableWhileNoneCanBeRead()
        {
            EvidenceInventoryOffer offer = Registered();
            _box.History.Status = ReadExecutionStatus.Unavailable;

            AcceptAnswer unreadable = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            _box.History.Status = ReadExecutionStatus.Found;
            AcceptAnswer first = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            AcceptAnswer second = offer.Intake.AcceptCandidate(_box.Candidate(Frame, "frame-2"), CancellationToken.None);

            Assert.Equal(AcceptStatus.Unavailable, unreadable.Status);
            Assert.Equal(2, _box.Qualification.Calls);
            Assert.Equal(AcceptStatus.Accepted, first.Status);
            Assert.Equal(AcceptStatus.Accepted, second.Status);
            Assert.Equal(2, _box.History.Reads);
        }

        [Fact]
        public void AcceptCandidate_AnswersExpiredAndWritesNothing_WhenTheCutLapsesRightAfterTheHistoryRead()
        {
            EvidenceInventoryOffer offer = Registered();
            long log = _box.LogLength;
            _box.History.AfterRead = () => _box.Clock.Advance(TimeSpan.FromSeconds(31));

            AcceptAnswer lapsed = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(AcceptStatus.Expired, lapsed.Status);
            Assert.Equal(0, _box.Qualification.Calls);
            Assert.Equal(log, _box.LogLength);
            _box.History.AfterRead = null;
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None).Status);
        }

        [Fact]
        public void AcceptCandidate_AnswersExpiredAndWritesNothing_WhenTheCutLapsesRightAfterTheQualification()
        {
            EvidenceInventoryOffer offer = Registered();
            long log = _box.LogLength;
            int begun = _box.Tail.Begun;
            _box.Qualification.AfterQualify = () => _box.Clock.Advance(TimeSpan.FromSeconds(31));

            AcceptAnswer lapsed = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(AcceptStatus.Expired, lapsed.Status);
            Assert.Equal(begun, _box.Tail.Begun);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(0, _box.PayloadCount);
        }

        [Fact]
        public void AcceptCandidate_LeavesOnlyAnUnreferencedPayload_WhenTheCutLapsesRightAfterThePayloadWrite()
        {
            EvidenceInventoryOffer offer = Registered();
            long log = _box.LogLength;
            int givenBack = 0;
            _box.Tail.AfterGiveBack = n => { if (++givenBack == 1) _box.Clock.Advance(TimeSpan.FromSeconds(31)); };

            AcceptAnswer lapsed = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(AcceptStatus.Expired, lapsed.Status);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(1, _box.PayloadCount);
            Assert.Empty(Read(offer).Items);
        }

        [Fact]
        public void AcceptCandidate_CommitsNoItem_WhenItsPayloadCannotBeWritten_ThoughTheRecordStillCould()
        {
            EvidenceInventoryOffer offer = Registered();
            long log = _box.LogLength;
            File.WriteAllBytes(Path.Combine(_box.Folder, "payloads"), new byte[] { 1 });

            AcceptAnswer blocked = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            GapAnswer recordStillWritable = offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), _box.Cut()), CancellationToken.None);

            Assert.Equal(AcceptStatus.Unavailable, blocked.Status);
            Assert.Null(blocked.Item);
            Assert.Equal(AcceptStatus.Accepted, recordStillWritable.Status);
            Assert.True(_box.LogLength > log);
            Assert.Empty(Read(offer).Items);
        }

        [Fact]
        public void AcceptCandidate_AnswersUncertain_WhenItsCommitPublishesAfterTheCut_AndTheRetryReadsItAsExisting()
        {
            EvidenceInventoryOffer offer = Registered();
            AcceptAnswer first = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            _box.Tail.AfterGiveBack = n => _box.Clock.Advance(TimeSpan.FromSeconds(31));
            CandidateRequest secondWindow = _box.Candidate(Frame, windowId: "w-2");

            AcceptAnswer late = offer.Intake.AcceptCandidate(secondWindow, CancellationToken.None);
            _box.Tail.AfterGiveBack = null;
            AcceptAnswer retry = offer.Intake.AcceptCandidate(_box.Candidate(Frame, windowId: "w-2"), CancellationToken.None);

            Assert.Equal(AcceptStatus.Uncertain, late.Status);
            Assert.Null(late.Item);
            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(first.Item.ItemId, retry.Item.ItemId);
            Assert.Equal(2, Read(offer).Items[0].Uses.Length);
        }

        [Fact]
        public void AWaitingWrite_AnswersExpiredWithoutNativeWork_WhenItsCutLapsesWhileAnotherWriteHoldsTheGate()
        {
            EvidenceInventoryOffer offer = Registered();
            int begun = _box.Tail.Begun;
            string head = Path.Combine(_box.Folder, "head");
            MonotonicCut holding = _box.Cut(60);
            MonotonicCut waiting = _box.Cut(5);
            using (FileOpenOplock oplock = FileOpenOplock.Open(head))
            {
                Task<GapAnswer> holder = Task.Factory.StartNew(() => offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), holding), CancellationToken.None), TaskCreationOptions.LongRunning);
                Assert.True(oplock.WaitBreak(Watchdog), "the holding write never reached the head");
                Task<GapAnswer> waiter = Task.Factory.StartNew(() => offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-2"), waiting), CancellationToken.None), TaskCreationOptions.LongRunning);
                _box.Clock.Advance(TimeSpan.FromSeconds(10));
                Assert.True(waiter.Wait(Watchdog));
                Assert.Equal(AcceptStatus.Expired, waiter.Result.Status);
                Assert.False(holder.IsCompleted);
                oplock.Close();
                Assert.True(holder.Wait(Watchdog));
                Assert.Equal(AcceptStatus.Accepted, holder.Result.Status);
            }
            Assert.Equal(begun + 1, _box.Tail.Begun);
            Assert.Single(Read(offer).Gaps);
        }

        [Fact]
        public void RetireProducer_RecordsItsFinalGapsOnce_ThenFencesNewIntake_AndAnswersARetryExisting()
        {
            EvidenceInventoryOffer offer = Registered();
            AcceptAnswer before = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            ImmutableArray<EvidenceGap> finals = ImmutableArray.Create(MaintainsEvidenceInventorySetup.Gap("final-1"));

            ProducerAnswer retired = offer.Intake.RetireProducer(new RetireProducerRequest(_box.Grant, _box.Producer(), finals, _box.Cut()), CancellationToken.None);
            ProducerAnswer retry = _box.Compose().Intake.RetireProducer(new RetireProducerRequest(_box.Grant, _box.Producer(), finals, _box.Cut()), CancellationToken.None);
            AcceptAnswer late = offer.Intake.AcceptCandidate(_box.Candidate(Frame, "frame-2"), CancellationToken.None);
            GapAnswer lateGap = offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-9"), _box.Cut()), CancellationToken.None);
            EvidenceSnapshot snapshot = Read(offer);

            Assert.Equal(AcceptStatus.Accepted, before.Status);
            Assert.Equal(ProducerStatus.Retired, retired.Status);
            Assert.Equal(1, retired.GapsRecorded);
            Assert.Equal(ProducerStatus.Existing, retry.Status);
            Assert.Equal(EvidenceRefusal.ProducerRetired, late.Refusal);
            Assert.Equal(EvidenceRefusal.ProducerRetired, lateGap.Refusal);
            Assert.Equal(ProducerStanding.Retired, snapshot.Producers[0].Standing);
            Assert.Equal(GrantPurpose.Live, snapshot.Producers[0].RetiredBy);
            Assert.Single(snapshot.Gaps);
            Assert.Single(snapshot.Items);
        }

        [Fact]
        public void RecordGap_RecordsOnce_AnswersExistingForEqualContent_AndRefusesConflictForChangedContent()
        {
            EvidenceInventoryOffer offer = Registered();

            GapAnswer first = offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), _box.Cut()), CancellationToken.None);
            GapAnswer equal = offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), _box.Cut()), CancellationToken.None);
            GapAnswer changed = offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1", "other"), _box.Cut()), CancellationToken.None);

            Assert.Equal(AcceptStatus.Accepted, first.Status);
            Assert.Equal(AcceptStatus.Existing, equal.Status);
            Assert.Equal(EvidenceRefusal.Conflict, changed.Refusal);
            Assert.Single(Read(offer).Gaps);
        }

        [Fact]
        public void AnyWrite_AnswersStaleAuthorityAndWritesNothing_ForAGrantThatIsNotCurrent_AndAcceptsTheCurrentOne()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            var relabelled = new WriterGrant(_box.Binding, "live-holder", 3, "fence-3", GrantPurpose.Recovery);

            ProducerAnswer stale = offer.Intake.RegisterProducer(new RegisterProducerRequest(relabelled, _box.Producer(), _box.Cut()), CancellationToken.None);
            ProducerAnswer current = offer.Intake.RegisterProducer(new RegisterProducerRequest(_box.Grant, _box.Producer(), _box.Cut()), CancellationToken.None);

            Assert.Equal(ProducerStatus.StaleAuthority, stale.Status);
            Assert.Equal(ProducerStatus.Registered, current.Status);
            Assert.Single(Read(offer).Producers);
        }
    }
}
