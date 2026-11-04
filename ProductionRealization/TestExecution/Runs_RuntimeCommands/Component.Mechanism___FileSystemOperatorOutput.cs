//◆ Publish complete operator bytes without replacement and retain scratch until native cleanup.
//◆ Best-known arts: resource ownership; no-replace publication.
//◇ Minimal sufficiency: one admitted file write and its tail replace ad hoc output copying.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal sealed class FileSystemOperatorOutput : IOperatorOutputFile
    {
        //◇ Windows refuses CreateNew onto an existing name with these two system error codes; they are the
        //◇ only ones that establish a competing destination rather than an indeterminate failure.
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

        //◆ The caller's directory must admit the destination and its same-directory create-new scratch name.
        private OutputWriteStatus CreateCore(string directory, string fileName, long length, int bufferBytes,
            Func<byte[], int, int> fill, MonotonicCut cut, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(fileName)) return OutputWriteStatus.Invalid;
            if (!FullyQualified(directory)) return OutputWriteStatus.Invalid;
            string path;
            try { path = Path.Combine(directory, fileName); }
            catch (ArgumentException) { return OutputWriteStatus.Invalid; }
            //◆ fileName is never allowed to escape directory (a rooted override or a ".." segment);
            //◆ this is the one containment check, before any native call.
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

        //◆ Path.IsPathRooted("C:foo") is true but names a path relative to drive C's current directory,
        //◆ not that drive's actual root; a bare "\foo" is rooted but relative to the current drive. Only an
        //◆ exact "X:\" (or "X:/") drive root or a "\\server\share" UNC root counts as fully qualified.
        private static bool FullyQualified(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (path.Length >= 2 && char.IsLetter(path[0]) && path[1] == ':')
                return path.Length >= 3 && (path[2] == '\\' || path[2] == '/');
            if (!(path.Length >= 2 && IsSeparator(path[0]) && IsSeparator(path[1]))) return false;
            //◆ A UNC root needs an actual nonempty server AND an actual nonempty share; two leading
            //◆ separators alone (or a server with no share) is not yet that root.
            int serverEnd = 2;
            while (serverEnd < path.Length && !IsSeparator(path[serverEnd])) serverEnd++;
            if (serverEnd == 2 || serverEnd >= path.Length) return false;
            int shareEnd = serverEnd + 1;
            while (shareEnd < path.Length && !IsSeparator(path[shareEnd])) shareEnd++;
            return shareEnd > serverEnd + 1;
        }
        private static bool IsSeparator(char c) { return c == '\\' || c == '/'; }

        //◇ The resolved candidate lies strictly inside the resolved container; an unresolvable path is not
        //◇ contained. Mirrors the existing QualifiedPayloadFiles.Within idiom for the same check.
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

        //◇ One ordinary bounded step, not a stored buffer or reused allocation across calls.
        private const int CopyStepBytes = 64 * 1024;

        private OutputWriteStatus Create(string path, long remaining, int bufferBytes, Func<byte[], int, int> fill,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (File.Exists(path)) return OutputWriteStatus.AlreadyExists;
            if (Directory.Exists(path)) return OutputWriteStatus.Unavailable;

            Scratch owned;
            try
            {
                string directory = Path.GetDirectoryName(Path.GetFullPath(path));
                //◇ The private name preserves scratch identity after close against accidental collisions.
                string leaf = "." + Guid.NewGuid().ToString("N").Substring(0, 16) + ".mega-partial";
                owned = new Scratch(Path.Combine(directory, leaf));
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
                    CutEnd duringWrite = End(cut, cancellation);
                    if (duringWrite != CutEnd.None)
                    {
                        RemoveScratch(owned);
                        return Ended(duringWrite);
                    }
                    int want = (int)Math.Min(remaining, step.Length);
                    int got = fill(step, want);
                    if (got <= 0)
                    {
                        RemoveScratch(owned);
                        return OutputWriteStatus.Unavailable;
                    }
                    owned.Stream.Write(step, 0, got);
                    remaining -= got;
                }
                owned.Stream.Flush(true);
            }
            catch (IOException) { RemoveScratch(owned); return OutputWriteStatus.Unavailable; }
            catch (UnauthorizedAccessException) { RemoveScratch(owned); return OutputWriteStatus.Unavailable; }

            if (!CloseScratch(owned)) return OutputWriteStatus.Unavailable;
            return PublishScratch(owned, path, cut, cancellation);
        }

        //◆ Admit the move before retirement closes admission. An admitted move remains owned until it returns.
        private OutputWriteStatus PublishScratch(Scratch owned, string path, MonotonicCut cut,
            CancellationToken cancellation)
        {
            CutEnd beforeMove = End(cut, cancellation);
            bool admitted;
            lock (_gate) { admitted = !_closed; }
            if (beforeMove != CutEnd.None || !admitted)
            {
                RemoveScratch(owned);
                return beforeMove == CutEnd.None ? OutputWriteStatus.Unavailable : Ended(beforeMove);
            }

            try { File.Move(owned.Path, path); }
            catch (PathTooLongException) { RemoveScratch(owned); return OutputWriteStatus.Invalid; }
            catch (IOException fault)
            {
                RemoveScratch(owned);
                int code = fault.HResult & 0xFFFF;
                return (code == ErrorFileExists || code == ErrorAlreadyExists) && !Directory.Exists(path)
                    ? OutputWriteStatus.AlreadyExists : OutputWriteStatus.Unavailable;
            }
            catch (UnauthorizedAccessException) { RemoveScratch(owned); return OutputWriteStatus.Unavailable; }
            catch (ArgumentException) { RemoveScratch(owned); return OutputWriteStatus.Invalid; }
            catch (NotSupportedException) { RemoveScratch(owned); return OutputWriteStatus.Invalid; }

            lock (_gate) { _retained.Remove(owned); }
            //◆ A confirmed publication stays complete even if the final observation was late.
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

        //◇ This is the private create-new name, never the operator's destination.
        private void RemoveScratch(Scratch owned)
        {
            if (!CloseScratch(owned)) return;
            try { File.Delete(owned.Path); }
            catch (DirectoryNotFoundException) { }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            lock (_gate) { _retained.Remove(owned); }
        }

        //◆ A failed scratch close or delete remains owned. Active operations drain their own native calls first.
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
