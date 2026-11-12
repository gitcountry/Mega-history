//◆ Scope: Own native file access and completion for the two record streams.
//◆ Best-known arts: dependency inversion; bounded native custody; flush before durable acknowledgement.
//◇ Minimal sufficiency: file read, append, re-flush and repair primitives replace a general storage engine.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal interface IRecordRetirement
    {
        RecordCloseAnswer Close(IRecordFile commands, IRecordFile evidence, MonotonicCut cut,
            CancellationToken cancellation);
    }

    internal interface IRecordFiles
    {
        //◆ Precondition: Only createMissing may create the execution directory or the stream file. An existing-only
        //◆               open answers Missing for an absent file and the existing unreachable-root standing for an
        //◆               absent directory, never a generic I/O failure.
        FileOpenAnswer Open(ExecutionBinding binding, RecordStream stream, RecordOpenPurpose purpose,
            bool createMissing, MonotonicCut cut, CancellationToken cancellation, out IRecordFile file);
        //◆ Precondition: Physical copies may be read. Writer exclusion requires the original validated location.
        FileOpenAnswer OpenRead(StorageRoot readRoot,
            ExecutionBinding binding,
            RecordStream stream,
            bool excludeWriters,
            MonotonicCut cut, CancellationToken cancellation, out IRecordFile file);
    }

    //◆ Duty:
    //◆   Actor:      The file owner.
    //◆   Do:         Serialize reads, appends, flushes, truncation and close.
    internal interface IRecordFile
    {
        FileReadAnswer ReadAt(long offset, int maximumBytes, MonotonicCut cut, CancellationToken cancellation);
        //◆ Duty:
        //◆   When:       A cut lapses after native submission.
        //◆   Actor:      The file owner.
        //◆   Do:         Retain custody until the actual operation ends.
        FileWriteAnswer Append(ImmutableArray<byte> completeFrame, MonotonicCut cut, CancellationToken cancellation);
        //◆ Duty:
        //◆   When:       This file has admitted bytes awaiting durability.
        //◆   Actor:      The file owner.
        //◆   Do:         Flush admitted bytes as owned completion even after the cut ends.
        //◆ Precondition: A flush without admitted bytes requires a live cut.
        FileWriteAnswer FlushThrough(long observedEnd, MonotonicCut cut, CancellationToken cancellation);
        //◆ Precondition: Only an exclusive recovery course can truncate a proven incomplete tail. Complete corrupt
        //◆               frames are ineligible.
        FileWriteAnswer TruncateIncomplete(long observedLength, long retainedEnd, MonotonicCut cut,
            CancellationToken cancellation);
        ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation);
    }
}
