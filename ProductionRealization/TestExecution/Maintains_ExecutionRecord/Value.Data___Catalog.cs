// ◆ Bounded discovery pages over accepted invocations.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public sealed class ExecutionSelector
    {
        public ExecutionSelector(string executionId, ExternalReferences externalReferences) { ExecutionId = executionId; ExternalReferences = externalReferences; }
        public string ExecutionId { get; }
        public ExternalReferences ExternalReferences { get; }
    }

    public sealed class CatalogContinuation
    {
        public CatalogContinuation(StorageRoot root, ExecutionSelector selector, string afterKey, int maxItems, long maxBytes, bool fromStart, bool cleanSoFar)
        { Root = root; Selector = selector; AfterKey = afterKey; MaxItems = maxItems; MaxBytes = maxBytes; FromStart = fromStart; CleanSoFar = cleanSoFar; }
        public StorageRoot Root { get; }
        public ExecutionSelector Selector { get; }
        // [Constraint] the last key this traversal listed; the order is ordinal by binding key.
        public string AfterKey { get; }
        public int MaxItems { get; }
        public long MaxBytes { get; }
        // [Constraint] the traversal began at the first key, and no earlier page of it observed a fault.
        public bool FromStart { get; }
        public bool CleanSoFar { get; }
    }

    public sealed class EnumerateRequest
    {
        public EnumerateRequest(StorageRoot root, ExecutionSelector selector, int maxItems, long maxBytes, CatalogContinuation continuation, MonotonicCut cut)
        { Root = root; Selector = selector; MaxItems = maxItems; MaxBytes = maxBytes; Continuation = continuation; Cut = cut; }
        public StorageRoot Root { get; }
        public ExecutionSelector Selector { get; }
        public int MaxItems { get; }
        public long MaxBytes { get; }
        public CatalogContinuation Continuation { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class CatalogItem
    {
        public CatalogItem(ExecutionBinding binding, ExternalReferences externalReferences) { Binding = binding; ExternalReferences = externalReferences; }
        public ExecutionBinding Binding { get; }
        public ExternalReferences ExternalReferences { get; }
    }

    public enum EnumerateStatus { Page, Partial, Refused, Unavailable, Expired, Cancelled }

    public sealed class EnumerateResult
    {
        public EnumerateResult(EnumerateStatus status, ImmutableArray<CatalogItem> items, bool traversalComplete, CatalogContinuation continuation, ImmutableArray<string> damagedKeys)
        { Status = status; Items = items; TraversalComplete = traversalComplete; Continuation = continuation; DamagedKeys = damagedKeys; }
        public EnumerateStatus Status { get; }
        public ImmutableArray<CatalogItem> Items { get; }
        // [Constraint] this observed traversal started at the first key, reached the end of its own listings and saw no
        //   fault on any page. It states nothing about membership at any instant: an execution activated during the
        //   traversal may be absent.
        public bool TraversalComplete { get; }
        public CatalogContinuation Continuation { get; }
        public ImmutableArray<string> DamagedKeys { get; }
    }
}
