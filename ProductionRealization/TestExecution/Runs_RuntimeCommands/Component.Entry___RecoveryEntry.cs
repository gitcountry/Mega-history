// ◆ The operator exact-recovery helper: one admitted kick, its observed attempt and its owned exit.
using System;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static partial class RuntimeCommandEntry
    {
        // [Constraint] --mega-recover EXECUTION ACTIVATION names one binding under the configured logical root; refuse
        //   malformed/partial identity before construction. CreateRecovery only, Kick that exact binding once, then
        //   await its arranged KickRetirement and Processes exit. Render admission separately from the last attempt's
        //   creation and disposition. Enqueued is not settlement; no reconciliation, encoding or replay runs here.
        //   Exit 0 means the kick was admitted, 1 Busy/Closed, 2 invalid startup/input/output failure, only after owned
        //   physical retirement. Durable readiness/final wait, not this exit, says what the worker achieved.
        private static class RecoveryEntry
        {
            internal static int Run(string[] arguments, RuntimeDeployment deployment, TimeProvider time) { throw new NotImplementedException(); }
        }
    }
}
