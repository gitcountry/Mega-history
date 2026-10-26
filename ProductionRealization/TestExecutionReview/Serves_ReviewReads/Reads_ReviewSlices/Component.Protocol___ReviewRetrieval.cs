// ◆ Published foundation or labelled live summary; bounded slices; digest-checked payloads.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    // [Constraint] Protocol: ReadReview: published (IPublicationRead.ReadFoundation): filter the foundation's Index and
    //   Timeline by the request's ReviewFilter (SessionIds over Occurrence.Session) and return the foundation's sealed
    //   Jobs that pin a returned entry or match a trigger constraint, and the ledger Triggers matching the trigger
    //   constraint or relating to a returned command or job (a trigger without footage keeps its FootageGapId), Final
    //   true. Before publication: build the same shapes from the live EvidenceSnapshot (items with producer, occurrence
    //   and uses; jobs as SealedJob values from JobSummary) and the live ExecutionSnapshot, Final false; Triggers
    //   empty, because the ledger is derived once, at the seal, from frozen terms (the commands that may qualify are in
    //   the live Timeline). An entry whose constrained field is unknown (no capture time, another clock domain) is
    //   excluded and counted in UnknownExcluded. A slice holds at most MaxItems rows in total, taken from the lists in
    //   the fixed order Timeline, Index, Triggers, Jobs, Gaps, each in its own stable order (the timeline by its merge
    //   key); Continuation resumes at the next row, so every retained row is reachable; Applied echoes the filter.
    //   OpenReview answers the ReviewOverview (or the LiveSummary with counts), never the rows.
    // [Constraint] Protocol: ReadSeries with no series named by the request first reads the publication: for a
    //   published execution the read is pinned to the sealed series of the foundation's spine (a spine that holds none
    //   answers Missing), so the live series is never returned unchecked; for an unpublished execution it is the
    //   inventory's own, live series. A request that names a series is read from the inventory against that name. When
    //   the inventory answers Missing or Unavailable for a published execution, the bundle's verified copy is read
    //   (IPublicationRead.ReadPublishedSeries) against the same pin, so either is the sealed truth.
    // [Constraint] Protocol: ReadEvidence reads the inventory (ReadPayload against the binding) and, for Bytes, Missing
    //   or Unavailable, the publication. The sealed entry governs before a byte is served: a sealed Unavailable entry
    //   stays Unavailable and a sealed Retired entry stays Retired, whatever the inventory holds, and the bundle is not
    //   read for them. Bytes of the inventory or of the bundle's review copy (IPublicationRead.ReadPublishedPayload,
    //   read only when the inventory answers Missing or Unavailable) are served only when their Sha256 and TotalLength
    //   are the requested binding's. An item the foundation does not list keeps the inventory's answer.
    // [Constraint] Statuses: Refused only for a request ReviewRead cannot serve (no request or binding; for ReadReview
    //   also no filter, MaxItems below 1, a malformed continuation, or one bound to another filter or to another
    //   source: live versus published, another manifest, another execution), so the caller restarts the selection and
    //   never mistakes a changed source for the end of it. Published wins over the history. A publication read is only
    //   "not published" when it answers Absent, Failed or Incomplete; Found is published; Expired and Cancelled are
    //   answered as read, and Unavailable or no answer is Unavailable, for every operation: an unreadable publication
    //   never falls through to the live reads and never becomes the inventory's Missing or Absent. Before publication
    //   a history read Absent is Absent, and an inventory that is not Found is answered Unavailable (or its
    //   Expired/Cancelled), never zero counts or an empty list (O88); a published foundation not bound to the
    //   publication's manifest digest is Unavailable.
    internal sealed class ReviewRetrieval : IReviewRead
    {
        private enum Standing { Published, NotPublished, Unread, Expired, Cancelled }

        private readonly IExecutionRead _history;
        private readonly IEvidenceRead _evidence;
        private readonly IPublicationRead _publication;
        private readonly IReadinessRules _readiness;

        internal ReviewRetrieval(IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication, IReadinessRules readiness)
        {
            _history = history;
            _evidence = evidence;
            _publication = publication;
            _readiness = readiness;
        }

        public ReviewAnswer OpenReview(OpenReviewRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null) return new ReviewAnswer(ReviewStatus.Refused, Unread("no binding to read"), null, null, false);
            ExecutionBinding binding = request.Binding;
            ReadExecutionResult history = _history.ReadExecution(new ReadExecutionRequest(binding, 0, "", request.Cut), cancellation);
            EvidenceAnswer evidence = _evidence.ReadEvidence(new ReadEvidenceRequest(binding, null, request.Cut), cancellation);
            PublicationAnswer publication = _publication.ReadPublication(new ReadPublicationRequest(binding, request.Cut), cancellation);
            Readiness readiness = history == null || evidence == null || publication == null ? Unread("a record owner answered nothing") : _readiness.Derive(history, evidence, publication);

            Standing standing = StandingOf(publication);
            if (standing == Standing.Published)
            {
                FoundationAnswer foundation = _publication.ReadFoundation(new ReadPublicationRequest(binding, request.Cut), cancellation);
                ReviewStatus bound = Bound(foundation, publication);
                if (bound != ReviewStatus.Found) return new ReviewAnswer(bound, readiness, null, null, false);
                ReviewFoundation found = foundation.Foundation;
                var counts = new ReviewCounts(found.Timeline.Length, found.Index.Length, found.Jobs.Length, found.Triggers.Length, found.Gaps.Length);
                return new ReviewAnswer(ReviewStatus.Found, readiness, new ReviewOverview(found.Spine, counts, found.SourceManifestDigest, publication.Publication.FoundationDigest), null, true);
            }
            if (standing != Standing.NotPublished) return new ReviewAnswer(Unsettled(standing), readiness, null, null, false);

            ReviewStatus live = Live(history, evidence);
            if (live != ReviewStatus.Found) return new ReviewAnswer(live, readiness, null, null, false);
            ExecutionSnapshot execution = history.Snapshot;
            EvidenceSnapshot inventory = evidence.Snapshot;
            var liveCounts = new ReviewCounts(Length(execution.Commands) + Length(execution.Events), Length(inventory.Items), Length(inventory.Jobs), 0, Length(inventory.Gaps));
            return new ReviewAnswer(ReviewStatus.Found, readiness, null, new LiveSummary(binding.ExecutionId, execution.Terminal, inventory.Completeness, liveCounts), false);
        }

        public ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Filter == null || request.MaxItems < 1) return NoRows(ReviewStatus.Refused, request == null ? null : request.Filter);
            ExecutionBinding binding = request.Binding;
            ReviewFilter filter = request.Filter;
            string digest = SliceRules.FilterDigest(filter);

            PublicationAnswer publication = _publication.ReadPublication(new ReadPublicationRequest(binding, request.Cut), cancellation);
            Standing standing = StandingOf(publication);
            if (standing == Standing.Published)
            {
                FoundationAnswer foundation = _publication.ReadFoundation(new ReadPublicationRequest(binding, request.Cut), cancellation);
                ReviewStatus bound = Bound(foundation, publication);
                if (bound != ReviewStatus.Found) return NoRows(bound, filter);
                ReviewFoundation found = foundation.Foundation;
                string source = SliceRules.PublishedSource(found.SourceManifestDigest);
                SliceRules.ContinuationCheck check = SliceRules.Check(request.Continuation, source, digest);
                if (check != SliceRules.ContinuationCheck.Fresh && check != SliceRules.ContinuationCheck.Resume) return NoRows(ReviewStatus.Refused, filter);
                return SliceRules.Slice(ReviewStatus.Found, true, source, digest, filter, request.MaxItems, SliceRules.ResumeList(request.Continuation), SliceRules.ResumeRow(request.Continuation), found.Timeline, found.Index, found.Jobs, found.Triggers, found.Gaps);
            }
            if (standing != Standing.NotPublished) return NoRows(Unsettled(standing), filter);

            ReadExecutionResult history = _history.ReadExecution(new ReadExecutionRequest(binding, 0, "", request.Cut), cancellation);
            EvidenceAnswer evidence = _evidence.ReadEvidence(new ReadEvidenceRequest(binding, null, request.Cut), cancellation);
            ReviewStatus live = Live(history, evidence);
            if (live != ReviewStatus.Found) return NoRows(live, filter);
            string liveSource = SliceRules.LiveSource(binding);
            SliceRules.ContinuationCheck liveCheck = SliceRules.Check(request.Continuation, liveSource, digest);
            if (liveCheck != SliceRules.ContinuationCheck.Fresh && liveCheck != SliceRules.ContinuationCheck.Resume) return NoRows(ReviewStatus.Refused, filter);
            ExecutionSnapshot execution = history.Snapshot;
            EvidenceSnapshot inventory = evidence.Snapshot;
            return SliceRules.Slice(ReviewStatus.Found, false, liveSource, digest, filter, request.MaxItems, SliceRules.ResumeList(request.Continuation), SliceRules.ResumeRow(request.Continuation),
                SliceRules.LiveTimeline(execution.Commands, execution.Events), SliceRules.LiveIndex(inventory.Items), SliceRules.LiveJobs(inventory.Jobs), ImmutableArray.Create<TriggerFact>(), inventory.Gaps);
        }

        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null) return Series(SeriesReadStatus.Refused, RetainedDataUnavailableReason.None);
            SampleSeriesReference pinned = request.Expected;
            bool published = false;
            if (pinned == null)
            {
                PublicationAnswer publication = _publication.ReadPublication(new ReadPublicationRequest(request.Binding, request.Cut), cancellation);
                Standing standing = StandingOf(publication);
                if (standing == Standing.Published)
                {
                    FoundationAnswer foundation = _publication.ReadFoundation(new ReadPublicationRequest(request.Binding, request.Cut), cancellation);
                    ReviewStatus bound = Bound(foundation, publication);
                    if (bound != ReviewStatus.Found) return SeriesUnsettled(bound, null);
                    pinned = foundation.Foundation.Spine.Series;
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
                PublicationAnswer publication = _publication.ReadPublication(new ReadPublicationRequest(request.Binding, request.Cut), cancellation);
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
            var payload = new PayloadRequest(request.Binding, request.Item, request.Offset, request.MaxBytes, request.Cut);
            PayloadAnswer inventory = _evidence.ReadPayload(payload, cancellation);
            if (inventory == null) return Answer(PayloadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
            if (inventory.Status != PayloadStatus.Bytes && inventory.Status != PayloadStatus.Missing && inventory.Status != PayloadStatus.Unavailable) return Of(inventory);

            PublicationAnswer publication = _publication.ReadPublication(new ReadPublicationRequest(request.Binding, request.Cut), cancellation);
            Standing standing = StandingOf(publication);
            if (standing == Standing.NotPublished) return Settled(inventory, request.Item);
            if (standing != Standing.Published) return PayloadUnsettled(Unsettled(standing), inventory);
            FoundationAnswer foundation = _publication.ReadFoundation(new ReadPublicationRequest(request.Binding, request.Cut), cancellation);
            ReviewStatus bound = Bound(foundation, publication);
            if (bound != ReviewStatus.Found) return PayloadUnsettled(bound, inventory);
            IndexEntry entry = null;
            foreach (IndexEntry candidate in foundation.Foundation.Index)
                if (candidate != null && SameItem(candidate.Item, request.Item)) { entry = candidate; break; }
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
                case PublicationReadStatus.Found: return Standing.Published;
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

        // [Constraint] a Found foundation counts only when complete (spine and every list present) and bound to the
        //   publication's own manifest digest; otherwise it is Unavailable, Expired or Cancelled as read.
        private static ReviewStatus Bound(FoundationAnswer foundation, PublicationAnswer publication)
        {
            if (foundation == null) return ReviewStatus.Unavailable;
            if (foundation.Status == PublicationReadStatus.Expired) return ReviewStatus.Expired;
            if (foundation.Status == PublicationReadStatus.Cancelled) return ReviewStatus.Cancelled;
            if (foundation.Status != PublicationReadStatus.Found) return ReviewStatus.Unavailable;
            ReviewFoundation found = foundation.Foundation;
            if (found == null || found.Spine == null || found.Timeline.IsDefault || found.Index.IsDefault || found.Jobs.IsDefault || found.Triggers.IsDefault || found.Gaps.IsDefault) return ReviewStatus.Unavailable;
            if (publication.Publication == null || string.IsNullOrEmpty(found.SourceManifestDigest) || !string.Equals(found.SourceManifestDigest, publication.Publication.ManifestDigest)) return ReviewStatus.Unavailable;
            return ReviewStatus.Found;
        }

        private static ReviewStatus Live(ReadExecutionResult history, EvidenceAnswer evidence)
        {
            if (history == null) return ReviewStatus.Unavailable;
            switch (history.Status)
            {
                case ReadExecutionStatus.Found:
                    if (history.Snapshot == null) return ReviewStatus.Unavailable;
                    break;
                case ReadExecutionStatus.Absent: return ReviewStatus.Absent;
                case ReadExecutionStatus.Expired: return ReviewStatus.Expired;
                case ReadExecutionStatus.Cancelled: return ReviewStatus.Cancelled;
                default: return ReviewStatus.Unavailable;
            }
            if (evidence == null) return ReviewStatus.Unavailable;
            switch (evidence.Status)
            {
                case EvidenceReadStatus.Found: return evidence.Snapshot == null ? ReviewStatus.Unavailable : ReviewStatus.Found;
                case EvidenceReadStatus.Expired: return ReviewStatus.Expired;
                case EvidenceReadStatus.Cancelled: return ReviewStatus.Cancelled;
                default: return ReviewStatus.Unavailable;
            }
        }

        private static ReviewEvidenceAnswer Settled(PayloadAnswer answer, EvidenceReference item)
        {
            return answer.Status == PayloadStatus.Bytes ? Checked(answer, item) : Of(answer);
        }

        // [Constraint] the answer's own Sha256 and TotalLength must be the requested binding's; otherwise no byte is
        //   served (DigestMismatch). The owner checked the bytes; nothing is requalified here.
        private static ReviewEvidenceAnswer Checked(PayloadAnswer answer, EvidenceReference item)
        {
            if (!string.Equals(answer.Sha256, item.Sha256) || answer.TotalLength != item.Length) return Answer(PayloadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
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

        private static bool SameItem(EvidenceReference a, EvidenceReference b)
        {
            if (a == null || b == null) return false;
            return string.Equals(a.ItemId, b.ItemId) && a.InventoryRevision == b.InventoryRevision && string.Equals(a.Sha256, b.Sha256);
        }

        private static long Length<T>(ImmutableArray<T> rows)
        {
            return rows.IsDefault ? 0 : rows.Length;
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
