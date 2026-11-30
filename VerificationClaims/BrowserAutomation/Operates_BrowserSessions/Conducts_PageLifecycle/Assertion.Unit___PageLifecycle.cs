//◆ Scope: Check real PageLifecycle, OutstandingOperations and BoundaryLosses with scripted neighboring ports.
using System;
using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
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
            var entry = new DiagnosticEntry("mega.http.response.v1", "partial setup", 3, received);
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
                    Assert.Null(facts.IssueAnswer);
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
            Assert.Same(member, Assert.Single(answer.Members));
            Assert.NotNull(answer.Started);
            Assert.NotNull(answer.Observed);
            Assert.True(answer.DeliveryObserved);
            Assert.True(answer.CompletionObserved);
            Assert.Equal(IssueStatus.FreshIssued, answer.IssueAnswer);
            Assert.Equal("establish", answer.Issued.AttemptId);
            Assert.Equal(0, answer.EndedByLoss);
            Assert.Equal(BrowserRefusal.None, answer.Refusal);
            RecordedEffectIssue issued = Assert.Single(world.Record.Requests());
            Assert.Equal(world.Binding.Root.Identity, issued.Actual.Binding.Root.Identity);
            Assert.Equal(world.Binding.ExecutionId, issued.Actual.Binding.ExecutionId);
            Assert.Equal(world.Binding.ActivationId, issued.Actual.Binding.ActivationId);
            Assert.Equal(CommandIntent.EstablishSession, issued.Actual.Intent);
            Assert.Equal("", issued.Actual.SessionId);
            Assert.Equal("https://start.example/login", issued.Actual.AuthoredTarget);
            Assert.Equal(ValueDigest.Of(ImmutableArray<string>.Empty), issued.Actual.ProtectedInputDigest);
            Assert.Same(answer.Session, world.Chrome.Opened(0).SubscribedSession);
            Assert.Same(world.Frames.Reading.Bounds, world.Chrome.Opened(0).SubscribedBounds);
            Assert.Equal("exec-1", Assert.Single(world.Frames.Reads()));
        }

        [Fact]
        public void PageLifecycle_RefusesANonAsciiExecutionIdBeforeIssuanceOrProviderUse()
        {
            var world = World();
            var invalid = new ExecutionBinding(world.Binding.Root, "exec-\u00c4", world.Binding.ActivationId);
            var attempt = new EffectAttempt(new CommandReference(invalid.ExecutionId, "adm-establish", 1),
                "establish", EffectReason.First, null);
            var request = new EstablishSessionRequest(invalid, world.Scope, "https://start.example/login", attempt,
                world.Cut(Budget));

            SessionAnswer answer = world.Pages.EstablishSession(request, CancellationToken.None);
            Assert.Equal(SessionStatus.Refused, answer.Status);
            Assert.Equal(BrowserRefusal.Invalid, answer.Refusal);
            Assert.Empty(world.Record.Requests());
            Assert.Empty(world.Log.Calls());
            Assert.Equal(SessionStatus.Established,
                world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None).Status);
        }

        [Fact]
        public void PageLifecycle_NavigatesWithoutSubscribing_WhenFramesAreNotConfigured()
        {
            var world = World();
            SessionAnswer answer = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Established, answer.Status);
            Assert.Equal(new[] { "Open", "page1.Execute:Navigate" }, world.Log.Calls());
        }

        [Fact]
        public void PageLifecycle_PerformsNothing_WhenEstablishmentIssuanceIsNotFresh()
        {
            var world = World();
            world.Record.Answer = IssueStatus.ExistingIssuance;
            SessionAnswer answer = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.NotStarted, answer.Status);
            Assert.Equal(IssueStatus.ExistingIssuance, answer.IssueAnswer);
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
            var tail = new DiagnosticEntry("mega.http.collection.v1", "final-window-sealed", 0, null);
            page.Prefix = ImmutableArray.Create(idle);
            page.OnEndSpan = () => new ProviderDiagnostics(ImmutableArray.Create(tail), DiagnosticsCollection.Observed);
            EffectFacts facts = world.Pages.Perform(world.Action(session, CommandIntent.EnterText, "#field", "value", "carry", Budget), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, facts.Conclusion);
            Assert.Equal(DiagnosticsCollection.Observed, facts.DiagnosticsCollection);
            Assert.Equal(3, facts.Diagnostics.Length);
            Assert.Same(idle, facts.Diagnostics[0]);
            Assert.Equal("log line", facts.Diagnostics[1].Message);
            Assert.Same(tail, facts.Diagnostics[2]);
            Assert.Equal(2, page.EndSpanCalls);
            Assert.Equal(IssueStatus.FreshIssued, facts.IssueAnswer);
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

        [Fact]
        public void PageLifecycle_ReadsSessionDiagnosticsBehindItsGuards_WithoutInventingCoverage()
        {
            var world = World();
            SessionRef session = world.Established();
            var received = world.Host.Now();
            world.Chrome.SessionDiagnostics.Add(new SessionDiagnosticEvent(4, session, "console.warn", "idle line", 2, received));
            world.Chrome.SessionDiagnostics.Add(new SessionDiagnosticEvent(5, session, "pageerror", "boom", 0, null));
            world.Chrome.SessionDiagnosticsReceived = 9;
            world.Chrome.SessionDiagnosticsDropped = 3;
            world.Chrome.SessionDiagnosticsDroppedBytes = 48;
            world.Chrome.SessionDiagnosticsCountsExact = false;
            world.Chrome.SessionDiagnosticsCallbacksActing = 1;

            SessionDiagnosticsReading read = world.Pages.ReadSessionDiagnostics(
                new ReadSessionDiagnosticsRequest(world.Binding, 3, world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionDiagnosticsReadingStatus.Read, read.Status);
            Assert.Equal(2, read.Events.Length);
            Assert.Equal(4, read.Events[0].Sequence);
            Assert.Equal("console.warn", read.Events[0].Kind);
            Assert.Same(received, read.Events[0].Observed);
            Assert.Same(session, read.Events[0].Session);
            Assert.Null(read.Events[1].Observed);
            Assert.Equal(5, read.LastSequence);
            Assert.Equal(9, read.Received);
            Assert.Equal(3, read.Dropped);
            Assert.Equal(48, read.DroppedBytes);
            Assert.False(read.CountsExact);
            Assert.Equal(1, read.CallbacksActing);
            Assert.Equal(3, Assert.Single(world.Chrome.SessionDiagnosticsCursors));

            SessionDiagnosticsReading foreign = world.Pages.ReadSessionDiagnostics(
                new ReadSessionDiagnosticsRequest(new ExecutionBinding(new StorageRoot("root-1"), "exec-2", "activation-1"),
                    7, world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionDiagnosticsReadingStatus.Unavailable, foreign.Status);
            Assert.True(foreign.Events.IsDefault);
            Assert.Equal(7, foreign.LastSequence);
            Assert.Equal(DiagnosticsCollection.NotApplicable, foreign.Collection);
            SessionDiagnosticsReading expired = world.Pages.ReadSessionDiagnostics(
                new ReadSessionDiagnosticsRequest(world.Binding, 7, world.Cut(TimeSpan.Zero)), CancellationToken.None);
            Assert.Equal(SessionDiagnosticsReadingStatus.Expired, expired.Status);
            Assert.True(expired.Events.IsDefault);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                SessionDiagnosticsReading cancelled = world.Pages.ReadSessionDiagnostics(
                    new ReadSessionDiagnosticsRequest(world.Binding, 7, world.Cut(Budget)), withdrawn.Token);
                Assert.Equal(SessionDiagnosticsReadingStatus.Cancelled, cancelled.Status);
                Assert.True(cancelled.Events.IsDefault);
            }
            Assert.Equal(1, world.Chrome.SessionDiagnosticsCursors.Count);
        }

        [Fact]
        public void PageLifecycle_EstablishCarriesActualDiagnostics_WithoutInferringCompleteCollection()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            var received = world.Host.Now();
            var first = new DiagnosticEntry("mega.http.response.v1", "login-observed", 7, received);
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
            Assert.Equal(IssueStatus.FreshIssued, facts.IssueAnswer);
            Assert.Equal(1, world.Log.Count("page1.Execute:EnterText"));
            Assert.True(world.Log.IndexOf("page1.BeginOperationSpan") < world.Log.IndexOf("page1.Execute:EnterText"));
            RecordedEffectIssue issued = world.Record.Requests()[1];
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
            world.Record.Answer = IssueStatus.ExistingIssuance;
            EffectFacts retried = world.Pages.Perform(world.Action(session, CommandIntent.ActivateTarget, "#submit", null, "click-1", Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.NotStarted, retried.Status);
            Assert.Equal(IssueStatus.ExistingIssuance, retried.IssueAnswer);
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
            Assert.False(facts.BudgetExpired);
            Assert.Equal(2, facts.Polls.Length);
            Assert.False(facts.Polls[0].Satisfied);
            Assert.True(facts.Polls[1].Satisfied);
            Assert.False(facts.DeliveryObserved);
            Assert.True(facts.CompletionObserved);
            Assert.Null(facts.IssueAnswer);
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
            Assert.True(facts.BudgetExpired);
            Assert.False(Assert.Single(facts.Polls).Satisfied);
            Assert.False(Assert.Single(Assert.Single(facts.Details).Cells).Matched);
            Assert.True(facts.CompletionObserved);
        }

        [Fact]
        public void PageLifecycle_FailsAtTheCutWithTheCellsAnEarlierPollCompleted_WhenTheLastPollExpiresWithoutDetails()
        {
            EffectFacts facts = CollectionAtTheCut(ScriptedPage.Observation(ProviderOperationStatus.Completed,
                "Approved"), Unfinished(ProviderOperationStatus.Expired));

            FailedAtTheCut(facts, false);
            ComparisonCell cell = Assert.Single(Assert.Single(facts.Details).Cells);
            Assert.Equal("Approved", cell.ProtectedObserved);
            Assert.Equal("Rejected", cell.ProtectedExpected);
            Assert.False(cell.Matched);
        }

        [Fact]
        public void PageLifecycle_FailsAtTheCutWithTheCellsAnEarlierPollCompleted_WhenTheLastPollEndsUnknownWithoutDetails()
        {
            EffectFacts facts = CollectionAtTheCut(ScriptedPage.Observation(ProviderOperationStatus.Completed,
                "Approved"), Unfinished(ProviderOperationStatus.CompletionUnknown));

            FailedAtTheCut(facts, false);
            ComparisonCell cell = Assert.Single(Assert.Single(facts.Details).Cells);
            Assert.Equal("Approved", cell.ProtectedObserved);
            Assert.Equal("Rejected", cell.ProtectedExpected);
            Assert.False(cell.Matched);
        }

        [Fact]
        public void PageLifecycle_FailsAtTheCutWithTheLaterCompletedPollsCells_WhenTwoCompletedPollsReadOtherValues()
        {
            EffectFacts facts = CollectionAtTheCut(ScriptedPage.Observation(ProviderOperationStatus.Completed,
                "Pending"), ScriptedPage.Observation(ProviderOperationStatus.Completed, "Approved"));

            FailedAtTheCut(facts, true);
            ComparisonCell cell = Assert.Single(Assert.Single(facts.Details).Cells);
            Assert.Equal("Approved", cell.ProtectedObserved);
            Assert.Equal("Rejected", cell.ProtectedExpected);
            Assert.False(cell.Matched);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let the earlier matching observation end with unknown completion.
        //◇   Because:    A completed matching read ends the line at once, so only an uncertain one can precede a
        //◇               later poll. It neither satisfies the line nor leaves its cells on it.
        [Fact]
        public void PageLifecycle_StillFailsAtTheCutWithoutTheUncertainPollsCells_WhenAnUnknownPollMatchedBeforeTheLastExpired()
        {
            EffectFacts facts = CollectionAtTheCut(ScriptedPage.Observation(
                ProviderOperationStatus.CompletionUnknown, "Rejected"), Unfinished(ProviderOperationStatus.Expired));

            FailedAtTheCut(facts, false);
            Assert.False(facts.Polls[0].Satisfied);
            Assert.Empty(facts.Details);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Advance the clock to the cut inside the second read.
        //◇   Because:    That read is then the last poll before expiry, whatever it answers.
        private EffectFacts CollectionAtTheCut(ProviderObservation first, ProviderObservation last)
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            TimeSpan interval = TimeSpan.FromMilliseconds(100);
            TimeSpan bound = TimeSpan.FromSeconds(1);
            page.OnObserve = call =>
            {
                if (call.Index == 1) return first;
                world.Clock.Advance(bound);
                return last;
            };
            var run = new Background<EffectFacts>(() => world.Pages.Perform(world.Read(session,
                CommandIntent.VerifyCollection, "#pay", ImmutableArray.Create("Rejected"), interval, bound),
                CancellationToken.None));
            world.Clock.AwaitArmed(interval, 1);
            world.Clock.Advance(interval);
            EffectFacts facts = run.Result();
            Assert.Equal(2, world.Log.Count("page1.Observe:TableRow"));
            return facts;
        }

        private static ProviderObservation Unfinished(ProviderOperationStatus status)
        {
            return new ProviderObservation(status, ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed, null);
        }

        private static void FailedAtTheCut(EffectFacts facts, bool lastCompleted)
        {
            Assert.Equal(EffectStatus.Concluded, facts.Status);
            Assert.Equal(ObjectiveResultKind.Failed, facts.Conclusion);
            Assert.True(facts.BudgetExpired);
            Assert.Equal(2, facts.Polls.Length);
            Assert.False(facts.Polls[1].Satisfied);
            Assert.Equal(lastCompleted, facts.CompletionObserved);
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Vary one observation fact at a time.
        //◇   Because:    Provider Completed alone cannot qualify a missing target, a wrong cell count or an unread
        //◇               value.
        [Fact]
        public void PageLifecycle_QualifiesAPureReadOnItsOwnShape_KeepingEmptyAbsentAndMissingDistinct()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var attribute = new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                ImmutableArray<string>.Empty, "data-testid");
            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "");
            EffectFacts empty = world.Pages.Perform(world.Getter(session, "#cell", attribute, Budget),
                CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, empty.Status);
            Assert.Equal(ObjectiveResultKind.Succeeded, empty.Conclusion);
            ComparisonCell observed = Assert.Single(Assert.Single(empty.Details).Cells);
            Assert.Equal("", observed.ProtectedObserved);
            Assert.Equal(Disposition.Observed, observed.Observation);
            Assert.Null(observed.ProtectedExpected);
            Assert.Null(observed.Matcher);
            Assert.False(observed.Matched);

            page.OnObserve = call => ScriptedPage.AbsentCell("data-testid");
            EffectFacts absent = world.Pages.Perform(world.Getter(session, "#cell", attribute, Budget),
                CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, absent.Conclusion);
            Assert.Null(Assert.Single(Assert.Single(absent.Details).Cells).ProtectedObserved);

            EffectFacts absentText = world.Pages.Perform(world.Getter(session, "#cell", text, Budget),
                CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Failed, absentText.Conclusion);

            page.OnObserve = call => ScriptedPage.NoCell("target-missing");
            EffectFacts missing = world.Pages.Perform(world.Getter(session, "#cell", attribute, Budget),
                CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, missing.Status);
            Assert.Equal(ObjectiveResultKind.Failed, missing.Conclusion);
            Assert.False(missing.BudgetExpired);
            Assert.Empty(Assert.Single(missing.Details).Cells);

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "a", "b");
            Assert.Equal(ObjectiveResultKind.Failed,
                world.Pages.Perform(world.Getter(session, "#cell", attribute, Budget),
                    CancellationToken.None).Conclusion);

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Failed, "x");
            Assert.Equal(ObjectiveResultKind.Failed,
                world.Pages.Perform(world.Getter(session, "#cell", attribute, Budget),
                    CancellationToken.None).Conclusion);

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.CompletionUnknown, "x");
            EffectFacts unknown = world.Pages.Perform(world.Getter(session, "#cell", attribute, Budget),
                CancellationToken.None);
            Assert.Equal(EffectStatus.CompletionUnknown, unknown.Status);
            Assert.Null(unknown.Conclusion);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Advance beyond 100 ms before the first unknown answer.
        //◇   Because:    Re-polling or silently shortening the budget must change the result.
        [Fact]
        public void PageLifecycle_ReadsAPureReadExactlyOnce_WhateverItFindsAndHoweverSlowly()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var attribute = new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                ImmutableArray<string>.Empty, "data-testid");

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.CompletionUnknown, "x");
            EffectFacts unknown = world.Pages.Perform(world.Getter(session, "#cell", attribute,
                TimeSpan.FromSeconds(5)), CancellationToken.None);
            Assert.Equal(EffectStatus.CompletionUnknown, unknown.Status);
            Assert.Single(unknown.Polls);
            Assert.Equal(1, world.Log.Count("page1.Observe:Attribute"));

            page.OnObserve = call =>
            {
                world.Clock.Advance(TimeSpan.FromMilliseconds(250));
                return ScriptedPage.Observation(ProviderOperationStatus.Completed, "slow");
            };
            EffectFacts slow = world.Pages.Perform(world.Getter(session, "#cell", attribute,
                TimeSpan.FromSeconds(5)), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, slow.Conclusion);
            Assert.False(slow.BudgetExpired);
            Assert.Single(slow.Polls);
            Assert.Equal("slow", Assert.Single(Assert.Single(slow.Details).Cells).ProtectedObserved);
            Assert.Equal(2, world.Log.Count("page1.Observe:Attribute"));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Arm a later true read.
        //◇   Because:    The mode ends the read loop without shortening the original cut.
        [Fact]
        public void PageLifecycle_FailsASingleVerificationOnItsFirstFalseObservation_WithoutASecondRead()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed,
                call.Index == 1 ? "loading" : "ready");
            EffectFacts facts = world.Pages.Perform(world.SingleVerification(session, "#status",
                ImmutableArray.Create("ready"), TimeSpan.FromSeconds(5)), CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, facts.Status);
            Assert.Equal(ObjectiveResultKind.Failed, facts.Conclusion);
            Assert.False(facts.BudgetExpired);
            Assert.False(Assert.Single(facts.Polls).Satisfied);
            Assert.Equal(1, world.Log.Count("page1.Observe:TextContent"));
            Assert.False(Assert.Single(Assert.Single(facts.Details).Cells).Matched);

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "ready");
            EffectFacts passed = world.Pages.Perform(world.SingleVerification(session, "#status",
                ImmutableArray.Create("ready"), TimeSpan.FromSeconds(5)), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, passed.Conclusion);
            Assert.Single(passed.Polls);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the provider answer fixed under both polarities.
        //◇   Because:    Only per-observation negation can keep unread cells from passing.
        [Fact]
        public void PageLifecycle_NeverPassesANegatedVerification_OnAValueItNeverRead()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            ImmutableArray<string> expected = ImmutableArray.Create("Payroll.QuickEntry");
            var attribute = new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                ImmutableArray<string>.Empty, "value");

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "Something else");
            EffectFacts held = world.Pages.Perform(world.SingleVerification(session, "#combo", expected, Budget,
                MatchRule.Contains, true, attribute), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, held.Conclusion);
            Assert.True(Assert.Single(Assert.Single(held.Details).Cells).Matched);

            page.OnObserve = call => ScriptedPage.NoCell("target-missing");
            EffectFacts missing = world.Pages.Perform(world.SingleVerification(session, "#combo", expected, Budget,
                MatchRule.Contains, true, attribute), CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, missing.Status);
            Assert.Equal(ObjectiveResultKind.Failed, missing.Conclusion);

            page.OnObserve = call => ScriptedPage.AbsentCell("value");
            Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(world.SingleVerification(session,
                "#combo", expected, Budget, MatchRule.Contains, true, attribute),
                CancellationToken.None).Conclusion);

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.CompletionUnknown, "x");
            EffectFacts unknown = world.Pages.Perform(world.SingleVerification(session, "#combo", expected, Budget,
                MatchRule.Contains, true, attribute), CancellationToken.None);
            Assert.Equal(EffectStatus.CompletionUnknown, unknown.Status);
            Assert.Null(unknown.Conclusion);

            foreach (ProviderObservation answer in new[] { ScriptedPage.NoCell("target-missing"),
                ScriptedPage.AbsentCell("value") })
            {
                page.OnObserve = call => answer;
                Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(world.SingleVerification(session,
                    "#combo", expected, Budget, MatchRule.Contains, false, attribute),
                    CancellationToken.None).Conclusion);
            }
        }

        //◆ Invariant:    Use a fresh page per rule because its call index spans that page’s lifetime. The first
        //◆               observation must be a mismatch and only the next could pass.
        [Fact]
        public void PageLifecycle_SettlesASingleVerificationOnItsFirstObservation_UnderEveryRule()
        {
            var rules = new[] { MatchRule.OrdinalEquals, MatchRule.Contains, MatchRule.StartsWith,
                MatchRule.EqualsAsciiIgnoreCase };
            var expectations = new[] { "01 - Weekly", "Delete import?", "01 -", "dd" };
            var matching = new[] { "01 - Weekly", "a Delete import? b", "01 - Weekly", "DD" };
            for (int at = 0; at < rules.Length; at++)
            {
                string later = matching[at];
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed,
                    call.Index == 1 ? "Ä never" : later);
                EffectFacts failed = world.Pages.Perform(world.SingleVerification(session, "#status",
                    ImmutableArray.Create(expectations[at]), TimeSpan.FromSeconds(5), rules[at]),
                    CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, failed.Status);
                Assert.Equal(ObjectiveResultKind.Failed, failed.Conclusion);
                Assert.False(failed.BudgetExpired);
                Assert.False(Assert.Single(failed.Polls).Satisfied);
                Assert.Equal(1, world.Log.Count("page1.Observe:TextContent"));

                EffectFacts passed = world.Pages.Perform(world.SingleVerification(session, "#status",
                    ImmutableArray.Create(expectations[at]), TimeSpan.FromSeconds(5), rules[at]),
                    CancellationToken.None);
                Assert.Equal(ObjectiveResultKind.Succeeded, passed.Conclusion);
                Assert.Single(passed.Polls);
                Assert.Equal(2, world.Log.Count("page1.Observe:TextContent"));
            }
        }

        //◆ Scope:
        //◆   Covers:     A directly supplied undeclared rule reaches the typed boundary.
        //◆   Excludes:   External vocabulary or wire reachability.
        [Fact]
        public void PageLifecycle_RefusesAnUndeclaredComparisonRule_BeforeAnyProviderUse()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "Hello Mega");
            ImmutableArray<string> expected = ImmutableArray.Create("Hello Mega");

            foreach (MatchRule undeclared in new[] { (MatchRule)(-1), (MatchRule)4 })
            {
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(world.SingleVerification(session,
                    "#greeting", expected, Budget, undeclared), CancellationToken.None).Status);
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                    CommandIntent.VerifyProperty, "#greeting", null, expected, null,
                    TimeSpan.FromMilliseconds(50), world.Cut(Budget),
                    new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                        ImmutableArray<string>.Empty), false, undeclared), CancellationToken.None).Status);
            }
            Assert.Equal(0, world.Log.Count("page1.Observe:TextContent"));

            EffectFacts healthy = world.Pages.Perform(world.SingleVerification(session, "#greeting", expected,
                Budget, MatchRule.OrdinalEquals), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, healthy.Conclusion);
            Assert.Equal(1, world.Log.Count("page1.Observe:TextContent"));
        }

        [Fact]
        public void PageLifecycle_RefusesAPureReadCarryingAnExpectedValueOrAMisplacedAttributeName()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var attribute = new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                ImmutableArray<string>.Empty, "data-testid");
            var unnamed = new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                ImmutableArray<string>.Empty);
            var misplaced = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty, "data-testid");

            Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                CommandIntent.ObserveValue, "#cell", null, ImmutableArray.Create("expected"), null,
                TimeSpan.Zero, world.Cut(Budget), attribute, true), CancellationToken.None).Status);
            Assert.Equal(EffectStatus.Refused, world.Pages.Perform(world.Getter(session, "#cell", unnamed, Budget),
                CancellationToken.None).Status);
            Assert.Equal(EffectStatus.Refused, world.Pages.Perform(world.Getter(session, "#cell", misplaced,
                Budget), CancellationToken.None).Status);
            Assert.Equal(EffectStatus.Refused, world.Pages.Perform(world.Getter(session, "", attribute, Budget),
                CancellationToken.None).Status);
            Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                CommandIntent.ObserveValue, "#cell", null, ImmutableArray<string>.Empty, null,
                TimeSpan.FromMilliseconds(50), world.Cut(Budget), attribute, true),
                CancellationToken.None).Status);
            Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                CommandIntent.VerifyProperty, "#status", null, ImmutableArray.Create("ready"), null,
                TimeSpan.Zero, world.Cut(Budget),
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty)),
                CancellationToken.None).Status);
            Assert.Equal(0, world.Log.Count("page1.Observe:Attribute"));
            Assert.Equal(0, world.Log.Count("page1.Observe:TextContent"));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Admit U+00A0 and U+2003 controls.
        //◇   Because:    Char.IsWhiteSpace would silently refuse text the XPath whitespace rule preserves.
        [Fact]
        public void PageLifecycle_RefusesAHalfBlankOrComparedTextProbe_AndAdmitsANonBreakingSpaceAsRealText()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();

            foreach (BrowserReadKind kind in new[] { BrowserReadKind.TextProbeFull, BrowserReadKind.TextProbePartial })
            {
                foreach (string[] sides in new[]
                {
                    new[] { (string)null, "t" }, new[] { "v", (string)null }, new[] { null, (string)null },
                    new[] { "", "t" }, new[] { "v", "" }, new[] { " ", "t" }, new[] { "v", "\t" },
                    new[] { "v", "\r\n" }, new[] { "  \t ", "t" }
                })
                    Assert.Equal(EffectStatus.Refused, world.Pages.Perform(Probing(world, session, kind,
                        sides[0], sides[1], ImmutableArray<string>.Empty), CancellationToken.None).Status);

                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(Probing(world, session, kind, "v", "t",
                    ImmutableArray.Create("true")), CancellationToken.None).Status);

                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                    CommandIntent.VerifyProperty, "#cell", null, ImmutableArray<string>.Empty, null,
                    TimeSpan.FromMilliseconds(50), world.Cut(Budget),
                    new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null, "v", "t"),
                    false, MatchRule.Contains), CancellationToken.None).Status);
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                    CommandIntent.VerifyProperty, "#cell", null, ImmutableArray<string>.Empty, null,
                    TimeSpan.FromMilliseconds(50), world.Cut(Budget),
                    new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null, "v", "t"),
                    false, MatchRule.OrdinalEquals, true), CancellationToken.None).Status);

                foreach (CommandIntent intent in new[] { CommandIntent.ObserveValue, CommandIntent.WaitCondition,
                    CommandIntent.VerifyCollection })
                    Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                        intent, "#cell", null, ImmutableArray<string>.Empty, null,
                        TimeSpan.FromMilliseconds(50), world.Cut(Budget),
                        new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null, "v", "t")),
                        CancellationToken.None).Status);
            }

            foreach (BrowserReadKind kind in new[] { BrowserReadKind.TextContent, BrowserReadKind.ControlValue,
                BrowserReadKind.ChildElementCount })
            {
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(world.Getter(session, "#cell",
                    new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null, "v", null),
                    Budget), CancellationToken.None).Status);
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(world.Getter(session, "#cell",
                    new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null, null, "t"),
                    Budget), CancellationToken.None).Status);
            }

            Assert.Equal(0, world.Log.Count("page1.Observe:TextProbeFull"));
            Assert.Equal(0, world.Log.Count("page1.Observe:TextProbePartial"));
        }

        private static PerformRequest Probing(PageLifecycleWorld world, SessionRef session, BrowserReadKind kind,
            string probeValue, string probeText, ImmutableArray<string> expected)
        {
            return new PerformRequest(session, CommandIntent.VerifyProperty, "#cell", null, expected, null,
                TimeSpan.FromMilliseconds(50), world.Cut(Budget),
                new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null, probeValue,
                    probeText));
        }

        [Fact]
        public void PageLifecycle_IssuesAReplacementAsItsOwnActingIntent_RequiringAnAttemptAndNoReadSelection()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();

            EffectFacts replaced = world.Pages.Perform(world.Action(session, CommandIntent.ReplaceText, "#field",
                "Ada", "replace-1", Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, replaced.Status);
            Assert.Equal(ObjectiveResultKind.Succeeded, replaced.Conclusion);
            Assert.Equal(1, world.Log.Count("page1.Execute:ReplaceText"));
            Assert.Equal(0, world.Log.Count("page1.Execute:EnterText"));

            Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                CommandIntent.ReplaceText, "#field", "Ada", ImmutableArray<string>.Empty, null,
                TimeSpan.FromMilliseconds(100), world.Cut(Budget), BrowserReadSelection.None),
                CancellationToken.None).Status);
            Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                CommandIntent.ReplaceText, "#field", "Ada", ImmutableArray<string>.Empty,
                world.Attempt("replace-2"), TimeSpan.FromMilliseconds(100), world.Cut(Budget),
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty)),
                CancellationToken.None).Status);
            Assert.Equal(1, world.Log.Count("page1.Execute:ReplaceText"));
        }

        //◆ Scope:
        //◆   Covers:     Actual local text-pattern engine over scripted page observations.
        //◆   Excludes:   A real browser evaluation.
        [Fact]
        public void PageLifecycle_DecidesAFlaggedValueByTheEngine_RefusingAnInvalidPatternBeforeAnyProviderCall()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "Order 10423");

            EffectFacts held = world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create("^Order [0-9]+$"), false), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, held.Conclusion);
            ComparisonCell cell = Assert.Single(Assert.Single(held.Details).Cells);
            Assert.Equal("Order 10423", cell.ProtectedObserved);
            Assert.Equal("^Order [0-9]+$", cell.ProtectedExpected);
            Assert.Equal(ObservedComparison.PatternMatcher, cell.Matcher);
            Assert.True(cell.Matched);

            Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create("^Invoice"), false), CancellationToken.None).Conclusion);
            EffectFacts denied = world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create("^Invoice"), true), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, denied.Conclusion);
            Assert.Equal(ObservedComparison.NotPatternMatcher,
                Assert.Single(Assert.Single(denied.Details).Cells).Matcher);

            Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(world.SingleVerification(session,
                "#status", ImmutableArray.Create("^Order [0-9]+$"), Budget, selection: text),
                CancellationToken.None).Conclusion);
            int dispatched = world.Log.Count("page1.Observe:TextContent");

            foreach (string invalid in new[] { "(", "[a-", "a{2,1}", "(?<", "\\" })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(Patterned(world, session, text,
                    ImmutableArray.Create(invalid), false), CancellationToken.None).Status);
            Assert.Equal(dispatched, world.Log.Count("page1.Observe:TextContent"));

            foreach (ImmutableArray<bool> shape in new[]
            {
                ImmutableArray.Create(true, false), ImmutableArray<bool>.Empty, ImmutableArray.Create(false)
            })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                    CommandIntent.VerifyProperty, "#status", null, ImmutableArray.Create("^Order"), null,
                    TimeSpan.Zero, world.Cut(Budget), text, true, MatchRule.OrdinalEquals, false, shape),
                    CancellationToken.None).Status);
            Assert.Equal(EffectStatus.Refused, world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create(""), false), CancellationToken.None).Status);
            Assert.Equal(dispatched, world.Log.Count("page1.Observe:TextContent"));

            foreach (BrowserReadKind carried in new[] { BrowserReadKind.ControlValue, BrowserReadKind.Attribute })
            {
                var reading = new BrowserReadSelection(carried, null, null, ImmutableArray<string>.Empty,
                    carried == BrowserReadKind.Attribute ? "data-x" : null);
                Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(Patterned(world, session,
                    reading, ImmutableArray.Create("^Order [0-9]+$"), false),
                    CancellationToken.None).Conclusion);
            }
            foreach (BrowserReadSelection refused in new[]
            {
                new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.TextProbeFull, null, null, ImmutableArray<string>.Empty, null, "a", "b")
            })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(Patterned(world, session, refused,
                    ImmutableArray.Create("^Order"), false), CancellationToken.None).Status);

            foreach (MatchRule rule in new[] { MatchRule.Contains, MatchRule.StartsWith,
                MatchRule.EqualsAsciiIgnoreCase })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                    CommandIntent.VerifyProperty, "#status", null, ImmutableArray.Create("^Order"), null,
                    TimeSpan.Zero, world.Cut(Budget), text, true, rule, false,
                    ImmutableArray.Create(true)), CancellationToken.None).Status);
        }

        [Fact]
        public void PageLifecycle_LeavesAPatternUndecidedOnAnUnreadValue_NeverFalseAndNeverANegatedPass()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);

            page.OnObserve = call => ScriptedPage.NoCell("target-missing");
            foreach (bool negated in new[] { false, true })
                Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(Patterned(world, session, text,
                    ImmutableArray.Create(".*"), negated), CancellationToken.None).Conclusion);

            page.OnObserve = call => ScriptedPage.AbsentCell("text");
            foreach (bool negated in new[] { false, true })
                Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(Patterned(world, session, text,
                    ImmutableArray.Create(".*"), negated), CancellationToken.None).Conclusion);

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.CompletionUnknown, "x");
            foreach (bool negated in new[] { false, true })
            {
                EffectFacts unknown = world.Pages.Perform(Patterned(world, session, text,
                    ImmutableArray.Create(".*"), negated), CancellationToken.None);
                Assert.Equal(EffectStatus.CompletionUnknown, unknown.Status);
                Assert.Null(unknown.Conclusion);
            }

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "anything");
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create(".*"), false), CancellationToken.None).Conclusion);
        }

        //◆ Invariant:    The pattern engine ceiling expires while the operation budget stays open; no sleep or clock
        //◆               ordinal selects the boundary.
        [Fact]
        public void PageLifecycle_LeavesOneObservationUnestablished_WhenItsOwnPatternWasNeverDecided()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);
            const string Catastrophic = "^(a+)+$";
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed,
                new string('a', 40) + "!");

            foreach (bool negated in new[] { false, true })
            {
                EffectFacts undecided = world.Pages.Perform(Patterned(world, session, text,
                    ImmutableArray.Create(Catastrophic), negated), CancellationToken.None);
                Assert.Equal(EffectStatus.CompletionUnknown, undecided.Status);
                Assert.Null(undecided.Conclusion);
                Assert.False(undecided.BudgetExpired);
                Assert.True(undecided.CompletionObserved);
                Assert.False(Assert.Single(Assert.Single(undecided.Details).Cells).Matched);
            }

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "loading");
            EffectFacts literal = world.Pages.Perform(world.SingleVerification(session, "#status",
                ImmutableArray.Create("ready"), Budget, selection: text), CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, literal.Status);
            Assert.Equal(ObjectiveResultKind.Failed, literal.Conclusion);

            page.OnObserve = call => ScriptedPage.AbsentCell("text");
            foreach (bool negated in new[] { false, true })
            {
                EffectFacts unread = world.Pages.Perform(Patterned(world, session, text,
                    ImmutableArray.Create("^ready$"), negated), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, unread.Status);
                Assert.Equal(ObjectiveResultKind.Failed, unread.Conclusion);
            }

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "ready");
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(world.SingleVerification(session,
                "#status", ImmutableArray.Create("ready"), Budget, selection: text),
                CancellationToken.None).Conclusion);
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create("^rea.y$"), false), CancellationToken.None).Conclusion);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Advance inside Observe with a pattern that genuinely matches.
        //◇   Because:    The page reads before expiry but evaluation is unasked. A non-neutral WaitExpired can become a
        //◇               definite authored failure, so unknown is required. Literal controls keep normal expiry and all
        //◇               legs preserve the budget fact.
        [Fact]
        public void PageLifecycle_ConcludesNothingForAnUndecidedPattern_WhenTheBudgetEndedBeforeItWasAsked()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);
            page.OnObserve = call =>
            {
                world.Clock.Advance(Budget + TimeSpan.FromSeconds(1));
                return ScriptedPage.Observation(ProviderOperationStatus.Completed, "ready");
            };

            foreach (bool negated in new[] { false, true })
            {
                EffectFacts expired = world.Pages.Perform(Patterned(world, session, text,
                    ImmutableArray.Create("^ready$"), negated), CancellationToken.None);
                Assert.Equal(EffectStatus.CompletionUnknown, expired.Status);
                Assert.Null(expired.Conclusion);
                Assert.True(expired.BudgetExpired);
                Assert.True(expired.CompletionObserved);
                Assert.False(Assert.Single(Assert.Single(expired.Details).Cells).Matched);
            }

            foreach (string observedText in new[] { "loading", "ready" })
            {
                page.OnObserve = call =>
                {
                    world.Clock.Advance(Budget + TimeSpan.FromSeconds(1));
                    return ScriptedPage.Observation(ProviderOperationStatus.Completed, observedText);
                };
                EffectFacts literal = world.Pages.Perform(world.SingleVerification(session, "#status",
                    ImmutableArray.Create("ready"), Budget, selection: text), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, literal.Status);
                Assert.Equal(ObjectiveResultKind.Failed, literal.Conclusion);
                Assert.True(literal.BudgetExpired);
            }

            page.OnObserve = call =>
            {
                world.Clock.Advance(Budget + TimeSpan.FromSeconds(1));
                return ScriptedPage.Observation(ProviderOperationStatus.Completed, "ready");
            };
            EffectFacts waited = world.Pages.Perform(PatternWait(world, session, text,
                ImmutableArray.Create("^ready$"), ImmutableArray.Create(true), TimeSpan.FromMilliseconds(10),
                Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.CompletionUnknown, waited.Status);
            Assert.Null(waited.Conclusion);
            Assert.True(waited.BudgetExpired);

            EffectFacts literalWait = world.Pages.Perform(PatternWait(world, session, text,
                ImmutableArray.Create("^ready$"), default(ImmutableArray<bool>), TimeSpan.FromMilliseconds(10),
                Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, literalWait.Status);
            Assert.Equal(ObjectiveResultKind.WaitExpired, literalWait.Conclusion);
            Assert.True(literalWait.BudgetExpired);
        }

        private static PerformRequest PatternWait(PageLifecycleWorld world, SessionRef session,
            BrowserReadSelection selection, ImmutableArray<string> expected, ImmutableArray<bool> flags,
            TimeSpan interval, TimeSpan bound)
        {
            return new PerformRequest(session, CommandIntent.WaitCondition, "#status", null, expected, null,
                interval, world.Cut(bound), selection, false, MatchRule.OrdinalEquals, false, flags);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Calibrate the unreadable closing read inside the actual Observe call.
        //◇   Because:    Reusing the pre-engine clock would falsely pass the matching pattern; the healthy leg makes
        //◇               that error visible.
        [Fact]
        public void PageLifecycle_KeepsNoReadingAtAll_WhenTheClockAfterThePatternEngineCannotBeRead()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);
            page.OnObserve = call =>
            {
                int atObserve = world.Host.Readings;
                world.Host.Unreadable = reading => reading > atObserve + 1;
                return ScriptedPage.Observation(ProviderOperationStatus.Completed, "ready");
            };

            EffectFacts unread = world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create("^ready$"), false), CancellationToken.None);
            Assert.Equal(EffectStatus.CompletionUnknown, unread.Status);
            Assert.Null(unread.Conclusion);
            Assert.Null(unread.Ended);
            Assert.False(unread.BudgetExpired);
            Assert.Single(Assert.Single(unread.Details).Cells);

            world.Host.Unreadable = null;
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "ready");
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create("^ready$"), false), CancellationToken.None).Conclusion);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Run the engine ceiling before the operation cut, then expire between polls.
        //◇   Because:    The answer must come from the last actual poll, not a refused re-read. A later settled
        //◇               mismatch is the discriminating control.
        [Fact]
        public void PageLifecycle_ConcludesNothingForATimedOutRegexWait_AndStillExpiresOneThatWasAnswered()
        {
            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);
            const string Catastrophic = "^(a+)+$";
            string undecidable = new string('a', 40) + "!";
            TimeSpan interval = TimeSpan.FromMilliseconds(100);
            TimeSpan bound = TimeSpan.FromSeconds(1);

            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, undecidable);
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                var run = new Background<EffectFacts>(() => world.Pages.Perform(PatternWait(world, session, text,
                    ImmutableArray.Create(Catastrophic), ImmutableArray.Create(true), interval, bound),
                    CancellationToken.None));
                world.Clock.AwaitArmed(interval, 1);
                world.Clock.Advance(bound);
                EffectFacts timedOut = run.Result();
                Assert.Equal(EffectStatus.CompletionUnknown, timedOut.Status);
                Assert.Null(timedOut.Conclusion);
                Assert.True(timedOut.BudgetExpired);
                Assert.True(timedOut.CompletionObserved);
                Assert.False(Assert.Single(Assert.Single(timedOut.Details).Cells).Matched);
                Assert.Equal(undecidable, Assert.Single(Assert.Single(timedOut.Details).Cells).ProtectedObserved);
            }

            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed,
                    call.Index == 1 ? undecidable : "b");
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                var run = new Background<EffectFacts>(() => world.Pages.Perform(PatternWait(world, session, text,
                    ImmutableArray.Create(Catastrophic), ImmutableArray.Create(true), interval, bound),
                    CancellationToken.None));
                world.Clock.AwaitArmed(interval, 1);
                world.Clock.Advance(interval);
                world.Clock.AwaitArmed(interval, 2);
                world.Clock.Advance(bound);
                EffectFacts settled = run.Result();
                Assert.Equal(EffectStatus.Concluded, settled.Status);
                Assert.Equal(ObjectiveResultKind.WaitExpired, settled.Conclusion);
                Assert.True(settled.BudgetExpired);
                Assert.Equal(2, settled.Polls.Length);
                Assert.All(settled.Polls, poll => Assert.False(poll.Satisfied));
                Assert.Equal("b", Assert.Single(Assert.Single(settled.Details).Cells).ProtectedObserved);
            }

            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, undecidable);
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                var run = new Background<EffectFacts>(() => world.Pages.Perform(PatternWait(world, session, text,
                    ImmutableArray.Create(Catastrophic), default(ImmutableArray<bool>), interval, bound),
                    CancellationToken.None));
                world.Clock.AwaitArmed(interval, 1);
                world.Clock.Advance(bound);
                EffectFacts literal = run.Result();
                Assert.Equal(EffectStatus.Concluded, literal.Status);
                Assert.Equal(ObjectiveResultKind.WaitExpired, literal.Conclusion);
                Assert.True(literal.BudgetExpired);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Make later positions genuinely match.
        //◇   Because:    An unasked but observed position still has default Undecided; that default cannot become match
        //◇               evidence.
        [Fact]
        public void PageLifecycle_RecordsNoMatchForAPositionItNeverAsked_WhenEvaluationStopsPartway()
        {
            using (var withdrawal = new CancellationTokenSource())
            {
                var patterns = new ControlledPatternMatch();
                var world = _resources.World(patterns);
                var page = new ScriptedPage(world.Log, "page1");
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                var row = new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "r1",
                    ImmutableArray.Create("a", "b", "c"));
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed,
                    "first", "second", "third");
                patterns.AfterNextDecision = withdrawal.Cancel;
                var expected = ImmutableArray.Create("^first$", "^second$", "^third$");
                var flags = ImmutableArray.Create(true, true, true);
                EffectFacts partial = world.Pages.Perform(new PerformRequest(session,
                    CommandIntent.VerifyCollection, "#table", null, expected, null, TimeSpan.Zero,
                    world.Cut(Budget), row, true, MatchRule.OrdinalEquals, false, flags), withdrawal.Token);

                Assert.Equal(new[] { "^first$" }, patterns.Decisions);
                Assert.Equal(EffectStatus.CompletionUnknown, partial.Status);
                Assert.Null(partial.Conclusion);
                Assert.False(partial.BudgetExpired);
                Assert.True(partial.CompletionObserved);
                Assert.All(Assert.Single(partial.Details).Cells, cell => Assert.False(cell.Matched));

                EffectFacts healthy = world.Pages.Perform(new PerformRequest(session,
                    CommandIntent.VerifyCollection, "#table", null, expected, null, TimeSpan.Zero,
                    world.Cut(Budget), row, true, MatchRule.OrdinalEquals, false, flags), CancellationToken.None);
                Assert.Equal(ObjectiveResultKind.Succeeded, healthy.Conclusion);
                Assert.Equal(new[] { "^first$", "^first$", "^second$", "^third$" }, patterns.Decisions);
            }
        }

        private static PerformRequest Patterned(PageLifecycleWorld world, SessionRef session,
            BrowserReadSelection selection, ImmutableArray<string> expected, bool negated)
        {
            return new PerformRequest(session, CommandIntent.VerifyProperty, "#status", null, expected, null,
                TimeSpan.Zero, world.Cut(Budget), selection, true, MatchRule.OrdinalEquals, negated,
                ImmutableArray.Create(true));
        }

        [Fact]
        public void PageLifecycle_CheckedStateComparesOneBooleanAndRefusesMalformedInputBeforeDispatch()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var state = new BrowserReadSelection(BrowserReadKind.CheckedState, null, null, ImmutableArray<string>.Empty);
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "false");
            EffectFacts mismatch = world.Pages.Perform(world.SingleVerification(session, "#choice",
                ImmutableArray.Create("true"), Budget, selection: state), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Failed, mismatch.Conclusion);
            ComparisonCell cell = Assert.Single(Assert.Single(mismatch.Details).Cells);
            Assert.Equal("true", cell.ProtectedExpected);
            Assert.Equal("false", cell.ProtectedObserved);
            Assert.False(cell.Matched);
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(world.SingleVerification(session,
                "#choice", ImmutableArray.Create("false"), Budget, selection: state),
                CancellationToken.None).Conclusion);
            foreach (string value in new[] { "TRUE", "mixed", "", "1" })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(world.SingleVerification(session,
                    "#choice", ImmutableArray.Create(value), Budget, selection: state),
                    CancellationToken.None).Status);
            Assert.Equal(2, world.Log.Count("page1.Observe:CheckedState"));
        }

        //◆ Invariant:    Require each refusal to avoid dispatch; ignoring an invalid input after admission would fail.
        [Fact]
        public void PageLifecycle_AdmitsASelectorCountOnItsThreeReadingIntents_AndRefusesANoncanonicalCount()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var counting = new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty);

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "3");
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(world.SingleVerification(session,
                "#rows", ImmutableArray.Create("3"), Budget, selection: counting),
                CancellationToken.None).Conclusion);
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(world.Getter(session, "#rows",
                counting, Budget), CancellationToken.None).Conclusion);
            Assert.Equal(2, world.Log.Count("page1.Observe:SelectorMatchCount"));

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "2");
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(new PerformRequest(session,
                CommandIntent.VerifyProperty, "#rows", null, ImmutableArray.Create("0"), null, TimeSpan.Zero,
                world.Cut(Budget), counting, true, MatchRule.OrdinalEquals, true),
                CancellationToken.None).Conclusion);

            int dispatched = world.Log.Count("page1.Observe:SelectorMatchCount");

            foreach (PerformRequest refused in new[]
            {
                Counted(world, session, counting, CommandIntent.VerifyProperty, ImmutableArray.Create("3"),
                    MatchRule.Contains, false),
                Counted(world, session, counting, CommandIntent.VerifyProperty, ImmutableArray.Create("3"),
                    MatchRule.StartsWith, false),
                Counted(world, session, counting, CommandIntent.WaitCondition, ImmutableArray.Create("3"),
                    MatchRule.EqualsAsciiIgnoreCase, false),
                Counted(world, session, counting, CommandIntent.ObserveValue, ImmutableArray<string>.Empty,
                    MatchRule.OrdinalEquals, true),
                Counted(world, session, counting, CommandIntent.VerifyProperty, ImmutableArray<string>.Empty,
                    MatchRule.OrdinalEquals, false),
                Counted(world, session, counting, CommandIntent.WaitCondition,
                    ImmutableArray.Create("1", "2"), MatchRule.OrdinalEquals, false),
                Counted(world, session, counting, CommandIntent.ObserveValue, ImmutableArray.Create("3"),
                    MatchRule.OrdinalEquals, false),
                Counted(world, session, counting, CommandIntent.VerifyCollection, ImmutableArray.Create("3"),
                    MatchRule.OrdinalEquals, false)
            })
                Assert.Equal(EffectStatus.Refused,
                    world.Pages.Perform(refused, CancellationToken.None).Status);

            foreach (string noncanonical in new[] { "", " ", "0 ", " 0", "00", "01", "+1", "-1", "1.0", "1,0",
                "1e3", "one", "١", "2147483648", "99999999999999999999" })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(world.SingleVerification(session, "#rows",
                    ImmutableArray.Create(noncanonical), Budget, selection: counting),
                    CancellationToken.None).Status);
            foreach (string canonical in new[] { "0", "1", "2147483647" })
            {
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, canonical);
                Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(world.SingleVerification(session,
                    "#rows", ImmutableArray.Create(canonical), Budget, selection: counting),
                    CancellationToken.None).Conclusion);
            }

            Assert.Equal(dispatched + 3, world.Log.Count("page1.Observe:SelectorMatchCount"));

            foreach (BrowserReadKind other in new[] { BrowserReadKind.Visibility, BrowserReadKind.TextContent })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                    CommandIntent.WaitCondition, "#rows", null,
                    other == BrowserReadKind.Visibility
                        ? ImmutableArray<string>.Empty : ImmutableArray.Create("x"),
                    null, TimeSpan.FromMilliseconds(50), world.Cut(Budget),
                    new BrowserReadSelection(other, null, null, ImmutableArray<string>.Empty), false,
                    MatchRule.OrdinalEquals, true), CancellationToken.None).Status);
        }

        //◆ Invariant:    Require each refusal to avoid dispatch; ignoring an invalid input after admission would fail.
        [Fact]
        public void PageLifecycle_ComparesADisabledStateByExactEquality_AndRefusesEveryOtherShapeBeforeDispatch()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var state = new BrowserReadSelection(BrowserReadKind.DisabledState, null, null,
                ImmutableArray<string>.Empty);

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "true");
            EffectFacts held = world.Pages.Perform(world.SingleVerification(session, "#submit",
                ImmutableArray.Create("true"), Budget, selection: state), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, held.Conclusion);
            ComparisonCell cell = Assert.Single(Assert.Single(held.Details).Cells);
            Assert.Equal("true", cell.ProtectedObserved);
            Assert.Equal("true", cell.ProtectedExpected);
            Assert.True(cell.Matched);
            Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(world.SingleVerification(session,
                "#submit", ImmutableArray.Create("false"), Budget, selection: state),
                CancellationToken.None).Conclusion);
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(Counted(world, session, state,
                CommandIntent.VerifyProperty, ImmutableArray.Create("false"), MatchRule.OrdinalEquals, true),
                CancellationToken.None).Conclusion);
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(Counted(world, session, state,
                CommandIntent.WaitCondition, ImmutableArray.Create("true"), MatchRule.OrdinalEquals, false),
                CancellationToken.None).Conclusion);

            page.OnObserve = call => ScriptedPage.NoCell("target-missing");
            foreach (bool negated in new[] { false, true })
            {
                EffectFacts missing = world.Pages.Perform(Counted(world, session, state,
                    CommandIntent.VerifyProperty, ImmutableArray.Create("true"), MatchRule.OrdinalEquals, negated),
                    CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, missing.Status);
                Assert.Equal(ObjectiveResultKind.Failed, missing.Conclusion);
            }
            Assert.Equal(6, world.Log.Count("page1.Observe:DisabledState"));

            foreach (PerformRequest refused in new[]
            {
                Counted(world, session, state, CommandIntent.VerifyProperty, ImmutableArray.Create("true"),
                    MatchRule.Contains, false),
                Counted(world, session, state, CommandIntent.VerifyProperty, ImmutableArray.Create("true"),
                    MatchRule.StartsWith, false),
                Counted(world, session, state, CommandIntent.VerifyProperty, ImmutableArray.Create("true"),
                    MatchRule.EqualsAsciiIgnoreCase, false),
                Counted(world, session, state, CommandIntent.WaitCondition, ImmutableArray.Create("true"),
                    MatchRule.OrdinalEquals, true),
                Counted(world, session, state, CommandIntent.ObserveValue, ImmutableArray<string>.Empty,
                    MatchRule.OrdinalEquals, false),
                Counted(world, session, state, CommandIntent.VerifyProperty, ImmutableArray<string>.Empty,
                    MatchRule.OrdinalEquals, false),
                Counted(world, session, state, CommandIntent.WaitCondition, ImmutableArray.Create("true", "false"),
                    MatchRule.OrdinalEquals, false),
                Counted(world, session, state, CommandIntent.VerifyCollection, ImmutableArray.Create("true"),
                    MatchRule.OrdinalEquals, false),
                Patterned(world, session, state, ImmutableArray.Create("true"), false)
            })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(refused, CancellationToken.None).Status);
            foreach (string spelling in new[] { "", "TRUE", "True", "FALSE", "1", "0", " true", "true ",
                "disabled" })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(world.SingleVerification(session, "#submit",
                    ImmutableArray.Create(spelling), Budget, selection: state), CancellationToken.None).Status);
            Assert.Equal(6, world.Log.Count("page1.Observe:DisabledState"));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Answer the first poll with the other state and only the next with the awaited one.
        //◇   Because:    A wait that settled on its first read, or on any observed state, would conclude early.
        [Fact]
        public void PageLifecycle_SettlesADisabledStateWaitOnTheLaterPoll_AfterWitnessingTheOtherState()
        {
            var state = new BrowserReadSelection(BrowserReadKind.DisabledState, null, null,
                ImmutableArray<string>.Empty);
            TimeSpan interval = TimeSpan.FromMilliseconds(100);
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed,
                call.Index == 1 ? "true" : "false");
            PerformRequest enabled = new PerformRequest(session, CommandIntent.WaitCondition, "#submit", null,
                ImmutableArray.Create("false"), null, interval, world.Cut(Budget), state, false,
                MatchRule.OrdinalEquals, false);
            var run = new Background<EffectFacts>(() => world.Pages.Perform(enabled, CancellationToken.None));
            world.Clock.AwaitArmed(interval, 1);
            world.Clock.Advance(interval);
            EffectFacts facts = run.Result();
            Assert.Equal(EffectStatus.Concluded, facts.Status);
            Assert.Equal(ObjectiveResultKind.Succeeded, facts.Conclusion);
            Assert.Equal(2, facts.Polls.Length);
            Assert.False(facts.Polls[0].Satisfied);
            Assert.True(facts.Polls[1].Satisfied);
            ComparisonCell settled = Assert.Single(Assert.Single(facts.Details).Cells);
            Assert.Equal("false", settled.ProtectedObserved);
            Assert.Equal("false", settled.ProtectedExpected);
            Assert.True(settled.Matched);
        }

        //◆ Invariant:    Require each refusal to avoid dispatch; ignoring an invalid input after admission would fail.
        [Fact]
        public void PageLifecycle_KeysATableRowByExactlyOneOfRowKeyOrKeyElement_AndRefusesEveryOtherKeyingBeforeDispatch()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            ImmutableArray<string> result = ImmutableArray.Create("Result");
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "Approved");
            var keyed = new BrowserReadSelection(BrowserReadKind.TableRow, "Employee", null, result,
                keyElement: "text=\"Ada\"");
            Assert.Equal(ObjectiveResultKind.Succeeded,
                world.Pages.Perform(Collected(world, session, keyed), CancellationToken.None).Conclusion);
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(Collected(world, session,
                new BrowserReadSelection(BrowserReadKind.TableRow, "Employee", "Ada", result)),
                CancellationToken.None).Conclusion);
            Assert.Equal(2, world.Log.Count("page1.Observe:TableRow"));

            foreach (BrowserReadSelection refused in new[]
            {
                new BrowserReadSelection(BrowserReadKind.TableRow, "Employee", "Ada", result, keyElement: "text=\"Ada\""),
                new BrowserReadSelection(BrowserReadKind.TableRow, "Employee", null, result),
                new BrowserReadSelection(BrowserReadKind.TableRow, "Employee", null, result, keyElement: ""),
                new BrowserReadSelection(BrowserReadKind.TableRow, "", null, result, keyElement: "text=\"Ada\"")
            })
                Assert.Equal(EffectStatus.Refused,
                    world.Pages.Perform(Collected(world, session, refused), CancellationToken.None).Status);
            Assert.Equal(EffectStatus.Refused, world.Pages.Perform(world.SingleVerification(session, "#status",
                ImmutableArray.Create("Approved"), Budget, selection: new BrowserReadSelection(
                    BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty, keyElement: "text=\"Ada\"")),
                CancellationToken.None).Status);
            Assert.Equal(2, world.Log.Count("page1.Observe:TableRow"));
            Assert.Equal(0, world.Log.Count("page1.Observe:TextContent"));
        }

        private static PerformRequest Collected(PageLifecycleWorld world, SessionRef session,
            BrowserReadSelection selection)
        {
            return new PerformRequest(session, CommandIntent.VerifyCollection, "#pay", null,
                ImmutableArray.Create("Approved"), null, TimeSpan.Zero, world.Cut(Budget), selection, true,
                MatchRule.OrdinalEquals, false);
        }

        [Fact]
        public void PageLifecycle_SettlesASelectorCountOnlyOnACompletedObservation_NeverOnAnUnreadOne()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var counting = new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty);

            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "0");
            EffectFacts none = world.Pages.Perform(world.SingleVerification(session, "#rows",
                ImmutableArray.Create("0"), Budget, selection: counting), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, none.Conclusion);
            ComparisonCell counted = Assert.Single(Assert.Single(none.Details).Cells);
            Assert.Equal("0", counted.ProtectedObserved);
            Assert.Equal("0", counted.ProtectedExpected);
            Assert.True(counted.Matched);

            EffectFacts other = world.Pages.Perform(world.SingleVerification(session, "#rows",
                ImmutableArray.Create("1"), Budget, selection: counting), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Failed, other.Conclusion);
            Assert.False(other.BudgetExpired);

            Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(Counted(world, session, counting,
                CommandIntent.VerifyProperty, ImmutableArray.Create("0"), MatchRule.OrdinalEquals, true),
                CancellationToken.None).Conclusion);
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "4");
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(Counted(world, session, counting,
                CommandIntent.VerifyProperty, ImmutableArray.Create("0"), MatchRule.OrdinalEquals, true),
                CancellationToken.None).Conclusion);

            foreach (Func<PageCall, ProviderObservation> countless in new Func<PageCall, ProviderObservation>[]
            {
                call => ScriptedPage.NoCell("target-missing"),
                call => ScriptedPage.AbsentCell("selectorMatchCount"),
                call => ScriptedPage.Observation(ProviderOperationStatus.CompletionUnknown, "0")
            })
            {
                page.OnObserve = countless;
                foreach (bool negated in new[] { false, true })
                {
                    EffectFacts countlessRead = world.Pages.Perform(Counted(world, session, counting,
                        CommandIntent.VerifyProperty, ImmutableArray.Create("0"), MatchRule.OrdinalEquals,
                        negated), CancellationToken.None);
                    Assert.Equal(EffectStatus.CompletionUnknown, countlessRead.Status);
                    Assert.Null(countlessRead.Conclusion);
                    Assert.False(countlessRead.BudgetExpired);
                }
            }

            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "loading");
            EffectFacts literal = world.Pages.Perform(world.SingleVerification(session, "#status",
                ImmutableArray.Create("ready"), Budget, selection: text), CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, literal.Status);
            Assert.Equal(ObjectiveResultKind.Failed, literal.Conclusion);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare expiry between polls with a later unresolved attempted read.
        //◇   Because:    An earlier in-budget miss is retained only if no later read superseded it. A count arriving at
        //◇               expiry remains visible but establishes neither polarity. Exercise both unsettled and
        //◇               missing-cell shapes so neither gate alone suffices.
        [Fact]
        public void PageLifecycle_ConcludesNothingForACountItNeverRead_AndStillExpiresOneItDid()
        {
            var counting = new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty);
            TimeSpan interval = TimeSpan.FromMilliseconds(100);
            TimeSpan bound = TimeSpan.FromSeconds(1);

            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                EffectFacts unregistered = world.Pages.Perform(CountWait(world, session, counting,
                    ImmutableArray.Create("0"), false, interval, TimeSpan.Zero), CancellationToken.None);
                Assert.Equal(EffectStatus.CompletionUnknown, unregistered.Status);
                Assert.Null(unregistered.Conclusion);
                Assert.True(unregistered.BudgetExpired);
                Assert.Empty(unregistered.Polls);
                Assert.Equal(0, world.Log.Count("page1.Observe:SelectorMatchCount"));
            }

            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                page.OnObserve = call =>
                {
                    world.Clock.Advance(Budget + TimeSpan.FromSeconds(1));
                    return ScriptedPage.Observation(ProviderOperationStatus.CompletionUnknown);
                };
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                EffectFacts once = world.Pages.Perform(world.SingleVerification(session, "#rows",
                    ImmutableArray.Create("0"), Budget, selection: counting), CancellationToken.None);
                Assert.Equal(EffectStatus.CompletionUnknown, once.Status);
                Assert.Null(once.Conclusion);
                Assert.True(once.BudgetExpired);
                Assert.Single(once.Polls);
            }

            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.CompletionUnknown);
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                var run = new Background<EffectFacts>(() => world.Pages.Perform(CountWait(world, session,
                    counting, ImmutableArray.Create("0"), false, interval, bound), CancellationToken.None));
                world.Clock.AwaitArmed(interval, 1);
                world.Clock.Advance(interval);
                world.Clock.AwaitArmed(interval, 2);
                world.Clock.Advance(bound);
                EffectFacts unreadable = run.Result();
                Assert.Equal(EffectStatus.CompletionUnknown, unreadable.Status);
                Assert.Null(unreadable.Conclusion);
                Assert.True(unreadable.BudgetExpired);
                Assert.Equal(2, unreadable.Polls.Length);
            }

            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                page.OnObserve = call => call.Index == 1
                    ? ScriptedPage.Observation(ProviderOperationStatus.Completed, "3")
                    : ScriptedPage.Observation(ProviderOperationStatus.CompletionUnknown, "3");
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                var run = new Background<EffectFacts>(() => world.Pages.Perform(CountWait(world, session,
                    counting, ImmutableArray.Create("0"), false, interval, bound), CancellationToken.None));
                world.Clock.AwaitArmed(interval, 1);
                world.Clock.Advance(interval);
                world.Clock.AwaitArmed(interval, 2);
                world.Clock.Advance(bound);
                EffectFacts overtaken = run.Result();
                Assert.Equal(EffectStatus.CompletionUnknown, overtaken.Status);
                Assert.Null(overtaken.Conclusion);
                Assert.True(overtaken.BudgetExpired);
                Assert.Equal(2, overtaken.Polls.Length);
                Assert.All(overtaken.Polls, poll => Assert.False(poll.Satisfied));
            }

            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "3");
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                var run = new Background<EffectFacts>(() => world.Pages.Perform(CountWait(world, session,
                    counting, ImmutableArray.Create("0"), false, interval, bound), CancellationToken.None));
                world.Clock.AwaitArmed(interval, 1);
                world.Clock.Advance(bound);
                EffectFacts expired = run.Result();
                Assert.Equal(EffectStatus.Concluded, expired.Status);
                Assert.Equal(ObjectiveResultKind.WaitExpired, expired.Conclusion);
                Assert.True(expired.BudgetExpired);
                Assert.Single(expired.Polls);
                Assert.Equal("3", Assert.Single(Assert.Single(expired.Details).Cells).ProtectedObserved);
            }

            foreach (string authored in new[] { "0", "1" })
            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                page.OnObserve = call =>
                {
                    world.Clock.Advance(Budget + TimeSpan.FromSeconds(1));
                    return ScriptedPage.Observation(ProviderOperationStatus.Completed, "0");
                };
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                EffectFacts late = world.Pages.Perform(world.SingleVerification(session, "#rows",
                    ImmutableArray.Create(authored), Budget, selection: counting), CancellationToken.None);
                Assert.Equal(EffectStatus.CompletionUnknown, late.Status);
                Assert.Null(late.Conclusion);
                Assert.True(late.BudgetExpired);
                ComparisonCell lateCell = Assert.Single(Assert.Single(late.Details).Cells);
                Assert.Equal("0", lateCell.ProtectedObserved);
                Assert.Equal(authored, lateCell.ProtectedExpected);
                Assert.Equal(authored == "0", lateCell.Matched);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Make provider failure and cut lapse coincide inside Observe.
        //◇   Because:    A definite failed selector-count evaluation stays Unobservable at either side of the cut. Text
        //◇               failure is the control.
        [Fact]
        public void PageLifecycle_ConcludesACountUnobservable_WhenItsProviderDefinitelyFailed()
        {
            var counting = new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty);
            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);

            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Failed);
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                EffectFacts failed = world.Pages.Perform(world.SingleVerification(session, "#rows",
                    ImmutableArray.Create("0"), Budget, selection: counting), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, failed.Status);
                Assert.Equal(ObjectiveResultKind.Unobservable, failed.Conclusion);
                Assert.False(failed.BudgetExpired);
                Assert.True(failed.CompletionObserved);
                Assert.Single(failed.Polls);
                Assert.Single(failed.Details);
            }

            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                page.OnObserve = call =>
                {
                    world.Clock.Advance(Budget + TimeSpan.FromSeconds(1));
                    return ScriptedPage.Observation(ProviderOperationStatus.Failed);
                };
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                EffectFacts expired = world.Pages.Perform(world.SingleVerification(session, "#rows",
                    ImmutableArray.Create("0"), Budget, selection: counting), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, expired.Status);
                Assert.Equal(ObjectiveResultKind.Unobservable, expired.Conclusion);
                Assert.True(expired.BudgetExpired);
                Assert.True(expired.CompletionObserved);
                Assert.Single(expired.Polls);
            }

            foreach (bool advance in new[] { false, true })
            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                page.OnObserve = call =>
                {
                    if (advance) world.Clock.Advance(Budget + TimeSpan.FromSeconds(1));
                    return ScriptedPage.Observation(ProviderOperationStatus.Failed);
                };
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                EffectFacts literal = world.Pages.Perform(world.SingleVerification(session, "#status",
                    ImmutableArray.Create("ready"), Budget, selection: text), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, literal.Status);
                Assert.Equal(ObjectiveResultKind.Failed, literal.Conclusion);
                Assert.Equal(advance, literal.BudgetExpired);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Advance one authored interval in each count direction.
        //◇   Because:    Second poll requires actual elapsed cadence; a first-read-only or clock-only result cannot
        //◇               pass.
        [Fact]
        public void PageLifecycle_SettlesACountWaitOnTheLaterPoll_AfterWitnessingTheFirstNumberUnsatisfied()
        {
            var counting = new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty);
            TimeSpan interval = TimeSpan.FromMilliseconds(100);

            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed,
                call.Index == 1 ? "3" : "0");
            PerformRequest gone = CountWait(world, session, counting, ImmutableArray.Create("0"), false,
                interval, Budget);
            var run = new Background<EffectFacts>(() => world.Pages.Perform(gone, CancellationToken.None));
            world.Clock.AwaitArmed(interval, 1);
            world.Clock.Advance(interval);
            EffectFacts facts = run.Result();
            Assert.Equal(EffectStatus.Concluded, facts.Status);
            Assert.Equal(ObjectiveResultKind.Succeeded, facts.Conclusion);
            Assert.False(facts.BudgetExpired);
            Assert.Equal(2, facts.Polls.Length);
            Assert.False(facts.Polls[0].Satisfied);
            Assert.True(facts.Polls[1].Satisfied);
            Assert.Equal(2, world.Log.Count("page1.Observe:SelectorMatchCount"));
            ComparisonCell settled = Assert.Single(Assert.Single(facts.Details).Cells);
            Assert.Equal("0", settled.ProtectedObserved);
            Assert.Equal("0", settled.ProtectedExpected);
            Assert.True(settled.Matched);
            Assert.True(facts.CompletionObserved);
            Assert.False(facts.DeliveryObserved);

            var appearing = World();
            var second = new ScriptedPage(appearing.Log, "page1");
            appearing.Chrome.Prepare(second);
            SessionRef other = appearing.Established();
            second.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed,
                call.Index == 1 ? "0" : "2");
            PerformRequest appeared = CountWait(appearing, other, counting, ImmutableArray.Create("0"), true,
                interval, Budget);
            var appearRun = new Background<EffectFacts>(() =>
                appearing.Pages.Perform(appeared, CancellationToken.None));
            appearing.Clock.AwaitArmed(interval, 1);
            appearing.Clock.Advance(interval);
            EffectFacts appearFacts = appearRun.Result();
            Assert.Equal(ObjectiveResultKind.Succeeded, appearFacts.Conclusion);
            Assert.Equal(2, appearFacts.Polls.Length);
            Assert.False(appearFacts.Polls[0].Satisfied);
            Assert.True(appearFacts.Polls[1].Satisfied);
            ComparisonCell appearedCell = Assert.Single(Assert.Single(appearFacts.Details).Cells);
            Assert.Equal("2", appearedCell.ProtectedObserved);
            Assert.True(appearedCell.Matched);
        }

        //◆ Scope:
        //◆   Covers:     One completed numeric mismatch followed by expiry on the supplied cut.
        //◆   Excludes:   The authored WaitIntent interpretation of expiry.
        [Fact]
        public void PageLifecycle_ExpiresACountWaitOnAPersistentMismatch_KeepingItsObservedCount()
        {
            var counting = new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty);
            foreach (bool negated in new[] { false, true })
            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed,
                    negated ? "0" : "3");
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                TimeSpan bound = TimeSpan.FromSeconds(1);
                var run = new Background<EffectFacts>(() => world.Pages.Perform(CountWait(world, session,
                    counting, ImmutableArray.Create("0"), negated, bound, bound), CancellationToken.None));
                world.Clock.AwaitArmed(bound, 1);
                world.Clock.Advance(bound);
                EffectFacts facts = run.Result();
                Assert.Equal(EffectStatus.Concluded, facts.Status);
                Assert.Equal(ObjectiveResultKind.WaitExpired, facts.Conclusion);
                Assert.True(facts.BudgetExpired);
                Assert.False(Assert.Single(facts.Polls).Satisfied);
                Assert.True(facts.CompletionObserved);
                ComparisonCell mismatched = Assert.Single(Assert.Single(facts.Details).Cells);
                Assert.Equal(negated ? "0" : "3", mismatched.ProtectedObserved);
                Assert.Equal("0", mismatched.ProtectedExpected);
                Assert.False(mismatched.Matched);
                Assert.Equal(1, world.Log.Count("page1.Observe:SelectorMatchCount"));
            }
        }

        private static PerformRequest CountWait(PageLifecycleWorld world, SessionRef session,
            BrowserReadSelection counting, ImmutableArray<string> expected, bool negated, TimeSpan interval,
            TimeSpan bound)
        {
            return new PerformRequest(session, CommandIntent.WaitCondition, "#rows", null, expected, null,
                interval, world.Cut(bound), counting, false, MatchRule.OrdinalEquals, negated);
        }

        private static PerformRequest Counted(PageLifecycleWorld world, SessionRef session,
            BrowserReadSelection counting, CommandIntent intent, ImmutableArray<string> expected,
            MatchRule match, bool negated)
        {
            bool single = intent == CommandIntent.VerifyProperty || intent == CommandIntent.ObserveValue;
            return new PerformRequest(session, intent, "#rows", null, expected, null,
                single ? TimeSpan.Zero : TimeSpan.FromMilliseconds(50), world.Cut(Budget), counting, single,
                match, negated);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use real non-breaking and em-space probe sides on a frozen single observation.
        //◇   Because:    Rejecting them as XML blank would fail before observation.
        [Fact]
        public void PageLifecycle_SettlesATextProbeOnlyOnACompletedFalse_KeepingMissingAbsentAndUnknownDistinct()
        {
            foreach (BrowserReadKind kind in new[] { BrowserReadKind.TextProbeFull, BrowserReadKind.TextProbePartial })
            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                world.Chrome.Prepare(page);
                SessionRef session = world.Established();
                var probe = new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null,
                    " ", " ");

                page.OnObserve = call =>
                {
                    Assert.Equal(kind, call.ReadSelection.Kind);
                    Assert.Equal(" ", call.ReadSelection.ProbeValue);
                    Assert.Equal(" ", call.ReadSelection.ProbeText);
                    return ScriptedPage.Observation(ProviderOperationStatus.Completed, "true");
                };
                EffectFacts held = world.Pages.Perform(world.SingleVerification(session, "#cell",
                    ImmutableArray<string>.Empty, Budget, selection: probe), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, held.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, held.Conclusion);
                ComparisonCell passed = Assert.Single(Assert.Single(held.Details).Cells);
                Assert.Equal("true", passed.ProtectedExpected);
                Assert.Equal("true", passed.ProtectedObserved);
                Assert.True(passed.Matched);

                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "false");
                EffectFacts denied = world.Pages.Perform(world.SingleVerification(session, "#cell",
                    ImmutableArray<string>.Empty, Budget, selection: probe), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, denied.Status);
                Assert.Equal(ObjectiveResultKind.Failed, denied.Conclusion);
                Assert.False(denied.BudgetExpired);
                ComparisonCell refused = Assert.Single(Assert.Single(denied.Details).Cells);
                Assert.Equal("false", refused.ProtectedObserved);
                Assert.False(refused.Matched);

                page.OnObserve = call => ScriptedPage.NoCell("target-missing");
                EffectFacts missing = world.Pages.Perform(world.SingleVerification(session, "#cell",
                    ImmutableArray<string>.Empty, Budget, selection: probe), CancellationToken.None);
                Assert.Equal(ObjectiveResultKind.Failed, missing.Conclusion);
                Assert.Empty(Assert.Single(missing.Details).Cells);

                page.OnObserve = call => ScriptedPage.AbsentCell(kind.ToString());
                EffectFacts absent = world.Pages.Perform(world.SingleVerification(session, "#cell",
                    ImmutableArray<string>.Empty, Budget, selection: probe), CancellationToken.None);
                Assert.Equal(ObjectiveResultKind.Failed, absent.Conclusion);
                Assert.Null(Assert.Single(Assert.Single(absent.Details).Cells).ProtectedObserved);

                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Failed, "false");
                Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(world.SingleVerification(session,
                    "#cell", ImmutableArray<string>.Empty, Budget, selection: probe),
                    CancellationToken.None).Conclusion);

                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.CompletionUnknown, "false");
                EffectFacts unknown = world.Pages.Perform(world.SingleVerification(session, "#cell",
                    ImmutableArray<string>.Empty, Budget, selection: probe), CancellationToken.None);
                Assert.Equal(EffectStatus.CompletionUnknown, unknown.Status);
                Assert.Null(unknown.Conclusion);
            }
        }

        //◆ Invariant:    Advance the clock once so premature false settlement or a fresh cut per poll changes the
        //◆               result.
        [Fact]
        public void PageLifecycle_PollsATextProbeUnderOneOriginalCut_ThenPassesOnTheSatisfyingRead()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            PerformRequest request = Probing(world, session, BrowserReadKind.TextProbeFull, "Submit", "Submit",
                ImmutableArray<string>.Empty);
            page.OnObserve = call =>
            {
                Assert.Same(request.ReadSelection, call.ReadSelection);
                Assert.Equal(request.Cut, call.Cut);
                return ScriptedPage.Observation(ProviderOperationStatus.Completed,
                    call.Index == 1 ? "false" : "true");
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
                }
                catch (Exception primary) { failure = primary; }
                finally { failure = StopAndJoinVisibility(stop, run, failure); }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            }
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
            var foreign = new Mega.SharedPrimitives.Identifies_ExecutionSources.ExecutionBinding(new Mega.SharedPrimitives.Identifies_ExecutionSources.StorageRoot("root-1"), "exec-2", "activation-1");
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
            int provider = world.Log.IndexOf("CloseOwnPages");
            Assert.InRange(provider, 0, world.Log.IndexOf("page1.Unsubscribe") - 1);
            Assert.True(world.Log.IndexOf("page1.Unsubscribe") < world.Log.IndexOf("page1.Close"));
            Assert.Same(world.Scope, Assert.Single(world.Processes.RetiresOn(Thread.CurrentThread.ManagedThreadId)).Scope);
            Assert.Equal(BrowserRetireStatus.Retired, world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None).Status);
            Assert.Equal(1, world.Log.Count("page1.Close"));
            EffectFacts after = world.Pages.Perform(world.Action(session, CommandIntent.EnterText, "#user", "alice", "type-1", Budget), CancellationToken.None);
            Assert.Equal(BrowserRefusal.SessionClosed, after.Refusal);
        }

        [Fact]
        public void PageLifecycle_RetireStaysOwed_WhenBrowserLaunchContainmentIsPartial()
        {
            var world = World();
            world.Chrome.Containment = BrowserLaunchContainment.Partial;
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Advance time between request construction and execution.
        //◇   Because:    A substituted cut cannot match the original one.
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
            var foreign = new Mega.SharedPrimitives.Identifies_ExecutionSources.ExecutionBinding(new Mega.SharedPrimitives.Identifies_ExecutionSources.StorageRoot("root-1"), "exec-2", "activation-1");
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
            RecordedEffectIssue issued = world.Record.Requests()[1];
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

        //◆ Invariant:    Change only the expected origin context; the real protocol still reaches issuance.
        [Fact]
        public void PageLifecycle_PerformsNothingWhenAdmittedExecutionBindingDiffers()
        {
            foreach (ExecutionBinding expected in new[]
            {
                new ExecutionBinding(new StorageRoot("other-root"), "exec-1", "activation-1"),
                new ExecutionBinding(new StorageRoot("root-1"), "other-execution", "activation-1"),
                new ExecutionBinding(new StorageRoot("root-1"), "exec-1", "other-activation"),
            })
            {
                var world = World();
                world.Record.Admit(SessionLine(expected, CommandIntent.EstablishSession, "", "https://start.example/login"));
                SessionAnswer answer = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
                Assert.Equal(SessionStatus.NotStarted, answer.Status);
                Assert.Equal(IssueStatus.Refused, answer.IssueAnswer);
                Assert.Single(world.Record.Requests());
                Assert.Empty(world.Log.Calls());
            }
        }
        private static OperationBinding SessionLine(ExecutionBinding binding, CommandIntent intent, string sessionId, string authoredTarget)
        {
            return new OperationBinding(binding, intent, sessionId, authoredTarget, ValueDigest.Of(ImmutableArray<string>.Empty));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Author a nonempty value the provider never consumes.
        //◇   Because:    A digest of raw authored text differs from the consumed empty sequence.
        [Fact]
        public void PageLifecycle_BindsTheEmptyConsumedPayload_ForBothSessionLines_WhateverValueTheLineAuthored()
        {
            var world = World();
            string unconsumed = ValueDigest.Of(ImmutableArray.Create("remember-me"));
            world.Record.Admit(SessionLine(world.Binding, CommandIntent.EstablishSession, "", "https://start.example/login"));
            world.Record.Admit(SessionLine(world.Binding, CommandIntent.EndSession, "session-1", "#sign-out"));
            SessionAnswer established = world.Pages.EstablishSession(world.Establish(Budget), CancellationToken.None);
            Assert.Equal(SessionStatus.Established, established.Status);
            SessionEndAnswer ended = world.Pages.EndSession(new EndSessionRequest(established.Session, "#sign-out", world.Attempt("end-1"), world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionEndStatus.Ended, ended.Status);
            RecordedEffectIssue[] issued = world.Record.Requests();
            Assert.Equal(2, issued.Length);
            foreach (RecordedEffectIssue each in issued)
            {
                Assert.Equal(ValueDigest.Of(ImmutableArray<string>.Empty), each.Actual.ProtectedInputDigest);
                Assert.NotEqual(unconsumed, each.Actual.ProtectedInputDigest);
            }
        }

        [Fact]
        public void PageLifecycle_PreservesTheExactOriginalTargets_OfBothSessionLines()
        {
            var world = World();
            const string start = " HTTPS://Start.Example/Login?Next=%2F#Top ";
            const string target = "  #Sign-Out  ";
            world.Record.Admit(SessionLine(world.Binding, CommandIntent.EstablishSession, "", start));
            world.Record.Admit(SessionLine(world.Binding, CommandIntent.EndSession, "session-1", target));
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
            RecordedEffectIssue[] issued = world.Record.Requests();
            Assert.Equal(start, issued[0].Actual.AuthoredTarget);
            Assert.Equal(target, issued[1].Actual.AuthoredTarget);
            Assert.Equal("session-1", issued[1].Actual.SessionId);
        }

        [Fact]
        public void PageLifecycle_PerformsNothing_WhenTheConsumedStartLocationOrSessionChanged()
        {
            var world = World();
            world.Record.Admit(SessionLine(world.Binding, CommandIntent.EstablishSession, "", "https://start.example/login"));
            SessionAnswer moved = world.Pages.EstablishSession(EstablishAt(world, "https://start.example/elsewhere"), CancellationToken.None);
            Assert.Equal(SessionStatus.NotStarted, moved.Status);
            Assert.Equal(IssueStatus.Refused, moved.IssueAnswer);
            Assert.Empty(world.Log.Calls());
            SessionRef session = world.Established();
            world.Record.Admit(SessionLine(world.Binding, CommandIntent.EndSession, "session-9", "#sign-out"));
            SessionEndAnswer other = world.Pages.EndSession(new EndSessionRequest(session, "#sign-out", world.Attempt("end-1"), world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionEndStatus.NotStarted, other.Status);
            Assert.Equal(IssueStatus.Refused, other.IssueAnswer);
            Assert.Equal(0, world.Log.Count("page1.Unsubscribe"));
            Assert.Equal(0, world.Log.Count("page1.Close"));
        }

        [Fact]
        public void PageLifecycle_PerformsNothing_WhenTheEndSessionAuthoredTargetChanged()
        {
            var world = World();
            SessionRef session = world.Established();
            world.Record.Admit(SessionLine(world.Binding, CommandIntent.EndSession, "session-1", "#sign-out"));
            SessionEndAnswer changed = world.Pages.EndSession(new EndSessionRequest(session, "#log-out", world.Attempt("end-1"), world.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionEndStatus.NotStarted, changed.Status);
            Assert.Equal(IssueStatus.Refused, changed.IssueAnswer);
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Spend the caller's cut joining the provider's pending page close.
        //◇   Because:    Its owned-process request must still use that original exhausted cut and then progress later.
        [Fact]
        public void PageLifecycle_StillRequestsProcessRetirement_WhenTheProvidersPageCloseSpendsTheCallerCut()
        {
            var world = World();
            int caller = Thread.CurrentThread.ManagedThreadId;
            var page = new ScriptedPage(world.Log, "page1");
            page.OnClose = call =>
            {
                if (Thread.CurrentThread.ManagedThreadId == caller)
                    world.Clock.Advance(call.Cut.Remaining(world.Clock.GetElapsedTime(call.Cut.EntryTimestamp)));
                return new ProviderCloseOutcome(ProviderStatus.Expired, 1);
            };
            world.Chrome.Prepare(page);
            world.Established();
            world.Pages.RetireBrowser(world.Retire(TimeSpan.FromSeconds(5)), CancellationToken.None);
            Assert.False(Assert.Single(world.Processes.LiveOn(Thread.CurrentThread.ManagedThreadId)));
            int provider = world.Log.IndexOf("CloseOwnPages");
            Assert.InRange(provider, 0, world.Log.IndexOf("page1.Close") - 1);
            page.OnClose = call => new ProviderCloseOutcome(ProviderStatus.Done, 0);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Require actual join on one unchanged continuation cut.
            //◇   Because:    A pass already in flight may meet this request's ticket with the earlier page answer.
            //◇               Owed is not completion; a later pass must join without renewing the caller's cut.
            RetireBrowserRequest continued = world.Retire(Budget);
            Assert.True(SpinWait.SpinUntil(() => world.Pages.RetireBrowser(continued, CancellationToken.None).Status
                == BrowserRetireStatus.Retired, ArmedTimerClock.Watchdog), "retirement did not join after the held page close ended");
        }

        //◆ Invariant:    The request pass grants no independent B1 budget, and the owned-process stop is requested no
        //◆               later than this caller's own cut end, exactly once, with that same cut. A genuinely stuck own
        //◆               close may consume that whole cut, which moves observation of termination to a later pass
        //◆               rather than skipping, delaying or re-budgeting the stop.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Spend the whole caller cut inside the provider's joined stage, then release it.
        //◇   Because:    That stage is the one call this caller makes before the stop, so it is the only place a stuck
        //◇               own close can consume the cut; the released later pass shows the retirement still settles.
        [Fact]
        public void PageLifecycle_StillRequestsOwnedProcessRetirement_WhenTheJoinedStageExhaustsTheCallerCut()
        {
            var world = World();
            int caller = Thread.CurrentThread.ManagedThreadId;
            bool stuck = true;
            world.Chrome.OnJoinOwnPagesThenDetach = (cut, token) =>
            {
                if (!stuck || Thread.CurrentThread.ManagedThreadId != caller) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
                world.Clock.Advance(cut.Remaining(world.Clock.GetElapsedTime(cut.EntryTimestamp)));
                return new ProviderCloseOutcome(ProviderStatus.Expired, 1);
            };
            world.Established();
            BrowserRetireAnswer spent = world.Pages.RetireBrowser(world.Retire(TimeSpan.FromSeconds(5)), CancellationToken.None);
            Assert.False(Assert.Single(world.Processes.LiveOn(caller)), "the stuck own close left the stop with budget it never had");
            Assert.Equal(1, world.Chrome.JoinsOn(caller).Length);
            Assert.Equal(0, world.Chrome.RetiresOn(caller));
            Assert.NotEqual(BrowserRetireStatus.Retired, spent.Status);
            stuck = false;
            Assert.Equal(BrowserRetireStatus.Retired, world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None).Status);
        }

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
            int provider = world.Log.IndexOf("CloseOwnPages");
            Assert.InRange(provider, 0, world.Log.IndexOf("page2.Close") - 1);
        }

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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the same execution and session id with different occurrences, then close in reverse order
        //◇               and repeat.
        //◇   Because:    Exact references distinguish rows that a partial identity or positional lookup would collapse.
        [Fact]
        public void BoundaryLosses_SelectsTheMatchingRow_AmongTwoSessionsSharingAnExecutionAndSessionId()
        {
            var losses = new BoundaryLosses();
            var sessionA = new SessionRef("exec-shared", "session-shared", 1);
            var sessionB = new SessionRef("exec-shared", "session-shared", 2);
            Assert.False(ExactIdentity.SameSession(sessionA, sessionB));
            var beganA = new ObservationTime(ScriptedHostObservation.Domain, false, 0, 10, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            var beganB = new ObservationTime(ScriptedHostObservation.Domain, false, 0, 20, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            var repeatBeganA = new ObservationTime(ScriptedHostObservation.Domain, false, 0, 15, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            losses.BeginSessionClosure(sessionA, beganA);
            losses.BeginSessionClosure(sessionB, beganB);
            losses.BeginSessionClosure(sessionA, repeatBeganA);
            var receivedB = new ObservationTime(ScriptedHostObservation.Domain, false, 0, 30, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            var receivedA = new ObservationTime(ScriptedHostObservation.Domain, false, 0, 40, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            long sequenceB = losses.RecordPageClosed(sessionB, receivedB);
            long sequenceA = losses.RecordPageClosed(sessionA, receivedA);
            var repeatReceivedB = new ObservationTime(ScriptedHostObservation.Domain, false, 0, 999, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            long repeatB = losses.RecordPageClosed(sessionB, repeatReceivedB);
            Assert.NotEqual(sequenceA, sequenceB);
            Assert.Equal(sequenceB, repeatB);
            Assert.Equal(sequenceA, losses.PageClosedSequence(sessionA));
            Assert.Equal(sequenceB, losses.PageClosedSequence(sessionB));
            BrowserBoundaryReading reading = losses.Read(0);
            Assert.Equal(2, reading.Losses.Length);
            BrowserLoss firstLoss = reading.Losses[0];
            BrowserLoss secondLoss = reading.Losses[1];
            Assert.Equal(sequenceB, firstLoss.Sequence);
            Assert.Same(sessionB, firstLoss.Session);
            Assert.Equal(ClosureScope.Session, firstLoss.ClosureScope);
            Assert.Same(sessionB, firstLoss.ClosureTarget);
            Assert.Same(beganB, firstLoss.ClosureBegan);
            Assert.Equal(sequenceA, secondLoss.Sequence);
            Assert.Same(sessionA, secondLoss.Session);
            Assert.Equal(ClosureScope.Session, secondLoss.ClosureScope);
            Assert.Same(sessionA, secondLoss.ClosureTarget);
            Assert.Same(beganA, secondLoss.ClosureBegan);
        }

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
            Assert.Equal(IssueStatus.FreshIssued, answer.IssueAnswer);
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
