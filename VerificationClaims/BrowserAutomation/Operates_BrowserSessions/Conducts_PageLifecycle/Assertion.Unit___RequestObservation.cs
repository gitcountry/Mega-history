//◆ Scope: Check an action row's declared request observation in the page lifecycle and in pinned real Chrome.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Scope:
    //◆   Covers:     Page lifecycle with the provider substitute: each window verdict gives its result kind and one
    //◆               detail holding the request identity and one status cell. An action that did not complete keeps
    //◆               its own result. A declaration on another intent, outside the cut or with an impossible status is
    //◆               refused before dispatch. The provider's watch is the declared method, origin, path and close.
    //◆   Excludes:   Real Chrome; the provider's window is checked by RequestObservationProviderTest. That the watch
    //◆               has no status member is its constructor's shape, not a case.
    public sealed class RequestObservationLifecycleTest : IDisposable
    {
        private const string Origin = "http://127.0.0.1:4100";
        private const string Identity = "observed-request:POST http://127.0.0.1:4100/api/save";
        private static readonly TimeSpan Budget = PageLifecycleWorld.Budget;
        private static readonly TimeSpan Close = TimeSpan.FromMilliseconds(1500);
        private readonly PageLifecycleCaseResources _resources = new PageLifecycleCaseResources();

        public void Dispose() { _resources.Dispose(); }

        private static ExpectedRequest Declared(int status = 201, string method = "POST", string path = "/api/save",
            TimeSpan? close = null)
        {
            return new ExpectedRequest(method, Origin, path, status, close ?? Close);
        }

        private static PerformRequest Click(PageLifecycleWorld world, SessionRef session, ExpectedRequest declared,
            CommandIntent intent = CommandIntent.ActivateTarget, string attempt = "click-1")
        {
            return new PerformRequest(session, intent, "#save", intent == CommandIntent.ActivateTarget ? null : "v",
                ImmutableArray<string>.Empty, world.Attempt(attempt), TimeSpan.FromMilliseconds(100),
                world.Cut(Budget), BrowserReadSelection.None, expectedRequest: declared);
        }

        private static ProviderOperationOutcome Answered(ProviderOperationStatus status, RequestObservationFacts facts)
        {
            return new ProviderOperationOutcome(status, status == ProviderOperationStatus.Completed,
                "code:" + status, ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed, facts);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     A completed action with no window facts at all is judged like a window that did not close.
        //◇   Because:    A provider that answers without facts has not shown the request; that can never pass.
        [Fact]
        public void Lifecycle_JudgesEachWindowVerdict_IntoItsResultAndOneStatusDetail()
        {
            var cases = new[]
            {
                new { Facts = new RequestObservationFacts(1, true, 201, true), Kind = (ObjectiveResultKind?)ObjectiveResultKind.Succeeded, Stage = "observed", Seen = Disposition.Observed, Observed = "201", Matched = true },
                new { Facts = new RequestObservationFacts(1, true, 500, true), Kind = (ObjectiveResultKind?)ObjectiveResultKind.Failed, Stage = "status-differs", Seen = Disposition.Observed, Observed = "500", Matched = false },
                new { Facts = new RequestObservationFacts(0, false, 0, true), Kind = (ObjectiveResultKind?)ObjectiveResultKind.Failed, Stage = "not-observed", Seen = Disposition.Absent, Observed = (string)null, Matched = false },
                new { Facts = new RequestObservationFacts(2, true, 201, true), Kind = (ObjectiveResultKind?)ObjectiveResultKind.Unobservable, Stage = "not-attributable", Seen = Disposition.Unavailable, Observed = (string)null, Matched = false },
                new { Facts = new RequestObservationFacts(1, false, 0, true), Kind = (ObjectiveResultKind?)ObjectiveResultKind.Unobservable, Stage = "no-response", Seen = Disposition.Unavailable, Observed = (string)null, Matched = false },
                new { Facts = new RequestObservationFacts(1, true, 201, false), Kind = (ObjectiveResultKind?)ObjectiveResultKind.Unobservable, Stage = "not-closed", Seen = Disposition.Unavailable, Observed = (string)null, Matched = false },
                new { Facts = (RequestObservationFacts)null, Kind = (ObjectiveResultKind?)ObjectiveResultKind.Unobservable, Stage = "not-closed", Seen = Disposition.Unavailable, Observed = (string)null, Matched = false },
            };
            for (int at = 0; at < cases.Length; at++)
            {
                var each = cases[at];
                PageLifecycleWorld world = _resources.World();
                var page = new ScriptedPage(world.Log, "page1");
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                page.OnExecute = call => Answered(ProviderOperationStatus.Completed, each.Facts);
                EffectFacts facts = world.Pages.Perform(Click(world, session, Declared()), CancellationToken.None);
                string label = "case " + at + " (" + each.Stage + ")";
                Assert.True(EffectStatus.Concluded == facts.Status, label + ": " + facts.Status);
                Assert.True(each.Kind == facts.Conclusion, label + ": " + facts.Conclusion);
                Assert.True(facts.DeliveryObserved, label);
                Assert.True(facts.CompletionObserved, label);
                Assert.False(facts.BudgetExpired, label);
                CommandDetail detail = Assert.Single(facts.Details);
                Assert.Equal(Identity, detail.Identity);
                Assert.Null(detail.ParentIdentity);
                Assert.True(each.Stage == detail.Stage, label + ": " + detail.Stage);
                Assert.True(each.Seen == detail.Observation, label + ": " + detail.Observation);
                ComparisonCell cell = Assert.Single(detail.Cells);
                Assert.Equal(0, cell.Row);
                Assert.Equal("httpStatus", cell.Column);
                Assert.Equal("201", cell.ProtectedExpected);
                Assert.True(each.Seen == cell.Observation, label + ": " + cell.Observation);
                Assert.True(each.Observed == cell.ProtectedObserved, label + ": " + cell.ProtectedObserved);
                Assert.Equal("ordinal-equals", cell.Matcher);
                Assert.True(each.Matched == cell.Matched, label);
                Assert.Equal(1, world.Log.Count("page1.Execute:ActivateTarget"));
            }
        }

        [Fact]
        public void Lifecycle_HandsTheProviderOnlyMethodOriginPathAndClose_AndAnUndeclaredClickNoWatch()
        {
            PageLifecycleWorld world = _resources.World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var watches = new List<ProviderRequestWatch>();
            page.OnExecute = call =>
            {
                watches.Add(call.Watch);
                return Answered(ProviderOperationStatus.Completed,
                    call.Watch == null ? null : new RequestObservationFacts(1, true, 201, true));
            };
            EffectFacts declared = world.Pages.Perform(Click(world, session, Declared(close: TimeSpan.FromMilliseconds(2750))),
                CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, declared.Conclusion);
            EffectFacts plain = world.Pages.Perform(Click(world, session, null, attempt: "click-2"),
                CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, plain.Conclusion);
            Assert.Empty(plain.Details);
            Assert.Equal(2, watches.Count);
            ProviderRequestWatch watch = watches[0];
            Assert.NotNull(watch);
            Assert.Equal("POST", watch.Method);
            Assert.Equal(Origin, watch.Origin);
            Assert.Equal("/api/save", watch.Path);
            Assert.Equal(TimeSpan.FromMilliseconds(2750), watch.CloseAfter);
            Assert.Null(watches[1]);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     The unfinished action's provider answer carries window facts that would pass.
        //◇   Because:    Only a completed action's own window may decide; facts beside another outcome are ignored.
        [Fact]
        public void Lifecycle_KeepsAnUncompletedActionsOwnResult_WithNoRequestDetail()
        {
            var passing = new RequestObservationFacts(1, true, 201, true);
            foreach (ProviderOperationStatus status in new[] { ProviderOperationStatus.CompletionUnknown,
                ProviderOperationStatus.Failed })
            {
                PageLifecycleWorld world = _resources.World();
                var page = new ScriptedPage(world.Log, "page1");
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                page.OnExecute = call => Answered(status, passing);
                EffectFacts facts = world.Pages.Perform(Click(world, session, Declared()), CancellationToken.None);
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
        public void Lifecycle_RefusesAMisplacedOrImpossibleDeclaration_BeforeAnyDispatch()
        {
            PageLifecycleWorld world = _resources.World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            page.OnExecute = call => Answered(ProviderOperationStatus.Completed, new RequestObservationFacts(1, true, 201, true));
            var refused = new[]
            {
                Click(world, session, Declared(), CommandIntent.EnterText),
                Click(world, session, Declared(), CommandIntent.SelectOption),
                Click(world, session, Declared(), CommandIntent.ReplaceText),
                Click(world, session, Declared(close: TimeSpan.Zero)),
                Click(world, session, Declared(close: TimeSpan.FromMilliseconds(-1))),
                Click(world, session, Declared(close: Budget)),
                Click(world, session, Declared(close: Budget + TimeSpan.FromMilliseconds(1))),
                Click(world, session, Declared(status: 99)),
                Click(world, session, Declared(status: 600)),
                Click(world, session, Declared(method: "")),
                Click(world, session, Declared(method: null)),
                Click(world, session, Declared(path: "")),
                Click(world, session, Declared(path: "api/save")),
                Click(world, session, new ExpectedRequest("POST", "", "/api/save", 201, Close)),
                Click(world, session, new ExpectedRequest("POST", null, "/api/save", 201, Close)),
            };
            for (int at = 0; at < refused.Length; at++)
            {
                EffectFacts facts = world.Pages.Perform(refused[at], CancellationToken.None);
                Assert.True(EffectStatus.Refused == facts.Status, "declaration " + at + ": " + facts.Status);
                Assert.Equal(BrowserRefusal.Invalid, facts.Refusal);
            }
            Assert.Empty(world.Log.Calls().Where(c => c.StartsWith("page1.Execute:", StringComparison.Ordinal)
                && c != "page1.Execute:Navigate"));
            Assert.Empty(world.Record.Requests().Where(r => r.Actual.Intent != CommandIntent.EstablishSession));
        }
    }

    //◆ Scope:
    //◆   Covers:     Pinned real Chrome against the loopback server: the declared POST answered with the expected
    //◆               status passes only after the close point, beside another method and another path. A slow request
    //◆               sent before the window opened and answered inside it does not count. A popup page's request
    //◆               does not count. Two matching requests, and a 200 ms poll of the declared path, settle unknown. A
    //◆               different status fails. An answer held past the close point settles unknown. Withdrawal before
    //◆               the close point never closes the window. The next unwatched row has no window, and a new window
    //◆               counts only its own request and pairs only its own response.
    //◆   Excludes:   Verdict wording and result kinds, owned by RequestObservationLifecycleTest.
    [Collection(RealChromeProviderCases.Name)]
    public sealed class RequestObservationProviderTest
    {
        private static readonly TimeSpan Budget = LoopbackProviderPage.Budget;
        private const string Head = "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega request window</title>"
            + "</head><body><div id=\"status\">ready</div>";
        private const string Tail = "</body></html>";

        //◆ Invariant:    Keep the case's own failure if cleanup also fails. The page retires before the server stops.
        private static void WithLoopback(Action<LoopbackHttpServer> script, string path,
            Action<LoopbackHttpServer, LoopbackProviderPage> body)
        {
            Exception failure = null;
            LoopbackHttpServer server = null;
            LoopbackProviderPage page = null;
            try
            {
                server = new LoopbackHttpServer();
                script(server);
                page = new LoopbackProviderPage(server.Origin + path);
                body(server, page);
            }
            catch (Exception primary) { failure = primary; }
            finally
            {
                if (page != null)
                    try { page.Dispose(); }
                    catch (Exception cleanup) { failure = Joined(failure, cleanup); }
                if (server != null)
                    try { server.Dispose(); }
                    catch (Exception cleanup) { failure = Joined(failure, cleanup); }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static Exception Joined(Exception first, Exception next)
        {
            return first == null ? next : new AggregateException("the case and its cleanup failed", first, next);
        }

        private static LoopbackHttpAnswer Html(string body)
        {
            return new LoopbackHttpAnswer(200, Head + body + Tail, "text/html; charset=utf-8");
        }

        private static ProviderRequestWatch Watch(LoopbackHttpServer server, int closeMilliseconds,
            string method = "POST", string path = "/api/save")
        {
            return new ProviderRequestWatch(method, server.Origin, path, TimeSpan.FromMilliseconds(closeMilliseconds));
        }

        private static RequestObservationFacts Clicked(LoopbackProviderPage page, string target,
            ProviderRequestWatch watch, CancellationToken token = default(CancellationToken))
        {
            MonotonicCut cut = LoopbackProviderPage.Cut(Budget);
            ProviderOperationOutcome outcome = page.Page.Execute(CommandIntent.ActivateTarget, target, null, cut, token,
                watch);
            Assert.NotNull(outcome);
            Assert.True(outcome.Status == ProviderOperationStatus.Completed, outcome.Status + " " + outcome.ProviderCode);
            Assert.True(outcome.DeliveryObserved);
            Assert.NotNull(outcome.Requests);
            if (outcome.Requests.ReachedClose)
                Assert.True(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp) >= watch.CloseAfter,
                    "the window was sealed before its close point");
            return outcome.Requests;
        }

        private static string Status(LoopbackProviderPage page)
        {
            ProviderObservation read = page.Page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null,
                null, ImmutableArray<string>.Empty), "#status", LoopbackProviderPage.Cut(Budget), CancellationToken.None);
            Assert.Equal(ProviderOperationStatus.Completed, read.Status);
            return Assert.Single(Assert.Single(read.Details).Cells).ProtectedObserved;
        }

        private static int Logged(LoopbackHttpServer server, string method, string path)
        {
            return server.Requests().Count(r => r.Method == method && r.Path == path);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Wait for one method and path, never for a request count.
        //◇   Because:    Chrome also asks the origin for its icon, at a time the page does not decide.
        private static bool AwaitLogged(LoopbackHttpServer server, string method, string path)
        {
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            while (Logged(server, method, path) == 0)
            {
                if (DateTime.UtcNow >= deadline) return false;
                Thread.Sleep(20);
            }
            return true;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     The same click also sends the declared path with GET and another path with POST, and the
        //◇               declared POST carries a query.
        //◇   Because:    A match on path or method alone counts two requests; a match on the whole URL counts none.
        [Fact]
        public void Provider_CountsTheOneDeclaredRequest_AndPairsItsOwnResponse_AfterTheClosePoint()
        {
            WithLoopback(server =>
            {
                server.Answer("/page", Html("<button id=\"save\" onclick=\"fetch('/api/save?peek=1');"
                    + "fetch('/api/other',{method:'POST'});fetch('/api/save?draft=1',{method:'POST',body:'x'})"
                    + ".then(r=>{document.querySelector('#status').textContent='saved '+r.status})\">Save</button>"));
                server.Answer("/api/save", new LoopbackHttpAnswer(201, "{}", "application/json"));
                server.Answer("/api/other", new LoopbackHttpAnswer(201, "{}", "application/json"));
            }, "/page", (server, page) =>
            {
                RequestObservationFacts facts = Clicked(page, "#save", Watch(server, 1500));
                Assert.Equal(1, facts.Matches);
                Assert.True(facts.Responded);
                Assert.Equal(201, facts.Status);
                Assert.True(facts.ReachedClose);
                Assert.Equal(RequestObservationVerdict.Observed, facts.Verdict(201));
                Assert.Equal("saved 201", Status(page));
                Assert.Equal(1, Logged(server, "POST", "/api/save"));
                Assert.Equal(1, Logged(server, "GET", "/api/save"));
                Assert.Equal(1, Logged(server, "POST", "/api/other"));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     The page's own declared POST leaves at load and is answered 1.5 s later, inside the window
        //◇               of a click that sends nothing.
        //◇   Because:    Only a request whose event reached the provider before arming separates arming order from
        //◇               counting at response time.
        [Fact]
        public void Provider_NeverCountsARequestSentBeforeTheWindowOpened_EvenIfItsResponseArrivesInside()
        {
            WithLoopback(server =>
            {
                server.Answer("/page", Html("<button id=\"noop\" onclick=\"document.title='clicked'\">Noop</button>"
                    + "<script>fetch('/api/save',{method:'POST'}).then(r=>{document.querySelector('#status')"
                    + ".textContent='old '+r.status})</script>"));
                server.Answer("/api/save", new LoopbackHttpAnswer(201, "{}", "application/json",
                    TimeSpan.FromMilliseconds(1500)));
            }, "/page", (server, page) =>
            {
                if (!AwaitLogged(server, "POST", "/api/save"))
                    throw new InvalidOperationException("the page's own request never reached the server");
                Assert.Equal("ready", Status(page));
                RequestObservationFacts facts = Clicked(page, "#noop", Watch(server, 3000));
                Assert.Equal("old 201", Status(page));
                Assert.Equal(0, facts.Matches);
                Assert.False(facts.Responded);
                Assert.True(facts.ReachedClose);
                Assert.Equal(RequestObservationVerdict.NotObserved, facts.Verdict(201));
            });
        }

        [Fact]
        public void Provider_NeverCountsAnotherPagesRequest()
        {
            WithLoopback(server =>
            {
                server.Answer("/page", Html("<button id=\"open\" onclick=\"window.open('/popup')\">Open</button>"));
                server.Answer("/popup", Html("<script>fetch('/api/save',{method:'POST'})</script>"));
                server.Answer("/api/save", new LoopbackHttpAnswer(201, "{}", "application/json"));
            }, "/page", (server, page) =>
            {
                RequestObservationFacts facts = Clicked(page, "#open", Watch(server, 2500));
                Assert.Equal(1, Logged(server, "GET", "/popup"));
                Assert.Equal(1, Logged(server, "POST", "/api/save"));
                Assert.Equal(0, facts.Matches);
                Assert.Equal(RequestObservationVerdict.NotObserved, facts.Verdict(201));
            });
        }

        [Fact]
        public void Provider_SettlesUnknown_WhenTheClickSendsTheDeclaredRequestTwice()
        {
            WithLoopback(server =>
            {
                server.Answer("/page", Html("<button id=\"save\" onclick=\"fetch('/api/save',{method:'POST'});"
                    + "fetch('/api/save',{method:'POST'})\">Save</button>"));
                server.Answer("/api/save", new LoopbackHttpAnswer(201, "{}", "application/json"));
            }, "/page", (server, page) =>
            {
                RequestObservationFacts facts = Clicked(page, "#save", Watch(server, 1500));
                Assert.Equal(2, Logged(server, "POST", "/api/save"));
                Assert.Equal(2, facts.Matches);
                Assert.Equal(RequestObservationVerdict.NotAttributable, facts.Verdict(201));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     The click itself sends the declared request once; the page polls the same path every 200 ms.
        //◇   Because:    Method, origin and path cannot tell the action's request from the poll's, so it never passes.
        [Fact]
        public void Provider_SettlesUnknown_WhenThePagePollsTheDeclaredPath()
        {
            WithLoopback(server =>
            {
                server.Answer("/page", Html("<button id=\"save\" onclick=\"fetch('/api/save',{method:'POST'})\">"
                    + "Save</button><script>setInterval(()=>fetch('/api/save',{method:'POST'}),200)</script>"));
                server.Answer("/api/save", new LoopbackHttpAnswer(201, "{}", "application/json"));
            }, "/page", (server, page) =>
            {
                RequestObservationFacts facts = Clicked(page, "#save", Watch(server, 1500));
                Assert.True(facts.Matches >= 2, "matches " + facts.Matches);
                Assert.Equal(RequestObservationVerdict.NotAttributable, facts.Verdict(201));
            });
        }

        [Fact]
        public void Provider_ReportsTheOneResponsesOtherStatus()
        {
            WithLoopback(server =>
            {
                server.Answer("/page", Html("<button id=\"save\" onclick=\"fetch('/api/save',{method:'POST'})\">"
                    + "Save</button>"));
                server.Answer("/api/save", new LoopbackHttpAnswer(500, "{}", "application/json"));
            }, "/page", (server, page) =>
            {
                RequestObservationFacts facts = Clicked(page, "#save", Watch(server, 1500));
                Assert.Equal(1, facts.Matches);
                Assert.True(facts.Responded);
                Assert.Equal(500, facts.Status);
                Assert.Equal(RequestObservationVerdict.StatusDiffers, facts.Verdict(201));
            });
        }

        [Fact]
        public void Provider_SettlesUnknown_WhenTheOneRequestIsUnansweredAtTheClosePoint()
        {
            WithLoopback(server =>
            {
                server.Answer("/page", Html("<button id=\"save\" onclick=\"fetch('/api/save',{method:'POST'})\">"
                    + "Save</button>"));
                server.Answer("/api/save", new LoopbackHttpAnswer(201, "{}", "application/json",
                    TimeSpan.FromSeconds(5)));
            }, "/page", (server, page) =>
            {
                RequestObservationFacts facts = Clicked(page, "#save", Watch(server, 1000));
                Assert.Equal(1, Logged(server, "POST", "/api/save"));
                Assert.Equal(1, facts.Matches);
                Assert.False(facts.Responded);
                Assert.True(facts.ReachedClose);
                Assert.Equal(RequestObservationVerdict.NoResponse, facts.Verdict(201));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Withdraw only after the click's delayed second request reaches the server.
        //◇   Because:    The click has then returned, so withdrawal falls inside the observation pause.
        [Fact]
        public void Provider_NeverClosesAWindowWithdrawnBeforeItsClosePoint()
        {
            WithLoopback(server =>
            {
                server.Answer("/page", Html("<button id=\"save\" onclick=\"fetch('/api/save',{method:'POST'});"
                    + "setTimeout(()=>fetch('/api/ping'),800)\">Save</button>"));
                server.Answer("/api/save", new LoopbackHttpAnswer(201, "{}", "application/json"));
                server.Answer("/api/ping", new LoopbackHttpAnswer(204));
            }, "/page", (server, page) =>
            {
                using (var withdrawal = new CancellationTokenSource())
                {
                    var watcher = new Thread(() =>
                    {
                        if (AwaitLogged(server, "GET", "/api/ping")) withdrawal.Cancel();
                    }) { IsBackground = true };
                    watcher.Start();
                    MonotonicCut cut = LoopbackProviderPage.Cut(Budget);
                    ProviderRequestWatch watch = Watch(server, 20000);
                    ProviderOperationOutcome outcome = page.Page.Execute(CommandIntent.ActivateTarget, "#save", null,
                        cut, withdrawal.Token, watch);
                    TimeSpan returned = TimeProvider.System.GetElapsedTime(cut.EntryTimestamp);
                    if (!watcher.Join(TimeSpan.FromSeconds(30)))
                        throw new InvalidOperationException("the withdrawal thread did not join");
                    Assert.True(withdrawal.IsCancellationRequested, "the ping never reached the server");
                    Assert.Equal(ProviderOperationStatus.Completed, outcome.Status);
                    Assert.True(returned < watch.CloseAfter, "returned after " + returned);
                    Assert.Equal(1, outcome.Requests.Matches);
                    Assert.False(outcome.Requests.ReachedClose);
                    Assert.Equal(RequestObservationVerdict.NotClosed, outcome.Requests.Verdict(201));
                }
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     The first window's request is answered 202 after 2.5 s, inside the second window and before
        //◇               the second request's own 201, which is held 3 s.
        //◇   Because:    A window carried over, or a response paired by URL, would decide the second row on the
        //◇               first row's request.
        [Fact]
        public void Provider_StartsEachWindowClean_AndTheNextUnwatchedRowHasNone()
        {
            WithLoopback(server =>
            {
                server.Answer("/page", Html("<button id=\"save\" onclick=\"fetch('/api/save',{method:'POST'})"
                    + ".then(r=>{document.querySelector('#status').textContent+=' '+r.status})\">Save</button>"
                    + "<button id=\"plain\" onclick=\"document.title='plain'\">Plain</button>"));
                server.Answer("/api/save", new LoopbackHttpAnswer(202, "{}", "application/json",
                    TimeSpan.FromMilliseconds(2500)));
            }, "/page", (server, page) =>
            {
                RequestObservationFacts first = Clicked(page, "#save", Watch(server, 500));
                Assert.Equal(1, first.Matches);
                Assert.False(first.Responded);
                ProviderOperationOutcome plain = page.Page.Execute(CommandIntent.ActivateTarget, "#plain", null,
                    LoopbackProviderPage.Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, plain.Status);
                Assert.Null(plain.Requests);
                server.Answer("/api/save", new LoopbackHttpAnswer(201, "{}", "application/json",
                    TimeSpan.FromSeconds(3)));
                RequestObservationFacts second = Clicked(page, "#save", Watch(server, 5000));
                Assert.Equal("ready 202 201", Status(page));
                Assert.Equal(2, Logged(server, "POST", "/api/save"));
                Assert.Equal(1, second.Matches);
                Assert.True(second.Responded);
                Assert.Equal(201, second.Status);
                Assert.Equal(RequestObservationVerdict.Observed, second.Verdict(201));
            });
        }
    }
}
