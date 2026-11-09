//◆ Scope:        Creates one exact report or extracted range without replacing an existing output.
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
        //◇ Meaning:
        //◇   From:       Written.
        //◇   Warrants:   A complete no-replace move was observed within the original cut.
        //◆ Duty:
        //◆   Actor:      Destination owner.
        //◆   Do:         Keep partial owned scratch for Retire and preserve a complete move observed late.
        OutputWriteStatus CreateNew(string directory, string fileName, ImmutableArray<byte> bytes,
            MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   When:       Borrowing a positioned source.
        //◆   Actor:      Destination owner.
        //◆   Do:         Read at most length during this call. Leave its handle with the caller.
        OutputWriteStatus CreateNew(string directory, string fileName, FileStream source, long length,
            int bufferBytes, MonotonicCut cut, CancellationToken cancellation);
        OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    internal enum OutputWriteStatus { Written, AlreadyExists, Invalid, Unavailable, Expired, Cancelled }
}
