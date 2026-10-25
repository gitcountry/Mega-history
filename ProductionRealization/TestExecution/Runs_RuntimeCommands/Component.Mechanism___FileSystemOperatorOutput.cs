// ◆ Creates one new report or verified extraction file and owns its physical native write/close exit.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal sealed class FileSystemOperatorOutput : IOperatorOutputFile
    {
        internal FileSystemOperatorOutput(TimeProvider time) { throw new NotImplementedException(); }
        public OperatorOutputWrite CreateNew(string directory, string fileName, byte[] content, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public OperatorOutputRetire Retire(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
