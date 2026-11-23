//◆ Scope: Check issue-free answer observation, oversized responses and withdrawal in the exact provider page.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class ServerAnswerTest : IDisposable
    {
        private readonly PageLifecycleCaseResources _resources = new PageLifecycleCaseResources();

        public void Dispose() { _resources.Dispose(); }

        [Fact]
        public void CheckAnswer_WithoutAnEstablishedAnswerIsUnobservableAndNeedsNoIssuance()
        {
            PageLifecycleWorld world = _resources.World();
            var page = new ScriptedPage(world.Log, "page");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            page.OnExecute = call => new ProviderOperationOutcome(ProviderOperationStatus.Completed, false, null,
                ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed);

            var request = new PerformRequest(session, CommandIntent.CheckAnswer, null, "",
                ImmutableArray.Create("200"), null, TimeSpan.Zero, world.Cut(PageLifecycleWorld.Budget),
                BrowserReadSelection.None, singleObservation: true);
            EffectFacts facts = world.Pages.Perform(request, CancellationToken.None);

            Assert.Equal(EffectStatus.Concluded, facts.Status);
            Assert.Equal(ObjectiveResultKind.Unobservable, facts.Conclusion);
            Assert.False(facts.DeliveryObserved);
            Assert.Null(facts.IssueAnswer);
            Assert.Equal("no-status", Assert.Single(facts.Details).Stage);
            Assert.Equal(CommandIntent.EstablishSession, Assert.Single(world.Record.Requests()).Actual.Intent);
        }
    }

    [Collection(RealChromeProviderCases.Name)]
    public sealed class ServerAnswerProviderTest
    {
        [Fact]
        public void WithdrawnServerSendLeavesNoAnswerAfterItsHeldResponseArrives()
        {
            LoopbackAnswerGate held = null;
            LoopbackProviderPage.Serve(server =>
            {
                held = server.CreateAnswerGate();
                server.Answer("/page", new LoopbackHttpAnswer(200, "<p>page</p>", "text/html"));
                server.Answer("/large", new LoopbackHttpAnswer(202, new string('b', 256 * 1024 + 1)));
                server.Answer("/held", new LoopbackHttpAnswer(201, "late", gate: held));
            }, server => server.Origin + "/page", (server, provider) =>
            {
                ProviderOperationOutcome Send(string path, string id, CancellationToken token)
                {
                    return provider.Page.Execute(CommandIntent.SendRequest, path, null,
                        LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), token,
                        serverMethod: ServerRequestMethod.Get, serverAdmissionId: id);
                }
                ProviderOperationOutcome established = Send("/large", "large", CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, established.Status);
                Assert.Equal("server-send:body-unavailable", established.ProviderCode);
                Assert.Equal(202, established.Checked.Status);
                using (var withdrawal = new CancellationTokenSource())
                {
                    Task<ProviderOperationOutcome> pending = Task.Run(() => Send("/held", "withdrawn", withdrawal.Token));
                    try
                    {
                        Assert.True(LoopbackProviderPage.AwaitLogged(server, "GET", "/held"));
                        Assert.False(pending.IsCompleted);
                        withdrawal.Cancel();
                        Assert.True(pending.Wait(TimeSpan.FromSeconds(10)));
                        Assert.Equal(ProviderOperationStatus.CompletionUnknown, pending.Result.Status);
                        Assert.Null(pending.Result.Checked);
                    }
                    finally { held.Release(); }
                }
                ProviderOperationOutcome check = provider.Page.Execute(CommandIntent.CheckAnswer, null, null,
                    LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, check.Status);
                Assert.Null(check.Checked);
                Assert.Single(server.Requests().Where(request => request.Path == "/held"));
            });
        }
    }
}
