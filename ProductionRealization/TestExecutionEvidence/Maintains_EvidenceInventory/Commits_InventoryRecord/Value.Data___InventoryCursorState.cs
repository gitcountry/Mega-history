// ◆ Bounded traversal position, one identity probe and only the admitted output page.
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal enum InventoryCursorPhase { Authenticating, Reading, Probing, Uses, Complete }
    internal sealed class InventoryCursorState
    {
        internal InventoryCursorState(InventoryCursorPhase phase, long mainOrdinal, long probeOrdinal,
            long completedPasses, long inputOffset, InventoryLogRow candidate, InventoryLogRow latest,
            bool first, long matches, InventoryCensus census, long selectedRows, long pageStart,
            ImmutableArray<InventoryLogRow> page, long pageBytes, bool more, long nextIndex = 0,
            InventoryLogRow selectedParent = null, long? qualifiedSeriesEnd = null, InventoryUseCensus useFacts = null)
        { Phase = phase; MainOrdinal = mainOrdinal; ProbeOrdinal = probeOrdinal;
            CompletedPasses = completedPasses; InputOffset = inputOffset; Candidate = candidate;
            Latest = latest; First = first; Matches = matches; Census = census; SelectedRows = selectedRows;
            PageStart = pageStart; Page = page; PageBytes = pageBytes; More = more; NextIndex = nextIndex;
            SelectedParent = selectedParent; QualifiedSeriesEnd = qualifiedSeriesEnd; UseFacts = useFacts; }
        internal InventoryCursorPhase Phase { get; }
        internal long MainOrdinal { get; }
        internal long ProbeOrdinal { get; }
        internal long CompletedPasses { get; }
        internal long InputOffset { get; }
        internal InventoryLogRow Candidate { get; }
        internal InventoryLogRow Latest { get; }
        internal bool First { get; }
        internal long Matches { get; }
        internal InventoryCensus Census { get; }
        internal long SelectedRows { get; }
        internal long PageStart { get; }
        internal ImmutableArray<InventoryLogRow> Page { get; }
        internal long PageBytes { get; }
        internal bool More { get; }
        internal long NextIndex { get; }
        internal InventoryLogRow SelectedParent { get; }
        internal long? QualifiedSeriesEnd { get; }
        internal InventoryUseCensus UseFacts { get; }
    }
    internal enum InventoryCursorRunStatus
    { Complete, Scanning, Unavailable, Refused, Expired, Cancelled, Stale, Absent, Changing }
    internal sealed class InventoryCursorRun
    {
        internal InventoryCursorRun(InventoryCursorRunStatus status, SourceReadIssue issue, InventoryCursorState state)
        { Status = status; Issue = issue; State = state; }
        internal InventoryCursorRunStatus Status { get; }
        internal SourceReadIssue Issue { get; }
        internal InventoryCursorState State { get; }
    }
    internal sealed class InventoryCursorStart
    {
        internal InventoryCursorStart(InventoryCursorRunStatus status, SourceReadIssue issue,
            InventoryCursorEntry entry, long remainingWork)
        { Status = status; Issue = issue; Entry = entry; RemainingWork = remainingWork; }
        internal InventoryCursorRunStatus Status { get; }
        internal SourceReadIssue Issue { get; }
        internal InventoryCursorEntry Entry { get; }
        internal long RemainingWork { get; }
    }
}
