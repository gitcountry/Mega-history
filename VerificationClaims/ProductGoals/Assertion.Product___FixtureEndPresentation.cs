//◆ Scope: Prove an unreported execution deadline fails End visibly while a fresh fixture still succeeds.
using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Threading;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    //◆ Scope:
    //◆   Covers:     The real stock runner, supported shortest execution duration, public terminal and End display.
    //◆   Excludes:   A policy fault with every authored row green, Java page verdicts and physical load.
    public sealed class FixtureEndPresentationProductTest
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Release the child only after public review names the failed terminal.
        //◇   Because:    Elapsed test time alone neither proves the deadline was accepted nor orders its persistence.
        [Fact]
        public void DeadlineWithoutAnEarlierRowFailure_IsReportedByEnd_AndDoesNotMakeTheNextFixtureFail()
        {
            var runner = new StockRunnerCase();
            var environment = runner.CompleteEnvironment();
            string marker = runner.NewFile("deadline-recorded.txt");
            string nonce = Guid.NewGuid().ToString("N");
            string observedExecution = null;
            StockRunnerAfterLabelObserver observer = null;
            SlimRun run = null;
            Exception failure = null;
            try
            {
                run = runner.Run(environment,
                    report => observer = new StockRunnerAfterLabelObserver(runner, environment, report,
                        "deadline-begin", 60000, marker, nonce, "end-display-run", "end-display-test", "end-display-attempt",
                        (subject, read, execution, activation) =>
                        {
                            observedExecution = execution;
                            var waited = Stopwatch.StartNew();
                            while (true)
                            {
                                CommandRun review = subject.Command(read, "--mega-review", "overview", "--execution",
                                    execution, "--activation", activation, "--format", "json");
                                Assert.True(review.Launch.NormalCompletion && review.Launch.SingleProcess, review.Describe());
                                Assert.Equal(0, review.Launch.ExitCode);
                                using (JsonDocument document = JsonDocument.Parse(review.Output))
                                {
                                    JsonElement overview = document.RootElement.GetProperty("answer").GetProperty("overview");
                                    JsonElement terminal = overview.GetProperty("terminal");
                                    if (terminal.ValueKind != JsonValueKind.Null)
                                    {
                                        Assert.Equal("Failed", terminal.GetProperty("outcome").GetString());
                                        return;
                                    }
                                }
                                if (waited.ElapsedMilliseconds >= 40000)
                                    throw new TimeoutException("public review never established the execution deadline's terminal");
                                Thread.Sleep(1000);
                            }
                        }),
                    StockRunnerCase.Step("make-as", "expired"),
                    StockRunnerCase.Step("call-as", "expired", "BeginExecutionWithDuration", "end-display-attempt",
                        "end-display-invocation", "end-display-run", "end-display-test", "20"),
                    StockRunnerCase.Step("call-as", "expired", "ExecutionIdentity"),
                    StockRunnerCase.Step("observe-clock", "deadline-begin"),
                    StockRunnerCase.Step("await-marker", marker, nonce, "90000"),
                    StockRunnerCase.Step("call-as", "expired", "EndExecution"),
                    StockRunnerCase.Step("call-as", "expired", "Dispose"),
                    StockRunnerCase.Step("make-as", "healthy"),
                    StockRunnerCase.Step("call-as", "healthy", "BeginExecution", "healthy-end-attempt",
                        "healthy-end-invocation", "end-display-run", "healthy-end-test"),
                    StockRunnerCase.Step("call-as", "healthy", "EndExecution"),
                    StockRunnerCase.Step("call-as", "healthy", "Dispose"));
            }
            catch (Exception error) { failure = error; }
            finally
            {
                if (observer != null)
                {
                    observer.Stop();
                    try { observer.Join(60000); }
                    catch (Exception error) { failure = failure == null ? error : new AggregateException(failure, error); }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.Equal(9, run.Answers.Length);
            Assert.DoesNotContain(run.Answers.Where((answer, at) => at != 3), answer => answer.Contains("__EXCEPTION__:"));
            Assert.Equal(observedExecution, run.Answers[2]);
            Assert.Contains("Released: Failed", run.Answers[3]);
            Assert.Equal("Released: Succeeded", run.Answers[7]);
            StockRunnerReview.Locate(runner, environment, "end-display-run", "end-display-test", "end-display-attempt",
                out string executionId, out string activationId);
            Assert.Equal(observedExecution, executionId);
            var timeline = StockRunnerReview.ReadTimeline(runner, environment, executionId, activationId);
            Assert.Single(timeline.Where(entry => entry.TryGetProperty("lifecycle", out var lifecycle)
                && lifecycle.ValueKind != JsonValueKind.Null && lifecycle.GetProperty("kind").GetString() == "Deadline"));
            Assert.DoesNotContain("Mega end did not release", run.Answers[3]);
            Assert.Contains("__EXCEPTION__:", run.Answers[3]);
            Assert.Contains("Mega execution did not establish success:", run.Answers[3]);
            Assert.Contains("no authored row reported a failure", run.Answers[3]);
            Assert.Contains(observedExecution, run.Answers[3]);
        }
    }
}
