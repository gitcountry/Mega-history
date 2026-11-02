//◆ Declares owed portable selected-source investigation and current command-row/coverage field checks.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One exact selected source pair avoids cached republished bundles.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Xunit;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.ProductGoals
{
    public sealed class ReviewTimelineProductTest
    {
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
