//◆ Scope:        Own the configured native encoder exclusion until its actual work retires.
//◆ Best-known arts: linear resource ownership; explicit acquire and release.
//◇ Minimal sufficiency: one existing exclusion replaces a scheduler lease or distributed lock service.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    internal interface IEncoderExclusion
    {
        ExclusionAnswer TryAcquire(string scope, MonotonicCut cut, CancellationToken cancellation);
        //◆ Precondition:
        //◆   Requires:   The exact Held answer that this same TryAcquire port issued. Scope name alone grants no
        //◆               release authority.
        //◆   By:         The release caller.
        void Release(ExclusionAnswer held);
    }
}
