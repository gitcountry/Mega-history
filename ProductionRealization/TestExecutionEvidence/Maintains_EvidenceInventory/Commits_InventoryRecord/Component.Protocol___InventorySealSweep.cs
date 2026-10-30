// ◆ Best-effort original seal cleanup: only qualified unnamed generations, with bounded ordinal directory rescans.
using System.Threading;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private Outcome SealSweep(InventorySealBasis basis, CancellationToken cancellation)
        {
            string after = null;
            while (true)
            {
                Outcome outcome = Late(basis.Request.Cut, cancellation);
                if (outcome != Outcome.Done) return outcome;
                long held = 1024 + InventoryReadMemoryCharge.Text(after);
                if (!SealFits(basis, held)) return Outcome.Done;
                StoredWrites listed = _store.ListWrites(basis.Binding, after,
                    _readLimits.MaxStateBytesPerRead - basis.HeldBytes - held, basis.Request.Cut, cancellation);
                if (listed == null || listed.Status != StoredPayloadStatus.Read || listed.WriteIdentities.IsDefault ||
                    listed.WriteIdentities.Length == 0) return Late(basis.Request.Cut, cancellation);
                if (listed.WriteIdentities.Length != 1 || listed.WriteIdentities[0] == null ||
                    !InventoryWriteKeys.After(listed.WriteIdentities[0], after)) return Outcome.Done;
                after = listed.WriteIdentities[0];
                held = SealPlus(held, 1024 + InventoryReadMemoryCharge.Text(after));
                bool named = false;
                for (long i = 0; i < basis.Inventory.Census.Items.Value; i++)
                {
                    InventoryCensusRead read;
                    outcome = SealRow(basis, cancellation, EvidenceReadSelection.ForItems(), i, held, out read);
                    try
                    {
                        if (outcome != Outcome.Done) return Late(basis.Request.Cut, cancellation);
                        if (read.Row == null || read.Row.Item == null || read.Row.Item.Item == null) return Outcome.Done;
                        if (string.Equals(read.Row.Item.Item.Generation, after)) { named = true; break; }
                    }
                    finally { CloseCensus(read.Ticket); }
                }
                if (!named)
                {
                    // [Constraint] runs only after real readiness: handoff bound, every producer retired and every job
                    //   terminal. Each removal still admits the original grant/tail; see the InventoryCommitter
                    //   Cleanup duties Lifetime for why no item can be added and what a failed removal leaves.
                    outcome = Late(basis.Request.Cut, cancellation);
                    if (outcome != Outcome.Done) return outcome;
                    _store.RemoveUnreferenced(basis.Request.Grant, basis.Binding, after, basis.Request.Cut, cancellation);
                }
            }
        }
    }
}
