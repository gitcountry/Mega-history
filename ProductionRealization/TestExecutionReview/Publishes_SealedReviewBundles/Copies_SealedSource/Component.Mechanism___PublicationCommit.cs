// ◆ Complete verified files become one namespace by rename; source loss and transient/unknown effects stay distinct.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private sealed partial class PublicationStage
        {
            public PublicationResult Complete(bool sourceTransient)
            {
                PublicationResult result = null;
                Guard(() =>
                {
                    if (!_writing || !_headerSeen || _indexOpen || _payload != null || _series != null) { StopStage(); return; }
                    for (int at = 0; at < _ended.Length; at++)
                        if (!_ended[at] || _counts[at] != _planCounts[at] || _sectionBytes[at] != _planSectionBytes[at]) { StopStage(); return; }
                    MatchSourceCounts(); if (!Continue()) return;
                    if (_payloadBytes != _planPayloadBytes || _copiedFiles != _planCopiedFiles) { StopStage(); return; }
                    if (_loss.HasValue)
                    {
                        PublicationFailure failure = WriteFailure(); if (!Continue()) return; KeepFailureOnly(); if (!Continue()) return;
                        result = RenameNamespace(null, failure); return;
                    }
                    if (sourceTransient) { result = new PublicationResult(PublicationStatus.Unavailable, null, null); return; }
                    if (_source.Series != null && (!_seriesSeen || !_seriesComplete || _seriesBytes != _planSeriesBytes)) { StopStage(); return; }
                    MergeTimeline(); if (!Continue()) return; PublishedFile foundation = WriteFoundation(); if (!Continue()) return; AppendFileMetadata(foundation); if (!Continue()) return;
                    string files = FinishDigest(_filesDigest); _filesDigest.Dispose(); _filesDigest = null;
                    SortFileTable(files); if (!Continue()) return;
                    long fileCount = checked(1 + _copiedFiles + (_source.Series == null ? 0 : 1));
                    WriteFinalFileTable(fileCount); if (!Continue()) return;
                    var publication = new PublicationRef(_spine.ExecutionId, _key, _source.Reference.ManifestDigest,
                        foundation, fileCount, PublishedReviewEncoding.PagedBundle);
                    result = RenameNamespace(publication, null);
                });
                if (_commitAttempted && (_stopped == PublicationStatus.Expired || _stopped == PublicationStatus.Cancelled))
                    return new PublicationResult(PublicationStatus.Uncertain, result == null ? null : result.Publication, null);
                return _stopped.HasValue ? new PublicationResult(_stopped.Value, null, null) : result;
            }

            private PublishedFile WriteFoundation()
            {
                if (!Continue()) return null;
                string expected;
                using (var native = OpenStageFile(ReviewBundleFormat.FoundationPath, FileMode.CreateNew, FileAccess.Write))
                using (var digest = new SHA256Managed())
                using (var output = new StageWriteStream(this, native, digest))
                using (var binary = new BinaryWriter(output, Encoding.UTF8, true))
                {
                    var writer = new BundleValueWriter(binary, _owner._time, _cut, _cancellation, 0, Continue);
                    WriteFoundationHeader(writer); if (!Continue()) return null;
                    WriteSection(PublishedReviewList.CoverageLimits, writer, output); if (!Continue()) return null;
                    writer.NullableCount(_counts[0]); CopyFinalTimeline(writer, output); if (!Continue()) return null;
                    WriteSection(PublishedReviewList.Index, writer, output); if (!Continue()) return null; WriteSection(PublishedReviewList.Jobs, writer, output); if (!Continue()) return null;
                    WriteSection(PublishedReviewList.Triggers, writer, output); if (!Continue()) return null; WriteSection(PublishedReviewList.Gaps, writer, output); if (!Continue()) return null;
                    writer.Text(_source.Reference.ManifestDigest); writer.Flush(); if (!Continue()) return null; native.Flush(true);
                    expected = FinishDigest(digest);
                }
                VerifyStageFile(ReviewBundleFormat.FoundationPath, _planFoundationBytes, expected); if (!Continue()) return null;
                for (int slot = 1; slot < _sectionBytes.Length; slot++)
                    if (_sectionBytes[slot] != 0) { RemoveStageFile(SectionPath((PublishedReviewList)slot)); if (!Continue()) return null; }
                if (_runCount != 0) { RemoveStageFile(_runInput); if (!Continue()) return null; }
                return new PublishedFile(ReviewBundleFormat.FoundationPath, _planFoundationBytes, expected);
            }
            private void WriteSection(PublishedReviewList list, BundleValueWriter writer, Stream output)
            {
                if (!Continue()) return;
                int slot = (int)list; writer.NullableCount(_counts[slot]);
                if (_sectionBytes[slot] == 0) return;
                using (var native = OpenStageFile(SectionPath(list), FileMode.Open, FileAccess.Read))
                {
                    VerifyOpenFile(native, _sectionExpected[slot]); if (!Continue()) return; if (!Continue()) return;
                    if (native.Length != _sectionBytes[slot]) { StopStage(); return; }
                    if (!Continue()) return; native.Seek(0, SeekOrigin.Begin);
                    using (var input = native) CopyBytes(input, output, _sectionBytes[slot]); if (!Continue()) return;
                }
            }
            private void CopyFinalTimeline(BundleValueWriter writer, Stream output)
            {
                if (!Continue()) return;
                if (_counts[0] == 0) { if (_runCount != 0) { StopStage(); return; } return; }
                if (_runCount != 1) { StopStage(); return; }
                using (var native = OpenStageFile(_runInput, FileMode.Open, FileAccess.Read))
                {
                    VerifyOpenFile(native, _runExpectedDigest); if (!Continue()) return; if (!Continue()) return; native.Seek(0, SeekOrigin.Begin);
                    using (var input = native)

                    {
                        if (ReadRunCount(input) != _counts[0]) { StopStage(); return; }
                        TimelineRunHead previous = null;
                        for (long at = 0; at < _counts[0]; at++)
                        {
                            TimelineRunHead row = ReadTimelineHead(input); if (!Continue()) return;
                            if (previous != null && _owner._projection.CompareTimelineOrder(previous.Key, row.Key) > 0) { StopStage(); return; }
                            writer.Write(row.Length); CopyBytes(input, output, row.Length); if (!Continue()) return; previous = row;
                        }
                        if (input.Position != input.Length) { StopStage(); return; }
                    }
                }
            }

            private PublicationFailure WriteFailure()
            {
                if (!Continue()) return null;
                string expected; long length = Measure(w =>
                {
                    w.Header(ReviewBundleFormat.FailureKind); w.Present(true); w.Enum((int)_loss.Value, ReviewBundleFormat.PublicationFailureReasonMembers);
                    w.Text(_source.Reference.ManifestDigest); w.NullableCount(_lostItems);
                });
                length = checked(length + _lostEncodedBytes);
                using (var native = OpenStageFile(FailureName, FileMode.CreateNew, FileAccess.Write))
                using (var digest = new SHA256Managed())
                using (var output = new StageWriteStream(this, native, digest))
                using (var binary = new BinaryWriter(output, Encoding.UTF8, true))
                {
                    var writer = new BundleValueWriter(binary, _owner._time, _cut, _cancellation, 0, Continue);
                    writer.Header(ReviewBundleFormat.FailureKind); writer.Present(true); writer.Enum((int)_loss.Value, ReviewBundleFormat.PublicationFailureReasonMembers);
                    writer.Text(_source.Reference.ManifestDigest); writer.NullableCount(_lostItems);
                    if (_lostItems > 0)
                    {
                        string sourceHash = FinishDigest(_lostDigest); _lostDigest.Dispose(); _lostDigest = null;
                        using (var inputNative = OpenStageFile(".lost", FileMode.Open, FileAccess.Read))
                        {
                            VerifyOpenFile(inputNative, sourceHash); if (!Continue()) return null; if (!Continue()) return null;
                            if (inputNative.Length != _lostEncodedBytes) { StopStage(); return null; }
                            if (!Continue()) return null; inputNative.Seek(0, SeekOrigin.Begin);
                            using (var input = inputNative) CopyBytes(input, output, _lostEncodedBytes); if (!Continue()) return null;
                        }
                    }
                    writer.Flush(); if (!Continue()) return null; native.Flush(true); expected = FinishDigest(digest);
                }
                VerifyStageFile(FailureName, length, expected); if (!Continue()) return null;
                return new PublicationFailure(_loss.Value, _source.Reference.ManifestDigest, _lostItems,
                    new PublishedFile(FailureName, length, expected), PublishedReviewEncoding.PagedBundle);
            }
            private void KeepFailureOnly()
            {
                if (!Continue()) return;
                foreach (string entry in Directory.EnumerateFileSystemEntries(_staging))
                {
                    if (!Continue()) return;
                    string full = Path.GetFullPath(entry);
                    if (!string.Equals(Path.GetDirectoryName(full), Path.GetFullPath(_staging), StringComparison.OrdinalIgnoreCase)) { StopStage(); return; }
                    if (string.Equals(Path.GetFileName(full), FailureName, StringComparison.Ordinal)) continue;
                    FileAttributes attributes = File.GetAttributes(full); if (!Continue()) return;
                    if ((attributes & FileAttributes.ReparsePoint) != 0) { StopStage(); return; }
                    if ((attributes & FileAttributes.Directory) != 0) Directory.Delete(full, true); else File.Delete(full);
                }
                if (!Continue()) return;
            }

            // [Constraint] durable files were flushed and read back before this one no-replacement rename. There is
            //   no directory-flush promise; rename metadata durability follows the declared filesystem profile. An
            //   unobserved or cut-crossing commit is Uncertain. A known publication remains a positive fact; cleanup
            //   alone ending after the cut still follows the caller's final cut gate.
            private PublicationResult RenameNamespace(PublicationRef publication, PublicationFailure failure)
            {
                if (!Continue()) return null;
                try
                {
                    _commitAttempted = true;
                    Directory.Move(_staging, Path.Combine(_owner._root, _key)); _committed = true;
                    return new PublicationResult(failure == null ? PublicationStatus.Completed : PublicationStatus.Failed, publication, failure);
                }
                catch (IOException)
                {
                    PublicationReadCursor cursor = null;
                    try
                    {
                        while (true)
                        {
                            if (!Continue()) return null;
                            PublicationAnswer answer = _owner.ReadPublication(new ReadPublicationRequest(_grant.Binding,
                                new PublicationReadWorkBudget(long.MaxValue), cursor, _cut), _cancellation);
                            if (answer.Status == PublicationReadStatus.Scanning) { cursor = answer.Progress.Continuation; continue; }
                            if (answer.Status == PublicationReadStatus.Found && answer.Publication != null
                                && string.Equals(answer.Publication.ManifestDigest, _source.Reference.ManifestDigest, StringComparison.Ordinal))
                                return new PublicationResult(PublicationStatus.Existing, answer.Publication, null);
                            if (answer.Status == PublicationReadStatus.Failed && answer.Failure != null
                                && string.Equals(answer.Failure.ManifestDigest, _source.Reference.ManifestDigest, StringComparison.Ordinal))
                                return new PublicationResult(PublicationStatus.Failed, null, answer.Failure);
                            if (answer.Status == PublicationReadStatus.Incomplete) return new PublicationResult(PublicationStatus.Incomplete, null, null);
                            return new PublicationResult(PublicationStatus.Uncertain, null, null);
                        }
                    }
                    finally { _owner.ReleasePublicationRead(cursor); }
                }
            }
        }
    }
}
