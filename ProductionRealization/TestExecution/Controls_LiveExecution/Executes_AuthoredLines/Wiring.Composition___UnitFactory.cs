//◆ Inert wiring of this unit's own components.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    //◆ used only by Controls_LiveExecution's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        //◆ the one-line-at-a-time protocol; `read` is the record's execution read, for the line's
        //◆  permission-free read-back of its own committed command.
        public static ILineExecution Create(IExecutionHistoryRecord history, IExecutionRead read, IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, TimeProvider time, ExecutionReadPageBudget readPageBudget, ExecutionReadWorkBudget readWorkBudget)
        {
            return new AuthoredLineProtocol(history, read, sessions, effects, capture, time, readPageBudget, readWorkBudget);
        }
    }
}
