//◆ Own digest-checked payload range I/O and its actual close.
//◆ Best-known arts: bounded streaming; exact content binding; resource ownership.
//◇ Minimal sufficiency: one streamed digest verifies each range without a second index or requalification.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class QualifiedPayloadFiles : IQualifiedPayloadFiles
    {
        //◆ The bounds of the established ASCII execution identity and of one ordinary relative payload location.
        private const int MaximumNameLength = 96;
        private const int MaximumRelativeLength = 240;
        //◆ One range's own transfer ceiling, so a caller's Int64 bound can never ask for an array this process
        //◆ could not hold. This bounds returned bytes; the original cut bounds the streamed verification work.
        private const long MaximumRangeBytes = 64L * 1024 * 1024;

        private readonly TimeProvider time;
        //◆ The whole critical section is this flag, this counter and the retained handle list: no native call and
        //◆ no allocation happens inside it, so one payload's I/O never gates another range or an unrelated read.
        private readonly object gate = new object();
        //◆ Every handle this owner has opened and not yet seen actually released, including one whose own close
        //◆ threw. Never dropped: losing a handle is the one failure this retained set exists to prevent, and the
        //◆ set is bounded by the reads the admitting caller allows at once.
        private readonly List<FileStream> retained = new List<FileStream>();
        //◆ Nonzero while a range of this owner is submitted and has not returned, so retirement reports owed
        //◆ custody rather than treating its own stop request as ended work.
        private int acting;
        private bool closed;

        public QualifiedPayloadFiles(TimeProvider time)
        {
            this.time = time;
            if (this.time == null) throw new ArgumentNullException("time");
        }

        //◆ Address a payload whose binding the Record source already decoded and validated, by the one existing
        //◆ convention retained payloads use: physical read root, lowercase execution identity, accepted relative
        //◆ path. The physical root is the supplied one and never the binding's own logical root, so a copied
        //◆ source reads its own bytes. No Record stream name is known or formed here.
        //◆ Containment is decided on resolved full paths before any I/O: a rooted or escaping relative path, or a
        //◆ folder that does not resolve inside the supplied root, is refused without opening anything.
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
            //◆ The caller's own cut is read before anything is allocated or submitted, so a spent cut opens no
            //◆ file at all rather than being discovered after the native work began.
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None) return Ended(before);

            lock (this.gate)
            {
                //◆ No new range starts once retirement closed this owner: a later open would hide custody that
                //◆ retirement has already promised to join.
                if (this.closed) return Refused();
                this.acting = this.acting + 1;
            }
            FileStream stream = null;
            try
            {
                try
                {
                    stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, false);
                }
                //◆ A path that names nothing is an absence of that payload. Any other I/O or permission failure
                //◆ is a loss of access, never reported as an absent or empty artifact.
                catch (FileNotFoundException) { return Absent(); }
                catch (DirectoryNotFoundException) { return Absent(); }
                catch (IOException) { return Unavailable(); }
                catch (UnauthorizedAccessException) { return Unavailable(); }
                //◆ Retained from the instant the handle exists, so a retirement racing this open joins this exact
                //◆ handle instead of missing it.
                Retain(stream);
                try
                {
                    return Ranged(stream, expected, offset, maximumBytes, cut, cancellation);
                }
                catch (IOException) { return Unavailable(); }
                catch (UnauthorizedAccessException) { return Unavailable(); }
                //◆ A retirement that closed this handle mid-range ends the read as a loss of access, which is the
                //◆ truth: the bytes were not established and no absence was observed.
                catch (ObjectDisposedException) { return Unavailable(); }
            }
            finally
            {
                Finish(stream);
            }
        }

        //◆ Retirement closes this owner first, so no further range starts, then asks every retained handle again
        //◆ outside the critical section. Retired requires that every handle actually released and that no range is
        //◆ still acting; anything short of that is Owed with the handles still held, so a stop request is never
        //◆ reported as ended custody. Only this owner's own current handles are joined, and the gate is never held
        //◆ across a close, so no unrelated read or execution is serialized behind this.
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (this.gate) { this.closed = true; }
            //◆ Backwards, so releasing a drained handle cannot skip one still to be asked.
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

        //◆ One bounded range of an already opened payload. The accepted length is part of the artifact's identity,
        //◆ so a file of another length yields no byte of it; the observed length still travels as the real
        //◆ knowledge it is.
        private PayloadRead Ranged(FileStream stream, ContentBinding expected, long offset, long maximumBytes,
            MonotonicCut cut, CancellationToken cancellation)
        {
            long length = stream.Length;
            if (length != expected.Length) return ChangedLength(length);
            if (offset > length) return Refused();
            long available = length - offset;
            long wanted = maximumBytes < available ? maximumBytes : available;
            if (wanted > MaximumRangeBytes) return Refused();
            //◆ A partial transfer still requires the accepted whole digest, on this same open handle.
            CutEnd before = End(cut, cancellation);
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
                digest = Sha256Hex(bytes);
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
                    digest = Hex(sha.Hash);
                }
            }
            before = End(cut, cancellation);
            if (before != CutEnd.None) return Ended(before);
            ContentBinding actual = new ContentBinding(length, digest);
            if (!string.Equals(digest, expected.Sha256, StringComparison.OrdinalIgnoreCase))
                return new PayloadRead(PayloadReadStatus.Changed, null, actual, false);
            return new PayloadRead(PayloadReadStatus.Read, bytes, actual, true);
        }

        //◆ One owned ending for every exit of a range read: the handle is released only when its own close
        //◆ actually returned, and one whose close threw stays retained for retirement to join again.
        private void Finish(FileStream stream)
        {
            bool released = stream == null || Closed(stream);
            lock (this.gate)
            {
                if (released && stream != null) Forget(stream);
                if (this.acting > 0) this.acting = this.acting - 1;
            }
        }

        //◆ Whether this exact handle's own close actually returned. A close that threw leaves the handle held.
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
        //◆ Called under the gate only; released on the one observed fact that ends the custody of that handle.
        private void Forget(FileStream stream)
        {
            for (int i = this.retained.Count - 1; i >= 0; i--)
                if (object.ReferenceEquals(this.retained[i], stream)) this.retained.RemoveAt(i);
        }
        //◆ Handed out one at a time so every close runs outside the critical section and no collection of handles
        //◆ ever leaves this owner.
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
        //◆ What was observed of the file travels even when its content is refused: the length is real knowledge
        //◆ and the digest stays null, because no whole file was hashed to establish one.
        private static PayloadRead ChangedLength(long length)
        {
            return new PayloadRead(PayloadReadStatus.Changed, null, new ContentBinding(length, null), null);
        }
        private static PayloadRead Ended(CutEnd end)
        {
            return new PayloadRead(end == CutEnd.Withdrawn ? PayloadReadStatus.Cancelled : PayloadReadStatus.Expired,
                null, null, null);
        }

        //◆ The established ASCII execution identity: letters, digits, '-' or '_' only, so no separator, device or
        //◆ relative segment can enter the folder name.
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

        //◆ A relative location of one ordinary file beneath the execution folder: forward or backward separators
        //◆ between nonempty segments of letters, digits, '-', '_' or '.', no segment being '.' or '..', and no
        //◆ root, drive or trailing separator. The producing unit owns the names themselves.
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

        //◆ The resolved candidate lies strictly inside the resolved container; an unresolvable path is not
        //◆ contained. This is the containment check, never a claim that the candidate exists.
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

        private static string Sha256Hex(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed())
            {
                hash = sha.ComputeHash(bytes);
            }
            return Hex(hash);
        }

        private static string Hex(byte[] hash)
        {
            const string Digits = "0123456789abcdef";
            char[] hex = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                hex[2 * i] = Digits[hash[i] >> 4];
                hex[2 * i + 1] = Digits[hash[i] & 0xF];
            }
            return new string(hex);
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(this.time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }
    }
}
