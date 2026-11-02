//◆ Own digest-checked payload range I/O and its actual close.
//◆ Best-known arts: bounded streaming; exact content binding; resource ownership.
//◇ Minimal sufficiency: only accepted JPEG/MP4 ranges are read and no payload is requalified or recopied into a store.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class QualifiedPayloadFiles : IQualifiedPayloadFiles
    {
        public QualifiedPayloadFiles(TimeProvider time)
        { throw new NotImplementedException(); }
        public PayloadRead Read(StorageRoot readRoot, ExecutionBinding binding, string relativePath, ContentBinding expected,
            long offset, long maximumBytes, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotImplementedException(); }
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new NotImplementedException(); }
    }
}
