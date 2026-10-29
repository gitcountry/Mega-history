// ◆ The published head, bounded reads of the committed region, and one revision's chunked commit for one history.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] every call returns only after its native work has returned; the Adapter never abandons a native call
    //   when the cut lapses (A32: a stalled call returns late, it is not overtaken), checks elapsed time and withdrawal
    //   before each native submission, and classifies its answer elapsed-first at its actual end. The history gate is
    //   held across each call, so no later gated operation can start while an admitted commit still acts.
    //   EndedUnestablished means the native work returned without an established publication; the committer settles
    //   it by reading the head again.
    internal interface IHistoryStore
    {
        HistoryHeadRead ReadHead(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] whole revisions of the committed region from fromOffset (a revision boundary) up to head's
        //   EndOffset: at least one revision, then more while maxBytes allows; never a byte past EndOffset.
        HistoryChunks ReadChunks(ExecutionBinding binding, HistoryHead head, long fromOffset, long maxBytes, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] one whole bounded chunk frame, from a frame boundary, never beyond the captured end.
        //   Budget means the next frame cannot fit maxBytes; it is not damage and allocates no payload. All native
        //   reads join and honor the original cut before each submission. No whole-revision exception to maxBytes.
        HistoryChunks ReadFrames(ExecutionBinding binding, HistoryHead head, long fromOffset, long maxBytes, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] publishes revision expected.Revision + 1 from its chunk frames, chained to expected; a null
        //   expected means no head is published yet, and head(0) is published first. The grant's write tail covers this
        //   admitted mutating operation and its cleanup only. ReadHead and ReadChunks need no write grant and may run
        //   after release; a read never itself makes a new effect permission.
        HistoryCommit Commit(WriterGrant grant, ExecutionBinding binding, HistoryHead expected, byte[] chunks, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] admits the presented grant through the real write tail with no native work and releases that
        //   tail before returning (Admitted, Stale or Closed): the current-grant admission for a settlement that
        //   commits nothing but returns a permission.
        BeginTailStatus AdmitGrant(WriterGrant grant);

        // [Constraint] fresh opaque process/restart-distinct cursor text for this owner's memory; no storage,
        //   activity, handle or authority is issued. Unknown copied text is never a source fact.
        string NewReadToken();
    }

    // [Constraint] Found carries a valid head of the binding. Absent only when the history root is observed present and
    //   neither head nor log exists; a log without a head is Corrupt (it is refused, never deleted). Expired: the cut
    //   lapsed by the end of the call; Unavailable: a native fault or the caller withdrew.
    internal enum HistoryHeadStatus { Found, Absent, Corrupt, Incompatible, Foreign, Unavailable, Expired }

    internal sealed class HistoryHeadRead
    {
        internal HistoryHeadRead(HistoryHeadStatus status, HistoryHead head) { Status = status; Head = head; }
        internal HistoryHeadStatus Status { get; }
        internal HistoryHead Head { get; }
    }

    // [Constraint] Corrupt: the log is shorter than the published end, or a chunk header there is not valid. Content
    //   holds whole revisions only and ends at NextOffset.
    internal enum HistoryChunksStatus { Found, Corrupt, Unavailable, Expired, Budget }

    internal sealed class HistoryChunks
    {
        internal HistoryChunks(HistoryChunksStatus status, byte[] content, long nextOffset) { Status = status; Content = content; NextOffset = nextOffset; }
        internal HistoryChunksStatus Status { get; }
        internal byte[] Content { get; }
        internal long NextOffset { get; }
    }

    // [Constraint] Committed: the new head was published (by the rename or established by the re-read after a
    //   failed rename), also when that finished after the cut lapsed; Head is it. NotPublished: established that no
    //   revision of 1 or more was published (head(0) may have been; stopped at a lapse or withdrawal before
    //   publication, or the prior head re-read).
    //   NotSubmitted: nothing was submitted (inadmissible request). Conflict: the published head is not expected.
    //   Corrupt: committed-region damage (head missing beside a log, or a log shorter than the published end); nothing
    //   was changed. Unavailable: a native fault before publication. EndedUnestablished: publication unknown.
    internal enum HistoryCommitStatus { Committed, NotPublished, NotSubmitted, Conflict, Corrupt, EndedUnestablished, Stale, Closed, Oversize, Unavailable }

    internal sealed class HistoryCommit
    {
        internal HistoryCommit(HistoryCommitStatus status, HistoryHead head) { Status = status; Head = head; }
        internal HistoryCommitStatus Status { get; }
        internal HistoryHead Head { get; }
    }
}
