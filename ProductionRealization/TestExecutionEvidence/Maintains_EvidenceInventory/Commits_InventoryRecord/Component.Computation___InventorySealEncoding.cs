// ◆ Canonical manifest7 fragments and frame8 body sections; no source ledger is materialized by the codec.
using System;
using System.IO;
using System.Text;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static partial class InventoryFormat
    {
        internal static byte[] EncodeSealDeltaStart(ExecutionBinding binding, long retirementHeaders)
        {
            if (retirementHeaders < 0) throw new ArgumentException("negative item count", nameof(retirementHeaders));
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                WriteBinding(writer, binding); WriteWideFlag(writer, false, 0); WriteWideFlag(writer, false, retirementHeaders);
                writer.Flush(); return stream.ToArray();
            }
        }
        // [Constraint] the empty delta fields, in order: individual item uses, qualification identities, live retained
        //   gaps, accepted sample increment 0 (no series step follows), live job replacements, and no handoff basis
        //   (already bound at the original pin).
        internal static byte[] EncodeSealDeltaBeforeSource()
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                WriteWideFlag(writer, false, 0);
                WriteWideFlag(writer, false, 0);
                WriteWideFlag(writer, false, 0);
                writer.Write(0);
                WriteWideFlag(writer, false, 0);
                WriteFlag(writer, false);
                writer.Flush(); return stream.ToArray();
            }
        }
        internal static byte[] EncodeSealPrefix(string executionId, string digest, long revision)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                WriteFlag(writer, true); WriteText(writer, executionId); WriteText(writer, digest); writer.Write(revision);
                writer.Flush(); return stream.ToArray();
            }
        }
        // [Constraint] excludes the source's own digest and includes its final seal revision. All subsequent source
        //   fragments through pinned Execution are identical in the canonical hash and durable source body.
        internal static byte[] EncodeManifestPrefix(string executionId, long revision)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                writer.Write(ManifestVersion); WriteText(writer, executionId); writer.Write(revision);
                writer.Flush(); return stream.ToArray();
            }
        }
        internal static byte[] EncodeSourceCount(long? count)
        {
            if (count.HasValue && count.Value < 0) throw new ArgumentException("negative source count", nameof(count));
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                WriteWideFlag(writer, !count.HasValue, count ?? 0); writer.Flush(); return stream.ToArray();
            }
        }
        internal static byte[] EncodeSealItemHeader(ItemSummary item)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            { WriteItemHeader(writer, item); writer.Flush(); return stream.ToArray(); }
        }
        internal static byte[] EncodeEntryPrefix(ManifestEntry entry, long? originalUseSlots)
        {
            if (originalUseSlots.HasValue && originalUseSlots.Value < 0)
                throw new ArgumentException("negative use count", nameof(originalUseSlots));
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                WriteFlag(writer, entry != null);
                if (entry != null)
                {
                    WriteReference(writer, entry.Item); WriteProducer(writer, entry.Producer);
                    WriteOccurrence(writer, entry.Occurrence); WriteUseSummary(writer, entry.UseSummary);
                    WriteWideFlag(writer, !originalUseSlots.HasValue, originalUseSlots ?? 0);
                }
                writer.Flush(); return stream.ToArray();
            }
        }
        internal static byte[] EncodeEntryUse(long ordinal, ItemUse use)
        {
            if (ordinal < 0) throw new ArgumentException("negative use ordinal", nameof(ordinal));
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            { writer.Write(ordinal); WriteUse(writer, use); writer.Flush(); return stream.ToArray(); }
        }
        internal static byte[] EncodeEntryEnd(ManifestEntry entry)
        {
            if (entry == null) throw new ArgumentException("missing entry", nameof(entry));
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            { writer.Write((int)entry.Payload); WriteFlag(writer, entry.ReviewCopy); writer.Flush(); return stream.ToArray(); }
        }
        internal static byte[] EncodeSealedJob(SealedJob job)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            { WriteSealedJob(writer, job, ManifestVersion); writer.Flush(); return stream.ToArray(); }
        }
        internal static byte[] EncodeTrigger(TriggerFact trigger)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            { WriteTrigger(writer, trigger); writer.Flush(); return stream.ToArray(); }
        }
        internal static byte[] EncodeSourcePolicy(FrozenPolicyResolution policy, SampleSeriesReference series,
            Completeness completeness)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            { WritePolicy(writer, policy); WriteSeries(writer, series); writer.Write((int)completeness); writer.Flush(); return stream.ToArray(); }
        }
        internal static byte[] EncodeSourceGap(EvidenceGap gap)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            { WriteGap(writer, gap); writer.Flush(); return stream.ToArray(); }
        }
        internal static byte[] EncodePinnedExecution(SealedExecution execution)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            { WritePinnedExecution(writer, execution); writer.Flush(); return stream.ToArray(); }
        }
        internal static byte[] EncodeFrameHeader(long revision, string previous, long bodyLength)
        {
            if (revision < 1 || bodyLength < 0 || bodyLength > long.MaxValue - MaximumFrameHeaderLength - DigestBytes)
                throw new ArgumentException("frame bounds");
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                writer.Write(FrameMagic); writer.Write(Version); writer.Write(revision); WriteDigest(writer, previous);
                writer.Write(bodyLength); writer.Flush(); return stream.ToArray();
            }
        }
    }
}
