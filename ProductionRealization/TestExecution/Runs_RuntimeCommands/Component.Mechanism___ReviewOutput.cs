//◆ Own direct plain/JSON rendering, bounded stage growth, readback verification and stdout.
//◆ Best-known arts: bounded streaming; verified publication; exact encoding.
//◇ Minimal sufficiency: direct view writes need no full strings, Measure twins or secondary DTO graph.
using System;
using System.Threading;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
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
    internal sealed class ReviewOutput : IReviewOutput
    {
        //◆ JSON output is ASCII-safe by construction (FORMAT-JSON-V2.md), so UTF8 encoding of the text this
        //◆ owner builds never differs from its ASCII bytes; this is the one native transfer encoding.
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false, true);
        //◇ Windows refuses CreateNew onto an existing name with these two system error codes; they are the
        //◇ only ones that establish a competing destination rather than an indeterminate failure.
        private const int ErrorFileExists = 80;
        private const int ErrorAlreadyExists = 183;

        private readonly string _stageRoot;
        private readonly int _bufferBytes;
        private readonly long _maximumOutputBytes;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private readonly List<FileStream> _retained = new List<FileStream>();

        private FileStream _stage;
        private string _stagePath;
        private OutputFormat _format;
        private MonotonicCut _cut;
        private CancellationToken _cancellation;
        private bool _began;
        private bool _attempted;
        private bool _capExceeded;
        private bool _writeFailed;
        private CutEnd _endedDuringRender;
        private long _written;
        private bool _completed;
        private bool _publishAttempted;
        private bool _publishFileAttempted;
        //◆ The one established fact a repeated Complete returns unchanged: elapsed time or cancellation since
        //◆ the first success never un-verifies already-confirmed bytes (CONVENTIONS Admission: a completed
        //◆ durable fact stays distinct from the public answer).
        private long _completedLength;
        private string _completedDigest;
        //◆ Fed from exactly the bytes Emit actually wrote, so Complete compares what was rendered against a
        //◆ bounded readback of the same single handle, never a second render or a whole-document array.
        private SHA256Managed _writeHash;

        public ReviewOutput(string stageRoot, int bufferBytes, long maximumOutputBytes, TimeProvider time)
        {
            if (string.IsNullOrEmpty(stageRoot)) throw new ArgumentException("stageRoot is required", "stageRoot");
            if (bufferBytes <= 0) throw new ArgumentOutOfRangeException("bufferBytes");
            if (maximumOutputBytes <= 0) throw new ArgumentOutOfRangeException("maximumOutputBytes");
            if (time == null) throw new ArgumentNullException("time");
            _stageRoot = stageRoot;
            _bufferBytes = bufferBytes;
            _maximumOutputBytes = maximumOutputBytes;
            _time = time;
            _endedDuringRender = CutEnd.None;
        }

        public bool OutputAttempted { get { return _attempted; } }

        //◆ One owned stage per instance: a fresh unexposed name under stageRoot, never the view text, so no
        //◆ caller-chosen view string ever reaches a path. The one handle this opens is read/write and stays
        //◆ open through Complete's readback and Publish's stdout stream; neither closes it and reopens a path.
        public OutputStageStatus Begin(string view, OutputFormat format, MonotonicCut cut, CancellationToken cancellation)
        {
            if (_began || string.IsNullOrEmpty(view)) return OutputStageStatus.Refused;
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None) return before == CutEnd.Withdrawn ? OutputStageStatus.Cancelled : OutputStageStatus.Expired;
            string path = Path.Combine(_stageRoot, "review-" + Guid.NewGuid().ToString("N") + ".stage");
            FileStream stage;
            try { stage = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, _bufferBytes, FileOptions.None); }
            catch (IOException) { return OutputStageStatus.Unavailable; }
            catch (UnauthorizedAccessException) { return OutputStageStatus.Unavailable; }
            _stage = stage;
            _stagePath = path;
            _format = format;
            _cut = cut;
            _cancellation = cancellation;
            _began = true;
            _attempted = true;
            _written = 0;
            _capExceeded = false;
            _writeFailed = false;
            _endedDuringRender = CutEnd.None;
            _completed = false;
            _publishAttempted = false;
            _publishFileAttempted = false;
            _completedLength = 0;
            _completedDigest = null;
            _writeHash = new SHA256Managed();
            return OutputStageStatus.Opened;
        }

        public void Locate(LocateRequest request, LocateAnswer answer, int exit)
        {
            if (_stage == null) return;
            if (_format == OutputFormat.Json) WriteLocateJson(request, answer, exit);
            else WriteLocateText(request, answer, exit);
        }

        public void Overview(OpenReviewRequest request, ReviewAnswer answer, int exit)
        {
            if (_stage == null) return;
            if (_format == OutputFormat.Json) WriteOverviewJson(request, answer, exit);
            else WriteOverviewText(request, answer, exit);
        }
        public void Rows(ReadReviewRequest request, ReviewSlice answer, int exit)
        {
            if (_stage == null) return;
            if (_format == OutputFormat.Json) WriteRowsJson(request, answer, exit);
            else WriteRowsText(request, answer, exit);
        }
        public void Series(ReadSeriesRequest request, SeriesAnswer answer, int exit)
        {
            if (_stage == null) return;
            if (_format == OutputFormat.Json) WriteSeriesJson(request, answer, exit);
            else WriteSeriesText(request, answer, exit);
        }
        public void Failures(ReadReviewFailureItemsRequest request, ReviewFailureItemsPage answer, int exit)
        {
            if (_stage == null) return;
            if (_format == OutputFormat.Json) WriteFailuresJson(request, answer, exit);
            else WriteFailuresText(request, answer, exit);
        }
        public void Evidence(ReviewEvidenceRequest request, ReviewEvidenceAnswer answer,
            string outputPath, OutputWriteStatus? written, int exit)
        {
            if (_stage == null) return;
            if (_format == OutputFormat.Json) WriteEvidenceJson(request, answer, outputPath, written, exit);
            else WriteEvidenceText(request, answer, outputPath, written, exit);
        }

        //◇ FinalWait's report grammar is fixed by COMMAND-LINE.md's exit table, not FORMAT-JSON-V2's view
        //◇ schema, so it renders the same fixed text whatever format was requested.
        public void FinalWait(FinalWaitRequest request, FinalWaitAnswer answer)
        {
            if (_stage == null || answer == null) return;
            Emit("exit: " + answer.Exit.ToString() + " (" + ((int)answer.Exit).ToString(CultureInfo.InvariantCulture) + ")\n");
            int count = answer.Readiness.IsDefault ? 0 : answer.Readiness.Length;
            Emit("selected: " + count.ToString(CultureInfo.InvariantCulture) + "\n");
            if (answer.Readiness.IsDefault) return;
            for (int i = 0; i < answer.Readiness.Length; i++)
            {
                Readiness readiness = answer.Readiness[i];
                string reason = readiness != null && !string.IsNullOrEmpty(readiness.Reason) ? " (" + readiness.Reason + ")" : "";
                Emit("  " + i.ToString(CultureInfo.InvariantCulture) + ": "
                    + (readiness == null ? "unknown" : readiness.Kind.ToString()) + reason);
                if (readiness != null && !readiness.Pending.IsDefaultOrEmpty)
                {
                    Emit("; pending: ");
                    for (int pending = 0; pending < readiness.Pending.Length; pending++)
                    {
                        if (pending != 0) Emit(", ");
                        Emit(readiness.Pending[pending].ToString());
                    }
                }
                Emit("\n");
            }
        }

        //◆ Complete verifies the whole stage through the one handle Begin opened: a cap or cut fault during
        //◆ rendering removes the stage instead of ever reaching readback, and a cut that elapses during the
        //◆ bounded readback itself refuses Verified even though every chunk read cleanly. A repeated call
        //◆ after a first Verified is idempotent: it returns the already-established length/digest unchanged,
        //◆ with no further native readback, since elapsed time or cancellation since that success cannot
        //◆ un-verify bytes already confirmed on disk.
        public OutputStageStatus Complete(out long length, out string digest)
        {
            length = 0;
            digest = null;
            if (_completed) { length = _completedLength; digest = _completedDigest; return OutputStageStatus.Verified; }
            if (!_began) return OutputStageStatus.Unavailable;
            if (_writeFailed) { CleanupStage(); return OutputStageStatus.Unavailable; }
            if (_capExceeded) { CleanupStage(); return OutputStageStatus.Refused; }
            if (_endedDuringRender != CutEnd.None)
            {
                CutEnd ended = _endedDuringRender;
                CleanupStage();
                return ended == CutEnd.Withdrawn ? OutputStageStatus.Cancelled : OutputStageStatus.Expired;
            }
            if (_stage == null) return OutputStageStatus.Unavailable;
            long expected = _written;
            try { _stage.Flush(true); }
            catch (IOException) { CleanupStage(); return OutputStageStatus.Unavailable; }
            //◆ The expected digest is exactly the bytes Emit actually wrote, finalized once; no second render.
            _writeHash.TransformFinalBlock(new byte[0], 0, 0);
            string expectedDigest = Hex(_writeHash.Hash);
            _writeHash.Dispose();
            _writeHash = null;
            try { _stage.Seek(0, SeekOrigin.Begin); }
            catch (IOException) { CleanupStage(); return OutputStageStatus.Unavailable; }
            byte[] buffer = new byte[_bufferBytes];
            long verified = 0;
            string readbackDigest;
            using (var readback = new SHA256Managed())
            {
                while (verified < expected)
                {
                    //◆ Each chunk of the readback is its own admitted native read, exactly as each write was.
                    CutEnd duringRead = End(_cut, _cancellation);
                    if (duringRead != CutEnd.None)
                    {
                        CleanupStage();
                        return duringRead == CutEnd.Withdrawn ? OutputStageStatus.Cancelled : OutputStageStatus.Expired;
                    }
                    int want = expected - verified < buffer.Length ? (int)(expected - verified) : buffer.Length;
                    int got;
                    try { got = _stage.Read(buffer, 0, want); }
                    catch (IOException) { CleanupStage(); return OutputStageStatus.Unavailable; }
                    if (got <= 0) { CleanupStage(); return OutputStageStatus.Unavailable; }
                    readback.TransformBlock(buffer, 0, got, null, 0);
                    verified = verified + got;
                }
                readback.TransformFinalBlock(buffer, 0, 0);
                readbackDigest = Hex(readback.Hash);
            }
            if (!string.Equals(readbackDigest, expectedDigest, StringComparison.Ordinal))
            {
                CleanupStage();
                return OutputStageStatus.Unavailable;
            }
            //◆ The public Verified status must not survive a cut that elapsed while the readback itself ran.
            CutEnd afterRead = End(_cut, _cancellation);
            if (afterRead != CutEnd.None)
            {
                CleanupStage();
                return afterRead == CutEnd.Withdrawn ? OutputStageStatus.Cancelled : OutputStageStatus.Expired;
            }
            length = verified;
            digest = expectedDigest;
            _completedLength = verified;
            _completedDigest = expectedDigest;
            _completed = true;
            return OutputStageStatus.Verified;
        }

        //◆ Publish streams the already verified stage through the same one handle Complete used, rewound to
        //◆ its start; a failed mid-stream write to stdout is reported as FailedOrPartial and never retried
        //◆ into a second document. Without a prior Verified Complete, nothing is attempted and zero bytes
        //◆ reach stdout. Publication is latched attempted before any native byte, including the first call's
        //◆ own, so a second call of any kind (after success or failure) never streams a second document.
        public OutputPublishStatus Publish()
        {
            if (!_completed || _stage == null || _publishAttempted) return OutputPublishStatus.FailedOrPartial;
            _publishAttempted = true;
            try
            {
                _stage.Seek(0, SeekOrigin.Begin);
                using (Stream standardOutput = Console.OpenStandardOutput())
                {
                    byte[] buffer = new byte[_bufferBytes];
                    long remaining = _written;
                    while (remaining > 0)
                    {
                        int want = remaining < buffer.Length ? (int)remaining : buffer.Length;
                        int got = _stage.Read(buffer, 0, want);
                        if (got <= 0) return OutputPublishStatus.FailedOrPartial;
                        standardOutput.Write(buffer, 0, got);
                        remaining = remaining - got;
                    }
                    standardOutput.Flush();
                }
                return OutputPublishStatus.Published;
            }
            catch (IOException) { return OutputPublishStatus.FailedOrPartial; }
        }

        //◆ PublishFile streams the same held verified stage, rewound, into one create-new destination file
        //◆ in bounded chunks: never stdout, never a reopened source, never a whole-document array or a
        //◆ second formatter. Written requires the destination's own flush and close to both actually
        //◆ complete and the original cut to still hold once that finishes; a durable, fully written and
        //◆ closed destination is never deleted merely because that final check reports Expired/Cancelled,
        //◆ since the bytes it already holds are a genuinely completed fact. A partial destination from a
        //◆ mid-copy failure is removed as this call's own owned cleanup. Never creates the parent directory
        //◆ or adopts/replaces an existing name. Latched attempted before any destination byte, so a second
        //◆ call never writes a second destination.
        public OutputWriteStatus PublishFile(string directory, string fileName)
        {
            if (!_completed || _stage == null || _publishFileAttempted) return OutputWriteStatus.Unavailable;
            if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(fileName)) return OutputWriteStatus.Invalid;
            if (!FullyQualified(directory)) return OutputWriteStatus.Invalid;
            string path;
            try { path = Path.Combine(directory, fileName); }
            catch (ArgumentException) { return OutputWriteStatus.Invalid; }
            //◆ fileName is never allowed to escape directory (a rooted override or a ".." segment); this
            //◆ is the one containment check, before any native call.
            if (!Within(directory, path)) return OutputWriteStatus.Invalid;
            CutEnd before = End(_cut, _cancellation);
            if (before != CutEnd.None) return before == CutEnd.Withdrawn ? OutputWriteStatus.Cancelled : OutputWriteStatus.Expired;
            _publishFileAttempted = true;
            FileStream destination;
            try { destination = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, _bufferBytes, FileOptions.None); }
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
            try
            {
                _stage.Seek(0, SeekOrigin.Begin);
                byte[] buffer = new byte[_bufferBytes];
                long remaining = _written;
                while (remaining > 0)
                {
                    CutEnd duringCopy = End(_cut, _cancellation);
                    if (duringCopy != CutEnd.None)
                    {
                        DiscardDestination(destination, path);
                        return duringCopy == CutEnd.Withdrawn ? OutputWriteStatus.Cancelled : OutputWriteStatus.Expired;
                    }
                    int want = remaining < buffer.Length ? (int)remaining : buffer.Length;
                    int got = _stage.Read(buffer, 0, want);
                    if (got <= 0) { DiscardDestination(destination, path); return OutputWriteStatus.Unavailable; }
                    destination.Write(buffer, 0, got);
                    remaining = remaining - got;
                }
                destination.Flush(true);
            }
            catch (IOException) { DiscardDestination(destination, path); return OutputWriteStatus.Unavailable; }
            catch (UnauthorizedAccessException) { DiscardDestination(destination, path); return OutputWriteStatus.Unavailable; }
            if (!Closed(destination)) return OutputWriteStatus.Unavailable;
            CutEnd afterCopy = End(_cut, _cancellation);
            if (afterCopy != CutEnd.None) return afterCopy == CutEnd.Withdrawn ? OutputWriteStatus.Cancelled : OutputWriteStatus.Expired;
            return OutputWriteStatus.Written;
        }

        //◇ Only a confirmed-closed destination is safe to delete; this never touches a path this call did
        //◇ not itself just create, and never the held stage.
        private static void DiscardDestination(FileStream destination, string path)
        {
            if (!Closed(destination)) return;
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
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
        //◇ contained. Mirrors the existing QualifiedPayloadFiles.Within/FileSystemOperatorOutput idiom.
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

        public OutputRetirement Abandon(MonotonicCut cut, CancellationToken cancellation)
        {
            CleanupStage();
            return DrainRetained();
        }

        public OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            CleanupStage();
            return DrainRetained();
        }

        //◇ Deleting the stage is only attempted once its own handle is confirmed released; one whose close
        //◇ failed stays retained instead, so a still-open handle is never targeted by a delete.
        private void CleanupStage()
        {
            FileStream stream = _stage;
            _stage = null;
            if (_writeHash != null) { _writeHash.Dispose(); _writeHash = null; }
            bool released = CloseAndTrack(stream);
            if (released) TryRemoveStagePath();
        }

        //◆ Ordinary best effort, never falsely joined: _stagePath is cleared only once File.Delete's own
        //◆ absence is confirmed, so a failed or swallowed delete keeps the owned path retained for the next
        //◆ Retire/Abandon attempt instead of a handle-only check reporting Retired while the file remains.
        private void TryRemoveStagePath()
        {
            if (_stagePath == null) return;
            try { File.Delete(_stagePath); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (!File.Exists(_stagePath)) _stagePath = null;
        }

        private OutputRetirement DrainRetained()
        {
            for (int i = RetainedCount() - 1; i >= 0; i--)
            {
                FileStream held = RetainedAt(i);
                if (held == null) continue;
                if (Closed(held)) Release(held);
            }
            bool handlesClosed;
            lock (_gate) { handlesClosed = _retained.Count == 0; }
            if (handlesClosed) TryRemoveStagePath();
            return handlesClosed && _stagePath == null ? OutputRetirement.Retired : OutputRetirement.Owed;
        }

        private bool CloseAndTrack(FileStream stream)
        {
            if (stream == null) return true;
            if (Closed(stream)) return true;
            Retain(stream);
            return false;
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

        //◆ Every native write is admitted against the original cut and the received output bound before it
        //◆ is submitted; a refused or expired stage writes no further byte.
        private void Emit(string text)
        {
            if (_stage == null || _writeFailed || _capExceeded || _endedDuringRender != CutEnd.None) return;
            CutEnd end = End(_cut, _cancellation);
            if (end != CutEnd.None) { _endedDuringRender = end; return; }
            byte[] bytes = Utf8NoBom.GetBytes(text);
            if (_written + bytes.Length > _maximumOutputBytes) { _capExceeded = true; return; }
            try { _stage.Write(bytes, 0, bytes.Length); }
            catch (IOException) { _writeFailed = true; return; }
            _writeHash.TransformBlock(bytes, 0, bytes.Length, null, 0);
            _written = _written + bytes.Length;
        }

        //◆ A code unit sequence is well formed only when every surrogate is paired; a lone surrogate takes
        //◆ the raw UTF16LE base64 fallback instead of an invalid escape.
        private static bool WellFormedUtf16(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char unit = value[i];
                if (char.IsHighSurrogate(unit))
                {
                    if (i + 1 >= value.Length || !char.IsLowSurrogate(value[i + 1])) return false;
                    i++;
                }
                else if (char.IsLowSurrogate(unit)) return false;
            }
            return true;
        }

        //◆ One owner buffer sized by the received bufferBytes carries the whole escaped field: it flushes
        //◆ in bounded chunks through Emit, never growing a carrier proportional to the field's own length.
        private void JStr(string value)
        {
            if (value == null) { Emit("null"); return; }
            if (!WellFormedUtf16(value)) { EmitUtf16Fallback(value); return; }
            Emit("\"");
            var chunk = new StringBuilder(_bufferBytes);
            for (int i = 0; i < value.Length; i++)
            {
                char unit = value[i];
                if (unit == '"') chunk.Append("\\\"");
                else if (unit == '\\') chunk.Append("\\\\");
                else if (unit == '\b') chunk.Append("\\b");
                else if (unit == '\f') chunk.Append("\\f");
                else if (unit == '\n') chunk.Append("\\n");
                else if (unit == '\r') chunk.Append("\\r");
                else if (unit == '\t') chunk.Append("\\t");
                else if (unit < ' ' || unit > (char)0x7E)
                    chunk.Append("\\u").Append(((int)unit).ToString("x4", CultureInfo.InvariantCulture));
                else chunk.Append(unit);
                if (chunk.Length >= _bufferBytes) { Emit(chunk.ToString()); chunk.Clear(); }
            }
            if (chunk.Length > 0) Emit(chunk.ToString());
            Emit("\"");
        }

        //◇ .NET Framework's Encoding.Unicode replaces an unpaired surrogate with U+FFFD instead of preserving
        //◇ it, so the raw little-endian bytes are taken directly from each code unit's own ordinal value, never
        //◇ through an encoder. A chunk of charsPerChunk code units is charsPerChunk*2 bytes, a multiple of 3
        //◇ by construction, so each full chunk's base64 carries no padding and chunks concatenate exactly as one
        //◇ whole encoding would; only the final, possibly partial chunk is padded. One owner buffer sized by the
        //◇ received bufferBytes carries this regardless of the field's own length.
        private void EmitUtf16Fallback(string value)
        {
            Emit("{\"encoding\":\"utf16le-base64\",\"data\":\"");
            int charsPerChunk = (_bufferBytes / 2 / 3) * 3;
            if (charsPerChunk < 3) charsPerChunk = 3;
            byte[] buffer = new byte[charsPerChunk * 2];
            int index = 0;
            while (index < value.Length)
            {
                int take = value.Length - index < charsPerChunk ? value.Length - index : charsPerChunk;
                for (int i = 0; i < take; i++)
                {
                    char unit = value[index + i];
                    buffer[i * 2] = (byte)(unit & 0xFF);
                    buffer[i * 2 + 1] = (byte)((unit >> 8) & 0xFF);
                }
                Emit(Convert.ToBase64String(buffer, 0, take * 2));
                index = index + take;
            }
            Emit("\"}");
        }
        private void JI64(long value) { Emit("\"" + value.ToString(CultureInfo.InvariantCulture) + "\""); }
        private void JI64N(long? value) { if (!value.HasValue) Emit("null"); else JI64(value.Value); }
        private void JI32(int value) { Emit(value.ToString(CultureInfo.InvariantCulture)); }
        private void JBool(bool value) { Emit(value ? "true" : "false"); }
        private void JBoolN(bool? value) { if (!value.HasValue) Emit("null"); else JBool(value.Value); }
        private void JDto(DateTimeOffset value) { Emit("\"" + value.ToString("o", CultureInfo.InvariantCulture) + "\""); }

        private void JObservationTime(ObservationTime value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"clockDomain\":"); JStr(value.ClockDomain);
            Emit(",\"sourceKnown\":"); JBool(value.SourceKnown);
            Emit(",\"sourceTick\":"); JI64(value.SourceTick);
            Emit(",\"receiptTick\":"); JI64(value.ReceiptTick);
            Emit(",\"utcDisposition\":"); JStr(value.UtcDisposition.ToString());
            Emit(",\"utcBefore\":"); JDto(value.UtcBefore);
            Emit(",\"utcAfter\":"); JDto(value.UtcAfter);
            Emit(",\"shape\":"); JStr(value.Shape.ToString());
            Emit(",\"precisionTicks\":"); JI64(value.Precision.Ticks);
            Emit("}");
        }
        private void JExecutionBinding(ExecutionBinding value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"root\":{\"identity\":"); JStr(value.Root == null ? null : value.Root.Identity);
            Emit("},\"executionId\":"); JStr(value.ExecutionId);
            Emit(",\"activationId\":"); JStr(value.ActivationId);
            Emit("}");
        }
        private void JContentBinding(ContentBinding value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"length\":"); JI64(value.Length);
            Emit(",\"sha256\":"); JStr(value.Sha256);
            Emit("}");
        }
        private void JStorageRoot(StorageRoot value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"identity\":"); JStr(value.Identity);
            Emit("}");
        }
        private void JExternalReferences(ExternalReferences value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"run\":"); JStr(value.Run);
            Emit(",\"test\":"); JStr(value.Test);
            Emit(",\"attempt\":"); JStr(value.Attempt);
            Emit("}");
        }
        private void JParticipantIdentity(ParticipantIdentity value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"pid\":"); JI32(value.Pid);
            Emit(",\"startTime\":"); JDto(value.StartTime);
            Emit(",\"role\":"); JStr(value.Role);
            Emit("}");
        }
        private void JDeadlineCoordinates(DeadlineCoordinates value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"armedMonotonicTick\":"); JI64(value.ArmedMonotonicTick);
            Emit(",\"clockDomain\":"); JStr(value.ClockDomain);
            Emit(",\"durationTicks\":"); JI64(value.Duration.Ticks);
            Emit("}");
        }
        private void JLifecycleSettings(LifecycleSettings value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"executionDurationTicks\":"); JI64(value.ExecutionDuration.Ticks);
            Emit(",\"durationOverridden\":"); JBool(value.DurationOverridden);
            Emit(",\"softFailureMaximum\":"); JI32(value.SoftFailureMaximum);
            Emit(",\"softFailureOverridden\":"); JBool(value.SoftFailureOverridden);
            Emit("}");
        }
        private void JEvidenceObligation(EvidenceObligation value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"source\":"); JStr(value.Source.ToString());
            Emit(",\"requirement\":"); JStr(value.Requirement.ToString());
            Emit(",\"triggerClass\":");
            if (value.TriggerClass.HasValue) JStr(value.TriggerClass.Value.ToString()); else Emit("null");
            Emit("}");
        }
        private void JCaptureTerms(CaptureTerms value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"frameCadenceTicks\":"); JI64(value.FrameCadence.Ticks);
            Emit(",\"frameWidth\":"); JI32(value.FrameWidth);
            Emit(",\"frameHeight\":"); JI32(value.FrameHeight);
            Emit(",\"jpegQuality\":"); JI32(value.JpegQuality);
            Emit(",\"maxJpegBytes\":"); JI64(value.MaxJpegBytes);
            Emit(",\"leadInTicks\":"); JI64(value.LeadIn.Ticks);
            Emit(",\"activeProtectionMaximumTicks\":"); JI64(value.ActiveProtectionMaximum.Ticks);
            Emit(",\"maxFramesPerWindow\":"); JI32(value.MaxFramesPerWindow);
            Emit(",\"maxWindows\":"); JI32(value.MaxWindows);
            Emit(",\"maxExecutionFrames\":"); JI32(value.MaxExecutionFrames);
            Emit(",\"evidenceByteBound\":"); JI64(value.EvidenceByteBound);
            Emit(",\"requiredReserveBytes\":"); JI64(value.RequiredReserveBytes);
            Emit(",\"sampleCadenceTicks\":"); JI64(value.SampleCadence.Ticks);
            Emit(",\"maxOwedRecords\":"); JI32(value.MaxOwedRecords);
            Emit("}");
        }
        private void JVideoSpecification(VideoSpecification value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"width\":"); JI32(value.Width);
            Emit(",\"height\":"); JI32(value.Height);
            Emit(",\"framesPerSecond\":"); JI32(value.FramesPerSecond);
            Emit(",\"targetBitsPerSecond\":"); JI32(value.TargetBitsPerSecond);
            Emit(",\"maxVideoBytes\":"); JI64(value.MaxVideoBytes);
            Emit("}");
        }
        private void JAdmissionTerms(AdmissionTerms value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"startBelowCpuPercent\":"); JI32(value.StartBelowCpuPercent);
            Emit(",\"pauseAtCpuPercent\":"); JI32(value.PauseAtCpuPercent);
            Emit(",\"exclusionScope\":"); JStr(value.ExclusionScope);
            Emit(",\"workerIdleBoundTicks\":"); JI64(value.WorkerIdleBound.Ticks);
            Emit("}");
        }
        private void JPolicyTerms(PolicyTerms value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"schemaVersion\":"); JStr(value.SchemaVersion);
            Emit(",\"obligations\":");
            if (value.Obligations.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Obligations.Length; i++)
                {
                    if (i > 0) Emit(",");
                    JEvidenceObligation(value.Obligations[i]);
                }
                Emit("]");
            }
            Emit(",\"capture\":"); JCaptureTerms(value.Capture);
            Emit(",\"video\":"); JVideoSpecification(value.Video);
            Emit(",\"admission\":"); JAdmissionTerms(value.Admission);
            Emit("}");
        }
        private void JFrozenPolicyResolution(FrozenPolicyResolution value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"kind\":"); JStr(value.Kind.ToString());
            Emit(",\"digest\":"); JStr(value.Digest);
            Emit(",\"terms\":"); JPolicyTerms(value.Terms);
            Emit(",\"invalidReason\":"); JStr(value.InvalidReason.ToString());
            Emit("}");
        }
        private void JActivationSnapshot(ActivationSnapshot value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"binding\":"); JExecutionBinding(value.Binding);
            Emit(",\"invocationId\":"); JStr(value.InvocationId);
            Emit(",\"externalReferences\":"); JExternalReferences(value.ExternalReferences);
            Emit(",\"settings\":"); JLifecycleSettings(value.Settings);
            Emit(",\"policy\":"); JFrozenPolicyResolution(value.Policy);
            Emit(",\"deadline\":"); JDeadlineCoordinates(value.Deadline);
            Emit(",\"host\":"); JParticipantIdentity(value.Host);
            Emit(",\"runner\":"); JParticipantIdentity(value.Runner);
            Emit(",\"activated\":"); JObservationTime(value.Activated);
            Emit(",\"revision\":"); JI64(value.Revision);
            Emit(",\"meaningDigest\":"); JStr(value.MeaningDigest);
            Emit("}");
        }
        private void JPendingJob(PendingJob value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"jobId\":"); JStr(value.JobId);
            Emit(",\"standing\":"); JStr(value.Standing.ToString());
            Emit(",\"reason\":"); JStr(value.Reason);
            Emit("}");
        }
        private void JCoverageItem(CoverageItem value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"source\":"); JStr(value.Source.ToString());
            Emit(",\"triggerClass\":");
            if (value.TriggerClass.HasValue) JStr(value.TriggerClass.Value.ToString()); else Emit("null");
            Emit(",\"expected\":"); JI64N(value.Expected);
            Emit(",\"present\":"); JI64N(value.Present);
            Emit(",\"missing\":"); JI64N(value.Missing);
            Emit(",\"pending\":"); JI64N(value.Pending);
            Emit(",\"unknown\":"); JI64N(value.Unknown);
            Emit(",\"requirement\":"); JStr(value.Requirement.ToString());
            Emit(",\"standing\":"); JStr(value.Standing.ToString());
            Emit(",\"reason\":"); JStr(value.Reason);
            Emit("}");
        }
        private void JCompletenessAssessment(CompletenessAssessment value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"completeness\":"); JStr(value.Completeness.ToString());
            Emit(",\"items\":");
            if (value.Items.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Items.Length; i++)
                {
                    if (i > 0) Emit(",");
                    JCoverageItem(value.Items[i]);
                }
                Emit("]");
            }
            Emit(",\"established\":"); JBoolN(value.Established);
            Emit("}");
        }
        private void JReadiness(Readiness value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"kind\":"); JStr(value.Kind.ToString());
            Emit(",\"pending\":");
            if (value.Pending.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Pending.Length; i++)
                {
                    if (i > 0) Emit(",");
                    JStr(value.Pending[i].ToString());
                }
                Emit("]");
            }
            Emit(",\"pendingJobs\":");
            if (value.PendingJobs.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.PendingJobs.Length; i++)
                {
                    if (i > 0) Emit(",");
                    JPendingJob(value.PendingJobs[i]);
                }
                Emit("]");
            }
            Emit(",\"unavailable\":"); JStr(value.Unavailable.ToString());
            Emit(",\"reason\":"); JStr(value.Reason);
            Emit(",\"completeness\":"); JCompletenessAssessment(value.Completeness);
            Emit("}");
        }
        private void JLocateContinuation(LocateContinuation value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"afterFolder\":"); JStr(value.AfterFolder);
            Emit(",\"cleanSoFar\":"); JBool(value.CleanSoFar);
            Emit("}");
        }
        private void JExecutionSelector(ExecutionSelector value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"executionId\":"); JStr(value.ExecutionId);
            Emit(",\"externalReferences\":"); JExternalReferences(value.ExternalReferences);
            Emit("}");
        }
        private void JLocateRequest(LocateRequest value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"root\":"); JStorageRoot(value.Root);
            Emit(",\"selector\":"); JExecutionSelector(value.Selector);
            Emit(",\"maximumItems\":"); JI32(value.MaximumItems);
            Emit(",\"maximumBytes\":"); JI64(value.MaximumBytes);
            Emit(",\"after\":"); JLocateContinuation(value.After);
            Emit("}");
        }
        private void JLocatedExecution(LocatedExecution value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"binding\":"); JExecutionBinding(value.Binding);
            Emit(",\"activation\":"); JActivationSnapshot(value.Activation);
            Emit(",\"readiness\":"); JReadiness(value.Readiness);
            Emit("}");
        }
        private void JLocateAnswer(LocateAnswer value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"status\":"); JStr(value.Status.ToString());
            Emit(",\"items\":");
            if (value.Items.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Items.Length; i++)
                {
                    if (i > 0) Emit(",");
                    JLocatedExecution(value.Items[i]);
                }
                Emit("]");
            }
            Emit(",\"traversalComplete\":"); JBool(value.TraversalComplete);
            Emit(",\"after\":"); JLocateContinuation(value.After);
            Emit(",\"unreadableFolders\":");
            if (value.UnreadableFolders.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.UnreadableFolders.Length; i++)
                {
                    if (i > 0) Emit(",");
                    JStr(value.UnreadableFolders[i]);
                }
                Emit("]");
            }
            Emit("}");
        }
        private void WriteLocateJson(LocateRequest request, LocateAnswer answer, int exit)
        {
            Emit("{\"schema\":\"mega.offline-review\",\"schemaVersion\":2,\"view\":\"locate\",\"request\":");
            JLocateRequest(request);
            Emit(",\"entryExit\":"); JI32(exit);
            Emit(",\"answer\":");
            if (answer == null) Emit("null"); else JLocateAnswer(answer);
            Emit("}\n");
        }

        private static string TextOrDash(string value) { return string.IsNullOrEmpty(value) ? "-" : value; }
        private void WriteLocateText(LocateRequest request, LocateAnswer answer, int exit)
        {
            Emit("view: locate\n");
            Emit("entryExit: " + exit.ToString(CultureInfo.InvariantCulture) + "\n");
            if (answer == null) { Emit("answer: none\n"); return; }
            Emit("status: " + answer.Status.ToString() + "\n");
            int itemCount = answer.Items.IsDefault ? 0 : answer.Items.Length;
            Emit("items: " + itemCount.ToString(CultureInfo.InvariantCulture) + "\n");
            if (!answer.Items.IsDefault)
            {
                for (int i = 0; i < answer.Items.Length; i++)
                {
                    LocatedExecution item = answer.Items[i];
                    string executionId = item.Binding == null ? null : item.Binding.ExecutionId;
                    string activationId = item.Binding == null ? null : item.Binding.ActivationId;
                    string readinessKind = item.Readiness == null ? "unknown" : item.Readiness.Kind.ToString();
                    Emit("  execution: " + TextOrDash(executionId) + " activation: " + TextOrDash(activationId)
                        + " readiness: " + readinessKind + "\n");
                }
            }
            Emit("traversalComplete: " + (answer.TraversalComplete ? "true" : "false") + "\n");
            //◆ The COMMAND-LINE --after grammar: "1:" or "0:" for CleanSoFar, then the exact AfterFolder,
            //◆ code-unit for code-unit, so this printed line is itself a valid copyable token.
            if (answer.After == null) Emit("after: none\n");
            else Emit("after: " + (answer.After.CleanSoFar ? "1:" : "0:") + (answer.After.AfterFolder ?? "") + "\n");
            if (!answer.UnreadableFolders.IsDefault)
                for (int i = 0; i < answer.UnreadableFolders.Length; i++)
                    Emit("unreadable: " + answer.UnreadableFolders[i] + "\n");
        }

        private void JTicksN(TimeSpan? value) { if (!value.HasValue) Emit("null"); else JI64(value.Value.Ticks); }
        private void JMeasuredDouble(string unit, Measured<double> value)
        {
            Emit("{\"disposition\":"); JStr(value.Disposition.ToString());
            Emit(",\"unit\":"); JStr(unit);
            Emit(",\"recordedValue\":"); Emit(value.Value.ToString("G17", CultureInfo.InvariantCulture) == null ? "null" : "\"" + FormatDouble(value.Value) + "\"");
            Emit("}");
        }
        private static string FormatDouble(double value)
        {
            string text = value.ToString("G17", CultureInfo.InvariantCulture);
            if (value == 0.0 && BitConverter.DoubleToInt64Bits(value) != 0 && text.Length > 0 && text[0] != '-') text = "-" + text;
            return text;
        }
        private void JMeasuredTimeSpan(string unit, Measured<TimeSpan> value)
        {
            Emit("{\"disposition\":"); JStr(value.Disposition.ToString());
            Emit(",\"unit\":"); JStr(unit);
            Emit(",\"recordedValue\":"); JI64(value.Value.Ticks);
            Emit("}");
        }
        private void JMeasuredLong(string unit, Measured<long> value)
        {
            Emit("{\"disposition\":"); JStr(value.Disposition.ToString());
            Emit(",\"unit\":"); JStr(unit);
            Emit(",\"recordedValue\":"); JI64(value.Value);
            Emit("}");
        }

        private void JCommandReference(CommandReference value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"executionId\":"); JStr(value.ExecutionId);
            Emit(",\"admissionId\":"); JStr(value.AdmissionId);
            Emit(",\"sequence\":"); JI64(value.Sequence);
            Emit("}");
        }
        private void JObservedSession(ObservedSession value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"sessionId\":"); JStr(value.SessionId);
            Emit(",\"occurrence\":"); JI32(value.Occurrence);
            Emit("}");
        }
        private void JBrowserReadSelection(BrowserReadSelection value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"kind\":"); JStr(value.Kind.ToString());
            Emit(",\"keyColumn\":"); JStr(value.KeyColumn);
            Emit(",\"rowKey\":"); JStr(value.RowKey);
            Emit(",\"columns\":"); JStringArray(value.Columns);
            Emit("}");
        }
        private void JStringArray(ImmutableArray<string> items)
        {
            if (items.IsDefault) { Emit("null"); return; }
            Emit("[");
            for (int i = 0; i < items.Length; i++) { if (i > 0) Emit(","); JStr(items[i]); }
            Emit("]");
        }
        private void JProtectedCommandMeaning(ProtectedCommandMeaning value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"authoredId\":"); JStr(value.AuthoredId);
            Emit(",\"row\":"); JI32(value.Row);
            Emit(",\"intent\":"); JStr(value.Intent.ToString());
            Emit(",\"originalCommand\":"); JStr(value.OriginalCommand);
            Emit(",\"originalTarget\":"); JStr(value.OriginalTarget);
            Emit(",\"group\":"); JStr(value.Group);
            Emit(",\"sessionId\":"); JStr(value.SessionId);
            Emit(",\"protectedInputDigest\":"); JStr(value.ProtectedInputDigest);
            Emit(",\"waitIntent\":"); JStr(value.WaitIntent.ToString());
            Emit(",\"page\":"); JStr(value.Page);
            Emit(",\"originalFields\":"); JStringArray(value.OriginalFields);
            Emit(",\"collectionRowKey\":"); JStr(value.CollectionRowKey);
            Emit(",\"effectiveTimeoutTicks\":"); JI64(value.EffectiveTimeout.Ticks);
            Emit(",\"timeoutSource\":"); JStr(value.TimeoutSource);
            Emit(",\"readSelection\":"); JBrowserReadSelection(value.ReadSelection);
            Emit("}");
        }
        private void JCommandAdmission(CommandAdmission value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"reference\":"); JCommandReference(value.Reference);
            Emit(",\"meaning\":"); JProtectedCommandMeaning(value.Meaning);
            Emit(",\"classification\":"); JStr(value.Classification.ToString());
            Emit(",\"started\":"); JObservationTime(value.Started);
            Emit(",\"revision\":"); JI64(value.Revision);
            Emit("}");
        }
        private void JEffectIssuance(EffectIssuance value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"attemptId\":"); JStr(value.AttemptId);
            Emit(",\"reason\":"); JStr(value.Reason.ToString());
            Emit(",\"justification\":"); JStr(value.Justification);
            Emit(",\"issuedRevision\":"); JI64(value.IssuedRevision);
            Emit("}");
        }
        private void JResultDiagnostic(ResultDiagnostic value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"kind\":"); JStr(value.Kind);
            Emit(",\"message\":"); JStr(value.Message);
            Emit(",\"omittedBytes\":"); JI32(value.OmittedBytes);
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit("}");
        }
        private void JResultPoll(ResultPoll value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"index\":"); JI32(value.Index);
            Emit(",\"satisfied\":"); JBool(value.Satisfied);
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit("}");
        }
        private void JComparisonCell(ComparisonCell value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"row\":"); JI32(value.Row);
            Emit(",\"column\":"); JStr(value.Column);
            Emit(",\"protectedExpected\":"); JStr(value.ProtectedExpected);
            Emit(",\"observation\":"); JStr(value.Observation.ToString());
            Emit(",\"protectedObserved\":"); JStr(value.ProtectedObserved);
            Emit(",\"matcher\":"); JStr(value.Matcher);
            Emit(",\"matched\":"); JBool(value.Matched);
            Emit("}");
        }
        private void JCommandDetail(CommandDetail value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"identity\":"); JStr(value.Identity);
            Emit(",\"parentIdentity\":"); JStr(value.ParentIdentity);
            Emit(",\"stage\":"); JStr(value.Stage);
            Emit(",\"observation\":"); JStr(value.Observation.ToString());
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit(",\"cells\":");
            if (value.Cells.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Cells.Length; i++) { if (i > 0) Emit(","); JComparisonCell(value.Cells[i]); }
                Emit("]");
            }
            Emit("}");
        }
        private void JCommandObservations(CommandObservations value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"providerCode\":"); JStr(value.ProviderCode);
            Emit(",\"details\":");
            if (value.Details.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Details.Length; i++) { if (i > 0) Emit(","); JCommandDetail(value.Details[i]); }
                Emit("]");
            }
            Emit(",\"diagnostics\":");
            if (value.Diagnostics.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Diagnostics.Length; i++) { if (i > 0) Emit(","); JResultDiagnostic(value.Diagnostics[i]); }
                Emit("]");
            }
            Emit(",\"diagnosticsCollection\":"); JStr(value.DiagnosticsCollection.ToString());
            Emit(",\"polls\":");
            if (value.Polls.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Polls.Length; i++) { if (i > 0) Emit(","); JResultPoll(value.Polls[i]); }
                Emit("]");
            }
            Emit(",\"session\":"); JObservedSession(value.Session);
            Emit(",\"effectStarted\":"); JObservationTime(value.EffectStarted);
            Emit(",\"effectObserved\":"); JBool(value.EffectObserved);
            Emit(",\"completionObserved\":"); JBool(value.CompletionObserved);
            Emit(",\"elapsedTicks\":"); JTicksN(value.Elapsed);
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit("}");
        }
        private void JObjectiveResult(ObjectiveResult value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"kind\":"); JStr(value.Kind.ToString());
            Emit(",\"observations\":"); JCommandObservations(value.Observations);
            Emit("}");
        }
        private void JCommandFact(CommandFact value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"admission\":"); JCommandAdmission(value.Admission);
            Emit(",\"stage\":"); JStr(value.Stage.ToString());
            Emit(",\"issuance\":"); JEffectIssuance(value.Issuance);
            Emit(",\"result\":"); JObjectiveResult(value.Result);
            Emit(",\"uncertainty\":"); JStr(value.Uncertainty.ToString());
            Emit(",\"observations\":"); JCommandObservations(value.Observations);
            Emit(",\"continuation\":"); JStr(value.Continuation.ToString());
            Emit(",\"softFailureCount\":"); JI32(value.SoftFailureCount);
            Emit(",\"revision\":"); JI64(value.Revision);
            Emit("}");
        }
        private void JLifecycleFact(LifecycleFact value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"identity\":"); JStr(value.Identity);
            Emit(",\"kind\":"); JStr(value.Kind.ToString());
            Emit(",\"boundary\":"); JStr(value.Boundary.ToString());
            Emit(",\"observation\":"); JStr(value.Observation.ToString());
            Emit(",\"effect\":"); JStr(value.Effect.ToString());
            Emit(",\"delivery\":"); JStr(value.Delivery.ToString());
            Emit(",\"participantId\":"); JStr(value.ParticipantId);
            Emit(",\"participant\":"); JParticipantIdentity(value.Participant);
            Emit(",\"command\":"); JCommandReference(value.Command);
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit(",\"source\":"); JObservationTime(value.Source);
            Emit(",\"ownClosureBegan\":"); JObservationTime(value.OwnClosureBegan);
            Emit(",\"closureScope\":"); JStr(value.ClosureScope.ToString());
            Emit(",\"closureTarget\":"); JObservedSession(value.ClosureTarget);
            Emit(",\"session\":"); JObservedSession(value.Session);
            Emit(",\"revision\":"); JI64(value.Revision);
            Emit("}");
        }
        private void JUnassignedDiagnostics(UnassignedDiagnostics value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"identity\":"); JStr(value.Identity);
            Emit(",\"session\":"); JObservedSession(value.Session);
            Emit(",\"diagnostics\":");
            if (value.Diagnostics.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Diagnostics.Length; i++) { if (i > 0) Emit(","); JResultDiagnostic(value.Diagnostics[i]); }
                Emit("]");
            }
            Emit(",\"collection\":"); JStr(value.Collection.ToString());
            //◆ Received/Dropped/DroppedBytes are the observer's own cumulative execution-wide totals at this
            //◆ exact reading, never this row's own Session and never summed across rows here; CallbacksActing
            //◆ is a live gauge at this reading, not a cumulative total (Value.Data___CommandResults.cs).
            Emit(",\"received\":"); JI64(value.Received);
            Emit(",\"dropped\":"); JI64(value.Dropped);
            Emit(",\"droppedBytes\":"); JI64(value.DroppedBytes);
            Emit(",\"countsExact\":"); JBool(value.CountsExact);
            Emit(",\"callbacksActing\":"); JI32(value.CallbacksActing);
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit("}");
        }
        private void JTerminalBasis(TerminalBasis value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"kind\":"); JStr(value.Kind.ToString());
            Emit(",\"factId\":"); JStr(value.FactId);
            Emit("}");
        }
        private void JTerminalSnapshot(TerminalSnapshot value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"identity\":"); JStr(value.Identity);
            Emit(",\"outcome\":"); JStr(value.Outcome.ToString());
            Emit(",\"admittedThroughSequence\":"); JI64(value.AdmittedThroughSequence);
            Emit(",\"revision\":"); JI64(value.Revision);
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit(",\"basis\":"); JTerminalBasis(value.Basis);
            Emit("}");
        }
        //◆ Stream is rendered immediately beside Position: each stream keeps its own independent sequence
        //◆ space starting from zero, so Position alone is never a cross-stream address (Value.Data___Review.cs).
        private void JTimelineEntry(TimelineEntry value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"position\":"); JI64(value.Position);
            Emit(",\"stream\":"); JStr(value.Stream.ToString());
            Emit(",\"command\":"); JCommandFact(value.Command);
            Emit(",\"lifecycle\":"); JLifecycleFact(value.Lifecycle);
            Emit(",\"terminal\":"); JTerminalSnapshot(value.Terminal);
            Emit(",\"diagnostics\":"); JUnassignedDiagnostics(value.Diagnostics);
            Emit("}");
        }
        private void JQualifiedArtifact(QualifiedArtifact value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"artifactId\":"); JStr(value.ArtifactId);
            Emit(",\"jobId\":"); JStr(value.JobId);
            Emit(",\"command\":"); JCommandReference(value.Command);
            Emit(",\"representation\":"); JStr(value.Representation);
            Emit(",\"qualificationRule\":"); JStr(value.QualificationRule);
            Emit(",\"relativePath\":"); JStr(value.RelativePath);
            Emit(",\"content\":"); JContentBinding(value.Content);
            Emit(",\"sourceDigest\":"); JStr(value.SourceDigest);
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit("}");
        }
        private void JFrameReference(FrameReference value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"identity\":"); JStr(value.Identity);
            Emit(",\"relativePath\":"); JStr(value.RelativePath);
            Emit(",\"content\":"); JContentBinding(value.Content);
            Emit(",\"session\":"); JObservedSession(value.Session);
            Emit(",\"source\":"); JObservationTime(value.Source);
            Emit(",\"represented\":"); JObservationTime(value.Represented);
            Emit(",\"representation\":"); JStr(value.Representation.ToString());
            Emit(",\"sequence\":"); JI64(value.Sequence);
            Emit("}");
        }
        private void JCommandReferenceArray(ImmutableArray<CommandReference> items)
        {
            if (items.IsDefault) { Emit("null"); return; }
            Emit("[");
            for (int i = 0; i < items.Length; i++) { if (i > 0) Emit(","); JCommandReference(items[i]); }
            Emit("]");
        }
        private void JIndexEntry(IndexEntry value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"role\":"); JStr(value.Role.ToString());
            Emit(",\"identity\":"); JStr(value.Identity);
            Emit(",\"artifact\":"); JQualifiedArtifact(value.Artifact);
            Emit(",\"rawFrame\":"); JFrameReference(value.RawFrame);
            Emit(",\"availability\":"); JStr(value.Availability.ToString());
            Emit(",\"commands\":"); JCommandReferenceArray(value.Commands);
            Emit(",\"windowIds\":"); JStringArray(value.WindowIds);
            Emit(",\"jobIds\":"); JStringArray(value.JobIds);
            Emit(",\"triggerIds\":"); JStringArray(value.TriggerIds);
            Emit("}");
        }
        private void JVideoJob(VideoJob value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"jobId\":"); JStr(value.JobId);
            Emit(",\"profileDigest\":"); JStr(value.ProfileDigest);
            Emit(",\"clockDomain\":"); JStr(value.ClockDomain);
            Emit(",\"firstTick\":"); JI64(value.FirstTick);
            Emit(",\"lastTick\":"); JI64(value.LastTick);
            Emit(",\"windowIds\":"); JStringArray(value.WindowIds);
            Emit("}");
        }
        private void JJobProgress(JobProgress value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"jobId\":"); JStr(value.JobId);
            Emit(",\"attemptId\":"); JStr(value.AttemptId);
            Emit(",\"standing\":"); JStr(value.Standing.ToString());
            Emit(",\"worker\":"); JParticipantIdentity(value.Worker);
            Emit(",\"encoder\":"); JParticipantIdentity(value.Encoder);
            Emit(",\"reason\":"); JStr(value.Reason);
            Emit(",\"output\":"); JQualifiedArtifact(value.Output);
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit("}");
        }
        private void JJobEntry(JobEntry value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"job\":"); JVideoJob(value.Job);
            Emit(",\"progress\":"); JJobProgress(value.Progress);
            Emit("}");
        }
        private void JTriggerFact(TriggerFact value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"identity\":"); JStr(value.Identity);
            Emit(",\"class\":"); JStr(value.Class.ToString());
            Emit(",\"command\":"); JCommandReference(value.Command);
            Emit(",\"lifecycleIdentity\":"); JStr(value.LifecycleIdentity);
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit(",\"windowIds\":"); JStringArray(value.WindowIds);
            Emit(",\"jobIds\":"); JStringArray(value.JobIds);
            Emit(",\"gapIds\":"); JStringArray(value.GapIds);
            Emit("}");
        }
        private void JMissingExtent(MissingExtent value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"from\":"); JObservationTime(value.From);
            Emit(",\"to\":"); JObservationTime(value.To);
            Emit(",\"reason\":"); JStr(value.Reason);
            Emit("}");
        }
        private void JGapFact(GapFact value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"identity\":"); JStr(value.Identity);
            Emit(",\"source\":"); JStr(value.Source);
            Emit(",\"kind\":"); JStr(value.Kind.ToString());
            Emit(",\"reason\":"); JStr(value.Reason);
            Emit(",\"command\":"); JCommandReference(value.Command);
            Emit(",\"windowId\":"); JStr(value.WindowId);
            Emit(",\"extent\":"); JMissingExtent(value.Extent);
            Emit(",\"obligation\":"); JEvidenceObligation(value.Obligation);
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit("}");
        }
        private void JRecordPrefix(RecordPrefix value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"binding\":"); JExecutionBinding(value.Binding);
            Emit(",\"stream\":"); JStr(value.Stream.ToString());
            Emit(",\"sourceId\":"); JStr(value.SourceId);
            Emit(",\"end\":"); JI64(value.End);
            Emit(",\"lastSequence\":"); JI64(value.LastSequence);
            Emit(",\"chainDigest\":"); JStr(value.ChainDigest);
            Emit("}");
        }
        private void JReviewSource(ReviewSource value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"commands\":"); JRecordPrefix(value.Commands);
            Emit(",\"evidence\":"); JRecordPrefix(value.Evidence);
            Emit(",\"final\":"); JBool(value.Final);
            //◆ The operational bound travels beside the stable pair so a consumer reading the publication facts of
            //◆ this same answer sees the actual prefix they were folded from, rather than being left to assume the
            //◆ shorter stable one. Written always, null included, by this document's retained-null rule.
            Emit(",\"operationalCommands\":"); JRecordPrefix(value.OperationalCommands);
            Emit("}");
        }
        private void JReviewFilter(ReviewFilter value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"fromSequence\":"); JI64(value.FromSequence);
            Emit(",\"toSequence\":"); JI64(value.ToSequence);
            Emit(",\"roles\":");
            if (value.Roles.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Roles.Length; i++) { if (i > 0) Emit(","); JStr(value.Roles[i].ToString()); }
                Emit("]");
            }
            Emit(",\"gapsOnly\":"); JBool(value.GapsOnly);
            Emit(",\"representedFrom\":"); JObservationTime(value.RepresentedFrom);
            Emit(",\"representedTo\":"); JObservationTime(value.RepresentedTo);
            Emit(",\"availability\":");
            if (value.Availability.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Availability.Length; i++) { if (i > 0) Emit(","); JStr(value.Availability[i].ToString()); }
                Emit("]");
            }
            Emit(",\"windowIds\":"); JStringArray(value.WindowIds);
            Emit(",\"triggerIds\":"); JStringArray(value.TriggerIds);
            Emit(",\"sessionIds\":"); JStringArray(value.SessionIds);
            Emit("}");
        }
        private void JReadReviewRequest(ReadReviewRequest value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"binding\":"); JExecutionBinding(value.Binding);
            Emit(",\"filter\":"); JReviewFilter(value.Filter);
            Emit(",\"maximumItems\":"); JI32(value.MaximumItems);
            Emit(",\"maximumBytes\":"); JI64(value.MaximumBytes);
            Emit(",\"after\":"); JStr(value.After);
            Emit("}");
        }
        private void JReviewSlice(ReviewSlice value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"status\":"); JStr(value.Status.ToString());
            Emit(",\"fault\":"); JStr(value.Fault.ToString());
            Emit(",\"reason\":"); JStr(value.Reason);
            Emit(",\"source\":"); JReviewSource(value.Source);
            Emit(",\"applied\":"); JReviewFilter(value.Applied);
            Emit(",\"timeline\":");
            if (value.Timeline.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Timeline.Length; i++) { if (i > 0) Emit(","); JTimelineEntry(value.Timeline[i]); }
                Emit("]");
            }
            Emit(",\"index\":");
            if (value.Index.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Index.Length; i++) { if (i > 0) Emit(","); JIndexEntry(value.Index[i]); }
                Emit("]");
            }
            Emit(",\"jobs\":");
            if (value.Jobs.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Jobs.Length; i++) { if (i > 0) Emit(","); JJobEntry(value.Jobs[i]); }
                Emit("]");
            }
            Emit(",\"triggers\":");
            if (value.Triggers.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Triggers.Length; i++) { if (i > 0) Emit(","); JTriggerFact(value.Triggers[i]); }
                Emit("]");
            }
            Emit(",\"gaps\":");
            if (value.Gaps.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Gaps.Length; i++) { if (i > 0) Emit(","); JGapFact(value.Gaps[i]); }
                Emit("]");
            }
            Emit(",\"unknownExcluded\":"); JI64(value.UnknownExcluded);
            Emit(",\"after\":"); JStr(value.After);
            Emit("}");
        }
        private void WriteRowsJson(ReadReviewRequest request, ReviewSlice answer, int exit)
        {
            Emit("{\"schema\":\"mega.offline-review\",\"schemaVersion\":2,\"view\":\"rows\",\"request\":");
            JReadReviewRequest(request);
            Emit(",\"entryExit\":"); JI32(exit);
            Emit(",\"answer\":");
            if (answer == null) Emit("null"); else JReviewSlice(answer);
            Emit("}\n");
        }
        private void WriteRowsText(ReadReviewRequest request, ReviewSlice answer, int exit)
        {
            Emit("view: rows\n");
            Emit("entryExit: " + exit.ToString(CultureInfo.InvariantCulture) + "\n");
            if (answer == null) { Emit("answer: none\n"); return; }
            Emit("status: " + answer.Status.ToString() + " fault: " + answer.Fault.ToString() + "\n");
            int timelineCount = answer.Timeline.IsDefault ? 0 : answer.Timeline.Length;
            int indexCount = answer.Index.IsDefault ? 0 : answer.Index.Length;
            int jobsCount = answer.Jobs.IsDefault ? 0 : answer.Jobs.Length;
            int triggersCount = answer.Triggers.IsDefault ? 0 : answer.Triggers.Length;
            int gapsCount = answer.Gaps.IsDefault ? 0 : answer.Gaps.Length;
            Emit("timeline: " + timelineCount.ToString(CultureInfo.InvariantCulture)
                + " index: " + indexCount.ToString(CultureInfo.InvariantCulture)
                + " jobs: " + jobsCount.ToString(CultureInfo.InvariantCulture)
                + " triggers: " + triggersCount.ToString(CultureInfo.InvariantCulture)
                + " gaps: " + gapsCount.ToString(CultureInfo.InvariantCulture)
                + " unknownExcluded: " + answer.UnknownExcluded.ToString(CultureInfo.InvariantCulture) + "\n");
            //◆ Each position is printed qualified by its own stream (CONVENTIONS, Value.Data___Review.cs):
            //◆ never a bare number that could be misread as one shared coordinate across Commands/Evidence.
            if (!answer.Timeline.IsDefault)
                for (int i = 0; i < answer.Timeline.Length; i++)
                {
                    TimelineEntry entry = answer.Timeline[i];
                    Emit("  timeline: " + entry.Stream.ToString() + "#"
                        + entry.Position.ToString(CultureInfo.InvariantCulture) + "\n");
                    //◆ Human coverage disclosure for a session-diagnostics row: the observer's own
                    //◆ cumulative execution-wide totals and current callback gauge at this exact reading,
                    //◆ never this row's own session total (Value.Data___CommandResults.cs).
                    if (entry.Diagnostics != null)
                        Emit("    coverage: received=" + entry.Diagnostics.Received.ToString(CultureInfo.InvariantCulture)
                            + " dropped=" + entry.Diagnostics.Dropped.ToString(CultureInfo.InvariantCulture)
                            + " droppedBytes=" + entry.Diagnostics.DroppedBytes.ToString(CultureInfo.InvariantCulture)
                            + " countsExact=" + (entry.Diagnostics.CountsExact ? "true" : "false")
                            + " callbacksActing=" + entry.Diagnostics.CallbacksActing.ToString(CultureInfo.InvariantCulture)
                            + "\n");
                }
            if (!answer.Gaps.IsDefault)
                for (int i = 0; i < answer.Gaps.Length; i++)
                    Emit("  gap: " + TextOrDash(answer.Gaps[i].Identity) + " kind: " + answer.Gaps[i].Kind.ToString() + "\n");
            Emit("after: " + TextOrDash(answer.After) + "\n");
        }

        private void JReviewCounts(ReviewCounts value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"timeline\":"); JI64N(value.Timeline);
            Emit(",\"index\":"); JI64N(value.Index);
            Emit(",\"jobs\":"); JI64N(value.Jobs);
            Emit(",\"triggers\":"); JI64N(value.Triggers);
            Emit(",\"gaps\":"); JI64N(value.Gaps);
            Emit(",\"failureItems\":"); JI64N(value.FailureItems);
            Emit("}");
        }
        private void JPublicationFact(PublicationFact value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"identity\":"); JStr(value.Identity);
            Emit(",\"commands\":"); JRecordPrefix(value.Commands);
            Emit(",\"evidence\":"); JRecordPrefix(value.Evidence);
            Emit(",\"scope\":"); JStr(value.Scope.ToString());
            Emit(",\"destination\":"); JStr(value.Destination);
            Emit(",\"standing\":"); JStr(value.Standing.ToString());
            Emit(",\"reason\":"); JStr(value.Reason);
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit("}");
        }
        private void JOpenReviewRequest(OpenReviewRequest value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"binding\":"); JExecutionBinding(value.Binding);
            Emit("}");
        }
        private void JReviewOverview(ReviewOverview value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"activation\":"); JActivationSnapshot(value.Activation);
            Emit(",\"terminal\":"); JTerminalSnapshot(value.Terminal);
            Emit(",\"completeness\":"); JCompletenessAssessment(value.Completeness);
            Emit(",\"counts\":"); JReviewCounts(value.Counts);
            Emit(",\"source\":"); JReviewSource(value.Source);
            Emit(",\"localPublication\":"); JPublicationFact(value.LocalPublication);
            Emit(",\"configuredPublication\":"); JPublicationFact(value.ConfiguredPublication);
            Emit("}");
        }
        private void JFailureItem(FailureItem value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"command\":"); JCommandReference(value.Command);
            Emit(",\"lifecycleIdentity\":"); JStr(value.LifecycleIdentity);
            Emit(",\"kind\":"); JStr(value.Kind);
            Emit(",\"reason\":"); JStr(value.Reason);
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit("}");
        }
        private void JReviewFailureItemsPage(ReviewFailureItemsPage value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"status\":"); JStr(value.Status.ToString());
            Emit(",\"fault\":"); JStr(value.Fault.ToString());
            Emit(",\"reason\":"); JStr(value.Reason);
            Emit(",\"source\":"); JReviewSource(value.Source);
            Emit(",\"total\":"); JI64N(value.Total);
            Emit(",\"items\":");
            if (value.Items.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Items.Length; i++) { if (i > 0) Emit(","); JFailureItem(value.Items[i]); }
                Emit("]");
            }
            Emit(",\"after\":"); JStr(value.After);
            Emit("}");
        }
        private void JReviewAnswer(ReviewAnswer value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"status\":"); JStr(value.Status.ToString());
            Emit(",\"fault\":"); JStr(value.Fault.ToString());
            Emit(",\"reason\":"); JStr(value.Reason);
            Emit(",\"readiness\":"); JReadiness(value.Readiness);
            Emit(",\"overview\":"); JReviewOverview(value.Overview);
            Emit(",\"failureItems\":"); JReviewFailureItemsPage(value.FailureItems);
            Emit(",\"final\":"); JBool(value.Final);
            Emit("}");
        }
        private void WriteOverviewJson(OpenReviewRequest request, ReviewAnswer answer, int exit)
        {
            Emit("{\"schema\":\"mega.offline-review\",\"schemaVersion\":2,\"view\":\"overview\",\"request\":");
            JOpenReviewRequest(request);
            Emit(",\"entryExit\":"); JI32(exit);
            Emit(",\"answer\":");
            if (answer == null) Emit("null"); else JReviewAnswer(answer);
            Emit("}\n");
        }
        private void WriteOverviewText(OpenReviewRequest request, ReviewAnswer answer, int exit)
        {
            Emit("view: overview\n");
            Emit("entryExit: " + exit.ToString(CultureInfo.InvariantCulture) + "\n");
            if (answer == null) { Emit("answer: none\n"); return; }
            Emit("status: " + answer.Status.ToString() + " fault: " + answer.Fault.ToString()
                + " reason: " + TextOrDash(answer.Reason) + "\n");
            Emit("final: " + (answer.Final ? "true" : "false") + "\n");
            long? failureCount = answer.Overview == null || answer.Overview.Counts == null
                ? (long?)null : answer.Overview.Counts.FailureItems;
            Emit("failureItemsCount: " + (failureCount.HasValue
                ? failureCount.Value.ToString(CultureInfo.InvariantCulture) : "unknown") + "\n");
            if (answer.FailureItems != null && !answer.FailureItems.Items.IsDefault)
                for (int i = 0; i < answer.FailureItems.Items.Length; i++)
                {
                    FailureItem item = answer.FailureItems.Items[i];
                    Emit("  failure: " + TextOrDash(item.Kind) + " reason: " + TextOrDash(item.Reason)
                        + " lifecycle: " + TextOrDash(item.LifecycleIdentity) + "\n");
                }
        }

        private void JArtifactReference(ArtifactReference value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"binding\":"); JExecutionBinding(value.Binding);
            Emit(",\"role\":"); JStr(value.Role.ToString());
            Emit(",\"identity\":"); JStr(value.Identity);
            Emit(",\"representation\":"); JStr(value.Representation);
            Emit(",\"qualificationRule\":"); JStr(value.QualificationRule);
            Emit(",\"content\":"); JContentBinding(value.Content);
            Emit("}");
        }
        private void JReviewEvidenceRequest(ReviewEvidenceRequest value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"artifact\":"); JArtifactReference(value.Artifact);
            Emit(",\"offset\":"); JI64(value.Offset);
            Emit(",\"maximumBytes\":"); JI64(value.MaximumBytes);
            Emit("}");
        }
        private void WriteEvidenceJson(ReviewEvidenceRequest request, ReviewEvidenceAnswer answer,
            string outputPath, OutputWriteStatus? written, int exit)
        {
            Emit("{\"schema\":\"mega.offline-review\",\"schemaVersion\":2,\"view\":\"evidence\",\"request\":");
            JReviewEvidenceRequest(request);
            Emit(",\"entryExit\":"); JI32(exit);
            Emit(",\"answer\":");
            if (answer == null) { Emit("null"); Emit("}\n"); return; }
            Emit("{\"status\":"); JStr(answer.Status.ToString());
            Emit(",\"fault\":"); JStr(answer.Fault.ToString());
            Emit(",\"reason\":"); JStr(answer.Reason);
            Emit(",\"content\":"); JContentBinding(answer.Content);
            Emit(",\"offset\":"); JI64(answer.Offset);
            Emit(",\"byteCount\":"); if (answer.Bytes.IsDefault) Emit("null"); else JI64(answer.Bytes.Length);
            Emit(",\"wholeDigestMatched\":"); JBoolN(answer.WholeDigestMatched);
            Emit(",\"output\":{\"requestedPath\":"); JStr(outputPath);
            Emit(",\"writeStatus\":");
            if (written.HasValue) JStr(written.Value.ToString()); else Emit("null");
            Emit("}}");
            Emit("}\n");
        }
        private void WriteEvidenceText(ReviewEvidenceRequest request, ReviewEvidenceAnswer answer,
            string outputPath, OutputWriteStatus? written, int exit)
        {
            Emit("view: evidence\n");
            Emit("entryExit: " + exit.ToString(CultureInfo.InvariantCulture) + "\n");
            if (answer == null) { Emit("answer: none\n"); return; }
            Emit("status: " + answer.Status.ToString() + " fault: " + answer.Fault.ToString() + "\n");
            long? byteCount = answer.Bytes.IsDefault ? (long?)null : answer.Bytes.Length;
            Emit("byteCount: " + (byteCount.HasValue ? byteCount.Value.ToString(CultureInfo.InvariantCulture) : "unknown") + "\n");
            Emit("wholeDigestMatched: " + (answer.WholeDigestMatched.HasValue
                ? (answer.WholeDigestMatched.Value ? "true" : "false") : "unknown") + "\n");
            Emit("output: " + TextOrDash(outputPath) + " writeStatus: "
                + (written.HasValue ? written.Value.ToString() : "none") + "\n");
        }

        private void JReadSeriesRequest(ReadSeriesRequest value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"binding\":"); JExecutionBinding(value.Binding);
            Emit(",\"source\":"); JReviewSource(value.Source);
            Emit(",\"maximumItems\":"); JI32(value.MaximumItems);
            Emit(",\"maximumBytes\":"); JI64(value.MaximumBytes);
            Emit(",\"after\":"); JStr(value.After);
            Emit("}");
        }
        private void JProcessResources(ProcessResources value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"process\":"); JParticipantIdentity(value.Process);
            Emit(",\"cpuPercentOfMachine\":"); JMeasuredDouble("percent-of-machine", value.CpuPercentOfMachine);
            Emit(",\"processorTime\":"); JMeasuredTimeSpan("tick100ns", value.ProcessorTime);
            Emit(",\"privateBytes\":"); JMeasuredLong("byte", value.PrivateBytes);
            Emit(",\"ioReadBytes\":"); JMeasuredLong("byte", value.IoReadBytes);
            Emit(",\"ioWriteBytes\":"); JMeasuredLong("byte", value.IoWriteBytes);
            Emit("}");
        }
        private void JResourceSample(ResourceSample value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"tickId\":"); JStr(value.TickId);
            Emit(",\"cpuPercent\":"); JMeasuredDouble("percent-of-machine", value.CpuPercent);
            Emit(",\"cpuBusyTime\":"); JMeasuredTimeSpan("tick100ns", value.CpuBusyTime);
            Emit(",\"cpuCapacityTime\":"); JMeasuredTimeSpan("tick100ns", value.CpuCapacityTime);
            Emit(",\"memoryInUseBytes\":"); JMeasuredLong("byte", value.MemoryInUseBytes);
            Emit(",\"memoryAvailableBytes\":"); JMeasuredLong("byte", value.MemoryAvailableBytes);
            Emit(",\"freeDiskBytes\":"); JMeasuredLong("byte", value.FreeDiskBytes);
            Emit(",\"own\":");
            if (value.Own.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Own.Length; i++) { if (i > 0) Emit(","); JProcessResources(value.Own[i]); }
                Emit("]");
            }
            Emit(",\"observed\":"); JObservationTime(value.Observed);
            Emit("}");
        }
        private void JSeriesAnswer(SeriesAnswer value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"status\":"); JStr(value.Status.ToString());
            Emit(",\"fault\":"); JStr(value.Fault.ToString());
            Emit(",\"reason\":"); JStr(value.Reason);
            Emit(",\"source\":"); JReviewSource(value.Source);
            Emit(",\"samples\":");
            if (value.Samples.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Samples.Length; i++) { if (i > 0) Emit(","); JResourceSample(value.Samples[i]); }
                Emit("]");
            }
            Emit(",\"gaps\":");
            if (value.Gaps.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.Gaps.Length; i++) { if (i > 0) Emit(","); JGapFact(value.Gaps[i]); }
                Emit("]");
            }
            Emit(",\"after\":"); JStr(value.After);
            Emit("}");
        }
        private void WriteSeriesJson(ReadSeriesRequest request, SeriesAnswer answer, int exit)
        {
            Emit("{\"schema\":\"mega.offline-review\",\"schemaVersion\":2,\"view\":\"series\",\"request\":");
            JReadSeriesRequest(request);
            Emit(",\"entryExit\":"); JI32(exit);
            Emit(",\"answer\":");
            if (answer == null) Emit("null"); else JSeriesAnswer(answer);
            Emit("}\n");
        }
        private void WriteSeriesText(ReadSeriesRequest request, SeriesAnswer answer, int exit)
        {
            Emit("view: series\n");
            Emit("entryExit: " + exit.ToString(CultureInfo.InvariantCulture) + "\n");
            if (answer == null) { Emit("answer: none\n"); return; }
            Emit("status: " + answer.Status.ToString() + " fault: " + answer.Fault.ToString() + "\n");
            int sampleCount = answer.Samples.IsDefault ? 0 : answer.Samples.Length;
            int gapCount = answer.Gaps.IsDefault ? 0 : answer.Gaps.Length;
            Emit("samples: " + sampleCount.ToString(CultureInfo.InvariantCulture)
                + " gaps: " + gapCount.ToString(CultureInfo.InvariantCulture) + "\n");
            Emit("after: " + TextOrDash(answer.After) + "\n");
        }

        private void JReadReviewFailureItemsRequest(ReadReviewFailureItemsRequest value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"binding\":"); JExecutionBinding(value.Binding);
            Emit(",\"source\":"); JReviewSource(value.Source);
            Emit(",\"maximumItems\":"); JI32(value.MaximumItems);
            Emit(",\"maximumBytes\":"); JI64(value.MaximumBytes);
            Emit(",\"after\":"); JStr(value.After);
            Emit("}");
        }
        private void WriteFailuresJson(ReadReviewFailureItemsRequest request, ReviewFailureItemsPage answer, int exit)
        {
            Emit("{\"schema\":\"mega.offline-review\",\"schemaVersion\":2,\"view\":\"failures\",\"request\":");
            JReadReviewFailureItemsRequest(request);
            Emit(",\"entryExit\":"); JI32(exit);
            Emit(",\"answer\":");
            if (answer == null) Emit("null"); else JReviewFailureItemsPage(answer);
            Emit("}\n");
        }
        private void WriteFailuresText(ReadReviewFailureItemsRequest request, ReviewFailureItemsPage answer, int exit)
        {
            Emit("view: failures\n");
            Emit("entryExit: " + exit.ToString(CultureInfo.InvariantCulture) + "\n");
            if (answer == null) { Emit("answer: none\n"); return; }
            Emit("status: " + answer.Status.ToString() + " fault: " + answer.Fault.ToString() + "\n");
            Emit("total: " + (answer.Total.HasValue ? answer.Total.Value.ToString(CultureInfo.InvariantCulture) : "unknown") + "\n");
            int itemCount = answer.Items.IsDefault ? 0 : answer.Items.Length;
            Emit("items: " + itemCount.ToString(CultureInfo.InvariantCulture) + "\n");
            if (!answer.Items.IsDefault)
                for (int i = 0; i < answer.Items.Length; i++)
                {
                    FailureItem item = answer.Items[i];
                    Emit("  failure: " + TextOrDash(item.Kind) + " reason: " + TextOrDash(item.Reason)
                        + " lifecycle: " + TextOrDash(item.LifecycleIdentity) + "\n");
                }
            Emit("after: " + TextOrDash(answer.After) + "\n");
        }
    }
}
