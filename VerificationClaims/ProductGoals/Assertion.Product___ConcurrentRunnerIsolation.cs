//◆ Scope: Checks runner isolation, progress after host or runner loss, and publication of orphaned runs.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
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
            //◆ Invariant:    RunAll fills every script's answer index before starting a runner that publishes a report.
            var sessionAnswers = new int[count];
            Task<ConcurrentRun[]> running = Task.Run(() => cohort.RunAll(count, index =>
                PeerLossSteps(cohort.Runner(index), index, true, out sessionAnswers[index], marker, nonce),
                (index, path) => reports[index] = path));
            ConcurrentRun[] results;
            try
            {
                WaitForBrowsers(reports, count, sessionAnswers);
                File.WriteAllText(marker, nonce);
            }
            finally { results = running.GetAwaiter().GetResult(); }

            var executions = new HashSet<string>(StringComparer.Ordinal);
            var hosts = new HashSet<(int, long)>();
            var activations = new string[count];
            foreach (ConcurrentRun result in results)
            {
                string activation = AssertPeerRun(cohort, result, true, executions, hosts);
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
        { CheckConcurrentLoss(null); }

        //◆ Scope:        The target runner dies with Chromium attached while a peer has a live session. The peer and
        //◆               a fresh stock runner both complete ordinary work in the same data root.
        [Fact]
        public void ConcurrentStockRunners_KeepThePeerAndTheNextTestHealthy_WhenOneRunnerDiesWithChromeAttached()
        {
            using (var navigation = new HeldLoopbackNavigation("<html><body>held runner-loss navigation</body></html>"))
                CheckConcurrentLoss(navigation);
        }

        private static void CheckConcurrentLoss(HeldLoopbackNavigation navigation)
        {
            bool loseRunner = navigation != null;
            int concurrent = loseRunner ? 2 : 5;
            var cohort = new ConcurrentRunnerIsolationCase(concurrent + 1);
            string kill = cohort.Runner(0).NewFile("allow-host-loss.txt");
            string resume = cohort.Runner(0).NewFile("allow-peer-progress.txt");
            string nonce = Guid.NewGuid().ToString("N");
            var reports = new ConcurrentDictionary<int, string>();
            var sessionAnswers = new int[concurrent];
            Task<ConcurrentRun[]> running = Task.Run(() => cohort.RunAll(concurrent, index =>
                PeerLossSteps(cohort.Runner(index), index, index == 0, out sessionAnswers[index], index == 0 ? kill : resume, nonce,
                    loseRunner ? navigation.StartLocation : null),
                (index, path) => reports[index] = path));

            ConcurrentRun[] results;
            try
            {
                WaitForBrowsers(reports, concurrent, sessionAnswers);
                if (loseRunner)
                {
                    Assert.True(navigation.AwaitNavigationRequest(TimeSpan.FromSeconds(20)),
                        "the authored navigation never reached the held local responder");
                    Assert.Equal("/" + navigation.NavigationNonce, navigation.RequestTarget);
                    Assert.Null(navigation.AnswerAttemptedUtc);
                }
                File.WriteAllText(kill, nonce);
                Assert.True(SpinWait.SpinUntil(() => ReportContains(reports[0], "killed ", "killed none "),
                    TimeSpan.FromSeconds(20)), "The designated process kill was not witnessed.");
                File.WriteAllText(resume, nonce);
            }
            catch
            {
                navigation?.AnswerNavigation();
                throw;
            }
            finally { results = running.GetAwaiter().GetResult(); }
            if (loseRunner)
            {
                Assert.Null(navigation.AnswerAttemptedUtc);
                Assert.Equal(0, navigation.RepeatedNonceRequests);
            }

            var executions = new HashSet<string>(StringComparer.Ordinal);
            var hosts = new HashSet<(int, long)>();
            foreach (ConcurrentRun result in results)
                AssertPeerRun(cohort, result, result.Index == 0, executions, hosts, loseRunner);
            AssertPeerRun(cohort, cohort.RunLater(concurrent, PeerLossSteps(cohort.Runner(concurrent),
                concurrent, false, out _)), false, executions, hosts);
        }

        private static string Label(int index) { return "peer-loss-" + index.ToString(CultureInfo.InvariantCulture); }

        private static string[] PeerLossSteps(StockRunnerCase runner, int index, bool lose, out int sessionAnswerIndex, string marker = null,
            string nonce = null, string heldLocation = null)
        {
            bool loseRunner = heldLocation != null;
            string label = Label(index);
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", label + "-attempt", label + "-invocation",
                    label + "-run", label + "-test"),
                StockRunnerCase.Step("call", "ExecutionIdentity")
            };
            //◆ Invariant:    Each prefix step returns one answer; the readiness gate follows this authored index.
            sessionAnswerIndex = steps.Count;
            steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", label, "1", "PeerLoss", "EstablishSession", runner.Page));
            if (lose && loseRunner)
            {
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", label, "2", "PeerLoss",
                    "SetOperationTimeout", "\t90000"));
            }
            if (marker != null)
            {
                steps.Add(StockRunnerCase.Step("observe-clock", "session-start-returned"));
                if (lose && loseRunner)
                    steps.Add(StockRunnerCase.Step("send-call", "ExecuteAuthoredRow", label, "3", "PeerLoss",
                        "Navigate", heldLocation));
                steps.Add(StockRunnerCase.Step("await-marker", marker, nonce, "85000"));
            }
            if (lose)
            {
                if (loseRunner)
                {
                    steps.Add(StockRunnerCase.Step("observe"));
                    steps.Add(StockRunnerCase.Step("kill-runner"));
                    steps.Add(StockRunnerCase.Step("await-host-exit", runner.RuntimeImage, "10000"));
                    steps.Add(StockRunnerCase.Step("observe-member-exits", PinnedBrowserImage.Image));
                }
                else steps.Add(StockRunnerCase.Step("kill-host", runner.RuntimeImage));
            }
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

        private static void WaitForBrowsers(ConcurrentDictionary<int, string> reports, int expected, int[] sessionAnswers)
        {
            Assert.True(SpinWait.SpinUntil(() => reports.Count == expected && reports.All(report =>
                BrowserReady(report.Value, sessionAnswers[report.Key], report.Key)), TimeSpan.FromSeconds(60)), "All participating runners need an established browser.");
        }

        private static bool BrowserReady(string path, int sessionAnswerIndex, int runner)
        {
            if (!File.Exists(path)) return false;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream))
                    return ConcurrentRunnerIsolationCase.HasEstablishedBrowser(reader.ReadToEnd(), sessionAnswerIndex,
                        "runner " + runner.ToString(CultureInfo.InvariantCulture) + " report " + path);
            }
            catch (IOException) { return false; }
            catch (FormatException) { return false; }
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

        private static string AssertPeerRun(ConcurrentRunnerIsolationCase cohort, ConcurrentRun result, bool lost,
            HashSet<string> executions, HashSet<(int, long)> hosts, bool loseRunner = false)
        {
            Assert.Null(result.Failure);
            SlimRun run = result.Run;
            Assert.True(run.Launch.NormalCompletion && run.Drained, result.Describe());
            Assert.Equal(lost && loseRunner ? "9" : "0", run.RunnerExit);
            Assert.Equal(lost ? (loseRunner ? 5 : 4) : 8, run.Answers.Length);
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
                    Assert.Equal(loseRunner ? run.RunnerPid : pid, run.Killed.Pid);
                    Assert.Equal(loseRunner ? run.RunnerCreatedTicks : birth, run.Killed.CreatedTicks);
                    if (loseRunner)
                    {
                        Assert.Contains(Assert.Single(run.Observations).Members, member => member.CreatedTicks > 0
                            && string.Equals(PinnedBrowserImage.Image, member.Image, StringComparison.OrdinalIgnoreCase));
                        Assert.Equal("Passed: ", run.Answers[4]);
                        string pinnedHost = "host-exit " + ChildText.Encode(pid.ToString(CultureInfo.InvariantCulture))
                            + " " + ChildText.Encode(birth.ToString(CultureInfo.InvariantCulture)) + " ";
                        Assert.Contains(run.Report, row => row.StartsWith(pinnedHost, StringComparison.Ordinal)
                            && ChildText.Decode(row.Split(' ')[4]) == "exited");
                        int hostExitAt = Array.FindIndex(run.Report, row =>
                            row.StartsWith(pinnedHost, StringComparison.Ordinal));
                        foreach (SlimMember member in run.Observations[0].Members)
                        {
                            if (!string.Equals(PinnedBrowserImage.Image, member.Image,
                                StringComparison.OrdinalIgnoreCase)) continue;
                            string prefix = "observed-member-exit " + member.Pid.ToString(CultureInfo.InvariantCulture)
                                + " " + member.CreatedTicks.ToString(CultureInfo.InvariantCulture) + " ";
                            string observation = Assert.Single(run.Report.Skip(hostExitAt + 1)
                                .Where(row => row.StartsWith(prefix, StringComparison.Ordinal)));
                            Assert.Contains(observation.Substring(prefix.Length), new[] { "absent", "reused", "signalled" });
                        }
                        using (JsonDocument overview = Overview(cohort, result.Index, execution, activation))
                            Assert.Equal("Interrupted", overview.RootElement.GetProperty("answer").GetProperty("overview")
                                .GetProperty("terminal").GetProperty("outcome").GetString());
                        AssertInterruptedNavigation(cohort, result.Index, execution, activation);
                    }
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

        private static void AssertInterruptedNavigation(ConcurrentRunnerIsolationCase cohort, int index,
            string execution, string activation)
        {
            var commands = new List<JsonElement>();
            var cursors = new HashSet<string>(StringComparer.Ordinal);
            (string Commands, string Evidence, bool Final)? source = null;
            string after = null;
            do
            {
                var args = new List<string> { "--execution", execution, "--activation", activation,
                    "--max-items", "500", "--max-bytes", "1048576" };
                if (after != null) { args.Add("--after"); args.Add(after); }
                using (JsonDocument rows = Read(cohort, index, "rows", args.ToArray()))
                {
                    JsonElement body = rows.RootElement.GetProperty("answer");
                    JsonElement boundSource = body.GetProperty("source");
                    JsonElement boundCommands = boundSource.GetProperty("commands");
                    JsonElement binding = boundCommands.GetProperty("binding");
                    Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                    Assert.Equal(activation, binding.GetProperty("activationId").GetString());
                    var pageSource = (boundCommands.GetRawText(), boundSource.GetProperty("evidence").GetRawText(),
                        boundSource.GetProperty("final").GetBoolean());
                    if (source.HasValue) Assert.Equal(source.Value, pageSource);
                    else source = pageSource;

                    Assert.Equal("None", body.GetProperty("fault").GetString());
                    JsonElement timeline = body.GetProperty("timeline");
                    if (timeline.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement row in timeline.EnumerateArray())
                        {
                            JsonElement command = row.GetProperty("command");
                            if (command.ValueKind != JsonValueKind.Null
                                && command.GetProperty("admission").GetProperty("meaning")
                                    .GetProperty("originalCommand").GetString() == "Navigate")
                                commands.Add(command.Clone());
                        }
                    after = body.GetProperty("after").GetString();
                    string status = body.GetProperty("status").GetString();
                    if (after == null) Assert.Equal("Found", status);
                    else
                    {
                        Assert.Contains(status, new[] { "Found", "Partial" });
                        Assert.True(after.Length > 0 && cursors.Add(after) && cursors.Count < 8,
                            "the bound rows cursor must progress to completion");
                    }
                }
            } while (after != null);

            Assert.Single(commands.Select(command => command.GetProperty("admission")
                .GetProperty("reference").GetProperty("admissionId").GetString()).Distinct());
            Assert.Single(commands.Where(command => command.GetProperty("stage").GetString() == "Issued"));
            Assert.DoesNotContain(commands, command => command.GetProperty("stage").GetString() == "Completed");
            JsonElement uncertain = Assert.Single(commands.Where(command => command.GetProperty("stage").GetString() == "Uncertain"));
            Assert.Equal("DeliveryUnconfirmed", uncertain.GetProperty("uncertainty").GetString());
            JsonElement observations = uncertain.GetProperty("observations");
            Assert.False(observations.GetProperty("effectObserved").GetBoolean());
            Assert.False(observations.GetProperty("completionObserved").GetBoolean());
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
