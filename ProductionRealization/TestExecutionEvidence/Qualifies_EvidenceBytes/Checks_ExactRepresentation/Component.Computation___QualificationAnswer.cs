//◆ Scope:        Forms qualification results without claiming a representation defect for an unknown answer.
//◆ Best-known arts: explicit result types; fail-closed construction.
//◇ Minimal sufficiency: one result rule; no unqualified fallback representation.

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class QualificationAnswer
    {
        internal static QualificationResult Refused(QualificationRefusal refusal)
        {
            return new QualificationResult(QualificationStatus.Refused, refusal);
        }

        internal static QualificationResult Unestablished(QualificationStatus status, QualificationRefusal detail)
        {
            return new QualificationResult(status, detail);
        }

        internal static QualificationResult Qualified()
        {
            return new QualificationResult(QualificationStatus.Qualified, QualificationRefusal.None);
        }
    }
}
