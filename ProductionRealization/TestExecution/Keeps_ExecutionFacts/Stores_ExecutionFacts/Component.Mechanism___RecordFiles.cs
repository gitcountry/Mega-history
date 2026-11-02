//◆ Open the exact two native append files with their one in-flight operation and owned completion.
//◆ Best-known arts: single-writer exclusion; crash-consistent append; explicit native resource ownership.
//◇ Minimal sufficiency: ordinary file handles, exact EOF and flush replace grants, database tables and catalogs.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal sealed class RecordFiles : IRecordFiles
    {
        internal RecordFiles(TimeProvider time)
        { throw new System.NotImplementedException(); }

        public FileOpenAnswer Open(ExecutionBinding binding, RecordStream stream, RecordOpenPurpose purpose,
            MonotonicCut cut, CancellationToken cancellation, out IRecordFile file)
        { throw new System.NotImplementedException(); }

        public FileOpenAnswer OpenRead(StorageRoot readRoot,
            ExecutionBinding binding,
            RecordStream stream,
            bool excludeWriters,
            MonotonicCut cut, CancellationToken cancellation, out IRecordFile file)
        { throw new System.NotImplementedException(); }

        private sealed class AppendFile : IRecordFile
        {
            public FileReadAnswer ReadAt(long offset, int maximumBytes, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new System.NotImplementedException(); }
            public FileWriteAnswer Append(ImmutableArray<byte> completeFrame, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new System.NotImplementedException(); }
            public FileWriteAnswer FlushThrough(long observedEnd, MonotonicCut cut, CancellationToken cancellation)
            { throw new System.NotImplementedException(); }
            public FileWriteAnswer TruncateIncomplete(long observedLength, long retainedEnd, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new System.NotImplementedException(); }
            public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            { throw new System.NotImplementedException(); }
        }
    }
}
