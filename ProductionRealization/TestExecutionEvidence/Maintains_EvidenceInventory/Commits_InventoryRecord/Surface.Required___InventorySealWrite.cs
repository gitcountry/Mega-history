// ◆ One store-owned, synchronous seal body temporary and admitted write tail; no source ledgers escape.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] private to this unit. Append/BeginSource/EndSource Committed establishes only staged bytes,
    //   never an accepted source. All calls use the original cut/cancellation captured at admission. Complete checks
    //   the original authority head again, streams/hash-copies the same exclusively held bytes and publishes once.
    //   Its answer joins native disposal/temporary reclamation and returns the tail. Close is idempotent on every
    //   failed/abandoned path; no native handle or capability is returned through an offered inventory result.
    internal interface IInventorySealWrite
    {
        InventoryCommitStatus Append(byte[] fragment);
        InventoryCommitStatus BeginSource();
        InventoryCommitStatus EndSource();
        string ManifestDigest { get; }
        InventoryCommit Complete();
        void Close();
    }
}
