// ◆ Requested window/frame and cleanup facts at one complete original inventory pin, without parent use copies.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private Outcome ProjectJobFrames(ExecutionBinding binding, InventoryCensusRead master,
            ImmutableArray<JobWindow> windows, MonotonicCut cut, CancellationToken cancellation,
            out ImmutableArray<ItemSummary> items, out ImmutableArray<JobFrameUseFacts> uses, out long held, long otherHeld = 0)
        {
            items = Items(); uses = ImmutableArray<JobFrameUseFacts>.Empty;
            held = InventoryDeltaMemory.Windows(windows);
            if (otherHeld < 0 || otherHeld > long.MaxValue - held) return Outcome.Unavailable;
            held += otherHeld;
            long slots = 0;
            if (!windows.IsDefault)
                foreach (JobWindow window in windows)
                    if (window != null && !window.Frames.IsDefault)
                    {
                        if (window.Frames.Length > int.MaxValue - slots) return Outcome.Unavailable;
                        slots += window.Frames.Length;
                    }
            // [Constraint] three item reference extents (scratch/exact/immutable), two fact extents and fact carriers.
            if (held > long.MaxValue - 2048 - slots * 128) return Outcome.Unavailable;
            held += 2048 + slots * 128;
            if (!ProjectionFits(master, held)) return Outcome.Unavailable;
            var selected = new ItemSummary[(int)slots];
            var facts = new JobFrameUseFacts[(int)slots];
            int count = 0, at = 0;
            InventoryReadPin pin = WritePin(binding, master);
            if (!windows.IsDefault)
                foreach (JobWindow window in windows)
                {
                    if (window == null || window.Frames.IsDefault) continue;
                    foreach (JobFrame frame in window.Frames)
                    {
                        if (frame == null || frame.Item == null) { at++; continue; }
                        var requested = new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Required, null, window.WindowId, null);
                        InventoryCensusRead read = WriteKeyCensus(binding, pin,
                            new InventoryWriteKey(InventoryLogRowKind.Item, frame.Item.ItemId, null, requested), cut, cancellation);
                        try
                        {
                            Outcome outcome = WriteReadOutcome(read.Status);
                            if (outcome != Outcome.Done) return outcome;
                            InventoryLogRow row = read.Row;
                            if (row == null)
                            {
                                if (!master.Census.Items.HasValue) return Outcome.Unavailable;
                                at++; continue;
                            }
                            if (row.RetainedBytes > _readLimits.MaxStateBytesPerRead - held) return Outcome.Unavailable;
                            held += row.RetainedBytes;
                            if (!ProjectionFits(master, held)) return Outcome.Unavailable;
                            InventoryUseCensus census = row.UseFacts;
                            if (census == null || !InventoryUseCensusRules.Consistent(census) || census.UnknownMember)
                                return Outcome.Unavailable;
                            selected[count++] = row.Item;
                            facts[at++] = new JobFrameUseFacts(row.Item.Item, window.WindowId, census.FirstVideoWindowUse);
                        }
                        finally { CloseCensus(read.Ticket); }
                    }
                }
            var exact = new ItemSummary[count];
            for (int i = 0; i < count; i++) exact[i] = selected[i];
            items = ImmutableArray.Create(exact); uses = ImmutableArray.Create(facts);
            return Late(cut, cancellation);
        }

        private Outcome JobMissingGaps(ExecutionBinding binding, InventoryCensusRead master,
            ImmutableArray<JobWindow> windows, MonotonicCut cut, CancellationToken cancellation,
            out ImmutableArray<EvidenceGap> gaps, out long held, long otherHeld = 0)
        {
            gaps = Gaps(); held = otherHeld;
            long count = 0;
            if (!windows.IsDefault)
                foreach (JobWindow window in windows)
                    if (window != null && !window.Missing.IsDefault)
                    {
                        if (window.Missing.Length > int.MaxValue - count) return Outcome.Unavailable;
                        count += window.Missing.Length;
                    }
            if (held < 0 || held > long.MaxValue - 1024 - 3 * (32 + 8 * count)) return Outcome.Unavailable;
            held += 1024 + 3 * (32 + 8 * count);
            if (!ProjectionFits(master, held)) return Outcome.Unavailable;
            var requested = new EvidenceGap[(int)count];
            int at = 0;
            if (!windows.IsDefault)
                foreach (JobWindow window in windows)
                    if (window != null && !window.Missing.IsDefault)
                        foreach (EvidenceGap gap in window.Missing) requested[at++] = gap;
            return RequestedGaps(binding, master, ImmutableArray.Create(requested), cut, cancellation, out gaps, out held,
                otherHeld + 1024 + (32 + 8 * count));
        }

        private Outcome JobNextItem(ExecutionBinding binding, InventoryCensusRead master, MonotonicCut cut,
            CancellationToken cancellation, out bool? exists)
        {
            exists = null;
            string next = InventoryWriteKeys.NextItemId(master.Census.Items);
            if (next == null) return master.Census.Items.HasValue ? Outcome.Done : Outcome.Unavailable;
            InventoryReadPin pin = WritePin(binding, master);
            InventoryCensusRead item = WriteKeyCensus(binding, pin,
                new InventoryWriteKey(InventoryLogRowKind.Item, next), cut, cancellation);
            try
            {
                Outcome outcome = WriteReadOutcome(item.Status);
                if (outcome != Outcome.Done) return outcome;
                exists = item.Row != null;
            }
            finally { CloseCensus(item.Ticket); }
            if (exists == true) return Outcome.Done;
            InventoryCensusRead qualification = WriteKeyCensus(binding, pin,
                new InventoryWriteKey(InventoryLogRowKind.Qualification, next), cut, cancellation);
            try
            {
                Outcome outcome = WriteReadOutcome(qualification.Status);
                if (outcome != Outcome.Done) return outcome;
                return qualification.Row == null ? Outcome.Done : Outcome.Unavailable;
            }
            finally { CloseCensus(qualification.Ticket); }
        }
    }
}
