//◆ Read a retained file against its accepted content binding and own its native tail.
//◆ Best-known arts: content-address verification; owned I/O.
//◇ Minimal sufficiency: one range reader, not a qualification service or raw-frame fallback.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal interface IQualifiedPayloadFiles
    {
        PayloadRead Read(StorageRoot readRoot, ExecutionBinding binding, string relativePath, ContentBinding expected,
            long offset, long maximumBytes, MonotonicCut cut, CancellationToken cancellation);
        ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    internal sealed class PayloadRead
    {
        public PayloadRead(PayloadReadStatus status, byte[] bytes, ContentBinding actual, bool? wholeDigestMatched)
        { throw new NotImplementedException(); }
        public PayloadReadStatus Status { get; }
        public byte[] Bytes { get; }
        public ContentBinding Actual { get; }
        public bool? WholeDigestMatched { get; }
    }
}
