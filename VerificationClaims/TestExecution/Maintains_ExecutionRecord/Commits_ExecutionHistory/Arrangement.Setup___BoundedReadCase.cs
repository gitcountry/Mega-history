// ◆ Owned in-memory store, received controlled time and actual history reader; every issued cursor is reclaimed.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;
using Mega.Tests.TestFacilities.Controls_TestTime;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class BoundedReadCase : IDisposable
    {
        private readonly List<ExecutionReadCursor> _issued = new List<ExecutionReadCursor>();
        internal readonly UndeliveredTimerClock Clock = new UndeliveredTimerClock();
        internal readonly HeldHistoryStore Store = new HeldHistoryStore();
        internal readonly ExecutionBinding Binding = HistorySpecimen.Binding("C:\\history-root", "exec-1");
        internal readonly HistoryCommitter Reader;
        internal readonly HistoryMemoryLimits Limits;
        internal HistoryHead Head;
        internal byte[] Log;

        internal BoundedReadCase(int commandCapacity = 64, int scans = 2, TimeSpan? lease = null, long retainedPerScan = 8 * 1024 * 1024)
        {
            var read = new ExecutionReadAdmissionLimits(scans, retainedPerScan, scans * 8L * 1024 * 1024,
                2 * 1024 * 1024, 8 * 1024 * 1024, lease ?? TimeSpan.FromMinutes(2));
            Limits = new HistoryMemoryLimits(read, commandCapacity, 4, 1024 * 1024, 32 * 1024 * 1024, 96 * 1024 * 1024);
            Reader = new HistoryCommitter(null, null, null, Store, Clock, 2 * 1024 * 1024, Limits);
        }
        internal void Seed(params HistoryDelta[] deltas)
        { Log = HistorySpecimen.Chain(Binding, deltas, out Head); Store.Replace(Binding, Head, Log); }
        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(10)); }
        internal ReadExecutionResult Read(ExecutionReadSelection selection, ExecutionReadCursor cursor = null,
            ExecutionReadPageBudget page = null, ExecutionReadWorkBudget work = null, ExecutionReadExpectation expectation = null,
            CancellationToken cancellation = default(CancellationToken))
        {
            ReadExecutionResult answer = Reader.ReadExecution(new ReadExecutionRequest(Binding, expectation, selection,
                page ?? HistoryReadBudgets.Page(), work ?? HistoryReadBudgets.Work(), cursor, Cut()), cancellation);
            if (answer.Progress != null) _issued.Add(answer.Progress.Continuation);
            if (answer.Page != null && answer.Page.Commands != null && answer.Page.Commands.Continuation != null) _issued.Add(answer.Page.Commands.Continuation);
            if (answer.Page != null && answer.Page.Lifecycle != null && answer.Page.Lifecycle.Continuation != null) _issued.Add(answer.Page.Lifecycle.Continuation);
            return answer;
        }
        internal ReadExecutionResult Finish(ExecutionReadSelection selection, ExecutionReadCursor cursor = null,
            ExecutionReadPageBudget page = null, ExecutionReadWorkBudget work = null, ExecutionReadExpectation expectation = null)
        {
            for (int step = 0; step < 256; step++)
            {
                ReadExecutionResult answer = Read(selection, cursor, page, work, expectation);
                if (answer.Status != ReadExecutionStatus.Scanning) return answer;
                cursor = answer.Progress.Continuation;
            }
            throw new InvalidOperationException("controlled read made no conclusion within its test watchdog");
        }
        public void Dispose() { foreach (ExecutionReadCursor cursor in _issued) Reader.ReleaseRead(cursor); }
    }
}
