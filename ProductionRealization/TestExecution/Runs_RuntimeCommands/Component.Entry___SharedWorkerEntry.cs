// ◆ The exact-kick shared-worker startup helper and its once-selected process linger.
using System;
using System.Globalization;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Settles_ExecutionObligations;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static partial class RuntimeCommandEntry
    {
        // [Constraint] Accept exactly WorkerLaunchTerms' unchanged vector/refusal rule before any construction; no
        //   malformed-vector census fallback. Compose one CreateSharedWorker root with Main's one clock/context.
        //   Before RunDispatch, read only its exact kicked binding through the already-constructed ExecutionRead offer:
        //   a bounded Summary selection with the configured settlement read page/work budgets and one original
        //   finite cut from deployment.ReconciliationBudget. Progress is never policy; release every issued cursor.
        //   Select IdleBound once from that binding's resolved frozen Policy.Terms.Admission.WorkerIdleBound, when
        //   valid nonnegative finite terms were actually read. Otherwise use PRODUCT's 60000-ms operational default
        //   and disclose the selection origin/reason. Never reread the deployed policy, select an arbitrary census row,
        //   override a frozen term, or create a second environment knob. This is process linger, not any job's expiry;
        //   pending/unknown or CPU-paused work still prevents idle exit and dispatch still performs its final census.
        //   A memory-only cursor release failure is disclosed separately and never overrides an established term.
        //   Pass the required positive finite ReconciliationBudget unchanged to RunDispatchRequest, with configured
        //   WaiterBound and that selection. After the one RunDispatch returns, retain its summary and enter the
        //   arranged Processes, Video, Qualification exit. Summary/Idle is not physical retirement or settlement.
        // [Constraint] Exit code, after retirement: 0 when dispatch ended Idle or found a waiter already present, 1 for
        //   any other DispatchExit, no summary or a throw; it never says what was settled.
        private static class SharedWorkerEntry
        {
            internal static int Run(string[] arguments, RuntimeDeployment deployment, TimeProvider time)
            {
                if (arguments.Length != 4 || arguments[0] != WorkerLaunchTerms.SharedWorkerMode) return Refuse("shared worker takes exactly the mode, root, execution and activation");
                if (arguments[1].Length == 0 || arguments[2].Length == 0 || arguments[3].Length == 0) return Refuse("shared worker root, execution and activation must be nonempty");
                if (!OperatorArgumentText.ExecutionId(arguments[2])) return Refuse("shared worker EXECUTION is not a valid ExecutionId");
                if (!string.Equals(arguments[1], deployment.DataRoot)) return Refuse("shared worker root differs from " + RuntimeDeployment.DataRootSetting);
                var root = new StorageRoot(deployment.DataRoot);
                var kicked = new ExecutionBinding(root, arguments[2], arguments[3]);
                SharedWorkerOffer worker;
                IProcessExit exit;
                ObligationsEntryOptions options;
                try
                {
                    Guid context = RuntimeHostComposition.CreateClockContextSource().Acquire();
                    options = Obligations(deployment, root, context, time);
                    worker = RuntimeHostComposition.CreateSharedWorker(options);
                    exit = RuntimeHostComposition.CreateSharedWorkerExit(worker, time, deployment.RetirementBudget, Report);
                }
                catch (Exception) { return Refuse("shared-worker construction threw before dispatch admission"); }
                int code = 1;
                try
                {
                    WorkerLingerSelection linger = RuntimeHostComposition.CreateWorkerLingerSelection(worker.ExecutionRead, time).Select(kicked, deployment.ReconciliationBudget,
                        options.Obligations.ReadPageBudget, options.Obligations.ReadWorkBudget);
                    if (linger.UnconfirmedReleases != 0) Report("worker linger cursor release threw; " + linger.UnconfirmedReleases.ToString(CultureInfo.InvariantCulture) + " call(s) did not confirm cleanup");
                    Report("worker linger " + (linger.Bound.Ticks / TimeSpan.TicksPerMillisecond).ToString(CultureInfo.InvariantCulture) + " ms, origin " + linger.Origin + ": " + linger.Reason);
                    DispatchSummary summary = worker.Dispatch.RunDispatch(new RunDispatchRequest(root, linger.Bound, deployment.WorkerWaiterBudget, deployment.ReconciliationBudget, kicked), CancellationToken.None);
                    if (summary != null)
                    {
                        Report("dispatch ended " + summary.Exit + ", reconciliation attempts " +
                            (summary.Reconciled.HasValue ? summary.Reconciled.Value.ToString(CultureInfo.InvariantCulture) : "unknown") +
                            ", last sweep pending " + (summary.LastSweepPending.HasValue ? summary.LastSweepPending.Value.ToString(CultureInfo.InvariantCulture) : "unknown"));
                        if (summary.Exit == DispatchExit.Idle || summary.Exit == DispatchExit.WaiterAlreadyPresent) code = 0;
                    }
                }
                catch (Exception) { Report("shared worker dispatch threw; exit 1 after retirement"); }
                finally { exit.AwaitRetired(); }
                return code;
            }

        }
    }
}
