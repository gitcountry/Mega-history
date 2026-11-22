//◆ Scope: Prove frozen browser and API replies against a real sentinel backend with exact provider and Job cleanup.
using System;
using System.Collections.Immutable;
using System.Linq;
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
    //◆   Excludes:   Script transport, durable ending, held-delay races, receiving load and shipping process custody.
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
        public void UnmatchedDocument_AbortsBeforeTheBackend_AndClosureKeepsItsExactSessionFault()
        {
            Serve((server, page) =>
            {
                ProviderOperationOutcome denied = page.Page.Execute(CommandIntent.Navigate,
                    server.Origin + "/not-permitted", null, LoopbackProviderPage.Cut(LoopbackProviderPage.Budget),
                    CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Failed, denied.Status);
                Assert.Equal(0, Count(server, "/not-permitted"));
                ResponsePolicyClosure closed = page.Provider.CloseResponsePolicy();
                Assert.Equal(ResponsePolicyClosureKind.Fault, closed.Kind);
                Assert.Equal("exec-loopback", closed.FirstFault.Session.ExecutionId);
                Assert.Equal("session-1", closed.FirstFault.Session.SessionId);
                Assert.Equal("GET", closed.FirstFault.Method);
                Assert.Equal(server.Origin + "/not-permitted", closed.FirstFault.Address);
                Assert.Same(closed, page.Provider.CloseResponsePolicy());
            });
        }

        private static ProviderOperationOutcome Check(LoopbackProviderPage page, string path)
        { return page.Page.Execute(CommandIntent.CheckHttpStatus, path, null,
            LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None); }

        private static int Count(LoopbackHttpServer server, string path)
        { return server.Requests().Count(request => request.Path == path); }

        private static void Serve(Action<LoopbackHttpServer, LoopbackProviderPage> body)
        {
            LoopbackProviderPage.Serve(server =>
            {
                server.Answer("/page", new LoopbackHttpAnswer(200,
                    "<html><head><link rel='icon' href='data:,'></head><body id='value'>real page</body></html>", "text/html"));
                server.Answer("/api", new LoopbackHttpAnswer(203, "real answer", "text/plain"));
                server.Answer("/not-permitted", new LoopbackHttpAnswer(200, "unauthorized sentinel", "text/plain"));
            }, server => server.Origin + "/page", body, server =>
            {
                ResponseProfile frozen = null;
                ResponseProfileFileCase.Run(files =>
                {
                    string origin = server.Origin;
                    files.Text("native.json", "{\"version\":1,\"liveHosts\":[],\"rules\":["
                        + "{\"id\":\"page\",\"method\":\"GET\",\"url\":\"" + origin + "/page\",\"status\":200,"
                        + "\"headers\":{\"Content-Type\":\"text/html\"},\"bodyFile\":\"page.html\"},"
                        + "{\"id\":\"api\",\"method\":\"GET\",\"url\":\"" + origin + "/api\",\"status\":202,\"body\":\"frozen\"},"
                        + "{\"id\":\"icon\",\"method\":\"GET\",\"url\":\"" + origin + "/favicon.ico\",\"status\":204,\"body\":\"\"}]}");
                    files.Text("page.html",
                        "<html><head><link rel='icon' href='data:,'></head><body id='value'>frozen page</body></html>");
                    ResponseProfileReadAnswer captured = files.Reader(TimeProvider.System).Read(files.Root, "native",
                        new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(10)), CancellationToken.None);
                    Assert.Equal(ResponseProfileReadStatus.Frozen, captured.Status);
                    frozen = captured.Profile;
                });
                //◆ Invariant:    Files are removed before opening the page; handlers can use only frozen bytes.
                return frozen;
            });
        }
    }
}
