// ◆ The operator report file this entry requires: created new under the requested directory, never over an existing
//   report.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IFinalWaitReportFile
    {
        // [Constraint] creates directory\fileName with exactly content, failing rather than replacing an existing file
        //   (AlreadyExists); Written only once the bytes are durably written and the handle closed; never deletes or
        //   edits a report.
        ReportWrite CreateNew(string directory, string fileName, byte[] content, MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum ReportWrite { Written, AlreadyExists, Unavailable, Expired }
}
