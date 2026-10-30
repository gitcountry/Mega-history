// ◆ A process-held exclusive lock file in the configured scope.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    internal interface IEncoderExclusion
    {
        ExclusionAnswer TryAcquire(string scope, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] the exit of the hold TryAcquire issued, on this same port: closes the handle only for the very
        //   Held answer it returned (reference identity), never by scope name alone.
        void Release(ExclusionAnswer held);
    }
}
