// ◆ A bounded qualified source answer before mapping its existing descriptor/page public operation.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class InventorySourceReadResult
    {
        internal InventorySourceReadResult(InventoryCursorRunStatus status, SourceReadIssue issue,
            SourceManifest manifest, SealedSourcePage page, SourceReadProgress progress, bool missing,
            SourceAnswer opened, SourcePageAnswer paged)
        { Status = status; Issue = issue; Manifest = manifest; Page = page; Progress = progress; Missing = missing;
            Opened = opened; Paged = paged; }
        internal InventoryCursorRunStatus Status { get; }
        internal SourceReadIssue Issue { get; }
        internal SourceManifest Manifest { get; }
        internal SealedSourcePage Page { get; }
        internal SourceReadProgress Progress { get; }
        internal bool Missing { get; }
        internal SourceAnswer Opened { get; }
        internal SourcePageAnswer Paged { get; }
    }
}
