// ◆ A process-held exclusive lock file in the configured scope.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    internal interface IEncoderExclusion
    {
        ExclusionAnswer TryAcquire(string scope, MonotonicCut cut, CancellationToken cancellation);
        void Release(string scope);
    }
}
