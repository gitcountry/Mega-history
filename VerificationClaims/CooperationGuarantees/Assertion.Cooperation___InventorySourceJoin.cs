// ◆ Accepted real history and evidence remain the same bounded sealed source after fresh public compositions.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Actual ER/EI/authority/qualifier, including platform JPEG decoding and storage. This is not a
    //   browser, encoder, worker, SRB, shipping Entry, legacy, frame-scale, B1 or physical-memory qualification.
    public sealed class InventorySourceJoinCooperationTest
    {
        [Fact]
        public void AcceptedHistoryAndJpeg_RemainExactAcrossBoundedReadsStreamedSealAndFreshComposition()
        {
            InventorySourceJoin.With(s =>
            {
                SingleExecutionWriterOffer writer = s.Writer();
                ExecutionRecordOffer record = s.Record(writer);
                ExecutionBinding binding = record.Activation.BindInvocation("real-source-join");
                WriterGrant live = s.Acquire(writer, binding);
                var duration = TimeSpan.FromMinutes(2);
                ObservationTime armed = InventorySourceJoinValues.At(s.Time);
                ActivateResult activation = record.Activation.Activate(new ActivateRequest(live, "real-source-join",
                    new ExternalReferences("run-é", "test-λ", "attempt-一"), new LifecycleSettings(duration, false, 2, false),
                    s.Policy(), new DeadlineCoordinates(armed.ReceiptTick, armed.ClockDomain, duration),
                    armed, s.Cut()), CancellationToken.None);
                Assert.Equal(ActivateStatus.Accepted, activation.Status);
                CommandReference first = RecordCommand(s, record, live, 1);
                CommandReference second = RecordCommand(s, record, live, 2);
                Assert.NotEqual(first.AdmissionId, second.AdmissionId);

                EvidenceInventoryOffer inventory = s.Inventory(record, writer);
                var producer = new ProducerRef(binding.ExecutionId, "source-still", EvidenceSourceKind.VerificationStills, 1);
                Assert.Equal(ProducerStatus.Registered, inventory.Intake.RegisterProducer(
                    new RegisterProducerRequest(live, producer, s.Cut()), CancellationToken.None).Status);
                byte[] jpeg = InventorySourceJoinValues.Jpeg();
                var occurrence = new SourceOccurrence("still-é", new ObservedSession("session", 1),
                    InventorySourceJoinValues.At(s.Time), false, new ContentBinding(jpeg.Length, InventorySourceJoinValues.Sha(jpeg)));
                var use = new ItemUse(ItemRole.AdmittedStill, EvidenceRequirement.Optional, first, "", null);
                AcceptAnswer accepted = inventory.Intake.AcceptCandidate(new CandidateRequest(live, producer,
                    ImmutableArray.Create(jpeg), CandidateKind.Jpeg, occurrence, use, s.Cut()), CancellationToken.None);
                Assert.Equal(AcceptStatus.Accepted, accepted.Status);
                EvidenceReference item = accepted.Item;
                Assert.NotNull(item);
                EvidenceAnswer selected = s.Selected(inventory.Read, binding, EvidenceReadSelection.ForItem(item));
                Assert.Equal(EvidenceReadStatus.Ready, selected.Status);
                Assert.Equal(item.Sha256, Assert.Single(selected.Page.Items).Item.Sha256);
                InventoryReadPin itemPin = selected.Page.Pin;
                EvidenceAnswer uses = s.Selected(inventory.Read, binding, EvidenceReadSelection.ForItemUses(item), new InventoryReadExpectation(itemPin, 0));
                Assert.Equal(EvidenceReadStatus.Ready, uses.Status);
                Assert.Equal(first.AdmissionId, Assert.Single(uses.Page.ItemUses).Command.AdmissionId);
                AssertPayload(s, inventory, binding, item, jpeg);

                Assert.Equal(ProducerStatus.Retired, inventory.Intake.RetireProducer(new RetireProducerRequest(live,
                    producer, ImmutableArray<EvidenceGap>.Empty, s.Cut()), CancellationToken.None).Status);
                LifecycleAnswer ended = record.History.RecordLifecycle(new LifecycleRequest(live,
                    InventorySourceJoinValues.NormalEnd(s.Time), s.Cut()), CancellationToken.None);
                Assert.Equal(LifecycleStatus.Accepted, ended.Status);
                Assert.NotNull(ended.Terminal);
                Assert.Equal(CloseRecordingStatus.Closed, record.History.CloseCommandRecording(new CloseRecordingRequest(live,
                    InventorySourceJoinValues.At(s.Time), s.Cut()), CancellationToken.None).Status);
                ReadExecutionResult closed = s.Summary(record.Read, binding);
                Assert.Equal(ReadExecutionStatus.Ready, closed.Status);
                Assert.Equal(2, closed.Page.Summary.DistinctCommandCount);
                Assert.NotNull(closed.Page.Summary.RecordingClosure);
                Assert.Equal(ended.Terminal.Identity, closed.Page.Summary.Terminal.Identity);

                // [Constraint] No capture-removal owner ran. Its auxiliary duty must survive handoff/seal.
                HandoffAnswer handoff = inventory.Finalization.BindHandoff(new HandoffRequest(live,
                    ended.Terminal.Identity, false, s.Cut()), CancellationToken.None);
                Assert.Equal(HandoffStatus.Bound, handoff.Status);
                SealAnswer seal = inventory.Finalization.SealEvidenceSource(new SealRequest(live, s.Cut()), CancellationToken.None);
                Assert.Equal(SealStatus.Sealed, seal.Status);
                Assert.NotNull(seal.Manifest);
                Assert.Equal(2, seal.Manifest.Counts.Commands);
                Assert.Equal(1, seal.Manifest.Counts.Entries);
                Assert.Equal(AuthorityReleaseStatus.Released, s.Release(writer, live).Status);

                SingleExecutionWriterOffer restartedWriter = s.Writer();
                ExecutionRecordOffer restartedRecord = s.Record(restartedWriter);
                EvidenceInventoryOffer fresh = s.Inventory(restartedRecord, restartedWriter);
                string wrongDigest = (seal.Manifest.Reference.ManifestDigest[0] == '0' ? "1" : "0") + seal.Manifest.Reference.ManifestDigest.Substring(1);
                Assert.Equal(SourceStatus.Refused, s.Open(fresh.Read, binding, wrongDigest).Status);
                SourceAnswer opened = s.Open(fresh.Read, binding, seal.Manifest.Reference.ManifestDigest);
                Assert.Equal(SourceStatus.Opened, opened.Status);
                Assert.Equal(seal.Manifest.Reference.ManifestDigest, opened.Manifest.Reference.ManifestDigest);
                Assert.Equal(SealedExecutionStorage.PinnedHistory, opened.Manifest.Execution.Storage);
                Assert.Equal(closed.Page.Pin.Revision, opened.Manifest.Execution.Pin.Revision);
                Assert.Equal(closed.Page.Pin.CommittedEndOffset, opened.Manifest.Execution.Pin.CommittedEndOffset);
                Assert.Equal(closed.Page.Pin.TailDigest, opened.Manifest.Execution.Pin.TailDigest);
                Assert.Equal("test-λ", opened.Manifest.Execution.Summary.Activation.ExternalReferences.Test);

                int commands = 0;
                s.SourcePages(fresh.Read, opened.Manifest, SealedSourceList.Commands, page =>
                {
                    AssertSource(opened.Manifest, page, SealedSourceList.Commands);
                    Assert.Equal(commands, page.FromIndex);
                    CommandFact command = Assert.Single(page.Commands);
                    Assert.Equal(commands == 0 ? first.AdmissionId : second.AdmissionId, command.Admission.Reference.AdmissionId);
                    Assert.Equal(CommandStage.Completed, command.Stage);
                    Assert.Equal(ObjectiveResultKind.Succeeded, command.Result.Kind);
                    Assert.Equal(commands == 0 ? SourcePageEnd.More : SourcePageEnd.Complete, page.End);
                    commands++;
                });
                Assert.Equal(2, commands);
                int lifecycle = 0;
                s.SourcePages(fresh.Read, opened.Manifest, SealedSourceList.Lifecycle, page =>
                {
                    AssertSource(opened.Manifest, page, SealedSourceList.Lifecycle);
                    Assert.Equal("source-normal-end", Assert.Single(page.Lifecycle).Identity);
                    lifecycle++;
                });
                Assert.Equal(1, lifecycle);
                int entries = 0;
                s.SourcePages(fresh.Read, opened.Manifest, SealedSourceList.Entries, page =>
                {
                    AssertSource(opened.Manifest, page, SealedSourceList.Entries);
                    ManifestEntry entry = Assert.Single(page.Entries);
                    Assert.Equal(item.ItemId, entry.Item.ItemId);
                    Assert.Equal(item.Sha256, entry.Item.Sha256);
                    Assert.Equal("still-é", entry.Occurrence.OccurrenceId);
                    Assert.Equal(SealedPayload.Present, entry.Payload);
                    Assert.True(entry.ReviewCopy);
                    entries++;
                });
                Assert.Equal(1, entries);
                int itemUses = 0;
                s.SourcePages(fresh.Read, opened.Manifest, SealedSourceList.ItemUses, page =>
                {
                    AssertSource(opened.Manifest, page, SealedSourceList.ItemUses);
                    ItemUse retained = Assert.Single(page.ItemUses);
                    Assert.Equal(ItemRole.AdmittedStill, retained.Role);
                    Assert.Equal(first.AdmissionId, retained.Command.AdmissionId);
                    itemUses++;
                }, item);
                Assert.Equal(1, itemUses);
                AssertPayload(s, fresh, binding, item, jpeg);
                EvidenceAnswer duties = s.Selected(fresh.Read, binding, EvidenceReadSelection.ForOpenCleanup());
                Assert.Equal(EvidenceReadStatus.Ready, duties.Status);
                CleanupDuty duty = Assert.Single(duties.Page.Cleanup);
                Assert.Equal(CleanupKind.TemporaryFrames, duty.Kind);
                Assert.False(duty.Done);

                string log = Path.Combine(binding.Root.Identity, binding.ExecutionId, "inventory", "log");
                long before = new FileInfo(log).Length;
                SealAnswer retry = fresh.Finalization.SealEvidenceSource(new SealRequest(live, s.Cut()), CancellationToken.None);
                Assert.Equal(SealStatus.Existing, retry.Status);
                Assert.Equal(opened.Manifest.Reference.ManifestDigest, retry.Manifest.Reference.ManifestDigest);
                Assert.Equal(before, new FileInfo(log).Length);
                Assert.Equal(SourceStatus.Opened, s.Open(fresh.Read, binding, seal.Manifest.Reference.ManifestDigest).Status);
            });
        }

        private static CommandReference RecordCommand(InventorySourceJoin s, ExecutionRecordOffer record, WriterGrant live, int row)
        {
            AdmitResult admission = record.History.AdmitCommand(new AdmitRequest(live, InventorySourceJoinValues.Command(row),
                InventorySourceJoinValues.At(s.Time), s.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Accepted, admission.Status);
            ResultAnswer result = record.History.RecordCommandResult(new ResultRequest(live, admission.Admission.Reference,
                null, InventorySourceJoinValues.Succeeded(s.Time), s.Cut()), CancellationToken.None);
            Assert.Equal(ResultStatus.Accepted, result.Status);
            return admission.Admission.Reference;
        }
        private static void AssertPayload(InventorySourceJoin s, EvidenceInventoryOffer inventory, ExecutionBinding binding,
            EvidenceReference item, byte[] expected)
        {
            PayloadAnswer payload = inventory.Read.ReadPayload(new PayloadRequest(binding, item, 0, 65536, s.Cut()), CancellationToken.None);
            Assert.Equal(PayloadStatus.Bytes, payload.Status);
            Assert.Equal(expected.Length, payload.TotalLength);
            Assert.Equal(item.Sha256, payload.Sha256);
            Assert.Equal(expected, payload.Bytes.ToArray());
        }
        private static void AssertSource(SourceManifest expected, SealedSourcePage actual, SealedSourceList list)
        {
            Assert.Equal(list, actual.List);
            Assert.Equal(expected.Reference.ManifestDigest, actual.Source.ManifestDigest);
            Assert.Equal(expected.Reference.InventoryRevision, actual.Source.InventoryRevision);
            Assert.Equal(expected.Reference.ManifestEncoding, actual.Source.ManifestEncoding);
            Assert.Equal(expected.Reference.Binding.Root.Identity, actual.Source.Binding.Root.Identity);
            Assert.Equal(expected.Reference.Binding.ExecutionId, actual.Source.Binding.ExecutionId);
            Assert.Equal(expected.Reference.Binding.ActivationId, actual.Source.Binding.ActivationId);
        }
    }
}
