// ◆ Neutral counters around the actual owned store; all data, cuts, native work and answers are forwarded unchanged.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class ObservedInventoryStore : IInventoryStore
    {
        private readonly IInventoryStore _inner;
        internal ObservedInventoryStore(IInventoryStore inner) { _inner = inner; }
        internal int RowScanBegins { get; private set; }
        internal int RowScanCompletes { get; private set; }
        internal int FrameScanBegins { get; private set; }
        internal int FrameScanCompletes { get; private set; }
        internal long MaxCallerHeld { get; private set; }
        internal long MaxCallerPlusNative { get; private set; }
        internal long ExaminedRowBytes { get; private set; }
        // Neutral rendezvous at the existing required call, before it is forwarded with its original arguments.
        internal System.Action FrameScanOpening { get; set; }
        internal long LastPayloadAllowance { get; private set; }
        public InventoryHeadRead ReadHead(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.ReadHead(binding, cut, cancellation);
        }
        public InventoryRegion ReadBytes(ExecutionBinding binding, InventoryHead head, long fromOffset, int maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.ReadBytes(binding, head, fromOffset, maxBytes, cut, cancellation);
        }
        public IInventoryFrameScan BeginFrameScan(ExecutionBinding binding, InventoryHead head, MonotonicCut cut, CancellationToken cancellation)
        {
            FrameScanBegins++;
            if (FrameScanOpening != null) FrameScanOpening();
            IInventoryFrameScan scan = _inner.BeginFrameScan(binding, head, cut, cancellation);
            return scan == null ? null : new FrameObservation(this, scan);
        }
        public IInventoryRowScan BeginRowScan(ExecutionBinding binding, InventoryHead head, long maxStateBytes, long maxDecodedRowBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            RowScanBegins++;
            IInventoryRowScan scan = _inner.BeginRowScan(binding, head, maxStateBytes, maxDecodedRowBytes, cut, cancellation);
            return scan == null ? null : new RowObservation(this, scan);
        }
        public InventoryRegion ReadRegion(ExecutionBinding binding, InventoryHead head, long fromOffset, long maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.ReadRegion(binding, head, fromOffset, maxBytes, cut, cancellation);
        }
        public InventoryCommit Commit(WriterGrant grant, ExecutionBinding binding, InventoryHead expected, byte[] frame, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.Commit(grant, binding, expected, frame, cut, cancellation);
        }
        public IInventorySealWrite BeginSeal(WriterGrant grant, ExecutionBinding binding, InventoryHead expected, long retirementHeaders, long maxStateBytes, MonotonicCut cut, CancellationToken cancellation, out InventoryCommitStatus? failure)
        {
            return _inner.BeginSeal(grant, binding, expected, retirementHeaders, maxStateBytes, cut, cancellation, out failure);
        }
        public StoreOutcome WritePayload(WriterGrant grant, ExecutionBinding binding, string generation, ImmutableArray<byte> bytes, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.WritePayload(grant, binding, generation, bytes, cut, cancellation);
        }
        public StoredPayload ReadPayload(ExecutionBinding binding, string generation, long offset, long maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.ReadPayload(binding, generation, offset, maxBytes, cut, cancellation);
        }
        public StoredPayloadPage ReadVerifiedPayload(ExecutionBinding binding, EvidenceReference item, long offset, long maxBytes, long maxStateBytes, long maxDecodedRowBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            LastPayloadAllowance = maxStateBytes;
            return _inner.ReadVerifiedPayload(binding, item, offset, maxBytes, maxStateBytes, maxDecodedRowBytes, cut, cancellation);
        }
        public StoreOutcome AdoptScratch(WriterGrant grant, ExecutionBinding binding, string generation, string scratchLocator, ContentBinding expected, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.AdoptScratch(grant, binding, generation, scratchLocator, expected, cut, cancellation);
        }
        public StoreOutcome DeletePayload(WriterGrant grant, ExecutionBinding binding, string generation, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.DeletePayload(grant, binding, generation, cut, cancellation);
        }
        public StoreOutcome RemoveUnreferenced(WriterGrant grant, ExecutionBinding binding, string generation, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.RemoveUnreferenced(grant, binding, generation, cut, cancellation);
        }
        public StoredWrites ListWrites(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.ListWrites(binding, cut, cancellation);
        }
        public StoredWrites ListWrites(ExecutionBinding binding, string after, long maxStateBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.ListWrites(binding, after, maxStateBytes, cut, cancellation);
        }
        public InventoryCommitStatus AppendSeries(WriterGrant grant, ExecutionBinding binding, InventoryHead expected, long acceptedEnd, byte[] record, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.AppendSeries(grant, binding, expected, acceptedEnd, record, cut, cancellation);
        }
        public StoredSeries ReadSeries(ExecutionBinding binding, long end, long fromOffset, long maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.ReadSeries(binding, end, fromOffset, maxBytes, cut, cancellation);
        }
        public StoredSeriesRegion ReadSeriesBytes(ExecutionBinding binding, long end, long fromOffset, int maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.ReadSeriesBytes(binding, end, fromOffset, maxBytes, cut, cancellation);
        }
        // Neutral rendezvous points: before the existing required call starts, and after it has returned, before its unchanged answer is returned.
        internal System.Action SeriesPageReading { get; set; }
        internal System.Action<StoredSeriesPage> SeriesPageReturned { get; set; }
        public StoredSeriesPage ReadSeriesPage(ExecutionBinding binding, long end, SampleSeriesReference pinned, bool requireEnd, long fromIndex, int maxItems, long maxStateBytes, long maxDecodedRowBytes, MonotonicCut cut, CancellationToken cancellation, SeriesBatchQuery batch = null)
        {
            if (SeriesPageReading != null) SeriesPageReading();
            StoredSeriesPage page = _inner.ReadSeriesPage(binding, end, pinned, requireEnd, fromIndex, maxItems, maxStateBytes, maxDecodedRowBytes, cut, cancellation, batch);
            if (SeriesPageReturned != null) SeriesPageReturned(page);
            return page;
        }
        private void RowStep(long caller, InventoryRowScanStep step)
        {
            if (caller > MaxCallerHeld) MaxCallerHeld = caller;
            long total = caller < 0 || step.RetainedBytes < 0 || caller > long.MaxValue - step.RetainedBytes ?
                long.MaxValue : caller + step.RetainedBytes;
            if (total > MaxCallerPlusNative) MaxCallerPlusNative = total;
            ExaminedRowBytes = step.BytesExamined > long.MaxValue - ExaminedRowBytes ? long.MaxValue : ExaminedRowBytes + step.BytesExamined;
            if (step.Status == InventoryRowScanStatus.Complete) RowScanCompletes++;
        }
        private sealed class RowObservation : IInventoryRowScan
        {
            private readonly ObservedInventoryStore _owner;
            private readonly IInventoryRowScan _inner;
            internal RowObservation(ObservedInventoryStore owner, IInventoryRowScan inner) { _owner = owner; _inner = inner; }
            public string Identity { get { return _inner.Identity; } }
            public InventoryRowScanStep Advance(long maxInputBytes, long callerHeldBytes, MonotonicCut cut, CancellationToken cancellation)
            { InventoryRowScanStep step = _inner.Advance(maxInputBytes, callerHeldBytes, cut, cancellation); _owner.RowStep(callerHeldBytes, step); return step; }
            public void Close() { _inner.Close(); }
        }
        private sealed class FrameObservation : IInventoryFrameScan
        {
            private readonly ObservedInventoryStore _owner;
            private readonly IInventoryFrameScan _inner;
            internal FrameObservation(ObservedInventoryStore owner, IInventoryFrameScan inner) { _owner = owner; _inner = inner; }
            public string Identity { get { return _inner.Identity; } }
            public InventoryFrameScanStep Advance(long maxInputBytes, MonotonicCut cut, CancellationToken cancellation)
            { InventoryFrameScanStep step = _inner.Advance(maxInputBytes, cut, cancellation); if (step.Status == InventoryFrameScanStatus.Complete) _owner.FrameScanCompletes++; return step; }
            public void Close() { _inner.Close(); }
        }
    }
}
