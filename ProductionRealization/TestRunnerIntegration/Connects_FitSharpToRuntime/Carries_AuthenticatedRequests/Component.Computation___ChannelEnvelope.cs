//◆ Scope: Encodes the channel envelope around opaque request or reply payload bytes.
//◆ Best-known arts: length-prefixed framing; explicit wire grammar.
//◇ Minimal sufficiency: one envelope per frame; no object serializer.
using System.Collections.Immutable;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ Invariant:    One envelope occupies a frame. Its first byte is the request kind or reply status. Then come an
    //◆               int32 little-endian request-ID unit count (-1 for null) and raw UTF-16LE units, then an int32 byte
    //◆               count (-1 for absent) and unchanged payload bytes.
    //◆ Duty:
    //◆   Actor:      Envelope decoder.
    //◆   Do:         Reject unknown tags, other negative counts, truncation and trailing bytes. Accept host reply tags
    //◆               Answered, OverBound and Undelivered only. Require absent payload for Undelivered, including
    //◆               refusal of an empty payload.
    //◆ Scope:
    //◆   Covers:     Envelope framing and direction-specific tags.
    //◆   Excludes:   Typed payload interpretation.
    internal static class ChannelEnvelope
    {
        private const int HeadBytes = 1 + 4 + 4;

        internal static ImmutableArray<byte> EncodeRequest(ChannelFrame frame)
        {
            return Encode((byte)frame.Kind, frame.RequestId, frame.Payload);
        }

        internal static ImmutableArray<byte> EncodeReply(ChannelReply reply)
        {
            return Encode((byte)reply.Status, reply.RequestId, reply.Payload);
        }

        internal static ChannelFrame DecodeRequest(byte[] bytes)
        {
            int payloadAt = PayloadAt(bytes);
            if (payloadAt < 0 || bytes[0] > (byte)ChannelFrameKind.Retire) return null;
            return new ChannelFrame((ChannelFrameKind)bytes[0], Id(bytes), Payload(bytes, payloadAt));
        }

        internal static ChannelReply DecodeReply(byte[] bytes)
        {
            int payloadAt = PayloadAt(bytes);
            if (payloadAt < 0 || (bytes[0] != (byte)ChannelReplyStatus.Answered && bytes[0] != (byte)ChannelReplyStatus.OverBound && bytes[0] != (byte)ChannelReplyStatus.Undelivered)) return null;
            ImmutableArray<byte> payload = Payload(bytes, payloadAt);
            if (bytes[0] == (byte)ChannelReplyStatus.Undelivered && !payload.IsDefault) return null;
            return new ChannelReply((ChannelReplyStatus)bytes[0], Id(bytes), payload);
        }

        //◆ Invariant:    Length is the envelope head plus two bytes per request-ID code unit and one per payload byte.
        //◆               Encode allocates that size.
        internal static long Length(string requestId, ImmutableArray<byte> payload)
        {
            return HeadBytes + 2L * (requestId == null ? 0 : requestId.Length) + (payload.IsDefault ? 0 : payload.Length);
        }

        private static ImmutableArray<byte> Encode(byte tag, string requestId, ImmutableArray<byte> payload)
        {
            int idUnits = requestId == null ? 0 : requestId.Length;
            int payloadBytes = payload.IsDefault ? 0 : payload.Length;
            byte[] bytes = new byte[checked((int)Length(requestId, payload))];
            bytes[0] = tag;
            int idCount = requestId == null ? -1 : idUnits;
            bytes[1] = (byte)idCount;
            bytes[2] = (byte)(idCount >> 8);
            bytes[3] = (byte)(idCount >> 16);
            bytes[4] = (byte)(idCount >> 24);
            int at = 5;
            for (int i = 0; i < idUnits; i++)
            {
                char unit = requestId[i];
                bytes[at++] = (byte)unit;
                bytes[at++] = (byte)(unit >> 8);
            }
            int payloadCount = payload.IsDefault ? -1 : payloadBytes;
            bytes[at++] = (byte)payloadCount;
            bytes[at++] = (byte)(payloadCount >> 8);
            bytes[at++] = (byte)(payloadCount >> 16);
            bytes[at++] = (byte)(payloadCount >> 24);
            for (int i = 0; i < payloadBytes; i++) bytes[at++] = payload[i];
            return ImmutableArray.Create(bytes);
        }

        //◆ BoundInference:
        //◆   From:       The offset result.
        //◆   Warrants:   A nonnegative result locates the payload count. -1 rejects the envelope.
        private static int PayloadAt(byte[] bytes)
        {
            if (bytes == null || bytes.Length < HeadBytes) return -1;
            int units = ReadInt(bytes, 1);
            if (units < -1) return -1;
            int counted = units < 0 ? 0 : units;
            if ((long)counted * 2 > bytes.Length - HeadBytes) return -1;
            int at = 5 + 2 * counted;
            int count = ReadInt(bytes, at);
            int remaining = bytes.Length - at - 4;
            if (count == -1) return remaining == 0 ? at : -1;
            return count == remaining ? at : -1;
        }

        private static string Id(byte[] bytes)
        {
            int units = ReadInt(bytes, 1);
            if (units < 0) return null;
            char[] text = new char[units];
            for (int i = 0; i < units; i++) text[i] = (char)(bytes[5 + 2 * i] | (bytes[6 + 2 * i] << 8));
            return new string(text);
        }

        private static ImmutableArray<byte> Payload(byte[] bytes, int at)
        {
            int count = ReadInt(bytes, at);
            if (count < 0) return default(ImmutableArray<byte>);
            byte[] copy = new byte[count];
            for (int i = 0; i < count; i++) copy[i] = bytes[at + 4 + i];
            return ImmutableArray.Create(copy);
        }

        private static int ReadInt(byte[] bytes, int at)
        {
            return bytes[at] | (bytes[at + 1] << 8) | (bytes[at + 2] << 16) | (bytes[at + 3] << 24);
        }
    }
}
