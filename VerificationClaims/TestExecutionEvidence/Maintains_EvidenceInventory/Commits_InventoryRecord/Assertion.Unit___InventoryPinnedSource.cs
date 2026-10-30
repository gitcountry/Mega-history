// ◆ EI native source + exact ER caller controls. The declared ER neighbor is not a real ER write/validation proof.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    public sealed class InventoryPinnedSourceUnitTest
    {
        private static readonly SourceReadWorkBudget Work = new SourceReadWorkBudget(16L << 20);
        private static readonly SourceReadPageBudget Page = new SourceReadPageBudget(1, 1L << 20);
        // [Constraint] explicit experimental own-unit composition; no shipping/physical heap claim.
        private static SourceReadAdmissionLimits Limits(int reads = 4, long perRead = 8L << 20, long decoded = 1L << 20)
        { return new SourceReadAdmissionLimits(reads, perRead, perRead * 8, decoded, TimeSpan.FromSeconds(30)); }
        private static ImmutableArray<CommandFact> Commands()
        {
            var first = new CommandFact(new CommandAdmission(new CommandReference("exec-1", "first-\uD800", 7), null,
                EffectiveClassification.Blocking, InventorySpecimen.Time(11), 2), CommandStage.Admitted, null, null,
                UncertaintyKind.None, null, ContinuationKind.Continue, 0, 2);
            var second = new CommandFact(new CommandAdmission(new CommandReference("exec-1", "second", 9), null,
                EffectiveClassification.ContinuationPermitted, InventorySpecimen.Time(12, false), 3), CommandStage.Admitted,
                null, null, UncertaintyKind.None, null, ContinuationKind.Continue, 0, 3);
            return ImmutableArray.Create(first, second);
        }
        private static InventoryCommitter Reader(OwnedInventoryRoot root, ScriptedWriteTail tail,
            UndeliveredTimerClock clock, PinnedSourceHistory history, SourceReadAdmissionLimits limits)
        { return new InventoryCommitter(history, null, null, null, null, null, new InventoryStore(root.Root, tail, clock), clock, limits); }
        private static SealedExecution Establish(OwnedInventoryRoot root, ScriptedWriteTail tail,
            UndeliveredTimerClock clock, MonotonicCut cut)
        {
            var binding = InventorySpecimen.Binding(root.Path);
            var grant = new WriterGrant(binding, "holder", 1, "fence", GrantPurpose.Live);
            var store = new InventoryStore(root.Root, tail, clock);
            InventoryHead head = SealedWire.EstablishHandoff(store, grant, cut);
            SealedExecution execution = SealedWire.WireExecution(binding, 2);
            InventoryCommitStatus? failure;
            IInventorySealWrite writer = store.BeginSeal(grant, binding, head, 0, InventorySealMemory.Control(binding),
                cut, CancellationToken.None, out failure);
            Assert.Null(failure); Assert.NotNull(writer);
            try
            {
                SealedWire.Emit(writer, SealedWire.SourcePieces(execution));
                Assert.Equal(InventoryCommitStatus.Committed, writer.Complete().Status);
            }
            finally { writer.Close(); }
            Assert.Equal(0, tail.Held);
            return execution;
        }
        private static SourceManifest Open(InventoryCommitter reader, ExecutionBinding binding, MonotonicCut cut)
        {
            SourceAnswer answer = reader.OpenSource(new OpenSourceRequest(binding, null, Work, null, cut), CancellationToken.None);
            Assert.Equal(SourceStatus.Opened, answer.Status); Assert.NotNull(answer.Manifest);
            return answer.Manifest;
        }
        private static SourcePageAnswer Read(InventoryCommitter reader, SealedSourceReference source, MonotonicCut cut,
            SourceReadCursor cursor = null)
        { return reader.ReadSourcePage(new ReadSourcePageRequest(source, SealedSourceList.Commands, 0, Page, Work, cursor, cut), CancellationToken.None); }

        [Fact]
        public void PinnedSource_TwoSlotsButOnlyOneReadOfBytes_RefusesWhileHeld_ThenReleaseRestoresTheSameRows()
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = new UndeliveredTimerClock(); var tail = new ScriptedWriteTail();
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));
                SealedExecution execution = Establish(root, tail, clock, cut);
                var commands = Commands(); var history = new PinnedSourceHistory(execution.Pin, commands);
                const long perRead = 8L << 20;
                long fixedCharge = new InventoryReadMemory(Limits(reads: 2)).RetainedBytes;
                var limits = new SourceReadAdmissionLimits(2, perRead, perRead + fixedCharge,
                    1L << 20, TimeSpan.FromSeconds(30));
                InventoryCommitter reader = Reader(root, tail, clock, history, limits);
                SourceManifest source = Open(reader, execution.Pin.Binding, cut);
                SourcePageAnswer first = Read(reader, source.Reference, cut);
                SourceReadCursor firstCursor = first.Page == null ? first.Progress == null ? null :
                    first.Progress.Continuation : first.Page.Continuation;
                SourceReadCursor pressureCursor = null;
                try
                {
                    Assert.Equal(SourcePageStatus.Page, first.Status); Assert.Equal(SourcePageEnd.More, first.Page.End);
                    Assert.Equal(SealFieldView.Of(commands[0]), SealFieldView.Of(Assert.Single(first.Page.Commands)));
                    Assert.True(history.Held);
                    SourcePageAnswer pressure = Read(reader, source.Reference, cut);
                    pressureCursor = pressure.Page == null ? pressure.Progress == null ? null :
                        pressure.Progress.Continuation : pressure.Page.Continuation;
                    Assert.Equal(SourcePageStatus.Unavailable, pressure.Status);
                    Assert.Equal(SourceReadIssue.ReaderCapacity, pressure.Issue); Assert.Null(pressure.Page);
                    Assert.Equal(1, history.Calls);
                }
                finally { reader.ReleaseSourceRead(pressureCursor); reader.ReleaseSourceRead(firstCursor); }
                Assert.False(history.Held); Assert.Equal(1, history.Releases);
                SourcePageAnswer healthy = Read(reader, source.Reference, cut);
                SourceReadCursor healthyCursor = healthy.Page == null ? healthy.Progress == null ? null :
                    healthy.Progress.Continuation : healthy.Page.Continuation;
                SourceReadCursor lastCursor = null;
                try
                {
                    Assert.Equal(SourcePageStatus.Page, healthy.Status); Assert.Equal(SourcePageEnd.More, healthy.Page.End);
                    Assert.Equal(SealFieldView.Of(commands[0]), SealFieldView.Of(Assert.Single(healthy.Page.Commands)));
                    SourcePageAnswer last = Read(reader, source.Reference, cut, healthyCursor);
                    lastCursor = last.Page == null ? last.Progress == null ? null : last.Progress.Continuation : last.Page.Continuation;
                    Assert.Equal(SourcePageStatus.Page, last.Status); Assert.Equal(SourcePageEnd.Complete, last.Page.End);
                    Assert.Equal(SealFieldView.Of(commands[1]), SealFieldView.Of(Assert.Single(last.Page.Commands)));
                    Assert.Null(last.Page.Continuation); Assert.False(history.Held); Assert.Equal(2, history.Releases);
                    Assert.Equal(0, tail.Held);
                }
                finally { reader.ReleaseSourceRead(lastCursor); reader.ReleaseSourceRead(healthyCursor); }
            }
        }

        [Fact]
        public void PinnedSource_PinAloneEstablishesNoSelectedFact_ThenExactOriginalPagesMakeProgressAndRelease()
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = new UndeliveredTimerClock(); var tail = new ScriptedWriteTail();
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));
                SealedExecution execution = Establish(root, tail, clock, cut);
                var commands = Commands(); var history = new PinnedSourceHistory(execution.Pin, commands) { Unavailable = true };
                InventoryCommitter reader = Reader(root, tail, clock, history, Limits());
                SourceManifest source = Open(reader, execution.Pin.Binding, cut);
                Assert.Equal(2, source.Counts.Commands);
                SourcePageAnswer unknown = Read(reader, source.Reference, cut);
                Assert.Equal(SourcePageStatus.Unavailable, unknown.Status); Assert.Null(unknown.Page);
                Assert.Equal(1, history.Calls); Assert.False(history.Held);
                history.Unavailable = false;
                SourcePageAnswer first = Read(reader, source.Reference, cut);
                Assert.Equal(SourcePageStatus.Page, first.Status); Assert.Equal(0, first.Page.FromIndex);
                Assert.Equal(SealFieldView.Of(commands[0]), SealFieldView.Of(Assert.Single(first.Page.Commands)));
                Assert.Equal(SourcePageEnd.More, first.Page.End); Assert.True(history.Held);
                Assert.InRange(history.Last.WorkBudget.MaxInputBytes, 1, Work.MaxInputBytes - 1);
                Assert.Equal(long.MaxValue, history.Last.PageBudget.MaxPayloadBytes);
                SourcePageAnswer second = Read(reader, source.Reference, cut, first.Page.Continuation);
                Assert.Equal(SourcePageStatus.Page, second.Status); Assert.Equal(1, second.Page.FromIndex);
                Assert.Equal(SealFieldView.Of(commands[1]), SealFieldView.Of(Assert.Single(second.Page.Commands)));
                Assert.Equal(SourcePageEnd.Complete, second.Page.End); Assert.Null(second.Page.Continuation);
                Assert.False(history.Held); Assert.Equal(1, history.Releases); Assert.Equal(0, tail.Held);
            }
        }

        [Fact]
        public void PinnedSource_IncomingDecodedAllowanceIsAdmittedBeforeHistory_AndTheSameSourceReadsWithAdequateRoom()
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = new UndeliveredTimerClock(); var tail = new ScriptedWriteTail();
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));
                SealedExecution execution = Establish(root, tail, clock, cut);
                var history = new PinnedSourceHistory(execution.Pin, Commands());
                InventoryCommitter narrow = Reader(root, tail, clock, history, Limits(perRead: 256L << 10, decoded: 256L << 10));
                // [Constraint] the real source/header qualification fits this narrow allowance.
                SourceManifest source = Open(narrow, execution.Pin.Binding, cut);
                SourcePageAnswer refused = Read(narrow, source.Reference, cut);
                Assert.Equal(SourcePageStatus.Unavailable, refused.Status); Assert.Equal(SourceReadIssue.ReaderCapacity, refused.Issue);
                Assert.Null(refused.Page); Assert.Equal(0, history.Calls);
                InventoryCommitter adequate = Reader(root, tail, clock, history, Limits());
                SourcePageAnswer healthy = Read(adequate, source.Reference, cut);
                Assert.Equal(SourcePageStatus.Page, healthy.Status); Assert.Single(healthy.Page.Commands);
                Assert.Equal(1, history.Calls); adequate.ReleaseSourceRead(healthy.Page.Continuation);
                Assert.False(history.Held); Assert.Equal(0, tail.Held);
            }
        }

        [Fact]
        public void PinnedSource_AHeldForeignContinuationOccupiesTheOwnerSlot_AndCorruptPrefixIsNeverASecondPage()
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = new UndeliveredTimerClock(); var tail = new ScriptedWriteTail();
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));
                SealedExecution execution = Establish(root, tail, clock, cut);
                var history = new PinnedSourceHistory(execution.Pin, Commands());
                InventoryCommitter reader = Reader(root, tail, clock, history, Limits(reads: 1));
                SourceManifest source = Open(reader, execution.Pin.Binding, cut);
                SourcePageAnswer first = Read(reader, source.Reference, cut);
                Assert.Equal(SourcePageStatus.Page, first.Status); Assert.True(history.Held);
                SourcePageAnswer capacity = Read(reader, source.Reference, cut);
                Assert.Equal(SourcePageStatus.Unavailable, capacity.Status); Assert.Equal(SourceReadIssue.ReaderCapacity, capacity.Issue);
                Assert.Equal(1, history.Calls);
                string path = Path.Combine(root.Path, execution.Pin.Binding.ExecutionId, "inventory", "log");
                byte[] original = File.ReadAllBytes(path); byte[] damaged = (byte[])original.Clone(); damaged[damaged.Length - 1] ^= 1;
                File.WriteAllBytes(path, damaged);
                SourcePageAnswer corrupt = Read(reader, source.Reference, cut, first.Page.Continuation);
                Assert.Equal(SourcePageStatus.Unavailable, corrupt.Status); Assert.Null(corrupt.Page);
                Assert.Equal(1, history.Calls); Assert.False(history.Held);
                File.WriteAllBytes(path, original);
                SourcePageAnswer restored = Read(reader, source.Reference, cut);
                Assert.Equal(SourcePageStatus.Page, restored.Status); Assert.Equal(0, restored.Page.FromIndex);
                reader.ReleaseSourceRead(restored.Page.Continuation);
                Assert.False(history.Held); Assert.Equal(0, tail.Held);
                Assert.Empty(Directory.GetFiles(Path.Combine(root.Path, execution.Pin.Binding.ExecutionId, "inventory"), "*.seal-*.tmp"));
            }
        }
    }
}
