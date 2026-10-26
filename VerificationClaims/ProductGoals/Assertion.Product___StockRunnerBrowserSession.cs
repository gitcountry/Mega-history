// ◆ One stock FitSharp script through the private runtime host and an owned real Chrome session to a released,
//   published Succeeded end; next-test release, video, kills and recovery are not covered here.
using System;
using System.Linq;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Composition: the stock FitSharp 2022.11.13 runner over stdio Slim loads the pinned fixture from its
    //   deployed build closure; the fixture launches the shipping runtime EXE as the private host, which launches the
    //   pinned Chrome image in its owned Job and kicks the shared worker; all are members of the case's owned Job.
    //   The evidence terms are StockRunnerCase.EvidenceSettings (no failure video or stills). Observed only through
    //   Slim answers, the owned Job and the shipping reads.
    public sealed class StockRunnerBrowserSessionProductTest
    {
        private const string Void = "/__VOID__/";

        // [Constraint] Oracle: every row of a passing script passes (a session on the local page, a check of its
        //   text, the session's end); while the session is open the case's Job holds both the pinned Chrome image and
        //   the private host; End returns Released with outcome Succeeded and Dispose returns; then the Job drains to
        //   the Slim child, so nothing outlives the run; the shipping locate lists the one execution with its
        //   references, the final wait reports it Published (exit 0), its timeline holds the four commands Completed,
        //   and its final overview shows the Succeeded terminal and the Resolved policy.
        [Fact]
        public void StockRunnerScript_DrivesAnOwnedChromeSessionToASucceededEnd_ThenReleasesAndPublishes()
        {
            using (var live = new StockRunnerCase())
            {
                SlimRun run = live.Run(
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecution", "attempt-J", "", "invocation-J", "runner-J", "script-J", "", "", ""),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Journey", "1", "Session", "SetOperationTimeout", "\t60000"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Journey", "2", "Session", "EstablishSession", live.Page),
                    StockRunnerCase.Step("observe"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Journey", "3", "Session", "VerifyProperty", "#greeting\ttext\tHello Mega"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Journey", "4", "Session", "EndSession", ""),
                    StockRunnerCase.Step("call", "EndExecution"),
                    StockRunnerCase.Step("call", "Dispose"));
                Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
                Assert.True(run.Transport == null && run.RunnerExit == "0" && run.Drained && run.Answers.Length == 8, run.Describe());
                Assert.Equal("OK", run.Answers[0]);
                foreach (string row in run.Answers.Skip(2).Take(4)) Assert.StartsWith("Passed: ", row);
                Assert.StartsWith("Released: Succeeded", run.Answers[6]);
                Assert.Equal(Void, run.Answers[7]);
                SlimObservation open = run.Observations.Single();
                Assert.Contains(open.Members, m => string.Equals(m.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase));
                Assert.Contains(open.Members, m => string.Equals(m.Image, ShippingRuntimeCommand.ExecutablePath, StringComparison.OrdinalIgnoreCase));

                Located located = live.Locate();
                LocatedExecution execution = located.ByReferences("run runner-J, test script-J, attempt attempt-J");
                Assert.True(located.Executions.Count == 1 && execution != null, run.Describe() + " locate: " + located.Run.Describe());
                Assert.Equal("Mega " + execution.ExecutionId, run.Answers[1]);

                string report = live.NewFile("final-wait.txt");
                CommandRun wait = live.Command("--mega-final-wait", "--report-file", report, "--execution", execution.ExecutionId, execution.ActivationId, "--timeout-seconds", "45", "--poll-ms", "500");
                string waited = System.IO.File.Exists(report) ? System.IO.File.ReadAllText(report) : "(no report)";
                Assert.True(wait.Launch.NormalCompletion && wait.Launch.ExitCode == 0 && waited.Contains("readiness: Published"), wait.Describe() + " report: " + waited);

                CommandRun timeline = live.Command("--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                Assert.True(timeline.Launch.NormalCompletion && timeline.Launch.ExitCode == 0, timeline.Describe());
                string[] commands = timeline.Output.Split(new[] { "\r\n" }, StringSplitOptions.None).Where(l => l.StartsWith("timeline command ", StringComparison.Ordinal)).ToArray();
                Assert.True(commands.Length == 4 && commands.All(c => c.Contains(" stage Completed ")), timeline.Output);

                CommandRun overview = live.Command("--mega-review", "overview", "--execution", execution.ExecutionId, execution.ActivationId);
                Assert.True(overview.Launch.NormalCompletion && overview.Launch.ExitCode == 0, overview.Describe());
                Assert.Contains("overview: Found", overview.Output);
                Assert.Contains("final: true", overview.Output);
                Assert.Contains("spine: execution " + execution.ExecutionId + ", references " + execution.References + ", terminal ", overview.Output);
                Assert.Contains(" Succeeded, completeness ", overview.Output);
                Assert.Contains(", policy Resolved", overview.Output);
            }
        }
    }
}
