// ◆ The operator command-line entry for the final wait: parses the selection, calls IFinalWait, renders the report, has
//   it created through IFinalWaitReportFile, returns the exit.
using System;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] Protocol: RunFinalWait: parse the selection, budget and poll within PRODUCT's accepted ranges
    //   (malformed or out of range: exit 2, nothing waited); WaitForFinalization; render the report (each execution's
    //   readiness, pending jobs and reasons, failure) and create it through IFinalWaitReportFile under the requested
    //   directory; any answer but Written (AlreadyExists, Unavailable, Expired) is exit 2; otherwise the answer's exit
    //   (0, 1 or 3). The routine is bounded by the parsed budget plus the report write's own cut; it holds no native
    //   owner (the final-wait root reaches no qualification). The entry performs no file I/O itself.
    internal static class OperatorEntry
    {
        internal static int RunFinalWait(IFinalWait wait, IFinalWaitReportFile report, string[] arguments) { throw new NotImplementedException(); }
    }
}
