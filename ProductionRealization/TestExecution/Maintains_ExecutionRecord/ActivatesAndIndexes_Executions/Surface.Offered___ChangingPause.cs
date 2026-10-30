// ◆ The bounded pause between activation re-reads while the history is Changing, received by ActivationCatalog from
//   this unit's composition.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal interface IChangingPause
    {
        // [Constraint] returns once one bounded interval has elapsed on the supplied clock, the cut has lapsed or the
        //   caller withdrew, whichever comes first; it decides nothing and never extends the cut, and the caller checks
        //   elapsed time again before its next read.
        void Pause(MonotonicCut cut, CancellationToken cancellation);
    }
}
