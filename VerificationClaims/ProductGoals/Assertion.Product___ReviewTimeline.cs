//◆ Scope: Checks --mega-review views, paging, corrupt sources and bounded output.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_FileOplocks;

namespace Mega.Tests.ProductGoals
{
    public sealed class ReviewTimelineProductTest
    {
        //◇ CiteReliedOnFact:
        //◇   Source:     The shipped output-buffer profile.
        //◇   Fact:       The literal buffer size is an independent expectation used to force output across more than
        //◇               one buffer.
        private const int OutputBufferBytes = 65536;
        //◇ CiteReliedOnFact:
        //◇   Source:     The shipped read and output budget profile.
        //◇   Fact:       Both last 30 seconds. A hold one second longer than that ends every cut the command took
        //◇               before the hold was observed.
        private static readonly TimeSpan PastProfileBudget = TimeSpan.FromSeconds(31);

        [Fact]
        public void OfflineReview_DisclosesWhenARecordedFailureOwesNoVideoByItsFrozenPolicy()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-unowed-failure-video");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                seed.AdmitAndFail("continued-failure", "verify greeting", "missing greeting", 90000000000L);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                Dictionary<string, string> environment = command.CompleteEnvironment();
                CommandRun overview = command.Run(environment, 30000,
                    "--mega-review", "overview", "--execution", seed.Binding.ExecutionId,
                    "--activation", seed.Binding.ActivationId, "--format", "text");
                Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
                Assert.Equal(0, overview.Launch.ExitCode);
                Assert.Contains("failureItemsCount: 1", overview.Output);
                Assert.Contains("failure: command-failed", overview.Output);
                Assert.Contains("Ordinary command class ContinuedFailure: no video owed by policy", overview.Output);

                CommandRun json = command.Run(environment, 30000,
                    "--mega-review", "overview", "--execution", seed.Binding.ExecutionId,
                    "--activation", seed.Binding.ActivationId, "--format", "json");
                Assert.True(json.Launch.NormalCompletion && json.Launch.SingleProcess, json.Describe());
                Assert.Equal(0, json.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(json.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Found", answer.GetProperty("status").GetString());
                    JsonElement completeness = answer.GetProperty("overview").GetProperty("completeness");
                    JsonElement coverage = Assert.Single(completeness.GetProperty("items").EnumerateArray());
                    Assert.Equal("ResourceSeries", coverage.GetProperty("source").GetString());
                    Assert.Equal("Owed", completeness.GetProperty("completeness").GetString());
                    JsonElement exclusion = Assert.Single(completeness.GetProperty("failureVideoPolicyExclusions")
                        .EnumerateArray());
                    Assert.Equal("ContinuedFailure", exclusion.GetString());
                }
            });
        }

        [Fact]
        public void OfflineReview_RefusesInvalidFormatAndStillReturnsValidEmptyJson()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                Dictionary<string, string> environment = command.CompleteEnvironment();
                CommandRun refused = command.Run(environment, 30000,
                    "--mega-review", "locate", "--run", "absent", "--format", "xml");
                Assert.True(refused.Launch.NormalCompletion && refused.Launch.SingleProcess, refused.Describe());
                Assert.Equal(2, refused.Launch.ExitCode);
                Assert.True(string.IsNullOrEmpty(refused.Output), refused.Describe());

                CommandRun valid = command.Run(environment, 30000,
                    "--mega-review", "locate", "--run", "absent", "--format", "json");
                Assert.True(valid.Launch.NormalCompletion && valid.Launch.SingleProcess, valid.Describe());
                Assert.Equal(0, valid.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(valid.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Empty(answer.GetProperty("items").EnumerateArray());
                    Assert.True(answer.GetProperty("traversalComplete").GetBoolean());
                }
            });
        }

        [Fact]
        public void OfflineReview_DistinguishesAbsentAndMalformedSourceAndReadsTheRestoredSource()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-malformed-source");
                var arguments = new[] { "--mega-review", "rows", "--execution", seed.Binding.ExecutionId,
                    "--activation", seed.Binding.ActivationId, "--format", "json" };
                Dictionary<string, string> environment = command.CompleteEnvironment();
                CommandRun absent = command.Run(environment, 30000, arguments);
                Assert.True(absent.Launch.NormalCompletion && absent.Launch.SingleProcess, absent.Describe());
                Assert.Equal(2, absent.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(absent.Output))
                    Assert.Equal("Absent", document.RootElement.GetProperty("answer").GetProperty("status").GetString());
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
                string path = Path.Combine(command.DataRoot, seed.Binding.ExecutionId.ToLowerInvariant(), "commands.mrf");
                byte[] original = File.ReadAllBytes(path);
                byte[] damaged = (byte[])original.Clone();
                damaged[0] ^= 0xff;
                File.WriteAllBytes(path, damaged);
                CommandRun refused = command.Run(environment, 30000, arguments);
                Assert.True(refused.Launch.NormalCompletion && refused.Launch.SingleProcess, refused.Describe());
                Assert.Equal(2, refused.Launch.ExitCode);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Require silent stderr beside this exit 2.
                //◇   Because:    The refusal is the answer, and this whole document reached stdout; only an output
                //◇               failure may name itself there.
                Assert.Equal("", refused.Error);
                using (JsonDocument document = JsonDocument.Parse(refused.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Unavailable", answer.GetProperty("status").GetString());
                    Assert.Equal("Corrupt", answer.GetProperty("fault").GetString());
                    Assert.Equal("the execution record is damaged or unreadable", answer.GetProperty("reason").GetString());
                    foreach (string field in new[] { "timeline", "index", "jobs", "triggers", "gaps" })
                        Assert.Equal(JsonValueKind.Null, answer.GetProperty(field).ValueKind);
                }
                CheckSourcePage("series", 2, "Unavailable", JsonValueKind.Null, "samples", "gaps");
                CheckSourcePage("failures", 2, "Unavailable", JsonValueKind.Null, "items");

                var textArguments = new[] { "--mega-review", "rows", "--execution", seed.Binding.ExecutionId,
                    "--activation", seed.Binding.ActivationId };
                CommandRun refusedText = command.Run(environment, 30000, textArguments);
                Assert.True(refusedText.Launch.NormalCompletion && refusedText.Launch.SingleProcess,
                    refusedText.Describe());
                Assert.Equal(2, refusedText.Launch.ExitCode);
                Assert.Contains("status: Unavailable fault: Corrupt", refusedText.Output);
                Assert.Contains("timeline: unknown index: unknown jobs: unknown triggers: unknown gaps: unknown unknownExcluded: unknown",
                    refusedText.Output);

                File.WriteAllBytes(path, original);
                CommandRun restored = command.Run(environment, 30000, arguments);
                Assert.True(restored.Launch.NormalCompletion && restored.Launch.SingleProcess, restored.Describe());
                Assert.Equal(0, restored.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(restored.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Found", answer.GetProperty("status").GetString());
                    Assert.Empty(answer.GetProperty("index").EnumerateArray());
                }
                CheckSourcePage("series", 0, "Found", JsonValueKind.Array, "samples", "gaps");
                CheckSourcePage("failures", 0, "Found", JsonValueKind.Array, "items");

                CommandRun restoredText = command.Run(environment, 30000, textArguments);
                Assert.True(restoredText.Launch.NormalCompletion && restoredText.Launch.SingleProcess,
                    restoredText.Describe());
                Assert.Equal(0, restoredText.Launch.ExitCode);
                Assert.Contains("status: Found fault: None", restoredText.Output);
                Assert.Contains("index: 0 jobs: 0", restoredText.Output);

                void CheckSourcePage(string view, int exitCode, string status, JsonValueKind kind,
                    params string[] fields)
                {
                    CommandRun run = command.Run(environment, 30000, "--mega-review", view, "--execution",
                        seed.Binding.ExecutionId, "--activation", seed.Binding.ActivationId, "--format", "json");
                    Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                    Assert.Equal(exitCode, run.Launch.ExitCode);
                    using (JsonDocument document = JsonDocument.Parse(run.Output))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        Assert.Equal(status, answer.GetProperty("status").GetString());
                        if (exitCode == 2)
                        {
                            Assert.Equal("Corrupt", answer.GetProperty("fault").GetString());
                            Assert.Equal("the execution record is damaged or unreadable", answer.GetProperty("reason").GetString());
                        }
                        foreach (string field in fields)
                        {
                            JsonElement page = answer.GetProperty(field);
                            Assert.Equal(kind, page.ValueKind);
                            if (kind == JsonValueKind.Array) Assert.Empty(page.EnumerateArray());
                        }
                    }
                }
            });
        }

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

        //◆ Scope:
        //◆   Covers:     An exact execution whose folder exists but holds no Commands file, through the shipping
        //◆               entry over a real data root.
        //◆   Excludes:   A folder holding a damaged Commands file, covered by the malformed source case.
        [Fact]
        public void OfflineReview_LocateAnswersAnExactFolderWithoutCommandsAsAnEmptyPage()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                Directory.CreateDirectory(Path.Combine(command.DataRoot, "exec-empty"));
                CommandRun run = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "locate", "--execution", "exec-empty", "--format", "json");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(0, run.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(run.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Page", answer.GetProperty("status").GetString());
                    Assert.Equal(0, answer.GetProperty("items").GetArrayLength());
                    Assert.True(answer.GetProperty("traversalComplete").GetBoolean());
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                    Assert.Equal(0, answer.GetProperty("unreadableFolders").GetArrayLength());
                }
                Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(command.DataRoot, "exec-empty")));
            });
        }

        //◆ Scope:
        //◆   Covers:     An exact execution ID that is no valid execution name and has no folder, through the
        //◆               shipping entry over a real data root; the requested text is listed as given.
        //◆   Excludes:   Whether a path is formed. The case observes only that the data root gains no entry; Locate
        //◆               asking Record for no read of a keyless ID is proved at the Locate unit.
        [Fact]
        public void OfflineReview_LocateDisclosesAnInvalidExactIdAsPartial_AndCreatesNothing()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string[] before = Directory.GetFileSystemEntries(command.DataRoot);
                CommandRun run = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "locate", "--execution", "Bad Id", "--format", "json");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(0, run.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(run.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Partial", answer.GetProperty("status").GetString());
                    Assert.Equal(0, answer.GetProperty("items").GetArrayLength());
                    Assert.True(answer.GetProperty("traversalComplete").GetBoolean());
                    JsonElement listed = Assert.Single(answer.GetProperty("unreadableFolders").EnumerateArray());
                    Assert.Equal("Bad Id", listed.GetString());
                }
                Assert.Equal<string>(before, Directory.GetFileSystemEntries(command.DataRoot));
            });
        }

        [Fact]
        public void OfflineReview_LocatePaginatesExactRepeatedEscapedNames()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                const string test = "Café \"quote\" \\ line\nnext";
                const string runName = "named-run";
                var expected = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < 3; i++)
                {
                    string suffix = i.ToString(CultureInfo.InvariantCulture);
                    var seed = new RecordedExecutionSeed(command.DataRoot, "locate-page-" + suffix);
                    Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                    Assert.Equal(FactWriteStatus.Committed, seed.Activate(
                        new ExternalReferences(runName, i == 1 ? test + " other" : test, "attempt-" + suffix)).Status);
                    RecordCloseAnswer close = seed.Close();
                    Assert.True(close.CommandsClosed && close.EvidenceClosed);
                    if (i != 1) expected.Add(seed.Binding.ExecutionId);
                }

                Dictionary<string, string> environment = command.CompleteEnvironment();
                string after = null;
                int pages = 0;
                do
                {
                    Assert.True(++pages <= 8);
                    var arguments = new List<string> { "--mega-review", "locate", "--run", runName, "--test", test,
                        "--max-items", "1", "--max-bytes", "1048576", "--format", "json" };
                    if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                    CommandRun result = command.Run(environment, 30000, arguments.ToArray());
                    Assert.True(result.Launch.NormalCompletion && result.Launch.SingleProcess, result.Describe());
                    Assert.Equal(0, result.Launch.ExitCode);
                    using (JsonDocument document = JsonDocument.Parse(result.Output))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        foreach (JsonElement item in answer.GetProperty("items").EnumerateArray())
                            Assert.True(expected.Remove(item.GetProperty("binding").GetProperty("executionId").GetString()));
                        JsonElement continuation = answer.GetProperty("after");
                        string next = continuation.ValueKind == JsonValueKind.Null ? null
                            : (continuation.GetProperty("cleanSoFar").GetBoolean() ? "1:" : "0:")
                                + continuation.GetProperty("afterFolder").GetString();
                        Assert.NotEqual(after, next);
                        after = next;
                        if (after == null) Assert.True(answer.GetProperty("traversalComplete").GetBoolean());
                    }
                } while (after != null);
                Assert.True(pages >= 2);
                Assert.Empty(expected);
            });
        }

        //◆ Scope:
        //◆   Covers:     Read a failure and exact referenced bytes from the whole-root copy by its test name.
        //◆   Excludes:   Native artifact qualification. The case supplies prequalified bytes.
        [Fact]
        public void OfflineReview_FindsFailureAndQualifiedArtifactByTestNameInCopiedDataRoot()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-portable-seed");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                seed.AdmitAndFail("portable-failure", "verify greeting", "missing greeting", 90000000000L);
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
                const string testName = "SuiteSeed.ProductGoals";
                CommandRun locate = command.Run(environment, 30000, "--mega-review", "locate",
                    "--test", testName, "--format", "json");
                Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
                Assert.Equal(0, locate.Launch.ExitCode);
                string execution;
                string activation;
                using (JsonDocument document = JsonDocument.Parse(locate.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.True(answer.GetProperty("traversalComplete").GetBoolean());
                    JsonElement item = Assert.Single(answer.GetProperty("items").EnumerateArray());
                    Assert.Equal(testName, item.GetProperty("activation").GetProperty("externalReferences")
                        .GetProperty("test").GetString());
                    JsonElement binding = item.GetProperty("binding");
                    execution = binding.GetProperty("executionId").GetString();
                    activation = binding.GetProperty("activationId").GetString();
                    Assert.Equal(seed.Binding.ExecutionId, execution);
                    Assert.Equal(seed.Binding.ActivationId, activation);
                }

                CommandRun failures = command.Run(environment, 30000, "--mega-review", "failures", "--execution",
                    execution, "--activation", activation, "--format", "json");
                Assert.True(failures.Launch.NormalCompletion && failures.Launch.SingleProcess, failures.Describe());
                Assert.Equal(0, failures.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(failures.Output))
                {
                    JsonElement item = Assert.Single(document.RootElement.GetProperty("answer").GetProperty("items")
                        .EnumerateArray());
                    Assert.Equal("command-failed", item.GetProperty("kind").GetString());
                    Assert.Equal("portable-failure", item.GetProperty("command").GetProperty("admissionId").GetString());
                    Assert.Equal(JsonValueKind.Null, item.GetProperty("reason").ValueKind);
                    Assert.Equal(JsonValueKind.Null, item.GetProperty("lifecycleIdentity").ValueKind);
                }

                CommandRun failuresText = command.Run(environment, 30000, "--mega-review", "failures", "--execution",
                    execution, "--activation", activation, "--format", "text");
                Assert.True(failuresText.Launch.NormalCompletion && failuresText.Launch.SingleProcess,
                    failuresText.Describe());
                Assert.Equal(0, failuresText.Launch.ExitCode);
                Assert.Contains("items: 1", failuresText.Output);
                Assert.Contains("failure: command-failed reason: - lifecycle: -", failuresText.Output);

                CommandRun rows = command.Run(environment, 30000, "--mega-review", "rows", "--execution",
                    execution, "--activation", activation, "--format", "json", "--max-items", "50");
                Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
                Assert.Equal(0, rows.Launch.ExitCode);
                string artifactId;
                string representation;
                string rule;
                string digest;
                string length;
                using (JsonDocument document = JsonDocument.Parse(rows.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                    JsonElement item = Assert.Single(answer.GetProperty("index").EnumerateArray());
                    Assert.Equal("AdmittedStill", item.GetProperty("role").GetString());
                    JsonElement selected = item.GetProperty("artifact");
                    artifactId = selected.GetProperty("artifactId").GetString();
                    representation = selected.GetProperty("representation").GetString();
                    rule = selected.GetProperty("qualificationRule").GetString();
                    digest = selected.GetProperty("content").GetProperty("sha256").GetString();
                    length = selected.GetProperty("content").GetProperty("length").GetString();
                    Assert.Equal(artifact.ArtifactId, artifactId);
                    Assert.Equal(artifact.Content.Sha256, digest);
                    Assert.Equal(payload.Length.ToString(CultureInfo.InvariantCulture), length);
                }
                string maxBytes = (payload.Length + 1).ToString(CultureInfo.InvariantCulture);
                CommandRun textRows = command.Run(environment, 30000, "--mega-review", "rows", "--execution",
                    execution, "--activation", activation, "--role", "AdmittedStill");
                Assert.True(textRows.Launch.NormalCompletion && textRows.Launch.SingleProcess, textRows.Describe());
                Assert.Equal(0, textRows.Launch.ExitCode);
                Assert.Contains("source commands: ", textRows.Output);
                Assert.Contains("artifact: " + artifactId + " role: AdmittedStill representation: " + representation
                    + " rule: " + rule + " length: " + length + " sha256: " + digest, textRows.Output);

                CommandRun overview = command.Run(environment, 30000, "--mega-review", "overview", "--execution",
                    execution, "--activation", activation);
                Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
                Assert.Equal(0, overview.Launch.ExitCode);
                Assert.Contains("readiness: Running pendingJobs: unknown", overview.Output);
                Assert.Contains("final: false", overview.Output);

                string wrongOut = Path.Combine(command.Root, "extracted-wrong.jpg");
                string healthyOut = Path.Combine(command.Root, "extracted-healthy.jpg");

                CommandRun wrong = command.Run(environment, 30000,
                    "--mega-review", "evidence", "--execution", execution, "--activation",
                    activation, "--artifact", artifactId, "--role", "AdmittedStill",
                    "--representation", representation, "--rule", rule,
                    "--length", length, "--sha256", FlipLastHexDigit(digest), "--offset", "0",
                    "--max-bytes", maxBytes, "--out-file", wrongOut, "--format", "json");
                Assert.True(wrong.Launch.NormalCompletion && wrong.Launch.SingleProcess, wrong.Describe());
                Assert.Equal(2, wrong.Launch.ExitCode);
                Assert.False(File.Exists(wrongOut), "a wrong digest must never publish the destination");
                using (JsonDocument document = JsonDocument.Parse(wrong.Output))
                {
                    string status = document.RootElement.GetProperty("answer").GetProperty("status").GetString();
                    Assert.NotEqual("Read", status);
                }

                string missingParent = Path.Combine(command.Root, "missing-destination-parent");
                ReadTo(Path.Combine(missingParent, "evidence.jpg"), "Unavailable", 2);
                Assert.False(Directory.Exists(missingParent));

                byte[] existing = { 4, 3, 2, 1 };
                File.WriteAllBytes(healthyOut, existing);
                ReadTo(healthyOut, "AlreadyExists", 2);
                Assert.Equal(existing, File.ReadAllBytes(healthyOut));
                Assert.Empty(Directory.GetFiles(command.Root, "*.mega-partial"));
                File.Delete(healthyOut);
                ReadTo(healthyOut, "Written", 0);
                Assert.Equal(payload, File.ReadAllBytes(healthyOut));
                Assert.Empty(Directory.GetFiles(command.Root, "*.mega-partial"));

                void ReadTo(string target, string expectedWrite, int expectedExit)
                {
                    CommandRun read = command.Run(environment, 30000,
                        "--mega-review", "evidence", "--execution", execution, "--activation",
                        activation, "--artifact", artifactId, "--role", "AdmittedStill",
                        "--representation", representation, "--rule", rule,
                        "--length", length, "--sha256", digest, "--offset", "0",
                        "--max-bytes", maxBytes, "--out-file", target, "--format", "json");
                    Assert.True(read.Launch.NormalCompletion && read.Launch.SingleProcess, read.Describe());
                    Assert.Equal(expectedExit, read.Launch.ExitCode);
                    using (JsonDocument document = JsonDocument.Parse(read.Output))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        Assert.Equal("Read", answer.GetProperty("status").GetString());
                        Assert.True(answer.GetProperty("wholeDigestMatched").GetBoolean());
                        Assert.Equal(length, answer.GetProperty("content").GetProperty("length").GetString());
                        JsonElement output = answer.GetProperty("output");
                        Assert.Equal(target, output.GetProperty("requestedPath").GetString());
                        Assert.Equal(expectedWrite, output.GetProperty("writeStatus").GetString());
                    }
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

                //◇ CiteReliedOnFact:
                //◇   Source:     The copied source header.
                //◇   Fact:       It names the selected execution with a different activation. That mismatch must refuse
                //◇               rather than return Found.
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

                string refusedOut = Path.Combine(command.Root, "wrong-activation.jpg");
                CommandRun refusedEvidence = command.Run(environment, 30000,
                    "--mega-review", "evidence", "--execution", execution, "--activation", activation + "-wrong",
                    "--artifact", artifactId, "--role", "AdmittedStill", "--representation", representation,
                    "--rule", rule, "--length", length, "--sha256", digest, "--offset", "0",
                    "--max-bytes", maxBytes, "--out-file", refusedOut, "--format", "json");
                Assert.True(refusedEvidence.Launch.NormalCompletion && refusedEvidence.Launch.SingleProcess,
                    refusedEvidence.Describe());
                Assert.Equal(2, refusedEvidence.Launch.ExitCode);
                Assert.False(File.Exists(refusedOut));
                using (JsonDocument document = JsonDocument.Parse(refusedEvidence.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.NotEqual("Read", answer.GetProperty("status").GetString());
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("byteCount").ValueKind);
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("output").GetProperty("writeStatus").ValueKind);
                }
            });
        }

        //◆ Scope:
        //◆   Covers:     JPEG marker framing from SOI, APP0/JFIF and EOI.
        //◆   Excludes:   Decodability or native qualification. These bytes omit the frame and scan data.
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

        [Fact]
        public void OfflineReview_RowsFollowsTheReturnedContinuationAcrossAnEmptyFilteredPage()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                const string session = "session \"été\"";
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-filtered-rows");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.SessionDiagnosticsClean("first-match",
                    new ObservedSession(session, 1), 90000000000L).Status);
                Assert.Equal(FactWriteStatus.Committed, seed.SessionDiagnosticsClean("different-session",
                    new ObservedSession("another session", 1), 90000000001L).Status);
                Assert.Equal(FactWriteStatus.Committed, seed.SessionDiagnosticsClean("last-match",
                    new ObservedSession(session, 2), 90000000002L).Status);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                Dictionary<string, string> environment = command.CompleteEnvironment();
                //◆ Scope:
                //◆   Covers:     Public filtering across continuations, with no omitted match or extraneous row.
                //◆   Excludes:   The configured per-request source fact count. Its small-fold control belongs at the
                //◆               review owner.
                var seenContinuations = new HashSet<string>(StringComparer.Ordinal);
                var identities = new List<string>();
                var occurrences = new List<int>();
                bool emptyResumablePage = false;
                string source = null;
                string after = null;
                string status = null;
                int pages = 0;
                do
                {
                    Assert.True(++pages <= 10, "the filtered traversal did not finish");
                    var arguments = new List<string> { "--mega-review", "rows", "--execution",
                        seed.Binding.ExecutionId, "--activation", seed.Binding.ActivationId, "--format", "json",
                        "--session", session, "--max-items", "10", "--max-bytes", "65536" };
                    if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                    CommandRun run = command.Run(environment, 30000, arguments.ToArray());
                    Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                    Assert.Equal(0, run.Launch.ExitCode);
                    using (JsonDocument document = JsonDocument.Parse(run.Output))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        Assert.Equal(session, answer.GetProperty("applied").GetProperty("sessionIds")[0].GetString());
                        JsonElement selected = answer.GetProperty("source");
                        Assert.Equal(JsonValueKind.Object, selected.GetProperty("commands").ValueKind);
                        Assert.Equal(JsonValueKind.Object, selected.GetProperty("evidence").ValueKind);
                        if (source == null) source = selected.GetRawText();
                        else Assert.Equal(source, selected.GetRawText());

                        status = answer.GetProperty("status").GetString();
                        after = answer.GetProperty("after").GetString();
                        if (after != null)
                            Assert.True(after.Length > 0 && seenContinuations.Add(after), "the continuation did not advance");
                        JsonElement timeline = answer.GetProperty("timeline");
                        if (timeline.ValueKind == JsonValueKind.Null) continue;
                        if (timeline.GetArrayLength() == 0 && after != null) emptyResumablePage = true;
                        foreach (JsonElement row in timeline.EnumerateArray())
                        {
                            Assert.Equal("Evidence", row.GetProperty("stream").GetString());
                            JsonElement diagnostics = row.GetProperty("diagnostics");
                            identities.Add(diagnostics.GetProperty("identity").GetString());
                            JsonElement recordedSession = diagnostics.GetProperty("session");
                            Assert.Equal(session, recordedSession.GetProperty("sessionId").GetString());
                            occurrences.Add(recordedSession.GetProperty("occurrence").GetInt32());
                        }
                    }
                } while (after != null);

                Assert.Equal("Found", status);
                Assert.True(emptyResumablePage, "the traversal reached no empty resumable page");
                Assert.Equal(new[] { "first-match", "last-match" }, identities);
                Assert.Equal(new[] { 1, 2 }, occurrences);
            });
        }

        //◆ Scope:
        //◆   Covers:     Series and Failures refuse a public byte allowance smaller than one fact and then read
        //◆               under the default allowance.
        //◆   Excludes:   A configured source page below an admitted record row. The shipped profile derives the source
        //◆               page from the row maximum.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the source-page capacity twin in Assertion.Box___BoundReviewReads.
        //◇   Because:    The Product entry cannot configure that invalid source profile.
        [Fact]
        public void OfflineReview_SeriesAndFailuresRefuseAnAllowanceBelowOneFact_ThenReadAtDefault()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-source-capacity");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                seed.AdmitAndFail("source-capacity-failure", "verify greeting", "missing greeting", 90000000000L);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                Dictionary<string, string> environment = command.CompleteEnvironment();
                using (JsonDocument overview = Read("overview", 0, false))
                {
                    JsonElement answer = overview.RootElement.GetProperty("answer");
                    Assert.Equal("Found", answer.GetProperty("status").GetString());
                }
                foreach (string view in new[] { "series", "failures" })
                {
                    using (JsonDocument response = Read(view, 2, true))
                    {
                        JsonElement answer = response.RootElement.GetProperty("answer");
                        Assert.Equal("Unavailable", answer.GetProperty("status").GetString());
                        Assert.Equal("Capacity", answer.GetProperty("fault").GetString());
                        Assert.False(string.IsNullOrEmpty(answer.GetProperty("reason").GetString()));
                        Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                        Assert.Equal(JsonValueKind.Null,
                            answer.GetProperty(view == "series" ? "samples" : "items").ValueKind);
                    }
                    using (JsonDocument response = Read(view, 0, false))
                    {
                        JsonElement answer = response.RootElement.GetProperty("answer");
                        Assert.Equal("Found", answer.GetProperty("status").GetString());
                        if (view == "failures") Assert.Single(answer.GetProperty("items").EnumerateArray());
                    }
                }

                JsonDocument Read(string view, int exitCode, bool tooSmall)
                {
                    var args = new List<string> { "--mega-review", view, "--execution", seed.Binding.ExecutionId,
                        "--activation", seed.Binding.ActivationId, "--format", "json" };
                    if (tooSmall) { args.Add("--max-bytes"); args.Add("1"); }
                    CommandRun run = command.Run(environment, 30000, args.ToArray());
                    Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                    Assert.Equal(exitCode, run.Launch.ExitCode);
                    return JsonDocument.Parse(run.Output);
                }
            });
        }

        [Fact]
        public void OfflineReview_RowsResumesAnUnreadIndex_ThenDisclosesUnknownAvailability()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-bounded-fold");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                byte[] payload = MinimalJpegBytes();
                for (int index = 0; index < 8; index++)
                {
                    string id = "fold-still-" + index.ToString(CultureInfo.InvariantCulture);
                    Assert.Equal(FactWriteStatus.Committed,
                        seed.DefineArtifact(id, "stills\\" + id + ".jpg", payload, out _).Status);
                }
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                Dictionary<string, string> environment = command.CompleteEnvironment();
                //◆ Scope:
                //◆   Covers:     An unread index stays unknown. Follow the byte-limited continuation and account for
                //◆               every recorded artifact whose physical availability Rows does not inspect.
                //◆   Excludes:   The internal fold ceiling, which has no public flag and is checked at the review
                //◆               owner's Box.
                var seen = new HashSet<string>(StringComparer.Ordinal);
                string source = null;
                string after = null;
                int unknown = 0;
                for (int page = 0; page < 8; page++)
                {
                    using (JsonDocument document = Read(after))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        string observedSource = answer.GetProperty("source").GetRawText();
                        if (source == null) source = observedSource;
                        else Assert.Equal(source, observedSource);
                        after = answer.GetProperty("after").GetString();
                        unknown += int.Parse(answer.GetProperty("unknownExcluded").GetString(),
                            CultureInfo.InvariantCulture);
                        JsonElement index = answer.GetProperty("index");
                        if (page == 0) Assert.Equal(JsonValueKind.Null, index.ValueKind);
                        Assert.Equal("None", answer.GetProperty("fault").GetString());
                        if (after == null)
                        {
                            Assert.NotEmpty(seen);
                            Assert.Equal("Found", answer.GetProperty("status").GetString());
                            Assert.Empty(index.EnumerateArray());
                            Assert.Equal(8, unknown);
                            return;
                        }
                        if (index.ValueKind != JsonValueKind.Null) Assert.Empty(index.EnumerateArray());
                        Assert.True(after.Length > 0 && seen.Add(after), "the Rows continuation did not advance");
                    }
                }
                Assert.True(false, "the finite folded selection did not finish");

                JsonDocument Read(string cursor)
                {
                    var arguments = new List<string> { "--mega-review", "rows", "--execution",
                        seed.Binding.ExecutionId, "--activation", seed.Binding.ActivationId, "--format", "json",
                        "--availability", "Retained", "--max-items", "10", "--max-bytes", "1048576" };
                    if (cursor != null) { arguments.Add("--after"); arguments.Add(cursor); }
                    CommandRun run = command.Run(environment, 30000, arguments.ToArray());
                    Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                    JsonDocument document = JsonDocument.Parse(run.Output);
                    string status = document.RootElement.GetProperty("answer").GetProperty("status").GetString();
                    Assert.True((status == "Found" || status == "Partial") && run.Launch.ExitCode == 0,
                        run.Describe());
                    return document;
                }
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Follow typed Rows pages and identify admission and evidence by their own keys.
        //◇   Because:    A key like stream can also appear on RecordPrefix. Round-trip both UTF-16 cases and check each
        //◇               view's typed status and source independently of exit.
        [Fact]
        public void OfflineReview_RowsPrintEveryCommandField_OverARealRecord()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-rows-seed");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                const long tick = 90000000000L;
                const string commandText = "café résumé \"quoted\" \\ \n\t \u0001 \U0001F642";
                seed.AdmitAndFail("admission-seed", commandText, "\ud800", tick);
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
                Assert.Equal("Completed", command1.GetProperty("stage").GetString());
                Assert.Equal("None", command1.GetProperty("uncertainty").GetString());
                Assert.Equal("Continue", command1.GetProperty("continuation").GetString());
                Assert.Equal(0, command1.GetProperty("softFailureCount").GetInt32());
                Assert.Equal("1", command1.GetProperty("revision").GetString());
                JsonElement meaning = command1.GetProperty("admission").GetProperty("meaning");
                Assert.Equal("ContinuationPermitted",
                    command1.GetProperty("admission").GetProperty("classification").GetString());
                Assert.Equal(commandText, meaning.GetProperty("originalCommand").GetString());
                Assert.Equal(JsonValueKind.Null, meaning.GetProperty("collectionRowKey").ValueKind);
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
                    JsonElement policy = answer.GetProperty("overview").GetProperty("activation").GetProperty("policy");
                    Assert.Equal("Resolved", policy.GetProperty("kind").GetString());
                    Assert.Equal("policy-digest-seed", policy.GetProperty("digest").GetString());
                    Assert.Equal("None", policy.GetProperty("invalidReason").GetString());
                    JsonElement terms = policy.GetProperty("terms");
                    JsonElement obligation = Assert.Single(terms.GetProperty("obligations").EnumerateArray());
                    Assert.Equal("ResourceSeries", obligation.GetProperty("source").GetString());
                    Assert.Equal("Required", obligation.GetProperty("requirement").GetString());
                    Assert.Equal(JsonValueKind.Null, obligation.GetProperty("triggerClass").ValueKind);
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

        //◆ Scope:        A stored lifecycle participant across output chunks, with independent clock domains.
        [Fact]
        public void OfflineReview_PreservesLongLifecycleTextAndIndependentSourceClockCoordinates()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-lifecycle-clock");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                const string identity = "lifecycle-clock-proof";
                const long observedTick = 9007199254740993L;
                const long sourceTick = 9007199254741011L;
                const long sourceReceipt = 9007199254741053L;
                string role = new string('\u2603', 12000) + " \"clock\" \U0001F642";
                DateTimeOffset birth = new DateTimeOffset(2026, 11, 2, 10, 0, 0, TimeSpan.Zero);
                var source = new ObservationTime("provider-clock", true, sourceTick, sourceReceipt,
                    Disposition.Observed, birth.AddSeconds(2), birth.AddSeconds(3), TimeShape.Interval,
                    TimeSpan.FromSeconds(1));
                var lifecycle = new LifecycleFact(identity, LifecycleFactKind.BoundaryObservation,
                    BoundaryKind.Chrome, BoundaryObservationKind.Disconnected, ObservedEffect.Unknown,
                    TerminalDeliveryStanding.None, "participant-clock",
                    new ParticipantIdentity(1234, birth, role), null, seed.Observed(observedTick), source,
                    null, OwnClosureScope.None, null, null, 0);
                Assert.Equal(FactWriteStatus.Committed, seed.RecordLifecycle(lifecycle).Status);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                Dictionary<string, string> environment = command.CompleteEnvironment();
                CommandRun run = command.Run(environment, 30000, "--mega-review", "rows",
                    "--execution", seed.Binding.ExecutionId, "--activation", seed.Binding.ActivationId,
                    "--format", "json", "--max-items", "50");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess && run.Launch.ExitCode == 0,
                    run.Describe());
                using (JsonDocument document = JsonDocument.Parse(run.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Found", answer.GetProperty("status").GetString());
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                    JsonElement fact = default;
                    foreach (JsonElement row in answer.GetProperty("timeline").EnumerateArray())
                    {
                        JsonElement item = row.GetProperty("lifecycle");
                        if (item.ValueKind != JsonValueKind.Object || item.GetProperty("identity").GetString() != identity)
                            continue;
                        Assert.Equal(JsonValueKind.Undefined, fact.ValueKind);
                        fact = item;
                    }
                    Assert.Equal(JsonValueKind.Object, fact.ValueKind);
                    Assert.Equal("BoundaryObservation", fact.GetProperty("kind").GetString());
                    Assert.Equal("Chrome", fact.GetProperty("boundary").GetString());
                    Assert.Equal("Disconnected", fact.GetProperty("observation").GetString());
                    JsonElement participant = fact.GetProperty("participant");
                    Assert.Equal(1234, participant.GetProperty("pid").GetInt32());
                    Assert.Equal(birth, participant.GetProperty("startTime").GetDateTimeOffset());
                    JsonElement roleField = participant.GetProperty("role");
                    Assert.True(roleField.GetRawText().Length > OutputBufferBytes);
                    Assert.Equal(role, roleField.GetString());
                    JsonElement observed = fact.GetProperty("observed");
                    Assert.Equal("seed-clock-1", observed.GetProperty("clockDomain").GetString());
                    Assert.Equal("9007199254740993", observed.GetProperty("receiptTick").GetString());
                    JsonElement rawSource = fact.GetProperty("source");
                    Assert.Equal("provider-clock", rawSource.GetProperty("clockDomain").GetString());
                    Assert.True(rawSource.GetProperty("sourceKnown").GetBoolean());
                    Assert.Equal("9007199254741011", rawSource.GetProperty("sourceTick").GetString());
                    Assert.Equal("9007199254741053", rawSource.GetProperty("receiptTick").GetString());
                    Assert.Equal(birth.AddSeconds(2), rawSource.GetProperty("utcBefore").GetDateTimeOffset());
                    Assert.Equal(birth.AddSeconds(3), rawSource.GetProperty("utcAfter").GetDateTimeOffset());
                }
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use an over-buffer field ending in an unpaired surrogate and decode its raw UTF-16
        //◇               independently.
        //◇   Because:    Normalization, omission and chunk reordering must alter the original code-unit sequence.
        [Fact]
        public void OfflineReview_RowsPreservesLongMixedUtf16FieldAcrossBufferChunks()
        {
            string longField = LongMixedUtf16Field();
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-long-utf16-seed");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                seed.AdmitAndFail("admission-long-utf16", longField, "", 90000000000L);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed, "course did not close cleanly");

                Dictionary<string, string> environment = command.CompleteEnvironment();
                Assert.True(longField.Length > OutputBufferBytes / sizeof(char),
                    "the raw UTF-16 bytes must exceed one configured output buffer");

                CommandRun run = command.Run(environment, 30000, "--mega-review", "rows",
                    "--execution", seed.Binding.ExecutionId, "--activation", seed.Binding.ActivationId,
                    "--format", "json", "--max-items", "50");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess && run.Launch.ExitCode == 0,
                    run.Describe());
                using (JsonDocument document = JsonDocument.Parse(run.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Found", answer.GetProperty("status").GetString());
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                    JsonElement row = FindByAdmissionId(answer.GetProperty("timeline").EnumerateArray(),
                        "admission-long-utf16");
                    JsonElement meaning = row.GetProperty("command").GetProperty("admission").GetProperty("meaning");
                    JsonElement original = meaning.GetProperty("originalCommand");
                    Assert.Equal(JsonValueKind.Object, original.ValueKind);
                    Assert.Equal("utf16le-base64", original.GetProperty("encoding").GetString());
                    AssertExactUtf16Roundtrip(longField, original.GetProperty("data").GetString());
                    Assert.Equal("", meaning.GetProperty("originalTarget").GetString());
                }
            });
        }

        private static string LongMixedUtf16Field()
        {
            var text = new StringBuilder();
            for (int i = 0; i < 2400; i++) text.Append("Alfa-Report_").Append((char)1).Append((char)9);
            text.Append('\uD83D').Append('\uDE00');
            text.Append('\uD800');
            return text.ToString();
        }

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

        //◆ Scope:
        //◆   Covers:     Formatting typed machine/process readings, clock coordinates and a gap across pages.
        //◆   Excludes:   Real load, sampling cadence or resource behavior. The Record input is controlled.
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
                var birth = new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
                var process = new ProcessResources(new ParticipantIdentity(1234, birth, "owned-process"),
                    new Measured<double>(Disposition.Observed, 12.5),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromTicks(12345L)),
                    new Measured<long>(Disposition.Observed, 234567L),
                    new Measured<long>(Disposition.Unavailable, 0L),
                    new Measured<long>(Disposition.Observed, 9007199254740995L));
                ResourceSample sample = new ResourceSample("tick-series-literal-1",
                    new Measured<double>(Disposition.Unavailable, 0.0),
                    new Measured<TimeSpan>(Disposition.Absent, TimeSpan.Zero),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromTicks(100000000)),
                    new Measured<long>(Disposition.Observed, 123456789L),
                    new Measured<long>(Disposition.Observed, 0L),
                    new Measured<long>(Disposition.Unavailable, 0L),
                    ImmutableArray.Create(process), observed);
                Assert.Equal(FactWriteStatus.Committed, seed.RecordSample(sample).Status);
                ObservationTime from = seed.Observed(receiptTick + 1);
                ObservationTime to = seed.Observed(receiptTick + 2);
                var gap = new GapFact("series-missing-tick", "resource", EvidenceSourceKind.ResourceSeries,
                    GapKind.Missing, "sample not available",
                    null, null, new MissingExtent(from, to, "one missed sample"),
                    new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null), from);
                Assert.Equal(FactWriteStatus.Committed, seed.RecordGap(gap).Status);
                //◇ CiteReliedOnFact:
                //◇   Source:     The current Record seed with no established producer origin.
                //◇   Fact:       The public row must distinguish explicitly unknown origin from a stated origin.
                var unknownOrigin = new GapFact("series-unknown-origin", "resource", null,
                    GapKind.Unknown, "the source of this shortfall was not established",
                    null, null, new MissingExtent(from, to, "one unattributed span"),
                    new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                    from);
                Assert.Equal(FactWriteStatus.Committed, seed.RecordGap(unknownOrigin).Status);
                var nextSample = new ResourceSample("tick-series-literal-3", sample.CpuPercent, sample.CpuBusyTime,
                    sample.CpuCapacityTime, sample.MemoryInUseBytes, sample.MemoryAvailableBytes,
                    sample.FreeDiskBytes, ImmutableArray<ProcessResources>.Empty, seed.Observed(receiptTick + 3));
                Assert.Equal(FactWriteStatus.Committed, seed.RecordSample(nextSample).Status);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed, "course did not close cleanly");

                Dictionary<string, string> environment = command.CompleteEnvironment();
                string firstAfter;
                string source;
                using (JsonDocument document = ReadPage(null))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    firstAfter = answer.GetProperty("after").GetString();
                    Assert.False(string.IsNullOrEmpty(firstAfter));
                    source = answer.GetProperty("source").GetRawText();
                    Assert.Empty(answer.GetProperty("gaps").EnumerateArray());
                    JsonElement found = Assert.Single(answer.GetProperty("samples").EnumerateArray());
                    Assert.Equal("tick-series-literal-1", found.GetProperty("tickId").GetString());
                    CheckReading(found, "cpuPercent", "Unavailable", "percent-of-machine", "0");
                    CheckReading(found, "cpuBusyTime", "Absent", "tick100ns", "0");
                    CheckReading(found, "cpuCapacityTime", "Observed", "tick100ns", "100000000");
                    CheckReading(found, "memoryAvailableBytes", "Observed", "byte", "0");
                    CheckReading(found, "freeDiskBytes", "Unavailable", "byte", "0");
                    CheckReading(found, "memoryInUseBytes", "Observed", "byte", "123456789");

                    JsonElement own = Assert.Single(found.GetProperty("own").EnumerateArray());
                    JsonElement identity = own.GetProperty("process");
                    Assert.Equal(1234, identity.GetProperty("pid").GetInt32());
                    Assert.Equal(birth, identity.GetProperty("startTime").GetDateTimeOffset());
                    Assert.Equal("owned-process", identity.GetProperty("role").GetString());
                    CheckReading(own, "cpuPercentOfMachine", "Observed", "percent-of-machine", "12.5");
                    CheckReading(own, "processorTime", "Observed", "tick100ns", "12345");
                    CheckReading(own, "privateBytes", "Observed", "byte", "234567");
                    CheckReading(own, "ioReadBytes", "Unavailable", "byte", "0");
                    CheckReading(own, "ioWriteBytes", "Observed", "byte", "9007199254740995");

                    JsonElement observedTime = found.GetProperty("observed");
                    Assert.Equal("series-seed-clock-literal", observedTime.GetProperty("clockDomain").GetString());
                    Assert.False(observedTime.GetProperty("sourceKnown").GetBoolean());
                    Assert.Equal("0", observedTime.GetProperty("sourceTick").GetString());
                    Assert.Equal("9007199254740993", observedTime.GetProperty("receiptTick").GetString());
                    Assert.Equal("Unavailable", observedTime.GetProperty("utcDisposition").GetString());
                }

                string secondAfter;
                using (JsonDocument document = ReadPage(firstAfter))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal(source, answer.GetProperty("source").GetRawText());
                    secondAfter = answer.GetProperty("after").GetString();
                    Assert.False(string.IsNullOrEmpty(secondAfter));
                    Assert.NotEqual(firstAfter, secondAfter);
                    Assert.Empty(answer.GetProperty("samples").EnumerateArray());
                    JsonElement missing = Assert.Single(answer.GetProperty("gaps").EnumerateArray());
                    Assert.Equal("series-missing-tick", missing.GetProperty("identity").GetString());
                    Assert.Equal("Missing", missing.GetProperty("kind").GetString());
                    Assert.Equal("sample not available", missing.GetProperty("reason").GetString());
                    Assert.Equal("resource", missing.GetProperty("source").GetString());
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Compare the exact declared JSON origin string with a literal expectation.
                    //◇   Because:    The producer's typed origin appears beside its raw text and must remain
                    //◇               independent of that text or an enum ordinal.
                    Assert.Equal("ResourceSeries", missing.GetProperty("origin").GetString());
                    Assert.Equal("\"ResourceSeries\"", missing.GetProperty("origin").GetRawText());
                    Assert.Equal(JsonValueKind.Null, missing.GetProperty("command").ValueKind);
                    Assert.Equal(JsonValueKind.Null, missing.GetProperty("windowId").ValueKind);
                    JsonElement extent = missing.GetProperty("extent");
                    Assert.Equal("9007199254740994", extent.GetProperty("from").GetProperty("receiptTick").GetString());
                    Assert.Equal("9007199254740995", extent.GetProperty("to").GetProperty("receiptTick").GetString());
                    Assert.Equal("one missed sample", extent.GetProperty("reason").GetString());
                    Assert.Equal("9007199254740994", missing.GetProperty("observed").GetProperty("receiptTick").GetString());
                    JsonElement obligation = missing.GetProperty("obligation");
                    Assert.Equal("ResourceSeries", obligation.GetProperty("source").GetString());
                    Assert.Equal("Required", obligation.GetProperty("requirement").GetString());
                    Assert.Equal(JsonValueKind.Null, obligation.GetProperty("triggerClass").ValueKind);
                }

                CommandRun textPage = command.Run(environment, 30000, "--mega-review", "series", "--execution",
                    seed.Binding.ExecutionId, "--activation", seed.Binding.ActivationId, "--format", "text",
                    "--max-items", "1", "--after", firstAfter);
                Assert.True(textPage.Launch.NormalCompletion && textPage.Launch.SingleProcess, textPage.Describe());
                Assert.Equal(0, textPage.Launch.ExitCode);
                Assert.Contains("samples: 0 gaps: 1", textPage.Output);
                Assert.Contains("gap: series-missing-tick kind: Missing origin: ResourceSeries", textPage.Output);

                //◆ BoundInference:
                //◆   From:       The row's explicit JSON null origin.
                //◆   Warrants:   Explicitly unknown origin. The JSON field is present and null; text is unknown
                //◆               rather than unrecorded.
                string thirdAfter;
                using (JsonDocument document = ReadPage(secondAfter))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal(source, answer.GetProperty("source").GetRawText());
                    thirdAfter = answer.GetProperty("after").GetString();
                    Assert.False(string.IsNullOrEmpty(thirdAfter));
                    Assert.NotEqual(secondAfter, thirdAfter);
                    Assert.Empty(answer.GetProperty("samples").EnumerateArray());
                    JsonElement unknown = Assert.Single(answer.GetProperty("gaps").EnumerateArray());
                    Assert.Equal("series-unknown-origin", unknown.GetProperty("identity").GetString());
                    Assert.Equal("Unknown", unknown.GetProperty("kind").GetString());
                    Assert.Equal("resource", unknown.GetProperty("source").GetString());
                    Assert.Equal(JsonValueKind.Null, unknown.GetProperty("origin").ValueKind);
                    Assert.Equal("null", unknown.GetProperty("origin").GetRawText());
                }

                CommandRun unknownText = command.Run(environment, 30000, "--mega-review", "series", "--execution",
                    seed.Binding.ExecutionId, "--activation", seed.Binding.ActivationId, "--format", "text",
                    "--max-items", "1", "--after", secondAfter);
                Assert.True(unknownText.Launch.NormalCompletion && unknownText.Launch.SingleProcess,
                    unknownText.Describe());
                Assert.Equal(0, unknownText.Launch.ExitCode);
                Assert.Contains("gap: series-unknown-origin kind: Unknown origin: unknown", unknownText.Output);
                Assert.DoesNotContain("unrecorded", unknownText.Output);

                using (JsonDocument document = ReadPage(thirdAfter))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal(source, answer.GetProperty("source").GetRawText());
                    Assert.Equal("Found", answer.GetProperty("status").GetString());
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                    Assert.Empty(answer.GetProperty("gaps").EnumerateArray());
                    JsonElement found = Assert.Single(answer.GetProperty("samples").EnumerateArray());
                    Assert.Equal("tick-series-literal-3", found.GetProperty("tickId").GetString());
                    Assert.Empty(found.GetProperty("own").EnumerateArray());
                }

                JsonDocument ReadPage(string after)
                {
                    var arguments = new List<string> { "--mega-review", "series", "--execution",
                        seed.Binding.ExecutionId, "--activation", seed.Binding.ActivationId, "--format", "json",
                        "--max-items", "1" };
                    if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                    CommandRun series = command.Run(environment, 30000, arguments.ToArray());
                    Assert.True(series.Launch.NormalCompletion && series.Launch.SingleProcess, series.Describe());
                    Assert.Equal(0, series.Launch.ExitCode);
                    return JsonDocument.Parse(series.Output);
                }

                void CheckReading(JsonElement row, string field, string disposition, string unit, string value)
                {
                    JsonElement reading = row.GetProperty(field);
                    Assert.Equal(disposition, reading.GetProperty("disposition").GetString());
                    Assert.Equal(unit, reading.GetProperty("unit").GetString());
                    Assert.Equal(value, reading.GetProperty("recordedValue").GetString());
                }
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Prove the create denial on the staged leaf and repeat there after restoring permissions.
        //◇   Because:    Exit 2 and empty stdout could also result from output-budget expiry. The positive denial
        //◇               probe, the exact refusal line naming an unopened stage and the restored same-leaf twin
        //◇               identify the intended fault.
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
                    Assert.True(File.Exists(deniedOut), "the evidence extraction never reached its destination");
                    Assert.Equal(payload, File.ReadAllBytes(deniedOut));
                    Assert.Equal(2, denied.Launch.ExitCode);
                    Assert.Equal("", denied.Output);
                    Assert.Equal("output refused: the output stage could not be opened, written or verified",
                        denied.Error.Trim());
                    Assert.True(Directory.Exists(leaf), "the refusal must not remove its own stage parent");
                    string[] leftover = Directory.GetFileSystemEntries(leaf);
                    Assert.True(leftover.Length == 0, "the refused stage left " + string.Join(", ", leftover));
                });

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use a fresh destination after restoring the same leaf.
                //◇   Because:    Reusing the denied output name could exercise CreateNew's AlreadyExists path.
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
                Assert.Equal("", served.Error);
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

        //◆ Scope:
        //◆   Covers:     Each exact view while an oplock holds its record read at the Evidence open: no output
        //◆               stage under TEMP during the hold, then the whole found document, the extracted file and
        //◆               no stage left.
        //◆   Excludes:   A valid read longer than the output budget. The equal read budget starts first, so such a
        //◆               read ends Expired, which the held-past-budget case covers.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold evidence.mrf.
        //◇   Because:    Binding discovery reads only Commands, so the held open lies inside the view's record read.
        [Fact]
        public void OfflineReview_OpensNoOutputStageWhileItsRecordReadIsHeld_ThenPublishesItsDocument()
        {
            byte[] payload = MinimalJpegBytes();
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-held-record-read");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                seed.AdmitAndFail("held-read-failure", "verify greeting", "missing greeting", 90000000000L);
                QualifiedArtifact artifact;
                Assert.Equal(FactWriteStatus.Committed,
                    seed.DefineArtifact("artifact-held-read", "stills\\held-read.jpg", payload, out artifact).Status);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed, "course did not close cleanly");

                Dictionary<string, string> environment = command.CompleteEnvironment();
                string stageRoot = environment["TEMP"];
                string extracted = Path.Combine(command.Root, "extracted-after-held-read.jpg");
                foreach (string view in new[] { "overview", "rows", "series", "failures", "evidence" })
                {
                    var arguments = new List<string> { "--mega-review", view, "--execution",
                        seed.Binding.ExecutionId, "--activation", seed.Binding.ActivationId, "--format", "json" };
                    if (view == "evidence")
                        arguments.AddRange(new[] { "--artifact", "artifact-held-read", "--role", "AdmittedStill",
                            "--representation", artifact.Representation, "--rule", artifact.QualificationRule,
                            "--length", payload.Length.ToString(CultureInfo.InvariantCulture), "--sha256",
                            artifact.Content.Sha256, "--offset", "0", "--max-bytes",
                            (payload.Length + 1).ToString(CultureInfo.InvariantCulture), "--out-file", extracted });
                    string[] staged;
                    CommandRun run = HeldRecordRead(command, environment, EvidenceStream(command, seed),
                        TimeSpan.Zero, out staged, arguments.ToArray());
                    Assert.True(staged.Length == 0, view + " opened its output stage before its record read "
                        + "finished: " + string.Join(", ", staged));
                    Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                    Assert.Equal(0, run.Launch.ExitCode);
                    Assert.Equal("", run.Error);
                    using (JsonDocument document = JsonDocument.Parse(run.Output))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        Assert.Equal(view == "evidence" ? "Read" : "Found", answer.GetProperty("status").GetString());
                        if (view == "evidence")
                            Assert.Equal("Written",
                                answer.GetProperty("output").GetProperty("writeStatus").GetString());
                    }
                    Assert.Empty(Directory.GetFileSystemEntries(stageRoot));
                }
                Assert.Equal(payload, File.ReadAllBytes(extracted));
            });
        }

        //◆ Scope:
        //◆   Covers:     A rows read held at its Evidence open past the profile budget: the whole document on stdout
        //◆               with its Expired source answer, exit 2, silent stderr and no stage left, then an ordinary
        //◆               rows read of the same record found.
        //◆   Excludes:   The other exact views, whose output ordering the held-read case checks.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold for a measured time past the profile budget after the held open is observed.
        //◇   Because:    The shipping command reads the system clock. Every cut it took before the hold has ended at
        //◇               release, so only an output cut taken after the read can still render the answer.
        [Fact]
        public void OfflineReview_PublishesAReadHeldPastItsBudgetAsExpired_ThenReadsTheSameRecord()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-expired-record-read");
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                seed.AdmitAndFail("expired-read-failure", "verify greeting", "missing greeting", 90000000000L);
                QualifiedArtifact artifact;
                Assert.Equal(FactWriteStatus.Committed, seed.DefineArtifact("artifact-expired-read",
                    "stills\\expired-read.jpg", MinimalJpegBytes(), out artifact).Status);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed, "course did not close cleanly");

                Dictionary<string, string> environment = command.CompleteEnvironment();
                string stageRoot = environment["TEMP"];
                string[] arguments = { "--mega-review", "rows", "--execution", seed.Binding.ExecutionId,
                    "--activation", seed.Binding.ActivationId, "--format", "json" };
                string[] staged;
                CommandRun expired = HeldRecordRead(command, environment, EvidenceStream(command, seed),
                    PastProfileBudget, out staged, arguments);
                Assert.True(expired.Launch.NormalCompletion && expired.Launch.SingleProcess, expired.Describe());
                Assert.Equal(2, expired.Launch.ExitCode);
                Assert.Equal("", expired.Error);
                using (JsonDocument document = JsonDocument.Parse(expired.Output))
                {
                    Assert.Equal(2, document.RootElement.GetProperty("entryExit").GetInt32());
                    Assert.Equal("Expired",
                        document.RootElement.GetProperty("answer").GetProperty("status").GetString());
                }
                Assert.Empty(Directory.GetFileSystemEntries(stageRoot));

                CommandRun ordinary = command.Run(environment, 30000, arguments);
                Assert.True(ordinary.Launch.NormalCompletion && ordinary.Launch.SingleProcess, ordinary.Describe());
                Assert.Equal(0, ordinary.Launch.ExitCode);
                Assert.Equal("", ordinary.Error);
                using (JsonDocument document = JsonDocument.Parse(ordinary.Output))
                    Assert.Equal("Found", document.RootElement.GetProperty("answer").GetProperty("status").GetString());
                Assert.Empty(Directory.GetFileSystemEntries(stageRoot));
            });
        }

        private static string EvidenceStream(ShippingRuntimeCommand command, RecordedExecutionSeed seed)
        {
            string path = Path.Combine(command.DataRoot, seed.Binding.ExecutionId.ToLowerInvariant(), "evidence.mrf");
            Assert.True(File.Exists(path), "the seeded course left no Evidence stream at " + path);
            return path;
        }

        //◆ Duty:
        //◆   Actor:      Held-read case.
        //◆   Do:         Take the oplock before launch and observe the command's open reach it within a bound. List
        //◆               the stage root while that open waits, keep holding for the requested time measured from
        //◆               the observation, then release the oplock on every path before joining the command.
        private static CommandRun HeldRecordRead(ShippingRuntimeCommand command, Dictionary<string, string> environment,
            string held, TimeSpan holdAfterOpen, out string[] stagedWhileHeld, params string[] arguments)
        {
            stagedWhileHeld = null;
            Task<CommandRun> child = null;
            CommandRun ended = null;
            var failures = new List<Exception>();
            FileOpenOplock hold = FileOpenOplock.Open(held);
            try
            {
                child = Task.Factory.StartNew(() => command.Run(environment, 120000, arguments),
                    TaskCreationOptions.LongRunning);
                Stopwatch watchdog = Stopwatch.StartNew();
                while (!hold.WaitBreak(TimeSpan.FromMilliseconds(20)))
                {
                    if (child.IsCompleted)
                        throw new InvalidOperationException("the command ended before its record read reached the "
                            + "held Evidence open: " + child.GetAwaiter().GetResult().Describe());
                    if (watchdog.Elapsed > TimeSpan.FromSeconds(30))
                        throw new InvalidOperationException("no record read reached the held Evidence open");
                }
                Stopwatch holding = Stopwatch.StartNew();
                stagedWhileHeld = Directory.GetFileSystemEntries(environment["TEMP"]);
                TimeSpan rest = holdAfterOpen - holding.Elapsed;
                if (rest > TimeSpan.Zero) Thread.Sleep(rest);
            }
            catch (Exception failure) { failures.Add(failure); }
            try { hold.Close(); }
            catch (Exception cleanup) { failures.Add(cleanup); }
            try { if (child != null) ended = child.GetAwaiter().GetResult(); }
            catch (Exception cleanup) { failures.Add(cleanup); }
            if (failures.Count == 1) ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1) throw new AggregateException("held Record read and cleanup failed", failures);
            return ended;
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

        //◆ Scope:
        //◆   Covers:     Find the selected settled Result for the admission ID.
        //◆   Excludes:   Whether Review folds Admission and Result together. An earlier Admitted-only row is
        //◆               insufficient.
        private static JsonElement FindByAdmissionId(IEnumerable<JsonElement> timeline, string admissionId)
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
