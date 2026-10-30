// ◆ Same-prefix source rows and original ER facts for a streamed seal; every temporary read has a finite hold.
using Mega.TestExecution.Maintains_ExecutionRecord;

using System.Threading;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private Outcome SealRow(InventorySealBasis basis, CancellationToken cancellation, EvidenceReadSelection selection, long index,
            long otherHeld, out InventoryCensusRead read)
        {
            read = WriteCensus(basis.Binding, WritePin(basis.Binding, basis.Inventory), selection, index, null,
                basis.Request.Cut, cancellation);
            Outcome outcome = WriteReadOutcome(read.Status);
            if (outcome != Outcome.Done) return outcome;
            return SealFits(basis, SealPlus(otherHeld, read.HeldBytes)) ? Outcome.Done : Outcome.Unavailable;
        }

        private bool SealFits(InventorySealBasis basis, long extra)
        { return extra >= 0 && basis.HeldBytes <= _readLimits.MaxStateBytesPerRead &&
            extra <= _readLimits.MaxStateBytesPerRead - basis.HeldBytes; }

        private static long SealPlus(long a, long b)
        { return a < 0 || b < 0 || a > long.MaxValue - b ? long.MaxValue : a + b; }

        // [Constraint] admit codec old/new stream and ToArray overlap BEFORE encoding. Each fragment is one
        //   bounded row/header; the staged source remains on disk. Six graph extents use the raw-UTF16
        //   ordinary-codec bound, with fixed stream/closure carriers included, never a whole-manifest estimate.
        private bool SealEncodingFits(InventorySealBasis basis, long held, long graph)
        {
            long peak = graph > (long.MaxValue - 8192) / 6 ? long.MaxValue : 8192 + 6 * graph;
            return SealFits(basis, SealPlus(held, peak));
        }

        // [Constraint] the caller has admitted the exact row's encoding peak before creating this fragment.
        private Outcome SealAppend(InventorySealBasis basis, CancellationToken cancellation,
            IInventorySealWrite writer, byte[] fragment)
        {
            Outcome outcome = Late(basis.Request.Cut, cancellation);
            if (outcome != Outcome.Done) return outcome;
            InventoryCommitStatus status = writer.Append(fragment);
            outcome = Late(basis.Request.Cut, cancellation);
            return outcome != Outcome.Done ? outcome : status == InventoryCommitStatus.Committed ? Outcome.Done :
                status == InventoryCommitStatus.Stale || status == InventoryCommitStatus.Closed ? Outcome.Stale : Outcome.Unavailable;
        }

        private Outcome SealHistoryRow(InventorySealBasis basis, CancellationToken cancellation, bool commands, long index, long otherHeld,
            out CommandFact command, out LifecycleFact lifecycle, out bool known)
        {
            return HistoryRow(basis.Execution.Pin, commands ? ExecutionReadSelection.ForCommands() :
                ExecutionReadSelection.ForLifecycle(null), index, SealPlus(basis.HeldBytes, otherHeld),
                basis.Request.Cut, cancellation, out command, out lifecycle, out known);
        }

        private Outcome SealCommand(InventorySealBasis basis, CancellationToken cancellation, CommandReference reference, long otherHeld,
            out CommandFact command)
        {
            LifecycleFact unused; bool known;
            Outcome outcome = HistoryRow(basis.Execution.Pin, ExecutionReadSelection.ForCommandReference(reference), 0,
                SealPlus(basis.HeldBytes, otherHeld), basis.Request.Cut, cancellation,
                out command, out unused, out known);
            return outcome != Outcome.Done ? outcome : known ? Outcome.Done : Outcome.Unavailable;
        }
    }
}
