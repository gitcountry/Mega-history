// ◆ Owed setup arrangement for Controls_OwnedProcesses: nothing is built yet; nameof subjects are compile-bound intent,
//   not coverage.

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses
{
    // [Constraint] Composes this box through its public factory (owed).
    internal static class ControlsOwnedProcessesSetup
    {
        internal static void Compose()
        {
            _ = nameof(global::Mega.TestExecution.Controls_OwnedProcesses.OwnedProcessesBox);
            throw new global::System.NotImplementedException("owed");
        }
    }
}
