//◆ Scope:        Close native video admission and observe actual owned-thread retirement.
//◆ Best-known arts: owner-driven shutdown; explicit native custody; join before exclusion release.
//◇ Minimal sufficiency: one actual native owner replaces guessed completion or a separate join service.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public interface IVideoRetirement
    {
        //◆ Meaning:
        //◆   From:       Retired.
        //◆   Warrants:   All admitted native calls and callbacks have ended, the context has been torn down and the
        //◆               actual owner thread has joined.

        //◆ Invariant:    Owed retains the exact attempt and exclusion. Expiry or cancellation leaves native custody in
        //◆               place.
        VideoRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
