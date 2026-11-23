//◆ Scope: Check isolated status requests and authenticated sends through the stock runner, server and Record.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class HttpStatusCheckProductTest
    {
        private const string PassedRow = "Passed: ";
        private const string Void = "/__VOID__/";
        private const string SlimException = "__EXCEPTION__:";

        //◆ Scope:
        //◆   Covers:     A matching status passes and a different one fails and continues; each check is one GET
        //◆               without the browser's cookies, and a cookie its answer sets never reaches the browser.
        //◆   Excludes:   Redirects, held answers and the origin rule, owned by the provider cases.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     The page sets a browser cookie and the checked answer sets another; a later browser fetch
        //◇               reports which cookie names it sent.
        //◇   Because:    A check sent through the browser's request context would carry the first and keep the
        //◇               second, and either would still let both status rows answer as expected.
        [Fact]
        public void StockRunner_ChecksTheStatusOnThePagesOrigin_OnceAndWithoutTheBrowsersCookies()
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/form", new LoopbackHttpAnswer(200, Page, "text/html; charset=utf-8",
                    setCookie: "session=browser-only; Path=/"));
                server.Answer("/api/health", new LoopbackHttpAnswer(200, "healthy",
                    setCookie: "apiIssued=1; Path=/"));
                server.Answer("/api/ping", new LoopbackHttpAnswer(200, "pong"));
                string origin = server.Origin;
                var runnerCase = new StockRunnerCase();
                const string coursePage = "HttpStatusCheck";
                const string courseGroup = "Session";

                SlimRun run = runnerCase.Run(
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecution", "hs-attempt-1", "hs-invocation-1",
                        "hs-runner-1", "hs-script-1"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", courseGroup,
                        "EstablishSession", origin + "/form"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", courseGroup,
                        "CheckHttpStatus", "/api/health\t200"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", courseGroup,
                        "CheckHttpStatus", "/api/missing\t200"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", courseGroup,
                        "ActivateTarget", "#ping"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "5", courseGroup,
                        "WaitCondition", "#status\tVerification\ttext_matches\t^pinged 200$"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "6", courseGroup,
                        "EndSession", ""),
                    StockRunnerCase.Step("call", "EndExecution"),
                    StockRunnerCase.Step("call", "Dispose"));

                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Equal(10, run.Answers.Length);
                Assert.Equal(PassedRow, run.Answers[2]);
                Assert.Equal(PassedRow, run.Answers[3]);
                Assert.Equal("FailedContinue: expected HTTP status 200, observed 404", Thrown(run.Answers[4]));
                for (int at = 5; at <= 7; at++) Assert.Equal(PassedRow, run.Answers[at]);
                Assert.Equal("Released: Failed", run.Answers[8]);
                Assert.Equal(Void, run.Answers[9]);
                Assert.Equal("0", run.RunnerExit);
                Assert.True(run.Drained, run.Describe());
                IReadOnlyList<LoopbackHttpRequest> requests = server.Requests();
                LoopbackHttpRequest health = Assert.Single(requests.Where(r => r.Path == "/api/health"));
                Assert.Equal("GET", health.Method);
                Assert.False(health.HasCookieHeader);
                LoopbackHttpRequest missing = Assert.Single(requests.Where(r => r.Path == "/api/missing"));
                Assert.Equal("GET", missing.Method);
                Assert.False(missing.HasCookieHeader);
                LoopbackHttpRequest ping = Assert.Single(requests.Where(r => r.Path == "/api/ping"));
                Assert.Equal(new[] { "session" }, ping.CookieNames);

                Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
                string executionId, activationId;
                StockRunnerReview.Locate(runnerCase, environment, "hs-runner-1", "hs-script-1", "hs-attempt-1",
                    out executionId, out activationId);
                StockRunnerReview.FinalWait(runnerCase, environment, "http-status", executionId, activationId);
                List<JsonElement> timeline = StockRunnerReview.ReadTimeline(runnerCase, environment, executionId,
                    activationId);

                JsonElement healthy = StockRunnerReview.FindCommand(timeline, coursePage, courseGroup, "2");
                Assert.Equal("CheckHttpStatus", healthy.GetProperty("admission").GetProperty("meaning")
                    .GetProperty("intent").GetString());
                Assert.Equal("ContinuationPermitted",
                    healthy.GetProperty("admission").GetProperty("classification").GetString());
                Assert.Equal("Succeeded", healthy.GetProperty("result").GetProperty("kind").GetString());
                JsonElement healthyCell = StatusCell(healthy, "api-request:GET " + origin + "/api/health");
                Assert.Equal("200", healthyCell.GetProperty("protectedExpected").GetString());
                Assert.Equal("200", healthyCell.GetProperty("protectedObserved").GetString());
                Assert.True(healthyCell.GetProperty("matched").GetBoolean());
                Assert.DoesNotContain("healthy", healthy.GetRawText());

                JsonElement absent = StockRunnerReview.FindCommand(timeline, coursePage, courseGroup, "3");
                Assert.Equal("Failed", absent.GetProperty("result").GetProperty("kind").GetString());
                Assert.Equal("None", absent.GetProperty("uncertainty").GetString());
                Assert.Equal("Continue", absent.GetProperty("continuation").GetString());
                JsonElement absentCell = StatusCell(absent, "api-request:GET " + origin + "/api/missing");
                Assert.Equal("404", absentCell.GetProperty("protectedObserved").GetString());
                Assert.False(absentCell.GetProperty("matched").GetBoolean());
                Assert.Equal("Failed", StockRunnerReview.PublishedOutcome(runnerCase, environment, executionId,
                    activationId));
            }
        }

        [Fact]
        public void StockRunner_SendsOnceWithSessionCookies_AndChecksOnlyPublicStatusEvidence()
        {
            const string privateRequest = "request-text-witness";
            const string privateResponse = "answer-text-witness";
            const string privateCookie = "cookie-text-witness";
            string body = "{\"sample\":\"" + privateRequest + "\"}";
            body = body.Insert(body.Length - 2, new string('\u03bb', 8192 - body.Length));
            string fields = "POST\t/api/save\t" + body;
            const string coursePage = "AuthenticatedServerAnswer";
            const string group = "Server";
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/form", new LoopbackHttpAnswer(200, Page, "text/html",
                    setCookie: "session=" + privateCookie + "; Path=/; HttpOnly"));
                server.Answer("/api/save", new LoopbackHttpAnswer(201, "{\"value\":\"" + privateResponse + "\"}",
                    "application/json", setCookie: "issued=fixture; Path=/; HttpOnly"));
                server.Answer("/after", new LoopbackHttpAnswer(200, Page, "text/html"));
                var runnerCase = new StockRunnerCase();
                SlimRun run = runnerCase.Run(
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecution", "api-attempt", "api-invocation", "api-runner", "api-script"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", group, "EstablishSession", server.Origin + "/form"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", group, "SendRequest", fields),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", group, "CheckAnswer", "201"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", group, "CheckAnswer", "204"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "5", group, "Navigate", server.Origin + "/after"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "6", group, "EndSession", ""),
                    StockRunnerCase.Step("call", "EndExecution"),
                    StockRunnerCase.Step("call", "Dispose"));

                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Equal(10, run.Answers.Length);
                for (int at = 2; at <= 4; at++) Assert.Equal(PassedRow, run.Answers[at]);
                Assert.Equal("FailedContinue: expected HTTP status 204, observed 201", Thrown(run.Answers[5]));
                Assert.Equal(PassedRow, run.Answers[6]);
                Assert.Equal(PassedRow, run.Answers[7]);
                Assert.Equal("Released: Failed", run.Answers[8]);
                Assert.Equal(Void, run.Answers[9]);
                Assert.Equal("0", run.RunnerExit);
                Assert.True(run.Drained, run.Describe());
                var requests = server.Requests();
                LoopbackHttpRequest sent = Assert.Single(requests.Where(request => request.Path == "/api/save"));
                Assert.Equal("POST", sent.Method);
                Assert.Equal(Encoding.UTF8.GetByteCount(body), sent.DeclaredBodyBytes);
                Assert.Contains("session", sent.CookieNames);
                Assert.Contains("issued", Assert.Single(requests.Where(request => request.Path == "/after")).CookieNames);

                Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
                StockRunnerReview.Locate(runnerCase, environment, "api-runner", "api-script", "api-attempt",
                    out string executionId, out string activationId);
                StockRunnerReview.FinalWait(runnerCase, environment, "authenticated-http", executionId, activationId);
                List<JsonElement> timeline = StockRunnerReview.ReadTimeline(runnerCase, environment, executionId, activationId);
                JsonElement send = StockRunnerReview.FindCommand(timeline, coursePage, group, "2");
                JsonElement admission = send.GetProperty("admission");
                Assert.Equal("Blocking", admission.GetProperty("classification").GetString());
                Assert.Equal(new[] { "SendRequest", "POST", "/api/save", "[body withheld]" },
                    admission.GetProperty("meaning").GetProperty("originalFields").EnumerateArray().Select(cell => cell.GetString()));
                string identity = "server-answer:" + admission.GetProperty("reference").GetProperty("admissionId").GetString();
                JsonElement matching = StockRunnerReview.FindCommand(timeline, coursePage, group, "3");
                JsonElement mismatch = StockRunnerReview.FindCommand(timeline, coursePage, group, "4");
                Assert.True(StatusCell(matching, identity).GetProperty("matched").GetBoolean());
                JsonElement bad = StatusCell(mismatch, identity);
                Assert.Equal("204", bad.GetProperty("protectedExpected").GetString());
                Assert.Equal("201", bad.GetProperty("protectedObserved").GetString());
                Assert.False(bad.GetProperty("matched").GetBoolean());

                foreach (string marker in new[] { privateRequest, privateResponse, privateCookie })
                {
                    Assert.DoesNotContain(run.Answers, answer => answer != null && answer.Contains(marker));
                    Assert.DoesNotContain(timeline, record => record.GetRawText().Contains(marker));
                }
            }
        }

        private static JsonElement StatusCell(JsonElement command, string identity)
        {
            JsonElement details = command.GetProperty("result").GetProperty("observations").GetProperty("details");
            JsonElement detail = Assert.Single(details.EnumerateArray());
            Assert.Equal(identity, detail.GetProperty("identity").GetString());
            JsonElement cell = Assert.Single(detail.GetProperty("cells").EnumerateArray());
            Assert.Equal("httpStatus", cell.GetProperty("column").GetString());
            return cell;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Pinned Slim reflection exception rendering.
        //◇   Fact:       The wrapped ArgumentException's type and message are present after the exception marker,
        //◇               ending before the stack's first line break.
        private static string Thrown(string answer)
        {
            const string Marker = "System.ArgumentException: ";
            int at = answer != null && answer.StartsWith(SlimException, StringComparison.Ordinal)
                ? answer.IndexOf(Marker, StringComparison.Ordinal) : -1;
            if (at < 0) return null;
            string text = answer.Substring(at + Marker.Length);
            int end = text.IndexOf("\r\n", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end);
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The served form page.
        //◇   Fact:       Its ping button fetches /api/ping once with the browser's cookies and shows the status.
        private static readonly string Page = "<!doctype html><html><head><meta charset=\"utf-8\">"
            + "<title>Mega http status</title></head><body><div id=\"status\">ready</div>"
            + "<button id=\"ping\" onclick=\"fetch('/api/ping').then(r=>{"
            + "document.querySelector('#status').textContent='pinged '+r.status;})\">Ping</button>"
            + "</body></html>";
    }
}
