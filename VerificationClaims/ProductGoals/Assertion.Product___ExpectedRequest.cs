//◆ Scope: Checks stock-runner action rows declaring one browser request and its body fields, through the record.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
                    StockRunnerCase.Step("call", "BeginExecution", "er-attempt-1", "er-invocation-1",
                        "er-runner-1", "er-script-1"),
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
                    StockRunnerCase.Step("call", "BeginExecution", "er-attempt-2", "er-invocation-2",
                        "er-runner-2", "er-script-2"),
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

        private const string ExpectedMarker = "expected-kappa-17";
        private const string ObservedMarker = "observed-zeta-41";

        private static string SearchPage(string body)
        {
            return "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega request body</title></head>"
                + "<body><div id=\"status\">ready</div><button id=\"search\" onclick=\"fetch('/api/search',"
                + "{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify(" + body + ")})"
                + ".then(r=>{document.querySelector('#status').textContent='searched '+r.status;})\">Search</button>"
                + "</body></html>";
        }

        private static SlimRun SearchRun(StockRunnerCase runnerCase, string origin, string suffix, string page,
            params string[] fields)
        {
            return runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "rb-attempt-" + suffix, "rb-invocation-" + suffix,
                    "rb-runner-" + suffix, "rb-script-" + suffix),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", page, "1", "Session", "EstablishSession",
                    origin + "/form"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", page, "2", "Session", "ActivateTarget",
                    "#search\texpectRequest\tPOST\t" + origin + "/api/search\t201\t1500\t" + string.Join("\t", fields)),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", page, "3", "Session", "Navigate",
                    origin + "/after"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));
        }

        private static JsonElement[] Details(JsonElement action)
        {
            return action.GetProperty("result").GetProperty("observations").GetProperty("details").EnumerateArray()
                .ToArray();
        }

        //◆ Scope:
        //◆   Covers:     A declared POST whose JSON body holds every named member's value passes the action row and
        //◆               records the paths, a child detail of path dispositions and redacted original fields.
        //◆   Excludes:   Every other disposition, owned by the page-lifecycle and provider cases.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Name a nested string member and an array member, writing the expected object member
        //◇               order unlike the page's.
        //◇   Because:    Copilot's first screen rule names an array of selected periods, and member order is not a
        //◇               difference a body comparison may report.
        [Fact]
        public void StockRunner_ActionRowPassesOnItsDeclaredBodyFields_AndRecordsOnlyPathsAndDispositions()
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/form", new LoopbackHttpAnswer(200, SearchPage(
                    "{filters:{status:'" + ExpectedMarker + "',x:1},settings:{SelectedPeriod:['PR-1881']}}"),
                    "text/html; charset=utf-8"));
                server.Answer("/api/search", new LoopbackHttpAnswer(201, "{}", "application/json"));
                server.Answer("/after", new LoopbackHttpAnswer(200, "<!doctype html><title>after</title>",
                    "text/html; charset=utf-8"));
                var runnerCase = new StockRunnerCase();
                const string coursePage = "ExpectedRequestBody";
                SlimRun run = SearchRun(runnerCase, server.Origin, "1", coursePage,
                    "filters.status=\"" + ExpectedMarker + "\"", "settings.SelectedPeriod=[\"PR-1881\"]",
                    "filters={\"x\":1,\"status\":\"" + ExpectedMarker + "\"}");

                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(7, run.Answers.Length);
                for (int at = 2; at <= 4; at++) Assert.Equal(PassedRow, run.Answers[at]);
                Assert.Equal("Released: Succeeded", run.Answers[5]);
                Assert.True(run.Drained, run.Describe());
                Assert.Single(server.Requests().Where(r => r.Path == "/api/search" && r.Method == "POST"));

                Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
                StockRunnerReview.Locate(runnerCase, environment, "rb-runner-1", "rb-script-1", "rb-attempt-1",
                    out string executionId, out string activationId);
                StockRunnerReview.FinalWait(runnerCase, environment, "request-body", executionId, activationId);
                List<JsonElement> timeline = StockRunnerReview.ReadTimeline(runnerCase, environment, executionId,
                    activationId);
                JsonElement action = StockRunnerReview.FindCommand(timeline, coursePage, "Session", "2");
                JsonElement meaning = action.GetProperty("admission").GetProperty("meaning");
                Assert.Equal(new[] { "filters.status", "settings.SelectedPeriod", "filters" },
                    meaning.GetProperty("expectedRequest").GetProperty("bodyFields").EnumerateArray()
                        .Select(p => p.GetString()));
                Assert.Equal(new[] { "filters.status=[value withheld]", "settings.SelectedPeriod=[value withheld]",
                    "filters=[value withheld]" },
                    meaning.GetProperty("originalFields").EnumerateArray().Skip(7).Select(c => c.GetString()));
                Assert.Equal("Succeeded", action.GetProperty("result").GetProperty("kind").GetString());
                JsonElement[] details = Details(action);
                Assert.Equal(2, details.Length);
                string identity = "observed-request:POST " + server.Origin + "/api/search";
                Assert.Equal(identity, details[0].GetProperty("identity").GetString());
                Assert.Equal("httpStatus", Assert.Single(details[0].GetProperty("cells").EnumerateArray())
                    .GetProperty("column").GetString());
                Assert.Equal(identity, details[1].GetProperty("parentIdentity").GetString());
                Assert.Equal("body-matches", details[1].GetProperty("stage").GetString());
                JsonElement[] cells = details[1].GetProperty("cells").EnumerateArray().ToArray();
                Assert.Equal(new[] { "filters.status", "settings.SelectedPeriod", "filters" },
                    cells.Select(c => c.GetProperty("column").GetString()));
                Assert.All(cells, c => Assert.True(c.GetProperty("matched").GetBoolean()));
                Assert.All(cells, c => Assert.Equal(JsonValueKind.Null, c.GetProperty("protectedExpected").ValueKind));
                Assert.All(cells, c => Assert.Equal(JsonValueKind.Null, c.GetProperty("protectedObserved").ValueKind));
                Assert.DoesNotContain(timeline, fact => fact.GetRawText().Contains(ExpectedMarker));
                Assert.DoesNotContain(timeline, fact => fact.GetRawText().Contains("PR-1881"));
                AssertAbsentFromStore(runnerCase, ExpectedMarker);
            }
        }

        //◆ Scope:
        //◆   Covers:     The same address and row with a body that differs at one named member and lacks another
        //◆               stops the test, names only the paths, and leaves neither the authored nor the observed value
        //◆               in the runner answers, the review timeline or any stored byte.
        //◆   Excludes:   Unavailable bodies, owned by the provider and page-lifecycle cases.
        [Fact]
        public void StockRunner_ActionRowStatesAWrongBody_StopsBeforeTheNextAction_AndKeepsBothValuesOutOfEvidence()
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/form", new LoopbackHttpAnswer(200, SearchPage(
                    "{filters:{status:'" + ObservedMarker + "'},settings:{SelectedPeriod:['PR-1881']}}"),
                    "text/html; charset=utf-8"));
                server.Answer("/api/search", new LoopbackHttpAnswer(201, "{}", "application/json"));
                var runnerCase = new StockRunnerCase();
                const string coursePage = "ExpectedRequestBodyFailure";
                SlimRun run = SearchRun(runnerCase, server.Origin, "2", coursePage,
                    "filters.status=\"" + ExpectedMarker + "\"", "settings.SelectedPeriod=[\"PR-1881\"]", "page=2");

                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(7, run.Answers.Length);
                Assert.Equal(PassedRow, run.Answers[2]);
                Assert.StartsWith("__EXCEPTION__:", run.Answers[3]);
                string firstLine = run.Answers[3].Split('\n')[0];
                Assert.Contains("FailedStop: the matching request's body did not match its declared fields: "
                    + "filters.status differs, page missing", firstLine);
                Assert.Equal("Released: Failed", run.Answers[5]);
                Assert.True(run.Drained, run.Describe());
                Assert.Single(server.Requests().Where(r => r.Path == "/api/search" && r.Method == "POST"));
                Assert.DoesNotContain(server.Requests(), r => r.Path == "/after");

                Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
                StockRunnerReview.Locate(runnerCase, environment, "rb-runner-2", "rb-script-2", "rb-attempt-2",
                    out string executionId, out string activationId);
                StockRunnerReview.FinalWait(runnerCase, environment, "request-body-failure", executionId,
                    activationId);
                List<JsonElement> timeline = StockRunnerReview.ReadTimeline(runnerCase, environment, executionId,
                    activationId);
                JsonElement action = StockRunnerReview.FindCommand(timeline, coursePage, "Session", "2");
                Assert.Equal("Failed", action.GetProperty("result").GetProperty("kind").GetString());
                JsonElement[] details = Details(action);
                Assert.Equal("observed", details[0].GetProperty("stage").GetString());
                Assert.True(Assert.Single(details[0].GetProperty("cells").EnumerateArray())
                    .GetProperty("matched").GetBoolean());
                Assert.Equal("body-differs", details[1].GetProperty("stage").GetString());
                JsonElement[] cells = details[1].GetProperty("cells").EnumerateArray().ToArray();
                Assert.Equal(new[] { "Observed", "Observed", "Absent" },
                    cells.Select(c => c.GetProperty("observation").GetString()));
                Assert.Equal(new[] { false, true, false }, cells.Select(c => c.GetProperty("matched").GetBoolean()));

                foreach (string marker in new[] { ExpectedMarker, ObservedMarker })
                {
                    Assert.DoesNotContain(run.Answers, answer => answer != null && answer.Contains(marker));
                    Assert.DoesNotContain(timeline, fact => fact.GetRawText().Contains(marker));
                    AssertAbsentFromStore(runnerCase, marker);
                }
            }
        }

        //◆ Invariant:    Every file under the case's data and publication roots is searched for the marker in
        //◆               UTF-8 and UTF-16, the two text encodings the Record and review outputs use.
        private static void AssertAbsentFromStore(StockRunnerCase runnerCase, string marker)
        {
            byte[][] needles = { Encoding.UTF8.GetBytes(marker), Encoding.Unicode.GetBytes(marker) };
            int searched = 0;
            foreach (string root in new[] { runnerCase.DataRoot, runnerCase.PublicationRoot })
            {
                if (!Directory.Exists(root)) continue;
                foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                {
                    byte[] bytes = File.ReadAllBytes(file);
                    searched++;
                    foreach (byte[] needle in needles)
                        Assert.False(Contains(bytes, needle), marker + " is stored in " + file);
                }
            }
            Assert.True(searched > 0, "no stored file was searched");
        }

        private static bool Contains(byte[] haystack, byte[] needle)
        {
            for (int at = 0; at + needle.Length <= haystack.Length; at++)
            {
                int same = 0;
                while (same < needle.Length && haystack[at + same] == needle[same]) same++;
                if (same == needle.Length) return true;
            }
            return false;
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
