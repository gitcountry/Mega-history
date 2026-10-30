// ◆ Unit cases for the PageLifecycle Protocol over its real OutstandingOperations and scripted neighbours; a Unit
//   result, never Box, Pair or real-browser proof.
using System;
using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class PageLifecycleUnitTest : IDisposable
    {
        private readonly PageLifecycleCaseResources _resources = new PageLifecycleCaseResources();
        private PageLifecycleWorld World() { return _resources.World(); }
        public void Dispose() { _resources.Dispose(); }
        [Fact]
        public void PageLifecycle_PartialOpenKeepsItsObservations_WithoutPublishingAPageOrBlockingANewSession()
        {
            var world = World();
            var received = world.Host.Now();
            var entry = new DiagnosticEntry("console.log", "partial setup", 3, received);
            world.Chrome.OnOpen = (cut, token) => ProviderStatus.Failed;
            world.Chrome.OpenDiagnostics = new ProviderDiagnostics(ImmutableArray.Create(entry), DiagnosticsCollection.Interrupted);
            SessionAnswer failed = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Failed, failed.Status);
            Assert.Equal(DiagnosticsCollection.Interrupted, failed.DiagnosticsCollection);
            Assert.Same(entry, Assert.Single(failed.Diagnostics));
            Assert.False(failed.DeliveryObserved);
            EffectFacts absent = world.Pages.Perform(world.Action(failed.Session, CommandIntent.ActivateTarget, "#never", null, "failed-page", Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.Refused, absent.Status);
            Assert.Equal(0, world.Log.Count("page1.Execute:ActivateTarget"));
            world.Chrome.OnOpen = null;
            world.Chrome.OpenDiagnostics = new ProviderDiagnostics(ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected);
            SessionAnswer next = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Established, next.Status);
            Assert.Equal(2, next.Session.Occurrence);
        }

        [Fact]
        public void PageLifecycle_MissingOpenAttachmentObservation_PreservesAnUnansweredInvocation()
        {
            var world = World();
            world.Chrome.OpenDiagnostics = null;
            SessionAnswer missing = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Null(missing);
            Assert.Equal(0, world.Log.Count("page1.Execute:Navigate"));
            // The arrangement's normal teardown still retires the actually returned page and operation activity.
        }

        [Fact]
        public void PageLifecycle_VisibilityComparesObservedFalseThenTrue_UnderOneOriginalCut()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            PerformRequest request = world.Read(session, CommandIntent.WaitCondition, "#present-but-hidden", ImmutableArray<string>.Empty, TimeSpan.FromMilliseconds(100), Budget);
            page.OnObserve = call =>
            {
                Assert.Same(request.ReadSelection, call.ReadSelection);
                Assert.Equal(BrowserReadKind.Visibility, call.ReadSelection.Kind);
                Assert.Equal(request.Cut, call.Cut);
                Assert.Equal(request.AuthoredTarget, call.Target);
                Assert.Null(call.Value);
                return ScriptedPage.Observation(ProviderOperationStatus.Completed, call.Index == 1 ? "false" : "true");
            };
            using (var stop = new CancellationTokenSource())
            {
                Background<EffectFacts> run = null;
                Exception failure = null;
                try
                {
                    run = new Background<EffectFacts>(() => world.Pages.Perform(request, stop.Token));
                    world.Clock.AwaitArmed(request.PollInterval, 1);
                    world.Clock.Advance(request.PollInterval);
                    EffectFacts facts = run.Result();
                    Assert.Equal(ObjectiveResultKind.Succeeded, facts.Conclusion);
                    Assert.Equal(2, facts.Polls.Length);
                    Assert.False(facts.Polls[0].Satisfied);
                    Assert.True(facts.Polls[1].Satisfied);
                    ComparisonCell compared = Assert.Single(Assert.Single(facts.Details).Cells);
                    Assert.Equal("true", compared.ProtectedExpected);
                    Assert.Equal("true", compared.ProtectedObserved);
                    Assert.True(compared.Matched);
                    Assert.Null(facts.Issuance);
                }
                catch (Exception primary) { failure = primary; }
                finally { failure = StopAndJoinVisibility(stop, run, failure); }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        [Fact]
        public void PageLifecycle_VisibilityCaseJoinsItsHeldPoll_WhenItsArrangementFailsBeforeAdvancingTime()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "false");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            PerformRequest request = world.Read(session, CommandIntent.WaitCondition, "#hidden", ImmutableArray<string>.Empty, TimeSpan.FromSeconds(1), Budget);
            var primary = new InvalidOperationException("author-selected arrange failure before time advance");
            using (var stop = new CancellationTokenSource())
            {
                Background<EffectFacts> run = null;
                Exception failure = null;
                try
                {
                    run = new Background<EffectFacts>(() => world.Pages.Perform(request, stop.Token));
                    world.Clock.AwaitArmed(request.PollInterval, 1);
                    throw primary;
                }
                catch (Exception found) { failure = found; }
                finally { failure = StopAndJoinVisibility(stop, run, failure); }
                Assert.Same(primary, failure);
                Assert.True(run.Finished);
                Assert.Equal(EffectStatus.CompletionUnknown, run.Result().Status);
            }
        }

        private static Exception StopAndJoinVisibility(CancellationTokenSource stop, Background<EffectFacts> run, Exception failure)
        {
            try { stop.Cancel(); }
            catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("visibility case and cancellation failed", failure, cleanup); }
            try { if (run != null) run.Result(); }
            catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("visibility case and join failed", failure, cleanup); }
            return failure;
        }
        private static readonly TimeSpan Budget = PageLifecycleWorld.Budget;

        private static ProcessRef Member(PageLifecycleWorld world, int pid)
        {
            return new ProcessRef(pid, new DateTimeOffset(2026, 10, 26, 0, 0, 1, TimeSpan.Zero), world.Scope);
        }

        private static BrowserBoundaryReading Losses(PageLifecycleWorld world, long after)
        {
            BrowserBoundaryReading reading = world.Pages.ReadBoundary(new ReadBoundaryRequest(world.Binding, after, world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(BoundaryReadingStatus.Read, reading.Status);
            return reading;
        }

        [Fact]
        public void PageLifecycle_OpensBlankPageAndAttachesCaptureBeforeNavigate_WhenFramesAreActive()
        {
            var world = World();
            world.ActivateFrames();
            ProcessRef member = Member(world, 4242);
            world.Chrome.Members = ImmutableArray.Create(member);
            SessionAnswer answer = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Established, answer.Status);
            Assert.Equal(new[] { "Open", "page1.Subscribe", "page1.Execute:Navigate" }, world.Log.Calls());
            Assert.Equal("session-1", answer.Session.SessionId);
            Assert.Equal(1, answer.Session.Occurrence);
            Assert.Equal("exec-1", answer.Session.ExecutionId);
            Assert.Equal(CaptureAttachment.Attached, answer.Capture);
            Assert.Same(member, Assert.Single(answer.Members));
            Assert.NotNull(answer.Started);
            Assert.NotNull(answer.Observed);
            Assert.True(answer.DeliveryObserved);
            Assert.True(answer.CompletionObserved);
            Assert.Equal(IssueStatus.FreshIssued, answer.Issuance);
            Assert.Equal("establish", answer.Issued.AttemptId);
            Assert.Equal(0, answer.EndedByLoss);
            Assert.Equal(BrowserRefusal.None, answer.Refusal);
            IssueRequest issued = Assert.Single(world.Record.Requests());
            Assert.Equal(CommandIntent.EstablishSession, issued.Actual.Intent);
            Assert.Equal("", issued.Actual.SessionId);
            Assert.Equal("https://start.example/login", issued.Actual.AuthoredTarget);
            Assert.Equal(ValueDigest.Of(ImmutableArray<string>.Empty), issued.Actual.ProtectedInputDigest);
            Assert.Same(answer.Session, world.Chrome.Opened(0).SubscribedSession);
            Assert.Same(world.Frames.Reading.Bounds, world.Chrome.Opened(0).SubscribedBounds);
            Assert.Equal("exec-1", Assert.Single(world.Frames.Reads()));
        }

        [Fact]
        public void PageLifecycle_NavigatesWithoutSubscribing_WhenFramesAreNotConfigured()
        {
            var world = World();
            SessionAnswer answer = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Established, answer.Status);
            Assert.Equal(CaptureAttachment.NotConfigured, answer.Capture);
            Assert.Equal(new[] { "Open", "page1.Execute:Navigate" }, world.Log.Calls());
        }

        [Fact]
        public void PageLifecycle_PerformsNothing_WhenEstablishmentIssuanceIsNotFresh()
        {
            var world = World();
            world.Record.Answer = IssueStatus.UncertainIssued;
            SessionAnswer answer = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.NotStarted, answer.Status);
            Assert.Equal(IssueStatus.UncertainIssued, answer.Issuance);
            Assert.Null(answer.Started);
            Assert.Null(answer.Session);
            Assert.Empty(world.Log.Calls());
            world.Record.Answer = IssueStatus.FreshIssued;
            Assert.Equal("session-1", world.Established().SessionId);
        }

        [Fact]
        public void PageLifecycle_AnswersFailedWithCompletionObserved_WhenNavigateSettlesAfterTheCut()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            page.OnExecute = call =>
            {
                world.Clock.Advance(Budget);
                return ScriptedPage.Outcome(ProviderOperationStatus.Completed, true);
            };
            world.Chrome.Prepare(page);
            SessionAnswer answer = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Failed, answer.Status);
            Assert.True(answer.CompletionObserved);
            Assert.True(answer.DeliveryObserved);
            Assert.NotNull(answer.Observed);
        }

        [Fact]
        public void PageLifecycle_NamesTheDisconnectAsEndedByLoss_WhenOpenAnswersClosed()
        {
            var world = World();
            world.Chrome.OnOpen = (cut, token) =>
            {
                world.Chrome.Disconnect(world.Host.Now());
                return ProviderStatus.Closed;
            };
            SessionAnswer answer = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Unknown, answer.Status);
            Assert.Equal(1, answer.EndedByLoss);
            Assert.False(answer.CompletionObserved);
            Assert.False(answer.DeliveryObserved);
            Assert.Equal(1, answer.Session.Occurrence);
            BrowserLoss loss = Assert.Single(Losses(world, 0).Losses);
            Assert.Equal(BrowserLossKind.ControlDisconnected, loss.Kind);
            Assert.Equal(1, loss.Sequence);
            Assert.Equal(answer.Session.SessionId, loss.Session.SessionId);
            Assert.Equal(ClosureScope.None, loss.ClosureScope);
        }

        [Fact]
        public void PageLifecycle_RefusesASecondActiveSession_WithoutIssuanceOrOpen()
        {
            var world = World();
            world.Established();
            SessionAnswer second = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Refused, second.Status);
            Assert.Equal(BrowserRefusal.ActiveSessionExists, second.Refusal);
            Assert.Equal(1, world.Log.Count("Open"));
            Assert.Single(world.Record.Requests());
        }

        [Fact]
        public void PageLifecycle_IdlePrefixAndFinalTailAreCarriedOnce_WithoutChangingTheEffectConclusion()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var idle = new DiagnosticEntry("mega.http.collection.v1", "idle-window", 0, world.Host.Now());
            var tail = new DiagnosticEntry("mega.diagnostics.omitted.v1", "final-window-omissions", 0, null);
            page.Prefix = ImmutableArray.Create(idle);
            page.OnEndSpan = () => new ProviderDiagnostics(ImmutableArray.Create(tail), DiagnosticsCollection.Observed);
            EffectFacts facts = world.Pages.Perform(world.Action(session, CommandIntent.EnterText, "#field", "value", "carry", Budget), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, facts.Conclusion);
            Assert.Equal(DiagnosticsCollection.Observed, facts.DiagnosticsCollection);
            Assert.Equal(3, facts.Diagnostics.Length);
            Assert.Same(idle, facts.Diagnostics[0]);
            Assert.Equal("log line", facts.Diagnostics[1].Message);
            Assert.Same(tail, facts.Diagnostics[2]);
            Assert.Equal(2, page.EndSpanCalls); // establishment had its own final snapshot.
            Assert.Equal(IssueStatus.FreshIssued, facts.Issuance);
            page.Prefix = ImmutableArray<DiagnosticEntry>.Empty;
            page.OnEndSpan = null;
            EffectFacts next = world.Pages.Perform(world.Action(session, CommandIntent.ActivateTarget, "#next", null, "after-carry", Budget), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, next.Conclusion);
            Assert.Single(next.Diagnostics);
        }

        [Fact]
        public void PageLifecycle_EndSessionCarriesItsActualFinalDiagnostics_AndAllowsTheNextSession()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var tail = new DiagnosticEntry("mega.http.response.v1", "close-observation", 0, world.Host.Now());
            page.OnEndSpan = () => new ProviderDiagnostics(ImmutableArray.Create(tail), DiagnosticsCollection.Interrupted);
            SessionEndAnswer end = world.Pages.EndSession(new EndSessionRequest(session, "Logout", world.Attempt("end-carry"), world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionEndStatus.Ended, end.Status);
            Assert.Equal(DiagnosticsCollection.Interrupted, end.DiagnosticsCollection);
            Assert.Same(tail, Assert.Single(end.Diagnostics));
            Assert.True(end.CompletionObserved);
            SessionAnswer next = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Established, next.Status);
            Assert.Equal(2, next.Session.Occurrence);
            Assert.NotEqual(session.SessionId, next.Session.SessionId);
        }

        // [Constraint] the actual establishment navigation's diagnostics survive its answer; partial collection
        //   remains partial independently of a successful session and a later healthy operation still progresses.
        [Fact]
        public void PageLifecycle_EstablishCarriesActualDiagnostics_WithoutInferringCompleteCollection()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            var received = world.Host.Now();
            var first = new DiagnosticEntry("console.log", "login-observed", 7, received);
            var entries = ImmutableArray.Create(first, null, new DiagnosticEntry(null, "", 0, null));
            page.OnExecute = call => new ProviderOperationOutcome(ProviderOperationStatus.Completed, true, "login", entries, DiagnosticsCollection.Interrupted);
            world.Chrome.Prepare(page);
            SessionAnswer answer = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Established, answer.Status);
            Assert.Equal(DiagnosticsCollection.Interrupted, answer.DiagnosticsCollection);
            Assert.Equal(3, answer.Diagnostics.Length);
            Assert.Same(first, answer.Diagnostics[0]);
            Assert.Null(answer.Diagnostics[1]);
            Assert.Null(answer.Diagnostics[2].Kind);
            Assert.Equal("", answer.Diagnostics[2].Message);
            Assert.Same(received, answer.Diagnostics[0].Observed);
            page.OnExecute = call => ScriptedPage.Outcome(ProviderOperationStatus.Completed, true);
            EffectFacts next = world.Pages.Perform(world.Action(answer.Session, CommandIntent.ActivateTarget, "#next", null, "next", Budget), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, next.Conclusion);
            Assert.Equal("log line", Assert.Single(next.Diagnostics).Message);
        }

        [Fact]
        public void PageLifecycle_ActsOnceAndConcludesSucceeded_WhenTheProviderCompletesWithinTheCut()
        {
            var world = World();
            SessionRef session = world.Established();
            EffectFacts facts = world.Pages.Perform(world.Action(session, CommandIntent.EnterText, "#user", "alice", "type-1", Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, facts.Status);
            Assert.Equal(ObjectiveResultKind.Succeeded, facts.Conclusion);
            Assert.True(facts.DeliveryObserved);
            Assert.True(facts.CompletionObserved);
            Assert.NotNull(facts.Started);
            Assert.NotNull(facts.Ended);
            Assert.Equal("log line", Assert.Single(facts.Diagnostics).Message);
            Assert.Equal(DiagnosticsCollection.Observed, facts.DiagnosticsCollection);
            Assert.Equal(IssueStatus.FreshIssued, facts.Issuance);
            Assert.Equal(1, world.Log.Count("page1.Execute:EnterText"));
            Assert.True(world.Log.IndexOf("page1.BeginOperationSpan") < world.Log.IndexOf("page1.Execute:EnterText"));
            IssueRequest issued = world.Record.Requests()[1];
            Assert.Equal(CommandIntent.EnterText, issued.Actual.Intent);
            Assert.Equal("session-1", issued.Actual.SessionId);
            Assert.Equal("#user", issued.Actual.AuthoredTarget);
            Assert.Equal(ValueDigest.Of(ImmutableArray.Create("alice")), issued.Actual.ProtectedInputDigest);
        }

        [Fact]
        public void PageLifecycle_NeverReplaysAnEffect_WhoseCompletionIsUnknown()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            page.OnExecute = call => ScriptedPage.Outcome(ProviderOperationStatus.CompletionUnknown, false);
            EffectFacts unknown = world.Pages.Perform(world.Action(session, CommandIntent.ActivateTarget, "#submit", null, "click-1", Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.CompletionUnknown, unknown.Status);
            Assert.Null(unknown.Conclusion);
            Assert.False(unknown.CompletionObserved);
            Assert.Equal(0, unknown.EndedByLoss);
            Assert.Equal(1, world.Log.Count("page1.Execute:ActivateTarget"));
            world.Record.Answer = IssueStatus.UncertainIssued;
            EffectFacts retried = world.Pages.Perform(world.Action(session, CommandIntent.ActivateTarget, "#submit", null, "click-1", Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.NotStarted, retried.Status);
            Assert.Equal(IssueStatus.UncertainIssued, retried.Issuance);
            Assert.Null(retried.Started);
            Assert.Equal(1, world.Log.Count("page1.Execute:ActivateTarget"));
        }

        [Fact]
        public void PageLifecycle_IsCancelledWithoutIssuanceOrProviderWork_WhenTheCallerWithdrewFirst()
        {
            var world = World();
            SessionRef session = world.Established();
            var withdrawn = new CancellationTokenSource();
            withdrawn.Cancel();
            EffectFacts facts = world.Pages.Perform(world.Action(session, CommandIntent.EnterText, "#user", "alice", "type-1", Budget), withdrawn.Token);
            Assert.Equal(EffectStatus.Cancelled, facts.Status);
            Assert.Null(facts.Started);
            Assert.NotNull(facts.Ended);
            Assert.Single(world.Record.Requests());
            Assert.Equal(0, world.Log.Count("page1.Execute:EnterText"));
        }

        [Fact]
        public void PageLifecycle_ConcludesFailedOrWaitExpiredWithZeroSamples_WhenTheCutLapsedBeforeProviderWork()
        {
            var world = World();
            SessionRef session = world.Established();
            EffectFacts action = world.Pages.Perform(world.Action(session, CommandIntent.EnterText, "#user", "alice", "type-1", TimeSpan.Zero), CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, action.Status);
            Assert.Equal(ObjectiveResultKind.Failed, action.Conclusion);
            EffectFacts wait = world.Pages.Perform(world.Read(session, CommandIntent.WaitCondition, "#ready", ImmutableArray<string>.Empty, TimeSpan.FromMilliseconds(100), TimeSpan.Zero), CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, wait.Status);
            Assert.Equal(ObjectiveResultKind.WaitExpired, wait.Conclusion);
            Assert.Empty(wait.Polls);
            Assert.Equal(0, world.Log.Count("page1.Execute:EnterText"));
            Assert.Equal(0, world.Log.Count("page1.Observe:Visibility"));
            Assert.Single(world.Record.Requests());
        }

        [Fact]
        public void PageLifecycle_PollsAVerificationUntilSatisfied_WithoutIssuance()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, call.Index == 1 ? "loading" : "ready");
            TimeSpan interval = TimeSpan.FromMilliseconds(100);
            var run = new Background<EffectFacts>(() => world.Pages.Perform(world.Read(session, CommandIntent.VerifyProperty, "#status", ImmutableArray.Create("ready"), interval, Budget), CancellationToken.None));
            world.Clock.AwaitArmed(interval, 1);
            world.Clock.Advance(interval);
            EffectFacts facts = run.Result();
            Assert.Equal(EffectStatus.Concluded, facts.Status);
            Assert.Equal(ObjectiveResultKind.Succeeded, facts.Conclusion);
            Assert.Equal(2, facts.Polls.Length);
            Assert.False(facts.Polls[0].Satisfied);
            Assert.True(facts.Polls[1].Satisfied);
            Assert.False(facts.DeliveryObserved);
            Assert.True(facts.CompletionObserved);
            Assert.Null(facts.Issuance);
            Assert.Null(facts.Issued);
            Assert.Single(world.Record.Requests());
            ComparisonCell cell = Assert.Single(Assert.Single(facts.Details).Cells);
            Assert.Equal("ready", cell.ProtectedExpected);
            Assert.Equal(ObservedComparison.Matcher, cell.Matcher);
            Assert.True(cell.Matched);
            Assert.Equal(2, world.Log.Count("page1.Observe:TextContent"));
        }

        [Fact]
        public void PageLifecycle_ConcludesAVerificationFailedAtTheCut_KeepingItsLastObservation()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "loading");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            TimeSpan bound = TimeSpan.FromSeconds(1);
            var run = new Background<EffectFacts>(() => world.Pages.Perform(world.Read(session, CommandIntent.VerifyProperty, "#status", ImmutableArray.Create("ready"), bound, bound), CancellationToken.None));
            world.Clock.AwaitArmed(bound, 1);
            world.Clock.Advance(bound);
            EffectFacts facts = run.Result();
            Assert.Equal(EffectStatus.Concluded, facts.Status);
            Assert.Equal(ObjectiveResultKind.Failed, facts.Conclusion);
            Assert.False(Assert.Single(facts.Polls).Satisfied);
            Assert.False(Assert.Single(Assert.Single(facts.Details).Cells).Matched);
            Assert.True(facts.CompletionObserved);
        }

        [Fact]
        public void PageLifecycle_ConcludesAStandaloneWaitExpired_WhenItsConditionNeverHolds()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            page.OnObserve = call => new ProviderObservation(ProviderOperationStatus.Completed, ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed, null);
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            TimeSpan bound = TimeSpan.FromSeconds(1);
            var run = new Background<EffectFacts>(() => world.Pages.Perform(world.Read(session, CommandIntent.WaitCondition, "#ready", ImmutableArray<string>.Empty, bound, bound), CancellationToken.None));
            world.Clock.AwaitArmed(bound, 1);
            world.Clock.Advance(bound);
            EffectFacts facts = run.Result();
            Assert.Equal(EffectStatus.Concluded, facts.Status);
            Assert.Equal(ObjectiveResultKind.WaitExpired, facts.Conclusion);
            Assert.False(Assert.Single(facts.Polls).Satisfied);
        }

        [Fact]
        public void PageLifecycle_PublishesAndNamesTheDisconnect_WhenItsOwnCallLosesTheConnection()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            page.OnExecute = call =>
            {
                world.Chrome.Disconnect(world.Host.Now());
                return ScriptedPage.Outcome(ProviderOperationStatus.ConnectionLost, false);
            };
            EffectFacts facts = world.Pages.Perform(world.Action(session, CommandIntent.ActivateTarget, "#submit", null, "click-1", Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.CompletionUnknown, facts.Status);
            Assert.Equal(1, facts.EndedByLoss);
            BrowserLoss loss = Assert.Single(Losses(world, 0).Losses);
            Assert.Equal(BrowserLossKind.ControlDisconnected, loss.Kind);
            Assert.Equal("session-1", loss.Session.SessionId);
        }

        [Fact]
        public void PageLifecycle_NamesNoLoss_WhenTheProviderIsMerelyUnavailable()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            page.OnExecute = call => ScriptedPage.Outcome(ProviderOperationStatus.CompletionUnknown, false);
            EffectFacts facts = world.Pages.Perform(world.Action(session, CommandIntent.ActivateTarget, "#submit", null, "click-1", Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.CompletionUnknown, facts.Status);
            Assert.Equal(0, facts.EndedByLoss);
            Assert.Empty(Losses(world, 0).Losses);
        }

        [Fact]
        public void PageLifecycle_InterveneReturnsUnknownAtOnce_WhileAnAdmittedCallActs_AndDeliversItsStop()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var held = new Hold();
            CancellationToken seen = CancellationToken.None;
            page.OnExecute = call =>
            {
                seen = call.Token;
                held.Enter(call.Token, false);
                return ScriptedPage.Outcome(ProviderOperationStatus.CompletionUnknown, false);
            };
            var run = new Background<EffectFacts>(() => world.Pages.Perform(world.Action(session, CommandIntent.ActivateTarget, "#submit", null, "click-1", Budget), CancellationToken.None));
            held.AwaitEntered();
            BrowserInterveneAnswer intervened = world.Pages.Intervene(new BrowserInterveneRequest(world.Binding, world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(BrowserInterveneStatus.Unknown, intervened.Status);
            Assert.NotNull(intervened.Observed);
            Assert.True(seen.WaitHandle.WaitOne(ArmedTimerClock.Watchdog));
            Assert.False(run.Finished);
            held.Release();
            EffectFacts facts = run.Result();
            Assert.Equal(EffectStatus.CompletionUnknown, facts.Status);
            Assert.Equal(1, world.Log.Count("page1.Execute:ActivateTarget"));
        }

        [Fact]
        public void PageLifecycle_InterveneAnswersNothingOutstanding_AndLaterOperationsAreRefused()
        {
            var world = World();
            SessionRef session = world.Established();
            BrowserInterveneAnswer intervened = world.Pages.Intervene(new BrowserInterveneRequest(world.Binding, world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(BrowserInterveneStatus.NothingOutstanding, intervened.Status);
            EffectFacts facts = world.Pages.Perform(world.Action(session, CommandIntent.EnterText, "#user", "alice", "type-1", Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.Refused, facts.Status);
            Assert.Equal(BrowserRefusal.SessionClosed, facts.Refusal);
            Assert.Equal(0, world.Log.Count("page1.Execute:EnterText"));
            var foreign = new Mega.TestExecution.Enforces_SingleExecutionWriter.ExecutionBinding(new Mega.TestExecution.Enforces_SingleExecutionWriter.StorageRoot("root-1"), "exec-2", "activation-1");
            Assert.Equal(BrowserInterveneStatus.Failed, world.Pages.Intervene(new BrowserInterveneRequest(foreign, world.Cut(Budget)), CancellationToken.None).Status);
        }

        [Fact]
        public void PageLifecycle_RetireRequestsEveryCleanupAndIsRetired_WhenEveryOwnerJoined()
        {
            var world = World();
            world.ActivateFrames();
            SessionRef session = world.Established();
            BrowserRetireAnswer retired = world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None);
            Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
            Assert.Empty(retired.StillOwned);
            Assert.Equal(0, retired.PageUsesActing);
            Assert.Equal(0, retired.OutstandingOperations);
            Assert.True(world.Log.IndexOf("page1.Unsubscribe") < world.Log.IndexOf("page1.Close"));
            Assert.True(world.Log.IndexOf("page1.Close") < world.Log.IndexOf("Retire"));
            Assert.Same(world.Scope, Assert.Single(world.Processes.RetiresOn(Thread.CurrentThread.ManagedThreadId)).Scope);
            Assert.Equal(BrowserRetireStatus.Retired, world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None).Status);
            Assert.Equal(1, world.Log.Count("page1.Close"));
            EffectFacts after = world.Pages.Perform(world.Action(session, CommandIntent.EnterText, "#user", "alice", "type-1", Budget), CancellationToken.None);
            Assert.Equal(BrowserRefusal.SessionClosed, after.Refusal);
        }

        // [Constraint] containment course (c): the known member's exit and every other join do not make a Partial
        //   membership Retired; its twin with Exact membership is the case above.
        [Fact]
        public void PageLifecycle_RetireStaysOwed_WhenProcessMembershipIsPartial()
        {
            var world = World();
            world.Chrome.Membership = ProcessMembership.Partial;
            world.Chrome.Members = ImmutableArray.Create(Member(world, 4242));
            world.Established();
            BrowserRetireAnswer answer = world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None);
            Assert.Equal(BrowserRetireStatus.Owed, answer.Status);
            Assert.Empty(answer.StillOwned);
            Assert.Equal(0, answer.PageUsesActing);
            Assert.Equal(0, answer.OutstandingOperations);
        }

        [Fact]
        public void PageLifecycle_RetireReportsTheProcessesStillOwned_WhenProcessRetirementIsOwed()
        {
            var world = World();
            ProcessRef member = Member(world, 4242);
            world.Chrome.Members = ImmutableArray.Create(member);
            world.Established();
            world.Processes.RetireResult = new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(member));
            BrowserRetireAnswer answer = world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None);
            Assert.Equal(BrowserRetireStatus.Owed, answer.Status);
            Assert.Same(member, Assert.Single(answer.StillOwned));
            world.Processes.RetireResult = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
            Assert.Equal(BrowserRetireStatus.Retired, world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None).Status);
        }

        // [Constraint] Root's contained-retirement conjunction: B1's Retired counts only with its ownership fact
        //   present and empty. A Retired answer with a missing (default) StillOwned, or one still listing a process,
        //   proves nothing and leaves the browser Owed; the complete answer then retires it.
        [Fact]
        public void PageLifecycle_RetireStaysOwed_WhenB1AnswersRetiredWithoutAPresentEmptyStillOwned()
        {
            var world = World();
            ProcessRef member = Member(world, 4242);
            world.Chrome.Members = ImmutableArray.Create(member);
            world.Established();
            world.Processes.RetireResult = new RetireOwnedResult(RetireOwnedStatus.Retired, default(ImmutableArray<ProcessRef>));
            Assert.Equal(BrowserRetireStatus.Owed, world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None).Status);
            world.Processes.RetireResult = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray.Create(member));
            Assert.Equal(BrowserRetireStatus.Owed, world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None).Status);
            world.Processes.RetireResult = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
            Assert.Equal(BrowserRetireStatus.Retired, world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None).Status);
        }

        [Fact]
        public void PageLifecycle_RetireKeepsTheOperationTailOwed_UntilItsHeldCancellationEnds()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var entered = new Hold();
            var tail = new Hold();
            page.OnExecute = call =>
            {
                call.Token.Register(() => tail.Enter(CancellationToken.None, false));
                entered.Enter(call.Token, true);
                return ScriptedPage.Outcome(ProviderOperationStatus.CompletionUnknown, false);
            };
            var run = new Background<EffectFacts>(() => world.Pages.Perform(world.Action(session, CommandIntent.ActivateTarget, "#submit", null, "click-1", Budget), CancellationToken.None));
            entered.AwaitEntered();
            BrowserRetireAnswer owed = world.Pages.RetireBrowser(world.Retire(TimeSpan.Zero), CancellationToken.None);
            Assert.Equal(BrowserRetireStatus.Expired, owed.Status);
            Assert.Equal(1, owed.OutstandingOperations);
            tail.AwaitEntered();
            tail.Release();
            Assert.Equal(EffectStatus.CompletionUnknown, run.Result().Status);
            BrowserRetireAnswer retired = new Background<BrowserRetireAnswer>(() => world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None)).Result();
            Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
            Assert.Equal(0, retired.OutstandingOperations);
            Assert.Equal(1, world.Log.Count("page1.Close"));
        }

        // [Constraint] containment course (a), F2(b) settled: a RetireBrowser whose caller had already lapsed, or had
        //   withdrawn, still passes B1's Retire the caller's original cut and token, once on that caller thread with no
        //   substitute cut or fallback; independent cleanup attempts have their own thread/cut. While B1 owes the
        //   scope the answer is Expired or Cancelled, never Retired. The clock moves between each request and its
        //   call, so a substitute cut would differ.
        [Fact]
        public void PageLifecycle_RequestsProcessRetirementUnderTheOriginalCut_WhenTheCallerHadAlreadyLapsedOrWithdrawn()
        {
            var world = World();
            world.Established();
            world.Processes.RetireResult = new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray<ProcessRef>.Empty);
            int caller = Thread.CurrentThread.ManagedThreadId;
            RetireBrowserRequest lapsed = world.Retire(TimeSpan.Zero);
            world.Clock.Advance(TimeSpan.FromSeconds(1));
            Assert.Equal(BrowserRetireStatus.Expired, world.Pages.RetireBrowser(lapsed, CancellationToken.None).Status);
            RetireOwnedRequest first = Assert.Single(world.Processes.RetiresOn(caller));
            Assert.Same(world.Scope, first.Scope);
            Assert.Equal(lapsed.Cut.EntryTimestamp, first.Cut.EntryTimestamp);
            Assert.Equal(lapsed.Cut.Bound, first.Cut.Bound);
            Assert.False(Assert.Single(world.Processes.LiveOn(caller)));
            Assert.Equal(CancellationToken.None, Assert.Single(world.Processes.TokensOn(caller)));
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                RetireBrowserRequest later = world.Retire(Budget);
                world.Clock.Advance(TimeSpan.FromSeconds(1));
                Assert.Equal(BrowserRetireStatus.Cancelled, world.Pages.RetireBrowser(later, withdrawn.Token).Status);
                RetireOwnedRequest second = world.Processes.RetiresOn(caller)[1];
                Assert.Equal(later.Cut.EntryTimestamp, second.Cut.EntryTimestamp);
                Assert.Equal(later.Cut.Bound, second.Cut.Bound);
                Assert.Equal(2, world.Processes.RetiresOn(caller).Length);
                Assert.False(world.Processes.LiveOn(caller)[1]);
                Assert.Equal(withdrawn.Token, world.Processes.TokensOn(caller)[1]);
            }
        }

        // [Constraint] U02 interleaving: RetireBrowser arrives while the establishment's Subscribe is held; the stop
        //   reaches that call through its token, Navigate is never dispatched, and the page it subscribed is then
        //   unsubscribed and closed by the retirement.
        [Fact]
        public void PageLifecycle_StopsStreamItBegan_WhenStopSupersedesHeldStart()
        {
            var world = World();
            world.ActivateFrames();
            var page = new ScriptedPage(world.Log, "page1");
            var held = new Hold();
            page.OnSubscribe = call =>
            {
                held.Enter(call.Token, true);
                return new ScreencastOutcome(ProviderStatus.Unknown, "stopped");
            };
            world.Chrome.Prepare(page);
            var establish = new Background<SessionAnswer>(() => world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None));
            held.AwaitEntered();
            var retire = new Background<BrowserRetireAnswer>(() => world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None));
            SessionAnswer answer = establish.Result();
            BrowserRetireAnswer retired = retire.Result();
            Assert.Equal(SessionStatus.Unknown, answer.Status);
            Assert.Equal(CaptureAttachment.Degraded, answer.Capture);
            Assert.Equal(0, world.Log.Count("page1.Execute:Navigate"));
            Assert.True(world.Log.IndexOf("page1.Subscribe") < world.Log.IndexOf("page1.Unsubscribe"));
            Assert.Equal(1, world.Log.Count("page1.Close"));
            Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
        }

        [Fact]
        public void PageLifecycle_ReportsEachMemberExitOnceWithItsSession_AndKeepsItAfterRetirement()
        {
            var world = World();
            ProcessRef member = Member(world, 4242);
            world.Chrome.Members = ImmutableArray.Create(member);
            SessionRef session = world.Established();
            ObservationTime finding = world.Host.Now();
            var occurrence = new ObservationTime(ScriptedHostObservation.Domain, true, 5, 6, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            world.Host.OnObserve = request => new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.Create(new ProcessStanding(member, ProcessState.Exited, new Measured<int>(Disposition.Observed, 0), occurrence, finding)));
            BrowserBoundaryReading first = Losses(world, 0);
            BrowserLoss loss = Assert.Single(first.Losses);
            Assert.Equal(BrowserLossKind.MemberExited, loss.Kind);
            Assert.Equal(1, loss.Sequence);
            Assert.Equal(session.SessionId, loss.Session.SessionId);
            Assert.Same(member, loss.Participant);
            Assert.Same(finding, loss.Received);
            Assert.Same(occurrence, loss.SourceTime);
            Assert.Equal(1, first.LastSequence);
            BrowserBoundaryReading newer = Losses(world, 1);
            Assert.Empty(newer.Losses);
            Assert.Equal(1, newer.LastSequence);
            world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None);
            Assert.Same(loss, Assert.Single(Losses(world, 0).Losses));
            Assert.Single(world.Host.Observed());
            var foreign = new Mega.TestExecution.Enforces_SingleExecutionWriter.ExecutionBinding(new Mega.TestExecution.Enforces_SingleExecutionWriter.StorageRoot("root-1"), "exec-2", "activation-1");
            Assert.Equal(BoundaryReadingStatus.Unavailable, world.Pages.ReadBoundary(new ReadBoundaryRequest(foreign, 0, world.Cut(Budget)), CancellationToken.None).Status);
        }

        [Fact]
        public void PageLifecycle_EndsTheExactSession_AndTheNextSessionTakesTheNextOccurrence()
        {
            var world = World();
            SessionRef first = world.Established();
            SessionEndAnswer ended = world.Pages.EndSession(new EndSessionRequest(first, "#sign-out", world.Attempt("end-1"), world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionEndStatus.Ended, ended.Status);
            Assert.True(ended.DeliveryObserved);
            Assert.True(ended.CompletionObserved);
            Assert.NotNull(ended.Started);
            Assert.NotNull(ended.Observed);
            Assert.Equal(0, ended.EndedByLoss);
            Assert.True(world.Log.IndexOf("page1.Unsubscribe") < world.Log.IndexOf("page1.Close"));
            IssueRequest issued = world.Record.Requests()[1];
            Assert.Equal(CommandIntent.EndSession, issued.Actual.Intent);
            Assert.Equal("session-1", issued.Actual.SessionId);
            Assert.Equal("#sign-out", issued.Actual.AuthoredTarget);
            Assert.Equal(BrowserRefusal.SessionClosed, world.Pages.Perform(world.Action(first, CommandIntent.EnterText, "#user", "alice", "type-1", Budget), CancellationToken.None).Refusal);
            SessionRef second = world.Established();
            Assert.Equal(2, second.Occurrence);
            Assert.Equal("session-2", second.SessionId);
            Assert.Equal(2, world.Log.Count("Open"));
        }

        private static EstablishSessionRequest EstablishAt(PageLifecycleWorld world, string startLocation)
        {
            return new EstablishSessionRequest(world.Binding, world.Scope, startLocation, world.Attempt("establish"), world.Cut(Budget));
        }

        private static OperationBinding SessionLine(CommandIntent intent, string sessionId, string authoredTarget)
        {
            return new OperationBinding(intent, sessionId, authoredTarget, ValueDigest.Of(ImmutableArray<string>.Empty));
        }

        // [Constraint] session-line ruling: both session lines consume no ProtectedValue or ExpectedValues, so each
        //   binds ValueDigest.Of the empty sequence, never a digest of the value the line authored (here a nonempty
        //   "remember-me" the provider never consumes); against admitted meanings with that empty digest both issue.
        [Fact]
        public void PageLifecycle_BindsTheEmptyConsumedPayload_ForBothSessionLines_WhateverValueTheLineAuthored()
        {
            var world = World();
            string unconsumed = ValueDigest.Of(ImmutableArray.Create("remember-me"));
            world.Record.Admit(SessionLine(CommandIntent.EstablishSession, "", "https://start.example/login"));
            world.Record.Admit(SessionLine(CommandIntent.EndSession, "session-1", "#sign-out"));
            SessionAnswer established = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Established, established.Status);
            SessionEndAnswer ended = world.Pages.EndSession(new EndSessionRequest(established.Session, "#sign-out", world.Attempt("end-1"), world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionEndStatus.Ended, ended.Status);
            IssueRequest[] issued = world.Record.Requests();
            Assert.Equal(2, issued.Length);
            foreach (IssueRequest each in issued)
            {
                Assert.Equal(ValueDigest.Of(ImmutableArray<string>.Empty), each.Actual.ProtectedInputDigest);
                Assert.NotEqual(unconsumed, each.Actual.ProtectedInputDigest);
            }
        }

        // [Constraint] session-line ruling: the exact original targets are preserved, never normalized: the
        //   establishment binds and navigates to its StartLocation byte for byte, and EndSession binds the received
        //   AuthoredTarget byte for byte.
        [Fact]
        public void PageLifecycle_PreservesTheExactOriginalTargets_OfBothSessionLines()
        {
            var world = World();
            const string start = " HTTPS://Start.Example/Login?Next=%2F#Top ";
            const string target = "  #Sign-Out  ";
            world.Record.Admit(SessionLine(CommandIntent.EstablishSession, "", start));
            world.Record.Admit(SessionLine(CommandIntent.EndSession, "session-1", target));
            string navigated = null;
            var page = new ScriptedPage(world.Log, "page1");
            page.OnExecute = call =>
            {
                navigated = call.Target;
                return ScriptedPage.Outcome(ProviderOperationStatus.Completed, true);
            };
            world.Chrome.Prepare(page);
            SessionAnswer established = world.Pages.EstablishSession(EstablishAt(world, start), CancellationToken.None);
            Assert.Equal(SessionStatus.Established, established.Status);
            Assert.Equal(start, navigated);
            SessionEndAnswer ended = world.Pages.EndSession(new EndSessionRequest(established.Session, target, world.Attempt("end-1"), world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionEndStatus.Ended, ended.Status);
            IssueRequest[] issued = world.Record.Requests();
            Assert.Equal(start, issued[0].Actual.AuthoredTarget);
            Assert.Equal(target, issued[1].Actual.AuthoredTarget);
            Assert.Equal("session-1", issued[1].Actual.SessionId);
        }

        // [Constraint] session-line ruling: a changed consumed start location, or a changed session, is refused by the
        //   record (OperationMismatch) and nothing is performed: no Open, no Unsubscribe or Close.
        [Fact]
        public void PageLifecycle_PerformsNothing_WhenTheConsumedStartLocationOrSessionChanged()
        {
            var world = World();
            world.Record.Admit(SessionLine(CommandIntent.EstablishSession, "", "https://start.example/login"));
            SessionAnswer moved = world.Pages.EstablishSession(EstablishAt(world, "https://start.example/elsewhere"), CancellationToken.None);
            Assert.Equal(SessionStatus.NotStarted, moved.Status);
            Assert.Equal(IssueStatus.Refused, moved.Issuance);
            Assert.Empty(world.Log.Calls());
            SessionRef session = world.Established();
            world.Record.Admit(SessionLine(CommandIntent.EndSession, "session-9", "#sign-out"));
            SessionEndAnswer other = world.Pages.EndSession(new EndSessionRequest(session, "#sign-out", world.Attempt("end-1"), world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionEndStatus.NotStarted, other.Status);
            Assert.Equal(IssueStatus.Refused, other.Issuance);
            Assert.Equal(0, world.Log.Count("page1.Unsubscribe"));
            Assert.Equal(0, world.Log.Count("page1.Close"));
        }

        // [Constraint] session-line ruling: a changed EndSession authored target is refused and closes nothing; a null
        //   target is Refused Invalid before any issuance; the exact admitted target then ends the session (healthy
        //   twin).
        [Fact]
        public void PageLifecycle_PerformsNothing_WhenTheEndSessionAuthoredTargetChanged()
        {
            var world = World();
            SessionRef session = world.Established();
            world.Record.Admit(SessionLine(CommandIntent.EndSession, "session-1", "#sign-out"));
            SessionEndAnswer changed = world.Pages.EndSession(new EndSessionRequest(session, "#log-out", world.Attempt("end-1"), world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionEndStatus.NotStarted, changed.Status);
            Assert.Equal(IssueStatus.Refused, changed.Issuance);
            Assert.Equal(0, world.Log.Count("page1.Close"));
            int requests = world.Record.Requests().Length;
            SessionEndAnswer missing = world.Pages.EndSession(new EndSessionRequest(session, null, world.Attempt("end-2"), world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionEndStatus.Refused, missing.Status);
            Assert.Equal(BrowserRefusal.Invalid, missing.Refusal);
            Assert.Equal(requests, world.Record.Requests().Length);
            SessionEndAnswer ended = world.Pages.EndSession(new EndSessionRequest(session, "#sign-out", world.Attempt("end-3"), world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionEndStatus.Ended, ended.Status);
            Assert.Equal(1, world.Log.Count("page1.Close"));
        }

        // [Constraint] F2 regression: a page whose Close waits out its whole cut must not leave the owned-process
        //   stop to be requested under a lapsed cut, where B1 submits no termination.
        [Fact]
        public void PageLifecycle_RequestsProcessRetirementUnderTheLiveCut_WhenAPageCloseWaitsItsWholeCut()
        {
            var world = World();
            int caller = Thread.CurrentThread.ManagedThreadId;
            var page = new ScriptedPage(world.Log, "page1");
            page.OnClose = call =>
            {
                // [Constraint] This fault spends only the public caller's close cut, not an independent cleanup
                //   attempt's own budget. A nonzero caller close would still lapse its later B1 request.
                if (Thread.CurrentThread.ManagedThreadId == caller)
                    world.Clock.Advance(call.Cut.Remaining(world.Clock.GetElapsedTime(call.Cut.EntryTimestamp)));
                return new ProviderCloseOutcome(ProviderStatus.Expired, 1);
            };
            world.Chrome.Prepare(page);
            world.Established();
            world.Pages.RetireBrowser(world.Retire(TimeSpan.FromSeconds(5)), CancellationToken.None);
            Assert.True(Assert.Single(world.Processes.LiveOn(Thread.CurrentThread.ManagedThreadId)));
            Assert.True(world.Log.IndexOf("page1.Close") < world.Log.IndexOf("Retire"));
        }

        // [Constraint] F2 regression, provider side: a provider Retire that waits out its whole cut must not leave the
        //   owned-process stop to be requested under a lapsed cut; the request pass gives it no budget of its own.
        [Fact]
        public void PageLifecycle_RequestsProcessRetirementUnderTheLiveCut_WhenTheProviderRetireWaitsItsWholeCut()
        {
            var world = World();
            int caller = Thread.CurrentThread.ManagedThreadId;
            world.Chrome.OnRetire = (cut, token) =>
            {
                if (Thread.CurrentThread.ManagedThreadId == caller)
                    world.Clock.Advance(cut.Remaining(world.Clock.GetElapsedTime(cut.EntryTimestamp)));
                return new ProviderCloseOutcome(ProviderStatus.Done, 0);
            };
            world.Established();
            world.Pages.RetireBrowser(world.Retire(TimeSpan.FromSeconds(5)), CancellationToken.None);
            Assert.True(Assert.Single(world.Processes.LiveOn(Thread.CurrentThread.ManagedThreadId)));
            Assert.Equal(1, world.Chrome.RetiresOn(Thread.CurrentThread.ManagedThreadId));
        }

        // [Constraint] F4 regression: a page whose close does not join never keeps a later page from having its own
        //   Unsubscribe and Close requested in the same retirement pass.
        [Fact]
        public void PageLifecycle_RequestsEveryIdlePageClose_WhenAnEarlierPageCloseDidNotJoin()
        {
            var world = World();
            var first = new ScriptedPage(world.Log, "page1");
            first.OnClose = call => new ProviderCloseOutcome(ProviderStatus.Failed, 0);
            world.Chrome.Prepare(first);
            SessionRef one = world.Established();
            Assert.Equal(SessionEndStatus.Failed, world.Pages.EndSession(new EndSessionRequest(one, "#sign-out", world.Attempt("end-1"), world.Cut(Budget)), CancellationToken.None).Status);
            world.Established();
            world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None);
            Assert.True(world.Log.Count("page2.Unsubscribe") >= 1);
            Assert.True(world.Log.Count("page2.Close") >= 1);
            Assert.True(world.Log.IndexOf("page2.Close") < world.Log.IndexOf("Retire"));
        }

        // [Constraint] F3 regression: a poll whose own call answered ConnectionLost publishes and names that loss even
        //   when the readings after it fail, its receipt time then explicitly absent.
        [Fact]
        public void PageLifecycle_PublishesAndNamesAPollsConnectionLoss_WhenItsReadingFails()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            int before = world.Host.Readings;
            page.OnObserve = call => new ProviderObservation(ProviderOperationStatus.ConnectionLost, ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Interrupted, null);
            world.Host.Unreadable = reading => reading >= before + 2;
            EffectFacts facts = world.Pages.Perform(world.Read(session, CommandIntent.WaitCondition, "#ready", ImmutableArray<string>.Empty, TimeSpan.FromMilliseconds(100), Budget), CancellationToken.None);
            world.Host.Unreadable = null;
            Assert.Equal(EffectStatus.CompletionUnknown, facts.Status);
            Assert.Null(facts.Ended);
            Assert.Equal(1, facts.EndedByLoss);
            BrowserLoss loss = Assert.Single(Losses(world, 0).Losses);
            Assert.Equal(BrowserLossKind.ControlDisconnected, loss.Kind);
            Assert.Null(loss.Received);
            Assert.Equal(session.SessionId, loss.Session.SessionId);
        }

        // [Constraint] F6: the provider's own Retire not joined keeps the browser Owed although B1 retired, no use
        //   or operation acts and membership is Exact; its twin with Done is Retired.
        [Fact]
        public void PageLifecycle_RetireStaysOwed_WhenTheProviderRetireIsNotDone()
        {
            var world = World();
            world.Established();
            world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Expired, 0);
            Assert.Equal(BrowserRetireStatus.Owed, world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None).Status);
            world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 1);
            Assert.Equal(BrowserRetireStatus.Owed, world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None).Status);
            world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 0);
            Assert.Equal(BrowserRetireStatus.Retired, world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None).Status);
        }

        // [Constraint] a call whose page closed under it names that PageClosed loss (the provider's reported closure),
        //   published with its session and the provider's receipt before the answer.
        [Fact]
        public void PageLifecycle_PublishesAndNamesThePageClosure_WhenItsOwnCallAnswersPageClosed()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            ObservationTime closed = world.Host.Now();
            page.OnExecute = call =>
            {
                page.Closure = new ProviderPageClosure(true, closed);
                return ScriptedPage.Outcome(ProviderOperationStatus.PageClosed, false);
            };
            EffectFacts facts = world.Pages.Perform(world.Action(session, CommandIntent.ActivateTarget, "#submit", null, "click-1", Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.CompletionUnknown, facts.Status);
            Assert.Equal(1, facts.EndedByLoss);
            BrowserLoss loss = Assert.Single(Losses(world, 0).Losses);
            Assert.Equal(BrowserLossKind.PageClosed, loss.Kind);
            Assert.Same(closed, loss.Received);
            Assert.Equal(session.SessionId, loss.Session.SessionId);
        }

        // [Constraint] closure context: a loss received after the session's EndSession began carries Session scope
        //   with that session and its begin reading; one received after RetireBrowser began carries Execution scope.
        [Fact]
        public void PageLifecycle_TagsLossesWithWhatThisBoxHadBegunClosing()
        {
            var world = World();
            ProcessRef member = Member(world, 4242);
            world.Chrome.Members = ImmutableArray.Create(member);
            SessionRef session = world.Established();
            SessionEndAnswer ended = world.Pages.EndSession(new EndSessionRequest(session, "#sign-out", world.Attempt("end-1"), world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionEndStatus.Ended, ended.Status);
            ObservationTime finding = world.Host.Now();
            world.Host.OnObserve = request => new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.Create(new ProcessStanding(member, ProcessState.Exited, new Measured<int>(Disposition.Observed, 0), finding, finding)));
            BrowserLoss exit = Assert.Single(Losses(world, 0).Losses);
            Assert.Equal(ClosureScope.Session, exit.ClosureScope);
            Assert.Equal(session.SessionId, exit.ClosureTarget.SessionId);
            Assert.Same(ended.Started, exit.ClosureBegan);
            world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None);
            world.Chrome.Disconnect(world.Host.Now());
            BrowserBoundaryReading later = Losses(world, 1);
            BrowserLoss disconnect = Assert.Single(later.Losses);
            Assert.Equal(BrowserLossKind.ControlDisconnected, disconnect.Kind);
            Assert.Equal(ClosureScope.Execution, disconnect.ClosureScope);
            Assert.Null(disconnect.ClosureTarget);
            Assert.NotNull(disconnect.ClosureBegan);
        }

        // [Constraint] a second operation while the first one's registration still acts is refused OperationOwed
        //   with nothing dispatched or issued.
        [Fact]
        public void PageLifecycle_RefusesASecondOperationAsOwed_WhileTheFirstStillActs()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var held = new Hold();
            page.OnExecute = call =>
            {
                held.Enter(call.Token, false);
                return ScriptedPage.Outcome(ProviderOperationStatus.Completed, true);
            };
            var first = new Background<EffectFacts>(() => world.Pages.Perform(world.Action(session, CommandIntent.ActivateTarget, "#submit", null, "click-1", Budget), CancellationToken.None));
            held.AwaitEntered();
            EffectFacts second = world.Pages.Perform(world.Action(session, CommandIntent.EnterText, "#user", "alice", "type-1", Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.Refused, second.Status);
            Assert.Equal(BrowserRefusal.OperationOwed, second.Refusal);
            Assert.Equal(2, world.Record.Requests().Length);
            held.Release();
            Assert.Equal(EffectStatus.Concluded, first.Result().Status);
            Assert.Equal(0, world.Log.Count("page1.Execute:EnterText"));
        }

        // [Constraint] an end whose Close settles as a provider failure is Failed with CompletionObserved and no
        //   delivery; the session no longer accepts operations.
        [Fact]
        public void PageLifecycle_AnswersEndFailed_WhenTheProviderCloseFails()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            page.OnClose = call => new ProviderCloseOutcome(ProviderStatus.Failed, 0);
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            SessionEndAnswer ended = world.Pages.EndSession(new EndSessionRequest(session, "#sign-out", world.Attempt("end-1"), world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionEndStatus.Failed, ended.Status);
            Assert.True(ended.CompletionObserved);
            Assert.False(ended.DeliveryObserved);
            Assert.Equal(BrowserRefusal.SessionClosed, world.Pages.Perform(world.Action(session, CommandIntent.EnterText, "#user", "alice", "type-1", Budget), CancellationToken.None).Refusal);
        }

        [Fact]
        public void PageLifecycle_DispatchesNothingAndAnswersUnknown_WhenTheStartReadingFails()
        {
            var world = World();
            world.Host.Unreadable = reading => reading == 1;
            SessionAnswer answer = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Unknown, answer.Status);
            Assert.Null(answer.Started);
            Assert.Null(answer.Observed);
            Assert.Equal(IssueStatus.FreshIssued, answer.Issuance);
            Assert.Empty(world.Log.Calls());
        }

        [Fact]
        public void PageLifecycle_KeepsKnownFactsWithNoObservedTime_WhenTheClosingReadingFails()
        {
            var world = World();
            world.Host.Unreadable = reading => reading == 2;
            SessionAnswer answer = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Unknown, answer.Status);
            Assert.NotNull(answer.Started);
            Assert.Null(answer.Observed);
            Assert.True(answer.CompletionObserved);
            Assert.True(answer.DeliveryObserved);
            Assert.Equal(1, world.Log.Count("page1.Execute:Navigate"));
        }
    }
}
