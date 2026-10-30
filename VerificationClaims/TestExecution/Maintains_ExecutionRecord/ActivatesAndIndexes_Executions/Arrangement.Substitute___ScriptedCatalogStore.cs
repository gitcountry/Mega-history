// ◆ Scripted own-unit catalog store: answers appends and listings as set and records each call in a shared call log.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal sealed class ScriptedCatalogStore : ICatalogStore
    {
        private readonly List<string> _calls;
        internal ScriptedCatalogStore(List<string> calls) { _calls = calls; }

        internal CatalogWriteStatus AppendAnswer { get; set; } = CatalogWriteStatus.Committed;
        internal List<CatalogItem> Appended { get; } = new List<CatalogItem>();
        internal WriterGrant AppendGrant { get; private set; }
        internal Queue<CatalogRead> Listings { get; } = new Queue<CatalogRead>();
        internal List<string> ListedAfter { get; } = new List<string>();
        // [Constraint] when set, any call fails the case: the operation under test must not need the catalog.
        internal bool MustNotBeUsed { get; set; }

        public CatalogRead Read(StorageRoot root, string afterKey, int maxItems, long maxBytes, long maxOwnedBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            _calls.Add("catalog.read");
            if (MustNotBeUsed) throw new InvalidOperationException("the catalog was used");
            ListedAfter.Add(afterKey);
            return Listings.Dequeue();
        }

        public CatalogWrite Append(WriterGrant grant, CatalogItem item, MonotonicCut cut, CancellationToken cancellation)
        {
            _calls.Add("catalog.append");
            if (MustNotBeUsed) throw new InvalidOperationException("the catalog was used");
            AppendGrant = grant;
            Appended.Add(item);
            return new CatalogWrite(AppendAnswer);
        }

        internal static CatalogEntryObservation Entry(StorageRoot root, string executionId, ExternalReferences references)
        {
            return new CatalogEntryObservation(executionId, CatalogEntryOutcome.Read, CatalogEntryFormat.Encode(new CatalogItem(new ExecutionBinding(root, executionId, "act-" + executionId), references)));
        }

        internal static CatalogRead Listed(bool reachedEnd, params CatalogEntryObservation[] entries)
        {
            return new CatalogRead(CatalogListingStatus.Listed, ImmutableArray.Create(entries), reachedEnd);
        }
    }
}
