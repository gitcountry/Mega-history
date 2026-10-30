// ◆ Box cases for EvidenceIntake through the public box factory: registration, candidate acceptance against the
//   qualification and the frozen terms, retirement, gaps, restart, lapses after each blocking step, and admission.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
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

        private EvidenceReadPage Point(EvidenceInventoryOffer offer)
        { return EvidenceSelections.Point(offer.Read, _box.Binding, _box.Cut()); }

        private ImmutableArray<ItemSummary> Items(EvidenceInventoryOffer offer, InventoryReadPin pin = null)
        { return EvidenceSelections.Items(offer.Read, _box.Binding, _box.Cut(), pin); }

        private ImmutableArray<ProducerSummary> Producers(EvidenceInventoryOffer offer, InventoryReadPin pin = null)
        { return EvidenceSelections.Producers(offer.Read, _box.Binding, _box.Cut(), pin); }

        private ImmutableArray<EvidenceGap> Gaps(EvidenceInventoryOffer offer, InventoryReadPin pin = null)
        { return EvidenceSelections.Gaps(offer.Read, _box.Binding, _box.Cut(), pin); }

        private ImmutableArray<ItemUse> Uses(EvidenceInventoryOffer offer, EvidenceReference item)
        { return EvidenceSelections.Uses(offer.Read, _box.Binding, item, _box.Cut()); }

        [Fact]
        public void AcceptCandidate_CommitsTheQualifiedFrame_AndAFreshBoxReadsTheItemAndItsExactBytes()
        {
            EvidenceInventoryOffer offer = Registered();

            AcceptAnswer accepted = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            EvidenceInventoryOffer fresh = _box.Compose();
            EvidenceReadPage point = Point(fresh);
            ImmutableArray<ItemSummary> items = Items(fresh, point.Pin);
            PayloadAnswer payload = fresh.Read.ReadPayload(new PayloadRequest(_box.Binding, accepted.Item, 0, 1000, _box.Cut()), CancellationToken.None);

            Assert.Equal(AcceptStatus.Accepted, accepted.Status);
            Assert.Equal(EvidenceRequirement.Required, accepted.Requirement);
            Assert.Equal(Frame.Length, accepted.Item.Length);
            Assert.Equal(MaintainsEvidenceInventorySetup.Sha(Frame), accepted.Item.Sha256);
            Assert.Single(items);
            Assert.Equal(accepted.Item.ItemId, items[0].Item.ItemId);
            Assert.Equal("frame-1", items[0].Occurrence.OccurrenceId);
            Assert.Equal(EvidenceStage.Open, point.Summary.Stage);
            Assert.Equal(Completeness.Unknown, point.Summary.Completeness);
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
            Assert.Empty(Items(offer));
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
        public void AcceptCandidate_ReusesResidentFrozenTerms_AndAnswersUnavailableWhileNoneCanBeRead()
        {
            EvidenceInventoryOffer offer = Registered();
            _box.History.Status = ReadExecutionStatus.Unavailable;

            AcceptAnswer unreadable = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            _box.History.Status = ReadExecutionStatus.Ready;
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
            Assert.Empty(Items(offer));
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
            Assert.Empty(Items(offer));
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
            Assert.Equal(2, Uses(offer, first.Item).Length);
        }

        [Fact]
        public void AWaitingWrite_AnswersExpiredWithoutNativeWork_WhenItsCutLapsesWhileAnotherWriteHoldsTheGate()
        {
            EvidenceInventoryOffer offer = Registered();
            int begun = _box.Tail.Begun;
            string head = Path.Combine(_box.Folder, "head");
            MonotonicCut holding = _box.Cut(60);
            MonotonicCut waiting = _box.Cut(5);
            Task<GapAnswer> holder = null;
            Task<GapAnswer> waiter = null;
            Exception primary = null;
            FileOpenOplock oplock = FileOpenOplock.Open(head);
            try
            {
                holder = Task.Factory.StartNew(() => offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), holding), CancellationToken.None), TaskCreationOptions.LongRunning);
                Assert.True(oplock.WaitBreak(Watchdog), "the holding write never reached the head");
                waiter = Task.Factory.StartNew(() => offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-2"), waiting), CancellationToken.None), TaskCreationOptions.LongRunning);
                _box.Clock.Advance(TimeSpan.FromSeconds(10));
                Assert.True(waiter.Wait(Watchdog));
                Assert.Equal(AcceptStatus.Expired, waiter.Result.Status);
                Assert.False(holder.IsCompleted);
            }
            catch (Exception e) { primary = e; throw; }
            finally { HeldRelease.End(oplock, Watchdog, primary, holder, waiter); }
            Assert.Equal(AcceptStatus.Accepted, holder.Result.Status);
            Assert.Equal(begun + 1, _box.Tail.Begun);
            Assert.Single(Gaps(offer));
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
            EvidenceReadPage point = Point(offer);
            ImmutableArray<ProducerSummary> producers = Producers(offer, point.Pin);

            Assert.Equal(AcceptStatus.Accepted, before.Status);
            Assert.Equal(ProducerStatus.Retired, retired.Status);
            Assert.Equal(1, retired.GapsRecorded);
            Assert.Equal(ProducerStatus.Existing, retry.Status);
            Assert.Equal(EvidenceRefusal.ProducerRetired, late.Refusal);
            Assert.Equal(EvidenceRefusal.ProducerRetired, lateGap.Refusal);
            Assert.Equal(ProducerStanding.Retired, producers[0].Standing);
            Assert.Equal(GrantPurpose.Live, producers[0].RetiredBy);
            Assert.Single(Gaps(offer, point.Pin));
            Assert.Single(Items(offer, point.Pin));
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
            Assert.Single(Gaps(offer));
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
            Assert.Single(Producers(offer));
        }

        [Fact]
        public void AcceptCandidate_AnswersExpired_WhenARefusalAFailureOrAMismatchReturnsAfterTheCutLapsed_AndRefusedWithoutTheLapse()
        {
            EvidenceInventoryOffer offer = Registered();
            long log = _box.LogLength;
            _box.Qualification.Answer = QualificationStatus.Refused;
            _box.Qualification.Refusal = QualificationRefusal.Truncated;
            AcceptAnswer control = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            _box.Qualification.AfterQualify = () => _box.Clock.Advance(TimeSpan.FromSeconds(31));

            AcceptAnswer lapsedRefusal = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            _box.Qualification.Answer = QualificationStatus.Unavailable;
            AcceptAnswer lapsedFailure = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            _box.Qualification.Answer = QualificationStatus.Qualified;
            _box.Qualification.RuleIdOverride = RepresentationRules.Mp4V1RuleId;
            AcceptAnswer lapsedMismatch = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(AcceptStatus.Refused, control.Status);
            Assert.Equal(AcceptStatus.Expired, lapsedRefusal.Status);
            Assert.Equal(AcceptStatus.Expired, lapsedFailure.Status);
            Assert.Equal(AcceptStatus.Expired, lapsedMismatch.Status);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(0, _box.PayloadCount);
        }

        // [Constraint] the codec writes a text as a presence byte, its UTF-16 length as a little-endian int32 and its
        //   code units, so the framed text matches only that exact text.
        private static byte[] Framed(string text)
        {
            byte[] units = Encoding.Unicode.GetBytes(text);
            byte[] framed = new byte[5 + units.Length];
            framed[0] = 1;
            BitConverter.GetBytes(text.Length).CopyTo(framed, 1);
            units.CopyTo(framed, 5);
            return framed;
        }

        private static int IndexOf(byte[] hay, byte[] needle)
        {
            for (int i = 0; i + needle.Length <= hay.Length; i++)
            {
                int j = 0;
                while (j < needle.Length && hay[i + j] == needle[j]) j++;
                if (j == needle.Length) return i;
            }
            return -1;
        }

        [Fact]
        public void AcceptCandidate_PersistsTheReturnedRuleIdExactly_AsItsFramedTextInTheLog()
        {
            EvidenceInventoryOffer offer = Registered();
            byte[] before = File.ReadAllBytes(Path.Combine(_box.Folder, "log"));

            Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None).Status);
            byte[] after = File.ReadAllBytes(Path.Combine(_box.Folder, "log"));

            Assert.True(IndexOf(before, Framed(RepresentationRules.JpegV1RuleId)) < 0);
            Assert.True(IndexOf(after, Framed(RepresentationRules.JpegV1RuleId)) >= 0);
            Assert.True(IndexOf(after, Framed(RepresentationRules.JpegV1RuleId + "x")) < 0);
        }

        [Fact]
        public void AcceptCandidate_AnswersExistingForANewUseOnTheRecordedOccurrence_CommittingTheUseWithoutASecondPayload()
        {
            EvidenceInventoryOffer offer = Registered();
            AcceptAnswer first = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            long log = _box.LogLength;

            AcceptAnswer newUse = offer.Intake.AcceptCandidate(_box.Candidate(Frame, windowId: "w-2"), CancellationToken.None);

            Assert.Equal(AcceptStatus.Accepted, first.Status);
            Assert.Equal(AcceptStatus.Existing, newUse.Status);
            Assert.Equal(first.Item.ItemId, newUse.Item.ItemId);
            Assert.True(_box.LogLength > log);
            Assert.Equal(1, _box.PayloadCount);
            Assert.Equal(2, Uses(offer, first.Item).Length);
        }

        [Fact]
        public void AcceptCandidate_AnswersStaleAuthorityBeforeAnyPayload_ForAGrantThatIsNotCurrent_AndAcceptsUnderTheCurrentOne()
        {
            EvidenceInventoryOffer offer = Registered();
            long log = _box.LogLength;
            var relabelled = new WriterGrant(_box.Binding, "live-holder", 3, "fence-3", GrantPurpose.Recovery);
            CandidateRequest real = _box.Candidate(Frame);

            AcceptAnswer stale = offer.Intake.AcceptCandidate(new CandidateRequest(relabelled, real.Producer, real.Bytes, real.Kind, real.Occurrence, real.Use, real.Cut), CancellationToken.None);
            int payloadsAfterStale = _box.PayloadCount;
            long logAfterStale = _box.LogLength;
            AcceptAnswer current = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(AcceptStatus.StaleAuthority, stale.Status);
            Assert.Equal(0, payloadsAfterStale);
            Assert.Equal(log, logAfterStale);
            Assert.Equal(AcceptStatus.Accepted, current.Status);
        }

        [Fact]
        public void AcceptCandidate_AnswersStaleAuthority_WhenTheGrantIsSupersededBetweenThePayloadWriteAndTheCommit()
        {
            EvidenceInventoryOffer offer = Registered();
            long log = _box.LogLength;
            var successor = new WriterGrant(_box.Binding, "other-holder", 4, "fence-4", GrantPurpose.Live);
            int givenBack = 0;
            _box.Tail.AfterGiveBack = n => { if (++givenBack == 1) _box.Tail.Current = successor; };

            AcceptAnswer answer = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            _box.Tail.AfterGiveBack = null;

            Assert.Equal(AcceptStatus.StaleAuthority, answer.Status);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(1, _box.PayloadCount);
            Assert.Equal(0, _box.Tail.Held);
        }

        [Fact]
        public void Writes_FromTwoCompositionsAlternatingOnOneRoot_AllCommit_SoACachedRecordNeverOutlivesAnotherWritersRevision()
        {
            EvidenceInventoryOffer a = Registered();
            EvidenceInventoryOffer b = _box.Compose();

            GapAnswer first = a.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-a1"), _box.Cut()), CancellationToken.None);
            GapAnswer rival = b.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-b1"), _box.Cut()), CancellationToken.None);
            GapAnswer again = a.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-a2"), _box.Cut()), CancellationToken.None);

            Assert.Equal(AcceptStatus.Accepted, first.Status);
            Assert.Equal(AcceptStatus.Accepted, rival.Status);
            Assert.Equal(AcceptStatus.Accepted, again.Status);
            Assert.Equal(3, Gaps(a).Length);
        }

        [Fact]
        public void AcceptCandidate_AnswersUncertain_WhenAnotherWriterPublishesBetweenItsPayloadWriteAndCommit_AndTheRetrySettlesByReading()
        {
            EvidenceInventoryOffer offer = Registered();
            EvidenceInventoryOffer rival = _box.Compose();
            GapAnswer rivalGap = null;
            int givenBack = 0;
            _box.Tail.AfterGiveBack = n =>
            {
                if (++givenBack != 1) return;
                _box.Tail.AfterGiveBack = null;
                rivalGap = rival.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("rival-gap"), _box.Cut()), CancellationToken.None);
            };

            AcceptAnswer raced = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            AcceptAnswer retry = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            EvidenceReadPage point = Point(offer);

            Assert.Equal(AcceptStatus.Accepted, rivalGap.Status);
            Assert.Equal(AcceptStatus.Uncertain, raced.Status);
            Assert.Equal(AcceptStatus.Accepted, retry.Status);
            Assert.Single(Items(offer, point.Pin));
            Assert.Single(Gaps(offer, point.Pin));
        }

        [Fact]
        public void ReadEvidence_AnswersChanging_WhileThisProcessCommitActs_AndFoundOnceItEnds()
        {
            EvidenceInventoryOffer offer = Registered();
            MonotonicCut holding = _box.Cut(60);
            Task<GapAnswer> writer = null;
            Task<EvidenceAnswer> reading = null;
            bool readReturned = false;
            Exception primary = null;
            using (var committing = new ManualResetEventSlim())
            using (var release = new ManualResetEventSlim())
            {
                _box.Tail.OnBegin = begun => { committing.Set(); release.Wait(Watchdog); };
                try
                {
                    writer = Task.Factory.StartNew(() => offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), holding), CancellationToken.None), TaskCreationOptions.LongRunning);
                    Assert.True(committing.Wait(Watchdog), "the write never reached its commit");
                    reading = Task.Factory.StartNew(() => EvidenceSelections.Once(offer.Read, _box.Binding,
                        EvidenceReadSelection.ForSummary(), _box.Cut()), TaskCreationOptions.LongRunning);
                    readReturned = reading.Wait(Watchdog);
                }
                catch (Exception e) { primary = e; throw; }
                finally { _box.Tail.OnBegin = null; HeldRelease.End(release, Watchdog, primary, writer, reading); }
            }
            EvidenceAnswer after = MaintainsEvidenceInventorySetup.ReadSelection(offer.Read, _box.Binding,
                EvidenceReadSelection.ForGaps(), 1, _box.Cut());

            Assert.True(readReturned, "the read waited on the write instead of answering");
            Assert.Equal(EvidenceReadStatus.Changing, reading.Result.Status);
            Assert.Equal(AcceptStatus.Accepted, writer.Result.Status);
            Assert.Equal(EvidenceReadStatus.Ready, after.Status);
            Assert.Single(after.Page.Gaps);
        }

        [Fact]
        public void AcceptCandidate_AnswersAnExactRetryExistingFromTheDurableRecord_WhileTheQualificationIsUnavailable()
        {
            EvidenceInventoryOffer offer = Registered();
            AcceptAnswer first = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            long log = _box.LogLength;
            int qualified = _box.Qualification.Calls;
            int begun = _box.Tail.Begun;
            _box.Qualification.Answer = QualificationStatus.Unavailable;

            AcceptAnswer retry = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(AcceptStatus.Accepted, first.Status);
            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(first.Item.ItemId, retry.Item.ItemId);
            Assert.Equal(first.Item.Sha256, retry.Item.Sha256);
            Assert.Equal(first.Requirement, retry.Requirement);
            Assert.Equal(qualified, _box.Qualification.Calls);
            Assert.Equal(begun, _box.Tail.Begun);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(1, _box.PayloadCount);
        }

        [Fact]
        public void AcceptCandidate_AnswersAnExactRetryExisting_FromAFreshBoxWhoseHistoryReadAndQualificationAreUnavailable()
        {
            EvidenceInventoryOffer offer = Registered();
            AcceptAnswer first = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            long log = _box.LogLength;
            int reads = _box.History.Reads;
            int qualified = _box.Qualification.Calls;
            _box.History.Status = ReadExecutionStatus.Unavailable;
            _box.Qualification.Answer = QualificationStatus.Unavailable;

            AcceptAnswer retry = _box.Compose().Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(first.Item.ItemId, retry.Item.ItemId);
            Assert.Equal(reads, _box.History.Reads);
            Assert.Equal(qualified, _box.Qualification.Calls);
            Assert.Equal(log, _box.LogLength);
        }

        [Fact]
        public void AcceptCandidate_AnswersAnExactRetryExistingUnderASupersededGrant_AndRefusesItAnythingNew()
        {
            EvidenceInventoryOffer offer = Registered();
            AcceptAnswer first = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            long log = _box.LogLength;
            int begun = _box.Tail.Begun;
            _box.Tail.Current = new WriterGrant(_box.Binding, "other-holder", 4, "fence-4", GrantPurpose.Live);
            _box.Qualification.Answer = QualificationStatus.Unavailable;

            AcceptAnswer retry = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            int begunAfterRetry = _box.Tail.Begun;
            _box.Qualification.Answer = QualificationStatus.Qualified;
            AcceptAnswer newUse = offer.Intake.AcceptCandidate(_box.Candidate(Frame, windowId: "w-2"), CancellationToken.None);
            AcceptAnswer newItem = offer.Intake.AcceptCandidate(_box.Candidate(new byte[] { 0xFF, 0xD8, 9, 0xFF, 0xD9 }, occurrenceId: "frame-2"), CancellationToken.None);

            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(first.Item.ItemId, retry.Item.ItemId);
            Assert.Equal(begun, begunAfterRetry);
            Assert.Equal(AcceptStatus.StaleAuthority, newUse.Status);
            Assert.Equal(AcceptStatus.StaleAuthority, newItem.Status);
            Assert.Equal(log, _box.LogLength);
        }

        [Fact]
        public void AcceptCandidate_SendsANewUseNewContentOrANewOccurrenceThroughQualification_EvenBesideARecordedFrame()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None).Status);
            long log = _box.LogLength;
            _box.Qualification.Answer = QualificationStatus.Unavailable;
            int calls = _box.Qualification.Calls;
            byte[] altered = (byte[])Frame.Clone();
            altered[3] = 42;
            CandidateRequest real = _box.Candidate(Frame);
            var claimed = new CandidateRequest(real.Grant, real.Producer, ImmutableArray.Create(altered), real.Kind, real.Occurrence, real.Use, real.Cut);

            AcceptAnswer newUse = offer.Intake.AcceptCandidate(_box.Candidate(Frame, windowId: "w-2"), CancellationToken.None);
            AcceptAnswer changedBytes = offer.Intake.AcceptCandidate(claimed, CancellationToken.None);
            AcceptAnswer otherBinding = offer.Intake.AcceptCandidate(_box.Candidate(altered), CancellationToken.None);
            AcceptAnswer newOccurrence = offer.Intake.AcceptCandidate(_box.Candidate(Frame, occurrenceId: "frame-2"), CancellationToken.None);

            Assert.Equal(AcceptStatus.Unavailable, newUse.Status);
            Assert.Equal(AcceptStatus.Unavailable, changedBytes.Status);
            Assert.Equal(AcceptStatus.Unavailable, otherBinding.Status);
            Assert.Equal(AcceptStatus.Unavailable, newOccurrence.Status);
            Assert.Equal(calls + 4, _box.Qualification.Calls);
            Assert.Equal(log, _box.LogLength);
        }

        [Fact]
        public void AcceptCandidate_AnswersAnExactRetryExpired_WhenItsCutHasAlreadyLapsed()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None).Status);
            MonotonicCut cut = _box.Cut();
            _box.Clock.Advance(TimeSpan.FromSeconds(31));

            AcceptAnswer lapsed = offer.Intake.AcceptCandidate(_box.Candidate(Frame, cut: cut), CancellationToken.None);

            Assert.Equal(AcceptStatus.Expired, lapsed.Status);
        }

        [Fact]
        public void AcceptCandidate_AnswersUnavailableWithoutQualifying_WhenTheRecordCannotBeRead_AndAcceptsOnceItCan()
        {
            EvidenceInventoryOffer offer = Registered();
            int qualified = _box.Qualification.Calls;
            int reads = _box.History.Reads;
            AcceptAnswer unreadable;
            using (new FileStream(Path.Combine(_box.Folder, "head"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                unreadable = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            }
            int qualifiedWhileUnreadable = _box.Qualification.Calls;
            int readsWhileUnreadable = _box.History.Reads;
            AcceptAnswer readable = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(AcceptStatus.Unavailable, unreadable.Status);
            Assert.Equal(qualified, qualifiedWhileUnreadable);
            Assert.Equal(reads, readsWhileUnreadable);
            Assert.Equal(AcceptStatus.Accepted, readable.Status);
        }

        [Fact]
        public void AcceptCandidate_AnswersAnExactRetryCancelled_WhenTheCallerWithdrewBeforeIt_WithoutQualifying()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None).Status);
            int qualified = _box.Qualification.Calls;
            var withdrawn = new CancellationTokenSource();
            withdrawn.Cancel();

            AcceptAnswer cancelled = offer.Intake.AcceptCandidate(_box.Candidate(Frame), withdrawn.Token);
            AcceptAnswer timely = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(AcceptStatus.Cancelled, cancelled.Status);
            Assert.Null(cancelled.Item);
            Assert.Equal(qualified, _box.Qualification.Calls);
            Assert.Equal(AcceptStatus.Existing, timely.Status);
        }

        [Fact]
        public void AcceptCandidate_AnswersAnExactRetryCancelled_WhenTheCallerWithdrawsWhileItsDurableReadIsHeld()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None).Status);
            int qualified = _box.Qualification.Calls;
            var withdrawn = new CancellationTokenSource();
            MonotonicCut holding = _box.Cut(60);
            Task<AcceptAnswer> retry = null;
            Exception primary = null;
            FileOpenOplock oplock = FileOpenOplock.Open(Path.Combine(_box.Folder, "head"));
            try
            {
                retry = Task.Factory.StartNew(() => offer.Intake.AcceptCandidate(_box.Candidate(Frame, cut: holding), withdrawn.Token), TaskCreationOptions.LongRunning);
                Assert.True(oplock.WaitBreak(Watchdog), "the retry never reached the record");
                withdrawn.Cancel();
            }
            catch (Exception e) { primary = e; throw; }
            finally { HeldRelease.End(oplock, Watchdog, primary, retry); }

            Assert.Equal(AcceptStatus.Cancelled, retry.Result.Status);
            Assert.Equal(qualified, _box.Qualification.Calls);
        }

        private CandidateRequest StillRequest(string windowId)
        {
            CandidateRequest real = _box.Candidate(Frame, "still-1");
            var use = new ItemUse(ItemRole.AdmittedStill, EvidenceRequirement.Optional, new CommandReference(MaintainsEvidenceInventorySetup.ExecutionId, "adm-3", 3), windowId, null);
            return new CandidateRequest(real.Grant, real.Producer, real.Bytes, real.Kind, real.Occurrence, use, real.Cut);
        }

        [Fact]
        public void AcceptCandidate_TreatsAStillRetryNamingAWindow_AsNoExactRetry_SoTheFullPathRefusesIt()
        {
            EvidenceInventoryOffer offer = Registered();
            AcceptAnswer first = offer.Intake.AcceptCandidate(StillRequest(""), CancellationToken.None);

            AcceptAnswer empty = offer.Intake.AcceptCandidate(StillRequest(""), CancellationToken.None);
            AcceptAnswer none = offer.Intake.AcceptCandidate(StillRequest(null), CancellationToken.None);
            AcceptAnswer windowed = offer.Intake.AcceptCandidate(StillRequest("junk-1"), CancellationToken.None);

            Assert.Equal(AcceptStatus.Accepted, first.Status);
            Assert.Equal(AcceptStatus.Existing, empty.Status);
            Assert.Equal(AcceptStatus.Existing, none.Status);
            Assert.Equal(AcceptStatus.Refused, windowed.Status);
            Assert.Equal(EvidenceRefusal.Invalid, windowed.Refusal);
        }

        [Fact]
        public void AcceptCandidate_TreatsARecordQualifiedUnderAnotherRuleIdentity_AsNoExactRetry()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None).Status);
            RecordPatch.StoredRuleId(_box);
            _box.Qualification.Answer = QualificationStatus.Unavailable;
            int qualified = _box.Qualification.Calls;

            AcceptAnswer withoutQualifier = _box.Compose().Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            int qualifiedAfter = _box.Qualification.Calls;
            _box.Qualification.Answer = QualificationStatus.Qualified;
            AcceptAnswer withQualifier = _box.Compose().Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);

            Assert.Equal(AcceptStatus.Unavailable, withoutQualifier.Status);
            Assert.Equal(qualified + 1, qualifiedAfter);
            Assert.Equal(AcceptStatus.Existing, withQualifier.Status);
        }

        // [Constraint] a fresh composition over the same root with a reading-count clock and a cut stamped at 0. The
        //   literal reading counts are those of each case's own arrangement, coupled to the box's private order of
        //   checks (see ReadingCountClock). A read-only retry changes no file, so one arrangement serves both runs.
        private EvidenceInventoryOffer Counted(ReadingCountClock clock)
        {
            return EvidenceInventoryBox.Create(new EvidenceInventoryOptions(_box.Root, clock, _box.ReadLimits), _box.History, _box.Tail, _box.Qualification);
        }

        private static MonotonicCut AtZero() { return new MonotonicCut(0, TimeSpan.FromSeconds(30)); }

        [Fact]
        public void AcceptCandidate_ClassifiesTheRecordedRetryCutAtItsAnswer_ExpiredAfterReading11_ExistingAfter12()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None).Status);
            int qualified = _box.Qualification.Calls;

            AcceptAnswer lapsed = Counted(new ReadingCountClock(11)).Intake.AcceptCandidate(_box.Candidate(Frame, cut: AtZero()), CancellationToken.None);
            AcceptAnswer timely = Counted(new ReadingCountClock(12)).Intake.AcceptCandidate(_box.Candidate(Frame, cut: AtZero()), CancellationToken.None);

            Assert.Equal(AcceptStatus.Expired, lapsed.Status);
            Assert.Null(lapsed.Item);
            Assert.Equal(AcceptStatus.Existing, timely.Status);
            Assert.Equal(qualified, _box.Qualification.Calls);
        }

        [Fact]
        public void AcceptCandidate_ClassifiesAWithdrawalAtTheRecordedRetryAnswer_CancelledAtReading12_ExistingAt13()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None).Status);
            AcceptAnswer withdrawn;
            AcceptAnswer notYet;

            using (var withdrawal = new CancellationTokenSource())
            {
                withdrawn = Counted(new ReadingCountClock(long.MaxValue, 12, withdrawal)).Intake.AcceptCandidate(_box.Candidate(Frame, cut: AtZero()), withdrawal.Token);
            }
            using (var withdrawal = new CancellationTokenSource())
            {
                notYet = Counted(new ReadingCountClock(long.MaxValue, 13, withdrawal)).Intake.AcceptCandidate(_box.Candidate(Frame, cut: AtZero()), withdrawal.Token);
            }

            Assert.Equal(AcceptStatus.Cancelled, withdrawn.Status);
            Assert.Equal(AcceptStatus.Existing, notYet.Status);
        }

        [Fact]
        public void AcceptCandidate_ClassifiesTheFullPathReadOnlyExistingAtItsAnswer_ExpiredAfterReading17_ExistingAfter18()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None).Status);
            RecordPatch.StoredRuleId(_box);

            AcceptAnswer lapsed = Counted(new ReadingCountClock(17)).Intake.AcceptCandidate(_box.Candidate(Frame, cut: AtZero()), CancellationToken.None);
            AcceptAnswer timely = Counted(new ReadingCountClock(18)).Intake.AcceptCandidate(_box.Candidate(Frame, cut: AtZero()), CancellationToken.None);

            Assert.Equal(AcceptStatus.Expired, lapsed.Status);
            Assert.Equal(AcceptStatus.Existing, timely.Status);
        }

        [Fact]
        public void RecordGap_ClassifiesItsReadOnlyExistingAtItsAnswer_ExpiredAfterReading10_ExistingAfter11()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), _box.Cut()), CancellationToken.None).Status);

            GapAnswer lapsed = Counted(new ReadingCountClock(10)).Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), AtZero()), CancellationToken.None);
            GapAnswer timely = Counted(new ReadingCountClock(11)).Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), AtZero()), CancellationToken.None);

            Assert.Equal(AcceptStatus.Expired, lapsed.Status);
            Assert.Equal(AcceptStatus.Existing, timely.Status);
        }

        [Fact]
        public void RegisterProducer_ClassifiesItsReadOnlyExistingAtItsAnswer_ExpiredAfterReading8_ExistingAfter9()
        {
            Registered();

            ProducerAnswer lapsed = Counted(new ReadingCountClock(8)).Intake.RegisterProducer(new RegisterProducerRequest(_box.Grant, _box.Producer(), AtZero()), CancellationToken.None);
            ProducerAnswer timely = Counted(new ReadingCountClock(9)).Intake.RegisterProducer(new RegisterProducerRequest(_box.Grant, _box.Producer(), AtZero()), CancellationToken.None);

            Assert.Equal(ProducerStatus.Expired, lapsed.Status);
            Assert.Equal(ProducerStatus.Existing, timely.Status);
        }

        [Fact]
        public void RetireProducer_ClassifiesItsReadOnlyExistingAtItsAnswer_ExpiredAfterReading10_ExistingAfter11()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(ProducerStatus.Retired, offer.Intake.RetireProducer(new RetireProducerRequest(_box.Grant, _box.Producer(), ImmutableArray<EvidenceGap>.Empty, _box.Cut()), CancellationToken.None).Status);

            ProducerAnswer lapsed = Counted(new ReadingCountClock(10)).Intake.RetireProducer(new RetireProducerRequest(_box.Grant, _box.Producer(), ImmutableArray<EvidenceGap>.Empty, AtZero()), CancellationToken.None);
            ProducerAnswer timely = Counted(new ReadingCountClock(11)).Intake.RetireProducer(new RetireProducerRequest(_box.Grant, _box.Producer(), ImmutableArray<EvidenceGap>.Empty, AtZero()), CancellationToken.None);

            Assert.Equal(ProducerStatus.Expired, lapsed.Status);
            Assert.Equal(ProducerStatus.Existing, timely.Status);
        }

        [Fact]
        public void AHeldArrangement_EndsItsStartedWrite_AndKeepsAnInjectedFailure_WhileAnIndependentBoxProgresses()
        {
            EvidenceInventoryOffer offer = Registered();
            var injected = new InvalidOperationException("injected setup failure");
            Task<GapAnswer> held = null;
            GapAnswer independent = null;
            Exception thrown = null;

            try
            {
                Exception primary = null;
                FileOpenOplock oplock = FileOpenOplock.Open(Path.Combine(_box.Folder, "head"));
                try
                {
                    held = Task.Factory.StartNew(() => offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), _box.Cut(60)), CancellationToken.None), TaskCreationOptions.LongRunning);
                    Assert.True(oplock.WaitBreak(Watchdog), "the write never reached the head");
                    using (var other = new MaintainsEvidenceInventorySetup())
                    {
                        EvidenceInventoryOffer otherOffer = other.Compose();
                        Assert.Equal(ProducerStatus.Registered, otherOffer.Intake.RegisterProducer(new RegisterProducerRequest(other.Grant, other.Producer(), other.Cut()), CancellationToken.None).Status);
                        independent = otherOffer.Intake.RecordGap(new GapRequest(other.Grant, other.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-9"), other.Cut()), CancellationToken.None);
                    }
                    throw injected;
                }
                catch (Exception e) { primary = e; throw; }
                finally { HeldRelease.End(oplock, Watchdog, primary, held); }
            }
            catch (Exception e) { thrown = e; }

            Assert.Same(injected, thrown);
            Assert.True(held.IsCompleted);
            Assert.Equal(AcceptStatus.Accepted, held.Result.Status);
            Assert.Equal(AcceptStatus.Accepted, independent.Status);
        }

        [Fact]
        public void AHeldArrangement_ReportsIncompleteCleanupBesideTheInjectedFailure_WhenItsActivityOutlivesTheBound()
        {
            EvidenceInventoryOffer offer = Registered();
            var injected = new InvalidOperationException("injected assertion failure");
            Task<GapAnswer> held = null;
            Exception thrown = null;
            bool stillHeldAfterTheBound = false;

            FileOpenOplock logHold = FileOpenOplock.Open(Path.Combine(_box.Folder, "log"));
            Exception outer = null;
            try
            {
                try
                {
                    Exception primary = null;
                    FileOpenOplock headHold = FileOpenOplock.Open(Path.Combine(_box.Folder, "head"));
                    try
                    {
                        held = Task.Factory.StartNew(() => offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), _box.Cut(60)), CancellationToken.None), TaskCreationOptions.LongRunning);
                        Assert.True(headHold.WaitBreak(Watchdog), "the write never reached the head");
                        throw injected;
                    }
                    catch (Exception e) { primary = e; throw; }
                    finally { HeldRelease.End(headHold, TimeSpan.FromMilliseconds(300), primary, held); }
                }
                catch (Exception e) { thrown = e; }
                Assert.True(logHold.WaitBreak(Watchdog), "the released write never reached the log");
                stillHeldAfterTheBound = !held.IsCompleted;
            }
            catch (Exception e) { outer = e; throw; }
            finally { HeldRelease.End(logHold, Watchdog, outer, held); }

            var reported = Assert.IsType<AggregateException>(thrown);
            Assert.Same(injected, reported.InnerExceptions[0]);
            Assert.Contains(reported.InnerExceptions, e => e.Message.StartsWith("cleanup incomplete", StringComparison.Ordinal));
            Assert.True(stillHeldAfterTheBound);
            Assert.Equal(AcceptStatus.Accepted, held.Result.Status);
        }

        [Fact]
        public void AHeldArrangement_ReportsAFaultOfItsStartedActivity_EvenWhenTheCaseItselfDidNotFail()
        {
            EvidenceInventoryOffer offer = Registered();
            var fault = new InvalidOperationException("injected activity fault");
            Task<GapAnswer> held = null;
            Exception thrown = null;

            try
            {
                Exception primary = null;
                FileOpenOplock oplock = FileOpenOplock.Open(Path.Combine(_box.Folder, "head"));
                try
                {
                    held = Task.Factory.StartNew<GapAnswer>(() =>
                    {
                        offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), _box.Cut(60)), CancellationToken.None);
                        throw fault;
                    }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                    Assert.True(oplock.WaitBreak(Watchdog), "the write never reached the head");
                }
                catch (Exception e) { primary = e; throw; }
                finally { HeldRelease.End(oplock, Watchdog, primary, held); }
            }
            catch (Exception e) { thrown = e; }

            var reported = Assert.IsType<AggregateException>(thrown);
            var observed = Assert.IsType<AggregateException>(Assert.Single(reported.InnerExceptions));
            Assert.Same(fault, Assert.Single(observed.InnerExceptions));
            Assert.True(held.IsFaulted);
        }

        // [Constraint] the alias of this box's execution: the same id in another ASCII letter case, the same root and
        //   activation: ExecutionBinding declares ids differing only in ASCII letter case one execution. The scripted
        //   tail stands in for the authority and admits the grant it is given as current; the authority's own alias
        //   rule belongs to its owner.
        private ExecutionBinding Alias(string executionId = "EXEC-1", string activationId = "act-1") { return new ExecutionBinding(_box.Root, executionId, activationId); }

        private static WriterGrant GrantOf(ExecutionBinding binding) { return new WriterGrant(binding, "live-holder", 3, "fence-3", GrantPurpose.Live); }

        private CandidateRequest AsAlias(CandidateRequest real, WriterGrant grant, string windowId = null)
        {
            string execution = grant.Binding.ExecutionId;
            var producer = new ProducerRef(execution, real.Producer.ProducerId, real.Producer.Source, real.Producer.Generation);
            var use = new ItemUse(real.Use.Role, real.Use.Requirement, new CommandReference(execution, real.Use.Command.AdmissionId, real.Use.Command.Sequence), windowId ?? real.Use.WindowId, real.Use.TriggerClass);
            return new CandidateRequest(grant, producer, real.Bytes, real.Kind, real.Occurrence, use, real.Cut);
        }

        [Fact]
        public void AnExecutionIdAlias_ReadsTheSameRecord_AndRetriesExactlyWithoutASecondFact()
        {
            EvidenceInventoryOffer offer = Registered();
            AcceptAnswer first = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            long log = _box.LogLength;
            int qualified = _box.Qualification.Calls;
            WriterGrant alias = GrantOf(Alias());

            EvidenceInventoryOffer fresh = _box.Compose();
            EvidenceAnswer read = MaintainsEvidenceInventorySetup.ReadSelection(fresh.Read, Alias(),
                EvidenceReadSelection.ForItems(), 1, _box.Cut());
            AcceptAnswer retry = fresh.Intake.AcceptCandidate(AsAlias(_box.Candidate(Frame), alias), CancellationToken.None);
            var aliasItem = new EvidenceReference("EXEC-1", first.Item.ItemId, first.Item.InventoryRevision, first.Item.Generation, first.Item.Length, first.Item.Sha256);
            PayloadAnswer bytes = fresh.Read.ReadPayload(new PayloadRequest(Alias(), aliasItem, 0, 100, _box.Cut()), CancellationToken.None);

            Assert.Equal(EvidenceReadStatus.Ready, read.Status);
            Assert.Equal(first.Item.ItemId, read.Page.Items.Single().Item.ItemId);
            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(first.Item.ItemId, retry.Item.ItemId);
            Assert.Equal(PayloadStatus.Bytes, bytes.Status);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(qualified, _box.Qualification.Calls);
        }

        [Fact]
        public void AnExecutionIdAlias_WritesIntoTheSameRecord_WithOneProducerAndResidentFrozenTerms()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None).Status);
            int reads = _box.History.Reads;
            WriterGrant alias = GrantOf(Alias());
            _box.Tail.Current = alias;

            ProducerAnswer again = offer.Intake.RegisterProducer(new RegisterProducerRequest(alias, AsAlias(_box.Candidate(Frame), alias).Producer, _box.Cut()), CancellationToken.None);
            GapAnswer gap = offer.Intake.RecordGap(new GapRequest(alias, AsAlias(_box.Candidate(Frame), alias).Producer, MaintainsEvidenceInventorySetup.Gap("gap-a"), _box.Cut()), CancellationToken.None);
            AcceptAnswer second = offer.Intake.AcceptCandidate(AsAlias(_box.Candidate(new byte[] { 0xFF, 0xD8, 7, 0xFF, 0xD9 }, occurrenceId: "frame-2"), alias), CancellationToken.None);
            ProducerAnswer retired = offer.Intake.RetireProducer(new RetireProducerRequest(alias, AsAlias(_box.Candidate(Frame), alias).Producer, ImmutableArray<EvidenceGap>.Empty, _box.Cut()), CancellationToken.None);
            long logAfterRetirement = _box.LogLength;
            ProducerAnswer retiredAgain = _box.Compose().Intake.RetireProducer(new RetireProducerRequest(alias, AsAlias(_box.Candidate(Frame), alias).Producer, ImmutableArray<EvidenceGap>.Empty, _box.Cut()), CancellationToken.None);
            EvidenceInventoryOffer fresh = _box.Compose();
            EvidenceReadPage point = Point(fresh);
            ImmutableArray<ProducerSummary> producers = Producers(fresh, point.Pin);

            Assert.Equal(ProducerStatus.Existing, again.Status);
            Assert.Equal(ProducerStatus.Retired, retired.Status);
            Assert.Equal(ProducerStatus.Existing, retiredAgain.Status);
            Assert.Equal(logAfterRetirement, _box.LogLength);
            Assert.Equal(ProducerStanding.Retired, producers.Single().Standing);
            Assert.Equal(MaintainsEvidenceInventorySetup.ExecutionId, producers.Single().Producer.ExecutionId);
            Assert.Equal(AcceptStatus.Accepted, gap.Status);
            Assert.Equal(AcceptStatus.Accepted, second.Status);
            Assert.Equal(reads, _box.History.Reads);
            Assert.Single(producers);
            Assert.Single(Gaps(fresh, point.Pin));
            Assert.Equal(2, Items(fresh, point.Pin).Length);
        }

        [Fact]
        public void AnExecutionIdAlias_SharesTheGate_SoItsReadAnswersChangingWhileTheOriginalCommitActs()
        {
            EvidenceInventoryOffer offer = Registered();
            MonotonicCut holding = _box.Cut(60);
            Task<GapAnswer> writer = null;
            Task<EvidenceAnswer> aliasRead = null;
            bool readReturned = false;
            Exception primary = null;
            using (var committing = new ManualResetEventSlim())
            using (var release = new ManualResetEventSlim())
            {
                _box.Tail.OnBegin = begun => { committing.Set(); release.Wait(Watchdog); };
                try
                {
                    writer = Task.Factory.StartNew(() => offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), holding), CancellationToken.None), TaskCreationOptions.LongRunning);
                    Assert.True(committing.Wait(Watchdog), "the write never reached its commit");
                    aliasRead = Task.Factory.StartNew(() => EvidenceSelections.Once(offer.Read, Alias(),
                        EvidenceReadSelection.ForSummary(), _box.Cut()), TaskCreationOptions.LongRunning);
                    readReturned = aliasRead.Wait(Watchdog);
                }
                catch (Exception e) { primary = e; throw; }
                finally { _box.Tail.OnBegin = null; HeldRelease.End(release, Watchdog, primary, writer, aliasRead); }
            }

            Assert.True(readReturned, "the alias read waited on the original's commit instead of answering");
            Assert.Equal(EvidenceReadStatus.Changing, aliasRead.Result.Status);
            Assert.Equal(AcceptStatus.Accepted, writer.Result.Status);
        }

        [Fact]
        public void ExecutionIdCase_FoldsOnlyTheExecutionId_NeverAnotherExecutionTheActivationOrAWindow()
        {
            EvidenceInventoryOffer offer = Registered();
            AcceptAnswer first = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            EvidenceInventoryOffer fresh = _box.Compose();

            EvidenceAnswer other = MaintainsEvidenceInventorySetup.ReadSelection(fresh.Read, Alias("exec-2"),
                EvidenceReadSelection.ForSummary(), 1, _box.Cut());
            EvidenceAnswer activation = MaintainsEvidenceInventorySetup.ReadSelection(fresh.Read, Alias("exec-1", "ACT-1"),
                EvidenceReadSelection.ForSummary(), 1, _box.Cut());
            AcceptAnswer window = offer.Intake.AcceptCandidate(_box.Candidate(Frame, windowId: "W-1"), CancellationToken.None);

            Assert.Equal(EvidenceReadStatus.Absent, other.Status);
            Assert.Equal(EvidenceReadStatus.Refused, activation.Status);
            Assert.Equal(SourceReadIssue.Foreign, activation.Issue);
            Assert.Equal(AcceptStatus.Existing, window.Status);
            Assert.Equal(new[] { "w-1", "W-1" }, Uses(offer, first.Item).Select(u => u.WindowId));
        }

        [Fact]
        public void AnExecutionIdAlias_RetryingUnderTheSameTenure_IsExistingWithoutHistoryQualificationOrWriting()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            Assert.Equal(ProducerStatus.Registered, offer.Intake.RegisterProducer(new RegisterProducerRequest(_box.Grant, _box.Producer(), _box.Cut()), CancellationToken.None).Status);
            AcceptAnswer first = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            Assert.Equal(AcceptStatus.Accepted, first.Status);
            WriterGrant alias = GrantOf(Alias());
            _box.Tail.Current = alias;
            long log = _box.LogLength;
            int payloads = _box.PayloadCount;
            int history = _box.History.Reads;
            int releases = _box.History.Releases;
            int qualifications = _box.Qualification.Calls;
            int tails = _box.Tail.Begun;

            AcceptAnswer original = offer.Intake.AcceptCandidate(_box.Candidate(Frame, cut: _box.Cut(60)), CancellationToken.None);
            AcceptAnswer viaAlias = offer.Intake.AcceptCandidate(AsAlias(_box.Candidate(Frame, cut: _box.Cut(60)), alias), CancellationToken.None);

            Assert.Equal(AcceptStatus.Existing, original.Status);
            Assert.Equal(AcceptStatus.Existing, viaAlias.Status);
            Assert.Equal(first.Item.ItemId, original.Item.ItemId);
            Assert.Equal(first.Item.ItemId, viaAlias.Item.ItemId);
            Assert.Equal(first.Item.Sha256, original.Item.Sha256);
            Assert.Equal(first.Item.Sha256, viaAlias.Item.Sha256);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(payloads, _box.PayloadCount);
            Assert.Equal(history, _box.History.Reads);
            Assert.Equal(releases, _box.History.Releases);
            Assert.Equal(qualifications, _box.Qualification.Calls);
            Assert.Equal(tails, _box.Tail.Begun);
        }

        [Fact]
        public void AnExecutionIdAlias_SealingTheSource_SealsTheRecordedSpelling()
        {
            _box.History.Terminal = new TerminalSnapshot("terminal-1", TerminalOutcome.Succeeded, 3, 7, MaintainsEvidenceInventorySetup.Time(70), new TerminalBasis(BasisKind.Lifecycle, "end-1"));
            _box.History.Closure = new CommandRecordingClosure(8, MaintainsEvidenceInventorySetup.Time(80));
            _box.History.Revision = 8;
            EvidenceInventoryOffer offer = _box.Compose();
            Assert.Equal(ProducerStatus.Registered, offer.Intake.RegisterProducer(new RegisterProducerRequest(_box.Grant, _box.Producer(), _box.Cut()), CancellationToken.None).Status);
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None).Status);
            Assert.Equal(ProducerStatus.Retired, offer.Intake.RetireProducer(new RetireProducerRequest(_box.Grant, _box.Producer(), ImmutableArray<EvidenceGap>.Empty, _box.Cut()), CancellationToken.None).Status);
            WriterGrant alias = GrantOf(Alias());
            _box.Tail.Current = alias;

            HandoffAnswer bound = offer.Finalization.BindHandoff(new HandoffRequest(alias, "terminal-1", true, _box.Cut()), CancellationToken.None);
            SealAnswer sealedAnswer = offer.Finalization.SealEvidenceSource(new SealRequest(alias, _box.Cut()), CancellationToken.None);

            Assert.Equal(HandoffStatus.Bound, bound.Status);
            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
            Assert.Equal(MaintainsEvidenceInventorySetup.ExecutionId, sealedAnswer.Manifest.Reference.Binding.ExecutionId);
        }
    }
}
