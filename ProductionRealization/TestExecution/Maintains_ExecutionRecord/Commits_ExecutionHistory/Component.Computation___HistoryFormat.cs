// ◆ Codec, digests and bounds of the history log, its chunks and its published head; decides no outcome.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] lifecycle closure scope, exact neutral session target and original source/receipt/closure times
    //   survive encode/decode unchanged with the fact. No scope or temporal order is inferred during decoding.
    // [Constraint] lossless: every field is kept exactly, null distinct from empty text and a missing (default) array
    //   distinct from an empty one; text is raw UTF-16 code units, so unpaired surrogates survive. The layout is
    //   private to this unit.
    // [Constraint] one logical revision is its body (binding, revision, high water and the delta's parts) split into
    //   1..k chunk frames of at most ChunkPayloadMax payload bytes. Each chunk carries its revision, index and count,
    //   the SHA-256 of the previous chunk frame (zeros before the first) and of its own payload, so the committed
    //   region is one chain. The head names the last committed revision, the committed region's end and its last
    //   chunk digest, with its binding and its own digest.
    internal static class HistoryFormat
    {
        // [Constraint] the format version this unit writes: chunk frames and heads carry it. Version 2 adds
        //   LifecycleFact.Session to the lifecycle-fact frame, after the closure target; version 3 adds
        //   CommandFact.Observations (an Uncertain command's retained observations) to the command frame, after the
        //   uncertainty, and an Elapsed presence flag at Elapsed's place in every observation sequence (its ticks
        //   follow only when present), every other field keeping its order, and lets each command's stage govern its
        //   payload (Canonical). Versions 1 and 2 are still read: a fact read from a version 1 frame has Session null,
        //   a command read from a version 1 or 2 frame has Observations null (absent, never inferred from any other
        //   field), and their scalar Elapsed reads as the value stored.
        //   Frames and heads already written are never rewritten, and their bytes and chain digests stay as written;
        //   one log may hold earlier-version revisions followed by later ones.
        // [Constraint] Version 4 appends requested ReadSelection to command meaning. Earlier meanings read with
        //   unestablished selection (null), never reconstructed from authored fields or filled as None.
        internal const int Version = 4;
        internal const int FirstVersion = 1;
        // [Constraint] a mechanism value, not a product limit: it bounds one chunk buffer on write and read.
        internal const int ChunkPayloadMax = 256 * 1024;
        internal const int ChunkHeaderBytes = 8 + 4 + 8 + 4 + 4 + 4 + DigestBytes + DigestBytes;
        internal const int MaxHeadBytes = 4096;
        // [Constraint] provisional composition value for one revision's admitted body until the producer bounds (P1,
        //   P3) fix the shipping value; not a product limit and not a whole-history cap.
        internal const long ProvisionalCommitBytes = 4 * 1024 * 1024;
        internal const string GenesisDigest = "0000000000000000000000000000000000000000000000000000000000000000";
        private const long ChunkMagic = 0x4B4E484354534948;
        private const long HeadMagic = 0x4441454854534948;
        private const int DigestBytes = 32;

        // [Constraint] the exact encoded body size, computed before anything is allocated.
        internal static long MeasureRevision(ExecutionBinding binding, HistoryDelta delta)
        {
            return MBinding(binding) + 8 + 8 + MActivation(delta.Activation) + MCommand(delta.Command) + MEvent(delta.Appended) + MTerminal(delta.Terminal) + MClosure(delta.Closure);
        }

        internal static long MeasureCommand(CommandFact command) { return MCommand(command); }
        internal static long MeasureLifecycle(LifecycleFact fact) { return MEvent(fact); }

        // [Constraint] optional writer-cache admission over already typed, size-admitted input. A reference-array
        //   entry consumes at least one encoded byte; text is UTF16; every fixed object is below the per-arm 512-byte
        //   allowance. Sixteen bytes per encoded byte overcharges the nested reference/object layouts on the
        //   supported CLR. This is not the decoder's preallocation ledger or a process-peak promise.
        internal static HistoryRetainedParts CacheRetainedParts(ExecutionBinding binding, HistoryDelta delta)
        {
            return new HistoryRetainedParts(RetainedBindingBytes(binding), delta.Activation == null ? 0 : 16 * MActivation(delta.Activation) + 512,
                delta.Command == null ? 0 : 16 * MCommand(delta.Command) + 512, delta.Appended == null ? 0 : 16 * MEvent(delta.Appended) + 512,
                delta.Terminal == null ? 0 : 16 * MTerminal(delta.Terminal) + 512, delta.Closure == null ? 0 : 16 * MClosure(delta.Closure) + 512);
        }

        internal static long RetainedBindingBytes(ExecutionBinding binding)
        {
            if (binding == null) return 0;
            return 128 + RetainedTextBytes(binding.ExecutionId) + RetainedTextBytes(binding.ActivationId)
                + (binding.Root == null ? 0 : 64 + RetainedTextBytes(binding.Root.Identity));
        }

        private static long RetainedTextBytes(string text) { return text == null ? 0 : 32 + 2L * text.Length; }

        // [Constraint] the chunk frames of one revision, chained to prevDigest; the caller admitted its size first.
        internal static byte[] EncodeRevision(ExecutionBinding binding, long revision, HistoryDelta delta, string prevDigest)
        {
            byte[] body;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                WriteBinding(writer, binding);
                writer.Write(revision);
                writer.Write(delta.HighWater);
                WriteActivation(writer, delta.Activation);
                WriteCommand(writer, delta.Command);
                WriteEvent(writer, delta.Appended);
                WriteTerminal(writer, delta.Terminal);
                WriteClosure(writer, delta.Closure);
                writer.Flush();
                body = stream.ToArray();
            }
            int count = Math.Max(1, (body.Length + ChunkPayloadMax - 1) / ChunkPayloadMax);
            string previous = prevDigest;
            using (var output = new MemoryStream())
            using (var writer = new BinaryWriter(output, new UTF8Encoding(false, true), true))
            {
                for (int index = 0; index < count; index++)
                {
                    int offset = index * ChunkPayloadMax;
                    int length = Math.Min(ChunkPayloadMax, body.Length - offset);
                    byte[] frame = Chunk(body, offset, length, revision, index, count, previous);
                    writer.Write(frame);
                    previous = Digest(frame);
                }
                writer.Flush();
                return output.ToArray();
            }
        }

        // [Constraint] one fully assembled bounded revision uses the same decoder as Fold/Select. Capacity is not
        //   damage. The input buffer has already been admitted by the incremental traversal before allocation.
        internal static HistoryDecodedRevision DecodeBoundedRevision(byte[] content, long priorRevision, string previous,
            ExecutionBinding binding, bool hasRecord, bool hasTerminal, bool hasClosure, long maxEncodedBytes, long maxDecodedBytes)
        {
            if (content == null) return RevisionBroken(HistoryFrameStatus.Corrupt);
            if (content.Length > maxEncodedBytes || maxDecodedBytes <= 0) return RevisionBroken(HistoryFrameStatus.Oversize);
            HistoryDecodedRevision decoded = ReadRevision(content, 0, priorRevision, previous, binding, hasRecord, hasTerminal, hasClosure, maxDecodedBytes);
            return decoded.Status == HistoryFrameStatus.Valid && decoded.NextOffset != content.Length ? RevisionBroken(HistoryFrameStatus.Corrupt) : decoded;
        }

        private static byte[] Chunk(byte[] body, int offset, int length, long revision, int index, int count, string previous)
        {
            byte[] payloadDigest;
            using (var sha = new SHA256Managed()) { payloadDigest = sha.ComputeHash(body, offset, length); }
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                writer.Write(ChunkMagic);
                writer.Write(Version);
                writer.Write(revision);
                writer.Write(index);
                writer.Write(count);
                writer.Write(length);
                writer.Write(Bytes(previous));
                writer.Write(payloadDigest);
                writer.Write(body, offset, length);
                writer.Flush();
                return stream.ToArray();
            }
        }

        internal static ChunkHeader ReadChunkHeader(byte[] header)
        {
            if (header == null || header.Length < ChunkHeaderBytes) return new ChunkHeader(false, 0, 0, 0, 0, 0);
            using (var stream = new MemoryStream(header, 0, ChunkHeaderBytes, false))
            using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
            {
                if (reader.ReadInt64() != ChunkMagic) return new ChunkHeader(false, 0, 0, 0, 0, 0);
                int version = reader.ReadInt32();
                if (version < FirstVersion || version > Version) return new ChunkHeader(false, 0, 0, 0, 0, 0);
                long revision = reader.ReadInt64();
                int index = reader.ReadInt32();
                int count = reader.ReadInt32();
                int length = reader.ReadInt32();
                bool valid = revision > 0 && count > 0 && index >= 0 && index < count && length >= 0 && length <= ChunkPayloadMax;
                return new ChunkHeader(valid, version, revision, index, count, length);
            }
        }

        // [Constraint] valid only when the bytes are exactly the whole chunk sequence of one revision chained to
        //   prevDigest, with consistent index, count and payload digests.
        internal static ChunkScan InspectChunks(byte[] chunks, long revision, string prevDigest)
        {
            if (chunks == null) return new ChunkScan(false, null);
            string previous = prevDigest;
            int offset = 0;
            int expectedIndex = 0;
            int count = -1;
            int version = 0;
            while (offset < chunks.Length)
            {
                byte[] frame = Frame(chunks, offset);
                if (frame == null) return new ChunkScan(false, null);
                ChunkHeader header = ReadChunkHeader(frame);
                if (!header.Valid || header.Revision != revision || header.Index != expectedIndex || (count >= 0 && header.Count != count) || (version != 0 && header.Version != version) || !Chained(frame, previous)) return new ChunkScan(false, null);
                version = header.Version;
                count = header.Count;
                previous = Digest(frame);
                offset += frame.Length;
                expectedIndex++;
            }
            return expectedIndex > 0 && expectedIndex == count ? new ChunkScan(true, previous) : new ChunkScan(false, null);
        }

        // [Constraint] folds the whole revisions in content (whole chunk frames, as the store returns them) onto prior,
        //   which ends at priorRevision with priorDigest. Corrupt for any broken frame, chain, index, count or revision
        //   step, a partial trailing revision, an activation anywhere but revision 1, a revision 1 without one, or a
        //   terminal or closure in a revision when one is already committed: such bytes are damage, never ignored.
        internal static HistoryFold Fold(HistoryRecord prior, long priorRevision, string priorDigest, byte[] content, ExecutionBinding binding)
        {
            HistoryRecord record = prior;
            long revision = priorRevision;
            string previous = priorDigest;
            int offset = 0;
            while (content != null && offset < content.Length)
            {
                HistoryDecodedRevision decoded = ReadRevision(content, offset, revision, previous, binding,
                    record != null, record != null && record.Terminal != null, record != null && record.RecordingClosure != null);
                if (decoded.Status != HistoryFrameStatus.Valid) return Broken(decoded.Status);
                record = HistoryRevision.Apply(record, decoded.Binding, decoded.Revision, decoded.Delta);
                revision = decoded.Revision;
                previous = decoded.TailDigest;
                offset = decoded.NextOffset;
            }
            return new HistoryFold(HistoryFrameStatus.Valid, record, revision, previous);
        }

        // [Constraint] scans exactly the captured committed prefix, from genesis. A match never ends validation;
        //   only after end-offset, revision and tail digest agree, and the required keys are readable, may a null
        //   selected value establish absence. A codec-admitted keyless command leaves sequence lookup unestablished.
        //   Header retains scalars, CommandSequence the latest replacement, FactIdentity the last exact append.
        //   No record arrays or counts are built. This still receives whole bytes and decodes each whole revision.
        internal static HistorySelected Select(byte[] content, ExecutionBinding binding, HistoryHead head, HistorySelection selection)
        {
            if (selection == null || selection.Kind < HistorySelectionKind.Header || selection.Kind > HistorySelectionKind.FactIdentity)
                throw new ArgumentException("history selection");
            if (head == null || head.Revision < 0 || head.EndOffset != (content == null ? 0 : content.Length)) return SelectionBroken(HistoryFrameStatus.Corrupt);
            ActivationSnapshot activation = null;
            TerminalSnapshot terminal = null;
            CommandRecordingClosure closure = null;
            CommandFact command = null;
            LifecycleFact fact = null;
            ExecutionBinding stored = null;
            long highWater = 0;
            bool selectionEstablished = true;
            long revision = 0;
            string previous = GenesisDigest;
            int offset = 0;
            while (content != null && offset < content.Length)
            {
                HistoryDecodedRevision decoded = ReadRevision(content, offset, revision, previous, binding,
                    revision != 0, terminal != null, closure != null);
                if (decoded.Status != HistoryFrameStatus.Valid) return SelectionBroken(decoded.Status);
                HistoryDelta delta = decoded.Delta;
                if (revision == 0) activation = delta.Activation;
                stored = decoded.Binding;
                highWater = Math.Max(highWater, delta.HighWater);
                if (delta.Terminal != null) terminal = delta.Terminal;
                if (delta.Closure != null) closure = delta.Closure;
                if (selection.Kind == HistorySelectionKind.CommandSequence && delta.Command != null)
                {
                    if (delta.Command.Admission == null || delta.Command.Admission.Reference == null) selectionEstablished = false;
                    else if (delta.Command.Admission.Reference.Sequence == selection.Sequence) command = delta.Command;
                }
                if (selection.Kind == HistorySelectionKind.FactIdentity && delta.Appended != null && string.Equals(delta.Appended.Identity, selection.Identity)) fact = delta.Appended;
                revision = decoded.Revision;
                previous = decoded.TailDigest;
                offset = decoded.NextOffset;
            }
            if (revision != head.Revision || !string.Equals(previous, head.TailDigest)) return SelectionBroken(HistoryFrameStatus.Corrupt);
            return new HistorySelected(HistoryFrameStatus.Valid, head, stored, activation, highWater, terminal, closure,
                selectionEstablished ? command : null, fact, selectionEstablished);
        }

        // [Constraint] the sole chunk/revision/body decoder shared by Fold and Select. The three seen flags retain
        //   the original fold's cross-revision checks without requiring any command or lifecycle arrays.
        private static HistoryDecodedRevision ReadRevision(byte[] content, int offset, long revision, string previous,
            ExecutionBinding binding, bool hasRecord, bool hasTerminal, bool hasClosure, long maxDecodedBytes = long.MaxValue)
        {
            long next = revision + 1;
            int start = offset;
            int count = -1;
            int index = 0;
            int version = 0;
            long bodyLength = 0;
            string chain = previous;
            while (count < 0 || index < count)
            {
                byte[] frame = Frame(content, offset);
                if (frame == null) return RevisionBroken(HistoryFrameStatus.Corrupt);
                ChunkHeader header = ReadChunkHeader(frame);
                if (!header.Valid || header.Revision != next || header.Index != index || (count >= 0 && header.Count != count) || (version != 0 && header.Version != version) || !Chained(frame, chain)) return RevisionBroken(HistoryFrameStatus.Corrupt);
                count = header.Count;
                version = header.Version;
                bodyLength += header.PayloadLength;
                chain = Digest(frame);
                offset += frame.Length;
                index++;
            }
            byte[] body = new byte[bodyLength];
            int filled = 0;
            for (int at = start; at < offset;)
            {
                ChunkHeader header = ReadChunkHeader(Slice(content, at, ChunkHeaderBytes));
                for (int i = 0; i < header.PayloadLength; i++) body[filled + i] = content[at + ChunkHeaderBytes + i];
                filled += header.PayloadLength;
                at += ChunkHeaderBytes + header.PayloadLength;
            }
            return DecodeBody(next, chain, body, binding, version, hasRecord, hasTerminal, hasClosure, offset, maxDecodedBytes);
        }

        private static HistoryDecodedRevision DecodeBody(long revision, string tailDigest, byte[] body, ExecutionBinding binding,
            int version, bool hasRecord, bool hasTerminal, bool hasClosure, int nextOffset, long maxDecodedBytes)
        {
            try
            {
                var budget = new HistoryDecodeBudget(maxDecodedBytes, 0, 0, false).Charge(2048);
                if (budget.Exceeded) return RevisionBroken(HistoryFrameStatus.Oversize);
                using (var stream = new MemoryStream(body, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    long beforeBinding = budget.Retained;
                    HistoryField<ExecutionBinding> stored = ReadBinding(stream, reader, budget); budget = stored.Budget;
                    long bindingBytes = budget.Retained - beforeBinding;
                    if (budget.Exceeded) return RevisionBroken(HistoryFrameStatus.Oversize);
                    if (!SameBinding(stored.Value, binding)) return RevisionBroken(HistoryFrameStatus.Foreign);
                    if (reader.ReadInt64() != revision) return RevisionBroken(HistoryFrameStatus.Corrupt);
                    long highWater = reader.ReadInt64();
                    long beforeactivation = budget.Retained;
                    HistoryField<ActivationSnapshot> activation = ReadActivation(stream, reader, budget); budget = activation.Budget;
                    long activationBytes = budget.Retained - beforeactivation;
                    if (budget.Exceeded) return RevisionBroken(HistoryFrameStatus.Oversize);
                    long beforecommand = budget.Retained;
                    HistoryField<CommandFact> command = ReadCommand(stream, reader, version, budget); budget = command.Budget;
                    long commandBytes = budget.Retained - beforecommand;
                    if (budget.Exceeded) return RevisionBroken(HistoryFrameStatus.Oversize);
                    long beforeappended = budget.Retained;
                    HistoryField<LifecycleFact> appended = ReadEvent(stream, reader, version, budget); budget = appended.Budget;
                    long appendedBytes = budget.Retained - beforeappended;
                    if (budget.Exceeded) return RevisionBroken(HistoryFrameStatus.Oversize);
                    long beforeterminal = budget.Retained;
                    HistoryField<TerminalSnapshot> terminal = ReadTerminal(stream, reader, budget); budget = terminal.Budget;
                    long terminalBytes = budget.Retained - beforeterminal;
                    if (budget.Exceeded) return RevisionBroken(HistoryFrameStatus.Oversize);
                    long beforeclosure = budget.Retained;
                    HistoryField<CommandRecordingClosure> closure = ReadClosure(stream, reader, budget); budget = closure.Budget;
                    long closureBytes = budget.Retained - beforeclosure;
                    if (budget.Exceeded) return RevisionBroken(HistoryFrameStatus.Oversize);
                    if (stream.Position != stream.Length) return RevisionBroken(HistoryFrameStatus.Corrupt);
                    if ((!hasRecord) != (activation.Value != null)) return RevisionBroken(HistoryFrameStatus.Corrupt);
                    if (hasRecord && (hasTerminal && terminal.Value != null || hasClosure && closure.Value != null)) return RevisionBroken(HistoryFrameStatus.Corrupt);
                    var delta = new HistoryDelta(activation.Value, command.Value, highWater, appended.Value, terminal.Value, closure.Value);
                    return new HistoryDecodedRevision(HistoryFrameStatus.Valid, stored.Value, revision, tailDigest, delta, nextOffset, budget.Allocated, budget.Retained,
                        new HistoryRetainedParts(bindingBytes, activationBytes, commandBytes, appendedBytes, terminalBytes, closureBytes));
                }
            }
            catch (EndOfStreamException) { return RevisionBroken(HistoryFrameStatus.Corrupt); }
            catch (ArgumentException) { return RevisionBroken(HistoryFrameStatus.Corrupt); }
        }

        private static HistoryDecodedRevision RevisionBroken(HistoryFrameStatus status) { return new HistoryDecodedRevision(status, null, 0, null, null, 0); }
        private static HistorySelected SelectionBroken(HistoryFrameStatus status) { return new HistorySelected(status, null, null, null, 0, null, null, null, null, false); }

        internal static byte[] EncodeHead(ExecutionBinding binding, HistoryHead head)
        {
            byte[] content;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                writer.Write(HeadMagic);
                writer.Write(Version);
                WriteBinding(writer, binding);
                writer.Write(head.Revision);
                writer.Write(head.EndOffset);
                writer.Write(Bytes(head.TailDigest));
                writer.Flush();
                content = stream.ToArray();
            }
            byte[] digest;
            using (var sha = new SHA256Managed()) { digest = sha.ComputeHash(content); }
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                writer.Write(content);
                writer.Write(digest);
                writer.Flush();
                return stream.ToArray();
            }
        }

        // [Constraint] the head establishes the binding and the format version before any log byte is trusted.
        internal static HeadDecoding DecodeHead(byte[] bytes, ExecutionBinding binding)
        {
            if (bytes == null || bytes.Length < 8 + 4 + DigestBytes || bytes.Length > MaxHeadBytes) return new HeadDecoding(HistoryFrameStatus.Corrupt, null);
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(bytes, 0, bytes.Length - DigestBytes); }
            for (int i = 0; i < DigestBytes; i++) if (hash[i] != bytes[bytes.Length - DigestBytes + i]) return new HeadDecoding(HistoryFrameStatus.Corrupt, null);
            try
            {
                using (var stream = new MemoryStream(bytes, 0, bytes.Length - DigestBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    if (reader.ReadInt64() != HeadMagic) return new HeadDecoding(HistoryFrameStatus.Corrupt, null);
                    int headVersion = reader.ReadInt32();
                    if (headVersion < FirstVersion || headVersion > Version) return new HeadDecoding(HistoryFrameStatus.Incompatible, null);
                    var budget = new HistoryDecodeBudget(long.MaxValue, 0, 0, false).Charge(2048);
                    HistoryField<ExecutionBinding> storedField = ReadBinding(stream, reader, budget);
                    ExecutionBinding stored = storedField.Value;
                    long revision = reader.ReadInt64();
                    long end = reader.ReadInt64();
                    char[] tail = new char[DigestBytes * 2];
                    for (int i = 0; i < DigestBytes; i++)
                    {
                        byte b = reader.ReadByte();
                        tail[2 * i] = Hex[b >> 4];
                        tail[2 * i + 1] = Hex[b & 15];
                    }
                    if (stream.Position != stream.Length || revision < 0 || end < 0 || (revision == 0) != (end == 0)) return new HeadDecoding(HistoryFrameStatus.Corrupt, null);
                    if (!SameBinding(stored, binding)) return new HeadDecoding(HistoryFrameStatus.Foreign, null);
                    return new HeadDecoding(HistoryFrameStatus.Valid, new HistoryHead(revision, end, new string(tail)));
                }
            }
            catch (EndOfStreamException) { return new HeadDecoding(HistoryFrameStatus.Corrupt, null); }
            catch (ArgumentException) { return new HeadDecoding(HistoryFrameStatus.Corrupt, null); }
        }

        internal static bool SameHead(HistoryHead first, HistoryHead second)
        {
            if (first == null || second == null) return first == null && second == null;
            return first.Revision == second.Revision && first.EndOffset == second.EndOffset && string.Equals(first.TailDigest, second.TailDigest);
        }

        // [Constraint] SHA-256 of the exact bytes, lowercase hex.
        internal static string Digest(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(bytes); }
            char[] text = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                text[2 * i] = Hex[hash[i] >> 4];
                text[2 * i + 1] = Hex[hash[i] & 15];
            }
            return new string(text);
        }

        private const string Hex = "0123456789abcdef";

        private static byte[] Bytes(string hex)
        {
            byte[] bytes = new byte[DigestBytes];
            for (int i = 0; i < DigestBytes; i++) bytes[i] = (byte)(Nibble(hex[2 * i]) * 16 + Nibble(hex[2 * i + 1]));
            return bytes;
        }

        private static int Nibble(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            throw new ArgumentException("digest");
        }

        // [Constraint] the whole chunk frame starting at offset, or null when it does not fit in the bytes.
        private static byte[] Frame(byte[] bytes, int offset)
        {
            if (bytes.Length - offset < ChunkHeaderBytes) return null;
            ChunkHeader header = ReadChunkHeader(Slice(bytes, offset, ChunkHeaderBytes));
            if (!header.Valid || bytes.Length - offset - ChunkHeaderBytes < header.PayloadLength) return null;
            return Slice(bytes, offset, ChunkHeaderBytes + header.PayloadLength);
        }

        private static byte[] Slice(byte[] bytes, int offset, int length)
        {
            byte[] slice = new byte[length];
            for (int i = 0; i < length; i++) slice[i] = bytes[offset + i];
            return slice;
        }

        // [Constraint] the frame's recorded predecessor equals previous and its payload digest matches its payload.
        private static bool Chained(byte[] frame, string previous)
        {
            byte[] expected = Bytes(previous);
            for (int i = 0; i < DigestBytes; i++) if (frame[ChunkHeaderBytes - 2 * DigestBytes + i] != expected[i]) return false;
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(frame, ChunkHeaderBytes, frame.Length - ChunkHeaderBytes); }
            for (int i = 0; i < DigestBytes; i++) if (frame[ChunkHeaderBytes - DigestBytes + i] != hash[i]) return false;
            return true;
        }

        private static HistoryFold Broken(HistoryFrameStatus status) { return new HistoryFold(status, null, 0, null); }

        // [Constraint] only the ExecutionId ignores ASCII case (its declared identity); Root, ActivationId and
        //   the stored bytes stay exact.
        private static bool SameBinding(ExecutionBinding stored, ExecutionBinding expected)
        {
            if (stored == null || expected == null || stored.Root == null || expected.Root == null) return false;
            return string.Equals(stored.Root.Identity, expected.Root.Identity) && string.Equals(stored.ExecutionId, expected.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(stored.ActivationId, expected.ActivationId);
        }

        // [Constraint] the ASCII-lower spelling of an ExecutionId: the name of its history directory, and the
        //   ExecutionId part of every in-memory key of one execution. Non-ASCII text is left as it is.
        internal static string Folded(string executionId)
        {
            if (executionId == null) return null;
            char[] folded = new char[executionId.Length];
            for (int i = 0; i < executionId.Length; i++)
            {
                char c = executionId[i];
                folded[i] = c >= 'A' && c <= 'Z' ? (char)(c - 'A' + 'a') : c;
            }
            return new string(folded);
        }

        // [Constraint] the in-memory key of one binding: its root, folded ExecutionId and activation id, each exact
        //   apart from the ExecutionId folding.
        internal static string Key(ExecutionBinding binding)
        {
            return (binding.Root == null ? "" : binding.Root.Identity) + "\u0000" + Folded(binding.ExecutionId) + "\u0000" + binding.ActivationId;
        }

        // [Constraint] each measure mirrors its writer field by field, so the measured size is the exact encoded size.
        private static long MText(string value) { return value == null ? 1 : 1 + 4 + 2L * value.Length; }
        private static long MTime(ObservationTime t) { return t == null ? 1 : 1 + MText(t.ClockDomain) + 1 + 8 + 8 + 4 + 16 + 16 + 4 + 8; }
        private static long MSession(ObservedSession s) { return s == null ? 1 : 1 + MText(s.SessionId) + 4; }
        private static long MReference(CommandReference r) { return r == null ? 1 : 1 + MText(r.ExecutionId) + MText(r.AdmissionId) + 8; }

        private static long MBinding(ExecutionBinding b)
        {
            if (b == null) return 1;
            return 1 + 1 + (b.Root == null ? 0 : MText(b.Root.Identity)) + MText(b.ExecutionId) + MText(b.ActivationId);
        }

        private static long MTexts(ImmutableArray<string> values)
        {
            if (values.IsDefault) return 1;
            long size = 1 + 4;
            foreach (string value in values) size += MText(value);
            return size;
        }

        private static long MActivation(ActivationSnapshot a)
        {
            if (a == null) return 1;
            long size = 1 + MBinding(a.Binding) + MText(a.InvocationId);
            ExternalReferences r = a.ExternalReferences;
            size += r == null ? 1 : 1 + MText(r.Run) + MText(r.Test) + MText(r.Attempt);
            size += a.Settings == null ? 1 : 1 + 8 + 1 + 4 + 1;
            size += MPolicy(a.Policy);
            size += a.Deadline == null ? 1 : 1 + 8 + MText(a.Deadline.ClockDomain) + 8;
            return size + MTime(a.Activated) + 8 + MText(a.MeaningDigest) + 8;
        }

        private static long MPolicy(FrozenPolicyResolution p)
        {
            if (p == null) return 1;
            long size = 1 + 4 + MText(p.Digest) + 4;
            PolicyTerms t = p.Terms;
            if (t == null) return size + 1;
            size += 1 + MText(t.SchemaVersion) + 1;
            if (!t.Obligations.IsDefault)
            {
                size += 4;
                foreach (EvidenceObligation o in t.Obligations) size += o == null ? 1 : 1 + 4 + 4 + 1 + (o.TriggerClass.HasValue ? 4 : 0);
            }
            size += t.Capture == null ? 1 : 1 + 8 + 4 + 4 + 4 + 8 + 8 + 8 + 4 + 4 + 4 + 8 + 8 + 8 + 4;
            size += t.Video == null ? 1 : 1 + 4 + 4 + 4 + 4 + 8 + 4 + 8 + 4;
            size += t.Admission == null ? 1 : 1 + 4 + 4 + MText(t.Admission.ExclusionScope) + 8;
            return size;
        }

        private static long MCommand(CommandFact c)
        {
            if (c == null) return 1;
            long size = 1 + MAdmission(c.Admission) + 4;
            EffectIssuance i = c.Issuance;
            size += i == null ? 1 : 1 + MText(i.AttemptId) + 4 + MText(i.Justification) + 8;
            return size + MResult(c.Result) + 4 + 1 + (c.Observations == null ? 0 : MObservations(c.Observations)) + 4 + 4 + 8;
        }

        private static long MAdmission(CommandAdmission a)
        {
            if (a == null) return 1;
            long size = 1 + MReference(a.Reference);
            ProtectedCommandMeaning m = a.Meaning;
            if (m == null) size += 1;
            else size += 1 + MText(m.AuthoredId) + 4 + 4 + MText(m.OriginalCommand) + MText(m.OriginalTarget) + MText(m.Group) + MText(m.SessionId) + MText(m.ProtectedInputDigest) + 4 + MText(m.Page) + MTexts(m.OriginalFields) + MText(m.CollectionRowKey) + 8 + MText(m.TimeoutSource) + MSelection(m.ReadSelection);
            return size + 4 + MTime(a.Started) + 8;
        }

        private static long MResult(ObjectiveResult value)
        {
            if (value == null) return 1;
            return 1 + 4 + MObservations(value.Observations);
        }

        private static long MObservations(CommandObservations r)
        {
            long size = 1 + 1 + MText(r.ProviderCode) + 1;
            if (!r.Details.IsDefault)
            {
                size += 4;
                foreach (CommandDetail d in r.Details) size += MDetail(d);
            }
            size += 1;
            if (!r.Diagnostics.IsDefault)
            {
                size += 4;
                foreach (ResultDiagnostic d in r.Diagnostics) size += d == null ? 1 : 1 + MText(d.Kind) + MText(d.Message) + 4 + MTime(d.Observed);
            }
            size += 4 + 1;
            if (!r.Polls.IsDefault)
            {
                size += 4;
                foreach (ResultPoll p in r.Polls) size += p == null ? 1 : 1 + 4 + 1 + MTime(p.Observed);
            }
            return size + MSession(r.Session) + MTime(r.EffectStarted) + 1 + (r.Elapsed.HasValue ? 8 : 0) + MTime(r.Observed);
        }

        private static long MDetail(CommandDetail d)
        {
            if (d == null) return 1;
            long size = 1 + MText(d.Identity) + MText(d.ParentIdentity) + MText(d.Stage) + 4 + MTime(d.Observed) + 1;
            if (d.Cells.IsDefault) return size;
            size += 4;
            foreach (ComparisonCell c in d.Cells) size += c == null ? 1 : 1 + 4 + MText(c.Column) + MText(c.ProtectedExpected) + 4 + MText(c.ProtectedObserved) + MText(c.Matcher) + 1;
            return size;
        }

        private static long MEvent(LifecycleFact e)
        {
            if (e == null) return 1;
            long size = 1 + MText(e.Identity) + 4 * 5 + MText(e.ParticipantId);
            size += e.Participant == null ? 1 : 1 + 4 + 16 + MText(e.Participant.Role);
            size += MReference(e.Command) + MTime(e.Observed) + MTime(e.Source) + MTime(e.OwnClosureBegan) + 4 + MSession(e.ClosureTarget) + MSession(e.Session);
            size += e.AuthorityEnd == null ? 1 : 1 + 8 + 8;
            return size + 8;
        }

        private static long MTerminal(TerminalSnapshot t)
        {
            if (t == null) return 1;
            return 1 + MText(t.Identity) + 4 + 8 + 8 + MTime(t.Observed) + (t.Basis == null ? 1 : 1 + 4 + MText(t.Basis.FactId));
        }

        private static long MClosure(CommandRecordingClosure c) { return c == null ? 1 : 1 + 8 + MTime(c.Observed); }

        private static void WriteText(BinaryWriter w, string value)
        {
            if (value == null) { w.Write((byte)0); return; }
            w.Write((byte)1);
            w.Write(value.Length);
            for (int i = 0; i < value.Length; i++) w.Write((ushort)value[i]);
        }

        private static HistoryField<string> ReadText(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<string>.Stop(budget);
            int length = r.ReadInt32();
            if (length < 0 || (long)length * 2 > s.Length - s.Position) throw new ArgumentException("text length");
            budget = budget.Charge(64L + 4L * length, 32L + 2L * length);
            if (budget.Exceeded) return HistoryField<string>.Stop(budget);
            char[] text = new char[length];
            for (int i = 0; i < length; i++) text[i] = (char)r.ReadUInt16();
            return new HistoryField<string>(new string(text), budget);
        }

        private static void WriteFlag(BinaryWriter w, bool value) { w.Write(value ? (byte)1 : (byte)0); }

        private static HistoryField<bool> ReadFlag(BinaryReader r, HistoryDecodeBudget budget)
        {
            byte value = r.ReadByte();
            if (value > 1) throw new ArgumentException("flag");
            // [Constraint] flags allocate nothing. Each owning reader reserves its actual typed object separately.
            return new HistoryField<bool>(value == 1, budget);
        }

        private static void WriteSpan(BinaryWriter w, TimeSpan value) { w.Write(value.Ticks); }
        private static TimeSpan ReadSpan(BinaryReader r) { return new TimeSpan(r.ReadInt64()); }

        private static void WriteMoment(BinaryWriter w, DateTimeOffset value) { w.Write(value.Ticks); w.Write(value.Offset.Ticks); }

        private static DateTimeOffset ReadMoment(BinaryReader r)
        {
            long ticks = r.ReadInt64();
            long offset = r.ReadInt64();
            return new DateTimeOffset(ticks, new TimeSpan(offset));
        }

        private static HistoryField<int> ReadCount(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            int count = r.ReadInt32();
            if (count < 0 || count > s.Length - s.Position) throw new ArgumentException("count");
            budget = budget.Charge(64L + 16L * count, 32L + 8L * count);
            return new HistoryField<int>(count, budget);
        }

        private static void WriteTexts(BinaryWriter w, ImmutableArray<string> values)
        {
            WriteFlag(w, !values.IsDefault);
            if (values.IsDefault) return;
            w.Write(values.Length);
            foreach (string value in values) WriteText(w, value);
        }

        private static HistoryField<ImmutableArray<string>> ReadTexts(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<ImmutableArray<string>>.Stop(budget);
            HistoryField<int> count = ReadCount(s, r, budget); budget = count.Budget;
            if (budget.Exceeded) return HistoryField<ImmutableArray<string>>.Stop(budget);
            string[] items = new string[count.Value];
            for (int i = 0; i < items.Length; i++)
            {
                HistoryField<string> item = ReadText(s, r, budget); budget = item.Budget;
                if (budget.Exceeded) return HistoryField<ImmutableArray<string>>.Stop(budget);
                items[i] = item.Value;
            }
            return new HistoryField<ImmutableArray<string>>(ImmutableArray.Create(items), budget);
        }

        private static void WriteBinding(BinaryWriter w, ExecutionBinding value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteFlag(w, value.Root != null);
            if (value.Root != null) WriteText(w, value.Root.Identity);
            WriteText(w, value.ExecutionId);
            WriteText(w, value.ActivationId);
        }

        private static HistoryField<ExecutionBinding> ReadBinding(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<ExecutionBinding>.Stop(budget);
            budget = budget.Charge(48);
            if (budget.Exceeded) return HistoryField<ExecutionBinding>.Stop(budget);
            HistoryField<bool> rootPresent = ReadFlag(r, budget); budget = rootPresent.Budget;
            if (budget.Exceeded) return HistoryField<ExecutionBinding>.Stop(budget);
            StorageRoot root = null;
            if (rootPresent.Value)
            {
                budget = budget.Charge(32);
                if (budget.Exceeded) return HistoryField<ExecutionBinding>.Stop(budget);
                HistoryField<string> identity = ReadText(s, r, budget); budget = identity.Budget;
                if (budget.Exceeded) return HistoryField<ExecutionBinding>.Stop(budget);
                root = new StorageRoot(identity.Value);
            }
            HistoryField<string> execution = ReadText(s, r, budget); budget = execution.Budget;
            if (budget.Exceeded) return HistoryField<ExecutionBinding>.Stop(budget);
            HistoryField<string> activation = ReadText(s, r, budget); budget = activation.Budget;
            if (budget.Exceeded) return HistoryField<ExecutionBinding>.Stop(budget);
            return new HistoryField<ExecutionBinding>(new ExecutionBinding(root, execution.Value, activation.Value), budget);
        }

        private static void WriteTime(BinaryWriter w, ObservationTime value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.ClockDomain);
            WriteFlag(w, value.SourceKnown);
            w.Write(value.SourceTick);
            w.Write(value.ReceiptTick);
            w.Write((int)value.UtcDisposition);
            WriteMoment(w, value.UtcBefore);
            WriteMoment(w, value.UtcAfter);
            w.Write((int)value.Shape);
            WriteSpan(w, value.Precision);
        }

        private static HistoryField<ObservationTime> ReadTime(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<ObservationTime>.Stop(budget);
            budget = budget.Charge(128);
            if (budget.Exceeded) return HistoryField<ObservationTime>.Stop(budget);
            HistoryField<string> domain = ReadText(s, r, budget); budget = domain.Budget;
            if (budget.Exceeded) return HistoryField<ObservationTime>.Stop(budget);
            HistoryField<bool> known = ReadFlag(r, budget); budget = known.Budget;
            if (budget.Exceeded) return HistoryField<ObservationTime>.Stop(budget);
            long source = r.ReadInt64(), receipt = r.ReadInt64();
            Disposition disposition = (Disposition)r.ReadInt32();
            DateTimeOffset before = ReadMoment(r), after = ReadMoment(r);
            TimeShape shape = (TimeShape)r.ReadInt32();
            return new HistoryField<ObservationTime>(new ObservationTime(domain.Value, known.Value, source, receipt, disposition, before, after, shape, ReadSpan(r)), budget);
        }

        private static void WriteActivation(BinaryWriter w, ActivationSnapshot value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteBinding(w, value.Binding);
            WriteText(w, value.InvocationId);
            WriteReferences(w, value.ExternalReferences);
            WriteFlag(w, value.Settings != null);
            if (value.Settings != null)
            {
                WriteSpan(w, value.Settings.ExecutionDuration);
                WriteFlag(w, value.Settings.DurationOverridden);
                w.Write(value.Settings.SoftFailureMaximum);
                WriteFlag(w, value.Settings.SoftFailureOverridden);
            }
            WritePolicy(w, value.Policy);
            WriteFlag(w, value.Deadline != null);
            if (value.Deadline != null)
            {
                w.Write(value.Deadline.ArmedMonotonicTick);
                WriteText(w, value.Deadline.ClockDomain);
                WriteSpan(w, value.Deadline.Duration);
            }
            WriteTime(w, value.Activated);
            w.Write(value.Revision);
            WriteText(w, value.MeaningDigest);
            w.Write(value.LiveEpoch);
        }

        private static HistoryField<ActivationSnapshot> ReadActivation(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<ActivationSnapshot>.Stop(budget);
            budget = budget.Charge(96);
            if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
            HistoryField<ExecutionBinding> binding = ReadBinding(s, r, budget); budget = binding.Budget;
            if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
            HistoryField<string> invocation = ReadText(s, r, budget); budget = invocation.Budget;
            if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
            HistoryField<ExternalReferences> references = ReadReferences(s, r, budget); budget = references.Budget;
            if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
            HistoryField<bool> settingsPresent = ReadFlag(r, budget); budget = settingsPresent.Budget;
            if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
            LifecycleSettings settings = null;
            if (settingsPresent.Value)
            {
                budget = budget.Charge(48);
                if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
                TimeSpan duration = ReadSpan(r);
                HistoryField<bool> durationOverridden = ReadFlag(r, budget); budget = durationOverridden.Budget;
                if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
                int softMaximum = r.ReadInt32();
                HistoryField<bool> softOverridden = ReadFlag(r, budget); budget = softOverridden.Budget;
                if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
                settings = new LifecycleSettings(duration, durationOverridden.Value, softMaximum, softOverridden.Value);
            }
            HistoryField<FrozenPolicyResolution> policy = ReadPolicy(s, r, budget); budget = policy.Budget;
            if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
            HistoryField<bool> deadlinePresent = ReadFlag(r, budget); budget = deadlinePresent.Budget;
            if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
            DeadlineCoordinates deadline = null;
            if (deadlinePresent.Value)
            {
                budget = budget.Charge(48);
                if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
                long tick = r.ReadInt64();
                HistoryField<string> domain = ReadText(s, r, budget); budget = domain.Budget;
                if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
                deadline = new DeadlineCoordinates(tick, domain.Value, ReadSpan(r));
            }
            HistoryField<ObservationTime> activated = ReadTime(s, r, budget); budget = activated.Budget;
            if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
            long revision = r.ReadInt64();
            HistoryField<string> meaning = ReadText(s, r, budget); budget = meaning.Budget;
            if (budget.Exceeded) return HistoryField<ActivationSnapshot>.Stop(budget);
            return new HistoryField<ActivationSnapshot>(new ActivationSnapshot(binding.Value, invocation.Value, references.Value, settings, policy.Value,
                deadline, activated.Value, revision, meaning.Value, r.ReadInt64()), budget);
        }

        private static void WriteReferences(BinaryWriter w, ExternalReferences value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.Run);
            WriteText(w, value.Test);
            WriteText(w, value.Attempt);
        }

        private static HistoryField<ExternalReferences> ReadReferences(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<ExternalReferences>.Stop(budget);
            budget = budget.Charge(48);
            if (budget.Exceeded) return HistoryField<ExternalReferences>.Stop(budget);
            HistoryField<string> run = ReadText(s, r, budget); budget = run.Budget;
            if (budget.Exceeded) return HistoryField<ExternalReferences>.Stop(budget);
            HistoryField<string> test = ReadText(s, r, budget); budget = test.Budget;
            if (budget.Exceeded) return HistoryField<ExternalReferences>.Stop(budget);
            HistoryField<string> attempt = ReadText(s, r, budget); budget = attempt.Budget;
            return budget.Exceeded ? HistoryField<ExternalReferences>.Stop(budget) : new HistoryField<ExternalReferences>(new ExternalReferences(run.Value, test.Value, attempt.Value), budget);
        }

        private static void WritePolicy(BinaryWriter w, FrozenPolicyResolution value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            w.Write((int)value.Kind);
            WriteText(w, value.Digest);
            WriteTerms(w, value.Terms);
            w.Write((int)value.InvalidReason);
        }

        private static HistoryField<FrozenPolicyResolution> ReadPolicy(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<FrozenPolicyResolution>.Stop(budget);
            budget = budget.Charge(48);
            if (budget.Exceeded) return HistoryField<FrozenPolicyResolution>.Stop(budget);
            FrozenPolicyKind kind = (FrozenPolicyKind)r.ReadInt32();
            HistoryField<string> digest = ReadText(s, r, budget); budget = digest.Budget;
            if (budget.Exceeded) return HistoryField<FrozenPolicyResolution>.Stop(budget);
            HistoryField<PolicyTerms> terms = ReadTerms(s, r, budget); budget = terms.Budget;
            if (budget.Exceeded) return HistoryField<FrozenPolicyResolution>.Stop(budget);
            return new HistoryField<FrozenPolicyResolution>(new FrozenPolicyResolution(kind, digest.Value, terms.Value, (InvalidSettingsReason)r.ReadInt32()), budget);
        }

        private static void WriteTerms(BinaryWriter w, PolicyTerms value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.SchemaVersion);
            WriteFlag(w, !value.Obligations.IsDefault);
            if (!value.Obligations.IsDefault)
            {
                w.Write(value.Obligations.Length);
                foreach (EvidenceObligation obligation in value.Obligations)
                {
                    WriteFlag(w, obligation != null);
                    if (obligation == null) continue;
                    w.Write((int)obligation.Source);
                    w.Write((int)obligation.Requirement);
                    WriteFlag(w, obligation.TriggerClass.HasValue);
                    if (obligation.TriggerClass.HasValue) w.Write((int)obligation.TriggerClass.Value);
                }
            }
            CaptureTerms capture = value.Capture;
            WriteFlag(w, capture != null);
            if (capture != null)
            {
                WriteSpan(w, capture.FrameCadence);
                w.Write(capture.FrameWidth);
                w.Write(capture.FrameHeight);
                w.Write(capture.JpegQuality);
                w.Write(capture.MaxJpegBytes);
                WriteSpan(w, capture.LeadIn);
                WriteSpan(w, capture.ActiveProtectionMaximum);
                w.Write(capture.MaxFramesPerWindow);
                w.Write(capture.MaxWindows);
                w.Write(capture.MaxExecutionFrames);
                w.Write(capture.EvidenceByteBound);
                w.Write(capture.RequiredReserveBytes);
                WriteSpan(w, capture.SampleCadence);
                w.Write(capture.MaxOwedRecords);
            }
            VideoSpecification video = value.Video;
            WriteFlag(w, video != null);
            if (video != null)
            {
                w.Write(video.Width);
                w.Write(video.Height);
                w.Write(video.FramesPerSecond);
                w.Write(video.TargetBitsPerSecond);
                w.Write(video.MaxVideoBytes);
                w.Write(video.QueueFrames);
                w.Write(video.QueueBytes);
                w.Write(video.MaxVideoJobs);
            }
            AdmissionTerms admission = value.Admission;
            WriteFlag(w, admission != null);
            if (admission != null)
            {
                w.Write(admission.StartBelowCpuPercent);
                w.Write(admission.PauseAtCpuPercent);
                WriteText(w, admission.ExclusionScope);
                WriteSpan(w, admission.WorkerIdleBound);
            }
        }

        private static HistoryField<PolicyTerms> ReadTerms(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<PolicyTerms>.Stop(budget);
            budget = budget.Charge(64);
            if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
            HistoryField<string> schema = ReadText(s, r, budget); budget = schema.Budget;
            if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
            ImmutableArray<EvidenceObligation> obligations = default(ImmutableArray<EvidenceObligation>);
            HistoryField<bool> obligationsPresent = ReadFlag(r, budget); budget = obligationsPresent.Budget;
            if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
            if (obligationsPresent.Value)
            {
                HistoryField<int> count = ReadCount(s, r, budget); budget = count.Budget;
                if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
                EvidenceObligation[] items = new EvidenceObligation[count.Value];
                for (int i = 0; i < items.Length; i++)
                {
                    HistoryField<bool> itemPresent = ReadFlag(r, budget); budget = itemPresent.Budget;
                    if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
                    if (!itemPresent.Value) continue;
                    budget = budget.Charge(48);
                    if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
                    EvidenceSourceKind source = (EvidenceSourceKind)r.ReadInt32();
                    EvidenceRequirement requirement = (EvidenceRequirement)r.ReadInt32();
                    HistoryField<bool> triggerPresent = ReadFlag(r, budget); budget = triggerPresent.Budget;
                    if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
                    TriggerClass? trigger = triggerPresent.Value ? (TriggerClass)r.ReadInt32() : (TriggerClass?)null;
                    items[i] = new EvidenceObligation(source, requirement, trigger);
                }
                obligations = ImmutableArray.Create(items);
            }
            CaptureTerms capture = null;
            HistoryField<bool> capturePresent = ReadFlag(r, budget); budget = capturePresent.Budget;
            if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
            if (capturePresent.Value)
            {
                budget = budget.Charge(128);
                if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
                TimeSpan cadence = ReadSpan(r);
                int width = r.ReadInt32(), height = r.ReadInt32(), quality = r.ReadInt32();
                long maxJpeg = r.ReadInt64();
                TimeSpan leadIn = ReadSpan(r), protection = ReadSpan(r);
                int perWindow = r.ReadInt32(), windows = r.ReadInt32(), frames = r.ReadInt32();
                long byteBound = r.ReadInt64(), reserve = r.ReadInt64();
                TimeSpan sample = ReadSpan(r);
                capture = new CaptureTerms(cadence, width, height, quality, maxJpeg, leadIn, protection, perWindow, windows, frames, byteBound, reserve, sample, r.ReadInt32());
            }
            VideoSpecification video = null;
            HistoryField<bool> videoPresent = ReadFlag(r, budget); budget = videoPresent.Budget;
            if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
            if (videoPresent.Value)
            {
                budget = budget.Charge(80);
                if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
                int width = r.ReadInt32(), height = r.ReadInt32(), fps = r.ReadInt32(), bits = r.ReadInt32();
                long maxBytes = r.ReadInt64();
                int queueFrames = r.ReadInt32();
                long queueBytes = r.ReadInt64();
                video = new VideoSpecification(width, height, fps, bits, maxBytes, queueFrames, queueBytes, r.ReadInt32());
            }
            AdmissionTerms admission = null;
            HistoryField<bool> admissionPresent = ReadFlag(r, budget); budget = admissionPresent.Budget;
            if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
            if (admissionPresent.Value)
            {
                budget = budget.Charge(48);
                if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
                int start = r.ReadInt32(), pause = r.ReadInt32();
                HistoryField<string> scope = ReadText(s, r, budget); budget = scope.Budget;
                if (budget.Exceeded) return HistoryField<PolicyTerms>.Stop(budget);
                admission = new AdmissionTerms(start, pause, scope.Value, ReadSpan(r));
            }
            return new HistoryField<PolicyTerms>(new PolicyTerms(schema.Value, obligations, capture, video, admission), budget);
        }

        // [Constraint] version 3's command shape: the stage governs the payload. Completed carries its Result and no
        //   Observations of its own; Uncertain carries no Result and may carry its own Observations; Admitted and
        //   Issued carry neither; any other value names no stage. A contradictory command or an unknown stage is
        //   invalid input to the writer (ArgumentException) and a Corrupt version 3 frame to the reader; versions 1
        //   and 2 are read as written, whatever shape they hold.
        private static bool Canonical(CommandStage stage, ObjectiveResult result, CommandObservations observations)
        {
            if (stage == CommandStage.Completed) return result != null && observations == null;
            if (stage == CommandStage.Uncertain) return result == null;
            if (stage == CommandStage.Admitted || stage == CommandStage.Issued) return result == null && observations == null;
            return false;
        }

        private static void WriteCommand(BinaryWriter w, CommandFact value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            if (!Canonical(value.Stage, value.Result, value.Observations)) throw new ArgumentException("command shape");
            WriteAdmission(w, value.Admission);
            w.Write((int)value.Stage);
            EffectIssuance issuance = value.Issuance;
            WriteFlag(w, issuance != null);
            if (issuance != null)
            {
                WriteText(w, issuance.AttemptId);
                w.Write((int)issuance.Reason);
                WriteText(w, issuance.Justification);
                w.Write(issuance.IssuedRevision);
            }
            WriteResult(w, value.Result);
            w.Write((int)value.Uncertainty);
            WriteFlag(w, value.Observations != null);
            if (value.Observations != null) WriteObservations(w, value.Observations);
            w.Write((int)value.Continuation);
            w.Write(value.SoftFailureCount);
            w.Write(value.Revision);
        }

        // [Constraint] a command fact is read under its frame's version: version 3 carries the fact's own
        //   observations (presence flag, then the result's observation sequence) after the uncertainty; versions 1
        //   and 2 do not, and yield Observations null (absent, never empty-filled).
        private static HistoryField<CommandFact> ReadCommand(MemoryStream s, BinaryReader r, int version, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<CommandFact>.Stop(budget);
            budget = budget.Charge(96);
            if (budget.Exceeded) return HistoryField<CommandFact>.Stop(budget);
            HistoryField<CommandAdmission> admission = ReadAdmission(s, r, version, budget); budget = admission.Budget;
            if (budget.Exceeded) return HistoryField<CommandFact>.Stop(budget);
            CommandStage stage = (CommandStage)r.ReadInt32();
            EffectIssuance issuance = null;
            HistoryField<bool> issuancePresent = ReadFlag(r, budget); budget = issuancePresent.Budget;
            if (budget.Exceeded) return HistoryField<CommandFact>.Stop(budget);
            if (issuancePresent.Value)
            {
                budget = budget.Charge(48);
                if (budget.Exceeded) return HistoryField<CommandFact>.Stop(budget);
                HistoryField<string> attempt = ReadText(s, r, budget); budget = attempt.Budget;
                if (budget.Exceeded) return HistoryField<CommandFact>.Stop(budget);
                EffectReason reason = (EffectReason)r.ReadInt32();
                HistoryField<string> justification = ReadText(s, r, budget); budget = justification.Budget;
                if (budget.Exceeded) return HistoryField<CommandFact>.Stop(budget);
                issuance = new EffectIssuance(attempt.Value, reason, justification.Value, r.ReadInt64());
            }
            HistoryField<ObjectiveResult> result = ReadResult(s, r, version, budget); budget = result.Budget;
            if (budget.Exceeded) return HistoryField<CommandFact>.Stop(budget);
            UncertaintyKind uncertainty = (UncertaintyKind)r.ReadInt32();
            CommandObservations observations = null;
            if (version >= 3)
            {
                HistoryField<bool> observationsPresent = ReadFlag(r, budget); budget = observationsPresent.Budget;
                if (budget.Exceeded) return HistoryField<CommandFact>.Stop(budget);
                if (observationsPresent.Value)
                {
                    HistoryField<CommandObservations> read = ReadObservations(s, r, version, budget); budget = read.Budget;
                    if (budget.Exceeded) return HistoryField<CommandFact>.Stop(budget);
                    observations = read.Value;
                }
            }
            if (version >= 3 && !Canonical(stage, result.Value, observations)) throw new ArgumentException("command shape");
            ContinuationKind continuation = (ContinuationKind)r.ReadInt32();
            int softFailures = r.ReadInt32();
            return new HistoryField<CommandFact>(new CommandFact(admission.Value, stage, issuance, result.Value, uncertainty, observations, continuation, softFailures, r.ReadInt64()), budget);
        }

        private static void WriteReference(BinaryWriter w, CommandReference value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.ExecutionId);
            WriteText(w, value.AdmissionId);
            w.Write(value.Sequence);
        }

        private static HistoryField<CommandReference> ReadReference(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<CommandReference>.Stop(budget);
            budget = budget.Charge(48);
            if (budget.Exceeded) return HistoryField<CommandReference>.Stop(budget);
            HistoryField<string> execution = ReadText(s, r, budget); budget = execution.Budget;
            if (budget.Exceeded) return HistoryField<CommandReference>.Stop(budget);
            HistoryField<string> admission = ReadText(s, r, budget); budget = admission.Budget;
            if (budget.Exceeded) return HistoryField<CommandReference>.Stop(budget);
            return new HistoryField<CommandReference>(new CommandReference(execution.Value, admission.Value, r.ReadInt64()), budget);
        }

        private static void WriteAdmission(BinaryWriter w, CommandAdmission value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteReference(w, value.Reference);
            ProtectedCommandMeaning meaning = value.Meaning;
            WriteFlag(w, meaning != null);
            if (meaning != null)
            {
                WriteText(w, meaning.AuthoredId);
                w.Write(meaning.Row);
                w.Write((int)meaning.Intent);
                WriteText(w, meaning.OriginalCommand);
                WriteText(w, meaning.OriginalTarget);
                WriteText(w, meaning.Group);
                WriteText(w, meaning.SessionId);
                WriteText(w, meaning.ProtectedInputDigest);
                w.Write((int)meaning.WaitIntent);
                WriteText(w, meaning.Page);
                WriteTexts(w, meaning.OriginalFields);
                WriteText(w, meaning.CollectionRowKey);
                WriteSpan(w, meaning.EffectiveTimeout);
                WriteText(w, meaning.TimeoutSource);
                WriteSelection(w, meaning.ReadSelection);
            }
            w.Write((int)value.Classification);
            WriteTime(w, value.Started);
            w.Write(value.Revision);
        }

        private static HistoryField<CommandAdmission> ReadAdmission(MemoryStream s, BinaryReader r, int version, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<CommandAdmission>.Stop(budget);
            budget = budget.Charge(64);
            if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
            HistoryField<CommandReference> reference = ReadReference(s, r, budget); budget = reference.Budget;
            if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
            ProtectedCommandMeaning meaning = null;
            HistoryField<bool> meaningPresent = ReadFlag(r, budget); budget = meaningPresent.Budget;
            if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
            if (meaningPresent.Value)
            {
                budget = budget.Charge(192);
                if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
                HistoryField<string> authored = ReadText(s, r, budget); budget = authored.Budget;
                if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
                int row = r.ReadInt32();
                CommandIntent intent = (CommandIntent)r.ReadInt32();
                HistoryField<string> command = ReadText(s, r, budget); budget = command.Budget;
                if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
                HistoryField<string> target = ReadText(s, r, budget); budget = target.Budget;
                if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
                HistoryField<string> group = ReadText(s, r, budget); budget = group.Budget;
                if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
                HistoryField<string> session = ReadText(s, r, budget); budget = session.Budget;
                if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
                HistoryField<string> digest = ReadText(s, r, budget); budget = digest.Budget;
                if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
                WaitIntent wait = (WaitIntent)r.ReadInt32();
                HistoryField<string> page = ReadText(s, r, budget); budget = page.Budget;
                if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
                HistoryField<ImmutableArray<string>> fields = ReadTexts(s, r, budget); budget = fields.Budget;
                if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
                HistoryField<string> rowKey = ReadText(s, r, budget); budget = rowKey.Budget;
                if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
                TimeSpan timeout = ReadSpan(r);
                HistoryField<string> timeoutSource = ReadText(s, r, budget); budget = timeoutSource.Budget;
                if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
                BrowserReadSelection selection = null;
                if (version >= 4)
                {
                    HistoryField<BrowserReadSelection> read = ReadSelection(s, r, budget); budget = read.Budget;
                    if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
                    selection = read.Value;
                }
                meaning = new ProtectedCommandMeaning(authored.Value, row, intent, command.Value, target.Value, group.Value, session.Value,
                    digest.Value, wait, page.Value, fields.Value, rowKey.Value, timeout, timeoutSource.Value, selection);
            }
            EffectiveClassification classification = (EffectiveClassification)r.ReadInt32();
            HistoryField<ObservationTime> started = ReadTime(s, r, budget); budget = started.Budget;
            if (budget.Exceeded) return HistoryField<CommandAdmission>.Stop(budget);
            return new HistoryField<CommandAdmission>(new CommandAdmission(reference.Value, meaning, classification, started.Value, r.ReadInt64()), budget);
        }

        private static long MSelection(BrowserReadSelection value)
        {
            return value == null ? 1 : 1 + 4 + MText(value.KeyColumn) + MText(value.RowKey) + MTexts(value.Columns);
        }

        private static void WriteSelection(BinaryWriter w, BrowserReadSelection value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            if (value.Kind < BrowserReadKind.None || value.Kind > BrowserReadKind.TableRow) throw new ArgumentException("read selection");
            w.Write((int)value.Kind);
            WriteText(w, value.KeyColumn);
            WriteText(w, value.RowKey);
            WriteTexts(w, value.Columns);
        }

        private static HistoryField<BrowserReadSelection> ReadSelection(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<BrowserReadSelection>.Stop(budget);
            budget = budget.Charge(48);
            if (budget.Exceeded) return HistoryField<BrowserReadSelection>.Stop(budget);
            BrowserReadKind kind = (BrowserReadKind)r.ReadInt32();
            if (kind < BrowserReadKind.None || kind > BrowserReadKind.TableRow) throw new ArgumentException("read selection");
            HistoryField<string> key = ReadText(s, r, budget); budget = key.Budget;
            if (budget.Exceeded) return HistoryField<BrowserReadSelection>.Stop(budget);
            HistoryField<string> row = ReadText(s, r, budget); budget = row.Budget;
            if (budget.Exceeded) return HistoryField<BrowserReadSelection>.Stop(budget);
            HistoryField<ImmutableArray<string>> columns = ReadTexts(s, r, budget); budget = columns.Budget;
            return budget.Exceeded ? HistoryField<BrowserReadSelection>.Stop(budget)
                : new HistoryField<BrowserReadSelection>(new BrowserReadSelection(kind, key.Value, row.Value, columns.Value), budget);
        }

        private static void WriteSession(BinaryWriter w, ObservedSession value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.SessionId);
            w.Write(value.Occurrence);
        }

        private static HistoryField<ObservedSession> ReadSession(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<ObservedSession>.Stop(budget);
            budget = budget.Charge(32);
            if (budget.Exceeded) return HistoryField<ObservedSession>.Stop(budget);
            HistoryField<string> identity = ReadText(s, r, budget); budget = identity.Budget;
            return budget.Exceeded ? HistoryField<ObservedSession>.Stop(budget) : new HistoryField<ObservedSession>(new ObservedSession(identity.Value, r.ReadInt32()), budget);
        }

        // [Constraint] a result is its presence flag, its kind, then its observations in their field sequence (no
        //   presence flag of their own: a recorded result always carries them); only Elapsed's encoding is versioned.
        private static void WriteResult(BinaryWriter w, ObjectiveResult result)
        {
            WriteFlag(w, result != null);
            if (result == null) return;
            w.Write((int)result.Kind);
            WriteObservations(w, result.Observations);
        }

        private static HistoryField<ObjectiveResult> ReadResult(MemoryStream s, BinaryReader r, int version, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<ObjectiveResult>.Stop(budget);
            budget = budget.Charge(32);
            if (budget.Exceeded) return HistoryField<ObjectiveResult>.Stop(budget);
            ObjectiveResultKind kind = (ObjectiveResultKind)r.ReadInt32();
            HistoryField<CommandObservations> observations = ReadObservations(s, r, version, budget); budget = observations.Budget;
            return budget.Exceeded ? HistoryField<ObjectiveResult>.Stop(budget) : new HistoryField<ObjectiveResult>(new ObjectiveResult(kind, observations.Value), budget);
        }

        private static void WriteObservations(BinaryWriter w, CommandObservations value)
        {
            WriteFlag(w, value.EffectObserved);
            WriteFlag(w, value.CompletionObserved);
            WriteText(w, value.ProviderCode);
            WriteFlag(w, !value.Details.IsDefault);
            if (!value.Details.IsDefault)
            {
                w.Write(value.Details.Length);
                foreach (CommandDetail detail in value.Details) WriteDetail(w, detail);
            }
            WriteFlag(w, !value.Diagnostics.IsDefault);
            if (!value.Diagnostics.IsDefault)
            {
                w.Write(value.Diagnostics.Length);
                foreach (ResultDiagnostic diagnostic in value.Diagnostics)
                {
                    WriteFlag(w, diagnostic != null);
                    if (diagnostic == null) continue;
                    WriteText(w, diagnostic.Kind);
                    WriteText(w, diagnostic.Message);
                    w.Write(diagnostic.OmittedBytes);
                    WriteTime(w, diagnostic.Observed);
                }
            }
            w.Write((int)value.DiagnosticsCollection);
            WriteFlag(w, !value.Polls.IsDefault);
            if (!value.Polls.IsDefault)
            {
                w.Write(value.Polls.Length);
                foreach (ResultPoll poll in value.Polls)
                {
                    WriteFlag(w, poll != null);
                    if (poll == null) continue;
                    w.Write(poll.Index);
                    WriteFlag(w, poll.Satisfied);
                    WriteTime(w, poll.Observed);
                }
            }
            WriteSession(w, value.Session);
            WriteTime(w, value.EffectStarted);
            WriteFlag(w, value.Elapsed.HasValue);
            if (value.Elapsed.HasValue) WriteSpan(w, value.Elapsed.Value);
            WriteTime(w, value.Observed);
        }

        private static HistoryField<CommandObservations> ReadObservations(MemoryStream s, BinaryReader r, int version, HistoryDecodeBudget budget)
        {
            budget = budget.Charge(112);
            if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
            HistoryField<bool> effect = ReadFlag(r, budget); budget = effect.Budget;
            if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
            HistoryField<bool> completion = ReadFlag(r, budget); budget = completion.Budget;
            if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
            HistoryField<string> provider = ReadText(s, r, budget); budget = provider.Budget;
            if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
            ImmutableArray<CommandDetail> details = default(ImmutableArray<CommandDetail>);
            HistoryField<bool> detailsPresent = ReadFlag(r, budget); budget = detailsPresent.Budget;
            if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
            if (detailsPresent.Value)
            {
                HistoryField<int> count = ReadCount(s, r, budget); budget = count.Budget;
                if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                CommandDetail[] items = new CommandDetail[count.Value];
                for (int i = 0; i < items.Length; i++)
                {
                    HistoryField<CommandDetail> item = ReadDetail(s, r, budget); budget = item.Budget;
                    if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                    items[i] = item.Value;
                }
                details = ImmutableArray.Create(items);
            }
            ImmutableArray<ResultDiagnostic> diagnostics = default(ImmutableArray<ResultDiagnostic>);
            HistoryField<bool> diagnosticsPresent = ReadFlag(r, budget); budget = diagnosticsPresent.Budget;
            if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
            if (diagnosticsPresent.Value)
            {
                HistoryField<int> count = ReadCount(s, r, budget); budget = count.Budget;
                if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                ResultDiagnostic[] items = new ResultDiagnostic[count.Value];
                for (int i = 0; i < items.Length; i++)
                {
                    HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
                    if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                    if (!present.Value) continue;
                    budget = budget.Charge(48);
                    if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                    HistoryField<string> kind = ReadText(s, r, budget); budget = kind.Budget;
                    if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                    HistoryField<string> message = ReadText(s, r, budget); budget = message.Budget;
                    if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                    int omitted = r.ReadInt32();
                    HistoryField<ObservationTime> observed = ReadTime(s, r, budget); budget = observed.Budget;
                    if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                    items[i] = new ResultDiagnostic(kind.Value, message.Value, omitted, observed.Value);
                }
                diagnostics = ImmutableArray.Create(items);
            }
            DiagnosticsCollection collection = (DiagnosticsCollection)r.ReadInt32();
            ImmutableArray<ResultPoll> polls = default(ImmutableArray<ResultPoll>);
            HistoryField<bool> pollsPresent = ReadFlag(r, budget); budget = pollsPresent.Budget;
            if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
            if (pollsPresent.Value)
            {
                HistoryField<int> count = ReadCount(s, r, budget); budget = count.Budget;
                if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                ResultPoll[] items = new ResultPoll[count.Value];
                for (int i = 0; i < items.Length; i++)
                {
                    HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
                    if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                    if (!present.Value) continue;
                    budget = budget.Charge(48);
                    if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                    int index = r.ReadInt32();
                    HistoryField<bool> satisfied = ReadFlag(r, budget); budget = satisfied.Budget;
                    if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                    HistoryField<ObservationTime> observed = ReadTime(s, r, budget); budget = observed.Budget;
                    if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                    items[i] = new ResultPoll(index, satisfied.Value, observed.Value);
                }
                polls = ImmutableArray.Create(items);
            }
            HistoryField<ObservedSession> session = ReadSession(s, r, budget); budget = session.Budget;
            if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
            HistoryField<ObservationTime> effectStarted = ReadTime(s, r, budget); budget = effectStarted.Budget;
            if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
            bool elapsedPresent = true;
            if (version >= 3)
            {
                HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
                if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
                elapsedPresent = present.Value;
            }
            TimeSpan? elapsed = elapsedPresent ? ReadSpan(r) : (TimeSpan?)null;
            HistoryField<ObservationTime> final = ReadTime(s, r, budget); budget = final.Budget;
            if (budget.Exceeded) return HistoryField<CommandObservations>.Stop(budget);
            return new HistoryField<CommandObservations>(new CommandObservations(provider.Value, details, diagnostics, collection, polls, session.Value,
                effectStarted.Value, effect.Value, completion.Value, elapsed, final.Value), budget);
        }

        private static void WriteDetail(BinaryWriter w, CommandDetail value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.Identity);
            WriteText(w, value.ParentIdentity);
            WriteText(w, value.Stage);
            w.Write((int)value.Observation);
            WriteTime(w, value.Observed);
            WriteFlag(w, !value.Cells.IsDefault);
            if (value.Cells.IsDefault) return;
            w.Write(value.Cells.Length);
            foreach (ComparisonCell cell in value.Cells)
            {
                WriteFlag(w, cell != null);
                if (cell == null) continue;
                w.Write(cell.Row);
                WriteText(w, cell.Column);
                WriteText(w, cell.ProtectedExpected);
                w.Write((int)cell.Observation);
                WriteText(w, cell.ProtectedObserved);
                WriteText(w, cell.Matcher);
                WriteFlag(w, cell.Matched);
            }
        }

        private static HistoryField<CommandDetail> ReadDetail(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<CommandDetail>.Stop(budget);
            budget = budget.Charge(64);
            if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
            HistoryField<string> identity = ReadText(s, r, budget); budget = identity.Budget;
            if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
            HistoryField<string> parent = ReadText(s, r, budget); budget = parent.Budget;
            if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
            HistoryField<string> stage = ReadText(s, r, budget); budget = stage.Budget;
            if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
            Disposition observation = (Disposition)r.ReadInt32();
            HistoryField<ObservationTime> observed = ReadTime(s, r, budget); budget = observed.Budget;
            if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
            ImmutableArray<ComparisonCell> cells = default(ImmutableArray<ComparisonCell>);
            HistoryField<bool> cellsPresent = ReadFlag(r, budget); budget = cellsPresent.Budget;
            if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
            if (cellsPresent.Value)
            {
                HistoryField<int> count = ReadCount(s, r, budget); budget = count.Budget;
                if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
                ComparisonCell[] items = new ComparisonCell[count.Value];
                for (int i = 0; i < items.Length; i++)
                {
                    HistoryField<bool> cellPresent = ReadFlag(r, budget); budget = cellPresent.Budget;
                    if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
                    if (!cellPresent.Value) continue;
                    budget = budget.Charge(80);
                    if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
                    int row = r.ReadInt32();
                    HistoryField<string> column = ReadText(s, r, budget); budget = column.Budget;
                    if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
                    HistoryField<string> expected = ReadText(s, r, budget); budget = expected.Budget;
                    if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
                    Disposition cellObservation = (Disposition)r.ReadInt32();
                    HistoryField<string> observedText = ReadText(s, r, budget); budget = observedText.Budget;
                    if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
                    HistoryField<string> matcher = ReadText(s, r, budget); budget = matcher.Budget;
                    if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
                    HistoryField<bool> matched = ReadFlag(r, budget); budget = matched.Budget;
                    if (budget.Exceeded) return HistoryField<CommandDetail>.Stop(budget);
                    items[i] = new ComparisonCell(row, column.Value, expected.Value, cellObservation, observedText.Value, matcher.Value, matched.Value);
                }
                cells = ImmutableArray.Create(items);
            }
            return new HistoryField<CommandDetail>(new CommandDetail(identity.Value, parent.Value, stage.Value, observation, observed.Value, cells), budget);
        }

        private static void WriteEvents(BinaryWriter w, ImmutableArray<LifecycleFact> values)
        {
            WriteFlag(w, !values.IsDefault);
            if (values.IsDefault) return;
            w.Write(values.Length);
            foreach (LifecycleFact value in values) WriteEvent(w, value);
        }

        private static HistoryField<ImmutableArray<LifecycleFact>> ReadEvents(MemoryStream s, BinaryReader r, int version, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<ImmutableArray<LifecycleFact>>.Stop(budget);
            HistoryField<int> count = ReadCount(s, r, budget); budget = count.Budget;
            if (budget.Exceeded) return HistoryField<ImmutableArray<LifecycleFact>>.Stop(budget);
            LifecycleFact[] items = new LifecycleFact[count.Value];
            for (int i = 0; i < items.Length; i++)
            {
                HistoryField<LifecycleFact> item = ReadEvent(s, r, version, budget); budget = item.Budget;
                if (budget.Exceeded) return HistoryField<ImmutableArray<LifecycleFact>>.Stop(budget);
                items[i] = item.Value;
            }
            return new HistoryField<ImmutableArray<LifecycleFact>>(ImmutableArray.Create(items), budget);
        }

        private static void WriteEvent(BinaryWriter w, LifecycleFact value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.Identity);
            w.Write((int)value.Kind);
            w.Write((int)value.Boundary);
            w.Write((int)value.Observation);
            w.Write((int)value.Effect);
            w.Write((int)value.Delivery);
            WriteText(w, value.ParticipantId);
            ParticipantIdentity participant = value.Participant;
            WriteFlag(w, participant != null);
            if (participant != null)
            {
                w.Write(participant.Pid);
                WriteMoment(w, participant.StartTime);
                WriteText(w, participant.Role);
            }
            WriteReference(w, value.Command);
            WriteTime(w, value.Observed);
            WriteTime(w, value.Source);
            WriteTime(w, value.OwnClosureBegan);
            w.Write((int)value.ClosureScope);
            WriteSession(w, value.ClosureTarget);
            WriteSession(w, value.Session);
            WriteFlag(w, value.AuthorityEnd != null);
            if (value.AuthorityEnd != null)
            {
                w.Write(value.AuthorityEnd.OriginalEpoch);
                w.Write(value.AuthorityEnd.SupersedingEpoch);
            }
            w.Write(value.Revision);
        }

        // [Constraint] a lifecycle fact is read under its frame's version: version 2 carries Session after the closure
        //   target, version 1 does not and yields Session null (unknown), so no stored byte or chain digest of an
        //   earlier version changes and nothing is guessed from other fields.
        private static HistoryField<LifecycleFact> ReadEvent(MemoryStream s, BinaryReader r, int version, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<LifecycleFact>.Stop(budget);
            budget = budget.Charge(160);
            if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
            HistoryField<string> identity = ReadText(s, r, budget); budget = identity.Budget;
            if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
            LifecycleFactKind kind = (LifecycleFactKind)r.ReadInt32();
            BoundaryKind boundary = (BoundaryKind)r.ReadInt32();
            BoundaryObservationKind observation = (BoundaryObservationKind)r.ReadInt32();
            ObservedEffect effect = (ObservedEffect)r.ReadInt32();
            TerminalDeliveryStanding delivery = (TerminalDeliveryStanding)r.ReadInt32();
            HistoryField<string> participantId = ReadText(s, r, budget); budget = participantId.Budget;
            if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
            ParticipantIdentity participant = null;
            HistoryField<bool> participantPresent = ReadFlag(r, budget); budget = participantPresent.Budget;
            if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
            if (participantPresent.Value)
            {
                budget = budget.Charge(48);
                if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
                int pid = r.ReadInt32();
                DateTimeOffset start = ReadMoment(r);
                HistoryField<string> role = ReadText(s, r, budget); budget = role.Budget;
                if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
                participant = new ParticipantIdentity(pid, start, role.Value);
            }
            HistoryField<CommandReference> command = ReadReference(s, r, budget); budget = command.Budget;
            if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
            HistoryField<ObservationTime> observed = ReadTime(s, r, budget); budget = observed.Budget;
            if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
            HistoryField<ObservationTime> source = ReadTime(s, r, budget); budget = source.Budget;
            if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
            HistoryField<ObservationTime> closureBegan = ReadTime(s, r, budget); budget = closureBegan.Budget;
            if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
            OwnClosureScope scope = (OwnClosureScope)r.ReadInt32();
            HistoryField<ObservedSession> target = ReadSession(s, r, budget); budget = target.Budget;
            if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
            ObservedSession session = null;
            if (version >= 2)
            {
                HistoryField<ObservedSession> read = ReadSession(s, r, budget); budget = read.Budget;
                if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
                session = read.Value;
            }
            LiveAuthorityEnd authorityEnd = null;
            HistoryField<bool> authorityPresent = ReadFlag(r, budget); budget = authorityPresent.Budget;
            if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
            if (authorityPresent.Value)
            {
                budget = budget.Charge(32);
                if (budget.Exceeded) return HistoryField<LifecycleFact>.Stop(budget);
                long original = r.ReadInt64();
                authorityEnd = new LiveAuthorityEnd(original, r.ReadInt64());
            }
            return new HistoryField<LifecycleFact>(new LifecycleFact(identity.Value, kind, boundary, observation, effect, delivery, participantId.Value,
                participant, command.Value, observed.Value, source.Value, closureBegan.Value, scope, target.Value, session, authorityEnd, r.ReadInt64()), budget);
        }

        private static void WriteTerminal(BinaryWriter w, TerminalSnapshot value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.Identity);
            w.Write((int)value.Outcome);
            w.Write(value.AdmittedThroughSequence);
            w.Write(value.Revision);
            WriteTime(w, value.Observed);
            WriteFlag(w, value.Basis != null);
            if (value.Basis == null) return;
            w.Write((int)value.Basis.Kind);
            WriteText(w, value.Basis.FactId);
        }

        private static HistoryField<TerminalSnapshot> ReadTerminal(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<TerminalSnapshot>.Stop(budget);
            budget = budget.Charge(64);
            if (budget.Exceeded) return HistoryField<TerminalSnapshot>.Stop(budget);
            HistoryField<string> identity = ReadText(s, r, budget); budget = identity.Budget;
            if (budget.Exceeded) return HistoryField<TerminalSnapshot>.Stop(budget);
            TerminalOutcome outcome = (TerminalOutcome)r.ReadInt32();
            long highWater = r.ReadInt64(), revision = r.ReadInt64();
            HistoryField<ObservationTime> observed = ReadTime(s, r, budget); budget = observed.Budget;
            if (budget.Exceeded) return HistoryField<TerminalSnapshot>.Stop(budget);
            TerminalBasis basis = null;
            HistoryField<bool> basisPresent = ReadFlag(r, budget); budget = basisPresent.Budget;
            if (budget.Exceeded) return HistoryField<TerminalSnapshot>.Stop(budget);
            if (basisPresent.Value)
            {
                budget = budget.Charge(32);
                if (budget.Exceeded) return HistoryField<TerminalSnapshot>.Stop(budget);
                BasisKind kind = (BasisKind)r.ReadInt32();
                HistoryField<string> fact = ReadText(s, r, budget); budget = fact.Budget;
                if (budget.Exceeded) return HistoryField<TerminalSnapshot>.Stop(budget);
                basis = new TerminalBasis(kind, fact.Value);
            }
            return new HistoryField<TerminalSnapshot>(new TerminalSnapshot(identity.Value, outcome, highWater, revision, observed.Value, basis), budget);
        }

        private static void WriteClosure(BinaryWriter w, CommandRecordingClosure value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            w.Write(value.Revision);
            WriteTime(w, value.Observed);
        }

        private static HistoryField<CommandRecordingClosure> ReadClosure(MemoryStream s, BinaryReader r, HistoryDecodeBudget budget)
        {
            HistoryField<bool> present = ReadFlag(r, budget); budget = present.Budget;
            if (budget.Exceeded || !present.Value) return HistoryField<CommandRecordingClosure>.Stop(budget);
            budget = budget.Charge(32);
            if (budget.Exceeded) return HistoryField<CommandRecordingClosure>.Stop(budget);
            long revision = r.ReadInt64();
            HistoryField<ObservationTime> observed = ReadTime(s, r, budget); budget = observed.Budget;
            return budget.Exceeded ? HistoryField<CommandRecordingClosure>.Stop(budget) : new HistoryField<CommandRecordingClosure>(new CommandRecordingClosure(revision, observed.Value), budget);
        }
    }
}
