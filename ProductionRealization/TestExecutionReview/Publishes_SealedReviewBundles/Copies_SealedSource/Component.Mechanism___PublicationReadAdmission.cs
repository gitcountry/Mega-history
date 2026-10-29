// ◆ Passive finite publication-read admissions; tokens hold only bounded managed state and expire on the owner clock.
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private readonly List<PublicationReadHold> _publicationReads = new List<PublicationReadHold>();
        private long _publicationReadReserved;
        private enum PublicationReadOperation { Publication, Foundation, Page, Proportional }
        private enum PublicationReadPart { Inspect, Table, Uniqueness, Foundation, Failure, Complete }

        // [Constraint] this cache owns no stream, native handle or write authority. Reserved is an owner capacity
        //   reservation, not a claim that Release frees the caller's returned graph or that physical GC is immediate.
        //   The bounded selected page and compact header are accounted within it before allocation. Busy expired/
        //   released work stays charged until its operation joins; idle expiry is reclaimed before new admission.
        private sealed class PublicationReadHold
        {
            internal string Token;
            internal ExecutionBinding Selector;
            internal string Namespace;
            internal PublicationReadOperation Operation;
            internal PublicationReadPart Part;
            internal long Born;
            internal long Reserved;
            internal long FixedDecoded;
            internal bool Busy;
            internal bool Released;
            internal PublicationRef ExpectedPublication;
            internal PublicationFailure ExpectedFailure;
            internal ReadPublicationPageRequest PageRequest;
            internal long From;
            internal long InputOffset;
            internal long InputLength;
            internal long CompletedPasses;
            internal string IndexDigest;
            internal FileTableScan Table;
            internal FileTableUniqueness Uniqueness;
            internal PublishedFile FoundationFile;
            internal long FileCount;
            internal SHA256Managed Digest;
            internal FoundationScan Foundation;
            internal FailureScan Failure;
            internal PublishedFile FailureFile;
            internal PublicationRef Publication;
            internal ReviewHeader Header;
            internal PublicationFailure FailureHeader;
            internal PublicationSelectedRows Selected;
            internal long HeaderDecoded;
            internal long PendingDecoded;
            internal long SelectorDecoded;
        }

        private bool ReadProfileUsable()
        {
            return _time != null && _readAdmission != null && _readAdmission.MaxReads > 0
                && _readAdmission.MaxStateBytesPerRead >= ReadFixedReservation()
                && _readAdmission.MaxStateBytesTotal >= _readAdmission.MaxStateBytesPerRead
                && _readAdmission.MaxDecodedRowBytes > 0
                && _readAdmission.MaxDecodedRowBytes <= _readAdmission.MaxStateBytesPerRead - ReadFixedReservation()
                && _readAdmission.Lifetime > TimeSpan.Zero;
        }
        private long ReadFixedReservation()
        { return checked(FixedReadStateBytes + (long)(_root == null ? 0 : _root.Length) * 16); }

        private bool ReadExpired(PublicationReadHold hold)
        { return _time.GetElapsedTime(hold.Born) >= _readAdmission.Lifetime; }

        private void SweepPublicationReads()
        {
            for (int at = _publicationReads.Count - 1; at >= 0; at--)
            {
                PublicationReadHold hold = _publicationReads[at];
                if (!hold.Released && !ReadExpired(hold)) continue;
                hold.Released = true;
                if (!hold.Busy) RemovePublicationRead(at);
            }
        }

        private void RemovePublicationRead(int at)
        {
            PublicationReadHold hold = _publicationReads[at];
            _publicationReads.RemoveAt(at); _publicationReadReserved -= hold.Reserved;
            if (hold.Digest != null) { hold.Digest.Dispose(); hold.Digest = null; }
            hold.Selected = null; hold.Foundation = null; hold.Failure = null; hold.Header = null;
            hold.Table = null; hold.Uniqueness = null; hold.PageRequest = null;
        }

        public void ReleasePublicationRead(PublicationReadCursor cursor)
        {
            if (cursor == null) return;
            lock (_capacityGate)
            {
                for (int at = _publicationReads.Count - 1; at >= 0; at--)
                {
                    PublicationReadHold hold = _publicationReads[at];
                    if (!string.Equals(cursor.Token, hold.Token, StringComparison.Ordinal)) continue;
                    hold.Released = true;
                    if (!hold.Busy) RemovePublicationRead(at);
                    return;
                }
            }
        }

        private PublicationReadHold AcquireRead(ExecutionBinding selector, PublicationReadOperation operation,
            ReadPublicationPageRequest page, PublicationReadCursor cursor, out PublicationReadIssue issue,
            out bool stale)
        {
            issue = PublicationReadIssue.None; stale = false;
            lock (_capacityGate)
            {
                SweepPublicationReads();
                if (cursor != null)
                {
                    foreach (PublicationReadHold retained in _publicationReads)
                    {
                        if (!string.Equals(cursor.Token, retained.Token, StringComparison.Ordinal)) continue;
                        if (retained.Released) { stale = true; return null; }
                        if (!SameBinding(selector, retained.Selector) || operation != retained.Operation
                            || !SamePageSelector(page, retained))
                        { issue = PublicationReadIssue.Foreign; return null; }
                        if (retained.Busy) { issue = PublicationReadIssue.ReaderCapacity; return null; }
                        if (retained.Operation == PublicationReadOperation.Page && retained.Selected == null)
                        {
                            retained.PageRequest = page; retained.Selector = selector;
                            retained.ExpectedPublication = page.Publication; retained.ExpectedFailure = page.Failure;
                        }
                        retained.Busy = true; return retained;
                    }
                    stale = true; return null;
                }
                long reservation = _readAdmission.MaxStateBytesPerRead;
                if (_publicationReads.Count >= _readAdmission.MaxReads
                    || reservation > _readAdmission.MaxStateBytesTotal - _publicationReadReserved)
                { issue = PublicationReadIssue.ReaderCapacity; return null; }
                var hold = new PublicationReadHold
                {
                    Token = Guid.NewGuid().ToString("N"), Selector = selector, Namespace = Key(selector.ExecutionId),
                    Operation = operation, Born = _time.GetTimestamp(), Reserved = reservation, Busy = true,
                    FixedDecoded = ReadFixedReservation(),
                    PageRequest = page, From = page == null ? 0 : page.FromIndex,
                    ExpectedPublication = page == null ? null : page.Publication,
                    ExpectedFailure = page == null ? null : page.Failure
                };
                _publicationReadReserved += reservation; _publicationReads.Add(hold); return hold;
            }
        }

        private void FinishReadCall(PublicationReadHold hold, bool retain, bool keepBusy = false)
        {
            if (hold == null) return;
            lock (_capacityGate)
            {
                hold.Busy = keepBusy;
                if (!retain || hold.Released || ReadExpired(hold)) hold.Released = true;
                for (int at = _publicationReads.Count - 1; at >= 0; at--)
                    if (ReferenceEquals(_publicationReads[at], hold) && hold.Released && !keepBusy)
                    { RemovePublicationRead(at); return; }
            }
        }

        private static bool SamePageSelector(ReadPublicationPageRequest request, PublicationReadHold hold)
        {
            ReadPublicationPageRequest original = hold.PageRequest;
            if (request == null || original == null) return request == null && original == null;
            return request.List == original.List && request.FromIndex == hold.From
                && request.PageBudget != null && original.PageBudget != null
                && request.PageBudget.MaxItems == original.PageBudget.MaxItems
                && request.PageBudget.MaxPayloadBytes == original.PageBudget.MaxPayloadBytes
                && SameOptionalPublication(request.Publication, hold.ExpectedPublication)
                && SameOptionalFailure(request.Failure, hold.ExpectedFailure)
                && (request.ParentItem == null && original.ParentItem == null || SameItem(request.ParentItem, original.ParentItem)
                    && string.Equals(request.ParentItem.ExecutionId, original.ParentItem.ExecutionId, StringComparison.Ordinal));
        }

        private static bool SameOptionalPublication(PublicationRef left, PublicationRef right)
        { return left == null && right == null || SamePublication(left, right); }
        private static bool SamePublication(PublicationRef left, PublicationRef right)
        {
            return left != null && right != null && left.FileCount == right.FileCount && left.BundleEncoding == right.BundleEncoding
                && string.Equals(left.ExecutionId, right.ExecutionId, StringComparison.Ordinal)
                && string.Equals(left.NamespaceName, right.NamespaceName, StringComparison.Ordinal)
                && string.Equals(left.ManifestDigest, right.ManifestDigest, StringComparison.Ordinal)
                && SameFile(left.FoundationFile, right.FoundationFile);
        }
        private static bool SameOptionalFailure(PublicationFailure left, PublicationFailure right)
        { return left == null && right == null || SameFailure(left, right); }
        private static bool SameFailure(PublicationFailure left, PublicationFailure right)
        {
            return left != null && right != null && left.Reason == right.Reason && left.ItemCount == right.ItemCount
                && left.FormatVersion == right.FormatVersion && SameFile(left.Record, right.Record)
                && string.Equals(left.ManifestDigest, right.ManifestDigest, StringComparison.Ordinal);
        }
    }
}
