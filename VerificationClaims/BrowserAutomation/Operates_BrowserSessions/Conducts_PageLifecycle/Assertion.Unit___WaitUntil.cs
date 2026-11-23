//◆ Scope: Check wait observation ordering, withdrawal, and the authority, budget and outcomes of refreshes.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class WaitUntilTest : IDisposable
    {
        private readonly PageLifecycleCaseResources _resources = new PageLifecycleCaseResources();
        public void Dispose() { _resources.Dispose(); }

        [Fact]
        public void Wait_RechecksFailureAfterReadinessSpansAnObservedRedraw()
        {
            PageLifecycleWorld world = _resources.World();
            var page = new ScriptedPage(world.Log, "page");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var order = new List<string>();
            page.OnObserve = read =>
            {
                order.Add(read.Target);
                return Observed(read.Target, order.Count > 1);
            };

            EffectFacts result = world.Pages.Perform(Request(world, session, "#ready", "#failure", null), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Failed, result.Conclusion);
            Assert.Equal("wait-until:failure-visible", result.ProviderCode);
            Assert.Equal(new[] { "#failure", "#ready", "#failure" }, order);
            Assert.False(Assert.Single(result.Polls).Satisfied);
        }

        [Fact]
        public void Wait_WithdrawnAfterAReadyReadKeepsTheConclusionUnknown()
        {
            PageLifecycleWorld world = _resources.World();
            var page = new ScriptedPage(world.Log, "page");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            using (var withdrawal = new CancellationTokenSource())
            {
                page.OnObserve = read =>
                {
                    withdrawal.Cancel();
                    return Observed(read.Target, true);
                };
                EffectFacts result = world.Pages.Perform(Request(world, session, "#ready", null, null), withdrawal.Token);
                Assert.Equal(EffectStatus.CompletionUnknown, result.Status);
                Assert.Null(result.Conclusion);
                Assert.Empty(result.Polls);
            }
        }

        [Fact]
        public void Wait_WithAnExistingRefreshIssuanceDoesNotRunAgain()
        {
            PageLifecycleWorld world = _resources.World();
            var page = new ScriptedPage(world.Log, "page") { RefreshAddress = "https://page.example/status" };
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            int providerCalls = 0;
            page.OnExecute = _ => { providerCalls++; return null; };
            page.OnObserve = _ => { providerCalls++; return null; };
            world.Record.Answer = IssueStatus.ExistingIssuance;

            EffectFacts result = world.Pages.Perform(Request(world, session, "#ready", null, TimeSpan.FromSeconds(1)), CancellationToken.None);
            Assert.Equal(EffectStatus.NotStarted, result.Status);
            Assert.Equal(IssueStatus.ExistingIssuance, result.IssueAnswer);
            Assert.Equal(0, providerCalls);
        }

        [Fact]
        public void Wait_ContinuesAfterOneExpiredRefresh_AndReportsItWhenTheNextRefreshMakesReady()
        {
            PageLifecycleWorld world = _resources.World();
            var page = new ScriptedPage(world.Log, "page") { RefreshAddress = "https://page.example/status?q=1" };
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var refreshes = new List<PageCall>();
            page.OnExecute = call =>
            {
                refreshes.Add(call);
                return ScriptedPage.Outcome(refreshes.Count == 1
                    ? ProviderOperationStatus.Expired : ProviderOperationStatus.Completed, true);
            };
            page.OnObserve = read => Observed(read.Target, refreshes.Count == 2);
            TimeSpan period = TimeSpan.FromSeconds(1);
            PerformRequest request = Request(world, session, "#ready", null, period);
            var wait = new Background<EffectFacts>(() => world.Pages.Perform(request, CancellationToken.None));
            world.Clock.AwaitArmed(request.PollInterval, 1);
            world.Clock.Advance(period);
            world.Clock.AwaitArmed(request.PollInterval, 2);
            world.Clock.Advance(period);

            EffectFacts result = wait.Result();
            Assert.Equal(ObjectiveResultKind.Succeeded, result.Conclusion);
            Assert.Equal(2, refreshes.Count);
            Assert.All(refreshes, call =>
            {
                Assert.Equal(CommandIntent.Navigate, call.Intent);
                Assert.Equal(page.RefreshAddress, call.Target);
                Assert.Equal(period, call.Cut.Bound);
            });
            CommandDetail observed = Assert.Single(result.Details.Where(detail => detail.Identity == "wait-refresh"));
            Assert.Equal(new[] { "2", "1" }, observed.Cells.Select(cell => cell.ProtectedObserved));
        }

        [Fact]
        public void Wait_RefreshUsesTheRemainingCut_AndExpiryAdmitsNoLaterObservation()
        {
            PageLifecycleWorld world = _resources.World();
            var page = new ScriptedPage(world.Log, "page") { RefreshAddress = "https://page.example/status" };
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            int observations = 0;
            var refreshBounds = new List<TimeSpan>();
            page.OnObserve = read => Observed(read.Target, ++observations > 1);
            page.OnExecute = call =>
            {
                refreshBounds.Add(call.Cut.Bound);
                world.Clock.Advance(call.Cut.Bound);
                return ScriptedPage.Outcome(ProviderOperationStatus.Expired, true);
            };
            PerformRequest request = Request(world, session, "#ready", null, TimeSpan.FromSeconds(1));
            var wait = new Background<EffectFacts>(() => world.Pages.Perform(request, CancellationToken.None));
            world.Clock.AwaitArmed(request.PollInterval, 1);
            world.Clock.Advance(TimeSpan.FromMilliseconds(2500));

            EffectFacts result = wait.Result();
            Assert.Equal(TimeSpan.FromMilliseconds(500), Assert.Single(refreshBounds));
            Assert.Equal(1, observations);
            Assert.True(result.BudgetExpired);
            Assert.Equal(ObjectiveResultKind.WaitExpired, result.Conclusion);
            Assert.Equal("wait-until:elapsed", result.ProviderCode);
        }

        private static PerformRequest Request(PageLifecycleWorld world, SessionRef session, string ready,
            string failure, TimeSpan? refresh)
        {
            var limit = TimeSpan.FromSeconds(3);
            return new PerformRequest(session, CommandIntent.WaitUntil, ready, "", ImmutableArray<string>.Empty,
                refresh.HasValue ? world.Attempt("wait") : null, TimeSpan.FromMilliseconds(50), world.Cut(limit),
                new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty),
                waitUntil: new WaitUntilOptions(limit, failure, refresh));
        }

        private static ProviderObservation Observed(string target, bool visible)
        {
            var detail = new CommandDetail(target, null, "observed", Disposition.Observed, null, ImmutableArray.Create(
                new ComparisonCell(0, "visibility", null, Disposition.Observed, visible ? "true" : "false", null, false)));
            return new ProviderObservation(ProviderOperationStatus.Completed, ImmutableArray.Create(detail),
                ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed, "read:observed");
        }
    }
}
