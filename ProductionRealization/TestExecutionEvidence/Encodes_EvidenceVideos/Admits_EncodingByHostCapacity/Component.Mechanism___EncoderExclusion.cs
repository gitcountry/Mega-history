// ◆ Exclusively opened lock file; released by handle close or process exit.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    internal sealed class EncoderExclusion : IEncoderExclusion
    {
        internal EncoderExclusion(string exclusionDirectory, TimeProvider time) { throw new NotImplementedException(); }
        public ExclusionAnswer TryAcquire(string scope, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public void Release(string scope) { throw new NotImplementedException(); }
    }
}
