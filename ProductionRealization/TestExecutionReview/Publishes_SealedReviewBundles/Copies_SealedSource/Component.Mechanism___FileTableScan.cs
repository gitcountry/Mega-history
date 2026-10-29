// ◆ Fixed-memory publication-index qualification, including unsorted original tables without a retained path set.
using System;
using System.IO;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private enum FileTablePart { Header, Entries, End, Complete }

        // [Constraint] one bounded ASCII line per atom. The caller qualifies the exact consumed bytes and every
        //   returned file's existence/length before accepting this table. The first entry is the original foundation;
        //   no complete table/string/path set is retained, and counts use the original canonical Int64 grammar.
        private sealed class FileTableScan
        {
            private FileTablePart _part;
            private string _previousPath;
            private long _count;
            private bool _strictlySorted = true;

            internal PublishedFile Current { get; private set; }
            internal long CurrentOrdinal { get; private set; }
            internal PublishedFile Foundation { get; private set; }
            internal long Count { get { return _count; } }
            internal bool StrictlySorted { get { return _strictlySorted; } }
            internal bool Complete { get { return _part == FileTablePart.Complete; } }

            internal void Advance(QualifiedReadStream input)
            {
                Current = null;
                string line = ReadIndexLine(input);
                switch (_part)
                {
                    case FileTablePart.Header:
                        if (!string.Equals(line, IndexHeader, StringComparison.Ordinal))
                            throw new InvalidDataException("Another publication table header.");
                        _part = FileTablePart.Entries; return;
                    case FileTablePart.Entries:
                        long declared;
                        if (IndexEnd(line, out declared))
                        {
                            if (_count < 1 || declared != _count)
                                throw new InvalidDataException("Another publication table count.");
                            _part = FileTablePart.End; return;
                        }
                        PublishedFile file = ParseIndexEntry(line);
                        if (_count == 0)
                        {
                            Foundation = file;
                        }
                        if (_previousPath != null && CompareIndexPaths(_previousPath, file.RelativePath) >= 0)
                            _strictlySorted = false;
                        _previousPath = file.RelativePath;
                        CurrentOrdinal = _count; _count = checked(_count + 1); Current = file; return;
                    case FileTablePart.End:
                        if (line != null) throw new InvalidDataException("Trailing publication table bytes.");
                        _part = FileTablePart.Complete; return;
                    default:
                        throw new InvalidOperationException("The publication table scan is complete.");
                }
            }
        }

        // [Constraint] an unsorted legacy table is qualified by full repeated passes over the SAME table digest.
        //   One candidate and its successor are retained. A pass compares the candidate against every other original
        //   ordinal, preserving path spelling while applying the original ASCII case-insensitive uniqueness rule.
        //   The caller must verify each whole pass's digest before FinishPass; this state proves no newer table.
        private sealed class FileTableUniqueness
        {
            private PublishedFile _candidate;
            private PublishedFile _next;
            private long _candidateOrdinal;
            private readonly long _count;

            internal FileTableUniqueness(PublishedFile foundation, long count)
            {
                if (foundation == null || count < 1) throw new ArgumentException("A qualified table is required.");
                _candidate = foundation; _count = count;
            }
            internal bool Complete { get { return _candidate == null; } }
            internal void Observe(PublishedFile file, long ordinal)
            {
                if (Complete || file == null || ordinal < 0 || ordinal >= _count)
                    throw new InvalidDataException("Another publication table pass.");
                if (ordinal != _candidateOrdinal && CompareIndexPaths(_candidate.RelativePath, file.RelativePath) == 0)
                    throw new InvalidDataException("Duplicate original publication path.");
                if (ordinal == _candidateOrdinal + 1) _next = file;
            }
            internal void FinishPass(long count)
            {
                if (Complete || count != _count) throw new InvalidDataException("Another qualified table count.");
                if (_candidateOrdinal == _count - 1) { _candidate = null; _next = null; return; }
                if (_next == null) throw new InvalidDataException("Missing next original publication path.");
                _candidate = _next; _next = null; _candidateOrdinal++;
            }
        }
    }
}
