//◆ Create one exact report or extracted range without replacing an existing output.
//◆ Best-known arts: create-new publication; owned resource lifetime.
//◇ Minimal sufficiency: one output owner covers directory checks, bytes, flush and actual close.
using System;
using System.IO;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.BrowserAutomation.Operates_BrowserSessions;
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
