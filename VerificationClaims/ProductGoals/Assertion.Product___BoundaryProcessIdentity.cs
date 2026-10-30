// ◆ Controlled live-scope termination of one exactly observed owned Chrome member survives into shipping rows.
//   The typed observation, process identity and unplanned labeling are the claim; causal attribution and recovery
//   are separate.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class BoundaryProcessIdentityProductTest
    {
        [Fact]
        public void ControlledLiveMemberExit_KeepsItsExactIdentity_InThePublishedShippingRows()
        {
            var live = new StockRunnerCase();
            SlimRun run = live.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "attempt-identity", "", "invocation-identity",
                    "runner-identity", "script-identity", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Identity", "1", "Session", "SetOperationTimeout", "\t60000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Identity", "2", "Session", "EstablishSession", live.Page),
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("kill-observed-browser", PinnedBrowserImage.Image),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Identity", "3", "Session", "SetOperationTimeout", "\t60000"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(run.Transport == null && run.RunnerExit == "0" && run.Drained && run.Answers.Length == 7, run.Describe());
            foreach (string answer in run.Answers.Skip(2).Take(2)) Assert.StartsWith("Passed: ", answer);
            Assert.StartsWith("Released: ", run.Answers[5]);
            SlimMember member = Assert.Single(run.Observations.Single().Members.Where(observed =>
                string.Equals(observed.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase) &&
                observed.CommandLine != null && !observed.CommandLine.Contains("--type=")));
            Assert.True(member.CreatedTicks > 0, run.Describe());
            Assert.NotNull(run.Killed);
            Assert.Null(run.Killed.Refusal);
            Assert.Equal(member.Pid, run.Killed.Pid);
            Assert.Equal(member.CreatedTicks, run.Killed.CreatedTicks);
            Assert.True(run.Killed.ExitCode.HasValue, run.Describe());

            Located located = live.Locate();
            LocatedExecution execution = located.ByReferences("run runner-identity, test script-identity, attempt attempt-identity");
            Assert.True(located.Executions.Count == 1 && execution != null, run.Describe() + " locate: " + located.Run.Describe());
            string report = live.NewFile("identity-final-wait.txt");
            CommandRun wait = live.Command("--mega-final-wait", "--report-file", report, "--execution", execution.ExecutionId,
                execution.ActivationId, "--timeout-seconds", "45", "--poll-ms", "500");
            string waited = File.Exists(report) ? File.ReadAllText(report) : "(no report)";
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.ExitCode == 0 && waited.Contains("readiness: Published"),
                wait.Describe() + " report: " + waited);
            CommandRun rows = live.Command("--mega-review", "rows", "--execution", execution.ExecutionId,
                execution.ActivationId, "--max-items", "100");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.ExitCode == 0, rows.Describe());
            TimelineLifecycle[] losses = TimelineText.Lifecycles(rows.Output).Where(entry => entry.Kind == "BoundaryObservation" &&
                entry.Fact["boundary"].Value == "Chrome" && entry.Fact["observation"].Value == "StopObserved" &&
                !entry.Fact["participant"].IsNone).ToArray();
            Assert.NotEmpty(losses);

            TimelineLifecycle killed = Assert.Single(losses, loss =>
            {
                TimelineNode participant = loss.Fact["participant"];
                long start = long.Parse(participant["start-ticks"].Value, CultureInfo.InvariantCulture);
                long offset = long.Parse(participant["start-offset-ticks"].Value, CultureInfo.InvariantCulture);
                return participant["pid"].Value == member.Pid.ToString(CultureInfo.InvariantCulture) &&
                    start - offset == member.CreatedTicks && participant["role"].Value == "BrowserMember";
            });
            // [Constraint] Unplanned, not Mega's own closure: the kill falls after row 2 answered and before row 3's
            //   Execute entry reads the boundary, so the loss arrives with nothing outstanding and no closure begun. Its
            //   fact claims closure scope None with no target and no observed closure start, and no command (no
            //   returned line's EndedByLoss named it). A stop recorded only by EndExecution's own retirement carries
            //   Execution and fails here.
            Assert.Equal("None", killed.Fact["closure-scope"].Value);
            Assert.True(killed.Fact["closure-target"].IsNone, killed.Line);
            TimelineNode began = killed.Fact["own-closure-began"];
            Assert.True(began.IsNone || began.TimeFields[4] != "Observed", killed.Line);
            Assert.True(killed.Fact["command"].IsNone, killed.Line);
        }
    }
}
