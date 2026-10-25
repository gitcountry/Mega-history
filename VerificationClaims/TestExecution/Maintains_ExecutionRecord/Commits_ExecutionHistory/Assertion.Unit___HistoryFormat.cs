// ◆ Unit cases for HistoryFormat: lossless chunked revisions folded back, chain and head validation, size measure and
//   digests; pure, no store or clock.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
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

        // [Constraint] a committed literal produced by the version 1 writer, not by this writer: HistoryFormat as of
        //   the ID 1a head (Version 1, no Session field), run once for execution exec-v1 under root C:\history-root.
        //   Revision 1 is an activation, revision 2 a Chrome Disconnected fact with a closure target (main, 1); the
        //   head is the version 1 head of both. The digests are the chain digests that writer produced.
        private const string V1Revision1 = "SElTVENITksBAAAAAQAAAAAAAAAAAAAAAQAAALIBAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAMNAjM+3C/Eaf+xxiCgMlyz3+IWQYSdExKnZWm2WSFtPAQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYAMQABCwAAAGEAYwB0AC0AZQB4AGUAYwAtAHYAMQABAAAAAAAAAAAAAAAAAAAAAQEBAQ8AAABDADoAXABoAGkAcwB0AG8AcgB5AC0AcgBvAG8AdAABBwAAAGUAeABlAGMALQB2ADEAAQsAAABhAGMAdAAtAGUAeABlAGMALQB2ADEAARIAAABpAG4AdgBvAGMAYQB0AGkAbwBuAC0AZQB4AGUAYwAtAHYAMQABAQUAAAByAHUAbgAtADEAAAEAAAAAAQB4QcsCAAAAAAQAAAAAAQEAAAAAAAAAAAABFc1bBwAAAAABBgAAAGIAbwBvAHQALQBhAAB4QcsCAAAAAQEGAAAAYgBvAG8AdAAtADEAAP7///////9/AQAAAAAAAIABAAAAgbdSamox3wgAPLgZLgAAAHEiKh3gMN8IAIiPzKP///8BAAAA/v////////8BAAAAAAAAAAEKAAAAbQBlAGEAbgBpAG4AZwAtAHYAMQAHAAAAAAAAAAAAAAA=";
        private const string V1Digest1 = "9e6a1498debeb683eaca2dccb1a9088a33353fe9675c15357961f35a07344a8c";
        private const string V1Revision2 = "SElTVENITksBAAAAAgAAAAAAAAAAAAAAAQAAAKoBAACeahSY3r62g+rKLcyxqQiKMzU/6WdcFTV5YfNaBzRKjE52s2v24vPiKL+vSeBOkrt0kDIoGBrEG4+yTC9l9wWdAQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYAMQABCwAAAGEAYwB0AC0AZQB4AGUAYwAtAHYAMQACAAAAAAAAAAAAAAAAAAAAAAABAQcAAABsAG8AcwBzAC0AdgAxAAIAAAAEAAAAAQAAAAMAAAAAAAAAAAAAAQEGAAAAYgBvAG8AdAAtADUAAPr///////9/BQAAAAAAAIACAAAAhbdSamox3wgAPLgZLgAAAHkiKh3gMN8IAIiPzKP///8BAAAA+v////////8BAQYAAABiAG8AbwB0AC0ANgAB+f///////38GAAAAAAAAgAAAAACGt1JqajHfCAA8uBkuAAAAeyIqHeAw3wgAiI/Mo////wAAAAD5/////////wEBBgAAAGIAbwBvAHQALQA3AAD4////////fwcAAAAAAACAAQAAAIe3UmpqMd8IADy4GS4AAAB9Iiod4DDfCACIj8yj////AQAAAPj/////////AQAAAAEBBAAAAG0AYQBpAG4AAQAAAAACAAAAAAAAAAAA";
        private const string V1Digest2 = "f1537b88e5754de9c6da3a96f57c98cf475e4d4f9a589ae79f1248f27a70ff34";
        private const string V1Head = "SElTVEhFQUQBAAAAAQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYAMQABCwAAAGEAYwB0AC0AZQB4AGUAYwAtAHYAMQACAAAAAAAAABwEAAAAAAAA8VN7iOV1TenG2jqW9XyYz0deTU+aWJrnnxJI8npw/zSlbCjBwlQQs5Vlvmlx285Ov53k54aXLdggblHy68X5Hw==";

        private static byte[] Join(byte[] first, byte[] second)
        {
            byte[] joined = new byte[first.Length + second.Length];
            Array.Copy(first, joined, first.Length);
            Array.Copy(second, 0, joined, first.Length, second.Length);
            return joined;
        }

        // [Constraint] a version 1 log keeps its original bytes and chain digests and is read with Session unknown
        //   (null): the closure target is context and is never copied into it. The literals are version 1 frames
        //   (the version int follows the 8-byte magic).
        [Fact]
        public void Fold_ReadsAVersionOneLog_WithSessionNull_AndItsOriginalBytesAndDigests()
        {
            ExecutionBinding binding = HistorySpecimen.Binding("C:\\history-root", "exec-v1");
            byte[] first = Convert.FromBase64String(V1Revision1);
            byte[] second = Convert.FromBase64String(V1Revision2);
            Assert.Equal(1, BitConverter.ToInt32(first, 8));
            Assert.Equal(1, BitConverter.ToInt32(second, 8));
            Assert.Equal(V1Digest1, HistoryFormat.InspectChunks(first, 1, HistoryFormat.GenesisDigest).TailDigest);
            Assert.Equal(V1Digest2, HistoryFormat.InspectChunks(second, 2, V1Digest1).TailDigest);

            HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, Join(first, second), binding);

            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal(2, fold.Revision);
            Assert.Equal(V1Digest2, fold.TailDigest);
            Assert.Single(fold.Record.Events);
            LifecycleFact loss = fold.Record.Events[0];
            Assert.Equal("loss-v1", loss.Identity);
            Assert.Equal(BoundaryObservationKind.Disconnected, loss.Observation);
            Assert.Equal(OwnClosureScope.Session, loss.ClosureScope);
            Assert.Equal("main", loss.ClosureTarget.SessionId);
            Assert.Equal(1, loss.ClosureTarget.Occurrence);
            Assert.Null(loss.Session);
            HeadDecoding head = HistoryFormat.DecodeHead(Convert.FromBase64String(V1Head), binding);
            Assert.Equal(HistoryFrameStatus.Valid, head.Status);
            Assert.True(HistoryFormat.SameHead(new HistoryHead(2, first.Length + second.Length, V1Digest2), head.Head));
        }

        // [Constraint] current-version revisions append to a version 1 log without touching it: the new frames and
        //   head carry the written Version and Session, the earlier fact stays unknown, the whole mixed log folds from
        //   genesis to the same record and digest, and the new head decodes.
        [Fact]
        public void Fold_ContinuesAVersionOneLogWithCurrentRevisions_ThatKeepSession()
        {
            ExecutionBinding binding = HistorySpecimen.Binding("C:\\history-root", "exec-v1");
            byte[] old = Join(Convert.FromBase64String(V1Revision1), Convert.FromBase64String(V1Revision2));
            HistoryFold prior = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, old, binding);
            var loss = new LifecycleFact("loss-v2", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.StopObserved, ObservedEffect.Unknown, TerminalDeliveryStanding.None, null, null, null,
                HistorySpecimen.Time(8), null, null, OwnClosureScope.None, null, new ObservedSession("main", 1), null, 3);
            byte[] added = HistoryFormat.EncodeRevision(binding, 3, new HistoryDelta(null, null, 0, loss, null, null), V1Digest2);
            Assert.Equal(HistoryFormat.Version, BitConverter.ToInt32(added, 8));

            HistoryFold next = HistoryFormat.Fold(prior.Record, 2, V1Digest2, added, binding);
            HistoryFold whole = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, Join(old, added), binding);

            Assert.Equal(HistoryFrameStatus.Valid, next.Status);
            Assert.Equal(3, next.Revision);
            Assert.Equal(2, next.Record.Events.Length);
            Assert.Null(next.Record.Events[0].Session);
            Assert.Equal("main", next.Record.Events[1].Session.SessionId);
            Assert.Equal(1, next.Record.Events[1].Session.Occurrence);
            Assert.Equal(HistoryFrameStatus.Valid, whole.Status);
            Assert.Equal(next.TailDigest, whole.TailDigest);
            AssertSameFields(HistoryFieldView.Of(next.Record), HistoryFieldView.Of(whole.Record));
            byte[] head = HistoryFormat.EncodeHead(binding, new HistoryHead(3, old.Length + added.Length, next.TailDigest));
            Assert.Equal(HistoryFormat.Version, BitConverter.ToInt32(head, 8));
            HeadDecoding decoded = HistoryFormat.DecodeHead(head, binding);
            Assert.Equal(HistoryFrameStatus.Valid, decoded.Status);
            Assert.Equal(3, decoded.Head.Revision);
        }

        // [Constraint] a frame whose version this reader does not know (0, or above the written Version) is not a
        //   frame: its header is invalid, the chunk scan fails and a fold is Corrupt, never read as the nearest known
        //   version. The known versions (the version 1 and 2 literals, and this writer's version 3) are the controls
        //   and stay valid.
        [Fact]
        public void Frames_OfAnUnknownVersion_AreRefused_WhileEveryKnownVersionIsRead()
        {
            ExecutionBinding binding = HistorySpecimen.Binding("C:\\history-root", "exec-v1");
            byte[] v1 = Convert.FromBase64String(V1Revision1);
            byte[] v2 = Version2HistoryLog.Revision(1);
            byte[] v3 = HistoryFormat.EncodeRevision(binding, 1, HistorySpecimen.ActivationDelta(binding, "m"), HistoryFormat.GenesisDigest);
            Assert.Equal(new[] { 1, 2, 3 }, new[] { BitConverter.ToInt32(v1, 8), BitConverter.ToInt32(v2, 8), BitConverter.ToInt32(v3, 8) });
            foreach (byte[] known in new[] { v1, v2, v3 })
            {
                Assert.True(HistoryFormat.ReadChunkHeader(known).Valid);
                Assert.True(HistoryFormat.InspectChunks(known, 1, HistoryFormat.GenesisDigest).Valid);
            }
            foreach (int unknown in new[] { 0, 4, int.MaxValue })
            {
                byte[] patched = (byte[])v3.Clone();
                Array.Copy(BitConverter.GetBytes(unknown), 0, patched, 8, 4);

                Assert.False(HistoryFormat.ReadChunkHeader(patched).Valid);
                Assert.False(HistoryFormat.InspectChunks(patched, 1, HistoryFormat.GenesisDigest).Valid);
                Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, patched, binding).Status);
            }
        }

        // [Constraint] a version 2 log keeps its original bytes, chain digests and head and folds to the record its
        //   writer was given, every command reading Observations null (absent, never empty-filled); the completed
        //   results keep every observation in their unchanged field sequence. The literal is the version 2 writer's
        //   output (Version2HistoryLog), not this writer's.
        [Fact]
        public void Fold_ReadsAVersionTwoLog_WithEveryCommandsObservationsAbsent_AndItsOriginalBytesAndDigests()
        {
            ExecutionBinding binding = HistorySpecimen.Binding("C:\\history-root", "exec-v2");
            byte[] log = Version2HistoryLog.Log();
            string previous = HistoryFormat.GenesisDigest;
            for (int revision = 1; revision <= 7; revision++)
            {
                byte[] frames = Version2HistoryLog.Revision(revision);
                Assert.Equal(2, BitConverter.ToInt32(frames, 8));
                Assert.Equal(Version2HistoryLog.Digest(revision), HistoryFormat.InspectChunks(frames, revision, previous).TailDigest);
                previous = Version2HistoryLog.Digest(revision);
            }

            HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, binding);

            Assert.Equal(Version2HistoryLog.Length, log.Length);
            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal(7, fold.Revision);
            Assert.Equal(Version2HistoryLog.TailDigest, fold.TailDigest);
            Assert.All(fold.Record.Commands, c => Assert.Null(c.Observations));
            AssertSameFields(HistoryFieldView.Of(HistorySpecimen.Full(binding, 7, factObservations: false)), HistoryFieldView.Of(fold.Record));
            HeadDecoding head = HistoryFormat.DecodeHead(Version2HistoryLog.Head(), binding);
            Assert.Equal(HistoryFrameStatus.Valid, head.Status);
            Assert.True(HistoryFormat.SameHead(new HistoryHead(7, log.Length, Version2HistoryLog.TailDigest), head.Head));
        }

        // [Constraint] version 3 revisions append to the version 2 log without touching it: the Uncertain command they
        //   commit keeps its own observations (null, missing and empty arrays distinct), the version 2 commands stay
        //   absent, the whole mixed log folds from genesis to the same record and digest, and the new head decodes.
        [Fact]
        public void Fold_ContinuesAVersionTwoLogWithVersionThreeRevisions_ThatKeepUncertainObservations()
        {
            ExecutionBinding binding = HistorySpecimen.Binding("C:\\history-root", "exec-v2");
            byte[] old = Version2HistoryLog.Log();
            HistoryFold prior = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, old, binding);
            CommandFact sparse = prior.Record.Commands[1];
            var uncertain = new CommandFact(sparse.Admission, CommandStage.Uncertain, null, null, UncertaintyKind.CompletionUnobserved, HistorySpecimen.FactObservations(), ContinuationKind.Continue, 0, 8);
            byte[] added = HistoryFormat.EncodeRevision(binding, 8, new HistoryDelta(null, uncertain, 0, null, null, null), Version2HistoryLog.TailDigest);

            HistoryFold next = HistoryFormat.Fold(prior.Record, 7, Version2HistoryLog.TailDigest, added, binding);
            HistoryFold whole = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, Join(old, added), binding);

            Assert.Equal(3, BitConverter.ToInt32(added, 8));
            Assert.Equal(HistoryFrameStatus.Valid, next.Status);
            Assert.Null(next.Record.Commands[0].Observations);
            CommandFact kept = next.Record.Commands[1];
            Assert.Equal(CommandStage.Uncertain, kept.Stage);
            Assert.Null(kept.Result);
            List<string> expected = HistoryFieldView.Of(new HistoryRecord(binding, 8, prior.Record.Activation, ImmutableArray.Create(prior.Record.Commands[0], uncertain), prior.Record.CommandHighWater, prior.Record.Events, prior.Record.Terminal, prior.Record.RecordingClosure));
            AssertSameFields(expected, HistoryFieldView.Of(next.Record));
            Assert.Equal(HistoryFrameStatus.Valid, whole.Status);
            Assert.Equal(next.TailDigest, whole.TailDigest);
            AssertSameFields(HistoryFieldView.Of(next.Record), HistoryFieldView.Of(whole.Record));
            HeadDecoding head = HistoryFormat.DecodeHead(HistoryFormat.EncodeHead(binding, new HistoryHead(8, old.Length + added.Length, next.TailDigest)), binding);
            Assert.Equal(HistoryFrameStatus.Valid, head.Status);
        }

        // [Constraint] a command frame's own observations are written only with their presence flag, so a fact with
        //   none differs from one with some by exactly the block and the flag, and measuring stays exact either way.
        [Fact]
        public void EncodeRevision_WritesAnUncertainCommandsObservations_AndMeasuresThemExactly()
        {
            HistoryRecord full = HistorySpecimen.Full(Binding, 7);
            CommandFact with = full.Commands[0];
            var without = new CommandFact(with.Admission, with.Stage, with.Issuance, with.Result, with.Uncertainty, null, with.Continuation, with.SoftFailureCount, with.Revision);
            foreach (CommandFact fact in new[] { with, without })
            {
                var delta = new HistoryDelta(null, fact, 0, null, null, null);
                byte[] chunks = HistoryFormat.EncodeRevision(Binding, 2, delta, HistoryFormat.GenesisDigest);
                Assert.Equal(chunks.Length - (long)HistoryFormat.ChunkHeaderBytes, HistoryFormat.MeasureRevision(Binding, delta));
            }
            long difference = HistoryFormat.MeasureRevision(Binding, new HistoryDelta(null, with, 0, null, null, null)) - HistoryFormat.MeasureRevision(Binding, new HistoryDelta(null, without, 0, null, null, null));
            Assert.True(difference > 1, "the observations block is written after its presence flag");
        }
        // [Constraint] version 3 keeps an absent Elapsed (no duration from the retained coordinates) distinct from a
        //   measured zero, in a result and in an Uncertain command's own observations: each folds back as written,
        //   the two decoded records differ, and the measure stays exact.
        [Fact]
        public void Fold_KeepsAnAbsentElapsedDistinctFromAMeasuredZero_InVersionThree()
        {
            HistoryRecord full = HistorySpecimen.Full(Binding, 7);
            CommandFact source = full.Commands[0];
            var lists = new List<List<string>>();
            foreach (TimeSpan? elapsed in new TimeSpan?[] { null, TimeSpan.Zero })
            {
                CommandObservations o = source.Result.Observations;
                var observations = new CommandObservations(o.ProviderCode, o.Details, o.Diagnostics, o.DiagnosticsCollection, o.Polls, o.Session, o.EffectStarted, o.EffectObserved, o.CompletionObserved, elapsed, o.Observed);
                var fact = new CommandFact(source.Admission, source.Stage, source.Issuance, new ObjectiveResult(source.Result.Kind, observations), source.Uncertainty, observations, source.Continuation, source.SoftFailureCount, source.Revision);
                var record = new HistoryRecord(Binding, 2, full.Activation, ImmutableArray.Create(fact), full.CommandHighWater, ImmutableArray<LifecycleFact>.Empty, null, null);
                HistoryHead head;
                byte[] log = HistorySpecimen.Chain(Binding, new[] { new HistoryDelta(full.Activation, null, 0, null, null, null), new HistoryDelta(null, fact, full.CommandHighWater, null, null, null) }, out head);
                HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, Binding);

                Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
                Assert.Equal(elapsed, fold.Record.Commands[0].Result.Observations.Elapsed);
                Assert.Equal(elapsed, fold.Record.Commands[0].Observations.Elapsed);
                AssertSameFields(HistoryFieldView.Of(record), HistoryFieldView.Of(fold.Record));
                var delta = new HistoryDelta(null, fact, 0, null, null, null);
                Assert.Equal(HistoryFormat.EncodeRevision(Binding, 2, delta, HistoryFormat.GenesisDigest).Length - (long)HistoryFormat.ChunkHeaderBytes, HistoryFormat.MeasureRevision(Binding, delta));
                lists.Add(HistoryFieldView.Of(fold.Record));
            }
            Assert.NotEqual(lists[0], lists[1]);
        }
    }
}
