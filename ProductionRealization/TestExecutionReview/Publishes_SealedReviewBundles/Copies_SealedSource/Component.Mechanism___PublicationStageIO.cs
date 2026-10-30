//◆ Scoped stage writes with pre-submission logical-byte accounting and complete readback qualification.
using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private sealed partial class PublicationStage
        {
            private SHA256Managed _runDigest;
            private string _runExpectedDigest;
            private string _runInput = ".runs-a";

            public PublicationStatus? BeginWrite()
            {
                return Guard(() =>
                {
                    if (_writing || !_headerSeen || _indexOpen || _payload != null || _series != null) { StopStage(); return; }
                    for (int at = 0; at < _ended.Length; at++) if (!_ended[at]) { StopStage(); return; }
                    if (_source.Series != null && !_seriesSeen) { StopStage(); return; }
                    MatchSourceCounts(); if (!Continue()) return;
                    Array.Copy(_counts, _planCounts, _counts.Length); Array.Copy(_sectionBytes, _planSectionBytes, _sectionBytes.Length);
                    _planFoundationBytes = checked(Measure(WriteFoundationHeader) + Measure(w => w.Text(_source.Reference.ManifestDigest)) + 6 * 9L);
                    for (int at = 0; at < _sectionBytes.Length; at++) _planFoundationBytes = checked(_planFoundationBytes + _sectionBytes[at]);
                    _planPayloadBytes = _payloadBytes; _planSeriesBytes = _seriesBytes; _planCopiedFiles = _copiedFiles;
                    long files = checked(1 + _copiedFiles + (_source.Series == null ? 0 : 1));
                    _planFileTableBytes = checked(_fileTableBytes + FileLineLength(ReviewBundleFormat.FoundationPath, _planFoundationBytes)
                        + (_source.Series == null ? 0 : FileLineLength(ReviewBundleFormat.SeriesPath, _planSeriesBytes))
                        + IndexHeader.Length + 1 + 4 + files.ToString(CultureInfo.InvariantCulture).Length + 1);
                    //◆ logical encoded stage bytes, not physical filesystem allocation/cache. Fixed
                    //◆  ping-pong run containers keep work-file count constant. Metadata sorting has its own <=3M
                    //◆  overlap; timeline run framing/merging plus other sections is <10F.
                    //◆ Body controls must bind actual high-water/file count and filesystem profile before
                    //◆  physical-resource acceptance.
                    _scratchAllowance = checked(10 * _planFoundationBytes + _planPayloadBytes + _planSeriesBytes
                        + 3 * _planFileTableBytes + 4096);
                    string longest = _copiedFiles > 0 ? "payloads/" + new string('0', 64)
                        : _source.Series != null ? FailureName : IndexName;
                    if (!_owner.WithinPathBudget(_key, longest) || !PlainDirectory(_owner._root)) { StopStage(); return; }
                    if (!Continue()) return; IWriteTail tail;
                    BeginTailStatus status = _owner._writeTail.BeginTail(new BeginTailRequest(_grant), out tail);
                    if (status != BeginTailStatus.Admitted) { _tail = tail; _stopped = PublicationStatus.StaleAuthority; return; }
                    if (tail == null) { StopStage(); return; }
                    _tail = tail; if (!Continue()) return;
                    _staging = Path.Combine(_owner._root, StagingPrefix + _key + "-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(_staging);
                    _writing = true; _headerSeen = false; _commands = 0; _lifecycle = 0; _runCount = 0;
                    Array.Clear(_counts, 0, _counts.Length); Array.Clear(_sectionBytes, 0, _sectionBytes.Length);
                    Array.Clear(_ended, 0, _ended.Length); _payloadBytes = 0; _seriesBytes = 0;
                    _fileTableBytes = 0; _copiedFiles = 0; _seriesSeen = false; _seriesComplete = false;
                    _runDigest = new SHA256Managed();
                    _filesDigest = new SHA256Managed();
                    for (int at = 1; at < _sectionDigests.Length; at++) _sectionDigests[at] = new SHA256Managed();
                });
            }

            private void MatchSourceCounts()
            {
                if (!Continue()) return;
                SealedSourceCounts expected = _source.Counts;
                if (expected == null) return;
                SameCount(expected.Commands, _commands); if (!Continue()) return; SameCount(expected.Lifecycle, _lifecycle); if (!Continue()) return;
                SameCount(expected.Entries, _counts[1]); if (!Continue()) return; SameCount(expected.Jobs, _counts[2]); if (!Continue()) return;
                SameCount(expected.Triggers, _counts[3]); if (!Continue()) return; SameCount(expected.Gaps, _counts[4]); if (!Continue()) return;
            }
            private void SameCount(long? expected, long actual)
            {
                if (!Continue()) return; if (expected.HasValue && expected.Value != actual) { StopStage(); return; } }
            private PublishedReviewCounts Counts()
            { return new PublishedReviewCounts(_counts[0], _counts[1], _counts[2], _counts[3], _counts[4], _counts[5]); }
            private void WriteFoundationHeader(BundleValueWriter writer)
            {
                if (!Continue()) return;
                writer.Header(ReviewBundleFormat.FoundationKind); writer.Present(true); writer.Enum((int)_content, ReviewBundleFormat.ContentKindMembers);
                writer.Spine(_spine); writer.Source(_source); writer.Counts(Counts());
            }
            private string StagePath(string relative) { return Path.Combine(_staging, Native(relative)); }
            private FileStream OpenStageFile(string relative, FileMode mode, FileAccess access)
            {
                if (!Continue()) return null;
                var native = new FileStream(StagePath(relative), mode, access, FileShare.Read);
                try
                {
                    if (!Continue()) { native.Dispose(); return null; }
                    return native;
                }
                catch { native.Dispose(); throw; }
            }
            private void ReserveWrite(int count)
            {
                if (!Continue()) return;
                if (count < 0 || count > _scratchAllowance - _scratchReserved) { StopStage(); return; }
                _scratchReserved += count;
                if (_scratchReserved > _scratchHighWater) _scratchHighWater = _scratchReserved;
            }
            private void AppendValue(string relative, Action<BundleValueWriter> encode, SHA256Managed expected = null)
            {
                if (!Continue()) return;
                using (var native = OpenStageFile(relative, FileMode.OpenOrCreate, FileAccess.Write))
                {
                    if (!Continue()) return; native.Seek(0, SeekOrigin.End); if (!Continue()) return;
                    using (var tracked = new StageWriteStream(this, native, expected))
                    using (var binary = new BinaryWriter(tracked, Encoding.UTF8, true))
                    {
                        var writer = new BundleValueWriter(binary, _owner._time, _cut, _cancellation, native.Position, Continue);
                        encode(writer); writer.Flush(); if (!Continue()) return; native.Flush(true);
                    }
                }
                if (!Continue()) return;
            }
            private void AppendBytes(string relative, byte[] bytes, int count, long expectedLength)
            {
                if (!Continue()) return;
                using (var native = OpenStageFile(relative, FileMode.Open, FileAccess.Write))
                {
                    if (!Continue()) return;
                    if (native.Length != expectedLength) { StopStage(); return; }
                    if (!Continue()) return; native.Seek(0, SeekOrigin.End); ReserveWrite(count); if (!Continue()) return; native.Write(bytes, 0, count);
                    if (!Continue()) return; native.Flush(true);
                }
                if (!Continue()) return;
            }
            private void CreatePayloadFile()
            {
                if (!Continue()) return;
                string relative = _payloadPath;
                if (!Continue()) return; Directory.CreateDirectory(StagePath("payloads")); if (!Continue()) return;
                using (var native = OpenStageFile(relative, FileMode.CreateNew, FileAccess.Write))
                { if (!Continue()) return; native.Flush(true); }
                if (!Continue()) return;
            }
            private void CreateSeriesFile()
            {
                if (!Continue()) return;
                if (_loss.HasValue) return;
                if (!Continue()) return;
                using (var native = OpenStageFile(ReviewBundleFormat.SeriesPath, FileMode.CreateNew, FileAccess.Write)) { }
                _seriesDigest = new SHA256Managed();
                AppendValue(ReviewBundleFormat.SeriesPath, w => { w.Header(ReviewBundleFormat.SeriesKind); w.NullableCount(_series.Count); }, _seriesDigest); if (!Continue()) return;
            }
            private void FinishPayloadFile()
            {
                if (!Continue()) return;
                string relative = _payloadPath;
                VerifyStageFile(relative, _payload.Length, _payload.Sha256); if (!Continue()) return;
                AppendFileMetadata(new PublishedFile(relative, _payload.Length, _payload.Sha256)); if (!Continue()) return;
            }
            private void FinishSeriesFile()
            {
                if (!Continue()) return;
                if (_seriesBytes != _planSeriesBytes) { StopStage(); return; }
                PublishedFile file = HashStageFile(ReviewBundleFormat.SeriesPath); if (!Continue()) return;
                if (file.Length != _seriesBytes || !string.Equals(file.Sha256, FinishDigest(_seriesDigest), StringComparison.Ordinal)) { StopStage(); return; }
                AppendFileMetadata(file); if (!Continue()) return;
            }
            private void AppendFileMetadata(PublishedFile file)
            {
                if (!Continue()) return;
                AppendValue(".files", w => WriteFileLine(w, file), _filesDigest); if (!Continue()) return;
            }
            private void WriteFileLine(BundleValueWriter writer, PublishedFile file)
            {
                if (!Continue()) return;
                if (file == null || !UsablePath(file.RelativePath) || !LowerHex(file.Sha256) || file.Length < 0) { StopStage(); return; }
                string line = file.Sha256 + " " + file.Length.ToString(CultureInfo.InvariantCulture) + " " + file.RelativePath + "\n";
                for (int at = 0; at < line.Length; at++) writer.Write((byte)line[at]);
            }
            private PublishedFile HashStageFile(string relative)
            {
                if (!Continue()) return null; long length;
                using (var input = OpenStageFile(relative, FileMode.Open, FileAccess.Read))
                using (var digest = new SHA256Managed())
                {
                    if (!Continue()) return null; length = input.Length;
                    if (_buffer == null) _buffer = new byte[ChunkBytes];
                    int read;
                    while (true)
                    {
                        if (!Continue()) return null; read = input.Read(_buffer, 0, _buffer.Length); if (read == 0) break;
                        digest.TransformBlock(_buffer, 0, read, null, 0);
                    }
                    string hash = FinishDigest(digest); if (!Continue()) return null;
                    return new PublishedFile(relative, length, hash);
                }
            }
            private void VerifyStageFile(string relative, long length, string digest)
            {
                if (!Continue()) return;
                PublishedFile actual = HashStageFile(relative); if (!Continue()) return;
                if (actual.Length != length || !string.Equals(actual.Sha256, digest, StringComparison.Ordinal)) { StopStage(); return; }
            }
            private void RemoveStageFile(string relative)
            {
                if (!Continue()) return; string path = StagePath(relative);
                long length;
                try { length = new FileInfo(path).Length; }
                catch (FileNotFoundException) { return; }
                if (!Continue()) return; File.Delete(path); _scratchReserved -= length;
                if (_scratchReserved < 0) { StopStage(); return; }
            }

            private sealed class StageWriteStream : Stream
            {
                private readonly PublicationStage _stage;
                private readonly Stream _native;
                private readonly SHA256Managed _expected;
                private readonly byte[] _one = new byte[1];
                internal StageWriteStream(PublicationStage stage, Stream native, SHA256Managed expected)
                { _stage = stage; _native = native; _expected = expected; }
                public override bool CanRead { get { return false; } }
                public override bool CanSeek { get { return false; } }
                public override bool CanWrite { get { return true; } }
                public override long Length { get { return _native.Length; } }
                public override long Position { get { return _native.Position; } set { throw new NotSupportedException(); } }
                public override void Write(byte[] buffer, int offset, int count)
                {
                    _stage.ReserveWrite(count);
                    if (!_stage.Continue()) return;
                    if (_expected != null) _expected.TransformBlock(buffer, offset, count, null, 0);
                    _native.Write(buffer, offset, count);
                }
                public override void WriteByte(byte value)
                { _one[0] = value; Write(_one, 0, 1); }
                public override void Flush() { if (_stage.Continue()) _native.Flush(); }
                public override int Read(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
                public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
                public override void SetLength(long value) { throw new NotSupportedException(); }
            }
        }
    }
}
