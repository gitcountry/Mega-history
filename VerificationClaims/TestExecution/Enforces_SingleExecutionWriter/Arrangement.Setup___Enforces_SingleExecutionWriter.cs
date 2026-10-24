// ◆ Owed setup arrangement for Enforces_SingleExecutionWriter: nothing is built yet; nameof subjects are compile-bound
//   intent, not coverage.

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter
{
    // [Constraint] Composes this box through its public factory (owed).
    internal static class EnforcesSingleExecutionWriterSetup
    {
        internal static void Compose()
        {
            _ = nameof(global::Mega.TestExecution.Enforces_SingleExecutionWriter.SingleExecutionWriterBox);
            throw new global::System.NotImplementedException("owed");
        }
    }
}
