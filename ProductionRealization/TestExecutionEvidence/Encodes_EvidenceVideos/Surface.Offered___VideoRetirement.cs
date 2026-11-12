//◆ Scope: Close native video admission and observe actual owned-thread retirement.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public interface IVideoRetirement
    {
        //◆ BoundInference:
        //◆   From:       Retired.
        //◆   Warrants:   All admitted native calls and callbacks have ended, the context has been torn down and the
        //◆               actual owner thread has joined.
        //◆ Invariant:    Owed retains the exact attempt and exclusion. Expiry or cancellation leaves native custody in
        //◆               place.
        VideoRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
