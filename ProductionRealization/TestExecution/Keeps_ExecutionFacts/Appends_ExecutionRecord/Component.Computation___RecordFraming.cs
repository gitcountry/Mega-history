//◆ Scope: Authenticate a chained frame and distinguish complete, clean end, torn tail and damage.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.SharedPrimitives.Computes_ValueDigests;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord
{
    internal static class RecordFraming
    {
        //◆ Invariant:    Every frame starts with little-endian MRF1.
        internal const int FrameMagic = 0x3146524D;
        //◆ Invariant:    The fixed head carries magic, payload length and sequence. The payload is followed by the
        //◆               32-byte chain digest.
        internal const int HeadBytes = 16;
        internal const int DigestBytes = 32;
        internal const int OverheadBytes = HeadBytes + DigestBytes;
        //◆ Invariant:    The chain starts from 32 zero bytes and needs no external genesis value.
        internal const string GenesisChainDigest =
            "0000000000000000000000000000000000000000000000000000000000000000";

        internal static long FrameBytes(int payloadLength) { return (long)HeadBytes + payloadLength + DigestBytes; }

        //◆ Precondition: The previous chain digest is exactly 64 lowercase hexadecimal characters.
        internal static BuiltFrame Build(string previousChainDigest, long sequence, ImmutableArray<byte> payload)
        {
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
            byte[] chained = new byte[previous.Length + head.Length + payload.Length];
            for (int i = 0; i < previous.Length; i++) chained[i] = previous[i];
            for (int i = 0; i < head.Length; i++) chained[previous.Length + i] = head[i];
            for (int i = 0; i < payload.Length; i++) chained[previous.Length + head.Length + i] = payload[i];
            byte[] chain;
            using (var sha = new SHA256Managed()) { chain = sha.ComputeHash(chained); }
            byte[] frame = new byte[head.Length + payload.Length + chain.Length];
            for (int i = 0; i < head.Length; i++) frame[i] = head[i];
            for (int i = 0; i < payload.Length; i++) frame[head.Length + i] = payload[i];
            for (int i = 0; i < chain.Length; i++) frame[head.Length + payload.Length + i] = chain[i];
            return new BuiltFrame(ImmutableArray.Create(frame), HexText.Of(chain));
        }

        //◆ BoundInference:
        //◆   From:       The payload digest.
        //◆   Warrants:   It identifies canonical payload independently of chain position. An exact retry of the same
        //◆               key converges, and changed payload conflicts.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Copy the payload here and hash through the shared byte-array digest.
        //◇   Because:    A caller that already holds the exact payload array calls that digest directly, and the
        //◇               authenticating read path does, so this copy is only paid where the payload arrives
        //◇               immutable.
        internal static string PayloadDigest(ImmutableArray<byte> payload)
        {
            byte[] payloadBytes = new byte[payload.Length];
            for (int i = 0; i < payload.Length; i++) payloadBytes[i] = payload[i];
            return HexText.Sha256Of(payloadBytes);
        }

        //◆ Invariant:    An empty fixed head is End, a short head is torn, and bad magic, negative fields or oversize
        //◆               are damage. Validate length before allocation.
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

        //◆ Invariant:    A short declared payload or digest is a torn tail. Present bytes that fail authentication are
        //◆               committed damage.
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
            return new FrameScan(FrameScanOutcome.Frame, Int64At(head, 8), HexText.Of(chain),
                HexText.Sha256Of(payloadBytes), ImmutableArray.Create(payloadBytes));
        }

        //◆ BoundInference:
        //◆   From:       Accepted-row readback.
        //◆   Warrants:   It re-establishes the exact payload at its accepted length, sequence and digest.
        //◆               It is no new chain proof; ChainDigest is null because acceptance or replay
        //◆               already established it.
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
            string digest = HexText.Sha256Of(payloadBytes);
            if (!string.Equals(digest, row.PayloadDigest)) return Scanned(FrameScanOutcome.Corrupt);
            return new FrameScan(FrameScanOutcome.Frame, row.Sequence, null, digest,
                ImmutableArray.Create(payloadBytes));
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

        //◆ Precondition: A chain digest is exactly 64 lowercase hexadecimal characters produced by this unit.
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
