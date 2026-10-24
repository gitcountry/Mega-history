// ◆ Holds a tail across one write-flush-replace operation and disposes it only after the native work joined.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] one record file per execution under the configured root. A replacement writes the whole new frame to
    //   a sibling temporary file, flushes it to disk, then renames it over the record in one write-through native
    //   rename, so a reader or a restart sees the old frame or the new one, never a torn mixture. The temporary name is
    //   fixed: the history gate and the single-writer grant admit one writer per execution, and a crash leftover is
    //   simply overwritten by the next replacement. Nothing outside the execution's history folder is created or
    //   deleted.
    internal sealed class HistoryStore : IHistoryStore
    {
        private const int MoveReplaceExisting = 0x1;
        private const int MoveWriteThrough = 0x8;
        private const int MaxIdLength = 128;

        private readonly StorageRoot _root;
        private readonly IExecutionWriteTail _writeTail;
        private readonly TimeProvider _time;

        internal HistoryStore(StorageRoot root, IExecutionWriteTail writeTail, TimeProvider time) { _root = root; _writeTail = writeTail; _time = time; }

        public StoredHistory Read(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd before = End(cut, cancellation);
            if (before == CutEnd.Expired) return new StoredHistory(StoredHistoryStatus.Expired, null);
            if (before == CutEnd.Withdrawn) return new StoredHistory(StoredHistoryStatus.Unavailable, null);
            string path = RecordPath(binding);
            if (path == null) return new StoredHistory(StoredHistoryStatus.Foreign, null);
            StoredHistory observed = ReadFile(path);
            // [Constraint] classified after the native read returned (A32: a stalled read returns late and is not
            //   overtaken); elapsed first, so a read that outlived its cut is Expired whatever it found.
            CutEnd after = End(cut, cancellation);
            if (after == CutEnd.Expired) return new StoredHistory(StoredHistoryStatus.Expired, null);
            if (after == CutEnd.Withdrawn) return new StoredHistory(StoredHistoryStatus.Unavailable, null);
            if (observed.Status != StoredHistoryStatus.Found) return observed;
            HistoryDecoding frame = HistoryFormat.Inspect(observed.Content, binding);
            switch (frame.Status)
            {
                case HistoryFrameStatus.Valid: return observed;
                case HistoryFrameStatus.Incompatible: return new StoredHistory(StoredHistoryStatus.Incompatible, null);
                case HistoryFrameStatus.Foreign: return new StoredHistory(StoredHistoryStatus.Foreign, null);
                case HistoryFrameStatus.Oversize: return new StoredHistory(StoredHistoryStatus.Oversize, null);
                default: return new StoredHistory(StoredHistoryStatus.Corrupt, null);
            }
        }

        public HistoryCommit Replace(WriterGrant grant, ExecutionBinding binding, long expectedRevision, byte[] content, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd before = End(cut, cancellation);
            if (before == CutEnd.Expired) return new HistoryCommit(HistoryCommitStatus.Expired);
            if (before == CutEnd.Withdrawn) return new HistoryCommit(HistoryCommitStatus.NotSubmitted);
            string path = RecordPath(binding);
            if (path == null || grant == null || !SameBinding(grant.Binding, binding) || content == null) return new HistoryCommit(HistoryCommitStatus.NotSubmitted);
            if (content.Length > HistoryFormat.MaxRecordBytes) return new HistoryCommit(HistoryCommitStatus.Oversize);
            HistoryDecoding proposed = HistoryFormat.Inspect(content, binding);
            if (proposed.Status != HistoryFrameStatus.Valid || proposed.Revision != expectedRevision + 1) return new HistoryCommit(HistoryCommitStatus.NotSubmitted);
            IWriteTail tail;
            BeginTailStatus admission = _writeTail.BeginTail(new BeginTailRequest(grant), out tail);
            if (admission == BeginTailStatus.Stale) return new HistoryCommit(HistoryCommitStatus.Stale);
            if (admission != BeginTailStatus.Admitted) return new HistoryCommit(HistoryCommitStatus.Closed);
            try
            {
                return new HistoryCommit(ReplaceFile(binding, path, expectedRevision, content));
            }
            finally
            {
                // [Constraint] ReplaceFile returns only after its native calls returned, so disposing here says the
                //   admitted operation's native work has completed.
                tail.Dispose();
            }
        }

        private static HistoryCommitStatus ReplaceFile(ExecutionBinding binding, string path, long expectedRevision, byte[] content)
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(path)); }
            catch (IOException) { return HistoryCommitStatus.Unavailable; }
            catch (UnauthorizedAccessException) { return HistoryCommitStatus.Unavailable; }
            StoredHistory current = ReadFile(path);
            long currentRevision;
            if (current.Status == StoredHistoryStatus.Absent) currentRevision = 0;
            else if (current.Status == StoredHistoryStatus.Unavailable) return HistoryCommitStatus.Unavailable;
            else
            {
                // [Constraint] a current frame that is not a valid frame of this binding is never repaired or replaced.
                HistoryDecoding frame = current.Status == StoredHistoryStatus.Found ? HistoryFormat.Inspect(current.Content, binding) : null;
                if (frame == null || frame.Status != HistoryFrameStatus.Valid) return HistoryCommitStatus.Conflict;
                currentRevision = frame.Revision;
            }
            if (currentRevision != expectedRevision) return HistoryCommitStatus.Conflict;
            string temporary = path + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    stream.Write(content, 0, content.Length);
                    stream.Flush(true);
                }
            }
            catch (IOException) { TryDelete(temporary); return HistoryCommitStatus.Unavailable; }
            catch (UnauthorizedAccessException) { TryDelete(temporary); return HistoryCommitStatus.Unavailable; }
            if (MoveFileExW(temporary, path, MoveReplaceExisting | MoveWriteThrough)) return HistoryCommitStatus.Committed;
            // [Constraint] a failed rename that left the temporary file in place did not replace the record; without it
            //   the outcome is unestablished and the committer settles it by reading back.
            if (!File.Exists(temporary)) return HistoryCommitStatus.EndedUnestablished;
            TryDelete(temporary);
            return HistoryCommitStatus.Unavailable;
        }

        private static StoredHistory ReadFile(string path)
        {
            try
            {
                // [Constraint] shares Delete so a replacement can rename over a record a reader still holds open; it
                //   never shares Write, so the bytes read belong to one frame.
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 4096, FileOptions.SequentialScan))
                {
                    long length = stream.Length;
                    if (length > HistoryFormat.MaxRecordBytes) return new StoredHistory(StoredHistoryStatus.Oversize, null);
                    byte[] content = new byte[length];
                    int filled = 0;
                    while (filled < content.Length)
                    {
                        int read = stream.Read(content, filled, content.Length - filled);
                        if (read == 0) return new StoredHistory(StoredHistoryStatus.Corrupt, null);
                        filled += read;
                    }
                    return new StoredHistory(StoredHistoryStatus.Found, content);
                }
            }
            catch (FileNotFoundException) { return new StoredHistory(StoredHistoryStatus.Absent, null); }
            catch (DirectoryNotFoundException) { return new StoredHistory(StoredHistoryStatus.Absent, null); }
            catch (IOException) { return new StoredHistory(StoredHistoryStatus.Unavailable, null); }
            catch (UnauthorizedAccessException) { return new StoredHistory(StoredHistoryStatus.Unavailable, null); }
        }

        private static void TryDelete(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        // [Constraint] null unless the binding names this store's root and an execution id that is one plain path
        //   segment; a drive-relative root ("D:") is read as that volume's root, never the process's current directory.
        private string RecordPath(ExecutionBinding binding)
        {
            if (binding == null || binding.Root == null || _root == null || !string.Equals(binding.Root.Identity, _root.Identity)) return null;
            string root = _root.Identity;
            if (string.IsNullOrEmpty(root)) return null;
            if (root.Length == 2 && root[1] == ':') root += "\\";
            bool volume = root.Length >= 3 && root[1] == ':' && (root[2] == '\\' || root[2] == '/');
            bool share = root.StartsWith("\\\\", StringComparison.Ordinal);
            if (!volume && !share) return null;
            if (!PlainSegment(binding.ExecutionId)) return null;
            return Path.Combine(root, binding.ExecutionId, "history", "record");
        }

        private static bool PlainSegment(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > MaxIdLength || id == "." || id == "..") return false;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                bool plain = c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_' || c == '.';
                if (!plain) return false;
            }
            return true;
        }

        private static bool SameBinding(ExecutionBinding first, ExecutionBinding second)
        {
            if (first == null || second == null || first.Root == null || second.Root == null) return false;
            return string.Equals(first.Root.Identity, second.Root.Identity) && string.Equals(first.ExecutionId, second.ExecutionId) && string.Equals(first.ActivationId, second.ActivationId);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileExW(string existingFileName, string newFileName, int flags);
    }
}
