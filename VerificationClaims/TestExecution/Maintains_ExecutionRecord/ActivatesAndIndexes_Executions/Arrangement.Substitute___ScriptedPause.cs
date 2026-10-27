// ◆ Scripted Changing pause for the catalog's own tests: counts each pause and runs the case's action in its place.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal sealed class ScriptedPause : IChangingPause
    {
        internal int Pauses { get; private set; }
        // [Constraint] stands in for the elapsed interval, typically by moving the controlled clock.
        internal Action OnPause { get; set; }

        public void Pause(MonotonicCut cut, CancellationToken cancellation)
        {
            Pauses++;
            OnPause?.Invoke();
        }
    }
}
