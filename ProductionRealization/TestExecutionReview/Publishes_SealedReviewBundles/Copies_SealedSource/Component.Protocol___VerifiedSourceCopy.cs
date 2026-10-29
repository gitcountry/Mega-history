// ◆ Reads the sealed source before staging; one PublicationStore operation stages, verifies and renames.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    // [Constraint] Owns: one execution's published review namespace: a verified copy of exactly the sealed source, plus
    //   the one foundation ProjectionRules derives from it, and reads of that namespace.
    // [Constraint] Excludes: add a fact or artifact the sealed source does not contain. A new derived artifact belongs
    //   in Maintains_EvidenceInventory as sealed evidence, or in ProjectionRules as projection, before it can be
    //   published.
    // [Constraint] Protocol: PublishReview: IEvidenceRead.OpenSource(manifest digest) returns the stored immutable
    //   SourceManifest; Derive from that value alone; stage the foundation, every entry with ReviewCopy and Payload
    //   Present (each read by ReadPayload and checked against its sealed length and digest), and the pinned resource
    //   series (read in bounded pages by ReadSeries with the manifest's SampleSeriesReference as Expected, so the owner
    //   verifies every page; written in the same canonical data encoding as the foundation, its own length and digest
    //   recorded in PublishedFile); then StageVerifyRename. A definitive read failure (a payload Missing established by
    //   a successful read, Unavailable(ExpectedDataMissing or DigestMismatch) for either payload or pinned series, or a
    //   digest mismatch verified here) makes publication impossible: RecordFailure writes PublicationFailure (Failed
    //   once confirmed, Uncertain otherwise). Unavailable(Storage), Expired, Cancelled, Changing or a store refusal
    //   establishes no permanent loss: nothing is recorded, the answer is Unavailable, the caller's own Expired or
    //   Cancelled, or StaleAuthority for the authority's refusal (Statuses), and later callers retry in their bounds.
    //   ReadPublishedSeries/Payload preserve the same reason distinction for the cause the record names (Statuses);
    //   where it names none, the failed bundle answers ExpectedDataMissing; readiness keeps transient PublishOwed versus
    //   a durably confirmed definitive Failed. Never turn an unknown read into an empty value or terminal failure. No
    //   live snapshot or later history is read, so a retry after an uncertain publication derives the same foundation
    //   digest (AlreadyPublished when the namespace already holds it); entries with ReviewCopy false (exactly the
    //   retention-eligible inputs covered by a verified video) are not copied, so their later retirement changes
    //   nothing published.
    // [Constraint] Protocol: ReadPublication answers Found, Failed with the recorded failure, Incomplete, Absent or the
    //   read's own unavailability. ReadPublishedSeries and ReadPublishedPayload read the bundle's verified files,
    //   checked against their PublishedFile digest and, for a payload, the sealed binding: the portable result stays
    //   readable after the data root is gone.
    // [Constraint] Read depth: Found (and Existing) rests on IPublicationStore.Read: the foundation re-hashed whole,
    //   every other file present with its recorded length. A later same-length change of another file keeps the
    //   standing Found and surfaces as DigestMismatch at that file's read. A file whose digest verified but which this
    //   format version cannot decode is a definitive answer (Incomplete standing, DigestMismatch reason), never
    //   transient Storage.
    // [Constraint] Cost: every series or payload read call re-reads and hashes that whole file before answering its
    //   page (no verified state is kept between calls). A byte array holds at most MaxArrayBytes (0x7FFFFFC7, the
    //   runtime's bound): a payload longer than that is never requested from the source, so its publication stays
    //   Unavailable (an implementation bound, never recorded as a failure), and no published copy of one is read. A
    //   file's buffer is allocated only once its first page has been read.
    // [Constraint] Statuses: a namespace already holding this seal's bundle is Existing and its recorded failure
    //   Failed, both without reading the source; a namespace holding another seal's bundle or failure record is
    //   Unavailable and nothing is staged; an Incomplete namespace is Incomplete and never restaged over. The
    //   caller's own lapse or withdrawal is Expired or Cancelled; the authority's Stale or Closed is StaleAuthority; a
    //   rename or failure write whose effect is unobserved is Uncertain; a request without grant, binding or digest, a
    //   source not Opened, a manifest of another digest or execution, and every other unestablished case are
    //   Unavailable. A write the store settles against what a competitor left (a recorded failure, a different record,
    //   a bundle or other files) is answered from the namespace read back, under the same rules; only a staging
    //   settled AlreadyPublished (an equal index, so this foundation) is Existing directly. With several definitive
    //   losses the recorded Reason is the first cause found (entries in manifest order, then the series:
    //   SeriesUnreadable when it is missing or lost, SeriesMismatch when it changed) and Items are the payloads found
    //   lost or changed. The Reason speaks for that first cause only (Items[0] when it is a payload reason), never for
    //   the other Items or a series cause it does not name.
    // [Constraint] Bundle layout: ReviewBundleFormat's FoundationPath first, then SeriesPath when the sealed source
    //   names a series, then each copied payload at its PayloadPath. Each payload is requested whole in one ReadPayload
    //   call (paged only when the source answers less) and held once in memory until the one StageVerifyRename (the
    //   port takes whole files); checking one item's digest briefly holds that item twice.
    internal sealed class VerifiedSourceCopy : IReviewPublication, IPublicationRead
    {
        private const int SeriesPageItems = 4096;
        private const int MaxArrayBytes = 0x7FFFFFC7;
        private const int FilePageBytes = 16 * 1024 * 1024;

        private readonly IEvidenceRead _evidence;
        private readonly IProjectionRules _projection;
        private readonly IPublicationStore _store;
        private readonly SourceReadPageBudget _sourcePageBudget;
        private readonly SourceReadWorkBudget _sourceWorkBudget;
        private readonly long _maxSourceReturnedDecodedBytes;
        private readonly int _maxTimelineRunRows;

        internal VerifiedSourceCopy(IEvidenceRead evidence, IProjectionRules projection, IPublicationStore store,
            SourceReadPageBudget sourcePageBudget, SourceReadWorkBudget sourceWorkBudget,
            long maxSourceReturnedDecodedBytes, int maxTimelineRunRows)
        {
            _evidence = evidence;
            _projection = projection;
            _store = store;
            _sourcePageBudget = sourcePageBudget; _sourceWorkBudget = sourceWorkBudget;
            _maxSourceReturnedDecodedBytes = maxSourceReturnedDecodedBytes; _maxTimelineRunRows = maxTimelineRunRows;
        }

        public PublicationResult PublishReview(PublishRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Grant == null || request.Grant.Binding == null || string.IsNullOrEmpty(request.ManifestDigest)) return Result(PublicationStatus.Unavailable);
            ExecutionBinding binding = request.Grant.Binding;
            string executionId = binding.ExecutionId;
            PublishedRead standing = _store.Read(executionId, request.Cut, cancellation);
            switch (standing.Status)
            {
                case PublishedReadStatus.Found: return Standing(standing, executionId, request.ManifestDigest);
                case PublishedReadStatus.Failed: return Recorded(standing.FailureRecord, request.ManifestDigest);
                case PublishedReadStatus.Incomplete: return Result(PublicationStatus.Incomplete);
                case PublishedReadStatus.Expired: return Result(PublicationStatus.Expired);
                case PublishedReadStatus.Absent: break;
                default: return Result(cancellation.IsCancellationRequested ? PublicationStatus.Cancelled : PublicationStatus.Unavailable);
            }

            SourceAnswer source = _evidence.OpenSource(new OpenSourceRequest(binding, request.ManifestDigest, request.Cut), cancellation);
            if (source == null) return Result(PublicationStatus.Unavailable);
            if (source.Status == SourceStatus.Expired) return Result(PublicationStatus.Expired);
            if (source.Status == SourceStatus.Cancelled) return Result(PublicationStatus.Cancelled);
            SourceManifest manifest = source.Manifest;
            if (source.Status != SourceStatus.Opened || manifest == null || manifest.Entries.IsDefault) return Result(PublicationStatus.Unavailable);
            if (!string.Equals(manifest.ManifestDigest, request.ManifestDigest) || !SameExecution(manifest.ExecutionId, executionId)) return Result(PublicationStatus.Unavailable);
            byte[] foundation;
            try
            {
                ReviewFoundation derived = _projection.Derive(manifest);
                if (derived == null || !string.Equals(derived.SourceManifestDigest, manifest.ManifestDigest)) return Result(PublicationStatus.Unavailable);
                foundation = ReviewBundleFormat.EncodeFoundation(derived);
            }
            catch (ArgumentException)
            {
                return Result(PublicationStatus.Unavailable);
            }

            int copies = 0;
            for (int i = 0; i < manifest.Entries.Length; i++)
                if (Copied(manifest.Entries[i])) copies++;
            bool series = manifest.Series != null;
            var staged = new StagedFile[1 + (series ? 1 : 0) + copies];
            staged[0] = new StagedFile(ReviewBundleFormat.FoundationPath, ImmutableArray.Create(foundation), foundation.Length, ReviewBundleFormat.Sha256(foundation));
            var lost = new EvidenceReference[manifest.Entries.Length];
            int lostCount = 0;
            PublicationFailureReason? reason = null;
            bool transient = false;
            int next = series ? 2 : 1;
            for (int i = 0; i < manifest.Entries.Length; i++)
            {
                ManifestEntry entry = manifest.Entries[i];
                if (!Copied(entry)) continue;
                if (cancellation.IsCancellationRequested) return Result(PublicationStatus.Cancelled);
                Copy copy = ReadPayload(binding, entry.Item, request.Cut, cancellation);
                if (copy.Kind == CopyKind.Expired) return Result(PublicationStatus.Expired);
                if (copy.Kind == CopyKind.Cancelled) return Result(PublicationStatus.Cancelled);
                if (copy.Kind == CopyKind.Transient) transient = true;
                if (copy.Kind == CopyKind.Lost || copy.Kind == CopyKind.Changed)
                {
                    if (reason == null) reason = copy.Kind == CopyKind.Lost ? PublicationFailureReason.SourcePayloadLost : PublicationFailureReason.SourcePayloadMismatch;
                    lost[lostCount] = entry.Item;
                    lostCount++;
                }
                if (copy.Kind == CopyKind.Bytes)
                {
                    staged[next] = new StagedFile(ReviewBundleFormat.PayloadPath(entry.Item), copy.Content, entry.Item.Length, entry.Item.Sha256);
                    next++;
                }
            }
            if (series)
            {
                if (cancellation.IsCancellationRequested) return Result(PublicationStatus.Cancelled);
                Copy copy = ReadSeries(binding, manifest.Series, request.Cut, cancellation);
                if (copy.Kind == CopyKind.Expired) return Result(PublicationStatus.Expired);
                if (copy.Kind == CopyKind.Cancelled) return Result(PublicationStatus.Cancelled);
                if (copy.Kind == CopyKind.Transient) transient = true;
                if (copy.Kind == CopyKind.Lost && reason == null) reason = PublicationFailureReason.SeriesUnreadable;
                if (copy.Kind == CopyKind.Changed && reason == null) reason = PublicationFailureReason.SeriesMismatch;
                if (copy.Kind == CopyKind.Bytes) staged[1] = new StagedFile(ReviewBundleFormat.SeriesPath, ImmutableArray.Create(copy.Bytes), copy.Bytes.Length, ReviewBundleFormat.Sha256(copy.Bytes));
            }

            if (reason != null)
            {
                var items = new EvidenceReference[lostCount];
                for (int i = 0; i < lostCount; i++) items[i] = lost[i];
                var failure = new PublicationFailure(reason.Value, ImmutableArray.Create(items), manifest.ManifestDigest);
                return RecordFailure(request, failure, cancellation);
            }
            if (transient) return Result(PublicationStatus.Unavailable);
            PublishOutcome outcome = _store.StageVerifyRename(request.Grant, executionId, ImmutableArray.Create(staged), request.Cut, cancellation);
            if (outcome == null) return Result(PublicationStatus.Unavailable);
            switch (outcome.Status)
            {
                case PublishOutcomeStatus.Published: return Published(PublicationStatus.Completed, executionId, manifest.ManifestDigest, outcome.Files);
                case PublishOutcomeStatus.AlreadyPublished: return Published(PublicationStatus.Existing, executionId, manifest.ManifestDigest, outcome.Files);
                case PublishOutcomeStatus.FailureRecorded:
                case PublishOutcomeStatus.VerifyFailed: return ReadBack(executionId, manifest.ManifestDigest, request, cancellation);
                default: return Unsettled(outcome.Status, cancellation);
            }
        }

        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null) return new PublicationAnswer(PublicationReadStatus.Unavailable, null, null);
            string executionId = request.Binding.ExecutionId;
            PublishedRead read = _store.Read(executionId, request.Cut, cancellation);
            if (read.Status == PublishedReadStatus.Found)
            {
                ReviewFoundation foundation = ReviewBundleFormat.DecodeFoundation(read.Foundation);
                if (foundation == null || read.Files.IsDefault || read.Files.Length == 0) return new PublicationAnswer(PublicationReadStatus.Incomplete, null, null);
                return new PublicationAnswer(PublicationReadStatus.Found, Reference(executionId, foundation.SourceManifestDigest, read.Files), null);
            }
            if (read.Status == PublishedReadStatus.Failed)
            {
                PublicationFailure failure = ReviewBundleFormat.DecodeFailure(read.FailureRecord);
                return failure == null ? new PublicationAnswer(PublicationReadStatus.Incomplete, null, null) : new PublicationAnswer(PublicationReadStatus.Failed, null, failure);
            }
            return new PublicationAnswer(ReadStatus(read.Status, cancellation), null, null);
        }

        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null) return new FoundationAnswer(PublicationReadStatus.Unavailable, null);
            PublishedRead read = _store.Read(request.Binding.ExecutionId, request.Cut, cancellation);
            if (read.Status != PublishedReadStatus.Found) return new FoundationAnswer(ReadStatus(read.Status, cancellation), null);
            ReviewFoundation foundation = ReviewBundleFormat.DecodeFoundation(read.Foundation);
            return foundation == null ? new FoundationAnswer(PublicationReadStatus.Incomplete, null) : new FoundationAnswer(PublicationReadStatus.Found, foundation);
        }

        // [Constraint] the published series of the bundle: Missing when nothing was published, or when a published
        //   bundle's seal names none (with no Expected). An Expected that is not the sealed series, or given where the
        //   published seal names none, is Unavailable(DigestMismatch). A failed bundle holds no series and its record
        //   does not say whether the seal named one, so its series read never tells "no series sealed" apart: it is
        //   Unavailable(DigestMismatch) for a recorded SeriesMismatch and Unavailable(ExpectedDataMissing) otherwise,
        //   and the standing and recorded failure come from ReadPublication. An incomplete bundle, or a published
        //   series file the store cannot find whole, is Unavailable(ExpectedDataMissing); bytes, an encoding or a
        //   sample count other than recorded are DigestMismatch; a read that failed is Unavailable(Storage).
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.FromIndex < 0 || request.MaxItems < 1 || !UsableExpectation(request.Expected)) return Series(SeriesReadStatus.Refused, RetainedDataUnavailableReason.None);
            string executionId = request.Binding.ExecutionId;
            PublishedRead read = _store.Read(executionId, request.Cut, cancellation);
            switch (read.Status)
            {
                case PublishedReadStatus.Found: break;
                case PublishedReadStatus.Absent: return Series(SeriesReadStatus.Missing, RetainedDataUnavailableReason.None);
                case PublishedReadStatus.Failed: return Series(SeriesReadStatus.Unavailable, FailedSeriesReason(read.FailureRecord));
                case PublishedReadStatus.Incomplete: return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
                case PublishedReadStatus.Expired: return Series(SeriesReadStatus.Expired, RetainedDataUnavailableReason.None);
                default: return Unread(cancellation);
            }
            ReviewFoundation foundation = ReviewBundleFormat.DecodeFoundation(read.Foundation);
            if (foundation == null || foundation.Spine == null) return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            SampleSeriesReference sealedSeries = foundation.Spine.Series;
            if (sealedSeries == null) return request.Expected == null ? Series(SeriesReadStatus.Missing, RetainedDataUnavailableReason.None) : Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            if (request.Expected != null && !SameSeries(request.Expected, sealedSeries)) return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            PublishedFile file = Find(read.Files, ReviewBundleFormat.SeriesPath);
            if (file == null) return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
            Copy copy = ReadWhole(executionId, file.RelativePath, file.Length, file.Sha256, request.Cut, cancellation);
            if (copy.Kind == CopyKind.Changed) return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            if (copy.Kind != CopyKind.Bytes) return Unreadable(executionId, request.Cut, cancellation);
            ImmutableArray<MachineSample> samples = ReviewBundleFormat.DecodeSeries(copy.Bytes);
            if (samples.IsDefault) return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            if (samples.Length != sealedSeries.Count) return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            long from = Math.Min(request.FromIndex, samples.Length);
            int count = (int)Math.Min(request.MaxItems, samples.Length - from);
            var page = new MachineSample[count];
            for (int i = 0; i < count; i++) page[i] = samples[(int)from + i];
            return new SeriesAnswer(SeriesReadStatus.Read, ImmutableArray.Create(page), samples.Length, from + count == samples.Length, RetainedDataUnavailableReason.None);
        }

        // [Constraint] bytes of the bundle's copy of exactly the requested sealed item, whole-file verified against
        //   that binding before any page is answered: the item must name the binding's execution (ExecutionBinding's
        //   ASCII-case rule, which every comparison of an item's execution here follows) and be at most MaxArrayBytes
        //   long, and its file is found by PayloadPath (item id, inventory revision, generation, digest) and checked
        //   for the item's length and digest. Without a readable copy the published standing decides:
        //   Missing when nothing was published or the bundle does not index the item; Retired when it was sealed
        //   Retired or not copied by design (ReviewCopy false); Unavailable(ExpectedDataMissing) when sealed
        //   Unavailable, or the bundle is incomplete or failed (DigestMismatch only for a failed bundle whose Reason is
        //   SourcePayloadMismatch and whose first item is this one); a copy of other bytes is DigestMismatch; a read
        //   that failed is Unavailable(Storage).
        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Item == null || request.Offset < 0 || request.MaxBytes < 1) return Payload(PayloadStatus.Refused, RetainedDataUnavailableReason.None);
            EvidenceReference item = request.Item;
            if (item.Length < 0 || item.Length > int.MaxValue || !LowerHex(item.Sha256)) return Payload(PayloadStatus.Refused, RetainedDataUnavailableReason.None);
            string executionId = request.Binding.ExecutionId;
            Copy copy = SameExecution(item.ExecutionId, executionId) && item.Length <= MaxArrayBytes ? ReadWhole(executionId, ReviewBundleFormat.PayloadPath(item), item.Length, item.Sha256, request.Cut, cancellation) : Copy.Of(CopyKind.Transient);
            if (copy.Kind == CopyKind.Bytes)
            {
                long from = Math.Min(request.Offset, item.Length);
                int count = (int)Math.Min(request.MaxBytes, item.Length - from);
                var page = new byte[count];
                for (int i = 0; i < count; i++) page[i] = copy.Bytes[from + i];
                return new PayloadAnswer(PayloadStatus.Bytes, ImmutableArray.Create(page), item.Length, item.Sha256, RetainedDataUnavailableReason.None);
            }
            if (copy.Kind == CopyKind.Changed) return Payload(PayloadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            PublishedRead read = _store.Read(executionId, request.Cut, cancellation);
            switch (read.Status)
            {
                case PublishedReadStatus.Found: break;
                case PublishedReadStatus.Absent: return Payload(PayloadStatus.Missing, RetainedDataUnavailableReason.None);
                case PublishedReadStatus.Failed: return Payload(PayloadStatus.Unavailable, FailedReason(read.FailureRecord, item));
                case PublishedReadStatus.Incomplete: return Payload(PayloadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
                case PublishedReadStatus.Expired: return Payload(PayloadStatus.Expired, RetainedDataUnavailableReason.None);
                default: return Payload(cancellation.IsCancellationRequested ? PayloadStatus.Cancelled : PayloadStatus.Unavailable, cancellation.IsCancellationRequested ? RetainedDataUnavailableReason.None : RetainedDataUnavailableReason.Storage);
            }
            ReviewFoundation foundation = ReviewBundleFormat.DecodeFoundation(read.Foundation);
            if (foundation == null || foundation.Index.IsDefault) return Payload(PayloadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            IndexEntry entry = null;
            foreach (IndexEntry candidate in foundation.Index)
                if (candidate != null && Same(candidate.Item, item)) entry = candidate;
            if (entry == null) return Payload(PayloadStatus.Missing, RetainedDataUnavailableReason.None);
            if (entry.Payload == SealedPayload.Retired || entry.Payload == SealedPayload.Present && !entry.ReviewCopy) return Payload(PayloadStatus.Retired, RetainedDataUnavailableReason.None);
            if (entry.Payload == SealedPayload.Unavailable) return Payload(PayloadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
            if (Find(read.Files, ReviewBundleFormat.PayloadPath(item)) == null) return Payload(PayloadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
            return Payload(PayloadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
        }

        private static bool Copied(ManifestEntry entry)
        {
            return entry != null && entry.ReviewCopy && entry.Payload == SealedPayload.Present;
        }

        // [Constraint] reads one sealed payload, asking for the whole item in one call and paging only when the source
        //   answers less: Lost for Missing, Retired or Unavailable(ExpectedDataMissing); Changed for
        //   Unavailable(DigestMismatch), a page of another total length or digest, or whole bytes whose SHA-256 is not
        //   the sealed one; Transient for anything unestablished, an item longer than MaxArrayBytes included. A
        //   whole first answer is kept as it came, so the copy is held once; checking its digest (or assembling pages)
        //   briefly holds that one item twice.
        private Copy ReadPayload(ExecutionBinding binding, EvidenceReference item, MonotonicCut cut, CancellationToken cancellation)
        {
            if (item == null || item.Length < 0 || item.Length > MaxArrayBytes) return Copy.Of(CopyKind.Transient);
            if (item.Length == 0) return Verified(item, ReviewBundleFormat.Sha256(new byte[0]), ImmutableArray<byte>.Empty);
            CopyKind? failed;
            PayloadAnswer first = ReadPage(binding, item, 0, cut, cancellation, out failed);
            if (failed != null) return Copy.Of(failed.Value);
            if (first.Bytes.Length == item.Length) return Verified(item, ReviewBundleFormat.Sha256(first.Bytes), first.Bytes);
            var bytes = new byte[item.Length];
            for (int i = 0; i < first.Bytes.Length; i++) bytes[i] = first.Bytes[i];
            long offset = first.Bytes.Length;
            while (offset < item.Length)
            {
                PayloadAnswer page = ReadPage(binding, item, offset, cut, cancellation, out failed);
                if (failed != null) return Copy.Of(failed.Value);
                for (int i = 0; i < page.Bytes.Length; i++) bytes[offset + i] = page.Bytes[i];
                offset += page.Bytes.Length;
            }
            string digest = ReviewBundleFormat.Sha256(bytes);
            return Verified(item, digest, string.Equals(digest, item.Sha256) ? ImmutableArray.Create(bytes) : ImmutableArray<byte>.Empty);
        }

        private PayloadAnswer ReadPage(ExecutionBinding binding, EvidenceReference item, long offset, MonotonicCut cut, CancellationToken cancellation, out CopyKind? failed)
        {
            failed = null;
            if (cancellation.IsCancellationRequested)
            {
                failed = CopyKind.Cancelled;
                return null;
            }
            PayloadAnswer answer = _evidence.ReadPayload(new PayloadRequest(binding, item, offset, item.Length - offset, cut), cancellation);
            if (answer == null)
            {
                failed = CopyKind.Transient;
                return null;
            }
            switch (answer.Status)
            {
                case PayloadStatus.Bytes: break;
                case PayloadStatus.Missing:
                case PayloadStatus.Retired: failed = CopyKind.Lost; return answer;
                case PayloadStatus.Unavailable: failed = Definitive(answer.Unavailable); return answer;
                case PayloadStatus.Expired: failed = CopyKind.Expired; return answer;
                case PayloadStatus.Cancelled: failed = CopyKind.Cancelled; return answer;
                default: failed = CopyKind.Transient; return answer;
            }
            if (answer.TotalLength != item.Length || !string.Equals(answer.Sha256, item.Sha256)) failed = CopyKind.Changed;
            else if (answer.Bytes.IsDefault || answer.Bytes.Length == 0 || answer.Bytes.Length > item.Length - offset) failed = CopyKind.Transient;
            return answer;
        }

        private static Copy Verified(EvidenceReference item, string digest, ImmutableArray<byte> content)
        {
            if (!string.Equals(digest, item.Sha256)) return Copy.Of(CopyKind.Changed);
            return new Copy(CopyKind.Bytes, null, content);
        }

        // [Constraint] reads the pinned series in bounded pages with the sealed reference as Expected and encodes it:
        //   Lost for Unavailable(ExpectedDataMissing), Changed for Unavailable(DigestMismatch), Transient for anything
        //   unestablished (Missing, Changing, Storage, Refused, a total other than the sealed count, no progress). The
        //   sample array is allocated only after the first page arrived, so a series the source cannot answer costs no
        //   allocation of its sealed count.
        private Copy ReadSeries(ExecutionBinding binding, SampleSeriesReference sealedSeries, MonotonicCut cut, CancellationToken cancellation)
        {
            if (sealedSeries.Count < 0 || sealedSeries.Count > int.MaxValue) return Copy.Of(CopyKind.Transient);
            if (sealedSeries.Count == 0) return new Copy(CopyKind.Bytes, ReviewBundleFormat.EncodeSeries(ImmutableArray<MachineSample>.Empty), default(ImmutableArray<byte>));
            CopyKind? failed;
            SeriesAnswer first = SeriesPage(binding, sealedSeries, 0, cut, cancellation, out failed);
            if (failed != null) return Copy.Of(failed.Value);
            var samples = new MachineSample[sealedSeries.Count];
            for (int i = 0; i < first.Samples.Length; i++) samples[i] = first.Samples[i];
            long from = first.Samples.Length;
            while (from < sealedSeries.Count)
            {
                SeriesAnswer page = SeriesPage(binding, sealedSeries, from, cut, cancellation, out failed);
                if (failed != null) return Copy.Of(failed.Value);
                for (int i = 0; i < page.Samples.Length; i++) samples[from + i] = page.Samples[i];
                from += page.Samples.Length;
            }
            return new Copy(CopyKind.Bytes, ReviewBundleFormat.EncodeSeries(ImmutableArray.Create(samples)), default(ImmutableArray<byte>));
        }

        private SeriesAnswer SeriesPage(ExecutionBinding binding, SampleSeriesReference sealedSeries, long from, MonotonicCut cut, CancellationToken cancellation, out CopyKind? failed)
        {
            failed = null;
            if (cancellation.IsCancellationRequested)
            {
                failed = CopyKind.Cancelled;
                return null;
            }
            SeriesAnswer answer = _evidence.ReadSeries(new ReadSeriesRequest(binding, sealedSeries, from, SeriesPageItems, cut), cancellation);
            if (answer == null)
            {
                failed = CopyKind.Transient;
                return null;
            }
            switch (answer.Status)
            {
                case SeriesReadStatus.Read: break;
                case SeriesReadStatus.Unavailable: failed = Definitive(answer.Unavailable); return answer;
                case SeriesReadStatus.Expired: failed = CopyKind.Expired; return answer;
                case SeriesReadStatus.Cancelled: failed = CopyKind.Cancelled; return answer;
                default: failed = CopyKind.Transient; return answer;
            }
            if (answer.Total != sealedSeries.Count || answer.Samples.IsDefault || answer.Samples.Length == 0 || answer.Samples.Length > sealedSeries.Count - from) failed = CopyKind.Transient;
            return answer;
        }

        private static CopyKind Definitive(RetainedDataUnavailableReason reason)
        {
            if (reason == RetainedDataUnavailableReason.ExpectedDataMissing) return CopyKind.Lost;
            if (reason == RetainedDataUnavailableReason.DigestMismatch) return CopyKind.Changed;
            return CopyKind.Transient;
        }

        // [Constraint] reads one published file whole through bounded ReadFile pages and checks that nothing follows
        //   it: Bytes only for exactly that length and SHA-256; Changed for a shorter, longer or other file; Transient
        //   when any page could not be read or the length exceeds MaxArrayBytes. The whole buffer is allocated only
        //   after the first page arrived, so an absent file costs no allocation of its length.
        private Copy ReadWhole(string executionId, string path, long length, string sha256, MonotonicCut cut, CancellationToken cancellation)
        {
            if (length < 0 || length > MaxArrayBytes) return Copy.Of(CopyKind.Transient);
            byte[] first = null;
            if (length > 0)
            {
                first = _store.ReadFile(executionId, path, 0, Math.Min(FilePageBytes, length), cut, cancellation);
                if (first == null) return Copy.Of(CopyKind.Transient);
                if (first.Length == 0 || first.Length > length) return Copy.Of(CopyKind.Changed);
            }
            var bytes = new byte[length];
            long offset = 0;
            if (first != null)
            {
                for (int i = 0; i < first.Length; i++) bytes[i] = first[i];
                offset = first.Length;
            }
            while (offset < length)
            {
                byte[] page = _store.ReadFile(executionId, path, offset, Math.Min(FilePageBytes, length - offset), cut, cancellation);
                if (page == null) return Copy.Of(CopyKind.Transient);
                if (page.Length == 0 || page.Length > length - offset) return Copy.Of(CopyKind.Changed);
                for (int i = 0; i < page.Length; i++) bytes[offset + i] = page[i];
                offset += page.Length;
            }
            byte[] after = _store.ReadFile(executionId, path, length, 1, cut, cancellation);
            if (after == null) return Copy.Of(CopyKind.Transient);
            if (after.Length != 0 || !string.Equals(ReviewBundleFormat.Sha256(bytes), sha256)) return Copy.Of(CopyKind.Changed);
            return new Copy(CopyKind.Bytes, bytes, default(ImmutableArray<byte>));
        }

        private PublicationResult RecordFailure(PublishRequest request, PublicationFailure failure, CancellationToken cancellation)
        {
            byte[] record;
            try
            {
                record = ReviewBundleFormat.EncodeFailure(failure);
            }
            catch (ArgumentException)
            {
                return Result(PublicationStatus.Unavailable);
            }
            string executionId = request.Grant.Binding.ExecutionId;
            PublishOutcome outcome = _store.RecordFailure(request.Grant, executionId, record, request.Cut, cancellation);
            if (outcome == null) return Result(PublicationStatus.Unavailable);
            switch (outcome.Status)
            {
                case PublishOutcomeStatus.FailureRecorded: return new PublicationResult(PublicationStatus.Failed, null, failure);
                case PublishOutcomeStatus.VerifyFailed:
                case PublishOutcomeStatus.AlreadyPublished: return ReadBack(executionId, failure.ManifestDigest, request, cancellation);
                default: return Unsettled(outcome.Status, cancellation);
            }
        }

        // [Constraint] the store settled this call's write against what the namespace already held: answered from
        //   the namespace read back, as for the standing read (this seal's record Failed, this seal's bundle Existing,
        //   another seal's either Unavailable, an incomplete one Incomplete), never from the outcome alone.
        private PublicationResult ReadBack(string executionId, string manifestDigest, PublishRequest request, CancellationToken cancellation)
        {
            PublishedRead read = _store.Read(executionId, request.Cut, cancellation);
            switch (read.Status)
            {
                case PublishedReadStatus.Failed: return Recorded(read.FailureRecord, manifestDigest);
                case PublishedReadStatus.Found: return Standing(read, executionId, manifestDigest);
                case PublishedReadStatus.Incomplete: return Result(PublicationStatus.Incomplete);
                case PublishedReadStatus.Expired: return Result(PublicationStatus.Expired);
                default: return Result(cancellation.IsCancellationRequested ? PublicationStatus.Cancelled : PublicationStatus.Unavailable);
            }
        }

        private static PublicationResult Recorded(byte[] record, string manifestDigest)
        {
            PublicationFailure failure = ReviewBundleFormat.DecodeFailure(record);
            if (failure == null) return Result(PublicationStatus.Incomplete);
            if (!string.Equals(failure.ManifestDigest, manifestDigest)) return Result(PublicationStatus.Unavailable);
            return new PublicationResult(PublicationStatus.Failed, null, failure);
        }

        private static PublicationResult Standing(PublishedRead read, string executionId, string manifestDigest)
        {
            ReviewFoundation foundation = ReviewBundleFormat.DecodeFoundation(read.Foundation);
            if (foundation == null) return Result(PublicationStatus.Incomplete);
            if (!string.Equals(foundation.SourceManifestDigest, manifestDigest)) return Result(PublicationStatus.Unavailable);
            return Published(PublicationStatus.Existing, executionId, manifestDigest, read.Files);
        }

        private static PublicationResult Published(PublicationStatus status, string executionId, string manifestDigest, ImmutableArray<PublishedFile> files)
        {
            if (files.IsDefault || files.Length == 0 || files[0] == null) return Result(PublicationStatus.Unavailable);
            return new PublicationResult(status, Reference(executionId, manifestDigest, files), null);
        }

        // [Constraint] NamespaceName is the execution id the namespace was addressed by; the store keys it by that
        //   id folded to ASCII lower case. FoundationDigest is the first published file's SHA-256.
        private static PublicationRef Reference(string executionId, string manifestDigest, ImmutableArray<PublishedFile> files)
        {
            return new PublicationRef(executionId, executionId, manifestDigest, files[0].Sha256, files);
        }

        private static PublicationResult Unsettled(PublishOutcomeStatus status, CancellationToken cancellation)
        {
            switch (status)
            {
                case PublishOutcomeStatus.Stale:
                case PublishOutcomeStatus.Closed: return Result(PublicationStatus.StaleAuthority);
                case PublishOutcomeStatus.EndedUnestablished: return Result(PublicationStatus.Uncertain);
                case PublishOutcomeStatus.Expired: return Result(PublicationStatus.Expired);
                default: return Result(cancellation.IsCancellationRequested ? PublicationStatus.Cancelled : PublicationStatus.Unavailable);
            }
        }

        private static PublicationResult Result(PublicationStatus status)
        {
            return new PublicationResult(status, null, null);
        }

        private static PublicationReadStatus ReadStatus(PublishedReadStatus status, CancellationToken cancellation)
        {
            switch (status)
            {
                case PublishedReadStatus.Absent: return PublicationReadStatus.Absent;
                case PublishedReadStatus.Incomplete: return PublicationReadStatus.Incomplete;
                case PublishedReadStatus.Expired: return PublicationReadStatus.Expired;
                case PublishedReadStatus.Failed: return PublicationReadStatus.Failed;
                default: return cancellation.IsCancellationRequested ? PublicationReadStatus.Cancelled : PublicationReadStatus.Unavailable;
            }
        }

        // [Constraint] a published series file the store could not read whole: the standing decides, read again.
        private SeriesAnswer Unreadable(string executionId, MonotonicCut cut, CancellationToken cancellation)
        {
            PublishedRead read = _store.Read(executionId, cut, cancellation);
            if (read.Status == PublishedReadStatus.Expired) return Series(SeriesReadStatus.Expired, RetainedDataUnavailableReason.None);
            if (read.Status == PublishedReadStatus.Incomplete) return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
            return Unread(cancellation);
        }

        private static SeriesAnswer Unread(CancellationToken cancellation)
        {
            if (cancellation.IsCancellationRequested) return Series(SeriesReadStatus.Cancelled, RetainedDataUnavailableReason.None);
            return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
        }

        private static SeriesAnswer Series(SeriesReadStatus status, RetainedDataUnavailableReason reason)
        {
            return new SeriesAnswer(status, ImmutableArray<MachineSample>.Empty, 0, false, reason);
        }

        private static PayloadAnswer Payload(PayloadStatus status, RetainedDataUnavailableReason reason)
        {
            return new PayloadAnswer(status, ImmutableArray<byte>.Empty, 0, null, reason);
        }

        // [Constraint] the recorded Reason is evidence for its first cause only: a payload mismatch for Items[0].
        private static RetainedDataUnavailableReason FailedReason(byte[] record, EvidenceReference item)
        {
            PublicationFailure failure = ReviewBundleFormat.DecodeFailure(record);
            if (failure == null || failure.Reason != PublicationFailureReason.SourcePayloadMismatch || failure.Items.IsDefault || failure.Items.Length == 0) return RetainedDataUnavailableReason.ExpectedDataMissing;
            return Same(failure.Items[0], item) ? RetainedDataUnavailableReason.DigestMismatch : RetainedDataUnavailableReason.ExpectedDataMissing;
        }

        private static RetainedDataUnavailableReason FailedSeriesReason(byte[] record)
        {
            PublicationFailure failure = ReviewBundleFormat.DecodeFailure(record);
            if (failure != null && failure.Reason == PublicationFailureReason.SeriesMismatch) return RetainedDataUnavailableReason.DigestMismatch;
            return RetainedDataUnavailableReason.ExpectedDataMissing;
        }

        // [Constraint] ExecutionBinding's rule: ids differing only in ASCII letter case name one execution.
        private static bool SameExecution(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (AsciiLower(a[i]) != AsciiLower(b[i])) return false;
            return true;
        }

        private static char AsciiLower(char c)
        {
            return c >= 'A' && c <= 'Z' ? (char)(c + ('a' - 'A')) : c;
        }

        private static PublishedFile Find(ImmutableArray<PublishedFile> files, string path)
        {
            if (files.IsDefault) return null;
            foreach (PublishedFile file in files)
                if (file != null && string.Equals(file.RelativePath, path)) return file;
            return null;
        }

        private static bool Same(EvidenceReference a, EvidenceReference b)
        {
            return a != null && b != null && SameExecution(a.ExecutionId, b.ExecutionId) && string.Equals(a.ItemId, b.ItemId) && a.InventoryRevision == b.InventoryRevision
                && string.Equals(a.Generation, b.Generation) && a.Length == b.Length && string.Equals(a.Sha256, b.Sha256);
        }

        private static bool SameSeries(SampleSeriesReference a, SampleSeriesReference b)
        {
            return a.Count == b.Count && a.Revision == b.Revision && string.Equals(a.Sha256, b.Sha256);
        }

        // [Constraint] ReadSeriesRequest.Expected's rule: null, or a non-negative Count and Revision with a Sha256 of
        //   64 lowercase hex digits.
        private static bool UsableExpectation(SampleSeriesReference expected)
        {
            return expected == null || expected.Count >= 0 && expected.Revision >= 0 && LowerHex(expected.Sha256);
        }

        private static bool LowerHex(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length != 64) return false;
            for (int i = 0; i < text.Length; i++)
                if (!(text[i] >= '0' && text[i] <= '9' || text[i] >= 'a' && text[i] <= 'f')) return false;
            return true;
        }

        private enum CopyKind { Bytes, Lost, Changed, Transient, Expired, Cancelled }

        private sealed class Copy
        {
            internal Copy(CopyKind kind, byte[] bytes, ImmutableArray<byte> content) { Kind = kind; Bytes = bytes; Content = content; }
            internal CopyKind Kind { get; }
            internal byte[] Bytes { get; }
            internal ImmutableArray<byte> Content { get; }

            internal static Copy Of(CopyKind kind)
            {
                return new Copy(kind, null, default(ImmutableArray<byte>));
            }
        }
    }
}
