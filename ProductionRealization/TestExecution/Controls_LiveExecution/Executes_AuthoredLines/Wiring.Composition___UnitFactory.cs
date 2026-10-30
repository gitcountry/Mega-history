// ◆ Construction surface of unit Executes_AuthoredLines (box Controls_LiveExecution): inert wiring of its own
//   components and Adapters.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] used only by Controls_LiveExecution's box composition, its own unit test and the unit test of
    //   Conducts_ExecutionLifecycle through Create, whose every offer that unit's factory receives (boundary guard
    //   MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the one-line-at-a-time protocol; `read` is the record's execution read, for the line's
        //   permission-free read-back of its own committed command.
        public static ILineExecution Create(IExecutionHistoryRecord history, IExecutionRead read, IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, TimeProvider time, ExecutionReadPageBudget readPageBudget, ExecutionReadWorkBudget readWorkBudget)
        {
            return new AuthoredLineProtocol(history, read, sessions, effects, capture, time, readPageBudget, readWorkBudget);
        }
    }
}
