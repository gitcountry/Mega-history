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
        internal Action OnDelivery { get; set; }
        internal CatalogRead ReadAnswer { get; set; }
        internal MonotonicCut LastCut { get; private set; }
        internal TimeSpan LastObservedElapsed { get; private set; }
        internal CutEnd LastObservedEnd { get; private set; }
        internal Exception NextFault { get; set; }

        public CatalogRead Read(StorageRoot root, string afterKey, int maxItems, long maxBytes, long maxOwnedBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _reads);
            LastCut = cut;
            CatalogRead stopped = Stopped(cut, cancellation);
            if (stopped != null) return stopped;
            OnRead();
            if (NextFault != null)
            {
                Exception fault = NextFault;
                NextFault = null;
                throw fault;
            }
            stopped = Stopped(cut, cancellation);
            if (stopped != null) return stopped;
            CatalogRead answer = ReadAnswer ?? new CatalogRead(CatalogListingStatus.IndexAbsent,
                ImmutableArray<CatalogEntryObservation>.Empty, true);
            // [Constraint] The read was qualified at the observation above. Delivery may be delayed afterwards;
            //   this callback controls that interval, not a fake observation inside the caller's pure paging rules.
            if (OnDelivery != null) OnDelivery();
            return answer;
        }

        private CatalogRead Stopped(MonotonicCut cut, CancellationToken cancellation)
        {
            LastObservedElapsed = _time.GetElapsedTime(cut.EntryTimestamp);
            CutEnd end = cut.End(LastObservedElapsed, cancellation.IsCancellationRequested);
            LastObservedEnd = end;
            if (end == CutEnd.None) return null;
            return new CatalogRead(end == CutEnd.Expired ? CatalogListingStatus.Expired : CatalogListingStatus.Unavailable,
                ImmutableArray<CatalogEntryObservation>.Empty, false);
        }

        public CatalogWrite Append(WriterGrant grant, CatalogItem item, MonotonicCut cut, CancellationToken cancellation)
        { throw new InvalidOperationException("this enumeration course never appends"); }
    }
}
