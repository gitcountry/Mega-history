// ◆ Immutable local allocation-preflight position, charges and primitive result; contains no input buffer or
//   capability.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal readonly struct InventoryDecodeState
    {
        internal InventoryDecodeState(InventoryScalarStatus status, int position, long retained, long temporary,
            long needed, long value)
        { Status = status; Position = position; Retained = retained; Temporary = temporary; Needed = needed; Value = value; }
        internal InventoryScalarStatus Status { get; }
        internal int Position { get; }
        internal long Retained { get; }
        internal long Temporary { get; }
        internal long Needed { get; }
        internal long Value { get; }
        internal bool Good { get { return Status == InventoryScalarStatus.Valid; } }
        internal long Decode { get { return Retained > long.MaxValue - Temporary ? long.MaxValue : Retained + Temporary; } }
        internal InventoryDecodeState At(int position)
        { return new InventoryDecodeState(Status, position, Retained, Temporary, Needed, Value); }
        internal InventoryDecodeState Number(long value)
        { return new InventoryDecodeState(Status, Position, Retained, Temporary, Needed, value); }
        internal InventoryDecodeState Failed(InventoryScalarStatus status, long needed = 0)
        { return new InventoryDecodeState(status, Position, Retained, Temporary, needed, Value); }
        internal InventoryDecodeState Charged(long retained, long temporary)
        { return new InventoryDecodeState(Status, Position, retained, temporary, Needed, Value); }
    }
}
