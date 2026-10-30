// ◆ Box cases for EvidenceRead through the public box factory: absence versus expected records, expected-but-
//   unavailable items, newer expectations, foreign and damaged inventories, bounded payload reads checked by digest.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] Expectations come from the IEvidenceRead Constraints and the read meanings on EvidenceReadStatus,
    //   PayloadStatus and RetainedDataUnavailableReason (O88: absence is never proof of nonacceptance). Damage is
    //   placed by the setup's file names only.
    public sealed class EvidenceReadBoxTest : IDisposable
    {
        private static readonly byte[] Frame = { 0xFF, 0xD8, 10, 20, 30, 40, 50, 60, 0xFF, 0xD9 };
        private readonly MaintainsEvidenceInventorySetup _box = new MaintainsEvidenceInventorySetup();

        public void Dispose() { _box.Dispose(); }

        private EvidenceReference Accepted(EvidenceInventoryOffer offer)
        {
            offer.Intake.RegisterProducer(new RegisterProducerRequest(_box.Grant, _box.Producer(), _box.Cut()), CancellationToken.None);
            AcceptAnswer accepted = offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None);
            Assert.Equal(AcceptStatus.Accepted, accepted.Status);
            return accepted.Item;
        }

        private EvidenceAnswer Read(EvidenceInventoryOffer offer, InventoryReadExpectation expected = null,
            ExecutionBinding binding = null, EvidenceReadSelection selection = null)
        {
            return MaintainsEvidenceInventorySetup.ReadSelection(offer.Read, binding ?? _box.Binding,
                selection ?? EvidenceReadSelection.ForSummary(), 1, _box.Cut(), expected);
        }

        private PayloadAnswer Payload(EvidenceInventoryOffer offer, EvidenceReference item, long offset, long max)
        {
            return offer.Read.ReadPayload(new PayloadRequest(_box.Binding, item, offset, max, _box.Cut()), CancellationToken.None);
        }

        private static InventoryReadExpectation Expect(long revision)
        {
            return new InventoryReadExpectation(null, revision);
        }

        [Fact]
        public void ReadEvidence_AnswersAbsentForAnUncreatedInventory_ButUnavailableWhenRecordsAreExpected()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            var someone = new EvidenceReference(MaintainsEvidenceInventorySetup.ExecutionId, "item-1", 2, "item-1-r2", 10, new string('a', 64));

            Assert.Equal(EvidenceReadStatus.Absent, Read(offer).Status);
            Assert.Equal(EvidenceReadStatus.Absent, Read(offer, Expect(0)).Status);
            EvidenceAnswer expected = Read(offer, selection: EvidenceReadSelection.ForItem(someone));
            Assert.Equal(EvidenceReadStatus.Unavailable, expected.Status);
            Assert.Equal(SourceReadIssue.ExpectedDataMissing, expected.Issue);
            Assert.Equal(EvidenceReadStatus.Unavailable, Read(offer, Expect(3)).Status);
        }

        [Fact]
        public void ReadEvidence_NamesAnExpectedItemTheRecordDoesNotHoldExactly_AsExpectedButUnavailable()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            EvidenceReference item = Accepted(offer);
            var changed = new EvidenceReference(item.ExecutionId, item.ItemId, item.InventoryRevision, item.Generation, item.Length, new string('0', 64));
            var unknown = new EvidenceReference(item.ExecutionId, "item-9", 9, "item-9-r9", 1, new string('c', 64));

            EvidenceAnswer exact = Read(offer, Expect(item.InventoryRevision), selection: EvidenceReadSelection.ForItem(item));
            EvidenceAnswer changedAnswer = Read(offer, Expect(item.InventoryRevision), selection: EvidenceReadSelection.ForItem(changed));
            EvidenceAnswer missing = Read(offer, Expect(item.InventoryRevision), selection: EvidenceReadSelection.ForItem(unknown));

            Assert.Equal(EvidenceReadStatus.Ready, exact.Status);
            Assert.Equal(item.ItemId, Assert.Single(exact.Page.Items).Item.ItemId);
            Assert.Equal(item.Sha256, exact.Page.Items[0].Item.Sha256);
            Assert.Equal(SourcePageEnd.Complete, exact.Page.End);
            Assert.Equal(EvidenceReadStatus.Unavailable, changedAnswer.Status);
            Assert.Equal(SourceReadIssue.ExpectedDataMissing, changedAnswer.Issue);
            Assert.Null(changedAnswer.Page);
            Assert.Equal(EvidenceReadStatus.Unavailable, missing.Status);
            Assert.Equal(SourceReadIssue.ExpectedDataMissing, missing.Issue);
            Assert.Null(missing.Page);
        }

        [Fact]
        public void ReadEvidence_AnswersUnavailable_WhenTheExpectedRevisionIsNewerThanTheRecord_AndFoundAtItsOwn()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            EvidenceReference item = Accepted(offer);
            EvidenceAnswer current = Read(offer);

            Assert.Equal(EvidenceReadStatus.Ready, current.Status);
            Assert.Equal(EvidenceReadStatus.Ready, Read(offer, Expect(current.Page.Pin.Revision)).Status);
            Assert.Equal(EvidenceReadStatus.Unavailable, Read(offer, Expect(current.Page.Pin.Revision + 1)).Status);
            Assert.Equal(item.InventoryRevision, current.Page.Pin.Revision);
        }

        [Fact]
        public void ReadEvidence_KeepsTheExactEarlierItemsPrefix_WhileANewCurrentSelectionStartsAtTheSecondItem()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            EvidenceReference first = Accepted(offer);
            EvidenceAnswer before = Read(offer, selection: EvidenceReadSelection.ForItems());
            Assert.Equal(EvidenceReadStatus.Ready, before.Status);
            InventoryReadPin pin = before.Page.Pin;
            Assert.Equal(first.ItemId, Assert.Single(before.Page.Items).Item.ItemId);
            Assert.Equal(SourcePageEnd.Complete, before.Page.End);

            AcceptAnswer appended = offer.Intake.AcceptCandidate(_box.Candidate(Frame, "frame-2"), CancellationToken.None);
            Assert.Equal(AcceptStatus.Accepted, appended.Status);
            Assert.NotEqual(first.ItemId, appended.Item.ItemId);
            EvidenceAnswer old = Read(offer, new InventoryReadExpectation(pin, 0), selection: EvidenceReadSelection.ForItems());
            EvidenceAnswer current = MaintainsEvidenceInventorySetup.ReadSelection(offer.Read, _box.Binding,
                EvidenceReadSelection.ForItems(), 1, _box.Cut(), from: 1);

            Assert.Equal(EvidenceReadStatus.Ready, old.Status);
            Assert.Equal(pin.Revision, old.Page.Pin.Revision);
            Assert.Equal(pin.CommittedEndOffset, old.Page.Pin.CommittedEndOffset);
            Assert.Equal(pin.TailDigest, old.Page.Pin.TailDigest);
            Assert.Equal(first.ItemId, Assert.Single(old.Page.Items).Item.ItemId);
            Assert.Equal(SourcePageEnd.Complete, old.Page.End);
            Assert.Equal(EvidenceReadStatus.Ready, current.Status);
            Assert.Equal(1, current.Page.FromIndex);
            Assert.Equal(appended.Item.ItemId, Assert.Single(current.Page.Items).Item.ItemId);
            Assert.Equal(SourcePageEnd.Complete, current.Page.End);
            Assert.True(current.Page.Pin.Revision > pin.Revision);
        }

        [Fact]
        public void ReadEvidence_RefusesForeignForAnotherRoot_AndAnswersUnavailableForADamagedLog()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            Accepted(offer);
            var foreign = new ExecutionBinding(new StorageRoot(_box.RootPath + "-other"), MaintainsEvidenceInventorySetup.ExecutionId, "act-1");
            string log = Path.Combine(_box.Folder, "log");
            byte[] bytes = File.ReadAllBytes(log);
            bytes[bytes.Length - 1] ^= 0xFF;
            File.WriteAllBytes(log, bytes);

            EvidenceAnswer other = Read(offer, binding: foreign);
            EvidenceAnswer damaged = Read(_box.Compose());

            Assert.Equal(EvidenceReadStatus.Refused, other.Status);
            Assert.Equal(SourceReadIssue.Foreign, other.Issue);
            Assert.Equal(EvidenceReadStatus.Unavailable, damaged.Status);
        }

        [Fact]
        public void ReadPayload_ReturnsABoundedRangeOfTheVerifiedBytes_WithTheirWholeLengthAndDigest()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            EvidenceReference item = Accepted(offer);

            PayloadAnswer middle = Payload(offer, item, 2, 3);
            PayloadAnswer tail = Payload(offer, item, 8, 100);
            PayloadAnswer past = Payload(offer, item, 50, 3);

            Assert.Equal(PayloadStatus.Bytes, middle.Status);
            Assert.Equal(new byte[] { 10, 20, 30 }, middle.Bytes.ToArray());
            Assert.Equal(Frame.Length, middle.TotalLength);
            Assert.Equal(item.Sha256, middle.Sha256);
            Assert.Equal(new byte[] { 0xFF, 0xD9 }, tail.Bytes.ToArray());
            Assert.Empty(past.Bytes);
            Assert.Equal(PayloadStatus.Refused, Payload(offer, item, 0, 0).Status);
        }

        [Fact]
        public void ReadPayload_KeepsMissingExpectedMissingAndDigestMismatchApart()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            EvidenceReference item = Accepted(offer);
            var unknown = new EvidenceReference(item.ExecutionId, "item-9", 9, "item-9-r9", 1, new string('c', 64));
            string payload = _box.PayloadPath(item.Generation);

            PayloadAnswer missing = Payload(offer, unknown, 0, 10);
            byte[] altered = (byte[])Frame.Clone();
            altered[3] ^= 0x01;
            File.WriteAllBytes(payload, altered);
            PayloadAnswer mismatch = Payload(offer, item, 0, 10);
            File.Delete(payload);
            PayloadAnswer gone = Payload(offer, item, 0, 10);

            Assert.Equal(PayloadStatus.Missing, missing.Status);
            Assert.Equal(PayloadStatus.Unavailable, mismatch.Status);
            Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, mismatch.Unavailable);
            Assert.Empty(mismatch.Bytes);
            Assert.Equal(PayloadStatus.Unavailable, gone.Status);
            Assert.Equal(RetainedDataUnavailableReason.ExpectedDataMissing, gone.Unavailable);
        }

        [Fact]
        public void TheReads_AnswerExpired_WhenTheirCutHasLapsed_AndCancelled_WhenWithdrawn()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            EvidenceReference item = Accepted(offer);
            var lapsed = new Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut(_box.Clock.GetTimestamp(), TimeSpan.Zero);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();

                Assert.Equal(EvidenceReadStatus.Expired, MaintainsEvidenceInventorySetup.ReadSelection(offer.Read,
                    _box.Binding, EvidenceReadSelection.ForSummary(), 1, lapsed).Status);
                Assert.Equal(PayloadStatus.Expired, offer.Read.ReadPayload(new PayloadRequest(_box.Binding, item, 0, 10, lapsed), CancellationToken.None).Status);
                Assert.Equal(EvidenceReadStatus.Cancelled, MaintainsEvidenceInventorySetup.ReadSelection(offer.Read,
                    _box.Binding, EvidenceReadSelection.ForSummary(), 1, _box.Cut(), cancellation: withdrawn.Token).Status);
                Assert.Equal(PayloadStatus.Cancelled, offer.Read.ReadPayload(new PayloadRequest(_box.Binding, item, 0, 10, _box.Cut()), withdrawn.Token).Status);
            }
        }
    }
}
