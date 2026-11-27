//◆ Scope: Offers activation discovery, folder keys, authenticated source and release reads, and forward-only cursors.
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
        //◆   Covers:     Discover the existing header and decode its binding for folder discovery.
        //◆   Excludes:   Creating a header or source.
        ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation);
        //◆ BoundInference:
        //◆   From:       Read from DiscoverFirstActivation.
        //◆   Warrants:   The folder and Commands chain authenticate the first Activation and its original binding.
        //◆   LeavesOpen: The later Commands extent and its integrity. Commands and AcceptedTerminal are absent.
        ActivationRead DiscoverFirstActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Scope:
        //◆   Covers:     The canonical folder key Record names a valid execution ID by, as an ordering and display
        //◆               value.
        //◆   Excludes:   Any read. A key is no read capability and no proof of whether or how a directory is spelled
        //◆               on disk.
        //◆ Invariant:    Null exactly when the ID is not a valid execution ID. A key is ASCII.
        string ExecutionFolderKey(string executionId);
        ActivationRead ReadActivation(StorageRoot readRoot,
            ExecutionBinding binding,
            MonotonicCut cut,
            CancellationToken cancellation);
        //◆ BoundInference:
        //◆   From:       A usable Commands prefix beside absent or damaged Evidence.
        //◆   Warrants:   Read with Missing and no Evidence prefix means lazy absence. Incomplete or Unavailable
        //◆               with a damage fault discloses damage while preserving usable Commands.
        //◆   LeavesOpen: Whether Evidence is a healthy empty source.
        //◆ BoundInference:
        //◆   From:       FinalizedCommands.
        //◆   Warrants:   It ends immediately after Finalized. Current Commands can extend farther for operational
        //◆               facts.
        //◆ BoundInference:
        //◆   From:       A returned authenticated prefix.
        //◆   Warrants:   The exact visible extent for that stream.
        //◆   LeavesOpen: Whether its writer observed the original durable acknowledgement.
        SourceRead ReadSources(StorageRoot readRoot,
            ExecutionBinding binding,
            MonotonicCut cut,
            CancellationToken cancellation);
        //◆ BoundInference:
        //◆   From:       Origin deny-writer exclusion.
        //◆   Warrants:   It establishes actual live release. Readable files at a copied root never do.
        ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands,
            MonotonicCut cut, CancellationToken cancellation);
        RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix, out ICommandFactReader reader,
            MonotonicCut cut, CancellationToken cancellation);
        RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix, out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close,
            MonotonicCut cut, CancellationToken cancellation);
    }

    //◆ Invariant:    Each native read shares its caller's original cut. Expired or Cancelled preserves decoded facts
    //◆               and the exact next sequence.
    //◇ CiteReliedOnFact:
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
