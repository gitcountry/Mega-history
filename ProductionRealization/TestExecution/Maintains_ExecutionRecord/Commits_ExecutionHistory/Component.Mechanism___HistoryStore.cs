// ◆ Holds a tail across one chunked commit and its head publication, and disposes it only after the native work joined.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] per execution: <root>\<execution id>\history\ holds the append-only log, the published head and the
    //   head's temporary file. A revision is committed exactly when the rename of a flushed temporary head over the
    //   head returns success (write-through), after its chunks were appended and flushed past the published end; it
    //   is not committed before. Only bytes past the published end are ever truncated, and only by an admitted commit;
    //   committed bytes and the published head change only by that rename. Reads never repair. Absence is never
    //   inferred from an error: a fault is Unavailable.
    internal sealed class HistoryStore : IHistoryStore
    {
        private const int MoveReplaceExisting = 0x1;
        private const int MoveWriteThrough = 0x8;
        private const int MaxIdLength = 96;

        private readonly StorageRoot _root;
        private readonly IExecutionWriteTail _writeTail;
        private readonly TimeProvider _time;
        private readonly long _maxCommitBytes;

        // [Constraint] maxCommitBytes bounds one revision's body; the chunk frames of a commit may exceed it only by
        //   their headers. Supplied by composition: the shipping value is an owed profile value (P1, P3).
        internal HistoryStore(StorageRoot root, IExecutionWriteTail writeTail, TimeProvider time, long maxCommitBytes) { _root = root; _writeTail = writeTail; _time = time; _maxCommitBytes = maxCommitBytes; }

        public HistoryHeadRead ReadHead(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None) return new HistoryHeadRead(before == CutEnd.Expired ? HistoryHeadStatus.Expired : HistoryHeadStatus.Unavailable, null);
            Paths paths = Locate(binding);
            if (paths == null) return new HistoryHeadRead(HistoryHeadStatus.Foreign, null);
            HistoryHeadRead observed = ObserveHead(paths, binding, cut, cancellation);
            CutEnd after = End(cut, cancellation);
            if (after != CutEnd.None) return new HistoryHeadRead(after == CutEnd.Expired ? HistoryHeadStatus.Expired : HistoryHeadStatus.Unavailable, null);
            return observed;
        }

        public HistoryChunks ReadChunks(ExecutionBinding binding, HistoryHead head, long fromOffset, long maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            Paths paths = Locate(binding);
            if (paths == null || head == null || fromOffset < 0 || fromOffset > head.EndOffset) return new HistoryChunks(HistoryChunksStatus.Unavailable, null, fromOffset);
            if (End(cut, cancellation) != CutEnd.None) return Late(cut, cancellation, fromOffset);
            try
            {
                using (var log = new FileStream(paths.Log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var page = new MemoryStream())
                {
                    if (log.Length < head.EndOffset) return new HistoryChunks(HistoryChunksStatus.Corrupt, null, fromOffset);
                    log.Position = fromOffset;
                    long offset = fromOffset;
                    while (offset < head.EndOffset)
                    {
                        long revisionStart = offset;
                        byte[] revision = ReadRevision(log, head.EndOffset, ref offset, cut, cancellation);
                        if (revision == null) return End(cut, cancellation) != CutEnd.None ? Late(cut, cancellation, fromOffset) : new HistoryChunks(HistoryChunksStatus.Corrupt, null, fromOffset);
                        if (page.Length > 0 && page.Length + revision.Length > maxBytes) { offset = revisionStart; break; }
                        page.Write(revision, 0, revision.Length);
                    }
                    if (End(cut, cancellation) != CutEnd.None) return Late(cut, cancellation, fromOffset);
                    return new HistoryChunks(HistoryChunksStatus.Found, page.ToArray(), offset);
                }
            }
            catch (FileNotFoundException) { return After(cut, cancellation, new HistoryChunks(head.EndOffset == 0 ? HistoryChunksStatus.Found : HistoryChunksStatus.Corrupt, new byte[0], fromOffset)); }
            catch (DirectoryNotFoundException) { return After(cut, cancellation, new HistoryChunks(HistoryChunksStatus.Unavailable, null, fromOffset)); }
            catch (IOException) { return After(cut, cancellation, new HistoryChunks(HistoryChunksStatus.Unavailable, null, fromOffset)); }
            catch (UnauthorizedAccessException) { return After(cut, cancellation, new HistoryChunks(HistoryChunksStatus.Unavailable, null, fromOffset)); }
        }

        public BeginTailStatus AdmitGrant(WriterGrant grant)
        {
            if (grant == null) return BeginTailStatus.Stale;
            IWriteTail tail;
            BeginTailStatus admission = _writeTail.BeginTail(new BeginTailRequest(grant), out tail);
            if (admission != BeginTailStatus.Admitted) return admission;
            try { return admission; }
            finally
            {
                // [Constraint] no native work was admitted: the tail is given back at once.
                tail.Dispose();
            }
        }

        public string NewReadToken() { return Guid.NewGuid().ToString("N"); }

        public HistoryChunks ReadFrames(ExecutionBinding binding, HistoryHead head, long fromOffset, long maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            Paths paths = Locate(binding);
            if (paths == null || head == null || fromOffset < 0 || fromOffset > head.EndOffset) return new HistoryChunks(HistoryChunksStatus.Unavailable, null, fromOffset);
            if (End(cut, cancellation) != CutEnd.None) return Late(cut, cancellation, fromOffset);
            if (fromOffset == head.EndOffset) return new HistoryChunks(HistoryChunksStatus.Found, new byte[0], fromOffset);
            if (maxBytes < HistoryFormat.ChunkHeaderBytes) return new HistoryChunks(HistoryChunksStatus.Budget, null, fromOffset);
            try
            {
                using (var log = new FileStream(paths.Log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (End(cut, cancellation) != CutEnd.None) return Late(cut, cancellation, fromOffset);
                    if (log.Length < head.EndOffset || head.EndOffset - fromOffset < HistoryFormat.ChunkHeaderBytes) return new HistoryChunks(HistoryChunksStatus.Corrupt, null, fromOffset);
                    if (End(cut, cancellation) != CutEnd.None) return Late(cut, cancellation, fromOffset);
                    log.Position = fromOffset;
                    byte[] header = new byte[HistoryFormat.ChunkHeaderBytes];
                    if (!FillBounded(log, header, 0, header.Length, cut, cancellation)) return End(cut, cancellation) != CutEnd.None ? Late(cut, cancellation, fromOffset) : new HistoryChunks(HistoryChunksStatus.Corrupt, null, fromOffset);
                    ChunkHeader parsed = HistoryFormat.ReadChunkHeader(header);
                    if (!parsed.Valid || head.EndOffset - fromOffset - header.Length < parsed.PayloadLength) return new HistoryChunks(HistoryChunksStatus.Corrupt, null, fromOffset);
                    int length = header.Length + parsed.PayloadLength;
                    if (length > maxBytes) return After(cut, cancellation, new HistoryChunks(HistoryChunksStatus.Budget, null, fromOffset));
                    byte[] frame = new byte[length];
                    Array.Copy(header, frame, header.Length);
                    if (!FillBounded(log, frame, header.Length, parsed.PayloadLength, cut, cancellation)) return End(cut, cancellation) != CutEnd.None ? Late(cut, cancellation, fromOffset) : new HistoryChunks(HistoryChunksStatus.Corrupt, null, fromOffset);
                    return After(cut, cancellation, new HistoryChunks(HistoryChunksStatus.Found, frame, fromOffset + length));
                }
            }
            catch (FileNotFoundException) { return After(cut, cancellation, new HistoryChunks(HistoryChunksStatus.Corrupt, null, fromOffset)); }
            catch (DirectoryNotFoundException) { return After(cut, cancellation, new HistoryChunks(HistoryChunksStatus.Unavailable, null, fromOffset)); }
            catch (IOException) { return After(cut, cancellation, new HistoryChunks(HistoryChunksStatus.Unavailable, null, fromOffset)); }
            catch (UnauthorizedAccessException) { return After(cut, cancellation, new HistoryChunks(HistoryChunksStatus.Unavailable, null, fromOffset)); }
        }

        private bool FillBounded(FileStream stream, byte[] buffer, int offset, int count, MonotonicCut cut, CancellationToken cancellation)
        {
            int filled = 0;
            while (filled < count)
            {
                if (End(cut, cancellation) != CutEnd.None) return false;
                int read = stream.Read(buffer, offset + filled, count - filled);
                if (read == 0) return false;
                filled += read;
            }
            return true;
        }

        public HistoryCommit Commit(WriterGrant grant, ExecutionBinding binding, HistoryHead expected, byte[] chunks, MonotonicCut cut, CancellationToken cancellation)
        {
            if (End(cut, cancellation) != CutEnd.None) return Answer(HistoryCommitStatus.NotPublished);
            Paths paths = Locate(binding);
            if (paths == null || grant == null || !SameBinding(grant.Binding, binding) || chunks == null) return Answer(HistoryCommitStatus.NotSubmitted);
            if (chunks.Length > _maxCommitBytes + (long)HistoryFormat.ChunkHeaderBytes * (_maxCommitBytes / HistoryFormat.ChunkPayloadMax + 1)) return Answer(HistoryCommitStatus.Oversize);
            long expectedRevision = expected == null ? 0 : expected.Revision;
            string expectedDigest = expected == null ? HistoryFormat.GenesisDigest : expected.TailDigest;
            ChunkScan scan = HistoryFormat.InspectChunks(chunks, expectedRevision + 1, expectedDigest);
            if (!scan.Valid) return Answer(HistoryCommitStatus.NotSubmitted);
            var proposed = new HistoryHead(expectedRevision + 1, (expected == null ? 0 : expected.EndOffset) + chunks.Length, scan.TailDigest);
            IWriteTail tail;
            BeginTailStatus admission = _writeTail.BeginTail(new BeginTailRequest(grant), out tail);
            if (admission == BeginTailStatus.Stale) return Answer(HistoryCommitStatus.Stale);
            if (admission != BeginTailStatus.Admitted) return Answer(HistoryCommitStatus.Closed);
            try
            {
                HistoryCommitStatus status = CommitUnderTail(paths, binding, expected, proposed, chunks, cut, cancellation);
                return new HistoryCommit(status, status == HistoryCommitStatus.Committed ? proposed : null);
            }
            finally
            {
                // [Constraint] every native call above has returned and every owned handle is closed.
                tail.Dispose();
            }
        }

        private HistoryCommitStatus CommitUnderTail(Paths paths, ExecutionBinding binding, HistoryHead expected, HistoryHead proposed, byte[] chunks, MonotonicCut cut, CancellationToken cancellation)
        {
            if (End(cut, cancellation) != CutEnd.None) return HistoryCommitStatus.NotPublished;
            HistoryHeadRead current = ObserveHead(paths, binding, cut, cancellation);
            if (current.Status == HistoryHeadStatus.Expired) return HistoryCommitStatus.NotPublished;
            HistoryHead basis = expected;
            if (expected == null)
            {
                if (current.Status == HistoryHeadStatus.Found) return HistoryCommitStatus.Conflict;
                if (current.Status != HistoryHeadStatus.Absent) return current.Status == HistoryHeadStatus.Unavailable ? HistoryCommitStatus.Unavailable : HistoryCommitStatus.Corrupt;
                if (End(cut, cancellation) != CutEnd.None) return HistoryCommitStatus.NotPublished;
                try { Directory.CreateDirectory(paths.Folder); }
                catch (IOException) { return HistoryCommitStatus.Unavailable; }
                catch (UnauthorizedAccessException) { return HistoryCommitStatus.Unavailable; }
                basis = new HistoryHead(0, 0, HistoryFormat.GenesisDigest);
                HistoryCommitStatus genesis = Publish(paths, binding, basis, null, cut, cancellation);
                if (genesis != HistoryCommitStatus.Committed) return genesis;
            }
            else if (current.Status == HistoryHeadStatus.Absent) return HistoryCommitStatus.Corrupt;
            else if (current.Status == HistoryHeadStatus.Unavailable) return HistoryCommitStatus.Unavailable;
            else if (current.Status != HistoryHeadStatus.Found) return HistoryCommitStatus.Corrupt;
            else if (!HistoryFormat.SameHead(current.Head, expected)) return HistoryCommitStatus.Conflict;

            if (End(cut, cancellation) != CutEnd.None) return HistoryCommitStatus.NotPublished;
            try
            {
                using (var log = new FileStream(paths.Log, basis.EndOffset == 0 ? FileMode.OpenOrCreate : FileMode.Open, FileAccess.ReadWrite, FileShare.Read | FileShare.Delete, 4096, FileOptions.WriteThrough))
                {
                    // [Constraint] a log shorter than the published end is damage of committed bytes: refused, never
                    //   extended or zero-filled.
                    if (log.Length < basis.EndOffset) return HistoryCommitStatus.Corrupt;
                    if (log.Length > basis.EndOffset)
                    {
                        if (End(cut, cancellation) != CutEnd.None) return HistoryCommitStatus.NotPublished;
                        log.SetLength(basis.EndOffset);
                    }
                    log.Position = basis.EndOffset;
                    int offset = 0;
                    while (offset < chunks.Length)
                    {
                        int length = FrameLength(chunks, offset);
                        if (End(cut, cancellation) != CutEnd.None) return HistoryCommitStatus.NotPublished;
                        log.Write(chunks, offset, length);
                        offset += length;
                    }
                    if (End(cut, cancellation) != CutEnd.None) return HistoryCommitStatus.NotPublished;
                    log.Flush(true);
                }
            }
            catch (FileNotFoundException) { return HistoryCommitStatus.Corrupt; }
            catch (IOException) { return HistoryCommitStatus.Unavailable; }
            catch (UnauthorizedAccessException) { return HistoryCommitStatus.Unavailable; }
            return Publish(paths, binding, proposed, basis, cut, cancellation);
        }

        // [Constraint] temporary head written and flushed, then renamed over the head: the publication point. A failed
        //   rename is decided by re-reading the published head when the cut still permits it (the proposed head:
        //   Committed; the prior head, or still no head at genesis: NotPublished; anything else: EndedUnestablished);
        //   after the cut, no further native read is started and the outcome stays EndedUnestablished.
        private HistoryCommitStatus Publish(Paths paths, ExecutionBinding binding, HistoryHead proposed, HistoryHead prior, MonotonicCut cut, CancellationToken cancellation)
        {
            byte[] head = HistoryFormat.EncodeHead(binding, proposed);
            if (End(cut, cancellation) != CutEnd.None) return HistoryCommitStatus.NotPublished;
            try
            {
                using (var stream = new FileStream(paths.Temporary, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    stream.Write(head, 0, head.Length);
                    if (End(cut, cancellation) != CutEnd.None) return HistoryCommitStatus.NotPublished;
                    stream.Flush(true);
                }
            }
            catch (IOException) { return HistoryCommitStatus.Unavailable; }
            catch (UnauthorizedAccessException) { return HistoryCommitStatus.Unavailable; }
            if (End(cut, cancellation) != CutEnd.None) return HistoryCommitStatus.NotPublished;
            if (MoveFileExW(paths.Temporary, paths.Head, MoveReplaceExisting | MoveWriteThrough)) return HistoryCommitStatus.Committed;
            if (End(cut, cancellation) != CutEnd.None) return HistoryCommitStatus.EndedUnestablished;
            HistoryHeadRead reread = ObserveHead(paths, binding, cut, cancellation);
            if (reread.Status == HistoryHeadStatus.Found && HistoryFormat.SameHead(reread.Head, proposed)) return HistoryCommitStatus.Committed;
            if (prior == null ? reread.Status == HistoryHeadStatus.Absent : reread.Status == HistoryHeadStatus.Found && HistoryFormat.SameHead(reread.Head, prior)) return HistoryCommitStatus.NotPublished;
            return HistoryCommitStatus.EndedUnestablished;
        }

        // [Constraint] the head as published now, with the cut checked before each native probe (head, log, head
        //   temporary file, root); a lapse answers Expired and a withdrawal Unavailable. A missing head is Absent only
        //   when no log exists, no head temporary file validates as a head of revision 1 or more (evidence
        //   of lost history: Corrupt, kept), and the root is observed a directory; a log without a head is Corrupt.
        private HistoryHeadRead ObserveHead(Paths paths, ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            HistoryHeadRead lapse = Lapse(cut, cancellation);
            if (lapse != null) return lapse;
            byte[] bytes;
            try { bytes = ReadSmall(paths.Head); }
            catch (FileNotFoundException) { return MissingHead(paths, binding, cut, cancellation); }
            catch (DirectoryNotFoundException) { return MissingHead(paths, binding, cut, cancellation); }
            catch (IOException) { return new HistoryHeadRead(HistoryHeadStatus.Unavailable, null); }
            catch (UnauthorizedAccessException) { return new HistoryHeadRead(HistoryHeadStatus.Unavailable, null); }
            if (bytes == null) return new HistoryHeadRead(HistoryHeadStatus.Corrupt, null);
            HeadDecoding decoded = HistoryFormat.DecodeHead(bytes, binding);
            switch (decoded.Status)
            {
                case HistoryFrameStatus.Valid: return new HistoryHeadRead(HistoryHeadStatus.Found, decoded.Head);
                case HistoryFrameStatus.Incompatible: return new HistoryHeadRead(HistoryHeadStatus.Incompatible, null);
                case HistoryFrameStatus.Foreign: return new HistoryHeadRead(HistoryHeadStatus.Foreign, null);
                default: return new HistoryHeadRead(HistoryHeadStatus.Corrupt, null);
            }
        }

        private HistoryHeadRead MissingHead(Paths paths, ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            HistoryHeadRead lapse = Lapse(cut, cancellation);
            if (lapse != null) return lapse;
            try
            {
                using (new FileStream(paths.Log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { }
                return new HistoryHeadRead(HistoryHeadStatus.Corrupt, null);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (IOException) { return new HistoryHeadRead(HistoryHeadStatus.Unavailable, null); }
            catch (UnauthorizedAccessException) { return new HistoryHeadRead(HistoryHeadStatus.Unavailable, null); }
            lapse = Lapse(cut, cancellation);
            if (lapse != null) return lapse;
            try
            {
                byte[] temporary = ReadSmall(paths.Temporary);
                HeadDecoding left = temporary == null ? null : HistoryFormat.DecodeHead(temporary, binding);
                if (left != null && left.Status == HistoryFrameStatus.Valid && left.Head.Revision >= 1) return new HistoryHeadRead(HistoryHeadStatus.Corrupt, null);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (IOException) { return new HistoryHeadRead(HistoryHeadStatus.Unavailable, null); }
            catch (UnauthorizedAccessException) { return new HistoryHeadRead(HistoryHeadStatus.Unavailable, null); }
            lapse = Lapse(cut, cancellation);
            if (lapse != null) return lapse;
            return new HistoryHeadRead(RootIsDirectory(paths.Root) ? HistoryHeadStatus.Absent : HistoryHeadStatus.Unavailable, null);
        }

        // [Constraint] the whole small file (at most MaxHeadBytes), or null when it is larger or ends early.
        private static byte[] ReadSmall(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                if (stream.Length > HistoryFormat.MaxHeadBytes) return null;
                byte[] bytes = new byte[stream.Length];
                return Fill(stream, bytes) ? bytes : null;
            }
        }

        private HistoryHeadRead Lapse(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = End(cut, cancellation);
            if (end == CutEnd.None) return null;
            return new HistoryHeadRead(end == CutEnd.Expired ? HistoryHeadStatus.Expired : HistoryHeadStatus.Unavailable, null);
        }

        // [Constraint] one whole revision's chunk frames from the log at offset, or null for a broken frame, a frame
        //   past the published end or a lapse before a read; elapsed is checked before each read.
        private byte[] ReadRevision(FileStream log, long end, ref long offset, MonotonicCut cut, CancellationToken cancellation)
        {
            using (var revision = new MemoryStream())
            {
                int count = -1;
                int index = 0;
                while (count < 0 || index < count)
                {
                    if (End(cut, cancellation) != CutEnd.None || end - offset < HistoryFormat.ChunkHeaderBytes) return null;
                    byte[] header = new byte[HistoryFormat.ChunkHeaderBytes];
                    if (!Fill(log, header)) return null;
                    ChunkHeader parsed = HistoryFormat.ReadChunkHeader(header);
                    if (!parsed.Valid || parsed.Index != index || (count >= 0 && parsed.Count != count) || end - offset - HistoryFormat.ChunkHeaderBytes < parsed.PayloadLength) return null;
                    if (End(cut, cancellation) != CutEnd.None) return null;
                    byte[] payload = new byte[parsed.PayloadLength];
                    if (!Fill(log, payload)) return null;
                    revision.Write(header, 0, header.Length);
                    revision.Write(payload, 0, payload.Length);
                    offset += header.Length + payload.Length;
                    count = parsed.Count;
                    index++;
                }
                return revision.ToArray();
            }
        }

        private static bool Fill(FileStream stream, byte[] buffer)
        {
            int filled = 0;
            while (filled < buffer.Length)
            {
                int read = stream.Read(buffer, filled, buffer.Length - filled);
                if (read == 0) return false;
                filled += read;
            }
            return true;
        }

        private static int FrameLength(byte[] chunks, int offset)
        {
            byte[] header = new byte[HistoryFormat.ChunkHeaderBytes];
            Array.Copy(chunks, offset, header, 0, header.Length);
            return HistoryFormat.ChunkHeaderBytes + HistoryFormat.ReadChunkHeader(header).PayloadLength;
        }

        private HistoryChunks Late(MonotonicCut cut, CancellationToken cancellation, long offset)
        {
            return new HistoryChunks(End(cut, cancellation) == CutEnd.Expired ? HistoryChunksStatus.Expired : HistoryChunksStatus.Unavailable, null, offset);
        }

        private HistoryChunks After(MonotonicCut cut, CancellationToken cancellation, HistoryChunks chunks)
        {
            return End(cut, cancellation) == CutEnd.None ? chunks : Late(cut, cancellation, chunks.NextOffset);
        }

        private static HistoryCommit Answer(HistoryCommitStatus status) { return new HistoryCommit(status, null); }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private sealed class Paths
        {
            internal string Root;
            internal string Folder;
            internal string Log;
            internal string Head;
            internal string Temporary;
        }

        // [Constraint] null unless the binding names this store's root and a canonical execution id (the
        //   single-writer authority's grammar on the folded id: 1-96 of [a-z0-9._-], no leading or trailing '.', no
        //   reserved device name before the first '.'); a non-canonical id is refused. The folder is named by the
        //   ASCII-lower id, so every case spelling of one execution is one directory. A drive-relative root
        //   "D:" is that volume's root.
        private Paths Locate(ExecutionBinding binding)
        {
            if (binding == null || binding.Root == null || _root == null || !string.Equals(binding.Root.Identity, _root.Identity)) return null;
            string root = _root.Identity;
            if (string.IsNullOrEmpty(root)) return null;
            if (root.Length == 2 && root[1] == ':') root += "\\";
            bool volume = root.Length >= 3 && root[1] == ':' && (root[2] == '\\' || root[2] == '/');
            bool share = root.StartsWith("\\\\", StringComparison.Ordinal);
            string folded = HistoryFormat.Folded(binding.ExecutionId);
            if (!volume && !share || !Canonical(folded)) return null;
            string folder = Path.Combine(root, folded, "history");
            return new Paths { Root = root, Folder = folder, Log = Path.Combine(folder, "log"), Head = Path.Combine(folder, "head"), Temporary = Path.Combine(folder, "head.tmp") };
        }

        private static bool Canonical(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > MaxIdLength || id[0] == '.' || id[id.Length - 1] == '.') return false;
            int dot = id.IndexOf('.');
            string stem = dot < 0 ? id : id.Substring(0, dot);
            if (stem == "con" || stem == "prn" || stem == "aux" || stem == "nul") return false;
            if (stem.Length == 4 && (stem.StartsWith("com", StringComparison.Ordinal) || stem.StartsWith("lpt", StringComparison.Ordinal)) && stem[3] >= '0' && stem[3] <= '9') return false;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-' || c == '_' || c == '.')) return false;
            }
            return true;
        }

        private static bool RootIsDirectory(string root)
        {
            try { return (File.GetAttributes(root) & FileAttributes.Directory) == FileAttributes.Directory; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static bool SameBinding(ExecutionBinding first, ExecutionBinding second)
        {
            if (first == null || second == null || first.Root == null || second.Root == null) return false;
            return string.Equals(first.Root.Identity, second.Root.Identity) && string.Equals(first.ExecutionId, second.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(first.ActivationId, second.ActivationId);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileExW(string existingFileName, string newFileName, int flags);
    }
}
