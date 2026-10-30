// ◆ Inert construction of the command-stage rules.
using System;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    // [Constraint] used only by Maintains_ExecutionRecord's box composition (boundary guard MEGA003); each call builds
    //   new instances and forwards no operation.
    public static class UnitFactory
    {
        public static ICommandRules Create()
        {
            return new CommandStages();
        }
    }
}
