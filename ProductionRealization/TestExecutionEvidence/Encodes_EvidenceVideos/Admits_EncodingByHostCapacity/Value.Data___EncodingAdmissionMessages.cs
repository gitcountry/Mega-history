//◆ Scope:        Encoding admission decisions and encoder exclusion answers.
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

    //◆ Meaning:
    //◆   From:       The exact Held answer issued by the acquiring port.
    //◆   Warrants:   Authority to release that hold on the same port.
    //◆   Excludes:   Authority in a fabricated or foreign answer.
    public sealed class ExclusionAnswer
    {
        public ExclusionAnswer(ExclusionStatus status, string scope) { Status = status; Scope = scope; }
        public ExclusionStatus Status { get; }
        public string Scope { get; }
    }
}
