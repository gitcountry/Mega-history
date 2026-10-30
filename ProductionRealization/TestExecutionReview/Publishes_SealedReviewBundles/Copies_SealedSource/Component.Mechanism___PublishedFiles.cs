// ◆ Proportional complete-file qualification with bounded retained pages and the original caller cut.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        // [Constraint] the retained-output and qualification law is IPublicationRead's (ReadPublishedSeries,
        //   ReadPublishedPayload). Private qualification may advance through several fixed-memory passes under the
        //   SAME original cut and admission. Output positions never authorize skipping hash/grammar/source
        //   qualification.
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.FromIndex < 0 || request.MaxItems < 1
                || !UsableSeriesExpectation(request.Expected)) return SeriesResult(SeriesReadStatus.Refused);
            if (!ReadProfileUsable()) return SeriesResult(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
            PublicationReadHold hold = null; SeriesAnswer result;
            try
            {
                PublicationReadResult context = ProportionalContext(request.Binding, request.Cut, cancellation,
                    request.Expected == null ? ChunkBytes : checked(ChunkBytes + 512 + StringDecoded(request.Expected.Sha256)));
                hold = context.Hold;
                result = ReadSeriesFromContext(context, request, cancellation);
            }
            catch (BundleReadEnded ended) { result = SeriesResult(ended.End == CutEnd.Expired ? SeriesReadStatus.Expired : SeriesReadStatus.Cancelled); }
            catch (PublicationLeaseEnded) { result = SeriesResult(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.Storage); }
            catch (PublicationDataMismatch mismatch) { result = SeriesResult(SeriesReadStatus.Unavailable, DataReason(mismatch.Issue)); }
            catch (Exception failure) when (failure is InvalidDataException || failure is EndOfStreamException || failure is ArgumentException || failure is OverflowException)
            { result = SeriesResult(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch); }
            catch (BundleReadPressure) { result = SeriesResult(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.Storage); }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            { result = SeriesResult(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.Storage); }
            finally { FinishReadCall(hold, false); }
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp), cancellation.IsCancellationRequested);
            return end == CutEnd.None ? result : SeriesResult(end == CutEnd.Expired ? SeriesReadStatus.Expired : SeriesReadStatus.Cancelled);
        }

        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Item == null || request.Item.Length < 0
                || !LowerHex(request.Item.Sha256) || request.Offset < 0 || request.MaxBytes < 1)
                return PayloadResult(PayloadStatus.Refused);
            if (!ReadProfileUsable()) return PayloadResult(PayloadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
            PublicationReadHold hold = null; PayloadAnswer result;
            try
            {
                EvidenceReference item = request.Item;
                long extra = checked(ChunkBytes + 1024 + StringDecoded(item.ExecutionId) + StringDecoded(item.ItemId)
                    + StringDecoded(item.Generation) + StringDecoded(item.Sha256));
                PublicationReadResult context = ProportionalContext(request.Binding, request.Cut, cancellation, extra);
                hold = context.Hold; result = ReadPayloadFromContext(context, request, cancellation);
            }
            catch (BundleReadEnded ended) { result = PayloadResult(ended.End == CutEnd.Expired ? PayloadStatus.Expired : PayloadStatus.Cancelled); }
            catch (PublicationLeaseEnded) { result = PayloadResult(PayloadStatus.Unavailable, RetainedDataUnavailableReason.Storage); }
            catch (PublicationDataMismatch mismatch) { result = PayloadResult(PayloadStatus.Unavailable, DataReason(mismatch.Issue)); }
            catch (Exception failure) when (failure is InvalidDataException || failure is EndOfStreamException || failure is ArgumentException || failure is OverflowException)
            { result = PayloadResult(PayloadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch); }
            catch (BundleReadPressure) { result = PayloadResult(PayloadStatus.Unavailable, RetainedDataUnavailableReason.Storage); }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            { result = PayloadResult(PayloadStatus.Unavailable, RetainedDataUnavailableReason.Storage); }
            finally { FinishReadCall(hold, false); }
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp), cancellation.IsCancellationRequested);
            return end == CutEnd.None ? result : PayloadResult(end == CutEnd.Expired ? PayloadStatus.Expired : PayloadStatus.Cancelled);
        }

        private PublicationReadResult ProportionalContext(ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation, long extraDecoded)
        {
            PublicationReadCursor cursor = null;
            while (true)
            {
                PublicationReadResult result = ReadCore(new ReadPublicationRequest(binding,
                    new PublicationReadWorkBudget(long.MaxValue), cursor, cut), null,
                    PublicationReadOperation.Proportional, cancellation, extraDecoded);
                if (result.Status != PublicationReadStatus.Scanning) return result;
                cursor = result.Progress.Continuation;
            }
        }

        private SeriesAnswer ReadSeriesFromContext(PublicationReadResult context, ReadSeriesRequest request,
            CancellationToken cancellation)
        {
            if (context.Status == PublicationReadStatus.Absent) return SeriesResult(SeriesReadStatus.Missing);
            if (context.Status == PublicationReadStatus.Expired) return SeriesResult(SeriesReadStatus.Expired);
            if (context.Status == PublicationReadStatus.Cancelled) return SeriesResult(SeriesReadStatus.Cancelled);
            if (context.Status == PublicationReadStatus.Failed)
                return SeriesResult(SeriesReadStatus.Unavailable, context.Failure.Reason == PublicationFailureReason.SeriesMismatch
                    ? RetainedDataUnavailableReason.DigestMismatch : RetainedDataUnavailableReason.ExpectedDataMissing);
            if (context.Status != PublicationReadStatus.Found)
                return SeriesResult(SeriesReadStatus.Unavailable, context.Status == PublicationReadStatus.Incomplete
                    ? RetainedDataUnavailableReason.ExpectedDataMissing : RetainedDataUnavailableReason.Storage);
            PublicationReadHold hold = context.Hold;
            if (context.Header.Spine == null) return SeriesResult(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            SampleSeriesReference original = context.Header.Spine.Series;
            if (original == null) return request.Expected == null ? SeriesResult(SeriesReadStatus.Missing)
                : SeriesResult(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            if (request.Expected != null && !SameSeries(request.Expected, original))
                return SeriesResult(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            if (original.Count < 0) return SeriesResult(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            PublishedFile file = FindQualifiedFile(hold, ReviewBundleFormat.SeriesPath, request.Cut, cancellation);
            if (file == null) return SeriesResult(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
            int capacity = (int)Math.Min((long)request.MaxItems, Math.Max(0, original.Count - Math.Min(request.FromIndex, original.Count)));
            long slots = PublicationSelectedRows.SlotReservation(capacity);
            long free = hold.Reserved - hold.FixedDecoded - hold.SelectorDecoded - hold.HeaderDecoded;
            if (slots > free || _readAdmission.MaxDecodedRowBytes > free - slots) throw new BundleReadPressure(false);
            var samples = new MachineSample[capacity]; int selected = 0; long selectedDecoded = 0; bool closed = capacity == 0;
            var scan = new SeriesScan();
            string path = Path.Combine(_root, hold.Namespace, Native(file.RelativePath));
            CheckReadActive(hold, request.Cut, cancellation);
            using (var native = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var digest = new SHA256Managed())
            {
                CheckReadActive(hold, request.Cut, cancellation);
                if (native.Length != file.Length) throw new PublicationDataMismatch(PublicationReadIssue.DigestMismatch);
                using (var input = new QualifiedReadStream(native, digest, _time, request.Cut, cancellation,
                    file.Length, 0, long.MaxValue))
                using (var binary = new BinaryReader(input, Encoding.UTF8, true))
                {
                    while (!scan.Complete)
                    {
                        CheckReadActive(hold, request.Cut, cancellation);
                        var reader = new BundleValueReader(binary, file.Length, input.Position, _time, request.Cut,
                            cancellation, _readAdmission.MaxDecodedRowBytes, long.MaxValue);
                        scan.Advance(reader);
                        if (!closed && scan.HasCurrent && scan.CurrentOrdinal >= request.FromIndex)
                        {
                            long spent = _readAdmission.MaxDecodedRowBytes - reader.RemainingDecoded;
                            if (spent > free - slots - selectedDecoded - _readAdmission.MaxDecodedRowBytes)
                            {
                                if (selected == 0) throw new BundleReadPressure(false);
                                closed = true;
                            }
                            else { samples[selected++] = scan.Current; selectedDecoded += spent; closed = selected == capacity; }
                        }
                        scan.ClearCurrent();
                    }
                    if (scan.Count != original.Count || !string.Equals(FinishDigest(digest), file.Sha256, StringComparison.Ordinal))
                        throw new PublicationDataMismatch(PublicationReadIssue.DigestMismatch);
                }
            }
            CheckReadActive(hold, request.Cut, cancellation);
            if (selected == 0 && request.FromIndex < original.Count) throw new BundleReadPressure(false);
            return new SeriesAnswer(SeriesReadStatus.Read, ImmutableArray.Create(samples, 0, selected), original.Count,
                request.FromIndex >= original.Count - selected, RetainedDataUnavailableReason.None);
        }

        private PayloadAnswer ReadPayloadFromContext(PublicationReadResult context, PayloadRequest request,
            CancellationToken cancellation)
        {
            if (context.Status == PublicationReadStatus.Absent) return PayloadResult(PayloadStatus.Missing);
            if (context.Status == PublicationReadStatus.Expired) return PayloadResult(PayloadStatus.Expired);
            if (context.Status == PublicationReadStatus.Cancelled) return PayloadResult(PayloadStatus.Cancelled);
            if (context.Status == PublicationReadStatus.Failed)
            {
                bool namedMismatch = context.Failure.Reason == PublicationFailureReason.SourcePayloadMismatch
                    && context.Failure.ItemCount > 0 && SameItem(ReadFirstFailureItem(context.Hold, request.Cut, cancellation), request.Item);
                return PayloadResult(PayloadStatus.Unavailable, namedMismatch ? RetainedDataUnavailableReason.DigestMismatch
                    : RetainedDataUnavailableReason.ExpectedDataMissing);
            }
            if (context.Status != PublicationReadStatus.Found)
                return PayloadResult(PayloadStatus.Unavailable, context.Status == PublicationReadStatus.Incomplete
                    ? RetainedDataUnavailableReason.ExpectedDataMissing : RetainedDataUnavailableReason.Storage);
            PublicationReadHold hold = context.Hold;
            if (!string.Equals(Key(request.Item.ExecutionId), hold.Namespace, StringComparison.Ordinal))
                return PayloadResult(PayloadStatus.Missing);
            SealedPayload? payload; bool reviewCopy;
            FindQualifiedItem(hold, request.Item, request.Cut, cancellation, out payload, out reviewCopy);
            if (!payload.HasValue) return PayloadResult(PayloadStatus.Missing);
            if (payload == SealedPayload.Retired || payload == SealedPayload.Present && !reviewCopy) return PayloadResult(PayloadStatus.Retired);
            if (payload == SealedPayload.Unavailable) return PayloadResult(PayloadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
            PublishedFile file = FindQualifiedFile(hold, ReviewBundleFormat.PayloadPath(request.Item), request.Cut, cancellation);
            if (file == null) return PayloadResult(PayloadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
            if (file.Length != request.Item.Length || !string.Equals(file.Sha256, request.Item.Sha256, StringComparison.Ordinal))
                return PayloadResult(PayloadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            long from = Math.Min(request.Offset, file.Length); long count = Math.Min(request.MaxBytes, file.Length - from);
            long free = hold.Reserved - hold.FixedDecoded - hold.SelectorDecoded - hold.HeaderDecoded;
            if (count > int.MaxValue || count > (free - 128) / 2) throw new BundleReadPressure(false);
            var output = new byte[(int)count]; var buffer = new byte[ChunkBytes]; long position = 0;
            CheckReadActive(hold, request.Cut, cancellation);
            using (var native = new FileStream(Path.Combine(_root, hold.Namespace, Native(file.RelativePath)), FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var digest = new SHA256Managed())
            {
                CheckReadActive(hold, request.Cut, cancellation);
                if (native.Length != file.Length) throw new PublicationDataMismatch(PublicationReadIssue.DigestMismatch);
                while (position < file.Length)
                {
                    CheckReadActive(hold, request.Cut, cancellation);
                    int read = native.Read(buffer, 0, (int)Math.Min((long)buffer.Length, file.Length - position));
                    if (read == 0) throw new EndOfStreamException();
                    digest.TransformBlock(buffer, 0, read, null, 0);
                    long copyFrom = Math.Max(position, from); long copyTo = Math.Min(position + read, from + count);
                    if (copyTo > copyFrom) Buffer.BlockCopy(buffer, (int)(copyFrom - position), output,
                        (int)(copyFrom - from), (int)(copyTo - copyFrom));
                    position += read;
                }
                if (!string.Equals(FinishDigest(digest), file.Sha256, StringComparison.Ordinal))
                    throw new PublicationDataMismatch(PublicationReadIssue.DigestMismatch);
            }
            CheckReadActive(hold, request.Cut, cancellation);
            return new PayloadAnswer(PayloadStatus.Bytes, ImmutableArray.Create(output), file.Length, file.Sha256, RetainedDataUnavailableReason.None);
        }

        private PublishedFile FindQualifiedFile(PublicationReadHold hold, string relative, MonotonicCut cut, CancellationToken cancellation)
        {
            PublishedFile found = null; var table = new FileTableScan();
            string path = Path.Combine(_root, hold.Namespace, IndexName);
            CheckReadActive(hold, cut, cancellation);
            using (var native = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var digest = new SHA256Managed())
            {
                CheckReadActive(hold, cut, cancellation); long length = native.Length;
                using (var input = new QualifiedReadStream(native, digest, _time, cut, cancellation, length, 0, long.MaxValue))
                {
                    while (!table.Complete)
                    {
                        CheckReadActive(hold, cut, cancellation); table.Advance(input);
                        if (table.Current != null && string.Equals(table.Current.RelativePath, relative, StringComparison.Ordinal)) found = table.Current;
                    }
                    if (table.Count != hold.FileCount || !SameFile(table.Foundation, hold.FoundationFile)
                        || !string.Equals(FinishDigest(digest), hold.IndexDigest, StringComparison.Ordinal))
                        throw new PublicationDataMismatch(PublicationReadIssue.DigestMismatch);
                }
            }
            CheckReadActive(hold, cut, cancellation); return found;
        }

        private void FindQualifiedItem(PublicationReadHold hold, EvidenceReference item, MonotonicCut cut,
            CancellationToken cancellation, out SealedPayload? payload, out bool reviewCopy)
        {
            AdmitProportionalRows(hold, 3);
            payload = null; reviewCopy = false; var scan = new FoundationScan();
            PublishedFile file = hold.FoundationFile;
            CheckReadActive(hold, cut, cancellation);
            using (var native = new FileStream(Path.Combine(_root, hold.Namespace, Native(file.RelativePath)), FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var digest = new SHA256Managed())
            {
                CheckReadActive(hold, cut, cancellation);
                if (native.Length != file.Length) throw new PublicationDataMismatch(PublicationReadIssue.DigestMismatch);
                using (var input = new QualifiedReadStream(native, digest, _time, cut, cancellation, file.Length, 0, long.MaxValue))
                using (var binary = new BinaryReader(input, Encoding.UTF8, true))
                {
                    while (!scan.Complete)
                    {
                        CheckReadActive(hold, cut, cancellation);
                        var reader = new BundleValueReader(binary, file.Length, input.Position, _time, cut,
                            cancellation, _readAdmission.MaxDecodedRowBytes, long.MaxValue);
                        scan.Advance(reader);
                        if (scan.CurrentList == PublishedReviewList.Index && scan.CurrentIndex != null && SameItem(scan.CurrentIndex.Item, item))
                        { payload = scan.CurrentIndex.Payload; reviewCopy = scan.CurrentIndex.ReviewCopy; }
                        scan.ClearCurrent();
                    }
                    if (!scan.Counts.Index.HasValue || !string.Equals(FinishDigest(digest), file.Sha256, StringComparison.Ordinal))
                        throw new PublicationDataMismatch(PublicationReadIssue.DigestMismatch);
                }
            }
            CheckReadActive(hold, cut, cancellation);
        }

        private EvidenceReference ReadFirstFailureItem(PublicationReadHold hold, MonotonicCut cut, CancellationToken cancellation)
        {
            AdmitProportionalRows(hold, 3);
            EvidenceReference first = null; var scan = new FailureScan(); PublishedFile file = hold.FailureFile;
            CheckReadActive(hold, cut, cancellation);
            using (var native = new FileStream(Path.Combine(_root, hold.Namespace, FailureName), FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var digest = new SHA256Managed())
            {
                CheckReadActive(hold, cut, cancellation);
                if (native.Length != file.Length) throw new PublicationDataMismatch(PublicationReadIssue.DigestMismatch);
                using (var input = new QualifiedReadStream(native, digest, _time, cut, cancellation, file.Length, 0, long.MaxValue))
                using (var binary = new BinaryReader(input, Encoding.UTF8, true))
                {
                    while (!scan.Complete)
                    {
                        CheckReadActive(hold, cut, cancellation);
                        var reader = new BundleValueReader(binary, file.Length, input.Position, _time, cut,
                            cancellation, _readAdmission.MaxDecodedRowBytes, long.MaxValue);
                        scan.Advance(reader); if (scan.HasCurrent && scan.CurrentOrdinal == 0) first = scan.Current;
                        scan.ClearCurrent();
                    }
                    if (!string.Equals(FinishDigest(digest), file.Sha256, StringComparison.Ordinal))
                        throw new PublicationDataMismatch(PublicationReadIssue.DigestMismatch);
                }
            }
            CheckReadActive(hold, cut, cancellation); return first;
        }

        private void AdmitProportionalRows(PublicationReadHold hold, int rows)
        {
            long free = hold.Reserved - hold.FixedDecoded - hold.SelectorDecoded - hold.HeaderDecoded;
            if (free < 0 || _readAdmission.MaxDecodedRowBytes > free / rows) throw new BundleReadPressure(false);
        }

        private static bool SameSeries(SampleSeriesReference left, SampleSeriesReference right)
        { return left != null && right != null && left.Count == right.Count && left.Revision == right.Revision
            && string.Equals(left.Sha256, right.Sha256, StringComparison.Ordinal); }
        private static bool UsableSeriesExpectation(SampleSeriesReference series)
        { return series == null || series.Count >= 0 && series.Revision >= 0 && LowerHex(series.Sha256); }
        private static RetainedDataUnavailableReason DataReason(PublicationReadIssue issue)
        { return issue == PublicationReadIssue.DigestMismatch ? RetainedDataUnavailableReason.DigestMismatch : RetainedDataUnavailableReason.ExpectedDataMissing; }
        private static SeriesAnswer SeriesResult(SeriesReadStatus status, RetainedDataUnavailableReason reason = RetainedDataUnavailableReason.None)
        { return new SeriesAnswer(status, default(ImmutableArray<MachineSample>), 0, false, reason); }
        private static PayloadAnswer PayloadResult(PayloadStatus status, RetainedDataUnavailableReason reason = RetainedDataUnavailableReason.None)
        { return new PayloadAnswer(status, default(ImmutableArray<byte>), 0, null, reason); }
    }
}
