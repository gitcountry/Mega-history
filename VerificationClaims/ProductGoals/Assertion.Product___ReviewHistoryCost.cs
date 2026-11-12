//◆ Scope: Measures the shipping review CLI over small, ordinary and deliberately large real Record histories.
//◆ Best-known arts: paired-arm measurement through the shipping entry; independently counted record facts.
//◇ Minimal sufficiency: One temporary experiment Fact avoids a benchmark framework or a production counter hook.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.ProductGoals
{
    //◆ Scope:
    //◆   Covers:     One real Record history per arm through the public Record offers, then every bounded review view
    //◆               through the shipping entry under the CLI's own default allowance and under a one-source-page
    //◆               allowance, plus one exact qualified artifact read and one real torn-Evidence refusal.
    //◆   Excludes:   Any performance threshold or pass/fail on time, a production counter, an on-disk cutoff claim,
    //◆               Chrome, video, Jenkins and the company profile.
    //◆ Precondition: This Fact lives only on the experiment branch for one measurement run. It is not a repo addition
    //◆               and it releases no product behaviour.
    public sealed class ReviewHistoryCostProductTest
    {
        private readonly ITestOutputHelper output;
        public ReviewHistoryCostProductTest(ITestOutputHelper output) { this.output = output; }

        //◆ Invariant:    Test-owned bounds only. The child budget is generous so a loaded host cannot turn a
        //◆               measurement into a failure, and no assertion reads elapsed time.
        private const int CallTimeoutMs = 180000;
        private const int FullWalkPages = 24;
        private const int SeriesWalkPages = 12;
        private const int OnePageWalkPages = 6;
        private const long OneSourcePageBytes = 1048576L;

        //◆ Scope:        Three supported histories of deliberately different volume, one artifact each.
        private const int SmallPairs = 1;
        private const int SmallSamples = 2;
        private const int SmallGaps = 1;
        private const int OrdinaryPairs = 50;
        private const int OrdinarySamples = 25;
        private const int OrdinaryGaps = 5;
        private const int LargePairs = 1200;
        private const int LargeSamples = 400;
        private const int LargeGaps = 100;

        [Fact]
        public void OfflineReview_MeasuresTheShippingCliOverSmallOrdinaryAndLargeSupportedHistories()
        {
            var arms = new List<Dictionary<string, object>>();
            arms.Add(Arm("small", SmallPairs, SmallSamples, SmallGaps, false));
            arms.Add(Arm("ordinary", OrdinaryPairs, OrdinarySamples, OrdinaryGaps, true));
            arms.Add(Arm("large", LargePairs, LargeSamples, LargeGaps, false));

            var report = new Dictionary<string, object>
            {
                { "schema", "mega.review-history-cost/1" },
                { "measuredUtc", DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture) },
                { "processorCount", Environment.ProcessorCount },
                { "osVersion", Environment.OSVersion.VersionString },
                //◆ Invariant:    Every number below is this host's own observation of child processes. Wall time
                //◆               covers the whole shipping child, including runtime start, so it is not a profile of
                //◆               review traversal alone.
                { "wallMsCovers", "whole child process: runtime start, record authentication, projection, output" },
                { "arms", arms }
            };
            string text = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
            string folder = Path.Combine(Path.GetTempPath(), "mega-history-cost");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "history-cost-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssZ",
                CultureInfo.InvariantCulture) + ".json");
            File.WriteAllText(path, text, new UTF8Encoding(false));
            output.WriteLine("history-cost-report " + path);
            output.WriteLine(text);
        }

        //◆ Scope:
        //◆   Covers:     Seed one real history, read every bounded view through the shipping CLI, read the artifact's
        //◆               exact bytes, and optionally tear the Evidence stream and re-read.
        //◆   Excludes:   Judging the numbers. Only launch health, exit codes, honest statuses and exact bytes are
        //◆               asserted.
        private Dictionary<string, object> Arm(string label, int pairs, int samples, int gaps, bool tearEvidence)
        {
            var arm = new Dictionary<string, object> { { "label", label } };
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot, "invocation-cost-" + label);
                byte[] payload = Payload(2048);
                Stopwatch seeding = Stopwatch.StartNew();
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                for (int index = 0; index < pairs; index++)
                    seed.AdmitAndFail("cmd-" + index.ToString(CultureInfo.InvariantCulture), "verify greeting",
                        "missing greeting", 90000000000L + index * 100L);
                QualifiedArtifact artifact;
                Assert.Equal(FactWriteStatus.Committed,
                    seed.DefineArtifact("artifact-" + label, "stills\\seed-" + label + ".jpg", payload, out artifact)
                        .Status);
                for (int index = 0; index < samples; index++)
                    Assert.Equal(FactWriteStatus.Committed, seed.RecordSample(Sample(seed, index)).Status);
                for (int index = 0; index < gaps; index++)
                    Assert.Equal(FactWriteStatus.Committed, seed.RecordGap(Gap(seed, index)).Status);
                Assert.Equal(FactWriteStatus.Committed, seed.SessionDiagnosticsClean(80000000L).Status);
                RecordCloseAnswer closed = seed.Close();
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed, "the seeded course did not close cleanly");
                seeding.Stop();

                //◆ Invariant:    Seed cost is reported separately and is never part of a review measurement.
                arm["seedMs"] = seeding.ElapsedMilliseconds;
                arm["authored"] = new Dictionary<string, object>
                {
                    { "commandPairs", pairs },
                    { "resourceSamples", samples },
                    { "requiredGaps", gaps },
                    { "artifacts", 1 },
                    { "sessionDiagnostics", 1 },
                    { "activations", 1 }
                };
                arm["record"] = RecordFacts(seed, command.DataRoot);

                Dictionary<string, string> environment = command.CompleteEnvironment();
                string execution = seed.Binding.ExecutionId;
                string activation = seed.Binding.ActivationId;
                string[] selection = { "--execution", execution, "--activation", activation };
                var calls = new List<Dictionary<string, object>>();
                arm["calls"] = calls;

                calls.Add(Call(command, environment, "overview.default",
                    Arguments("overview", selection, "--format", "json")));
                calls.Add(Call(command, environment, "rows.default.first-page",
                    Arguments("rows", selection, "--format", "json")));
                Walk(command, environment, calls, "failures.default", "failures", selection,
                    new string[0], FullWalkPages);
                Walk(command, environment, calls, "series.default", "series", selection,
                    new string[0], SeriesWalkPages);
                Walk(command, environment, calls, "rows.wide", "rows", selection,
                    new[] { "--max-items", "4096" }, FullWalkPages);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Ask for exactly one source page of bytes.
                //◇   Because:    A productive source ask charges the whole offered allowance, so this is the smallest
                //◇               ask that can still read one page and the shape an operator meets below the default.
                Walk(command, environment, calls, "rows.one-source-page", "rows", selection,
                    new[] { "--max-items", "4096", "--max-bytes",
                        OneSourcePageBytes.ToString(CultureInfo.InvariantCulture) }, OnePageWalkPages);

                string target = Path.Combine(command.Root, "artifact-" + label + ".bin");
                string[] artifactArguments = Arguments("evidence", selection,
                    "--artifact", artifact.ArtifactId, "--role", "AdmittedStill",
                    "--representation", artifact.Representation, "--rule", artifact.QualificationRule,
                    "--length", artifact.Content.Length.ToString(CultureInfo.InvariantCulture),
                    "--sha256", artifact.Content.Sha256, "--offset", "0",
                    "--max-bytes", (artifact.Content.Length + 1).ToString(CultureInfo.InvariantCulture),
                    "--out-file", target, "--format", "json");
                Dictionary<string, object> read = Call(command, environment, "evidence.artifact", artifactArguments);
                calls.Add(read);
                Assert.Equal(0, read["exit"]);
                //◆ Invariant:    The published bytes are compared exactly with the bytes the seed wrote.
                Assert.True(File.Exists(target), "the artifact read reported success but published no file");
                byte[] published = File.ReadAllBytes(target);
                Assert.Equal(payload, published);
                read["publishedBytes"] = published.Length;

                if (tearEvidence)
                {
                    var damaged = new List<Dictionary<string, object>>();
                    arm["damagedCalls"] = damaged;
                    arm["tear"] = Tear(command.DataRoot, execution);
                    damaged.Add(Call(command, environment, "damaged.overview",
                        Arguments("overview", selection, "--format", "json")));
                    damaged.Add(Call(command, environment, "damaged.rows",
                        Arguments("rows", selection, "--format", "json", "--max-items", "4096")));
                    Walk(command, environment, damaged, "damaged.failures", "failures", selection,
                        new string[0], 3);
                    Walk(command, environment, damaged, "damaged.series", "series", selection,
                        new string[0], 3);
                    string refusedTarget = Path.Combine(command.Root, "artifact-" + label + "-damaged.bin");
                    string[] refused = Arguments("evidence", selection,
                        "--artifact", artifact.ArtifactId, "--role", "AdmittedStill",
                        "--representation", artifact.Representation, "--rule", artifact.QualificationRule,
                        "--length", artifact.Content.Length.ToString(CultureInfo.InvariantCulture),
                        "--sha256", artifact.Content.Sha256, "--offset", "0",
                        "--max-bytes", (artifact.Content.Length + 1).ToString(CultureInfo.InvariantCulture),
                        "--out-file", refusedTarget, "--format", "json");
                    Dictionary<string, object> refusal = Call(command, environment, "damaged.evidence.artifact",
                        refused);
                    damaged.Add(refusal);
                    //◆ Invariant:    A torn Evidence stream must not publish bytes and must not be reported as an
                    //◆               absent artifact.
                    Assert.False(File.Exists(refusedTarget), "a torn Evidence stream published a payload file");
                    Assert.NotEqual("Absent", (string)refusal["status"]);
                }
            });
            return arm;
        }

        //◆ Scope:
        //◆   Covers:     The authenticated prefix extents and last sequences the record itself reports, its own
        //◆               command-row count, and the actual size of each file in the execution folder.
        //◆   Excludes:   Any claim that a byte allowance equals a file size. These are separate observations.
        private static Dictionary<string, object> RecordFacts(RecordedExecutionSeed seed, string dataRoot)
        {
            SourceRead sources = seed.ReadSources();
            var facts = new Dictionary<string, object>
            {
                { "sourceStatus", sources.Status.ToString() },
                { "sourceFault", sources.Fault.ToString() },
                { "commandsAuthenticatedBytes", sources.Commands == null ? (object)null : sources.Commands.End },
                { "commandsLastSequence", sources.Commands == null ? (object)null : sources.Commands.LastSequence },
                { "evidenceAuthenticatedBytes", sources.Evidence == null ? (object)null : sources.Evidence.End },
                { "evidenceLastSequence", sources.Evidence == null ? (object)null : sources.Evidence.LastSequence },
                { "commandFactsReadBack", seed.CommandRows().Count }
            };
            var files = new List<Dictionary<string, object>>();
            string folder = Path.Combine(dataRoot, seed.Binding.ExecutionId.ToLowerInvariant());
            foreach (string file in Directory.GetFiles(folder))
                files.Add(new Dictionary<string, object>
                {
                    { "name", Path.GetFileName(file) },
                    { "onDiskBytes", new FileInfo(file).Length }
                });
            facts["executionFolderFiles"] = files;
            return facts;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Remove the last bytes of the closed Evidence stream in this case's own data root.
        //◇   Because:    It is the one simple way to meet the real Record reader with a genuinely torn tail. The
        //◇               layout read here is Record-owned, so this coupling stays in the experiment only.
        private static Dictionary<string, object> Tear(string dataRoot, string execution)
        {
            string path = Path.Combine(Path.Combine(dataRoot, execution.ToLowerInvariant()), "evidence.mrf");
            Assert.True(File.Exists(path), "the Evidence stream file was not where this experiment expected it");
            long before = new FileInfo(path).Length;
            long cut = before > 24 ? before - 17 : before / 2;
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None))
                stream.SetLength(cut);
            return new Dictionary<string, object>
            {
                { "file", "evidence.mrf" },
                { "bytesBefore", before },
                { "bytesAfter", new FileInfo(path).Length }
            };
        }

        //◆ Invariant:    Follow only the exact continuation the answer returned, and stop on a null token, a refusal
        //◆               with no token or the test-owned page cap.
        private void Walk(ShippingRuntimeCommand command, Dictionary<string, string> environment,
            List<Dictionary<string, object>> calls, string label, string view, string[] selection, string[] extra,
            int cap)
        {
            string after = null;
            for (int page = 1; page <= cap; page++)
            {
                var arguments = new List<string>(Arguments(view, selection, extra));
                arguments.Add("--format");
                arguments.Add("json");
                if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                Dictionary<string, object> call = Call(command, environment,
                    label + ".page-" + page.ToString(CultureInfo.InvariantCulture), arguments.ToArray());
                calls.Add(call);
                after = (string)call["after"];
                if (after == null) { call["walkEnded"] = "null continuation"; return; }
                if (page == cap) call["walkEnded"] = "test page cap " + cap.ToString(CultureInfo.InvariantCulture);
            }
        }

        //◆ Scope:
        //◆   Covers:     One owned shipping child, its exact arguments, exit, wall time, stdout size and the typed
        //◆               answer fields each view actually returns.
        //◆   Excludes:   Any assertion on the measured numbers.
        private Dictionary<string, object> Call(ShippingRuntimeCommand command,
            Dictionary<string, string> environment, string label, string[] arguments)
        {
            Stopwatch watch = Stopwatch.StartNew();
            CommandRun run = command.Run(environment, CallTimeoutMs, arguments);
            watch.Stop();
            Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
            var call = new Dictionary<string, object>
            {
                { "label", label },
                { "arguments", string.Join(" ", arguments) },
                { "exit", run.Launch.ExitCode },
                { "wallMs", watch.ElapsedMilliseconds },
                { "stdoutBytes", Encoding.UTF8.GetByteCount(run.Output) },
                { "stderr", run.Error.Length == 0 ? null : run.Error }
            };
            using (JsonDocument document = JsonDocument.Parse(run.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                call["status"] = Text(answer, "status");
                call["fault"] = Text(answer, "fault");
                call["reason"] = Text(answer, "reason");
                call["after"] = Text(answer, "after");
                call["total"] = Text(answer, "total");
                foreach (string group in new[] { "timeline", "index", "jobs", "gaps", "triggers", "samples", "items" })
                    call["count." + group] = Count(answer, group);
                JsonElement nested;
                if (answer.TryGetProperty("failureItems", out nested) && nested.ValueKind == JsonValueKind.Object)
                {
                    call["failureItems.status"] = Text(nested, "status");
                    call["failureItems.total"] = Text(nested, "total");
                    call["failureItems.count"] = Count(nested, "items");
                    call["failureItems.after"] = Text(nested, "after");
                }
                if (answer.TryGetProperty("readiness", out nested) && nested.ValueKind == JsonValueKind.Object)
                {
                    call["readiness.kind"] = Text(nested, "kind");
                    call["readiness.unavailable"] = Text(nested, "unavailable");
                }
                if (answer.TryGetProperty("output", out nested) && nested.ValueKind == JsonValueKind.Object)
                    call["output.writeStatus"] = Text(nested, "writeStatus");
                if (answer.TryGetProperty("content", out nested) && nested.ValueKind == JsonValueKind.Object)
                    call["content.length"] = Text(nested, "length");
                if (answer.TryGetProperty("source", out nested) && nested.ValueKind == JsonValueKind.Object)
                {
                    JsonElement commands;
                    if (nested.TryGetProperty("commands", out commands) && commands.ValueKind == JsonValueKind.Object)
                        call["source.commands.end"] = Text(commands, "end");
                    JsonElement evidence;
                    if (nested.TryGetProperty("evidence", out evidence) && evidence.ValueKind == JsonValueKind.Object)
                        call["source.evidence.end"] = Text(evidence, "end");
                    else call["source.evidence.end"] = null;
                }
            }
            return call;
        }

        private static string[] Arguments(string view, string[] selection, params string[] extra)
        {
            var arguments = new List<string> { "--mega-review", view };
            arguments.AddRange(selection);
            arguments.AddRange(extra);
            return arguments.ToArray();
        }

        private static string Text(JsonElement owner, string name)
        {
            JsonElement value;
            if (!owner.TryGetProperty(name, out value) || value.ValueKind == JsonValueKind.Null) return null;
            return value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();
        }

        private static object Count(JsonElement owner, string name)
        {
            JsonElement value;
            if (!owner.TryGetProperty(name, out value)) return null;
            if (value.ValueKind != JsonValueKind.Array) return null;
            return value.GetArrayLength();
        }

        private static byte[] Payload(int length)
        {
            var bytes = new byte[length];
            for (int index = 0; index < length; index++) bytes[index] = (byte)(index * 7 & 0xFF);
            return bytes;
        }

        private static ResourceSample Sample(RecordedExecutionSeed seed, int index)
        {
            return new ResourceSample("tick-" + index.ToString(CultureInfo.InvariantCulture),
                new Measured<double>(Disposition.Observed, 12.5),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(1)),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(8)),
                new Measured<long>(Disposition.Observed, 2048L),
                new Measured<long>(Disposition.Observed, 4096L),
                new Measured<long>(Disposition.Observed, 8192L),
                ImmutableArray<ProcessResources>.Empty, seed.Observed(70000000L + index));
        }

        private static GapFact Gap(RecordedExecutionSeed seed, int index)
        {
            string identity = "gap-" + index.ToString(CultureInfo.InvariantCulture);
            return new GapFact(identity, "resource", EvidenceSourceKind.ResourceSeries, GapKind.Missing,
                "no interval was sampled", null, null,
                new MissingExtent(seed.Observed(71000000L + index), seed.Observed(71000001L + index), "no samples"),
                new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                seed.Observed(71000000L + index));
        }
    }
}
