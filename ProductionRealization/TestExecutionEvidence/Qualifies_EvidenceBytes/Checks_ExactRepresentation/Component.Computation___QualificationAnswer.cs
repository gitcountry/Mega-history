//◆ Forms qualification results without claiming a representation defect for an unknown answer.
//◆ Best-known arts: explicit result types; fail-closed construction.
//◇ Minimal sufficiency: one result rule; no unqualified fallback representation.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class QualificationAnswer
    {
        internal static QualificationResult Refused(QualificationRefusal refusal)
        {
            return new QualificationResult(QualificationStatus.Refused, refusal);
        }

        //◆ Unavailable, Expired or Cancelled: the exact bytes or their facts were not established, so no
        //◆  representation defect is claimed; Changed is the only refusal detail such an answer carries.
        internal static QualificationResult Unestablished(QualificationStatus status, QualificationRefusal detail)
        {
            return new QualificationResult(status, detail);
        }

        //◆ Reached only once the exact bytes matched the producer binding and the decoded facts stood within the
        //◆  admitted layout, which is the whole of what a Qualified answer establishes.
        internal static QualificationResult Qualified()
        {
            return new QualificationResult(QualificationStatus.Qualified, QualificationRefusal.None);
        }
    }
}
