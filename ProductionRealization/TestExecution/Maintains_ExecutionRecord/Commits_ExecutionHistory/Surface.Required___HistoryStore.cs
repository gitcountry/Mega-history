// ◆ Bounded read and conditional replacement of one history record.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] every call returns only after its native work has returned; the Adapter never abandons a native call
    //   when the cut lapses (A32: a stalled call returns late, it is not overtaken). The history gate is held across
    //   each call, so no later gated operation, such as CloseCommandRecording, can start while an admitted write still
    //   acts. EndedUnestablished means the native work returned without an established outcome; the history committer
    //   settles it by re-reading.
    internal interface IHistoryStore
    {
        StoredHistory Read(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);
        HistoryCommit Replace(WriterGrant grant, ExecutionBinding binding, long expectedRevision, byte[] content, MonotonicCut cut, CancellationToken cancellation);
    }

    // [Constraint] Found carries one whole valid frame of the binding, read in one native read. Foreign also covers a
    //   binding outside this store's root. Expired: the cut lapsed before the read began or by the time it returned,
    //   whatever it found; Unavailable: a native fault, or the caller withdrew. A read never repairs.
    internal enum StoredHistoryStatus { Found, Absent, Corrupt, Incompatible, Foreign, Oversize, Unavailable, Expired }

    internal sealed class StoredHistory
    {
        internal StoredHistory(StoredHistoryStatus status, byte[] content) { Status = status; Content = content; }
        internal StoredHistoryStatus Status { get; }
        internal byte[] Content { get; }
    }

    // [Constraint] Expired: the cut lapsed before any native work was submitted, so nothing was done. NotSubmitted:
    //   nothing was submitted either: the caller withdrew first, or the request was not admissible (a binding outside
    //   this root or unlike the grant's, or content that is not the valid frame of revision expectedRevision + 1).
    //   Conflict: the stored record is not at expectedRevision (or not a valid frame), and nothing was written.
    //   Committed: the new frame replaced the record, also when that finished after the cut lapsed. Unavailable: a
    //   native fault established that the record was not replaced.
    internal enum HistoryCommitStatus { Committed, NotSubmitted, Conflict, EndedUnestablished, Stale, Closed, Oversize, Unavailable, Expired }

    internal sealed class HistoryCommit
    {
        internal HistoryCommit(HistoryCommitStatus status) { Status = status; }
        internal HistoryCommitStatus Status { get; }
    }
}
