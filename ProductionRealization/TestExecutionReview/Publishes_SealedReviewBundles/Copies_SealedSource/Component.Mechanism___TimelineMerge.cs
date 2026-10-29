// ◆ Fixed fan-in timeline merging over two owned run containers, without a run/file-name ledger.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private sealed partial class PublicationStage
        {
            private sealed class TimelineRunHead
            {
                internal TimelineRunHead(TimelineOrderKey key, long length) { Key = key; Length = length; }
                internal TimelineOrderKey Key { get; }
                internal long Length { get; }
            }
            private void WriteTimelineRun(ImmutableArray<TimelineEntry> rows, ImmutableArray<TimelineOrderKey> keys,
                ImmutableArray<int> order)
            {
                if (!Continue()) return;
                AppendValue(_runInput, writer =>
                {
                    writer.Write((long)rows.Length);
                    for (int at = 0; at < order.Length; at++)
                    {
                        int selected = order[at]; TimelineOrderKey key = keys[selected];
                        writer.Write(key.Revision); writer.Enum((int)key.Kind, ReviewBundleFormat.TimelineEntryKindMembers);
                        writer.Write(key.SourceOrdinal); writer.FramedTimeline(rows[selected]);
                    }
                }, _runDigest); if (!Continue()) return;
                _runCount = checked(_runCount + 1);
            }
            private void MergeTimeline()
            {
                if (!Continue()) return;
                while (_runCount > 1)
                {
                    if (!Continue()) return; string output = _runInput == ".runs-a" ? ".runs-b" : ".runs-a";
                    string digest = MergeTimelinePass(_runInput, _runCount, _runExpectedDigest, output); if (!Continue()) return;
                    RemoveStageFile(_runInput); if (!Continue()) return; _runInput = output; _runExpectedDigest = digest;
                    _runCount = _runCount / 2 + _runCount % 2;
                }
            }
            private string MergeTimelinePass(string source, long runCount, string expected, string target)
            {
                if (!Continue()) return null;
                using (var leftNative = OpenStageFile(source, FileMode.Open, FileAccess.Read))
                {
                    VerifyOpenFile(leftNative, expected); if (!Continue()) return null; if (!Continue()) return null; leftNative.Seek(0, SeekOrigin.Begin);
                    if (!Continue()) return null;
                    using (var rightNative = OpenStageFile(source, FileMode.Open, FileAccess.Read))
                    using (var outputNative = OpenStageFile(target, FileMode.CreateNew, FileAccess.Write))
                    using (var outputHash = new SHA256Managed())
                    using (var left = leftNative)
                    using (var right = rightNative)
                    using (var output = new StageWriteStream(this, outputNative, outputHash))


                    using (var binary = new BinaryWriter(output, Encoding.UTF8, true))
                    {
                        var writer = new BundleValueWriter(binary, _owner._time, _cut, _cancellation, 0, Continue);
                        for (long run = 0; run < runCount; run += 2)
                        {
                            long leftCount = ReadRunCount(left);
                            if (!Continue()) return null; rightNative.Seek(leftNative.Position, SeekOrigin.Begin);
                            SkipTimelineRows(right, leftCount); if (!Continue()) return null;
                            long rightCount = run + 1 < runCount ? ReadRunCount(right) : 0;
                            writer.Write(checked(leftCount + rightCount));
                            TimelineRunHead first = leftCount > 0 ? ReadTimelineHead(left) : null;
                            TimelineRunHead second = rightCount > 0 ? ReadTimelineHead(right) : null;
                            while (first != null || second != null)
                            {
                                if (!Continue()) return null;
                                bool takeLeft = second == null || first != null && _owner._projection.CompareTimelineOrder(first.Key, second.Key) <= 0;
                                TimelineRunHead selected = takeLeft ? first : second;
                                writer.Write(selected.Key.Revision); writer.Enum((int)selected.Key.Kind, ReviewBundleFormat.TimelineEntryKindMembers);
                                writer.Write(selected.Key.SourceOrdinal); writer.Write(selected.Length);
                                CopyBytes(takeLeft ? left : right, output, selected.Length); if (!Continue()) return null;
                                if (takeLeft) { leftCount--; first = leftCount > 0 ? ReadTimelineHead(left) : null; }
                                else { rightCount--; second = rightCount > 0 ? ReadTimelineHead(right) : null; }
                            }
                            if (!Continue()) return null; leftNative.Seek(rightNative.Position, SeekOrigin.Begin);
                        }
                        if (left.Position != left.Length) { StopStage(); return null; }
                        writer.Flush(); if (!Continue()) return null; outputNative.Flush(true);
                        return FinishDigest(outputHash);
                    }
                }
            }
            private readonly byte[] _scalar = new byte[8];
            private long ReadScalar(Stream input, int width)
            {
                int from = 0;
                while (from < width)
                {
                    if (!Continue()) return 0;
                    int read = input.Read(_scalar, from, width - from);
                    if (read == 0) { StopStage(); return 0; }
                    from += read;
                }
                long value = 0;
                for (int at = width - 1; at >= 0; at--) value = unchecked((value << 8) | _scalar[at]);
                return value;
            }
            private long ReadRunCount(Stream input)
            {
                long count = ReadScalar(input, 8);
                if (!Continue()) return 0;
                if (count < 1 || count > input.Length - input.Position) { StopStage(); return 0; }
                return count;
            }
            private TimelineRunHead ReadTimelineHead(Stream input)
            {
                long revision = ReadScalar(input, 8);
                int kind = (int)ReadScalar(input, 4); long ordinal = ReadScalar(input, 8);
                long length = ReadScalar(input, 8);
                if (!Continue()) return null;
                if (kind < 0 || kind >= ReviewBundleFormat.TimelineEntryKindMembers || ordinal < 0
                    || length < 1 || length > input.Length - input.Position) { StopStage(); return null; }
                return new TimelineRunHead(new TimelineOrderKey(revision, (TimelineEntryKind)kind, ordinal), length);
            }
            private void SkipTimelineRows(Stream input, long count)
            {
                for (long at = 0; at < count; at++)
                {
                    TimelineRunHead row = ReadTimelineHead(input);
                    if (!Continue()) return;
                    input.Seek(row.Length, SeekOrigin.Current);
                }
            }
            private void CopyBytes(Stream input, Stream output, long length)
            {
                if (!Continue()) return;
                if (_buffer == null) _buffer = new byte[ChunkBytes];
                while (length > 0)
                {
                    if (!Continue()) return; int read = input.Read(_buffer, 0, (int)Math.Min((long)_buffer.Length, length));
                    if (read == 0) { StopStage(); return; }
                    if (!Continue()) return; output.Write(_buffer, 0, read); length -= read;
                }
            }
            private void VerifyOpenFile(FileStream input, string expected)
            {
                if (!Continue()) return;
                using (var digest = new SHA256Managed())
                {
                    if (_buffer == null) _buffer = new byte[ChunkBytes];
                    while (true)
                    {
                        if (!Continue()) return; int read = input.Read(_buffer, 0, _buffer.Length); if (read == 0) break;
                        digest.TransformBlock(_buffer, 0, read, null, 0);
                    }
                    if (!string.Equals(FinishDigest(digest), expected, StringComparison.Ordinal)) { StopStage(); return; }
                }
                if (!Continue()) return;
            }

        }
    }
}
