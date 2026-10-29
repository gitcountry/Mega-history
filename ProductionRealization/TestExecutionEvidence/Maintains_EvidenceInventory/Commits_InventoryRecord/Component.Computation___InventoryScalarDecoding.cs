// ◆ Immutable allocation preflight and typed lossless decoding of the existing inventory scalar row grammars.
using System;
using System.IO;
using System.Text;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static partial class InventoryFormat
    {
        internal static InventoryScalarShape DescribeScalar(InventoryScalarKind kind, byte[] input, int offset,
            int availableBytes, long remainingBodyBytes, long maxDecodeBytes, int version)
        {
            if (input == null || offset < 0 || availableBytes < 0 || availableBytes > input.Length - offset ||
                remainingBodyBytes < availableBytes || maxDecodeBytes < 0 || version < 1 ||
                version > SealedSourceEncoding.PinnedInventoryFrame)
                return ScalarBroken();
            var measure = new InventoryRowMeasure(offset, availableBytes, remainingBodyBytes, maxDecodeBytes);
            InventoryDecodeState state = measure.Scalar(input, kind, version);
            return new InventoryScalarShape(state.Status, state.Good ? state.Position : state.Needed,
                state.Good ? state.Position : 0, state.Retained, state.Decode);
        }
        private static InventoryScalarShape ScalarBroken()
        { return new InventoryScalarShape(InventoryScalarStatus.Corrupt, 0, 0, 0, 0); }
        internal static InventoryScalarDecoding DecodeBindingScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.Binding, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    ExecutionBinding value = ReadBinding(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeCleanupScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.Cleanup, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    CleanupDuty value = ReadCleanup(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeCommandScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.CommandFact, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    CommandFact value = ReadCommandFact(stream, reader, ManifestEncodingOf(version));
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeEntryEndScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.EntryEnd, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    InventoryEntryEnd value = new InventoryEntryEnd((SealedPayload)ReadEnum(reader, (int)SealedPayload.Unavailable), ReadFlag(reader));
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeGapScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.Gap, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    EvidenceGap value = ReadGap(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeHandoffEndScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.HandoffEnd, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    InventoryHandoffEnd value = new InventoryHandoffEnd(reader.ReadInt64(), reader.ReadInt64());
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeHandoffPrefixScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.HandoffPrefix, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    InventoryHandoffPrefix value = ReadHandoffPrefix(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeItemEndScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.ItemEnd, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    InventoryItemEnd value = new InventoryItemEnd(ReadFlag(reader), ReadFlag(reader));
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeJobScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.Job, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    JobSummary value = ReadJob(stream, reader, version);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeLegacyExecutionHeaderScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.LegacyExecutionHeader, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    LegacySealedExecutionHeader value = ReadLegacyExecutionHeader(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeLifecycleScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.Lifecycle, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    LifecycleFact value = ReadLifecycle(stream, reader, ManifestEncodingOf(version));
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeParentPrefixScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.ItemPrefix, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    InventoryParentPrefix value = ReadParentPrefix(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodePolicyScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.Policy, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    FrozenPolicyResolution value = ReadPolicy(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeProducerScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.Producer, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    ProducerSummary value = ReadProducerSummary(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeQualificationScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.Qualification, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    ItemQualification value = ReadQualification(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeReferenceScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.Reference, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    EvidenceReference value = ReadReference(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeSealedJobScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.SealedJob, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    SealedJob value = ReadSealedJob(stream, reader, version, ManifestEncodingOf(version));
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeSealPrefixScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.SealPrefix, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    InventorySealPrefix value = ReadSealPrefix(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeSeriesScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.Series, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    SampleSeriesReference value = ReadSeries(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeSeriesStepScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.SeriesStep, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    SeriesStep value = new SeriesStep(reader.ReadInt64(), ReadDigest(reader));
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeTriggerScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.Trigger, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    TriggerFact value = ReadTrigger(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeUseScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.Use, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    ItemUse value = ReadUse(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeWorkPrefixScalar(byte[] bytes, int offset, int available, long remaining,
            long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.WorkPrefix, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    InventoryWorkPrefix value = ReadWorkPrefix(stream, reader);
                    if (stream.Position != stream.Length) return new InventoryScalarDecoding(ScalarBroken());
                    return new InventoryScalarDecoding(shape, value);
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        private static InventoryParentPrefix ReadParentPrefix(MemoryStream stream, BinaryReader reader)
        {
            if (!ReadFlag(reader)) return null;
            EvidenceReference item = ReadReference(stream, reader);
            ProducerRef producer = ReadProducer(stream, reader);
            SourceOccurrence occurrence = ReadOccurrence(stream, reader);
            int count = ReadFlag(reader) ? reader.ReadInt32() : -1;
            // [Constraint] preflight admits the count against the remaining body; this fragment has no child array.
            return new InventoryParentPrefix(item, producer, occurrence, count);
        }

        private static int PrefixCount(BinaryReader reader)
        { return ReadFlag(reader) ? reader.ReadInt32() : -1; }

        internal static ItemUseSummary LegacyUseSummary(EvidenceReference item, long count, bool unknownUse,
            bool admittedStill, bool knownNonInput)
        {
            if (count < 0) return new ItemUseSummary(item, ItemUseSetStanding.Missing, null, null, null);
            bool? hasStill = admittedStill ? true : unknownUse ? (bool?)null : false;
            bool? allInput = count == 0 || knownNonInput ? false : unknownUse ? (bool?)null : true;
            return new ItemUseSummary(item, ItemUseSetStanding.Present, count, hasStill, allInput);
        }
        private static InventoryHandoffPrefix ReadHandoffPrefix(MemoryStream stream, BinaryReader reader)
        {
            if (!ReadFlag(reader)) return null;
            string terminal = ReadText(stream, reader);
            int frozen = reader.ReadInt32();
            return new InventoryHandoffPrefix(terminal, frozen, PrefixCount(reader));
        }
        private static InventoryWorkPrefix ReadWorkPrefix(MemoryStream stream, BinaryReader reader)
        {
            if (!ReadFlag(reader)) return null;
            OwedWorkKind kind = (OwedWorkKind)ReadEnum(reader, (int)OwedWorkKind.Cleanup);
            JobRef job = ReadJobRef(stream, reader);
            return new InventoryWorkPrefix(kind, job, PrefixCount(reader));
        }
        private static InventorySealPrefix ReadSealPrefix(MemoryStream stream, BinaryReader reader)
        {
            if (!ReadFlag(reader)) return null;
            string execution = ReadText(stream, reader), digest = ReadText(stream, reader);
            return new InventorySealPrefix(execution, digest, reader.ReadInt64());
        }
        private static LegacySealedExecutionHeader ReadLegacyExecutionHeader(MemoryStream stream, BinaryReader reader)
        {
            if (!ReadFlag(reader)) return null;
            long revision = reader.ReadInt64();
            ExternalReferences external = ReadExternal(stream, reader);
            return new LegacySealedExecutionHeader(revision, external, ReadTerminal(stream, reader));
        }


        private sealed partial class InventoryRowMeasure
        {
            private enum Element { Frame, Gap, Window, JobReference, Obligation, Text, Cell, Detail, Diagnostic, Poll }
            internal InventoryDecodeState Scalar(byte[] input, InventoryScalarKind kind, int version)
            {
                var state = new InventoryDecodeState(InventoryScalarStatus.Valid, 0,
                    InventoryScalarDecoding.EnvelopeBytes, 1024, 0, 0);
                state = Charge(state, 0, 0);
                if (kind >= InventoryScalarKind.ItemHeader && version < SealedSourceEncoding.PinnedInventoryFrame)
                    return state.Failed(InventoryScalarStatus.Corrupt);
                switch (kind)
                {
                    case InventoryScalarKind.Binding: return Binding(input, state);
                    case InventoryScalarKind.Producer: return ProducerSummary(input, state);
                    case InventoryScalarKind.Use: return Use(input, state);
                    case InventoryScalarKind.Qualification: return Qualification(input, state);
                    case InventoryScalarKind.Gap: return Gap(input, state);
                    case InventoryScalarKind.Job: return Job(input, state, version);
                    case InventoryScalarKind.Cleanup: return Cleanup(input, state);
                    case InventoryScalarKind.ItemPrefix:
                    case InventoryScalarKind.EntryPrefix: return ParentPrefix(input, state);
                    case InventoryScalarKind.ItemEnd: return Flag(input, Flag(input, Charge(state, 48, 0)));
                    case InventoryScalarKind.EntryEnd: return Flag(input, Enum(input, Charge(state, 48, 0), (int)SealedPayload.Unavailable));
                    case InventoryScalarKind.HandoffPrefix: return HandoffPrefix(input, state);
                    case InventoryScalarKind.HandoffEnd: return Take(Charge(state, 64, 0), 16);
                    case InventoryScalarKind.WorkPrefix: return WorkPrefix(input, state);
                    case InventoryScalarKind.Reference: return Reference(input, state);
                    case InventoryScalarKind.SealPrefix: return SealPrefix(input, state);
                    case InventoryScalarKind.SealedJob: return SealedJob(input, state, version);
                    case InventoryScalarKind.Trigger: return Trigger(input, state);
                    case InventoryScalarKind.Policy: return Policy(input, state);
                    case InventoryScalarKind.Series: return Series(input, state);
                    case InventoryScalarKind.LegacyExecutionHeader: return LegacyExecution(input, state);
                    case InventoryScalarKind.SeriesStep: return Take(Charge(state, 224, 160), 40);
                    case InventoryScalarKind.CommandFact: return CommandFact(input, state, ManifestEncodingOf(version));
                    case InventoryScalarKind.Lifecycle: return Lifecycle(input, state, ManifestEncodingOf(version));
                    case InventoryScalarKind.ItemHeader: return ItemHeader(input, state);
                    case InventoryScalarKind.UseAppend: return UseAppend(input, state);
                    case InventoryScalarKind.HandoffBasis: return HandoffBasis(input, state);
                    case InventoryScalarKind.PinnedExecution: return PinnedExecution(input, state);
                    case InventoryScalarKind.PinnedEntryPrefix: return PinnedEntryPrefix(input, state);
                    default: return state.Failed(InventoryScalarStatus.Corrupt);
                }
            }
            private InventoryDecodeState Array(byte[] input, InventoryDecodeState state, Element element)
            {
                state = Flag(input, state);
                if (!state.Good || state.Value == 0) return state;
                state = Int32(input, state);
                if (!state.Good) return state;
                if (state.Value < 0 || state.Value > _remaining - state.Position) return state.Failed(InventoryScalarStatus.Corrupt);
                int count = (int)state.Value; long array = 32 + 8L * count;
                state = Charge(state, array, array);
                for (int i = 0; i < count && state.Good; i++)
                {
                    switch (element)
                    {
                        case Element.Frame: state = Frame(input, state); break;
                        case Element.Gap: state = Gap(input, state); break;
                        case Element.Window: state = Window(input, state); break;
                        case Element.JobReference: state = JobReference(input, state); break;
                        case Element.Obligation: state = Obligation(input, state); break;
                        case Element.Text: state = Text(input, state); break;
                        case Element.Cell: state = Cell(input, state); break;
                        case Element.Detail: state = Detail(input, state); break;
                        case Element.Diagnostic: state = Diagnostic(input, state); break;
                        case Element.Poll: state = Poll(input, state); break;
                    }
                }
                return state;
            }
            private InventoryDecodeState Binding(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Charge(state, 64, 0); state = Flag(input, state);
                if (state.Good && state.Value != 0) state = Text(input, Charge(state, 48, 0));
                return Text(input, Text(input, state));
            }
            private InventoryDecodeState Producer(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Text(input, Text(input, Charge(state, 64, 0)));
                return Take(Enum(input, state, (int)EvidenceSourceKind.FailureVideo), 8);
            }
            private InventoryDecodeState ProducerSummary(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Enum(input, Producer(input, Charge(state, 64, 0)), (int)ProducerStanding.Retired);
                state = Flag(input, state);
                return state.Good && state.Value != 0 ? Enum(input, state, (int)GrantPurpose.Recovery) : state;
            }
            private InventoryDecodeState Command(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return Take(Text(input, Text(input, Charge(state, 64, 0))), 8);
            }
            private InventoryDecodeState Class(byte[] input, InventoryDecodeState state)
            { state = Flag(input, state); return state.Good && state.Value != 0 ? Enum(input, state, (int)TriggerClass.EvidenceDegradation) : state; }
            private InventoryDecodeState Use(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Enum(input, Charge(state, 80, 0), (int)ItemRole.VideoOutput);
                state = Enum(input, state, (int)EvidenceRequirement.Optional);
                return Class(input, Text(input, Command(input, state)));
            }
            private InventoryDecodeState Qualification(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return Text(input, Enum(input, Text(input, Charge(state, 64, 0)), (int)CandidateKind.Utf8Text));
            }
            private InventoryDecodeState Obligation(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Enum(input, Charge(state, 64, 0), (int)EvidenceSourceKind.FailureVideo);
                return Class(input, Enum(input, state, (int)EvidenceRequirement.Optional));
            }
            private InventoryDecodeState Gap(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Obligation(input, Text(input, Charge(state, 112, 0)));
                state = Enum(input, state, (int)EvidenceRequirement.Optional); state = Enum(input, state, (int)GapKind.ProducerLost);
                return Text(input, Time(input, Time(input, Text(input, state))));
            }
            private InventoryDecodeState JobReference(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return Take(Text(input, Text(input, Text(input, Charge(state, 80, 0)))), 8);
            }
            private InventoryDecodeState Cleanup(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Enum(input, Text(input, Charge(state, 80, 0)), (int)CleanupKind.EncoderScratch);
                return Flag(input, Text(input, JobReference(input, state)));
            }
            private InventoryDecodeState Reference(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Take(Text(input, Text(input, Charge(state, 96, 0))), 8);
                return Text(input, Take(Text(input, state), 8));
            }
            private InventoryDecodeState PrefixCount(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Int32(input, state);
                return state.Good && (state.Value < 0 || state.Value > _remaining - state.Position)
                    ? state.Failed(InventoryScalarStatus.Corrupt) : state;
            }
            private InventoryDecodeState ParentPrefix(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return PrefixCount(input, Occurrence(input, Producer(input, Reference(input, Charge(state, 96, 0)))));
            }
            private InventoryDecodeState HandoffPrefix(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return PrefixCount(input, Take(Text(input, Charge(state, 80, 0)), 4));
            }
            private InventoryDecodeState WorkPrefix(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return PrefixCount(input, JobReference(input, Enum(input, Charge(state, 80, 0), (int)OwedWorkKind.Cleanup)));
            }
            private InventoryDecodeState SealPrefix(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return Take(Text(input, Text(input, Charge(state, 80, 0))), 8);
            }
            private InventoryDecodeState Session(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return Take(Text(input, Charge(state, 64, 0)), 4);
            }
            private InventoryDecodeState Occurrence(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Session(input, Text(input, Charge(state, 96, 0)));
                state = Flag(input, Time(input, state)); state = Flag(input, state);
                return state.Good && state.Value != 0 ? Text(input, Take(Charge(state, 64, 0), 8)) : state;
            }
            private InventoryDecodeState Failure(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return Time(input, Take(Text(input, Charge(state, 64, 0)), 4));
            }
            private InventoryDecodeState Frame(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return Occurrence(input, Reference(input, Charge(state, 64, 0)));
            }
            private InventoryDecodeState Window(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Flag(input, Time(input, Time(input, Text(input, Charge(state, 96, 0)))));
                return Array(input, Array(input, state, Element.Frame), Element.Gap);
            }
            private InventoryDecodeState Attempt(byte[] input, InventoryDecodeState state, int version)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Moment(input, Take(Text(input, Take(Charge(state, 112, 0), 4)), 4));
                return Time(input, Enum(input, Time(input, state), version >= 4 ? (int)AttemptState.Deferred : (int)AttemptState.FoundUnclosed));
            }
            private InventoryDecodeState Attempts(byte[] input, InventoryDecodeState state, int version)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return Attempt(input, Attempt(input, Take(Charge(state, 80, 0), 12), version), version);
            }
            private InventoryDecodeState Specification(byte[] input, InventoryDecodeState state)
            { state = Flag(input, state); return state.Good && state.Value != 0 ? Take(Charge(state, 80, 0), 40) : state; }
            private InventoryDecodeState Job(byte[] input, InventoryDecodeState state, int version)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Producer(input, JobReference(input, Charge(state, 160, 0)));
                state = Enum(input, state, (int)TriggerClass.EvidenceDegradation); state = Enum(input, state, (int)JobDisposition.Irrecoverable);
                state = Enum(input, state, (int)PendingReason.Paused); state = Failure(input, Reference(input, state));
                return Attempts(input, Specification(input, Array(input, state, Element.Window)), version);
            }
            private InventoryDecodeState SealedJob(byte[] input, InventoryDecodeState state, int version)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Producer(input, JobReference(input, Charge(state, 144, 0)));
                state = Enum(input, state, (int)TriggerClass.EvidenceDegradation); state = Enum(input, state, (int)JobDisposition.Irrecoverable);
                state = Array(input, Failure(input, Reference(input, state)), Element.Window);
                return ManifestEncodingOf(version) >= 5 ? Attempts(input, state, version) : state;
            }
            private InventoryDecodeState Trigger(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Enum(input, Text(input, Charge(state, 160, 0)), (int)TriggerClass.EvidenceDegradation);
                state = Flag(input, state);
                if (state.Good && state.Value != 0) state = Text(input, Enum(input, Charge(state, 64, 0), (int)TriggerSourceKind.VideoJob));
                state = Flag(input, Time(input, Command(input, state)));
                if (state.Good && state.Value != 0) state = Enum(input, state, (int)ContinuationKind.Stop);
                state = Flag(input, Flag(input, state));
                if (state.Good && state.Value != 0) state = Enum(input, state, (int)EvidenceRequirement.Optional);
                return Text(input, Text(input, Array(input, state, Element.JobReference)));
            }
            private InventoryDecodeState Policy(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Enum(input, Charge(state, 80, 0), (int)FrozenPolicyKind.Unavailable);
                state = Enum(input, Text(input, state), (int)InvalidSettingsReason.OldFormat);
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Array(input, Text(input, Charge(state, 96, 0)), Element.Obligation);
                state = Flag(input, state);
                if (state.Good && state.Value != 0) state = Take(Charge(state, 160, 0), 84);
                state = Specification(input, state); state = Flag(input, state);
                return state.Good && state.Value != 0 ? Take(Text(input, Take(Charge(state, 80, 0), 16)), 8) : state;
            }
            private InventoryDecodeState Series(byte[] input, InventoryDecodeState state)
            { state = Flag(input, state); return state.Good && state.Value != 0 ? Take(Text(input, Take(Charge(state, 64, 0), 8)), 8) : state; }
            private InventoryDecodeState Terminal(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Enum(input, Text(input, Charge(state, 112, 0)), (int)TerminalOutcome.Interrupted);
                state = Flag(input, Time(input, Take(state, 16)));
                return state.Good && state.Value != 0 ? Text(input, Enum(input, Charge(state, 64, 0), (int)BasisKind.Lifecycle)) : state;
            }
            private InventoryDecodeState LegacyExecution(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Flag(input, Take(Charge(state, 80, 0), 8));
                if (state.Good && state.Value != 0) state = Text(input, Text(input, Text(input, Charge(state, 64, 0))));
                return Terminal(input, state);
            }
            private InventoryDecodeState Meaning(byte[] input, InventoryDecodeState state, int version)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Enum(input, Take(Text(input, Charge(state, 192, 0)), 4), (int)CommandIntent.WaitCondition);
                for (int i = 0; i < 5; i++) state = Text(input, state);
                state = Text(input, Enum(input, state, (int)WaitIntent.Verification));
                state = Text(input, Take(Text(input, Array(input, state, Element.Text)), 8));
                if (version >= 4)
                {
                    state = Flag(input, state);
                    if (state.Good && state.Value != 0)
                        state = Array(input, Text(input, Text(input, Enum(input, Charge(state, 96, 0), (int)BrowserReadKind.TableRow))), Element.Text);
                }
                return state;
            }
            private InventoryDecodeState Admission(byte[] input, InventoryDecodeState state, int version)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return Take(Time(input, Enum(input, Meaning(input, Command(input, Charge(state, 96, 0)), version), (int)EffectiveClassification.Neutral)), 8);
            }
            private InventoryDecodeState Issuance(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return Take(Text(input, Enum(input, Text(input, Charge(state, 80, 0)), (int)EffectReason.ProvenIdempotent)), 8);
            }
            private InventoryDecodeState Cell(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Enum(input, Text(input, Text(input, Take(Charge(state, 112, 0), 4))), 2);
                return Flag(input, Text(input, Text(input, state)));
            }
            private InventoryDecodeState Detail(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Enum(input, Text(input, Text(input, Text(input, Charge(state, 112, 0)))), 2);
                return Array(input, Time(input, state), Element.Cell);
            }
            private InventoryDecodeState Diagnostic(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return Time(input, Take(Text(input, Text(input, Charge(state, 80, 0))), 4));
            }
            private InventoryDecodeState Poll(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return Time(input, Flag(input, Take(Charge(state, 64, 0), 4)));
            }
            private InventoryDecodeState Observations(byte[] input, InventoryDecodeState state, int version)
            {
                state = Array(input, Array(input, Text(input, Flag(input, Flag(input, Charge(state, 160, 0)))), Element.Detail), Element.Diagnostic);
                state = Array(input, Enum(input, state, (int)DiagnosticsCollection.NotCollected), Element.Poll);
                state = Time(input, Session(input, state));
                if (version < 3) state = Take(state, 8);
                else { state = Flag(input, state); if (state.Good && state.Value != 0) state = Take(state, 8); }
                return Time(input, state);
            }
            private InventoryDecodeState Result(byte[] input, InventoryDecodeState state, int version)
            { return Observations(input, Enum(input, Charge(state, 64, 0), (int)ObjectiveResultKind.Unobservable), version); }
            private InventoryDecodeState CommandFact(byte[] input, InventoryDecodeState state, int version)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Enum(input, Admission(input, Charge(state, 144, 0), version), (int)CommandStage.Uncertain);
                CommandStage stage = (CommandStage)state.Value;
                state = Flag(input, Issuance(input, state)); bool result = state.Good && state.Value != 0;
                if (result) state = Result(input, state, version);
                state = Enum(input, state, (int)UncertaintyKind.ProviderLost);
                bool observations = false;
                if (version >= 3) { state = Flag(input, state); observations = state.Good && state.Value != 0; }
                if (observations) state = Observations(input, state, version);
                if (state.Good && version >= 3 && !CanonicalShape(stage, result, observations)) return state.Failed(InventoryScalarStatus.Corrupt);
                return Take(Enum(input, state, (int)ContinuationKind.Stop), 12);
            }
            private InventoryDecodeState Lifecycle(byte[] input, InventoryDecodeState state, int version)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Enum(input, Text(input, Charge(state, 256, 0)), (int)LifecycleFactKind.Participant);
                state = Enum(input, state, (int)BoundaryKind.Encoder);
                state = Enum(input, state, version >= 6 ? (int)BoundaryObservationKind.ProcessNotPresent : (int)BoundaryObservationKind.LiveAuthorityEnded);
                state = Text(input, Enum(input, Enum(input, state, (int)ObservedEffect.Unknown), (int)TerminalDeliveryStanding.Undeliverable));
                state = Flag(input, state);
                if (state.Good && state.Value != 0) state = Text(input, Moment(input, Take(Charge(state, 80, 0), 4)));
                state = Time(input, Time(input, Time(input, Command(input, state))));
                state = Session(input, Enum(input, state, (int)OwnClosureScope.Execution));
                if (version >= 2) state = Session(input, state);
                state = Flag(input, state);
                if (state.Good && state.Value != 0) state = Take(Charge(state, 64, 0), 16);
                return Take(state, 8);
            }
        }
    }
}
