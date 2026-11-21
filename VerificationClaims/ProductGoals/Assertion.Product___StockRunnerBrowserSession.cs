//◆ Scope: Verifies stock-runner browser work, foreground release, exact host exit and public readiness.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class StockRunnerBrowserSessionProductTest
    {
        private const string CoursePage = "StockRunnerBrowserSession";
        private const string CourseGroup = "Session";
        private const string Void = "/__VOID__/";
        private const string PassedRow = "Passed: ";
        private const string SlimException = "__EXCEPTION__:";
        private const string NotStarted = "Mega runtime did not start: ";

        [Fact]
        public void StockRunnerScript_ChangesTheActivePageViewport_ToTheAuditedSizes()
        {
            string[] sizes = { "1920x3000", "2000x4000", "1920x1080", "2500x2500", "1366x768" };
            var fixture = new StockRunnerCase();
            string path = fixture.NewFile("viewport.html");
            File.WriteAllText(path, "<!doctype html><meta charset='utf-8'><output id='viewport'></output>"
                + "<script>function reportSize(){document.getElementById('viewport').textContent="
                + "window.innerWidth+'x'+window.innerHeight;} addEventListener('resize',reportSize);reportSize();</script>",
                new UTF8Encoding(false));
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "viewport-attempt", "viewport-invocation",
                    "viewport-run", "audited-page-viewport"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", new Uri(path).AbsoluteUri),
            };
            for (int at = 0; at < sizes.Length; at++)
            {
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage,
                    (2 + at * 2).ToString(CultureInfo.InvariantCulture), CourseGroup, "ConfigureViewport", "\t" + sizes[at]));
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage,
                    (3 + at * 2).ToString(CultureInfo.InvariantCulture), CourseGroup, "WaitCondition",
                    "#viewport\tVerification\ttext_equals\t" + sizes[at]));
            }
            steps.Add(StockRunnerCase.Step("call", "EndExecution"));
            steps.Add(StockRunnerCase.Step("call", "Dispose"));

            SlimRun run = fixture.Run(steps.ToArray());
            Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.Equal(steps.Count, run.Answers.Length);
            for (int at = 2; at < run.Answers.Length - 2; at++)
                Assert.StartsWith(PassedRow, run.Answers[at]);
            Assert.Equal("Released: Succeeded", run.Answers[run.Answers.Length - 2]);
            Assert.Equal(Void, run.Answers[run.Answers.Length - 1]);
        }

        //◆ Scope:        Visible refusal before a session supplies a predicate result.
        [Fact]
        public void StockRunnerScript_ThrowsForAnAttributeCheckBeforeSession_AndReleasesTheFailedExecution()
        {
            var fixture = new StockRunnerCase();
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "attribute-attempt", "attribute-invocation",
                    "attribute-run", "attribute-test"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "VerifyProperty", "#greeting\ttextContent\tEquals\tHello Mega"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.Equal(5, run.Answers.Length);
            Assert.Contains("Unestablished", Thrown(run.Answers[2]));
            Assert.Equal("Released: Failed", run.Answers[3]);
            Assert.Equal(Void, run.Answers[4]);
        }

        //◆ Scope:        Packed rows report continuing mismatches and refuse later calls after a stopping mismatch.
        [Fact]
        public void StockRunnerScript_ReportsContinuingNegatives_AndRefusesRowsAfterTheStoppingFailure()
        {
            var fixture = new StockRunnerCase();
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "stop-attempt", "stop-invocation",
                    "stop-run", "stop-test"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", fixture.Page),
            };
            for (int row = 2; row <= 6; row++)
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage,
                    row.ToString(CultureInfo.InvariantCulture), CourseGroup, "VerifyProperty",
                    "#greeting\ttextContent\tEquals\tNot the page text"));
            steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "7", CourseGroup,
                "ObserveValue", "#greeting\ttextContent"));
            steps.Add(StockRunnerCase.Step("call", "EndExecution"));
            steps.Add(StockRunnerCase.Step("call", "Dispose"));

            SlimRun run = fixture.Run(steps.ToArray());
            Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.Equal(11, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[2]);
            for (int at = 3; at <= 6; at++) Assert.Contains("FailedContinue", Thrown(run.Answers[at]));
            Assert.Contains("FailedStop", Thrown(run.Answers[7]));
            Assert.Contains("an earlier row stopped the script; nothing was sent", Thrown(run.Answers[8]));
            Assert.Equal("Released: Failed", run.Answers[9]);
            Assert.Equal(Void, run.Answers[10]);
        }

        //◆ Scope:        Normal foreground release, exact observed host exit and public review for the located binding.
        [Fact]
        public void StockRunnerScript_DrivesAnOwnedChromeSessionToASucceededEnd_ThenReleasesAndPublishes()
        {
            AssertOwnedChromeSessionRelease(explicitEndSession: true);
        }

        [Fact]
        public void StockRunnerScript_RetiresAnAttachedChromeSessionWithoutAnAuthoredEndSession_AndPublishesCompleteDiagnostics()
        {
            AssertOwnedChromeSessionRelease(explicitEndSession: false);
        }

        private static void AssertOwnedChromeSessionRelease(bool explicitEndSession)
        {
            const string observedConsoleMessage = "mega-retirement-diagnostics-observed";
            var runnerCase = StockRunnerCase.OwnStage();
            if (!explicitEndSession)
                File.AppendAllText(new Uri(runnerCase.Page).LocalPath,
                    "<script>console.log('" + observedConsoleMessage + "');</script>", new UTF8Encoding(false));
            var policy = new List<string>(StockRunnerCase.EvidenceSettings);
            policy.Insert(policy.Count - 1, "obligation=BrowserDiagnostics,Required,run");
            File.WriteAllText(runnerCase.SettingsFile, string.Join("\n", policy) + "\n", new UTF8Encoding(false));
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "sb-attempt-1", "sb-invocation-1",
                    "sb-runner-1", "sb-script-1"),
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Pin the host while the course is active under a short wait.
                //◇   Because:    Running must be observed on its live handle rather than inferred from setup.
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "200"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "VerifyProperty", "#field\tvalue\t"),
            };
            if (explicitEndSession)
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "4", CourseGroup, "EndSession", ""));
            steps.Add(StockRunnerCase.Step("call", "EndExecution"));
            steps.Add(StockRunnerCase.Step("call", "Dispose"));
            steps.Add(StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "20000"));
            SlimRun run = runnerCase.Run(steps.ToArray());

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(explicitEndSession ? 8 : 7, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.Equal(PassedRow, run.Answers[4]);
            if (explicitEndSession) Assert.Equal(PassedRow, run.Answers[5]);
            Assert.Equal("Released: Succeeded", run.Answers[run.Answers.Length - 2]);
            Assert.Equal(Void, run.Answers[run.Answers.Length - 1]);

            List<HostExit> hostExits = ReadHostExits(run);
            Assert.Equal(2, hostExits.Count);
            Assert.Equal("running", hostExits[0].Standing);
            Assert.NotNull(hostExits[0].Pid);
            Assert.NotNull(hostExits[0].Created);
            //◆ BoundInference:
            //◆   From:       Exit 0 on the same previously live PID and creation-time pin.
            //◆   Warrants:   This exact host exited after release. Another host or runner exit is no substitute.
            Assert.Equal("exited", hostExits[1].Standing);
            Assert.Equal("0", hostExits[1].ExitCode);
            Assert.Equal(hostExits[0].Pid, hostExits[1].Pid);
            Assert.Equal(hostExits[0].Created, hostExits[1].Created);

            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            CommandRun locate = runnerCase.Command(environment, "--mega-review", "locate", "--run", "sb-runner-1",
                "--test", "sb-script-1", "--attempt", "sb-attempt-1", "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            string executionId = null, activationId = null;
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
            {
                JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                Assert.Equal(1, items.GetArrayLength());
                foreach (JsonElement item in items.EnumerateArray())
                {
                    JsonElement binding = item.GetProperty("binding");
                    executionId = binding.GetProperty("executionId").GetString();
                    activationId = binding.GetProperty("activationId").GetString();
                }
            }
            Assert.False(string.IsNullOrEmpty(executionId));
            Assert.False(string.IsNullOrEmpty(activationId));

            //◇ CiteReliedOnFact:
            //◇   Source:     The shipping final-wait and review grammar.
            //◇   Fact:       Exit 0 over one --execution EXECUTION ACTIVATION pair binds accepted source and verified
            //◇               local review. Review uses separate flags.
            string report = runnerCase.NewFile("final-wait-report.txt");
            CommandRun finalWait = runnerCase.Command(environment, "--mega-final-wait", "--report-file", report,
                "--execution", executionId, activationId,
                "--timeout-seconds", "20", "--poll-ms", "500");
            Assert.True(finalWait.Launch.NormalCompletion && finalWait.Launch.SingleProcess, finalWait.Describe());
            Assert.Equal(0, finalWait.Launch.ExitCode);
            Assert.True(File.Exists(report), "the final-wait report was never written");

            //◆ Scope:
            //◆   Covers:     Verified publication and readiness for this exact binding and profile.
            //◆   Excludes:   A required MP4 or still under a policy with no such obligations.
            CommandRun overview = runnerCase.Command(environment, "--mega-review", "overview", "--execution",
                executionId, "--activation", activationId, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            string commands;
            string evidence;
            JsonElement diagnostics;
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal("Published", answer.GetProperty("readiness").GetProperty("kind").GetString());
                JsonElement overviewBody = answer.GetProperty("overview");
                diagnostics = CompletenessItem(overviewBody.GetProperty("completeness"), "BrowserDiagnostics").Clone();
                Assert.Equal("Succeeded", overviewBody.GetProperty("terminal").GetProperty("outcome").GetString());
                JsonElement local = overviewBody.GetProperty("localPublication");
                Assert.NotEqual(JsonValueKind.Null, local.ValueKind);
                Assert.Equal("Verified", local.GetProperty("standing").GetString());
                JsonElement localBinding = local.GetProperty("commands").GetProperty("binding");
                Assert.Equal(executionId, localBinding.GetProperty("executionId").GetString());
                Assert.Equal(activationId, localBinding.GetProperty("activationId").GetString());

                JsonElement configured;
                if (overviewBody.TryGetProperty("configuredPublication", out configured) && configured.ValueKind != JsonValueKind.Null)
                    Assert.Equal("Verified", configured.GetProperty("standing").GetString());
                JsonElement source = overviewBody.GetProperty("source");
                commands = source.GetProperty("commands").GetRawText();
                evidence = source.GetProperty("evidence").GetRawText();
            }

            var settledRows = new List<int>();
            bool observedConsole = false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string after = null;
            do
            {
                var arguments = new List<string> { "--mega-review", "rows", "--execution", executionId,
                    "--activation", activationId, "--format", "json", "--max-items", "50", "--max-bytes", "1048576" };
                if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                CommandRun rows = runnerCase.Command(environment, arguments.ToArray());
                Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
                Assert.Equal(0, rows.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(rows.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    JsonElement source = answer.GetProperty("source");
                    Assert.Equal(commands, source.GetProperty("commands").GetRawText());
                    Assert.Equal(evidence, source.GetProperty("evidence").GetRawText());
                    Assert.Equal("None", answer.GetProperty("fault").GetString());
                    Assert.Equal("0", answer.GetProperty("unknownExcluded").GetString());
                    after = answer.GetProperty("after").GetString();
                    string status = answer.GetProperty("status").GetString();
                    Assert.True(status == "Found" || (status == "Partial" && after != null), rows.Describe());
                    if (after != null)
                        Assert.True(after.Length > 0 && seen.Add(after) && seen.Count < 10, rows.Describe());
                    foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
                    {
                        JsonElement diagnosticsRow = entry.GetProperty("diagnostics");
                        if (!explicitEndSession && diagnosticsRow.ValueKind != JsonValueKind.Null)
                        {
                            JsonElement messages = diagnosticsRow.GetProperty("diagnostics");
                            if (messages.ValueKind == JsonValueKind.Array)
                            {
                                foreach (JsonElement message in messages.EnumerateArray())
                                    observedConsole |= message.GetProperty("kind").GetString() == "console.log"
                                        && message.GetProperty("message").GetString() == observedConsoleMessage;
                            }
                        }
                        if (!entry.TryGetProperty("command", out JsonElement command)
                            || command.ValueKind == JsonValueKind.Null) continue;
                        JsonElement result = command.GetProperty("result");
                        if (result.ValueKind == JsonValueKind.Null) continue;
                        Assert.Equal("Succeeded", result.GetProperty("kind").GetString());
                        settledRows.Add(command.GetProperty("admission").GetProperty("meaning")
                            .GetProperty("row").GetInt32());
                    }
                }
            } while (after != null);
            Assert.Equal(explicitEndSession ? new[] { 1, 2, 3, 4 } : new[] { 1, 2, 3 }, settledRows);
            if (!explicitEndSession)
                Assert.True(observedConsole, "The real browser console observation never reached the unassigned timeline.");
            Assert.Equal("Required", diagnostics.GetProperty("requirement").GetString());
            string expected = (settledRows.Count + 1).ToString(CultureInfo.InvariantCulture);
            Assert.Equal(expected, diagnostics.GetProperty("expected").GetString());
            Assert.Equal(expected, diagnostics.GetProperty("present").GetString());
            Assert.Equal("Complete", diagnostics.GetProperty("standing").GetString());
            Assert.Equal(JsonValueKind.Null, diagnostics.GetProperty("missing").ValueKind);
            runnerCase.RemovePrivateStage();
        }


        //◆ Scope:
        //◆   Covers:     Two stock fixture lifecycles with one exact test name. End and retire the first before the
        //◆               second. Locate both distinct bindings by Test alone with Run and Attempt absent.
        //◆   Excludes:   Concurrent activation of two fixtures or deriving invocation identity from the shared label.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Reuse the instance name for the second make and keep one literal testName.
        //◇   Because:    The two invocation labels must bind to distinct executions while remaining
        //◇               findable by the same external reference.
        [Fact]
        public void StockRunnerScript_TwoInvocationsSharingOneTestName_BindDistinctExecutionsBothLocatedByThatLabel()
        {
            const string TestName = "sb-repeated-label-1";
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "", "repeated-label-invocation-1",
                    "", TestName),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "", "repeated-label-invocation-2",
                    "", TestName),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(8, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Assert.StartsWith("Mega ", run.Answers[1]);
            Assert.StartsWith("Mega ", run.Answers[5]);
            string firstExecutionId = run.Answers[1].Substring("Mega ".Length);
            string secondExecutionId = run.Answers[5].Substring("Mega ".Length);
            Assert.NotEqual(firstExecutionId, secondExecutionId, StringComparer.OrdinalIgnoreCase);
            Assert.StartsWith("Released: ", run.Answers[2]);
            Assert.StartsWith("Released: ", run.Answers[6]);

            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            CommandRun locate = runnerCase.Command(environment, "--mega-review", "locate", "--test", TestName,
                "--max-items", "10", "--max-bytes", "1048576", "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            var locatedExecutionIds = new List<string>();
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
            {
                JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                Assert.Equal(2, items.GetArrayLength());
                foreach (JsonElement item in items.EnumerateArray())
                {
                    JsonElement binding = item.GetProperty("binding");
                    locatedExecutionIds.Add(binding.GetProperty("executionId").GetString());
                    JsonElement references = item.GetProperty("activation").GetProperty("externalReferences");
                    Assert.Equal(TestName, references.GetProperty("test").GetString());
                    Assert.Equal(JsonValueKind.Null, references.GetProperty("run").ValueKind);
                    Assert.Equal(JsonValueKind.Null, references.GetProperty("attempt").ValueKind);
                }
            }
            Assert.Contains(firstExecutionId, locatedExecutionIds, StringComparer.OrdinalIgnoreCase);
            Assert.Contains(secondExecutionId, locatedExecutionIds, StringComparer.OrdinalIgnoreCase);
        }

        //◆ Scope:
        //◆   Covers:     The absent sibling image produces the primary StartOwnedRuntime refusal, no host or browser is
        //◆               observed, and the failed attempt is absent from public lookup.
        //◆   Excludes:   A genuine Owed answer. The endpoint's failed Start already
        //◆               closes/retires; a later idempotent Retire can leave the same observable outcome.
        [Fact]
        public void StockRunnerScript_FailedBegin_PreservesThePrimaryStartRefusalWithNoHostLaunchedAndNothingLocated()
        {
            const string TestName = "sb-negative-start-1";
            StockRunnerCase runnerCase = StockRunnerCase.WithoutHostPackage();
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            SlimRun run = runnerCase.Run(environment,
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "", "missing-host-invocation",
                    "", TestName),
                StockRunnerCase.Step("observe"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(2, run.Answers.Length);
            Assert.Equal(NotStarted + "Failed", Thrown(run.Answers[1]));
            SlimObservation observed = Assert.Single(run.Observations);
            Assert.DoesNotContain(observed.Members,
                m => string.Equals(m.Image, runnerCase.RuntimeImage, StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(observed.Members,
                m => string.Equals(m.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase));

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Run the build output's review executable over the absent-host case's exact data root.
            //◇   Because:    WithoutHostPackage stages no review executable of its own.
            CommandRun locate = RunReviewTool(environment, "--mega-review", "locate", "--test", TestName,
                "--max-items", "10", "--max-bytes", "1048576", "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
                Assert.Equal(0, document.RootElement.GetProperty("answer").GetProperty("items").GetArrayLength());
        }

        //◆ Scope:
        //◆   Covers:     An actually absent private-stage witness, its public provider code and failed release.
        //◆   Excludes:   A browser or driver that started and ended before the process observation.
        [Fact]
        public void StockRunnerScript_MissingDriverWitnessReportsItsActualCause_WithoutObservedBrowserOrDriver()
        {
            StockRunnerCase runnerCase = StockRunnerCase.OwnStage();
            string hostFolder = Path.GetDirectoryName(runnerCase.RuntimeImage);
            string asset = Path.Combine(hostFolder, "MegaAssets", "DriverStartupWitness.js");
            string original = Path.Combine(Path.GetDirectoryName(ShippingRuntimeCommand.ExecutablePath),
                "MegaAssets", "DriverStartupWitness.js");
            Assert.NotEqual(Path.GetFullPath(original), Path.GetFullPath(asset));
            byte[] originalBytes = File.ReadAllBytes(original);
            Assert.True(File.Exists(asset), "the owned stage never held the real startup witness");
            File.Delete(asset);
            Assert.False(File.Exists(asset));
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            SlimRun run = runnerCase.Run(environment,
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "missing-witness-attempt", "missing-witness-invocation",
                    "missing-witness-run", "missing-witness-test"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", "data:text/html,<title>witness</title>"),
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));
            Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.Equal(5, run.Answers.Length);
            Assert.StartsWith("FailedStop:", Thrown(run.Answers[2]));
            Assert.Equal("Released: Failed", run.Answers[3]);
            Assert.Equal(Void, run.Answers[4]);
            SlimObservation observed = Assert.Single(run.Observations);
            string driver = Path.Combine(hostFolder, ".playwright", "node", "win32_x64", "node.exe");
            Assert.DoesNotContain(observed.Members,
                member => string.Equals(member.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(observed.Members,
                member => string.Equals(member.Image, driver, StringComparison.OrdinalIgnoreCase));

            CommandRun locate = runnerCase.Command(environment, "--mega-review", "locate", "--test",
                "missing-witness-test", "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            string execution, activation;
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
            {
                JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                Assert.Equal(1, items.GetArrayLength());
                JsonElement binding = items[0].GetProperty("binding");
                execution = binding.GetProperty("executionId").GetString();
                activation = binding.GetProperty("activationId").GetString();
            }
            CommandRun rows = runnerCase.Command(environment, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--format", "json", "--max-items", "100", "--max-bytes", "1048576");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            var codes = new List<string>();
            using (JsonDocument document = JsonDocument.Parse(rows.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                string status = answer.GetProperty("status").GetString();
                Assert.Equal("None", answer.GetProperty("fault").GetString());
                Assert.True(status == "Found" || status == "Partial"
                    && !string.IsNullOrEmpty(answer.GetProperty("after").GetString()));
                foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
                {
                    JsonElement command = entry.GetProperty("command");
                    if (command.ValueKind == JsonValueKind.Null) continue;
                    JsonElement observations = command.GetProperty("observations");
                    if (observations.ValueKind != JsonValueKind.Null)
                        codes.Add(observations.GetProperty("providerCode").GetString());
                }
            }
            Assert.Contains("witness-asset-absent", codes);
            Assert.Equal<byte>(originalBytes, File.ReadAllBytes(original));
            runnerCase.RemovePrivateStage();
        }

        private static CommandRun RunReviewTool(IDictionary<string, string> environment, params string[] arguments)
        {
            string root = Path.GetTempPath().TrimEnd('\\');
            string stdout = Path.Combine(root, "review-tool-" + System.Guid.NewGuid().ToString("N") + ".out");
            string stderr = Path.Combine(root, "review-tool-" + System.Guid.NewGuid().ToString("N") + ".err");
            var line = new StringBuilder("\"" + ShippingRuntimeCommand.ExecutablePath + "\"");
            foreach (string argument in arguments) line.Append(" \"").Append(argument).Append('"');
            JobLaunchResult result = JobLaunch.RunWithEnvironment(line.ToString(), root, environment, stdout, stderr, 60000);
            return new CommandRun(result, File.ReadAllText(stdout), File.ReadAllText(stderr));
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Pinned FitSharp exception rendering.
        //◇   Fact:       The ArgumentException message precedes the stack. Other answers are not classified as its
        //◇               throw.
        private static string Thrown(string answer)
        {
            const string Marker = "System.ArgumentException: ";
            int at = answer.StartsWith(SlimException, StringComparison.Ordinal) ? answer.IndexOf(Marker, StringComparison.Ordinal) : -1;
            if (at < 0) return null;
            string text = answer.Substring(at + Marker.Length);
            int end = text.IndexOf("\r\n", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end);
        }

        private static JsonElement CompletenessItem(JsonElement completeness, string source)
        {
            foreach (JsonElement item in completeness.GetProperty("items").EnumerateArray())
                if (item.GetProperty("source").GetString() == source) return item;
            Assert.True(false, "no completeness item named " + source + ": " + completeness);
            return default(JsonElement);
        }

        private sealed class HostExit
        {
            internal string Pid;
            internal string Created;
            internal string Standing;
            internal string ExitCode;
        }

        private static List<HostExit> ReadHostExits(SlimRun run)
        {
            var found = new List<HostExit>();
            foreach (string line in run.Report)
            {
                if (!line.StartsWith("host-exit ", StringComparison.Ordinal)) continue;
                string[] parts = line.Split(' ');
                Assert.Equal(7, parts.Length);
                found.Add(new HostExit
                {
                    Pid = ChildText.Decode(parts[1]),
                    Created = ChildText.Decode(parts[2]),
                    Standing = ChildText.Decode(parts[4]),
                    ExitCode = ChildText.Decode(parts[5]),
                });
            }
            return found;
        }
    }
}
