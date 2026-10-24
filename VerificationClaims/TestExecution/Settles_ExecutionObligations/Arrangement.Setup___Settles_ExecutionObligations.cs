// ◆ Owed setup arrangement for Settles_ExecutionObligations: nothing is built yet; nameof subjects are compile-bound
//   intent, not coverage.

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    // [Constraint] Composes this box through its public factory (owed).
    internal static class SettlesExecutionObligationsSetup
    {
        internal static void Compose()
        {
            _ = nameof(global::Mega.TestExecution.Settles_ExecutionObligations.ExecutionObligationsBox);
            throw new global::System.NotImplementedException("owed");
        }
    }
}
