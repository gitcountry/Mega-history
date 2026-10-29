// ◆ What reading the published head and committed chunks established: validity, head, decoded revisions and record.
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] Corrupt: not a whole valid frame of this format, or a broken chain or revision sequence inside the
    //   committed region. Incompatible: a whole frame of another format version. Foreign: a valid frame of another
    //   binding.
    internal enum HistoryFrameStatus { Valid, Corrupt, Incompatible, Foreign, Oversize, DigestMismatch }

    // [Constraint] the published head: the last committed revision, the end of the committed region of the log and the
    //   digest of its last chunk. Revision 0 is head(0): published, with an empty committed region.
    internal sealed class HistoryHead
    {
        internal HistoryHead(long revision, long endOffset, string tailDigest) { Revision = revision; EndOffset = endOffset; TailDigest = tailDigest; }
        internal long Revision { get; }
        internal long EndOffset { get; }
        internal string TailDigest { get; }
    }

    internal sealed class HeadDecoding
    {
        internal HeadDecoding(HistoryFrameStatus status, HistoryHead head) { Status = status; Head = head; }
        internal HistoryFrameStatus Status { get; }
        internal HistoryHead Head { get; }
    }

    // [Constraint] one chunk frame's header as read: its format version, revision, its index among Count chunks of
    //   that revision and the payload length that follows; Valid false when the header is not a header of a format
    //   this reader knows (Version then 0).
    internal sealed class ChunkHeader
    {
        internal ChunkHeader(bool valid, int version, long revision, int index, int count, int payloadLength) { Valid = valid; Version = version; Revision = revision; Index = index; Count = count; PayloadLength = payloadLength; }
        internal bool Valid { get; }
        internal int Version { get; }
        internal long Revision { get; }
        internal int Index { get; }
        internal int Count { get; }
        internal int PayloadLength { get; }
    }

    // [Constraint] the result of folding whole committed revisions onto a record: the record after the last folded
    //   revision, that revision and its last chunk digest; Status other than Valid means nothing of this call is used.
    internal sealed class HistoryFold
    {
        internal HistoryFold(HistoryFrameStatus status, HistoryRecord record, long revision, string tailDigest) { Status = status; Record = record; Revision = revision; TailDigest = tailDigest; }
        internal HistoryFrameStatus Status { get; }
        internal HistoryRecord Record { get; }
        internal long Revision { get; }
        internal string TailDigest { get; }
    }

    // [Constraint] one fully validated revision, before either full-array application or closed selection. Failure
    //   retains no decoded binding, delta or digest; no second codec is used by a different consumer.
    internal sealed class HistoryDecodedRevision
    {
        internal HistoryDecodedRevision(HistoryFrameStatus status, ExecutionBinding binding, long revision, string tailDigest, HistoryDelta delta, int nextOffset, long decodedBytes = 0, long retainedBytes = 0, HistoryRetainedParts parts = default(HistoryRetainedParts))
        { Status = status; Binding = binding; Revision = revision; TailDigest = tailDigest; Delta = delta; NextOffset = nextOffset; DecodedBytes = decodedBytes; RetainedBytes = retainedBytes; Parts = parts; }
        internal HistoryFrameStatus Status { get; }
        internal ExecutionBinding Binding { get; }
        internal long Revision { get; }
        internal string TailDigest { get; }
        internal HistoryDelta Delta { get; }
        internal int NextOffset { get; }
        internal long DecodedBytes { get; }
        internal long RetainedBytes { get; }
        internal HistoryRetainedParts Parts { get; }
    }

    // [Constraint] whether a proposed chunk sequence is exactly one valid revision chained to its predecessor, and the
    //   digest of its last chunk.
    internal sealed class ChunkScan
    {
        internal ChunkScan(bool valid, string tailDigest) { Valid = valid; TailDigest = tailDigest; }
        internal bool Valid { get; }
        internal string TailDigest { get; }
    }
}
