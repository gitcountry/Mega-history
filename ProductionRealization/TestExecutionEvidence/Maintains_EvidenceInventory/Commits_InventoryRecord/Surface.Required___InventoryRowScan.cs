// ◆ Bounded native progress through original typed rows; no body-wide materialization or native handle retention.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] serialized calls; the owner defers Close until an acting Advance has actually returned. The
    //   caller-held graph charge and this context share its one original admitted maxStateBytes allowance.
    internal interface IInventoryRowScan
    {
        string Identity { get; }
        InventoryRowScanStep Advance(long maxInputBytes, long callerHeldBytes, MonotonicCut cut,
            CancellationToken cancellation);
        void Close();
    }
    internal enum InventoryRowScanStatus
    { Scanning, Row, Complete, Corrupt, Foreign, Incompatible, Unavailable, Capacity, WorkBudget, Expired, Cancelled }

    // [Constraint] Row is provisional. Complete establishes original body grammar/digests/chain/end, not the
    //   committer's remaining fold/census/business qualification. No other status carries a usable row. BytesExamined
    //   includes reinspection/decoding within this call; NextInputOffset is actual original-prefix input progress.
    internal sealed class InventoryRowScanStep
    {
        internal InventoryRowScanStep(InventoryRowScanStatus status, long examined, long nextOffset,
            long retainedBytes, InventoryLogRow row, ExecutionBinding binding)
        { Status = status; BytesExamined = examined; NextInputOffset = nextOffset; RetainedBytes = retainedBytes;
            Row = row; Binding = binding; }
        internal InventoryRowScanStatus Status { get; }
        internal long BytesExamined { get; }
        internal long NextInputOffset { get; }
        internal long RetainedBytes { get; }
        internal InventoryLogRow Row { get; }
        internal ExecutionBinding Binding { get; }
    }
}
