//◆ Own paced shutdown observations and the join of the process root's actual activities.
//◆ Best-known arts: structured resource lifetime; supplied time.
//◇ Minimal sufficiency: a fixed concrete owner list has no per-resource wrapper, registry or background watcher.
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
    internal sealed class ProcessExit : IProcessExit
    {
        public ProcessExit(IScriptServer server, IRunControl run, IRecordControl record,
            IBrowserRetirement browser, IVideoRetirement video, IQualificationRetirement qualification,
            IKickRetirement kick, IRecovery recovery, IOwnedProcessesRetirement processes,
            ImmutableArray<IReviewRetirement> review, IReviewOutput output, IOperatorOutputFile outputFile,
            IStartupPaths paths, TimeProvider time, TimeSpan observationBudget)
        { throw new NotImplementedException(); }
        public void AwaitRetired()
        { throw new NotImplementedException(); }
    }
}
