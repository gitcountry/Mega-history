//◆ Checks channel-envelope bytes against independently written literal vectors.
//◆ Best-known arts: golden-vector framing tests.
//◇ Minimal sufficiency: payloads stay opaque; no payload-codec duplication.
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public sealed class ChannelEnvelopeUnitTest
    {
        [Fact]
        public void EncodeRequest_WritesKindIdAndPayloadBytesUnchanged()
        {
            var frame = new ChannelFrame(ChannelFrameKind.Execute, "r1", ImmutableArray.Create<byte>(0xAA, 0x00, 0xFF));
            Assert.Equal(ChannelVectors.ExecuteR1, ChannelEnvelope.EncodeRequest(frame).ToArray());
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
            ChannelFrame frame = ChannelEnvelope.DecodeRequest(ChannelVectors.ExecuteR1);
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
            byte[] truncated = new byte[ChannelVectors.ExecuteR1.Length - 1];
            System.Array.Copy(ChannelVectors.ExecuteR1, truncated, truncated.Length);
            Assert.Null(ChannelEnvelope.DecodeRequest(truncated));
            byte[] trailing = new byte[ChannelVectors.ExecuteR1.Length + 1];
            System.Array.Copy(ChannelVectors.ExecuteR1, trailing, ChannelVectors.ExecuteR1.Length);
            Assert.Null(ChannelEnvelope.DecodeRequest(trailing));
            byte[] unknownKind = (byte[])ChannelVectors.ExecuteR1.Clone();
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
            ChannelReply reply = ChannelEnvelope.DecodeReply(new byte[] { 0x02, 0x01, 0x00, 0x00, 0x00, 0x78, 0x00, 0x02, 0x00, 0x00, 0x00, 0x01, 0x02 });
            Assert.Equal(ChannelReplyStatus.OverBound, reply.Status);
            Assert.Equal("x", reply.RequestId);
            Assert.Equal(new byte[] { 0x01, 0x02 }, reply.Payload.ToArray());
            Assert.Null(ChannelEnvelope.DecodeReply(new byte[] { 0x06, 0x01, 0x00, 0x00, 0x00, 0x78, 0x00, 0x00, 0x00, 0x00, 0x00 }));
            Assert.Null(ChannelEnvelope.DecodeReply(new byte[] { 0x00, 0x01, 0x00, 0x00, 0x00, 0x78, 0x00, 0x01, 0x00, 0x00, 0x00 }));
        }

        //◆ The published whole-frame bound at its exact value, with this envelope's arithmetic written out
        //◆  here independently of the product's own: 9 head bytes, then 2 bytes for every UTF-16 code unit of the
        //◆  request id, then the payload's bytes unchanged. The id is one ASCII, one non-ASCII BMP and one astral
        //◆  character, so its 4 code units are 3 characters and 7 UTF-8 bytes: the frame is counted in none of
        //◆  those three. The id costs units and the payload costs bytes, and the bound is over their sum.
        [Fact]
        public void EncodeRequest_FillsThePublishedFrameBoundExactly_CountingTheIdInUtf16UnitsAndThePayloadInBytes()
        {
            const int bound = 65536;
            const int head = 9;
            Assert.Equal(bound, ChannelFraming.MaximumFrameBytes);
            const string id = "ré\U0001D11E";
            Assert.Equal(4, id.Length);
            Assert.True(char.IsHighSurrogate(id[2]) && char.IsLowSurrogate(id[3]));
            Assert.Equal(7, Encoding.UTF8.GetByteCount(id));
            int payloadBytes = bound - head - 2 * id.Length;
            Assert.Equal(65519, payloadBytes);
            ImmutableArray<byte> payload = ImmutableArray.CreateRange(Enumerable.Range(0, payloadBytes).Select(at => (byte)(at % 251)));
            ImmutableArray<byte> encoded = ChannelEnvelope.EncodeRequest(new ChannelFrame(ChannelFrameKind.Execute, id, payload));
            Assert.Equal(bound, encoded.Length);
            ChannelFrame decoded = ChannelEnvelope.DecodeRequest(encoded.ToArray());
            Assert.Equal(ChannelFrameKind.Execute, decoded.Kind);
            Assert.Equal(id, decoded.RequestId);
            Assert.Equal(payloadBytes, decoded.Payload.Length);
            Assert.True(payload.SequenceEqual(decoded.Payload));
        }

        //◆ Undelivered (5), id "r1", missing payload (-1), written by hand from the declared envelope.
        [Fact]
        public void Undelivered_IsAHostTag_EncodedAndDecodedWithItsIdAndNoPayload()
        {
            byte[] literal = { 0x05, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x31, 0x00, 0xFF, 0xFF, 0xFF, 0xFF };
            var undelivered = new ChannelReply(ChannelReplyStatus.Undelivered, "r1", default(ImmutableArray<byte>));
            Assert.Equal(literal, ChannelEnvelope.EncodeReply(undelivered).ToArray());
            ChannelReply decoded = ChannelEnvelope.DecodeReply(literal);
            Assert.Equal(ChannelReplyStatus.Undelivered, decoded.Status);
            Assert.Equal("r1", decoded.RequestId);
            Assert.True(decoded.Payload.IsDefault);
            Assert.Equal(5, (int)ChannelReplyStatus.Undelivered);
            Assert.Equal(2, (int)ChannelReplyStatus.OverBound);
            Assert.Null(ChannelEnvelope.DecodeReply(new byte[] { 0x05, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x31, 0x00, 0x00, 0x00, 0x00, 0x00 }));
            Assert.Null(ChannelEnvelope.DecodeReply(new byte[] { 0x05, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x31, 0x00, 0x01, 0x00, 0x00, 0x00, 0x7E }));
        }

        //◆ Disconnected (1), Expired (3) and Cancelled (4) tags, id "x", payload 01, written by hand: these
        //◆  are the client's local outcomes, so a host reply carrying one is malformed.
        [Fact]
        public void DecodeReply_RefusesTheClientsLocalOutcomeTags_FromTheWire()
        {
            Assert.Null(ChannelEnvelope.DecodeReply(new byte[] { 0x01, 0x01, 0x00, 0x00, 0x00, 0x78, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01 }));
            Assert.Null(ChannelEnvelope.DecodeReply(new byte[] { 0x03, 0x01, 0x00, 0x00, 0x00, 0x78, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01 }));
            Assert.Null(ChannelEnvelope.DecodeReply(new byte[] { 0x04, 0x01, 0x00, 0x00, 0x00, 0x78, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01 }));
            ChannelReply answered = ChannelEnvelope.DecodeReply(new byte[] { 0x00, 0x01, 0x00, 0x00, 0x00, 0x78, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01 });
            Assert.Equal(ChannelReplyStatus.Answered, answered.Status);
        }
    }
}
