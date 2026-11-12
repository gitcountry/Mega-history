//◆ Scope: Verifies stock-runner browser work, foreground release, exact host exit and public readiness.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One stock runner and local page avoid a custom runner implementation.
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
            string read = StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#viewport", "textContent");
            var steps = new List<string>
            {
                StockRunnerCase.Step("make", "chromenogui", "audited-page-viewport"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", new Uri(path).AbsoluteUri),
                read,
            };
            for (int at = 0; at < sizes.Length; at++)
            {
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage,
                    (2 + at * 2).ToString(CultureInfo.InvariantCulture), CourseGroup, "ConfigureViewport", "\t" + sizes[at]));
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage,
                    (3 + at * 2).ToString(CultureInfo.InvariantCulture), CourseGroup, "WaitCondition",
                    "#viewport\tVerification\ttext_equals/v1\t" + sizes[at]));
                steps.Add(read);
            }
            steps.Add(StockRunnerCase.Step("call", "EndExecution"));
            steps.Add(StockRunnerCase.Step("call", "Dispose"));

            SlimRun run = fixture.Run(steps.ToArray());
            Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.Equal(steps.Count, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[1]);
            Assert.Matches("^[1-9][0-9]*x[1-9][0-9]*$", run.Answers[2]);
            Assert.NotEqual(sizes[0], run.Answers[2]);
            for (int at = 0; at < sizes.Length; at++)
            {
                int answer = 3 + at * 3;
                Assert.StartsWith(PassedRow, run.Answers[answer]);
                Assert.StartsWith(PassedRow, run.Answers[answer + 1]);
                Assert.Equal(sizes[at], run.Answers[answer + 2]);
            }
            Assert.Equal("Released: Succeeded", run.Answers[run.Answers.Length - 2]);
            Assert.Equal(Void, run.Answers[run.Answers.Length - 1]);
        }

        //◆ Scope:        Visible refusal before a session supplies a predicate result.
        [Fact]
        public void StockRunnerScript_ThrowsForAnAttributeCheckBeforeSession_AndReleasesTheFailedExecution()
        {
            var fixture = new StockRunnerCase();
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make", "chromenogui", "attribute-verification-before-session"),
                StockRunnerCase.Step("call", "HVerifyElementAttributeEquals", "#greeting", "textContent", "Hello Mega"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.Equal(4, run.Answers.Length);
            Assert.StartsWith(SlimException, run.Answers[1], StringComparison.Ordinal);
            Assert.Contains("Unestablished", run.Answers[1]);
            Assert.Equal("Released: Failed", run.Answers[2]);
            Assert.Equal(Void, run.Answers[3]);
        }

        //◆ Scope:        A settled continuing predicate returns false while a stopping negative throws.
        [Fact]
        public void StockRunnerScript_ReturnsContinuingNegatives_AndThrowsOnTheFailureThatStopsTheScript()
        {
            var fixture = new StockRunnerCase();
            string mismatch = StockRunnerCase.Step("call", "HVerifyElementAttributeEquals", "#greeting", "textContent", "Not the page text");
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make", "chromenogui", "attribute-verification-stop"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup, "EstablishSession", fixture.Page),
                mismatch, mismatch, mismatch, mismatch, mismatch,
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#greeting", "textContent"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.Equal(10, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[1]);
            for (int at = 2; at <= 5; at++) Assert.Equal("false", run.Answers[at], ignoreCase: true);
            Assert.StartsWith(SlimException, run.Answers[6], StringComparison.Ordinal);
            Assert.Contains("FailedStop", run.Answers[6]);
            Assert.Contains("an earlier row stopped the script; nothing was sent", run.Answers[7]);
            Assert.Equal("Released: Failed", run.Answers[8]);
            Assert.Equal(Void, run.Answers[9]);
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
                StockRunnerCase.Step("call", "BeginExecution", "sb-attempt-1", "", "sb-invocation-1",
                    "sb-runner-1", "sb-script-1", "", "", ""),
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
            Assert.Contains(run.Answers[run.Answers.Length - 2], new[] { "Released: Succeeded", "Released: outcome unknown" });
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
        }


        //◆ Scope:
        //◆   Covers:     The stock binder calls four PFBN reads on the same fixture and real local browser. Subsequent
        //◆               healthy rows, release and exact host exit follow. The reads distinguish attribute, raw text,
        //◆               empty native value and child-element count.
        //◆   Excludes:   A stock rendering of a null unset attribute or compatibility with the external company front
        //◆               end.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use independent fixed page values and four sequential calls.
        //◇   Because:    Reusing the first command's observation would repeat the first value instead of returning the
        //◇               other three meanings.
        [Fact]
        public void StockRunnerScript_ReadsNamedValuesThroughThePfbnMember_ThenKeepsTheScriptHealthyToRelease()
        {
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "pf-attempt-1", "", "pf-invocation-1",
                    "pf-runner-1", "pf-script-1", "", "", ""),
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "200"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#greeting", "id"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#greeting", "textContent"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#field", "value"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#greeting",
                    "childElementCount"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup, "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "20000"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(11, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal("greeting", run.Answers[3]);
            Assert.Equal("Hello Mega", run.Answers[4]);
            Assert.Equal("", run.Answers[5]);
            Assert.Equal("0", run.Answers[6]);
            Assert.Equal(PassedRow, run.Answers[7]);
            Assert.Equal(PassedRow, run.Answers[8]);
            Assert.Contains(run.Answers[9], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[10]);

            List<HostExit> hostExits = ReadHostExits(run);
            Assert.Equal(2, hostExits.Count);
            Assert.Equal("running", hostExits[0].Standing);
            Assert.NotNull(hostExits[0].Pid);
            Assert.NotNull(hostExits[0].Created);
            Assert.Equal("exited", hostExits[1].Standing);
            Assert.Equal("0", hostExits[1].ExitCode);
            Assert.Equal(hostExits[0].Pid, hostExits[1].Pid);
            Assert.Equal(hostExits[0].Created, hostExits[1].Created);
        }

        //◆ Scope:
        //◆   Covers:     All six PFBN verifications through stock binding and a real page. The continuing mismatch
        //◆               elects its own trigger, formed job and completed qualified MP4 under an owned required-video
        //◆               policy.
        //◆   Excludes:   An after-return framework comparison, a terminal verdict claim for this test, or 20-minute
        //◆               profile and cost proof.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use independent page literals and positively observe refresh readiness before mismatch.
        //◇   Because:    The negated checks and mismatch must reach the intended browser values. Required footage needs
        //◇               an actual completed job, nonempty frames and readable output.
        [Fact]
        public void StockRunnerScript_VerifiesExpectedValuesThroughThePfbnMembers_AndSettlesOneRealMismatch()
        {
            var runnerCase = StockRunnerCase.OwnStage();
            string policy = RequiredFailureVideoSettings(runnerCase);
            Assert.Equal(runnerCase.SettingsFile, policy);
            Assert.Contains("obligation=FailureVideo,Required,ContinuedFailure", File.ReadAllText(policy));
            string page = runnerCase.NewFile("pfbn-verification.html");
            File.WriteAllText(page, "<!doctype html><h1 id='greeting'>Hello Mega</h1>"
                + "<button id='refresh' onclick=\"document.querySelector('#status').hidden=false\">Refresh</button>"
                + "<p id='status' hidden onanimationend=\"this.dataset.state='ready'; this.textContent='Ready'\">"
                + "Refreshing</p><style>#status:not([hidden]){background:royalblue;color:white;"
                + "animation:progress 700ms linear}@keyframes progress{from{width:5%}to{width:90%}}</style>",
                new UTF8Encoding(false));
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "pv-attempt-1", "", "pv-invocation-1",
                    "pv-runner-1", "pv-script-1", "", "", ""),
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "200"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", new Uri(page).AbsoluteUri),
                StockRunnerCase.Step("call", "HVerifyElementAttributeEquals", "#greeting", "textContent",
                    "Hello Mega"),
                StockRunnerCase.Step("call", "HVerifyElementAttributeEqualsIgnoreCase", "#greeting",
                    "textContent", "hello mega"),
                StockRunnerCase.Step("call", "HVerifyElementAttributeContains", "#greeting", "textContent",
                    "Mega"),
                StockRunnerCase.Step("call", "HVerifyElementAttributeStartsWith", "#greeting", "id", "greet"),
                StockRunnerCase.Step("call", "HVerifyElementAttributeNotEquals", "#greeting", "textContent",
                    "Goodbye Mega"),
                StockRunnerCase.Step("call", "HVerifyElementAttributeNotContains", "#greeting", "textContent",
                    "Goodbye"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "ActivateTarget", "#refresh"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "RequireVisibleWithin", "#status[data-state=ready]\t10000"),
                StockRunnerCase.Step("call", "HVerifyElementAttributeEquals", "#greeting", "textContent",
                    "Not the text on this page"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "4", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "5", CourseGroup, "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "20000"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(16, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Assert.Equal(PassedRow, run.Answers[2]);
            for (int at = 3; at <= 8; at++) Assert.Equal("true", run.Answers[at], ignoreCase: true);
            Assert.Equal(PassedRow, run.Answers[9]);
            Assert.Equal(PassedRow, run.Answers[10]);
            Assert.Equal("false", run.Answers[11], ignoreCase: true);
            Assert.Equal(PassedRow, run.Answers[12]);
            Assert.Equal(PassedRow, run.Answers[13]);
            Assert.StartsWith("Released: ", run.Answers[14]);
            Assert.Equal(Void, run.Answers[15]);

            List<HostExit> hostExits = ReadHostExits(run);
            Assert.Equal(2, hostExits.Count);
            Assert.Equal("running", hostExits[0].Standing);
            Assert.NotNull(hostExits[0].Pid);
            Assert.NotNull(hostExits[0].Created);
            Assert.Equal("exited", hostExits[1].Standing);
            Assert.Equal("0", hostExits[1].ExitCode);
            Assert.Equal(hostExits[0].Pid, hostExits[1].Pid);
            Assert.Equal(hostExits[0].Created, hostExits[1].Created);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Match the public trigger to the exact failed PFBN command.
            //◇   Because:    A framework comparison after a successful read would not create this Mega failure fact.
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            CommandRun locate = runnerCase.Command(environment, "--mega-review", "locate", "--run", "pv-runner-1",
                "--test", "pv-script-1", "--attempt", "pv-attempt-1", "--format", "json");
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
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use the bounded shipping final wait.
            //◇   Because:    A fixed pause cannot establish accepted source and verified readiness.
            string report = runnerCase.NewFile("verification-final-wait-report.txt");
            CommandRun finalWait = runnerCase.Command(environment, "--mega-final-wait", "--report-file", report,
                "--execution", executionId, activationId, "--timeout-seconds", "120", "--poll-ms", "500");
            Assert.True(finalWait.Launch.NormalCompletion && finalWait.Launch.SingleProcess,
                finalWait.Describe());
            Assert.Equal(0, finalWait.Launch.ExitCode);
            Assert.True(File.Exists(report), "the final-wait report was never written");

            CommandRun overview = runnerCase.Command(environment, "--mega-review", "overview", "--execution",
                executionId, "--activation", activationId, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal("Published", answer.GetProperty("readiness").GetProperty("kind").GetString());
                JsonElement video = CompletenessItem(answer.GetProperty("readiness")
                    .GetProperty("completeness"), "FailureVideo");
                Assert.Equal("ContinuedFailure", video.GetProperty("triggerClass").GetString());
                Assert.Equal("Complete", video.GetProperty("standing").GetString());
            }

            CommandRun rows = runnerCase.Command(environment, "--mega-review", "rows", "--execution", executionId,
                "--activation", activationId, "--format", "json", "--max-items", "200", "--max-bytes", "4194304");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(rows.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal("None", answer.GetProperty("fault").GetString());
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Require the short course's single page to be complete.
                //◇   Because:    A non-null cursor would leave the counted sets partial.
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                JsonElement triggers = answer.GetProperty("triggers");
                Assert.NotEqual(JsonValueKind.Null, triggers.ValueKind);
                string failingAdmissionId = null, failingSequence = null;
                int continued = 0;
                foreach (JsonElement trigger in triggers.EnumerateArray())
                {
                    if (trigger.GetProperty("class").GetString() != "ContinuedFailure") continue;
                    continued++;
                    //◆ Scope:
                    //◆   Covers:     Bind the trigger to the command through public attribution.
                    //◆   Excludes:   A job relationship on the original command row itself.
                    JsonElement command = trigger.GetProperty("command");
                    Assert.NotEqual(JsonValueKind.Null, command.ValueKind);
                    Assert.Equal(executionId, command.GetProperty("executionId").GetString());
                    failingAdmissionId = command.GetProperty("admissionId").GetString();
                    failingSequence = command.GetProperty("sequence").GetString();
                }
                Assert.Equal(1, continued);
                Assert.False(string.IsNullOrEmpty(failingAdmissionId));
                Assert.False(string.IsNullOrEmpty(failingSequence));

                JsonElement jobs = answer.GetProperty("jobs");
                Assert.Equal(1, jobs.GetArrayLength());
                JsonElement entry = jobs[0];
                JsonElement job = entry.GetProperty("job");
                string jobId = job.GetProperty("jobId").GetString();
                JsonElement progress = entry.GetProperty("progress");
                Assert.NotEqual(JsonValueKind.Null, progress.ValueKind);
                Assert.Equal("Completed", progress.GetProperty("standing").GetString());
                JsonElement output = progress.GetProperty("output");
                Assert.NotEqual(JsonValueKind.Null, output.ValueKind);
                Assert.Equal(jobId, output.GetProperty("jobId").GetString());

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Match each source frame to a formed window and the failing command.
                //◇   Because:    An empty or foreign input set cannot establish this mismatch's footage.
                JsonElement jobWindows = job.GetProperty("windowIds");
                Assert.NotEqual(JsonValueKind.Null, jobWindows.ValueKind);
                var ownedWindows = new List<string>();
                foreach (JsonElement windowId in jobWindows.EnumerateArray())
                    ownedWindows.Add(windowId.GetString());
                Assert.NotEmpty(ownedWindows);
                List<JsonElement> inputs = Roles(answer, "VideoInput");
                Assert.True(inputs.Count > 0, "the accepted job named no source frame among the indexed inputs");
                JsonElement refresh = Assert.Single(answer.GetProperty("timeline").EnumerateArray(), timelineEntry =>
                {
                    JsonElement command = timelineEntry.GetProperty("command");
                    return command.ValueKind != JsonValueKind.Null
                        && command.GetProperty("result").ValueKind != JsonValueKind.Null
                        && command.GetProperty("admission").GetProperty("meaning")
                            .GetProperty("originalCommand").GetString() == "ActivateTarget";
                }).GetProperty("command");
                JsonElement refreshStart = refresh.GetProperty("result").GetProperty("observations")
                    .GetProperty("effectStarted");
                string refreshDomain = refreshStart.GetProperty("clockDomain").GetString();
                long refreshTick = long.Parse(refreshStart.GetProperty("receiptTick").GetString(),
                    CultureInfo.InvariantCulture);
                Assert.Contains(inputs, input =>
                {
                    JsonElement observed = input.GetProperty("rawFrame").GetProperty("source");
                    long observedTick = long.Parse(observed.GetProperty("receiptTick").GetString(),
                        CultureInfo.InvariantCulture);
                    return observed.GetProperty("clockDomain").GetString() == refreshDomain && observedTick >= refreshTick;
                });
                foreach (JsonElement input in inputs)
                {
                    Assert.True(Attributed(input.GetProperty("commands"), executionId, failingAdmissionId,
                        failingSequence), "an indexed source frame names no failing command: " + input);
                    JsonElement windowIds = input.GetProperty("windowIds");
                    Assert.NotEqual(JsonValueKind.Null, windowIds.ValueKind);
                    Assert.Equal(1, windowIds.GetArrayLength());
                    Assert.Contains(windowIds[0].GetString(), ownedWindows);
                }

                List<JsonElement> outputs = Roles(answer, "VideoOutput");
                Assert.Single(outputs);
                JsonElement artifact = outputs[0].GetProperty("artifact");
                Assert.NotEqual(JsonValueKind.Null, artifact.ValueKind);
                Assert.Equal(jobId, artifact.GetProperty("jobId").GetString());
                Assert.Equal("mp4-mega-encoder-layout-v1", artifact.GetProperty("qualificationRule").GetString());
                Assert.Equal(output.GetProperty("artifactId").GetString(),
                    artifact.GetProperty("artifactId").GetString());

                //◆ Scope:
                //◆   Covers:     On-disk size and container header from the artifact's own recorded path and binding.
                //◆   Excludes:   Independent decode or playback proof.
                string relativePath = artifact.GetProperty("relativePath").GetString();
                Assert.False(string.IsNullOrEmpty(relativePath));
                Assert.False(Path.IsPathRooted(relativePath), "an artifact path is relative: " + relativePath);
                string produced = Path.Combine(runnerCase.DataRoot, executionId.ToLowerInvariant(),
                    relativePath.Replace('/', '\\'));
                Assert.True(File.Exists(produced), "the recorded artifact names no file: " + produced);
                byte[] bytes = File.ReadAllBytes(produced);
                Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture),
                    artifact.GetProperty("content").GetProperty("length").GetString());
                Assert.True(bytes.Length > 12, "the encoded output is too small to carry a container");
                Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));

                Assert.Empty(Roles(answer, "AdmittedStill"));

                string frames = Path.Combine(runnerCase.DataRoot, executionId.ToLowerInvariant(), "frames");
                Assert.Empty(Directory.Exists(frames)
                    ? Directory.GetFiles(frames, "frame-*.jpg") : new string[0]);
            }
        }

        [Fact]
        public void StockRunnerScript_ClearsASeededFieldThroughThePfbnMember_AndReadsItBackEmpty()
        {
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "ct-attempt-1", "", "ct-invocation-1",
                    "ct-runner-1", "ct-script-1", "", "", ""),
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "200"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "HWidgetElementIdentifiedBySetText", "*field", "", "", "seeded-value"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#field", "value"),
                StockRunnerCase.Step("call", "HWidgetElementIdentifiedByClearText", "*field", "", ""),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#field", "value"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup, "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "20000"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(11, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal(Void, run.Answers[3]);
            Assert.Equal("seeded-value", run.Answers[4]);
            Assert.Equal(Void, run.Answers[5]);
            Assert.Equal("", run.Answers[6]);
            Assert.Equal(PassedRow, run.Answers[7]);
            Assert.Equal(PassedRow, run.Answers[8]);
            Assert.Contains(run.Answers[9], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[10]);

            List<HostExit> hostExits = ReadHostExits(run);
            Assert.Equal(2, hostExits.Count);
            Assert.Equal("running", hostExits[0].Standing);
            Assert.NotNull(hostExits[0].Pid);
            Assert.NotNull(hostExits[0].Created);
            Assert.Equal("exited", hostExits[1].Standing);
            Assert.Equal("0", hostExits[1].ExitCode);
            Assert.Equal(hostExits[0].Pid, hostExits[1].Pid);
            Assert.Equal(hostExits[0].Created, hostExits[1].Created);

            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            CommandRun locate = runnerCase.Command(environment, "--mega-review", "locate", "--test", "ct-script-1",
                "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            string executionId, activationId;
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
            {
                JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                Assert.Equal(1, items.GetArrayLength());
                JsonElement binding = items[0].GetProperty("binding");
                executionId = binding.GetProperty("executionId").GetString();
                activationId = binding.GetProperty("activationId").GetString();
            }
            CommandRun finalWait = runnerCase.Command(environment, "--mega-final-wait", "--report-file",
                runnerCase.NewFile("clear-text-final-wait.txt"), "--execution", executionId, activationId,
                "--timeout-seconds", "30", "--poll-ms", "500");
            Assert.True(finalWait.Launch.NormalCompletion && finalWait.Launch.SingleProcess, finalWait.Describe());
            Assert.Equal(0, finalWait.Launch.ExitCode);

            CommandRun overview = runnerCase.Command(environment, "--mega-review", "overview", "--execution",
                executionId, "--activation", activationId, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            string commands, evidence;
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                JsonElement body = answer.GetProperty("overview");
                Assert.Equal("Succeeded", body.GetProperty("terminal").GetProperty("outcome").GetString());
                JsonElement source = body.GetProperty("source");
                commands = source.GetProperty("commands").GetRawText();
                evidence = source.GetProperty("evidence").GetRawText();
            }

            bool seedFound = false, clearFound = false;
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
                        if (!entry.TryGetProperty("command", out JsonElement command)
                            || command.ValueKind == JsonValueKind.Null) continue;
                        if (command.GetProperty("result").ValueKind == JsonValueKind.Null) continue;
                        string originalCommand = command.GetProperty("admission").GetProperty("meaning")
                            .GetProperty("originalCommand").GetString();
                        if (originalCommand == "HWidgetElementIdentifiedBySetText")
                        {
                            Assert.False(seedFound, "duplicate settled seed row");
                            AssertOriginalRow(command, "HWidgetElementIdentifiedBySetText", "*field", "", "", "seeded-value");
                            seedFound = true;
                        }
                        else if (originalCommand == "HWidgetElementIdentifiedByClearText")
                        {
                            Assert.False(clearFound, "duplicate settled clear row");
                            AssertOriginalRow(command, "HWidgetElementIdentifiedByClearText", "*field", "", "");
                            clearFound = true;
                        }
                    }
                }
            } while (after != null);
            Assert.True(seedFound, "the public record names no HWidgetElementIdentifiedBySetText row");
            Assert.True(clearFound, "the public record names no HWidgetElementIdentifiedByClearText row");
        }

        private static void AssertOriginalRow(JsonElement command, params string[] originalFields)
        {
            var fields = new List<string>();
            foreach (JsonElement cell in command.GetProperty("admission").GetProperty("meaning")
                .GetProperty("originalFields").EnumerateArray()) fields.Add(cell.GetString());
            Assert.Equal(originalFields, fields.ToArray());
            Assert.Equal("Succeeded", command.GetProperty("result").GetProperty("kind").GetString());
        }

        //◆ Scope:
        //◆   Covers:     Two serial stock constructions with one exact testName. End and retire the first before the
        //◆               second. Locate both distinct bindings by Test alone with Run and Attempt absent.
        //◆   Excludes:   Concurrent activation of two fixtures or deriving invocation identity from the shared label.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Reuse the instance name for the second make and keep one literal testName.
        //◇   Because:    Separate invocations must derive distinct bindings under ordinary stock rebind while remaining
        //◇               findable by the same external reference.
        [Fact]
        public void StockRunnerScript_TwoConstructionsSharingOneTestName_BindDistinctExecutionsBothLocatedByThatLabel()
        {
            const string TestName = "sb-repeated-label-1";
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make", "chromenogui", TestName),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("make", "chromenogui", TestName),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(8, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            string firstExecutionId = run.Answers[1];
            string secondExecutionId = run.Answers[5];
            Assert.False(string.IsNullOrEmpty(firstExecutionId));
            Assert.False(string.IsNullOrEmpty(secondExecutionId));
            Assert.NotEqual(firstExecutionId, secondExecutionId, StringComparer.OrdinalIgnoreCase);
            Assert.True(run.Answers[2].StartsWith("Released: ", StringComparison.Ordinal), run.Answers[2]);
            Assert.True(run.Answers[6].StartsWith("Released: ", StringComparison.Ordinal), run.Answers[6]);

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
        //◆   Covers:     Unsupported browser and empty test-name refusal with no runtime or browser child observed.
        //◆   Excludes:   Direct observation of private root-acquisition order.
        [Fact]
        public void StockRunnerScript_RefusesConstructionBeforeAnyNativeStart_ForAnUnsupportedBrowserAndAnEmptyTestName()
        {
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make", "chrome", "sb-negative-browser-1"),
                StockRunnerCase.Step("make-as", "mega2", "chromenogui", ""),
                StockRunnerCase.Step("observe"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(2, run.Answers.Length);
            Assert.Equal("Mega construction refused: only chromenogui is supported, not chrome", Thrown(run.Answers[0]));
            Assert.Equal("Mega construction refused: testName is empty.", Thrown(run.Answers[1]));
            SlimObservation observed = Assert.Single(run.Observations);
            Assert.DoesNotContain(observed.Members,
                m => string.Equals(m.Image, runnerCase.RuntimeImage, StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(observed.Members,
                m => string.Equals(m.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase));
        }

        //◆ Scope:
        //◆   Covers:     The absent sibling image produces the primary StartOwnedRuntime refusal, no host or browser is
        //◆               observed, and the failed attempt is absent from public lookup.
        //◆   Excludes:   Constructor-specific Retire or a genuine Owed answer. The endpoint's failed Start already
        //◆               closes/retires; a later idempotent Retire can leave the same observable outcome.
        [Fact]
        public void StockRunnerScript_FailedConstructionAfterANativeStart_PreservesThePrimaryStartRefusalWithNoHostLaunchedAndNothingLocated()
        {
            const string TestName = "sb-negative-start-1";
            StockRunnerCase runnerCase = StockRunnerCase.WithoutHostPackage();
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            SlimRun run = runnerCase.Run(environment,
                StockRunnerCase.Step("make", "chromenogui", TestName),
                StockRunnerCase.Step("observe"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(1, run.Answers.Length);
            Assert.Equal(NotStarted + "Failed", Thrown(run.Answers[0]));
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Declare Required FailureVideo for ContinuedFailure in this owned stage.
        //◇   Because:    The verification mismatch is continuation-permitted and would not match BlockingFailure.
        private static string RequiredFailureVideoSettings(StockRunnerCase runnerCase)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            string path = runnerCase.SettingsFile;
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        private static JsonElement CompletenessItem(JsonElement completeness, string source)
        {
            foreach (JsonElement item in completeness.GetProperty("items").EnumerateArray())
                if (item.GetProperty("source").GetString() == source) return item;
            Assert.True(false, "no completeness item named " + source + ": " + completeness);
            return default(JsonElement);
        }

        private static bool Attributed(JsonElement commands, string executionId, string admissionId,
            string sequence)
        {
            if (commands.ValueKind != JsonValueKind.Array) return false;
            foreach (JsonElement command in commands.EnumerateArray())
            {
                if (command.ValueKind != JsonValueKind.Object) continue;
                if (command.GetProperty("executionId").GetString() == executionId
                    && command.GetProperty("admissionId").GetString() == admissionId
                    && command.GetProperty("sequence").GetString() == sequence) return true;
            }
            return false;
        }

        private static List<JsonElement> Roles(JsonElement answer, string role)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in answer.GetProperty("index").EnumerateArray())
                if (entry.GetProperty("role").GetString() == role) found.Add(entry);
            return found;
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
