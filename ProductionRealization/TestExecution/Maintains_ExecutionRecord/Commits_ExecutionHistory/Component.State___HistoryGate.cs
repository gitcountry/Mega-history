// ◆ One class-G transition gate per execution, waited on within the operation's cut.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] Class G: held across HistoryCommitter's own pure rules and its own store Adapter operation,
    //   including the brief Enforces_SingleExecutionWriter admission inside it. Never held across a call into another
    //   box (except that admission), a callback or a wait on another gate. No nesting; HistoryCommitter never waits on
    //   InventoryCommitter's gate.
    internal sealed class HistoryGate
    {
        internal bool Enter(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        internal void Exit(ExecutionBinding binding) { throw new NotImplementedException(); }
    }
}
