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
            ExecutionBinding binding, bool hasRecord, bool hasTerminal, bool hasClosure)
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
            return DecodeBody(next, chain, body, binding, version, hasRecord, hasTerminal, hasClosure, offset);
        }

        private static HistoryDecodedRevision DecodeBody(long revision, string tailDigest, byte[] body, ExecutionBinding binding,
            int version, bool hasRecord, bool hasTerminal, bool hasClosure, int nextOffset)
        {
            try
            {
                using (var stream = new MemoryStream(body, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    ExecutionBinding stored = ReadBinding(stream, reader);
                    if (!SameBinding(stored, binding)) return RevisionBroken(HistoryFrameStatus.Foreign);
                    if (reader.ReadInt64() != revision) return RevisionBroken(HistoryFrameStatus.Corrupt);
                    long highWater = reader.ReadInt64();
                    ActivationSnapshot activation = ReadActivation(stream, reader);
                    CommandFact command = ReadCommand(stream, reader, version);
                    LifecycleFact appended = ReadEvent(stream, reader, version);
                    TerminalSnapshot terminal = ReadTerminal(stream, reader);
                    CommandRecordingClosure closure = ReadClosure(stream, reader);
                    if (stream.Position != stream.Length) return RevisionBroken(HistoryFrameStatus.Corrupt);
                    if ((!hasRecord) != (activation != null)) return RevisionBroken(HistoryFrameStatus.Corrupt);
                    if (hasRecord && (hasTerminal && terminal != null || hasClosure && closure != null)) return RevisionBroken(HistoryFrameStatus.Corrupt);
                    var delta = new HistoryDelta(activation, command, highWater, appended, terminal, closure);
                    return new HistoryDecodedRevision(HistoryFrameStatus.Valid, stored, revision, tailDigest, delta, nextOffset);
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
                    ExecutionBinding stored = ReadBinding(stream, reader);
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

        private static string ReadText(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            int length = r.ReadInt32();
            if (length < 0 || (long)length * 2 > s.Length - s.Position) throw new ArgumentException("text length");
            char[] text = new char[length];
            for (int i = 0; i < length; i++) text[i] = (char)r.ReadUInt16();
            return new string(text);
        }

        private static void WriteFlag(BinaryWriter w, bool value) { w.Write(value ? (byte)1 : (byte)0); }

        private static bool ReadFlag(BinaryReader r)
        {
            byte value = r.ReadByte();
            if (value > 1) throw new ArgumentException("flag");
            return value == 1;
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

        private static int ReadCount(MemoryStream s, BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count < 0 || count > s.Length - s.Position) throw new ArgumentException("count");
            return count;
        }

        private static void WriteTexts(BinaryWriter w, ImmutableArray<string> values)
        {
            WriteFlag(w, !values.IsDefault);
            if (values.IsDefault) return;
            w.Write(values.Length);
            foreach (string value in values) WriteText(w, value);
        }

        private static ImmutableArray<string> ReadTexts(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return default(ImmutableArray<string>);
            string[] items = new string[ReadCount(s, r)];
            for (int i = 0; i < items.Length; i++) items[i] = ReadText(s, r);
            return ImmutableArray.Create(items);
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

        private static ExecutionBinding ReadBinding(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            StorageRoot root = ReadFlag(r) ? new StorageRoot(ReadText(s, r)) : null;
            string executionId = ReadText(s, r);
            string activationId = ReadText(s, r);
            return new ExecutionBinding(root, executionId, activationId);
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

        private static ObservationTime ReadTime(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string domain = ReadText(s, r);
            bool sourceKnown = ReadFlag(r);
            long sourceTick = r.ReadInt64();
            long receiptTick = r.ReadInt64();
            Disposition utc = (Disposition)r.ReadInt32();
            DateTimeOffset before = ReadMoment(r);
            DateTimeOffset after = ReadMoment(r);
            TimeShape shape = (TimeShape)r.ReadInt32();
            TimeSpan precision = ReadSpan(r);
            return new ObservationTime(domain, sourceKnown, sourceTick, receiptTick, utc, before, after, shape, precision);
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

        private static ActivationSnapshot ReadActivation(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            ExecutionBinding binding = ReadBinding(s, r);
            string invocationId = ReadText(s, r);
            ExternalReferences references = ReadReferences(s, r);
            LifecycleSettings settings = null;
            if (ReadFlag(r))
            {
                TimeSpan duration = ReadSpan(r);
                bool durationOverridden = ReadFlag(r);
                int softMaximum = r.ReadInt32();
                bool softOverridden = ReadFlag(r);
                settings = new LifecycleSettings(duration, durationOverridden, softMaximum, softOverridden);
            }
            FrozenPolicyResolution policy = ReadPolicy(s, r);
            DeadlineCoordinates deadline = null;
            if (ReadFlag(r))
            {
                long tick = r.ReadInt64();
                string domain = ReadText(s, r);
                deadline = new DeadlineCoordinates(tick, domain, ReadSpan(r));
            }
            ObservationTime activated = ReadTime(s, r);
            long revision = r.ReadInt64();
            string meaningDigest = ReadText(s, r);
            long liveEpoch = r.ReadInt64();
            return new ActivationSnapshot(binding, invocationId, references, settings, policy, deadline, activated, revision, meaningDigest, liveEpoch);
        }

        private static void WriteReferences(BinaryWriter w, ExternalReferences value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.Run);
            WriteText(w, value.Test);
            WriteText(w, value.Attempt);
        }

        private static ExternalReferences ReadReferences(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string run = ReadText(s, r);
            string test = ReadText(s, r);
            return new ExternalReferences(run, test, ReadText(s, r));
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

        private static FrozenPolicyResolution ReadPolicy(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            FrozenPolicyKind kind = (FrozenPolicyKind)r.ReadInt32();
            string digest = ReadText(s, r);
            PolicyTerms terms = ReadTerms(s, r);
            return new FrozenPolicyResolution(kind, digest, terms, (InvalidSettingsReason)r.ReadInt32());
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

        private static PolicyTerms ReadTerms(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string schema = ReadText(s, r);
            ImmutableArray<EvidenceObligation> obligations = default(ImmutableArray<EvidenceObligation>);
            if (ReadFlag(r))
            {
                EvidenceObligation[] items = new EvidenceObligation[ReadCount(s, r)];
                for (int i = 0; i < items.Length; i++)
                {
                    if (!ReadFlag(r)) continue;
                    EvidenceSourceKind source = (EvidenceSourceKind)r.ReadInt32();
                    EvidenceRequirement requirement = (EvidenceRequirement)r.ReadInt32();
                    TriggerClass? trigger = ReadFlag(r) ? (TriggerClass)r.ReadInt32() : (TriggerClass?)null;
                    items[i] = new EvidenceObligation(source, requirement, trigger);
                }
                obligations = ImmutableArray.Create(items);
            }
            CaptureTerms capture = null;
            if (ReadFlag(r))
            {
                TimeSpan cadence = ReadSpan(r);
                int width = r.ReadInt32();
                int height = r.ReadInt32();
                int quality = r.ReadInt32();
                long maxJpeg = r.ReadInt64();
                TimeSpan leadIn = ReadSpan(r);
                TimeSpan protection = ReadSpan(r);
                int perWindow = r.ReadInt32();
                int windows = r.ReadInt32();
                int frames = r.ReadInt32();
                long byteBound = r.ReadInt64();
                long reserve = r.ReadInt64();
                TimeSpan sample = ReadSpan(r);
                int owed = r.ReadInt32();
                capture = new CaptureTerms(cadence, width, height, quality, maxJpeg, leadIn, protection, perWindow, windows, frames, byteBound, reserve, sample, owed);
            }
            VideoSpecification video = null;
            if (ReadFlag(r))
            {
                int width = r.ReadInt32();
                int height = r.ReadInt32();
                int fps = r.ReadInt32();
                int bits = r.ReadInt32();
                long maxBytes = r.ReadInt64();
                int queueFrames = r.ReadInt32();
                long queueBytes = r.ReadInt64();
                video = new VideoSpecification(width, height, fps, bits, maxBytes, queueFrames, queueBytes, r.ReadInt32());
            }
            AdmissionTerms admission = null;
            if (ReadFlag(r))
            {
                int start = r.ReadInt32();
                int pause = r.ReadInt32();
                string scope = ReadText(s, r);
                admission = new AdmissionTerms(start, pause, scope, ReadSpan(r));
            }
            return new PolicyTerms(schema, obligations, capture, video, admission);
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
        private static CommandFact ReadCommand(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return null;
            CommandAdmission admission = ReadAdmission(s, r, version);
            CommandStage stage = (CommandStage)r.ReadInt32();
            EffectIssuance issuance = null;
            if (ReadFlag(r))
            {
                string attempt = ReadText(s, r);
                EffectReason reason = (EffectReason)r.ReadInt32();
                string justification = ReadText(s, r);
                issuance = new EffectIssuance(attempt, reason, justification, r.ReadInt64());
            }
            ObjectiveResult result = ReadResult(s, r, version);
            UncertaintyKind uncertainty = (UncertaintyKind)r.ReadInt32();
            CommandObservations observations = version >= 3 && ReadFlag(r) ? ReadObservations(s, r, version) : null;
            if (version >= 3 && !Canonical(stage, result, observations)) throw new ArgumentException("command shape");
            ContinuationKind continuation = (ContinuationKind)r.ReadInt32();
            int softFailures = r.ReadInt32();
            return new CommandFact(admission, stage, issuance, result, uncertainty, observations, continuation, softFailures, r.ReadInt64());
        }

        private static void WriteReference(BinaryWriter w, CommandReference value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.ExecutionId);
            WriteText(w, value.AdmissionId);
            w.Write(value.Sequence);
        }

        private static CommandReference ReadReference(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string execution = ReadText(s, r);
            string admission = ReadText(s, r);
            return new CommandReference(execution, admission, r.ReadInt64());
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

        private static CommandAdmission ReadAdmission(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return null;
            CommandReference reference = ReadReference(s, r);
            ProtectedCommandMeaning meaning = null;
            if (ReadFlag(r))
            {
                string authoredId = ReadText(s, r);
                int row = r.ReadInt32();
                CommandIntent intent = (CommandIntent)r.ReadInt32();
                string command = ReadText(s, r);
                string target = ReadText(s, r);
                string group = ReadText(s, r);
                string session = ReadText(s, r);
                string inputDigest = ReadText(s, r);
                WaitIntent wait = (WaitIntent)r.ReadInt32();
                string page = ReadText(s, r);
                ImmutableArray<string> fields = ReadTexts(s, r);
                string rowKey = ReadText(s, r);
                TimeSpan timeout = ReadSpan(r);
                string timeoutSource = ReadText(s, r);
                BrowserReadSelection selection = version >= 4 ? ReadSelection(s, r) : null;
                meaning = new ProtectedCommandMeaning(authoredId, row, intent, command, target, group, session, inputDigest, wait, page, fields, rowKey, timeout, timeoutSource, selection);
            }
            EffectiveClassification classification = (EffectiveClassification)r.ReadInt32();
            ObservationTime started = ReadTime(s, r);
            return new CommandAdmission(reference, meaning, classification, started, r.ReadInt64());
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

        private static BrowserReadSelection ReadSelection(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            int kind = r.ReadInt32();
            if (kind < 0 || kind > (int)BrowserReadKind.TableRow) throw new ArgumentException("read selection");
            string keyColumn = ReadText(s, r);
            string rowKey = ReadText(s, r);
            return new BrowserReadSelection((BrowserReadKind)kind, keyColumn, rowKey, ReadTexts(s, r));
        }

        private static void WriteSession(BinaryWriter w, ObservedSession value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.SessionId);
            w.Write(value.Occurrence);
        }

        private static ObservedSession ReadSession(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string id = ReadText(s, r);
            return new ObservedSession(id, r.ReadInt32());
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

        private static ObjectiveResult ReadResult(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return null;
            ObjectiveResultKind kind = (ObjectiveResultKind)r.ReadInt32();
            return new ObjectiveResult(kind, ReadObservations(s, r, version));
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

        private static CommandObservations ReadObservations(MemoryStream s, BinaryReader r, int version)
        {
            bool effectObserved = ReadFlag(r);
            bool completionObserved = ReadFlag(r);
            string providerCode = ReadText(s, r);
            ImmutableArray<CommandDetail> details = default(ImmutableArray<CommandDetail>);
            if (ReadFlag(r))
            {
                CommandDetail[] items = new CommandDetail[ReadCount(s, r)];
                for (int i = 0; i < items.Length; i++) items[i] = ReadDetail(s, r);
                details = ImmutableArray.Create(items);
            }
            ImmutableArray<ResultDiagnostic> diagnostics = default(ImmutableArray<ResultDiagnostic>);
            if (ReadFlag(r))
            {
                ResultDiagnostic[] items = new ResultDiagnostic[ReadCount(s, r)];
                for (int i = 0; i < items.Length; i++)
                {
                    if (!ReadFlag(r)) continue;
                    string diagnosticKind = ReadText(s, r);
                    string message = ReadText(s, r);
                    int omitted = r.ReadInt32();
                    items[i] = new ResultDiagnostic(diagnosticKind, message, omitted, ReadTime(s, r));
                }
                diagnostics = ImmutableArray.Create(items);
            }
            DiagnosticsCollection collection = (DiagnosticsCollection)r.ReadInt32();
            ImmutableArray<ResultPoll> polls = default(ImmutableArray<ResultPoll>);
            if (ReadFlag(r))
            {
                ResultPoll[] items = new ResultPoll[ReadCount(s, r)];
                for (int i = 0; i < items.Length; i++)
                {
                    if (!ReadFlag(r)) continue;
                    int index = r.ReadInt32();
                    bool satisfied = ReadFlag(r);
                    items[i] = new ResultPoll(index, satisfied, ReadTime(s, r));
                }
                polls = ImmutableArray.Create(items);
            }
            ObservedSession session = ReadSession(s, r);
            ObservationTime effectStarted = ReadTime(s, r);
            TimeSpan? elapsed = version < 3 || ReadFlag(r) ? ReadSpan(r) : (TimeSpan?)null;
            ObservationTime observed = ReadTime(s, r);
            return new CommandObservations(providerCode, details, diagnostics, collection, polls, session, effectStarted, effectObserved, completionObserved, elapsed, observed);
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

        private static CommandDetail ReadDetail(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string identity = ReadText(s, r);
            string parent = ReadText(s, r);
            string stage = ReadText(s, r);
            Disposition observation = (Disposition)r.ReadInt32();
            ObservationTime observed = ReadTime(s, r);
            ImmutableArray<ComparisonCell> cells = default(ImmutableArray<ComparisonCell>);
            if (ReadFlag(r))
            {
                ComparisonCell[] items = new ComparisonCell[ReadCount(s, r)];
                for (int i = 0; i < items.Length; i++)
                {
                    if (!ReadFlag(r)) continue;
                    int row = r.ReadInt32();
                    string column = ReadText(s, r);
                    string expected = ReadText(s, r);
                    Disposition cellObservation = (Disposition)r.ReadInt32();
                    string observedText = ReadText(s, r);
                    string matcher = ReadText(s, r);
                    items[i] = new ComparisonCell(row, column, expected, cellObservation, observedText, matcher, ReadFlag(r));
                }
                cells = ImmutableArray.Create(items);
            }
            return new CommandDetail(identity, parent, stage, observation, observed, cells);
        }

        private static void WriteEvents(BinaryWriter w, ImmutableArray<LifecycleFact> values)
        {
            WriteFlag(w, !values.IsDefault);
            if (values.IsDefault) return;
            w.Write(values.Length);
            foreach (LifecycleFact value in values) WriteEvent(w, value);
        }

        private static ImmutableArray<LifecycleFact> ReadEvents(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return default(ImmutableArray<LifecycleFact>);
            LifecycleFact[] items = new LifecycleFact[ReadCount(s, r)];
            for (int i = 0; i < items.Length; i++) items[i] = ReadEvent(s, r, version);
            return ImmutableArray.Create(items);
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
        private static LifecycleFact ReadEvent(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return null;
            string identity = ReadText(s, r);
            LifecycleFactKind kind = (LifecycleFactKind)r.ReadInt32();
            BoundaryKind boundary = (BoundaryKind)r.ReadInt32();
            BoundaryObservationKind observation = (BoundaryObservationKind)r.ReadInt32();
            ObservedEffect effect = (ObservedEffect)r.ReadInt32();
            TerminalDeliveryStanding delivery = (TerminalDeliveryStanding)r.ReadInt32();
            string participantId = ReadText(s, r);
            ParticipantIdentity participant = null;
            if (ReadFlag(r))
            {
                int pid = r.ReadInt32();
                DateTimeOffset start = ReadMoment(r);
                participant = new ParticipantIdentity(pid, start, ReadText(s, r));
            }
            CommandReference command = ReadReference(s, r);
            ObservationTime observed = ReadTime(s, r);
            ObservationTime source = ReadTime(s, r);
            ObservationTime closureBegan = ReadTime(s, r);
            OwnClosureScope scope = (OwnClosureScope)r.ReadInt32();
            ObservedSession target = ReadSession(s, r);
            ObservedSession session = version >= 2 ? ReadSession(s, r) : null;
            LiveAuthorityEnd authorityEnd = null;
            if (ReadFlag(r))
            {
                long original = r.ReadInt64();
                authorityEnd = new LiveAuthorityEnd(original, r.ReadInt64());
            }
            long revision = r.ReadInt64();
            return new LifecycleFact(identity, kind, boundary, observation, effect, delivery, participantId, participant, command, observed, source, closureBegan, scope, target, session, authorityEnd, revision);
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

        private static TerminalSnapshot ReadTerminal(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string identity = ReadText(s, r);
            TerminalOutcome outcome = (TerminalOutcome)r.ReadInt32();
            long admittedThroughSequence = r.ReadInt64();
            long revision = r.ReadInt64();
            ObservationTime observed = ReadTime(s, r);
            TerminalBasis basis = null;
            if (ReadFlag(r))
            {
                BasisKind kind = (BasisKind)r.ReadInt32();
                basis = new TerminalBasis(kind, ReadText(s, r));
            }
            return new TerminalSnapshot(identity, outcome, admittedThroughSequence, revision, observed, basis);
        }

        private static void WriteClosure(BinaryWriter w, CommandRecordingClosure value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            w.Write(value.Revision);
            WriteTime(w, value.Observed);
        }

        private static CommandRecordingClosure ReadClosure(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            long revision = r.ReadInt64();
            return new CommandRecordingClosure(revision, ReadTime(s, r));
        }
    }
}
