// ◆ Full-fold controls and exact selective answers over the same emitted, pinned history bytes.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    public sealed class HistorySelectionUnitTest
    {
        // [Constraint] Established against the original full Fold: sparse sequences, lowered high water, replacement of
        //   a Completed command by Uncertain, and repeated lifecycle identities.
        [Fact]
        public void OriginalFold_RetainsLatestCommandAndEveryRepeatedFact()
        {
            var sample = new HistoryQuerySpecimen();
            HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, sample.Log, sample.Binding);
            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal(HistoryFieldView.Of(sample.Expected), HistoryFieldView.Of(fold.Record));
            Assert.Equal(sample.Head.Revision, fold.Revision);
            Assert.Equal(sample.Head.TailDigest, fold.TailDigest);
            Assert.Equal(2, fold.Record.Commands.Length);
            Assert.Equal(2, fold.Record.Events.Length);
            Assert.Equal(9000, fold.Record.CommandHighWater);
        }

        [Fact]
        public void OriginalFold_RejectsDamageBeforeAndAfterKnownMatches()
        {
            var sample = new HistoryQuerySpecimen();
            foreach (int index in new[] { 0, sample.Log.Length - 1 })
            {
                byte[] changed = (byte[])sample.Log.Clone();
                changed[index] ^= 1;
                HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, changed, sample.Binding);
                Assert.Equal(HistoryFrameStatus.Corrupt, fold.Status);
                Assert.Null(fold.Record);
            }
        }

        [Fact]
        public void Select_HeaderAndExactKeys_PreserveTypedValuesAndAgreeWithTheFullFold()
        {
            var sample = new HistoryQuerySpecimen();
            HistoryFold full = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, sample.Log, sample.Binding);
            Assert.Equal(HistoryFieldView.Of(sample.Expected), HistoryFieldView.Of(full.Record));
            foreach (HistorySelection selection in Selections())
            {
                HistorySelected found = HistoryFormat.Select(sample.Log, sample.Binding, sample.Head, selection);
                Assert.Equal(HistoryFrameStatus.Valid, found.Status);
                Assert.True(found.SelectionEstablished);
                Assert.Same(sample.Head, found.Head);
                ImmutableArray<CommandFact> commands = selection.Kind == HistorySelectionKind.CommandSequence
                    ? ImmutableArray.Create(sample.Expected.Commands[0]) : ImmutableArray<CommandFact>.Empty;
                ImmutableArray<LifecycleFact> events = selection.Kind == HistorySelectionKind.FactIdentity
                    ? ImmutableArray.Create(sample.Expected.Events[1]) : ImmutableArray<LifecycleFact>.Empty;
                var expected = new HistoryRecord(sample.Binding, sample.Head.Revision, sample.Expected.Activation, commands,
                    9000, events, sample.Expected.Terminal, sample.Expected.RecordingClosure);
                Assert.Equal(HistoryFieldView.Of(expected), HistoryFieldView.Of(SelectedRecord(found)));
                if (found.Command != null) Assert.Equal(CommandStage.Uncertain, found.Command.Stage);
                if (found.Fact != null) Assert.Equal(ObservedEffect.Failed, found.Fact.Effect);
            }
        }

        [Fact]
        public void Select_AbsentKeysAndHeaderPins_RequireTheEntireValidPrefix()
        {
            var sample = new HistoryQuerySpecimen();
            foreach (HistorySelection selection in new[] {
                new HistorySelection(HistorySelectionKind.CommandSequence, -99, null),
                new HistorySelection(HistorySelectionKind.FactIdentity, 0, "absent"),
                new HistorySelection(HistorySelectionKind.FactIdentity, 0, "Repeat") })
            {
                HistorySelected absent = HistoryFormat.Select(sample.Log, sample.Binding, sample.Head, selection);
                Assert.Equal(HistoryFrameStatus.Valid, absent.Status);
                Assert.True(absent.SelectionEstablished);
                Assert.Null(absent.Command);
                Assert.Null(absent.Fact);
                foreach (int index in new[] { 0, sample.Log.Length - 1 })
                {
                    byte[] damaged = (byte[])sample.Log.Clone();
                    damaged[index] ^= 1;
                    AssertFailure(damaged, sample.Binding, sample.Head, selection, HistoryFrameStatus.Corrupt);
                }
            }
            foreach (HistoryHead wrong in new[] {
                new HistoryHead(sample.Head.Revision - 1, sample.Log.Length, sample.Head.TailDigest),
                new HistoryHead(sample.Head.Revision, sample.Log.Length - 1, sample.Head.TailDigest),
                new HistoryHead(sample.Head.Revision, sample.Log.Length, HistoryFormat.GenesisDigest) })
                AssertFailure(sample.Log, sample.Binding, wrong, Selections()[0], HistoryFrameStatus.Corrupt);
            AssertFailure(sample.Log, HistorySpecimen.Binding("C:\\history-query", "foreign"), sample.Head, Selections()[0], HistoryFrameStatus.Foreign);
            HistorySelected empty = HistoryFormat.Select(new byte[0], sample.Binding, new HistoryHead(0, 0, HistoryFormat.GenesisDigest), Selections()[0]);
            Assert.Equal(HistoryFrameStatus.Valid, empty.Status);
            Assert.True(empty.SelectionEstablished);
            Assert.Null(empty.Activation);
        }

        [Fact]
        public void Select_RejectsDamageAfterAMatch_AndMalformedUnselectedBodyOrRepeatedHeaderParts()
        {
            var sample = new HistoryQuerySpecimen();
            foreach (HistorySelection selection in Selections())
            {
                byte[] damaged = (byte[])sample.Log.Clone();
                damaged[damaged.Length - 1] ^= 1;
                AssertFailure(damaged, sample.Binding, sample.Head, selection, HistoryFrameStatus.Corrupt);
            }
            var invalid = new List<HistoryDelta> {
                sample.Deltas[0],
                new HistoryDelta(null, null, 0, null, sample.Expected.Terminal, null),
                new HistoryDelta(null, null, 0, null, null, sample.Expected.RecordingClosure)
            };
            foreach (HistoryDelta delta in invalid)
            {
                HistoryHead head;
                byte[] log = sample.Append(delta, out head);
                Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, sample.Binding).Status);
                foreach (HistorySelection selection in Selections()) AssertFailure(log, sample.Binding, head, selection, HistoryFrameStatus.Corrupt);
            }
            foreach (bool trailing in new[] { false, true })
            {
                HistoryHead head;
                byte[] log = sample.MalformedSuffix(trailing, out head);
                // [Constraint] The chunk chain is valid; the body's invalid presence/trailing byte fails.
                Assert.NotNull(head.TailDigest);
                Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, sample.Binding).Status);
                foreach (HistorySelection selection in Selections()) AssertFailure(log, sample.Binding, head, selection, HistoryFrameStatus.Corrupt);
            }
            HistoryHead missingActivation;
            byte[] missing = HistorySpecimen.Chain(sample.Binding, new[] { sample.Deltas[1] }, out missingActivation);
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, missing, sample.Binding).Status);
            foreach (HistorySelection selection in Selections()) AssertFailure(missing, sample.Binding, missingActivation, selection, HistoryFrameStatus.Corrupt);
        }

        [Fact]
        public void Select_HistoricalAndMixedVersionBytes_KeepTheirOriginalFieldsAndDigests()
        {
            ExecutionBinding oldBinding = HistorySpecimen.Binding("C:\\history-root", "exec-v2");
            byte[] old = Version2HistoryLog.Log();
            byte[] retained = (byte[])old.Clone();
            var head = new HistoryHead(7, old.Length, Version2HistoryLog.TailDigest);
            HistorySelected oldHeader = HistoryFormat.Select(old, oldBinding, head, Selections()[0]);
            HistoryRecord expected = HistorySpecimen.Version2(oldBinding);
            Assert.Equal(HistoryFrameStatus.Valid, oldHeader.Status);
            Assert.Equal(HistoryFieldView.Of(expected.Activation), HistoryFieldView.Of(oldHeader.Activation));
            foreach (CommandFact command in expected.Commands)
            {
                HistorySelected found = HistoryFormat.Select(old, oldBinding, head,
                    new HistorySelection(HistorySelectionKind.CommandSequence, command.Admission.Reference.Sequence, null));
                Assert.Equal(HistoryFrameStatus.Valid, found.Status);
                var wanted = new HistoryRecord(oldBinding, 7, expected.Activation, ImmutableArray.Create(command), expected.CommandHighWater,
                    ImmutableArray<LifecycleFact>.Empty, expected.Terminal, expected.RecordingClosure);
                Assert.Equal(HistoryFieldView.Of(wanted), HistoryFieldView.Of(SelectedRecord(found)));
            }
            string identity = "later-\0-\uD800";
            HistoryDelta later = HistorySpecimen.FactDelta(identity, 8);
            byte[] suffix = HistoryFormat.EncodeRevision(oldBinding, 8, later, Version2HistoryLog.TailDigest);
            string digest = HistoryFormat.InspectChunks(suffix, 8, Version2HistoryLog.TailDigest).TailDigest;
            byte[] mixed = HistoryQuerySpecimen.Join(old, suffix);
            HistorySelected fact = HistoryFormat.Select(mixed, oldBinding, new HistoryHead(8, mixed.Length, digest),
                new HistorySelection(HistorySelectionKind.FactIdentity, 0, identity));
            Assert.Equal(HistoryFrameStatus.Valid, fact.Status);
            Assert.Equal(identity, fact.Fact.Identity);
            Assert.Equal(retained, old);
            Assert.Equal(Version2HistoryLog.Log(), old);
            var priorBinding = new ExecutionBinding(new StorageRoot(@"C:\MW\t\n26\s\mega-sr-8b64c34e47134efe9776db4fe5229578\data"),
                "c989df3fac31e8104bbc03e27db3d546fc065d772adcc1fc6c2c0becd368034e", "6278497a594323712298cff89336aea044da42bbf459b26e5989ec2a8208fef1");
            byte[] prior = PriorReadSelectionBytes.Log();
            HistoryHead priorHead = HistoryFormat.DecodeHead(PriorReadSelectionBytes.Head(), priorBinding).Head;
            HistorySelected priorCommand = HistoryFormat.Select(prior, priorBinding, priorHead,
                new HistorySelection(HistorySelectionKind.CommandSequence, 1, null));
            Assert.Equal(HistoryFrameStatus.Valid, priorCommand.Status);
            Assert.NotNull(priorCommand.Command);
            Assert.Null(priorCommand.Command.Admission.Meaning.ReadSelection);
            Assert.Equal(PriorReadSelectionBytes.Log(), prior);
        }

        [Fact]
        public void Select_MultiChunkRevision_PreservesExactUtf16AndLatestStoredSpelling()
        {
            var sample = new HistoryQuerySpecimen();
            string identity = new string('x', HistoryFormat.ChunkPayloadMax) + "\uDC00";
            HistoryDelta large = HistorySpecimen.FactDelta(identity, 8);
            var alias = new ExecutionBinding(sample.Binding.Root, "EXEC-QUERY", sample.Binding.ActivationId);
            byte[] suffix = HistoryFormat.EncodeRevision(alias, 8, large, sample.Head.TailDigest);
            Assert.True(suffix.Length > HistoryFormat.ChunkPayloadMax);
            byte[] log = HistoryQuerySpecimen.Join(sample.Log, suffix);
            var head = new HistoryHead(8, log.Length, HistoryFormat.InspectChunks(suffix, 8, sample.Head.TailDigest).TailDigest);
            HistorySelected header = HistoryFormat.Select(log, sample.Binding, head, Selections()[0]);
            Assert.Equal(HistoryFrameStatus.Valid, header.Status);
            Assert.Equal("EXEC-QUERY", header.Binding.ExecutionId);
            Assert.Equal("exec-query", header.Activation.Binding.ExecutionId);
            Assert.Null(header.Command);
            Assert.Null(header.Fact);
            HistorySelected found = HistoryFormat.Select(log, sample.Binding, head, new HistorySelection(HistorySelectionKind.FactIdentity, 0, identity));
            Assert.Equal(HistoryFrameStatus.Valid, found.Status);
            Assert.Equal(identity, found.Fact.Identity);
            Assert.Equal(9000, found.CommandHighWater);
            HistoryFold full = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, sample.Binding);
            Assert.Equal(HistoryFrameStatus.Valid, full.Status);
            Assert.Equal(3, full.Record.Events.Length);
            Assert.Equal(full.Record.Events[2].Identity, found.Fact.Identity);
            HistoryHead nullHead;
            byte[] nullIdentity = sample.Append(HistorySpecimen.FactDelta(null, 8), out nullHead);
            HistorySelected nullFact = HistoryFormat.Select(nullIdentity, sample.Binding, nullHead,
                new HistorySelection(HistorySelectionKind.FactIdentity, 0, null));
            Assert.Equal(HistoryFrameStatus.Valid, nullFact.Status);
            Assert.NotNull(nullFact.Fact);
            Assert.Null(nullFact.Fact.Identity);
        }

        private static HistorySelection[] Selections()
        {
            return new[] { new HistorySelection(HistorySelectionKind.Header, 0, null),
                new HistorySelection(HistorySelectionKind.CommandSequence, 7, null),
                new HistorySelection(HistorySelectionKind.FactIdentity, 0, "repeat") };
        }

        // [Constraint] The admitted codec can store a first command without Admission or Reference. The original
        //   full Fold retains that value. Its later array replacement still assumes keys; HistoryFormat.Select does not
        //   repair that old limitation or turn a missing key into a fabricated sequence/Corrupt/established absence.
        [Fact]
        public void Select_KeylessCommandKeepsHeaderValidWithoutInventingAnExactAbsence()
        {
            var sample = new HistoryQuerySpecimen();
            foreach (CommandAdmission admission in new CommandAdmission[] { null,
                new CommandAdmission(null, null, EffectiveClassification.Neutral, null, 2) })
            {
                var command = new CommandFact(admission, CommandStage.Admitted, null, null, UncertaintyKind.None, null, ContinuationKind.Continue, 0, 2);
                HistoryHead head;
                byte[] log = HistorySpecimen.Chain(sample.Binding, new[] { sample.Deltas[0], new HistoryDelta(null, command, 9000, null, null, null) }, out head);
                HistoryFold full = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, sample.Binding);
                Assert.Equal(HistoryFrameStatus.Valid, full.Status);
                Assert.Single(full.Record.Commands);
                HistorySelected header = HistoryFormat.Select(log, sample.Binding, head, Selections()[0]);
                Assert.Equal(HistoryFrameStatus.Valid, header.Status);
                Assert.True(header.SelectionEstablished);
                HistorySelected fact = HistoryFormat.Select(log, sample.Binding, head, Selections()[2]);
                Assert.Equal(HistoryFrameStatus.Valid, fact.Status);
                Assert.True(fact.SelectionEstablished);
                HistorySelected lookup = HistoryFormat.Select(log, sample.Binding, head, new HistorySelection(HistorySelectionKind.CommandSequence, 123, null));
                Assert.Equal(HistoryFrameStatus.Valid, lookup.Status);
                Assert.False(lookup.SelectionEstablished);
                Assert.Null(lookup.Command);
                Assert.Equal(9000, lookup.CommandHighWater);
            }
        }

        private static HistoryRecord SelectedRecord(HistorySelected found)
        {
            return new HistoryRecord(found.Binding, found.Head.Revision, found.Activation,
                found.Command == null ? ImmutableArray<CommandFact>.Empty : ImmutableArray.Create(found.Command), found.CommandHighWater,
                found.Fact == null ? ImmutableArray<LifecycleFact>.Empty : ImmutableArray.Create(found.Fact), found.Terminal, found.RecordingClosure);
        }

        private static void AssertFailure(byte[] log, ExecutionBinding binding, HistoryHead head, HistorySelection selection, HistoryFrameStatus status)
        {
            HistorySelected found = HistoryFormat.Select(log, binding, head, selection);
            Assert.Equal(status, found.Status);
            Assert.Null(found.Head);
            Assert.Null(found.Binding);
            Assert.Null(found.Activation);
            Assert.Null(found.Command);
            Assert.Null(found.Fact);
            Assert.Null(found.Terminal);
            Assert.Null(found.RecordingClosure);
            Assert.Equal(0, found.CommandHighWater);
            Assert.False(found.SelectionEstablished);
        }
    }
}
