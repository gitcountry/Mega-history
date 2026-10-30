// ◆ This Entry's one exact-kick selection; a result reports cleanup observations separately from policy facts.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IWorkerLingerSelection
    {
        WorkerLingerSelection Select(ExecutionBinding kicked, TimeSpan readBudget,
            ExecutionReadPageBudget pageBudget, ExecutionReadWorkBudget workBudget);
    }
}
