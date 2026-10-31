//◆ Close native video admission and observe actual owned-thread retirement.
//◆ Best-known arts: owner-driven shutdown; explicit native custody; join before exclusion release.
//◇ Minimal sufficiency: one actual native owner replaces guessed completion or a separate join service.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public interface IVideoRetirement
    {
        //◆ Retired requires every admitted native call ended, context torn down, callbacks ended and owner thread
        //◆ joined.
        //◆ Owed retains exact attempt and exclusion; cancellation or expiry never discards native custody.
        VideoRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
