//◆ Scope: Check issue-free answer observation, schema verdicts and withdrawal in the exact provider page.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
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

        [Fact]
        public void CheckAnswer_MatchingStatusCannotPassWhenTheNamedComparisonIsUnavailable()
        {
            PageLifecycleWorld world = _resources.World();
            var page = new ScriptedPage(world.Log, "page");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            page.OnExecute = call => new ProviderOperationOutcome(ProviderOperationStatus.Completed, false, null,
                ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed,
                checkedStatus: new HttpStatusCheckFacts("https://page.example", 200, serverAdmissionId: "send-1",
                    schema: new AnswerSchemaVerdict(AnswerSchemaStatus.ContractUnavailable, null)));

            EffectFacts Compare(string expected) => world.Pages.Perform(new PerformRequest(session,
                CommandIntent.CheckAnswer, null, "", ImmutableArray.Create(expected, "orders"), null,
                TimeSpan.Zero, world.Cut(PageLifecycleWorld.Budget), BrowserReadSelection.None, singleObservation: true),
                CancellationToken.None);

            EffectFacts equal = Compare("200");
            Assert.Equal(ObjectiveResultKind.Unobservable, equal.Conclusion);
            Assert.True(Assert.Single(equal.Details[0].Cells).Matched);
            Assert.Equal("schema-contract-unavailable", equal.Details[1].Stage);
            Assert.Equal(ObjectiveResultKind.Failed, Compare("204").Conclusion);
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
                server.Answer("/prior", new LoopbackHttpAnswer(202, "{}"));
                server.Answer("/held", new LoopbackHttpAnswer(201, "late", gate: held));
            }, server => server.Origin + "/page", (server, provider) =>
            {
                ProviderOperationOutcome Send(string path, string id, CancellationToken token)
                {
                    return provider.Page.Execute(CommandIntent.SendRequest, path, null,
                        LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), token,
                        serverMethod: ServerRequestMethod.Get, serverAdmissionId: id);
                }
                ProviderOperationOutcome established = Send("/prior", "prior", CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, established.Status);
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

        [Fact]
        public void NamedAnswer_RejectsUnsafeInput_AndSeparatesUnavailableFromObservedMismatch()
        {
            const string contract = "{\"type\":\"object\",\"properties\":{\"count\":{\"type\":\"number\",\"enum\":[0]}}}";
            LoopbackProviderPage.Serve(server =>
            {
                server.Answer("/page", new LoopbackHttpAnswer(200, "<p>page</p>", "text/html"));
                server.Answer("/wide", new LoopbackHttpAnswer(200, new string('b', 256 * 1024 + 1)));
                server.Answer("/duplicate", new LoopbackHttpAnswer(200, "{\"count\":0,\"\\u0063ount\":1}"));
                server.Answer("/precision", new LoopbackHttpAnswer(200, "{\"count\":1e-400}"));
                server.Answer("/valid", new LoopbackHttpAnswer(200,
                    "{\"count\":0,\"additionalProperties\":\"answer-key-value\",\"unmentioned\":1e-400}"));
                server.Answer("/items", new LoopbackHttpAnswer(200, "{\"values\":[1,\"wrong\"]}"));
                server.Answer("/empty", new LoopbackHttpAnswer(200, ""));
                server.Answer("/syntax", new LoopbackHttpAnswer(200, "{"));
                server.Answer("/deep", new LoopbackHttpAnswer(200,
                    "{\"deep\":" + new string('[', 24) + "0" + new string(']', 24) + "}"));
                server.Answer("/numbers", new LoopbackHttpAnswer(200, "{\"id\":1234567890123456789,\"ratio\":0.30000000000000004}"));
                server.Answer("/not-integral", new LoopbackHttpAnswer(200, "{\"id\":1.00000000000000000000000000001}"));
                server.Answer("/other-schema", new LoopbackHttpAnswer(200, "{\"type\":\"object\"}"));
            }, server => server.Origin + "/page", (server, provider) =>
            {
                void Send(string path)
                {
                    ProviderOperationOutcome sent = provider.Page.Execute(CommandIntent.SendRequest, path, null,
                        LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None,
                        serverMethod: ServerRequestMethod.Get, serverAdmissionId: path);
                    Assert.Equal(ProviderOperationStatus.Completed, sent.Status);
                }
                AnswerSchemaVerdict Check(string schema)
                {
                    var capture = new AnswerSchemaCapture(ImmutableArray.Create(Encoding.UTF8.GetBytes(schema)), "source-hash");
                    ProviderOperationOutcome observed = provider.Page.Execute(CommandIntent.CheckAnswer, null, null,
                        LoopbackProviderPage.Cut(LoopbackProviderPage.Budget), CancellationToken.None, answerSchema: capture);
                    Assert.Equal(ProviderOperationStatus.Completed, observed.Status);
                    Assert.Equal(200, observed.Checked.Status);
                    return observed.Checked.Schema;
                }

                Send("/wide");
                Assert.Equal(AnswerSchemaStatus.BodyTooLarge, Check(contract).Status);
                Send("/duplicate");
                Assert.Equal(AnswerSchemaStatus.InvalidJson, Check(contract).Status);
                Send("/precision");
                Assert.Equal(AnswerSchemaStatus.EvaluationUnavailable, Check(contract).Status);
                Send("/empty");
                Assert.Equal(AnswerSchemaStatus.InvalidJson, Check(contract).Status);
                Send("/syntax");
                Assert.Equal(AnswerSchemaStatus.InvalidJson, Check(contract).Status);
                Send("/deep");
                Assert.Equal(AnswerSchemaStatus.EvaluationUnavailable, Check(contract).Status);
                Send("/valid");
                AnswerSchemaVerdict valid = Check("\uFEFF" + contract);
                Assert.Equal(AnswerSchemaStatus.Evaluated, valid.Status);
                Assert.Equal(AnswerSchemaViolation.None, valid.Violations);
                Assert.Equal(AnswerSchemaViolation.Type, Check("{\"type\":\"object\",\"properties\":{"
                    + "\"additionalProperties\":{\"type\":\"integer\"}}}").Violations);
                Assert.Equal(AnswerSchemaStatus.InvalidContract, Check("{\"properties\":{\"count\":{\"type\":\"number\"}}}").Status);
                Assert.Equal(AnswerSchemaStatus.InvalidContract,
                    Check("{\"type\":\"object\",\"$ref\":\"" + server.Origin + "/other-schema\"}").Status);
                Assert.Equal(AnswerSchemaStatus.InvalidContract, Check("{\"type\":\"object\",\"type\":\"object\"}").Status);
                Assert.Equal(AnswerSchemaStatus.InvalidContract, Check("{\"type\":\"object\",\"format\":\"unknown\"}").Status);
                Assert.Equal(AnswerSchemaStatus.InvalidContract, Check("{\"type\":\"object\",\"properties\":{"
                    + "\"count\":{\"type\":\"number\",\"enum\":[1e-400]}}}").Status);
                Assert.Equal(AnswerSchemaViolation.Additional,
                    Check(contract.Insert(1, "\"additionalProperties\":false,")).Violations);
                Assert.DoesNotContain(server.Requests(), request => request.Path == "/other-schema");

                Send("/items");
                AnswerSchemaVerdict items = Check("{\"type\":\"object\",\"properties\":{"
                    + "\"values\":{\"type\":\"array\",\"items\":{\"type\":\"integer\"}}}}");
                Assert.Equal(AnswerSchemaStatus.Evaluated, items.Status);
                Assert.Equal(AnswerSchemaViolation.Type, items.Violations);

                const string numeric = "{\"type\":\"object\",\"properties\":{"
                    + "\"id\":{\"type\":\"integer\"},\"ratio\":{\"type\":\"number\"}}}";
                Send("/numbers");
                AnswerSchemaVerdict normal = Check(numeric);
                Assert.Equal(AnswerSchemaStatus.Evaluated, normal.Status);
                Assert.Equal(AnswerSchemaViolation.None, normal.Violations);
                Send("/not-integral");
                Assert.Equal(AnswerSchemaStatus.EvaluationUnavailable, Check(numeric).Status);
            });
        }
    }
}
