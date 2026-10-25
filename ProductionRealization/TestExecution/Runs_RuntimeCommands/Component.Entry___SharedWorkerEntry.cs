// ◆ The exact-kick shared-worker startup helper and its once-selected process linger.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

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
        private static class SharedWorkerEntry
        {
            internal static int Run(string[] arguments, RuntimeDeployment deployment, TimeProvider time) { throw new NotImplementedException(); }
            private static WorkerLingerSelection SelectLinger(IExecutionRead execution, ExecutionBinding kicked, TimeSpan readBudget, TimeProvider time) { throw new NotImplementedException(); }
        }
    }
}
