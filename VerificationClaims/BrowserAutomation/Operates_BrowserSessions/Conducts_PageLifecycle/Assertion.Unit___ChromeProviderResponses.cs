//◆ Scope: Prove frozen replies, denied-request diagnostics and owned cleanup against a real sentinel backend.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Scope:
    //◆   Covers:     The actual pinned provider, frozen file bytes, native routes and isolated GET against one backend.
    //◆   Excludes:   Script transport, durable ending, receiving load and shipping process custody.
    [Collection(RealChromeProviderCases.Name)]
    public sealed class ResponseProfileBrowserUnitTest
    {
        [Fact]
        public void FrozenReplies_ReachThePageAndGetWithoutBackendTraffic_WhileAnUnprofiledProviderStaysLive()
        {
            Serve((server, page) =>
            {
                ProviderObservation read = page.Page.Observe(
                    new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty),
                    "#value", LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, read.Status);
                Assert.Equal("frozen page", Assert.Single(Assert.Single(read.Details).Cells).ProtectedObserved);
                ProviderOperationOutcome answer = Check(page, "/api");
                Assert.Equal(ProviderOperationStatus.Completed, answer.Status);
                Assert.Equal(202, answer.Checked.Status);
                Assert.False(answer.DeliveryObserved);
                Assert.Equal("mock-status-observed", answer.Checked.ResponseProfile.Stage);
                Assert.Equal("response-profile:native:rule:api", answer.Checked.ResponseProfile.Identity);
                Assert.Equal(0, Count(server, "/page"));
                Assert.Equal(0, Count(server, "/api"));
                Assert.Equal(ResponsePolicyClosureKind.Closed, page.Provider.CloseResponsePolicy().Kind);

                using (var live = new LoopbackProviderPage(server.Origin + "/page"))
                {
                    ProviderOperationOutcome actual = Check(live, "/api");
                    Assert.Equal(ProviderOperationStatus.Completed, actual.Status);
                    Assert.Equal(203, actual.Checked.Status);
                    Assert.Null(actual.Checked.ResponseProfile);
                    Assert.Equal(1, Count(server, "/page"));
                    Assert.Equal(1, Count(server, "/api"));
                }
            });
        }

        [Fact]
        public void ServerSend_FrozenReplyStaysLocal_AndARejectedSendDiscardsThePreviousAnswer()
        {
            Serve((server, page) =>
            {
                ProviderOperationOutcome Send(string path, ServerRequestMethod method, string body = null)
                {
                    return page.Page.Execute(CommandIntent.SendRequest, path, body,
                        LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None,
                        serverMethod: method, serverAdmissionId: "fixture-send");
                }
                ProviderOperationOutcome Read()
                {
                    return page.Page.Execute(CommandIntent.CheckAnswer, null, null,
                        LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None);
                }

                ProviderOperationOutcome mocked = Send("/api", ServerRequestMethod.Get);
                Assert.Equal(ProviderOperationStatus.Completed, mocked.Status);
                Assert.False(mocked.DeliveryObserved);
                Assert.Equal(202, Read().Checked.Status);
                Assert.Equal("response-profile:native:rule:api", mocked.Checked.ResponseProfile.Identity);
                ProviderOperationOutcome invalid = Send("/api", ServerRequestMethod.Post, "not-json");
                Assert.Equal("server-send:invalid-json", invalid.ProviderCode);
                Assert.Null(Read().Checked);

                Assert.Equal(ProviderOperationStatus.Completed, Send("/api", ServerRequestMethod.Get).Status);
                var watch = new ProviderRequestWatch("GET", server.Origin, "/api", TimeSpan.FromSeconds(1));
                ProviderOperationOutcome unsupported = page.Page.Execute(CommandIntent.SendRequest, "/api", null,
                    LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None, watch,
                    ServerRequestMethod.Get, "fixture-watch");
                Assert.Equal("watch:unsupported", unsupported.ProviderCode);
                Assert.Null(Read().Checked);

                Assert.Equal(ProviderOperationStatus.Completed, Send("/api", ServerRequestMethod.Get).Status);
                ProviderOperationOutcome denied = Send("/not-permitted", ServerRequestMethod.Get);
                Assert.Equal("server-send:profile-denied", denied.ProviderCode);
                Assert.Null(Read().Checked);
                Assert.Equal(0, Count(server, "/api"));
                Assert.Equal(0, Count(server, "/not-permitted"));
            });
        }

        //◆ Scope:
        //◆   Covers:     Real page fetch bodies through the route callback, mocked sends and watched request windows
        //◆               on one shared address, then an unnamed operation's denial before the backend. A window
        //◆               names the exact rule only when its body fields' one read names the operation.
        //◆   Excludes:   Query documents, variables and batches; matching reads only the top-level operation name.
        [Fact]
        public void OperationRules_AnswerEachNamedOperationOnOneAddress_AndAnyOtherBodyFollowsTheNoMatchPath()
        {
            Serve((server, page) =>
            {
                ProviderOperationOutcome run = page.Page.Execute(CommandIntent.ActivateTarget, "#run", null,
                    LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, run.Status);
                Assert.True(Within(() => Text(page, "#result") != "pending"), "the page never finished its requests");
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Send each non-matching body to an address whose later rule has no operation.
                //◇   Because:    A denial would latch the policy fault and deny every later request in this case.
                Assert.Equal("orders customer generic generic generic generic generic generic generic any-orders generic"
                    + " any-orders generic",
                    Text(page, "#result"));

                ProviderOperationOutcome watched = page.Page.Execute(CommandIntent.ActivateTarget, "#one", null,
                    LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None,
                    new ProviderRequestWatch("POST", server.Origin, "/graphql", TimeSpan.FromSeconds(1)));
                Assert.Equal(ProviderOperationStatus.Completed, watched.Status);
                Assert.Equal(1, watched.Requests.Matches);
                Assert.Equal(200, watched.Requests.Status);
                Assert.Equal("response-profile:native", watched.Requests.ResponseProfile.Identity);
                Assert.Equal("unattributed", watched.Requests.ResponseProfile.Stage);

                RequestObservationFacts Read(string target, string path)
                {
                    ProviderOperationOutcome outcome = page.Page.Execute(CommandIntent.ActivateTarget, target, null,
                        LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None,
                        new ProviderRequestWatch("POST", server.Origin, path, TimeSpan.FromSeconds(1),
                            ImmutableArray.Create("operationName"), ImmutableArray.Create("\"Orders\"")));
                    Assert.Equal(ProviderOperationStatus.Completed, outcome.Status);
                    Assert.Equal(1, outcome.Requests.Matches);
                    Assert.True(outcome.Requests.ReachedClose, target);
                    Assert.Equal(200, outcome.Requests.Status);
                    return outcome.Requests;
                }
                RequestObservationFacts named = Read("#one", "/graphql");
                Assert.Equal(new[] { BodyFieldObservation.Equal }, named.BodyFields.ToArray());
                Assert.Equal("response-profile:native:rule:orders", named.ResponseProfile.Identity);
                Assert.Equal("configured-mock-status-observed", named.ResponseProfile.Stage);
                RequestObservationFacts valid = Read("#watch-valid", "/graphql-any");
                Assert.True(Within(() => Text(page, "#watched") != "pending"), "the valid twin was never answered");
                Assert.Equal("any-orders", Text(page, "#watched"));
                Assert.Equal(new[] { BodyFieldObservation.Equal }, valid.BodyFields.ToArray());
                Assert.Equal("response-profile:native:rule:any-orders", valid.ResponseProfile.Identity);
                Assert.Equal("configured-mock-status-observed", valid.ResponseProfile.Stage);
                RequestObservationFacts unreadable = Read("#watch-ff", "/graphql-any");
                Assert.True(Within(() => Text(page, "#watched") != "pending"), "the 0xFF twin was never answered");
                Assert.Equal("generic", Text(page, "#watched"));
                Assert.Equal(new[] { BodyFieldObservation.Unavailable }, unreadable.BodyFields.ToArray());
                Assert.Equal("response-profile:native", unreadable.ResponseProfile.Identity);
                Assert.Equal("unattributed", unreadable.ResponseProfile.Stage);
                RequestObservationFacts unnamed = Read("#watch-none", "/graphql-any");
                Assert.True(Within(() => Text(page, "#watched") != "pending"), "the unnamed body was never answered");
                Assert.Equal("generic", Text(page, "#watched"));
                Assert.Equal(new[] { BodyFieldObservation.Missing }, unnamed.BodyFields.ToArray());
                Assert.Equal("response-profile:native", unnamed.ResponseProfile.Identity);
                Assert.Equal("unattributed", unnamed.ResponseProfile.Stage);

                ProviderOperationOutcome Send(string operation)
                {
                    return page.Page.Execute(CommandIntent.SendRequest, "/graphql",
                        "{\"operationName\":\"" + operation + "\",\"query\":\"query " + operation + " { id }\"}",
                        LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None,
                        serverMethod: ServerRequestMethod.Post, serverAdmissionId: "fixture-send");
                }
                ProviderOperationOutcome customer = Send("Customer");
                Assert.Equal(201, customer.Checked.Status);
                Assert.Equal("response-profile:native:rule:customer", customer.Checked.ResponseProfile.Identity);
                ProviderOperationOutcome orders = Send("Orders");
                Assert.Equal(200, orders.Checked.Status);
                Assert.Equal("response-profile:native:rule:orders", orders.Checked.ResponseProfile.Identity);

                page.Page.Execute(CommandIntent.ActivateTarget, "#deny", null,
                    LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None);
                Assert.True(Within(() => page.Provider.ReadSessionDiagnostics(0).Events
                    .Any(item => item.Kind == "response-profile.denied")), "the unnamed operation was never denied");
                Assert.True(Within(() => NoRouteCallback(page)));
                Assert.Equal("POST " + server.Origin + "/graphql", Assert.Single(page.Provider.ReadSessionDiagnostics(0).Events,
                    item => item.Kind == "response-profile.denied").Message);
                Assert.Equal(0, Count(server, "/graphql"));
                Assert.Equal(0, Count(server, "/graphql-any"));
                ResponsePolicyClosure closed = page.Provider.CloseResponsePolicy();
                Assert.Equal(ResponsePolicyClosureKind.Fault, closed.Kind);
                Assert.Equal("POST", closed.FirstFault.Method);
                Assert.Equal(server.Origin + "/graphql", closed.FirstFault.Address);
            }, html: server => OperationPage, rules: origin =>
                Operation("orders", origin + "/graphql", "Orders", 200) + ","
                + Operation("customer", origin + "/graphql", "Customer", 201) + ","
                + Operation("any-orders", origin + "/graphql-any", "Orders", 200) + ","
                + "{\"id\":\"generic\",\"method\":\"POST\",\"url\":\"" + origin + "/graphql-any\",\"status\":200,"
                + "\"body\":\"generic\"}");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pair each positive with its wrong twin on the same route: the under-bound body with eight
        //◇               bodies lacking one bounded top-level name, and raw two-byte UTF-8 with a lone 0xFF in
        //◇               the query. The watched pair sends the same raw twins through one window with a field.
        //◇   Because:    The parser reads the name without decoding the query string, so only the twin shows that
        //◇               the route and the field comparison both require strict UTF-8 throughout the delivered
        //◇               bytes.
        private const string OperationPage = @"<!doctype html><html><head><link rel='icon' href='data:,'></head><body>
<p id='result'>pending</p><p id='watched'>pending</p>
<button id='run'>run</button><button id='one'>one</button><button id='deny'>deny</button>
<button id='watch-valid'>valid</button><button id='watch-ff'>ff</button><button id='watch-none'>none</button>
<script>
function raw(middle) {
  const text = new TextEncoder(), head = text.encode('{""operationName"":""Orders"",""query"":""'), tail = text.encode('""}');
  return new Uint8Array([...head, ...middle, ...tail]); }
async function post(path, body) {
  try { const r = await fetch(path, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: body });
    return await r.text(); } catch (e) { return 'rejected'; } }
document.getElementById('run').onclick = async () => {
  const under = 'x'.repeat(200000), over = 'x'.repeat(262144), results = [];
  results.push(await post('/graphql', JSON.stringify({ operationName: 'Orders', query: 'query Orders { id }' })));
  results.push(await post('/graphql', JSON.stringify({ operationName: 'Customer', query: 'query Customer { id }' })));
  results.push(await post('/graphql-any'));
  results.push(await post('/graphql-any', 'operationName=Orders'));
  results.push(await post('/graphql-any', JSON.stringify([{ operationName: 'Orders' }])));
  results.push(await post('/graphql-any', '{""operationName"":""Orders"",""operationName"":""Orders""}'));
  results.push(await post('/graphql-any', JSON.stringify({ variables: { operationName: 'Orders' } })));
  results.push(await post('/graphql-any', JSON.stringify({ operationName: null })));
  results.push(await post('/graphql-any', JSON.stringify({ operationName: 'orders' })));
  results.push(await post('/graphql-any', JSON.stringify({ operationName: 'Orders', query: under })));
  results.push(await post('/graphql-any', JSON.stringify({ operationName: 'Orders', query: over })));
  results.push(await post('/graphql-any', raw([0xC3, 0xA9])));
  results.push(await post('/graphql-any', raw([0xFF])));
  document.getElementById('result').textContent = results.join(' '); };
document.getElementById('one').onclick = () => post('/graphql', JSON.stringify({ operationName: 'Orders' }));
function watched(body) {
  document.getElementById('watched').textContent = 'pending';
  post('/graphql-any', body).then(text => { document.getElementById('watched').textContent = text; }); }
document.getElementById('watch-valid').onclick = () => watched(raw([0xC3, 0xA9]));
document.getElementById('watch-ff').onclick = () => watched(raw([0xFF]));
document.getElementById('watch-none').onclick = () => watched(JSON.stringify({ query: 'Orders' }));
document.getElementById('deny').onclick = () => post('/graphql', JSON.stringify({ operationName: 'Missing' }));
</script></body></html>";

        private static string Operation(string id, string url, string operation, int status)
        { return "{\"id\":\"" + id + "\",\"method\":\"POST\",\"url\":\"" + url + "\",\"operationName\":\"" + operation
            + "\",\"status\":" + status.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ",\"body\":\"" + id + "\"}"; }

        private static string Text(LoopbackProviderPage page, string target)
        {
            ProviderObservation read = page.Page.Observe(
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty),
                target, LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None);
            return read.Status != ProviderOperationStatus.Completed ? null
                : Assert.Single(Assert.Single(read.Details).Cells).ProtectedObserved;
        }

        [Fact]
        public void UnmatchedDocument_AbortsBeforeTheBackend_AndClosureKeepsItsExactSessionFault()
        {
            Serve((server, page) =>
            {
                const string query = "native-query-that-must-not-be-retained";
                ProviderOperationOutcome denied = page.Page.Execute(CommandIntent.Navigate,
                    server.Origin + "/not-permitted?private=" + query, null, LoopbackProviderPage.Cut(LoopbackProviderPage.Budget),
                    CancellationToken.None);
                Assert.Equal(0, Count(server, "/not-permitted"));
                //◇ CiteReliedOnFact:
                //◇   Source:     Pinned provider classification after an SDK call was dispatched.
                //◇   Fact:       An aborted navigation leaves its SDK effect uncertain; the policy fault is separate.
                Assert.Equal(ProviderOperationStatus.CompletionUnknown, denied.Status);
                Assert.False(denied.DeliveryObserved);
                page.Page.Execute(CommandIntent.Navigate, server.Origin + "/second-denial", null,
                    LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None);
                //◆ Invariant: The error document need not have a readable body. A completed viewport change is the
                //◆            native-success control for the independent, retained policy fault.
                ProviderOperationOutcome next = page.Page.Execute(CommandIntent.ConfigureViewport, null, "800x600",
                    LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Failed, next.Status);
                Assert.True(next.DeliveryObserved);
                Assert.Equal("response-profile:denied-request", next.ProviderCode);
                ResponsePolicyClosure closed = page.Provider.CloseResponsePolicy();
                Assert.Equal(ResponsePolicyClosureKind.Fault, closed.Kind);
                Assert.Equal("exec-loopback", closed.FirstFault.Session.ExecutionId);
                Assert.Equal("session-1", closed.FirstFault.Session.SessionId);
                Assert.Equal("GET", closed.FirstFault.Method);
                Assert.Equal(server.Origin + "/not-permitted?private=" + query, closed.FirstFault.Address);
                SessionDiagnosticsReading diagnostics = page.Provider.ReadSessionDiagnostics(0);
                SessionDiagnosticEvent first = Assert.Single(diagnostics.Events,
                    item => item.Kind == "response-profile.denied");
                Assert.Equal("GET " + server.Origin + "/not-permitted", first.Message);
                Assert.Equal(closed.FirstFault.Session.SessionId, first.Session.SessionId);
                Assert.Equal(closed.FirstFault.Session.Occurrence, first.Session.Occurrence);
                Assert.Equal(closed.FirstFault.Observed.ClockDomain, first.Observed.ClockDomain);
                Assert.Equal(closed.FirstFault.Observed.ReceiptTick, first.Observed.ReceiptTick);
                Assert.DoesNotContain(diagnostics.Events, item => item.Message != null && item.Message.Contains(query));
                Assert.Equal(first.Sequence, Assert.Single(page.Provider.ReadSessionDiagnostics(0).Events,
                    item => item.Kind == "response-profile.denied").Sequence);
                Assert.DoesNotContain(page.Provider.ReadSessionDiagnostics(diagnostics.LastSequence).Events,
                    item => item.Kind == "response-profile.denied");
                Assert.Same(closed, page.Provider.CloseResponsePolicy());
            });
        }

        //◆ Scope:
        //◆   Covers:     A real full session-text quota, absent optional denial detail, retained policy fault and
        //◆               ordinary provider/Job cleanup. Drops can also include the browser's own network-error text.
        //◆   Excludes:   Exact attribution of each drop and the runtime's independently proved ending authority.
        [Fact]
        public void AFullSessionTextBudget_KeepsThePolicyFault_WhenItsOptionalDetailCannotBeRetained()
        {
            Serve((server, page) =>
            {
                ProviderOperationOutcome flooded = page.Page.Execute(CommandIntent.ActivateTarget, "#flood", null,
                    LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, flooded.Status);
                Assert.True(Within(() => page.Provider.ReadSessionDiagnostics(0).Received >= 4100));
                SessionDiagnosticsReading before = page.Provider.ReadSessionDiagnostics(0);
                Assert.True(before.Dropped > 0);
                Assert.Equal(4096, before.Events.Length);
                page.Page.Execute(CommandIntent.Navigate, server.Origin + "/not-permitted", null,
                    LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None);
                Assert.True(Within(() => NoRouteCallback(page)));
                SessionDiagnosticsReading after = page.Provider.ReadSessionDiagnostics(0);
                Assert.True(after.Received > before.Received);
                Assert.True(after.Dropped > before.Dropped);
                Assert.DoesNotContain(after.Events, item => item.Kind == "response-profile.denied");
                Assert.Equal(0, Count(server, "/not-permitted"));
                Assert.Equal(ResponsePolicyClosureKind.Fault, page.Provider.CloseResponsePolicy().Kind);
            }, html: server => "<!doctype html><link rel='icon' href='data:,'><button id='flood' onclick=\""
                + "for(var i=0;i<4100;i++)console.log('quota '+i);\">fill</button>");
        }

        private static ProviderOperationOutcome Check(LoopbackProviderPage page, string path)
        { return page.Page.Execute(CommandIntent.CheckHttpStatus, path, null,
            LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None); }

        private static int Count(LoopbackHttpServer server, string path)
        { return server.Requests().Count(request => request.Path == path); }

        [Fact]
        public void BlockedSocket_AllowsHttpFallback_WithFrozenHeaderBodyAndCookie_AndConfiguredWatchProvenance()
        {
            Serve((server, page) =>
            {
                MonotonicCut cut = LoopbackProviderPage.Cut(LoopbackProviderPage.Budget);
                ProviderOperationOutcome action = page.Page.Execute(CommandIntent.ActivateTarget, "#load", null, cut,
                    CancellationToken.None, new ProviderRequestWatch("GET", server.Origin, "/api", TimeSpan.FromSeconds(1)));
                Assert.Equal(0, Count(server, "/socket"));
                Assert.Equal(0, Count(server, "/api"));
                Assert.Equal(ProviderOperationStatus.Completed, action.Status);
                Assert.Equal(1, action.Requests.Matches);
                Assert.True(action.Requests.Responded);
                Assert.Equal(202, action.Requests.Status);
                Assert.Equal("configured-mock-status-observed", action.Requests.ResponseProfile.Stage);
                ProviderObservation value = page.Page.Observe(
                    new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty),
                    "#fallback", cut, CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, value.Status);
                Assert.Equal("1008 202 frozen frozen-header native=frozen",
                    Assert.Single(Assert.Single(value.Details).Cells).ProtectedObserved);
                Assert.Equal(ResponsePolicyClosureKind.Closed, page.Provider.CloseResponsePolicy().Kind);
            }, server => "<html><head><link rel='icon' href='data:,'></head><body><p id='value'>frozen page</p>"
                + "<button id='load' onclick=\"const socket=new WebSocket('"
                + server.Origin.Replace("http://", "ws://") + "/socket');socket.onclose=async event=>{"
                + "const response=await fetch('/api');const body=await response.text();"
                + "document.getElementById('fallback').textContent=event.code+' '+response.status+' '+body+' '"
                + "+response.headers.get('X-Mega')+' '+document.cookie;};\">load</button>"
                + "<p id='fallback'>pending</p></body></html>");
        }

        [Fact]
        public void DelayedBrowserReply_OutlivesTheWatchingRow_WhileTheNextActionProgressesAndTheReplyLaterArrives()
        {
            var clock = new ResponseDelayClock(4000);
            clock.Delay.Release();
            Serve((server, page) =>
            {
                clock.Arm();
                ProviderOperationOutcome row = StartDelayed(page, server);
                clock.Delay.AwaitEntered();
                Assert.Equal(ProviderOperationStatus.Completed, row.Status);
                Assert.Equal(1, row.Requests.Matches);
                Assert.False(row.Requests.Responded);
                Assert.Equal("pending", Read(page, "#answer"));
                Assert.Equal(ProviderOperationStatus.Completed, page.Page.Execute(CommandIntent.ActivateTarget,
                    "#next", null, LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None).Status);
                Assert.Equal("next action", Read(page, "#progress"));
                Assert.Equal("pending", Read(page, "#answer"));
                Assert.True(Within(() => Read(page, "#answer") == "202 frozen"), "delayed reply never reached the page");
                Assert.Equal(0, Count(server, "/api"));
                Assert.Equal(ResponsePolicyClosureKind.Closed, page.Provider.CloseResponsePolicy().Kind);
            }, server => DelayedPage, delay: 4000, clock: clock);
        }

        [Fact]
        public void DelayedBrowserReply_DrainsWhenItsPolicyContextOrOwnedBrowserCloses_WithoutWaitingForItsDelay()
        {
            foreach (string close in new[] { "policy", "context", "browser" })
            {
                var clock = new ResponseDelayClock(57321);
                clock.Delay.Release();
                Serve((server, page) =>
                {
                    clock.Arm();
                    Assert.Equal(ProviderOperationStatus.Completed, StartDelayed(page, server).Status);
                    clock.Delay.AwaitEntered();
                    Assert.Equal("pending", Read(page, "#answer"));
                    if (close == "policy")
                        Assert.Equal(ResponsePolicyClosureKind.Closed, page.Provider.CloseResponsePolicy().Kind);
                    else if (close == "context")
                        Assert.Equal(ProviderStatus.Done, page.Page.Close(
                            LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None).Status);
                    else
                    {
                        page.Launcher.KillRoot();
                        Assert.True(page.Launcher.RootExited, "the exact launched Chrome did not exit");
                    }
                    Assert.True(Within(() => NoRouteCallback(page)), close + " left the delayed callback acting");
                    Assert.Equal(0, Count(server, "/api"));
                    page.Dispose();
                }, server => DelayedPage, delay: 57321, clock: clock);
            }
        }

        [Fact]
        public void PolicyClosure_DuringAChosenRepliesDelay_CancelsItBeforeAnyNativeFulfillment()
        {
            var clock = new ResponseDelayClock(57321);
            try
            {
                Serve((server, page) =>
                {
                    Assert.NotNull(page.Relay);
                    int before = page.Relay.Sent("Fetch.fulfillRequest");
                    Assert.True(before > 0, "the native transport probe never saw the initial mock page fulfillment");
                    clock.Arm();
                    var action = new Background<ProviderOperationOutcome>(() => StartDelayed(page, server));
                    ResponsePolicyClosure closed = null;
                    ProviderOperationOutcome row = null;
                    Exception failure = null;
                    try
                    {
                        clock.Delay.AwaitEntered();
                        closed = page.Provider.CloseResponsePolicy();
                    }
                    catch (Exception error) { failure = error; }
                    finally
                    {
                        clock.Delay.Release();
                        try { row = action.Result(); }
                        catch (Exception error) { failure = failure == null ? error : new AggregateException(failure, error); }
                    }
                    if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
                    Assert.Equal(ResponsePolicyClosureKind.Closed, closed.Kind);
                    Assert.Equal(ProviderOperationStatus.Completed, row.Status);
                    Assert.True(Within(() => NoRouteCallback(page)), "the released callback did not leave");
                    Assert.Equal(before, page.Relay.Sent("Fetch.fulfillRequest"));
                    Assert.Equal("pending", Read(page, "#answer"));
                    Assert.Equal(0, Count(server, "/api"));
                    //◆ Invariant: The no-send observation precedes retirement, which could otherwise mask a late send.
                    page.Dispose();
                }, server => DelayedPage, delay: 57321, clock: clock, relay: true);
            }
            finally { clock.Delay.Release(); }
        }

        [Fact]
        public void ProfiledGet_RespectsItsCutWithdrawalAndClosedAdmission_AndOnlyAnExplicitLiveGrantReachesTheBackend()
        {
            var clock = new ResponseDelayClock(4000);
            clock.Delay.Release();
            Serve((server, page) =>
            {
                ProviderOperationOutcome expired = page.Page.Execute(CommandIntent.CheckHttpStatus, "/api", null,
                    LoopbackProviderPage.Cut(TimeSpan.FromMilliseconds(100)), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Expired, expired.Status);
                Assert.Equal("response-profile:GET-not-observed", expired.ProviderCode);
                Assert.False(expired.DeliveryObserved);
                Assert.Null(expired.Checked);
                using (var cancelled = new CancellationTokenSource())
                {
                    clock.Arm();
                    var pending = new Background<ProviderOperationOutcome>(() => page.Page.Execute(
                        CommandIntent.CheckHttpStatus, "/api", null,
                        LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), cancelled.Token));
                    ProviderOperationOutcome withdrawn = null;
                    Exception failure = null;
                    var afterWithdrawal = new Stopwatch();
                    try { clock.Delay.AwaitEntered(); }
                    catch (Exception error) { failure = error; }
                    finally
                    {
                        afterWithdrawal.Start();
                        cancelled.Cancel();
                        try { withdrawn = pending.Result(); }
                        catch (Exception error) { failure = failure == null ? error : new AggregateException(failure, error); }
                        afterWithdrawal.Stop();
                    }
                    if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
                    Assert.Equal(ProviderOperationStatus.CompletionUnknown, withdrawn.Status);
                    Assert.Equal("response-profile:GET-not-observed", withdrawn.ProviderCode);
                    Assert.False(withdrawn.DeliveryObserved);
                    Assert.True(afterWithdrawal.Elapsed < TimeSpan.FromSeconds(2),
                        "withdrawal waited for the four-second fake instead of ending its wait");
                }
                Assert.Equal(0, Count(server, "/api"));
                Assert.Equal(ResponsePolicyClosureKind.Closed, page.Provider.CloseResponsePolicy().Kind);
                ProviderOperationOutcome closed = Check(page, "/api");
                Assert.Equal(ProviderOperationStatus.Failed, closed.Status);
                Assert.Equal("response-profile:GET-not-admitted", closed.ProviderCode);
                Assert.Equal(0, Count(server, "/api"));
            }, delay: 4000, clock: clock);
            Serve((server, page) =>
            {
                ProviderOperationOutcome denied = Check(page, "/not-permitted");
                Assert.Equal(ProviderOperationStatus.Failed, denied.Status);
                Assert.Equal("response-profile:GET-not-admitted", denied.ProviderCode);
                Assert.Equal(0, Count(server, "/not-permitted"));
                Assert.Equal(ResponsePolicyClosureKind.Fault, page.Provider.CloseResponsePolicy().Kind);
            });
            Serve((server, page) =>
            {
                ProviderOperationOutcome live = Check(page, "/live");
                Assert.Equal(203, live.Checked.Status);
                Assert.Equal("permitted-live-status-observed", live.Checked.ResponseProfile.Stage);
                Assert.Equal(1, Count(server, "/live"));
                Assert.Equal(ResponsePolicyClosureKind.Closed, page.Provider.CloseResponsePolicy().Kind);
                ProviderOperationOutcome closed = Check(page, "/live");
                Assert.Equal(ProviderOperationStatus.Failed, closed.Status);
                Assert.Equal("response-profile:GET-not-admitted", closed.ProviderCode);
                Assert.Equal(1, Count(server, "/live"));
            }, live: true);
        }

        private const string DelayedPage = "<html><head><link rel='icon' href='data:,'></head><body>"
            + "<button id='load' onclick=\"fetch('/api').then(async r=>{document.getElementById('answer').textContent="
            + "r.status+' '+await r.text();}).catch(()=>{});\">load</button><p id='answer'>pending</p>"
            + "<button id='next' onclick=\"document.getElementById('progress').textContent='next action';\">next</button>"
            + "<p id='progress'>not started</p></body></html>";

        private static ProviderOperationOutcome StartDelayed(LoopbackProviderPage page, LoopbackHttpServer server)
        { return page.Page.Execute(CommandIntent.ActivateTarget, "#load", null,
            LoopbackProviderPage.Cut(TimeSpan.FromSeconds(2)), CancellationToken.None,
            new ProviderRequestWatch("GET", server.Origin, "/api", TimeSpan.FromMilliseconds(350))); }

        private static string Read(LoopbackProviderPage page, string target)
        {
            ProviderObservation value = page.Page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent,
                null, null, ImmutableArray<string>.Empty), target, LoopbackProviderPage.Cut(LoopbackProviderPage.Budget),
                CancellationToken.None);
            Assert.Equal(ProviderOperationStatus.Completed, value.Status);
            return Assert.Single(Assert.Single(value.Details).Cells).ProtectedObserved;
        }

        //◆ BoundInference:
        //◆   From:       The existing provider diagnosis's callback count.
        //◆   Warrants:   No route callback acts at this observation. Native exit is separately proved by Dispose.
        private static bool NoRouteCallback(LoopbackProviderPage page)
        { return page.Provider.ReadRetirementDiagnosis().Contains("; callbacks 0;"); }

        private static bool Within(Func<bool> condition)
        {
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);
            while (!condition())
            {
                if (DateTime.UtcNow >= deadline) return false;
                Thread.Sleep(20);
            }
            return true;
        }

        private static void Serve(Action<LoopbackHttpServer, LoopbackProviderPage> body,
            Func<LoopbackHttpServer, string> html = null, int delay = 0, bool live = false, TimeProvider clock = null,
            bool relay = false, Func<string, string> rules = null)
        {
            LoopbackProviderPage.Serve(server =>
            {
                server.Answer("/page", new LoopbackHttpAnswer(200,
                    "<html><head><link rel='icon' href='data:,'></head><body id='value'>real page</body></html>", "text/html"));
                server.Answer("/api", new LoopbackHttpAnswer(203, "real answer", "text/plain"));
                server.Answer("/live", new LoopbackHttpAnswer(203, "live answer", "text/plain"));
                server.Answer("/not-permitted", new LoopbackHttpAnswer(200, "unauthorized sentinel", "text/plain"));
            }, server => server.Origin + "/page", body, server =>
            {
                ResponseProfile frozen = null;
                ResponseProfileFileCase.Run(files =>
                {
                    string origin = server.Origin;
                    files.Text("native.json", "{\"version\":1,\"liveHosts\":[" + (live ? "\"127.0.0.1\"" : "") + "],\"rules\":["
                        + "{\"id\":\"page\",\"method\":\"GET\",\"url\":\"" + origin + "/page\",\"status\":200,"
                        + "\"headers\":{\"Content-Type\":\"text/html\"},\"bodyFile\":\"page.html\"},"
                        + "{\"id\":\"api\",\"method\":\"GET\",\"url\":\"" + origin + "/api\",\"status\":202,"
                        + "\"headers\":{\"X-Mega\":\"frozen-header\",\"Set-Cookie\":\"native=frozen; Path=/; SameSite=Lax\"},"
                        + "\"body\":\"frozen\",\"delayMs\":" + delay + "},"
                        + "{\"id\":\"icon\",\"method\":\"GET\",\"url\":\"" + origin + "/favicon.ico\",\"status\":204,\"body\":\"\"}"
                        + (rules == null ? "" : "," + rules(origin)) + "]}");
                    files.Text("page.html", html == null ?
                        "<html><head><link rel='icon' href='data:,'></head><body id='value'>frozen page</body></html>"
                        : html(server));
                    ResponseProfileReadAnswer captured = files.Reader(TimeProvider.System).Read(files.Root, "native",
                        new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(10)), CancellationToken.None);
                    Assert.Equal(ResponseProfileReadStatus.Frozen, captured.Status);
                    frozen = captured.Profile;
                });
                //◆ Invariant:    Files are removed before opening the page; handlers can use only frozen bytes.
                return frozen;
            }, clock, relay);
        }
    }
}
