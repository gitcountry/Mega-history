// ◆ Construction surface of unit Decides_CommandTransitions (box Maintains_ExecutionRecord): inert wiring of its own
//   components and Adapters.
using System;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    // [Constraint] used only by Maintains_ExecutionRecord's box composition (boundary guard MEGA003); each call builds
    //   new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the command-stage rules.
        public static ICommandRules Create()
        {
            return new CommandStages();
        }
    }
}
