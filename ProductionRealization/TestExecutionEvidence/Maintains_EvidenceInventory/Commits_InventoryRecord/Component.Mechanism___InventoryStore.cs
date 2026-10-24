// ◆ Holds an Enforces_SingleExecutionWriter write tail across each owned storage operation and disposes it after the
//   native work joined.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class InventoryStore : IInventoryStore
    {
        internal InventoryStore(StorageRoot root, IExecutionWriteTail writeTail, TimeProvider time) { throw new NotImplementedException(); }
        public StoredInventory Read(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public StoreOutcome Replace(WriterGrant grant, ExecutionBinding binding, long expectedRevision, byte[] content, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public StoreOutcome WritePayload(WriterGrant grant, ExecutionBinding binding, string itemId, ImmutableArray<byte> bytes, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public StoreOutcome AdoptScratch(WriterGrant grant, ExecutionBinding binding, string itemId, string scratchLocator, ContentBinding expected, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public StoreOutcome DeletePayload(WriterGrant grant, ExecutionBinding binding, string itemId, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public StoredSeries ReadSeries(ExecutionBinding binding, long fromIndex, int maxItems, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public StoreOutcome RemoveUnreferenced(WriterGrant grant, ExecutionBinding binding, string writeIdentity, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public StoredWrites ListWrites(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public StoredPayload ReadPayload(ExecutionBinding binding, string itemId, long offset, long maxBytes, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
