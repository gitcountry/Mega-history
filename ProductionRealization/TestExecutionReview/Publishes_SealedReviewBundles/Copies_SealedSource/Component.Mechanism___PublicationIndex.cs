// ◆ One original publication file-table line at a time; no whole index string, split lines or retained table.
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private const int MaxIndexLineCharacters = 64 + 1 + 19 + 1 + MaxPathLength;

        // [Constraint] the original ASCII grammar, including its terminating newline. A caller admits a whole
        //   maximum line before starting; EOF after a prefix, non-ASCII and a longer line are corrupt, not Empty.
        private static string ReadIndexLine(Stream source)
        {
            var line = new char[MaxIndexLineCharacters];
            int used = 0;
            while (true)
            {
                int value = source.ReadByte();
                if (value < 0)
                {
                    if (used == 0) return null;
                    throw new InvalidDataException("Unterminated publication index line.");
                }
                if (value > 127) throw new InvalidDataException("Non-ASCII publication index.");
                if (value == '\n') return new string(line, 0, used);
                if (used == line.Length) throw new InvalidDataException("Publication index line exceeds its grammar.");
                line[used++] = (char)value;
            }
        }

        private static PublishedFile ParseIndexEntry(string line)
        {
            if (line == null || line.Length > MaxIndexLineCharacters || line.Length < 68 || line[64] != ' ')
                throw new InvalidDataException("Invalid publication file entry.");
            string digest = line.Substring(0, 64);
            if (!LowerHex(digest)) throw new InvalidDataException("Invalid publication file digest.");
            int separator = 65;
            while (separator < line.Length && line[separator] != ' ') separator++;
            long length;
            if (separator == line.Length || !IndexNumber(line, 65, separator - 65, out length))
                throw new InvalidDataException("Invalid publication file length.");
            string path = line.Substring(separator + 1);
            if (!UsablePath(path)) throw new InvalidDataException("Invalid publication relative path.");
            return new PublishedFile(path, length, digest);
        }

        private static bool IndexEnd(string line, out long count)
        {
            count = 0;
            return line != null && line.Length > 4 && line[0] == 'e' && line[1] == 'n' && line[2] == 'd'
                && line[3] == ' ' && IndexNumber(line, 4, line.Length - 4, out count);
        }

        private static bool IndexNumber(string text, int from, int count, out long value)
        {
            value = 0;
            if (count < 1 || count > 19 || count > 1 && text[from] == '0') return false;
            for (int at = from; at < from + count; at++)
            {
                int digit = text[at] - '0';
                if (digit < 0 || digit > 9 || value > (long.MaxValue - digit) / 10) return false;
                value = value * 10 + digit;
            }
            return true;
        }

        // [Constraint] comparison only: original ASCII spelling is retained in every returned file reference. A
        //   monotone strict table proves uniqueness in one pass; unsorted legacy tables need bounded prior passes.
        private static int CompareIndexPaths(string first, string second)
        {
            int length = Math.Min(first.Length, second.Length);
            for (int at = 0; at < length; at++)
            {
                char left = first[at]; char right = second[at];
                if (left >= 'A' && left <= 'Z') left = (char)(left + ('a' - 'A'));
                if (right >= 'A' && right <= 'Z') right = (char)(right + ('a' - 'A'));
                if (left < right) return -1;
                if (left > right) return 1;
            }
            return first.Length < second.Length ? -1 : first.Length > second.Length ? 1 : 0;
        }

        private void WriteIndexLine(BinaryWriter output, PublishedFile file, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (file == null || file.Length < 0 || !LowerHex(file.Sha256) || !UsablePath(file.RelativePath))
                throw new InvalidDataException("Invalid staged file metadata.");
            string text = file.Sha256 + " " + file.Length.ToString(CultureInfo.InvariantCulture) + " " + file.RelativePath + "\n";
            byte[] bytes = Encoding.ASCII.GetBytes(text);
            if (bytes.Length > MaxIndexLineCharacters + 1) throw new InvalidDataException("Staged metadata exceeds its grammar.");
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end != CutEnd.None) throw new BundleReadEnded(end);
            output.Write(bytes);
        }
    }
}
