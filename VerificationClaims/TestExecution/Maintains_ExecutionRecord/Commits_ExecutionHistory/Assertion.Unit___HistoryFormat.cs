// ◆ Unit cases for HistoryFormat: lossless chunked revisions folded back, chain and head validation, size measure and
//   digests; pure, no store or clock.
using System;
using System.Collections.Generic;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    public sealed class HistoryFormatUnitTest
    {
        private static readonly ExecutionBinding Binding = HistorySpecimen.Binding("C:\\history-root", "exec-1");

        [Fact]
        public void Fold_RebuildsEveryFieldUnchanged_FromChainedRevisions()
        {
            HistoryHead head;
            byte[] log = HistorySpecimen.Chain(Binding, HistorySpecimen.FullDeltas(Binding), out head);
            HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, Binding);
            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal(7, fold.Revision);
            Assert.Equal(head.TailDigest, fold.TailDigest);
            AssertSameFields(HistoryFieldView.Of(HistorySpecimen.Full(Binding, 7)), HistoryFieldView.Of(fold.Record));
        }

        // [Constraint] folding in two parts from the intermediate revision and digest gives the same record.
        [Fact]
        public void Fold_ContinuesFromAnIntermediateRevision()
        {
            HistoryDelta[] deltas = HistorySpecimen.FullDeltas(Binding);
            HistoryHead firstHead;
            byte[] first = HistorySpecimen.Chain(Binding, new[] { deltas[0], deltas[1], deltas[2] }, out firstHead);
            HistoryHead fullHead;
            byte[] all = HistorySpecimen.Chain(Binding, deltas, out fullHead);
            HistoryFold partial = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, first, Binding);
            byte[] rest = new byte[all.Length - first.Length];
            Array.Copy(all, first.Length, rest, 0, rest.Length);
            HistoryFold continued = HistoryFormat.Fold(partial.Record, partial.Revision, partial.TailDigest, rest, Binding);
            Assert.Equal(HistoryFrameStatus.Valid, continued.Status);
            Assert.Equal(fullHead.TailDigest, continued.TailDigest);
            AssertSameFields(HistoryFieldView.Of(HistorySpecimen.Full(Binding, 7)), HistoryFieldView.Of(continued.Record));
        }

        // [Constraint] a revision whose body exceeds one chunk spans several chunks and folds back whole.
        [Fact]
        public void EncodeRevision_SpansChunks_WhenBodyExceedsOneChunk()
        {
            var large = HistorySpecimen.FactDelta(new string('x', HistoryFormat.ChunkPayloadMax), 2);
            HistoryHead head;
            byte[] log = HistorySpecimen.Chain(Binding, new[] { HistorySpecimen.ActivationDelta(Binding, "m"), large }, out head);
            Assert.True(log.Length > 2 * HistoryFormat.ChunkPayloadMax);
            HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, Binding);
            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal(HistoryFormat.ChunkPayloadMax, fold.Record.Events[0].Identity.Length);
        }

        [Fact]
        public void MeasureRevision_EqualsTheEncodedBodySize()
        {
            HistoryDelta[] deltas = HistorySpecimen.FullDeltas(Binding);
            for (int i = 0; i < deltas.Length; i++)
            {
                byte[] chunks = HistoryFormat.EncodeRevision(Binding, i + 1, deltas[i], HistoryFormat.GenesisDigest);
                long measured = HistoryFormat.MeasureRevision(Binding, deltas[i]);
                int frames = (int)Math.Max(1, (measured + HistoryFormat.ChunkPayloadMax - 1) / HistoryFormat.ChunkPayloadMax);
                Assert.Equal(chunks.Length - (long)frames * HistoryFormat.ChunkHeaderBytes, measured);
            }
        }

        // [Constraint] a changed byte, a missing tail, a wrong predecessor or a revision gap is refused; nothing of it
        //   is folded.
        [Fact]
        public void Fold_AnswersCorrupt_ForChangedBytesTruncationBrokenChainOrGap()
        {
            HistoryHead head;
            byte[] log = HistorySpecimen.Chain(Binding, HistorySpecimen.FullDeltas(Binding), out head);
            for (int i = 0; i < log.Length; i += 61)
            {
                byte[] changed = (byte[])log.Clone();
                changed[i] ^= 0x5A;
                HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, changed, Binding);
                Assert.True(fold.Status != HistoryFrameStatus.Valid, "byte " + i + " was accepted");
                Assert.Null(fold.Record);
            }
            byte[] torn = new byte[log.Length - 1];
            Array.Copy(log, torn, torn.Length);
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, torn, Binding).Status);
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, new string('1', 64), log, Binding).Status);
            byte[] second = HistoryFormat.EncodeRevision(Binding, 2, HistorySpecimen.FactDelta("f", 2), HistoryFormat.GenesisDigest);
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, second, Binding).Status);
        }

        // [Constraint] revision 1 must carry the activation and no later revision may.
        [Fact]
        public void Fold_AnswersCorrupt_WhenActivationIsMissingAtRevisionOneOrRepeatedLater()
        {
            HistoryHead head;
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, HistorySpecimen.Chain(Binding, new[] { HistorySpecimen.FactDelta("f", 1) }, out head), Binding).Status);
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, HistorySpecimen.Chain(Binding, new[] { HistorySpecimen.ActivationDelta(Binding, "m"), HistorySpecimen.ActivationDelta(Binding, "n") }, out head), Binding).Status);
        }

        // [Constraint] ruling: a revision carrying a terminal or a closure when one is already committed is damage,
        //   Corrupt like a repeated activation, never silently ignored.
        [Fact]
        public void Fold_AnswersCorrupt_ForASecondTerminalOrASecondClosure()
        {
            HistoryDelta[] deltas = HistorySpecimen.FullDeltas(Binding);
            HistoryRecord full = HistorySpecimen.Full(Binding, 7);
            var secondTerminal = new HistoryDelta(null, null, 0, null, full.Terminal, null);
            var secondClosure = new HistoryDelta(null, null, 0, null, null, full.RecordingClosure);
            foreach (HistoryDelta extra in new[] { secondTerminal, secondClosure })
            {
                var all = new HistoryDelta[deltas.Length + 1];
                Array.Copy(deltas, all, deltas.Length);
                all[deltas.Length] = extra;
                HistoryHead head;
                Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, HistorySpecimen.Chain(Binding, all, out head), Binding).Status);
            }
        }

        [Fact]
        public void Fold_AnswersForeign_WhenRevisionsBelongToAnotherBinding()
        {
            HistoryHead head;
            byte[] log = HistorySpecimen.Chain(Binding, new[] { HistorySpecimen.ActivationDelta(Binding, "m") }, out head);
            Assert.Equal(HistoryFrameStatus.Foreign, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, new ExecutionBinding(Binding.Root, "exec-1", "act-other")).Status);
        }

        [Fact]
        public void InspectChunks_AcceptsExactlyOneChainedRevision()
        {
            byte[] chunks = HistoryFormat.EncodeRevision(Binding, 3, HistorySpecimen.FactDelta("f", 3), new string('a', 64));
            Assert.True(HistoryFormat.InspectChunks(chunks, 3, new string('a', 64)).Valid);
            Assert.False(HistoryFormat.InspectChunks(chunks, 4, new string('a', 64)).Valid);
            Assert.False(HistoryFormat.InspectChunks(chunks, 3, new string('b', 64)).Valid);
            byte[] torn = new byte[chunks.Length - 1];
            Array.Copy(chunks, torn, torn.Length);
            Assert.False(HistoryFormat.InspectChunks(torn, 3, new string('a', 64)).Valid);
        }

        [Fact]
        public void Head_RoundTrips_AndRefusesDamageAnotherBindingOrAnInconsistentGenesis()
        {
            var head = new HistoryHead(5, 12345, new string('c', 64));
            byte[] bytes = HistoryFormat.EncodeHead(Binding, head);
            HeadDecoding decoded = HistoryFormat.DecodeHead(bytes, Binding);
            Assert.Equal(HistoryFrameStatus.Valid, decoded.Status);
            Assert.True(HistoryFormat.SameHead(head, decoded.Head));
            for (int i = 0; i < bytes.Length; i++)
            {
                byte[] changed = (byte[])bytes.Clone();
                changed[i] ^= 0x01;
                Assert.NotEqual(HistoryFrameStatus.Valid, HistoryFormat.DecodeHead(changed, Binding).Status);
            }
            Assert.Equal(HistoryFrameStatus.Foreign, HistoryFormat.DecodeHead(bytes, new ExecutionBinding(Binding.Root, "exec-2", "act-exec-1")).Status);
            Assert.Equal(HistoryFrameStatus.Valid, HistoryFormat.DecodeHead(HistoryFormat.EncodeHead(Binding, new HistoryHead(0, 0, HistoryFormat.GenesisDigest)), Binding).Status);
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.DecodeHead(HistoryFormat.EncodeHead(Binding, new HistoryHead(0, 10, HistoryFormat.GenesisDigest)), Binding).Status);
        }

        [Fact]
        public void Digest_IsStableForEqualBytes_AndMatchesTheEmptyInputAnchor()
        {
            Assert.Equal(HistoryFormat.Digest(new byte[] { 1, 2 }), HistoryFormat.Digest(new byte[] { 1, 2 }));
            Assert.NotEqual(HistoryFormat.Digest(new byte[] { 1, 2 }), HistoryFormat.Digest(new byte[] { 1, 3 }));
            Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", HistoryFormat.Digest(new byte[0]));
        }

        internal static void AssertSameFields(List<string> expected, List<string> actual)
        {
            for (int i = 0; i < Math.Min(expected.Count, actual.Count); i++) Assert.Equal(expected[i], actual[i]);
            Assert.Equal(expected.Count, actual.Count);
        }
    }
}
