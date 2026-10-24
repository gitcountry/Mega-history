// ◆ Unit cases for HistoryFormat: lossless codec, frame validation and digests; pure, no store or clock.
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
        public void Decode_ReturnsEveryFieldUnchanged_WhenFullRecordEncoded()
        {
            HistoryRecord record = HistorySpecimen.Full(Binding, long.MaxValue - 1);
            HistoryDecoding decoded = HistoryFormat.Decode(HistoryFormat.Encode(record), Binding);
            Assert.Equal(HistoryFrameStatus.Valid, decoded.Status);
            Assert.Equal(long.MaxValue - 1, decoded.Revision);
            AssertSameFields(HistoryFieldView.Of(record), HistoryFieldView.Of(decoded.Record));
        }

        // [Constraint] closure scope None/Session/Execution, the exact session occurrence and an unknown closure time
        //   are kept per fact; nothing is inferred for the fact that has none.
        [Fact]
        public void Decode_KeepsClosureScopeTargetAndUnknownTime_PerLifecycleFact()
        {
            HistoryRecord decoded = HistoryFormat.Decode(HistoryFormat.Encode(HistorySpecimen.Full(Binding, 3)), Binding).Record;
            Assert.Equal(Mega.TestExecution.Maintains_ExecutionRecord.OwnClosureScope.None, decoded.Events[0].ClosureScope);
            Assert.Null(decoded.Events[0].ClosureTarget);
            Assert.Null(decoded.Events[0].OwnClosureBegan);
            Assert.Null(decoded.Events[0].Source);
            Assert.Equal(Mega.TestExecution.Maintains_ExecutionRecord.OwnClosureScope.Session, decoded.Events[1].ClosureScope);
            Assert.Equal("session-1", decoded.Events[1].ClosureTarget.SessionId);
            Assert.Equal(3, decoded.Events[1].ClosureTarget.Occurrence);
            Assert.Equal(Mega.TestExecution.Maintains_ExecutionRecord.OwnClosureScope.Execution, decoded.Events[2].ClosureScope);
            Assert.Null(decoded.Events[2].ClosureTarget);
            Assert.Null(decoded.Events[3]);
        }

        [Fact]
        public void Decode_KeepsNullsAndMissingArraysDistinct_WhenSparseRecordEncoded()
        {
            HistoryRecord record = HistorySpecimen.Sparse(Binding, 1);
            HistoryRecord decoded = HistoryFormat.Decode(HistoryFormat.Encode(record), Binding).Record;
            Assert.True(decoded.Commands.IsDefault);
            Assert.False(decoded.Events.IsDefault);
            Assert.Empty(decoded.Events);
            Assert.Null(decoded.Activation);
            AssertSameFields(HistoryFieldView.Of(record), HistoryFieldView.Of(decoded));
        }

        [Fact]
        public void Inspect_AnswersCorrupt_WhenAnyByteChangesOrFrameIsTruncated()
        {
            byte[] frame = HistoryFormat.Encode(HistorySpecimen.Full(Binding, 9));
            Assert.Equal(HistoryFrameStatus.Valid, HistoryFormat.Inspect(frame, Binding).Status);
            for (int i = 0; i < frame.Length; i += 97)
            {
                byte[] changed = (byte[])frame.Clone();
                changed[i] ^= 0x5A;
                HistoryFrameStatus status = HistoryFormat.Decode(changed, Binding).Status;
                Assert.True(status == HistoryFrameStatus.Corrupt || status == HistoryFrameStatus.Incompatible, "byte " + i + " answered " + status);
            }
            foreach (int length in new[] { 0, 1, frame.Length / 2, frame.Length - 1 })
            {
                byte[] torn = new byte[length];
                Array.Copy(frame, torn, length);
                Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Inspect(torn, Binding).Status);
                Assert.Null(HistoryFormat.Decode(torn, Binding).Record);
            }
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Inspect(null, Binding).Status);
        }

        [Fact]
        public void Inspect_AnswersForeign_WhenAnyBindingFieldDiffers()
        {
            byte[] frame = HistoryFormat.Encode(HistorySpecimen.Plain(Binding, 4, "m"));
            Assert.Equal(4, HistoryFormat.Inspect(frame, Binding).Revision);
            Assert.Equal(HistoryFrameStatus.Foreign, HistoryFormat.Inspect(frame, new ExecutionBinding(new StorageRoot("C:\\other-root"), "exec-1", "act-exec-1")).Status);
            Assert.Equal(HistoryFrameStatus.Foreign, HistoryFormat.Inspect(frame, new ExecutionBinding(Binding.Root, "exec-2", "act-exec-1")).Status);
            Assert.Equal(HistoryFrameStatus.Foreign, HistoryFormat.Inspect(frame, new ExecutionBinding(Binding.Root, "exec-1", "act-other")).Status);
            Assert.Null(HistoryFormat.Decode(frame, new ExecutionBinding(Binding.Root, "exec-1", "act-other")).Record);
        }

        // [Constraint] format-private: the version field's position is this codec's own layout (bytes 8-11, little
        //   endian), named here only to show a whole frame of another version is Incompatible rather than Corrupt.
        [Fact]
        public void Inspect_AnswersIncompatible_WhenFrameDeclaresAnotherVersion()
        {
            byte[] frame = HistoryFormat.Encode(HistorySpecimen.Plain(Binding, 1, "m"));
            Assert.Equal(HistoryFormat.Version, BitConverter.ToInt32(frame, 8));
            Array.Copy(BitConverter.GetBytes(HistoryFormat.Version + 1), 0, frame, 8, 4);
            Assert.Equal(HistoryFrameStatus.Incompatible, HistoryFormat.Inspect(frame, Binding).Status);
        }

        [Fact]
        public void Digest_IsStableForEqualBytes_AndDiffersForAnyOtherFrame()
        {
            byte[] first = HistoryFormat.Encode(HistorySpecimen.Plain(Binding, 1, "m"));
            byte[] same = HistoryFormat.Encode(HistorySpecimen.Plain(Binding, 1, "m"));
            byte[] other = HistoryFormat.Encode(HistorySpecimen.Plain(Binding, 1, "n"));
            Assert.Equal(HistoryFormat.Digest(first), HistoryFormat.Digest(same));
            Assert.NotEqual(HistoryFormat.Digest(first), HistoryFormat.Digest(other));
            Assert.Matches("^[0-9a-f]{64}$", HistoryFormat.Digest(first));
            // [Constraint] independent anchor: SHA-256 of the empty input.
            Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", HistoryFormat.Digest(new byte[0]));
        }

        // [Constraint] the bound is inclusive: a frame of exactly MaxRecordBytes decodes whole; a byte more is Oversize
        //   and is never decoded or truncated.
        [Fact]
        public void Inspect_AcceptsFrameAtBound_AndAnswersOversizeJustOver()
        {
            HistoryRecord largest = HistorySpecimen.OfFrameSize(Binding, 1, HistoryFormat.MaxRecordBytes);
            byte[] atBound = HistoryFormat.Encode(largest);
            Assert.Equal(HistoryFormat.MaxRecordBytes, atBound.Length);
            HistoryDecoding whole = HistoryFormat.Decode(atBound, Binding);
            Assert.Equal(HistoryFrameStatus.Valid, whole.Status);
            Assert.Equal(largest.Activation.InvocationId, whole.Record.Activation.InvocationId);
            byte[] over = HistoryFormat.Encode(HistorySpecimen.OfFrameSize(Binding, 1, HistoryFormat.MaxRecordBytes + 2));
            Assert.Equal(HistoryFrameStatus.Oversize, HistoryFormat.Inspect(over, Binding).Status);
            HistoryDecoding refused = HistoryFormat.Decode(over, Binding);
            Assert.Equal(HistoryFrameStatus.Oversize, refused.Status);
            Assert.Null(refused.Record);
            byte[] justOver = new byte[HistoryFormat.MaxRecordBytes + 1];
            Array.Copy(atBound, justOver, atBound.Length);
            Assert.Equal(HistoryFrameStatus.Oversize, HistoryFormat.Inspect(justOver, Binding).Status);
        }

        internal static void AssertSameFields(List<string> expected, List<string> actual)
        {
            for (int i = 0; i < Math.Min(expected.Count, actual.Count); i++) Assert.Equal(expected[i], actual[i]);
            Assert.Equal(expected.Count, actual.Count);
        }
    }
}
