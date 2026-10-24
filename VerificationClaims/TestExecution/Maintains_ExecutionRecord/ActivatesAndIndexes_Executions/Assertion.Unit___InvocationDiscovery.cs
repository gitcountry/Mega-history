// ◆ Discovery/activation observations at their own unit; the named cases remain owed, not executed discovery proof.
namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    public sealed class InvocationDiscoveryUnitTest
    {
        [global::Xunit.Fact]
        public void EnumerateExecutions_AnswersPartial_WhenKnownIndexEntryCannotBeRead()
        {
            _ = nameof(global::Mega.TestExecution.Maintains_ExecutionRecord.IInvocationRead.EnumerateExecutions);
            _ = nameof(global::Mega.TestExecution.Maintains_ExecutionRecord.EnumerateResult.TraversalComplete);
            throw new global::System.NotImplementedException("owed: U04; the own ICatalogStore substitute controls the known-entry fault. Partial names the unreadable key in DamagedKeys and the traversal is never TraversalComplete. This is a unit result, not proof of durable box discovery");
        }

        [global::Xunit.Fact]
        public void ReadActivation_AnswersFound_WhenHistoryFoundButCatalogUnavailable()
        {
            _ = nameof(global::Mega.TestExecution.Maintains_ExecutionRecord.IInvocationRead.ReadActivation);
            throw new global::System.NotImplementedException("owed: U04; verify routing to the received history Contract despite catalog unavailability. Real history durability is proved separately through public box reconstruction");
        }
    }
}
