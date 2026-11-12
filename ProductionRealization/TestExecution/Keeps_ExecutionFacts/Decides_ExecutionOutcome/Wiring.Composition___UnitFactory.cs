//◆ Scope: Construct the pure execution outcome rules exposed on the execution-facts API.
namespace Mega.TestExecution.Keeps_ExecutionFacts.Decides_ExecutionOutcome
{
    public static class UnitFactory
    {
        public static IExecutionOutcomeRules Create()
        { return new ExecutionOutcome(); }
    }
}
