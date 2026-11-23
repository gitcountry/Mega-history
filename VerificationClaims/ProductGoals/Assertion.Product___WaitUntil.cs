//◆ Scope: Prove explicit waits through the stock fixture, real browser and recorded effect authority.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class WaitUntilProductTest
    {
        [Fact]
        public void StockRunner_RecordsFailurePriorityExpiryAndOneDurablyAdmittedRefresh()
        {
            const string page = "ExplicitWaits", group = "Readiness", attempt = "wait-attempt";
            const string refreshed = "<p id=ready hidden>Ready</p><script>"
                + "const n = Number(sessionStorage.getItem('visits') || 0) + 1;"
                + "sessionStorage.setItem('visits', String(n));"
                + "if (n > 1) setTimeout(() => document.getElementById('ready').hidden = false, 1100);"
                + "</script>";
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/tie", new LoopbackHttpAnswer(200, "<p id=ready>Ready</p><p id=fatal>Failed</p>", "text/html"));
                server.Answer("/refresh", new LoopbackHttpAnswer(200, refreshed, "text/html", TimeSpan.FromMilliseconds(1100)));
                var runner = new StockRunnerCase();

                string Row(string number, string command, string fields) =>
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", page, number, group, command, fields);

                SlimRun run = runner.Run(StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecution", attempt, "wait-invocation", "wait-runner", "wait-script"),
                    Row("1", "EstablishSession", server.Origin + "/tie"),
                    Row("2", "WaitUntil", "#ready\t3000\t#fatal"),
                    Row("3", "WaitUntil", "#ready\t3000"),
                    Row("4", "WaitUntil", "#never\t350"),
                    Row("5", "Navigate", server.Origin + "/refresh?retained=1#start"),
                    Row("6", "WaitUntil", "#ready\t6000\t\t1800"),
                    StockRunnerCase.Step("call", "EndExecution"),
                    StockRunnerCase.Step("call", "Dispose"));

                Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
                Assert.Equal("0", run.RunnerExit);
                Assert.Equal("Passed: ", run.Answers[2]);
                Assert.Contains("FailedContinue: the named failure condition became visible", run.Answers[3]);
                Assert.Equal("Passed: ", run.Answers[4]);
                Assert.Contains("FailedContinue: the ready condition was not established before the wait limit", run.Answers[5]);
                Assert.Equal("Passed: ", run.Answers[6]);
                Assert.Equal("Passed: ", run.Answers[7]);
                Assert.Equal("Released: Failed", run.Answers[8]);
                var requests = server.Requests().Where(request => request.Path == "/refresh").ToArray();
                Assert.Equal(2, requests.Length);
                Assert.All(requests, request => { Assert.Equal("GET", request.Method); Assert.True(request.HasQuery); });

                Dictionary<string, string> environment = runner.CompleteEnvironment();
                StockRunnerReview.Locate(runner, environment, "wait-runner", "wait-script", attempt,
                    out string executionId, out string activationId);
                StockRunnerReview.FinalWait(runner, environment, attempt, executionId, activationId);
                List<JsonElement> timeline = StockRunnerReview.ReadTimeline(runner, environment, executionId, activationId);
                JsonElement RowFact(string number) => StockRunnerReview.FindCommand(timeline, page, group, number);
                Assert.Equal(JsonValueKind.Null, RowFact("3").GetProperty("issuance").ValueKind);
                JsonElement expired = RowFact("4").GetProperty("result");
                Assert.Equal("WaitExpired", expired.GetProperty("kind").GetString());
                JsonElement ready = Assert.Single(expired.GetProperty("observations").GetProperty("details").EnumerateArray());
                Assert.Equal("false", Assert.Single(ready.GetProperty("cells").EnumerateArray()).GetProperty("protectedObserved").GetString());
                JsonElement withRefresh = RowFact("6");
                Assert.Equal("First", withRefresh.GetProperty("issuance").GetProperty("reason").GetString());
                JsonElement result = withRefresh.GetProperty("result");
                Assert.Equal("Succeeded", result.GetProperty("kind").GetString());
                JsonElement refresh = Assert.Single(result.GetProperty("observations").GetProperty("details").EnumerateArray()
                    .Where(detail => detail.GetProperty("identity").GetString() == "wait-refresh"));
                Assert.Equal(new[] { "1", "0" }, refresh.GetProperty("cells").EnumerateArray()
                    .Select(cell => cell.GetProperty("protectedObserved").GetString()));
            }
        }
    }
}
