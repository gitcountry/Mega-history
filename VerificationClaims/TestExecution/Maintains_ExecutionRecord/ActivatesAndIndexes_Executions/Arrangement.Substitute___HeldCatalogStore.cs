// ◆ Own-unit catalog collaborator with reached read/fault controls; it performs no native listing.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal sealed class HeldCatalogStore : ICatalogStore
    {
        private readonly TimeProvider _time;
        private int _reads;

        internal HeldCatalogStore(Action enter, TimeProvider time) { OnRead = enter; _time = time; }
        internal int Reads { get { return Volatile.Read(ref _reads); } }
        internal Action OnRead { get; set; }
        internal Exception NextFault { get; set; }

        public CatalogRead Read(StorageRoot root, string afterKey, int maxItems, long maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _reads);
            CatalogRead stopped = Stopped(cut, cancellation);
            if (stopped != null) return stopped;
            OnRead();
            if (NextFault != null)
            {
                Exception fault = NextFault;
                NextFault = null;
                throw fault;
            }
            return Stopped(cut, cancellation) ?? new CatalogRead(CatalogListingStatus.IndexAbsent,
                ImmutableArray<CatalogEntryObservation>.Empty, true);
        }

        private CatalogRead Stopped(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.None) return null;
            return new CatalogRead(end == CutEnd.Expired ? CatalogListingStatus.Expired : CatalogListingStatus.Unavailable,
                ImmutableArray<CatalogEntryObservation>.Empty, false);
        }

        public CatalogWrite Append(WriterGrant grant, CatalogItem item, MonotonicCut cut, CancellationToken cancellation)
        { throw new InvalidOperationException("this enumeration course never appends"); }
    }
}
