//◆ Encodes the channel envelope around opaque request or reply payload bytes.
//◆ Best-known arts: length-prefixed framing; explicit wire grammar.
//◇ Minimal sufficiency: one envelope per frame; no object serializer.
using System.Collections.Immutable;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ One transport frame holds exactly one envelope. Request: the ChannelFrameKind as one byte, the
    //◆  request id, the payload. Reply: the ChannelReplyStatus as one byte, the request id, the payload. The request id
    //◆  is an int32 little-endian count of UTF-16 code units (-1 for null) and those raw UTF-16LE units; the payload is
    //◆  an int32 little-endian byte count (-1 for a missing payload) and its bytes unchanged; nothing follows. Decoding
    //◆  answers null for an unknown kind or status, any other negative count, a truncated field or trailing bytes,
    //◆  never a defaulted field. The payload's own fields are its owners' format, opaque here.
    //◆ Wire direction: a host reply's tag is Answered, OverBound or Undelivered only (a command's timeout
    //◆  or result travels inside Answered's payload). Disconnected, Expired and Cancelled are the client's local
    //◆  outcomes, so a received reply carrying one of them is malformed (null), as is any undeclared tag and an
    //◆  Undelivered reply carrying a payload (empty included).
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

        //◆ the byte length of the one envelope a request or reply with these fields encodes to (head, two
        //◆  bytes per request id unit, the payload), computed without encoding it; Encode allocates exactly this.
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

        //◆ the payload count's offset when the whole envelope is well formed, otherwise -1.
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
