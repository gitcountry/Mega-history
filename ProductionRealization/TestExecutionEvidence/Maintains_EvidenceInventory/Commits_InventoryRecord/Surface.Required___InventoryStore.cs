// ◆ The inventory record, payload files and adoption of a producer's scratch output; each mutation is one owned Adapter
//   operation.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] every call returns only after its native work has returned; the Adapter never abandons a native call
    //   when the cut lapses (A32: a stalled call returns late, it is not overtaken). InventoryCommitter holds its gate
    //   across each call, so a later gated operation, such as RetireProducer, cannot start while an admitted store
    //   operation still acts. EndedUnestablished means the native work returned without an established outcome; the
    //   owner settles it by re-reading.
    internal interface IInventoryStore
    {
        StoredInventory Read(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);
        StoreOutcome Replace(WriterGrant grant, ExecutionBinding binding, long expectedRevision, byte[] content, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] `bytes` is InventoryCommitter's own snapshot: the same array that was qualified before the gate.
        StoreOutcome WritePayload(WriterGrant grant, ExecutionBinding binding, string itemId, ImmutableArray<byte> bytes, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] Each mutation is one owned Adapter operation under a write tail the Adapter disposes after
        //   native completion. AdoptScratch copies the producer's scratch bytes into this record's storage; the
        //   producer's scratch stays the producer's to remove. Copies the producer's scratch file into this record's
        //   storage and re-hashes the copy: Committed only when its length and SHA-256 equal `expected` (the binding
        //   qualification checked before the gate); otherwise BindingMismatch, and the partial copy is removed by this
        //   operation or, if that removal fails or stalls, reported as CleanupOwed. The producer's scratch stays the
        //   producer's.
        StoreOutcome AdoptScratch(WriterGrant grant, ExecutionBinding binding, string itemId, string scratchLocator, ContentBinding expected, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] Committed only after the delete returned and absence was re-read; anything less is
        //   EndedUnestablished.
        // [Constraint] Precondition: only for a write identity a definitive read of the committed record proved
        //   unreferenced; never for a payload any committed item names. Payload files are named by their write
        //   identity, so no file is shared between items.
        StoreOutcome RemoveUnreferenced(WriterGrant grant, ExecutionBinding binding, string writeIdentity, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Precondition: bounded to this execution's own payload directory: the write identities present,
        //   for the seal step to find leftovers of a crashed process. Not a scan of any other path.
        StoredWrites ListWrites(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);

        StoreOutcome DeletePayload(WriterGrant grant, ExecutionBinding binding, string itemId, MonotonicCut cut, CancellationToken cancellation);
        StoredSeries ReadSeries(ExecutionBinding binding, long fromIndex, int maxItems, MonotonicCut cut, CancellationToken cancellation);
        StoredPayload ReadPayload(ExecutionBinding binding, string itemId, long offset, long maxBytes, MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum StoredInventoryStatus { Found, Absent, Corrupt, Incompatible, Foreign, Unavailable, Expired }

    internal sealed class StoredInventory
    {
        internal StoredInventory(StoredInventoryStatus status, byte[] content) { Status = status; Content = content; }
        internal StoredInventoryStatus Status { get; }
        internal byte[] Content { get; }
    }

    // [Constraint] BindingMismatch: adopted bytes differ from the qualified binding (the producer's file changed); a
    //   refusal, not a retryable storage fault. Expired: the cut lapsed before any native work was submitted, so
    //   nothing was done.
    internal enum StoreOutcomeStatus { Committed, AlreadyAbsent, NotSubmitted, Conflict, BindingMismatch, EndedUnestablished, Stale, Closed, Unavailable, Expired }

    internal sealed class StoreOutcome
    {
        internal StoreOutcome(StoreOutcomeStatus status, string writeIdentity, bool cleanupOwed) { Status = status; WriteIdentity = writeIdentity; CleanupOwed = cleanupOwed; }
        internal StoreOutcomeStatus Status { get; }
        // [Constraint] the payload file this operation wrote (or tried to); committed items reference payloads by it.
        internal string WriteIdentity { get; }
        // [Constraint] bytes this operation could not remove (a failed or stalled cleanup after BindingMismatch or an
        //   unconfirmed write): the duty stays with InventoryCommitter, bound to WriteIdentity, until a definitive read
        //   lets RemoveUnreferenced finish it.
        internal bool CleanupOwed { get; }
    }

    internal sealed class StoredWrites
    {
        internal StoredWrites(StoredPayloadStatus status, ImmutableArray<string> writeIdentities) { Status = status; WriteIdentities = writeIdentities; }
        internal StoredPayloadStatus Status { get; }
        internal ImmutableArray<string> WriteIdentities { get; }
    }

    internal sealed class StoredSeries
    {
        internal StoredSeries(StoredPayloadStatus status, byte[] page, long total) { Status = status; Page = page; Total = total; }
        internal StoredPayloadStatus Status { get; }
        internal byte[] Page { get; }
        internal long Total { get; }
    }

    internal enum StoredPayloadStatus { Read, Absent, Unavailable, Expired }

    internal sealed class StoredPayload
    {
        internal StoredPayload(StoredPayloadStatus status, byte[] bytes, long totalLength) { Status = status; Bytes = bytes; TotalLength = totalLength; }
        internal StoredPayloadStatus Status { get; }
        internal byte[] Bytes { get; }
        internal long TotalLength { get; }
    }
}
