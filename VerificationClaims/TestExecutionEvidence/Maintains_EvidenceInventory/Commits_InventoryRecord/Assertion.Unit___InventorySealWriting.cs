// ◆ Native streamed manifest7 codec/publication controls. History facts are declared wire fixtures; the real ER/pure
//   join belongs to the existing Box test, and is not established by constructing an inert pin here.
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
using static Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord.SealedWire;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    public sealed class InventorySealWritingUnitTest
    {
        [Fact]
        public void NativeStreamedSeal_HashesCanonicalBytesWithoutItsOwnDigest_AndReopensTheRealDescriptor()
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = new UndeliveredTimerClock();
                var tail = new ScriptedWriteTail();
                var store = new InventoryStore(root.Root, tail, clock);
                ExecutionBinding binding = InventorySpecimen.Binding(root.Path);
                var grant = new WriterGrant(binding, "holder", 1, "fence", GrantPurpose.Live);
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));
                InventoryHead head = EstablishHandoff(store, grant, cut);
                SealedExecution execution = WireExecution(binding);
                byte[][] pieces = SourcePieces(execution);
                string expected;
                using (var canonical = new MemoryStream())
                {
                    byte[] prefix = InventoryFormat.EncodeManifestPrefix(binding.ExecutionId, 2);
                    canonical.Write(prefix, 0, prefix.Length);
                    foreach (byte[] piece in pieces) canonical.Write(piece, 0, piece.Length);
                    expected = InventoryFormat.Sha256Hex(canonical.ToArray());
                }
                InventoryCommitStatus? failure;
                IInventorySealWrite writer = store.BeginSeal(grant, binding, head, 0, InventorySealMemory.Control(binding),
                    cut, CancellationToken.None, out failure);
                Assert.Null(failure); Assert.NotNull(writer);
                try
                {
                    Assert.Equal(1, tail.Held);
                    Emit(writer, pieces);
                    Assert.Equal(expected, writer.ManifestDigest);
                    InventoryCommit sealedFrame = writer.Complete();
                    Assert.Equal(InventoryCommitStatus.Committed, sealedFrame.Status);
                    Assert.Equal(2, sealedFrame.Head.Revision);
                    Assert.Equal(0, tail.Held);
                }
                finally { writer.Close(); }
                Assert.Empty(Directory.GetFiles(Path.Combine(root.Path, binding.ExecutionId, "inventory"), "*.seal-*.tmp"));
                var inventory = new InventoryCommitter(null, null, null, null, null, null,
                    new InventoryStore(root.Root, tail, clock), clock,
                    new SourceReadAdmissionLimits(4, 8L << 20, 40L << 20, 1L << 20, TimeSpan.FromSeconds(30)));
                SourceAnswer opened = Open(inventory, binding, cut);
                Assert.Equal(SourceStatus.Opened, opened.Status);
                Assert.Equal(expected, opened.Manifest.Reference.ManifestDigest);
                Assert.Equal(2, opened.Manifest.Reference.InventoryRevision);
                Assert.Equal(7, opened.Manifest.Reference.ManifestEncoding);
                Assert.Equal(0L, opened.Manifest.Counts.Commands);
                Assert.Equal(0L, opened.Manifest.Counts.Entries);
                Assert.Equal(1L, opened.Manifest.Counts.Gaps);
                Assert.Equal(Completeness.Incomplete, opened.Manifest.Completeness);
                Assert.Equal(FrozenPolicyKind.Unavailable, opened.Manifest.Policy.Kind);
                Assert.Equal(execution.Pin.TailDigest, opened.Manifest.Execution.Pin.TailDigest);
                Assert.Equal(execution.Summary.RecordingClosure.Revision, opened.Manifest.Execution.Summary.RecordingClosure.Revision);
                Assert.Equal(0, tail.Held);
            }
        }

        [Fact]
        public void NativeStreamedSeal_RefusesInsufficientControlBeforeTailOrTemporary_AndExactAllowanceMakesProgress()
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = new UndeliveredTimerClock(); var tail = new ScriptedWriteTail();
                var store = new InventoryStore(root.Root, tail, clock);
                ExecutionBinding binding = InventorySpecimen.Binding(root.Path);
                var grant = new WriterGrant(binding, "holder", 1, "fence", GrantPurpose.Live);
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));
                InventoryHead head = EstablishHandoff(store, grant, cut);
                int begun = tail.Begun;
                InventoryCommitStatus? failure;
                Assert.Null(store.BeginSeal(grant, binding, head, 0, InventorySealMemory.Control(binding) - 1,
                    cut, CancellationToken.None, out failure));
                Assert.Equal(InventoryCommitStatus.Unavailable, failure);
                Assert.Equal(begun, tail.Begun); Assert.Equal(0, tail.Held);
                Assert.Empty(Directory.GetFiles(Path.Combine(root.Path, binding.ExecutionId, "inventory"), "*.seal-*.tmp"));
                IInventorySealWrite writer = store.BeginSeal(grant, binding, head, 0, InventorySealMemory.Control(binding),
                    cut, CancellationToken.None, out failure);
                Assert.Null(failure); Assert.NotNull(writer);
                try { Emit(writer, SourcePieces(WireExecution(binding))); Assert.Equal(InventoryCommitStatus.Committed, writer.Complete().Status); }
                finally { writer.Close(); }
                Assert.Equal(0, tail.Held);
            }
        }

        [Fact]
        public void NativeStreamedSeal_ConflictPreservesTheInterveningAcceptedRevision_ThenFreshHeadCanSeal()
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = new UndeliveredTimerClock(); var tail = new ScriptedWriteTail();
                var store = new InventoryStore(root.Root, tail, clock);
                ExecutionBinding binding = InventorySpecimen.Binding(root.Path);
                var grant = new WriterGrant(binding, "holder", 1, "fence", GrantPurpose.Live);
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));
                InventoryHead head = EstablishHandoff(store, grant, cut);
                InventoryCommitStatus? failure;
                IInventorySealWrite old = store.BeginSeal(grant, binding, head, 0, InventorySealMemory.Control(binding),
                    cut, CancellationToken.None, out failure);
                Assert.NotNull(old); Assert.Null(failure);
                InventoryHead newer;
                string log = Path.Combine(root.Path, binding.ExecutionId, "inventory", "log");
                byte[] acceptedBytes;
                try
                {
                    Emit(old, SourcePieces(WireExecution(binding)));
                    InventoryCommit advanced = store.Commit(grant, binding, head,
                        InventoryFormat.EncodeFrame(binding, 2, EmptyDelta(), head.TailDigest), cut, CancellationToken.None);
                    Assert.Equal(InventoryCommitStatus.Committed, advanced.Status); newer = advanced.Head;
                    acceptedBytes = File.ReadAllBytes(log);
                    Assert.Equal(InventoryCommitStatus.Conflict, old.Complete().Status);
                    Assert.Equal(acceptedBytes, File.ReadAllBytes(log));
                    Assert.Equal(newer.TailDigest, store.ReadHead(binding, cut, CancellationToken.None).Head.TailDigest);
                }
                finally { old.Close(); }
                IInventorySealWrite fresh = store.BeginSeal(grant, binding, newer, 0, InventorySealMemory.Control(binding),
                    cut, CancellationToken.None, out failure);
                Assert.NotNull(fresh); Assert.Null(failure);
                try
                {
                    Emit(fresh, SourcePieces(WireExecution(binding)));
                    InventoryCommit completed = fresh.Complete();
                    Assert.Equal(InventoryCommitStatus.Committed, completed.Status);
                    Assert.Equal(3, completed.Head.Revision);
                    byte[] final = File.ReadAllBytes(log);
                    for (int i = 0; i < acceptedBytes.Length; i++) Assert.Equal(acceptedBytes[i], final[i]);
                }
                finally { fresh.Close(); }
                Assert.Equal(0, tail.Held);
                Assert.Empty(Directory.GetFiles(Path.Combine(root.Path, binding.ExecutionId, "inventory"), "*.seal-*.tmp"));
            }
        }
    }
}
