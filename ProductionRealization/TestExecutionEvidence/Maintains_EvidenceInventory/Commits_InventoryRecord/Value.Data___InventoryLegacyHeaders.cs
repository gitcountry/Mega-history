// ◆ Original legacy handoff/seal fields with their child ledgers retained only as streamed row counts.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class InventoryHandoffPrefix
    {
        internal InventoryHandoffPrefix(string terminalIdentity, int frozenJobCount, int workCount)
        { TerminalIdentity = terminalIdentity; FrozenJobCount = frozenJobCount; WorkCount = workCount; }
        internal string TerminalIdentity { get; }
        internal int FrozenJobCount { get; }
        internal int WorkCount { get; }
    }
    internal sealed class InventoryHandoffEnd
    {
        internal InventoryHandoffEnd(long revision, long epoch) { Revision = revision; BoundEpoch = epoch; }
        internal long Revision { get; }
        internal long BoundEpoch { get; }
    }
    internal sealed class InventoryWorkPrefix
    {
        internal InventoryWorkPrefix(OwedWorkKind kind, JobRef job, int pinCount)
        { Kind = kind; Job = job; PinCount = pinCount; }
        internal OwedWorkKind Kind { get; }
        internal JobRef Job { get; }
        internal int PinCount { get; }
    }
    internal sealed class InventorySealPrefix
    {
        internal InventorySealPrefix(string executionId, string digest, long revision)
        { ExecutionId = executionId; ManifestDigest = digest; InventoryRevision = revision; }
        internal string ExecutionId { get; }
        internal string ManifestDigest { get; }
        internal long InventoryRevision { get; }
    }
}
