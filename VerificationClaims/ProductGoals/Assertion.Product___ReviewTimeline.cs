//◆ Declares owed portable selected-source investigation and current command-row/coverage field checks.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One exact selected source pair avoids cached republished bundles.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Xunit;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.ProductGoals
{
    public sealed class ReviewTimelineProductTest
    {
        //◆ An empty locate still returns a typed V2 answer and echoes the exact requested selector.
        [Fact]
        public void OfflineReview_LocateEchoesExactSelectorAndAnEmptyArray_WhenNoExecutionMatches()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                const string testName = "Café, prior attempt";
                CommandRun run = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "locate", "--run", "scope-a", "--test", testName, "--attempt", "a1",
                    "--max-items", "1", "--max-bytes", "1048576", "--format", "json");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(0, run.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(run.Output))
                {
                    JsonElement envelope = document.RootElement;
                    Assert.Equal("mega.offline-review", envelope.GetProperty("schema").GetString());
                    Assert.Equal(2, envelope.GetProperty("schemaVersion").GetInt32());
                    Assert.Equal("locate", envelope.GetProperty("view").GetString());
                    Assert.Equal(0, envelope.GetProperty("entryExit").GetInt32());
                    JsonElement references = envelope.GetProperty("request").GetProperty("selector")
                        .GetProperty("externalReferences");
                    Assert.Equal("scope-a", references.GetProperty("run").GetString());
                    Assert.Equal(testName, references.GetProperty("test").GetString());
                    Assert.Equal("a1", references.GetProperty("attempt").GetString());
                    JsonElement answer = envelope.GetProperty("answer");
                    Assert.Equal(0, answer.GetProperty("items").GetArrayLength());
                    Assert.True(answer.GetProperty("traversalComplete").GetBoolean());
                }
            });
        }

        //◆ Copies the whole data root (truthfully: not a selected-prefix-only package; IRecordWork's own
        //◆ CopyStablePrefixes is the stable-prefix-only alternative, not used here) to a sibling
        //◆ destination, verified both directions against containing or being contained by the origin, then
        //◆ removes the origin. Accepts one real QualifiedArtifact with structurally JPEG-shaped bytes on
        //◆ disk (accepted-prequalified-input only; the native qualifier stays owed, so decodability is
        //◆ never claimed). The shipping CLI, pointed only at the portable copy, must still extract those
        //◆ exact bytes to a fresh --out-file (COMMAND-LINE.md requires it for evidence): a wrong
        //◆ caller-supplied digest never publishes the destination; the same correct request right after
        //◆ still succeeds and the extracted file matches byte for byte.
        [Fact]
        public void OfflineReview_ReadsPackagedSelectedSourcesAndQualifiedArtifactsWithoutOrigin()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-portable-seed");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                byte[] payload = MinimalJpegBytes();
                QualifiedArtifact artifact;
                Assert.Equal(FactWriteStatus.Committed,
                    seed.DefineArtifact("artifact-seed", "stills\\seed-still.jpg", payload, out artifact).Status);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed, "course did not close cleanly");

                string origin = command.DataRoot;
                string portable = Path.Combine(command.Root, "portable-copy");
                CopyDirectory(origin, portable);
                string originFull = Path.GetFullPath(origin).TrimEnd('\\');
                string portableFull = Path.GetFullPath(portable).TrimEnd('\\');
                Assert.False(string.Equals(originFull, portableFull, StringComparison.OrdinalIgnoreCase));
                Assert.False(portableFull.StartsWith(originFull + "\\", StringComparison.OrdinalIgnoreCase),
                    "the portable copy must not be inside the origin");
                Assert.False(originFull.StartsWith(portableFull + "\\", StringComparison.OrdinalIgnoreCase),
                    "the origin must not be inside the portable copy");
                Directory.Delete(origin, true);
                Assert.False(Directory.Exists(origin), "origin removal did not actually happen");

                Dictionary<string, string> environment = command.CompleteEnvironment();
                environment["MEGA_DATA_ROOT"] = portable;
                string length = payload.Length.ToString(CultureInfo.InvariantCulture);
                string maxBytes = (payload.Length + 1).ToString(CultureInfo.InvariantCulture);
                string wrongOut = Path.Combine(command.Root, "extracted-wrong.jpg");
                string healthyOut = Path.Combine(command.Root, "extracted-healthy.jpg");

                CommandRun wrong = command.Run(environment, 30000,
                    "--mega-review", "evidence", "--execution", seed.Binding.ExecutionId, "--activation",
                    seed.Binding.ActivationId, "--artifact", "artifact-seed", "--role", "AdmittedStill",
                    "--representation", artifact.Representation, "--rule", artifact.QualificationRule,
                    "--length", length, "--sha256", FlipLastHexDigit(artifact.Content.Sha256), "--offset", "0",
                    "--max-bytes", maxBytes, "--out-file", wrongOut, "--format", "json");
                Assert.True(wrong.Launch.NormalCompletion && wrong.Launch.SingleProcess, wrong.Describe());
                Assert.Equal(2, wrong.Launch.ExitCode);
                Assert.False(File.Exists(wrongOut), "a wrong digest must never publish the destination");
                using (JsonDocument document = JsonDocument.Parse(wrong.Output))
                {
                    string status = document.RootElement.GetProperty("answer").GetProperty("status").GetString();
                    Assert.NotEqual("Read", status);
                }

                CommandRun healthy = command.Run(environment, 30000,
                    "--mega-review", "evidence", "--execution", seed.Binding.ExecutionId, "--activation",
                    seed.Binding.ActivationId, "--artifact", "artifact-seed", "--role", "AdmittedStill",
                    "--representation", artifact.Representation, "--rule", artifact.QualificationRule,
                    "--length", length, "--sha256", artifact.Content.Sha256, "--offset", "0",
                    "--max-bytes", maxBytes, "--out-file", healthyOut, "--format", "json");
                Assert.True(healthy.Launch.NormalCompletion && healthy.Launch.SingleProcess, healthy.Describe());
                Assert.Equal(0, healthy.Launch.ExitCode);
                Assert.True(File.Exists(healthyOut), "the healthy extraction did not publish its destination");
                Assert.Equal(payload, File.ReadAllBytes(healthyOut));
                using (JsonDocument document = JsonDocument.Parse(healthy.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Read", answer.GetProperty("status").GetString());
                    Assert.True(answer.GetProperty("wholeDigestMatched").GetBoolean());
                    Assert.Equal(length, answer.GetProperty("content").GetProperty("length").GetString());
                    Assert.Equal("Written", answer.GetProperty("output").GetProperty("writeStatus").GetString());
                }

                string copiedPayload = Path.Combine(portable, seed.Binding.ExecutionId.ToLowerInvariant(),
                    artifact.RelativePath);
                string damagedOut = Path.Combine(command.Root, "extracted-damaged-range.jpg");
                byte[] damaged = (byte[])payload.Clone();
                damaged[1] ^= 1;
                try
                {
                    File.WriteAllBytes(copiedPayload, damaged);
                    CommandRun changed = command.Run(environment, 30000,
                        "--mega-review", "evidence", "--execution", seed.Binding.ExecutionId, "--activation",
                        seed.Binding.ActivationId, "--artifact", "artifact-seed", "--role", "AdmittedStill",
                        "--representation", artifact.Representation, "--rule", artifact.QualificationRule,
                        "--length", length, "--sha256", artifact.Content.Sha256, "--offset", "1",
                        "--max-bytes", "2", "--out-file", damagedOut, "--format", "json");
                    Assert.True(changed.Launch.NormalCompletion && changed.Launch.SingleProcess, changed.Describe());
                    Assert.Equal(2, changed.Launch.ExitCode);
                    Assert.False(File.Exists(damagedOut));
                    using (JsonDocument document = JsonDocument.Parse(changed.Output))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        Assert.Equal("Changed", answer.GetProperty("status").GetString());
                        Assert.False(answer.GetProperty("wholeDigestMatched").GetBoolean());
                    }
                }
                finally { File.WriteAllBytes(copiedPayload, payload); }

                string rangeOut = Path.Combine(command.Root, "extracted-healthy-range.jpg");
                CommandRun range = command.Run(environment, 30000,
                    "--mega-review", "evidence", "--execution", seed.Binding.ExecutionId, "--activation",
                    seed.Binding.ActivationId, "--artifact", "artifact-seed", "--role", "AdmittedStill",
                    "--representation", artifact.Representation, "--rule", artifact.QualificationRule,
                    "--length", length, "--sha256", artifact.Content.Sha256, "--offset", "1",
                    "--max-bytes", "2", "--out-file", rangeOut, "--format", "json");
                Assert.True(range.Launch.NormalCompletion && range.Launch.SingleProcess, range.Describe());
                Assert.Equal(0, range.Launch.ExitCode);
                Assert.Equal(new byte[] { payload[1], payload[2] }, File.ReadAllBytes(rangeOut));
                using (JsonDocument document = JsonDocument.Parse(range.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Read", answer.GetProperty("status").GetString());
                    Assert.True(answer.GetProperty("wholeDigestMatched").GetBoolean());
                    Assert.Equal("Written", answer.GetProperty("output").GetProperty("writeStatus").GetString());
                }

                //◆ Challenges the shared binding resolver directly: the discovered header names this real
                //◆ execution but a different activation, so it must be refused rather than served as Found.
                CommandRun wrongActivation = command.Run(environment, 30000,
                    "--mega-review", "overview", "--execution", seed.Binding.ExecutionId, "--activation",
                    seed.Binding.ActivationId + "-wrong", "--format", "json");
                Assert.True(wrongActivation.Launch.NormalCompletion && wrongActivation.Launch.SingleProcess,
                    wrongActivation.Describe());
                Assert.Equal(2, wrongActivation.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(wrongActivation.Output))
                {
                    string status = document.RootElement.GetProperty("answer").GetProperty("status").GetString();
                    Assert.NotEqual("Found", status);
                    Assert.NotEqual("Partial", status);
                }
            });
        }

        //◇ SOI + a real APP0/JFIF marker segment + EOI: genuine JPEG marker framing, not arbitrary ASCII
        //◇ text falsely labeled as a qualified image. No SOF0/DHT/SOS/scan data, so this is not a fully
        //◇ decodable image; the native qualifier is still owed and decodability is never asserted.
        private static byte[] MinimalJpegBytes()
        {
            return new byte[]
            {
                0xFF, 0xD8,
                0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01,
                0x00, 0x00,
                0xFF, 0xD9
            };
        }

        private static string FlipLastHexDigit(string hex)
        {
            char last = hex[hex.Length - 1];
            char flipped = last == '0' ? '1' : '0';
            return hex.Substring(0, hex.Length - 1) + flipped;
        }

        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
            foreach (string directory in Directory.GetDirectories(source))
                CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
        }

        //◆ Seeds one real execution (RecordedExecutionSeed), then paginates Rows to completion (--after
        //◆ until status != Partial: Evidence is not guaranteed on page 1) and locates rows by their own
        //◆ AdmissionId/Identity, never a raw substring (RecordPrefix also has its own "stream" key).
        //◆ Checks the admitted command's current fields, its two UTF16 fields round-tripping exactly (one
        //◆ non-ASCII, one a lone surrogate), and both Evidence coverage rows; Series/Failures/Overview
        //◆ check their own typed status and established source identity, not just process exit.
        [Fact]
        public void OfflineReview_RowsPrintEveryCommandField_OverARealRecord()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-rows-seed");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                const long tick = 90000000000L;
                seed.AdmitAndFail("admission-seed", "café résumé", "\ud800", tick);
                Assert.Equal(FactWriteStatus.Committed, seed.SessionDiagnosticsLossy(tick + 20).Status);
                Assert.Equal(FactWriteStatus.Committed, seed.SessionDiagnosticsClean(tick + 40).Status);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed, "course did not close cleanly");

                Dictionary<string, string> environment = command.CompleteEnvironment();
                List<JsonElement> timeline = new List<JsonElement>();
                HashSet<string> coordinates = new HashSet<string>();
                string after = null;
                string status = "Partial";
                int page = 0;
                while (status == "Partial")
                {
                    page++;
                    Assert.True(page <= 10, "rows pagination did not reach a complete page within 10 requests");
                    List<string> arguments = new List<string> { "--mega-review", "rows", "--execution",
                        seed.Binding.ExecutionId, "--activation", seed.Binding.ActivationId, "--format", "json",
                        "--max-items", "50", "--max-bytes", "1048576" };
                    if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                    CommandRun run = command.Run(environment, 30000, arguments.ToArray());
                    Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                    Assert.Equal(0, run.Launch.ExitCode);
                    using (JsonDocument document = JsonDocument.Parse(run.Output))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        status = answer.GetProperty("status").GetString();
                        JsonElement afterElement = answer.GetProperty("after");
                        after = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                        foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
                        {
                            string coordinate = entry.GetProperty("stream").GetString() + "#"
                                + entry.GetProperty("position").GetString();
                            Assert.True(coordinates.Add(coordinate), "duplicate timeline coordinate " + coordinate);
                            timeline.Add(entry.Clone());
                        }
                    }
                }

                JsonElement admissionRow = FindByAdmissionId(timeline, "admission-seed");
                JsonElement command1 = admissionRow.GetProperty("command");
                //◇ RecordResult commits CommandStage.Completed over the admission (Component.Protocol__
                //◇ _ExecutionFactRecord.cs RecordResult), not Admitted; Admitted is only the pre-result row.
                Assert.Equal("Completed", command1.GetProperty("stage").GetString());
                Assert.Equal("None", command1.GetProperty("uncertainty").GetString());
                Assert.Equal("Continue", command1.GetProperty("continuation").GetString());
                Assert.Equal(0, command1.GetProperty("softFailureCount").GetInt32());
                Assert.Equal("1", command1.GetProperty("revision").GetString());
                JsonElement meaning = command1.GetProperty("admission").GetProperty("meaning");
                Assert.Equal("ContinuationPermitted",
                    command1.GetProperty("admission").GetProperty("classification").GetString());
                Assert.Equal("café résumé", meaning.GetProperty("originalCommand").GetString());
                JsonElement target = meaning.GetProperty("originalTarget");
                Assert.Equal(JsonValueKind.Object, target.ValueKind);
                Assert.Equal("utf16le-base64", target.GetProperty("encoding").GetString());
                Assert.Equal("ANg=", target.GetProperty("data").GetString());
                Assert.Equal("Failed", command1.GetProperty("result").GetProperty("kind").GetString());

                JsonElement lossyRow = FindByDiagnosticsIdentity(timeline, "diag-lossy");
                Assert.Equal("Evidence", lossyRow.GetProperty("stream").GetString());
                JsonElement lossy = lossyRow.GetProperty("diagnostics");
                Assert.Equal("500", lossy.GetProperty("received").GetString());
                Assert.Equal("37", lossy.GetProperty("dropped").GetString());
                Assert.Equal("9007199254740993", lossy.GetProperty("droppedBytes").GetString());
                Assert.False(lossy.GetProperty("countsExact").GetBoolean());
                Assert.Equal(2, lossy.GetProperty("callbacksActing").GetInt32());

                JsonElement clean = FindByDiagnosticsIdentity(timeline, "diag-clean").GetProperty("diagnostics");
                Assert.Equal("0", clean.GetProperty("received").GetString());
                Assert.Equal("0", clean.GetProperty("dropped").GetString());
                Assert.Equal("0", clean.GetProperty("droppedBytes").GetString());
                Assert.True(clean.GetProperty("countsExact").GetBoolean());
                Assert.Equal(0, clean.GetProperty("callbacksActing").GetInt32());
                Assert.Equal(JsonValueKind.Null, clean.GetProperty("session").ValueKind);

                CommandRun overviewText = command.Run(environment, 30000,
                    "--mega-review", "overview", "--execution", seed.Binding.ExecutionId, "--activation",
                    seed.Binding.ActivationId);
                Assert.True(overviewText.Launch.NormalCompletion && overviewText.Launch.SingleProcess,
                    overviewText.Describe());
                Assert.Contains("failure:", overviewText.Output);

                CommandRun overviewJson = command.Run(environment, 30000,
                    "--mega-review", "overview", "--execution", seed.Binding.ExecutionId, "--activation",
                    seed.Binding.ActivationId, "--format", "json");
                Assert.Equal(0, overviewJson.Launch.ExitCode);
                string overviewSourceId;
                using (JsonDocument document = JsonDocument.Parse(overviewJson.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.True(answer.GetProperty("status").GetString() == "Found"
                        || answer.GetProperty("status").GetString() == "Partial", answer.ToString());
                    overviewSourceId = answer.GetProperty("overview").GetProperty("source")
                        .GetProperty("commands").GetProperty("sourceId").GetString();
                }

                CommandRun series = command.Run(environment, 30000,
                    "--mega-review", "series", "--execution", seed.Binding.ExecutionId, "--activation",
                    seed.Binding.ActivationId, "--format", "json", "--max-items", "50", "--max-bytes", "1048576");
                Assert.Equal(0, series.Launch.ExitCode);
                AssertSameEstablishedSource(series.Output, overviewSourceId);

                CommandRun failures = command.Run(environment, 30000,
                    "--mega-review", "failures", "--execution", seed.Binding.ExecutionId, "--activation",
                    seed.Binding.ActivationId, "--format", "json", "--max-items", "50", "--max-bytes", "1048576");
                Assert.Equal(0, failures.Launch.ExitCode);
                AssertSameEstablishedSource(failures.Output, overviewSourceId);
            });
        }

        //◆ One field far past the configured output buffer whose trailing lone surrogate makes the whole
        //◆ field ill-formed, so the raw UTF16 fallback carries all of it over several bounded chunk flushes.
        //◆ The oracle decodes those bytes itself, so normalization, truncation or a reordered chunk fails.
        [Fact]
        public void OfflineReview_RowsPreservesLongMixedUtf16FieldAcrossBufferChunks()
        {
            string longField = LongMixedUtf16Field();
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-long-utf16-seed");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                seed.AdmitAndFail("admission-long-utf16", longField, "short-target", 90000000000L);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed, "course did not close cleanly");

                Dictionary<string, string> environment = command.CompleteEnvironment();
                int bufferBytes = int.Parse(environment["MEGA_REVIEW_OUTPUT_BUFFER_BYTES"],
                    CultureInfo.InvariantCulture);
                Assert.True(longField.Length > bufferBytes,
                    "the literal field must exceed the configured output buffer to force multiple chunk flushes");

                List<JsonElement> timeline = new List<JsonElement>();
                string after = null;
                string status = "Partial";
                int page = 0;
                while (status == "Partial")
                {
                    page++;
                    Assert.True(page <= 10, "rows pagination did not reach a complete page within 10 requests");
                    List<string> arguments = new List<string> { "--mega-review", "rows", "--execution",
                        seed.Binding.ExecutionId, "--activation", seed.Binding.ActivationId, "--format", "json",
                        "--max-items", "50", "--max-bytes", "1048576" };
                    if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                    CommandRun run = command.Run(environment, 30000, arguments.ToArray());
                    Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                    Assert.Equal(0, run.Launch.ExitCode);
                    using (JsonDocument document = JsonDocument.Parse(run.Output))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        status = answer.GetProperty("status").GetString();
                        JsonElement afterElement = answer.GetProperty("after");
                        after = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                        foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
                            timeline.Add(entry.Clone());
                    }
                }

                JsonElement row = FindByAdmissionId(timeline, "admission-long-utf16");
                JsonElement original = row.GetProperty("command").GetProperty("admission").GetProperty("meaning")
                    .GetProperty("originalCommand");
                Assert.Equal(JsonValueKind.Object, original.ValueKind);
                Assert.Equal("utf16le-base64", original.GetProperty("encoding").GetString());
                AssertExactUtf16Roundtrip(longField, original.GetProperty("data").GetString());
            });
        }

        //◆ Repeated ASCII plus two control units, then one supplementary pair and one unpaired high surrogate.
        private static string LongMixedUtf16Field()
        {
            var text = new StringBuilder();
            for (int i = 0; i < 700; i++) text.Append("Alfa-Report_").Append((char)1).Append((char)9);
            text.Append('\uD83D').Append('\uDE00');
            text.Append('\uD800');
            return text.ToString();
        }

        //◆ Compares every original code unit, by ordinal, against the raw little-endian bytes actually carried.
        private static void AssertExactUtf16Roundtrip(string original, string base64)
        {
            byte[] bytes = Convert.FromBase64String(base64);
            Assert.Equal(original.Length * 2, bytes.Length);
            for (int i = 0; i < original.Length; i++)
            {
                char decoded = (char)(bytes[i * 2] | (bytes[i * 2 + 1] << 8));
                Assert.True(decoded == original[i], "code unit " + i + " differs: expected U+"
                    + ((int)original[i]).ToString("X4", CultureInfo.InvariantCulture) + " got U+"
                    + ((int)decoded).ToString("X4", CultureInfo.InvariantCulture));
            }
        }

        //◆ Observed zero and Unavailable zero share one literal recordedValue, so conflating them fails; a
        //◆ third field is Absent. The unknown source keeps SourceTick 0 beside a known receipt above 2^53,
        //◆ read back as exact decimal text, never a Double. Controlled typed input, not measured resources.
        [Fact]
        public void OfflineReview_SeriesPreservesLiteralDispositionsAndSourceCoordinatesAbove2Pow53()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-series-literal-seed");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);

                const long receiptTick = 9007199254740993L;
                ObservationTime observed = new ObservationTime("series-seed-clock-literal", false, 0L, receiptTick,
                    Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point,
                    TimeSpan.FromTicks(1));
                ResourceSample sample = new ResourceSample("tick-series-literal-1",
                    new Measured<double>(Disposition.Unavailable, 0.0),
                    new Measured<TimeSpan>(Disposition.Absent, TimeSpan.Zero),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromTicks(100000000)),
                    new Measured<long>(Disposition.Observed, 123456789L),
                    new Measured<long>(Disposition.Observed, 0L),
                    new Measured<long>(Disposition.Unavailable, 0L),
                    ImmutableArray<ProcessResources>.Empty, observed);
                Assert.Equal(FactWriteStatus.Committed, seed.RecordSample(sample).Status);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed, "course did not close cleanly");

                Dictionary<string, string> environment = command.CompleteEnvironment();
                CommandRun series = command.Run(environment, 30000,
                    "--mega-review", "series", "--execution", seed.Binding.ExecutionId, "--activation",
                    seed.Binding.ActivationId, "--format", "json", "--max-items", "50", "--max-bytes", "1048576");
                Assert.True(series.Launch.NormalCompletion && series.Launch.SingleProcess, series.Describe());
                Assert.Equal(0, series.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(series.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    string status = answer.GetProperty("status").GetString();
                    Assert.True(status == "Found" || status == "Partial", "series status: " + status);
                    JsonElement found = default(JsonElement);
                    bool located = false;
                    foreach (JsonElement candidate in answer.GetProperty("samples").EnumerateArray())
                    {
                        if (candidate.GetProperty("tickId").GetString() != "tick-series-literal-1") continue;
                        found = candidate;
                        located = true;
                        break;
                    }
                    Assert.True(located, "no series sample named tick-series-literal-1");

                    JsonElement cpuPercent = found.GetProperty("cpuPercent");
                    Assert.Equal("Unavailable", cpuPercent.GetProperty("disposition").GetString());
                    Assert.Equal("percent-of-machine", cpuPercent.GetProperty("unit").GetString());
                    Assert.Equal("0", cpuPercent.GetProperty("recordedValue").GetString());

                    JsonElement cpuBusyTime = found.GetProperty("cpuBusyTime");
                    Assert.Equal("Absent", cpuBusyTime.GetProperty("disposition").GetString());
                    Assert.Equal("0", cpuBusyTime.GetProperty("recordedValue").GetString());

                    JsonElement memoryAvailable = found.GetProperty("memoryAvailableBytes");
                    Assert.Equal("Observed", memoryAvailable.GetProperty("disposition").GetString());
                    Assert.Equal("0", memoryAvailable.GetProperty("recordedValue").GetString());

                    JsonElement freeDisk = found.GetProperty("freeDiskBytes");
                    Assert.Equal("Unavailable", freeDisk.GetProperty("disposition").GetString());
                    Assert.Equal("0", freeDisk.GetProperty("recordedValue").GetString());

                    JsonElement memoryInUse = found.GetProperty("memoryInUseBytes");
                    Assert.Equal("Observed", memoryInUse.GetProperty("disposition").GetString());
                    Assert.Equal("123456789", memoryInUse.GetProperty("recordedValue").GetString());

                    JsonElement observedTime = found.GetProperty("observed");
                    Assert.Equal("series-seed-clock-literal", observedTime.GetProperty("clockDomain").GetString());
                    Assert.False(observedTime.GetProperty("sourceKnown").GetBoolean());
                    Assert.Equal("0", observedTime.GetProperty("sourceTick").GetString());
                    Assert.Equal("9007199254740993", observedTime.GetProperty("receiptTick").GetString());
                    Assert.Equal("Unavailable", observedTime.GetProperty("utcDisposition").GetString());
                }
            });
        }

        //◆ A real create prohibition on the one directory this root stages into; TEMP stays an existing,
        //◆ readable leaf, so startup admits it. Attribution rests on the setup's own positive create probe
        //◆ plus the restored run repeating the same command on the same leaf, not on exit 2/empty stdout
        //◆ alone (that same pair also fits an output-budget expiry after a Written payload).
        [Fact]
        public void OfflineReview_FailedStageCreationPreservesParentAndAllowsHealthyFollowup()
        {
            byte[] payload = MinimalJpegBytes();
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-stage-fault-seed");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                QualifiedArtifact artifact;
                Assert.Equal(FactWriteStatus.Committed,
                    seed.DefineArtifact("artifact-stage-fault", "stills\\stage-fault.jpg", payload,
                        out artifact).Status);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed, "course did not close cleanly");

                //◆ The seeded record bytes live outside the denied leaf and must survive both runs untouched.
                string source = Path.Combine(command.DataRoot, seed.Binding.ExecutionId.ToLowerInvariant(),
                    "stills\\stage-fault.jpg");
                byte[] sentinel = File.ReadAllBytes(source);
                string length = payload.Length.ToString(CultureInfo.InvariantCulture);
                string maxBytes = (payload.Length + 1).ToString(CultureInfo.InvariantCulture);
                string deniedOut = Path.Combine(command.Root, "extracted-under-denial.jpg");
                string healthyOut = Path.Combine(command.Root, "extracted-after-restore.jpg");
                string stageRoot = null;

                command.WithCreateDeniedLeaf(leaf =>
                {
                    stageRoot = leaf;
                    Dictionary<string, string> environment = command.CompleteEnvironment();
                    environment["TEMP"] = leaf;
                    environment["TMP"] = leaf;
                    Assert.True(Directory.Exists(leaf), "the stage root must exist for startup to admit it");

                    CommandRun denied = command.Run(environment, 30000,
                        "--mega-review", "evidence", "--execution", seed.Binding.ExecutionId, "--activation",
                        seed.Binding.ActivationId, "--artifact", "artifact-stage-fault", "--role",
                        "AdmittedStill", "--representation", artifact.Representation, "--rule",
                        artifact.QualificationRule, "--length", length, "--sha256", artifact.Content.Sha256,
                        "--offset", "0", "--max-bytes", maxBytes, "--out-file", deniedOut, "--format", "json");
                    Assert.True(denied.Launch.NormalCompletion && denied.Launch.SingleProcess,
                        denied.Describe());
                    //◆ Everything before the stage actually succeeded, in this very process.
                    Assert.True(File.Exists(deniedOut), "the evidence extraction never reached its destination");
                    Assert.Equal(payload, File.ReadAllBytes(deniedOut));
                    Assert.Equal(2, denied.Launch.ExitCode);
                    Assert.Equal("", denied.Output);
                    //◆ The stage's own parent survives, holding no orphan stage file.
                    Assert.True(Directory.Exists(leaf), "the refusal must not remove its own stage parent");
                    string[] leftover = Directory.GetFileSystemEntries(leaf);
                    Assert.True(leftover.Length == 0, "the refused stage left " + string.Join(", ", leftover));
                });

                //◆ Same leaf, permissions restored: a fresh destination, since CreateNew would answer
                //◆ AlreadyExists on the deniedOut name already present — a separate, untested path.
                Dictionary<string, string> healthy = command.CompleteEnvironment();
                healthy["TEMP"] = stageRoot;
                healthy["TMP"] = stageRoot;
                CommandRun served = command.Run(healthy, 30000,
                    "--mega-review", "evidence", "--execution", seed.Binding.ExecutionId, "--activation",
                    seed.Binding.ActivationId, "--artifact", "artifact-stage-fault", "--role", "AdmittedStill",
                    "--representation", artifact.Representation, "--rule", artifact.QualificationRule,
                    "--length", length, "--sha256", artifact.Content.Sha256, "--offset", "0",
                    "--max-bytes", maxBytes, "--out-file", healthyOut, "--format", "json");
                Assert.True(served.Launch.NormalCompletion && served.Launch.SingleProcess, served.Describe());
                Assert.Equal(0, served.Launch.ExitCode);
                Assert.True(File.Exists(healthyOut), "the healthy extraction did not publish its destination");
                Assert.Equal(payload, File.ReadAllBytes(healthyOut));
                using (JsonDocument document = JsonDocument.Parse(served.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Read", answer.GetProperty("status").GetString());
                    Assert.True(answer.GetProperty("wholeDigestMatched").GetBoolean());
                    Assert.Equal(length, answer.GetProperty("content").GetProperty("length").GetString());
                    Assert.Equal("Written", answer.GetProperty("output").GetProperty("writeStatus").GetString());
                }
                Assert.Equal(sentinel, File.ReadAllBytes(source));
            });
        }

        private static void AssertSameEstablishedSource(string output, string expectedSourceId)
        {
            using (JsonDocument document = JsonDocument.Parse(output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                string status = answer.GetProperty("status").GetString();
                Assert.True(status == "Found" || status == "Partial", "status: " + status);
                string sourceId = answer.GetProperty("source").GetProperty("commands").GetProperty("sourceId")
                    .GetString();
                Assert.Equal(expectedSourceId, sourceId);
            }
        }

        //◇ Whether Admission and Result fold into one Timeline row or stay separate rows under the same
        //◇ AdmissionId is a Review-owner read detail; this specifically finds the one carrying a settled
        //◇ Result, never an earlier Admitted-only row that happens to share the AdmissionId.
        private static JsonElement FindByAdmissionId(List<JsonElement> timeline, string admissionId)
        {
            foreach (JsonElement entry in timeline)
            {
                JsonElement commandElement;
                if (!entry.TryGetProperty("command", out commandElement)
                    || commandElement.ValueKind == JsonValueKind.Null)
                    continue;
                string found = commandElement.GetProperty("admission").GetProperty("reference")
                    .GetProperty("admissionId").GetString();
                if (found != admissionId) continue;
                JsonElement resultElement;
                if (commandElement.TryGetProperty("result", out resultElement)
                    && resultElement.ValueKind != JsonValueKind.Null)
                    return entry;
            }
            Assert.True(false, "no timeline row named admission " + admissionId + " with a settled result");
            return default(JsonElement);
        }

        private static JsonElement FindByDiagnosticsIdentity(List<JsonElement> timeline, string identity)
        {
            foreach (JsonElement entry in timeline)
            {
                JsonElement diagnosticsElement;
                if (!entry.TryGetProperty("diagnostics", out diagnosticsElement)
                    || diagnosticsElement.ValueKind == JsonValueKind.Null)
                    continue;
                if (diagnosticsElement.GetProperty("identity").GetString() == identity) return entry;
            }
            Assert.True(false, "no timeline row named diagnostics " + identity);
            return default(JsonElement);
        }
    }
}
