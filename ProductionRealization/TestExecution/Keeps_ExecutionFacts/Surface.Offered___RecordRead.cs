//◆ Scope:        Read fixed authenticated fact prefixes through bounded forward-only readers.
//◆ Best-known arts: sequential streaming; immutable prefix identity; bounded pages.
//◇ Minimal sufficiency: no reader mutation, public census, projection registry or per-key genesis scan.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IRecordRead
    {
        //◆ Invariant:    ReadRoot selects physical bytes. A copied source keeps its original binding and exact prefix
        //◆               digests.
        //◆ Scope:
        //◆   Owns:       Discover the existing header and decode its binding for folder discovery.
        //◆   Excludes:   Creating a header or source.
        ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation);
        ActivationRead ReadActivation(StorageRoot readRoot,
            ExecutionBinding binding,
            MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Meaning:
        //◆   From:       A usable Commands prefix beside absent or damaged Evidence.
        //◆   Warrants:   Read with Missing and no Evidence prefix means lazy absence. Incomplete or Unavailable with a
        //◆               damage fault discloses damage while preserving usable Commands.
        //◆   Excludes:   A healthy empty Evidence source.
        //◆ Meaning:
        //◆   From:       FinalizedCommands.
        //◆   Warrants:   It ends immediately after Finalized. Current Commands can extend farther for operational
        //◆               facts.
        SourceRead ReadSources(StorageRoot readRoot,
            ExecutionBinding binding,
            MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Meaning:
        //◆   From:       Origin deny-writer exclusion.
        //◆   Warrants:   It establishes actual live release.
        //◆   Excludes:   Release inferred from readable files at a copied root.
        ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands,
            MonotonicCut cut, CancellationToken cancellation);
        RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix, out ICommandFactReader reader,
            MonotonicCut cut, CancellationToken cancellation);
        RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix, out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close,
            MonotonicCut cut, CancellationToken cancellation);
    }

    //◆ Invariant:    Each native read shares its caller's original cut. Expired or Cancelled preserves decoded facts
    //◆               and the exact next sequence.
    //◇ Assumption:
    //◇   Source:     PRODUCT A32, uncancellable native storage.
    //◇   Fact:       An admitted native read can overrun the observation cut.
    public interface ICommandFactReader
    {
        CommandPage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut, CancellationToken cancellation);
        ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation);
    }

    //◆ Invariant:    The Evidence reader follows the same cut and resume law over its own prefix.
    public interface IEvidenceFactReader
    {
        EvidencePage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut, CancellationToken cancellation);
        ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation);
    }
}
