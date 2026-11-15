//◆ Scope: Check the read-only same-origin HTTP status check in the page lifecycle and in pinned real Chrome.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Scope:
    //◆   Covers:     Page lifecycle with the provider substitute: the check is issued once under its own intent and
    //◆               is never sent again once its issuance stands. An equal status succeeds and another fails, each
    //◆               with one api-request detail holding one status cell; a completed answer with no status is
    //◆               unobservable. A check that did not complete keeps its own result. A malformed check is refused
    //◆               before issuance.
    //◆   Excludes:   Real Chrome; HttpStatusCheckProviderTest owns the request itself.
    public sealed class HttpStatusCheckLifecycleTest : IDisposable
    {
        private const string Origin = "http://127.0.0.1:4100";
        private static readonly TimeSpan Budget = PageLifecycleWorld.Budget;
        private readonly PageLifecycleCaseResources _resources = new PageLifecycleCaseResources();

        public void Dispose() { _resources.Dispose(); }

        private static PerformRequest Check(PageLifecycleWorld world, SessionRef session, string path = "/api/health",
            string attempt = "check-1", ImmutableArray<string>? expected = null, string value = null,
            BrowserReadSelection read = null, bool attempted = true, ExpectedRequest declared = null)
        {
            return new PerformRequest(session, CommandIntent.CheckHttpStatus, path, value,
                expected ?? ImmutableArray.Create("200"), attempted ? world.Attempt(attempt) : null,
                TimeSpan.FromMilliseconds(100), world.Cut(Budget), read ?? BrowserReadSelection.None,
                expectedRequest: declared);
        }

        private static ProviderOperationOutcome Answered(ProviderOperationStatus status, HttpStatusCheckFacts facts)
        {
            return new ProviderOperationOutcome(status, status == ProviderOperationStatus.Completed,
                "code:" + status, ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed,
                checkedStatus: facts);
        }

        private World Opened()
        {
            PageLifecycleWorld world = _resources.World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            return new World(world, page, world.Established());
        }

        private sealed class World
        {
            internal World(PageLifecycleWorld lifecycle, ScriptedPage page, SessionRef session)
            {
                Lifecycle = lifecycle;
                Page = page;
                Session = session;
            }

            internal PageLifecycleWorld Lifecycle { get; }
            internal ScriptedPage Page { get; }
            internal SessionRef Session { get; }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     A completed provider answer with no status is judged unobservable, never as either status.
        //◇   Because:    A provider that answers without a status has not shown the server's answer.
        [Fact]
        public void Lifecycle_IssuesTheCheckUnderItsOwnIntent_AndJudgesItsStatusIntoOneApiRequestDetail()
        {
            var cases = new[]
            {
                new { Facts = new HttpStatusCheckFacts(Origin, 200), Kind = ObjectiveResultKind.Succeeded, Identity = "api-request:GET " + Origin + "/api/health", Stage = "status-equal", Seen = Disposition.Observed, Observed = "200", Matched = true },
                new { Facts = new HttpStatusCheckFacts(Origin, 404), Kind = ObjectiveResultKind.Failed, Identity = "api-request:GET " + Origin + "/api/health", Stage = "status-differs", Seen = Disposition.Observed, Observed = "404", Matched = false },
                new { Facts = (HttpStatusCheckFacts)null, Kind = ObjectiveResultKind.Unobservable, Identity = "api-request:GET /api/health", Stage = "no-status", Seen = Disposition.Unavailable, Observed = (string)null, Matched = false },
            };
            for (int at = 0; at < cases.Length; at++)
            {
                var each = cases[at];
                World world = Opened();
                var calls = new List<PageCall>();
                world.Page.OnExecute = call =>
                {
                    calls.Add(call);
                    return Answered(ProviderOperationStatus.Completed, each.Facts);
                };
                EffectFacts facts = world.Lifecycle.Pages.Perform(Check(world.Lifecycle, world.Session),
                    CancellationToken.None);
                string label = "case " + at + " (" + each.Stage + ")";
                Assert.True(EffectStatus.Concluded == facts.Status, label + ": " + facts.Status);
                Assert.True(each.Kind == facts.Conclusion, label + ": " + facts.Conclusion);
                Assert.True(facts.DeliveryObserved, label);
                Assert.True(facts.CompletionObserved, label);
                CommandDetail detail = Assert.Single(facts.Details);
                Assert.Equal(each.Identity, detail.Identity);
                Assert.Null(detail.ParentIdentity);
                Assert.True(each.Stage == detail.Stage, label + ": " + detail.Stage);
                Assert.True(each.Seen == detail.Observation, label + ": " + detail.Observation);
                ComparisonCell cell = Assert.Single(detail.Cells);
                Assert.Equal("httpStatus", cell.Column);
                Assert.Equal("200", cell.ProtectedExpected);
                Assert.True(each.Seen == cell.Observation, label + ": " + cell.Observation);
                Assert.True(each.Observed == cell.ProtectedObserved, label + ": " + cell.ProtectedObserved);
                Assert.Equal("ordinal-equals", cell.Matcher);
                Assert.True(each.Matched == cell.Matched, label);
                PageCall sent = Assert.Single(calls);
                Assert.Equal(CommandIntent.CheckHttpStatus, sent.Intent);
                Assert.Equal("/api/health", sent.Target);
                Assert.Null(sent.Value);
                Assert.Null(sent.Watch);
                RecordedEffectIssue issued = Assert.Single(world.Lifecycle.Record.Requests()
                    .Where(r => r.Actual.Intent != CommandIntent.EstablishSession));
                Assert.Equal(CommandIntent.CheckHttpStatus, issued.Actual.Intent);
                Assert.Equal("/api/health", issued.Actual.AuthoredTarget);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     The unfinished check's provider answer carries a status that would pass.
        //◇   Because:    Only a completed check's own status may decide; a status beside another outcome is ignored.
        [Fact]
        public void Lifecycle_KeepsAnUncompletedChecksOwnResult_WithNoStatusDetail()
        {
            foreach (ProviderOperationStatus status in new[] { ProviderOperationStatus.CompletionUnknown,
                ProviderOperationStatus.Failed })
            {
                World world = Opened();
                world.Page.OnExecute = call => Answered(status, new HttpStatusCheckFacts(Origin, 200));
                EffectFacts facts = world.Lifecycle.Pages.Perform(Check(world.Lifecycle, world.Session),
                    CancellationToken.None);
                Assert.Empty(facts.Details);
                if (status == ProviderOperationStatus.Failed)
                {
                    Assert.Equal(EffectStatus.Concluded, facts.Status);
                    Assert.Equal(ObjectiveResultKind.Failed, facts.Conclusion);
                }
                else
                {
                    Assert.Equal(EffectStatus.CompletionUnknown, facts.Status);
                    Assert.Null(facts.Conclusion);
                }
            }
        }

        [Fact]
        public void Lifecycle_NeverSendsTheCheckAgain_OnceItsIssuanceStands()
        {
            World world = Opened();
            world.Page.OnExecute = call => Answered(ProviderOperationStatus.CompletionUnknown, null);
            EffectFacts unknown = world.Lifecycle.Pages.Perform(Check(world.Lifecycle, world.Session),
                CancellationToken.None);
            Assert.Equal(EffectStatus.CompletionUnknown, unknown.Status);
            Assert.Equal(1, world.Lifecycle.Log.Count("page1.Execute:CheckHttpStatus"));
            world.Lifecycle.Record.Answer = IssueStatus.ExistingIssuance;
            EffectFacts again = world.Lifecycle.Pages.Perform(Check(world.Lifecycle, world.Session),
                CancellationToken.None);
            Assert.Equal(EffectStatus.NotStarted, again.Status);
            Assert.Equal(IssueStatus.ExistingIssuance, again.IssueAnswer);
            Assert.Null(again.Started);
            Assert.Equal(1, world.Lifecycle.Log.Count("page1.Execute:CheckHttpStatus"));
        }

        [Fact]
        public void Lifecycle_RefusesAMalformedCheck_BeforeIssuanceAndDispatch()
        {
            World world = Opened();
            world.Page.OnExecute = call => Answered(ProviderOperationStatus.Completed, new HttpStatusCheckFacts(Origin, 200));
            PageLifecycleWorld lifecycle = world.Lifecycle;
            SessionRef session = world.Session;
            var refused = new List<PerformRequest>();
            foreach (string path in new[] { null, "", "api/health", "http://h/api", "/a?b=1", "/a#f", "/a\\b", "/a b",
                "/a\tb", "/a\u007fb" })
                refused.Add(Check(lifecycle, session, path));
            foreach (string status in new[] { null, "", "99", "600", "0200", "20x", "-1", " 200" })
                refused.Add(Check(lifecycle, session, expected: ImmutableArray.Create(status)));
            refused.Add(Check(lifecycle, session, expected: ImmutableArray<string>.Empty));
            refused.Add(Check(lifecycle, session, expected: ImmutableArray.Create("200", "200")));
            refused.Add(Check(lifecycle, session, value: "body"));
            refused.Add(Check(lifecycle, session, read: new BrowserReadSelection(BrowserReadKind.TextContent, null,
                null, ImmutableArray<string>.Empty)));
            refused.Add(Check(lifecycle, session, attempted: false));
            refused.Add(Check(lifecycle, session, declared: new ExpectedRequest("GET", Origin, "/api/health", 200,
                TimeSpan.FromMilliseconds(500))));
            for (int at = 0; at < refused.Count; at++)
            {
                EffectFacts facts = lifecycle.Pages.Perform(refused[at], CancellationToken.None);
                Assert.True(EffectStatus.Refused == facts.Status, "check " + at + ": " + facts.Status);
                Assert.Equal(BrowserRefusal.Invalid, facts.Refusal);
            }
            Assert.Equal(0, lifecycle.Log.Count("page1.Execute:CheckHttpStatus"));
            Assert.Empty(lifecycle.Record.Requests().Where(r => r.Actual.Intent != CommandIntent.EstablishSession));
            EffectFacts empty = lifecycle.Pages.Perform(Check(lifecycle, session, value: ""), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, empty.Conclusion);
        }
    }

    //◆ Scope:
    //◆   Covers:     Pinned real Chrome against loopback servers: 200 and 404 are each answered from exactly one
    //◆               logged GET with no Cookie header, and the check's Set-Cookie never reaches the browser's next
    //◆               request. A held answer expires at the operation budget after one request. A request context
    //◆               that arrives only after the budget ended, or after withdrawal, sends no GET. A 302 to a second
    //◆               loopback origin is answered as 302 and that origin's log stays empty. A path of two leading
    //◆               slashes stays on the page's origin. A path that would move the request to another origin, and a
    //◆               page with no http origin, are each refused before any request.
    //◆   Excludes:   Result kinds and the recorded detail, owned by HttpStatusCheckLifecycleTest.
    [Collection(RealChromeProviderCases.Name)]
    public sealed class HttpStatusCheckProviderTest
    {
        private static readonly TimeSpan Budget = LoopbackProviderPage.Budget;

        private static ProviderOperationOutcome Checked(LoopbackProviderPage page, string path, TimeSpan budget)
        {
            ProviderOperationOutcome outcome = page.Page.Execute(CommandIntent.CheckHttpStatus, path, null,
                LoopbackProviderPage.Cut(budget), CancellationToken.None);
            Assert.NotNull(outcome);
            return outcome;
        }

        private static HttpStatusCheckFacts Answered(LoopbackProviderPage page, string path, LoopbackHttpServer server)
        {
            ProviderOperationOutcome outcome = Checked(page, path, Budget);
            Assert.True(outcome.Status == ProviderOperationStatus.Completed, outcome.Status + " " + outcome.ProviderCode);
            Assert.True(outcome.DeliveryObserved);
            Assert.Null(outcome.Requests);
            Assert.NotNull(outcome.Checked);
            Assert.Equal(server.Origin, outcome.Checked.Origin);
            return outcome.Checked;
        }

        private static LoopbackHttpRequest Only(LoopbackHttpServer server, string path)
        {
            return Assert.Single(server.Requests().Where(r => r.Path == path));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     The page sets a browser cookie, the checked answer sets another, and a later browser fetch
        //◇               reports which cookie names it sent.
        //◇   Because:    A check sent through the browser's own request context would carry the first and keep the
        //◇               second, while both statuses would still answer as expected.
        [Fact]
        public void Provider_ChecksOnePathOnThePagesOrigin_WithOneGetCarryingNoCookie_AndKeepsItsCookieAway()
        {
            LoopbackProviderPage.Serve(server =>
            {
                server.Answer("/page", new LoopbackHttpAnswer(200, "<!doctype html><html><head><meta charset=\"utf-8\">"
                    + "</head><body><div id=\"status\">ready</div><button id=\"ping\" onclick=\"fetch('/api/ping')"
                    + ".then(r=>{document.querySelector('#status').textContent='pinged '+r.status})\">Ping</button>"
                    + "</body></html>", "text/html; charset=utf-8", setCookie: "session=browser-only; Path=/"));
                server.Answer("/api/health", new LoopbackHttpAnswer(200, "healthy", setCookie: "apiIssued=1; Path=/"));
                server.Answer("/api/ping", new LoopbackHttpAnswer(200, "pong"));
            }, server => server.Origin + "/page", (server, page) =>
            {
                Assert.Equal(200, Answered(page, "/api/health", server).Status);
                Assert.Equal(404, Answered(page, "/api/missing", server).Status);
                LoopbackHttpRequest health = Only(server, "/api/health");
                Assert.Equal("GET", health.Method);
                Assert.False(health.HasCookieHeader);
                LoopbackHttpRequest missing = Only(server, "/api/missing");
                Assert.Equal("GET", missing.Method);
                Assert.False(missing.HasCookieHeader);
                ProviderOperationOutcome pinged = page.Page.Execute(CommandIntent.ActivateTarget, "#ping", null,
                    LoopbackProviderPage.Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, pinged.Status);
                Assert.True(LoopbackProviderPage.AwaitLogged(server, "GET", "/api/ping"),
                    "the browser's own fetch never reached the server");
                Assert.Equal(new[] { "session" }, Only(server, "/api/ping").CookieNames);
            });
        }

        [Fact]
        public void Provider_ExpiresAtItsBudget_WhenTheAnswerIsHeld_AfterExactlyOneRequest()
        {
            LoopbackProviderPage.Serve(server =>
            {
                server.Answer("/page", new LoopbackHttpAnswer(200, "<p>held</p>", "text/html; charset=utf-8"));
                server.Answer("/api/slow", new LoopbackHttpAnswer(200, "late", delay: TimeSpan.FromSeconds(6)));
            }, server => server.Origin + "/page", (server, page) =>
            {
                DateTime sent = DateTime.UtcNow;
                ProviderOperationOutcome outcome = Checked(page, "/api/slow", TimeSpan.FromMilliseconds(1500));
                TimeSpan returned = DateTime.UtcNow - sent;
                Assert.True(outcome.Status == ProviderOperationStatus.Expired, outcome.Status + " " + outcome.ProviderCode);
                Assert.Null(outcome.Checked);
                Assert.True(returned < TimeSpan.FromSeconds(5), "returned after " + returned);
                Assert.Equal("GET", Only(server, "/api/slow").Method);
            });
        }

        [Fact]
        public void Provider_SendsNoGet_WhenItsRequestContextArrivesAfterTheBudgetEnded()
        {
            LateContext("/api/late", page => Checked(page, "/api/late", TimeSpan.FromMilliseconds(1500)),
                ProviderOperationStatus.Expired);
        }

        [Fact]
        public void Provider_SendsNoGet_WhenItsRequestContextArrivesAfterWithdrawal()
        {
            using (var withdrawal = new CancellationTokenSource())
            {
                LateContext("/api/withdrawn", page =>
                {
                    withdrawal.CancelAfter(TimeSpan.FromMilliseconds(1500));
                    return page.Page.Execute(CommandIntent.CheckHttpStatus, "/api/withdrawn", null,
                        LoopbackProviderPage.Cut(Budget), withdrawal.Token);
                }, ProviderOperationStatus.CompletionUnknown);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Suspend the SDK driver around the check, so its request context cannot exist before the
        //◇               check returns; resume it, then check another path on the same page.
        //◇   Because:    The resumed driver creates the late context. The next check first waits for the late course
        //◇               to end, so the log read after it shows whether that course sent its GET.
        private static void LateContext(string path, Func<LoopbackProviderPage, ProviderOperationOutcome> check,
            ProviderOperationStatus expected)
        {
            LoopbackProviderPage.Serve(server =>
            {
                server.Answer("/page", new LoopbackHttpAnswer(200, "<p>late</p>", "text/html; charset=utf-8"));
                server.Answer(path, new LoopbackHttpAnswer(200, "late"));
                server.Answer("/api/next", new LoopbackHttpAnswer(200, "next"));
            }, server => server.Origin + "/page", (server, page) =>
            {
                Assert.True(page.Launcher.SuspendDriver(), "the driver could not be suspended");
                ProviderOperationOutcome outcome;
                try
                {
                    outcome = check(page);
                }
                finally
                {
                    Assert.True(page.Launcher.ResumeDriver(), "the driver could not be resumed");
                }
                Assert.True(outcome.Status == expected, outcome.Status + " " + outcome.ProviderCode);
                Assert.Null(outcome.Checked);
                Assert.Equal(200, Answered(page, "/api/next", server).Status);
                Assert.Empty(server.Requests().Where(r => r.Path == path));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Redirect to a second loopback server and read its log as soon as the check answers.
        //◇   Because:    A followed redirect is sent before the followed answer can return, so an empty log at that
        //◇               point shows no second request was ever built.
        [Fact]
        public void Provider_AnswersARedirectAsItsOwnStatus_AndNeverAsksTheRedirectedOrigin()
        {
            using (var elsewhere = new LoopbackHttpServer())
            {
                elsewhere.Answer("/landing", new LoopbackHttpAnswer(200, "landed"));
                LoopbackProviderPage.Serve(server =>
                {
                    server.Answer("/page", new LoopbackHttpAnswer(200, "<p>moved</p>", "text/html; charset=utf-8"));
                    server.Answer("/api/moved", new LoopbackHttpAnswer(302, location: elsewhere.Origin + "/landing"));
                }, server => server.Origin + "/page", (server, page) =>
                {
                    Assert.Equal(302, Answered(page, "/api/moved", server).Status);
                    Assert.Equal("GET", Only(server, "/api/moved").Method);
                    Assert.Empty(elsewhere.Requests());
                });
                Assert.Empty(elsewhere.Requests());
            }
        }

        [Fact]
        public void Provider_KeepsAPathOfTwoLeadingSlashesOnThePagesOrigin()
        {
            using (var elsewhere = new LoopbackHttpServer())
            {
                string path = "//127.0.0.1:" + elsewhere.Port.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + "/x";
                LoopbackProviderPage.Serve(server =>
                {
                    server.Answer("/page", new LoopbackHttpAnswer(200, "<p>slashes</p>", "text/html; charset=utf-8"));
                }, server => server.Origin + "/page", (server, page) =>
                {
                    Assert.Equal(404, Answered(page, path, server).Status);
                    Assert.Equal("GET", Only(server, path).Method);
                    Assert.Empty(elsewhere.Requests());
                });
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hand the provider, past the lifecycle's shape check, a path that starts with user-info
        //◇               naming a second loopback server.
        //◇   Because:    Joined after the page's origin it would send the GET to that server; only the provider's own
        //◇               origin check stops it, so both servers' logs stay without the path.
        [Fact]
        public void Provider_RefusesAPathThatWouldMoveTheRequestToAnotherOrigin_BeforeAnyRequest()
        {
            using (var elsewhere = new LoopbackHttpServer())
            {
                string path = "@127.0.0.1:" + elsewhere.Port.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + "/x";
                LoopbackProviderPage.Serve(server =>
                {
                    server.Answer("/page", new LoopbackHttpAnswer(200, "<p>moved</p>", "text/html; charset=utf-8"));
                }, server => server.Origin + "/page", (server, page) =>
                {
                    ProviderOperationOutcome outcome = Checked(page, path, Budget);
                    Assert.Equal(ProviderOperationStatus.Failed, outcome.Status);
                    Assert.False(outcome.DeliveryObserved);
                    Assert.Null(outcome.Checked);
                    Assert.Equal("check:origin", outcome.ProviderCode);
                    Assert.Empty(server.Requests().Where(r => r.Path == "/x"));
                    Assert.Empty(elsewhere.Requests());
                });
            }
        }

        [Fact]
        public void Provider_RefusesAPageWithNoHttpOrigin_BeforeAnyRequest()
        {
            LoopbackProviderPage.Serve(server =>
            {
                server.Answer("/api/health", new LoopbackHttpAnswer(200, "healthy"));
            }, server => "data:text/html,<p>no origin</p>", (server, page) =>
            {
                ProviderOperationOutcome outcome = Checked(page, "/api/health", Budget);
                Assert.Equal(ProviderOperationStatus.Failed, outcome.Status);
                Assert.False(outcome.DeliveryObserved);
                Assert.Null(outcome.Checked);
                Assert.Equal("check:origin", outcome.ProviderCode);
                Assert.Empty(server.Requests());
            });
        }
    }
}
