//◆ Scope: Publishes complete operator output without replacement and retains scratch through native cleanup.
//◆ Best-known arts: resource ownership; no-replace publication.
//◇ Minimal sufficiency: one admitted file write and its tail replace ad hoc output copying.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal sealed class FileSystemOperatorOutput : IOperatorOutputFile
    {
        //◆ BoundInference:
        //◆   From:       These two Windows CreateNew error codes.
        //◆   Warrants:   The destination already exists. Other write failures leave destination existence
        //◆               unestablished.
        private const int ErrorFileExists = 80;
        private const int ErrorAlreadyExists = 183;

        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private readonly List<Scratch> _retained = new List<Scratch>();
        private int _acting;
        private bool _closed;

        public FileSystemOperatorOutput(TimeProvider time)
        {
            if (time == null) throw new ArgumentNullException("time");
            _time = time;
        }

        public OutputWriteStatus CreateNew(string directory, string fileName, ImmutableArray<byte> bytes,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (bytes.IsDefault) return OutputWriteStatus.Invalid;
            int offset = 0;
            return CreateCore(directory, fileName, bytes.Length, CopyStepBytes, (buffer, count) =>
            {
                for (int i = 0; i < count; i++) buffer[i] = bytes[offset + i];
                offset += count;
                return count;
            }, cut, cancellation);
        }

        public OutputWriteStatus CreateNew(string directory, string fileName, FileStream source, long length,
            int bufferBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            if (source == null || length < 0 || bufferBytes <= 0) return OutputWriteStatus.Invalid;
            return CreateCore(directory, fileName, length, bufferBytes, (buffer, count) => source.Read(buffer, 0, count),
                cut, cancellation);
        }

        //◆ Precondition: The caller's directory must admit the destination and its same-directory create-new scratch.
        private OutputWriteStatus CreateCore(string directory, string fileName, long length, int bufferBytes,
            Func<byte[], int, int> fill, MonotonicCut cut, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(fileName)) return OutputWriteStatus.Invalid;
            if (!FullyQualified(directory)) return OutputWriteStatus.Invalid;
            string path;
            try { path = Path.Combine(directory, fileName); }
            catch (ArgumentException) { return OutputWriteStatus.Invalid; }
            //◆ Invariant:    Check containment before any native call. Refuse a file name that escapes the directory.
            if (!Within(directory, path)) return OutputWriteStatus.Invalid;
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None) return Ended(before);
            lock (_gate)
            {
                if (_closed) return OutputWriteStatus.Unavailable;
                _acting = _acting + 1;
            }
            try { return Create(path, length, bufferBytes, fill, cut, cancellation); }
            finally { lock (_gate) { if (_acting > 0) _acting = _acting - 1; } }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Require a drive-rooted path or a UNC server/share root.
        //◇   Because:    A path can be rooted while still relative to a drive's current directory.
        private static bool FullyQualified(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (path.Length >= 2 && char.IsLetter(path[0]) && path[1] == ':')
                return path.Length >= 3 && (path[2] == '\\' || path[2] == '/');
            if (!(path.Length >= 2 && IsSeparator(path[0]) && IsSeparator(path[1]))) return false;
            //◆ Precondition: A UNC root names a nonempty server and share.
            int serverEnd = 2;
            while (serverEnd < path.Length && !IsSeparator(path[serverEnd])) serverEnd++;
            if (serverEnd == 2 || serverEnd >= path.Length) return false;
            int shareEnd = serverEnd + 1;
            while (shareEnd < path.Length && !IsSeparator(path[shareEnd])) shareEnd++;
            return shareEnd > serverEnd + 1;
        }
        private static bool IsSeparator(char c) { return c == '\\' || c == '/'; }

        //◆ Invariant:    An unresolvable candidate fails containment. A resolved candidate must lie strictly inside the
        //◆               resolved container.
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

        private const int CopyStepBytes = 64 * 1024;

        //◆ Invariant:    Admit every probe, scratch open, borrowed read, scratch write and durable flush separately
        //◆               against the caller's original cut, since an earlier submission or the caller's own gate may
        //◆               spend it. Scratch cleanup still runs afterwards and no destination name is taken.
        private OutputWriteStatus Create(string path, long remaining, int bufferBytes, Func<byte[], int, int> fill,
            MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd beforeFileProbe = End(cut, cancellation);
            if (beforeFileProbe != CutEnd.None) return Ended(beforeFileProbe);
            if (File.Exists(path)) return OutputWriteStatus.AlreadyExists;
            CutEnd beforeDirectoryProbe = End(cut, cancellation);
            if (beforeDirectoryProbe != CutEnd.None) return Ended(beforeDirectoryProbe);
            if (Directory.Exists(path)) return OutputWriteStatus.Unavailable;

            Scratch owned;
            try
            {
                string directory = Path.GetDirectoryName(Path.GetFullPath(path));
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use a private create-new scratch name.
                //◇   Because:    It preserves the scratch identity after close.
                string leaf = "." + Guid.NewGuid().ToString("N").Substring(0, 16) + ".mega-partial";
                owned = new Scratch(Path.Combine(directory, leaf));
                CutEnd beforeOpen = End(cut, cancellation);
                if (beforeOpen != CutEnd.None) return Ended(beforeOpen);
                owned.Stream = new FileStream(owned.Path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            }
            catch (PathTooLongException) { return OutputWriteStatus.Invalid; }
            catch (IOException) { return OutputWriteStatus.Unavailable; }
            catch (UnauthorizedAccessException) { return OutputWriteStatus.Unavailable; }
            catch (ArgumentException) { return OutputWriteStatus.Invalid; }
            catch (NotSupportedException) { return OutputWriteStatus.Invalid; }
            lock (_gate) { _retained.Add(owned); }

            byte[] step = new byte[bufferBytes];
            try
            {
                while (remaining > 0)
                {
                    CutEnd beforeFill = End(cut, cancellation);
                    if (beforeFill != CutEnd.None)
                    {
                        RemoveScratch(owned);
                        return Ended(beforeFill);
                    }
                    int want = (int)Math.Min(remaining, step.Length);
                    int got = fill(step, want);
                    if (got <= 0)
                    {
                        RemoveScratch(owned);
                        return OutputWriteStatus.Unavailable;
                    }
                    CutEnd beforeWrite = End(cut, cancellation);
                    if (beforeWrite != CutEnd.None)
                    {
                        RemoveScratch(owned);
                        return Ended(beforeWrite);
                    }
                    owned.Stream.Write(step, 0, got);
                    remaining -= got;
                }
                CutEnd beforeFlush = End(cut, cancellation);
                if (beforeFlush != CutEnd.None)
                {
                    RemoveScratch(owned);
                    return Ended(beforeFlush);
                }
                owned.Stream.Flush(true);
            }
            catch (IOException) { RemoveScratch(owned); return OutputWriteStatus.Unavailable; }
            catch (UnauthorizedAccessException) { RemoveScratch(owned); return OutputWriteStatus.Unavailable; }

            if (!CloseScratch(owned)) return OutputWriteStatus.Unavailable;
            return PublishScratch(owned, path, cut, cancellation);
        }

        //◆ Invariant:    Observe retirement's closed admission, then readmit against the original cut immediately
        //◆               before the move, and retain the admitted operation until it returns. An elapsed or withdrawn
        //◆               cut outranks the closed-admission answer.
        private OutputWriteStatus PublishScratch(Scratch owned, string path, MonotonicCut cut,
            CancellationToken cancellation)
        {
            bool admitted;
            lock (_gate) { admitted = !_closed; }
            CutEnd beforeMove = End(cut, cancellation);
            if (beforeMove != CutEnd.None || !admitted)
            {
                RemoveScratch(owned);
                return beforeMove == CutEnd.None ? OutputWriteStatus.Unavailable : Ended(beforeMove);
            }

            try { File.Move(owned.Path, path); }
            catch (PathTooLongException) { RemoveScratch(owned); return OutputWriteStatus.Invalid; }
            //◆ Duty:
            //◆   When:       Only the two collision codes leave the destination name in question.
            //◆   Actor:      Destination owner.
            //◆   Do:         Retire this attempt's scratch first, then readmit before the fresh collision probe. With
            //◆               no admitted probe, answer from the cut and claim neither the destination nor its type.
            catch (IOException fault)
            {
                RemoveScratch(owned);
                int code = fault.HResult & 0xFFFF;
                if (code != ErrorFileExists && code != ErrorAlreadyExists) return OutputWriteStatus.Unavailable;
                CutEnd beforeCollisionProbe = End(cut, cancellation);
                if (beforeCollisionProbe != CutEnd.None) return Ended(beforeCollisionProbe);
                return !Directory.Exists(path) ? OutputWriteStatus.AlreadyExists : OutputWriteStatus.Unavailable;
            }
            catch (UnauthorizedAccessException) { RemoveScratch(owned); return OutputWriteStatus.Unavailable; }
            catch (ArgumentException) { RemoveScratch(owned); return OutputWriteStatus.Invalid; }
            catch (NotSupportedException) { RemoveScratch(owned); return OutputWriteStatus.Invalid; }

            lock (_gate) { _retained.Remove(owned); }
            //◆ Invariant:    Preserve a complete publication observed after the cut.
            CutEnd afterMove = End(cut, cancellation);
            return afterMove == CutEnd.None ? OutputWriteStatus.Written : Ended(afterMove);
        }

        private static bool CloseScratch(Scratch owned)
        {
            if (owned.Stream == null) return true;
            try { owned.Stream.Dispose(); }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            owned.Stream = null;
            return true;
        }

            //◆ Invariant:    Delete only this attempt's private scratch name.
        private void RemoveScratch(Scratch owned)
        {
            if (!CloseScratch(owned)) return;
            try { File.Delete(owned.Path); }
            catch (DirectoryNotFoundException) { }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            lock (_gate) { _retained.Remove(owned); }
        }

        //◆ Invariant:    Failed scratch close or delete remains owned. Active operations drain their own native calls
        //◆               first.
        public OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _closed = true;
                if (_acting != 0) return OutputRetirement.Owed;
                if (_retained.Count == 0) return OutputRetirement.Retired;
                _acting = 1;
            }
            try
            {
                for (int i = _retained.Count - 1; i >= 0; i--)
                    RemoveScratch(_retained[i]);
                return _retained.Count == 0 ? OutputRetirement.Retired : OutputRetirement.Owed;
            }
            finally { lock (_gate) { _acting = 0; } }
        }

        private sealed class Scratch
        {
            public readonly string Path;
            public FileStream Stream;

            public Scratch(string path) { Path = path; }
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }
        private static OutputWriteStatus Ended(CutEnd end)
        {
            return end == CutEnd.Withdrawn ? OutputWriteStatus.Cancelled : OutputWriteStatus.Expired;
        }
    }
}
