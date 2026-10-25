// ◆ Forms the qualification answers; a refusal or an unestablished answer never carries a representation.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class QualificationAnswer
    {
        internal static QualificationResult Refused(QualificationRefusal refusal)
        {
            return new QualificationResult(QualificationStatus.Refused, null, refusal);
        }

        // [Constraint] Unavailable, Expired or Cancelled: the exact bytes or their facts were not established, so no
        //   representation defect is claimed; Changed is the only refusal detail such an answer carries.
        internal static QualificationResult Unestablished(QualificationStatus status, QualificationRefusal detail)
        {
            return new QualificationResult(status, null, detail);
        }

        internal static QualificationResult Qualified(QualificationRequest request, long length, int width, int height)
        {
            return new QualificationResult(QualificationStatus.Qualified, new QualifiedRepresentation(request.Kind, length, request.Binding.Sha256, width, height, request.RuleId), QualificationRefusal.None);
        }
    }
}
