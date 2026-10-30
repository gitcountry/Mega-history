// ◆ Real current native delta/payload writes reach the bounded reader; this does not substitute for the pure/Box join.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    public sealed class InventoryBoundedWritesUnitTest
    {
        // [Constraint] experimental own-unit inputs: a few KiB of typed rows plus the actual bounded native contexts,
        //   four overlapping slots and independently charged output. These are not shipping limits or JPEG admission
        //   proof.
        private static SourceReadAdmissionLimits Limits()
        { return new SourceReadAdmissionLimits(4, 8L << 20, 40L << 20, 1L << 20, TimeSpan.FromSeconds(30)); }

        [Fact]
        public void CurrentPinnedExecution_PreservesOriginalSummaryUnknownCountAndRawText_AndAdmitsBeforeMaterialization()
        {
            ExecutionBinding binding = InventorySpecimen.Binding("root-\uD800", "exec-1", "activation-\uDC00");
            var policy = new FrozenPolicyResolution(FrozenPolicyKind.Unavailable, null, null, InvalidSettingsReason.None);
            var activation = new ActivationSnapshot(binding, "invocation-\uDFFF", new ExternalReferences(null, "", "attempt-7"),
                new LifecycleSettings(TimeSpan.FromTicks(123), true, 4, false), policy,
                new DeadlineCoordinates(987, "clock-\uDBFF", TimeSpan.FromTicks(456)), InventorySpecimen.Time(8),
                2, "meaning-\uDC11", 9);
            var terminal = new TerminalSnapshot("terminal-1", TerminalOutcome.Failed, 19, 43,
                InventorySpecimen.Time(20), new TerminalBasis(BasisKind.Command, "admission-\uD800"));
            var summary = new ExecutionSummary(activation, terminal,
                new CommandRecordingClosure(44, InventorySpecimen.Time(21)), null, 19, 7, ObservedEffect.Failed, true);
            var pin = new ExecutionHistoryPin(binding, 45, 12345, new string('a', 64));
            byte[] bytes = InventoryFormat.EncodePinnedExecution(new SealedExecution(pin, summary));
            InventoryScalarShape shape = InventoryFormat.DescribeScalar(InventoryScalarKind.PinnedExecution,
                bytes, 0, bytes.Length, bytes.Length, 1L << 20, InventoryFormat.Version);
            Assert.Equal(InventoryScalarStatus.Valid, shape.Status);
            InventoryScalarDecoding shortBudget = InventoryFormat.DecodePinnedExecutionScalar(bytes, 0,
                bytes.Length, bytes.Length, shape.DecodeBytes - 1, InventoryFormat.Version);
            Assert.Equal(InventoryScalarStatus.Capacity, shortBudget.Shape.Status);
            Assert.Null(shortBudget.PinnedExecution);
            InventoryScalarDecoding decoded = InventoryFormat.DecodePinnedExecutionScalar(bytes, 0,
                bytes.Length, bytes.Length, shape.DecodeBytes, InventoryFormat.Version);
            Assert.Equal(InventoryScalarStatus.Valid, decoded.Shape.Status);
            SealedExecution actual = decoded.PinnedExecution;
            Assert.Equal(SealedExecutionStorage.PinnedHistory, actual.Storage);
            Assert.Null(actual.Legacy);
            Assert.Equal(pin.Revision, actual.Pin.Revision);
            Assert.Equal(pin.CommittedEndOffset, actual.Pin.CommittedEndOffset);
            Assert.Equal(pin.TailDigest, actual.Pin.TailDigest);
            Assert.Equal(binding.Root.Identity, actual.Pin.Binding.Root.Identity);
            Assert.Equal(binding.ActivationId, actual.Pin.Binding.ActivationId);
            Assert.Null(actual.Summary.DistinctCommandCount);
            Assert.Equal(19, actual.Summary.CommandHighWater);
            Assert.Equal(7, actual.Summary.LifecycleCount);
            Assert.Equal(ObservedEffect.Failed, actual.Summary.LatestCleanupEffect);
            Assert.True(actual.Summary.TerminalDeliverySettled);
            Assert.Equal(44, actual.Summary.RecordingClosure.Revision);
            Assert.Equal(21, actual.Summary.RecordingClosure.Observed.SourceTick);
            Assert.Equal("terminal-1", actual.Summary.Terminal.Identity);
            Assert.Equal("admission-\uD800", actual.Summary.Terminal.Basis.FactId);
            Assert.Equal(43, actual.Summary.Terminal.Revision);
            Assert.Equal(activation.InvocationId, actual.Summary.Activation.InvocationId);
            Assert.Null(actual.Summary.Activation.ExternalReferences.Run);
            Assert.Equal("", actual.Summary.Activation.ExternalReferences.Test);
            Assert.Equal("attempt-7", actual.Summary.Activation.ExternalReferences.Attempt);
            Assert.Equal(FrozenPolicyKind.Unavailable, actual.Summary.Activation.Policy.Kind);
            Assert.Equal(123, actual.Summary.Activation.Settings.ExecutionDuration.Ticks);
            Assert.True(actual.Summary.Activation.Settings.DurationOverridden);
            Assert.Equal(4, actual.Summary.Activation.Settings.SoftFailureMaximum);
            Assert.False(actual.Summary.Activation.Settings.SoftFailureOverridden);
            Assert.Equal("clock-\uDBFF", actual.Summary.Activation.Deadline.ClockDomain);
            Assert.Equal(987, actual.Summary.Activation.Deadline.ArmedMonotonicTick);
            Assert.Equal(456, actual.Summary.Activation.Deadline.Duration.Ticks);
            Assert.Equal(activation.MeaningDigest, actual.Summary.Activation.MeaningDigest);
            Assert.Equal(9, actual.Summary.Activation.LiveEpoch);
            for (int length = 0; length < bytes.Length; length++)
                Assert.Equal(InventoryScalarStatus.NeedMore, InventoryFormat.DescribeScalar(InventoryScalarKind.PinnedExecution,
                    bytes, 0, length, bytes.Length, 1L << 20, InventoryFormat.Version).Status);
            Assert.Throws<ArgumentException>(() => InventoryFormat.EncodePinnedExecution(
                new SealedExecution(new LegacySealedExecutionHeader(45, activation.ExternalReferences, terminal))));
        }

        private static EvidenceAnswer Selected(InventoryCommitter inventory, ExecutionBinding binding,
            EvidenceReference item, MonotonicCut cut)
        {
            EvidenceReadCursor cursor = null;
            try
            {
                for (int attempt = 0; attempt < 128; attempt++)
                {
                    EvidenceAnswer read = inventory.ReadEvidence(new ReadEvidenceRequest(binding, null,
                        EvidenceReadSelection.ForItem(item), 0, new SourceReadPageBudget(1, 32768),
                        new SourceReadWorkBudget(16L << 20), cursor, cut), CancellationToken.None);
                    EvidenceReadCursor previous = cursor;
                    cursor = read.Progress == null ? null : read.Progress.Continuation;
                    if (previous != null && (cursor == null || previous.Token != cursor.Token)) inventory.ReleaseEvidenceRead(previous);
                    if (read.Status != EvidenceReadStatus.Scanning) return read;
                    Assert.NotNull(cursor);
                }
                throw new InvalidOperationException("test traversal made no final qualified answer within its local watchdog");
            }
            finally { inventory.ReleaseEvidenceRead(cursor); }
        }

        [Fact]
        public void NativeCurrentItemWrite_ReopensAsOneQualifiedHeaderAndExactBoundedPayload()
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = new UndeliveredTimerClock();
                var tail = new ScriptedWriteTail();
                var store = new InventoryStore(root.Root, tail, clock);
                ExecutionBinding binding = InventorySpecimen.Binding(root.Path);
                var grant = new WriterGrant(binding, "holder", 1, "fence", GrantPurpose.Live);
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));
                byte[] expected = new byte[259];
                for (int i = 0; i < expected.Length; i++) expected[i] = (byte)(i * 37);
                string digest = InventoryFormat.Sha256Hex(expected);
                var producer = new ProducerRef(binding.ExecutionId, "capture", EvidenceSourceKind.FailureVideo, 1);
                var item = new EvidenceReference(binding.ExecutionId, "item-1", 1, "item-1-r1", expected.Length, digest);
                var occurrence = new SourceOccurrence("frame-1", null, InventorySpecimen.Time(1), true,
                    new ContentBinding(expected.Length, digest));
                var use = new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Required, null, "window-1", TriggerClass.BlockingFailure);
                var header = new ItemSummary(item, producer, occurrence,
                    new ItemUseSummary(item, ItemUseSetStanding.Present, 1, false, true), false, false);
                Assert.Equal(StoreOutcomeStatus.Committed, store.WritePayload(grant, binding, item.Generation,
                    ImmutableArray.Create(expected), cut, CancellationToken.None).Status);
                var delta = new InventoryDelta(ImmutableArray.Create(new ProducerSummary(producer, ProducerStanding.Registered, null)),
                    ImmutableArray.Create(header), ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty,
                    0, ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty, null,
                    ImmutableArray.Create(new InventoryUseAppend(item, 0, use)), null);
                var genesis = new InventoryHead(0, 0, InventoryFormat.GenesisDigest);
                InventoryCommit committed = store.Commit(grant, binding, genesis,
                    InventoryFormat.EncodeFrame(binding, 1, delta, genesis.TailDigest), cut, CancellationToken.None);
                Assert.Equal(InventoryCommitStatus.Committed, committed.Status);
                var reopened = new InventoryCommitter(null, null, null, null, null, null,
                    new InventoryStore(root.Root, tail, clock), clock, Limits());
                EvidenceAnswer selected = Selected(reopened, binding, item, cut);
                Assert.Equal(EvidenceReadStatus.Ready, selected.Status);
                Assert.Equal(1, selected.Page.Pin.Revision);
                Assert.Single(selected.Page.Items);
                Assert.Equal(item.Sha256, selected.Page.Items[0].Item.Sha256);
                Assert.Equal(1L, selected.Page.Items[0].UseSummary.Count);
                PayloadAnswer payload = reopened.ReadPayload(new PayloadRequest(binding, item, 7, long.MaxValue, cut), CancellationToken.None);
                Assert.Equal(PayloadStatus.Bytes, payload.Status);
                Assert.Equal(expected.Length, payload.TotalLength);
                Assert.Equal(digest, payload.Sha256);
                Assert.Equal(expected.Length - 7, payload.Bytes.Length);
                for (int i = 0; i < payload.Bytes.Length; i++) Assert.Equal(expected[i + 7], payload.Bytes[i]);
                Assert.Equal(0, tail.Held);
            }
        }

        [Fact]
        public void NativeCurrentItemHeader_DoesNotEscapeAnUnauthenticatedLaterRevision_AndRecoversAfterRestoration()
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = new UndeliveredTimerClock();
                var tail = new ScriptedWriteTail();
                var store = new InventoryStore(root.Root, tail, clock);
                ExecutionBinding binding = InventorySpecimen.Binding(root.Path);
                var grant = new WriterGrant(binding, "holder", 1, "fence", GrantPurpose.Live);
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));
                var producer = new ProducerRef(binding.ExecutionId, "capture", EvidenceSourceKind.FailureVideo, 1);
                var item = new EvidenceReference(binding.ExecutionId, "item-1", 1, "item-1-r1", 0,
                    InventoryFormat.Sha256Hex(new byte[0]));
                var header = new ItemSummary(item, producer, null,
                    new ItemUseSummary(item, ItemUseSetStanding.Unknown, null, null, null), false, false);
                var empty = new InventoryHead(0, 0, InventoryFormat.GenesisDigest);
                var first = new InventoryDelta(ImmutableArray<ProducerSummary>.Empty, ImmutableArray.Create(header),
                    ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty, 0,
                    ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty);
                InventoryCommit accepted = store.Commit(grant, binding, empty,
                    InventoryFormat.EncodeFrame(binding, 1, first, empty.TailDigest), cut, CancellationToken.None);
                Assert.Equal(InventoryCommitStatus.Committed, accepted.Status);
                var second = new InventoryDelta(ImmutableArray.Create(new ProducerSummary(producer, ProducerStanding.Retired, GrantPurpose.Live)),
                    ImmutableArray<ItemSummary>.Empty, ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty,
                    0, ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty);
                Assert.Equal(InventoryCommitStatus.Committed, store.Commit(grant, binding, accepted.Head,
                    InventoryFormat.EncodeFrame(binding, 2, second, accepted.Head.TailDigest), cut, CancellationToken.None).Status);
                var inventory = new InventoryCommitter(null, null, null, null, null, null, store, clock, Limits());
                EvidenceAnswer healthy = Selected(inventory, binding, item, cut);
                Assert.Equal(EvidenceReadStatus.Ready, healthy.Status);
                Assert.Null(healthy.Page.Items[0].UseSummary.Count);
                string log = Path.Combine(root.Path, binding.ExecutionId, "inventory", "log");
                byte[] original = File.ReadAllBytes(log);
                byte[] corrupt = (byte[])original.Clone(); corrupt[corrupt.Length - 1] ^= 1;
                try
                {
                    File.WriteAllBytes(log, corrupt);
                    EvidenceAnswer damaged = Selected(inventory, binding, item, cut);
                    Assert.Equal(EvidenceReadStatus.Unavailable, damaged.Status);
                    Assert.Equal(SourceReadIssue.Corrupt, damaged.Issue);
                    Assert.Null(damaged.Page);
                }
                finally { File.WriteAllBytes(log, original); }
                EvidenceAnswer restored = Selected(inventory, binding, item, cut);
                Assert.Equal(EvidenceReadStatus.Ready, restored.Status);
                Assert.Single(restored.Page.Items);
                Assert.Equal(item.ItemId, restored.Page.Items[0].Item.ItemId);
                Assert.Equal(0, tail.Held);
            }
        }
    }
}
