//◆ Scope: Carries parsed runtime modes and their inputs, including review selection and final-wait requests.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;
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
            string outputPath,
            string homesFile = null,
            string home = null,
            int maximumFiles = 0)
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
            HomesFile = homesFile;
            Home = home;
            MaximumFiles = maximumFiles;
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
        public string HomesFile { get; }
        public string Home { get; }
        public int MaximumFiles { get; }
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
        //◆ Scope:
        //◆   Covers:     Carries the supplied ROOT for RunWorker's comparison with the configured canonical origin.
        //◆   Excludes:   Reading or overriding the configured origin.
        public string WorkerRootArgument { get; }
        public TimeSpan? WorkerIdleBound { get; }
        public OperatorSelection Operator { get; }
        public ImmutableArray<RequestedExecution> WaitSelection { get; }
        public TimeSpan WaitBudget { get; }
        public TimeSpan WaitPoll { get; }
        public string ReportFile { get; }
    }
}
