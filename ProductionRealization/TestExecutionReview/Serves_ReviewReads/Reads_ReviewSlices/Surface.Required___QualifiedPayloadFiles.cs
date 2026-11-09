//◆ Scope: Read a retained file against its accepted content binding and own its native tail.
//◆ Best-known arts: content-address verification; owned I/O.
//◇ Minimal sufficiency: one range reader, not a qualification service or raw-frame fallback.
using System.Threading;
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
        //◆ BoundInference:
        //◆   From:       Bytes.
        //◆   Warrants:   The caller can use the returned range. A null array leaves the bytes unestablished, distinct
        //◆               from an established empty range.
        public byte[] Bytes { get; }
        //◆ BoundInference:
        //◆   From:       Actual.
        //◆   Warrants:   It carries the observed identity, with no echo of the accepted binding. Null leaves the
        //◆               observation unestablished.
        public ContentBinding Actual { get; }
        //◆ BoundInference:
        //◆   From:       WholeDigestMatched.
        //◆   Warrants:   True or false compares the verified whole-file digest even for a partial transfer. Null leaves
        //◆               that comparison unestablished.
        public bool? WholeDigestMatched { get; }
    }
}
