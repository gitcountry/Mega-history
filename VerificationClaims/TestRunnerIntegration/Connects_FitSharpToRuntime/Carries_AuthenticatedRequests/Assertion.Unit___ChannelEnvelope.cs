// ◆ ChannelEnvelope unit claims against independently written literal byte vectors; payloads stay opaque.
using System.Collections.Immutable;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public sealed class ChannelEnvelopeUnitTest
    {
        // [Constraint] Execute (1), id "r1" (2 units), payload AA 00 FF, written out by hand from the declared format.
        internal static readonly byte[] ExecuteR1 = { 0x01, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x31, 0x00, 0x03, 0x00, 0x00, 0x00, 0xAA, 0x00, 0xFF };

        [Fact]
        public void EncodeRequest_WritesKindIdAndPayloadBytesUnchanged()
        {
            var frame = new ChannelFrame(ChannelFrameKind.Execute, "r1", ImmutableArray.Create<byte>(0xAA, 0x00, 0xFF));
            Assert.Equal(ExecuteR1, ChannelEnvelope.EncodeRequest(frame).ToArray());
        }

        [Fact]
        public void EncodeRequest_KeepsNullIdAndMissingPayloadDistinctFromEmpty()
        {
            Assert.Equal(new byte[] { 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF }, ChannelEnvelope.EncodeRequest(new ChannelFrame(ChannelFrameKind.Activate, null, default(ImmutableArray<byte>))).ToArray());
            Assert.Equal(new byte[] { 0x05, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 }, ChannelEnvelope.EncodeRequest(new ChannelFrame(ChannelFrameKind.Retire, "", ImmutableArray<byte>.Empty)).ToArray());
        }

        [Fact]
        public void DecodeRequest_ReadsLiteralVectorFieldForField()
        {
            ChannelFrame frame = ChannelEnvelope.DecodeRequest(ExecuteR1);
            Assert.Equal(ChannelFrameKind.Execute, frame.Kind);
            Assert.Equal("r1", frame.RequestId);
            Assert.Equal(new byte[] { 0xAA, 0x00, 0xFF }, frame.Payload.ToArray());
        }

        [Fact]
        public void DecodeRequest_ReadsNullIdAndMissingPayloadAsAbsent_NotAsEmpty()
        {
            ChannelFrame absent = ChannelEnvelope.DecodeRequest(new byte[] { 0x03, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF });
            Assert.Equal(ChannelFrameKind.End, absent.Kind);
            Assert.Null(absent.RequestId);
            Assert.True(absent.Payload.IsDefault);
            ChannelFrame empty = ChannelEnvelope.DecodeRequest(new byte[] { 0x04, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 });
            Assert.Equal(ChannelFrameKind.AwaitRelease, empty.Kind);
            Assert.Equal("", empty.RequestId);
            Assert.False(empty.Payload.IsDefault);
            Assert.Empty(empty.Payload);
        }

        [Fact]
        public void DecodeRequest_RefusesTruncatedTrailingUnknownOrNegativeFields()
        {
            Assert.Null(ChannelEnvelope.DecodeRequest(null));
            Assert.Null(ChannelEnvelope.DecodeRequest(new byte[0]));
            Assert.Null(ChannelEnvelope.DecodeRequest(new byte[] { 0x01, 0x02, 0x00, 0x00 }));
            byte[] truncated = new byte[ExecuteR1.Length - 1];
            System.Array.Copy(ExecuteR1, truncated, truncated.Length);
            Assert.Null(ChannelEnvelope.DecodeRequest(truncated));
            byte[] trailing = new byte[ExecuteR1.Length + 1];
            System.Array.Copy(ExecuteR1, trailing, ExecuteR1.Length);
            Assert.Null(ChannelEnvelope.DecodeRequest(trailing));
            byte[] unknownKind = (byte[])ExecuteR1.Clone();
            unknownKind[0] = 0x06;
            Assert.Null(ChannelEnvelope.DecodeRequest(unknownKind));
            Assert.Null(ChannelEnvelope.DecodeRequest(new byte[] { 0x01, 0xFE, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF }));
            Assert.Null(ChannelEnvelope.DecodeRequest(new byte[] { 0x01, 0xFF, 0xFF, 0xFF, 0xFF, 0xFE, 0xFF, 0xFF, 0xFF }));
            Assert.Null(ChannelEnvelope.DecodeRequest(new byte[] { 0x01, 0xFF, 0xFF, 0xFF, 0x7F, 0x00, 0x00, 0x00, 0x00 }));
            Assert.Null(ChannelEnvelope.DecodeRequest(new byte[] { 0x01, 0xFF, 0xFF, 0xFF, 0xFF, 0x02, 0x00, 0x00, 0x00, 0x09 }));
        }

        [Fact]
        public void EncodeReply_WritesStatusIdAndPayloadBytesUnchanged()
        {
            var answered = new ChannelReply(ChannelReplyStatus.Answered, "r1", ImmutableArray.Create<byte>(0x10));
            Assert.Equal(new byte[] { 0x00, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x31, 0x00, 0x01, 0x00, 0x00, 0x00, 0x10 }, ChannelEnvelope.EncodeReply(answered).ToArray());
            var refused = new ChannelReply(ChannelReplyStatus.OverBound, "x", ImmutableArray<byte>.Empty);
            Assert.Equal(new byte[] { 0x02, 0x01, 0x00, 0x00, 0x00, 0x78, 0x00, 0x00, 0x00, 0x00, 0x00 }, ChannelEnvelope.EncodeReply(refused).ToArray());
        }

        [Fact]
        public void DecodeReply_ReadsLiteralVector_AndRefusesUnknownStatus()
        {
            ChannelReply reply = ChannelEnvelope.DecodeReply(new byte[] { 0x03, 0x01, 0x00, 0x00, 0x00, 0x78, 0x00, 0x02, 0x00, 0x00, 0x00, 0x01, 0x02 });
            Assert.Equal(ChannelReplyStatus.Expired, reply.Status);
            Assert.Equal("x", reply.RequestId);
            Assert.Equal(new byte[] { 0x01, 0x02 }, reply.Payload.ToArray());
            Assert.Null(ChannelEnvelope.DecodeReply(new byte[] { 0x05, 0x01, 0x00, 0x00, 0x00, 0x78, 0x00, 0x00, 0x00, 0x00, 0x00 }));
            Assert.Null(ChannelEnvelope.DecodeReply(new byte[] { 0x00, 0x01, 0x00, 0x00, 0x00, 0x78, 0x00, 0x01, 0x00, 0x00, 0x00 }));
        }
    }
}
