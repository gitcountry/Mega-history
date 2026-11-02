//◆ Own create-new operator files, complete-byte flush and native close.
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
        //◆ Every handle this owner opened and has not yet seen actually released, including one whose own
        //◆ close threw; Retire keeps asking until each one actually closes.
        private readonly List<FileStream> _retained = new List<FileStream>();
        private int _acting;
        private bool _closed;

        public FileSystemOperatorOutput(TimeProvider time)
        {
            if (time == null) throw new ArgumentNullException("time");
            _time = time;
        }

        //◆ CreateNew never adopts or replaces an existing name and never creates a missing parent directory;
        //◆ Written requires the write, durable flush and native close to all actually complete.
        public OutputWriteStatus CreateNew(string directory, string fileName, ImmutableArray<byte> bytes,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(fileName) || bytes.IsDefault)
                return OutputWriteStatus.Invalid;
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
            try { return Create(path, bytes, cut, cancellation); }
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

        private OutputWriteStatus Create(string path, ImmutableArray<byte> bytes, MonotonicCut cut, CancellationToken cancellation)
        {
            FileStream writing;
            try { writing = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read); }
            catch (PathTooLongException) { return OutputWriteStatus.Invalid; }
            catch (DirectoryNotFoundException) { return OutputWriteStatus.Unavailable; }
            catch (IOException competing)
            {
                int code = competing.HResult & 0xFFFF;
                return code == ErrorFileExists || code == ErrorAlreadyExists
                    ? OutputWriteStatus.AlreadyExists : OutputWriteStatus.Unavailable;
            }
            catch (UnauthorizedAccessException) { return OutputWriteStatus.Unavailable; }
            catch (ArgumentException) { return OutputWriteStatus.Invalid; }
            Retain(writing);
            byte[] step = new byte[CopyStepBytes];
            try
            {
                int offset = 0;
                while (offset < bytes.Length)
                {
                    //◆ Each chunk is its own admitted native write against the original cut, not one
                    //◆ check before the whole transfer.
                    CutEnd duringWrite = End(cut, cancellation);
                    if (duringWrite != CutEnd.None) { CleanupFailed(writing, path); return Ended(duringWrite); }
                    int take = bytes.Length - offset < step.Length ? bytes.Length - offset : step.Length;
                    for (int i = 0; i < take; i++) step[i] = bytes[offset + i];
                    writing.Write(step, 0, take);
                    offset = offset + take;
                }
                writing.Flush(true);
            }
            catch (IOException) { CleanupFailed(writing, path); return OutputWriteStatus.Unavailable; }
            catch (UnauthorizedAccessException) { CleanupFailed(writing, path); return OutputWriteStatus.Unavailable; }
            if (!Closed(writing)) return OutputWriteStatus.Unavailable;
            Forget(writing);
            //◆ The original cut is read once more after the native close actually returns; a durable,
            //◆ fully written and closed file is never deleted merely because this final check reports
            //◆ Expired/Cancelled, since the bytes it already holds are a genuinely completed fact.
            CutEnd afterWrite = End(cut, cancellation);
            if (afterWrite != CutEnd.None) return Ended(afterWrite);
            return OutputWriteStatus.Written;
        }

        //◇ Only a confirmed-closed handle is safe to delete; one whose close failed stays retained for Retire
        //◇ instead, so a still-open handle is never targeted by a delete.
        private void CleanupFailed(FileStream writing, string path)
        {
            if (!Closed(writing)) return;
            Forget(writing);
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        //◆ Retirement closes this owner first, so no further write starts, then asks every retained handle
        //◆ again. Retired requires every handle to have actually released and no write still acting.
        public OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) { _closed = true; }
            for (int i = RetainedCount() - 1; i >= 0; i--)
            {
                FileStream held = RetainedAt(i);
                if (held == null) continue;
                if (Closed(held)) Release(held);
            }
            lock (_gate)
            {
                if (_retained.Count == 0 && _acting == 0) return OutputRetirement.Retired;
            }
            return OutputRetirement.Owed;
        }

        private static bool Closed(FileStream stream)
        {
            try { stream.Dispose(); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private void Retain(FileStream stream) { lock (_gate) { _retained.Add(stream); } }
        private void Release(FileStream stream) { lock (_gate) { Forget(stream); } }
        private void Forget(FileStream stream)
        {
            for (int i = _retained.Count - 1; i >= 0; i--)
                if (object.ReferenceEquals(_retained[i], stream)) _retained.RemoveAt(i);
        }
        private int RetainedCount() { lock (_gate) { return _retained.Count; } }
        private FileStream RetainedAt(int index)
        {
            lock (_gate) { return index >= 0 && index < _retained.Count ? _retained[index] : null; }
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
