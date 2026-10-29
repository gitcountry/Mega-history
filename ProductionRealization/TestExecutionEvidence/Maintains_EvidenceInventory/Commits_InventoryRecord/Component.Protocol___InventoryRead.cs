// ◆ Public read entry points and owner-memory release, joined through the same bounded inventory read owner.
using System.Threading;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        public SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation)
        { return ReadSourceRows(request, cancellation); }

        public void ReleaseEvidenceRead(EvidenceReadCursor cursor)
        { ReleaseReadToken(cursor == null ? null : cursor.Token, InventoryReadOperation.Evidence); }

        public void ReleaseSourceRead(SourceReadCursor cursor)
        { ReleaseReadToken(cursor == null ? null : cursor.Token, InventoryReadOperation.Source); }
    }
}
