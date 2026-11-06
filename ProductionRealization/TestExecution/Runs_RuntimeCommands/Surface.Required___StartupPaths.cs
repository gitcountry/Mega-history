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
        //◆ The standard machine-wide CommonApplicationData location, admitted like any other configured path.
        //◆ It is resolved here because only this port may ask the platform where that folder is; the caller
        //◆ derives its own fixed child from the admitted answer and never creates or repairs either.
        StartupPathAnswer AdmitCommonApplicationData(MonotonicCut cut, CancellationToken cancellation);
        //◆ This program's own deployment directory, admitted the same way, for the same reason: only this port
        //◆ may ask the platform where this program is. The caller derives its own fixed child (the image a worker
        //◆ of this same program runs) from the admitted answer; no configured value names it.
        StartupPathAnswer AdmitOwnDeployment(MonotonicCut cut, CancellationToken cancellation);
        //◆ The one active editable evidence-policy file of the stage this program's package was deployed
        //◆ into, admitted the same way. Only this port may ask the platform where this program is and walk
        //◆ the deployment layout, so the stage is derived here from that admitted layout rather than from an
        //◆ image leaf or a per-run root, and the caller receives a path or an honest refusal. It is never
        //◆ created, repaired or defaulted: an absent file refuses exactly as a missing configured file did.
        StartupPathAnswer AdmitOwnStageSettings(MonotonicCut cut, CancellationToken cancellation);
        OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    internal sealed class StartupPathAnswer
    {
        public StartupPathAnswer(bool admitted, string canonicalPath, string reason)
        { Admitted = admitted; CanonicalPath = canonicalPath; Reason = reason; }
        public bool Admitted { get; }
        public string CanonicalPath { get; }
        public string Reason { get; }
    }
}
