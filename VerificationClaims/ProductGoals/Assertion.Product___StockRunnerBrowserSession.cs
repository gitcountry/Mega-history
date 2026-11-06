//◆ Verifies stock-runner browser work, foreground release, exact host exit and public readiness.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One stock runner and local page avoid a custom runner implementation.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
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
            }

            CommandRun rows = runnerCase.Command(environment, "--mega-review", "rows", "--execution", executionId,
                "--activation", activationId, "--format", "json", "--max-items", "50", "--max-bytes", "1048576");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(rows.Output))
                Assert.Equal("Found", document.RootElement.GetProperty("answer").GetProperty("status").GetString());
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

            List<HostExit> hostExits = ReadHostExits(run);
            HostExit exited = Assert.Single(hostExits);
            Assert.Equal("exited", exited.Standing);
            Assert.Equal("0", exited.ExitCode);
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
        //◇ No video is claimed: this case's settings declare no FailureVideo obligation, so the trigger is the
        //◇ recorded intent and nothing here asserts an encoded artifact.
        [Fact]
        public void StockRunnerScript_VerifiesExpectedValuesThroughThePfbnMembers_AndSettlesOneRealMismatch()
        {
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "pv-attempt-1", "", "pv-invocation-1",
                    "pv-runner-1", "pv-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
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
                StockRunnerCase.Step("call", "HVerifyElementAttributeEquals", "#greeting", "textContent",
                    "Not the text on this page"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup, "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "20000"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(14, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Assert.Equal(PassedRow, run.Answers[2]);
            //◇ The stock runner's own casing for a returned boolean is not pinned by this case; which answer is
            //◇ true and which is false is.
            for (int at = 3; at <= 8; at++) Assert.Equal("true", run.Answers[at], ignoreCase: true);
            Assert.Equal("false", run.Answers[9], ignoreCase: true);
            //◆ The row after the settled mismatch is this course's healthy-progress witness.
            Assert.Equal(PassedRow, run.Answers[10]);
            Assert.Equal(PassedRow, run.Answers[11]);
            //◆ Release is confirmed even though one assertion failed; a failing row never holds it back. The
            //◆ execution's own terminal outcome is a separate claim this case does not make.
            Assert.StartsWith("Released: ", run.Answers[12]);
            Assert.Equal(Void, run.Answers[13]);

            HostExit exited = Assert.Single(ReadHostExits(run));
            Assert.Equal("exited", exited.Standing);
            Assert.Equal("0", exited.ExitCode);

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
            CommandRun rows = runnerCase.Command(environment, "--mega-review", "rows", "--execution", executionId,
                "--activation", activationId, "--format", "json", "--max-items", "200", "--max-bytes", "4194304");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(rows.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                JsonElement triggers = answer.GetProperty("triggers");
                Assert.NotEqual(JsonValueKind.Null, triggers.ValueKind);
                int continued = 0;
                foreach (JsonElement trigger in triggers.EnumerateArray())
                {
                    if (trigger.GetProperty("class").GetString() != "ContinuedFailure") continue;
                    continued++;
                    //◆ The trigger names the command whose own failure elected it, so the fact is attributable
                    //◆ rather than a loose marker.
                    Assert.NotEqual(JsonValueKind.Null, trigger.GetProperty("command").ValueKind);
                    //◆ No encoded artifact is claimed here: this case's settings declare no FailureVideo
                    //◆ obligation, so the intent stands with no job of its own.
                    Assert.Equal(0, trigger.GetProperty("jobIds").GetArrayLength());
                }
                Assert.Equal(1, continued);
            }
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
