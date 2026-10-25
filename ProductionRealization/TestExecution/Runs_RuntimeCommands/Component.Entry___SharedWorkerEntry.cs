// ◆ The shared-worker command-line entry: accepts only the kick's startup vector, runs one dispatch and exits through
//   the process-exit protocol.
using System;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] Protocol: Run: accept exactly the startup vector declared on
    //   Settles_ExecutionObligations.WorkerLaunchTerms, under its refusal rule (a malformed or extra vector, or one
    //   whose root differs from this Entry's configured root, is refused visibly with exit code 2 before any
    //   construction, dispatch, census, reconciliation or encoding). Otherwise compose through
    //   RuntimeHostComposition.CreateSharedWorker with this Entry's typed deployment configuration, which also supplies
    //   RunDispatchRequest.ReconciliationBudget (required, positive, finite; no default), call RunDispatch with the
    //   decoded kicked binding, and leave through the existing process-exit protocol for the shared worker.
    internal static class SharedWorkerEntry
    {
        internal static int Run(string[] arguments) { throw new NotImplementedException(); }
    }
}
