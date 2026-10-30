// ◆ A single existing inventory row's input extent and decoded allocation admission, without an inventory fold.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal enum InventoryScalarKind
    {
        Binding, Producer, Use, Qualification, Gap, Job, Cleanup, ItemPrefix, ItemEnd, EntryPrefix, EntryEnd,
        HandoffPrefix, HandoffEnd, WorkPrefix, Reference, SealPrefix, SealedJob, Trigger, Policy, Series,
        LegacyExecutionHeader, SeriesStep, CommandFact, Lifecycle, ItemHeader, UseAppend, HandoffBasis,
        PinnedExecution, PinnedEntryPrefix
    }
    internal enum InventoryScalarStatus { NeedMore, Valid, Corrupt, Capacity }

    // [Constraint] one scalar/row only. NeedMore names a minimum input extent; Valid covers the complete original
    //   row grammar and conservative graph/decoder charges. These values establish no chain, binding or fold fact.
    internal sealed class InventoryScalarShape
    {
        internal InventoryScalarShape(InventoryScalarStatus status, long neededBytes, int encodedBytes,
            long retainedBytes, long decodeBytes)
        { Status = status; NeededBytes = neededBytes; EncodedBytes = encodedBytes;
            RetainedBytes = retainedBytes; DecodeBytes = decodeBytes; }
        internal InventoryScalarStatus Status { get; }
        internal long NeededBytes { get; }
        internal int EncodedBytes { get; }
        internal long RetainedBytes { get; }
        internal long DecodeBytes { get; }
    }
}
