//◆ Build and authenticate one chained record frame, and separate a complete frame, clean end, torn tail and damage.
//◆ Best-known arts: length-framed append records; hash-chained log authentication; forward-only decoding.
//◇ Minimal sufficiency: one fixed head and trailing chain digest, one format for both streams, no index or sidecar.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal static class RecordFraming
    {
        //◆ "MRF1" read as one little-endian int32: the first four bytes of every frame of either stream.
        internal const int FrameMagic = 0x3146524D;
        //◆ The head is magic, payload length and sequence; the payload follows, then the 32-byte chain digest.
        internal const int HeadBytes = 16;
        internal const int DigestBytes = 32;
        internal const int OverheadBytes = HeadBytes + DigestBytes;
        //◆ The chain starts from 32 zero bytes, so the first frame's digest already covers only its own bytes and no
        //◆  reader needs an out-of-band genesis value.
        internal const string GenesisChainDigest =
            "0000000000000000000000000000000000000000000000000000000000000000";

        internal static long FrameBytes(int payloadLength) { return (long)HeadBytes + payloadLength + DigestBytes; }

        //◆ The complete frame bytes, the chain through it and its own payload identity. Precondition:
        //◆  previousChainDigest is 64 lowercase hex characters, which is what this operation itself returns.
        internal static BuiltFrame Build(string previousChainDigest, long sequence, ImmutableArray<byte> payload)
        {
            byte[] payloadBytes = new byte[payload.Length];
            for (int i = 0; i < payload.Length; i++) payloadBytes[i] = payload[i];
            byte[] head;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                writer.Write(FrameMagic);
                writer.Write(payload.Length);
                writer.Write(sequence);
                writer.Flush();
                head = buffer.ToArray();
            }
            byte[] previous = DigestOf(previousChainDigest);
            byte[] chained = new byte[previous.Length + head.Length + payloadBytes.Length];
            for (int i = 0; i < previous.Length; i++) chained[i] = previous[i];
            for (int i = 0; i < head.Length; i++) chained[previous.Length + i] = head[i];
            for (int i = 0; i < payloadBytes.Length; i++) chained[previous.Length + head.Length + i] = payloadBytes[i];
            byte[] chain;
            using (var sha = new SHA256Managed()) { chain = sha.ComputeHash(chained); }
            byte[] frame = new byte[head.Length + payloadBytes.Length + chain.Length];
            for (int i = 0; i < head.Length; i++) frame[i] = head[i];
            for (int i = 0; i < payloadBytes.Length; i++) frame[head.Length + i] = payloadBytes[i];
            for (int i = 0; i < chain.Length; i++) frame[head.Length + payloadBytes.Length + i] = chain[i];
            return new BuiltFrame(ImmutableArray.Create(frame), Hex(chain), PayloadDigest(payload));
        }

        //◆ The identity of a canonical payload alone, independent of its position in the chain: an exact retry of the
        //◆  same key converges on an equal payload digest, and any changed field conflicts.
        internal static string PayloadDigest(ImmutableArray<byte> payload)
        {
            byte[] payloadBytes = new byte[payload.Length];
            for (int i = 0; i < payload.Length; i++) payloadBytes[i] = payload[i];
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(payloadBytes); }
            return Hex(hash);
        }

        //◆ Judge the fixed head alone: no bytes is End, fewer than HeadBytes is a torn tail, and a wrong magic,
        //◆  negative field or a frame larger than the configured row bound is damage. A declared length is never
        //◆  trusted for allocation before this refusal.
        internal static FrameHeadScan ScanHead(ImmutableArray<byte> head, long maximumFrameBytes)
        {
            if (head.IsDefault || head.Length == 0) return new FrameHeadScan(FrameScanOutcome.End, 0, 0);
            if (head.Length < HeadBytes) return new FrameHeadScan(FrameScanOutcome.Incomplete, 0, 0);
            if (Int32At(head, 0) != FrameMagic) return new FrameHeadScan(FrameScanOutcome.Corrupt, 0, 0);
            int payloadLength = Int32At(head, 4);
            long sequence = Int64At(head, 8);
            if (payloadLength < 0 || sequence < 0) return new FrameHeadScan(FrameScanOutcome.Corrupt, 0, 0);
            if (FrameBytes(payloadLength) > maximumFrameBytes)
                return new FrameHeadScan(FrameScanOutcome.Corrupt, 0, 0);
            return new FrameHeadScan(FrameScanOutcome.Frame, payloadLength, sequence);
        }

        //◆ Authenticate the declared payload and trailing digest against the chain. Fewer bytes than declared is a
        //◆  torn tail; all bytes present with a digest that does not hold is committed damage.
        internal static FrameScan Authenticate(string previousChainDigest, ImmutableArray<byte> head,
            ImmutableArray<byte> tail, int payloadLength)
        {
            if (tail.IsDefault || tail.Length < payloadLength + DigestBytes) return Scanned(FrameScanOutcome.Incomplete);
            byte[] payloadBytes = new byte[payloadLength];
            for (int i = 0; i < payloadLength; i++) payloadBytes[i] = tail[i];
            byte[] previous = DigestOf(previousChainDigest);
            byte[] chained = new byte[previous.Length + HeadBytes + payloadLength];
            for (int i = 0; i < previous.Length; i++) chained[i] = previous[i];
            for (int i = 0; i < HeadBytes; i++) chained[previous.Length + i] = head[i];
            for (int i = 0; i < payloadLength; i++) chained[previous.Length + HeadBytes + i] = payloadBytes[i];
            byte[] chain;
            using (var sha = new SHA256Managed()) { chain = sha.ComputeHash(chained); }
            for (int i = 0; i < DigestBytes; i++)
                if (chain[i] != tail[payloadLength + i]) return Scanned(FrameScanOutcome.Corrupt);
            var payload = ImmutableArray.Create(payloadBytes);
            return new FrameScan(FrameScanOutcome.Frame, Int64At(head, 8), Hex(chain), PayloadDigest(payload),
                payload);
        }

        //◆ Authenticate one already accepted row read back at its own locator: its head must declare exactly that
        //◆  row's length and sequence, and its payload bytes must hash to exactly that row's canonical identity.
        //◆  ChainDigest is null here on purpose: the chain through this row was established when the row was accepted
        //◆  or when the stream was replayed, and this operation re-establishes the payload's identity, not the chain.
        internal static FrameScan AuthenticateRow(ImmutableArray<byte> head, ImmutableArray<byte> tail, RecordRow row,
            long maximumFrameBytes)
        {
            FrameHeadScan scan = ScanHead(head, maximumFrameBytes);
            if (scan.Outcome != FrameScanOutcome.Frame) return Scanned(scan.Outcome);
            if (scan.PayloadLength != row.PayloadLength || scan.Sequence != row.Sequence)
                return Scanned(FrameScanOutcome.Corrupt);
            if (tail.IsDefault || tail.Length < row.PayloadLength) return Scanned(FrameScanOutcome.Incomplete);
            byte[] payloadBytes = new byte[row.PayloadLength];
            for (int i = 0; i < row.PayloadLength; i++) payloadBytes[i] = tail[i];
            var payload = ImmutableArray.Create(payloadBytes);
            string digest = PayloadDigest(payload);
            if (!string.Equals(digest, row.PayloadDigest)) return Scanned(FrameScanOutcome.Corrupt);
            return new FrameScan(FrameScanOutcome.Frame, row.Sequence, null, digest, payload);
        }

        private static FrameScan Scanned(FrameScanOutcome outcome)
        {
            return new FrameScan(outcome, 0, null, null, default(ImmutableArray<byte>));
        }

        private static int Int32At(ImmutableArray<byte> bytes, int at)
        {
            return bytes[at] | bytes[at + 1] << 8 | bytes[at + 2] << 16 | bytes[at + 3] << 24;
        }

        private static long Int64At(ImmutableArray<byte> bytes, int at)
        {
            long low = (uint)Int32At(bytes, at);
            long high = Int32At(bytes, at + 4);
            return low | high << 32;
        }

        private static string Hex(byte[] bytes)
        {
            char[] text = new char[bytes.Length * 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                int value = bytes[i];
                text[2 * i] = HexDigit(value >> 4);
                text[2 * i + 1] = HexDigit(value & 0xF);
            }
            return new string(text);
        }

        private static char HexDigit(int nibble)
        {
            return nibble < 10 ? (char)('0' + nibble) : (char)('a' + (nibble - 10));
        }

        //◆ Precondition: a chain digest is exactly 64 lowercase hex characters; anything else is a caller defect, not
        //◆  a decoding outcome, because every value here is this unit's own Hex output.
        private static byte[] DigestOf(string chainDigest)
        {
            if (chainDigest == null || chainDigest.Length != DigestBytes * 2)
                throw new ArgumentException("A chain digest is 64 lowercase hex characters.", nameof(chainDigest));
            byte[] bytes = new byte[DigestBytes];
            for (int i = 0; i < DigestBytes; i++)
                bytes[i] = (byte)(Nibble(chainDigest[2 * i]) << 4 | Nibble(chainDigest[2 * i + 1]));
            return bytes;
        }

        private static int Nibble(char unit)
        {
            if (unit >= '0' && unit <= '9') return unit - '0';
            if (unit >= 'a' && unit <= 'f') return unit - 'a' + 10;
            throw new ArgumentException("A chain digest holds lowercase hex characters only.", "chainDigest");
        }
    }
}
