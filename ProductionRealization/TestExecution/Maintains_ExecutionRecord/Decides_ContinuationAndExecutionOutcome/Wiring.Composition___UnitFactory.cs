//◆ Inert construction of the continuation classification and the terminal election.
using System;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    //◆ used only by Maintains_ExecutionRecord's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static void Create(out IClassification classification, out IOutcomeRules outcomes)
        {
            classification = new Classification();
            outcomes = new TerminalElection();
        }
    }
}
