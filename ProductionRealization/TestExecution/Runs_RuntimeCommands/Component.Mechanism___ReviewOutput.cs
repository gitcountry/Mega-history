// ◆ Explicit V1 encoding and exclusive complete-document staging; retrieval stays with Entry.
using System;
using System.Buffers;
using System.Collections.Immutable;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] FORMAT-JSON-V1 is written from the original typed values, without object discovery or a
    //   document-sized string/array. One instance owns at most one measurement or one fresh exclusive stage.
    //   The same encoding establishes the exact stage length/digest, rather than a separate size estimator.
    //   Buffer sizes are explicit composition inputs; source DTOs retained by Entry are additional caller state.
    //   The default BCL JavaScript encoder receives bounded spans only. ASCII escapes preserve JSON under inherited
    //   Windows console encodings; malformed UTF16 keeps the whole original value's exact LE base64 representation.
    internal sealed class ReviewOutput : IReviewOutput
    {
        private readonly int _segmentCharacters;
        private readonly int _copyBufferBytes;
        private readonly char[] _characters;
        private readonly byte[] _bytes;
        private JsonTokens _writer;
        private FileStream _stage;
        private SHA256 _hash;
        private long _length;
        private long? _expectedBytes;
        private string _expectedDigest;
        private bool _complete;
        private bool _outputAttempted;
        private bool _active;
        private readonly bool _json;
        private readonly long _maximumTransientBytes;
        private readonly long _fixedBytes;
        private long _callerBytes;
        private long _stageBytes;

        internal ReviewOutput(bool json, int segmentCharacters, int copyBufferBytes, long maximumTransientBytes)
        {
            // [Constraint] segmentCharacters>=3 keeps base64 parts nonempty; copyBufferBytes>=4 lets surrogate
            //   backoff advance. The 6*segment buffers cover escaped text and UTF16LE/base64 parts.
            if (segmentCharacters < 3 || copyBufferBytes < 4)
                throw new ArgumentException("positive fixed output buffers required");
            int escaped = checked(segmentCharacters * 6);
            // [Constraint] Logical source-derived managed storage: this owner's152-byte carrier, explicit encoding
            //   arrays, FileStream's configured buffer, JsonTokens'72-byte carrier/three64-element arrays, visible
            //   digest conversion workspace and one scalar time/enum workspace. No opaque provider/native size is
            //   invented. SHA256/FileStream/path-provider physical qualification remains separately owed.
            _fixedBytes = checked(152 + FactValueText.TextBytes(escaped) + ByteArrayBytes(Math.Max(escaped, copyBufferBytes))
                + ByteArrayBytes(copyBufferBytes) + 72 + 3 * ByteArrayBytes(64)
                + 2 * (ByteArrayBytes(0) + ByteArrayBytes(32) + FactValueText.TextBytes(95) + 2 * FactValueText.TextBytes(64))
                + FactValueText.TextBytes(64) + FactValueText.InstantPeakBytes
                + 40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters));
            FactValueText.Require(_fixedBytes, maximumTransientBytes);
            _maximumTransientBytes = maximumTransientBytes;
            _segmentCharacters = segmentCharacters; _copyBufferBytes = copyBufferBytes;
            _json = json;
            _characters = new char[escaped]; _bytes = new byte[Math.Max(escaped, copyBufferBytes)];
        }

        public bool OutputAttempted { get { return _outputAttempted; } }
        public bool IsJson { get { return _json; } }

        public void ReportFailure(string reason)
        {
            try { Console.Error.WriteLine("mega: refused: " + reason); }
            catch (Exception) { }
        }

        public void ReserveCaller(long maximumBytes)
        {
            if (_active || _stage != null || _outputAttempted) throw new InvalidOperationException("source reservation must precede reading/rendering");
            if (maximumBytes < 0) throw new ArgumentException("nonnegative prospective caller graph required");
            FactValueText.Require(checked(_fixedBytes + maximumBytes), _maximumTransientBytes);
            _callerBytes = maximumBytes;
        }

        private long FormatterBytes { get { return checked(_maximumTransientBytes - _fixedBytes - _callerBytes - _stageBytes); } }
        private static long ByteArrayBytes(int count) { return checked(32 + (count + 7L) / 8 * 8); }

        public void Begin(long? measuredBytes, string measuredDigest)
        {
            if (_active || _stage != null || _hash != null || _outputAttempted)
                throw new InvalidOperationException("a document is already owned or stdout was attempted");
            if (measuredBytes.HasValue != (measuredDigest != null) || measuredBytes < 0)
                throw new ArgumentException("measurement length and digest must be supplied together");
            _expectedBytes = measuredBytes; _expectedDigest = measuredDigest; _length = 0; _complete = false;
            try
            {
                string path = null;
                if (measuredBytes.HasValue)
                {
                    string directory = Path.GetTempPath();
                    // [Constraint] The supplied provider directory is an incoming value, not a derived encoded-byte
                    //   ceiling. Admit every known new name/path copy before constructing it; retain the conservative
                    //   charge through actual stage disposal. The provider's incoming/opaque allocation is not claimed.
                    long pathBytes = checked(FactValueText.TextBytes(directory.Length) + FactValueText.TextBytes(32)
                        + FactValueText.TextBytes(49) + FactValueText.TextBytes(checked(directory.Length + 50)) + FactValueText.ArrayBytes(3));
                    // [Constraint] Encoded stage storage is charged ADDITIONALLY at its measured length; it is not
                    //   a decoded graph/heap bound. The one allowance covers both managed transients and owned stage
                    //   bytes, and no create-new stage starts until the whole expected document can be reserved.
                    long stageBytes = checked(pathBytes + measuredBytes.Value);
                    FactValueText.Require(stageBytes, FormatterBytes);
                    _stageBytes = stageBytes;
                    path = Path.Combine(directory, "mega-review-" + Guid.NewGuid().ToString("N") + ".json");
                }
                _hash = SHA256.Create();
                if (measuredBytes.HasValue)
                {
                    _stage = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                        _copyBufferBytes, FileOptions.SequentialScan | FileOptions.DeleteOnClose);
                }
                _writer = _json ? new JsonTokens(this) : null; _active = true;
            }
            catch { Abandon(); throw; }
        }

        public void Complete(out long bytes, out string digest)
        {
            if (!_active || _json && (_writer == null || !_writer.IsComplete)) throw new InvalidOperationException("incomplete review document");
            if (_json) WriteAscii("\r\n"); else WriteText("\r\n");
            _hash.TransformFinalBlock(new byte[0], 0, 0);
            digest = BitConverter.ToString(_hash.Hash).Replace("-", "").ToLowerInvariant(); bytes = _length;
            if (_expectedBytes.HasValue && (bytes != _expectedBytes.Value || !string.Equals(digest, _expectedDigest, StringComparison.Ordinal)))
                throw new InvalidDataException("the measured source encoding changed before publication");
            if (_stage != null)
            {
                _stage.Flush();
                if (_stage.Length != bytes) throw new InvalidDataException("the staged document length changed");
                _stage.Position = 0; _hash.Initialize();
                int read; long retained = 0;
                while ((read = _stage.Read(_bytes, 0, _copyBufferBytes)) != 0)
                { retained = checked(retained + read); _hash.TransformBlock(_bytes, 0, read, null, 0); }
                _hash.TransformFinalBlock(new byte[0], 0, 0);
                string stagedDigest = BitConverter.ToString(_hash.Hash).Replace("-", "").ToLowerInvariant();
                if (retained != bytes || !string.Equals(stagedDigest, digest, StringComparison.Ordinal))
                    throw new InvalidDataException("the staged document bytes changed");
            }
            _hash.Dispose(); _hash = null; _writer = null; _active = false;
            _complete = _stage != null;
        }

        public void Publish()
        {
            if (_stage == null || !_complete || _outputAttempted) throw new InvalidOperationException("no complete staged document");
            _stage.Position = 0;
            if (!_json) { PublishText(); return; }
            Stream output = Console.OpenStandardOutput();
            int read;
            while ((read = _stage.Read(_bytes, 0, _copyBufferBytes)) != 0)
            {
                // [Constraint] Write may publish a prefix before throwing. Set this before the first attempt.
                _outputAttempted = true;
                output.Write(_bytes, 0, read);
            }
            output.Flush();
        }

        private void PublishText()
        {
            int held = 0;
            int chunk = (int)Math.Min(_copyBufferBytes, 2L * _characters.Length);
            while (true)
            {
                int read = _stage.Read(_bytes, held, chunk - held);
                if (read == 0) { if (held != 0) throw new InvalidDataException("odd UTF16 stage"); break; }
                int total = held + read, completeBytes = total - total % 2;
                if (completeBytes >= 2 && _stage.Position < _stage.Length &&
                    char.IsHighSurrogate((char)(_bytes[completeBytes - 2] | _bytes[completeBytes - 1] << 8)))
                    completeBytes -= 2;
                int count = completeBytes / 2;
                for (int i = 0; i < count; i++) _characters[i] = (char)(_bytes[2 * i] | _bytes[2 * i + 1] << 8);
                held = total - completeBytes;
                for (int i = 0; i < held; i++) _bytes[i] = _bytes[completeBytes + i];
                if (count != 0) { _outputAttempted = true; Console.Out.Write(_characters, 0, count); }
            }
            Console.Out.Flush();
        }

        public void Abandon()
        {
            _writer = null; _complete = false; _active = false;
            try { if (_hash != null) { _hash.Dispose(); _hash = null; } }
            finally { if (_stage != null) { _stage.Dispose(); _stage = null; } _stageBytes = 0; }
        }

        private void WriteAscii(string text)
        {
            for (int from = 0; from < text.Length;)
            {
                int count = Math.Min(text.Length - from, _bytes.Length);
                for (int i = 0; i < count; i++)
                { char c = text[from + i]; if (c > 127) throw new InvalidDataException("non-ASCII token"); _bytes[i] = (byte)c; }
                WriteBytes(count); from += count;
            }
        }
        private void WriteCharacters(int count)
        {
            for (int i = 0; i < count; i++)
            { char c = _characters[i]; if (c > 127) throw new InvalidDataException("encoder did not escape Unicode"); _bytes[i] = (byte)c; }
            WriteBytes(count);
        }
        private void WriteBytes(int count)
        {
            long next = checked(_length + count);
            if (_expectedBytes.HasValue && next > _expectedBytes.Value) throw new IOException("document exceeds its measured stage reservation");
            if (_stage != null) _stage.Write(_bytes, 0, count);
            _hash.TransformBlock(_bytes, 0, count, null, 0); _length = next;
        }

        private void WriteText(ImmutableArray<string> parts)
        { for (int i = 0; i < parts.Length; i++) WriteText(parts[i]); }
        private void WriteText(string text)
        {
            if (text == null) return;
            for (int from = 0; from < text.Length;)
            {
                int count = Math.Min(_segmentCharacters, text.Length - from);
                for (int i = 0; i < count; i++) { char c = text[from + i]; _bytes[2 * i] = (byte)c; _bytes[2 * i + 1] = (byte)(c >> 8); }
                WriteBytes(count * 2); from += count;
            }
        }

        public void LocateStart(LocateRequest request, LocateAnswer answer, int exit)
        {
            if (!_json) { WriteText(ReviewText.LocateStart(answer, FormatterBytes)); return; }
            JsonTokens writer = _writer; Begin(writer, "locate");
            writer.WritePropertyName("request"); WriteLocateRequest(writer, request); writer.WriteNumber("entryExit", exit);
            writer.WritePropertyName("answer");
            if (answer == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject(); writer.WriteString("status", answer.Status.ToString()); writer.WritePropertyName("items");
            if (answer.Items.IsDefault) writer.WriteNullValue(); else writer.WriteStartArray();
        }
        public void LocatedStart(LocatedExecution value, bool failureItemsPresent)
        {
            if (!_json) { WriteText(ReviewText.Located(value, FormatterBytes)); return; }
            JsonTokens writer = _writer;
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject(); writer.WritePropertyName("item"); WriteCatalogItem(writer, value.Item);
            writer.WritePropertyName("readiness"); ReadinessStart(writer, value.Readiness, failureItemsPresent);
        }
        public void LocatedEnd(LocatedExecution value, bool failureItemsPresent)
        {
            if (!_json) return;
            if (value == null) return;
            ReadinessEnd(_writer, value.Readiness, failureItemsPresent); _writer.WriteEndObject();
        }
        public void LocateEnd(LocateAnswer answer)
        {
            if (!_json) { WriteText(ReviewText.LocateEnd(answer, FormatterBytes)); return; }
            if (answer != null)
            {
                if (!answer.Items.IsDefault) _writer.WriteEndArray();
                _writer.WritePropertyName("traversalComplete"); _writer.WriteBooleanValue(answer.TraversalComplete);
                _writer.WritePropertyName("continuation"); WriteCatalogContinuation(_writer, answer.Continuation); _writer.WriteEndObject();
            }
            _writer.WriteEndObject();
        }
        public void OverviewStart(OpenReviewRequest request, ReviewAnswer answer, int exit, bool failureItemsPresent)
        {
            if (!_json) { WriteText(ReviewText.OverviewStart(answer, FormatterBytes)); return; }
            JsonTokens writer = _writer; Begin(writer, "overview");
            writer.WritePropertyName("request"); WriteOpenReviewRequest(writer, request); writer.WriteNumber("entryExit", exit);
            writer.WritePropertyName("answer");
            if (answer == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject(); writer.WriteString("status", answer.Status.ToString()); writer.WritePropertyName("readiness");
            ReadinessStart(writer, answer.Readiness, failureItemsPresent);
        }
        public void OverviewSpine(ReviewAnswer answer, bool failureItemsPresent, bool coveragePresent)
        {
            if (!_json) { WriteText(ReviewText.OverviewSpine(answer, FormatterBytes)); return; }
            if (answer == null) return;
            JsonTokens writer = _writer; ReadinessEnd(writer, answer.Readiness, failureItemsPresent);
            writer.WritePropertyName("overview");
            ReviewOverview value = answer.Overview;
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject(); writer.WritePropertyName("spine");
            ExecutionSpine spine = value.Spine;
            if (spine == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject(); writer.WritePropertyName("executionId"); WriteText(writer, spine.ExecutionId);
            writer.WritePropertyName("externalReferences"); WriteExternalReferences(writer, spine.ExternalReferences);
            writer.WritePropertyName("terminal"); WriteTerminalSnapshot(writer, spine.Terminal);
            writer.WritePropertyName("series"); WriteSampleSeriesReference(writer, spine.Series);
            writer.WritePropertyName("policy"); WriteFrozenPolicyResolution(writer, spine.Policy);
            writer.WriteString("completeness", spine.Completeness.ToString()); writer.WritePropertyName("coverageLimits");
            if (coveragePresent) writer.WriteStartArray(); else writer.WriteNullValue();
        }
        public void OverviewEnd(ReviewAnswer answer, bool coveragePresent)
        {
            if (!_json) { WriteText(ReviewText.OverviewEnd(answer, FormatterBytes)); return; }
            JsonTokens writer = _writer;
            if (answer != null)
            {
                ReviewOverview value = answer.Overview;
                if (value != null)
                {
                    if (value.Spine != null) { if (coveragePresent) writer.WriteEndArray(); writer.WriteEndObject(); }
                    writer.WritePropertyName("counts"); WriteReviewCounts(writer, value.Counts);
                    writer.WritePropertyName("sourceManifestDigest"); WriteText(writer, value.SourceManifestDigest);
                    writer.WritePropertyName("foundationDigest"); WriteText(writer, value.FoundationDigest); writer.WriteEndObject();
                }
                writer.WritePropertyName("live"); WriteLiveSummary(writer, answer.Live);
                writer.WritePropertyName("final"); writer.WriteBooleanValue(answer.Final); writer.WriteEndObject();
            }
            writer.WriteEndObject();
        }
        public void FailureItems(ReviewFailureItemsPage page)
        { if (_json) foreach (EvidenceReference item in page.Items) WriteEvidenceReference(_writer, item); }
        public void Coverage(ReviewCoveragePage page)
        { if (_json) foreach (string limit in page.CoverageLimits) WriteText(_writer, limit); else WriteText(ReviewText.Coverage(page, FormatterBytes)); }
        public void RowsStart(ReadReviewRequest request, ReviewSlice answer, int exit)
        {
            if (!_json) { WriteText(ReviewText.RowsStart(answer, FormatterBytes)); return; }
            JsonTokens writer = _writer; Begin(writer, "rows");
            writer.WritePropertyName("request"); WriteReadReviewRequest(writer, request); writer.WriteNumber("entryExit", exit);
            writer.WritePropertyName("answer");
            if (answer == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject(); writer.WriteString("status", answer.Status.ToString());
            writer.WritePropertyName("applied"); WriteReviewFilter(writer, answer.Applied);
            writer.WritePropertyName("final"); writer.WriteBooleanValue(answer.Final); writer.WritePropertyName("timeline");
            if (answer.Timeline.IsDefault) writer.WriteNullValue();
            else { writer.WriteStartArray(); foreach (TimelineEntry row in answer.Timeline) WriteTimelineEntry(writer, row); writer.WriteEndArray(); }
            writer.WritePropertyName("index"); if (answer.Index.IsDefault) writer.WriteNullValue(); else writer.WriteStartArray();
        }
        public void IndexStart(IndexEntry value, bool usesPresent)
        {
            if (!_json) { WriteText(ReviewText.IndexStart(value, FormatterBytes)); return; }
            JsonTokens writer = _writer;
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject(); writer.WritePropertyName("item"); WriteEvidenceReference(writer, value.Item);
            writer.WritePropertyName("producer"); WriteProducerRef(writer, value.Producer);
            writer.WritePropertyName("occurrence"); WriteSourceOccurrence(writer, value.Occurrence);
            writer.WritePropertyName("uses"); if (usesPresent) writer.WriteStartArray(); else writer.WriteNullValue();
        }
        public void ItemUses(ReviewItemUsesPage page)
        { if (_json) foreach (ItemUse use in page.ItemUses) WriteItemUse(_writer, use); else WriteText(ReviewText.ItemUses(page, FormatterBytes)); }
        public void IndexEnd(IndexEntry value, bool usesPresent)
        {
            if (!_json) { WriteText("\r\n"); return; }
            if (value == null) return;
            if (usesPresent) _writer.WriteEndArray();
            _writer.WriteString("payload", value.Payload.ToString()); _writer.WritePropertyName("reviewCopy");
            _writer.WriteBooleanValue(value.ReviewCopy); _writer.WriteEndObject();
        }
        public void RowsEnd(ReviewSlice answer)
        {
            if (!_json) { WriteText(ReviewText.RowsEnd(answer, FormatterBytes)); return; }
            JsonTokens writer = _writer;
            if (answer != null)
            {
                if (!answer.Index.IsDefault) writer.WriteEndArray();
                writer.WritePropertyName("jobs");
                if (answer.Jobs.IsDefault) writer.WriteNullValue();
                else { writer.WriteStartArray(); foreach (SealedJob row in answer.Jobs) WriteSealedJob(writer, row); writer.WriteEndArray(); }
                writer.WritePropertyName("triggers");
                if (answer.Triggers.IsDefault) writer.WriteNullValue();
                else { writer.WriteStartArray(); foreach (TriggerFact row in answer.Triggers) WriteTriggerFact(writer, row); writer.WriteEndArray(); }
                writer.WritePropertyName("gaps");
                if (answer.Gaps.IsDefault) writer.WriteNullValue();
                else { writer.WriteStartArray(); foreach (EvidenceGap row in answer.Gaps) WriteEvidenceGap(writer, row); writer.WriteEndArray(); }
                writer.WriteNumber("unknownExcluded", answer.UnknownExcluded); writer.WritePropertyName("continuation");
                WriteText(writer, answer.Continuation); writer.WriteEndObject();
            }
            writer.WriteEndObject();
        }
        public void Series(ReadSeriesRequest request, SeriesAnswer answer, int exit)
        {
            if (!_json) { WriteText(ReviewText.SeriesPage(answer, request.FromIndex, FormatterBytes)); return; }
            Begin(_writer, "series"); _writer.WritePropertyName("request"); WriteReadSeriesRequest(_writer, request);
            _writer.WriteNumber("entryExit", exit); _writer.WritePropertyName("answer"); WriteSeriesAnswer(_writer, answer); _writer.WriteEndObject();
        }
        public void Evidence(ReviewEvidenceRequest request, ReviewEvidenceAnswer answer, string outputPath,
            bool? referenceMatched, bool? wholeItemDigestMatched, OperatorOutputWrite? written, int exit)
        {
            if (!_json) { WriteText(ReviewText.Evidence(answer, FormatterBytes)); return; }
            JsonTokens writer = _writer; Begin(writer, "evidence"); writer.WritePropertyName("request"); WriteReviewEvidenceRequest(writer, request);
            writer.WriteNumber("entryExit", exit); writer.WritePropertyName("answer");
            if (answer == null) writer.WriteNullValue();
            else
            {
                writer.WriteStartObject(); writer.WriteString("status", answer.Status.ToString()); writer.WritePropertyName("bytes");
                if (answer.Bytes.IsDefault) writer.WriteNullValue();
                else
                {
                    writer.WriteStartObject(); writer.WritePropertyName("length"); WriteLong(writer, answer.Bytes.Length);
                    writer.WritePropertyName("file"); WriteText(writer, written == OperatorOutputWrite.Written ? outputPath : null); writer.WriteEndObject();
                }
                writer.WritePropertyName("sha256"); WriteText(writer, answer.Sha256); writer.WriteString("unavailable", answer.Unavailable.ToString()); writer.WriteEndObject();
            }
            writer.WritePropertyName("output"); writer.WriteStartObject(); writer.WritePropertyName("requestedPath"); WriteText(writer, outputPath);
            writer.WritePropertyName("referenceMatched"); WriteNullableFlag(writer, referenceMatched);
            writer.WritePropertyName("wholeItemDigestMatched"); WriteNullableFlag(writer, wholeItemDigestMatched);
            writer.WritePropertyName("write"); if (written.HasValue) writer.WriteStringValue(written.Value.ToString()); else writer.WriteNullValue();
            writer.WriteEndObject(); writer.WriteEndObject();
        }
        public void Error(string view, string stage, string reason, int exit)
        {
            Begin(_writer, view); _writer.WriteNull("request"); _writer.WriteNumber("entryExit", exit); _writer.WriteNull("answer");
            _writer.WritePropertyName("error"); _writer.WriteStartObject(); _writer.WriteString("stage", stage); _writer.WriteString("reason", reason);
            _writer.WriteEndObject(); _writer.WriteEndObject();
        }
        private static void ReadinessStart(JsonTokens writer, Readiness value, bool failureItemsPresent)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject(); writer.WriteString("kind", value.Kind.ToString()); writer.WritePropertyName("pending");
            if (value.Pending.IsDefault) writer.WriteNullValue();
            else { writer.WriteStartArray(); foreach (PendingWorkReason pending in value.Pending) writer.WriteStringValue(pending.ToString()); writer.WriteEndArray(); }
            writer.WritePropertyName("pendingJobs");
            if (value.PendingJobs.IsDefault) writer.WriteNullValue();
            else { writer.WriteStartArray(); foreach (PendingJob job in value.PendingJobs) WritePendingJob(writer, job); writer.WriteEndArray(); }
            writer.WritePropertyName("failure");
            if (value.Failure == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject(); writer.WriteString("reason", value.Failure.Reason.ToString()); writer.WritePropertyName("items");
            if (failureItemsPresent) writer.WriteStartArray(); else writer.WriteNullValue();
        }
        private static void ReadinessEnd(JsonTokens writer, Readiness value, bool failureItemsPresent)
        {
            if (value == null) return;
            if (value.Failure != null)
            {
                if (failureItemsPresent) writer.WriteEndArray();
                writer.WritePropertyName("manifestDigest"); WriteText(writer, value.Failure.ManifestDigest); writer.WriteEndObject();
            }
            writer.WriteString("unavailable", value.Unavailable.ToString()); writer.WritePropertyName("unavailableWhat");
            WriteText(writer, value.UnavailableWhat); writer.WriteEndObject();
        }

        private static void Begin(JsonTokens writer, string view)
        {
            writer.WriteStartObject(); writer.WriteString("schema", "mega.offline-review");
            writer.WriteNumber("schemaVersion", 1); writer.WriteString("view", view);
        }

        private static void WriteJobWindow(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.JobWindow value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("windowId");
            WriteText(writer, value.WindowId);
            writer.WritePropertyName("from");
            WriteObservationTime(writer, value.From);
            writer.WritePropertyName("to");
            WriteObservationTime(writer, value.To);
            writer.WritePropertyName("clamped");
            writer.WriteBooleanValue(value.Clamped);
            writer.WritePropertyName("frames");
            if (value.Frames.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Frames.Length; i++)
                {
                    WriteJobFrame(writer, value.Frames[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("missing");
            if (value.Missing.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Missing.Length; i++)
                {
                    WriteEvidenceGap(writer, value.Missing[i]);
                }
                writer.WriteEndArray();
            }
            writer.WriteEndObject();
        }

        private static void WriteSealedJob(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.SealedJob value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("job");
            WriteJobRef(writer, value.Job);
            writer.WritePropertyName("producer");
            WriteProducerRef(writer, value.Producer);
            writer.WritePropertyName("triggerClass");
            writer.WriteStringValue(value.TriggerClass.ToString());
            writer.WritePropertyName("disposition");
            writer.WriteStringValue(value.Disposition.ToString());
            writer.WritePropertyName("verifiedOutput");
            WriteEvidenceReference(writer, value.VerifiedOutput);
            writer.WritePropertyName("failure");
            WriteJobFailure(writer, value.Failure);
            writer.WritePropertyName("windows");
            if (value.Windows.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Windows.Length; i++)
                {
                    WriteJobWindow(writer, value.Windows[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("attempts");
            WriteAttemptSummary(writer, value.Attempts);
            writer.WriteEndObject();
        }

        private static void WriteLocateRequest(JsonTokens writer, Mega.TestExecutionReview.Serves_ReviewReads.LocateRequest value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("root");
            WriteStorageRoot(writer, value.Root);
            writer.WritePropertyName("selector");
            WriteExecutionSelector(writer, value.Selector);
            writer.WritePropertyName("maxItems");
            writer.WriteNumberValue(value.MaxItems);
            writer.WritePropertyName("maxBytes");
            WriteLong(writer, value.MaxBytes);
            writer.WritePropertyName("continuation");
            WriteCatalogContinuation(writer, value.Continuation);
            writer.WriteEndObject();
        }

        private static void WriteTriggerFact(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.TriggerFact value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("triggerId");
            WriteText(writer, value.TriggerId);
            writer.WritePropertyName("triggerClass");
            writer.WriteStringValue(value.TriggerClass.ToString());
            writer.WritePropertyName("source");
            WriteTriggerSource(writer, value.Source);
            writer.WritePropertyName("command");
            WriteCommandReference(writer, value.Command);
            writer.WritePropertyName("observed");
            WriteObservationTime(writer, value.Observed);
            writer.WritePropertyName("continuation");
            if (value.Continuation.HasValue)
            {
                writer.WriteStringValue(value.Continuation.Value.ToString());
            }
            else writer.WriteNullValue();
            writer.WritePropertyName("terminal");
            writer.WriteBooleanValue(value.Terminal);
            writer.WritePropertyName("requirement");
            if (value.Requirement.HasValue)
            {
                writer.WriteStringValue(value.Requirement.Value.ToString());
            }
            else writer.WriteNullValue();
            writer.WritePropertyName("jobs");
            if (value.Jobs.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Jobs.Length; i++)
                {
                    WriteJobRef(writer, value.Jobs[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("footageGapId");
            WriteText(writer, value.FootageGapId);
            writer.WritePropertyName("coverageGapId");
            WriteText(writer, value.CoverageGapId);
            writer.WriteEndObject();
        }



        private static void WriteCatalogItem(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.CatalogItem value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("binding");
            WriteExecutionBinding(writer, value.Binding);
            writer.WritePropertyName("externalReferences");
            WriteExternalReferences(writer, value.ExternalReferences);
            writer.WriteEndObject();
        }

        private static void WriteBrowserReadSelection(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.BrowserReadSelection value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WritePropertyName("keyColumn");
            WriteText(writer, value.KeyColumn);
            writer.WritePropertyName("rowKey");
            WriteText(writer, value.RowKey);
            writer.WritePropertyName("columns");
            if (value.Columns.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Columns.Length; i++)
                {
                    WriteText(writer, value.Columns[i]);
                }
                writer.WriteEndArray();
            }
            writer.WriteEndObject();
        }

        private static void WriteObjectiveResult(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.ObjectiveResult value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WritePropertyName("observations");
            WriteCommandObservations(writer, value.Observations);
            writer.WriteEndObject();
        }

        private static void WriteFrozenPolicyResolution(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.FrozenPolicyResolution value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WritePropertyName("digest");
            WriteText(writer, value.Digest);
            writer.WritePropertyName("terms");
            WritePolicyTerms(writer, value.Terms);
            writer.WritePropertyName("invalidReason");
            writer.WriteStringValue(value.InvalidReason.ToString());
            writer.WriteEndObject();
        }

        private static void WriteJobFailure(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.JobFailure value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("reason");
            WriteText(writer, value.Reason);
            writer.WritePropertyName("omittedBytes");
            writer.WriteNumberValue(value.OmittedBytes);
            writer.WritePropertyName("observed");
            WriteObservationTime(writer, value.Observed);
            writer.WriteEndObject();
        }

        private static void WriteReadSeriesRequest(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ReadSeriesRequest value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("binding");
            WriteExecutionBinding(writer, value.Binding);
            writer.WritePropertyName("expected");
            WriteSampleSeriesReference(writer, value.Expected);
            writer.WritePropertyName("fromIndex");
            WriteLong(writer, value.FromIndex);
            writer.WritePropertyName("maxItems");
            writer.WriteNumberValue(value.MaxItems);
            writer.WriteEndObject();
        }

        private static void WriteTerminalBasis(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.TerminalBasis value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WritePropertyName("factId");
            WriteText(writer, value.FactId);
            writer.WriteEndObject();
        }

        private static void WriteTerminalSnapshot(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.TerminalSnapshot value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("identity");
            WriteText(writer, value.Identity);
            writer.WritePropertyName("outcome");
            writer.WriteStringValue(value.Outcome.ToString());
            writer.WritePropertyName("admittedThroughSequence");
            WriteLong(writer, value.AdmittedThroughSequence);
            writer.WritePropertyName("revision");
            WriteLong(writer, value.Revision);
            writer.WritePropertyName("observed");
            WriteObservationTime(writer, value.Observed);
            writer.WritePropertyName("basis");
            WriteTerminalBasis(writer, value.Basis);
            writer.WriteEndObject();
        }

        private static void WriteReviewFilter(JsonTokens writer, Mega.TestExecutionReview.Serves_ReviewReads.ReviewFilter value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("fromSequence");
            WriteLong(writer, value.FromSequence);
            writer.WritePropertyName("toSequence");
            WriteLong(writer, value.ToSequence);
            writer.WritePropertyName("roles");
            if (value.Roles.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Roles.Length; i++)
                {
                    writer.WriteStringValue(value.Roles[i].ToString());
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("gapsOnly");
            writer.WriteBooleanValue(value.GapsOnly);
            writer.WritePropertyName("capturedFrom");
            WriteObservationTime(writer, value.CapturedFrom);
            writer.WritePropertyName("capturedTo");
            WriteObservationTime(writer, value.CapturedTo);
            writer.WritePropertyName("producerIds");
            if (value.ProducerIds.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.ProducerIds.Length; i++)
                {
                    WriteText(writer, value.ProducerIds[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("availability");
            if (value.Availability.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Availability.Length; i++)
                {
                    writer.WriteStringValue(value.Availability[i].ToString());
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("windowIds");
            if (value.WindowIds.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.WindowIds.Length; i++)
                {
                    WriteText(writer, value.WindowIds[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("triggerIds");
            if (value.TriggerIds.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.TriggerIds.Length; i++)
                {
                    WriteText(writer, value.TriggerIds[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("sessionIds");
            if (value.SessionIds.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.SessionIds.Length; i++)
                {
                    WriteText(writer, value.SessionIds[i]);
                }
                writer.WriteEndArray();
            }
            writer.WriteEndObject();
        }



        private static void WriteSeriesAnswer(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.SeriesAnswer value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("status");
            writer.WriteStringValue(value.Status.ToString());
            writer.WritePropertyName("unavailable");
            writer.WriteStringValue(value.Unavailable.ToString());
            writer.WritePropertyName("samples");
            if (value.Samples.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Samples.Length; i++)
                {
                    WriteMachineSample(writer, value.Samples[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("total");
            WriteLong(writer, value.Total);
            writer.WritePropertyName("exhausted");
            writer.WriteBooleanValue(value.Exhausted);
            writer.WriteEndObject();
        }

        private static void WriteSampleSeriesReference(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.SampleSeriesReference value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("count");
            WriteLong(writer, value.Count);
            writer.WritePropertyName("sha256");
            WriteText(writer, value.Sha256);
            writer.WritePropertyName("revision");
            WriteLong(writer, value.Revision);
            writer.WriteEndObject();
        }



        private static void WriteCaptureTerms(JsonTokens writer, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.CaptureTerms value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("frameCadenceTicks");
            WriteLong(writer, value.FrameCadence.Ticks);
            writer.WritePropertyName("frameWidth");
            writer.WriteNumberValue(value.FrameWidth);
            writer.WritePropertyName("frameHeight");
            writer.WriteNumberValue(value.FrameHeight);
            writer.WritePropertyName("jpegQuality");
            writer.WriteNumberValue(value.JpegQuality);
            writer.WritePropertyName("maxJpegBytes");
            WriteLong(writer, value.MaxJpegBytes);
            writer.WritePropertyName("leadInTicks");
            WriteLong(writer, value.LeadIn.Ticks);
            writer.WritePropertyName("activeProtectionMaximumTicks");
            WriteLong(writer, value.ActiveProtectionMaximum.Ticks);
            writer.WritePropertyName("maxFramesPerWindow");
            writer.WriteNumberValue(value.MaxFramesPerWindow);
            writer.WritePropertyName("maxWindows");
            writer.WriteNumberValue(value.MaxWindows);
            writer.WritePropertyName("maxExecutionFrames");
            writer.WriteNumberValue(value.MaxExecutionFrames);
            writer.WritePropertyName("evidenceByteBound");
            WriteLong(writer, value.EvidenceByteBound);
            writer.WritePropertyName("requiredReserveBytes");
            WriteLong(writer, value.RequiredReserveBytes);
            writer.WritePropertyName("sampleCadenceTicks");
            WriteLong(writer, value.SampleCadence.Ticks);
            writer.WritePropertyName("maxOwedRecords");
            writer.WriteNumberValue(value.MaxOwedRecords);
            writer.WriteEndObject();
        }

        private static void WriteTimelineEntry(JsonTokens writer, Mega.TestExecutionReview.Publishes_SealedReviewBundles.TimelineEntry value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WritePropertyName("command");
            WriteCommandFact(writer, value.Command);
            writer.WritePropertyName("lifecycle");
            WriteLifecycleFact(writer, value.Lifecycle);
            writer.WriteEndObject();
        }

        private static void WriteJobFrame(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.JobFrame value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("item");
            WriteEvidenceReference(writer, value.Item);
            writer.WritePropertyName("occurrence");
            WriteSourceOccurrence(writer, value.Occurrence);
            writer.WriteEndObject();
        }



        private static void WriteReviewCounts(JsonTokens writer, Mega.TestExecutionReview.Serves_ReviewReads.ReviewCounts value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("timeline");
            WriteLong(writer, value.Timeline);
            writer.WritePropertyName("index");
            WriteLong(writer, value.Index);
            writer.WritePropertyName("jobs");
            WriteLong(writer, value.Jobs);
            writer.WritePropertyName("triggers");
            WriteLong(writer, value.Triggers);
            writer.WritePropertyName("gaps");
            WriteLong(writer, value.Gaps);
            writer.WriteEndObject();
        }

        private static void WriteLifecycleFact(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.LifecycleFact value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("source");
            WriteObservationTime(writer, value.Source);
            writer.WritePropertyName("ownClosureBegan");
            WriteObservationTime(writer, value.OwnClosureBegan);
            writer.WritePropertyName("closureScope");
            writer.WriteStringValue(value.ClosureScope.ToString());
            writer.WritePropertyName("closureTarget");
            WriteObservedSession(writer, value.ClosureTarget);
            writer.WritePropertyName("session");
            WriteObservedSession(writer, value.Session);
            writer.WritePropertyName("identity");
            WriteText(writer, value.Identity);
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WritePropertyName("boundary");
            writer.WriteStringValue(value.Boundary.ToString());
            writer.WritePropertyName("observation");
            writer.WriteStringValue(value.Observation.ToString());
            writer.WritePropertyName("effect");
            writer.WriteStringValue(value.Effect.ToString());
            writer.WritePropertyName("delivery");
            writer.WriteStringValue(value.Delivery.ToString());
            writer.WritePropertyName("participantId");
            WriteText(writer, value.ParticipantId);
            writer.WritePropertyName("participant");
            WriteParticipantIdentity(writer, value.Participant);
            writer.WritePropertyName("command");
            WriteCommandReference(writer, value.Command);
            writer.WritePropertyName("observed");
            WriteObservationTime(writer, value.Observed);
            writer.WritePropertyName("authorityEnd");
            WriteLiveAuthorityEnd(writer, value.AuthorityEnd);
            writer.WritePropertyName("revision");
            WriteLong(writer, value.Revision);
            writer.WriteEndObject();
        }

        private static void WriteCatalogContinuation(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.CatalogContinuation value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("root");
            WriteStorageRoot(writer, value.Root);
            writer.WritePropertyName("selector");
            WriteExecutionSelector(writer, value.Selector);
            writer.WritePropertyName("afterKey");
            WriteText(writer, value.AfterKey);
            writer.WritePropertyName("maxItems");
            writer.WriteNumberValue(value.MaxItems);
            writer.WritePropertyName("maxBytes");
            WriteLong(writer, value.MaxBytes);
            writer.WritePropertyName("fromStart");
            writer.WriteBooleanValue(value.FromStart);
            writer.WritePropertyName("cleanSoFar");
            writer.WriteBooleanValue(value.CleanSoFar);
            writer.WriteEndObject();
        }

        private static void WriteCommandFact(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.CommandFact value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("admission");
            WriteCommandAdmission(writer, value.Admission);
            writer.WritePropertyName("stage");
            writer.WriteStringValue(value.Stage.ToString());
            writer.WritePropertyName("issuance");
            WriteEffectIssuance(writer, value.Issuance);
            writer.WritePropertyName("result");
            WriteObjectiveResult(writer, value.Result);
            writer.WritePropertyName("uncertainty");
            writer.WriteStringValue(value.Uncertainty.ToString());
            writer.WritePropertyName("observations");
            WriteCommandObservations(writer, value.Observations);
            writer.WritePropertyName("continuation");
            writer.WriteStringValue(value.Continuation.ToString());
            writer.WritePropertyName("softFailureCount");
            writer.WriteNumberValue(value.SoftFailureCount);
            writer.WritePropertyName("revision");
            WriteLong(writer, value.Revision);
            writer.WriteEndObject();
        }



        private static void WriteOpenReviewRequest(JsonTokens writer, Mega.TestExecutionReview.Serves_ReviewReads.OpenReviewRequest value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("binding");
            WriteExecutionBinding(writer, value.Binding);
            writer.WriteEndObject();
        }

        private static void WriteEvidenceReference(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.EvidenceReference value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("executionId");
            WriteText(writer, value.ExecutionId);
            writer.WritePropertyName("itemId");
            WriteText(writer, value.ItemId);
            writer.WritePropertyName("inventoryRevision");
            WriteLong(writer, value.InventoryRevision);
            writer.WritePropertyName("generation");
            WriteText(writer, value.Generation);
            writer.WritePropertyName("length");
            WriteLong(writer, value.Length);
            writer.WritePropertyName("sha256");
            WriteText(writer, value.Sha256);
            writer.WriteEndObject();
        }

        private static void WriteOwnedScope(JsonTokens writer, Mega.TestExecution.Controls_OwnedProcesses.OwnedScope value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("scopeId");
            WriteText(writer, value.ScopeId);
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WriteEndObject();
        }

        private static void WriteSourceOccurrence(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.SourceOccurrence value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("occurrenceId");
            WriteText(writer, value.OccurrenceId);
            writer.WritePropertyName("session");
            WriteObservedSession(writer, value.Session);
            writer.WritePropertyName("captured");
            WriteObservationTime(writer, value.Captured);
            writer.WritePropertyName("held");
            writer.WriteBooleanValue(value.Held);
            writer.WritePropertyName("binding");
            WriteContentBinding(writer, value.Binding);
            writer.WriteEndObject();
        }

        private static void WriteProducerRef(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ProducerRef value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("executionId");
            WriteText(writer, value.ExecutionId);
            writer.WritePropertyName("producerId");
            WriteText(writer, value.ProducerId);
            writer.WritePropertyName("source");
            writer.WriteStringValue(value.Source.ToString());
            writer.WritePropertyName("generation");
            WriteLong(writer, value.Generation);
            writer.WriteEndObject();
        }

        private static void WriteEvidenceGap(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.EvidenceGap value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("gapId");
            WriteText(writer, value.GapId);
            writer.WritePropertyName("obligation");
            WriteEvidenceObligation(writer, value.Obligation);
            writer.WritePropertyName("requirement");
            writer.WriteStringValue(value.Requirement.ToString());
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WritePropertyName("stage");
            WriteText(writer, value.Stage);
            writer.WritePropertyName("from");
            WriteObservationTime(writer, value.From);
            writer.WritePropertyName("to");
            WriteObservationTime(writer, value.To);
            writer.WritePropertyName("diagnostics");
            WriteText(writer, value.Diagnostics);
            writer.WriteEndObject();
        }

        private static void WriteObservedSession(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.ObservedSession value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("sessionId");
            WriteText(writer, value.SessionId);
            writer.WritePropertyName("occurrence");
            writer.WriteNumberValue(value.Occurrence);
            writer.WriteEndObject();
        }

        private static void WritePolicyTerms(JsonTokens writer, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.PolicyTerms value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("schemaVersion");
            WriteText(writer, value.SchemaVersion);
            writer.WritePropertyName("obligations");
            if (value.Obligations.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Obligations.Length; i++)
                {
                    WriteEvidenceObligation(writer, value.Obligations[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("capture");
            WriteCaptureTerms(writer, value.Capture);
            writer.WritePropertyName("video");
            WriteVideoSpecification(writer, value.Video);
            writer.WritePropertyName("admission");
            WriteAdmissionTerms(writer, value.Admission);
            writer.WriteEndObject();
        }

        private static void WriteContentBinding(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ContentBinding value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("length");
            WriteLong(writer, value.Length);
            writer.WritePropertyName("sha256");
            WriteText(writer, value.Sha256);
            writer.WriteEndObject();
        }

        private static void WriteExternalReferences(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.ExternalReferences value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("run");
            WriteText(writer, value.Run);
            writer.WritePropertyName("test");
            WriteText(writer, value.Test);
            writer.WritePropertyName("attempt");
            WriteText(writer, value.Attempt);
            writer.WriteEndObject();
        }

        private static void WriteAttemptSummary(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.AttemptSummary value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("attemptsOpened");
            writer.WriteNumberValue(value.AttemptsOpened);
            writer.WritePropertyName("foundUnclosedCount");
            writer.WriteNumberValue(value.FoundUnclosedCount);
            writer.WritePropertyName("deferralsBeforeFirstAttempt");
            writer.WriteNumberValue(value.DeferralsBeforeFirstAttempt);
            writer.WritePropertyName("latest");
            WriteAttemptFact(writer, value.Latest);
            writer.WritePropertyName("lastFoundUnclosed");
            WriteAttemptFact(writer, value.LastFoundUnclosed);
            writer.WriteEndObject();
        }

        private static void WriteTriggerSource(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.TriggerSource value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WritePropertyName("sourceId");
            WriteText(writer, value.SourceId);
            writer.WriteEndObject();
        }

        private static void WriteCommandReference(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.CommandReference value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("executionId");
            WriteText(writer, value.ExecutionId);
            writer.WritePropertyName("admissionId");
            WriteText(writer, value.AdmissionId);
            writer.WritePropertyName("sequence");
            WriteLong(writer, value.Sequence);
            writer.WriteEndObject();
        }

        private static void WriteProtectedCommandMeaning(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.ProtectedCommandMeaning value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("authoredId");
            WriteText(writer, value.AuthoredId);
            writer.WritePropertyName("row");
            writer.WriteNumberValue(value.Row);
            writer.WritePropertyName("intent");
            writer.WriteStringValue(value.Intent.ToString());
            writer.WritePropertyName("originalCommand");
            WriteText(writer, value.OriginalCommand);
            writer.WritePropertyName("originalTarget");
            WriteText(writer, value.OriginalTarget);
            writer.WritePropertyName("group");
            WriteText(writer, value.Group);
            writer.WritePropertyName("sessionId");
            WriteText(writer, value.SessionId);
            writer.WritePropertyName("waitIntent");
            writer.WriteStringValue(value.WaitIntent.ToString());
            writer.WritePropertyName("page");
            WriteText(writer, value.Page);
            writer.WritePropertyName("originalFields");
            if (value.OriginalFields.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.OriginalFields.Length; i++)
                {
                    WriteText(writer, value.OriginalFields[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("collectionRowKey");
            WriteText(writer, value.CollectionRowKey);
            writer.WritePropertyName("effectiveTimeoutTicks");
            WriteLong(writer, value.EffectiveTimeout.Ticks);
            writer.WritePropertyName("timeoutSource");
            WriteText(writer, value.TimeoutSource);
            writer.WritePropertyName("readSelection");
            WriteBrowserReadSelection(writer, value.ReadSelection);
            writer.WriteEndObject();
        }



        private static void WriteItemUse(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ItemUse value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("role");
            writer.WriteStringValue(value.Role.ToString());
            writer.WritePropertyName("requirement");
            writer.WriteStringValue(value.Requirement.ToString());
            writer.WritePropertyName("command");
            WriteCommandReference(writer, value.Command);
            writer.WritePropertyName("triggerClass");
            if (value.TriggerClass.HasValue)
            {
                writer.WriteStringValue(value.TriggerClass.Value.ToString());
            }
            else writer.WriteNullValue();
            writer.WritePropertyName("windowId");
            WriteText(writer, value.WindowId);
            writer.WriteEndObject();
        }



        private static void WriteCommandAdmission(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.CommandAdmission value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("reference");
            WriteCommandReference(writer, value.Reference);
            writer.WritePropertyName("meaning");
            WriteProtectedCommandMeaning(writer, value.Meaning);
            writer.WritePropertyName("classification");
            writer.WriteStringValue(value.Classification.ToString());
            writer.WritePropertyName("started");
            WriteObservationTime(writer, value.Started);
            writer.WritePropertyName("revision");
            WriteLong(writer, value.Revision);
            writer.WriteEndObject();
        }



        private static void WriteExecutionBinding(JsonTokens writer, Mega.TestExecution.Enforces_SingleExecutionWriter.ExecutionBinding value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("root");
            WriteStorageRoot(writer, value.Root);
            writer.WritePropertyName("executionId");
            WriteText(writer, value.ExecutionId);
            writer.WritePropertyName("activationId");
            WriteText(writer, value.ActivationId);
            writer.WriteEndObject();
        }

        private static void WriteObservationTime(JsonTokens writer, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("clockDomain");
            WriteText(writer, value.ClockDomain);
            writer.WritePropertyName("sourceKnown");
            writer.WriteBooleanValue(value.SourceKnown);
            writer.WritePropertyName("sourceTick");
            WriteLong(writer, value.SourceTick);
            writer.WritePropertyName("receiptTick");
            WriteLong(writer, value.ReceiptTick);
            writer.WritePropertyName("utcDisposition");
            writer.WriteStringValue(value.UtcDisposition.ToString());
            writer.WritePropertyName("utcBefore");
            writer.WriteStringValue(ObservationTimeText.Instant(value.UtcBefore));
            writer.WritePropertyName("utcAfter");
            writer.WriteStringValue(ObservationTimeText.Instant(value.UtcAfter));
            writer.WritePropertyName("shape");
            writer.WriteStringValue(value.Shape.ToString());
            writer.WritePropertyName("precisionTicks");
            WriteLong(writer, value.Precision.Ticks);
            writer.WriteEndObject();
        }

        private static void WriteProcessRef(JsonTokens writer, Mega.TestExecution.Controls_OwnedProcesses.ProcessRef value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("pid");
            writer.WriteNumberValue(value.Pid);
            writer.WritePropertyName("startTime");
            writer.WriteStringValue(ObservationTimeText.Instant(value.StartTime));
            writer.WritePropertyName("scope");
            WriteOwnedScope(writer, value.Scope);
            writer.WriteEndObject();
        }

        private static void WriteJobRef(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.JobRef value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("executionId");
            WriteText(writer, value.ExecutionId);
            writer.WritePropertyName("jobId");
            WriteText(writer, value.JobId);
            writer.WritePropertyName("triggerId");
            WriteText(writer, value.TriggerId);
            writer.WritePropertyName("acceptedRevision");
            WriteLong(writer, value.AcceptedRevision);
            writer.WriteEndObject();
        }

        private static void WriteResultPoll(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.ResultPoll value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("index");
            writer.WriteNumberValue(value.Index);
            writer.WritePropertyName("satisfied");
            writer.WriteBooleanValue(value.Satisfied);
            writer.WritePropertyName("observed");
            WriteObservationTime(writer, value.Observed);
            writer.WriteEndObject();
        }



        private static void WritePendingJob(JsonTokens writer, Mega.TestExecutionReview.Serves_ReviewReads.PendingJob value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("job");
            WriteJobRef(writer, value.Job);
            writer.WritePropertyName("reason");
            writer.WriteStringValue(value.Reason.ToString());
            writer.WriteEndObject();
        }

        private static void WriteAttemptFact(JsonTokens writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.AttemptFact value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("number");
            writer.WriteNumberValue(value.Number);
            writer.WritePropertyName("attemptId");
            WriteText(writer, value.AttemptId);
            writer.WritePropertyName("processId");
            writer.WriteNumberValue(value.ProcessId);
            writer.WritePropertyName("processStart");
            writer.WriteStringValue(ObservationTimeText.Instant(value.ProcessStart));
            writer.WritePropertyName("opened");
            WriteObservationTime(writer, value.Opened);
            writer.WritePropertyName("state");
            writer.WriteStringValue(value.State.ToString());
            writer.WritePropertyName("foundAt");
            WriteObservationTime(writer, value.FoundAt);
            writer.WriteEndObject();
        }

        private static void WriteParticipantIdentity(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.ParticipantIdentity value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("pid");
            writer.WriteNumberValue(value.Pid);
            writer.WritePropertyName("startTime");
            writer.WriteStringValue(ObservationTimeText.Instant(value.StartTime));
            writer.WritePropertyName("role");
            WriteText(writer, value.Role);
            writer.WriteEndObject();
        }

        private static void WriteVideoSpecification(JsonTokens writer, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.VideoSpecification value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("width");
            writer.WriteNumberValue(value.Width);
            writer.WritePropertyName("height");
            writer.WriteNumberValue(value.Height);
            writer.WritePropertyName("framesPerSecond");
            writer.WriteNumberValue(value.FramesPerSecond);
            writer.WritePropertyName("targetBitsPerSecond");
            writer.WriteNumberValue(value.TargetBitsPerSecond);
            writer.WritePropertyName("maxVideoBytes");
            WriteLong(writer, value.MaxVideoBytes);
            writer.WritePropertyName("queueFrames");
            writer.WriteNumberValue(value.QueueFrames);
            writer.WritePropertyName("queueBytes");
            WriteLong(writer, value.QueueBytes);
            writer.WritePropertyName("maxVideoJobs");
            writer.WriteNumberValue(value.MaxVideoJobs);
            writer.WriteEndObject();
        }

        private static void WriteStorageRoot(JsonTokens writer, Mega.TestExecution.Enforces_SingleExecutionWriter.StorageRoot value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("identity");
            WriteText(writer, value.Identity);
            writer.WriteEndObject();
        }

        private static void WriteLiveSummary(JsonTokens writer, Mega.TestExecutionReview.Serves_ReviewReads.LiveSummary value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("executionId");
            WriteText(writer, value.ExecutionId);
            writer.WritePropertyName("terminal");
            WriteTerminalSnapshot(writer, value.Terminal);
            writer.WritePropertyName("completeness");
            writer.WriteStringValue(value.Completeness.ToString());
            writer.WritePropertyName("counts");
            WriteReviewCounts(writer, value.Counts);
            writer.WriteEndObject();
        }

        private static void WriteReadReviewRequest(JsonTokens writer, Mega.TestExecutionReview.Serves_ReviewReads.ReadReviewRequest value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("binding");
            WriteExecutionBinding(writer, value.Binding);
            writer.WritePropertyName("filter");
            WriteReviewFilter(writer, value.Filter);
            writer.WritePropertyName("maxItems");
            writer.WriteNumberValue(value.MaxItems);
            writer.WritePropertyName("continuation");
            WriteText(writer, value.Continuation);
            writer.WriteEndObject();
        }

        private static void WriteResultDiagnostic(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.ResultDiagnostic value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("kind");
            WriteText(writer, value.Kind);
            writer.WritePropertyName("message");
            WriteText(writer, value.Message);
            writer.WritePropertyName("omittedBytes");
            writer.WriteNumberValue(value.OmittedBytes);
            writer.WritePropertyName("observed");
            WriteObservationTime(writer, value.Observed);
            writer.WriteEndObject();
        }

        private static void WriteCommandDetail(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.CommandDetail value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("identity");
            WriteText(writer, value.Identity);
            writer.WritePropertyName("parentIdentity");
            WriteText(writer, value.ParentIdentity);
            writer.WritePropertyName("stage");
            WriteText(writer, value.Stage);
            writer.WritePropertyName("observation");
            writer.WriteStringValue(value.Observation.ToString());
            writer.WritePropertyName("observed");
            WriteObservationTime(writer, value.Observed);
            writer.WritePropertyName("cells");
            if (value.Cells.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Cells.Length; i++)
                {
                    WriteComparisonCell(writer, value.Cells[i]);
                }
                writer.WriteEndArray();
            }
            writer.WriteEndObject();
        }

        private static void WriteExecutionSelector(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.ExecutionSelector value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("executionId");
            WriteText(writer, value.ExecutionId);
            writer.WritePropertyName("externalReferences");
            WriteExternalReferences(writer, value.ExternalReferences);
            writer.WriteEndObject();
        }

        private static void WriteReviewEvidenceRequest(JsonTokens writer, Mega.TestExecutionReview.Serves_ReviewReads.ReviewEvidenceRequest value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("binding");
            WriteExecutionBinding(writer, value.Binding);
            writer.WritePropertyName("item");
            WriteEvidenceReference(writer, value.Item);
            writer.WritePropertyName("offset");
            WriteLong(writer, value.Offset);
            writer.WritePropertyName("maxBytes");
            WriteLong(writer, value.MaxBytes);
            writer.WriteEndObject();
        }

        private static void WriteCommandObservations(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.CommandObservations value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("providerCode");
            WriteText(writer, value.ProviderCode);
            writer.WritePropertyName("details");
            if (value.Details.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Details.Length; i++)
                {
                    WriteCommandDetail(writer, value.Details[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("diagnostics");
            if (value.Diagnostics.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Diagnostics.Length; i++)
                {
                    WriteResultDiagnostic(writer, value.Diagnostics[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("diagnosticsCollection");
            writer.WriteStringValue(value.DiagnosticsCollection.ToString());
            writer.WritePropertyName("polls");
            if (value.Polls.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Polls.Length; i++)
                {
                    WriteResultPoll(writer, value.Polls[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("session");
            WriteObservedSession(writer, value.Session);
            writer.WritePropertyName("effectStarted");
            WriteObservationTime(writer, value.EffectStarted);
            writer.WritePropertyName("effectObserved");
            writer.WriteBooleanValue(value.EffectObserved);
            writer.WritePropertyName("completionObserved");
            writer.WriteBooleanValue(value.CompletionObserved);
            writer.WritePropertyName("elapsedTicks");
            if (value.Elapsed.HasValue)
            {
                WriteLong(writer, value.Elapsed.Value.Ticks);
            }
            else writer.WriteNullValue();
            writer.WritePropertyName("observed");
            WriteObservationTime(writer, value.Observed);
            writer.WriteEndObject();
        }

        private static void WriteOwnProcessSample(JsonTokens writer, Mega.TestExecution.Observes_HostMachine.OwnProcessSample value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("process");
            WriteProcessRef(writer, value.Process);
            writer.WritePropertyName("cpuPercentOfMachine");
            WriteMeasuredDouble(writer, value.CpuPercentOfMachine, "percent-of-machine");
            writer.WritePropertyName("processorTime");
            WriteMeasuredTicks(writer, value.ProcessorTime, "tick100ns");
            writer.WritePropertyName("privateBytes");
            WriteMeasuredLong(writer, value.PrivateBytes, "byte");
            writer.WritePropertyName("ioReadBytes");
            WriteMeasuredLong(writer, value.IoReadBytes, "byte");
            writer.WritePropertyName("ioWriteBytes");
            WriteMeasuredLong(writer, value.IoWriteBytes, "byte");
            writer.WriteEndObject();
        }

        private static void WriteComparisonCell(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.ComparisonCell value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("row");
            writer.WriteNumberValue(value.Row);
            writer.WritePropertyName("column");
            WriteText(writer, value.Column);
            writer.WritePropertyName("protectedExpected");
            WriteText(writer, value.ProtectedExpected);
            writer.WritePropertyName("observation");
            writer.WriteStringValue(value.Observation.ToString());
            writer.WritePropertyName("protectedObserved");
            WriteText(writer, value.ProtectedObserved);
            writer.WritePropertyName("matcher");
            WriteText(writer, value.Matcher);
            writer.WritePropertyName("matched");
            writer.WriteBooleanValue(value.Matched);
            writer.WriteEndObject();
        }

        private static void WriteMachineSample(JsonTokens writer, Mega.TestExecution.Observes_HostMachine.MachineSample value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("cpuPercent");
            WriteMeasuredDouble(writer, value.CpuPercent, "percent-of-machine");
            writer.WritePropertyName("cpuBusyTime");
            WriteMeasuredTicks(writer, value.CpuBusyTime, "tick100ns");
            writer.WritePropertyName("cpuCapacityTime");
            WriteMeasuredTicks(writer, value.CpuCapacityTime, "tick100ns");
            writer.WritePropertyName("memoryInUseBytes");
            WriteMeasuredLong(writer, value.MemoryInUseBytes, "byte");
            writer.WritePropertyName("memoryAvailableBytes");
            WriteMeasuredLong(writer, value.MemoryAvailableBytes, "byte");
            writer.WritePropertyName("freeDiskBytes");
            WriteMeasuredLong(writer, value.FreeDiskBytes, "byte");
            writer.WritePropertyName("own");
            if (value.Own.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Own.Length; i++)
                {
                    WriteOwnProcessSample(writer, value.Own[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("observed");
            WriteObservationTime(writer, value.Observed);
            writer.WriteEndObject();
        }

        private static void WriteEffectIssuance(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.EffectIssuance value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("attemptId");
            WriteText(writer, value.AttemptId);
            writer.WritePropertyName("reason");
            writer.WriteStringValue(value.Reason.ToString());
            writer.WritePropertyName("justification");
            WriteText(writer, value.Justification);
            writer.WritePropertyName("issuedRevision");
            WriteLong(writer, value.IssuedRevision);
            writer.WriteEndObject();
        }

        private static void WriteEvidenceObligation(JsonTokens writer, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.EvidenceObligation value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("source");
            writer.WriteStringValue(value.Source.ToString());
            writer.WritePropertyName("requirement");
            writer.WriteStringValue(value.Requirement.ToString());
            writer.WritePropertyName("triggerClass");
            if (value.TriggerClass.HasValue)
            {
                writer.WriteStringValue(value.TriggerClass.Value.ToString());
            }
            else writer.WriteNullValue();
            writer.WriteEndObject();
        }

        private static void WriteLiveAuthorityEnd(JsonTokens writer, Mega.TestExecution.Maintains_ExecutionRecord.LiveAuthorityEnd value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("originalEpoch");
            WriteLong(writer, value.OriginalEpoch);
            writer.WritePropertyName("supersedingEpoch");
            WriteLong(writer, value.SupersedingEpoch);
            writer.WriteEndObject();
        }

        private static void WriteAdmissionTerms(JsonTokens writer, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.AdmissionTerms value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("startBelowCpuPercent");
            writer.WriteNumberValue(value.StartBelowCpuPercent);
            writer.WritePropertyName("pauseAtCpuPercent");
            writer.WriteNumberValue(value.PauseAtCpuPercent);
            writer.WritePropertyName("exclusionScope");
            WriteText(writer, value.ExclusionScope);
            writer.WritePropertyName("workerIdleBoundTicks");
            WriteLong(writer, value.WorkerIdleBound.Ticks);
            writer.WriteEndObject();
        }

        private static void WriteMeasuredLong(JsonTokens writer, Measured<long> value, string unit)
        {
            writer.WriteStartObject(); writer.WriteString("disposition", value.Disposition.ToString());
            writer.WriteString("unit", unit); writer.WritePropertyName("recordedValue");
            WriteLong(writer, value.Value);
            writer.WriteEndObject();
        }

        private static void WriteMeasuredDouble(JsonTokens writer, Measured<double> value, string unit)
        {
            writer.WriteStartObject(); writer.WriteString("disposition", value.Disposition.ToString());
            writer.WriteString("unit", unit); writer.WritePropertyName("recordedValue");
            WriteDouble(writer, value.Value);
            writer.WriteEndObject();
        }

        private static void WriteMeasuredTicks(JsonTokens writer, Measured<TimeSpan> value, string unit)
        {
            writer.WriteStartObject(); writer.WriteString("disposition", value.Disposition.ToString());
            writer.WriteString("unit", unit); writer.WritePropertyName("recordedValue");
            WriteLong(writer, value.Value.Ticks);
            writer.WriteEndObject();
        }

        private static void WriteLong(JsonTokens writer, long value)
        {
            writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
        }

        private static void WriteDouble(JsonTokens writer, double value)
        {
            writer.WriteStringValue(value == 0 && BitConverter.DoubleToInt64Bits(value) == long.MinValue ? "-0" :
                value.ToString("G17", CultureInfo.InvariantCulture));
        }

        private static void WriteNullableFlag(JsonTokens writer, bool? value)
        {
            if (value.HasValue) writer.WriteBooleanValue(value.Value); else writer.WriteNullValue();
        }

        private static void WriteLong(JsonTokens writer, long? value)
        { if (value.HasValue) WriteLong(writer, value.Value); else writer.WriteNullValue(); }
        private static void WriteText(JsonTokens writer, string value) { writer.WriteStringValue(value); }
        // [Constraint] Fixed V1 token syntax only. BCL encoding receives bounded spans, never a whole scalar-sized
        //   TextWriter overload. The fixed nesting stack is larger than the schema's static maximum depth.
        private sealed class JsonTokens
        {
            private readonly ReviewOutput _owner;
            private readonly byte[] _kind = new byte[64];
            private readonly bool[] _hasValue = new bool[64];
            private readonly bool[] _needsValue = new bool[64];
            private int _depth;
            private bool _root;
            internal JsonTokens(ReviewOutput owner) { _owner = owner; }
            internal bool IsComplete { get { return _root && _depth == 0; } }
            private void Value()
            {
                if (_depth == 0)
                {
                    if (_root) throw new InvalidOperationException("second JSON root");
                    _root = true; return;
                }
                int level = _depth - 1;
                if (_kind[level] == 1)
                {
                    if (!_needsValue[level]) throw new InvalidOperationException("object value without property");
                    _needsValue[level] = false;
                }
                else
                {
                    if (_hasValue[level]) _owner.WriteAscii(",");
                    _hasValue[level] = true;
                }
            }
            internal void WriteStartObject() { Start(1, "{"); }
            internal void WriteStartArray() { Start(2, "["); }
            private void Start(byte kind, string token)
            {
                if (_depth == _kind.Length) throw new InvalidOperationException("V1 nesting exceeded");
                Value(); _owner.WriteAscii(token); _kind[_depth] = kind;
                _hasValue[_depth] = false; _needsValue[_depth] = false; _depth++;
            }
            internal void WriteEndObject() { End(1, "}"); }
            internal void WriteEndArray() { End(2, "]"); }
            private void End(byte kind, string token)
            {
                if (_depth == 0 || _kind[_depth - 1] != kind || _needsValue[_depth - 1])
                    throw new InvalidOperationException("unbalanced V1 document");
                _owner.WriteAscii(token); _depth--;
            }
            internal void WritePropertyName(string name)
            {
                if (_depth == 0 || _kind[_depth - 1] != 1 || _needsValue[_depth - 1])
                    throw new InvalidOperationException("property outside object");
                int level = _depth - 1;
                if (_hasValue[level]) _owner.WriteAscii(",");
                _hasValue[level] = true; _needsValue[level] = true;
                Escaped(name); _owner.WriteAscii(":");
            }
            internal void WriteNullValue() { Value(); _owner.WriteAscii("null"); }
            internal void WriteNull(string name) { WritePropertyName(name); WriteNullValue(); }
            internal void WriteNumber(string name, int value) { WritePropertyName(name); WriteNumberValue(value); }
            internal void WriteNumberValue(int value) { Value(); _owner.WriteAscii(value.ToString(CultureInfo.InvariantCulture)); }
            internal void WriteBooleanValue(bool value) { Value(); _owner.WriteAscii(value ? "true" : "false"); }
            internal void WriteString(string name, string value) { WritePropertyName(name); WriteStringValue(value); }
            internal void WriteStringValue(string value)
            {
                if (value == null) { WriteNullValue(); return; }
                if (InvalidUtf16(value)) { Utf16(value); return; }
                Value(); Escaped(value);
            }
            private void Escaped(string value)
            {
                _owner.WriteAscii("\"");
                for (int from = 0; from < value.Length;)
                {
                    int count = Math.Min(_owner._segmentCharacters, value.Length - from);
                    if (from + count < value.Length && char.IsHighSurrogate(value[from + count - 1]) && char.IsLowSurrogate(value[from + count])) count--;
                    int consumed, written;
                    OperationStatus status = JavaScriptEncoder.Default.Encode(value.AsSpan(from, count), _owner._characters.AsSpan(),
                        out consumed, out written, true);
                    if (status != OperationStatus.Done || consumed != count) throw new InvalidDataException("bounded JSON encoding did not complete");
                    _owner.WriteCharacters(written); from += count;
                }
                _owner.WriteAscii("\"");
            }
            private static bool InvalidUtf16(string value)
            {
                for (int i = 0; i < value.Length; i++)
                {
                    char c = value[i];
                    if (char.IsHighSurrogate(c))
                    { if (i + 1 < value.Length && char.IsLowSurrogate(value[i + 1])) i++; else return true; }
                    else if (char.IsLowSurrogate(c)) return true;
                }
                return false;
            }
            private void Utf16(string value)
            {
                WriteStartObject(); WriteString("encoding", "utf16le-base64"); WritePropertyName("data"); Value();
                _owner.WriteAscii("\"");
                int unitsPerPart = _owner._segmentCharacters - _owner._segmentCharacters % 3;
                for (int from = 0; from < value.Length;)
                {
                    // [Constraint] every nonfinal part has 2*3*n bytes, so base64 padding appears only at the end.
                    int count = Math.Min(unitsPerPart, value.Length - from);
                    for (int i = 0; i < count; i++)
                    { char c = value[from + i]; _owner._bytes[2 * i] = (byte)c; _owner._bytes[2 * i + 1] = (byte)(c >> 8); }
                    int written = Convert.ToBase64CharArray(_owner._bytes, 0, count * 2, _owner._characters, 0);
                    _owner.WriteCharacters(written); from += count;
                }
                _owner.WriteAscii("\""); WriteEndObject();
            }
        }

    }
}
