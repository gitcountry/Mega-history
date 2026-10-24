// ◆ Owed setup arrangement for Observes_HostMachine: nothing is built yet; nameof subjects are compile-bound intent,
//   not coverage.

namespace Mega.Tests.TestExecution.Observes_HostMachine
{
    // [Constraint] Composes this box through its public factory (owed).
    internal static class ObservesHostMachineSetup
    {
        internal static void Compose()
        {
            _ = nameof(global::Mega.TestExecution.Observes_HostMachine.HostMachineBox);
            throw new global::System.NotImplementedException("owed");
        }
    }
}
