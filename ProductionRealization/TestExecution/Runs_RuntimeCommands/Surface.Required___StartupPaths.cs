//◆ Validate deployment locations and observe the actual native validation lifetime.
//◆ Best-known arts: least authority; resource ownership.
//◇ Minimal sufficiency: validate selected-mode paths without installation, root repair or directory guessing.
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
    internal interface IStartupPaths
    {
        StartupPathAnswer Admit(string path, bool directory, MonotonicCut cut, CancellationToken cancellation);
        OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    internal sealed class StartupPathAnswer
    {
        public StartupPathAnswer(bool admitted, string canonicalPath, string reason)
        { throw new NotImplementedException(); }
        public bool Admitted { get; }
        public string CanonicalPath { get; }
        public string Reason { get; }
    }
}
