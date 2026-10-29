// ◆ Codec, digests and bounds of the inventory log, its revision frames and its published head; decides no outcome.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] encode/decode preserves job producer/class/window Missing, producer RetiredBy, sealed CoverageGapId
    //   and the exact full-producer-keyed gap ids/content/order. Digests and exact-retry equality cover them; absent
    //   fields are never healthy defaults.
    // [Constraint] lossless: every field exactly, null distinct from empty text, a missing (default) array distinct
    //   from an empty one, text as raw UTF-16 code units (unpaired surrogates survive), enums range-checked on read.
    //   A decoded count or length is admitted against the bytes that remain before anything is allocated for it.
    // [Constraint] one revision is one frame: magic, version, revision, the previous frame's digest (the genesis
    //   digest before the first), body length, body (binding and delta) and the SHA-256 of all the frame's preceding
    //   bytes, so the committed region is one chain. The head names the last revision, the region's end and its last
    //   frame digest, with its binding and its own digest. The layout is private to this unit.
    // [Constraint] the job, handoff and seal sections (a sealed manifest with its frozen policy and its pinned
    //   execution history: terminal, command facts with their results, and lifecycle facts) encode losslessly by the
    //   same rules. A delta without them encodes the same bytes as before they were written, so earlier Version 1
    //   frames read unchanged.
    // [Constraint] format versions: every frame and head is written at Version 7; Versions 1 to 7 are read, and a
    //   higher one is Incompatible (unsupported, not corrupt or absent). Version 7 admits the neutral process
    //   observations (6 to 8), manifest encoding 6, with unchanged fields; earlier versions retain observations 0 to 5.
    //   Version 6 adds each sealed job's bounded
    //   AttemptSummary (manifest encoding 5); a Version 1 to 5 seal's jobs read it null, which is not available rather
    //   than no attempts, and those seals keep the manifest digests they were written with.
    //   Version 5 adds requested ReadSelection in
    //   sealed command meaning (manifest encoding 4). Version 4 admits AttemptState.Deferred (4) in
    //   a job's attempt facts, every byte otherwise as Version 3; Versions 1 to 3 bound that enum at FoundUnclosed.
    //   Version 2 adds LifecycleFact.Session after ClosureTarget in each sealed lifecycle fact; a Version 1 frame's
    //   facts read with Session null (unknown). Version 3 adds CommandFact.Observations after Uncertainty in each
    //   sealed command fact and an Elapsed presence flag at Elapsed's place in every observation sequence (its ticks
    //   follow only when present), every other field keeping its order, and lets each sealed command's stage govern
    //   its payload (Canonical); a Version 1 or 2 frame's command facts read with Observations null (absent) and
    //   their scalar Elapsed as the value stored. A frame is decoded by its own version, so committed
    //   earlier-version bytes, chain digests and the manifest digests stored with them are read as written and never
    //   rewritten. A manifest's digest covers the manifest version it was sealed under (ManifestDigestOf): its frame's
    //   version up to 3, encoding 3 in a Version 4 frame, encoding 4 in a Version 5 frame and encoding 5 in a
    //   Version 6 frame, encoding 6 in a Version 7 frame.
    // [Constraint] a delta's series step is written only after a positive sample count, so a delta without samples
    //   keeps its earlier bytes. The private series file is a chain of batch records: magic, SeriesVersion, the
    //   revision that pins the batch, its batch index, its first sample index, its sample count, the previous record's
    //   digest (SeriesGenesis before the first), the body length, the body (producer, BatchSequence and samples) and
    //   the SHA-256 of all the record's preceding bytes. That digest is the chain digest: SampleSeriesReference.Sha256
    //   is the digest of the last record of the pinned prefix, so with its Count and Revision it commits to every byte,
    //   order, count, batch identity and the binding of that prefix. It is not the file's digest.
    // [Constraint] the series has its own version, SeriesVersion, in its genesis and every record header, independent
    //   of the frame Version: a frame format change never changes or orphans a stored series.
    internal static partial class InventoryFormat
    {
        // [Constraint] Frame 7 writes manifest encoding 6 with the neutral process observation domain; frame 6 keeps
        //   encoding 5 with each sealed job's bounded attempt summary. An old frame
        //   5 seal keeps encoding 4 and a frame 4 seal encoding 3; set-once seals remain in their original log frame
        //   when later deltas change cleanup.
        internal const int Version = SealedSourceEncoding.PinnedInventoryFrame;
        // [Constraint] the manifest's own encoding/digest version. Frame 4 changed no sealed field, so its manifest
        //   remains encoding 3. Frame 5's manifest encoding 4 includes explicit requested ReadSelection. Frame 6's new
        //   manifest encoding 5 appends each sealed job's AttemptSummary after its windows; encoding 6 only extends
        //   the observation enum domain, without adding or moving fields.
        internal const int ManifestVersion = SealedSourceEncoding.PinnedManifest;
        internal const string GenesisDigest = "0000000000000000000000000000000000000000000000000000000000000000";
        // [Constraint] a mechanism value, not a product limit: the most bytes a head file may have.
        internal const int MaxHeadBytes = 8192;
        private const long FrameMagic = 0x4D52464E49564E45;
        private const long HeadMagic = 0x4441454849564E45;
        private const int DigestBytes = 32;
        private const int FrameHeaderBytes = 8 + 4 + 8 + DigestBytes + 4;
        private const long SeriesMagic = 0x5352455349564E45;
        internal const int SeriesVersion = 1;
        private const int SeriesHeaderBytes = 8 + 4 + 8 + 8 + 8 + 4 + DigestBytes + 4;
        private const string Hex = "0123456789abcdef";
        // [Constraint] the platform calendar's last tick (DateTime.MaxValue.Ticks); the first is 0.
        private const long MaxCalendarTicks = 3155378975999999999;

        // [Constraint] the frame of `revision`, chained to `previousDigest`.
        internal static byte[] EncodeFrame(ExecutionBinding binding, long revision, InventoryDelta delta, string previousDigest)
        {
            byte[] body;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                WriteBinding(writer, binding);
                WriteDelta(writer, delta);
                writer.Flush();
                body = stream.ToArray();
            }
            byte[] content;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                writer.Write(FrameMagic);
                writer.Write(Version);
                writer.Write(revision);
                WriteDigest(writer, previousDigest);
                writer.Write((long)body.Length);
                writer.Write(body);
                writer.Flush();
                content = stream.ToArray();
            }
            return Sealed(content);
        }

        // [Constraint] the bytes of a frame header, which carries the whole frame's length.
        internal const int FrameHeaderLength = FrameHeaderBytes;
        internal const int MaximumFrameHeaderLength = FrameHeaderBytes + 4;

        internal static int FrameHeaderSize(byte[] prefix)
        {
            if (prefix == null || prefix.Length < 12 || ReadInt64(prefix, 0) != FrameMagic) return 0;
            int version = ReadInt32(prefix, 8);
            return version >= 1 && version <= 7 ? FrameHeaderBytes : version == 8 ? MaximumFrameHeaderLength : -1;
        }

        // [Constraint] the whole length of the frame whose header starts `header`, or -1 when the header is too short,
        //   has another magic or a negative body length; nothing else of the frame is checked here.
        internal static long FrameLength(byte[] header)
        {
            int length = FrameHeaderSize(header);
            if (length <= 0 || header.Length < length) return -1;
            long body = length == FrameHeaderBytes ? ReadInt32(header, 20 + DigestBytes) : ReadInt64(header, 20 + DigestBytes);
            return body < 0 || body > long.MaxValue - length - DigestBytes ? -1 : length + body + DigestBytes;
        }

        internal static InventoryFrameMetadata DescribeFrame(byte[] header, long committedRemaining)
        {
            long length = FrameLength(header);
            if (length < 0 || length > committedRemaining) return null;
            int headerLength = FrameHeaderSize(header);
            long body = headerLength == FrameHeaderBytes ? ReadInt32(header, 20 + DigestBytes) : ReadInt64(header, 20 + DigestBytes);
            return new InventoryFrameMetadata(ReadInt32(header, 8), ReadInt64(header, 12), HexOf(header, 20),
                body, length, headerLength);
        }

        // [Constraint] the frame's own digest when `frame` is exactly one intact frame of this version for `revision`
        //   chained to `previous` whose body begins with exactly `binding`; otherwise null. Only the binding prefix of
        //   the body is decoded, each text length admitted against the bytes that remain.
        internal static string InspectFrame(byte[] frame, long revision, string previous, ExecutionBinding binding)
        {
            if (frame == null || FrameLength(frame) != frame.Length || ReadInt32(frame, 8) != Version || ReadInt64(frame, 12) != revision) return null;
            if (!string.Equals(HexOf(frame, 20), previous)) return null;
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(frame, 0, frame.Length - DigestBytes); }
            for (int i = 0; i < DigestBytes; i++) if (hash[i] != frame[frame.Length - DigestBytes + i]) return null;
            try
            {
                using (var stream = new MemoryStream(frame, FrameHeaderSize(frame),
                    frame.Length - FrameHeaderSize(frame) - DigestBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    if (!SameBinding(ReadBinding(stream, reader), binding)) return null;
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
            return HexOf(frame, frame.Length - DigestBytes);
        }

        // [Constraint] true for a head DecodeHead could answer Valid: revision 0 with end 0 and the genesis digest,
        //   or a later revision with a positive end, and a lowercase 64-digit digest.
        internal static bool ValidHead(InventoryHead head)
        {
            if (head == null || head.Revision < 0 || head.TailDigest == null || head.TailDigest.Length != DigestBytes * 2) return false;
            for (int i = 0; i < head.TailDigest.Length; i++)
            {
                char c = head.TailDigest[i];
                if (!(c >= '0' && c <= '9' || c >= 'a' && c <= 'f')) return false;
            }
            return head.Revision == 0 ? head.EndOffset == 0 && string.Equals(head.TailDigest, GenesisDigest) : head.EndOffset > 0;
        }

        // [Constraint] the digest of a whole frame as the next frame and the head name it.
        internal static string FrameDigest(byte[] frame)
        {
            if (frame == null || frame.Length < FrameHeaderBytes + DigestBytes) return null;
            return HexOf(frame, frame.Length - DigestBytes);
        }

        // [Constraint] folds the frames in `region` (exactly the committed bytes after `start`, whose record is
        //   `prior`, null at genesis) and requires them to end exactly at `end`: its revision and tail digest, with no
        //   byte left over. A broken frame, chain link, revision step, fold rule or leftover is Corrupt; an intact
        //   frame of another version is Incompatible, and of another binding Foreign.
        internal static InventoryFold Fold(InventoryRecord prior, InventoryHead start, byte[] region, InventoryHead end, ExecutionBinding binding)
        {
            if (start == null || end == null || region == null || end.Revision < start.Revision || region.Length != end.EndOffset - start.EndOffset) return Broken(InventoryFrameStatus.Corrupt);
            InventoryFold open = Fold(prior, start, region, binding);
            if (open.Status != InventoryFrameStatus.Valid) return open;
            return SameHead(open.End, end) ? open : Broken(InventoryFrameStatus.Corrupt);
        }

        // [Constraint] folds the whole frames of `region` after `start` and answers the head they end at (End), so a
        //   reader can fold page by page and compare the last End with the published head once.
        internal static InventoryFold Fold(InventoryRecord prior, InventoryHead start, byte[] region, ExecutionBinding binding)
        {
            if (start == null || region == null || start.EndOffset > long.MaxValue - region.Length) return Broken(InventoryFrameStatus.Corrupt);
            if ((prior == null) != (start.Revision == 0) || prior != null && prior.Revision != start.Revision) return Broken(InventoryFrameStatus.Corrupt);
            InventoryRecord record = prior;
            long revision = start.Revision;
            string previous = start.TailDigest;
            int offset = 0;
            while (offset < region.Length)
            {
                if (region.Length - offset < FrameHeaderBytes + DigestBytes) return Broken(InventoryFrameStatus.Corrupt);
                long magic = ReadInt64(region, offset);
                int version = ReadInt32(region, offset + 8);
                long frameRevision = ReadInt64(region, offset + 12);
                string linked = HexOf(region, offset + 20);
                int bodyLength = ReadInt32(region, offset + 20 + DigestBytes);
                if (magic != FrameMagic) return Broken(InventoryFrameStatus.Corrupt);
                if (bodyLength < 0 || bodyLength > region.Length - offset - FrameHeaderBytes - DigestBytes) return Broken(InventoryFrameStatus.Corrupt);
                byte[] hash;
                using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(region, offset, FrameHeaderBytes + bodyLength); }
                for (int i = 0; i < DigestBytes; i++) if (hash[i] != region[offset + FrameHeaderBytes + bodyLength + i]) return Broken(InventoryFrameStatus.Corrupt);
                if (version < 1 || version > Version) return Broken(InventoryFrameStatus.Incompatible);
                if (frameRevision != revision + 1 || !string.Equals(linked, previous)) return Broken(InventoryFrameStatus.Corrupt);
                InventoryFold applied = ApplyBody(record, frameRevision, region, offset + FrameHeaderBytes, bodyLength, binding, version);
                if (applied.Status != InventoryFrameStatus.Valid) return applied;
                record = applied.Record;
                revision = frameRevision;
                previous = HexOf(region, offset + FrameHeaderBytes + bodyLength);
                offset += FrameHeaderBytes + bodyLength + DigestBytes;
            }
            return new InventoryFold(InventoryFrameStatus.Valid, record, new InventoryHead(revision, start.EndOffset + region.Length, previous));
        }

        internal static byte[] EncodeHead(ExecutionBinding binding, InventoryHead head)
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
                WriteDigest(writer, head.TailDigest);
                writer.Flush();
                content = stream.ToArray();
            }
            return Sealed(content);
        }

        // [Constraint] `content` followed by its own SHA-256.
        private static byte[] Sealed(byte[] content)
        {
            byte[] digest;
            using (var sha = new SHA256Managed()) { digest = sha.ComputeHash(content, 0, content.Length); }
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                writer.Write(content);
                writer.Write(digest);
                writer.Flush();
                return stream.ToArray();
            }
        }

        // [Constraint] a head of revision 0 must have end 0 and the genesis digest; a later head a positive end.
        internal static HeadDecoding DecodeHead(byte[] bytes, ExecutionBinding binding)
        {
            if (bytes == null || bytes.Length < 8 + 4 + DigestBytes || bytes.Length > MaxHeadBytes) return new HeadDecoding(InventoryFrameStatus.Corrupt, null);
            int length = bytes.Length - DigestBytes;
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(bytes, 0, length); }
            for (int i = 0; i < DigestBytes; i++) if (hash[i] != bytes[length + i]) return new HeadDecoding(InventoryFrameStatus.Corrupt, null);
            try
            {
                using (var stream = new MemoryStream(bytes, 0, length, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    if (reader.ReadInt64() != HeadMagic) return new HeadDecoding(InventoryFrameStatus.Corrupt, null);
                    int version = reader.ReadInt32();
                    if (version < 1 || version > Version) return new HeadDecoding(InventoryFrameStatus.Incompatible, null);
                    ExecutionBinding stored = ReadBinding(stream, reader);
                    long revision = reader.ReadInt64();
                    long end = reader.ReadInt64();
                    string tail = ReadDigest(reader);
                    if (stream.Position != stream.Length || revision < 0 || end < 0) return new HeadDecoding(InventoryFrameStatus.Corrupt, null);
                    if (revision == 0 ? end != 0 || !string.Equals(tail, GenesisDigest) : end == 0) return new HeadDecoding(InventoryFrameStatus.Corrupt, null);
                    if (!SameBinding(stored, binding)) return new HeadDecoding(InventoryFrameStatus.Foreign, null);
                    return new HeadDecoding(InventoryFrameStatus.Valid, new InventoryHead(revision, end, tail));
                }
            }
            catch (EndOfStreamException) { return new HeadDecoding(InventoryFrameStatus.Corrupt, null); }
            catch (ArgumentException) { return new HeadDecoding(InventoryFrameStatus.Corrupt, null); }
        }

        internal static bool SameHead(InventoryHead a, InventoryHead b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.Revision == b.Revision && a.EndOffset == b.EndOffset && string.Equals(a.TailDigest, b.TailDigest);
        }

        // [Constraint] the logical key of an execution id: ASCII letters lowered, every other character kept. Ids
        //   differing only in ASCII case name one execution; the root and activation ids are never folded.
        internal static string ExecutionKey(string executionId)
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

        // [Constraint] the same binding: the same root identity and activation id exactly, and execution ids equal in
        //   ordinal comparison ignoring ASCII case.
        internal static bool SameBinding(ExecutionBinding a, ExecutionBinding b)
        {
            if (a == null || b == null || a.Root == null || b.Root == null) return false;
            return string.Equals(a.Root.Identity, b.Root.Identity, StringComparison.Ordinal) &&
                SameExecution(a.ExecutionId, b.ExecutionId) && string.Equals(a.ActivationId, b.ActivationId, StringComparison.Ordinal);
        }

        internal static bool SameExecution(string a, string b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                char x = a[i], y = b[i];
                if (x >= 'A' && x <= 'Z') x = (char)(x - 'A' + 'a');
                if (y >= 'A' && y <= 'Z') y = (char)(y - 'A' + 'a');
                if (x != y) return false;
            }
            return true;
        }

        // [Constraint] a lowercase 64-digit hex digest.
        internal static bool ValidDigest(string digest)
        {
            if (digest == null || digest.Length != DigestBytes * 2) return false;
            for (int i = 0; i < digest.Length; i++)
            {
                char c = digest[i];
                if (!(c >= '0' && c <= '9' || c >= 'a' && c <= 'f')) return false;
            }
            return true;
        }

        // [Constraint] the bytes of a series record header, which carries the whole record's length.
        internal const int SeriesHeaderLength = SeriesHeaderBytes;

        // [Constraint] the digest a series chain starts from: SHA-256 of the series magic, SeriesVersion, the root
        //   identity, the execution id's ASCII-lower key and the activation id. A chain names its binding; an alias
        //   names the same.
        internal static string SeriesGenesis(ExecutionBinding binding)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                writer.Write(SeriesMagic);
                writer.Write(SeriesVersion);
                WriteText(writer, binding == null || binding.Root == null ? null : binding.Root.Identity);
                WriteText(writer, binding == null ? null : ExecutionKey(binding.ExecutionId));
                WriteText(writer, binding == null ? null : binding.ActivationId);
                writer.Flush();
                return Sha256Hex(stream.ToArray());
            }
        }

        // [Constraint] the identity of a batch within a binding: SHA-256 of the whole ProducerRef, its execution id as
        //   its ASCII-lower key (an alias names the same producer), and the BatchSequence.
        internal static string SeriesIdentity(ProducerRef producer, long sequence)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                WriteProducer(writer, producer == null ? null : new ProducerRef(ExecutionKey(producer.ExecutionId), producer.ProducerId, producer.Source, producer.Generation));
                writer.Write(sequence);
                writer.Flush();
                return Sha256Hex(stream.ToArray());
            }
        }

        // [Constraint] the canonical body of one batch: the producer, the BatchSequence, then the samples, every field
        //   lossless by the rules above. Null for no samples, a negative sequence, a null sample, or a value that would
        //   not decode back (an enum out of range, an unrepresentable moment), so no unreadable batch is ever written.
        internal static byte[] EncodeSeriesBody(ProducerRef producer, long sequence, ImmutableArray<MachineSample> samples)
        {
            if (producer == null || sequence < 0 || samples.IsDefault || samples.Length == 0) return null;
            for (int i = 0; i < samples.Length; i++) if (samples[i] == null) return null;
            byte[] body;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                WriteProducer(writer, producer);
                writer.Write(sequence);
                writer.Write(samples.Length);
                for (int i = 0; i < samples.Length; i++) WriteSample(writer, samples[i]);
                writer.Flush();
                body = stream.ToArray();
            }
            return ReadBody(body, 0, body.Length, samples.Length, true) == null ? null : body;
        }

        // [Constraint] the record of one batch, chained to `previousDigest`.
        internal static byte[] EncodeSeriesRecord(long revision, long batch, long firstSample, int count, string previousDigest, byte[] body)
        {
            byte[] content;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                writer.Write(SeriesMagic);
                writer.Write(SeriesVersion);
                writer.Write(revision);
                writer.Write(batch);
                writer.Write(firstSample);
                writer.Write(count);
                WriteDigest(writer, previousDigest);
                writer.Write(body.Length);
                writer.Write(body);
                writer.Flush();
                content = stream.ToArray();
            }
            return Sealed(content);
        }

        // [Constraint] the whole length of the series record whose header starts at `offset`, or -1 when fewer than a
        //   header's bytes remain, the magic differs or the body length is negative; nothing else is checked here.
        internal static long SeriesRecordLength(byte[] bytes, int offset)
        {
            if (bytes == null || offset < 0 || bytes.Length - offset < SeriesHeaderBytes || ReadInt64(bytes, offset) != SeriesMagic) return -1;
            int body = ReadInt32(bytes, offset + SeriesHeaderBytes - 4);
            return body < 0 ? -1 : (long)SeriesHeaderBytes + body + DigestBytes;
        }

        // [Constraint] true when `record` is exactly one record of this version for `revision` by its header; its
        //   digest and chain are checked by readers, against the pinned prefix.
        internal static bool SeriesRecordFor(byte[] record, long revision)
        {
            return record != null && SeriesRecordLength(record, 0) == record.Length && ReadInt32(record, 8) == SeriesVersion && ReadInt64(record, 12) == revision;
        }

        // [Constraint] the record at `offset` of `bytes` when it is one intact record of this version, chained to
        //   `previous`, with batch index `batch`, first sample index `firstSample`, a revision after `afterRevision`,
        //   a positive count and a body that decodes exactly; otherwise null. It hashes the record and its body.
        internal static SeriesRecord InspectSeriesRecord(byte[] bytes, int offset, string previous, long batch, long firstSample, long afterRevision)
        {
            long length = SeriesRecordLength(bytes, offset);
            if (length < 0 || length > bytes.Length - offset) return null;
            long revision = ReadInt64(bytes, offset + 12);
            int count = ReadInt32(bytes, offset + 36);
            if (ReadInt32(bytes, offset + 8) != SeriesVersion || revision <= afterRevision || ReadInt64(bytes, offset + 20) != batch || ReadInt64(bytes, offset + 28) != firstSample || count <= 0) return null;
            if (!string.Equals(HexOf(bytes, offset + 40), previous)) return null;
            int content = (int)length - DigestBytes;
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(bytes, offset, content); }
            for (int i = 0; i < DigestBytes; i++) if (hash[i] != bytes[offset + content + i]) return null;
            int bodyLength = content - SeriesHeaderBytes;
            BodyIdentity identity = ReadBody(bytes, offset + SeriesHeaderBytes, bodyLength, count, false);
            if (identity == null) return null;
            byte[] body;
            using (var sha = new SHA256Managed()) { body = sha.ComputeHash(bytes, offset + SeriesHeaderBytes, bodyLength); }
            return new SeriesRecord((int)length, revision, count, HexOf(bytes, offset + content), SeriesIdentity(identity.Producer, identity.Sequence), HexOf(body, 0));
        }

        // [Constraint] the samples of a record InspectSeriesRecord found at `offset`, or default when its body does not
        //   decode to exactly its count with no byte left over.
        internal static ImmutableArray<MachineSample> SeriesSamples(byte[] bytes, int offset, SeriesRecord record)
        {
            BodyIdentity decoded = ReadBody(bytes, offset + SeriesHeaderBytes, record.Length - SeriesHeaderBytes - DigestBytes, record.Count, true);
            return decoded == null ? default(ImmutableArray<MachineSample>) : decoded.Samples;
        }

        // [Constraint] the digest of a whole series record as the next record and the record's series step name it.
        internal static string SeriesRecordDigest(byte[] record)
        {
            return HexOf(record, record.Length - DigestBytes);
        }

        // [Constraint] a batch body decoded whole (every sample read, nothing left over), or null; the samples are kept
        //   only when `keep`.
        private static BodyIdentity ReadBody(byte[] bytes, int offset, int length, int count, bool keep)
        {
            try
            {
                using (var stream = new MemoryStream(bytes, offset, length, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    ProducerRef producer = ReadProducer(stream, reader);
                    long sequence = reader.ReadInt64();
                    if (producer == null || sequence < 0 || reader.ReadInt32() != count || count > stream.Length - stream.Position) return null;
                    MachineSample[] samples = new MachineSample[keep ? count : 0];
                    for (int i = 0; i < count; i++)
                    {
                        MachineSample sample = ReadSample(stream, reader);
                        if (keep) samples[i] = sample;
                    }
                    if (stream.Position != stream.Length) return null;
                    return new BodyIdentity(producer, sequence, keep ? ImmutableArray.Create(samples) : default(ImmutableArray<MachineSample>));
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        private static InventoryFold ApplyBody(InventoryRecord prior, long revision, byte[] region, int offset, int length, ExecutionBinding binding, int version)
        {
            try
            {
                using (var stream = new MemoryStream(region, offset, length, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    ExecutionBinding stored = ReadBinding(stream, reader);
                    InventoryDelta delta = ReadDelta(stream, reader, version);
                    if (stream.Position != stream.Length) return Broken(InventoryFrameStatus.Corrupt);
                    if (!SameBinding(stored, binding)) return Broken(InventoryFrameStatus.Foreign);
                    InventoryRecord next = InventoryRevision.Apply(prior, stored, revision, delta);
                    return next == null ? Broken(InventoryFrameStatus.Corrupt) : new InventoryFold(InventoryFrameStatus.Valid, next, null);
                }
            }
            catch (EndOfStreamException) { return Broken(InventoryFrameStatus.Corrupt); }
            catch (ArgumentException) { return Broken(InventoryFrameStatus.Corrupt); }
        }

        private static void WriteDelta(BinaryWriter w, InventoryDelta d)
        {
            WriteWideFlag(w, d.Producers.IsDefault, d.Producers.IsDefault ? 0 : d.Producers.Length);
            if (!d.Producers.IsDefault) for (int i = 0; i < d.Producers.Length; i++) WriteProducerSummary(w, d.Producers[i]);
            WriteWideFlag(w, d.Items.IsDefault, d.Items.IsDefault ? 0 : d.Items.Length);
            if (!d.Items.IsDefault) for (int i = 0; i < d.Items.Length; i++) WriteItemHeader(w, d.Items[i]);
            WriteWideFlag(w, d.UseAppends.IsDefault, d.UseAppends.IsDefault ? 0 : d.UseAppends.Length);
            if (!d.UseAppends.IsDefault) for (int i = 0; i < d.UseAppends.Length; i++) WriteUseAppend(w, d.UseAppends[i]);
            WriteWideFlag(w, d.Qualifications.IsDefault, d.Qualifications.IsDefault ? 0 : d.Qualifications.Length);
            if (!d.Qualifications.IsDefault) for (int i = 0; i < d.Qualifications.Length; i++) WriteQualification(w, d.Qualifications[i]);
            WriteWideFlag(w, d.Gaps.IsDefault, d.Gaps.IsDefault ? 0 : d.Gaps.Length);
            if (!d.Gaps.IsDefault) for (int i = 0; i < d.Gaps.Length; i++) WriteGap(w, d.Gaps[i]);
            w.Write(d.Samples);
            if (d.Samples > 0)
            {
                if (d.Series == null) throw new ArgumentException("inventory bytes");
                w.Write(d.Series.End);
                WriteDigest(w, d.Series.Digest);
            }
            WriteWideFlag(w, d.Jobs.IsDefault, d.Jobs.IsDefault ? 0 : d.Jobs.Length);
            if (!d.Jobs.IsDefault) for (int i = 0; i < d.Jobs.Length; i++) WriteJob(w, d.Jobs[i]);
            if ((d.Handoff != null) != (d.HandoffBasis != null) || d.Seal != null)
                throw new ArgumentException("handoff basis or streamed seal required", nameof(d));
            WriteHandoffBasis(w, d.HandoffBasis);
            WriteFlag(w, false);
            WriteWideFlag(w, d.Cleanup.IsDefault, d.Cleanup.IsDefault ? 0 : d.Cleanup.Length);
            if (!d.Cleanup.IsDefault) for (int i = 0; i < d.Cleanup.Length; i++) WriteCleanup(w, d.Cleanup[i]);
        }

        // [Constraint] malformed bytes throw for the caller's Corrupt.
        private static InventoryDelta ReadDelta(MemoryStream s, BinaryReader r, int version)
        {
            ImmutableArray<ProducerSummary> producers = ReadProducerSummaries(s, r);
            ImmutableArray<ItemSummary> items = ReadItems(s, r);
            ImmutableArray<ItemQualification> qualifications = ReadQualifications(s, r);
            ImmutableArray<EvidenceGap> gaps = ReadGaps(s, r);
            int samples = r.ReadInt32();
            SeriesStep series = null;
            if (samples > 0)
            {
                long end = r.ReadInt64();
                series = new SeriesStep(end, ReadDigest(r));
            }
            ImmutableArray<JobSummary> jobs = ReadJobs(s, r, version);
            Handoff handoff = ReadHandoff(s, r);
            SourceManifest seal = ReadSeal(s, r, version);
            ImmutableArray<CleanupDuty> cleanup = ReadCleanups(s, r);
            return new InventoryDelta(producers, items, qualifications, gaps, samples, jobs, handoff, seal, cleanup, series);
        }

        private static ImmutableArray<ProducerSummary> ReadProducerSummaries(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<ProducerSummary>);
            ProducerSummary[] values = new ProducerSummary[count];
            for (int i = 0; i < count; i++) values[i] = ReadProducerSummary(s, r);
            return ImmutableArray.Create(values);
        }

        private static ImmutableArray<ItemSummary> ReadItems(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<ItemSummary>);
            ItemSummary[] values = new ItemSummary[count];
            for (int i = 0; i < count; i++) values[i] = ReadItem(s, r);
            return ImmutableArray.Create(values);
        }

        private static ImmutableArray<ItemQualification> ReadQualifications(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<ItemQualification>);
            ItemQualification[] values = new ItemQualification[count];
            for (int i = 0; i < count; i++) values[i] = ReadQualification(s, r);
            return ImmutableArray.Create(values);
        }

        private static ImmutableArray<CleanupDuty> ReadCleanups(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<CleanupDuty>);
            CleanupDuty[] values = new CleanupDuty[count];
            for (int i = 0; i < count; i++) values[i] = ReadCleanup(s, r);
            return ImmutableArray.Create(values);
        }

        private static ImmutableArray<ItemUse> ReadUses(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<ItemUse>);
            ItemUse[] values = new ItemUse[count];
            for (int i = 0; i < count; i++) values[i] = ReadUse(s, r);
            return ImmutableArray.Create(values);
        }

        private static void WriteDigest(BinaryWriter w, string hex)
        {
            if (hex == null || hex.Length != DigestBytes * 2) throw new ArgumentException("inventory bytes");
            for (int i = 0; i < DigestBytes; i++) w.Write((byte)(Nibble(hex[2 * i]) * 16 + Nibble(hex[2 * i + 1])));
        }

        private static string ReadDigest(BinaryReader r)
        {
            char[] text = new char[DigestBytes * 2];
            for (int i = 0; i < DigestBytes; i++)
            {
                byte b = r.ReadByte();
                text[2 * i] = Hex[b >> 4];
                text[2 * i + 1] = Hex[b & 15];
            }
            return new string(text);
        }

        private static int Nibble(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            throw new ArgumentException("inventory bytes");
        }

        private static string HexOf(byte[] bytes, int offset)
        {
            char[] text = new char[DigestBytes * 2];
            for (int i = 0; i < DigestBytes; i++)
            {
                byte b = bytes[offset + i];
                text[2 * i] = Hex[b >> 4];
                text[2 * i + 1] = Hex[b & 15];
            }
            return new string(text);
        }

        private static long ReadInt64(byte[] b, int at)
        {
            long value = 0;
            for (int i = 7; i >= 0; i--) value = (value << 8) | b[at + i];
            return value;
        }

        private static int ReadInt32(byte[] b, int at)
        {
            return b[at] | b[at + 1] << 8 | b[at + 2] << 16 | b[at + 3] << 24;
        }

        private static InventoryFold Broken(InventoryFrameStatus status) { return new InventoryFold(status, null, null); }

        // [Constraint] SHA-256 of exactly `bytes`, lowercase hex.
        internal static string Sha256Hex(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(bytes, 0, bytes.Length); }
            return HexOf(hash, 0);
        }

        private static void WriteJobs(BinaryWriter w, ImmutableArray<JobSummary> jobs)
        {
            WriteArrayFlag(w, jobs.IsDefault, jobs.IsDefault ? 0 : jobs.Length);
            if (!jobs.IsDefault) for (int i = 0; i < jobs.Length; i++) WriteJob(w, jobs[i]);
        }

        private static ImmutableArray<JobSummary> ReadJobs(MemoryStream s, BinaryReader r, int version)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<JobSummary>);
            JobSummary[] values = new JobSummary[count];
            for (int i = 0; i < count; i++) values[i] = ReadJob(s, r, version);
            return ImmutableArray.Create(values);
        }

        private static void WriteJob(BinaryWriter w, JobSummary j)
        {
            WriteFlag(w, j != null);
            if (j == null) return;
            WriteJobRef(w, j.Job);
            WriteProducer(w, j.Producer);
            w.Write((int)j.TriggerClass);
            w.Write((int)j.Disposition);
            w.Write((int)j.Pending);
            WriteReference(w, j.VerifiedOutput);
            WriteFailure(w, j.Failure);
            WriteWindows(w, j.Windows);
            WriteSpecification(w, j.Specification);
            WriteAttempts(w, j.Attempts);
        }

        private static void WriteAttempts(BinaryWriter w, AttemptSummary a)
        {
            WriteFlag(w, a != null);
            if (a == null) return;
            w.Write(a.AttemptsOpened);
            w.Write(a.FoundUnclosedCount);
            w.Write(a.DeferralsBeforeFirstAttempt);
            WriteAttempt(w, a.Latest);
            WriteAttempt(w, a.LastFoundUnclosed);
        }

        private static JobSummary ReadJob(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return null;
            JobRef job = ReadJobRef(s, r);
            ProducerRef producer = ReadProducer(s, r);
            TriggerClass triggerClass = (TriggerClass)ReadEnum(r, (int)TriggerClass.EvidenceDegradation);
            JobDisposition disposition = (JobDisposition)ReadEnum(r, (int)JobDisposition.Irrecoverable);
            PendingReason pending = (PendingReason)ReadEnum(r, (int)PendingReason.Paused);
            EvidenceReference output = ReadReference(s, r);
            JobFailure failure = ReadFailure(s, r);
            ImmutableArray<JobWindow> windows = ReadWindows(s, r);
            VideoSpecification specification = ReadSpecification(r);
            return new JobSummary(job, producer, triggerClass, disposition, pending, output, failure, windows, specification, ReadAttempts(s, r, version));
        }

        private static AttemptSummary ReadAttempts(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return null;
            int opened = r.ReadInt32();
            int foundUnclosed = r.ReadInt32();
            int deferrals = r.ReadInt32();
            AttemptFact latest = ReadAttempt(s, r, version);
            return new AttemptSummary(opened, foundUnclosed, deferrals, latest, ReadAttempt(s, r, version));
        }

        private static void WriteJobRef(BinaryWriter w, JobRef j)
        {
            WriteFlag(w, j != null);
            if (j == null) return;
            WriteText(w, j.ExecutionId);
            WriteText(w, j.JobId);
            WriteText(w, j.TriggerId);
            w.Write(j.AcceptedRevision);
        }

        private static JobRef ReadJobRef(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string execution = ReadText(s, r);
            string job = ReadText(s, r);
            string trigger = ReadText(s, r);
            return new JobRef(execution, job, trigger, r.ReadInt64());
        }

        private static void WriteJobRefs(BinaryWriter w, ImmutableArray<JobRef> values)
        {
            WriteArrayFlag(w, values.IsDefault, values.IsDefault ? 0 : values.Length);
            if (!values.IsDefault) for (int i = 0; i < values.Length; i++) WriteJobRef(w, values[i]);
        }

        private static ImmutableArray<JobRef> ReadJobRefs(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<JobRef>);
            JobRef[] values = new JobRef[count];
            for (int i = 0; i < count; i++) values[i] = ReadJobRef(s, r);
            return ImmutableArray.Create(values);
        }

        private static void WriteFailure(BinaryWriter w, JobFailure f)
        {
            WriteFlag(w, f != null);
            if (f == null) return;
            WriteText(w, f.Reason);
            w.Write(f.OmittedBytes);
            WriteTime(w, f.Observed);
        }

        private static JobFailure ReadFailure(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string reason = ReadText(s, r);
            int omitted = r.ReadInt32();
            return new JobFailure(reason, omitted, ReadTime(s, r));
        }

        private static void WriteWindows(BinaryWriter w, ImmutableArray<JobWindow> windows)
        {
            WriteArrayFlag(w, windows.IsDefault, windows.IsDefault ? 0 : windows.Length);
            if (!windows.IsDefault) for (int i = 0; i < windows.Length; i++) WriteWindow(w, windows[i]);
        }

        private static ImmutableArray<JobWindow> ReadWindows(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<JobWindow>);
            JobWindow[] values = new JobWindow[count];
            for (int i = 0; i < count; i++) values[i] = ReadWindow(s, r);
            return ImmutableArray.Create(values);
        }

        private static void WriteWindow(BinaryWriter w, JobWindow x)
        {
            WriteFlag(w, x != null);
            if (x == null) return;
            WriteText(w, x.WindowId);
            WriteTime(w, x.From);
            WriteTime(w, x.To);
            WriteFlag(w, x.Clamped);
            WriteArrayFlag(w, x.Frames.IsDefault, x.Frames.IsDefault ? 0 : x.Frames.Length);
            if (!x.Frames.IsDefault) for (int i = 0; i < x.Frames.Length; i++) WriteFrame(w, x.Frames[i]);
            WriteGaps(w, x.Missing);
        }

        private static JobWindow ReadWindow(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string id = ReadText(s, r);
            ObservationTime from = ReadTime(s, r);
            ObservationTime to = ReadTime(s, r);
            bool clamped = ReadFlag(r);
            ImmutableArray<JobFrame> frames = ReadFrames(s, r);
            return new JobWindow(id, from, to, clamped, frames, ReadGaps(s, r));
        }

        private static void WriteFrame(BinaryWriter w, JobFrame f)
        {
            WriteFlag(w, f != null);
            if (f == null) return;
            WriteReference(w, f.Item);
            WriteOccurrence(w, f.Occurrence);
        }

        private static ImmutableArray<JobFrame> ReadFrames(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<JobFrame>);
            JobFrame[] values = new JobFrame[count];
            for (int i = 0; i < count; i++) values[i] = ReadFrame(s, r);
            return ImmutableArray.Create(values);
        }

        private static JobFrame ReadFrame(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            EvidenceReference item = ReadReference(s, r);
            return new JobFrame(item, ReadOccurrence(s, r));
        }

        private static void WriteSpecification(BinaryWriter w, VideoSpecification v)
        {
            WriteFlag(w, v != null);
            if (v == null) return;
            w.Write(v.Width);
            w.Write(v.Height);
            w.Write(v.FramesPerSecond);
            w.Write(v.TargetBitsPerSecond);
            w.Write(v.MaxVideoBytes);
            w.Write(v.QueueFrames);
            w.Write(v.QueueBytes);
            w.Write(v.MaxVideoJobs);
        }

        private static VideoSpecification ReadSpecification(BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            int width = r.ReadInt32();
            int height = r.ReadInt32();
            int fps = r.ReadInt32();
            int bits = r.ReadInt32();
            long maxBytes = r.ReadInt64();
            int queueFrames = r.ReadInt32();
            long queueBytes = r.ReadInt64();
            return new VideoSpecification(width, height, fps, bits, maxBytes, queueFrames, queueBytes, r.ReadInt32());
        }

        private static void WriteAttempt(BinaryWriter w, AttemptFact a)
        {
            WriteFlag(w, a != null);
            if (a == null) return;
            w.Write(a.Number);
            WriteText(w, a.AttemptId);
            w.Write(a.ProcessId);
            WriteMoment(w, a.ProcessStart);
            WriteTime(w, a.Opened);
            w.Write((int)a.State);
            WriteTime(w, a.FoundAt);
        }

        // [Constraint] AttemptState.Deferred exists from Version 4: a Version 1-3 frame holding its value is Corrupt.
        private static AttemptFact ReadAttempt(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return null;
            int number = r.ReadInt32();
            string id = ReadText(s, r);
            int pid = r.ReadInt32();
            DateTimeOffset start = ReadMoment(r);
            ObservationTime opened = ReadTime(s, r);
            AttemptState state = (AttemptState)ReadEnum(r, version >= 4 ? (int)AttemptState.Deferred : (int)AttemptState.FoundUnclosed);
            return new AttemptFact(number, id, pid, start, opened, state, ReadTime(s, r));
        }

        private static void WriteHandoff(BinaryWriter w, Handoff h)
        {
            WriteFlag(w, h != null);
            if (h == null) return;
            WriteText(w, h.TerminalIdentity);
            w.Write(h.FrozenJobCount);
            WriteArrayFlag(w, h.Work.IsDefault, h.Work.IsDefault ? 0 : h.Work.Length);
            if (!h.Work.IsDefault) for (int i = 0; i < h.Work.Length; i++) WriteOwed(w, h.Work[i]);
            w.Write(h.Revision);
            w.Write(h.BoundEpoch);
        }

        private static Handoff ReadHandoff(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string terminal = ReadText(s, r);
            int frozen = r.ReadInt32();
            ImmutableArray<OwedWork> work = ReadOwedWorks(s, r);
            long revision = r.ReadInt64();
            return new Handoff(terminal, frozen, work, revision, r.ReadInt64());
        }

        private static void WriteOwed(BinaryWriter w, OwedWork o)
        {
            WriteFlag(w, o != null);
            if (o == null) return;
            w.Write((int)o.Kind);
            WriteJobRef(w, o.Job);
            WriteReferences(w, o.Pins);
        }

        private static ImmutableArray<OwedWork> ReadOwedWorks(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<OwedWork>);
            OwedWork[] values = new OwedWork[count];
            for (int i = 0; i < count; i++) values[i] = ReadOwed(s, r);
            return ImmutableArray.Create(values);
        }

        private static OwedWork ReadOwed(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            OwedWorkKind kind = (OwedWorkKind)ReadEnum(r, (int)OwedWorkKind.Cleanup);
            JobRef job = ReadJobRef(s, r);
            return new OwedWork(kind, job, ReadReferences(s, r));
        }

        private static void WriteReferences(BinaryWriter w, ImmutableArray<EvidenceReference> values)
        {
            WriteArrayFlag(w, values.IsDefault, values.IsDefault ? 0 : values.Length);
            if (!values.IsDefault) for (int i = 0; i < values.Length; i++) WriteReference(w, values[i]);
        }

        private static ImmutableArray<EvidenceReference> ReadReferences(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<EvidenceReference>);
            EvidenceReference[] values = new EvidenceReference[count];
            for (int i = 0; i < count; i++) values[i] = ReadReference(s, r);
            return ImmutableArray.Create(values);
        }

        private static void WriteSeal(BinaryWriter w, SourceManifest m)
        {
            WriteFlag(w, m != null);
            if (m == null) return;
            WriteText(w, m.ExecutionId);
            WriteText(w, m.ManifestDigest);
            WriteManifestBody(w, m, ManifestVersion);
        }

        private static SourceManifest ReadSeal(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return null;
            string executionId = ReadText(s, r);
            string digest = ReadText(s, r);
            long revision = r.ReadInt64();
            int manifestVersion = ManifestEncodingOf(version);
            ImmutableArray<ManifestEntry> entries = ReadEntries(s, r);
            ImmutableArray<SealedJob> jobs = ReadSealedJobs(s, r, version, manifestVersion);
            ImmutableArray<TriggerFact> triggers = ReadTriggers(s, r);
            FrozenPolicyResolution policy = ReadPolicy(s, r);
            SampleSeriesReference series = ReadSeries(s, r);
            Completeness completeness = (Completeness)ReadEnum(r, (int)Completeness.Unknown);
            ImmutableArray<EvidenceGap> gaps = ReadGaps(s, r);
            return new SourceManifest(executionId, digest, revision, entries, jobs, triggers, policy, series, completeness, gaps, ReadExecution(s, r, manifestVersion));
        }

        // [Constraint] the manifest digest: SHA-256, lowercase hex, of the codec Version followed by the manifest's
        //   encoding without its ManifestDigest (the execution id, then every other field in section order, the seal's
        //   own inventory and history revisions among them), so it covers all of it. It is computed once, over final
        //   fields, when the seal is committed and stored with it; a later read, cleanup revision or codec version
        //   never recomputes or restamps a committed seal's digest. The encoding stays private to this unit: a consumer
        //   compares the digest through OpenSource and never re-encodes the manifest.
        internal static string ManifestDigestOf(SourceManifest m)
        {
            return ManifestDigestOf(m, ManifestVersion);
        }

        // [Constraint] the manifest encoding a frame of this version carries: 6 from frame 7, 5 from frame 6,
        //   4 from frame 5, else the
        //   frame's own version bounded at 3.
        internal static int ManifestEncodingOf(int version)
        {
            return version >= 8 ? 7 : version == 7 ? 6 : version == 6 ? 5 : version == 5 ? 4 : Math.Min(version, 3);
        }

        // [Constraint] the digest a manifest has under manifest encoding `version` (1 to 6): encoding 1 is the digest
        //   manifests sealed before LifecycleFact.Session carry, without it; encoding 2 the one sealed before
        //   CommandFact.Observations, without them; encodings 1 to 4 carry no sealed-job attempt summary.
        internal static string ManifestDigestOf(SourceManifest m, int version)
        {
            byte[] body;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                writer.Write(version);
                WriteText(writer, m.ExecutionId);
                WriteManifestBody(writer, m, version);
                writer.Flush();
                body = stream.ToArray();
            }
            return Sha256Hex(body);
        }

        // [Constraint] the sealed manifest from a rule proposal: InventoryRevision becomes the seal's commit revision,
        //   then ManifestDigest is ManifestDigestOf over that final value, so the digest covers the seal's own
        //   revisions.
        internal static SourceManifest Finalized(SourceManifest p, long revision)
        {
            var draft = new SourceManifest(p.ExecutionId, null, revision, p.Entries, p.Jobs, p.Triggers, p.Policy, p.Series, p.Completeness, p.Gaps, p.Execution);
            return new SourceManifest(p.ExecutionId, ManifestDigestOf(draft), revision, p.Entries, p.Jobs, p.Triggers, p.Policy, p.Series, p.Completeness, p.Gaps, p.Execution);
        }

        private static void WriteManifestBody(BinaryWriter w, SourceManifest m, int version)
        {
            w.Write(m.InventoryRevision);
            WriteArrayFlag(w, m.Entries.IsDefault, m.Entries.IsDefault ? 0 : m.Entries.Length);
            if (!m.Entries.IsDefault) for (int i = 0; i < m.Entries.Length; i++) WriteEntry(w, m.Entries[i]);
            WriteArrayFlag(w, m.Jobs.IsDefault, m.Jobs.IsDefault ? 0 : m.Jobs.Length);
            if (!m.Jobs.IsDefault) for (int i = 0; i < m.Jobs.Length; i++) WriteSealedJob(w, m.Jobs[i], version);
            WriteArrayFlag(w, m.Triggers.IsDefault, m.Triggers.IsDefault ? 0 : m.Triggers.Length);
            if (!m.Triggers.IsDefault) for (int i = 0; i < m.Triggers.Length; i++) WriteTrigger(w, m.Triggers[i]);
            WritePolicy(w, m.Policy);
            WriteSeries(w, m.Series);
            w.Write((int)m.Completeness);
            WriteGaps(w, m.Gaps);
            WriteExecution(w, m.Execution, version);
        }

        private static void WriteSeries(BinaryWriter w, SampleSeriesReference x)
        {
            WriteFlag(w, x != null);
            if (x == null) return;
            w.Write(x.Count);
            WriteText(w, x.Sha256);
            w.Write(x.Revision);
        }

        private static SampleSeriesReference ReadSeries(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            long count = r.ReadInt64();
            string sha = ReadText(s, r);
            return new SampleSeriesReference(count, sha, r.ReadInt64());
        }

        private static void WriteEntry(BinaryWriter w, ManifestEntry e)
        {
            WriteFlag(w, e != null);
            if (e == null) return;
            WriteReference(w, e.Item);
            WriteProducer(w, e.Producer);
            WriteOccurrence(w, e.Occurrence);
            WriteArrayFlag(w, e.Uses.IsDefault, e.Uses.IsDefault ? 0 : e.Uses.Length);
            if (!e.Uses.IsDefault) for (int i = 0; i < e.Uses.Length; i++) WriteUse(w, e.Uses[i]);
            w.Write((int)e.Payload);
            WriteFlag(w, e.ReviewCopy);
        }

        private static ImmutableArray<ManifestEntry> ReadEntries(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<ManifestEntry>);
            ManifestEntry[] values = new ManifestEntry[count];
            for (int i = 0; i < count; i++) values[i] = ReadEntry(s, r);
            return ImmutableArray.Create(values);
        }

        private static ManifestEntry ReadEntry(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            EvidenceReference item = ReadReference(s, r);
            ProducerRef producer = ReadProducer(s, r);
            SourceOccurrence occurrence = ReadOccurrence(s, r);
            ImmutableArray<ItemUse> uses = ReadUses(s, r);
            SealedPayload payload = (SealedPayload)ReadEnum(r, (int)SealedPayload.Unavailable);
            return new ManifestEntry(item, producer, occurrence, uses, payload, ReadFlag(r));
        }

        // [Constraint] the attempt summary follows the windows only from manifest encoding 5, so an earlier encoding's
        //   bytes and its stored digest stay exactly as written.
        private static void WriteSealedJob(BinaryWriter w, SealedJob j, int manifestVersion)
        {
            WriteFlag(w, j != null);
            if (j == null) return;
            WriteJobRef(w, j.Job);
            WriteProducer(w, j.Producer);
            w.Write((int)j.TriggerClass);
            w.Write((int)j.Disposition);
            WriteReference(w, j.VerifiedOutput);
            WriteFailure(w, j.Failure);
            WriteWindows(w, j.Windows);
            if (manifestVersion >= 5) WriteAttempts(w, j.Attempts);
        }

        private static ImmutableArray<SealedJob> ReadSealedJobs(MemoryStream s, BinaryReader r, int version, int manifestVersion)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<SealedJob>);
            SealedJob[] values = new SealedJob[count];
            for (int i = 0; i < count; i++) values[i] = ReadSealedJob(s, r, version, manifestVersion);
            return ImmutableArray.Create(values);
        }

        // [Constraint] a seal written under an earlier manifest encoding holds no attempt summary: its jobs read null,
        //   which says the summary is not available and never that no attempt opened.
        private static SealedJob ReadSealedJob(MemoryStream s, BinaryReader r, int version, int manifestVersion)
        {
            if (!ReadFlag(r)) return null;
            JobRef job = ReadJobRef(s, r);
            ProducerRef producer = ReadProducer(s, r);
            TriggerClass triggerClass = (TriggerClass)ReadEnum(r, (int)TriggerClass.EvidenceDegradation);
            JobDisposition disposition = (JobDisposition)ReadEnum(r, (int)JobDisposition.Irrecoverable);
            EvidenceReference output = ReadReference(s, r);
            JobFailure failure = ReadFailure(s, r);
            ImmutableArray<JobWindow> windows = ReadWindows(s, r);
            return new SealedJob(job, producer, triggerClass, disposition, output, failure, windows, manifestVersion >= 5 ? ReadAttempts(s, r, version) : null);
        }

        private static void WriteTrigger(BinaryWriter w, TriggerFact t)
        {
            WriteFlag(w, t != null);
            if (t == null) return;
            WriteText(w, t.TriggerId);
            w.Write((int)t.TriggerClass);
            WriteFlag(w, t.Source != null);
            if (t.Source != null)
            {
                w.Write((int)t.Source.Kind);
                WriteText(w, t.Source.SourceId);
            }
            WriteCommand(w, t.Command);
            WriteTime(w, t.Observed);
            WriteFlag(w, t.Continuation.HasValue);
            if (t.Continuation.HasValue) w.Write((int)t.Continuation.Value);
            WriteFlag(w, t.Terminal);
            WriteFlag(w, t.Requirement.HasValue);
            if (t.Requirement.HasValue) w.Write((int)t.Requirement.Value);
            WriteJobRefs(w, t.Jobs);
            WriteText(w, t.FootageGapId);
            WriteText(w, t.CoverageGapId);
        }

        private static ImmutableArray<TriggerFact> ReadTriggers(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<TriggerFact>);
            TriggerFact[] values = new TriggerFact[count];
            for (int i = 0; i < count; i++) values[i] = ReadTrigger(s, r);
            return ImmutableArray.Create(values);
        }

        private static TriggerFact ReadTrigger(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string id = ReadText(s, r);
            TriggerClass triggerClass = (TriggerClass)ReadEnum(r, (int)TriggerClass.EvidenceDegradation);
            TriggerSource source = ReadTriggerSource(s, r);
            CommandReference command = ReadCommand(s, r);
            ObservationTime observed = ReadTime(s, r);
            ContinuationKind? continuation = null;
            if (ReadFlag(r)) continuation = (ContinuationKind)ReadEnum(r, (int)ContinuationKind.Stop);
            bool terminal = ReadFlag(r);
            EvidenceRequirement? requirement = null;
            if (ReadFlag(r)) requirement = (EvidenceRequirement)ReadEnum(r, (int)EvidenceRequirement.Optional);
            ImmutableArray<JobRef> jobs = ReadJobRefs(s, r);
            string footage = ReadText(s, r);
            return new TriggerFact(id, triggerClass, source, command, observed, continuation, terminal, requirement, jobs, footage, ReadText(s, r));
        }

        private static TriggerSource ReadTriggerSource(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            TriggerSourceKind kind = (TriggerSourceKind)ReadEnum(r, (int)TriggerSourceKind.VideoJob);
            return new TriggerSource(kind, ReadText(s, r));
        }

        private static void WritePolicy(BinaryWriter w, FrozenPolicyResolution p)
        {
            WriteFlag(w, p != null);
            if (p == null) return;
            w.Write((int)p.Kind);
            WriteText(w, p.Digest);
            w.Write((int)p.InvalidReason);
            WriteTerms(w, p.Terms);
        }

        private static FrozenPolicyResolution ReadPolicy(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            FrozenPolicyKind kind = (FrozenPolicyKind)ReadEnum(r, (int)FrozenPolicyKind.Unavailable);
            string digest = ReadText(s, r);
            InvalidSettingsReason reason = (InvalidSettingsReason)ReadEnum(r, (int)InvalidSettingsReason.OldFormat);
            return new FrozenPolicyResolution(kind, digest, ReadTerms(s, r), reason);
        }

        private static void WriteTerms(BinaryWriter w, PolicyTerms t)
        {
            WriteFlag(w, t != null);
            if (t == null) return;
            WriteText(w, t.SchemaVersion);
            WriteArrayFlag(w, t.Obligations.IsDefault, t.Obligations.IsDefault ? 0 : t.Obligations.Length);
            if (!t.Obligations.IsDefault) for (int i = 0; i < t.Obligations.Length; i++) WriteObligation(w, t.Obligations[i]);
            WriteCapture(w, t.Capture);
            WriteSpecification(w, t.Video);
            WriteAdmissionTerms(w, t.Admission);
        }

        private static PolicyTerms ReadTerms(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string schema = ReadText(s, r);
            ImmutableArray<EvidenceObligation> obligations = ReadObligations(s, r);
            CaptureTerms capture = ReadCapture(r);
            VideoSpecification video = ReadSpecification(r);
            return new PolicyTerms(schema, obligations, capture, video, ReadAdmissionTerms(s, r));
        }

        private static void WriteObligation(BinaryWriter w, EvidenceObligation o)
        {
            WriteFlag(w, o != null);
            if (o == null) return;
            w.Write((int)o.Source);
            w.Write((int)o.Requirement);
            WriteClass(w, o.TriggerClass);
        }

        private static ImmutableArray<EvidenceObligation> ReadObligations(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<EvidenceObligation>);
            EvidenceObligation[] values = new EvidenceObligation[count];
            for (int i = 0; i < count; i++) values[i] = ReadObligation(r);
            return ImmutableArray.Create(values);
        }

        private static EvidenceObligation ReadObligation(BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            EvidenceSourceKind source = (EvidenceSourceKind)ReadEnum(r, (int)EvidenceSourceKind.FailureVideo);
            EvidenceRequirement requirement = (EvidenceRequirement)ReadEnum(r, (int)EvidenceRequirement.Optional);
            return new EvidenceObligation(source, requirement, ReadClass(r));
        }

        private static void WriteCapture(BinaryWriter w, CaptureTerms c)
        {
            WriteFlag(w, c != null);
            if (c == null) return;
            w.Write(c.FrameCadence.Ticks);
            w.Write(c.FrameWidth);
            w.Write(c.FrameHeight);
            w.Write(c.JpegQuality);
            w.Write(c.MaxJpegBytes);
            w.Write(c.LeadIn.Ticks);
            w.Write(c.ActiveProtectionMaximum.Ticks);
            w.Write(c.MaxFramesPerWindow);
            w.Write(c.MaxWindows);
            w.Write(c.MaxExecutionFrames);
            w.Write(c.EvidenceByteBound);
            w.Write(c.RequiredReserveBytes);
            w.Write(c.SampleCadence.Ticks);
            w.Write(c.MaxOwedRecords);
        }

        private static CaptureTerms ReadCapture(BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            TimeSpan cadence = new TimeSpan(r.ReadInt64());
            int width = r.ReadInt32();
            int height = r.ReadInt32();
            int quality = r.ReadInt32();
            long maxJpeg = r.ReadInt64();
            TimeSpan leadIn = new TimeSpan(r.ReadInt64());
            TimeSpan protection = new TimeSpan(r.ReadInt64());
            int perWindow = r.ReadInt32();
            int windows = r.ReadInt32();
            int frames = r.ReadInt32();
            long byteBound = r.ReadInt64();
            long reserve = r.ReadInt64();
            TimeSpan sampleCadence = new TimeSpan(r.ReadInt64());
            return new CaptureTerms(cadence, width, height, quality, maxJpeg, leadIn, protection, perWindow, windows, frames, byteBound, reserve, sampleCadence, r.ReadInt32());
        }

        private static void WriteAdmissionTerms(BinaryWriter w, AdmissionTerms a)
        {
            WriteFlag(w, a != null);
            if (a == null) return;
            w.Write(a.StartBelowCpuPercent);
            w.Write(a.PauseAtCpuPercent);
            WriteText(w, a.ExclusionScope);
            w.Write(a.WorkerIdleBound.Ticks);
        }

        private static AdmissionTerms ReadAdmissionTerms(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            int start = r.ReadInt32();
            int pause = r.ReadInt32();
            string scope = ReadText(s, r);
            return new AdmissionTerms(start, pause, scope, new TimeSpan(r.ReadInt64()));
        }

        private static void WriteExecution(BinaryWriter w, SealedExecution e, int version)
        {
            WriteFlag(w, e != null);
            if (e == null) return;
            w.Write(e.HistoryRevision);
            WriteFlag(w, e.ExternalReferences != null);
            if (e.ExternalReferences != null)
            {
                WriteText(w, e.ExternalReferences.Run);
                WriteText(w, e.ExternalReferences.Test);
                WriteText(w, e.ExternalReferences.Attempt);
            }
            WriteTerminal(w, e.Terminal);
            WriteArrayFlag(w, e.Commands.IsDefault, e.Commands.IsDefault ? 0 : e.Commands.Length);
            if (!e.Commands.IsDefault) for (int i = 0; i < e.Commands.Length; i++) WriteCommandFact(w, e.Commands[i], version);
            WriteArrayFlag(w, e.Events.IsDefault, e.Events.IsDefault ? 0 : e.Events.Length);
            if (!e.Events.IsDefault) for (int i = 0; i < e.Events.Length; i++) WriteLifecycle(w, e.Events[i], version);
        }

        private static SealedExecution ReadExecution(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return null;
            long revision = r.ReadInt64();
            ExternalReferences references = ReadExternal(s, r);
            TerminalSnapshot terminal = ReadTerminal(s, r);
            ImmutableArray<CommandFact> commands = ReadCommandFacts(s, r, version);
            return new SealedExecution(revision, references, terminal, commands, ReadLifecycles(s, r, version));
        }

        private static ExternalReferences ReadExternal(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string run = ReadText(s, r);
            string test = ReadText(s, r);
            return new ExternalReferences(run, test, ReadText(s, r));
        }

        private static void WriteTerminal(BinaryWriter w, TerminalSnapshot t)
        {
            WriteFlag(w, t != null);
            if (t == null) return;
            WriteText(w, t.Identity);
            w.Write((int)t.Outcome);
            w.Write(t.AdmittedThroughSequence);
            w.Write(t.Revision);
            WriteTime(w, t.Observed);
            WriteFlag(w, t.Basis != null);
            if (t.Basis == null) return;
            w.Write((int)t.Basis.Kind);
            WriteText(w, t.Basis.FactId);
        }

        private static TerminalSnapshot ReadTerminal(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string identity = ReadText(s, r);
            TerminalOutcome outcome = (TerminalOutcome)ReadEnum(r, (int)TerminalOutcome.Interrupted);
            long through = r.ReadInt64();
            long revision = r.ReadInt64();
            ObservationTime observed = ReadTime(s, r);
            return new TerminalSnapshot(identity, outcome, through, revision, observed, ReadBasis(s, r));
        }

        private static TerminalBasis ReadBasis(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            BasisKind kind = (BasisKind)ReadEnum(r, (int)BasisKind.Lifecycle);
            return new TerminalBasis(kind, ReadText(s, r));
        }

        // [Constraint] Version 3's sealed command shape: the stage governs the payload. Completed carries its Result
        //   and no Observations of its own; Uncertain carries no Result and may carry its own Observations; Admitted
        //   and Issued carry neither; any other value names no stage. A contradictory fact or an unknown stage is
        //   invalid input to a Version 3 write or digest (ArgumentException) and a Corrupt Version 3 frame to the
        //   reader; Versions 1 and 2 are written and read as before, whatever shape they hold.
        private static bool Canonical(CommandStage stage, ObjectiveResult result, CommandObservations observations)
        {
            return CanonicalShape(stage, result != null, observations != null);
        }

        private static bool CanonicalShape(CommandStage stage, bool result, bool observations)
        {
            if (stage == CommandStage.Completed) return result && !observations;
            if (stage == CommandStage.Uncertain) return !result;
            if (stage == CommandStage.Admitted || stage == CommandStage.Issued) return !result && !observations;
            return false;
        }

        private static void WriteCommandFact(BinaryWriter w, CommandFact f, int version)
        {
            WriteFlag(w, f != null);
            if (f == null) return;
            if (version >= 3 && !Canonical(f.Stage, f.Result, f.Observations)) throw new ArgumentException("inventory bytes");
            WriteCommandAdmission(w, f.Admission, version);
            w.Write((int)f.Stage);
            WriteIssuance(w, f.Issuance);
            WriteResult(w, f.Result, version);
            w.Write((int)f.Uncertainty);
            if (version >= 3)
            {
                WriteFlag(w, f.Observations != null);
                if (f.Observations != null) WriteObservations(w, f.Observations, version);
            }
            w.Write((int)f.Continuation);
            w.Write(f.SoftFailureCount);
            w.Write(f.Revision);
        }

        private static ImmutableArray<CommandFact> ReadCommandFacts(MemoryStream s, BinaryReader r, int version)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<CommandFact>);
            CommandFact[] values = new CommandFact[count];
            for (int i = 0; i < count; i++) values[i] = ReadCommandFact(s, r, version);
            return ImmutableArray.Create(values);
        }

        // [Constraint] a Version 1 or 2 sealed command fact has no Observations in its bytes: it reads as null (absent,
        //   never empty-filled); Version 3 carries a presence flag and then the result's observation sequence.
        private static CommandFact ReadCommandFact(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return null;
            CommandAdmission admission = ReadCommandAdmission(s, r, version);
            CommandStage stage = (CommandStage)ReadEnum(r, (int)CommandStage.Uncertain);
            EffectIssuance issuance = ReadIssuance(s, r);
            ObjectiveResult result = ReadResult(s, r, version);
            UncertaintyKind uncertainty = (UncertaintyKind)ReadEnum(r, (int)UncertaintyKind.ProviderLost);
            CommandObservations observations = version >= 3 && ReadFlag(r) ? ReadObservations(s, r, version) : null;
            if (version >= 3 && !Canonical(stage, result, observations)) throw new ArgumentException("inventory bytes");
            ContinuationKind continuation = (ContinuationKind)ReadEnum(r, (int)ContinuationKind.Stop);
            int soft = r.ReadInt32();
            return new CommandFact(admission, stage, issuance, result, uncertainty, observations, continuation, soft, r.ReadInt64());
        }

        private static void WriteCommandAdmission(BinaryWriter w, CommandAdmission a, int version)
        {
            WriteFlag(w, a != null);
            if (a == null) return;
            WriteCommand(w, a.Reference);
            WriteMeaning(w, a.Meaning, version);
            w.Write((int)a.Classification);
            WriteTime(w, a.Started);
            w.Write(a.Revision);
        }

        private static CommandAdmission ReadCommandAdmission(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return null;
            CommandReference reference = ReadCommand(s, r);
            ProtectedCommandMeaning meaning = ReadMeaning(s, r, version);
            EffectiveClassification classification = (EffectiveClassification)ReadEnum(r, (int)EffectiveClassification.Neutral);
            ObservationTime started = ReadTime(s, r);
            return new CommandAdmission(reference, meaning, classification, started, r.ReadInt64());
        }

        private static void WriteIssuance(BinaryWriter w, EffectIssuance e)
        {
            WriteFlag(w, e != null);
            if (e == null) return;
            WriteText(w, e.AttemptId);
            w.Write((int)e.Reason);
            WriteText(w, e.Justification);
            w.Write(e.IssuedRevision);
        }

        private static EffectIssuance ReadIssuance(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string attempt = ReadText(s, r);
            EffectReason reason = (EffectReason)ReadEnum(r, (int)EffectReason.ProvenIdempotent);
            string justification = ReadText(s, r);
            return new EffectIssuance(attempt, reason, justification, r.ReadInt64());
        }

        private static void WriteMeaning(BinaryWriter w, ProtectedCommandMeaning m, int version)
        {
            WriteFlag(w, m != null);
            if (m == null) return;
            WriteText(w, m.AuthoredId);
            w.Write(m.Row);
            w.Write((int)m.Intent);
            WriteText(w, m.OriginalCommand);
            WriteText(w, m.OriginalTarget);
            WriteText(w, m.Group);
            WriteText(w, m.SessionId);
            WriteText(w, m.ProtectedInputDigest);
            w.Write((int)m.WaitIntent);
            WriteText(w, m.Page);
            WriteArrayFlag(w, m.OriginalFields.IsDefault, m.OriginalFields.IsDefault ? 0 : m.OriginalFields.Length);
            if (!m.OriginalFields.IsDefault) for (int i = 0; i < m.OriginalFields.Length; i++) WriteText(w, m.OriginalFields[i]);
            WriteText(w, m.CollectionRowKey);
            w.Write(m.EffectiveTimeout.Ticks);
            WriteText(w, m.TimeoutSource);
            if (version >= 4) WriteSelection(w, m.ReadSelection);
        }

        private static ProtectedCommandMeaning ReadMeaning(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return null;
            string authored = ReadText(s, r);
            int row = r.ReadInt32();
            CommandIntent intent = (CommandIntent)ReadEnum(r, (int)CommandIntent.WaitCondition);
            string command = ReadText(s, r);
            string target = ReadText(s, r);
            string group = ReadText(s, r);
            string session = ReadText(s, r);
            string digest = ReadText(s, r);
            WaitIntent wait = (WaitIntent)ReadEnum(r, (int)WaitIntent.Verification);
            string page = ReadText(s, r);
            ImmutableArray<string> fields = ReadTexts(s, r);
            string rowKey = ReadText(s, r);
            TimeSpan timeout = new TimeSpan(r.ReadInt64());
            string timeoutSource = ReadText(s, r);
            BrowserReadSelection selection = version >= 4 ? ReadSelection(s, r) : null;
            return new ProtectedCommandMeaning(authored, row, intent, command, target, group, session, digest, wait, page, fields, rowKey, timeout, timeoutSource, selection);
        }

        private static void WriteSelection(BinaryWriter w, BrowserReadSelection value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            if ((int)value.Kind < 0 || value.Kind > BrowserReadKind.TableRow) throw new ArgumentException("read selection");
            w.Write((int)value.Kind);
            WriteText(w, value.KeyColumn);
            WriteText(w, value.RowKey);
            WriteArrayFlag(w, value.Columns.IsDefault, value.Columns.IsDefault ? 0 : value.Columns.Length);
            if (!value.Columns.IsDefault) for (int at = 0; at < value.Columns.Length; at++) WriteText(w, value.Columns[at]);
        }

        private static BrowserReadSelection ReadSelection(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            BrowserReadKind kind = (BrowserReadKind)ReadEnum(r, (int)BrowserReadKind.TableRow);
            string keyColumn = ReadText(s, r);
            string rowKey = ReadText(s, r);
            return new BrowserReadSelection(kind, keyColumn, rowKey, ReadTexts(s, r));
        }

        private static ImmutableArray<string> ReadTexts(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<string>);
            string[] values = new string[count];
            for (int i = 0; i < count; i++) values[i] = ReadText(s, r);
            return ImmutableArray.Create(values);
        }

        // [Constraint] a result is its presence flag, its kind, then its observations in their field sequence (no
        //   presence flag of their own: a recorded result always carries them); only Elapsed's encoding is versioned.
        private static void WriteResult(BinaryWriter w, ObjectiveResult result, int version)
        {
            WriteFlag(w, result != null);
            if (result == null) return;
            w.Write((int)result.Kind);
            WriteObservations(w, result.Observations, version);
        }

        private static ObjectiveResult ReadResult(MemoryStream s, BinaryReader r, int version)
        {
            if (!ReadFlag(r)) return null;
            ObjectiveResultKind kind = (ObjectiveResultKind)ReadEnum(r, (int)ObjectiveResultKind.Unobservable);
            return new ObjectiveResult(kind, ReadObservations(s, r, version));
        }

        private static void WriteObservations(BinaryWriter w, CommandObservations o, int version)
        {
            WriteFlag(w, o.EffectObserved);
            WriteFlag(w, o.CompletionObserved);
            WriteText(w, o.ProviderCode);
            WriteArrayFlag(w, o.Details.IsDefault, o.Details.IsDefault ? 0 : o.Details.Length);
            if (!o.Details.IsDefault) for (int i = 0; i < o.Details.Length; i++) WriteDetail(w, o.Details[i]);
            WriteArrayFlag(w, o.Diagnostics.IsDefault, o.Diagnostics.IsDefault ? 0 : o.Diagnostics.Length);
            if (!o.Diagnostics.IsDefault) for (int i = 0; i < o.Diagnostics.Length; i++) WriteDiagnostic(w, o.Diagnostics[i]);
            w.Write((int)o.DiagnosticsCollection);
            WriteArrayFlag(w, o.Polls.IsDefault, o.Polls.IsDefault ? 0 : o.Polls.Length);
            if (!o.Polls.IsDefault) for (int i = 0; i < o.Polls.Length; i++) WritePoll(w, o.Polls[i]);
            WriteSession(w, o.Session);
            WriteTime(w, o.EffectStarted);
            WriteElapsed(w, o.Elapsed, version);
            WriteTime(w, o.Observed);
        }

        // [Constraint] Version 3: a presence flag, then the ticks only when present. Versions 1 and 2 (an older
        //   manifest's digest) wrote the ticks alone and have no absent value: an absent Elapsed has no encoding there
        //   and is refused rather than written as a zero.
        private static void WriteElapsed(BinaryWriter w, TimeSpan? elapsed, int version)
        {
            if (version >= 3)
            {
                WriteFlag(w, elapsed.HasValue);
                if (elapsed.HasValue) w.Write(elapsed.Value.Ticks);
                return;
            }
            if (!elapsed.HasValue) throw new ArgumentException("an absent Elapsed has no encoding before Version 3", nameof(elapsed));
            w.Write(elapsed.Value.Ticks);
        }

        private static CommandObservations ReadObservations(MemoryStream s, BinaryReader r, int version)
        {
            bool effect = ReadFlag(r);
            bool completion = ReadFlag(r);
            string code = ReadText(s, r);
            ImmutableArray<CommandDetail> details = ReadDetails(s, r);
            ImmutableArray<ResultDiagnostic> diagnostics = ReadDiagnostics(s, r);
            DiagnosticsCollection collection = (DiagnosticsCollection)ReadEnum(r, (int)DiagnosticsCollection.NotCollected);
            ImmutableArray<ResultPoll> polls = ReadPolls(s, r);
            ObservedSession session = ReadSession(s, r);
            ObservationTime started = ReadTime(s, r);
            TimeSpan? elapsed = version < 3 || ReadFlag(r) ? new TimeSpan(r.ReadInt64()) : (TimeSpan?)null;
            return new CommandObservations(code, details, diagnostics, collection, polls, session, started, effect, completion, elapsed, ReadTime(s, r));
        }

        private static void WriteDetail(BinaryWriter w, CommandDetail d)
        {
            WriteFlag(w, d != null);
            if (d == null) return;
            WriteText(w, d.Identity);
            WriteText(w, d.ParentIdentity);
            WriteText(w, d.Stage);
            w.Write((int)d.Observation);
            WriteTime(w, d.Observed);
            WriteArrayFlag(w, d.Cells.IsDefault, d.Cells.IsDefault ? 0 : d.Cells.Length);
            if (!d.Cells.IsDefault) for (int i = 0; i < d.Cells.Length; i++) WriteCell(w, d.Cells[i]);
        }

        private static ImmutableArray<CommandDetail> ReadDetails(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<CommandDetail>);
            CommandDetail[] values = new CommandDetail[count];
            for (int i = 0; i < count; i++) values[i] = ReadDetail(s, r);
            return ImmutableArray.Create(values);
        }

        private static CommandDetail ReadDetail(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string identity = ReadText(s, r);
            string parent = ReadText(s, r);
            string stage = ReadText(s, r);
            Disposition observation = (Disposition)ReadEnum(r, (int)Disposition.Unavailable);
            ObservationTime observed = ReadTime(s, r);
            return new CommandDetail(identity, parent, stage, observation, observed, ReadCells(s, r));
        }

        private static void WriteCell(BinaryWriter w, ComparisonCell c)
        {
            WriteFlag(w, c != null);
            if (c == null) return;
            w.Write(c.Row);
            WriteText(w, c.Column);
            WriteText(w, c.ProtectedExpected);
            w.Write((int)c.Observation);
            WriteText(w, c.ProtectedObserved);
            WriteText(w, c.Matcher);
            WriteFlag(w, c.Matched);
        }

        private static ImmutableArray<ComparisonCell> ReadCells(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<ComparisonCell>);
            ComparisonCell[] values = new ComparisonCell[count];
            for (int i = 0; i < count; i++) values[i] = ReadCell(s, r);
            return ImmutableArray.Create(values);
        }

        private static ComparisonCell ReadCell(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            int row = r.ReadInt32();
            string column = ReadText(s, r);
            string expected = ReadText(s, r);
            Disposition observation = (Disposition)ReadEnum(r, (int)Disposition.Unavailable);
            string observed = ReadText(s, r);
            string matcher = ReadText(s, r);
            return new ComparisonCell(row, column, expected, observation, observed, matcher, ReadFlag(r));
        }

        private static void WriteDiagnostic(BinaryWriter w, ResultDiagnostic d)
        {
            WriteFlag(w, d != null);
            if (d == null) return;
            WriteText(w, d.Kind);
            WriteText(w, d.Message);
            w.Write(d.OmittedBytes);
            WriteTime(w, d.Observed);
        }

        private static ImmutableArray<ResultDiagnostic> ReadDiagnostics(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<ResultDiagnostic>);
            ResultDiagnostic[] values = new ResultDiagnostic[count];
            for (int i = 0; i < count; i++) values[i] = ReadDiagnostic(s, r);
            return ImmutableArray.Create(values);
        }

        private static ResultDiagnostic ReadDiagnostic(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string kind = ReadText(s, r);
            string message = ReadText(s, r);
            int omitted = r.ReadInt32();
            return new ResultDiagnostic(kind, message, omitted, ReadTime(s, r));
        }

        private static void WritePoll(BinaryWriter w, ResultPoll p)
        {
            WriteFlag(w, p != null);
            if (p == null) return;
            w.Write(p.Index);
            WriteFlag(w, p.Satisfied);
            WriteTime(w, p.Observed);
        }

        private static ImmutableArray<ResultPoll> ReadPolls(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<ResultPoll>);
            ResultPoll[] values = new ResultPoll[count];
            for (int i = 0; i < count; i++) values[i] = ReadPoll(s, r);
            return ImmutableArray.Create(values);
        }

        private static ResultPoll ReadPoll(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            int index = r.ReadInt32();
            bool satisfied = ReadFlag(r);
            return new ResultPoll(index, satisfied, ReadTime(s, r));
        }

        private static void WriteSession(BinaryWriter w, ObservedSession o)
        {
            WriteFlag(w, o != null);
            if (o == null) return;
            WriteText(w, o.SessionId);
            w.Write(o.Occurrence);
        }

        private static ObservedSession ReadSession(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string id = ReadText(s, r);
            return new ObservedSession(id, r.ReadInt32());
        }

        // [Constraint] the observation is written as a bare integer, without enum admission here. Production frames
        //   use the current manifest encoding; ReadLifecycle bounds by its manifest encoding. Historical digest
        //   recomputation keeps its stored encoding. Neither this writer nor History promises unknown-value refusal.
        private static void WriteLifecycle(BinaryWriter w, LifecycleFact f, int version)
        {
            WriteFlag(w, f != null);
            if (f == null) return;
            WriteText(w, f.Identity);
            w.Write((int)f.Kind);
            w.Write((int)f.Boundary);
            w.Write((int)f.Observation);
            w.Write((int)f.Effect);
            w.Write((int)f.Delivery);
            WriteText(w, f.ParticipantId);
            WriteFlag(w, f.Participant != null);
            if (f.Participant != null)
            {
                w.Write(f.Participant.Pid);
                WriteMoment(w, f.Participant.StartTime);
                WriteText(w, f.Participant.Role);
            }
            WriteCommand(w, f.Command);
            WriteTime(w, f.Observed);
            WriteTime(w, f.Source);
            WriteTime(w, f.OwnClosureBegan);
            w.Write((int)f.ClosureScope);
            WriteSession(w, f.ClosureTarget);
            if (version >= 2) WriteSession(w, f.Session);
            WriteFlag(w, f.AuthorityEnd != null);
            if (f.AuthorityEnd != null)
            {
                w.Write(f.AuthorityEnd.OriginalEpoch);
                w.Write(f.AuthorityEnd.SupersedingEpoch);
            }
            w.Write(f.Revision);
        }

        private static ImmutableArray<LifecycleFact> ReadLifecycles(MemoryStream s, BinaryReader r, int manifestVersion)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<LifecycleFact>);
            LifecycleFact[] values = new LifecycleFact[count];
            for (int i = 0; i < count; i++) values[i] = ReadLifecycle(s, r, manifestVersion);
            return ImmutableArray.Create(values);
        }

        // [Constraint] a Version 1 fact has no Session in its bytes: it reads as null (unknown).
        private static LifecycleFact ReadLifecycle(MemoryStream s, BinaryReader r, int manifestVersion)
        {
            if (!ReadFlag(r)) return null;
            string identity = ReadText(s, r);
            LifecycleFactKind kind = (LifecycleFactKind)ReadEnum(r, (int)LifecycleFactKind.Participant);
            BoundaryKind boundary = (BoundaryKind)ReadEnum(r, (int)BoundaryKind.Encoder);
            BoundaryObservationKind observation = (BoundaryObservationKind)ReadEnum(r, manifestVersion >= 6 ? (int)BoundaryObservationKind.ProcessNotPresent : (int)BoundaryObservationKind.LiveAuthorityEnded);
            ObservedEffect effect = (ObservedEffect)ReadEnum(r, (int)ObservedEffect.Unknown);
            TerminalDeliveryStanding delivery = (TerminalDeliveryStanding)ReadEnum(r, (int)TerminalDeliveryStanding.Undeliverable);
            string participantId = ReadText(s, r);
            ParticipantIdentity participant = ReadParticipant(s, r);
            CommandReference command = ReadCommand(s, r);
            ObservationTime observed = ReadTime(s, r);
            ObservationTime source = ReadTime(s, r);
            ObservationTime began = ReadTime(s, r);
            OwnClosureScope scope = (OwnClosureScope)ReadEnum(r, (int)OwnClosureScope.Execution);
            ObservedSession target = ReadSession(s, r);
            ObservedSession session = manifestVersion >= 2 ? ReadSession(s, r) : null;
            LiveAuthorityEnd end = ReadAuthorityEnd(r);
            return new LifecycleFact(identity, kind, boundary, observation, effect, delivery, participantId, participant, command, observed, source, began, scope, target, session, end, r.ReadInt64());
        }

        private static ParticipantIdentity ReadParticipant(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            int pid = r.ReadInt32();
            DateTimeOffset start = ReadMoment(r);
            return new ParticipantIdentity(pid, start, ReadText(s, r));
        }

        private static LiveAuthorityEnd ReadAuthorityEnd(BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            long original = r.ReadInt64();
            return new LiveAuthorityEnd(original, r.ReadInt64());
        }

        private static void WriteProducer(BinaryWriter w, ProducerRef p)
        {
            WriteFlag(w, p != null);
            if (p == null) return;
            WriteText(w, p.ExecutionId);
            WriteText(w, p.ProducerId);
            w.Write((int)p.Source);
            w.Write(p.Generation);
        }

        private static ProducerRef ReadProducer(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string execution = ReadText(s, r);
            string id = ReadText(s, r);
            EvidenceSourceKind source = (EvidenceSourceKind)ReadEnum(r, (int)EvidenceSourceKind.FailureVideo);
            return new ProducerRef(execution, id, source, r.ReadInt64());
        }

        private static void WriteProducerSummary(BinaryWriter w, ProducerSummary p)
        {
            WriteFlag(w, p != null);
            if (p == null) return;
            WriteProducer(w, p.Producer);
            w.Write((int)p.Standing);
            WriteFlag(w, p.RetiredBy.HasValue);
            if (p.RetiredBy.HasValue) w.Write((int)p.RetiredBy.Value);
        }

        private static ProducerSummary ReadProducerSummary(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            ProducerRef producer = ReadProducer(s, r);
            ProducerStanding standing = (ProducerStanding)ReadEnum(r, (int)ProducerStanding.Retired);
            GrantPurpose? retiredBy = null;
            if (ReadFlag(r)) retiredBy = (GrantPurpose)ReadEnum(r, (int)GrantPurpose.Recovery);
            return new ProducerSummary(producer, standing, retiredBy);
        }

        private static void WriteReference(BinaryWriter w, EvidenceReference e)
        {
            WriteFlag(w, e != null);
            if (e == null) return;
            WriteText(w, e.ExecutionId);
            WriteText(w, e.ItemId);
            w.Write(e.InventoryRevision);
            WriteText(w, e.Generation);
            w.Write(e.Length);
            WriteText(w, e.Sha256);
        }

        private static EvidenceReference ReadReference(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string execution = ReadText(s, r);
            string item = ReadText(s, r);
            long revision = r.ReadInt64();
            string generation = ReadText(s, r);
            long length = r.ReadInt64();
            return new EvidenceReference(execution, item, revision, generation, length, ReadText(s, r));
        }

        private static void WriteOccurrence(BinaryWriter w, SourceOccurrence o)
        {
            WriteFlag(w, o != null);
            if (o == null) return;
            WriteText(w, o.OccurrenceId);
            WriteFlag(w, o.Session != null);
            if (o.Session != null) { WriteText(w, o.Session.SessionId); w.Write(o.Session.Occurrence); }
            WriteTime(w, o.Captured);
            WriteFlag(w, o.Held);
            WriteFlag(w, o.Binding != null);
            if (o.Binding != null) { w.Write(o.Binding.Length); WriteText(w, o.Binding.Sha256); }
        }

        private static SourceOccurrence ReadOccurrence(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string id = ReadText(s, r);
            ObservedSession session = null;
            if (ReadFlag(r)) { string sessionId = ReadText(s, r); session = new ObservedSession(sessionId, r.ReadInt32()); }
            ObservationTime captured = ReadTime(s, r);
            bool held = ReadFlag(r);
            ContentBinding binding = null;
            if (ReadFlag(r)) { long length = r.ReadInt64(); binding = new ContentBinding(length, ReadText(s, r)); }
            return new SourceOccurrence(id, session, captured, held, binding);
        }

        private static void WriteCommand(BinaryWriter w, CommandReference c)
        {
            WriteFlag(w, c != null);
            if (c == null) return;
            WriteText(w, c.ExecutionId);
            WriteText(w, c.AdmissionId);
            w.Write(c.Sequence);
        }

        private static CommandReference ReadCommand(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string execution = ReadText(s, r);
            string admission = ReadText(s, r);
            return new CommandReference(execution, admission, r.ReadInt64());
        }

        private static void WriteUse(BinaryWriter w, ItemUse u)
        {
            WriteFlag(w, u != null);
            if (u == null) return;
            w.Write((int)u.Role);
            w.Write((int)u.Requirement);
            WriteCommand(w, u.Command);
            WriteText(w, u.WindowId);
            WriteClass(w, u.TriggerClass);
        }

        private static ItemUse ReadUse(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            ItemRole role = (ItemRole)ReadEnum(r, (int)ItemRole.VideoOutput);
            EvidenceRequirement requirement = (EvidenceRequirement)ReadEnum(r, (int)EvidenceRequirement.Optional);
            CommandReference command = ReadCommand(s, r);
            string window = ReadText(s, r);
            return new ItemUse(role, requirement, command, window, ReadClass(r));
        }

        private static void WriteItem(BinaryWriter w, ItemSummary item)
        {
            WriteFlag(w, item != null);
            if (item == null) return;
            WriteReference(w, item.Item);
            WriteProducer(w, item.Producer);
            WriteOccurrence(w, item.Occurrence);
            WriteArrayFlag(w, item.Uses.IsDefault, item.Uses.IsDefault ? 0 : item.Uses.Length);
            if (!item.Uses.IsDefault) for (int i = 0; i < item.Uses.Length; i++) WriteUse(w, item.Uses[i]);
            WriteFlag(w, item.RetirementMarked);
            WriteFlag(w, item.DeletionEstablished);
        }

        private static ItemSummary ReadItem(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            EvidenceReference reference = ReadReference(s, r);
            ProducerRef producer = ReadProducer(s, r);
            SourceOccurrence occurrence = ReadOccurrence(s, r);
            ImmutableArray<ItemUse> uses = ReadUses(s, r);
            bool marked = ReadFlag(r);
            return new ItemSummary(reference, producer, occurrence, uses, marked, ReadFlag(r));
        }

        private static void WriteQualification(BinaryWriter w, ItemQualification q)
        {
            WriteFlag(w, q != null);
            if (q == null) return;
            WriteText(w, q.ItemId);
            w.Write((int)q.Kind);
            WriteText(w, q.RuleId);
        }

        private static ItemQualification ReadQualification(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string item = ReadText(s, r);
            CandidateKind kind = (CandidateKind)ReadEnum(r, (int)CandidateKind.Utf8Text);
            return new ItemQualification(item, kind, ReadText(s, r));
        }


        private static void WriteGaps(BinaryWriter w, ImmutableArray<EvidenceGap> gaps)
        {
            WriteArrayFlag(w, gaps.IsDefault, gaps.IsDefault ? 0 : gaps.Length);
            if (gaps.IsDefault) return;
            for (int i = 0; i < gaps.Length; i++) WriteGap(w, gaps[i]);
        }

        private static ImmutableArray<EvidenceGap> ReadGaps(MemoryStream s, BinaryReader r)
        {
            int count = ReadArrayCount(s, r);
            if (count < 0) return default(ImmutableArray<EvidenceGap>);
            EvidenceGap[] values = new EvidenceGap[count];
            for (int i = 0; i < count; i++) values[i] = ReadGap(s, r);
            return ImmutableArray.Create(values);
        }

        private static void WriteGap(BinaryWriter w, EvidenceGap g)
        {
            WriteFlag(w, g != null);
            if (g == null) return;
            WriteText(w, g.GapId);
            WriteFlag(w, g.Obligation != null);
            if (g.Obligation != null)
            {
                w.Write((int)g.Obligation.Source);
                w.Write((int)g.Obligation.Requirement);
                WriteClass(w, g.Obligation.TriggerClass);
            }
            w.Write((int)g.Requirement);
            w.Write((int)g.Kind);
            WriteText(w, g.Stage);
            WriteTime(w, g.From);
            WriteTime(w, g.To);
            WriteText(w, g.Diagnostics);
        }

        private static EvidenceGap ReadGap(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string id = ReadText(s, r);
            EvidenceObligation obligation = null;
            if (ReadFlag(r))
            {
                EvidenceSourceKind source = (EvidenceSourceKind)ReadEnum(r, (int)EvidenceSourceKind.FailureVideo);
                EvidenceRequirement obliged = (EvidenceRequirement)ReadEnum(r, (int)EvidenceRequirement.Optional);
                obligation = new EvidenceObligation(source, obliged, ReadClass(r));
            }
            EvidenceRequirement requirement = (EvidenceRequirement)ReadEnum(r, (int)EvidenceRequirement.Optional);
            GapKind kind = (GapKind)ReadEnum(r, (int)GapKind.ProducerLost);
            string stage = ReadText(s, r);
            ObservationTime from = ReadTime(s, r);
            ObservationTime to = ReadTime(s, r);
            return new EvidenceGap(id, obligation, requirement, kind, stage, from, to, ReadText(s, r));
        }

        private static void WriteCleanup(BinaryWriter w, CleanupDuty d)
        {
            WriteFlag(w, d != null);
            if (d == null) return;
            WriteText(w, d.DutyId);
            w.Write((int)d.Kind);
            WriteFlag(w, d.Job != null);
            if (d.Job != null)
            {
                WriteText(w, d.Job.ExecutionId);
                WriteText(w, d.Job.JobId);
                WriteText(w, d.Job.TriggerId);
                w.Write(d.Job.AcceptedRevision);
            }
            WriteText(w, d.Locator);
            WriteFlag(w, d.Done);
        }

        private static CleanupDuty ReadCleanup(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string id = ReadText(s, r);
            CleanupKind kind = (CleanupKind)ReadEnum(r, (int)CleanupKind.EncoderScratch);
            JobRef job = null;
            if (ReadFlag(r))
            {
                string execution = ReadText(s, r);
                string jobId = ReadText(s, r);
                string trigger = ReadText(s, r);
                job = new JobRef(execution, jobId, trigger, r.ReadInt64());
            }
            string locator = ReadText(s, r);
            return new CleanupDuty(id, kind, job, locator, ReadFlag(r));
        }


        private static void WriteBinding(BinaryWriter w, ExecutionBinding b)
        {
            WriteFlag(w, b != null);
            if (b == null) return;
            WriteFlag(w, b.Root != null);
            if (b.Root != null) WriteText(w, b.Root.Identity);
            WriteText(w, b.ExecutionId);
            WriteText(w, b.ActivationId);
        }

        private static ExecutionBinding ReadBinding(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            StorageRoot root = ReadFlag(r) ? new StorageRoot(ReadText(s, r)) : null;
            string execution = ReadText(s, r);
            return new ExecutionBinding(root, execution, ReadText(s, r));
        }

        private static void WriteTime(BinaryWriter w, ObservationTime t)
        {
            WriteFlag(w, t != null);
            if (t == null) return;
            WriteText(w, t.ClockDomain);
            WriteFlag(w, t.SourceKnown);
            w.Write(t.SourceTick);
            w.Write(t.ReceiptTick);
            w.Write((int)t.UtcDisposition);
            WriteMoment(w, t.UtcBefore);
            WriteMoment(w, t.UtcAfter);
            w.Write((int)t.Shape);
            w.Write(t.Precision.Ticks);
        }

        private static ObservationTime ReadTime(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string domain = ReadText(s, r);
            bool known = ReadFlag(r);
            long sourceTick = r.ReadInt64();
            long receiptTick = r.ReadInt64();
            Disposition utc = (Disposition)ReadEnum(r, (int)Disposition.Unavailable);
            DateTimeOffset before = ReadMoment(r);
            DateTimeOffset after = ReadMoment(r);
            TimeShape shape = (TimeShape)ReadEnum(r, (int)TimeShape.Interval);
            return new ObservationTime(domain, known, sourceTick, receiptTick, utc, before, after, shape, new TimeSpan(r.ReadInt64()));
        }

        private static void WriteSample(BinaryWriter w, MachineSample m)
        {
            WriteMeasured(w, m.CpuPercent);
            WriteMeasured(w, m.CpuBusyTime);
            WriteMeasured(w, m.CpuCapacityTime);
            WriteMeasured(w, m.MemoryInUseBytes);
            WriteMeasured(w, m.MemoryAvailableBytes);
            WriteMeasured(w, m.FreeDiskBytes);
            WriteArrayFlag(w, m.Own.IsDefault, m.Own.IsDefault ? 0 : m.Own.Length);
            if (!m.Own.IsDefault) for (int i = 0; i < m.Own.Length; i++) WriteOwn(w, m.Own[i]);
            WriteTime(w, m.Observed);
        }

        private static MachineSample ReadSample(MemoryStream s, BinaryReader r)
        {
            Measured<double> cpu = ReadMeasuredDouble(r);
            Measured<TimeSpan> busy = ReadMeasuredSpan(r);
            Measured<TimeSpan> capacity = ReadMeasuredSpan(r);
            Measured<long> inUse = ReadMeasuredLong(r);
            Measured<long> available = ReadMeasuredLong(r);
            Measured<long> freeDisk = ReadMeasuredLong(r);
            int count = ReadArrayCount(s, r);
            ImmutableArray<OwnProcessSample> own = default(ImmutableArray<OwnProcessSample>);
            if (count >= 0)
            {
                OwnProcessSample[] values = new OwnProcessSample[count];
                for (int i = 0; i < count; i++) values[i] = ReadOwn(s, r);
                own = ImmutableArray.Create(values);
            }
            return new MachineSample(cpu, busy, capacity, inUse, available, freeDisk, own, ReadTime(s, r));
        }

        private static void WriteOwn(BinaryWriter w, OwnProcessSample o)
        {
            WriteFlag(w, o != null);
            if (o == null) return;
            WriteFlag(w, o.Process != null);
            if (o.Process != null)
            {
                w.Write(o.Process.Pid);
                WriteMoment(w, o.Process.StartTime);
                WriteFlag(w, o.Process.Scope != null);
                if (o.Process.Scope != null)
                {
                    WriteText(w, o.Process.Scope.ScopeId);
                    w.Write((int)o.Process.Scope.Kind);
                }
            }
            WriteMeasured(w, o.CpuPercentOfMachine);
            WriteMeasured(w, o.ProcessorTime);
            WriteMeasured(w, o.PrivateBytes);
            WriteMeasured(w, o.IoReadBytes);
            WriteMeasured(w, o.IoWriteBytes);
        }

        private static OwnProcessSample ReadOwn(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            ProcessRef process = null;
            if (ReadFlag(r))
            {
                int pid = r.ReadInt32();
                DateTimeOffset start = ReadMoment(r);
                OwnedScope scope = null;
                if (ReadFlag(r))
                {
                    string id = ReadText(s, r);
                    scope = new OwnedScope(id, (OwnedScopeKind)ReadEnum(r, (int)OwnedScopeKind.SharedWorker));
                }
                process = new ProcessRef(pid, start, scope);
            }
            Measured<double> cpu = ReadMeasuredDouble(r);
            Measured<TimeSpan> time = ReadMeasuredSpan(r);
            Measured<long> privateBytes = ReadMeasuredLong(r);
            Measured<long> read = ReadMeasuredLong(r);
            return new OwnProcessSample(process, cpu, time, privateBytes, read, ReadMeasuredLong(r));
        }

        // [Constraint] a double keeps its exact IEEE 754 bits, NaN payloads and negative zero included.
        private static void WriteMeasured(BinaryWriter w, Measured<double> m)
        {
            w.Write((int)m.Disposition);
            w.Write(m.Value);
        }

        private static void WriteMeasured(BinaryWriter w, Measured<TimeSpan> m)
        {
            w.Write((int)m.Disposition);
            w.Write(m.Value.Ticks);
        }

        private static void WriteMeasured(BinaryWriter w, Measured<long> m)
        {
            w.Write((int)m.Disposition);
            w.Write(m.Value);
        }

        private static Measured<double> ReadMeasuredDouble(BinaryReader r)
        {
            Disposition disposition = (Disposition)ReadEnum(r, (int)Disposition.Unavailable);
            return new Measured<double>(disposition, r.ReadDouble());
        }

        private static Measured<TimeSpan> ReadMeasuredSpan(BinaryReader r)
        {
            Disposition disposition = (Disposition)ReadEnum(r, (int)Disposition.Unavailable);
            return new Measured<TimeSpan>(disposition, new TimeSpan(r.ReadInt64()));
        }

        private static Measured<long> ReadMeasuredLong(BinaryReader r)
        {
            Disposition disposition = (Disposition)ReadEnum(r, (int)Disposition.Unavailable);
            return new Measured<long>(disposition, r.ReadInt64());
        }

        private static void WriteMoment(BinaryWriter w, DateTimeOffset value)
        {
            w.Write(value.Ticks);
            w.Write(value.Offset.Ticks);
        }

        // [Constraint] a moment the platform cannot represent (ticks outside the calendar, an offset beyond 14 hours
        //   or not whole minutes, or a UTC instant out of range) is Corrupt, never clamped.
        private static DateTimeOffset ReadMoment(BinaryReader r)
        {
            long ticks = r.ReadInt64();
            long offset = r.ReadInt64();
            const long MaxOffset = 14 * TimeSpan.TicksPerHour;
            if (ticks < 0 || ticks > MaxCalendarTicks || offset < -MaxOffset || offset > MaxOffset || offset % TimeSpan.TicksPerMinute != 0) throw new ArgumentException("inventory bytes");
            long utc = ticks - offset;
            if (utc < 0 || utc > MaxCalendarTicks) throw new ArgumentException("inventory bytes");
            return new DateTimeOffset(ticks, new TimeSpan(offset));
        }

        private static void WriteClass(BinaryWriter w, TriggerClass? value)
        {
            WriteFlag(w, value.HasValue);
            if (value.HasValue) w.Write((int)value.Value);
        }

        private static TriggerClass? ReadClass(BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            return (TriggerClass)ReadEnum(r, (int)TriggerClass.EvidenceDegradation);
        }

        // [Constraint] `last` is the enum's current last member, so a member added to a persisted enum must be
        //   appended and its decoder bound moved with it, or good data reads Corrupt.
        private static int ReadEnum(BinaryReader r, int last)
        {
            int value = r.ReadInt32();
            if (value < 0 || value > last) throw new ArgumentException("inventory bytes");
            return value;
        }

        private static void WriteText(BinaryWriter w, string value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            w.Write(value.Length);
            for (int i = 0; i < value.Length; i++) w.Write((ushort)value[i]);
        }

        private static string ReadText(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            int length = r.ReadInt32();
            if (length < 0 || (long)length * 2 > s.Length - s.Position) throw new ArgumentException("inventory bytes");
            char[] units = new char[length];
            for (int i = 0; i < length; i++) units[i] = (char)r.ReadUInt16();
            return new string(units);
        }

        private static void WriteFlag(BinaryWriter w, bool value) { w.Write(value ? (byte)1 : (byte)0); }

        private static bool ReadFlag(BinaryReader r)
        {
            byte value = r.ReadByte();
            if (value > 1) throw new ArgumentException("inventory bytes");
            return value == 1;
        }

        private static void WriteArrayFlag(BinaryWriter w, bool missing, int count)
        {
            WriteFlag(w, !missing);
            if (!missing) w.Write(count);
        }

        // [Constraint] -1 for a missing array; otherwise a count every element of which needs at least its presence
        //   byte, so a count beyond the remaining bytes is Corrupt before any array is allocated.
        private static int ReadArrayCount(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return -1;
            int count = r.ReadInt32();
            if (count < 0 || count > s.Length - s.Position) throw new ArgumentException("inventory bytes");
            return count;
        }
    }
}
