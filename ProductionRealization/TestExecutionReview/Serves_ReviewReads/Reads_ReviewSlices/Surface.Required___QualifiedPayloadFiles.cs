//◆ Scope:        Read a retained file against its accepted content binding and own its native tail.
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
        //◆ Meaning:
        //◆   From:       Bytes.
        //◆   Warrants:   The caller can use the returned range. A null array leaves the bytes unestablished, distinct
        //◆               from an established empty range.
        public byte[] Bytes { get; }
        //◆ Meaning:
        //◆   From:       Actual.
        //◆   Warrants:   This is the file identity the read observed. Null leaves the observation unestablished.
        //◆   Excludes:   An echo of the accepted binding.
        public ContentBinding Actual { get; }
        //◆ Meaning:
        //◆   From:       WholeDigestMatched.
        //◆   Warrants:   A true or false value reports comparison of the verified whole-file digest, including for a
        //◆               partial transfer. Null leaves the digest comparison unestablished.
        //◆   Excludes:   The digest of the returned slice.
        public bool? WholeDigestMatched { get; }
    }
}
