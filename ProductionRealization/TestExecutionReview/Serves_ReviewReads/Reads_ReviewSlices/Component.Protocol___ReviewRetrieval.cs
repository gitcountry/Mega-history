// ◆ Published foundation or labelled live summary; bounded slices; digest-checked payloads.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    // [Constraint] Published qualification wins. Only Absent/Failed/Incomplete permits the live source; unreadable
    //   publication never becomes absent, empty or a live replacement. OpenReview returns compact header/count facts.
    //   Fixed-order Timeline, Index, Triggers, Jobs, Gaps selection is bounded in one response and echoes its filter;
    //   complete same-source relations and constrained unknown exclusions are independent of the output page.
    // [Constraint] Continuations capture immutable qualified live ER/EI prefixes or the qualified publication,
    //   filter and original sort/ordinal position. Later appends need a fresh traversal. A missing old prefix is never
    //   replaced with current data. Opaque rr1 lacks these pins and is refused; invalid/foreign rr2 is also refused.
    //   Source failure/pressure/expiry/withdrawal exposes no rows or false enumeration completion.
    // [Constraint] Original source ordinals and stored revision keys govern ordering. Live triggers are empty until
    //   the seal; live availability is unestablished, not sealed verification. Every constrained unknown field counts
    //   once unless another constraint is a known non-match. No complete timeline, index or use ledger is retained.
    // [Constraint] ReadSeries pins an unnamed published series to the qualified spine, falls back to its verified
    //   portable copy when necessary, and preserves missing/unavailable. ReadEvidence obeys a qualified sealed
    //   Retired/Unavailable entry before serving inventory bytes; otherwise length/digest must match the full item.
    internal sealed partial class ReviewRetrieval : IReviewRead
    {
        private enum Standing { Published, NotPublished, Unread, Expired, Cancelled }

        private readonly IExecutionRead _history;
        private readonly IEvidenceRead _evidence;
        private readonly IPublicationRead _publication;
        private readonly IReadinessObservation _readiness;
        private readonly TimeProvider _time;
        private readonly ReviewReadLimits _limits;
        private readonly SliceAdmission _admission;
        private readonly long _rowBytes;
        private readonly long _room;

        internal ReviewRetrieval(IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication,
            IReadinessObservation readiness, TimeProvider time, ReviewReadLimits limits)
        {
            if (limits == null || limits.MaxConcurrentReads < 1 || limits.MaxRetainedBytesPerRead < 1 ||
                limits.MaxPageItems < 1 || limits.MaxPagePayloadBytes < 1 || limits.SourceQuantumBytes < 1 ||
                limits.SourceQuantumRevisions < 1 || limits.HistoryTransferBytes < 1 ||
                limits.InventoryTransferBytes < 1 || limits.PublicationTransferBytes < 1 || limits.ReadinessTransferBytes < 1)
                throw new ArgumentException("positive matching review profile required", nameof(limits));
            _history = history;
            _evidence = evidence;
            _publication = publication;
            _readiness = readiness;
            _time = time; _limits = limits; _admission = new SliceAdmission(limits.MaxConcurrentReads);
            try
            {
                long graph = Math.Max(limits.HistoryTransferBytes, Math.Max(limits.InventoryTransferBytes, limits.PublicationTransferBytes));
                _rowBytes = checked(graph + 256);
                // [Constraint] compact headers/readiness and at most six nested current relation/use pages; each
                //   selected row additionally pays for a whole source graph plus both reference-array copies.
                long fixedBytes = checked(8192 + limits.HistoryTransferBytes + limits.InventoryTransferBytes +
                    limits.PublicationTransferBytes + limits.ReadinessTransferBytes + checked(6 * graph));
                _room = limits.MaxRetainedBytesPerRead > fixedBytes ? limits.MaxRetainedBytesPerRead - fixedBytes : 0;
            }
            catch (OverflowException) { throw new ArgumentException("review profile sum overflow", nameof(limits)); }
        }

        public ReviewAnswer OpenReview(OpenReviewRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null)
                return new ReviewAnswer(ReviewStatus.Refused, Unread("no binding to read"), null, null, false);
            if (Ended(request.Cut, cancellation))
                return new ReviewAnswer(EndStatus(request.Cut, cancellation), Unread("the original read cut ended"), null, null, false);
            if (_room == 0 || !_admission.TryEnter())
                return new ReviewAnswer(ReviewStatus.Unavailable, Unread("temporary reader capacity"), null, null, false);
            try
            {
                ReadinessObservation observed = _readiness.Observe(request.Binding, request.Cut, cancellation);
                Readiness readiness = observed == null || observed.Readiness == null ? Unread("no qualified readiness") : observed.Readiness;
                if (Ended(request.Cut, cancellation))
                    return new ReviewAnswer(EndStatus(request.Cut, cancellation), readiness, null, null, false);
                PublicationAnswer publication = observed == null ? null : observed.Publication;
                Standing standing = StandingOf(publication);
                if (standing == Standing.Published)
                {
                    FoundationAnswer foundation = Foundation(request.Binding, request.Cut, cancellation);
                    ReviewStatus status = Bound(foundation, publication);
                    if (status != ReviewStatus.Found) return new ReviewAnswer(status, readiness, null, null, false);
                    ReviewHeader found = foundation.Header;
                    PublishedReviewCounts c = found.Counts;
                    return new ReviewAnswer(ReviewStatus.Found, readiness,
                        new ReviewOverview(found.Spine, new ReviewCounts(c.Timeline, c.Index, c.Jobs, c.Triggers, c.Gaps),
                            found.Publication.ManifestDigest, found.Publication.FoundationFile.Sha256), null, true);
                }
                if (standing != Standing.NotPublished) return new ReviewAnswer(Unsettled(standing), readiness, null, null, false);
                ReviewStatus live = Live(observed.History, observed.Evidence);
                if (live != ReviewStatus.Found) return new ReviewAnswer(live, readiness, null, null, false);
                ExecutionSummary execution = observed.History.Page.Summary;
                EvidenceSummary inventory = observed.Evidence.Page.Summary;
                long? timeline;
                try { timeline = execution.DistinctCommandCount.HasValue ?
                    checked(execution.DistinctCommandCount.Value + execution.LifecycleCount) : (long?)null; }
                catch (OverflowException) { return new ReviewAnswer(ReviewStatus.Unavailable, readiness, null, null, false); }
                EvidenceReadCounts ec = inventory.Counts;
                return new ReviewAnswer(ReviewStatus.Found, readiness, null,
                    new LiveSummary(request.Binding.ExecutionId, execution.Terminal, inventory.Completeness,
                        new ReviewCounts(timeline, ec == null ? null : ec.Items, ec == null ? null : ec.Jobs,
                            0, ec == null ? null : ec.Gaps)), false);
            }
            finally { _admission.Leave(); }
        }
        // [Constraint] these existing file ports verify proportionally under the adequate ORIGINAL cut; output
        //   offsets are never scan progress. Metadata work quanta impose no permanent file-length restriction.
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null) return Series(SeriesReadStatus.Refused, RetainedDataUnavailableReason.None);
            if (_room == 0 || request.MaxItems > _limits.MaxPageItems || !_admission.TryEnter())
                return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
            try
            {
                if (Ended(request.Cut, cancellation)) return SeriesUnsettled(EndStatus(request.Cut, cancellation), null);
                SeriesAnswer answer = ReadSeriesAdmitted(request, cancellation);
                return Ended(request.Cut, cancellation) ? SeriesUnsettled(EndStatus(request.Cut, cancellation), answer) : answer;
            }
            finally { _admission.Leave(); }
        }

        private SeriesAnswer ReadSeriesAdmitted(ReadSeriesRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null) return Series(SeriesReadStatus.Refused, RetainedDataUnavailableReason.None);
            SampleSeriesReference pinned = request.Expected;
            bool published = false;
            if (pinned == null)
            {
                PublicationAnswer publication = Publication(request.Binding, request.Cut, cancellation);
                Standing standing = StandingOf(publication);
                if (standing == Standing.Published)
                {
                    FoundationAnswer foundation = Foundation(request.Binding, request.Cut, cancellation);
                    ReviewStatus bound = Bound(foundation, publication);
                    if (bound != ReviewStatus.Found) return SeriesUnsettled(bound, null);
                    pinned = foundation.Header.Spine.Series;
                    if (pinned == null) return Series(SeriesReadStatus.Missing, RetainedDataUnavailableReason.None);
                    published = true;
                }
                else if (standing != Standing.NotPublished) return SeriesUnsettled(Unsettled(standing), null);
            }

            ReadSeriesRequest read = ReferenceEquals(pinned, request.Expected) ? request : new ReadSeriesRequest(request.Binding, pinned, request.FromIndex, request.MaxItems, request.Cut);
            SeriesAnswer inventory = _evidence.ReadSeries(read, cancellation);
            if (inventory != null && inventory.Status != SeriesReadStatus.Missing && inventory.Status != SeriesReadStatus.Unavailable) return inventory;
            if (pinned == null) return inventory ?? Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
            if (!published)
            {
                PublicationAnswer publication = Publication(request.Binding, request.Cut, cancellation);
                Standing standing = StandingOf(publication);
                if (standing == Standing.NotPublished) return inventory ?? Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
                if (standing != Standing.Published) return SeriesUnsettled(Unsettled(standing), inventory);
            }
            SeriesAnswer bundle = _publication.ReadPublishedSeries(new ReadSeriesRequest(request.Binding, pinned, request.FromIndex, request.MaxItems, request.Cut), cancellation);
            return bundle ?? SeriesUnsettled(ReviewStatus.Unavailable, inventory);
        }

        public ReviewEvidenceAnswer ReadEvidence(ReviewEvidenceRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Item == null) return Answer(PayloadStatus.Refused, RetainedDataUnavailableReason.None);
            if (request.MaxBytes > _limits.MaxPagePayloadBytes || request.MaxBytes > _room / 2 || !_admission.TryEnter())
                return Answer(PayloadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
            try
            {
                if (Ended(request.Cut, cancellation)) return PayloadUnsettled(EndStatus(request.Cut, cancellation), null);
                ReviewEvidenceAnswer answer = ReadEvidenceAdmitted(request, cancellation);
                return Ended(request.Cut, cancellation) ? PayloadUnsettled(EndStatus(request.Cut, cancellation), null) : answer;
            }
            finally { _admission.Leave(); }
        }

        private ReviewEvidenceAnswer ReadEvidenceAdmitted(ReviewEvidenceRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Item == null) return Answer(PayloadStatus.Refused, RetainedDataUnavailableReason.None);
            var payload = new PayloadRequest(request.Binding, request.Item, request.Offset, request.MaxBytes, request.Cut);
            PayloadAnswer inventory = _evidence.ReadPayload(payload, cancellation);
            if (inventory == null) return Answer(PayloadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
            if (inventory.Status != PayloadStatus.Bytes && inventory.Status != PayloadStatus.Missing && inventory.Status != PayloadStatus.Unavailable) return Of(inventory);

            PublicationAnswer publication = Publication(request.Binding, request.Cut, cancellation);
            Standing standing = StandingOf(publication);
            if (standing == Standing.NotPublished) return Settled(inventory, request.Item);
            if (standing != Standing.Published) return PayloadUnsettled(Unsettled(standing), inventory);
            FoundationAnswer foundation = Foundation(request.Binding, request.Cut, cancellation);
            ReviewStatus bound = Bound(foundation, publication);
            if (bound != ReviewStatus.Found) return PayloadUnsettled(bound, inventory);
            IndexEntry entry;
            ReviewStatus found = PublishedItem(request.Binding, foundation.Header, request.Item, request.Cut, cancellation, out entry);
            if (found != ReviewStatus.Found) return PayloadUnsettled(found, inventory);
            if (entry == null) return Settled(inventory, request.Item);
            if (entry.Payload == SealedPayload.Retired) return Answer(PayloadStatus.Retired, RetainedDataUnavailableReason.None);
            if (entry.Payload == SealedPayload.Unavailable)
                return Answer(PayloadStatus.Unavailable, inventory.Status == PayloadStatus.Unavailable && inventory.Unavailable != RetainedDataUnavailableReason.None ? inventory.Unavailable : RetainedDataUnavailableReason.ExpectedDataMissing);
            if (inventory.Status == PayloadStatus.Bytes || !entry.ReviewCopy) return Settled(inventory, request.Item);
            PayloadAnswer copy = _publication.ReadPublishedPayload(payload, cancellation);
            if (copy == null) return PayloadUnsettled(ReviewStatus.Unavailable, inventory);
            return copy.Status == PayloadStatus.Bytes ? Checked(copy, request.Item) : Of(copy);
        }

        // [Constraint] only Absent, Failed and Incomplete are a settled "not published" (the source is then served);
        //   Found is published; Expired and Cancelled are their own; Unavailable, any other status and no answer are
        //   Unread, which is never "not published".
        private static Standing StandingOf(PublicationAnswer publication)
        {
            if (publication == null) return Standing.Unread;
            switch (publication.Status)
            {
                case PublicationReadStatus.Found: return publication.Publication == null ? Standing.Unread : Standing.Published;
                case PublicationReadStatus.Absent:
                case PublicationReadStatus.Failed:
                case PublicationReadStatus.Incomplete: return Standing.NotPublished;
                case PublicationReadStatus.Expired: return Standing.Expired;
                case PublicationReadStatus.Cancelled: return Standing.Cancelled;
                default: return Standing.Unread;
            }
        }

        private static ReviewStatus Unsettled(Standing standing)
        {
            return standing == Standing.Expired ? ReviewStatus.Expired : standing == Standing.Cancelled ? ReviewStatus.Cancelled : ReviewStatus.Unavailable;
        }

        // [Constraint] a Found header counts only with spine/count knowledge and the exact qualified publication, bound to the
        //   publication's own manifest digest; otherwise it is Unavailable, Expired or Cancelled as read.
        private static ReviewStatus Bound(FoundationAnswer foundation, PublicationAnswer publication)
        {
            if (foundation == null) return ReviewStatus.Unavailable;
            if (foundation.Status == PublicationReadStatus.Expired) return ReviewStatus.Expired;
            if (foundation.Status == PublicationReadStatus.Cancelled) return ReviewStatus.Cancelled;
            ReviewHeader header = foundation.Header;
            return foundation.Status == PublicationReadStatus.Found && header != null && header.Spine != null &&
                header.Counts != null && publication != null && ReviewBindings.Publication(header.Publication, publication.Publication) ?
                ReviewStatus.Found : ReviewStatus.Unavailable;
        }

        private static ReviewStatus Live(ReadExecutionResult history, EvidenceAnswer evidence)
        {
            if (history == null || history.Status != ReadExecutionStatus.Ready) return HistoryStatus(history);
            if (history.Page == null || history.Page.Pin == null || history.Page.Summary == null) return ReviewStatus.Unavailable;
            if (evidence != null && evidence.Status == EvidenceReadStatus.Absent) return ReviewStatus.Unavailable;
            if (evidence == null || evidence.Status != EvidenceReadStatus.Ready) return InventoryStatus(evidence);
            return evidence.Page == null || evidence.Page.Pin == null || evidence.Page.Summary == null ? ReviewStatus.Unavailable : ReviewStatus.Found;
        }
        private static ReviewEvidenceAnswer Settled(PayloadAnswer answer, EvidenceReference item)
        {
            return answer.Status == PayloadStatus.Bytes ? Checked(answer, item) : Of(answer);
        }

        // [Constraint] the answer's own Sha256 and TotalLength must be the requested binding's; otherwise no byte is
        //   served (DigestMismatch). The owner checked the bytes; nothing is requalified here.
        private static ReviewEvidenceAnswer Checked(PayloadAnswer answer, EvidenceReference item)
        {
            if (!ReviewBindings.Text(answer.Sha256, item.Sha256) || answer.TotalLength != item.Length || answer.Bytes.IsDefault)
                return Answer(PayloadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            return new ReviewEvidenceAnswer(PayloadStatus.Bytes, answer.Bytes, answer.Sha256, RetainedDataUnavailableReason.None);
        }

        // [Constraint] the seal could not be read (or is Expired or Cancelled): no byte and no Missing is served from
        //   the inventory; an inventory that was itself Unavailable keeps its reason.
        private static ReviewEvidenceAnswer PayloadUnsettled(ReviewStatus status, PayloadAnswer inventory)
        {
            if (status == ReviewStatus.Expired) return Answer(PayloadStatus.Expired, RetainedDataUnavailableReason.None);
            if (status == ReviewStatus.Cancelled) return Answer(PayloadStatus.Cancelled, RetainedDataUnavailableReason.None);
            return inventory != null && inventory.Status == PayloadStatus.Unavailable ? Of(inventory) : Answer(PayloadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
        }

        private static SeriesAnswer SeriesUnsettled(ReviewStatus status, SeriesAnswer inventory)
        {
            if (status == ReviewStatus.Expired) return Series(SeriesReadStatus.Expired, RetainedDataUnavailableReason.None);
            if (status == ReviewStatus.Cancelled) return Series(SeriesReadStatus.Cancelled, RetainedDataUnavailableReason.None);
            return inventory != null && inventory.Status == SeriesReadStatus.Unavailable ? inventory : Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
        }

        private static ReviewEvidenceAnswer Of(PayloadAnswer answer)
        {
            return Answer(answer.Status, answer.Unavailable);
        }

        private static ReviewEvidenceAnswer Answer(PayloadStatus status, RetainedDataUnavailableReason reason)
        {
            return new ReviewEvidenceAnswer(status, ImmutableArray.Create<byte>(), null, reason);
        }

        private static SeriesAnswer Series(SeriesReadStatus status, RetainedDataUnavailableReason reason)
        {
            return new SeriesAnswer(status, ImmutableArray.Create<MachineSample>(), 0, false, reason);
        }

        private static ReviewSlice NoRows(ReviewStatus status, ReviewFilter filter)
        {
            return new ReviewSlice(status, filter, false, ImmutableArray.Create<TimelineEntry>(), ImmutableArray.Create<IndexEntry>(), ImmutableArray.Create<SealedJob>(), ImmutableArray.Create<TriggerFact>(), ImmutableArray.Create<EvidenceGap>(), 0, null);
        }

        private static Readiness Unread(string what)
        {
            return new Readiness(ReadinessKind.Unavailable, ImmutableArray.Create<PendingWorkReason>(), ImmutableArray.Create<PendingJob>(), null, ReadinessUnavailable.ReadFailed, what);
        }
    }
}
