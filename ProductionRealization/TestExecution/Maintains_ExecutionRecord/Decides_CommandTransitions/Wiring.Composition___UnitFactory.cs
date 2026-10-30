// ◆ Inert construction of the command-stage rules.
using System;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    public static class UnitFactory
    {
        public static ICommandRules Create()
        {
            return new CommandStages();
        }
    }
}
