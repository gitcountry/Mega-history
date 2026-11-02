//◆ Folder-based execution discovery with bounded ordinal continuation and honest observed traversal.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public enum LocateStatus { Page, Partial, Refused, Unavailable, Expired, Cancelled }

    public sealed class ExecutionSelector
    {
        public ExecutionSelector(
            string executionId,
            ExternalReferences externalReferences)
        {
            ExecutionId = executionId;
            ExternalReferences = externalReferences;
        }
        public string ExecutionId { get; }
        public ExternalReferences ExternalReferences { get; }
    }
    public sealed class LocateContinuation
    {
        public LocateContinuation(
            string afterFolder,
            bool cleanSoFar)
        {
            AfterFolder = afterFolder;
            CleanSoFar = cleanSoFar;
        }
        public string AfterFolder { get; }
        public bool CleanSoFar { get; }
    }
    public sealed class LocateRequest
    {
        public LocateRequest(
            StorageRoot root,
            ExecutionSelector selector,
            int maximumItems,
            long maximumBytes,
            LocateContinuation after,
            MonotonicCut cut)
        {
            Root = root;
            Selector = selector;
            MaximumItems = maximumItems;
            MaximumBytes = maximumBytes;
            After = after;
            Cut = cut;
        }
        public StorageRoot Root { get; }
        public ExecutionSelector Selector { get; }
        public int MaximumItems { get; }
        public long MaximumBytes { get; }
        public LocateContinuation After { get; }
        public MonotonicCut Cut { get; }
    }
    public sealed class LocatedExecution
    {
        public LocatedExecution(
            ExecutionBinding binding,
            ActivationSnapshot activation,
            Readiness readiness)
        {
            Binding = binding;
            Activation = activation;
            Readiness = readiness;
        }
        public ExecutionBinding Binding { get; }
        public ActivationSnapshot Activation { get; }
        public Readiness Readiness { get; }
    }
    public sealed class LocateAnswer
    {
        public LocateAnswer(
            LocateStatus status,
            ImmutableArray<LocatedExecution> items,
            bool traversalComplete,
            LocateContinuation after,
            ImmutableArray<string> unreadableFolders)
        {
            Status = status;
            Items = items;
            TraversalComplete = traversalComplete;
            After = after;
            UnreadableFolders = unreadableFolders;
        }
        public LocateStatus Status { get; }
        public ImmutableArray<LocatedExecution> Items { get; }
        public bool TraversalComplete { get; }
        public LocateContinuation After { get; }
        public ImmutableArray<string> UnreadableFolders { get; }
    }
}
