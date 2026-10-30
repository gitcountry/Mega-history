// ◆ Original retained/series/entry/assessed gap order and first identity winner, using bounded same-prefix rescans.
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private Outcome SealRawGap(InventorySealBasis basis, CancellationToken cancellation, EvidenceGap series,
            long ordinal, long held, out EvidenceGap gap, out long bytes, out bool end)
        {
            gap = null; bytes = 0; end = false;
            if (ordinal < basis.Inventory.Census.Gaps.Value)
            {
                InventoryCensusRead read;
                Outcome outcome = SealRow(basis, cancellation, EvidenceReadSelection.ForGaps(), ordinal, held, out read);
                try
                {
                    if (outcome != Outcome.Done) return outcome;
                    if (read.Row == null || read.Row.Gap == null) return Outcome.Unavailable;
                    gap = read.Row.Gap; bytes = read.Row.RetainedBytes; return Outcome.Done;
                }
                finally { CloseCensus(read.Ticket); }
            }
            ordinal -= basis.Inventory.Census.Gaps.Value;
            if (series != null)
            {
                if (ordinal == 0) { gap = series; bytes = SealPlus(512, InventoryDeltaMemory.Gap(gap)); return Outcome.Done; }
                ordinal--;
            }
            for (long i = 0; i < basis.Inventory.Census.Items.Value; i++)
            {
                InventoryCensusRead read; SealEntryDecision entry;
                Outcome outcome = SealEntry(basis, cancellation, i, held, out read, out entry);
                try
                {
                    if (outcome != Outcome.Done) return outcome;
                    if (entry == null || entry.Entry == null) return Outcome.Unavailable;
                    if (entry.DefectGap == null) continue;
                    if (ordinal == 0)
                    { gap = entry.DefectGap; bytes = SealPlus(512, InventoryDeltaMemory.Gap(gap)); return Outcome.Done; }
                    ordinal--;
                }
                finally { CloseCensus(read.Ticket); }
            }
            return SealAssessedGap(basis, cancellation, ordinal, held, out gap, out bytes, out end);
        }

        private Outcome FirstSealGap(InventorySealBasis basis, CancellationToken cancellation, EvidenceGap series,
            long ordinal, EvidenceGap gap, long held, out bool first)
        {
            first = true;
            for (long i = 0; i < ordinal; i++)
            {
                EvidenceGap earlier; long bytes; bool end;
                Outcome outcome = SealRawGap(basis, cancellation, series, i, held, out earlier, out bytes, out end);
                if (outcome != Outcome.Done) return outcome;
                if (end || earlier == null) return Outcome.Unavailable;
                if (string.Equals(earlier.GapId, gap.GapId)) { first = false; return Outcome.Done; }
            }
            return Outcome.Done;
        }

        private Outcome SealAssessedRequired(InventorySealBasis basis, CancellationToken cancellation,
            out bool required)
        {
            required = false;
            for (long i = 0; ; i++)
            {
                EvidenceGap gap; long bytes; bool end;
                Outcome outcome = SealAssessedGap(basis, cancellation, i, 0, out gap, out bytes, out end);
                if (outcome != Outcome.Done) return outcome;
                if (end) return Outcome.Done;
                if (gap == null) return Outcome.Unavailable;
                bool first = true;
                for (long earlierIndex = 0; earlierIndex < i; earlierIndex++)
                {
                    EvidenceGap earlier; long earlierBytes; bool earlierEnd;
                    outcome = SealAssessedGap(basis, cancellation, earlierIndex, bytes, out earlier, out earlierBytes, out earlierEnd);
                    if (outcome != Outcome.Done) return outcome;
                    if (earlierEnd || earlier == null) return Outcome.Unavailable;
                    if (string.Equals(earlier.GapId, gap.GapId)) { first = false; break; }
                }
                if (first && gap.Requirement == EvidenceRequirement.Required) required = true;
                if (i == long.MaxValue) return Outcome.Unavailable;
            }
        }

        private Outcome SealGapCount(InventorySealBasis basis, CancellationToken cancellation, EvidenceGap series,
            IInventorySealWrite writer, out long count)
        {
            count = 0;
            for (long i = 0; ; i++)
            {
                EvidenceGap gap; long bytes; bool end;
                Outcome outcome = SealRawGap(basis, cancellation, series, i, 0, out gap, out bytes, out end);
                if (outcome != Outcome.Done) return outcome;
                if (end) return Outcome.Done;
                if (gap == null) return Outcome.Unavailable;
                bool first;
                outcome = FirstSealGap(basis, cancellation, series, i, gap, bytes, out first);
                if (outcome != Outcome.Done) return outcome;
                if (first)
                {
                    if (count == long.MaxValue) return Outcome.Unavailable;
                    count++;
                    if (writer != null)
                    {
                        if (!SealEncodingFits(basis, bytes, SealPlus(512, InventoryDeltaMemory.Gap(gap)))) return Outcome.Unavailable;
                        outcome = SealAppend(basis, cancellation, writer, InventoryFormat.EncodeSourceGap(gap));
                        if (outcome != Outcome.Done) return outcome;
                    }
                }
                if (i == long.MaxValue) return Outcome.Unavailable;
            }
        }
    }
}
