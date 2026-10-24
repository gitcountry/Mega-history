// ◆ Pure start, pause and defer thresholds, and the configured-scope encoder exclusion.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    public interface IEncodingAdmission
    {
        // [Constraint] Precondition: `sample` is a fresh SampleMachine result EncodingAttempt took on the scratch
        //   volume at a slice boundary, with the attempt's own previous sample as Previous; its CpuPercent is the
        //   machine's busy share over that actual interval. An Unavailable CPU or disk field defers (ResourcesUnknown),
        //   never starts.
        AdmissionDecision Decide(MachineSample sample, AdmissionTerms terms, long maxOutputBytes, bool running);
        // [Constraint] Precondition: EncodingAttempt releases a held exclusion only after the EncodeJobSlot has joined
        //   native finalization, never on cancellation or method return alone.
        ExclusionAnswer Acquire(string scope, MonotonicCut cut, CancellationToken cancellation);
        void Release(ExclusionAnswer held);
    }

}
