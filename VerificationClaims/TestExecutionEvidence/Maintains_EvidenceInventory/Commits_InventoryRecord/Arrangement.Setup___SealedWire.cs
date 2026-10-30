//◆ Arrangement for the native streamed manifest7 seal cases: declared wire fixtures and source pieces, the bound
//◆  handoff, and emitting and opening the seal. It establishes no real ER/pure join (the Box test owns that).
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
    internal static class SealedWire
    {
        internal static InventoryDelta EmptyDelta(Handoff handoff = null, InventoryHandoffBasis basis = null)
        {
            return new InventoryDelta(ImmutableArray<ProducerSummary>.Empty, ImmutableArray<ItemSummary>.Empty,
                ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty, 0,
                ImmutableArray<JobSummary>.Empty, handoff, null, ImmutableArray<CleanupDuty>.Empty, null,
                ImmutableArray<InventoryUseAppend>.Empty, basis);
        }
        internal static SealedExecution WireExecution(ExecutionBinding binding, long? commands = 0, long lifecycle = 0)
        {
            var policy = new FrozenPolicyResolution(FrozenPolicyKind.Unavailable, null, null, InvalidSettingsReason.None);
            var activation = new ActivationSnapshot(binding, "unit-wire", new ExternalReferences("run", null, ""),
                new LifecycleSettings(TimeSpan.FromMinutes(1), false, 3, true), policy, null, InventorySpecimen.Time(1),
                1, "wire-meaning", 1);
            var terminal = new TerminalSnapshot("terminal", TerminalOutcome.Failed, 0, 2, InventorySpecimen.Time(2),
                new TerminalBasis(BasisKind.Lifecycle, "normal-end"));
            return new SealedExecution(new ExecutionHistoryPin(binding, 3, 123, new string('b', 64)),
                new ExecutionSummary(activation, terminal, new CommandRecordingClosure(3, InventorySpecimen.Time(3)),
                    commands, 0, lifecycle, null, true));
        }
        internal static byte[][] SourcePieces(SealedExecution execution)
        {
            var gap = new EvidenceGap("unit-baseline", new EvidenceObligation(EvidenceSourceKind.ResourceSeries,
                EvidenceRequirement.Required, null), EvidenceRequirement.Required, GapKind.SourceNeverStarted,
                null, null, null, null);
            return new[]
            {
                InventoryFormat.EncodeSourceCount(0), InventoryFormat.EncodeSourceCount(0), InventoryFormat.EncodeSourceCount(0),
                InventoryFormat.EncodeSourcePolicy(execution.Summary.Activation.Policy, null, Completeness.Incomplete),
                InventoryFormat.EncodeSourceCount(1), InventoryFormat.EncodeSourceGap(gap), InventoryFormat.EncodePinnedExecution(execution)
            };
        }
        internal static SourceAnswer Open(InventoryCommitter inventory, ExecutionBinding binding, MonotonicCut cut)
        {
            SourceReadCursor cursor = null;
            try
            {
                for (int attempt = 0; attempt < 128; attempt++)
                {
                    SourceAnswer answer = inventory.OpenSource(new OpenSourceRequest(binding, null,
                        new SourceReadWorkBudget(16L << 20), cursor, cut), CancellationToken.None);
                    SourceReadCursor previous = cursor;
                    cursor = answer.Progress == null ? null : answer.Progress.Continuation;
                    if (previous != null && (cursor == null || previous.Token != cursor.Token)) inventory.ReleaseSourceRead(previous);
                    if (answer.Status != SourceStatus.Scanning) return answer;
                    Assert.NotNull(cursor);
                }
                throw new InvalidOperationException("test source traversal watchdog");
            }
            finally { inventory.ReleaseSourceRead(cursor); }
        }
        internal static InventoryHead EstablishHandoff(InventoryStore store, WriterGrant grant, MonotonicCut cut)
        {
            var empty = new InventoryHead(0, 0, InventoryFormat.GenesisDigest);
            var handoff = new Handoff("terminal", 0, 1, grant.Epoch);
            InventoryCommit initial = store.Commit(grant, grant.Binding, empty,
                InventoryFormat.EncodeFrame(grant.Binding, 1, EmptyDelta(handoff,
                    new InventoryHandoffBasis(handoff, empty, true)), empty.TailDigest), cut, CancellationToken.None);
            Assert.Equal(InventoryCommitStatus.Committed, initial.Status);
            return initial.Head;
        }
        internal static void Emit(IInventorySealWrite writer, byte[][] pieces)
        {
            Assert.Equal(InventoryCommitStatus.Committed, writer.Append(InventoryFormat.EncodeSealDeltaBeforeSource()));
            Assert.Equal(InventoryCommitStatus.Committed, writer.BeginSource());
            foreach (byte[] piece in pieces) Assert.Equal(InventoryCommitStatus.Committed, writer.Append(piece));
            Assert.Equal(InventoryCommitStatus.Committed, writer.EndSource());
        }

    }
}
