//◆ Scope: Checks stock-runner isolation and healthy peer progress during another runner's loss or late cleanup.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One shared-root campaign needs no distributed execution orchestrator.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class ConcurrentRunnerIsolationProductTest
    {
        //◆ Scope:        One operator kick settling and publishing five exact orphaned executions under the shared
        //◆               root.
        [Fact]
        public void ConcurrentStockRunners_ReachFiveOwnIsolatedExecutionsPublishedByUniformOperatorRecovery_WhenOneDataRootIsShared()
        {
            const int count = 5;
            var cohort = new ConcurrentRunnerIsolationCase(count, true);
            string marker = cohort.Runner(0).NewFile("allow-cohort-host-loss.txt");
            string nonce = Guid.NewGuid().ToString("N");
            var reports = new ConcurrentDictionary<int, string>();
            Task<ConcurrentRun[]> running = Task.Run(() => cohort.RunAll(count, index =>
                HostLossSteps(cohort.Runner(index), index, true, marker, nonce),
                (index, path) => reports[index] = path));
            ConcurrentRun[] results;
            try
            {
                WaitForBrowsers(reports, count);
                File.WriteAllText(marker, nonce);
            }
            finally { results = running.GetAwaiter().GetResult(); }

            var executions = new HashSet<string>(StringComparer.Ordinal);
            var hosts = new HashSet<(int, long)>();
            var activations = new string[count];
            foreach (ConcurrentRun result in results)
            {
                string activation = AssertHostLossRun(cohort, result, true, executions, hosts);
                activations[result.Index] = activation;
                using (JsonDocument before = Overview(cohort, result.Index, result.Run.Answers[2], activation))
                {
                    JsonElement view = before.RootElement.GetProperty("answer").GetProperty("overview");
                    Assert.Equal(JsonValueKind.Null, view.GetProperty("terminal").ValueKind);
                    Assert.Equal(JsonValueKind.Null, view.GetProperty("configuredPublication").ValueKind);
                }
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Name one exact execution in the kick.
            //◇   Because:    The bounded sweep has to reach four other orphaned executions itself.
            WatchedRecovery recovery = cohort.Recover(0, results[0].Run.Answers[2], activations[0]);
            Assert.True(recovery.Launch.LauncherConsoleAttached && recovery.Launch.NormalCompletion,
                recovery.Describe());
            Assert.Equal(RecoveryWatch.Settled, recovery.Launch.ExitCode);
            Assert.Equal(0, recovery.RecoveryExitCode);
            foreach (ConcurrentRun result in results)
            {
                string execution = result.Run.Answers[2];
                string activation = activations[result.Index];
                using (JsonDocument after = Overview(cohort, result.Index, execution, activation))
                {
                    JsonElement view = after.RootElement.GetProperty("answer").GetProperty("overview");
                    Assert.Equal("Interrupted", view.GetProperty("terminal").GetProperty("outcome").GetString());
                    JsonElement publication = view.GetProperty("configuredPublication");
                    Assert.Equal("Verified", publication.GetProperty("standing").GetString());
                    Assert.Equal(cohort.SharedPublicationRoot, publication.GetProperty("destination").GetString());
                    JsonElement binding = publication.GetProperty("commands").GetProperty("binding");
                    Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                    Assert.Equal(activation, binding.GetProperty("activationId").GetString());
                }
            }
        }

        //◆ Scope:        Four healthy peers and a later stock runner completing on the shared root after one native
        //◆               host loss.
        [Fact]
        public void ConcurrentStockRunners_KeepSurvivingPeersAndTheNextTestHealthy_WhenOnePeerLosesItsOwnHost()
        {
            const int concurrent = 5;
            var cohort = new ConcurrentRunnerIsolationCase(concurrent + 1);
            string kill = cohort.Runner(0).NewFile("allow-host-loss.txt");
            string resume = cohort.Runner(0).NewFile("allow-peer-progress.txt");
            string nonce = Guid.NewGuid().ToString("N");
            var reports = new ConcurrentDictionary<int, string>();
            Task<ConcurrentRun[]> running = Task.Run(() => cohort.RunAll(concurrent, index =>
                HostLossSteps(cohort.Runner(index), index, index == 0, index == 0 ? kill : resume, nonce),
                (index, path) => reports[index] = path));

            ConcurrentRun[] results;
            try
            {
                WaitForBrowsers(reports, concurrent);
                File.WriteAllText(kill, nonce);
                Assert.True(SpinWait.SpinUntil(() => ReportContains(reports[0], "killed ", "killed none "),
                    TimeSpan.FromSeconds(20)), "The designated private host's kill was not witnessed.");
                File.WriteAllText(resume, nonce);
            }
            finally { results = running.GetAwaiter().GetResult(); }

            var executions = new HashSet<string>(StringComparer.Ordinal);
            var hosts = new HashSet<(int, long)>();
            foreach (ConcurrentRun result in results)
                AssertHostLossRun(cohort, result, result.Index == 0, executions, hosts);
            AssertHostLossRun(cohort, cohort.RunLater(concurrent, HostLossSteps(cohort.Runner(concurrent),
                concurrent, false)), false, executions, hosts);
        }

        //◆ Scope:        A passing peer releases and a failed peer publishes its required video on shared roots
        //◆               while a third runner is held inside its own native profile removal.
        [Fact]
        public void ConcurrentStockRunners_ReleaseAndPublishWhileAnotherRunnersBrowserCleanupIsHeld()
        {
            ProvePeerRelease(holdProfile: false);
            ProvePeerRelease(holdProfile: true);
        }

        private static void ProvePeerRelease(bool holdProfile)
        {
            var cohort = new ConcurrentRunnerIsolationCase(4, true);
            StockRunnerCase original = cohort.Runner(0);
            var settings = new List<string>(StockRunnerCase.EvidenceSettings);
            settings.Insert(settings.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            File.WriteAllLines(cohort.Runner(2).SettingsFile, settings);

            string originalEnd = original.NewFile("allow-original-end.txt");
            string peersEnd = original.NewFile("allow-peer-end.txt");
            string nonce = Guid.NewGuid().ToString("N");
            var reports = new ConcurrentDictionary<int, string>();
            Task<ConcurrentRun[]> running = Task.Run(() => cohort.RunAll(3, index =>
                PeerReleaseSteps(cohort.Runner(index), index, index == 0 ? originalEnd : peersEnd, nonce),
                (index, report) => reports[index] = report));
            ConcurrentRun[] runs;
            string failedExecution;
            string profile;
            try
            {
                WaitForBrowsers(reports, 3);
                string temp = original.CompleteEnvironment()["TEMP"];
                profile = Assert.Single(Directory.GetDirectories(temp, "mega-profile-*"));
                string sentinel = Path.Combine(profile, "owned-peer-release-sentinel");
                File.WriteAllText(sentinel, "This test owns the native removal hold.");
                using (FileOpenOplock hold = holdProfile ? FileOpenOplock.Open(sentinel) : null)
                {
                    File.WriteAllText(originalEnd, nonce);
                    if (hold != null)
                        Assert.True(hold.WaitBreak(TimeSpan.FromSeconds(30)), "Retirement did not reach the held profile.");
                    File.WriteAllText(peersEnd, nonce);
                    Assert.True(SpinWait.SpinUntil(() => Enumerable.Range(1, 2).All(index =>
                        StockRunnerProgress.Read(reports[index]).ClockLabels.Contains("peer-ended")),
                        TimeSpan.FromSeconds(30)), "A peer did not return from End while the original profile was held.");
                    failedExecution = AssertPublishedPeerVideo(cohort);
                    if (hold != null)
                    {
                        Assert.DoesNotContain("peer-ended", StockRunnerProgress.Read(reports[0]).ClockLabels);
                        Assert.True(SpinWait.SpinUntil(() =>
                            StockRunnerProgress.Read(reports[0]).ClockLabels.Contains("peer-ended"),
                            TimeSpan.FromSeconds(65)), "The held runner did not return from its bounded End.");
                    }
                }
            }
            finally
            {
                try
                {
                    if (!File.Exists(originalEnd)) File.WriteAllText(originalEnd, nonce);
                    if (!File.Exists(peersEnd)) File.WriteAllText(peersEnd, nonce);
                }
                finally { runs = running.GetAwaiter().GetResult(); }
            }

            foreach (ConcurrentRun result in runs)
            {
                Assert.Null(result.Failure);
                Assert.True(result.Run.Launch.NormalCompletion && result.Run.Drained && result.Run.RunnerExit == "0",
                    result.Describe());
                Assert.StartsWith("Passed:", result.Run.Answers[3]);
            }
            Assert.Equal(3, runs.Select(result => result.Run.Answers[2]).Distinct(StringComparer.Ordinal).Count());
            Assert.StartsWith("Passed:", runs[1].Run.Answers[4]);
            Assert.Equal("Released: Succeeded", runs[1].Run.Answers[5]);
            Assert.StartsWith("__EXCEPTION__:", runs[2].Run.Answers[4]);
            Assert.Contains("System.ArgumentException: FailedContinue:", runs[2].Run.Answers[4]);
            Assert.Equal("Released: Failed", runs[2].Run.Answers[5]);
            Assert.Equal(failedExecution, runs[2].Run.Answers[2]);
            if (holdProfile)
                Assert.Contains("Mega end did not release: Expired: Succeeded:", runs[0].Run.Answers[4]);
            else
                Assert.Equal("Released: Succeeded", runs[0].Run.Answers[4]);
            Assert.False(Directory.Exists(profile), "The original runner did not remove its own profile after the hold.");
        }

        private static string[] PeerReleaseSteps(StockRunnerCase runner, int index, string endMarker, string nonce)
        {
            string label = "peer-release-" + index.ToString(CultureInfo.InvariantCulture);
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", label + "-attempt", "", label + "-invocation",
                    label + "-run", label + "-test", "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", label, "1", "PeerRelease", "EstablishSession", runner.Page),
                StockRunnerCase.Step("observe-clock", "browser-ready")
            };
            if (index != 0)
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", label, "2", "PeerRelease",
                    "VerifyProperty", index == 2 ? "#greeting\ttext\tGoodbye Mega" : "#greeting\ttext\tHello Mega"));
            steps.Add(StockRunnerCase.Step("await-marker", endMarker, nonce, "60000"));
            steps.Add(StockRunnerCase.Step("call", "EndExecution"));
            steps.Add(StockRunnerCase.Step("observe-clock", "peer-ended"));
            steps.Add(StockRunnerCase.Step("call", "Dispose"));
            return steps.ToArray();
        }

        private static string AssertPublishedPeerVideo(ConcurrentRunnerIsolationCase cohort)
        {
            const int reader = 3;
            const string label = "peer-release-2";
            string execution, activation;
            using (JsonDocument located = Read(cohort, reader, "locate", "--run", label + "-run",
                "--test", label + "-test", "--attempt", label + "-attempt"))
            {
                JsonElement binding = Assert.Single(located.RootElement.GetProperty("answer").GetProperty("items")
                    .EnumerateArray()).GetProperty("binding");
                execution = binding.GetProperty("executionId").GetString();
                activation = binding.GetProperty("activationId").GetString();
            }
            string report = cohort.Runner(reader).NewFile("peer-release-final-wait.txt");
            CommandRun wait = cohort.Read(reader, "--mega-final-wait", "--report-file", report,
                "--execution", execution, activation, "--timeout-seconds", "25");
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
            Assert.Equal(0, wait.Launch.ExitCode);
            Assert.Equal(new[] { "exit: Ready (0)", "selected: 1", "  0: Published" }, File.ReadAllLines(report));
            using (JsonDocument rows = Read(cohort, reader, "rows", "--execution", execution,
                "--activation", activation, "--max-items", "4096", "--max-bytes", "8388608"))
            {
                JsonElement answer = rows.RootElement.GetProperty("answer");
                JsonElement job = Assert.Single(answer.GetProperty("jobs").EnumerateArray()).GetProperty("progress");
                Assert.Equal("Completed", job.GetProperty("standing").GetString());
                JsonElement output = Assert.Single(answer.GetProperty("index").EnumerateArray()
                    .Where(entry => entry.GetProperty("role").GetString() == "VideoOutput")).GetProperty("artifact");
                Assert.Equal(job.GetProperty("output").GetProperty("artifactId").GetString(),
                    output.GetProperty("artifactId").GetString());
            }
            return execution;
        }

        private static string Label(int index) { return "peer-loss-" + index.ToString(CultureInfo.InvariantCulture); }

        private static string[] HostLossSteps(StockRunnerCase runner, int index, bool loseHost, string marker = null,
            string nonce = null)
        {
            string label = Label(index);
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", label + "-attempt", "", label + "-invocation",
                    label + "-run", label + "-test", "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", label, "1", "PeerLoss", "EstablishSession", runner.Page)
            };
            if (marker != null)
            {
                steps.Add(StockRunnerCase.Step("observe-clock", "browser-ready"));
                steps.Add(StockRunnerCase.Step("await-marker", marker, nonce, "85000"));
            }
            if (loseHost) steps.Add(StockRunnerCase.Step("kill-host", runner.RuntimeImage));
            else
            {
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", label, "2", "PeerLoss", "VerifyProperty",
                    "#greeting\ttext\tHello Mega"));
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", label, "3", "PeerLoss", "EndSession", ""));
                steps.Add(StockRunnerCase.Step("call", "EndExecution"));
                steps.Add(StockRunnerCase.Step("call", "Dispose"));
            }
            return steps.ToArray();
        }

        private static void WaitForBrowsers(ConcurrentDictionary<int, string> reports, int expected)
        {
            string marker = "driver-clock " + ChildText.Encode("browser-ready") + " ";
            Assert.True(SpinWait.SpinUntil(() => reports.Count == expected && reports.Values.All(path =>
                ReportContains(path, marker)), TimeSpan.FromSeconds(60)), "Every started runner must reach browser setup.");
        }

        private static bool ReportContains(string path, string prefix, string excluded = null)
        {
            if (!File.Exists(path)) return false;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                        if (line.StartsWith(prefix, StringComparison.Ordinal) &&
                            (excluded == null || !line.StartsWith(excluded, StringComparison.Ordinal))) return true;
                    return false;
                }
            }
            catch (IOException) { return false; }
        }

        private static string AssertHostLossRun(ConcurrentRunnerIsolationCase cohort, ConcurrentRun result, bool lost,
            HashSet<string> executions, HashSet<(int, long)> hosts)
        {
            Assert.Null(result.Failure);
            SlimRun run = result.Run;
            Assert.True(run.Launch.NormalCompletion && run.Drained && run.RunnerExit == "0", result.Describe());
            Assert.Equal(lost ? 4 : 8, run.Answers.Length);
            Assert.StartsWith("Passed: ", run.Answers[3]);
            string execution = run.Answers[2];
            Assert.True(executions.Add(execution), result.Describe());

            string label = Label(result.Index);
            string activation;
            using (JsonDocument document = Read(cohort, result.Index, "locate", "--run", label + "-run",
                "--test", label + "-test", "--attempt", label + "-attempt"))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.True(answer.GetProperty("traversalComplete").GetBoolean());
                JsonElement item = Assert.Single(answer.GetProperty("items").EnumerateArray());
                JsonElement binding = item.GetProperty("binding");
                Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                activation = binding.GetProperty("activationId").GetString();
                JsonElement activated = item.GetProperty("activation");
                JsonElement runner = activated.GetProperty("runner");
                Assert.Equal(run.RunnerPid, runner.GetProperty("pid").GetInt32());
                Assert.Equal(run.RunnerCreatedTicks, runner.GetProperty("startTime").GetDateTimeOffset().UtcTicks);
                JsonElement host = activated.GetProperty("host");
                int pid = host.GetProperty("pid").GetInt32();
                long birth = host.GetProperty("startTime").GetDateTimeOffset().UtcTicks;
                Assert.True(pid > 0 && birth > 0 && hosts.Add((pid, birth)), result.Describe());
                if (lost)
                {
                    Assert.NotNull(run.Killed);
                    Assert.Null(run.Killed.Refusal);
                    Assert.Equal(9, run.Killed.ExitCode);
                    Assert.Equal(pid, run.Killed.Pid);
                    Assert.Equal(birth, run.Killed.CreatedTicks);
                    return activation;
                }
            }

            Assert.Null(run.Killed);
            Assert.StartsWith("Passed: ", run.Answers[4]);
            Assert.StartsWith("Passed: ", run.Answers[5]);
            Assert.Contains(run.Answers[6], new[] { "Released: Succeeded", "Released: outcome unknown" });
            using (JsonDocument document = Overview(cohort, result.Index, execution, activation))
                Assert.Equal("Succeeded", document.RootElement.GetProperty("answer").GetProperty("overview")
                    .GetProperty("terminal").GetProperty("outcome").GetString());
            return activation;
        }

        private static JsonDocument Overview(ConcurrentRunnerIsolationCase cohort, int index, string execution,
            string activation)
        {
            return Read(cohort, index, "overview", "--execution", execution, "--activation", activation);
        }

        private static JsonDocument Read(ConcurrentRunnerIsolationCase cohort, int index, string view,
            params string[] arguments)
        {
            StockRunnerCase runner = cohort.Runner(index);
            Dictionary<string, string> environment = runner.CompleteEnvironment();
            environment["MEGA_DATA_ROOT"] = cohort.SharedDataRoot;
            if (cohort.SharedPublicationRoot != null)
                environment["MEGA_PUBLICATION_ROOT"] = cohort.SharedPublicationRoot;
            CommandRun run = runner.Command(environment,
                new[] { "--mega-review", view, "--format", "json" }.Concat(arguments).ToArray());
            Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
            Assert.Equal(0, run.Launch.ExitCode);
            return JsonDocument.Parse(run.Output);
        }

    }
}
