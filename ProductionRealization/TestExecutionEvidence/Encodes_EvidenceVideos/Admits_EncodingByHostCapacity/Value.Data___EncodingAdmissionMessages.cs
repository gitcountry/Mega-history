// ◆ Encoding admission decisions and encoder exclusion answers.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    public enum AdmissionDecisionKind { Start, Continue, Pause, Defer }

    // [Constraint] a constructed answer grants nothing: only Decide's own answer decides an attempt.
    public sealed class AdmissionDecision
    {
        public AdmissionDecision(AdmissionDecisionKind kind, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.PendingReason reason) { Kind = kind; Reason = reason; }
        public AdmissionDecisionKind Kind { get; }
        public Mega.TestExecutionEvidence.Maintains_EvidenceInventory.PendingReason Reason { get; }
    }

    public enum ExclusionStatus { Held, Busy, Unavailable, Expired }

    // [Constraint] a constructed answer grants nothing: only the hold this unit's Acquire granted counts, and Release
    //   ignores a foreign or fabricated answer.
    public sealed class ExclusionAnswer
    {
        public ExclusionAnswer(ExclusionStatus status, string scope) { Status = status; Scope = scope; }
        public ExclusionStatus Status { get; }
        public string Scope { get; }
    }
}
