// ◆ One index entry file per accepted activation, keyed by its binding; listed in ordinal key order.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal interface ICatalogStore
    {
        // [Constraint] lists entry files in ordinal key order strictly after afterKey (null = from the first key),
        //   reading at most maxItems entries and maxBytes of entry bytes, and stops early on a bound or a fault. Each
        //   listed key is reported once with its own outcome. The configured owner window can return fewer than the
        //   requested maximum without limiting stored membership. ReachedEnd means this listing observed no key after its
        //   last reported one. It is an observation of this call only: entries created or removed while a traversal
        //   pages are neither guaranteed nor excluded. Never repairs.
        // [Constraint] maxOwnedBytes is the remaining owner K allowance, never request authority. Admit the complete
        //   path/provider/window/raw/decoded/output overlap before enumeration construction; pressure is Unavailable
        //   without truncation or a claimed end. Transferred observations fit the same held allowance through paging.
        CatalogRead Read(StorageRoot root, string afterKey, int maxItems, long maxBytes, long maxOwnedBytes, MonotonicCut cut, CancellationToken cancellation);
        CatalogWrite Append(WriterGrant grant, CatalogItem item, MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum CatalogListingStatus { Listed, IndexAbsent, Unavailable, Expired }
    internal enum CatalogEntryOutcome { Read, Unreadable, Oversize }

    // [Constraint] one listed key and what reading its entry observed. Bytes is a native transfer buffer, present only
    //   for Read: the adapter hands it to the paging rules once and keeps no reference.
    internal sealed class CatalogEntryObservation
    {
        internal CatalogEntryObservation(string key, CatalogEntryOutcome outcome, byte[] bytes) { Key = key; Outcome = outcome; Bytes = bytes; }
        internal string Key { get; }
        internal CatalogEntryOutcome Outcome { get; }
        internal byte[] Bytes { get; }
    }

    internal sealed class CatalogRead
    {
        internal CatalogRead(CatalogListingStatus status, ImmutableArray<CatalogEntryObservation> entries, bool reachedEnd) { Status = status; Entries = entries; ReachedEnd = reachedEnd; }
        internal CatalogListingStatus Status { get; }
        internal ImmutableArray<CatalogEntryObservation> Entries { get; }
        internal bool ReachedEnd { get; }
    }

    internal enum CatalogWriteStatus { Committed, Existing, Conflict, EndedUnestablished, Closed, Unavailable, Expired }

    internal sealed class CatalogWrite
    {
        internal CatalogWrite(CatalogWriteStatus status) { Status = status; }
        internal CatalogWriteStatus Status { get; }
    }
}
