// ◆ The operator exact-recovery helper: one admitted kick, its observed attempt and its owned exit.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Settles_ExecutionObligations;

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
        // [Constraint] A Kick that throws is reported and exits 1 after retirement: no admission is established.
        private static class RecoveryEntry
        {
            internal static int Run(string[] arguments, RuntimeDeployment deployment, TimeProvider time)
            {
                if (arguments.Length != 3) return Refuse("recovery takes exactly --mega-recover EXECUTION ACTIVATION");
                if (!OperatorArgumentText.ExecutionId(arguments[1])) return Refuse("recovery EXECUTION is not a valid ExecutionId");
                if (arguments[2].Length == 0) return Refuse("recovery ACTIVATION must be nonempty");
                var root = new StorageRoot(deployment.DataRoot);
                var binding = new ExecutionBinding(root, arguments[1], arguments[2]);
                RecoveryOffer recovery;
                IProcessExit exit;
                try
                {
                    Guid context = RuntimeHostComposition.CreateClockContextSource().Acquire();
                    recovery = RuntimeHostComposition.CreateRecovery(Obligations(deployment, root, context, time));
                    exit = RuntimeHostComposition.CreateRecoveryExit(recovery, time, deployment.RetirementBudget, Report);
                }
                catch (Exception) { return Refuse("recovery construction threw before kick admission"); }
                int code = 1;
                try
                {
                    KickAnswer admission = recovery.Kick.Kick(new KickRequest(binding));
                    Report("recovery kick admission " + admission + "; an admitted kick is not settlement");
                    if (admission == KickAnswer.Enqueued) code = 0;
                }
                catch (Exception) { Report("recovery kick threw; nothing is known admitted, exit 1 after retirement"); }
                finally { exit.AwaitRetired(); }
                return code;
            }
        }
    }
}
