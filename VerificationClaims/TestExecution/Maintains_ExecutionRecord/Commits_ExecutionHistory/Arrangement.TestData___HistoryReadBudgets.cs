// ◆ Explicit small controlled-fixture budgets; no shipping, VM or universal memory profile.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal static class HistoryReadBudgets
    {
        internal static HistoryMemoryLimits Small()
        {
            return new HistoryMemoryLimits(new ExecutionReadAdmissionLimits(2, 8 * 1024 * 1024, 16 * 1024 * 1024,
                128 * 1024, 2 * 1024 * 1024, TimeSpan.FromMinutes(2)), 64, 4, 1024 * 1024, 16 * 1024 * 1024, 64 * 1024 * 1024);
        }
        internal static ExecutionReadPageBudget Page() { return new ExecutionReadPageBudget(128, 4 * 1024 * 1024); }
        internal static ExecutionReadWorkBudget Work() { return new ExecutionReadWorkBudget(1024 * 1024, 64); }
    }
}
