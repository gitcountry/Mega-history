// ◆ Encoding admission decisions and encoder exclusion answers.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    public enum AdmissionDecisionKind { Start, Continue, Pause, Defer }

    public sealed class AdmissionDecision
    {
        internal AdmissionDecision(AdmissionDecisionKind kind, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.PendingReason reason) { Kind = kind; Reason = reason; }
        public AdmissionDecisionKind Kind { get; }
        public Mega.TestExecutionEvidence.Maintains_EvidenceInventory.PendingReason Reason { get; }
    }

    public enum ExclusionStatus { Held, Busy, Unavailable, Expired }

    public sealed class ExclusionAnswer
    {
        internal ExclusionAnswer(ExclusionStatus status, string scope) { Status = status; Scope = scope; }
        public ExclusionStatus Status { get; }
        public string Scope { get; }
    }
}
