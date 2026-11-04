//◆ Own native file access and completion for the two record streams.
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
        FileOpenAnswer Open(ExecutionBinding binding, RecordStream stream, RecordOpenPurpose purpose,
            MonotonicCut cut, CancellationToken cancellation, out IRecordFile file);
        //◆ Physical copies may be read; writer exclusion is refused unless readRoot is the validated original location.
        FileOpenAnswer OpenRead(StorageRoot readRoot,
            ExecutionBinding binding,
            RecordStream stream,
            bool excludeWriters,
            MonotonicCut cut, CancellationToken cancellation, out IRecordFile file);
    }

    //◆ One operation at a time: the owner of a file serializes its reads, appends, flushes, truncation and close.
    internal interface IRecordFile
    {
        FileReadAnswer ReadAt(long offset, int maximumBytes, MonotonicCut cut, CancellationToken cancellation);
        //◆ After native submission, a lapsed caller may leave I/O acting; that exact file retains custody until it
        //◆ ends.
        FileWriteAnswer Append(ImmutableArray<byte> completeFrame, MonotonicCut cut, CancellationToken cancellation);
        //◆ Two duties on one operation, decided by whether this file has admitted bytes awaiting durability. Those
        //◆ bytes' flush is owned completion: it runs after a lapsed cut and never answers Expired. A flush with
        //◆ nothing admitted is an ordinary submission and is refused once the cut has ended.
        FileWriteAnswer FlushThrough(long observedEnd, MonotonicCut cut, CancellationToken cancellation);
        //◆ Only the exclusive recovery course may truncate a proven incomplete tail, never a complete corrupt frame.
        FileWriteAnswer TruncateIncomplete(long observedLength, long retainedEnd, MonotonicCut cut,
            CancellationToken cancellation);
        ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation);
    }
}
