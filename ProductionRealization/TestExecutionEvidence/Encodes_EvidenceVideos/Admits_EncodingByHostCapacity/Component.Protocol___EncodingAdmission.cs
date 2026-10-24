// ◆ Applies the pure thresholds and holds the process-held exclusion through the attempt.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    internal sealed class EncodingAdmission : IEncodingAdmission
    {
        internal EncodingAdmission(IEncoderExclusion exclusion, TimeProvider time) { throw new NotImplementedException(); }
        public AdmissionDecision Decide(MachineSample sample, AdmissionTerms terms, long maxOutputBytes, bool running) { throw new NotImplementedException(); }
        public ExclusionAnswer Acquire(string scope, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public void Release(ExclusionAnswer held) { throw new NotImplementedException(); }
    }
}
