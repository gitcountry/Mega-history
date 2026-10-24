// ◆ Consumer-owned public-neighbor qualification protocol, still owed; it cannot prove the real qualifier.
using System.Threading;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class RepresentationQualificationSubstitute : IRepresentationQualification
    {
        public QualificationResult QualifyRepresentation(QualificationRequest request, CancellationToken cancellation)
        {
            throw new System.NotImplementedException("owed: one consumer-owned public-neighbour protocol; this cannot prove the real qualifier");
        }
    }
}
