//◆ Create one exact report or extracted range without replacing an existing output.
//◆ Best-known arts: create-new publication; owned resource lifetime.
//◇ Minimal sufficiency: one output owner covers directory checks, bytes, flush and actual close.
using System;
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
        //◆ Written requires actual flush and close within the original cut; a late or partial write remains owned
        //◆ through Retire.
        OutputWriteStatus CreateNew(string directory, string fileName, ImmutableArray<byte> bytes,
            MonotonicCut cut, CancellationToken cancellation);
        OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    internal enum OutputWriteStatus { Written, AlreadyExists, Invalid, Unavailable, Expired, Cancelled }
}
