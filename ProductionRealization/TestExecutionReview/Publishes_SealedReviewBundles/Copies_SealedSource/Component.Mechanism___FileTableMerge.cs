// ◆ Bounded metadata runs keep new file tables strictly ordered; old tables retain their original order/digest.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private sealed partial class PublicationStage
        {
            private sealed class FilePathOrder : IComparer<PublishedFile>
            {
                public int Compare(PublishedFile first, PublishedFile second)
                { return CompareIndexPaths(first.RelativePath, second.RelativePath); }
            }
            private long _fileRunCount;
            private string _fileRunInput = ".file-runs-a";
            private string _fileRunExpected;

            private void SortFileTable(string expectedSpool)
            {
                if (!Continue()) return;
                using (var native = OpenStageFile(".files", FileMode.Open, FileAccess.Read))
                {
                    VerifyOpenFile(native, expectedSpool); if (!Continue()) return; if (!Continue()) return; native.Seek(0, SeekOrigin.Begin);
                    using (var input = native)
                    using (var runsHash = new SHA256Managed())
                    {
                        var rows = new PublishedFile[_runRows]; var order = new FilePathOrder();
                        while (input.Position < input.Length)
                        {
                            int count = 0;
                            while (count < rows.Length && input.Position < input.Length)
                                { rows[count++] = ReadStageFile(input); if (!Continue()) return; }
                            Array.Sort(rows, 0, count, order);
                            for (int at = 1; at < count; at++)
                                if (CompareIndexPaths(rows[at - 1].RelativePath, rows[at].RelativePath) >= 0) { StopStage(); return; }
                            AppendValue(_fileRunInput, writer =>
                            {
                                writer.Write((long)count);
                                for (int at = 0; at < count; at++) WriteFileLine(writer, rows[at]); if (!Continue()) return;
                            }, runsHash); if (!Continue()) return;
                            Array.Clear(rows, 0, count); _fileRunCount = checked(_fileRunCount + 1);
                        }
                        _fileRunExpected = FinishDigest(runsHash);
                    }
                }
                RemoveStageFile(".files"); if (!Continue()) return;
                while (_fileRunCount > 1)
                {
                    string output = _fileRunInput == ".file-runs-a" ? ".file-runs-b" : ".file-runs-a";
                    string digest = MergeFileTablePass(_fileRunInput, _fileRunCount, _fileRunExpected, output); if (!Continue()) return;
                    RemoveStageFile(_fileRunInput); if (!Continue()) return; _fileRunInput = output; _fileRunExpected = digest;
                    _fileRunCount = _fileRunCount / 2 + _fileRunCount % 2;
                }
                if (_fileRunCount != 1) { StopStage(); return; }
            }

            private string MergeFileTablePass(string source, long runCount, string expected, string target)
            {
                if (!Continue()) return null;
                using (var leftNative = OpenStageFile(source, FileMode.Open, FileAccess.Read))
                {
                    VerifyOpenFile(leftNative, expected); if (!Continue()) return null; if (!Continue()) return null; leftNative.Seek(0, SeekOrigin.Begin);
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
                            long leftCount = ReadRunCount(left); if (!Continue()) return null; rightNative.Seek(leftNative.Position, SeekOrigin.Begin);
                            for (long at = 0; at < leftCount; at++) { ReadStageFile(right); if (!Continue()) return null; }
                            long rightCount = run + 1 < runCount ? ReadRunCount(right) : 0;
                            writer.Write(checked(leftCount + rightCount));
                            PublishedFile first = leftCount > 0 ? ReadStageFile(left) : null;
                            PublishedFile second = rightCount > 0 ? ReadStageFile(right) : null;
                            PublishedFile previous = null;
                            while (first != null || second != null)
                            {
                                if (!Continue()) return null;
                                int comparison = first == null ? 1 : second == null ? -1 : CompareIndexPaths(first.RelativePath, second.RelativePath);
                                if (comparison == 0) { StopStage(); return null; }
                                bool takeLeft = comparison < 0; PublishedFile selected = takeLeft ? first : second;
                                if (previous != null && CompareIndexPaths(previous.RelativePath, selected.RelativePath) >= 0) { StopStage(); return null; }
                                WriteFileLine(writer, selected); if (!Continue()) return null; previous = selected;
                                if (takeLeft) { leftCount--; first = leftCount > 0 ? ReadStageFile(left) : null; }
                                else { rightCount--; second = rightCount > 0 ? ReadStageFile(right) : null; }
                            }
                            if (!Continue()) return null; leftNative.Seek(rightNative.Position, SeekOrigin.Begin);
                        }
                        if (left.Position != left.Length) { StopStage(); return null; }
                        writer.Flush(); if (!Continue()) return null; outputNative.Flush(true); return FinishDigest(outputHash);
                    }
                }
            }

            private void WriteFinalFileTable(long fileCount)
            {
                if (!Continue()) return;
                string expected = null;
                using (var native = OpenStageFile(_fileRunInput, FileMode.Open, FileAccess.Read))
                {
                    VerifyOpenFile(native, _fileRunExpected); if (!Continue()) return; if (!Continue()) return; native.Seek(0, SeekOrigin.Begin);
                    using (var input = native)

                    using (var outputNative = OpenStageFile(IndexName, FileMode.CreateNew, FileAccess.Write))
                    using (var outputHash = new SHA256Managed())
                    using (var output = new StageWriteStream(this, outputNative, outputHash))
                    using (var binary = new BinaryWriter(output, Encoding.UTF8, true))
                    {
                        long count = ReadRunCount(input);
                        if (count != fileCount) { StopStage(); return; }
                        var writer = new BundleValueWriter(binary, _owner._time, _cut, _cancellation, 0, Continue);
                        WriteAscii(writer, IndexHeader + "\n"); PublishedFile previous = null;
                        for (long at = 0; at < count; at++)
                        {
                            PublishedFile file = ReadStageFile(input); if (!Continue()) return;
                            if (at == 0 && !string.Equals(file.RelativePath, ReviewBundleFormat.FoundationPath, StringComparison.Ordinal)
                                || previous != null && CompareIndexPaths(previous.RelativePath, file.RelativePath) >= 0) { StopStage(); return; }
                            WriteFileLine(writer, file); if (!Continue()) return; previous = file;
                        }
                        if (input.Position != input.Length) { StopStage(); return; }
                        WriteAscii(writer, "end " + count.ToString(CultureInfo.InvariantCulture) + "\n");
                        writer.Flush(); if (!Continue()) return; outputNative.Flush(true); expected = FinishDigest(outputHash);
                    }
                }
                VerifyStageFile(IndexName, _planFileTableBytes, expected); if (!Continue()) return;
                RemoveStageFile(_fileRunInput); if (!Continue()) return;
            }
            private PublishedFile ReadStageFile(Stream input)
            {
                var line = new char[MaxIndexLineCharacters];
                int used = 0;
                while (true)
                {
                    if (!Continue()) return null;
                    int value = input.ReadByte();
                    if (value < 0 || value > 127) { StopStage(); return null; }
                    if (value == '\n') return ParseIndexEntry(new string(line, 0, used));
                    if (used == line.Length) { StopStage(); return null; }
                    line[used++] = (char)value;
                }
            }
            private void WriteAscii(BundleValueWriter writer, string text)
            {
                if (!Continue()) return;
                for (int at = 0; at < text.Length; at++)
                { if (text[at] > 127) { StopStage(); return; } writer.Write((byte)text[at]); }
            }
        }
    }
}
