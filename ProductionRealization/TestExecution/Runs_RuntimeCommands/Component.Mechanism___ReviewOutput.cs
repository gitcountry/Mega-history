//◆ Scope: Renders bounded plain and JSON output into an owned verified stage and publishes it.
using System;
using System.Threading;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal sealed partial class ReviewOutput : IReviewOutput
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use UTF-8 for native transfer.
        //◇   Because:    The offline review JSON grammar uses ASCII-safe JSON, so its encoded bytes are its ASCII
        //◇               bytes.
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false, true);
        private readonly IOperatorOutputFile _destination;
        private readonly string _stageRoot;
        private readonly int _bufferBytes;
        private readonly long _maximumOutputBytes;
        private readonly TimeProvider _time;

        private FileStream _stage;
        //◆ Invariant:    Hold the exact stage handle whose close failed until a later cleanup observes its release.
        private FileStream _owedClose;
        private string _stagePath;
        private OutputFormat _format;
        private MonotonicCut _cut;
        private CancellationToken _cancellation;
        private bool _began;
        private bool _capExceeded;
        private bool _writeFailed;
        //◆ Invariant:    Keep the one cut end this attempt observed, whether before its stage opened or during render.
        //◆               Complete answers from it rather than collapsing an ended cut into an unavailable stage.
        private CutEnd _endedThisAttempt;
        private long _written;
        private bool _completed;
        private bool _publishAttempted;
        private bool _publishFileAttempted;
        private long _completedLength;
        private string _completedDigest;
        //◆ Invariant:    The expected digest covers exactly the bytes Emit wrote. Verify by bounded readback of the one
        //◆               original handle.
        private SHA256Managed _writeHash;

        public ReviewOutput(string stageRoot, int bufferBytes, long maximumOutputBytes, TimeProvider time,
            IOperatorOutputFile destination)
        {
            if (string.IsNullOrEmpty(stageRoot)) throw new ArgumentException("stageRoot is required", "stageRoot");
            if (bufferBytes <= 0) throw new ArgumentOutOfRangeException("bufferBytes");
            if (maximumOutputBytes <= 0) throw new ArgumentOutOfRangeException("maximumOutputBytes");
            if (time == null) throw new ArgumentNullException("time");
            if (destination == null) throw new ArgumentNullException("destination");
            _destination = destination;
            _stageRoot = stageRoot;
            _bufferBytes = bufferBytes;
            _maximumOutputBytes = maximumOutputBytes;
            _time = time;
            _endedThisAttempt = CutEnd.None;
        }

        //◆ Invariant:    Open one stage per instance under a fresh unexposed name independent of the view text. Keep
        //◆               its read/write handle through verification and stdout publication.
        public OutputStageStatus Begin(string view, OutputFormat format, MonotonicCut cut, CancellationToken cancellation)
        {
            if (_began || string.IsNullOrEmpty(view)) return OutputStageStatus.Refused;
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None) { _endedThisAttempt = before; return Ended(before); }
            string path = Path.Combine(_stageRoot, "review-" + Guid.NewGuid().ToString("N") + ".stage");
            //◆ Invariant:    Readmit at the open itself: naming this attempt's fresh stage lies between the
            //◆               entry check and the submission.
            CutEnd beforeOpen = End(cut, cancellation);
            if (beforeOpen != CutEnd.None) { _endedThisAttempt = beforeOpen; return Ended(beforeOpen); }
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
            _written = 0;
            _capExceeded = false;
            _writeFailed = false;
            _endedThisAttempt = CutEnd.None;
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

        //◆ Invariant:    FinalWait uses Contract.Interface___RuntimeCommandLine.md's fixed report grammar in every
        //◆               view format.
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

        //◆ Duty:
        //◆   Actor:      Review output owner.
        //◆   Do:         Verify the whole stage through the Begin handle. A cap or cut fault during render removes the
        //◆               stage. Admit the flush, the rewind and each readback step against the original cut; a lapse
        //◆               at any of them removes the stage and refuses Verified. Answer a cut that ended before the
        //◆               stage opened with that end, and an actual stage-open denial as unavailable. A repeat after
        //◆               Verified returns the same length and digest without another read.
        public OutputStageStatus Complete(out long length, out string digest)
        {
            length = 0;
            digest = null;
            if (_completed) { length = _completedLength; digest = _completedDigest; return OutputStageStatus.Verified; }
            if (!_began)
                return _endedThisAttempt != CutEnd.None ? Ended(_endedThisAttempt) : OutputStageStatus.Unavailable;
            if (_writeFailed) { CleanupStage(); return OutputStageStatus.Unavailable; }
            if (_capExceeded) { CleanupStage(); return OutputStageStatus.Refused; }
            if (_endedThisAttempt != CutEnd.None)
            {
                CutEnd ended = _endedThisAttempt;
                CleanupStage();
                return Ended(ended);
            }
            if (_stage == null) return OutputStageStatus.Unavailable;
            long expected = _written;
            CutEnd beforeFlush = End(_cut, _cancellation);
            if (beforeFlush != CutEnd.None) { CleanupStage(); return Ended(beforeFlush); }
            try { _stage.Flush(true); }
            catch (IOException) { CleanupStage(); return OutputStageStatus.Unavailable; }
            _writeHash.TransformFinalBlock(new byte[0], 0, 0);
            string expectedDigest = HexText.Of(_writeHash.Hash);
            _writeHash.Dispose();
            _writeHash = null;
            CutEnd beforeRewind = End(_cut, _cancellation);
            if (beforeRewind != CutEnd.None) { CleanupStage(); return Ended(beforeRewind); }
            try { _stage.Seek(0, SeekOrigin.Begin); }
            catch (IOException) { CleanupStage(); return OutputStageStatus.Unavailable; }
            byte[] buffer = new byte[_bufferBytes];
            long verified = 0;
            string readbackDigest;
            using (var readback = new SHA256Managed())
            {
                while (verified < expected)
                {
                    CutEnd duringRead = End(_cut, _cancellation);
                    if (duringRead != CutEnd.None)
                    {
                        CleanupStage();
                        return Ended(duringRead);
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
                readbackDigest = HexText.Of(readback.Hash);
            }
            if (!string.Equals(readbackDigest, expectedDigest, StringComparison.Ordinal))
            {
                CleanupStage();
                return OutputStageStatus.Unavailable;
            }
            CutEnd afterRead = End(_cut, _cancellation);
            if (afterRead != CutEnd.None)
            {
                CleanupStage();
                return Ended(afterRead);
            }
            length = verified;
            digest = expectedDigest;
            _completedLength = verified;
            _completedDigest = expectedDigest;
            _completed = true;
            return OutputStageStatus.Verified;
        }

        //◆ Duty:
        //◆   Actor:      Review output owner.
        //◆   Do:         Publish only after Verified, using the same stage handle from its start. Latch the attempt
        //◆               before emitting any byte. Admit the rewind, the stdout open, every stage read, every stdout
        //◆               write and the final flush separately against the original cut, which Complete's earlier
        //◆               verdict cannot authorize. FailedOrPartial permits no second stdout document.
        public OutputPublishStatus Publish()
        {
            if (!_completed || _stage == null || _publishAttempted) return OutputPublishStatus.FailedOrPartial;
            _publishAttempted = true;
            if (End(_cut, _cancellation) != CutEnd.None) return OutputPublishStatus.FailedOrPartial;
            try
            {
                _stage.Seek(0, SeekOrigin.Begin);
                if (End(_cut, _cancellation) != CutEnd.None) return OutputPublishStatus.FailedOrPartial;
                using (Stream standardOutput = Console.OpenStandardOutput())
                {
                    byte[] buffer = new byte[_bufferBytes];
                    long remaining = _written;
                    while (remaining > 0)
                    {
                        if (End(_cut, _cancellation) != CutEnd.None) return OutputPublishStatus.FailedOrPartial;
                        int want = remaining < buffer.Length ? (int)remaining : buffer.Length;
                        int got = _stage.Read(buffer, 0, want);
                        if (got <= 0) return OutputPublishStatus.FailedOrPartial;
                        if (End(_cut, _cancellation) != CutEnd.None) return OutputPublishStatus.FailedOrPartial;
                        standardOutput.Write(buffer, 0, got);
                        remaining = remaining - got;
                    }
                    if (End(_cut, _cancellation) != CutEnd.None) return OutputPublishStatus.FailedOrPartial;
                    standardOutput.Flush();
                }
                return OutputPublishStatus.Published;
            }
            catch (IOException) { return OutputPublishStatus.FailedOrPartial; }
        }

        //◆ Invariant:    Admit the stage rewind against the original cut before lending the verified stream to the
        //◆               destination owner, which admits its own scratch write and move.
        public OutputWriteStatus PublishFile(string directory, string fileName)
        {
            if (!_completed || _stage == null || _publishFileAttempted) return OutputWriteStatus.Unavailable;
            _publishFileAttempted = true;
            CutEnd beforeRewind = End(_cut, _cancellation);
            if (beforeRewind != CutEnd.None) return EndedWrite(beforeRewind);
            try { _stage.Seek(0, SeekOrigin.Begin); }
            catch (IOException) { return OutputWriteStatus.Unavailable; }
            catch (UnauthorizedAccessException) { return OutputWriteStatus.Unavailable; }
            return _destination.CreateNew(directory, fileName, _stage, _written, _bufferBytes, _cut, _cancellation);
        }

        public OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            CleanupStage();
            return _owedClose == null && _stagePath == null ? OutputRetirement.Retired : OutputRetirement.Owed;
        }

        //◆ Precondition: Observe release of the stage handle before attempting path deletion, on the first cleanup and
        //◆               on every later retry.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the owed handle in the one stage slot instead of a separate retained list.
        //◇   Because:    Begin opens one stage per instance, so no second handle can be owed, and a parallel list let
        //◇               a later cleanup see no live stage and delete the path while this close was still owed.
        private void CleanupStage()
        {
            if (_stage != null) { _owedClose = _stage; _stage = null; }
            if (_writeHash != null) { _writeHash.Dispose(); _writeHash = null; }
            if (_owedClose != null)
            {
                if (!Closed(_owedClose)) return;
                _owedClose = null;
            }
            TryRemoveStagePath();
        }

        //◆ Invariant:    Keep the stage path owed for another Retire when deletion has not confirmed absence.
        private void TryRemoveStagePath()
        {
            if (_stagePath == null) return;
            try { File.Delete(_stagePath); }
            catch (DirectoryNotFoundException) { }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            _stagePath = null;
        }

        private static bool Closed(FileStream stream)
        {
            try { stream.Dispose(); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }
        private static OutputStageStatus Ended(CutEnd end)
        {
            return end == CutEnd.Withdrawn ? OutputStageStatus.Cancelled : OutputStageStatus.Expired;
        }
        private static OutputWriteStatus EndedWrite(CutEnd end)
        {
            return end == CutEnd.Withdrawn ? OutputWriteStatus.Cancelled : OutputWriteStatus.Expired;
        }

        //◆ Invariant:    Admit each stage write against the original cut and received output bound before submission.
        //◆               Refusal or expiry prevents further stage bytes.
        private void Emit(string text)
        {
            if (_stage == null || _writeFailed || _capExceeded || _endedThisAttempt != CutEnd.None) return;
            CutEnd end = End(_cut, _cancellation);
            if (end != CutEnd.None) { _endedThisAttempt = end; return; }
            byte[] bytes = Utf8NoBom.GetBytes(text);
            if (_written + bytes.Length > _maximumOutputBytes) { _capExceeded = true; return; }
            try { _stage.Write(bytes, 0, bytes.Length); }
            catch (IOException) { _writeFailed = true; return; }
            _writeHash.TransformBlock(bytes, 0, bytes.Length, null, 0);
            _written = _written + bytes.Length;
        }

        //◆ Invariant:    An unpaired surrogate uses the raw UTF16LE base64 fallback.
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

        //◆ Invariant:    Escape fields through Emit in chunks of one received-size owner buffer, independent of field
        //◆               length.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read unpaired UTF-16 code units as raw little-endian bytes.
        //◇   Because:    .NET Framework's Encoding.Unicode substitutes U+FFFD. Full chunks hold a multiple of three
        //◇               bytes so only the final partial chunk may add base64 padding.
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
            if (value.FailureTail > TimeSpan.Zero)
            {
                Emit(",\"failureTailTicks\":"); JI64(value.FailureTail.Ticks);
            }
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
            Emit(",\"failureVideoPolicyExclusions\":");
            if (value.FailureVideoPolicyExclusions.IsDefault) Emit("null");
            else
            {
                Emit("[");
                for (int i = 0; i < value.FailureVideoPolicyExclusions.Length; i++)
                {
                    if (i > 0) Emit(",");
                    JStr(value.FailureVideoPolicyExclusions[i].ToString());
                }
                Emit("]");
            }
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
        private static string TextCount<T>(ImmutableArray<T> values, bool established)
        {
            return established && !values.IsDefault
                ? values.Length.ToString(CultureInfo.InvariantCulture) : "unknown";
        }

        private void WriteSourceText(ReviewSource source)
        {
            if (source == null) { Emit("source: unknown\n"); return; }
            WritePrefixText("commands", source.Commands);
            WritePrefixText("evidence", source.Evidence);
            if (source.OperationalCommands != null)
                WritePrefixText("operationalCommands", source.OperationalCommands);
        }

        private void WritePrefixText(string name, RecordPrefix prefix)
        {
            Emit("source " + name + ": ");
            if (prefix == null) { Emit("unknown\n"); return; }
            Emit(TextOrDash(prefix.SourceId) + " end: " + prefix.End.ToString(CultureInfo.InvariantCulture)
                + " chain: " + TextOrDash(prefix.ChainDigest) + "\n");
        }
        private void WriteLocateText(LocateRequest request, LocateAnswer answer, int exit)
        {
            Emit("view: locate\n");
            Emit("entryExit: " + exit.ToString(CultureInfo.InvariantCulture) + "\n");
            if (answer == null) { Emit("answer: none\n"); return; }
            Emit("status: " + answer.Status.ToString() + "\n");
            bool established = answer.Status == LocateStatus.Page || answer.Status == LocateStatus.Partial;
            Emit("items: " + TextCount(answer.Items, established) + "\n");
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
            //◆ Invariant:    Render the copyable --after token from Contract.Interface___RuntimeCommandLine.md with
            //◆               the CleanSoFar prefix and exact
            //◆               AfterFolder code units.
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
            Emit(",\"recordedValue\":"); Emit("\"" + FormatDouble(value.Value) + "\"");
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
        //◆ Invariant:    Render the exact declared selection in order. Attribute and predicate text fields retain null
        //◆               for actual absence so the query can be identified.
        private void JBrowserReadSelection(BrowserReadSelection value)
        {
            if (value == null) { Emit("null"); return; }
            Emit("{\"kind\":"); JStr(value.Kind.ToString());
            Emit(",\"keyColumn\":"); JStr(value.KeyColumn);
            Emit(",\"rowKey\":"); JStr(value.RowKey);
            Emit(",\"keyElement\":"); JStr(value.KeyElement);
            Emit(",\"columns\":"); JStringArray(value.Columns);
            Emit(",\"attributeName\":"); JStr(value.AttributeName);
            Emit(",\"probeValue\":"); JStr(value.ProbeValue);
            Emit(",\"probeText\":"); JStr(value.ProbeText);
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
            //◆ Invariant:    Render the frozen single-observation flag, comparison rule and polarity, retaining null
            //◆               under the document rule.
            Emit(",\"singleObservation\":"); JBool(value.SingleObservation);
            Emit(",\"match\":"); JStr(value.Match.ToString());
            Emit(",\"negated\":"); JBool(value.Negated);
            //◆ Invariant:    Render an expected-pattern vector only when the row states one. Keep its positional
            //◆               alignment even when no cell was observed. Its absence is one of the two exceptions to
            //◆               retained nulls.
            if (!value.ExpectedPatternFlags.IsDefault)
            {
                Emit(",\"expectedPatternFlags\":[");
                for (int i = 0; i < value.ExpectedPatternFlags.Length; i++)
                {
                    if (i > 0) Emit(",");
                    JBool(value.ExpectedPatternFlags[i]);
                }
                Emit("]");
            }
            //◆ Invariant:    Render a declared request only when the row states one: method, origin, path, expected
            //◆               status, close ticks and its body paths, never their expected values. Like the pattern
            //◆               vector, its absence is not a retained null.
            ExpectedRequest declared = value.ExpectedRequest;
            if (declared != null)
            {
                Emit(",\"expectedRequest\":{\"method\":"); JStr(declared.Method);
                Emit(",\"origin\":"); JStr(declared.Origin);
                Emit(",\"path\":"); JStr(declared.Path);
                Emit(",\"status\":"); JI32(declared.Status);
                Emit(",\"closeAfterTicks\":"); JI64(declared.CloseAfter.Ticks);
                Emit(",\"bodyFields\":[");
                for (int i = 0; i < declared.BodyFields.Length; i++)
                {
                    if (i > 0) Emit(",");
                    JStr(declared.BodyFields[i]);
                }
                Emit("]}");
            }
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
        //◆ Invariant:    Render the position with its stream so a bare coordinate cannot imply a common position across
        //◆               streams.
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
            //◆ BoundInference:
            //◆   From:       Null origin.
            //◆   Warrants:   The row establishes no origin. Source text and output version supply no substitute.
            Emit(",\"origin\":"); JStr(value.Origin == null ? null : value.Origin.Value.ToString());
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
            //◆ Invariant:    Render the operational bound beside the stable pair, including null, to identify the
            //◆               actual prefix behind the folded publication facts.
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
            bool established = answer.Status == ReviewStatus.Found || answer.Status == ReviewStatus.Partial;
            Emit("timeline: " + TextCount(answer.Timeline, established)
                + " index: " + TextCount(answer.Index, established)
                + " jobs: " + TextCount(answer.Jobs, established)
                + " triggers: " + TextCount(answer.Triggers, established)
                + " gaps: " + TextCount(answer.Gaps, established)
                + " unknownExcluded: " + (established
                    ? answer.UnknownExcluded.ToString(CultureInfo.InvariantCulture) : "unknown") + "\n");
            WriteSourceText(answer.Source);
            //◆ Invariant:    Render each position qualified by its own stream.
            if (!answer.Timeline.IsDefault)
                for (int i = 0; i < answer.Timeline.Length; i++)
                {
                    TimelineEntry entry = answer.Timeline[i];
                    Emit("  timeline: " + entry.Stream.ToString() + "#"
                        + entry.Position.ToString(CultureInfo.InvariantCulture) + "\n");
                    if (entry.Diagnostics != null)
                        Emit("    coverage: received=" + entry.Diagnostics.Received.ToString(CultureInfo.InvariantCulture)
                            + " dropped=" + entry.Diagnostics.Dropped.ToString(CultureInfo.InvariantCulture)
                            + " droppedBytes=" + entry.Diagnostics.DroppedBytes.ToString(CultureInfo.InvariantCulture)
                            + " countsExact=" + (entry.Diagnostics.CountsExact ? "true" : "false")
                            + " callbacksActing=" + entry.Diagnostics.CallbacksActing.ToString(CultureInfo.InvariantCulture)
                            + "\n");
                }
            WriteGapLines(answer.Gaps);
            if (!answer.Index.IsDefault)
                for (int i = 0; i < answer.Index.Length; i++)
                {
                    IndexEntry entry = answer.Index[i];
                    QualifiedArtifact artifact = entry.Artifact;
                    if (artifact == null || artifact.Content == null) continue;
                    Emit("  artifact: " + TextOrDash(artifact.ArtifactId) + " role: " + entry.Role.ToString()
                        + " representation: " + TextOrDash(artifact.Representation)
                        + " rule: " + TextOrDash(artifact.QualificationRule)
                        + " length: " + artifact.Content.Length.ToString(CultureInfo.InvariantCulture)
                        + " sha256: " + TextOrDash(artifact.Content.Sha256) + "\n");
                }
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
            WriteSourceText(answer.Overview == null ? null : answer.Overview.Source);
            if (answer.Readiness != null)
            {
                Emit("readiness: " + answer.Readiness.Kind.ToString()
                    + " pendingJobs: " + TextCount(answer.Readiness.PendingJobs,
                        answer.Readiness.Kind == ReadinessKind.TerminalPendingWork
                            || answer.Readiness.Kind == ReadinessKind.Published) + "\n");
                if (!answer.Readiness.PendingJobs.IsDefault)
                    for (int i = 0; i < answer.Readiness.PendingJobs.Length; i++)
                    {
                        PendingJob job = answer.Readiness.PendingJobs[i];
                        Emit("  pending job: " + TextOrDash(job.JobId) + " standing: " + job.Standing.ToString()
                            + " reason: " + TextOrDash(job.Reason) + "\n");
                    }
            }
            long? failureCount = answer.Overview == null || answer.Overview.Counts == null
                ? (long?)null : answer.Overview.Counts.FailureItems;
            CompletenessAssessment completeness = answer.Overview?.Completeness;
            if (completeness != null)
            {
                if (!completeness.Items.IsDefault)
                    foreach (CoverageItem item in completeness.Items)
                    {
                        if (item.Source != EvidenceSourceKind.FailureVideo) continue;
                        Emit("failure video (" + item.TriggerClass.ToString() + "): " + item.Standing.ToString() + "\n");
                        if (item.Reason != null)
                            Emit("  " + item.Reason + "\n");
                        else if (item.Standing == CoverageStanding.Complete && item.Present.GetValueOrDefault() > 0)
                            Emit("  Requested footage: no uncovered intervals recorded.\n");
                    }
                if (completeness.FailureVideoPolicyExclusions.IsDefault)
                    Emit("failure video policy exclusions: unknown\n");
                else
                    foreach (TriggerClass triggerClass in completeness.FailureVideoPolicyExclusions)
                        Emit("Ordinary command class " + triggerClass.ToString() + ": no video owed by policy\n");
            }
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
            bool established = answer.Status == ReviewStatus.Found || answer.Status == ReviewStatus.Partial;
            Emit("samples: " + TextCount(answer.Samples, established)
                + " gaps: " + TextCount(answer.Gaps, established) + "\n");
            WriteGapLines(answer.Gaps);
            Emit("after: " + TextOrDash(answer.After) + "\n");
        }

        private void WriteGapLines(ImmutableArray<GapFact> gaps)
        {
            if (gaps.IsDefault) return;
            //◆ BoundInference:
            //◆   From:       Plain unknown origin.
            //◆   Warrants:   The rendered row establishes no origin.
            //◆   LeavesOpen: Whether the record ever supplied one.
            foreach (GapFact gap in gaps)
                Emit("  gap: " + TextOrDash(gap.Identity) + " kind: " + gap.Kind.ToString()
                    + " origin: " + (gap.Origin == null ? "unknown" : gap.Origin.Value.ToString()) + "\n");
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
            bool established = answer.Status == ReviewStatus.Found || answer.Status == ReviewStatus.Partial;
            Emit("items: " + TextCount(answer.Items, established) + "\n");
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
