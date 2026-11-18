//◆ Scope: Own digest-checked payload range I/O and its actual close.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class QualifiedPayloadFiles : IQualifiedPayloadFiles
    {
        private const int MaximumNameLength = 96;
        private const int MaximumRelativeLength = 240;
        //◆ Invariant:    The range ceiling bounds returned allocation. The original cut bounds streamed verification.
        private const long MaximumRangeBytes = 64L * 1024 * 1024;

        private readonly TimeProvider time;
        //◆ Invariant:    The gate protects admission and retained handles. Native file calls run outside it.
        private readonly object gate = new object();
        //◆ Duty:
        //◆   Actor:      QualifiedPayloadFiles.
        //◆   Do:         Keep every opened handle until its release is observed, including a handle whose close threw.
        private readonly List<FileStream> retained = new List<FileStream>();
        //◆ BoundInference:
        //◆   From:       An acting range.
        //◆   Warrants:   Native custody remains owed until the range returns.
        private int acting;
        private bool closed;

        public QualifiedPayloadFiles(TimeProvider time)
        {
            this.time = time;
            if (this.time == null) throw new ArgumentNullException("time");
        }

        //◆ Precondition: Use the physical read root, the lowercased execution ID and the accepted relative path. Reject
        //◆               rooted or lexically escaping paths before opening the file.
        //◆ BoundInference:
        //◆   From:       The logical root in the binding.
        //◆   Warrants:   It records provenance. The physical read root supplies a copied payload address.
        public PayloadRead Read(StorageRoot readRoot, ExecutionBinding binding, string relativePath, ContentBinding expected,
            long offset, long maximumBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            if (readRoot == null || string.IsNullOrEmpty(readRoot.Identity) || binding == null
                || expected == null || expected.Length < 0L || string.IsNullOrEmpty(expected.Sha256)
                || offset < 0L || maximumBytes <= 0L)
                return Refused();
            if (!ContainedName(binding.ExecutionId) || !ContainedRelative(relativePath)) return Refused();
            string folder = Path.Combine(readRoot.Identity, binding.ExecutionId.ToLowerInvariant());
            string path = Path.Combine(folder, relativePath.Replace('/', '\\'));
            if (!Within(readRoot.Identity, folder) || !Within(folder, path)) return Refused();
            //◆ Precondition: The caller's cut must still be live before submitting a native open.
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None) return Ended(before);

            lock (this.gate)
            {
                //◆ Invariant:    Closing admission prevents new range starts.
                if (this.closed) return Refused();
                this.acting = this.acting + 1;
            }
            FileStream stream = null;
            PayloadRead answer = Unavailable();
            try
            {
                try
                {
                    stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, false);
                }
                //◆ BoundInference:
                //◆   From:       FileNotFound or DirectoryNotFound.
                //◆   Warrants:   The payload is absent.
                //◆ BoundInference:
                //◆   From:       Another I/O or permission failure.
                //◆   Warrants:   Access is unavailable, and no absence was established.
                catch (FileNotFoundException) { answer = Absent(); }
                catch (DirectoryNotFoundException) { answer = Absent(); }
                catch (IOException) { answer = Unavailable(); }
                catch (UnauthorizedAccessException) { answer = Unavailable(); }
                //◆ Invariant:    Keep a handle after open so retirement can find it. An admitted range remains active
                //◆               until its finally completes.
                if (stream != null)
                {
                    Retain(stream);
                    try
                    {
                        answer = Ranged(stream, expected, offset, maximumBytes, cut, cancellation);
                    }
                    catch (IOException) { answer = Unavailable(); }
                    catch (UnauthorizedAccessException) { answer = Unavailable(); }
                    //◆ BoundInference:
                    //◆   From:       Retirement closes an in-use handle.
                    //◆   Warrants:   The read reports unavailable because its bytes were not established.
                    catch (ObjectDisposedException) { answer = Unavailable(); }
                }
            }
            finally
            {
                Finish(stream);
            }
            CutEnd final = End(cut, cancellation);
            return final == CutEnd.None ? answer : Ended(final);
        }

        //◆ Duty:
        //◆   Actor:      QualifiedPayloadFiles.
        //◆   Do:         Close admission and retry retained handles outside the gate.
        //◆ BoundInference:
        //◆   From:       Retired.
        //◆   Warrants:   Every owned handle has released and no range remains active.
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (this.gate) { this.closed = true; }
            for (int i = RetainedCount() - 1; i >= 0; i--)
            {
                FileStream held = RetainedAt(i);
                if (held == null) continue;
                if (Closed(held)) Release(held);
            }
            lock (this.gate)
            {
                if (this.retained.Count == 0 && this.acting == 0)
                    return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
            }
            return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.IoFailure);
        }

        //◆ BoundInference:
        //◆   From:       Observed length differs from the accepted length.
        //◆   Warrants:   The observed length is known but no bytes are established for the accepted artifact.
        private PayloadRead Ranged(FileStream stream, ContentBinding expected, long offset, long maximumBytes,
            MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None) return Ended(before);
            long length = stream.Length;
            if (length != expected.Length) return ChangedLength(length);
            if (offset > length) return Refused();
            long available = length - offset;
            long wanted = maximumBytes < available ? maximumBytes : available;
            if (wanted > MaximumRangeBytes) return Refused();
            //◆ Invariant:    A partial transfer still verifies the accepted whole digest on the same open handle.
            before = End(cut, cancellation);
            if (before != CutEnd.None) return Ended(before);
            byte[] bytes = new byte[wanted];
            string digest;
            if (offset == 0 && wanted == length)
            {
                int filled = 0;
                while (filled < bytes.Length)
                {
                    before = End(cut, cancellation);
                    if (before != CutEnd.None) return Ended(before);
                    int taken = stream.Read(bytes, filled, bytes.Length - filled);
                    if (taken <= 0) return ChangedLength(filled);
                    filled += taken;
                }
                digest = HexText.Sha256Of(bytes);
            }
            else
            {
                using (var sha = new SHA256Managed())
                {
                    byte[] block = new byte[64 * 1024];
                    long scanned = 0;
                    while (scanned < length)
                    {
                        before = End(cut, cancellation);
                        if (before != CutEnd.None) return Ended(before);
                        int taken = stream.Read(block, 0, (int)Math.Min(block.Length, length - scanned));
                        if (taken <= 0) return ChangedLength(scanned);
                        sha.TransformBlock(block, 0, taken, null, 0);
                        long first = Math.Max(scanned, offset);
                        long end = Math.Min(scanned + taken, offset + wanted);
                        if (first < end)
                            Buffer.BlockCopy(block, (int)(first - scanned), bytes, (int)(first - offset),
                                (int)(end - first));
                        scanned += taken;
                    }
                    sha.TransformFinalBlock(block, 0, 0);
                    digest = HexText.Of(sha.Hash);
                }
            }
            before = End(cut, cancellation);
            if (before != CutEnd.None) return Ended(before);
            ContentBinding actual = new ContentBinding(length, digest);
            if (!string.Equals(digest, expected.Sha256, StringComparison.OrdinalIgnoreCase))
                return new PayloadRead(PayloadReadStatus.Changed, null, actual, false);
            return new PayloadRead(PayloadReadStatus.Read, bytes, actual, true);
        }

        //◆ Duty:
        //◆   Actor:      QualifiedPayloadFiles.
        //◆   Do:         Retain a handle whose close has not returned successfully so retirement can retry it.
        private void Finish(FileStream stream)
        {
            bool released = stream == null || Closed(stream);
            lock (this.gate)
            {
                if (released && stream != null) Forget(stream);
                if (this.acting > 0) this.acting = this.acting - 1;
            }
        }

        private static bool Closed(FileStream stream)
        {
            try { stream.Dispose(); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private void Retain(FileStream stream)
        {
            if (stream == null) return;
            lock (this.gate) { this.retained.Add(stream); }
        }
        private void Release(FileStream stream)
        {
            lock (this.gate) { Forget(stream); }
        }
        private void Forget(FileStream stream)
        {
            for (int i = this.retained.Count - 1; i >= 0; i--)
                if (object.ReferenceEquals(this.retained[i], stream)) this.retained.RemoveAt(i);
        }
        private int RetainedCount()
        {
            lock (this.gate) { return this.retained.Count; }
        }
        private FileStream RetainedAt(int index)
        {
            lock (this.gate) { return index >= 0 && index < this.retained.Count ? this.retained[index] : null; }
        }

        private static PayloadRead Refused()
        {
            return new PayloadRead(PayloadReadStatus.Refused, null, null, null);
        }
        private static PayloadRead Absent()
        {
            return new PayloadRead(PayloadReadStatus.Absent, null, null, null);
        }
        private static PayloadRead Unavailable()
        {
            return new PayloadRead(PayloadReadStatus.Unavailable, null, null, null);
        }
        //◆ BoundInference:
        //◆   From:       A changed length.
        //◆   Warrants:   Actual carries the observed length. The whole digest remains unknown.
        private static PayloadRead ChangedLength(long length)
        {
            return new PayloadRead(PayloadReadStatus.Changed, null, new ContentBinding(length, null), null);
        }
        private static PayloadRead Ended(CutEnd end)
        {
            return new PayloadRead(end == CutEnd.Withdrawn ? PayloadReadStatus.Cancelled : PayloadReadStatus.Expired,
                null, null, null);
        }

        //◆ Precondition: This mechanism accepts only ASCII letters, digits, hyphen and underscore in the folder
        //◆               component.
        private static bool ContainedName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > MaximumNameLength) return false;
            for (int i = 0; i < name.Length; i++)
            {
                char unit = name[i];
                bool ordinary = (unit >= '0' && unit <= '9') || (unit >= 'a' && unit <= 'z')
                    || (unit >= 'A' && unit <= 'Z') || unit == '-' || unit == '_';
                if (!ordinary) return false;
            }
            return true;
        }

        //◆ Precondition: Use ordinary relative path segments made of ASCII letters, digits, hyphen, underscore or dot.
        //◆               Empty or all-dot segments, rooted paths and trailing separators are refused.
        private static bool ContainedRelative(string relative)
        {
            if (string.IsNullOrEmpty(relative) || relative.Length > MaximumRelativeLength) return false;
            if (Path.IsPathRooted(relative)) return false;
            int segment = 0;
            bool dotsOnly = true;
            for (int i = 0; i < relative.Length; i++)
            {
                char unit = relative[i];
                if (unit == '/' || unit == '\\')
                {
                    if (segment == 0 || dotsOnly) return false;
                    segment = 0;
                    dotsOnly = true;
                    continue;
                }
                bool ordinary = (unit >= '0' && unit <= '9') || (unit >= 'a' && unit <= 'z')
                    || (unit >= 'A' && unit <= 'Z') || unit == '-' || unit == '_' || unit == '.';
                if (!ordinary) return false;
                if (unit != '.') dotsOnly = false;
                segment++;
            }
            return segment != 0 && !dotsOnly;
        }

        //◆ BoundInference:
        //◆   From:       The normalized path prefix check.
        //◆   Warrants:   It establishes lexical containment only.
        //◆   LeavesOpen: Whether the path exists or contains a redirect.
        private static bool Within(string container, string candidate)
        {
            if (string.IsNullOrEmpty(container) || string.IsNullOrEmpty(candidate)
                || !Path.IsPathRooted(container) || !Path.IsPathRooted(candidate))
                return false;
            try
            {
                string enclosing = Path.GetFullPath(container).TrimEnd('\\', '/') + "\\";
                string full = Path.GetFullPath(candidate);
                return full.Length > enclosing.Length
                    && full.StartsWith(enclosing, StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (PathTooLongException) { return false; }
            catch (System.Security.SecurityException) { return false; }
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(this.time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }
    }
}
