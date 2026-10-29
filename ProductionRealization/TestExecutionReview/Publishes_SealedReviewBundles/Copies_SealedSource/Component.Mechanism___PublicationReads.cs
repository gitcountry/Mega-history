// ◆ Full-prefix original-byte qualification and bounded page progress over scoped native reads.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private sealed class PublicationLeaseEnded : Exception { }
        private sealed class PublicationDataMismatch : Exception
        {
            internal PublicationDataMismatch(PublicationReadIssue issue) { Issue = issue; }
            internal PublicationReadIssue Issue { get; }
        }
        private sealed class PublicationReadResult
        {
            internal PublicationReadStatus Status;
            internal PublicationReadIssue Issue;
            internal PublicationReadProgress Progress;
            internal PublicationRef Publication;
            internal ReviewHeader Header;
            internal PublicationFailure Failure;
            internal PublicationPage Page;
            internal bool Missing;
            internal PublicationReadHold Hold;
        }

        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation)
        {
            PublicationReadResult result = ReadCore(request, null, PublicationReadOperation.Publication, cancellation);
            return new PublicationAnswer(result.Status, result.Publication, result.Failure, result.Progress, result.Issue);
        }
        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation)
        {
            PublicationReadResult result = ReadCore(request, null, PublicationReadOperation.Foundation, cancellation);
            return new FoundationAnswer(result.Status, result.Header, result.Progress, result.Issue);
        }
        public PublicationPageAnswer ReadPublicationPage(ReadPublicationPageRequest request, CancellationToken cancellation)
        {
            ReadPublicationRequest read = request == null ? null : new ReadPublicationRequest(request.Binding,
                request.WorkBudget, request.Continuation, request.Cut);
            PublicationReadResult result = ReadCore(read, request, PublicationReadOperation.Page, cancellation);
            PublicationPageStatus status;
            switch (result.Status)
            {
                case PublicationReadStatus.Found: status = result.Missing ? PublicationPageStatus.Missing : PublicationPageStatus.Page; break;
                case PublicationReadStatus.Absent: status = PublicationPageStatus.Absent; break;
                case PublicationReadStatus.Incomplete: case PublicationReadStatus.Failed: status = PublicationPageStatus.Incomplete; break;
                case PublicationReadStatus.Expired: status = PublicationPageStatus.Expired; break;
                case PublicationReadStatus.Cancelled: status = PublicationPageStatus.Cancelled; break;
                case PublicationReadStatus.Scanning: status = PublicationPageStatus.Scanning; break;
                case PublicationReadStatus.StaleContinuation: status = PublicationPageStatus.StaleContinuation; break;
                case PublicationReadStatus.Refused: status = PublicationPageStatus.Refused; break;
                default: status = PublicationPageStatus.Unavailable; break;
            }
            return new PublicationPageAnswer(status, result.Page, result.Progress, result.Issue);
        }

        private PublicationReadResult ReadCore(ReadPublicationRequest request, ReadPublicationPageRequest page,
            PublicationReadOperation operation, CancellationToken cancellation, long extraDecoded = 0)
        {
            PublicationReadResult result = ReadCoreOwned(request, page, operation, cancellation, extraDecoded);
            if (request == null || _time == null || result.Status == PublicationReadStatus.Refused
                && result.Issue == PublicationReadIssue.Invalid) return result;
            PublicationReadCursor cursor = result.Progress == null ? result.Page == null ? null
                : result.Page.Continuation : result.Progress.Continuation;
            // [Constraint] this gate follows ALL native and managed owner cleanup. A late close, elapsed cut or
            //   expired lease cannot leave a previously prepared success/progress result usable.
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end != CutEnd.None)
            {
                ReleasePublicationRead(cursor);
                if (result.Hold != null) FinishReadCall(result.Hold, false);
                return ReadResult(end == CutEnd.Expired ? PublicationReadStatus.Expired : PublicationReadStatus.Cancelled, PublicationReadIssue.None);
            }
            if (result.Hold != null && (result.Hold.Released || ReadExpired(result.Hold)))
            {
                FinishReadCall(result.Hold, false);
                return ReadResult(PublicationReadStatus.StaleContinuation, PublicationReadIssue.None);
            }
            if (cursor != null)
            {
                bool live = false;
                lock (_capacityGate)
                {
                    SweepPublicationReads();
                    foreach (PublicationReadHold hold in _publicationReads)
                        if (!hold.Released && string.Equals(cursor.Token, hold.Token, StringComparison.Ordinal)) { live = true; break; }
                }
                if (!live) return ReadResult(PublicationReadStatus.StaleContinuation, PublicationReadIssue.None);
            }
            return result;
        }

        private PublicationReadResult ReadCoreOwned(ReadPublicationRequest request, ReadPublicationPageRequest page,
            PublicationReadOperation operation, CancellationToken cancellation, long extraDecoded)
        {
            if (request == null || request.Binding == null || Key(request.Binding.ExecutionId) == null
                || request.WorkBudget == null || request.WorkBudget.MaxInputBytes <= 0 || !UsablePageSelector(page, operation))
                return ReadResult(PublicationReadStatus.Refused, PublicationReadIssue.Invalid);
            if (!ReadProfileUsable()) return ReadResult(PublicationReadStatus.Unavailable, PublicationReadIssue.ReaderCapacity);
            PublicationReadHold hold = null; bool retain = false;
            try
            {
                CheckCut(request.Cut, cancellation);
                PublicationReadIssue issue; bool stale;
                hold = AcquireRead(request.Binding, operation, page, request.Continuation, out issue, out stale);
                if (hold == null) return ReadResult(stale ? PublicationReadStatus.StaleContinuation
                    : issue == PublicationReadIssue.Foreign ? PublicationReadStatus.Refused : PublicationReadStatus.Unavailable, issue);
                if (hold.SelectorDecoded == 0)
                {
                    hold.SelectorDecoded = checked(SelectorDecodedBytes(request.Binding, page) + extraDecoded);
                    long slots = page == null ? 0 : PublicationSelectedRows.SlotReservation(page.PageBudget.MaxItems);
                    if (hold.SelectorDecoded > hold.Reserved - hold.FixedDecoded - slots
                        || slots > hold.Reserved - hold.FixedDecoded)
                        return ReadResult(PublicationReadStatus.Unavailable, PublicationReadIssue.ReaderCapacity);
                    if (page != null) hold.Selected = new PublicationSelectedRows(page);
                }
                long work = request.WorkBudget.MaxInputBytes;
                long decodedWork = hold.Reserved - hold.FixedDecoded - hold.SelectorDecoded
                    - hold.HeaderDecoded - hold.PendingDecoded - (hold.Selected == null ? 0 : hold.Selected.Reserved);
                long beforePass = hold.CompletedPasses; long beforeOffset = hold.InputOffset;
                while (true)
                {
                    CheckReadActive(hold, request.Cut, cancellation);
                    if (hold.Part == PublicationReadPart.Complete)
                    {
                        PublicationReadResult completed = CompleteRead(hold, request.Cut, cancellation, out retain);
                        CheckReadActive(hold, request.Cut, cancellation); return completed;
                    }
                    if (hold.Part == PublicationReadPart.Inspect)
                    {
                        PublicationReadResult inspected = InspectPublication(hold, request.Cut, cancellation);
                        if (inspected != null) return inspected;
                    }
                    if (work <= 0 || decodedWork < Math.Max(8192, _readAdmission.MaxDecodedRowBytes))
                    {
                        bool advanced = hold.CompletedPasses > beforePass || hold.InputOffset > beforeOffset;
                        if (!advanced) return ReadResult(PublicationReadStatus.Unavailable,
                            work <= 0 ? PublicationReadIssue.WorkBudget : PublicationReadIssue.ReaderCapacity);
                        retain = true;
                        return new PublicationReadResult { Status = PublicationReadStatus.Scanning,
                            Progress = Progress(hold), Issue = PublicationReadIssue.None };
                    }
                    long previousPass = hold.CompletedPasses; long previousOffset = hold.InputOffset;
                    PublicationReadIssue stopped = AdvancePublicationFile(hold, ref work, ref decodedWork, request.Cut, cancellation);
                    if (stopped != PublicationReadIssue.None)
                    {
                        bool advanced = hold.CompletedPasses > beforePass || hold.InputOffset > beforeOffset;
                        if (!advanced) return ReadResult(PublicationReadStatus.Unavailable, stopped);
                        retain = true;
                        return new PublicationReadResult { Status = PublicationReadStatus.Scanning, Progress = Progress(hold) };
                    }
                    if (hold.Part != PublicationReadPart.Complete && hold.CompletedPasses == previousPass && hold.InputOffset == previousOffset)
                    {
                        bool advanced = hold.CompletedPasses > beforePass || hold.InputOffset > beforeOffset;
                        if (!advanced) return ReadResult(PublicationReadStatus.Unavailable,
                            decodedWork < Math.Max(8192, _readAdmission.MaxDecodedRowBytes)
                                ? PublicationReadIssue.ReaderCapacity : PublicationReadIssue.WorkBudget);
                        retain = true;
                        return new PublicationReadResult { Status = PublicationReadStatus.Scanning, Progress = Progress(hold) };
                    }
                }
            }
            catch (BundleReadEnded ended)
            { retain = false; return ReadResult(ended.End == CutEnd.Expired ? PublicationReadStatus.Expired : PublicationReadStatus.Cancelled, PublicationReadIssue.None); }
            catch (PublicationLeaseEnded) { retain = false; return ReadResult(PublicationReadStatus.StaleContinuation, PublicationReadIssue.None); }
            catch (BundleReadPressure pressure)
            { retain = false; return ReadResult(PublicationReadStatus.Unavailable, pressure.InputWork ? PublicationReadIssue.WorkBudget : PublicationReadIssue.ReaderCapacity); }
            catch (PublicationDataMismatch mismatch) { retain = false; return ReadResult(PublicationReadStatus.Incomplete, mismatch.Issue); }
            catch (Exception failure) when (failure is EndOfStreamException || failure is InvalidDataException
                || failure is ArgumentException || failure is OverflowException)
            { retain = false; return ReadResult(PublicationReadStatus.Incomplete, PublicationReadIssue.Corrupt); }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            { retain = false; return ReadResult(PublicationReadStatus.Unavailable, PublicationReadIssue.Storage); }
            finally { FinishReadCall(hold, retain, retain && hold != null && hold.Part == PublicationReadPart.Complete
                && operation == PublicationReadOperation.Proportional); }
        }

        private void CheckReadActive(PublicationReadHold hold, MonotonicCut cut, CancellationToken cancellation)
        {
            CheckCut(cut, cancellation);
            if (hold.Released || ReadExpired(hold)) throw new PublicationLeaseEnded();
        }
        private static PublicationReadProgress Progress(PublicationReadHold hold)
        { return new PublicationReadProgress(hold.CompletedPasses, hold.InputOffset, new PublicationReadCursor(hold.Token)); }
        private static PublicationReadResult ReadResult(PublicationReadStatus status, PublicationReadIssue issue)
        { return new PublicationReadResult { Status = status, Issue = issue }; }

        private PublicationReadResult InspectPublication(PublicationReadHold hold, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!QualifiedRoot(_root) || !PlainDirectory(_root))
                return ReadResult(PublicationReadStatus.Unavailable, PublicationReadIssue.Storage);
            string space = Path.Combine(_root, hold.Namespace);
            CheckReadActive(hold, cut, cancellation);
            FileAttributes attributes;
            try { attributes = File.GetAttributes(space); }
            catch (Exception missing) when (missing is FileNotFoundException || missing is DirectoryNotFoundException)
            {
                CheckReadActive(hold, cut, cancellation);
                return ReadResult(PlainDirectory(_root) ? PublicationReadStatus.Absent : PublicationReadStatus.Unavailable,
                    PublicationReadIssue.None);
            }
            if ((attributes & FileAttributes.Directory) == 0 || (attributes & FileAttributes.ReparsePoint) != 0)
                return ReadResult(PublicationReadStatus.Incomplete, PublicationReadIssue.Corrupt);
            long length;
            if (OriginalFileLength(Path.Combine(space, IndexName), cut, cancellation, out length))
            {
                hold.InputLength = length; hold.Table = new FileTableScan();
                hold.Digest = new SHA256Managed(); hold.Part = PublicationReadPart.Table; return null;
            }
            if (!OriginalFileLength(Path.Combine(space, FailureName), cut, cancellation, out length))
                return ReadResult(PublicationReadStatus.Incomplete, PublicationReadIssue.ExpectedDataMissing);
            hold.InputLength = length; hold.FailureFile = new PublishedFile(FailureName, length, null);
            hold.Failure = new FailureScan(); hold.Digest = new SHA256Managed(); hold.Part = PublicationReadPart.Failure;
            return null;
        }

        private bool OriginalFileLength(string file, MonotonicCut cut, CancellationToken cancellation, out long length)
        {
            length = 0; CheckCut(cut, cancellation);
            try
            {
                FileAttributes attributes = File.GetAttributes(file);
                if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                    throw new InvalidDataException("Not an original plain publication file.");
                CheckCut(cut, cancellation);
                using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                { CheckCut(cut, cancellation); length = input.Length; }
                CheckCut(cut, cancellation); return true;
            }
            catch (Exception missing) when (missing is FileNotFoundException || missing is DirectoryNotFoundException) { return false; }
        }

        private PublicationReadIssue AdvancePublicationFile(PublicationReadHold hold, ref long work, ref long decodedWork,
            MonotonicCut cut, CancellationToken cancellation)
        {
            PublicationReadPart part = hold.Part;
            if (part == PublicationReadPart.Foundation || part == PublicationReadPart.Failure)
                return AdvanceBundleWindow(hold, ref work, ref decodedWork, cut, cancellation);
            string relative = part == PublicationReadPart.Table || part == PublicationReadPart.Uniqueness ? IndexName
                : part == PublicationReadPart.Foundation ? hold.FoundationFile.RelativePath : FailureName;
            string file = Path.Combine(_root, hold.Namespace, Native(relative));
            CheckReadActive(hold, cut, cancellation);
            using (var native = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                CheckReadActive(hold, cut, cancellation);
                if (native.Length != hold.InputLength) throw new PublicationDataMismatch(PublicationReadIssue.DigestMismatch);
                CheckReadActive(hold, cut, cancellation); native.Seek(hold.InputOffset, SeekOrigin.Begin);
                using (var qualified = new QualifiedReadStream(native, hold.Digest, _time, cut, cancellation,
                    hold.InputLength, hold.InputOffset, work))
                {
                    while (hold.Part == part && work > 0 && decodedWork >= Math.Max(8192, _readAdmission.MaxDecodedRowBytes))
                    {
                        CheckReadActive(hold, cut, cancellation);
                        long before = qualified.Position;
                        {
                            if (qualified.RemainingInput < MaxIndexLineCharacters + 1 && qualified.Position < qualified.Length)
                                return PublicationReadIssue.WorkBudget;
                            hold.Table.Advance(qualified);
                            if (hold.Table.Current != null)
                            {
                                if (part == PublicationReadPart.Uniqueness)
                                    hold.Uniqueness.Observe(hold.Table.Current, hold.Table.CurrentOrdinal);
                                else
                                {
                                    long length;
                                    if (!OriginalFileLength(Path.Combine(_root, hold.Namespace, Native(hold.Table.Current.RelativePath)),
                                        cut, cancellation, out length) || length != hold.Table.Current.Length)
                                        throw new PublicationDataMismatch(PublicationReadIssue.ExpectedDataMissing);
                                }
                            }
                            // [Constraint] a line's parser/storage metadata is bounded by its actual grammar, not a
                            //   retained table. Charge each atom's temporary strings/objects in this call's work.
                            decodedWork -= 8192;
                        }
                        long consumed = qualified.Position - before;
                        hold.InputOffset = qualified.Position; work -= consumed;
                        if (FilePhaseComplete(hold)) { CompleteFilePhase(hold); return PublicationReadIssue.None; }
                        if (consumed == 0 && work <= 0) return PublicationReadIssue.WorkBudget;
                    }
                }
            }
            return PublicationReadIssue.None;
        }

        private long AvailableSelection(PublicationReadHold hold, long rawWindowBytes)
        {
            long available = hold.Reserved - hold.FixedDecoded - hold.SelectorDecoded - hold.HeaderDecoded
                - hold.PendingDecoded - (hold.Selected == null ? 0 : hold.Selected.Reserved) - rawWindowBytes;
            return available < 0 || _readAdmission.MaxDecodedRowBytes > available / 2
                ? -1 : available - _readAdmission.MaxDecodedRowBytes * 2;
        }
        private void ObserveFoundationRow(PublicationReadHold hold, long decoded, long rawWindowBytes,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (hold.Selected == null) return;
            hold.Selected.ObserveParent(hold.Foundation, AvailableSelection(hold, rawWindowBytes));
            if (hold.Selected.Wants(hold.Foundation))
                hold.Selected.Keep(hold.Foundation, SelectedEncodedBytes(hold.Foundation, cut, cancellation), decoded,
                    AvailableSelection(hold, rawWindowBytes));
        }
        private static bool FilePhaseComplete(PublicationReadHold hold)
        {
            return hold.Part == PublicationReadPart.Table || hold.Part == PublicationReadPart.Uniqueness ? hold.Table.Complete
                : hold.Part == PublicationReadPart.Foundation ? hold.Foundation.Complete : hold.Failure.Complete;
        }
        private void CompleteFilePhase(PublicationReadHold hold)
        {
            string digest = FinishDigest(hold.Digest); hold.Digest.Dispose(); hold.Digest = null;
            hold.CompletedPasses++;
            if (hold.Part == PublicationReadPart.Table)
            {
                hold.IndexDigest = digest; hold.FoundationFile = hold.Table.Foundation; hold.FileCount = hold.Table.Count;
                if (!hold.Table.StrictlySorted)
                {
                    hold.Uniqueness = new FileTableUniqueness(hold.FoundationFile, hold.FileCount);
                    hold.Part = PublicationReadPart.Uniqueness; hold.Table = new FileTableScan();
                    hold.InputOffset = 0; hold.Digest = new SHA256Managed(); return;
                }
                StartFoundation(hold); return;
            }
            if (hold.Part == PublicationReadPart.Uniqueness)
            {
                if (!string.Equals(digest, hold.IndexDigest, StringComparison.Ordinal))
                    throw new PublicationDataMismatch(PublicationReadIssue.DigestMismatch);
                hold.Uniqueness.FinishPass(hold.Table.Count);
                if (hold.Uniqueness.Complete) { StartFoundation(hold); return; }
                hold.Table = new FileTableScan(); hold.InputOffset = 0; hold.Digest = new SHA256Managed(); return;
            }
            if (hold.Part == PublicationReadPart.Foundation)
            {
                if (!string.Equals(digest, hold.FoundationFile.Sha256, StringComparison.Ordinal))
                    throw new PublicationDataMismatch(PublicationReadIssue.DigestMismatch);
            }
            else hold.FailureFile = new PublishedFile(FailureName, hold.InputLength, digest);
            hold.Part = PublicationReadPart.Complete;
        }
        private static void StartFoundation(PublicationReadHold hold)
        {
            hold.Table = null; hold.Uniqueness = null; hold.Part = PublicationReadPart.Foundation;
            hold.InputLength = hold.FoundationFile.Length; hold.InputOffset = 0;
            hold.Foundation = new FoundationScan(); hold.Digest = new SHA256Managed();
        }

        private PublicationReadResult CompleteRead(PublicationReadHold hold, MonotonicCut cut, CancellationToken cancellation,
            out bool retain)
        {
            retain = false;
            long headroom = hold.Reserved - hold.FixedDecoded - hold.SelectorDecoded - hold.HeaderDecoded
                - hold.PendingDecoded - (hold.Selected == null ? 0 : hold.Selected.Reserved);
            if (headroom < 4096) throw new BundleReadPressure(false);
            hold.HeaderDecoded += 4096;
            if (hold.Failure != null)
            {
                hold.FailureHeader = new PublicationFailure(hold.Failure.Reason, hold.Failure.ManifestDigest,
                    hold.Failure.Count, hold.FailureFile, hold.Failure.Version);
                if (hold.Operation != PublicationReadOperation.Page)
                {
                    retain = hold.Operation == PublicationReadOperation.Proportional;
                    return new PublicationReadResult { Status = PublicationReadStatus.Failed, Failure = hold.FailureHeader,
                        Hold = retain ? hold : null };
                }
                if (!SameFailure(hold.ExpectedFailure, hold.FailureHeader))
                    return ReadResult(PublicationReadStatus.Incomplete, PublicationReadIssue.DigestMismatch);
            }
            else
            {
                FoundationScan source = hold.Foundation;
                if (source.Spine != null && !string.Equals(Key(source.Spine.ExecutionId), hold.Namespace, StringComparison.Ordinal))
                    return ReadResult(PublicationReadStatus.Incomplete, PublicationReadIssue.Foreign);
                // [Constraint] the caller Binding is a lookup selector. A copied publication retains its ORIGINAL
                //   v5 source binding/pin; a different reading data-root/activation is not an ER/EI identity proof.
                if (source.Source != null && (source.Source.Reference == null || source.Source.Reference.Binding == null
                    || !string.Equals(Key(source.Source.Reference.Binding.ExecutionId), hold.Namespace, StringComparison.Ordinal)))
                    return ReadResult(PublicationReadStatus.Incomplete, PublicationReadIssue.Foreign);
                hold.Publication = new PublicationRef(source.Spine == null ? hold.Selector.ExecutionId : source.Spine.ExecutionId,
                    hold.Namespace, source.ManifestDigest, hold.FoundationFile, hold.FileCount, source.Version);
                hold.Header = new ReviewHeader(hold.Publication, source.Content, source.Spine, source.Counts,
                    source.Source == null ? null : source.Source.Reference, source.Source == null ? null : source.Source.Execution);
                if (hold.Operation != PublicationReadOperation.Page)
                {
                    retain = hold.Operation == PublicationReadOperation.Proportional;
                    return new PublicationReadResult { Status = PublicationReadStatus.Found, Publication = hold.Publication,
                        Header = hold.Header, Hold = retain ? hold : null };
                }
                if (!SamePublication(hold.ExpectedPublication, hold.Publication))
                    return ReadResult(PublicationReadStatus.Incomplete, PublicationReadIssue.DigestMismatch);
            }
            if (hold.Selected.FirstRowIssue != PublicationReadIssue.None)
                return ReadResult(PublicationReadStatus.Unavailable, hold.Selected.FirstRowIssue);
            if (hold.PageRequest.List == PublishedReviewList.ItemUses)
            {
                if (!hold.Selected.ParentFound) return ReadResult(PublicationReadStatus.Refused, PublicationReadIssue.Foreign);
                if (!hold.Selected.ParentUseSetKnown)
                    return ReadResult(PublicationReadStatus.Unavailable, PublicationReadIssue.None);
                if (!hold.Selected.ParentUseCount.HasValue)
                    return new PublicationReadResult { Status = PublicationReadStatus.Found, Missing = true };
            }
            long? total = SelectedTotal(hold);
            if (!total.HasValue) return new PublicationReadResult { Status = PublicationReadStatus.Found, Missing = true };
            PublicationPage page = hold.Selected.Page(hold.Publication, hold.FailureHeader, total, new PublicationReadCursor(hold.Token));
            var result = new PublicationReadResult { Status = PublicationReadStatus.Found, Page = page };
            if (page.End == PublicationPageEnd.More)
            {
                hold.From = checked(hold.From + hold.Selected.Count); hold.CompletedPasses++;
                hold.Part = PublicationReadPart.Inspect; hold.InputOffset = 0; hold.InputLength = 0;
                hold.Foundation = null; hold.Failure = null; hold.Header = null; hold.FailureHeader = null;
                hold.Publication = null;
                hold.HeaderDecoded = 0; hold.PendingDecoded = 0; hold.Selected = null; hold.SelectorDecoded = 0;
                retain = true;
            }
            return result;
        }
        private static long? SelectedTotal(PublicationReadHold hold)
        {
            if (hold.PageRequest.List == PublishedReviewList.FailureItems) return hold.FailureHeader.ItemCount;
            PublishedReviewCounts counts = hold.Header.Counts;
            switch (hold.PageRequest.List)
            {
                case PublishedReviewList.Timeline: return counts.Timeline;
                case PublishedReviewList.Index: return counts.Index;
                case PublishedReviewList.Jobs: return counts.Jobs;
                case PublishedReviewList.Triggers: return counts.Triggers;
                case PublishedReviewList.Gaps: return counts.Gaps;
                case PublishedReviewList.CoverageLimits: return counts.CoverageLimits;
                case PublishedReviewList.ItemUses: return hold.Selected.ParentUseCount;
                default: throw new InvalidOperationException("Another selected publication list.");
            }
        }

        private static bool UsablePageSelector(ReadPublicationPageRequest page, PublicationReadOperation operation)
        {
            if (operation != PublicationReadOperation.Page) return page == null;
            if (page == null || page.FromIndex < 0 || page.PageBudget == null || page.PageBudget.MaxItems < 1
                || page.PageBudget.MaxPayloadBytes < 1 || (int)page.List < 0 || (int)page.List > (int)PublishedReviewList.ItemUses) return false;
            if (page.List == PublishedReviewList.FailureItems)
                return page.Publication == null && page.ParentItem == null && page.Failure != null && page.Failure.Record != null;
            return page.Publication != null && page.Failure == null
                && (page.List == PublishedReviewList.ItemUses ? page.ParentItem != null : page.ParentItem == null);
        }
        private static long SelectorDecodedBytes(ExecutionBinding selector, ReadPublicationPageRequest page)
        {
            long bytes = 4096 + StringDecoded(selector.Root == null ? null : selector.Root.Identity)
                + StringDecoded(selector.ExecutionId) + StringDecoded(selector.ActivationId);
            if (page == null) return bytes;
            PublicationRef publication = page.Publication;
            if (publication != null) bytes = checked(bytes + StringDecoded(publication.ExecutionId)
                + StringDecoded(publication.NamespaceName) + StringDecoded(publication.ManifestDigest) + FileDecoded(publication.FoundationFile));
            if (page.Failure != null) bytes = checked(bytes + StringDecoded(page.Failure.ManifestDigest) + FileDecoded(page.Failure.Record));
            EvidenceReference item = page.ParentItem;
            if (item != null) bytes = checked(bytes + 512 + StringDecoded(item.ExecutionId) + StringDecoded(item.ItemId)
                + StringDecoded(item.Generation) + StringDecoded(item.Sha256));
            return bytes;
        }
        private static long StringDecoded(string value) { return value == null ? 0 : checked((long)value.Length * 2 + 64); }
        private static long FileDecoded(PublishedFile file)
        { return file == null ? 0 : checked(512 + StringDecoded(file.RelativePath) + StringDecoded(file.Sha256)); }
    }
}
