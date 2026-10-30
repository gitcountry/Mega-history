// ◆ Construction surface of unit Decides_ContinuationAndExecutionOutcome (box Maintains_ExecutionRecord): inert wiring
//   of its own components and Adapters.
using System;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    // [Constraint] used only by Maintains_ExecutionRecord's box composition, its own unit test and the unit test of
    //   Commits_ExecutionHistory through Create, whose every offer that unit's factory receives (boundary guard
    //   MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the continuation classification and the terminal election.
        public static void Create(out IClassification classification, out IOutcomeRules outcomes)
        {
            classification = new Classification();
            outcomes = new TerminalElection();
        }
    }
}
