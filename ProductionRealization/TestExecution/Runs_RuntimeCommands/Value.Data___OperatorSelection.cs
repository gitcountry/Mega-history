//◆ Parsed operator selection before Record discovers the original logical binding at the physical read root.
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
    internal sealed class OperatorSelection
    {
        public OperatorSelection(
            ReviewView view,
            OutputFormat format,
            string executionId,
            string activationId,
            ExternalReferences externalReferences,
            ReviewFilter filter,
            int maximumItems,
            long maximumBytes,
            string after,
            ArtifactRole artifactRole,
            string artifactIdentity,
            string representation,
            string qualificationRule,
            ContentBinding content,
            long offset,
            string outputPath)
        {
            View = view;
            Format = format;
            ExecutionId = executionId;
            ActivationId = activationId;
            ExternalReferences = externalReferences;
            Filter = filter;
            MaximumItems = maximumItems;
            MaximumBytes = maximumBytes;
            After = after;
            ArtifactRole = artifactRole;
            ArtifactIdentity = artifactIdentity;
            Representation = representation;
            QualificationRule = qualificationRule;
            Content = content;
            Offset = offset;
            OutputPath = outputPath;
        }
        public ReviewView View { get; }
        public OutputFormat Format { get; }
        public string ExecutionId { get; }
        public string ActivationId { get; }
        public ExternalReferences ExternalReferences { get; }
        public ReviewFilter Filter { get; }
        public int MaximumItems { get; }
        public long MaximumBytes { get; }
        public string After { get; }
        public ArtifactRole ArtifactRole { get; }
        public string ArtifactIdentity { get; }
        public string Representation { get; }
        public string QualificationRule { get; }
        public ContentBinding Content { get; }
        public long Offset { get; }
        public string OutputPath { get; }
    }
    internal sealed class RequestedExecution
    {
        public RequestedExecution(string executionId, string activationId)
        { ExecutionId = executionId; ActivationId = activationId; }
        public string ExecutionId { get; }
        public string ActivationId { get; }
    }
    internal sealed class RuntimeInvocation
    {
        public RuntimeInvocation(
            RuntimeMode mode,
            ImmutableArray<string> liveBootstrap,
            string kickedExecution,
            string kickedActivation,
            string workerRootArgument,
            TimeSpan? workerIdleBound,
            OperatorSelection operatorSelection,
            ImmutableArray<RequestedExecution> waitSelection,
            TimeSpan waitBudget,
            TimeSpan waitPoll,
            string reportFile)
        {
            Mode = mode;
            LiveBootstrap = liveBootstrap;
            KickedExecution = kickedExecution;
            KickedActivation = kickedActivation;
            WorkerRootArgument = workerRootArgument;
            WorkerIdleBound = workerIdleBound;
            Operator = operatorSelection;
            WaitSelection = waitSelection;
            WaitBudget = waitBudget;
            WaitPoll = waitPoll;
            ReportFile = reportFile;
        }
        public RuntimeMode Mode { get; }
        public ImmutableArray<string> LiveBootstrap { get; }
        public string KickedExecution { get; }
        public string KickedActivation { get; }
        //◆ The shared-worker ROOT argument, retained only for RunWorker's later comparison against the
        //◆  configured canonical origin root; never read, overridden or compared here.
        public string WorkerRootArgument { get; }
        public TimeSpan? WorkerIdleBound { get; }
        public OperatorSelection Operator { get; }
        public ImmutableArray<RequestedExecution> WaitSelection { get; }
        public TimeSpan WaitBudget { get; }
        public TimeSpan WaitPoll { get; }
        public string ReportFile { get; }
    }
}
