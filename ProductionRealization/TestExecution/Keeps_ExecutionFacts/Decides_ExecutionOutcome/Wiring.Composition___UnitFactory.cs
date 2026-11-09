//◆ Scope:        Construct the pure execution outcome rules exposed on the execution-facts API.
//◆ Best-known arts: dependency inversion; functional core.
//◇ Minimal sufficiency: callers receive one pure capability, never another unit's concrete type or factory.
namespace Mega.TestExecution.Keeps_ExecutionFacts.Decides_ExecutionOutcome
{
    public static class UnitFactory
    {
        public static IExecutionOutcomeRules Create()
        { return new ExecutionOutcome(); }
    }
}
