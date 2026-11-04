//◆ Proves automatic cohort settlement before a later execution can trigger work.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One finite cohort avoids a global work-progress dashboard.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class RescueFreeCohortProgressProductTest
    {
        [Fact]
        public void FiveStockRunners_SettleEveryAcceptedVideoBeforeAnySixthExecutionCanKick_OnOneSharedDataAndPublicationRoot_ThenAdmitAHealthyIsolatedExecution()
        {
            const int count = 5;
            var cohort = new ConcurrentRunnerIsolationCase(count + 1, true);
            var settings = new List<string>(StockRunnerCase.EvidenceSettings);
            settings.Insert(settings.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            for (int i = 0; i < count; i++)
                File.WriteAllLines(cohort.Runner(i).SettingsFile, settings);

            string marker = cohort.Runner(0).NewFile("cohort-activated.txt");
            string releaseMarker = cohort.Runner(0).NewFile("cohort-release-ready.txt");
            string nonce = Guid.NewGuid().ToString("N");
            var reports = new ConcurrentDictionary<int, string>();
            Task<ConcurrentRun[]> running = Task.Run(() => cohort.RunAll(count, index =>
                Steps(cohort.Runner(index), index, true, marker, nonce, releaseMarker),
                (index, path) => reports[index] = path));
            ConcurrentRun[] runs;
            try
            {
                Assert.True(SpinWait.SpinUntil(() => reports.Count == count && reports.Values.All(path => ReachedMark(path, "activated")),
                    TimeSpan.FromSeconds(35)), "The five runners did not reach the activation rendezvous.");
                File.WriteAllText(marker, nonce);
                Assert.True(SpinWait.SpinUntil(() => reports.Values.All(path => ReachedMark(path, "release-ready")),
                    TimeSpan.FromSeconds(40)), "The five runners did not reach the release rendezvous.");
                File.WriteAllText(releaseMarker, nonce);
            }
            finally { runs = running.GetAwaiter().GetResult(); }
            var executions = new HashSet<string>(StringComparer.Ordinal);
            foreach (ConcurrentRun result in runs)
            {
                SlimRun run = Completed(result);
                Assert.StartsWith("Passed: ", run.Answers[3]);
                Assert.Contains(run.Answers[6], new[] { "Released: Failed", "Released: outcome unknown" });
                Assert.True(executions.Add(run.Answers[2]), result.Describe());
                Assert.Equal(2, run.Report.Count(line => line.StartsWith("await-marker matched ", StringComparison.Ordinal)));
            }

            foreach (ConcurrentRun result in runs)
                AssertDurableOutcomeAndRequiredVideo(cohort, result.Index, result.Run.Answers[2]);

            SlimRun sixth = Completed(cohort.RunLater(count, Steps(cohort.Runner(count), count, false)));
            Assert.DoesNotContain(sixth.Answers[2], executions);
            Assert.StartsWith("Passed: ", sixth.Answers[4]);
            Assert.Contains(sixth.Answers[6], new[] { "Released: Succeeded", "Released: outcome unknown" });
            AssertDurableOutcomeAndRequiredVideo(cohort, count, sixth.Answers[2], expectVideo: false);
        }

        private static string[] Steps(StockRunnerCase runner, int index, bool fail,
            string marker = null, string nonce = null, string releaseMarker = null)
        {
            string label = "cohort-" + index.ToString(CultureInfo.InvariantCulture);
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", label + "-attempt", "", label + "-invocation",
                    label + "-runner", label + "-test", "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", label, "1", "Cohort", "EstablishSession", runner.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", label, "2", "Cohort", "VerifyProperty",
                    fail ? "#greeting\ttext\tGoodbye Mega" : "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", label, "3", "Cohort", "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose")
            };
            if (marker != null)
            {
                steps.Insert(2, StockRunnerCase.Step("observe-clock", "activated"));
                steps.Insert(3, StockRunnerCase.Step("await-marker", marker, nonce, "45000"));
                steps.Insert(steps.Count - 2, StockRunnerCase.Step("observe-clock", "release-ready"));
                steps.Insert(steps.Count - 2, StockRunnerCase.Step("await-marker", releaseMarker, nonce, "45000"));
            }
            return steps.ToArray();
        }

        private static bool ReachedMark(string path, string label)
        {
            if (!File.Exists(path)) return false;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream))
                    return reader.ReadToEnd().Contains("driver-clock " + ChildText.Encode(label) + " ");
            }
            catch (IOException) { return false; }
        }

        private static SlimRun Completed(ConcurrentRun result)
        {
            Assert.Null(result.Failure);
            SlimRun run = result.Run;
            Assert.True(run.Launch.NormalCompletion && run.Drained && run.RunnerExit == "0", result.Describe());
            Assert.Equal(8, run.Answers.Length);
            Assert.StartsWith("Mega ", run.Answers[1]);
            return run;
        }

        private static void AssertDurableOutcomeAndRequiredVideo(ConcurrentRunnerIsolationCase cohort, int index, string execution, bool expectVideo = true)
        {
            StockRunnerCase runner = cohort.Runner(index);
            Dictionary<string, string> read = runner.CompleteEnvironment();
            read["MEGA_DATA_ROOT"] = cohort.SharedDataRoot;
            read["MEGA_PUBLICATION_ROOT"] = cohort.SharedPublicationRoot;
            read["MEGA_REVIEW_MAX_CONCURRENT_READS"] = "4";
            read["MEGA_REVIEW_PAGE_ITEMS"] = "4096";
            read["MEGA_REVIEW_PAGE_BYTES"] = "8388608";
            read["MEGA_REVIEW_SOURCE_PAGE_FACTS"] = "2048";
            read["MEGA_REVIEW_SOURCE_PAGE_BYTES"] = "65536";
            read["MEGA_REVIEW_OUTPUT_BUFFER_BYTES"] = "65536";
            read["MEGA_REVIEW_MAX_OUTPUT_BYTES"] = "33554432";
            string activation;
            using (JsonDocument located = Read(runner, read, "locate", "--execution", execution,
                "--max-items", "2", "--max-bytes", "1048576"))
            {
                JsonElement binding = Assert.Single(located.RootElement.GetProperty("answer").GetProperty("items")
                    .EnumerateArray()).GetProperty("binding");
                Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                activation = binding.GetProperty("activationId").GetString();
            }

            using (JsonDocument overview = Read(runner, read, "overview", "--execution", execution,
                "--activation", activation))
            {
                JsonElement body = overview.RootElement.GetProperty("answer").GetProperty("overview");
                Assert.Equal(expectVideo ? "Failed" : "Succeeded",
                    body.GetProperty("terminal").GetProperty("outcome").GetString());
                if (!expectVideo) return;
                JsonElement publication = body.GetProperty("configuredPublication");
                Assert.Equal("Verified", publication.GetProperty("standing").GetString());
                Assert.Equal(cohort.SharedPublicationRoot, publication.GetProperty("destination").GetString());
                JsonElement binding = publication.GetProperty("commands").GetProperty("binding");
                Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                Assert.Equal(activation, binding.GetProperty("activationId").GetString());
            }

            using (JsonDocument rows = Read(runner, read, "rows", "--execution", execution, "--activation",
                activation, "--max-items", "4096", "--max-bytes", "8388608"))
            {
                JsonElement answer = rows.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                JsonElement job = Assert.Single(answer.GetProperty("jobs").EnumerateArray());
                JsonElement progress = job.GetProperty("progress");
                Assert.Equal("Completed", progress.GetProperty("standing").GetString());
                string artifactId = progress.GetProperty("output").GetProperty("artifactId").GetString();
                JsonElement artifact = Assert.Single(answer.GetProperty("index").EnumerateArray()
                    .Where(entry => entry.GetProperty("role").GetString() == "VideoOutput")).GetProperty("artifact");
                Assert.Equal(artifactId, artifact.GetProperty("artifactId").GetString());
                Assert.Equal(job.GetProperty("job").GetProperty("jobId").GetString(),
                    artifact.GetProperty("jobId").GetString());
                string relative = artifact.GetProperty("relativePath").GetString();
                Assert.False(Path.IsPathRooted(relative));
                Assert.DoesNotContain("..", relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                string folder = execution.ToLowerInvariant();
                string original = Path.Combine(cohort.SharedDataRoot, folder, relative);
                string copy = Path.Combine(cohort.SharedPublicationRoot, folder, relative);
                string digest = artifact.GetProperty("content").GetProperty("sha256").GetString();
                Assert.Equal(digest, Digest(original));
                Assert.Equal(digest, Digest(copy));
            }
        }

        private static JsonDocument Read(StockRunnerCase runner, Dictionary<string, string> environment,
            string mode, params string[] arguments)
        {
            CommandRun run = runner.Command(environment,
                new[] { "--mega-review", mode, "--format", "json" }.Concat(arguments).ToArray());
            Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
            Assert.Equal(0, run.Launch.ExitCode);
            return JsonDocument.Parse(run.Output);
        }

        private static string Digest(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
