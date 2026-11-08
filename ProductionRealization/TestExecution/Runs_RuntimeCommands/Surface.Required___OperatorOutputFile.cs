//◆ Create one exact report or extracted range without replacing an existing output.
//◆ Best-known arts: create-new publication; owned resource lifetime.
//◇ Minimal sufficiency: one output owner covers directory checks, bytes, flush and actual close.
using System.IO;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IOperatorOutputFile
    {
        //◆ Only a complete no-replace move observed in the original cut returns Written.
        //◆ An owned partial scratch stays with Retire. A complete move observed late is preserved.
        OutputWriteStatus CreateNew(string directory, string fileName, ImmutableArray<byte> bytes,
            MonotonicCut cut, CancellationToken cancellation);

        //◆ Borrow the positioned source only for this call, reading at most length. The caller retains its handle.
        OutputWriteStatus CreateNew(string directory, string fileName, FileStream source, long length,
            int bufferBytes, MonotonicCut cut, CancellationToken cancellation);
        OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    internal enum OutputWriteStatus { Written, AlreadyExists, Invalid, Unavailable, Expired, Cancelled }
}
