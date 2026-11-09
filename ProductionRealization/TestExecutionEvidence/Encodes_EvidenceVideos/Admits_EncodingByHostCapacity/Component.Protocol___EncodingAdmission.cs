//◆ Scope:        Applies capacity policy and mediates exact encoder exclusion tenure.
//◆ Best-known arts: policy-mechanism separation; explicit ownership.
//◇ Minimal sufficiency: native attempt releases only after join; no admission scheduler.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    internal sealed class EncodingAdmission : IEncodingAdmission
    {
        private readonly IEncoderExclusion _exclusion;

        internal EncodingAdmission(IEncoderExclusion exclusion)
        {
            _exclusion = exclusion;
        }

        public AdmissionDecision Decide(MachineSample sample, AdmissionTerms terms, long maxOutputBytes, bool running)
        {
            return AdmissionThresholds.Decide(sample, terms, maxOutputBytes, running);
        }

        public ExclusionAnswer Acquire(string scope, MonotonicCut cut, CancellationToken cancellation)
        {
            return _exclusion.TryAcquire(scope, cut, cancellation);
        }

        public void Release(ExclusionAnswer held)
        {
            _exclusion.Release(held);
        }
    }
}
