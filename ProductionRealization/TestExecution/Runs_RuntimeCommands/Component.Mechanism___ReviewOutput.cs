// ◆ Explicit V1 JSON over the existing typed offline-read values; no object discovery or new fact authority.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] FORMAT-JSON-V1 is the representation contract. Each known shape is written explicitly from
    //   the original value. Recorded measurements keep raw values for every disposition; arrays keep default,
    //   empty and null entries. Control cuts/input digests are excluded as declared; payload bytes use the actual
    //   checked operator file, never a second inline identity. This technology owns only method-local memory;
    //   it performs no filesystem/native submission, starts no activity and retains no caller capability.
    // [Constraint] Keep Utf8JsonWriter's default ASCII-escaping encoder. Console uses the inherited encoding;
    //   ASCII bytes preserve V1 text under supported Windows OEM output encodings without changing text mode.
    internal sealed class ReviewJson : IReviewJson
    {
        public string Locate(Mega.TestExecutionReview.Serves_ReviewReads.LocateRequest request, Mega.TestExecutionReview.Serves_ReviewReads.LocateAnswer answer, int exit)
        {
            using (var stream = new MemoryStream())
            {
                using (var writer = new Utf8JsonWriter(stream))
                {
                    Begin(writer, "locate");
                    writer.WritePropertyName("request"); WriteLocateRequest(writer, request);
                    writer.WriteNumber("entryExit", exit);
                    writer.WritePropertyName("answer"); WriteLocateAnswer(writer, answer);
                    writer.WriteEndObject(); writer.Flush();
                }
                return new UTF8Encoding(false, true).GetString(stream.ToArray());
            }
        }

        public string Overview(Mega.TestExecutionReview.Serves_ReviewReads.OpenReviewRequest request, Mega.TestExecutionReview.Serves_ReviewReads.ReviewAnswer answer, int exit)
        {
            using (var stream = new MemoryStream())
            {
                using (var writer = new Utf8JsonWriter(stream))
                {
                    Begin(writer, "overview");
                    writer.WritePropertyName("request"); WriteOpenReviewRequest(writer, request);
                    writer.WriteNumber("entryExit", exit);
                    writer.WritePropertyName("answer"); WriteReviewAnswer(writer, answer);
                    writer.WriteEndObject(); writer.Flush();
                }
                return new UTF8Encoding(false, true).GetString(stream.ToArray());
            }
        }

        public string Rows(Mega.TestExecutionReview.Serves_ReviewReads.ReadReviewRequest request, Mega.TestExecutionReview.Serves_ReviewReads.ReviewSlice answer, int exit)
        {
            using (var stream = new MemoryStream())
            {
                using (var writer = new Utf8JsonWriter(stream))
                {
                    Begin(writer, "rows");
                    writer.WritePropertyName("request"); WriteReadReviewRequest(writer, request);
                    writer.WriteNumber("entryExit", exit);
                    writer.WritePropertyName("answer"); WriteReviewSlice(writer, answer);
                    writer.WriteEndObject(); writer.Flush();
                }
                return new UTF8Encoding(false, true).GetString(stream.ToArray());
            }
        }

        public string Series(Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ReadSeriesRequest request, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.SeriesAnswer answer, int exit)
        {
            using (var stream = new MemoryStream())
            {
                using (var writer = new Utf8JsonWriter(stream))
                {
                    Begin(writer, "series");
                    writer.WritePropertyName("request"); WriteReadSeriesRequest(writer, request);
                    writer.WriteNumber("entryExit", exit);
                    writer.WritePropertyName("answer"); WriteSeriesAnswer(writer, answer);
                    writer.WriteEndObject(); writer.Flush();
                }
                return new UTF8Encoding(false, true).GetString(stream.ToArray());
            }
        }

        public string Evidence(ReviewEvidenceRequest request, ReviewEvidenceAnswer answer, string outputPath,
            bool? referenceMatched, bool? wholeItemDigestMatched, OperatorOutputWrite? written, int exit)
        {
            using (var stream = new MemoryStream())
            {
                using (var writer = new Utf8JsonWriter(stream))
                {
                    Begin(writer, "evidence");
                    writer.WritePropertyName("request"); WriteReviewEvidenceRequest(writer, request);
                    writer.WriteNumber("entryExit", exit);
                    writer.WritePropertyName("answer");
                    if (answer == null) writer.WriteNullValue();
                    else
                    {
                        writer.WriteStartObject();
                        writer.WriteString("status", answer.Status.ToString());
                        writer.WritePropertyName("bytes");
                        if (answer.Bytes.IsDefault) writer.WriteNullValue();
                        else
                        {
                            writer.WriteStartObject();
                            writer.WritePropertyName("length"); WriteLong(writer, answer.Bytes.Length);
                            writer.WritePropertyName("file"); WriteText(writer, written == OperatorOutputWrite.Written ? outputPath : null);
                            writer.WriteEndObject();
                        }
                        writer.WritePropertyName("sha256"); WriteText(writer, answer.Sha256);
                        writer.WriteString("unavailable", answer.Unavailable.ToString());
                        writer.WriteEndObject();
                    }
                    writer.WritePropertyName("output"); writer.WriteStartObject();
                    writer.WritePropertyName("requestedPath"); WriteText(writer, outputPath);
                    writer.WritePropertyName("referenceMatched"); WriteNullableFlag(writer, referenceMatched);
                    writer.WritePropertyName("wholeItemDigestMatched"); WriteNullableFlag(writer, wholeItemDigestMatched);
                    writer.WritePropertyName("write");
                    if (written.HasValue) writer.WriteStringValue(written.Value.ToString()); else writer.WriteNullValue();
                    writer.WriteEndObject(); writer.WriteEndObject(); writer.Flush();
                }
                return new UTF8Encoding(false, true).GetString(stream.ToArray());
            }
        }

        public string Error(string view, string stage, string reason, int exit)
        {
            using (var stream = new MemoryStream())
            {
                using (var writer = new Utf8JsonWriter(stream))
                {
                    Begin(writer, view); writer.WriteNull("request"); writer.WriteNumber("entryExit", exit);
                    writer.WriteNull("answer"); writer.WritePropertyName("error"); writer.WriteStartObject();
                    writer.WriteString("stage", stage); writer.WriteString("reason", reason);
                    writer.WriteEndObject(); writer.WriteEndObject(); writer.Flush();
                }
                return new UTF8Encoding(false, true).GetString(stream.ToArray());
            }
        }

        private static void Begin(Utf8JsonWriter writer, string view)
        {
            writer.WriteStartObject(); writer.WriteString("schema", "mega.offline-review");
            writer.WriteNumber("schemaVersion", 1); writer.WriteString("view", view);
        }

        private static void WriteJobWindow(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.JobWindow value)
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

        private static void WriteSealedJob(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.SealedJob value)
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

        private static void WriteLocateRequest(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.LocateRequest value)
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

        private static void WriteTriggerFact(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.TriggerFact value)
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

        private static void WriteLocatedExecution(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.LocatedExecution value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("item");
            WriteCatalogItem(writer, value.Item);
            writer.WritePropertyName("readiness");
            WriteReadiness(writer, value.Readiness);
            writer.WriteEndObject();
        }

        private static void WriteCatalogItem(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.CatalogItem value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("binding");
            WriteExecutionBinding(writer, value.Binding);
            writer.WritePropertyName("externalReferences");
            WriteExternalReferences(writer, value.ExternalReferences);
            writer.WriteEndObject();
        }

        private static void WriteBrowserReadSelection(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.BrowserReadSelection value)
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

        private static void WriteObjectiveResult(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.ObjectiveResult value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WritePropertyName("observations");
            WriteCommandObservations(writer, value.Observations);
            writer.WriteEndObject();
        }

        private static void WriteFrozenPolicyResolution(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.FrozenPolicyResolution value)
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

        private static void WriteJobFailure(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.JobFailure value)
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

        private static void WriteReadSeriesRequest(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ReadSeriesRequest value)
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

        private static void WriteTerminalBasis(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.TerminalBasis value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WritePropertyName("factId");
            WriteText(writer, value.FactId);
            writer.WriteEndObject();
        }

        private static void WriteTerminalSnapshot(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.TerminalSnapshot value)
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

        private static void WriteReviewFilter(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.ReviewFilter value)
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

        private static void WritePublicationFailure(Utf8JsonWriter writer, Mega.TestExecutionReview.Publishes_SealedReviewBundles.PublicationFailure value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("reason");
            writer.WriteStringValue(value.Reason.ToString());
            writer.WritePropertyName("items");
            if (value.Items.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Items.Length; i++)
                {
                    WriteEvidenceReference(writer, value.Items[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("manifestDigest");
            WriteText(writer, value.ManifestDigest);
            writer.WriteEndObject();
        }

        private static void WriteSeriesAnswer(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.SeriesAnswer value)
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

        private static void WriteSampleSeriesReference(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.SampleSeriesReference value)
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

        private static void WriteReviewOverview(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.ReviewOverview value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("spine");
            WriteExecutionSpine(writer, value.Spine);
            writer.WritePropertyName("counts");
            WriteReviewCounts(writer, value.Counts);
            writer.WritePropertyName("sourceManifestDigest");
            WriteText(writer, value.SourceManifestDigest);
            writer.WritePropertyName("foundationDigest");
            WriteText(writer, value.FoundationDigest);
            writer.WriteEndObject();
        }

        private static void WriteCaptureTerms(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.CaptureTerms value)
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

        private static void WriteTimelineEntry(Utf8JsonWriter writer, Mega.TestExecutionReview.Publishes_SealedReviewBundles.TimelineEntry value)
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

        private static void WriteJobFrame(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.JobFrame value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("item");
            WriteEvidenceReference(writer, value.Item);
            writer.WritePropertyName("occurrence");
            WriteSourceOccurrence(writer, value.Occurrence);
            writer.WriteEndObject();
        }

        private static void WriteIndexEntry(Utf8JsonWriter writer, Mega.TestExecutionReview.Publishes_SealedReviewBundles.IndexEntry value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("item");
            WriteEvidenceReference(writer, value.Item);
            writer.WritePropertyName("producer");
            WriteProducerRef(writer, value.Producer);
            writer.WritePropertyName("occurrence");
            WriteSourceOccurrence(writer, value.Occurrence);
            writer.WritePropertyName("uses");
            if (value.Uses.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Uses.Length; i++)
                {
                    WriteItemUse(writer, value.Uses[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("payload");
            writer.WriteStringValue(value.Payload.ToString());
            writer.WritePropertyName("reviewCopy");
            writer.WriteBooleanValue(value.ReviewCopy);
            writer.WriteEndObject();
        }

        private static void WriteReviewCounts(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.ReviewCounts value)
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

        private static void WriteLifecycleFact(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.LifecycleFact value)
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

        private static void WriteCatalogContinuation(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.CatalogContinuation value)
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

        private static void WriteCommandFact(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.CommandFact value)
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

        private static void WriteReviewSlice(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.ReviewSlice value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("status");
            writer.WriteStringValue(value.Status.ToString());
            writer.WritePropertyName("applied");
            WriteReviewFilter(writer, value.Applied);
            writer.WritePropertyName("final");
            writer.WriteBooleanValue(value.Final);
            writer.WritePropertyName("timeline");
            if (value.Timeline.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Timeline.Length; i++)
                {
                    WriteTimelineEntry(writer, value.Timeline[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("index");
            if (value.Index.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Index.Length; i++)
                {
                    WriteIndexEntry(writer, value.Index[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("jobs");
            if (value.Jobs.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Jobs.Length; i++)
                {
                    WriteSealedJob(writer, value.Jobs[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("triggers");
            if (value.Triggers.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Triggers.Length; i++)
                {
                    WriteTriggerFact(writer, value.Triggers[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("gaps");
            if (value.Gaps.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Gaps.Length; i++)
                {
                    WriteEvidenceGap(writer, value.Gaps[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("unknownExcluded");
            writer.WriteNumberValue(value.UnknownExcluded);
            writer.WritePropertyName("continuation");
            WriteText(writer, value.Continuation);
            writer.WriteEndObject();
        }

        private static void WriteOpenReviewRequest(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.OpenReviewRequest value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("binding");
            WriteExecutionBinding(writer, value.Binding);
            writer.WriteEndObject();
        }

        private static void WriteEvidenceReference(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.EvidenceReference value)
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

        private static void WriteOwnedScope(Utf8JsonWriter writer, Mega.TestExecution.Controls_OwnedProcesses.OwnedScope value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("scopeId");
            WriteText(writer, value.ScopeId);
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WriteEndObject();
        }

        private static void WriteSourceOccurrence(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.SourceOccurrence value)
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

        private static void WriteProducerRef(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ProducerRef value)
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

        private static void WriteEvidenceGap(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.EvidenceGap value)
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

        private static void WriteObservedSession(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.ObservedSession value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("sessionId");
            WriteText(writer, value.SessionId);
            writer.WritePropertyName("occurrence");
            writer.WriteNumberValue(value.Occurrence);
            writer.WriteEndObject();
        }

        private static void WritePolicyTerms(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.PolicyTerms value)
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

        private static void WriteContentBinding(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ContentBinding value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("length");
            WriteLong(writer, value.Length);
            writer.WritePropertyName("sha256");
            WriteText(writer, value.Sha256);
            writer.WriteEndObject();
        }

        private static void WriteExternalReferences(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.ExternalReferences value)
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

        private static void WriteAttemptSummary(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.AttemptSummary value)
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

        private static void WriteTriggerSource(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.TriggerSource value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WritePropertyName("sourceId");
            WriteText(writer, value.SourceId);
            writer.WriteEndObject();
        }

        private static void WriteCommandReference(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.CommandReference value)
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

        private static void WriteProtectedCommandMeaning(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.ProtectedCommandMeaning value)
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

        private static void WriteReviewAnswer(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.ReviewAnswer value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("status");
            writer.WriteStringValue(value.Status.ToString());
            writer.WritePropertyName("readiness");
            WriteReadiness(writer, value.Readiness);
            writer.WritePropertyName("overview");
            WriteReviewOverview(writer, value.Overview);
            writer.WritePropertyName("live");
            WriteLiveSummary(writer, value.Live);
            writer.WritePropertyName("final");
            writer.WriteBooleanValue(value.Final);
            writer.WriteEndObject();
        }

        private static void WriteItemUse(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ItemUse value)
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

        private static void WriteReadiness(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.Readiness value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("kind");
            writer.WriteStringValue(value.Kind.ToString());
            writer.WritePropertyName("pending");
            if (value.Pending.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Pending.Length; i++)
                {
                    writer.WriteStringValue(value.Pending[i].ToString());
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("pendingJobs");
            if (value.PendingJobs.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.PendingJobs.Length; i++)
                {
                    WritePendingJob(writer, value.PendingJobs[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("failure");
            WritePublicationFailure(writer, value.Failure);
            writer.WritePropertyName("unavailable");
            writer.WriteStringValue(value.Unavailable.ToString());
            writer.WritePropertyName("unavailableWhat");
            WriteText(writer, value.UnavailableWhat);
            writer.WriteEndObject();
        }

        private static void WriteCommandAdmission(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.CommandAdmission value)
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

        private static void WriteLocateAnswer(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.LocateAnswer value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("status");
            writer.WriteStringValue(value.Status.ToString());
            writer.WritePropertyName("items");
            if (value.Items.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.Items.Length; i++)
                {
                    WriteLocatedExecution(writer, value.Items[i]);
                }
                writer.WriteEndArray();
            }
            writer.WritePropertyName("traversalComplete");
            writer.WriteBooleanValue(value.TraversalComplete);
            writer.WritePropertyName("continuation");
            WriteCatalogContinuation(writer, value.Continuation);
            writer.WriteEndObject();
        }

        private static void WriteExecutionBinding(Utf8JsonWriter writer, Mega.TestExecution.Enforces_SingleExecutionWriter.ExecutionBinding value)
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

        private static void WriteObservationTime(Utf8JsonWriter writer, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime value)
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

        private static void WriteProcessRef(Utf8JsonWriter writer, Mega.TestExecution.Controls_OwnedProcesses.ProcessRef value)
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

        private static void WriteJobRef(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.JobRef value)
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

        private static void WriteResultPoll(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.ResultPoll value)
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

        private static void WriteExecutionSpine(Utf8JsonWriter writer, Mega.TestExecutionReview.Publishes_SealedReviewBundles.ExecutionSpine value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("executionId");
            WriteText(writer, value.ExecutionId);
            writer.WritePropertyName("externalReferences");
            WriteExternalReferences(writer, value.ExternalReferences);
            writer.WritePropertyName("terminal");
            WriteTerminalSnapshot(writer, value.Terminal);
            writer.WritePropertyName("series");
            WriteSampleSeriesReference(writer, value.Series);
            writer.WritePropertyName("policy");
            WriteFrozenPolicyResolution(writer, value.Policy);
            writer.WritePropertyName("completeness");
            writer.WriteStringValue(value.Completeness.ToString());
            writer.WritePropertyName("coverageLimits");
            if (value.CoverageLimits.IsDefault) writer.WriteNullValue();
            else
            {
                writer.WriteStartArray();
                for (int i = 0; i < value.CoverageLimits.Length; i++)
                {
                    WriteText(writer, value.CoverageLimits[i]);
                }
                writer.WriteEndArray();
            }
            writer.WriteEndObject();
        }

        private static void WritePendingJob(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.PendingJob value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("job");
            WriteJobRef(writer, value.Job);
            writer.WritePropertyName("reason");
            writer.WriteStringValue(value.Reason.ToString());
            writer.WriteEndObject();
        }

        private static void WriteAttemptFact(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Maintains_EvidenceInventory.AttemptFact value)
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

        private static void WriteParticipantIdentity(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.ParticipantIdentity value)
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

        private static void WriteVideoSpecification(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.VideoSpecification value)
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

        private static void WriteStorageRoot(Utf8JsonWriter writer, Mega.TestExecution.Enforces_SingleExecutionWriter.StorageRoot value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("identity");
            WriteText(writer, value.Identity);
            writer.WriteEndObject();
        }

        private static void WriteLiveSummary(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.LiveSummary value)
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

        private static void WriteReadReviewRequest(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.ReadReviewRequest value)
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

        private static void WriteResultDiagnostic(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.ResultDiagnostic value)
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

        private static void WriteCommandDetail(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.CommandDetail value)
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

        private static void WriteExecutionSelector(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.ExecutionSelector value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("executionId");
            WriteText(writer, value.ExecutionId);
            writer.WritePropertyName("externalReferences");
            WriteExternalReferences(writer, value.ExternalReferences);
            writer.WriteEndObject();
        }

        private static void WriteReviewEvidenceRequest(Utf8JsonWriter writer, Mega.TestExecutionReview.Serves_ReviewReads.ReviewEvidenceRequest value)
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

        private static void WriteCommandObservations(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.CommandObservations value)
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

        private static void WriteOwnProcessSample(Utf8JsonWriter writer, Mega.TestExecution.Observes_HostMachine.OwnProcessSample value)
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

        private static void WriteComparisonCell(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.ComparisonCell value)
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

        private static void WriteMachineSample(Utf8JsonWriter writer, Mega.TestExecution.Observes_HostMachine.MachineSample value)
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

        private static void WriteEffectIssuance(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.EffectIssuance value)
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

        private static void WriteEvidenceObligation(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.EvidenceObligation value)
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

        private static void WriteLiveAuthorityEnd(Utf8JsonWriter writer, Mega.TestExecution.Maintains_ExecutionRecord.LiveAuthorityEnd value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WritePropertyName("originalEpoch");
            WriteLong(writer, value.OriginalEpoch);
            writer.WritePropertyName("supersedingEpoch");
            WriteLong(writer, value.SupersedingEpoch);
            writer.WriteEndObject();
        }

        private static void WriteAdmissionTerms(Utf8JsonWriter writer, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.AdmissionTerms value)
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

        private static void WriteMeasuredLong(Utf8JsonWriter writer, Measured<long> value, string unit)
        {
            writer.WriteStartObject(); writer.WriteString("disposition", value.Disposition.ToString());
            writer.WriteString("unit", unit); writer.WritePropertyName("recordedValue");
            WriteLong(writer, value.Value);
            writer.WriteEndObject();
        }

        private static void WriteMeasuredDouble(Utf8JsonWriter writer, Measured<double> value, string unit)
        {
            writer.WriteStartObject(); writer.WriteString("disposition", value.Disposition.ToString());
            writer.WriteString("unit", unit); writer.WritePropertyName("recordedValue");
            WriteDouble(writer, value.Value);
            writer.WriteEndObject();
        }

        private static void WriteMeasuredTicks(Utf8JsonWriter writer, Measured<TimeSpan> value, string unit)
        {
            writer.WriteStartObject(); writer.WriteString("disposition", value.Disposition.ToString());
            writer.WriteString("unit", unit); writer.WritePropertyName("recordedValue");
            WriteLong(writer, value.Value.Ticks);
            writer.WriteEndObject();
        }

        private static void WriteLong(Utf8JsonWriter writer, long value)
        {
            writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
        }

        private static void WriteDouble(Utf8JsonWriter writer, double value)
        {
            writer.WriteStringValue(value == 0 && BitConverter.DoubleToInt64Bits(value) == long.MinValue ? "-0" :
                value.ToString("G17", CultureInfo.InvariantCulture));
        }

        private static void WriteNullableFlag(Utf8JsonWriter writer, bool? value)
        {
            if (value.HasValue) writer.WriteBooleanValue(value.Value); else writer.WriteNullValue();
        }

        // [Constraint] JSON handles valid Unicode. Invalid UTF16 uses exact LE char bytes, not a replacement codec.
        private static void WriteText(Utf8JsonWriter writer, string value)
        {
            if (value == null) { writer.WriteNullValue(); return; }
            bool invalid = false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c >= 0xD800 && c <= 0xDBFF)
                {
                    if (i + 1 < value.Length && value[i + 1] >= 0xDC00 && value[i + 1] <= 0xDFFF) i++;
                    else invalid = true;
                }
                else if (c >= 0xDC00 && c <= 0xDFFF) invalid = true;
            }
            if (!invalid) { writer.WriteStringValue(value); return; }
            var units = new byte[checked(value.Length * 2)];
            for (int i = 0; i < value.Length; i++)
            {
                units[i * 2] = (byte)value[i]; units[i * 2 + 1] = (byte)(value[i] >> 8);
            }
            writer.WriteStartObject(); writer.WriteString("encoding", "utf16le-base64");
            writer.WriteString("data", Convert.ToBase64String(units)); writer.WriteEndObject();
        }
    }
}
