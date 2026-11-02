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
        {
            Status = status;
            Bytes = bytes;
            Actual = actual;
            WholeDigestMatched = wholeDigestMatched;
        }
        public PayloadReadStatus Status { get; }
        //◆ The exact bytes this range read, borrowed by the caller for its own answer; null is no byte array at
        //◆ all, which is distinct from an established empty range.
        public byte[] Bytes { get; }
        //◆ What this read actually observed of the file, never the accepted binding echoed back; null leaves the
        //◆ observation unestablished.
        public ContentBinding Actual { get; }
        //◆ Actual whole-file knowledge only: true or false when this call hashed the entire file, null when it
        //◆ read a part of it. A range is not a new artifact, so null is the honest answer and never a defect.
        public bool? WholeDigestMatched { get; }
    }
}
