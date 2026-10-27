// ◆ The stock-runner release path with retained Pending video; the two separate channel-loss cases remain owed.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class NextTestReleaseProductTest
    {
        // [Constraint] Local stock2022.11.13/Slim and shipping Entry, with real Chrome and a fixed zero-start CPU
        //   admission profile. Pending workers are deliberately ended only after the bracketed temporal proof and
        //   ordinary fixture/browser cleanup; this does not prove natural worker exit or completed encoding.
        [global::Xunit.Fact]
        public void NextTestRelease_StartsNextTestOnlyAfterPredecessorReleased()
        {
            _ = nameof(global::Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.IScriptExecution.EndExecution);
            _ = nameof(global::Mega.Automation.RunnerIntegration.Mega);
            var live = new NextTestReleaseCase(true);
            SlimRun run = live.Run();
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(run.Transport == null && run.RunnerExit == "0" && run.Drained, run.Describe());
            Assert.Equal(21, run.Answers.Length);
            Assert.Equal("OK", run.Answers[0]);
            foreach (int index in new[] { 2, 3, 9, 10, 15, 16, 17 }) Assert.StartsWith("Passed: ", run.Answers[index]);
            Assert.Equal("OK", run.Answers[4]);
            Assert.Contains("PredecessorUnsettled", run.Answers[5]);
            Assert.Equal("false", run.Answers[6], true);
            Assert.Equal("/__VOID__/", run.Answers[7]);
            Assert.StartsWith("__EXCEPTION__:", run.Answers[11]);
            Assert.Contains("System.ArgumentException: Terminal: \r\n", run.Answers[11]);
            Assert.StartsWith("Released: Failed", run.Answers[12]);
            Assert.Equal("OK", run.Answers[13]);
            Assert.StartsWith("Released: Succeeded", run.Answers[18]);
            Assert.Equal("/__VOID__/", run.Answers[19]);
            Assert.Equal("/__VOID__/", run.Answers[20]);
            Assert.Equal(live.PolicyHash, live.PolicyHashAfter);

            Dictionary<string, string> workers = NextTestReleaseObservation.ReadFields(live.WorkerPath);
            Assert.False(workers.ContainsKey("fault"), workers.ContainsKey("fault") ? workers["fault"] : run.Describe());
            Assert.Equal("true", workers["tail-prerequisites-established"]);
            Assert.Equal("true", workers["required-product-origins-closed"]);
            Assert.Equal("scripted-after-runner-exit", workers["intervention-scope"]);
            Assert.Equal("true", workers["known-workers-exited"]);
            int unclassified = int.Parse(workers["unclassified-observation-count"], CultureInfo.InvariantCulture);
            Assert.True(unclassified >= 0);
            for (int i = 0; i < unclassified; i++)
            {
                string key = "unclassified-" + i.ToString(CultureInfo.InvariantCulture) + "-";
                Assert.Equal("unclassified", workers[key + "role"]);
                Assert.True(int.Parse(workers[key + "pid"], CultureInfo.InvariantCulture) > 0);
                Assert.True(long.Parse(workers[key + "birth"], CultureInfo.InvariantCulture) > 0);
                Assert.False(string.IsNullOrEmpty(workers[key + "image"]));
                Assert.False(string.IsNullOrEmpty(workers[key + "command"]));
                Assert.Contains(workers[key + "state"], new[] { "live-at-observation", "exited-at-observation" });
                Assert.Equal("observed-current-own-job", workers[key + "membership"]);
                Assert.Equal("false", workers[key + "targeted"]);
                int arguments = int.Parse(workers[key + "argv-count"], CultureInfo.InvariantCulture);
                Assert.True(arguments > 0);
                for (int argument = 0; argument < arguments; argument++)
                    Assert.NotNull(workers[key + "argv-" + argument.ToString(CultureInfo.InvariantCulture)]);
            }

            Dictionary<string, string> before = Checkpoint(live.BeforePath, "before");
            Dictionary<string, string> during = Checkpoint(live.DuringPath, "during");
            Dictionary<string, string> after = Checkpoint(live.AfterPath, "after");
            Assert.Equal("CpuBusy", before["pending-reason"]);
            Assert.Equal("true", before["selected-at-bracket-normal"]);
            Assert.Equal("0", before["selected-at-bracket-exit"]);
            Assert.Contains(before["job"], before["selected-at-bracket"]);
            Assert.Contains(before["input-index-at-bracket"], before["selected-at-bracket"]);
            Assert.StartsWith("index " + before["input-flags"] + " ", before["input-index-at-bracket"]);
            Assert.Matches("(^| )use VideoInput window " + Regex.Escape(before["input-window"]) + "($| )", before["input-index-at-bracket"]);
            Assert.Equal("Mega " + before["execution"], run.Answers[1]);
            Assert.Equal(before["execution"], run.Answers[8]);
            Assert.Equal("Mega " + during["successor"], run.Answers[14]);
            Assert.NotEqual(before["execution"], during["successor"]);
            foreach (Dictionary<string, string> later in new[] { during, after })
            {
                foreach (string key in new[] { "execution", "activation", "job", "input-flags", "input-window", "input-sha", "input-length" })
                    Assert.Equal(before[key], later[key]);
            }

            int first = Array.IndexOf(run.Report, "next-checkpoint before " + ChildText.Encode(live.BeforePath));
            int begin = Array.IndexOf(run.Report, "next-call " + ChildText.Encode("C") + " " + ChildText.Encode("BeginExecution"));
            int middle = Array.IndexOf(run.Report, "next-checkpoint during " + ChildText.Encode(live.DuringPath));
            int end = Array.IndexOf(run.Report, "next-call " + ChildText.Encode("C") + " " + ChildText.Encode("EndExecution"));
            int armed = Array.IndexOf(run.Report, "next-after-runner armed " + ChildText.Encode(live.WorkerPath) + " " + ChildText.Encode(live.AfterPath));
            int runnerExit = Array.IndexOf(run.Report, "runner-exit 0");
            int tail = Array.IndexOf(run.Report, "next-after-runner normal");
            int census = Array.IndexOf(run.Report, "next-worker-census");
            int workersAt = Array.IndexOf(run.Report, "next-workers " + ChildText.Encode(live.WorkerPath));
            int final = Array.IndexOf(run.Report, "next-checkpoint after " + ChildText.Encode(live.AfterPath));
            int tailEnd = Array.IndexOf(run.Report, "next-after-runner completed");
            int drain = Array.IndexOf(run.Report, "drained true 1");
            int[] cRows = run.Report.Select((line, index) => new { line, index })
                .Where(item => item.line == "next-call " + ChildText.Encode("C") + " " + ChildText.Encode("ExecuteAuthoredRow"))
                .Select(item => item.index).ToArray();
            Assert.Equal(3, cRows.Length);
            Assert.True(armed >= 0 && armed < first && first < begin && begin < cRows[1] && cRows[1] < middle && middle < cRows[2] && cRows[2] < end && end < runnerExit && runnerExit < tail && tail < census && census < workersAt && workersAt < final && final < tailEnd && tailEnd < drain, run.Describe());
            Assert.All(run.Report.Select((line, index) => new { line, index }).Where(item => item.line.StartsWith("next-worker-", StringComparison.Ordinal)),
                item => Assert.True(item.index >= census && item.index < workersAt, run.Describe()));
            Assert.All(run.Report.Select((line, index) => new { line, index }).Where(item => item.line.StartsWith("next-contained-observed ", StringComparison.Ordinal)),
                item => Assert.True(item.index > census && item.index < workersAt, run.Describe()));

            int count = int.Parse(workers["worker-count"], CultureInfo.InvariantCulture);
            Assert.True(count > 0 && int.Parse(workers["stimulated-count"], CultureInfo.InvariantCulture) > 0, run.Describe());
            for (int i = 0; i < count; i++)
            {
                string key = "worker-" + i.ToString(CultureInfo.InvariantCulture) + "-";
                Assert.True(int.Parse(workers[key + "pid"], CultureInfo.InvariantCulture) > 0);
                Assert.True(long.Parse(workers[key + "birth"], CultureInfo.InvariantCulture) > 0);
                Assert.Equal("true", workers[key + "exited"]);
                if (workers[key + "stimulated"] == "true") Assert.Equal("9", workers[key + "exit"]);
            }
        }

        private static Dictionary<string, string> Checkpoint(string path, string phase)
        {
            Dictionary<string, string> fields = NextTestReleaseObservation.ReadFields(path);
            Assert.False(fields.ContainsKey("fault"), fields.ContainsKey("fault") ? fields["fault"] : path);
            Assert.Equal(phase, fields["phase"]);
            foreach (string command in new[] { "locate", "overview", "rows", "selected", "evidence" })
            {
                Assert.Equal("true", fields[command + "-normal"]);
                Assert.Equal("0", fields[command + "-exit"]);
            }
            Assert.Contains("overview: Found", fields["overview"]);
            Assert.Contains("final: false", fields["overview"]);
            Assert.Contains("readiness: TerminalPendingWork", fields["overview"]);
            Assert.Contains("pending JobsPending", fields["overview"]);
            Assert.DoesNotContain("pending HandoffNotBound", fields["overview"]);
            Assert.Contains(fields["job"], fields["selected"]);
            Assert.Contains(" BlockingFailure Pending output none", fields["job"]);
            Assert.False(string.IsNullOrEmpty(fields["pending-reason"]));
            string line = Assert.Single(fields["selected"].Split(new[] { "\r\n" }, StringSplitOptions.None)
                .Where(candidate => candidate.StartsWith("index " + fields["input-flags"] + " ", StringComparison.Ordinal)));
            Assert.Equal(line, fields["input-index-line"]);
            Assert.Matches("(^| )use VideoInput window " + Regex.Escape(fields["input-window"]) + "($| )", line);
            Assert.Contains("evidence: Bytes", fields["evidence"]);
            long length = long.Parse(fields["input-length"], CultureInfo.InvariantCulture);
            Assert.True(length > 0);
            Assert.Equal(length, new FileInfo(fields["input-path"]).Length);
            Assert.Equal(fields["input-sha"], NextTestReleaseCase.Hash(fields["input-path"]));
            return fields;
        }

        [global::Xunit.Fact]
        public void NextTestRelease_LatchesChannelLossAndKeepsGateClosed_WhenRunnerChannelLostDuringActivation()
        {
            _ = nameof(global::Mega.TestExecution.Controls_LiveExecution.IRunControl.ObserveBoundary);
            _ = nameof(global::Mega.Automation.RunnerIntegration.Mega);
            throw new global::System.NotImplementedException("owed: U06: injected channel loss, never a process kill");
        }

        [global::Xunit.Fact]
        public void NextTestRelease_LatchesChannelLossAndKeepsGateClosed_WhenRunnerChannelLostWhileStoreCallHoldsLifecycleSlot()
        {
            _ = nameof(global::Mega.TestExecution.Controls_LiveExecution.IRunControl.ObserveBoundary);
            _ = nameof(global::Mega.Automation.RunnerIntegration.Mega);
            throw new global::System.NotImplementedException("owed: U06: storage-stall Setup not chosen yet");
        }
    }
}
