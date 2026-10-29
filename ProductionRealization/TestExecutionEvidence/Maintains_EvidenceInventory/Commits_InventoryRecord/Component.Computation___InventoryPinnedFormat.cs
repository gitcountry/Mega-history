// ◆ Frame8 and manifest7 scalar grammar, preserving exact pins, original policy and nullable semantic use knowledge.
using System;
using System.IO;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static partial class InventoryFormat
    {
        private static void WriteWideFlag(BinaryWriter writer, bool missing, long count)
        { WriteFlag(writer, !missing); if (!missing) writer.Write(count); }
        private static void WriteUseAppend(BinaryWriter writer, InventoryUseAppend append)
        {
            if (append == null) throw new ArgumentException("missing use append", nameof(append));
            WriteReference(writer, append.Parent); writer.Write(append.Ordinal); WriteUse(writer, append.Use);
        }
        private static void WriteHandoffBasis(BinaryWriter writer, InventoryHandoffBasis basis)
        {
            WriteFlag(writer, basis != null);
            if (basis == null) return;
            Handoff handoff = basis.Handoff;
            InventoryHead before = basis.Before;
            if (handoff == null || before == null) throw new ArgumentException("missing handoff basis", nameof(basis));
            WriteText(writer, handoff.TerminalIdentity); writer.Write(handoff.FrozenJobCount);
            writer.Write(before.Revision); writer.Write(before.EndOffset); WriteText(writer, before.TailDigest);
            WriteFlag(writer, basis.TemporaryFramesRemoved); writer.Write(handoff.Revision); writer.Write(handoff.BoundEpoch);
        }
        private static ItemUseSummary ReadUseSummary(MemoryStream stream, BinaryReader reader)
        {
            if (!ReadFlag(reader)) return null;
            EvidenceReference item = ReadReference(stream, reader);
            ItemUseSetStanding standing = (ItemUseSetStanding)ReadEnum(reader, (int)ItemUseSetStanding.Unknown);
            long? count = ReadFlag(reader) ? reader.ReadInt64() : (long?)null;
            bool? still = ReadFlag(reader) ? ReadFlag(reader) : (bool?)null;
            bool? video = ReadFlag(reader) ? ReadFlag(reader) : (bool?)null;
            return new ItemUseSummary(item, standing, count, still, video);
        }
        private static ItemSummary ReadItemHeader(MemoryStream stream, BinaryReader reader)
        {
            if (!ReadFlag(reader)) return null;
            EvidenceReference item = ReadReference(stream, reader);
            ProducerRef producer = ReadProducer(stream, reader);
            SourceOccurrence occurrence = ReadOccurrence(stream, reader);
            ItemUseSummary summary = ReadUseSummary(stream, reader);
            bool marked = ReadFlag(reader);
            return new ItemSummary(item, producer, occurrence, summary, marked, ReadFlag(reader));
        }
        private static long ReadWideCount(MemoryStream stream, BinaryReader reader)
        {
            if (!ReadFlag(reader)) return -1;
            long count = reader.ReadInt64();
            if (count < 0) throw new ArgumentException("inventory bytes");
            return count;
        }
        private static InventoryParentPrefix ReadPinnedEntryPrefix(MemoryStream stream, BinaryReader reader)
        {
            if (!ReadFlag(reader)) return null;
            EvidenceReference item = ReadReference(stream, reader);
            ProducerRef producer = ReadProducer(stream, reader);
            SourceOccurrence occurrence = ReadOccurrence(stream, reader);
            ItemUseSummary summary = ReadUseSummary(stream, reader);
            long count = ReadWideCount(stream, reader);
            return new InventoryParentPrefix(item, producer, occurrence, count, summary);
        }
        private static InventoryUseAppend ReadUseAppend(MemoryStream stream, BinaryReader reader)
        {
            EvidenceReference parent = ReadReference(stream, reader);
            long ordinal = reader.ReadInt64();
            return new InventoryUseAppend(parent, ordinal, ReadUse(stream, reader));
        }
        private static InventoryHandoffBasis ReadHandoffBasis(MemoryStream stream, BinaryReader reader)
        {
            if (!ReadFlag(reader)) return null;
            string terminal = ReadText(stream, reader);
            int jobs = reader.ReadInt32();
            long revision = reader.ReadInt64(), end = reader.ReadInt64();
            string digest = ReadText(stream, reader);
            bool removed = ReadFlag(reader);
            var handoff = new Handoff(terminal, jobs, reader.ReadInt64(), reader.ReadInt64());
            return new InventoryHandoffBasis(handoff, new InventoryHead(revision, end, digest), removed);
        }
        private static SealedExecution ReadPinnedExecution(MemoryStream stream, BinaryReader reader)
        {
            if (!ReadFlag(reader)) return null;
            ExecutionBinding binding = ReadBinding(stream, reader);
            long revision = reader.ReadInt64(), end = reader.ReadInt64();
            string digest = ReadText(stream, reader);
            var pin = new ExecutionHistoryPin(binding, revision, end, digest);
            return new SealedExecution(pin, ReadExecutionSummary(stream, reader));
        }
        private static ExecutionSummary ReadExecutionSummary(MemoryStream stream, BinaryReader reader)
        {
            if (!ReadFlag(reader)) return null;
            ActivationSnapshot activation = ReadPinnedActivation(stream, reader);
            TerminalSnapshot terminal = ReadTerminal(stream, reader);
            CommandRecordingClosure closure = null;
            if (ReadFlag(reader)) closure = new CommandRecordingClosure(reader.ReadInt64(), ReadTime(stream, reader));
            long? commands = ReadFlag(reader) ? reader.ReadInt64() : (long?)null;
            long highWater = reader.ReadInt64(), lifecycle = reader.ReadInt64();
            ObservedEffect? cleanup = ReadFlag(reader) ? (ObservedEffect)ReadEnum(reader, (int)ObservedEffect.Unknown) : (ObservedEffect?)null;
            return new ExecutionSummary(activation, terminal, closure, commands, highWater, lifecycle, cleanup, ReadFlag(reader));
        }
        private static ActivationSnapshot ReadPinnedActivation(MemoryStream stream, BinaryReader reader)
        {
            if (!ReadFlag(reader)) return null;
            ExecutionBinding binding = ReadBinding(stream, reader);
            string invocation = ReadText(stream, reader);
            ExternalReferences external = ReadExternal(stream, reader);
            LifecycleSettings settings = null;
            if (ReadFlag(reader)) settings = new LifecycleSettings(new TimeSpan(reader.ReadInt64()), ReadFlag(reader),
                reader.ReadInt32(), ReadFlag(reader));
            FrozenPolicyResolution policy = ReadPolicy(stream, reader);
            DeadlineCoordinates deadline = null;
            if (ReadFlag(reader)) deadline = new DeadlineCoordinates(reader.ReadInt64(), ReadText(stream, reader), new TimeSpan(reader.ReadInt64()));
            var observed = ReadTime(stream, reader);
            long revision = reader.ReadInt64();
            string meaning = ReadText(stream, reader);
            return new ActivationSnapshot(binding, invocation, external, settings, policy, deadline, observed, revision, meaning, reader.ReadInt64());
        }
    }
}
