// ◆ Actual public producers/stores and the shipping read entry preserve fixed JSON facts without a private seam.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class OfflineReviewJsonCooperationTest
    {
        private readonly ITestOutputHelper _output;
        public OfflineReviewJsonCooperationTest(ITestOutputHelper output) { _output = output; }

        [Fact]
        public void ReviewProfile_RefusesMissingMalformedOverflowAndUnmatchedRequiredInputs_AndIgnoresOtherModes()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                owner.Seed("resource-profile", new ExternalReferences("profile", "present", "attempt"));
                string[] arguments = { "locate", "--test", "absent", "--max-items", "1", "--max-bytes", "1048576", "--format", "json" };
                var controls = new[]
                {
                    new KeyValuePair<string, string>("MEGA_ER_MAX_SCANS", null),
                    new KeyValuePair<string, string>("MEGA_REVIEW_OUTPUT_TRANSIENT_BYTES", "not-decimal"),
                    new KeyValuePair<string, string>("MEGA_REVIEW_OUTPUT_TRANSIENT_BYTES", "9223372036854775808"),
                    new KeyValuePair<string, string>("MEGA_EI_DECODED_ROW_BYTES", "524288")
                };
                foreach (KeyValuePair<string, string> control in controls)
                {
                    ReviewCommand refused = owner.ReadWithSettings(new Dictionary<string, string> { { control.Key, control.Value } }, arguments);
                    Assert.True(refused.Launch.NormalCompletion && refused.Launch.ExitCode == 2, refused.Describe());
                    Assert.Contains(control.Key, refused.Output);
                    Assert.Empty(Directory.GetFiles(owner.Root, "mega-review-*", SearchOption.AllDirectories));
                }
                ReviewCommand healthy = owner.ReadWithSettings(new Dictionary<string, string>
                {
                    { "MEGA_ENCODER_CHARGED_BYTES_TOTAL", "ignored-invalid" }, { "MEGA_DISPATCH_WINDOW_ITEMS", "0" }
                }, arguments);
                using (JsonDocument document = Json(healthy))
                {
                    Assert.Equal("Page", document.RootElement.GetProperty("answer").GetProperty("status").GetString());
                    Assert.True(document.RootElement.GetProperty("answer").GetProperty("traversalComplete").GetBoolean());
                }
                Assert.Empty(Directory.GetFiles(owner.Root, "mega-review-*", SearchOption.AllDirectories));
            }, _output.WriteLine);
        }

        [Fact]
        public void ReviewOutput_ExactCallerAndStageAllowanceProgresses_OneByteBelowRefusesWithoutLeaking()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                owner.Seed("output-floor", new ExternalReferences("floor", "present", "attempt"));
                string[] arguments = { "locate", "--test", "absent", "--max-items", "1", "--max-bytes", "1048576", "--format", "json" };
                ReviewCommand callerRefused = owner.ReadWithSettings(new Dictionary<string, string>
                {
                    { "MEGA_REVIEW_OUTPUT_TRANSIENT_BYTES", (owner.CallerOutputFloor("locate") - 1).ToString(CultureInfo.InvariantCulture) }
                }, arguments);
                using (JsonDocument document = Json(callerRefused, 2))
                    Assert.Equal("construction-threw", document.RootElement.GetProperty("error").GetProperty("reason").GetString());
                ReviewCommand baseline = owner.Read(arguments);
                using (JsonDocument document = Json(baseline))
                    Assert.Equal("Page", document.RootElement.GetProperty("answer").GetProperty("status").GetString());
                // [Constraint] The entire encoded document is additional owned stage storage, not a replacement for the
                //   separately reserved decoded caller graph. Its public baseline bytes establish this exact course.
                long exact = checked(owner.MinimumOutputBytes("locate") + baseline.RawOutput.LongLength);
                ReviewCommand refused = owner.ReadWithSettings(new Dictionary<string, string>
                {
                    { "MEGA_REVIEW_OUTPUT_TRANSIENT_BYTES", (exact - 1).ToString(CultureInfo.InvariantCulture) }
                }, arguments);
                using (JsonDocument document = Json(refused, 2))
                {
                    Assert.Equal("encode", document.RootElement.GetProperty("error").GetProperty("stage").GetString());
                    Assert.Equal("render-or-console-threw", document.RootElement.GetProperty("error").GetProperty("reason").GetString());
                }
                Assert.Empty(Directory.GetFiles(owner.Root, "mega-review-*", SearchOption.AllDirectories));
                ReviewCommand healthy = owner.ReadWithSettings(new Dictionary<string, string>
                {
                    { "MEGA_REVIEW_OUTPUT_TRANSIENT_BYTES", exact.ToString(CultureInfo.InvariantCulture) }
                }, arguments);
                using (JsonDocument document = Json(healthy))
                {
                    Assert.Equal(0, document.RootElement.GetProperty("answer").GetProperty("items").GetArrayLength());
                    Assert.True(document.RootElement.GetProperty("answer").GetProperty("traversalComplete").GetBoolean());
                }
                Assert.Equal(baseline.RawOutput, healthy.RawOutput);
                using (JsonDocument followup = Json(owner.Read(arguments)))
                    Assert.Equal("Page", followup.RootElement.GetProperty("answer").GetProperty("status").GetString());
                Assert.Empty(Directory.GetFiles(owner.Root, "mega-review-*", SearchOption.AllDirectories));
            }, _output.WriteLine);
        }

        [Fact]
        public void ReviewEvidence_ReservesItsCallerCeilingBeforeTheRead_OneByteBelowRefusesUnwritten_ThenExactProgresses()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                WriterGrant grant = owner.Seed("evidence-floor", new ExternalReferences("evidence", "caller ceiling", "attempt"));
                // [Constraint] An unrecorded item keeps this course free of image intake; its completed non-Bytes read
                //   is the progress.
                var item = new EvidenceReference(grant.Binding.ExecutionId, "unrecorded-item", 1, "unrecorded-generation", 1, new string('0', 64));
                string file = Path.Combine(owner.Root, "evidence.out");
                string[] arguments = EvidenceArguments(grant, item, file, 0);
                ReviewCommand callerRefused = owner.ReadWithSettings(new Dictionary<string, string>
                {
                    { "MEGA_REVIEW_OUTPUT_TRANSIENT_BYTES", (owner.CallerOutputFloor("evidence") - 1).ToString(CultureInfo.InvariantCulture) }
                }, arguments);
                Assert.True(callerRefused.Launch.NormalCompletion && callerRefused.Launch.ExitCode == 2, callerRefused.Describe());
                Assert.Contains("mega: refused: evidence construction threw before read/output admission", callerRefused.Output);
                Assert.False(File.Exists(file));
                ReviewCommand baseline = owner.Read(arguments);
                using (JsonDocument document = Json(baseline, 1))
                    Assert.NotEqual("Bytes", document.RootElement.GetProperty("answer").GetProperty("status").GetString());
                // [Constraint] Answer plus byte copy are caller state; the encoded document is additional owned stage
                //   storage.
                long exact = checked(owner.MinimumOutputBytes("evidence") + baseline.RawOutput.LongLength);
                ReviewCommand refused = owner.ReadWithSettings(new Dictionary<string, string>
                {
                    { "MEGA_REVIEW_OUTPUT_TRANSIENT_BYTES", (exact - 1).ToString(CultureInfo.InvariantCulture) }
                }, arguments);
                using (JsonDocument document = Json(refused, 2))
                {
                    Assert.Equal("encode", document.RootElement.GetProperty("error").GetProperty("stage").GetString());
                    Assert.Equal("render-or-console-threw", document.RootElement.GetProperty("error").GetProperty("reason").GetString());
                }
                ReviewCommand healthy = owner.ReadWithSettings(new Dictionary<string, string>
                {
                    { "MEGA_REVIEW_OUTPUT_TRANSIENT_BYTES", exact.ToString(CultureInfo.InvariantCulture) }
                }, arguments);
                using (Json(healthy, 1)) Assert.Equal(baseline.RawOutput, healthy.RawOutput);
                Assert.False(File.Exists(file));
                Assert.Empty(Directory.GetFiles(owner.Root, "mega-review-*", SearchOption.AllDirectories));
            }, _output.WriteLine);
        }

        [Fact]
        public void ReviewOutput_RefusesUnadmittedTextConstruction_ThenSameStoredUtf16FormatsExactly()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                WriterGrant grant = owner.Seed("formatter-floor", new ExternalReferences("pressure", "same record", "attempt"));
                string value = new string('\uD800', 3072);
                owner.Command(grant, value);
                string[] arguments = { "rows", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId,
                    "--max-items", "100", "--format", "text" };
                ReviewCommand refused = owner.ReadWithSettings(new Dictionary<string, string>
                {
                    { "MEGA_REVIEW_OUTPUT_TRANSIENT_BYTES", owner.MinimumOutputBytes("rows").ToString(CultureInfo.InvariantCulture) }
                }, arguments);
                Assert.True(refused.Launch.NormalCompletion && refused.Launch.ExitCode == 2, refused.Describe());
                Assert.Empty(refused.RawOutput);
                Assert.Contains("review rendering or output threw", refused.Error);
                Assert.Empty(Directory.GetFiles(owner.Root, "mega-review-*", SearchOption.AllDirectories));
                ReviewCommand healthy = owner.Read(arguments);
                Assert.True(healthy.Launch.NormalCompletion && healthy.Launch.ExitCode == 0, healthy.Describe());
                string token = "\"" + Repeat("\\u{D800}", 3072) + "\"";
                Assert.Contains(" fields [ \"\" " + token + " none ]", healthy.Output);
                Assert.Contains(" message " + token + " omitted-bytes 19", healthy.Output);
                foreach (byte encoded in healthy.RawOutput) Assert.InRange(encoded, (byte)0, (byte)127);
                using (JsonDocument document = Json(Rows(owner, grant)))
                {
                    JsonElement command = document.RootElement.GetProperty("answer").GetProperty("timeline")[0].GetProperty("command");
                    Assert.Equal(value, Text(command.GetProperty("admission").GetProperty("meaning").GetProperty("originalFields")[1]));
                }
                Assert.Empty(Directory.GetFiles(owner.Root, "mega-review-*", SearchOption.AllDirectories));
            }, _output.WriteLine);
        }

        [Fact]
        public void ReviewJson_UsesVersion1AndPreservesEmptyLocateAndItsOriginalBoundedSelection()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                owner.Seed("json-baseline", new ExternalReferences("json-run", "present-test", "attempt-1"));
                ReviewCommand plain = owner.Read("locate", "--test", "missing-test", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(plain.Launch.NormalCompletion && plain.Launch.ExitCode == 0, plain.Describe());
                Assert.Contains("items: 0", plain.Output);
                ReviewCommand json = owner.Read("locate", "--test", "missing-test", "--max-items", "1", "--max-bytes", "1048576", "--format", "json");
                Assert.True(json.Launch.NormalCompletion && json.Launch.ExitCode == 0, json.Describe());
                using (JsonDocument document = JsonDocument.Parse(json.Output))
                {
                    JsonElement root = document.RootElement;
                    Assert.Equal("mega.offline-review", root.GetProperty("schema").GetString());
                    Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
                    Assert.Equal("locate", root.GetProperty("view").GetString());
                    Assert.Equal("missing-test", root.GetProperty("request").GetProperty("selector").GetProperty("externalReferences").GetProperty("test").GetString());
                    Assert.Equal(1, root.GetProperty("request").GetProperty("maxItems").GetInt32());
                    Assert.Equal("1048576", root.GetProperty("request").GetProperty("maxBytes").GetString());
                    Assert.Equal("Page", root.GetProperty("answer").GetProperty("status").GetString());
                    Assert.Equal(0, root.GetProperty("answer").GetProperty("items").GetArrayLength());
                    Assert.Equal(JsonValueKind.Null, root.GetProperty("answer").GetProperty("continuation").ValueKind);
                    Assert.True(root.GetProperty("answer").GetProperty("traversalComplete").GetBoolean());
                }
            }, _output.WriteLine);
        }

        [Fact]
        public void ReviewJson_PreservesRepeatedEscapedNamesAndFullCatalogContinuation()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                string name = "same \"test\"\\folder\n\u00E9\U0001F680";
                WriterGrant first = owner.Seed("name-attempt-1", new ExternalReferences("run-1", name, "attempt-1"));
                WriterGrant second = owner.Seed("name-attempt-2", new ExternalReferences("run-1", name, "attempt-2"));
                owner.Seed("different-test", new ExternalReferences("run-1", "other", "attempt-3"));
                var identities = new HashSet<string>(StringComparer.Ordinal);
                JsonElement? continuation = null;
                bool complete = false;
                for (int page = 0; page < 8; page++)
                {
                    var arguments = new List<string> { "locate", "--test", name, "--max-items", "1", "--max-bytes", "1048576", "--format", "json" };
                    if (continuation.HasValue)
                    {
                        JsonElement value = continuation.Value;
                        Assert.Equal(owner.DataRoot, Text(value.GetProperty("root").GetProperty("identity")));
                        Assert.Equal(name, Text(value.GetProperty("selector").GetProperty("externalReferences").GetProperty("test")));
                        Assert.Equal(1, value.GetProperty("maxItems").GetInt32());
                        Assert.Equal("1048576", value.GetProperty("maxBytes").GetString());
                        arguments.AddRange(new[] { "--after-key", Text(value.GetProperty("afterKey")),
                            "--from-start", value.GetProperty("fromStart").GetBoolean() ? "true" : "false",
                            "--clean-so-far", value.GetProperty("cleanSoFar").GetBoolean() ? "true" : "false" });
                    }
                    using (JsonDocument document = Json(owner.Read(arguments.ToArray())))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        Assert.Equal("Page", answer.GetProperty("status").GetString());
                        foreach (JsonElement located in answer.GetProperty("items").EnumerateArray())
                        {
                            JsonElement item = located.GetProperty("item");
                            Assert.Equal(name, Text(item.GetProperty("externalReferences").GetProperty("test")));
                            JsonElement binding = item.GetProperty("binding");
                            Assert.True(identities.Add(Text(binding.GetProperty("executionId")) + "/" + Text(binding.GetProperty("activationId"))));
                        }
                        JsonElement next = answer.GetProperty("continuation");
                        if (next.ValueKind == JsonValueKind.Null)
                        {
                            complete = answer.GetProperty("traversalComplete").GetBoolean();
                            break;
                        }
                        continuation = next.Clone();
                    }
                }
                Assert.True(complete);
                Assert.Equal(2, identities.Count);
                Assert.Contains(first.Binding.ExecutionId + "/" + first.Binding.ActivationId, identities);
                Assert.Contains(second.Binding.ExecutionId + "/" + second.Binding.ActivationId, identities);
            }, _output.WriteLine);
        }

        [Fact]
        public void ReviewJson_PreservesNullEmptyEscapesAndOriginalUtf16CodeUnits()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                string[] values = { null, "", "\"\\\t\r\n\u0000", "literal\\uD800", "\u00E9\U0001F680", "\uD800", "\uDC00",
                    new string('a', 1023) + "\U0001F680" + new string('\u0000', 4097),
                    new string('\uD800', 3070), new string('\uD800', 3071), new string('\uD800', 3072) };
                string[] tokens = { "none", "\"\"", "\"\\\"\\\\\\t\\r\\n\\u{0}\"", "\"literal\\\\uD800\"",
                    "\"\\u{E9}\\u{1F680}\"", "\"\\u{D800}\"", "\"\\u{DC00}\"",
                    "\"" + new string('a', 1023) + "\\u{1F680}" + Repeat("\\u{0}", 4097) + "\"",
                    "\"" + Repeat("\\u{D800}", 3070) + "\"", "\"" + Repeat("\\u{D800}", 3071) + "\"", "\"" + Repeat("\\u{D800}", 3072) + "\"" };
                for (int i = 0; i < values.Length; i++)
                {
                    string text = values[i];
                    WriterGrant grant = owner.Seed("unicode-" + i.ToString(CultureInfo.InvariantCulture), new ExternalReferences("unicode", text, ""));
                    owner.Command(grant, text);
                    ReviewCommand read = Rows(owner, grant);
                    foreach (byte encoded in read.RawOutput) Assert.InRange(encoded, (byte)0, (byte)127);
                    using (JsonDocument document = Json(read))
                    {
                        JsonElement command = document.RootElement.GetProperty("answer").GetProperty("timeline")[0].GetProperty("command");
                        JsonElement meaning = command.GetProperty("admission").GetProperty("meaning");
                        Assert.Equal("", Text(meaning.GetProperty("group")));
                        Assert.Equal(JsonValueKind.Null, meaning.GetProperty("collectionRowKey").ValueKind);
                        Assert.Equal(text, Text(meaning.GetProperty("originalFields")[1]));
                        Assert.Equal(JsonValueKind.Null, meaning.GetProperty("originalFields")[2].ValueKind);
                        JsonElement observations = command.GetProperty("result").GetProperty("observations");
                        Assert.Equal(text, Text(observations.GetProperty("diagnostics")[0].GetProperty("message")));
                        Assert.Equal(19, observations.GetProperty("diagnostics")[0].GetProperty("omittedBytes").GetInt32());
                        Assert.Equal(JsonValueKind.Null, observations.GetProperty("diagnostics")[1].ValueKind);
                        Assert.Equal(text, Text(observations.GetProperty("details")[0].GetProperty("cells")[0].GetProperty("protectedExpected")));
                        Assert.Equal(JsonValueKind.Null, observations.GetProperty("details")[0].GetProperty("cells")[1].ValueKind);
                        Assert.False(meaning.TryGetProperty("protectedInputDigest", out JsonElement excluded));
                    }
                    ReviewCommand plain = owner.Read("rows", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId,
                        "--max-items", "100", "--format", "text");
                    Assert.True(plain.Launch.NormalCompletion && plain.Launch.ExitCode == 0, plain.Describe());
                    Assert.Contains(" fields [ \"\" " + tokens[i] + " none ]", plain.Output);
                    Assert.Contains(" message " + tokens[i] + " omitted-bytes 19", plain.Output);
                }
            }, _output.WriteLine);
        }

        [Fact]
        public void ReviewOutput_PreservesLongLifecycleQuotedFieldsAndRawClockDomainThroughThePublicRecord()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                WriterGrant grant = owner.Seed("lifecycle-text", new ExternalReferences("lifecycle", "long fields", "attempt"));
                string value = new string('x', 1025) + "\u00E9\U0001F680\uD800";
                string token = "\"" + new string('x', 1025) + "\\u{E9}\\u{1F680}\\u{D800}\"";
                var at = OfflineReviewJsonCase.At(OfflineReviewJsonCase.BaseTick + 12);
                var source = new Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime(value, at.SourceKnown, at.SourceTick,
                    at.ReceiptTick, at.UtcDisposition, at.UtcBefore, at.UtcAfter, at.Shape, at.Precision);
                var fact = new LifecycleFact("lifecycle-field-control", LifecycleFactKind.BoundaryObservation, BoundaryKind.Encoder,
                    BoundaryObservationKind.Unknown, ObservedEffect.Unknown, TerminalDeliveryStanding.None, value, null, null,
                    at, source, at, OwnClosureScope.Session, new ObservedSession(value, int.MaxValue),
                    new ObservedSession(value, 7), null, 0);
                LifecycleAnswer written = owner.Record.History.RecordLifecycle(new LifecycleRequest(grant, fact, owner.Cut()), CancellationToken.None);
                Assert.Equal(LifecycleStatus.Accepted, written.Status);
                ReviewCommand plain = owner.Read("rows", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId,
                    "--max-items", "100", "--format", "text");
                Assert.True(plain.Launch.NormalCompletion && plain.Launch.ExitCode == 0, plain.Describe());
                Assert.Contains(" participant-id " + token + " participant none command none source " + token + " false ", plain.Output);
                Assert.Contains(" closure-scope Session closure-target ( id " + token + " occurrence 2147483647 ) session ( id " + token + " occurrence 7 ) authority-end none", plain.Output);
                using (JsonDocument document = Json(Rows(owner, grant)))
                {
                    JsonElement lifecycle = document.RootElement.GetProperty("answer").GetProperty("timeline")[0].GetProperty("lifecycle");
                    Assert.Equal(value, Text(lifecycle.GetProperty("participantId")));
                    Assert.Equal(value, Text(lifecycle.GetProperty("source").GetProperty("clockDomain")));
                    Assert.Equal(value, Text(lifecycle.GetProperty("closureTarget").GetProperty("sessionId")));
                    Assert.Equal(int.MaxValue, lifecycle.GetProperty("closureTarget").GetProperty("occurrence").GetInt32());
                    Assert.Equal((OfflineReviewJsonCase.BaseTick + 12).ToString(CultureInfo.InvariantCulture),
                        lifecycle.GetProperty("observed").GetProperty("receiptTick").GetString());
                    Assert.Equal(value, Text(lifecycle.GetProperty("session").GetProperty("sessionId")));
                }
                Assert.Empty(Directory.GetFiles(owner.Root, "mega-review-*", SearchOption.AllDirectories));
            }, _output.WriteLine);
        }

        [Fact]
        public void ReviewOutput_RefusesAFailedStageCreationWithoutStdoutOrOverwritingItsParent_ThenProgresses()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                WriterGrant grant = owner.Seed("stage-parent-collision", new ExternalReferences("stage", "owned parent", "attempt"));
                string blocked = Path.Combine(owner.Root, "occupied-stage-parent");
                byte[] sentinel = { 13, 17, 23, 31 };
                File.WriteAllBytes(blocked, sentinel);
                foreach (string format in new[] { "json", "text" })
                {
                    ReviewCommand failed = owner.ReadWithTemporaryRoot(blocked, "overview", "--execution", grant.Binding.ExecutionId,
                        grant.Binding.ActivationId, "--format", format);
                    Assert.True(failed.Launch.NormalCompletion && failed.Launch.ExitCode == 2, failed.Describe());
                    Assert.Empty(failed.RawOutput);
                    Assert.Contains("mega: refused:", failed.Error);
                    Assert.Contains(format == "json" ? "JSON error output failed" : "review rendering or output threw", failed.Error);
                    Assert.Equal(sentinel, File.ReadAllBytes(blocked));
                    Assert.Empty(Directory.GetFiles(owner.Root, "mega-review-*", SearchOption.AllDirectories));
                    ReviewCommand healthy = owner.Read("overview", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId,
                        "--format", format);
                    Assert.True(healthy.Launch.NormalCompletion && healthy.Launch.ExitCode == 0, healthy.Describe());
                    if (format == "json") using (JsonDocument document = Json(healthy))
                        Assert.Equal("Found", document.RootElement.GetProperty("answer").GetProperty("status").GetString());
                    else Assert.Contains("overview: Found", healthy.Output);
                    Assert.Empty(Directory.GetFiles(owner.Root, "mega-review-*", SearchOption.AllDirectories));
                }
            }, _output.WriteLine);
        }

        [Fact]
        public void ReviewJson_PreservesInt64CoordinatesUnknownTimeAndMeasuredZero()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                WriterGrant grant = owner.Seed("raw-times", new ExternalReferences(null, "", null));
                owner.Command(grant, "timed");
                owner.Command(grant, "unmeasured", missing: true);
                owner.Command(grant, "no-collection", notCollected: true);
                using (JsonDocument document = Json(Rows(owner, grant)))
                {
                    JsonElement timeline = document.RootElement.GetProperty("answer").GetProperty("timeline");
                    Assert.Equal(3, timeline.GetArrayLength());
                    JsonElement started = timeline[0].GetProperty("command").GetProperty("admission").GetProperty("started");
                    Assert.False(started.GetProperty("sourceKnown").GetBoolean());
                    Assert.Equal((long.MinValue + 31).ToString(CultureInfo.InvariantCulture), started.GetProperty("sourceTick").GetString());
                    Assert.Equal((OfflineReviewJsonCase.BaseTick + 1).ToString(CultureInfo.InvariantCulture), started.GetProperty("receiptTick").GetString());
                    Assert.Equal("Unavailable", started.GetProperty("utcDisposition").GetString());
                    Assert.Equal("2026-10-28T11:12:13.0000017+02:00", started.GetProperty("utcBefore").GetString());
                    Assert.Equal("2026-10-28T11:12:13.0000026+02:00", started.GetProperty("utcAfter").GetString());
                    Assert.Equal("7", started.GetProperty("precisionTicks").GetString());
                    Assert.Equal("130000000", timeline[0].GetProperty("command").GetProperty("admission").GetProperty("meaning").GetProperty("effectiveTimeoutTicks").GetString());
                    JsonElement first = timeline[0].GetProperty("command").GetProperty("result").GetProperty("observations");
                    JsonElement second = timeline[1].GetProperty("command").GetProperty("result").GetProperty("observations");
                    Assert.Equal("0", first.GetProperty("elapsedTicks").GetString());
                    Assert.Equal(JsonValueKind.Null, second.GetProperty("elapsedTicks").ValueKind);
                    Assert.Equal(JsonValueKind.Null, second.GetProperty("details").ValueKind);
                    Assert.Equal(JsonValueKind.Null, second.GetProperty("diagnostics").ValueKind);
                    Assert.Equal(JsonValueKind.Null, second.GetProperty("polls").ValueKind);
                    Assert.Equal("TextContent", timeline[0].GetProperty("command").GetProperty("admission").GetProperty("meaning").GetProperty("readSelection").GetProperty("kind").GetString());
                    Assert.Equal("None", timeline[1].GetProperty("command").GetProperty("admission").GetProperty("meaning").GetProperty("readSelection").GetProperty("kind").GetString());
                    Assert.Equal(0, timeline[1].GetProperty("command").GetProperty("admission").GetProperty("meaning").GetProperty("originalFields").GetArrayLength());
                    JsonElement empty = timeline[2].GetProperty("command").GetProperty("result").GetProperty("observations");
                    Assert.Equal("NotCollected", empty.GetProperty("diagnosticsCollection").GetString());
                    Assert.Equal(0, empty.GetProperty("details").GetArrayLength());
                    Assert.Equal(0, empty.GetProperty("diagnostics").GetArrayLength());
                    Assert.Equal(0, empty.GetProperty("polls").GetArrayLength());
                }
            }, _output.WriteLine);
        }

        [Fact]
        public void ReviewJson_PreservesPublishedPolicyCommandJobGapAndFilteredPageLinks()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                WriterGrant grant = owner.Seed("published-facts", new ExternalReferences("run", "failed-source-case", "attempt"), true);
                CommandReceipt failed = owner.Command(grant, "literal console 500", failed: true);
                owner.Command(grant, "unknown-completion", uncertain: true);
                owner.Samples(grant);
                owner.Still(grant, out _);
                owner.Gap(grant);
                JobRef job = owner.FailedPreSubmitJob(grant, failed.Fact.Admission.Reference);
                SourceManifest manifest = owner.Publish(grant);
                bool temporaryFramesOwed = false;
                long cleanupAt = 0;
                EvidenceAnswer inventory = BoundedCooperationReads.Evidence(owner.Inventory.Read,
                    new ReadEvidenceRequest(grant.Binding, null, EvidenceReadSelection.ForOpenCleanup(), 0,
                        new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(1024 * 1024), null, owner.Cut()), page =>
                    {
                        Assert.False(page.Cleanup.IsDefault);
                        // [Constraint] A filtered cleanup cursor owns its physical position; returned count is not a
                        //   next request.
                        Assert.True(page.FromIndex >= cleanupAt);
                        cleanupAt = page.FromIndex;
                        foreach (CleanupDuty duty in page.Cleanup)
                            temporaryFramesOwed |= duty.Kind == CleanupKind.TemporaryFrames && !duty.Done;
                    });
                Assert.Equal(EvidenceReadStatus.Ready, inventory.Status);
                Assert.True(temporaryFramesOwed);
                Assert.Equal(SealedExecutionStorage.PinnedHistory, manifest.Execution.Storage);
                Assert.NotNull(manifest.Execution.Pin);
                Assert.NotNull(manifest.Execution.Summary);
                using (JsonDocument overview = Json(owner.Read("overview", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId, "--format", "json")))
                {
                    JsonElement answer = overview.RootElement.GetProperty("answer");
                    Assert.True(answer.GetProperty("final").GetBoolean());
                    JsonElement spine = answer.GetProperty("overview").GetProperty("spine");
                    Assert.Equal("Failed", spine.GetProperty("terminal").GetProperty("outcome").GetString());
                    Assert.Equal(manifest.Execution.Summary.Terminal.Basis.FactId, Text(spine.GetProperty("terminal").GetProperty("basis").GetProperty("factId")));
                    Assert.False(spine.TryGetProperty("runnerVerdict", out JsonElement noVerdict));
                    Assert.Equal(owner.Policy.Digest, Text(spine.GetProperty("policy").GetProperty("digest")));
                    JsonElement terms = spine.GetProperty("policy").GetProperty("terms");
                    Assert.Equal("2500000", terms.GetProperty("capture").GetProperty("frameCadenceTicks").GetString());
                    Assert.Equal("7500000", terms.GetProperty("capture").GetProperty("sampleCadenceTicks").GetString());
                    Assert.Equal(71, terms.GetProperty("capture").GetProperty("jpegQuality").GetInt32());
                    Assert.Equal(61, terms.GetProperty("admission").GetProperty("startBelowCpuPercent").GetInt32());
                    Assert.Equal("300000000", terms.GetProperty("admission").GetProperty("workerIdleBoundTicks").GetString());
                    Assert.Equal(manifest.Reference.ManifestDigest, Text(answer.GetProperty("overview").GetProperty("sourceManifestDigest")));
                }
                List<JsonElement> pages = AllRows(owner, grant);
                Assert.True(pages.Count > 1);
                bool uncertainty = false, held = false, linkedJob = false, gap = false, trigger = false;
                foreach (JsonElement page in pages)
                {
                    JsonElement answer = page.GetProperty("answer");
                    Assert.True(answer.GetProperty("final").GetBoolean());
                    Assert.Equal(long.MaxValue.ToString(CultureInfo.InvariantCulture), answer.GetProperty("applied").GetProperty("toSequence").GetString());
                    foreach (JsonElement row in answer.GetProperty("timeline").EnumerateArray())
                    {
                        JsonElement command = row.GetProperty("command");
                        if (command.ValueKind != JsonValueKind.Null && command.GetProperty("stage").GetString() == "Uncertain")
                        {
                            uncertainty = true;
                            Assert.Equal("CompletionUnobserved", command.GetProperty("uncertainty").GetString());
                            Assert.Equal(JsonValueKind.Null, command.GetProperty("result").ValueKind);
                            Assert.Equal("Interrupted", command.GetProperty("observations").GetProperty("diagnosticsCollection").GetString());
                        }
                    }
                    foreach (JsonElement item in answer.GetProperty("index").EnumerateArray())
                        held |= item.GetProperty("occurrence").GetProperty("held").GetBoolean();
                    foreach (JsonElement value in answer.GetProperty("jobs").EnumerateArray())
                    {
                        if (Text(value.GetProperty("job").GetProperty("jobId")) != job.JobId) continue;
                        linkedJob = true;
                        Assert.Equal(job.AcceptedRevision.ToString(CultureInfo.InvariantCulture), value.GetProperty("job").GetProperty("acceptedRevision").GetString());
                        Assert.Equal("Irrecoverable", value.GetProperty("disposition").GetString());
                        Assert.Equal("deliberate corpus pre-submit failure", Text(value.GetProperty("failure").GetProperty("reason")));
                        Assert.Equal(23, value.GetProperty("failure").GetProperty("omittedBytes").GetInt32());
                        Assert.Equal("window-1", Text(value.GetProperty("windows")[0].GetProperty("windowId")));
                        Assert.True(value.GetProperty("windows")[0].GetProperty("clamped").GetBoolean());
                        Assert.True(value.GetProperty("windows")[0].GetProperty("frames")[0].GetProperty("occurrence").GetProperty("held").GetBoolean());
                        Assert.Equal("intentional corpus gap", Text(value.GetProperty("windows")[0].GetProperty("missing")[0].GetProperty("diagnostics")));
                    }
                    gap |= answer.GetProperty("gaps").GetArrayLength() > 0;
                    trigger |= answer.GetProperty("triggers").GetArrayLength() > 0;
                }
                Assert.True(uncertainty && held && linkedJob && gap && trigger);
                using (JsonDocument filtered = Json(owner.Read("rows", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId,
                    "--max-items", "100", "--session", "session-1", "--format", "json")))
                    Assert.True(filtered.RootElement.GetProperty("answer").GetProperty("unknownExcluded").GetInt32() > 0);
                string continuation = pages[0].GetProperty("answer").GetProperty("continuation").GetString();
                using (JsonDocument refused = Json(owner.Read("rows", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId,
                    "--max-items", "2", "--after", continuation, "--gaps-only", "--format", "json"), 1))
                    Assert.Equal("Refused", refused.RootElement.GetProperty("answer").GetProperty("status").GetString());
            }, _output.WriteLine);
        }

        [Fact]
        public void ReviewJson_PreservesEveryRawResourceCounterAndPublishedSeriesPin()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                WriterGrant grant = owner.Seed("resource-facts", new ExternalReferences("resources", "raw-counter", "attempt"), true);
                owner.Samples(grant);
                SourceManifest manifest = owner.Publish(grant);
                using (JsonDocument first = Json(Series(owner, grant, manifest, 0)))
                {
                    JsonElement answer = first.RootElement.GetProperty("answer");
                    Assert.Equal("3", answer.GetProperty("total").GetString());
                    Assert.False(answer.GetProperty("exhausted").GetBoolean());
                    JsonElement sample = answer.GetProperty("samples")[0];
                    Measured(sample.GetProperty("cpuPercent"), "Unavailable", "percent-of-machine", "NaN");
                    Measured(sample.GetProperty("cpuBusyTime"), "Absent", "tick100ns", (long.MinValue + 11).ToString(CultureInfo.InvariantCulture));
                    Measured(sample.GetProperty("cpuCapacityTime"), "Unavailable", "tick100ns", (long.MaxValue - 13).ToString(CultureInfo.InvariantCulture));
                    Measured(sample.GetProperty("memoryInUseBytes"), "Unavailable", "byte", "9007199254740995");
                    Measured(sample.GetProperty("memoryAvailableBytes"), "Absent", "byte", "37");
                    Measured(sample.GetProperty("freeDiskBytes"), "Observed", "byte", "0");
                    Assert.Equal(JsonValueKind.Null, sample.GetProperty("own").ValueKind);
                }
                using (JsonDocument second = Json(Series(owner, grant, manifest, 1)))
                {
                    JsonElement sample = second.RootElement.GetProperty("answer").GetProperty("samples")[0];
                    Measured(sample.GetProperty("cpuPercent"), "Observed", "percent-of-machine", "-0");
                    Assert.Equal(0, sample.GetProperty("own").GetArrayLength());
                }
                using (JsonDocument third = Json(Series(owner, grant, manifest, 2)))
                {
                    JsonElement answer = third.RootElement.GetProperty("answer");
                    Assert.True(answer.GetProperty("exhausted").GetBoolean());
                    Measured(answer.GetProperty("samples")[0].GetProperty("cpuPercent"), "Observed", "percent-of-machine",
                        12.345678901234567.ToString("G17", CultureInfo.InvariantCulture));
                    JsonElement own = answer.GetProperty("samples")[0].GetProperty("own");
                    Assert.Equal(2, own.GetArrayLength());
                    Assert.Equal(JsonValueKind.Null, own[1].ValueKind);
                    Assert.Equal(owner.RecordedProcess.Pid, own[0].GetProperty("process").GetProperty("pid").GetInt32());
                    Assert.Equal(owner.RecordedProcess.StartTime.ToString("o", CultureInfo.InvariantCulture), own[0].GetProperty("process").GetProperty("startTime").GetString());
                    Assert.Equal(grant.Binding.ExecutionId, Text(own[0].GetProperty("process").GetProperty("scope").GetProperty("scopeId")));
                    Measured(own[0].GetProperty("cpuPercentOfMachine"), "Absent", "percent-of-machine", "Infinity");
                    Measured(own[0].GetProperty("processorTime"), "Unavailable", "tick100ns", (long.MinValue + 27).ToString(CultureInfo.InvariantCulture));
                    Measured(own[0].GetProperty("privateBytes"), "Absent", "byte", "9007199254740997");
                    Measured(own[0].GetProperty("ioReadBytes"), "Unavailable", "byte", (long.MaxValue - 1).ToString(CultureInfo.InvariantCulture));
                    Measured(own[0].GetProperty("ioWriteBytes"), "Observed", "byte", "0");
                }
                using (JsonDocument mismatch = Json(Series(owner, grant, manifest, 0, new string('0', 64)), 1))
                {
                    JsonElement answer = mismatch.RootElement.GetProperty("answer");
                    Assert.Equal("Unavailable", answer.GetProperty("status").GetString());
                    Assert.Equal("DigestMismatch", answer.GetProperty("unavailable").GetString());
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("samples").ValueKind);
                }
            }, _output.WriteLine);
        }

        [Fact]
        public void ReviewJson_ReportsQualifiedPayloadDigestWriteAndCollisionOutcomes()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                WriterGrant grant = owner.Seed("payload-facts", new ExternalReferences("payload", "qualified bytes", "attempt"), true);
                EvidenceReference item = owner.Still(grant, out byte[] expected);
                string output = Path.Combine(owner.Root, "payload.out");
                using (JsonDocument result = Json(Evidence(owner, grant, item, output, 0)))
                {
                    JsonElement root = result.RootElement;
                    Assert.Equal("Bytes", root.GetProperty("answer").GetProperty("status").GetString());
                    Assert.Equal(item.Length.ToString(CultureInfo.InvariantCulture), root.GetProperty("answer").GetProperty("bytes").GetProperty("length").GetString());
                    Assert.Equal(output, Text(root.GetProperty("answer").GetProperty("bytes").GetProperty("file")));
                    Assert.True(root.GetProperty("output").GetProperty("referenceMatched").GetBoolean());
                    Assert.True(root.GetProperty("output").GetProperty("wholeItemDigestMatched").GetBoolean());
                    Assert.Equal("Written", root.GetProperty("output").GetProperty("write").GetString());
                }
                Assert.Equal(expected, File.ReadAllBytes(output));
                Assert.Equal(item.Sha256, OfflineReviewJsonCase.Hash(File.ReadAllBytes(output)));
                using (JsonDocument collision = Json(Evidence(owner, grant, item, output, 0), 2))
                {
                    Assert.Equal("AlreadyExists", collision.RootElement.GetProperty("output").GetProperty("write").GetString());
                    Assert.Equal(JsonValueKind.Null, collision.RootElement.GetProperty("answer").GetProperty("bytes").GetProperty("file").ValueKind);
                }
                Assert.Equal(expected, File.ReadAllBytes(output));
                string partialPath = Path.Combine(owner.Root, "partial.out");
                using (JsonDocument partial = Json(Evidence(owner, grant, item, partialPath, 1)))
                    Assert.Equal(JsonValueKind.Null, partial.RootElement.GetProperty("output").GetProperty("wholeItemDigestMatched").ValueKind);
                var expectedPartial = new byte[expected.Length - 1];
                Array.Copy(expected, 1, expectedPartial, 0, expectedPartial.Length);
                Assert.Equal(expectedPartial, File.ReadAllBytes(partialPath));
                string refusedPath = Path.Combine(owner.Root, "refused.out");
                var wrong = new EvidenceReference(item.ExecutionId, item.ItemId, item.InventoryRevision, item.Generation, item.Length, new string('0', 64));
                using (JsonDocument refused = Json(Evidence(owner, grant, wrong, refusedPath, 0), 1))
                {
                    Assert.NotEqual("Bytes", refused.RootElement.GetProperty("answer").GetProperty("status").GetString());
                    Assert.Equal(JsonValueKind.Null, refused.RootElement.GetProperty("output").GetProperty("write").ValueKind);
                }
                Assert.False(File.Exists(refusedPath));
                Assert.True(Directory.Exists(owner.Root));
                Assert.Equal(expected, File.ReadAllBytes(output));
            }, _output.WriteLine);
        }

        [Fact]
        public void ReviewJson_RejectsBadFormatAndKeepsAbsentSeparateFromEmptySuccess()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                WriterGrant grant = owner.Seed("input-facts", new ExternalReferences("input", "format controls", "attempt"));
                foreach (string[] suffix in new[] { new[] { "--format", "yaml" }, new[] { "--format", "json", "--format", "text" } })
                {
                    var arguments = new List<string> { "overview", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId };
                    arguments.AddRange(suffix);
                    ReviewCommand refused = owner.Read(arguments.ToArray());
                    Assert.True(refused.Launch.NormalCompletion && refused.Launch.ExitCode == 2, refused.Describe());
                    Assert.Contains("mega: refused:", refused.Output);
                }
                using (JsonDocument absent = Json(owner.Read("overview", "--execution", "no-such-execution", "no-such-activation", "--format", "json"), 1))
                {
                    JsonElement answer = absent.RootElement.GetProperty("answer");
                    Assert.Equal("Absent", answer.GetProperty("status").GetString());
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("overview").ValueKind);
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("live").ValueKind);
                }
                ReviewCommand text = owner.Read("overview", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId, "--format", "text");
                Assert.True(text.Launch.NormalCompletion && text.Launch.ExitCode == 0, text.Describe());
                Assert.Contains("overview: Found", text.Output);
                CommandReceipt failed = owner.Command(grant, "retained live failure", failed: true, missing: true);
                Assert.Equal(CommandIntent.SetOperationTimeout, failed.Fact.Admission.Meaning.Intent);
                Assert.Equal(EffectiveClassification.Blocking, failed.Fact.Admission.Classification);
                Assert.Equal(ObjectiveResultKind.Failed, failed.Fact.Result.Kind);
                Assert.NotNull(failed.Terminal);
                using (JsonDocument live = Json(owner.Read("overview", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId, "--format", "json")))
                {
                    JsonElement answer = live.RootElement.GetProperty("answer");
                    Assert.Equal("Found", answer.GetProperty("status").GetString());
                    Assert.False(answer.GetProperty("final").GetBoolean());
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("overview").ValueKind);
                    JsonElement summary = answer.GetProperty("live");
                    Assert.Equal(grant.Binding.ExecutionId, Text(summary.GetProperty("executionId")));
                    Assert.Equal("Unknown", summary.GetProperty("completeness").GetString());
                    Assert.Equal("Failed", summary.GetProperty("terminal").GetProperty("outcome").GetString());
                    Assert.Equal(failed.Terminal.Basis.FactId, Text(summary.GetProperty("terminal").GetProperty("basis").GetProperty("factId")));
                    JsonElement counts = summary.GetProperty("counts");
                    Assert.Equal("1", counts.GetProperty("timeline").GetString());
                    Assert.Equal("0", counts.GetProperty("index").GetString());
                    Assert.Equal("0", counts.GetProperty("jobs").GetString());
                    Assert.Equal("0", counts.GetProperty("triggers").GetString());
                    Assert.Equal("0", counts.GetProperty("gaps").GetString());
                }
            }, _output.WriteLine);
        }

        private static JsonDocument Json(ReviewCommand command, int exit = 0)
        {
            Assert.True(command.Launch.NormalCompletion && command.Launch.LauncherConsoleAttached &&
                !command.Launch.ForcedCleanup && command.Launch.CleanupConfirmed && command.Launch.LiveMembers == 0, command.Describe());
            Assert.Equal(exit, command.Launch.ExitCode);
            JsonDocument document = JsonDocument.Parse(command.Output);
            Assert.Equal("mega.offline-review", document.RootElement.GetProperty("schema").GetString());
            Assert.Equal(1, document.RootElement.GetProperty("schemaVersion").GetInt32());
            Assert.Equal(exit, document.RootElement.GetProperty("entryExit").GetInt32());
            return document;
        }

        private static string Repeat(string token, int count)
        {
            var text = new StringBuilder();
            for (int i = 0; i < count; i++) text.Append(token);
            return text.ToString();
        }

        private static ReviewCommand Rows(OfflineReviewJsonCase owner, WriterGrant grant)
        {
            return owner.Read("rows", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId, "--max-items", "100", "--format", "json");
        }

        private static List<JsonElement> AllRows(OfflineReviewJsonCase owner, WriterGrant grant)
        {
            var pages = new List<JsonElement>();
            string after = null;
            for (int page = 0; page < 32; page++)
            {
                var arguments = new List<string> { "rows", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId, "--max-items", "2", "--format", "json" };
                if (after != null) arguments.AddRange(new[] { "--after", after });
                using (JsonDocument document = Json(owner.Read(arguments.ToArray())))
                {
                    pages.Add(document.RootElement.Clone());
                    JsonElement continuation = document.RootElement.GetProperty("answer").GetProperty("continuation");
                    if (continuation.ValueKind == JsonValueKind.Null) return pages;
                    after = continuation.GetString();
                }
            }
            throw new InvalidOperationException("bounded corpus row traversal did not end");
        }

        private static ReviewCommand Series(OfflineReviewJsonCase owner, WriterGrant grant, SourceManifest manifest, long from, string sha = null)
        {
            return owner.Read("series", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId, "--from-index", from.ToString(CultureInfo.InvariantCulture),
                "--max-items", "1", "--series-count", manifest.Series.Count.ToString(CultureInfo.InvariantCulture), "--series-sha256", sha ?? manifest.Series.Sha256,
                "--series-revision", manifest.Series.Revision.ToString(CultureInfo.InvariantCulture), "--format", "json");
        }

        private static ReviewCommand Evidence(OfflineReviewJsonCase owner, WriterGrant grant, EvidenceReference item, string output, long offset)
        {
            return owner.Read(EvidenceArguments(grant, item, output, offset));
        }

        private static string[] EvidenceArguments(WriterGrant grant, EvidenceReference item, string output, long offset)
        {
            return new[] { "evidence", "--execution", grant.Binding.ExecutionId, grant.Binding.ActivationId, "--item-id", item.ItemId,
                "--inventory-revision", item.InventoryRevision.ToString(CultureInfo.InvariantCulture), "--generation", item.Generation,
                "--length", item.Length.ToString(CultureInfo.InvariantCulture), "--sha256", item.Sha256, "--offset", offset.ToString(CultureInfo.InvariantCulture),
                "--max-bytes", "23592960", "--out-file", output, "--format", "json" };
        }

        private static void Measured(JsonElement value, string disposition, string unit, string recorded)
        {
            Assert.Equal(disposition, value.GetProperty("disposition").GetString());
            Assert.Equal(unit, value.GetProperty("unit").GetString());
            Assert.Equal(recorded, value.GetProperty("recordedValue").GetString());
        }

        private static string Text(JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Null) return null;
            if (value.ValueKind == JsonValueKind.String) return value.GetString();
            Assert.Equal("utf16le-base64", value.GetProperty("encoding").GetString());
            byte[] bytes = Convert.FromBase64String(value.GetProperty("data").GetString());
            Assert.Equal(0, bytes.Length % 2);
            var units = new char[bytes.Length / 2];
            for (int i = 0; i < units.Length; i++) units[i] = (char)(bytes[i * 2] | bytes[i * 2 + 1] << 8);
            return new string(units);
        }
    }
}
