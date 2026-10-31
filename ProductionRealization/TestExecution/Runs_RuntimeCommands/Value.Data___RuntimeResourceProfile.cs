//◆ Actual row, fold, page, dispatch-window and output capacities; no estimated CLR memory graph.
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
    internal sealed class RuntimeResourceProfile
    {
        public RuntimeResourceProfile(
            long maximumRowBytes,
            ReviewReadLimits review,
            int dispatchWindowItems,
            int outputBufferBytes,
            long maximumOutputBytes)
        {
            MaximumRowBytes = maximumRowBytes;
            Review = review;
            DispatchWindowItems = dispatchWindowItems;
            OutputBufferBytes = outputBufferBytes;
            MaximumOutputBytes = maximumOutputBytes;
        }
        public long MaximumRowBytes { get; }
        public ReviewReadLimits Review { get; }
        public int DispatchWindowItems { get; }
        public int OutputBufferBytes { get; }
        public long MaximumOutputBytes { get; }
    }
}
