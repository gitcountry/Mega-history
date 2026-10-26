// ◆ Reads the sealed source before staging; one owned Adapter operation stages, verifies and renames.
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
    //   establishes no permanent loss: answer Unavailable and retry within later callers' bounds.
    //   ReadPublishedSeries/Payload preserve the same reason distinction; readiness keeps transient PublishOwed versus
    //   a durably confirmed definitive Failed. Never turn an unknown read into an empty value or terminal failure. No
    //   live snapshot or later history is read, so a retry after an uncertain publication derives the same foundation
    //   digest (AlreadyPublished when the namespace already holds it); entries with ReviewCopy false (exactly the
    //   retention-eligible inputs covered by a verified video) are not copied, so their later retirement changes
    //   nothing published.
    // [Constraint] Protocol: ReadPublication answers Found, Failed with the recorded failure, Incomplete, Absent or the
    //   read's own unavailability. ReadPublishedSeries and ReadPublishedPayload read the bundle's verified files,
    //   checked against their PublishedFile digest and, for a payload, the sealed binding: the portable result stays
    //   readable after the data root is gone.
    // [Constraint] Statuses: a namespace already holding this seal's bundle is Existing and its recorded failure
    //   Failed, both without reading the source; an Incomplete namespace is Incomplete and never restaged over. The
    //   caller's own lapse or withdrawal is Expired or Cancelled; the authority's Stale or Closed is StaleAuthority; a
    //   rename or failure write whose effect is unobserved is Uncertain; a request without grant, binding or digest, a
    //   source not Opened, a manifest of another digest or execution, and every other unestablished case are
    //   Unavailable. With several definitive losses the recorded Reason is the first found (entries in manifest
    //   order, then the series) and Items are the payloads found lost or changed.
    // [Constraint] Bundle layout: ReviewBundleFormat's FoundationPath first, then SeriesPath when the sealed source
    //   names a series, then each copied payload at its PayloadPath. Every payload is held in memory until the one
    //   StageVerifyRename (the port takes whole files).
    internal sealed class VerifiedSourceCopy : IReviewPublication, IPublicationRead
    {
        private const int PayloadPageBytes = 4 * 1024 * 1024;
        private const int SeriesPageItems = 4096;
        private const int FilePageBytes = 16 * 1024 * 1024;

        private readonly IEvidenceRead _evidence;
        private readonly IProjectionRules _projection;
        private readonly IPublicationStore _store;

        internal VerifiedSourceCopy(IEvidenceRead evidence, IProjectionRules projection, IPublicationStore store)
        {
            _evidence = evidence;
            _projection = projection;
            _store = store;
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
            if (!string.Equals(manifest.ManifestDigest, request.ManifestDigest) || !string.Equals(manifest.ExecutionId, executionId)) return Result(PublicationStatus.Unavailable);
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
                    staged[next] = new StagedFile(ReviewBundleFormat.PayloadPath(entry.Item), ImmutableArray.Create(copy.Bytes), entry.Item.Length, entry.Item.Sha256);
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
                if ((copy.Kind == CopyKind.Lost || copy.Kind == CopyKind.Changed) && reason == null) reason = PublicationFailureReason.SeriesUnreadable;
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
                case PublishOutcomeStatus.FailureRecorded: return RecordedNow(executionId, manifest.ManifestDigest, request, cancellation);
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
                if (foundation == null || read.Files.IsDefault || read.Files.Length == 0) return new PublicationAnswer(PublicationReadStatus.Unavailable, null, null);
                return new PublicationAnswer(PublicationReadStatus.Found, Reference(executionId, foundation.SourceManifestDigest, read.Files), null);
            }
            if (read.Status == PublishedReadStatus.Failed)
            {
                PublicationFailure failure = ReviewBundleFormat.DecodeFailure(read.FailureRecord);
                return failure == null ? new PublicationAnswer(PublicationReadStatus.Unavailable, null, null) : new PublicationAnswer(PublicationReadStatus.Failed, null, failure);
            }
            return new PublicationAnswer(ReadStatus(read.Status, cancellation), null, null);
        }

        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null) return new FoundationAnswer(PublicationReadStatus.Unavailable, null);
            PublishedRead read = _store.Read(request.Binding.ExecutionId, request.Cut, cancellation);
            if (read.Status != PublishedReadStatus.Found) return new FoundationAnswer(ReadStatus(read.Status, cancellation), null);
            ReviewFoundation foundation = ReviewBundleFormat.DecodeFoundation(read.Foundation);
            return foundation == null ? new FoundationAnswer(PublicationReadStatus.Unavailable, null) : new FoundationAnswer(PublicationReadStatus.Found, foundation);
        }

        // [Constraint] the published series of the bundle, Missing when nothing was published or the sealed source
        //   names none. An Expected that is not the sealed series is Unavailable(DigestMismatch); a failed or
        //   incomplete bundle, or a published series file the store cannot find whole, is
        //   Unavailable(ExpectedDataMissing); bytes or a sample count other than recorded are DigestMismatch; a read
        //   that failed is Unavailable(Storage).
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.FromIndex < 0 || request.MaxItems < 1 || !UsableExpectation(request.Expected)) return Series(SeriesReadStatus.Refused, RetainedDataUnavailableReason.None);
            string executionId = request.Binding.ExecutionId;
            PublishedRead read = _store.Read(executionId, request.Cut, cancellation);
            switch (read.Status)
            {
                case PublishedReadStatus.Found: break;
                case PublishedReadStatus.Absent: return Series(SeriesReadStatus.Missing, RetainedDataUnavailableReason.None);
                case PublishedReadStatus.Failed:
                case PublishedReadStatus.Incomplete: return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
                case PublishedReadStatus.Expired: return Series(SeriesReadStatus.Expired, RetainedDataUnavailableReason.None);
                default: return Unread(cancellation);
            }
            ReviewFoundation foundation = ReviewBundleFormat.DecodeFoundation(read.Foundation);
            if (foundation == null || foundation.Spine == null) return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
            SampleSeriesReference sealedSeries = foundation.Spine.Series;
            if (sealedSeries == null) return request.Expected == null ? Series(SeriesReadStatus.Missing, RetainedDataUnavailableReason.None) : Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
            if (request.Expected != null && !SameSeries(request.Expected, sealedSeries)) return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            PublishedFile file = Find(read.Files, ReviewBundleFormat.SeriesPath);
            if (file == null) return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
            Copy copy = ReadWhole(executionId, file.RelativePath, file.Length, file.Sha256, request.Cut, cancellation);
            if (copy.Kind == CopyKind.Changed) return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            if (copy.Kind != CopyKind.Bytes) return Unreadable(executionId, request.Cut, cancellation);
            ImmutableArray<MachineSample> samples = ReviewBundleFormat.DecodeSeries(copy.Bytes);
            if (samples.IsDefault) return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
            if (samples.Length != sealedSeries.Count) return Series(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            long from = Math.Min(request.FromIndex, samples.Length);
            int count = (int)Math.Min(request.MaxItems, samples.Length - from);
            var page = new MachineSample[count];
            for (int i = 0; i < count; i++) page[i] = samples[(int)from + i];
            return new SeriesAnswer(SeriesReadStatus.Read, ImmutableArray.Create(page), samples.Length, from + count == samples.Length, RetainedDataUnavailableReason.None);
        }

        // [Constraint] bytes of the bundle's copy of exactly the requested sealed item, whole-file verified against
        //   that binding before any page is answered. Without a readable copy the published standing decides: Missing
        //   when nothing was published or the bundle does not index the item; Retired when it was sealed Retired or
        //   not copied by design (ReviewCopy false); Unavailable(ExpectedDataMissing) when sealed Unavailable, or the
        //   bundle is incomplete or failed (for a failed bundle naming the item, its recorded reason:
        //   SourcePayloadMismatch is DigestMismatch); a copy of other bytes is DigestMismatch; a read that failed is
        //   Unavailable(Storage).
        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Item == null || request.Offset < 0 || request.MaxBytes < 1) return Payload(PayloadStatus.Refused, RetainedDataUnavailableReason.None);
            EvidenceReference item = request.Item;
            if (item.Length < 0 || item.Length > int.MaxValue || !LowerHex(item.Sha256)) return Payload(PayloadStatus.Refused, RetainedDataUnavailableReason.None);
            string executionId = request.Binding.ExecutionId;
            Copy copy = ReadWhole(executionId, ReviewBundleFormat.PayloadPath(item), item.Length, item.Sha256, request.Cut, cancellation);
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
            if (foundation == null || foundation.Index.IsDefault) return Payload(PayloadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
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

        // [Constraint] reads one sealed payload whole in bounded pages: Lost for Missing, Retired or
        //   Unavailable(ExpectedDataMissing); Changed for Unavailable(DigestMismatch), a page of another total length
        //   or digest, or whole bytes whose SHA-256 is not the sealed one; Transient for anything unestablished.
        private Copy ReadPayload(ExecutionBinding binding, EvidenceReference item, MonotonicCut cut, CancellationToken cancellation)
        {
            if (item == null || item.Length < 0 || item.Length > int.MaxValue) return Copy.Of(CopyKind.Transient);
            var bytes = new byte[item.Length];
            long offset = 0;
            while (offset < item.Length)
            {
                if (cancellation.IsCancellationRequested) return Copy.Of(CopyKind.Cancelled);
                PayloadAnswer answer = _evidence.ReadPayload(new PayloadRequest(binding, item, offset, Math.Min(PayloadPageBytes, item.Length - offset), cut), cancellation);
                if (answer == null) return Copy.Of(CopyKind.Transient);
                switch (answer.Status)
                {
                    case PayloadStatus.Bytes: break;
                    case PayloadStatus.Missing:
                    case PayloadStatus.Retired: return Copy.Of(CopyKind.Lost);
                    case PayloadStatus.Unavailable: return Copy.Of(Definitive(answer.Unavailable));
                    case PayloadStatus.Expired: return Copy.Of(CopyKind.Expired);
                    case PayloadStatus.Cancelled: return Copy.Of(CopyKind.Cancelled);
                    default: return Copy.Of(CopyKind.Transient);
                }
                if (answer.TotalLength != item.Length || !string.Equals(answer.Sha256, item.Sha256)) return Copy.Of(CopyKind.Changed);
                if (answer.Bytes.IsDefault || answer.Bytes.Length == 0 || answer.Bytes.Length > item.Length - offset) return Copy.Of(CopyKind.Transient);
                for (int i = 0; i < answer.Bytes.Length; i++) bytes[offset + i] = answer.Bytes[i];
                offset += answer.Bytes.Length;
            }
            if (!string.Equals(ReviewBundleFormat.Sha256(bytes), item.Sha256)) return Copy.Of(CopyKind.Changed);
            return new Copy(CopyKind.Bytes, bytes);
        }

        // [Constraint] reads the pinned series in bounded pages with the sealed reference as Expected and encodes it:
        //   Lost for Unavailable(ExpectedDataMissing), Changed for Unavailable(DigestMismatch), Transient for anything
        //   unestablished (Missing, Changing, Storage, Refused, a total other than the sealed count, no progress).
        private Copy ReadSeries(ExecutionBinding binding, SampleSeriesReference sealedSeries, MonotonicCut cut, CancellationToken cancellation)
        {
            if (sealedSeries.Count < 0 || sealedSeries.Count > int.MaxValue) return Copy.Of(CopyKind.Transient);
            var samples = new MachineSample[sealedSeries.Count];
            long from = 0;
            while (from < sealedSeries.Count)
            {
                if (cancellation.IsCancellationRequested) return Copy.Of(CopyKind.Cancelled);
                SeriesAnswer answer = _evidence.ReadSeries(new ReadSeriesRequest(binding, sealedSeries, from, SeriesPageItems, cut), cancellation);
                if (answer == null) return Copy.Of(CopyKind.Transient);
                switch (answer.Status)
                {
                    case SeriesReadStatus.Read: break;
                    case SeriesReadStatus.Unavailable: return Copy.Of(Definitive(answer.Unavailable));
                    case SeriesReadStatus.Expired: return Copy.Of(CopyKind.Expired);
                    case SeriesReadStatus.Cancelled: return Copy.Of(CopyKind.Cancelled);
                    default: return Copy.Of(CopyKind.Transient);
                }
                if (answer.Total != sealedSeries.Count || answer.Samples.IsDefault || answer.Samples.Length == 0 || answer.Samples.Length > sealedSeries.Count - from) return Copy.Of(CopyKind.Transient);
                for (int i = 0; i < answer.Samples.Length; i++) samples[from + i] = answer.Samples[i];
                from += answer.Samples.Length;
            }
            return new Copy(CopyKind.Bytes, ReviewBundleFormat.EncodeSeries(ImmutableArray.Create(samples)));
        }

        private static CopyKind Definitive(RetainedDataUnavailableReason reason)
        {
            if (reason == RetainedDataUnavailableReason.ExpectedDataMissing) return CopyKind.Lost;
            if (reason == RetainedDataUnavailableReason.DigestMismatch) return CopyKind.Changed;
            return CopyKind.Transient;
        }

        // [Constraint] reads one published file whole through bounded ReadFile pages and checks that nothing follows
        //   it: Bytes only for exactly that length and SHA-256; Changed for a shorter, longer or other file; Transient
        //   when any page could not be read.
        private Copy ReadWhole(string executionId, string path, long length, string sha256, MonotonicCut cut, CancellationToken cancellation)
        {
            if (length < 0 || length > int.MaxValue) return Copy.Of(CopyKind.Transient);
            var bytes = new byte[length];
            long offset = 0;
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
            return new Copy(CopyKind.Bytes, bytes);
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
                case PublishOutcomeStatus.VerifyFailed: return RecordedNow(executionId, failure.ManifestDigest, request, cancellation);
                case PublishOutcomeStatus.AlreadyPublished: return Published(PublicationStatus.Existing, executionId, failure.ManifestDigest, outcome.Files);
                default: return Unsettled(outcome.Status, cancellation);
            }
        }

        // [Constraint] the namespace holds a recorded failure: answered Failed only with that record read back.
        private PublicationResult RecordedNow(string executionId, string manifestDigest, PublishRequest request, CancellationToken cancellation)
        {
            PublishedRead read = _store.Read(executionId, request.Cut, cancellation);
            if (read.Status == PublishedReadStatus.Failed) return Recorded(read.FailureRecord, manifestDigest);
            if (read.Status == PublishedReadStatus.Expired) return Result(PublicationStatus.Expired);
            return Result(cancellation.IsCancellationRequested ? PublicationStatus.Cancelled : PublicationStatus.Unavailable);
        }

        private static PublicationResult Recorded(byte[] record, string manifestDigest)
        {
            PublicationFailure failure = ReviewBundleFormat.DecodeFailure(record);
            if (failure == null || !string.Equals(failure.ManifestDigest, manifestDigest)) return Result(PublicationStatus.Unavailable);
            return new PublicationResult(PublicationStatus.Failed, null, failure);
        }

        private static PublicationResult Standing(PublishedRead read, string executionId, string manifestDigest)
        {
            ReviewFoundation foundation = ReviewBundleFormat.DecodeFoundation(read.Foundation);
            if (foundation == null || !string.Equals(foundation.SourceManifestDigest, manifestDigest)) return Result(PublicationStatus.Unavailable);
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

        private static RetainedDataUnavailableReason FailedReason(byte[] record, EvidenceReference item)
        {
            PublicationFailure failure = ReviewBundleFormat.DecodeFailure(record);
            if (failure == null || failure.Items.IsDefault) return RetainedDataUnavailableReason.ExpectedDataMissing;
            foreach (EvidenceReference lost in failure.Items)
                if (Same(lost, item) && failure.Reason == PublicationFailureReason.SourcePayloadMismatch) return RetainedDataUnavailableReason.DigestMismatch;
            return RetainedDataUnavailableReason.ExpectedDataMissing;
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
            return a != null && b != null && string.Equals(a.ExecutionId, b.ExecutionId) && string.Equals(a.ItemId, b.ItemId) && a.InventoryRevision == b.InventoryRevision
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
            internal Copy(CopyKind kind, byte[] bytes) { Kind = kind; Bytes = bytes; }
            internal CopyKind Kind { get; }
            internal byte[] Bytes { get; }

            internal static Copy Of(CopyKind kind)
            {
                return new Copy(kind, null);
            }
        }
    }
}
