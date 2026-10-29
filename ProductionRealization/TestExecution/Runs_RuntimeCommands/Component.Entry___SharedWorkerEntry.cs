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
        //   ReadExecutionRequest(binding, 0, "", one fresh finite cut from deployment.ReconciliationBudget).
        //   Select IdleBound once from that binding's resolved frozen Policy.Terms.Admission.WorkerIdleBound, when
        //   valid nonnegative finite terms were actually read. Otherwise use PRODUCT's 60000-ms operational default
        //   and disclose the selection origin/reason. Never reread the deployed policy, select an arbitrary census row,
        //   override a frozen term, or create a second environment knob. This is process linger, not any job's expiry;
        //   pending/unknown or CPU-paused work still prevents idle exit and dispatch still performs its final census.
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
                try
                {
                    Guid context = RuntimeHostComposition.CreateClockContextSource().Acquire();
                    worker = RuntimeHostComposition.CreateSharedWorker(Obligations(deployment, root, context, time));
                    exit = RuntimeHostComposition.CreateSharedWorkerExit(worker, time, deployment.RetirementBudget, Report);
                }
                catch (Exception) { return Refuse("shared-worker construction threw before dispatch admission"); }
                int code = 1;
                try
                {
                    WorkerLingerSelection linger = SelectLinger(worker.ExecutionRead, kicked, deployment.ReconciliationBudget, time);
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

            private static WorkerLingerSelection SelectLinger(IExecutionRead execution, ExecutionBinding kicked, TimeSpan readBudget, TimeProvider time)
            {
                string reason;
                try
                {
                    var cut = Stamp(time, readBudget);
                    ReadExecutionResult read = execution.ReadExecution(new ReadExecutionRequest(kicked, 0, "", cut), CancellationToken.None);
                    ActivationSnapshot activation = read == null || read.Snapshot == null ? null : read.Snapshot.Activation;
                    FrozenPolicyResolution policy = activation == null ? null : activation.Policy;
                    if (read == null) reason = "the kicked binding's read gave no answer";
                    else if (read.Status != ReadExecutionStatus.Found) reason = "the kicked binding's read answered " + read.Status;
                    else if (policy == null) reason = "the kicked binding has no frozen policy";
                    else if (policy.Kind != FrozenPolicyKind.Resolved) reason = "the kicked binding's frozen policy is " + policy.Kind;
                    else if (policy.Terms == null || policy.Terms.Admission == null) reason = "the kicked binding's frozen policy has no admission terms";
                    else if (policy.Terms.Admission.WorkerIdleBound < TimeSpan.Zero || policy.Terms.Admission.WorkerIdleBound == TimeSpan.MaxValue) reason = "the kicked binding's frozen WorkerIdleBound is not a nonnegative finite span";
                    else return new WorkerLingerSelection(policy.Terms.Admission.WorkerIdleBound, WorkerLingerOrigin.KickedFrozenPolicy, "the kicked binding's frozen admission terms");
                }
                catch (Exception) { reason = "the kicked binding's read threw"; }
                return new WorkerLingerSelection(Milliseconds(WorkerLingerSelection.OperationalDefaultMilliseconds), WorkerLingerOrigin.OperationalDefault, reason);
            }
        }
    }
}
