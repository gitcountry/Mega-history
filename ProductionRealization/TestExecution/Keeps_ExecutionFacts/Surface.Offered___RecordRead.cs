//◆ Read fixed authenticated fact prefixes through bounded forward-only readers.
//◆ Best-known arts: sequential streaming; immutable prefix identity; bounded pages.
//◇ Minimal sufficiency: no reader mutation, public census, projection registry or per-key genesis scan.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IRecordRead
    {
        //◆ readRoot selects physical bytes; copied sources retain original binding and exact prefix digests unchanged.
        //◆ Read the existing execution header, never create it; only Record decodes its binding for folder discovery.
        ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation);
        ActivationRead ReadActivation(StorageRoot readRoot,
            ExecutionBinding binding,
            MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Keep valid Commands when Evidence is absent or damaged: Read/Missing/null is lazy absence;
        //◆ Incomplete or Unavailable/Corrupt/null is damage, never an empty healthy Evidence source.
        //◆ FinalizedCommands ends exactly after Finalized, unlike current Commands which may include operational tail.
        SourceRead ReadSources(StorageRoot readRoot,
            ExecutionBinding binding,
            MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Origin only: deny-writer exclusion validates actual live release, never a copied package's readable files.
        ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands,
            MonotonicCut cut, CancellationToken cancellation);
        RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix, out ICommandFactReader reader,
            MonotonicCut cut, CancellationToken cancellation);
        RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix, out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close,
            MonotonicCut cut, CancellationToken cancellation);
    }

    //◆ Both cursors keep the original cut for each native read; uncancellable storage may overrun it under A32.
    //◆ A later Expired/Cancelled answer retains decoded facts and the exact next sequence for a retry.
    public interface ICommandFactReader
    {
        CommandPage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut, CancellationToken cancellation);
        ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation);
    }

    //◆ The same cursor law as ICommandFactReader.ReadNext, on its own Evidence prefix.
    public interface IEvidenceFactReader
    {
        EvidencePage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut, CancellationToken cancellation);
        ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation);
    }
}
