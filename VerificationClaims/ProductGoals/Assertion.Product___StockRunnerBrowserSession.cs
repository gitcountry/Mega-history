//◆ Verifies stock-runner browser work, foreground release, exact host exit and public readiness.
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
        //◆ A successful EstablishSession/VerifyProperty/EndSession carries no detail text (Message is null
        //◆  on an established, non-degraded, non-Unobservable outcome), so its status-plus-message wire answer is
        //◆  exactly "Passed: ".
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

        //◆ A verification before any session has no observed predicate to return to Slim.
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

        //◆ A settled negative may return false while the script continues. The stopping negative must throw.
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

        //◆ Normal release must end the same observed host and publish the located execution's own review.
        [Fact]
        public void StockRunnerScript_DrivesAnOwnedChromeSessionToASucceededEnd_ThenReleasesAndPublishes()
        {
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "sb-attempt-1", "", "sb-invocation-1",
                    "sb-runner-1", "sb-script-1", "", "", ""),
                //◆ Pinned while the course is still active: a short bound so "running" is the actual
                //◆  observed standing, not an accidental race against the host's own shutdown.
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "200"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "VerifyProperty", "#field\tvalue\t"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "4", CourseGroup, "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                //◆ Bounded wait for the same host's own real OS exit after release; this is the explicit
                //◆  successful-path observation this case closes.
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "20000"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(8, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            //◆ Each authored row (EstablishSession, two independent property checks over this case's own
            //◆  fixed local page, EndSession) actually passed; a failed or refused row would have latched the
            //◆  fixture and never reached EndExecution.
            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.Equal(PassedRow, run.Answers[4]);
            Assert.Equal(PassedRow, run.Answers[5]);
            Assert.Contains(run.Answers[6], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[7]);

            List<HostExit> hostExits = ReadHostExits(run);
            Assert.Equal(2, hostExits.Count);
            Assert.Equal("running", hostExits[0].Standing);
            Assert.NotNull(hostExits[0].Pid);
            Assert.NotNull(hostExits[0].Created);
            //◆ The same pinned identity (pid and creation time), observed exited with code 0 after the
            //◆  normal release — never a different host and never inferred from the runner's own clean exit.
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

            //◆ The real public final-wait, proving accepted source and verified local final review
            //◆  (COMMAND-LINE.md exit 0) over this exact binding, not a GIGA-style external claim.
            //◆ Final wait selects one execution as a single "--execution EXECUTION ACTIVATION" pair and accepts
            //◆  no "--activation" flag of its own (COMMAND-LINE.md, Final wait); the Review views below are the
            //◆  grammar that takes the two separate flags.
            string report = runnerCase.NewFile("final-wait-report.txt");
            CommandRun finalWait = runnerCase.Command(environment, "--mega-final-wait", "--report-file", report,
                "--execution", executionId, activationId,
                "--timeout-seconds", "20", "--poll-ms", "500");
            Assert.True(finalWait.Launch.NormalCompletion && finalWait.Launch.SingleProcess, finalWait.Describe());
            Assert.Equal(0, finalWait.Launch.ExitCode);
            Assert.True(File.Exists(report), "the final-wait report was never written");

            //◆ No FailureVideo/VerificationStills obligation is declared for this case's settings, so a
            //◆  completed publication never claims an MP4 here; readiness alone names the selected profile's
            //◆  actual expected output as ready, and Verified binds this exact execution/activation, not just a path.
            CommandRun overview = runnerCase.Command(environment, "--mega-review", "overview", "--execution",
                executionId, "--activation", activationId, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            string commands;
            string evidence;
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal("Published", answer.GetProperty("readiness").GetProperty("kind").GetString());
                JsonElement overviewBody = answer.GetProperty("overview");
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
                        JsonElement result = command.GetProperty("result");
                        if (result.ValueKind == JsonValueKind.Null) continue;
                        Assert.Equal("Succeeded", result.GetProperty("kind").GetString());
                        settledRows.Add(command.GetProperty("admission").GetProperty("meaning")
                            .GetProperty("row").GetInt32());
                    }
                }
            } while (after != null);
            Assert.Equal(new[] { 1, 2, 3, 4 }, settledRows);
        }


        //◆ The PFBN read member is reached the way a company script reaches it: the stock runner's own binder
        //◆ calls it by name on this same fixture object, inside one real session over this case's own local page,
        //◆ and its return value is what the runner receives. An authored verification row after the reads still
        //◆ passes, the session ends, release is confirmed and the same host is observed exited, so the reads leave
        //◆ the script healthy and own no cleanup of their own.
        //◆ The four reads are the four meanings the Property field selects: a DOM attribute, the raw text, the
        //◆ native control value -- which is the empty string here, not an absence -- and the immediate
        //◆ element-children count of an element that has none.
        //◆ The four are sequential calls on the same fixture object, and each answers its own value, so none is a
        //◆ replay of an earlier one: a route that reused one command for repeated calls would answer the first
        //◆ read's value four times.
        //◇ Each expected value comes from this case's own fixed page, not from a second read of the browser:
        //◇ #greeting is an h1 whose id is "greeting" and whose only child is text, and #field is an empty input.
        //◇ This course deliberately asks for no unset attribute: the stock runner's own rendering of a null
        //◇ string return is not established here, and that case is held by the unit and join scopes instead.
        [Fact]
        public void StockRunnerScript_ReadsNamedValuesThroughThePfbnMember_ThenKeepsTheScriptHealthyToRelease()
        {
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "pf-attempt-1", "", "pf-invocation-1",
                    "pf-runner-1", "pf-script-1", "", "", ""),
                //◆ The host handle is pinned here, while that process is alive: a later call alone finds an
                //◆  already exited host and can only answer unavailable, which proves no exact exit. This step
                //◆  is a SlimSteps report line, not a Slim answer, so it moves no answer index below.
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
            //◆ The row after the reads is this course's healthy-progress witness: a latched fixture would refuse
            //◆ it with nothing sent, and a read that stopped the script would never reach release below.
            Assert.Equal(PassedRow, run.Answers[7]);
            Assert.Equal(PassedRow, run.Answers[8]);
            Assert.Contains(run.Answers[9], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[10]);

            //◆ The same observed host, running when it was pinned and exited with code 0 after Dispose: an
            //◆ unavailable late reading is never accepted as an exit, and no image-wide kill or watcher is used.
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

        //◆ The PFBN verifying members are Mega's own assertions, reached the way a company script reaches them:
        //◆ the stock runner's own binder calls them by name on this fixture object, inside one real session over
        //◆ this case's own local page. All six comparisons answer from a real browser read; the one that does not
        //◆ hold is a settled mismatch, which is Mega's OWN failure fact rather than a framework comparison after
        //◆ the fact, and the record carries the failure-footage trigger that fact elects.
        //◆ The mismatch is continuation-permitted, so the authored row after it still passes, the session ends and
        //◆ release is confirmed: one failing assertion neither stops the script nor holds back its release.
        //◇ Every expected value comes from this case's own fixed page: #greeting is an h1 whose text is exactly
        //◇ "Hello Mega" and whose id is "greeting". The negated pair is checked against text that IS there, so a
        //◇ negation applied to the verdict instead of to the read value would pass them for the wrong reason.
        //◆ This case alone declares an ACTIVE Required FailureVideo for that ContinuedFailure, on its OWN stage,
        //◆ so the mismatch must really produce one formed job and one finished MP4 this case then verifies from
        //◆ the artifact's own bytes. That is the first PFBN failure-artifact join: no job, an owed-only progress,
        //◆ an empty frame set or an unreadable output FAILS this case rather than reading as "not required".
        //◇ Every other case here keeps the cheap default with no video obligation; this one needs its own stage
        //◇ because a case that edits policy may not share the immutable one.
        //◇ A declared local first-slice length, measured off this one short course: it is not the product's
        //◇ 20-minute profile and makes no showcase or cost claim.
        //◇ A real refresh changes the visible page before the mismatch. The readiness row observes its end.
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
                //◆ The host handle is pinned while that process is alive; a late-only reading finds an already
                //◆  exited host and can only answer unavailable, which proves no exact exit.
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
            //◇ The stock runner's own casing for a returned boolean is not pinned by this case; which answer is
            //◇ true and which is false is.
            for (int at = 3; at <= 8; at++) Assert.Equal("true", run.Answers[at], ignoreCase: true);
            Assert.Equal(PassedRow, run.Answers[9]);
            Assert.Equal(PassedRow, run.Answers[10]);
            Assert.Equal("false", run.Answers[11], ignoreCase: true);
            //◆ The row after the settled mismatch is this course's healthy-progress witness.
            Assert.Equal(PassedRow, run.Answers[12]);
            Assert.Equal(PassedRow, run.Answers[13]);
            //◆ Release is confirmed even though one assertion failed; a failing row never holds it back. The
            //◆ execution's own terminal outcome is a separate claim this case does not make.
            Assert.StartsWith("Released: ", run.Answers[14]);
            Assert.Equal(Void, run.Answers[15]);

            //◆ The same observed host, running when it was pinned and exited with code 0 after Dispose.
            List<HostExit> hostExits = ReadHostExits(run);
            Assert.Equal(2, hostExits.Count);
            Assert.Equal("running", hostExits[0].Standing);
            Assert.NotNull(hostExits[0].Pid);
            Assert.NotNull(hostExits[0].Created);
            Assert.Equal("exited", hostExits[1].Standing);
            Assert.Equal("0", hostExits[1].ExitCode);
            Assert.Equal(hostExits[0].Pid, hostExits[1].Pid);
            Assert.Equal(hostExits[0].Created, hostExits[1].Created);

            //◆ Mega's own record of that mismatch: the failing command's own failure-footage trigger, in this
            //◆ execution's own reviewed rows. A framework-side comparison would leave no such fact at all.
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
            //◆ The existing bounded public shipping wait is what establishes readiness here: no busy retry and
            //◆ no fixed pause stands in for it, so an unfinished job fails this course rather than passing late.
            string report = runnerCase.NewFile("verification-final-wait-report.txt");
            CommandRun finalWait = runnerCase.Command(environment, "--mega-final-wait", "--report-file", report,
                "--execution", executionId, activationId, "--timeout-seconds", "120", "--poll-ms", "500");
            Assert.True(finalWait.Launch.NormalCompletion && finalWait.Launch.SingleProcess,
                finalWait.Describe());
            Assert.Equal(0, finalWait.Launch.ExitCode);
            Assert.True(File.Exists(report), "the final-wait report was never written");

            //◆ The promised footage was actually produced, read from this execution's own public overview: the
            //◆ obligation this case declared is Complete for the class the failing row elected, never a weakened
            //◆ accept-zero-video expectation.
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
                //◆ This short course's whole record fits one page, so every group below is complete: a
                //◆ continuation cursor would mean the sets read here are partial and is this course's failure.
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                JsonElement triggers = answer.GetProperty("triggers");
                Assert.NotEqual(JsonValueKind.Null, triggers.ValueKind);
                string failingAdmissionId = null, failingSequence = null;
                int continued = 0;
                foreach (JsonElement trigger in triggers.EnumerateArray())
                {
                    if (trigger.GetProperty("class").GetString() != "ContinuedFailure") continue;
                    continued++;
                    //◆ The trigger names the command whose own failure elected it, by the same public identity
                    //◆ the indexed rows below are attributed with. That attribution is this course's link to the
                    //◆ footage: a command row records no job of its own, so its job relation stays unestablished
                    //◆ here rather than naming a job formed afterwards.
                    JsonElement command = trigger.GetProperty("command");
                    Assert.NotEqual(JsonValueKind.Null, command.ValueKind);
                    Assert.Equal(executionId, command.GetProperty("executionId").GetString());
                    failingAdmissionId = command.GetProperty("admissionId").GetString();
                    failingSequence = command.GetProperty("sequence").GetString();
                }
                Assert.Equal(1, continued);
                Assert.False(string.IsNullOrEmpty(failingAdmissionId));
                Assert.False(string.IsNullOrEmpty(failingSequence));

                //◆ Exactly one job, really completed, with its own output: an owed or acting progress is this
                //◆ course's failure, never an acceptable end state.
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

                //◆ The job names the frame windows it was actually formed from, and every indexed source frame
                //◆ carries that failing command's own identity and sits in one of those windows. This is what
                //◆ binds the footage to the mismatch: an input set that is empty, unattributed or windowed
                //◆ elsewhere fails here instead of passing as some other job's material.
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

                //◆ One indexed video artifact, qualified by the one MP4 layout rule and bound to that output.
                List<JsonElement> outputs = Roles(answer, "VideoOutput");
                Assert.Single(outputs);
                JsonElement artifact = outputs[0].GetProperty("artifact");
                Assert.NotEqual(JsonValueKind.Null, artifact.ValueKind);
                Assert.Equal(jobId, artifact.GetProperty("jobId").GetString());
                Assert.Equal("mp4-mega-encoder-layout-v1", artifact.GetProperty("qualificationRule").GetString());
                Assert.Equal(output.GetProperty("artifactId").GetString(),
                    artifact.GetProperty("artifactId").GetString());

                //◆ The finished file itself: its recorded length is the file's own length and its first box is a
                //◆ real container header, read from this execution's own relative path. Nothing is fabricated and
                //◆ no length is inferred from the record alone.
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

                //◆ No stills were obliged here, so none may be presented.
                Assert.Empty(Roles(answer, "AdmittedStill"));

                //◆ Owned cleanup after that verified completion: the temporary frames this job consumed are gone.
                string frames = Path.Combine(runnerCase.DataRoot, executionId.ToLowerInvariant(), "frames");
                Assert.Empty(Directory.Exists(frames)
                    ? Directory.GetFiles(frames, "frame-*.jpg") : new string[0]);
            }
        }

        //◆ A seeded field reads back empty after the real fixture clear, and the next row still passes.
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

            //◆ A complete record of this execution has exactly one settled seed row and one settled clear row.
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

        //◆ Two real stock Slim constructions on the same owned data/deployment route, sharing one testName, run
        //◆  one after the other: the runtime's own Activate refuses a second execution while an earlier one on
        //◆  the same runner scope is not yet settled (PredecessorUnsettled, confirmed by a real run), so this
        //◆  proof fully ends and retires the first before the second is made, which is also what "normal
        //◆  End/cleanup both" actually asks for; it is not a claim that two Mega executions may be open at once.
        //◆  BindInvocation derives ExecutionIdentity from the invocation token alone, never from testName, so the
        //◆  fresh per-construction token this entry's two-arg constructor draws keeps the two bindings distinct
        //◆  although their label is identical. The existing Test-only public lookup (locate by --test alone, no
        //◆  --run/--attempt) returns both occurrences under that one exact label, with no invented run or
        //◆  attempt id anywhere in either binding. The second "make" reuses the one instance name, the same
        //◆  stock Slim rebind every other case here already relies on.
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

        //◆ browser and testName are checked before Execution ever sees a call, so an unsupported browser or an
        //◆  empty testName both refuse with nothing sent: the runner's own Job never gains a second member, since
        //◆  no native start is attempted for either construction.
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

        //◆ A real controlled failure after a native start was actually sent (the deployment's own derived host
        //◆  image is genuinely absent, WithoutHostPackage), reusing the same controlled route the no-arg
        //◆  constructor's own begin-failure case already establishes. What this proves: the primary
        //◆  StartOwnedRuntime refusal reaches the caller unchanged, no host or browser process is ever observed,
        //◆  and the failed attempt leaves nothing located.
        //◆ What this does NOT prove, traced not assumed: StartOwnedRuntime's own failure branch
        //◆  (Component.Protocol___FixtureEndpoint.cs) already calls _channel.Close/_launch.Retire itself and
        //◆  discards their result before returning Failed, so the constructor's later Execution.Retire call
        //◆  closes/retires an already-closed channel and an already-retired launch, which answer Retired again
        //◆  by idempotence either way. The thrown message carries no owed suffix identically whether the
        //◆  constructor's own Retire-once branch ran at all or were deleted outright; this case cannot
        //◆  discriminate that branch or a genuine Owed outcome, and does not claim to.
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

            //◆ WithoutHostPackage deploys no review/runtime EXE of its own, so this reads the one this test
            //◆  assembly's own build output always carries (ShippingRuntimeCommand.ExecutablePath), pointed at
            //◆  the failed case's own MEGA_DATA_ROOT through its unchanged environment.
            CommandRun locate = RunReviewTool(environment, "--mega-review", "locate", "--test", TestName,
                "--max-items", "10", "--max-bytes", "1048576", "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
                Assert.Equal(0, document.RootElement.GetProperty("answer").GetProperty("items").GetArrayLength());
        }

        //◆ Runs the one always-present review EXE this test assembly's own build output carries, against the
        //◆  given environment, independent of any StockRunnerCase deployment (WithoutHostPackage has none).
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

        //◆ The whole message of the ArgumentException a Slim exception answer carries (FitSharp prints
        //◆  "<type>: <message>" then the stack on the next line); null for any other answer.
        private static string Thrown(string answer)
        {
            const string Marker = "System.ArgumentException: ";
            int at = answer.StartsWith(SlimException, StringComparison.Ordinal) ? answer.IndexOf(Marker, StringComparison.Ordinal) : -1;
            if (at < 0) return null;
            string text = answer.Substring(at + Marker.Length);
            int end = text.IndexOf("\r\n", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end);
        }

        //◆ This own-stage profile plus a Required FailureVideo for the class a failing verification elects:
        //◆  ContinuationPermitted, whose trigger class is ContinuedFailure, so a BlockingFailure obligation
        //◆  would match nothing and request no footage.
        private static string RequiredFailureVideoSettings(StockRunnerCase runnerCase)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            string path = runnerCase.SettingsFile;
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        //◆ One named completeness item of a readiness answer, or a failure naming the source it was absent from.
        private static JsonElement CompletenessItem(JsonElement completeness, string source)
        {
            foreach (JsonElement item in completeness.GetProperty("items").EnumerateArray())
                if (item.GetProperty("source").GetString() == source) return item;
            Assert.True(false, "no completeness item named " + source + ": " + completeness);
            return default(JsonElement);
        }

        //◆ Whether an indexed row's own command attribution contains that exact public identity. Unread
        //◆  attribution is null and carries nothing, so it never satisfies a link the caller requires, and a
        //◆  partially written reference is compared on all three fields rather than on the admission alone.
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

        //◆ Every indexed row of a rows answer carrying that role, in the answer's own order. An answer with no
        //◆  index at all throws here rather than reading as an empty set, so a missing index cannot pass.
        private static List<JsonElement> Roles(JsonElement answer, string role)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in answer.GetProperty("index").EnumerateArray())
                if (entry.GetProperty("role").GetString() == role) found.Add(entry);
            return found;
        }

        //◆ One parsed "host-exit <pid> <created> <waited> <standing> <exitCode> <reason>" SlimSteps report
        //◆  line; SlimRun's own constructor does not parse this kind. A "~" field decodes to null like any other.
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
