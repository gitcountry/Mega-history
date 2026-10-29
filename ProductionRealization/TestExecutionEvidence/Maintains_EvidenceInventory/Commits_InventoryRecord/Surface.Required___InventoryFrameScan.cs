// ◆ Bounded progress through original frame bytes and their chain, without decoded record graphs or native handles.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] one caller at a time; every Advance honors its original cut and joins all native work. The
    //   owning read admission defers Close while Advance acts. Close is idempotent managed-memory reclamation.
    internal interface IInventoryFrameScan
    {
        // [Constraint] unique to this issued memory context; not an execution identity or effect authority.
        string Identity { get; }
        InventoryFrameScanStep Advance(long maxInputBytes, MonotonicCut cut, CancellationToken cancellation);
        void Close();
    }

    internal enum InventoryFrameScanStatus
    { Scanning, Frame, Complete, Corrupt, Incompatible, Unavailable, Expired, Cancelled }

    // [Constraint] BytesExamined includes every input byte this call consumed, including header and digest. Frame
    //   carries one intact chained frame's metadata/end only. Complete requires the whole head and last digest;
    //   neither status establishes any body/binding/semantic source fact. Other statuses carry no metadata.
    internal sealed class InventoryFrameScanStep
    {
        internal InventoryFrameScanStep(InventoryFrameScanStatus status, long bytesExamined, long nextOffset,
            InventoryFrameMetadata metadata, InventoryHead frameEnd)
        { Status = status; BytesExamined = bytesExamined; NextOffset = nextOffset; Metadata = metadata; FrameEnd = frameEnd; }
        internal InventoryFrameScanStatus Status { get; }
        internal long BytesExamined { get; }
        internal long NextOffset { get; }
        internal InventoryFrameMetadata Metadata { get; }
        internal InventoryHead FrameEnd { get; }
    }
}
