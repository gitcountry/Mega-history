// ◆ Codec, digests and bounds of the inventory log, its revision frames and its published head; decides no outcome.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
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
    // [Constraint] owed: the job, handoff and seal sections; no commit produces them yet. Encoding one is owed, and
    //   an intact frame carrying one (a non-zero job count, the handoff or the seal flag) folds Incompatible: this
    //   build cannot read it, so it answers by status and never by an exception.
    internal static class InventoryFormat
    {
        internal const int Version = 1;
        internal const string GenesisDigest = "0000000000000000000000000000000000000000000000000000000000000000";
        // [Constraint] a mechanism value, not a product limit: the most bytes a head file may have.
        internal const int MaxHeadBytes = 8192;
        private const long FrameMagic = 0x4D52464E49564E45;
        private const long HeadMagic = 0x4441454849564E45;
        private const int DigestBytes = 32;
        private const int FrameHeaderBytes = 8 + 4 + 8 + DigestBytes + 4;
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
                writer.Write(body.Length);
                writer.Write(body);
                writer.Flush();
                content = stream.ToArray();
            }
            return Sealed(content);
        }

        // [Constraint] the bytes of a frame header, which carries the whole frame's length.
        internal const int FrameHeaderLength = FrameHeaderBytes;

        // [Constraint] the whole length of the frame whose header starts `header`, or -1 when the header is too short,
        //   has another magic or a negative body length; nothing else of the frame is checked here.
        internal static long FrameLength(byte[] header)
        {
            if (header == null || header.Length < FrameHeaderBytes || ReadInt64(header, 0) != FrameMagic) return -1;
            int body = ReadInt32(header, 20 + DigestBytes);
            return body < 0 ? -1 : (long)FrameHeaderBytes + body + DigestBytes;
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
                using (var stream = new MemoryStream(frame, FrameHeaderBytes, frame.Length - FrameHeaderBytes - DigestBytes, false))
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
        //   frame of another version, or carrying an owed section, is Incompatible, and of another binding Foreign.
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
                if (version != Version) return Broken(InventoryFrameStatus.Incompatible);
                if (frameRevision != revision + 1 || !string.Equals(linked, previous)) return Broken(InventoryFrameStatus.Corrupt);
                InventoryFold applied = ApplyBody(record, frameRevision, region, offset + FrameHeaderBytes, bodyLength, binding);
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
                    if (reader.ReadInt32() != Version) return new HeadDecoding(InventoryFrameStatus.Incompatible, null);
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

        internal static bool SameBinding(ExecutionBinding a, ExecutionBinding b)
        {
            if (a == null || b == null || a.Root == null || b.Root == null) return false;
            return string.Equals(a.Root.Identity, b.Root.Identity) && string.Equals(a.ExecutionId, b.ExecutionId) && string.Equals(a.ActivationId, b.ActivationId);
        }

        private static InventoryFold ApplyBody(InventoryRecord prior, long revision, byte[] region, int offset, int length, ExecutionBinding binding)
        {
            try
            {
                using (var stream = new MemoryStream(region, offset, length, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    ExecutionBinding stored = ReadBinding(stream, reader);
                    InventoryDelta delta = ReadDelta(stream, reader);
                    if (delta == null) return Broken(InventoryFrameStatus.Incompatible);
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
            WriteArrayFlag(w, d.Producers.IsDefault, d.Producers.IsDefault ? 0 : d.Producers.Length);
            if (!d.Producers.IsDefault) for (int i = 0; i < d.Producers.Length; i++) WriteProducerSummary(w, d.Producers[i]);
            WriteArrayFlag(w, d.Items.IsDefault, d.Items.IsDefault ? 0 : d.Items.Length);
            if (!d.Items.IsDefault) for (int i = 0; i < d.Items.Length; i++) WriteItem(w, d.Items[i]);
            WriteArrayFlag(w, d.Qualifications.IsDefault, d.Qualifications.IsDefault ? 0 : d.Qualifications.Length);
            if (!d.Qualifications.IsDefault) for (int i = 0; i < d.Qualifications.Length; i++) WriteQualification(w, d.Qualifications[i]);
            WriteGaps(w, d.Gaps);
            w.Write(d.Samples);
            WriteArrayFlag(w, d.Jobs.IsDefault, d.Jobs.IsDefault ? 0 : d.Jobs.Length);
            if (!d.Jobs.IsDefault && d.Jobs.Length > 0) WriteJobs(w, d.Jobs);
            WriteFlag(w, d.Handoff != null);
            if (d.Handoff != null) WriteHandoff(w, d.Handoff);
            WriteFlag(w, d.Seal != null);
            if (d.Seal != null) WriteSeal(w, d.Seal);
            WriteArrayFlag(w, d.Cleanup.IsDefault, d.Cleanup.IsDefault ? 0 : d.Cleanup.Length);
            if (!d.Cleanup.IsDefault) for (int i = 0; i < d.Cleanup.Length; i++) WriteCleanup(w, d.Cleanup[i]);
        }

        // [Constraint] null at the first owed section; malformed bytes throw for the caller's Corrupt.
        private static InventoryDelta ReadDelta(MemoryStream s, BinaryReader r)
        {
            ImmutableArray<ProducerSummary> producers = ReadProducerSummaries(s, r);
            ImmutableArray<ItemSummary> items = ReadItems(s, r);
            ImmutableArray<ItemQualification> qualifications = ReadQualifications(s, r);
            ImmutableArray<EvidenceGap> gaps = ReadGaps(s, r);
            int samples = r.ReadInt32();
            int count = ReadArrayCount(s, r);
            if (count > 0 || ReadFlag(r) || ReadFlag(r)) return null;
            ImmutableArray<JobSummary> jobs = count < 0 ? default(ImmutableArray<JobSummary>) : ImmutableArray<JobSummary>.Empty;
            ImmutableArray<CleanupDuty> cleanup = ReadCleanups(s, r);
            return new InventoryDelta(producers, items, qualifications, gaps, samples, jobs, null, null, cleanup);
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


        private static void WriteJobs(BinaryWriter w, ImmutableArray<JobSummary> jobs) { throw new NotImplementedException(); }
        private static void WriteHandoff(BinaryWriter w, Handoff handoff) { throw new NotImplementedException(); }
        private static void WriteSeal(BinaryWriter w, SourceManifest seal) { throw new NotImplementedException(); }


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
