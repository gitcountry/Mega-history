// ◆ Holds a tail across one write-flush-replace operation and disposes it only after the native work joined.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class HistoryStore : IHistoryStore
    {
        internal HistoryStore(StorageRoot root, IExecutionWriteTail writeTail, TimeProvider time) { throw new NotImplementedException(); }
        public StoredHistory Read(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public HistoryCommit Replace(WriterGrant grant, ExecutionBinding binding, long expectedRevision, byte[] content, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
