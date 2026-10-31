//◆ Own the configured native encoder exclusion until its actual work retires.
//◆ Best-known arts: linear resource ownership; explicit acquire and release.
//◇ Minimal sufficiency: one existing exclusion replaces a scheduler lease or distributed lock service.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    internal interface IEncoderExclusion
    {
        ExclusionAnswer TryAcquire(string scope, MonotonicCut cut, CancellationToken cancellation);
        //◆ the exit of the hold TryAcquire issued, on this same port: closes the handle only for the very
        //◆  Held answer it returned (reference identity), never by scope name alone.
        void Release(ExclusionAnswer held);
    }
}
