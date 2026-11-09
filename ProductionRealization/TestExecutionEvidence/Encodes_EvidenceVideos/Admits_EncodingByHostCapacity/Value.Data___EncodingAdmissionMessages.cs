//◆ Scope: Encoding admission decisions and encoder exclusion answers.
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    public enum AdmissionDecisionKind { Start, Continue, Pause, Defer }

    //◆ Precondition:
    //◆   Requires:   An admission decision issued by Decide is the authority for acting on the attempt.
    //◆   By:         The decision consumer.
    public sealed class AdmissionDecision
    {
        public AdmissionDecision(AdmissionDecisionKind kind, VideoPendingReason reason) { Kind = kind; Reason = reason; }
        public AdmissionDecisionKind Kind { get; }
        public VideoPendingReason Reason { get; }
    }

    public enum ExclusionStatus { Held, Busy, Unavailable, Expired }

    //◆ BoundInference:
    //◆   From:       The exact Held answer issued by the acquiring port.
    //◆   Warrants:   Release authority for that hold on the same port. A fabricated or foreign answer grants none.
    public sealed class ExclusionAnswer
    {
        public ExclusionAnswer(ExclusionStatus status, string scope) { Status = status; Scope = scope; }
        public ExclusionStatus Status { get; }
        public string Scope { get; }
    }
}
