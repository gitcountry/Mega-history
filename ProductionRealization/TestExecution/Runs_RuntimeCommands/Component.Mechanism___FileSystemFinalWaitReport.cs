// ◆ File-system creation of the operator's final-wait report: create-new only, no overwrite, no deletion.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal sealed class FileSystemFinalWaitReport : IFinalWaitReportFile
    {
        internal FileSystemFinalWaitReport(TimeProvider time) { throw new NotImplementedException(); }
        public ReportWrite CreateNew(string directory, string fileName, byte[] content, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
