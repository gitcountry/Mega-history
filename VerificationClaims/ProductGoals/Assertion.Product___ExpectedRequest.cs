//◆ Scope: Checks a stock-runner action row that declares one browser request, through the runner, browser and record.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class ExpectedRequestProductTest
    {
        private const string PassedRow = "Passed: ";
        private const string Void = "/__VOID__/";

        //◆ Scope:
        //◆   Covers:     One declared POST answered 201 inside the close point passes the action row, records only
        //◆               the request's identity and status, and the next row runs.
        //◆   Excludes:   Not-observed, unattributable, unanswered and mismatched requests, owned by the provider and
        //◆               page-lifecycle cases.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     The same click also sends the declared path with another method and another path with the
        //◇               declared method, and the declared request carries a query and a body.
        //◇   Because:    A match on path or method alone would count two requests and leave the row unknown; a
        //◇               recorded query or body would still let the row pass.
        [Fact]
        public void StockRunner_ActionRowPassesOnItsOneDeclaredRequest_AndRecordsOnlyItsIdentityAndStatus()
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/form", new LoopbackHttpAnswer(200, Page, "text/html; charset=utf-8"));
                server.Answer("/api/save", new LoopbackHttpAnswer(201, "{}", "application/json"));
                server.Answer("/api/other", new LoopbackHttpAnswer(201, "{}", "application/json"));
                string origin = server.Origin;
                var runnerCase = new StockRunnerCase();
                const string coursePage = "ExpectedRequest";
                const string courseGroup = "Session";

                SlimRun run = runnerCase.Run(
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecution", "er-attempt-1", "", "er-invocation-1",
                        "er-runner-1", "er-script-1", "", "", ""),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", courseGroup,
                        "EstablishSession", origin + "/form"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", courseGroup,
                        "ActivateTarget", "#save\texpectRequest\tPOST\t" + origin + "/api/save\t201\t1500"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", courseGroup,
                        "WaitCondition", "#status\tVerification\ttext_matches\t^saved 201$"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", courseGroup,
                        "EndSession", ""),
                    StockRunnerCase.Step("call", "EndExecution"),
                    StockRunnerCase.Step("call", "Dispose"));

                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Equal(8, run.Answers.Length);
                for (int at = 2; at <= 5; at++) Assert.Equal(PassedRow, run.Answers[at]);
                Assert.Equal("Released: Succeeded", run.Answers[6]);
                Assert.Equal(Void, run.Answers[7]);
                Assert.Equal("0", run.RunnerExit);
                Assert.True(run.Drained, run.Describe());
                IReadOnlyList<LoopbackHttpRequest> requests = server.Requests();
                Assert.Single(requests.Where(r => r.Path == "/api/save" && r.Method == "POST" && r.HasQuery));
                Assert.Single(requests.Where(r => r.Path == "/api/save" && r.Method == "GET"));
                Assert.Single(requests.Where(r => r.Path == "/api/other" && r.Method == "POST"));

                Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
                string executionId, activationId;
                StockRunnerReview.Locate(runnerCase, environment, "er-runner-1", "er-script-1", "er-attempt-1",
                    out executionId, out activationId);
                StockRunnerReview.FinalWait(runnerCase, environment, "expected-request", executionId, activationId);
                List<JsonElement> timeline = StockRunnerReview.ReadTimeline(runnerCase, environment, executionId,
                    activationId);

                JsonElement action = StockRunnerReview.FindCommand(timeline, coursePage, courseGroup, "2");
                JsonElement meaning = action.GetProperty("admission").GetProperty("meaning");
                Assert.Equal("ActivateTarget", meaning.GetProperty("intent").GetString());
                Assert.Equal("Blocking", action.GetProperty("admission").GetProperty("classification").GetString());
                JsonElement declared = meaning.GetProperty("expectedRequest");
                Assert.Equal("POST", declared.GetProperty("method").GetString());
                Assert.Equal(origin, declared.GetProperty("origin").GetString());
                Assert.Equal("/api/save", declared.GetProperty("path").GetString());
                Assert.Equal(201, declared.GetProperty("status").GetInt32());
                Assert.Equal("Succeeded", action.GetProperty("result").GetProperty("kind").GetString());
                Assert.Equal("None", action.GetProperty("uncertainty").GetString());
                JsonElement details = action.GetProperty("result").GetProperty("observations").GetProperty("details");
                JsonElement detail = Assert.Single(details.EnumerateArray());
                Assert.Equal("observed-request:POST " + origin + "/api/save", detail.GetProperty("identity").GetString());
                JsonElement cell = Assert.Single(detail.GetProperty("cells").EnumerateArray());
                Assert.Equal("httpStatus", cell.GetProperty("column").GetString());
                Assert.Equal("201", cell.GetProperty("protectedExpected").GetString());
                Assert.Equal("201", cell.GetProperty("protectedObserved").GetString());
                Assert.True(cell.GetProperty("matched").GetBoolean());
                string recorded = action.GetRawText();
                Assert.DoesNotContain("draft", recorded);
                Assert.DoesNotContain("posted-secret", recorded);
                Assert.Equal("Succeeded",
                    StockRunnerReview.FindCommand(timeline, coursePage, courseGroup, "3").GetProperty("result")
                        .GetProperty("kind").GetString());
                Assert.Equal("Succeeded", StockRunnerReview.PublishedOutcome(runnerCase, environment, executionId,
                    activationId));
            }
        }

        [Fact]
        public void StockRunner_ActionRowStatesTheWrongHttpStatus_AndStopsBeforeTheNextAction()
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/form", new LoopbackHttpAnswer(200, Page, "text/html; charset=utf-8"));
                server.Answer("/api/save", new LoopbackHttpAnswer(500, "{}"));
                server.Answer("/api/other", new LoopbackHttpAnswer(201, "{}"));
                var runnerCase = new StockRunnerCase();
                const string coursePage = "ExpectedRequestFailure";
                const string courseGroup = "Session";

                SlimRun run = runnerCase.Run(
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecution", "er-attempt-2", "", "er-invocation-2",
                        "er-runner-2", "er-script-2", "", "", ""),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", courseGroup,
                        "EstablishSession", server.Origin + "/form"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", courseGroup,
                        "ActivateTarget", "#save\texpectRequest\tPOST\t" + server.Origin + "/api/save\t201\t1500"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", courseGroup,
                        "Navigate", server.Origin + "/after"),
                    StockRunnerCase.Step("call", "EndExecution"),
                    StockRunnerCase.Step("call", "Dispose"));

                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Equal(7, run.Answers.Length);
                Assert.Equal(PassedRow, run.Answers[2]);
                Assert.StartsWith("__EXCEPTION__:", run.Answers[3]);
                string firstLine = run.Answers[3].Split('\n')[0];
                Assert.Contains("FailedStop: expected HTTP status 201, observed 500", firstLine);
                Assert.DoesNotContain(server.Origin, firstLine);
                Assert.Equal("Released: Failed", run.Answers[5]);
                Assert.True(run.Drained, run.Describe());
                IReadOnlyList<LoopbackHttpRequest> requests = server.Requests();
                Assert.Single(requests.Where(r => r.Path == "/api/save" && r.Method == "POST"));
                Assert.DoesNotContain(requests, r => r.Path == "/after");
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The served form page.
        //◇   Fact:       One click sends GET /api/save, POST /api/other and POST /api/save with a query and a body,
        //◇               and shows the last one's status.
        private static readonly string Page = "<!doctype html><html><head><meta charset=\"utf-8\">"
            + "<title>Mega expected request</title></head><body><div id=\"status\">ready</div>"
            + "<button id=\"save\" onclick=\"Promise.all([fetch('/api/save?peek=1'),"
            + "fetch('/api/other',{method:'POST'}),"
            + "fetch('/api/save?draft=1',{method:'POST',body:'posted-secret'})])"
            + ".then(r=>{document.querySelector('#status').textContent='saved '+r[2].status;})\">Save</button>"
            + "</body></html>";
    }
}
