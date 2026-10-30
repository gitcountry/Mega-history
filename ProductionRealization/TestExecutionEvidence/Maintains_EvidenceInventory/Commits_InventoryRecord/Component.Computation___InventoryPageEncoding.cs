// ◆ The lossless whole-row encoding counted by an inventory page budget, with no child ledger in a header.
using System.IO;
using System.Text;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static partial class InventoryFormat
    {
        // [Constraint] the caller first admits the row plus growing MemoryStream overlap; no encoded length is
        //   used as a decoded-graph bound. The stream never contains more than this one complete row.
        // [Constraint] `commandEncoding` is the authenticated source encoding from the native caller, never a selector
        //   supplied by a reader. Legacy encodings1/2 can carry their original Uncertain+Result tuple; encoding3 has
        //   no ReadSelection byte. Measuring that returned DTO retains its historical shape rather than a later
        //   canonical writer's shape; other command pages retain this page codec's current shape.
        internal static long PageRowBytes(InventoryLogRow row, int commandEncoding = 6)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                switch (row.Kind)
                {
                    case InventoryLogRowKind.Producer: WriteProducerSummary(writer, row.Producer); break;
                    case InventoryLogRowKind.Item:
                        WriteItemHeader(writer, row.Item); break;
                    case InventoryLogRowKind.Qualification: WriteQualification(writer, row.Qualification); break;
                    case InventoryLogRowKind.ItemUse:
                    case InventoryLogRowKind.EntryUse: WriteUse(writer, row.Use); break;
                    case InventoryLogRowKind.Gap:
                    case InventoryLogRowKind.SourceGap: WriteGap(writer, row.Gap); break;
                    case InventoryLogRowKind.Job: WriteJob(writer, row.Job); break;
                    case InventoryLogRowKind.Cleanup: WriteCleanup(writer, row.Cleanup); break;
                    case InventoryLogRowKind.Entry:
                        ManifestEntry entry = row.Entry;
                        WriteFlag(writer, entry != null);
                        if (entry != null)
                        {
                            WriteReference(writer, entry.Item); WriteProducer(writer, entry.Producer);
                            WriteOccurrence(writer, entry.Occurrence); WriteUseSummary(writer, entry.UseSummary);
                            writer.Write((int)entry.Payload); WriteFlag(writer, entry.ReviewCopy);
                        }
                        break;
                    case InventoryLogRowKind.SealedJob: WriteSealedJob(writer, row.SealedJob, 6); break;
                    case InventoryLogRowKind.Trigger: WriteTrigger(writer, row.Trigger); break;
                    case InventoryLogRowKind.Command: WriteCommandFact(writer, row.Command, commandEncoding < 4 ? commandEncoding : 6); break;
                    case InventoryLogRowKind.Lifecycle: WriteLifecycle(writer, row.Lifecycle, 6); break;
                }
                writer.Flush(); return stream.Length;
            }
        }

        private static void WriteItemHeader(BinaryWriter writer, ItemSummary item)
        {
            WriteFlag(writer, item != null);
            if (item == null) return;
            WriteReference(writer, item.Item); WriteProducer(writer, item.Producer);
            WriteOccurrence(writer, item.Occurrence); WriteUseSummary(writer, item.UseSummary);
            WriteFlag(writer, item.RetirementMarked); WriteFlag(writer, item.DeletionEstablished);
        }

        private static void WriteUseSummary(BinaryWriter writer, ItemUseSummary summary)
        {
            WriteFlag(writer, summary != null);
            if (summary == null) return;
            WriteReference(writer, summary.Item); writer.Write((int)summary.Standing);
            WriteFlag(writer, summary.Count.HasValue); if (summary.Count.HasValue) writer.Write(summary.Count.Value);
            WriteFlag(writer, summary.HasAdmittedStill.HasValue);
            if (summary.HasAdmittedStill.HasValue) WriteFlag(writer, summary.HasAdmittedStill.Value);
            WriteFlag(writer, summary.AllVideoInput.HasValue);
            if (summary.AllVideoInput.HasValue) WriteFlag(writer, summary.AllVideoInput.Value);
        }
    }
}
