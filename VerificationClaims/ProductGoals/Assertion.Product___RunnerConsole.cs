//◆ Scope: Verifies a stock-runner session, release and publication whatever console the runner is on.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.Tests.TestFacilities.Controls_TestConsoles;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    //◆ Scope:
    //◆   Covers:     One course on the shipped private-host launch: a real browser session, one real check, End,
    //◆               Dispose, the exact host's exit, the kicked worker's publication and its windows. The runner is
    //◆               on a fresh console it shares only with the console launcher, set to 65001 or 437 and read from
    //◆               inside, or on the console of today's direct launch.
    //◆   Excludes:   A machine whose new consoles start at 65001: here the launcher sets the code page after its
    //◆               console was made at the machine default.
    public sealed class RunnerConsoleProductTest
    {
        private const string CoursePage = "RunnerConsole";
        private const string CourseGroup = "Session";
        private const string Void = "/__VOID__/";
        private const string PassedRow = "Passed: ";
        private const int Utf8 = 65001;
        private const int Oem437 = 437;
        private const int DirectLaunch = 0;

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Put the runner on a console at 65001 that the host would share if it got one.
        //◇   Because:    A host on that console writes the UTF-8 preamble ahead of the browser driver's first frame,
        //◇               and the session never establishes.
        [Fact]
        public void StockRunnerOnAUtf8Console_EstablishesASessionAndPublishes_WithTheHostOnNoConsole()
        {
            AssertConsoleCourse(Utf8);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Run the same launcher course at 437.
        //◇   Because:    It separates the code page from the launcher arrangement itself.
        [Fact]
        public void StockRunnerOnA437Console_EstablishesASessionAndPublishes()
        {
            AssertConsoleCourse(Oem437);
        }

        [Fact]
        public void StockRunnerOnItsDirectLaunchConsole_EstablishesASessionAndPublishes()
        {
            AssertConsoleCourse(DirectLaunch);
        }

        private static void AssertConsoleCourse(int codePage)
        {
            var runnerCase = StockRunnerCase.OwnStage();
            string consoleReport = runnerCase.NewFile("console-report.txt");
            string[] steps =
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "rc-attempt-1", "", "rc-invocation-1",
                    "rc-runner-1", "rc-script-1", "", "", ""),
                StockRunnerCase.Step("observe-console", runnerCase.RuntimeImage),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("watch-worker-window", runnerCase.RuntimeImage, WorkerLaunchTerms.SharedWorkerMode,
                    "90000"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "20000"),
            };

            SlimRun run = codePage == DirectLaunch ? runnerCase.Run(steps) : runnerCase.RunOnConsole(codePage, consoleReport, steps);

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(6, run.Answers.Length);
            string recorded = RecordedResults(runnerCase, AssertPublished(runnerCase));
            Assert.True(run.Answers[2] == PassedRow, "recorded results: " + recorded + "; " + run.Describe());
            Assert.True(run.Answers[3] == PassedRow, "recorded results: " + recorded + "; " + run.Describe());
            Assert.Contains(run.Answers[4], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[5]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            string[] hostExit = run.Report.Single(line => line.StartsWith("host-exit ", StringComparison.Ordinal)).Split(' ');
            Assert.Equal("exited", ChildText.Decode(hostExit[4]));
            Assert.Equal("0", ChildText.Decode(hostExit[5]));

            ConsoleStanding runner = Standing(run, "runner");
            Assert.True(runner.Attached, run.Describe());
            if (codePage != DirectLaunch) AssertLauncherConsole(codePage, consoleReport, run, runner);
            //◆ BoundInference:
            //◆   From:       The host's console read as none 6 by attaching to it, and its pid absent from the
            //◆               runner's console.
            //◆   Warrants:   The host was on no console when the session started, so no console code page reached
            //◆               its standard-input encoding.
            if (codePage == Utf8)
            {
                Assert.Equal("none 6", Standing(run, "host").Describe());
                Assert.DoesNotContain(int.Parse(run.Consoles["host"][2], CultureInfo.InvariantCulture), runner.Clients);
            }

            AssertWorkerWindowless(run);
        }

        private static void AssertLauncherConsole(int codePage, string consoleReport, SlimRun run, ConsoleStanding runner)
        {
            Dictionary<string, string> launcher = IsolatedConsole.ReadReport(consoleReport);
            string set = "attached " + codePage.ToString(CultureInfo.InvariantCulture) + " " + codePage.ToString(CultureInfo.InvariantCulture);
            ConsoleStanding start = ConsoleStanding.Parse(launcher["start"]);
            Assert.True(start.Attached && start.Clients.Length == 0, "the launcher's console was not its alone: " + launcher["start"]);
            Assert.Equal(set + " -", launcher["set"]);
            Assert.Equal(run.RunnerPid.ToString(CultureInfo.InvariantCulture) + " " + run.RunnerCreatedTicks.ToString(CultureInfo.InvariantCulture), launcher["child"]);
            Assert.Equal("0", launcher["child-exit"]);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Hold the launcher's console to its code pages after the runner exits, not to its clients.
            //◇   Because:    A process the course started may outlive the runner on that console; the claim is that
            //◇               nothing changed the code page the parent owns.
            ConsoleStanding end = ConsoleStanding.Parse(launcher["end"]);
            Assert.True(end.Attached && end.InputCodePage == codePage && end.OutputCodePage == codePage,
                "the launcher's console after the runner: " + launcher["end"]);
            Assert.Equal(codePage, runner.InputCodePage);
            Assert.Equal(codePage, runner.OutputCodePage);
            Assert.Contains(int.Parse(launcher["pid"], CultureInfo.InvariantCulture), runner.Clients);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Require sampled rounds over a worker that exited, not only an empty window list.
        //◇   Because:    An observer that never saw the worker alive would also report no window.
        private static void AssertWorkerWindowless(SlimRun run)
        {
            Assert.Single(run.WorkerWindows);
            string[] worker = run.WorkerWindows[0];
            Assert.True(ChildText.Decode(worker[3]) == "exited" && worker[7] == "~", run.Describe());
            Assert.True(int.Parse(ChildText.Decode(worker[4]), CultureInfo.InvariantCulture) > 0, run.Describe());
            Assert.True(ChildText.Decode(worker[5]) == "", "the worker had a visible window: " + ChildText.Decode(worker[5]));
        }

        //◆ Invariant:    Answers the located execution and activation once the final wait succeeded.
        private static string[] AssertPublished(StockRunnerCase runnerCase)
        {
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            CommandRun locate = runnerCase.Command(environment, "--mega-review", "locate", "--run", "rc-runner-1",
                "--test", "rc-script-1", "--attempt", "rc-attempt-1", "--format", "json");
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
            string report = runnerCase.NewFile("final-wait-report.txt");
            CommandRun finalWait = runnerCase.Command(environment, "--mega-final-wait", "--report-file", report,
                "--execution", executionId, activationId, "--timeout-seconds", "20", "--poll-ms", "500");
            Assert.True(finalWait.Launch.NormalCompletion && finalWait.Launch.SingleProcess, finalWait.Describe());
            Assert.Equal(0, finalWait.Launch.ExitCode);
            Assert.True(File.Exists(report), "the final-wait report was never written");
            return new[] { executionId, activationId };
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read the published rows and carry each command's result and provider code into the row
        //◇               assertions' messages.
        //◇   Because:    The runner's answer for a stopped row names no cause; the record names the browser driver's.
        private static string RecordedResults(StockRunnerCase runnerCase, string[] binding)
        {
            CommandRun rows = runnerCase.Command(runnerCase.CompleteEnvironment(), "--mega-review", "rows",
                "--execution", binding[0], "--activation", binding[1], "--format", "json", "--max-items", "50",
                "--max-bytes", "1048576");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            var results = new List<string>();
            using (JsonDocument document = JsonDocument.Parse(rows.Output))
            {
                foreach (JsonElement entry in document.RootElement.GetProperty("answer").GetProperty("timeline").EnumerateArray())
                {
                    JsonElement command = entry.GetProperty("command");
                    if (command.ValueKind != JsonValueKind.Object || command.GetProperty("result").ValueKind != JsonValueKind.Object) continue;
                    JsonElement result = command.GetProperty("result");
                    JsonElement observations = result.GetProperty("observations");
                    string provider = observations.ValueKind == JsonValueKind.Object
                        && observations.TryGetProperty("providerCode", out JsonElement code) && code.ValueKind == JsonValueKind.String
                        ? code.GetString() : "~";
                    results.Add("row " + command.GetProperty("admission").GetProperty("meaning").GetProperty("row").GetRawText()
                        + " " + result.GetProperty("kind").GetString() + " " + provider);
                }
            }
            return string.Join(", ", results);
        }

        private static ConsoleStanding Standing(SlimRun run, string role)
        {
            Assert.True(run.Consoles.ContainsKey(role), run.Describe());
            string[] line = run.Consoles[role];
            Assert.True(line[2] != "~", "no single " + role + " matched: " + ChildText.Decode(line[3]));
            return ConsoleStanding.Parse(ChildText.Decode(line[3]));
        }
    }
}
