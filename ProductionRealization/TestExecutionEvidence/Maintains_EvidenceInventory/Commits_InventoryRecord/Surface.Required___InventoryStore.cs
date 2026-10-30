// ◆ The inventory log's published head, bounded reads of its committed region, one revision's commit, and payload
//   files written and read by their generation.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] every call returns only after its native work has returned; the store never abandons a native call
    //   when the cut lapses (A32: a stalled call returns late, it is not overtaken), checks elapsed time and withdrawal
    //   against the original cut before each native submission, and classifies its answer elapsed-first at its actual
    //   end. InventoryCommitter holds its gate across each call, so a later gated operation, such as RetireProducer,
    //   cannot start while an admitted store operation still acts. EndedUnestablished means the native work returned
    //   without an established outcome; the owner settles it by reading the head again.
    // [Constraint] each mutation is admitted through the grant's write tail, which is held until every native call of
    //   the operation, its owned cleanup included, has returned. Reads need no grant and may run after release; a read
    //   is never a permission.
    // [Constraint] the store never creates its root: a write beneath a root that is not an existing directory is
    //   Unavailable.
    internal interface IInventoryStore
    {
        InventoryHeadRead ReadHead(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] at most maxBytes raw bytes from any offset within the observed committed head; no whole-frame
        //   minimum, byte past EndOffset, repair or integrity claim. Head is a trusted ReadHead observation, never a
        //   caller-authored pin. Bounds/cut precede allocation; NextOffset advances only by the returned bytes.
        InventoryRegion ReadBytes(ExecutionBinding binding, InventoryHead head, long fromOffset, int maxBytes,
            MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] frame-chain progress at this trusted observed head; no open native handle. Context identity
        //   creation joins under the original cut; null carries no context and the caller classifies its ended cut.
        //   The caller reserves its context/input/returned metadata graphs until Close acknowledges reclamation.
        //   A frame/hash conclusion is not body/binding/fold qualification or a usable inventory/source fact.
        IInventoryFrameScan BeginFrameScan(ExecutionBinding binding, InventoryHead head, MonotonicCut cut,
            CancellationToken cancellation);

        // [Constraint] managed-only structural/body/chain traversal at a trusted observed head. Provisional typed
        //   rows are not qualified fold/census facts. The committer completes the original fold laws, including
        //   duplicate append identities, before exposing facts or absence. Admission stays held through Close.
        IInventoryRowScan BeginRowScan(ExecutionBinding binding, InventoryHead head, long maxStateBytes,
            long maxDecodedRowBytes, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] whole frames of the committed region from `fromOffset` (a frame boundary) up to head.EndOffset:
        //   at least one, then more while `maxBytes` allows; never a byte past EndOffset. Each frame's length is
        //   admitted against head.EndOffset before its bytes are allocated.
        // [Constraint] Precondition: `head` is one ReadHead answered; the store trusts it and does not re-read the
        //   published head, so a head built by the caller could name unpublished bytes.
        InventoryRegion ReadRegion(ExecutionBinding binding, InventoryHead head, long fromOffset, long maxBytes, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] publishes revision expected.Revision + 1 from `frame`, which must be that revision chained to
        //   expected.TailDigest with a body that begins with exactly `binding`; expected is the genesis head when
        //   nothing is committed yet, and the empty head(0) is then published first. An expected head DecodeHead would
        //   not answer Valid, or another frame, is NotSubmitted before any native step.
        InventoryCommit Commit(WriterGrant grant, ExecutionBinding binding, InventoryHead expected, byte[] frame, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] a bounded streamed seal frame: rows arrive one at a time and the store allocates no
        //   whole-manifest row ledger. The caller qualifies/stamps the exact original census and emits every declared
        //   row in canonical order. The returned context owns only its body temporary, native control/hash buffers and
        //   write tail; maxStateBytes is reserved by the caller through actual Complete/Close. Failure is present only
        //   when no context returned.
        IInventorySealWrite BeginSeal(WriterGrant grant, ExecutionBinding binding, InventoryHead expected,
            long retirementHeaders, long maxStateBytes, MonotonicCut cut, CancellationToken cancellation,
            out InventoryCommitStatus? failure);

        // [Constraint] the payload file named `generation` holds exactly `bytes` (InventoryCommitter's own qualified
        //   snapshot) once Committed: written to an owned temporary, flushed, then renamed over the name, so the name
        //   is published only when the bytes are established. A temporary left by a lapse or failure is removed by
        //   this operation or reported CleanupOwed. Payload files are named by generation, so none is shared between
        //   items.
        StoreOutcome WritePayload(WriterGrant grant, ExecutionBinding binding, string generation, ImmutableArray<byte> bytes, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] at most `maxBytes` bytes from `offset`, with the file's whole length. Absent only when a read
        //   beneath this store's existing root established that no such payload file exists.
        StoredPayload ReadPayload(ExecutionBinding binding, string generation, long offset, long maxBytes, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] hashes the complete original payload through the same bytes from which it copies a bounded
        //   page. Found follows exact whole length/digest qualification, including after an early page match. The
        //   caller holds the stated shared allowance until actual native work and reply assembly join; Capacity is
        //   temporary pressure, never missing/corrupt payload. No whole payload buffer or open handle escapes.
        StoredPayloadPage ReadVerifiedPayload(ExecutionBinding binding, EvidenceReference item, long offset,
            long maxBytes, long maxStateBytes, long maxDecodedRowBytes, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Copies the producer's scratch file into this record's storage and re-hashes the copy:
        //   Committed only when its length and SHA-256 equal `expected` (the binding qualification checked before the
        //   gate); otherwise BindingMismatch, and the partial copy is removed by this operation or, if that removal
        //   fails or stalls, reported as CleanupOwed. The producer's scratch stays the producer's.
        StoreOutcome AdoptScratch(WriterGrant grant, ExecutionBinding binding, string generation, string scratchLocator, ContentBinding expected, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Committed only after the delete returned and absence was re-read beneath the existing root.
        //   AlreadyAbsent: the first payload observation established no name after the root was observed as an
        //   existing directory; this call submitted no delete. A failed, denied or indeterminate first observation
        //   is Unavailable; an unestablished delete/re-read is EndedUnestablished. Neither proves absence, and the
        //   bytes stay charged. No other outcome authorizes confirming removal.
        StoreOutcome DeletePayload(WriterGrant grant, ExecutionBinding binding, string generation, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Precondition: only for a generation a definitive read of the committed record proved
        //   unreferenced; never for a payload any committed item names.
        StoreOutcome RemoveUnreferenced(WriterGrant grant, ExecutionBinding binding, string generation, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Precondition: bounded to this execution's own payload directory: the generations present, for
        //   the seal step to find leftovers of a crashed process. Not a scan of any other path.
        StoredWrites ListWrites(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] bounded form of the same owned-directory listing: zero/one canonical filename, the first
        //   ordinal name strictly after `after`. No whole-directory array or retained enumerator. Read+Empty means
        //   this complete enumeration found no later name; unavailable/capacity never authorizes any removal.
        StoredWrites ListWrites(ExecutionBinding binding, string after, long maxStateBytes,
            MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] appends one series record past the accepted series end, under the grant's write tail: it
        //   re-reads the published head and acts only when that is `expected` (otherwise Conflict, or the head's own
        //   Corrupt, Foreign or Incompatible); a series file shorter than `acceptedEnd`, or missing while it is
        //   positive, is Corrupt, never extended. Bytes past `acceptedEnd` were never accepted and are dropped; then
        //   `record` is written there and flushed: Committed. Nothing is accepted here: the next revision pins the
        //   bytes. NotPublished: stopped at a lapse or withdrawal; Unavailable: a native fault. `record` must be one
        //   record of revision expected.Revision + 1 and expected a committed head (revision 1 or more), or
        //   NotSubmitted.
        // [Constraint] Precondition: `acceptedEnd` is the series end of the record folded to exactly `expected`.
        InventoryCommitStatus AppendSeries(WriterGrant grant, ExecutionBinding binding, InventoryHead expected, long acceptedEnd, byte[] record, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] whole series records from `fromOffset` (a record boundary) up to `end`, a pinned series end: at
        //   least one, then more while `maxBytes` allows; never a byte past `end`. Each record's length is admitted
        //   against `end` before its bytes are allocated. Absent only when no series file exists beneath this store's
        //   existing root; a file shorter than `end` or a header that is not a record's is Corrupt. Reads never repair.
        StoredSeries ReadSeries(ExecutionBinding binding, long end, long fromOffset, long maxBytes, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] raw bytes only, at most maxBytes and the native read step, at any offset in the trusted pinned
        //   series end, or a subregion proved not to exceed that original accepted upper end. No record minimum,
        //   byte past end, repair or integrity conclusion. The file's whole length is checked against this required
        //   region end before allocation; a shorter required region is Corrupt, absence remains Absent. An older
        //   pinned prefix need not require later bytes; its caller still validates its whole count/digest/revision.
        StoredSeriesRegion ReadSeriesBytes(ExecutionBinding binding, long end, long fromOffset, int maxBytes,
            MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] one page from a qualified original series pin. Reads/hashes the whole named prefix through
        //   that pin before returning samples; body decoding and hashing consume the same original bytes. No whole
        //   batch materialization. The caller holds maxStateBytes admission until this synchronous call returns;
        //   encoded buffers, decoding overlap and the complete returned nested sample graph fit it. Capacity is
        //   temporary admission failure, never a storage/absence conclusion. A live pin requires the exact end.
        StoredSeriesPage ReadSeriesPage(ExecutionBinding binding, long end, SampleSeriesReference pinned,
            bool requireEnd, long fromIndex, int maxItems, long maxStateBytes, long maxDecodedRowBytes,
            MonotonicCut cut, CancellationToken cancellation, SeriesBatchQuery batch = null);
    }

    // [Constraint] Found carries a valid head of the binding. Absent only when this store's root is observed to be a
    //   directory and neither head nor log exists; a log without a head, or a head temporary of revision 1 or more
    //   without a head, is Corrupt (refused, never deleted). Expired: the cut lapsed by the end of the call;
    //   Unavailable: a native fault or the caller withdrew.
    internal enum InventoryHeadStatus { Found, Absent, Corrupt, Incompatible, Foreign, Unavailable, Expired }

    internal sealed class InventoryHeadRead
    {
        internal InventoryHeadRead(InventoryHeadStatus status, InventoryHead head) { Status = status; Head = head; }
        internal InventoryHeadStatus Status { get; }
        internal InventoryHead Head { get; }
    }

    // [Constraint] Corrupt: the log is shorter than the published end, or a frame header there is not valid. Content
    //   holds whole frames only and ends at NextOffset.
    internal enum InventoryRegionStatus { Found, Corrupt, Unavailable, Expired }

    internal sealed class InventoryRegion
    {
        internal InventoryRegion(InventoryRegionStatus status, byte[] content, long nextOffset) { Status = status; Content = content; NextOffset = nextOffset; }
        internal InventoryRegionStatus Status { get; }
        internal byte[] Content { get; }
        internal long NextOffset { get; }
    }

    // [Constraint] Committed: the new head was published (by the rename, or established by the re-read after a failed
    //   rename), also when that finished after the cut lapsed; Head is it. NotPublished: established that the expected
    //   head is still the published one (stopped at a lapse or withdrawal before publication, or the prior head
    //   re-read). NotSubmitted: nothing was submitted (an inadmissible request). Conflict: the published head is not
    //   expected. Corrupt: committed-region damage (a head missing beside a log, or a log shorter than the published
    //   end); Foreign or Incompatible: the published head names another binding or version; in all three nothing
    //   was changed. Unavailable: a native fault before publication. EndedUnestablished: publication unknown.
    internal enum InventoryCommitStatus { Committed, NotPublished, NotSubmitted, Conflict, Corrupt, Foreign, Incompatible, EndedUnestablished, Stale, Closed, Unavailable }

    internal sealed class InventoryCommit
    {
        internal InventoryCommit(InventoryCommitStatus status, InventoryHead head) { Status = status; Head = head; }
        internal InventoryCommitStatus Status { get; }
        internal InventoryHead Head { get; }
    }

    // [Constraint] Committed: established. AlreadyAbsent: definitive initial absence under DeletePayload's constraint,
    //   not a delete by this call. NotPublished: established that the name was not published (an owned temporary is
    //   removed, or CleanupOwed). BindingMismatch: adopted bytes differ from the qualified binding (the
    //   producer's file changed); a refusal, not a retryable storage fault. EndedUnestablished: the outcome is unknown.
    internal enum StoreOutcomeStatus { Committed, AlreadyAbsent, NotPublished, NotSubmitted, BindingMismatch, EndedUnestablished, Stale, Closed, Unavailable }

    internal sealed class StoreOutcome
    {
        internal StoreOutcome(StoreOutcomeStatus status, string writeIdentity, bool cleanupOwed) { Status = status; WriteIdentity = writeIdentity; CleanupOwed = cleanupOwed; }
        internal StoreOutcomeStatus Status { get; }
        // [Constraint] the payload generation this operation wrote (or tried to); committed items reference payloads by
        //   it.
        internal string WriteIdentity { get; }
        // [Constraint] bytes this operation could not remove (a failed or stalled cleanup): the duty stays with
        //   InventoryCommitter, bound to WriteIdentity, until a definitive read lets RemoveUnreferenced finish it.
        internal bool CleanupOwed { get; }
    }

    internal sealed class StoredWrites
    {
        internal StoredWrites(StoredPayloadStatus status, ImmutableArray<string> writeIdentities) { Status = status; WriteIdentities = writeIdentities; }
        internal StoredPayloadStatus Status { get; }
        internal ImmutableArray<string> WriteIdentities { get; }
    }

    internal enum StoredSeriesStatus { Found, Absent, Corrupt, Unavailable, Expired }

    // [Constraint] Content holds whole series records only and ends at NextOffset.
    internal sealed class StoredSeries
    {
        internal StoredSeries(StoredSeriesStatus status, byte[] content, long nextOffset) { Status = status; Content = content; NextOffset = nextOffset; }
        internal StoredSeriesStatus Status { get; }
        internal byte[] Content { get; }
        internal long NextOffset { get; }
    }

    internal sealed class StoredSeriesRegion
    {
        internal StoredSeriesRegion(StoredSeriesStatus status, byte[] content, long nextOffset)
        { Status = status; Content = content; NextOffset = nextOffset; }
        internal StoredSeriesStatus Status { get; }
        internal byte[] Content { get; }
        internal long NextOffset { get; }
    }

    internal enum StoredSeriesPageStatus { Found, Absent, Corrupt, Unavailable, Expired, Cancelled, Capacity }

    internal sealed class StoredSeriesPage
    {
        internal StoredSeriesPage(StoredSeriesPageStatus status,
            ImmutableArray<Mega.TestExecution.Observes_HostMachine.MachineSample> samples, long total,
            bool exhausted, long retainedBytes, long peakBytes, SeriesBatchMatch batch = null, long? batches = null)
        { Status = status; Samples = samples; Total = total; Exhausted = exhausted;
            RetainedBytes = retainedBytes; PeakBytes = peakBytes; Batch = batch; Batches = batches; }
        internal StoredSeriesPageStatus Status { get; }
        internal ImmutableArray<Mega.TestExecution.Observes_HostMachine.MachineSample> Samples { get; }
        internal long Total { get; }
        internal bool Exhausted { get; }
        internal long RetainedBytes { get; }
        internal long PeakBytes { get; }
        internal SeriesBatchMatch Batch { get; }
        internal long? Batches { get; }
    }

    internal enum StoredPayloadStatus { Read, Absent, Unavailable, Expired }

    internal sealed class StoredPayload
    {
        internal StoredPayload(StoredPayloadStatus status, byte[] bytes, long totalLength) { Status = status; Bytes = bytes; TotalLength = totalLength; }
        internal StoredPayloadStatus Status { get; }
        internal byte[] Bytes { get; }
        internal long TotalLength { get; }
    }

    internal enum StoredPayloadPageStatus { Found, Absent, Mismatch, Unavailable, Expired, Cancelled, Capacity }
    internal sealed class StoredPayloadPage
    {
        internal StoredPayloadPage(StoredPayloadPageStatus status, ImmutableArray<byte> bytes)
        { Status = status; Bytes = bytes; }
        internal StoredPayloadPageStatus Status { get; }
        internal ImmutableArray<byte> Bytes { get; }
    }
}
