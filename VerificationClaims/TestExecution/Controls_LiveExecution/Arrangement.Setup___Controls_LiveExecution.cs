// ◆ Owed setup arrangement for Controls_LiveExecution: nothing is built yet; nameof subjects are compile-bound intent,
//   not coverage.

namespace Mega.Tests.TestExecution.Controls_LiveExecution
{
    // [Constraint] Composes this box through its public factory (owed).
    internal static class ControlsLiveExecutionSetup
    {
        internal static void Compose()
        {
            _ = nameof(global::Mega.TestExecution.Controls_LiveExecution.LiveExecutionBox);
            throw new global::System.NotImplementedException("owed");
        }
    }
}
