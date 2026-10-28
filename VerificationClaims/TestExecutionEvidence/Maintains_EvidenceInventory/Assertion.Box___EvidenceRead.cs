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

        private EvidenceAnswer Read(EvidenceInventoryOffer offer, EvidenceExpectation expected = null, ExecutionBinding binding = null)
        {
            return offer.Read.ReadEvidence(new ReadEvidenceRequest(binding ?? _box.Binding, expected, _box.Cut()), CancellationToken.None);
        }

        private PayloadAnswer Payload(EvidenceInventoryOffer offer, EvidenceReference item, long offset, long max)
        {
            return offer.Read.ReadPayload(new PayloadRequest(_box.Binding, item, offset, max, _box.Cut()), CancellationToken.None);
        }

        private static EvidenceExpectation Expect(long revision, params EvidenceReference[] items)
        {
            return new EvidenceExpectation(revision, ImmutableArray<JobRef>.Empty, ImmutableArray.Create(items));
        }

        [Fact]
        public void ReadEvidence_AnswersAbsentForAnUncreatedInventory_ButUnavailableWhenRecordsAreExpected()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            var someone = new EvidenceReference(MaintainsEvidenceInventorySetup.ExecutionId, "item-1", 2, "item-1-r2", 10, "ab");

            Assert.Equal(EvidenceReadStatus.Absent, Read(offer).Status);
            Assert.Equal(EvidenceReadStatus.Absent, Read(offer, Expect(0)).Status);
            Assert.Equal(EvidenceReadStatus.Unavailable, Read(offer, Expect(0, someone)).Status);
            Assert.Equal(EvidenceReadStatus.Unavailable, Read(offer, Expect(3)).Status);
        }

        [Fact]
        public void ReadEvidence_NamesAnExpectedItemTheRecordDoesNotHoldExactly_AsExpectedButUnavailable()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            EvidenceReference item = Accepted(offer);
            var changed = new EvidenceReference(item.ExecutionId, item.ItemId, item.InventoryRevision, item.Generation, item.Length, new string('0', 64));
            var unknown = new EvidenceReference(item.ExecutionId, "item-9", 9, "item-9-r9", 1, "cd");

            EvidenceAnswer exact = Read(offer, Expect(item.InventoryRevision, item));
            EvidenceAnswer missing = Read(offer, Expect(item.InventoryRevision, changed, unknown));

            Assert.Equal(EvidenceReadStatus.Found, exact.Status);
            Assert.Empty(exact.Snapshot.ExpectedButUnavailable);
            Assert.Equal(EvidenceReadStatus.Found, missing.Status);
            Assert.Equal(new[] { item.ItemId, "item-9" }, missing.Snapshot.ExpectedButUnavailable.ToArray());
        }

        [Fact]
        public void ReadEvidence_AnswersUnavailable_WhenTheExpectedRevisionIsNewerThanTheRecord_AndFoundAtItsOwn()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            EvidenceReference item = Accepted(offer);
            EvidenceAnswer current = Read(offer);

            Assert.Equal(EvidenceReadStatus.Found, Read(offer, Expect(current.Snapshot.Revision)).Status);
            Assert.Equal(EvidenceReadStatus.Unavailable, Read(offer, Expect(current.Snapshot.Revision + 1)).Status);
            Assert.Equal(item.InventoryRevision, current.Snapshot.Revision);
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
            Assert.Equal(EvidenceRefusal.Foreign, other.Refusal);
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
            var unknown = new EvidenceReference(item.ExecutionId, "item-9", 9, "item-9-r9", 1, "cd");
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

                Assert.Equal(EvidenceReadStatus.Expired, offer.Read.ReadEvidence(new ReadEvidenceRequest(_box.Binding, null, lapsed), CancellationToken.None).Status);
                Assert.Equal(PayloadStatus.Expired, offer.Read.ReadPayload(new PayloadRequest(_box.Binding, item, 0, 10, lapsed), CancellationToken.None).Status);
                Assert.Equal(EvidenceReadStatus.Cancelled, offer.Read.ReadEvidence(new ReadEvidenceRequest(_box.Binding, null, _box.Cut()), withdrawn.Token).Status);
                Assert.Equal(PayloadStatus.Cancelled, offer.Read.ReadPayload(new PayloadRequest(_box.Binding, item, 0, 10, _box.Cut()), withdrawn.Token).Status);
            }
        }
    }
}
