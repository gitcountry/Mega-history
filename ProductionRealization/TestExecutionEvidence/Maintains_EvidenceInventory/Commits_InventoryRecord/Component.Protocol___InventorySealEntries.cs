// ◆ One original accepted parent, complete use facts and full payload hash for the existing pure seal-entry rule.
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;

using System.Threading;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private Outcome SealEntry(InventorySealBasis basis, CancellationToken cancellation, long index, long otherHeld,
            out InventoryCensusRead read, out SealEntryDecision decision)
        {
            decision = null;
            Outcome outcome = SealRow(basis, cancellation, EvidenceReadSelection.ForItems(), index, otherHeld, out read);
            if (outcome != Outcome.Done) return outcome;
            InventoryLogRow row = read.Row;
            if (row == null || row.Item == null || row.UseFacts == null || !InventoryUseCensusRules.Consistent(row.UseFacts))
                return Outcome.Unavailable;
            CloseCensus(read.Ticket);
            ItemSummary item = row.Item;
            long held = SealPlus(otherHeld, read.HeldBytes);
            PayloadAssessment assessment = PayloadAssessment.Retired;
            if (!item.DeletionEstablished)
            {
                long remaining = _readLimits.MaxStateBytesPerRead - SealPlus(basis.HeldBytes, held);
                if (remaining <= 0) return Outcome.Unavailable;
                // An empty page at the accepted end still hashes/checks the complete same file. No accepted
                // payload bytes are materialized by the seal, including for a supported large payload.
                StoredPayloadPage payload = _store.ReadVerifiedPayload(basis.Binding, item.Item, item.Item.Length, 1,
                    remaining, _readLimits.MaxDecodedRowBytes, basis.Request.Cut, cancellation);
                outcome = Late(basis.Request.Cut, cancellation);
                if (outcome != Outcome.Done) return outcome;
                assessment = payload.Status == StoredPayloadPageStatus.Found ? PayloadAssessment.Present :
                    payload.Status == StoredPayloadPageStatus.Absent ? PayloadAssessment.ConfirmedAbsent :
                    payload.Status == StoredPayloadPageStatus.Mismatch ? PayloadAssessment.ConfirmedMismatch : PayloadAssessment.Unreadable;
            }
            InventoryUseCensus uses = row.UseFacts;
            bool? hasUse = uses.NextOrdinal != 0 ? true : uses.LegacyMissing ? (bool?)null : false;
            bool? allInput = uses.NonInput ? false : uses.UnknownMember || uses.LegacyMissing ? (bool?)null : uses.NextOrdinal != 0;
            bool? required = uses.AnyRequired ? true : uses.UnknownMember || uses.LegacyMissing ? (bool?)null : false;
            bool? nonterminal = false, completed = false;
            if (hasUse == true && allInput == true)
            {
                outcome = SealItemPins(basis, cancellation, item.Item, held, out nonterminal, out completed);
                if (outcome != Outcome.Done) return outcome;
            }
            decision = _obligations.SealEntry(new SealEntryView(WritePin(basis.Binding, basis.Inventory), item,
                new PayloadCheck(item.Item, assessment), true, required, hasUse, allInput, nonterminal, completed));
            return Late(basis.Request.Cut, cancellation);
        }

        private Outcome SealItemPins(InventorySealBasis basis, CancellationToken cancellation, EvidenceReference item, long held,
            out bool? nonterminal, out bool? completed)
        {
            nonterminal = null; completed = null;
            if (!basis.Inventory.Census.Jobs.HasValue) return Outcome.Unavailable;
            bool live = false, verified = false, contradiction = false;
            for (long i = 0; i < basis.Inventory.Census.Jobs.Value; i++)
            {
                InventoryCensusRead read;
                Outcome outcome = SealRow(basis, cancellation, EvidenceReadSelection.ForJobs(), i, held, out read);
                try
                {
                    if (outcome != Outcome.Done) return outcome;
                    JobSummary job = read.Row == null ? null : read.Row.Job;
                    if (job == null) return Outcome.Unavailable;
                    if (job.Windows.IsDefault) continue;
                    foreach (JobWindow window in job.Windows)
                    {
                        if (window == null || window.Frames.IsDefault) continue;
                        foreach (JobFrame frame in window.Frames)
                        {
                            if (frame == null || frame.Item == null || !string.Equals(frame.Item.ItemId, item.ItemId)) continue;
                            if (!InventoryCensusRules.SameItem(frame.Item, item)) { contradiction = true; continue; }
                            live |= job.Disposition == JobDisposition.Pending || job.Disposition == JobDisposition.Processing;
                            verified |= job.Disposition == JobDisposition.Completed && job.VerifiedOutput != null;
                        }
                    }
                }
                finally { CloseCensus(read.Ticket); }
            }
            nonterminal = live ? true : contradiction ? (bool?)null : false;
            completed = verified ? true : contradiction ? (bool?)null : false;
            return Late(basis.Request.Cut, cancellation);
        }

        private Outcome WriteSealEntry(InventorySealBasis basis, CancellationToken cancellation, InventoryCensusRead read, ManifestEntry entry,
            IInventorySealWrite writer)
        {
            InventoryUseCensus uses = read.Row.UseFacts;
            long? slots = uses.LedgerPresent ? uses.NextOrdinal : (long?)null;
            if (!SealEncodingFits(basis, read.HeldBytes, read.Row.RetainedBytes + 1024)) return Outcome.Unavailable;
            Outcome outcome = SealAppend(basis, cancellation, writer, InventoryFormat.EncodeEntryPrefix(entry, slots));
            if (outcome != Outcome.Done) return outcome;
            if (slots.HasValue)
                for (long i = 0; i < slots.Value; i++)
                {
                    InventoryCensusRead use;
                    outcome = SealRow(basis, cancellation, EvidenceReadSelection.ForItemUses(entry.Item), i, read.HeldBytes, out use);
                    try
                    {
                        if (outcome != Outcome.Done) return outcome;
                        if (use.Row == null || use.Row.Index != i || !InventoryCensusRules.SameItem(use.Row.Parent, entry.Item))
                            return Outcome.Unavailable;
                        if (!SealEncodingFits(basis, SealPlus(read.HeldBytes, use.HeldBytes), use.Row.RetainedBytes))
                            return Outcome.Unavailable;
                        outcome = SealAppend(basis, cancellation, writer, InventoryFormat.EncodeEntryUse(i, use.Row.Use));
                        if (outcome != Outcome.Done) return outcome;
                    }
                    finally { CloseCensus(use.Ticket); }
                }
            if (!SealEncodingFits(basis, read.HeldBytes, 256)) return Outcome.Unavailable;
            return SealAppend(basis, cancellation, writer, InventoryFormat.EncodeEntryEnd(entry));
        }
    }
}
