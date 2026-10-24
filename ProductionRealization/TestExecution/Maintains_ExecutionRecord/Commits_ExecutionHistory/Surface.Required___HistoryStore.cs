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

    internal enum StoredHistoryStatus { Found, Absent, Corrupt, Incompatible, Foreign, Oversize, Unavailable, Expired }

    internal sealed class StoredHistory
    {
        internal StoredHistory(StoredHistoryStatus status, byte[] content) { Status = status; Content = content; }
        internal StoredHistoryStatus Status { get; }
        internal byte[] Content { get; }
    }

    // [Constraint] Expired: the cut lapsed before any native work was submitted, so nothing was done.
    internal enum HistoryCommitStatus { Committed, NotSubmitted, Conflict, EndedUnestablished, Stale, Closed, Oversize, Unavailable, Expired }

    internal sealed class HistoryCommit
    {
        internal HistoryCommit(HistoryCommitStatus status) { Status = status; }
        internal HistoryCommitStatus Status { get; }
    }
}
