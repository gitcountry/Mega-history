//◆ Tests real PageLifecycle and OutstandingOperations with scripted neighbour ports, plus one focused
//◆  direct case on PageLifecycle's own owned BoundaryLosses.
//◆ Best-known arts: test scope isolation; causal regression controls.
//◇ Minimal sufficiency: Unit evidence does not claim Box, Pair or real-browser behavior.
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
            //◇ The arrangement's normal teardown still retires the actually returned page and operation
            //◇ activity.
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
            //◇ the establishment had its own final snapshot.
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

        //◆ The public reading's own guards and order, independent of any command. A foreign or invalid
        //◆  binding, an expired cut and a withdrawn token each refuse with the cursor unmoved and the events
        //◆  unestablished (default), not empty: an empty list would read as "nothing happened", which a refusal
        //◆  never establishes. A healthy read passes the caller's cursor straight to the provider's own retention
        //◆  and returns its standing untouched, so this box invents no collection claim of its own.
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
            //◆ an unobtained clock reading stays absent rather than becoming an invented time.
            Assert.Null(read.Events[1].Observed);
            Assert.Equal(5, read.LastSequence);
            //◆ the drop accounting and the acting-callback tail are disclosed, not summarised away.
            Assert.Equal(9, read.Received);
            Assert.Equal(3, read.Dropped);
            Assert.Equal(48, read.DroppedBytes);
            Assert.False(read.CountsExact);
            Assert.Equal(1, read.CallbacksActing);
            //◆ the caller's cursor reached the provider unchanged.
            Assert.Equal(3, Assert.Single(world.Chrome.SessionDiagnosticsCursors));

            //◆ every refusal: cursor unmoved, events unestablished, no coverage asserted.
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
            //◆ no refusal reached the provider's retention at all.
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

        //◆ A pure read's outcome comes from the observation's own shape: exactly one detail with exactly one
        //◆ cell, that cell Observed with any text -- the empty string included -- or, for an attribute read only,
        //◆ positively Absent. Every other settled shape is this read's own Failed, and an unsettled provider
        //◆ answer stays CompletionUnknown.
        //◇ Each case differs from its neighbour in one scripted fact, so a qualification that collapsed empty into
        //◇ absent, read a missing target as an absence, or accepted a cell count it never asked for would show
        //◇ here. The target-missing case is the one the provider itself reports as Completed, which is why
        //◇ "status Completed" alone cannot be the rule.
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
            //◆ No expectation was authored, so no matcher and no match claim is attached to a getter's cell.
            Assert.Null(observed.ProtectedExpected);
            Assert.Null(observed.Matcher);
            Assert.False(observed.Matched);

            page.OnObserve = call => ScriptedPage.AbsentCell("data-testid");
            EffectFacts absent = world.Pages.Perform(world.Getter(session, "#cell", attribute, Budget),
                CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, absent.Conclusion);
            Assert.Null(Assert.Single(Assert.Single(absent.Details).Cells).ProtectedObserved);

            //◆ The same Absent cell under a kind that has no such answer qualifies nothing: only an attribute can
            //◆ be positively not set.
            EffectFacts absentText = world.Pages.Perform(world.Getter(session, "#cell", text, Budget),
                CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Failed, absentText.Conclusion);

            //◆ A target that is not there is settled, and settled Failed: no cell was observed, so no value and no
            //◆ absence of one was established, and the uncertainty of an unreadable page is not borrowed for it.
            page.OnObserve = call => ScriptedPage.NoCell("target-missing");
            EffectFacts missing = world.Pages.Perform(world.Getter(session, "#cell", attribute, Budget),
                CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, missing.Status);
            Assert.Equal(ObjectiveResultKind.Failed, missing.Conclusion);
            Assert.False(missing.BudgetExpired);
            Assert.Empty(Assert.Single(missing.Details).Cells);

            //◆ Two cells is a shape this read never asked for, so it is refused rather than read as the first.
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "a", "b");
            Assert.Equal(ObjectiveResultKind.Failed,
                world.Pages.Perform(world.Getter(session, "#cell", attribute, Budget),
                    CancellationToken.None).Conclusion);

            //◆ A provider refusal -- an ambiguous target or an unsupported control -- stays its own Failed.
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Failed, "x");
            Assert.Equal(ObjectiveResultKind.Failed,
                world.Pages.Perform(world.Getter(session, "#cell", attribute, Budget),
                    CancellationToken.None).Conclusion);

            //◆ An unreadable page established nothing at all, so the read is unknown, never a false absence.
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.CompletionUnknown, "x");
            EffectFacts unknown = world.Pages.Perform(world.Getter(session, "#cell", attribute, Budget),
                CancellationToken.None);
            Assert.Equal(EffectStatus.CompletionUnknown, unknown.Status);
            Assert.Null(unknown.Conclusion);
        }

        //◆ A pure read observes once and decides on that observation: one provider call, one poll entry, and no
        //◆ second read whatever it found. Its budget stays the whole supplied cut, so a first read slower than any
        //◆ poll interval is still answered from itself rather than cut short.
        //◇ The repoll mutant and a hardcoded short fallback both show here: an unknown answer is the one a
        //◇ polling read would retry, and the scripted call advances the clock past 100 ms before answering.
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

        //◆ A comparing verification frozen single by the ambient verification point fails on its first false
        //◆ observation, under the same finite cut and with no second read, so a value that would have become true
        //◆ later is never observed. Without the mode that same script passes on its second read.
        //◇ This is the one difference the mode makes, and it is exactly the scripted later-true value: a mode that
        //◇ did not reach the read, or that shortened the cut instead of ending the loop, would show here.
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

            //◆ A first observation that already matches is that same single read's success.
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "ready");
            EffectFacts passed = world.Pages.Perform(world.SingleVerification(session, "#status",
                ImmutableArray.Create("ready"), TimeSpan.FromSeconds(5)), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, passed.Conclusion);
            Assert.Single(passed.Polls);
        }

        //◆ A negated verification asserts that a value was read and does not satisfy the comparison, so nothing
        //◆ that was never read passes it: a missing target, an attribute the element does not set and an
        //◆ unreadable page each stay the answer they are. A missing target under the negative is this operation's
        //◆ own settled Failed, not a pass and not an uncertainty.
        //◇ The caller-side negation mutant lives here: it would turn the first two of these into passes, because
        //◇ neither carries a matched cell. The same scripted answers under the positive polarity show the
        //◇ difference is the polarity's placement and not the provider's answer.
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

            //◆ A read value that does not contain the expected text is the one case the negative passes.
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

            //◆ Under the positive polarity the same three answers are the same negatives, so the polarity decides
            //◆ only what a READ value must be, never whether an unread one counts.
            foreach (ProviderObservation answer in new[] { ScriptedPage.NoCell("target-missing"),
                ScriptedPage.AbsentCell("value") })
            {
                page.OnObserve = call => answer;
                Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(world.SingleVerification(session,
                    "#combo", expected, Budget, MatchRule.Contains, false, attribute),
                    CancellationToken.None).Conclusion);
            }
        }

        //◆ A verification frozen single decides on its first observation under every rule: a first mismatch is a
        //◆ settled Failed inside the whole remaining budget, with one provider call and one poll entry, so a value
        //◆ that would have matched later is never read.
        //◇ Each rule gets its own world and page because ScriptedPage's call index counts that PAGE's whole life,
        //◇ not one operation: sharing a page would leave only the very first operation looking like a first
        //◇ observation, and every later rule would arm its matching answer immediately. With a fresh page per
        //◇ rule, each rule's own first observation really is the mismatch and its second really would have
        //◇ matched, so a repoll or a lapse-then-retry is what this case kills.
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
                //◆ Exactly one provider read for that settled failure: the matching answer was already armed for
                //◆ a second one, so a repoll would have found it.
                Assert.Equal(1, world.Log.Count("page1.Observe:TextContent"));

                //◆ The healthy follow-up on the same page: the value this rule would have matched does pass, on
                //◆ its own single observation.
                EffectFacts passed = world.Pages.Perform(world.SingleVerification(session, "#status",
                    ImmutableArray.Create(expectations[at]), TimeSpan.FromSeconds(5), rules[at]),
                    CancellationToken.None);
                Assert.Equal(ObjectiveResultKind.Succeeded, passed.Conclusion);
                Assert.Single(passed.Polls);
                Assert.Equal(2, world.Log.Count("page1.Observe:TextContent"));
            }
        }

        //◆ A rule code this box's one comparison does not declare is refused at the request boundary on every
        //◆ intent, before any provider use, so no operation ever runs under a comparison that does not exist and
        //◆ no undeclared code is read as a declared one.
        //◇ A typed request can carry such a code even though the authored row vocabulary and the wire each bound
        //◇ it, so this is a reachable contract gap rather than a proven external one. Its own expected values are
        //◇ written out here and the comparison is never used as its own oracle.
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
                //◆ Refused on an ordinary polling verification and on a pure read too, not only on this one.
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                    CommandIntent.VerifyProperty, "#greeting", null, expected, null,
                    TimeSpan.FromMilliseconds(50), world.Cut(Budget),
                    new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                        ImmutableArray<string>.Empty), false, undeclared), CancellationToken.None).Status);
            }
            Assert.Equal(0, world.Log.Count("page1.Observe:TextContent"));

            //◆ A declared rule on the same page still performs and still passes, so the refusal is the code's
            //◆ own and not this arrangement failing to work at all.
            EffectFacts healthy = world.Pages.Perform(world.SingleVerification(session, "#greeting", expected,
                Budget, MatchRule.OrdinalEquals), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, healthy.Conclusion);
            Assert.Equal(1, world.Log.Count("page1.Observe:TextContent"));
        }

        //◆ The read's own fields are checked before anything is dispatched: a pure read carries no expected value,
        //◆ only an attribute read carries an attribute name, and every other kind refuses one. A refused request
        //◆ reaches no provider at all.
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
            //◆ A read that observes once carries no poll interval, and a polling read requires one: neither is
            //◆ admitted with the other's shape.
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

        //◆ A text probe's own fields are checked the same way and before any dispatch: both sides are required
        //◆ for the two probe kinds and refused for every other, a side with nothing the predicate can ask for is
        //◆ refused rather than polled to a settled negative, the probe carries no authored expected value, and no
        //◆ comparison rule or polarity attaches to it. Each refusal reaches no provider at all.
        //◇ The blank set is XML whitespace, which is what normalize-space collapses; U+00A0 and U+2003 are
        //◇ separately admitted in the same case, so a member using Char.IsWhiteSpace would fail here rather than
        //◇ silently refuse a real one-character probe.
        [Fact]
        public void PageLifecycle_RefusesAHalfBlankOrComparedTextProbe_AndAdmitsANonBreakingSpaceAsRealText()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();

            foreach (BrowserReadKind kind in new[] { BrowserReadKind.TextProbeFull, BrowserReadKind.TextProbePartial })
            {
                //◆ Required there: neither side may be absent, empty or XML whitespace alone.
                foreach (string[] sides in new[]
                {
                    new[] { (string)null, "t" }, new[] { "v", (string)null }, new[] { null, (string)null },
                    new[] { "", "t" }, new[] { "v", "" }, new[] { " ", "t" }, new[] { "v", "\t" },
                    new[] { "v", "\r\n" }, new[] { "  \t ", "t" }
                })
                    Assert.Equal(EffectStatus.Refused, world.Pages.Perform(Probing(world, session, kind,
                        sides[0], sides[1], ImmutableArray<string>.Empty), CancellationToken.None).Status);

                //◆ An authored expected value is refused rather than ignored: the fixed true is this box's own.
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(Probing(world, session, kind, "v", "t",
                    ImmutableArray.Create("true")), CancellationToken.None).Status);

                //◆ No rule and no polarity attach to a probe.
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

                //◆ And a probe is a property verification alone: no pure read and no wait admits one.
                foreach (CommandIntent intent in new[] { CommandIntent.ObserveValue, CommandIntent.WaitCondition,
                    CommandIntent.VerifyCollection })
                    Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                        intent, "#cell", null, ImmutableArray<string>.Empty, null,
                        TimeSpan.FromMilliseconds(50), world.Cut(Budget),
                        new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null, "v", "t")),
                        CancellationToken.None).Status);
            }

            //◆ Refused elsewhere: a probe side on any other kind is never carried as an unread field.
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

            //◆ Nothing above reached the provider.
            Assert.Equal(0, world.Log.Count("page1.Observe:TextProbeFull"));
            Assert.Equal(0, world.Log.Count("page1.Observe:TextProbePartial"));
        }

        //◆ One polling text-probe request of the kind the authored probe shape produces.
        private static PerformRequest Probing(PageLifecycleWorld world, SessionRef session, BrowserReadKind kind,
            string probeValue, string probeText, ImmutableArray<string> expected)
        {
            return new PerformRequest(session, CommandIntent.VerifyProperty, "#cell", null, expected, null,
                TimeSpan.FromMilliseconds(50), world.Cut(Budget),
                new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null, probeValue,
                    probeText));
        }

        //◆ A replacement is an acting line at this boundary, so it takes the same shape every act does: it needs
        //◆ its own effect attempt, it carries no read selection, and it reaches the provider as its own intent.
        //◆ EnterText is unchanged beside it, so the two are different acts over identical authored input.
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

            //◆ An acting line with no attempt of its own is refused with nothing dispatched.
            Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                CommandIntent.ReplaceText, "#field", "Ada", ImmutableArray<string>.Empty, null,
                TimeSpan.FromMilliseconds(100), world.Cut(Budget), BrowserReadSelection.None),
                CancellationToken.None).Status);
            //◆ And a replacement selects nothing to read: a supplied selection is refused, not ignored.
            Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                CommandIntent.ReplaceText, "#field", "Ada", ImmutableArray<string>.Empty,
                world.Attempt("replace-2"), TimeSpan.FromMilliseconds(100), world.Cut(Budget),
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty)),
                CancellationToken.None).Status);
            Assert.Equal(1, world.Log.Count("page1.Execute:ReplaceText"));
        }

        //◆ A flagged expected value is decided by the real engine against the value that was actually read, and
        //◆ an unflagged one is still the literal it always was. The engine is never asked about a literal, so a
        //◆ literal-only verification makes zero engine calls, and an invalid pattern is this request's own
        //◆ refusal taken BEFORE any page is used rather than a mismatch discovered after one.
        //◇ The real local mechanism runs here, not a substitute: a pattern that cannot compile, one that matches
        //◇ and one that does not are the engine's own answers. The scripted page counts what the browser was
        //◇ asked, which is how "no engine call for a literal" and "no provider call for an invalid pattern" are
        //◇ told apart from each other.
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

            //◆ A pattern that holds of the read value passes, and the recorded cell says a pattern decided it.
            EffectFacts held = world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create("^Order [0-9]+$"), false), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, held.Conclusion);
            ComparisonCell cell = Assert.Single(Assert.Single(held.Details).Cells);
            Assert.Equal("Order 10423", cell.ProtectedObserved);
            Assert.Equal("^Order [0-9]+$", cell.ProtectedExpected);
            Assert.Equal(ObservedComparison.PatternMatcher, cell.Matcher);
            Assert.True(cell.Matched);

            //◆ One that does not hold is a settled mismatch, and the negated polarity of the same pattern passes.
            Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create("^Invoice"), false), CancellationToken.None).Conclusion);
            EffectFacts denied = world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create("^Invoice"), true), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, denied.Conclusion);
            Assert.Equal(ObservedComparison.NotPatternMatcher,
                Assert.Single(Assert.Single(denied.Details).Cells).Matcher);

            //◆ The same spelling as a LITERAL does not hold of that value, so the flag is what decided it.
            Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(world.SingleVerification(session,
                "#status", ImmutableArray.Create("^Order [0-9]+$"), Budget, selection: text),
                CancellationToken.None).Conclusion);
            int dispatched = world.Log.Count("page1.Observe:TextContent");

            //◆ An invalid pattern is refused with NO provider call at all: the engine was asked whether it
            //◆ compiles before the page was taken into use.
            foreach (string invalid in new[] { "(", "[a-", "a{2,1}", "(?<", "\\" })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(Patterned(world, session, text,
                    ImmutableArray.Create(invalid), false), CancellationToken.None).Status);
            Assert.Equal(dispatched, world.Log.Count("page1.Observe:TextContent"));

            //◆ And a wrong vector shape is refused rather than read as all-literal: a length that disagrees with
            //◆ the expected values, and a present vector marking nothing.
            foreach (ImmutableArray<bool> shape in new[]
            {
                ImmutableArray.Create(true, false), ImmutableArray<bool>.Empty, ImmutableArray.Create(false)
            })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                    CommandIntent.VerifyProperty, "#status", null, ImmutableArray.Create("^Order"), null,
                    TimeSpan.Zero, world.Cut(Budget), text, true, MatchRule.OrdinalEquals, false, shape),
                    CancellationToken.None).Status);
            //◆ A flagged value that is empty names no pattern and is refused before the engine.
            Assert.Equal(EffectStatus.Refused, world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create(""), false), CancellationToken.None).Status);
            Assert.Equal(dispatched, world.Log.Count("page1.Observe:TextContent"));

            //◆ A pattern reaches text, a control value and a named attribute, and nothing that is not text: a
            //◆ count, either fixed boolean probe and a visibility answer each refuse one.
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

            //◆ A searching literal rule cannot carry a pattern on a scalar verification: the pattern already
            //◆ occupies the match slot.
            foreach (MatchRule rule in new[] { MatchRule.Contains, MatchRule.StartsWith,
                MatchRule.EqualsAsciiIgnoreCase })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                    CommandIntent.VerifyProperty, "#status", null, ImmutableArray.Create("^Order"), null,
                    TimeSpan.Zero, world.Cut(Budget), text, true, rule, false,
                    ImmutableArray.Create(true)), CancellationToken.None).Status);
        }

        //◆ An unread value is never handed to the engine, and an engine answer that never settled is not a
        //◆ mismatch: a missing target, an unreadable page and an absent cell each keep their own answer under
        //◆ BOTH polarities, so a negated pattern can never pass on a page nothing was read from.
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

            //◆ `.*` holds of every string, so each leg above would have passed had an unread value been handed
            //◆ to the engine or read as the empty one -- and under negation it would have passed as a false.
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "anything");
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create(".*"), false), CancellationToken.None).Conclusion);
        }

        //◆ A pattern that cannot be decided inside the operation's own budget is undecided, not a mismatch, and
        //◆ it cannot be turned into a negated pass. The operation still concludes, and the page is healthy after
        //◆ it: the next ordinary verification runs and passes.
        //◇ The pattern is a real catastrophic backtracker against a real non-matching value, so the engine's own
        //◇ ceiling is what ends it. No sleep and no clock ordinal is used, and the assertion is on the OUTCOME
        //◇ class rather than on a wall-clock number, because the exact elapsed time is not this case's claim.
        [Fact]
        public void PageLifecycle_LeavesASlowPatternUndecided_WithoutAFalsePositiveAndWithAHealthyFollowUp()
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
                EffectFacts slow = world.Pages.Perform(Patterned(world, session, text,
                    ImmutableArray.Create(Catastrophic), negated), CancellationToken.None);
                //◆ Whatever the engine did with its ceiling, the one thing that must never happen is a pass:
                //◆ not under the positive polarity, where nothing matched, and not under the negated one,
                //◆ where an unestablished reading is not a proven mismatch.
                Assert.NotEqual(ObjectiveResultKind.Succeeded, slow.Conclusion);
            }

            //◆ Healthy afterwards: the same page answers an ordinary literal verification.
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "ready");
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(world.SingleVerification(session,
                "#status", ImmutableArray.Create("ready"), Budget, selection: text),
                CancellationToken.None).Conclusion);
        }

        //◆ The literal laws a single observation must not weaken are checked here too: a literal mismatch on
        //◆ one observation is still a settled Failed, and a flagged position whose cell read NO text is still
        //◆ the unread cell it always was, which a single observation still settles.
        //◇ The real engine's own ceiling ends the evaluation while the operation cut is still wide open, so the
        //◇ unestablished answer is the engine's cap rather than the operation's expiry -- which is exactly the
        //◇ state in which a settled negative would have been wrong. The pattern is a real catastrophic
        //◇ backtracker against a real non-matching value; no sleep and no clock ordinal is used.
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
                //◆ Unestablished, not a settled negative: no conclusion at all, and the budget did not expire.
                Assert.Equal(EffectStatus.CompletionUnknown, undecided.Status);
                Assert.Null(undecided.Conclusion);
                Assert.False(undecided.BudgetExpired);
                //◆ The provider's own part of the read did complete, which is what makes the old rule's
                //◆ settled-negative tempting and wrong.
                Assert.True(undecided.CompletionObserved);
                Assert.False(Assert.Single(Assert.Single(undecided.Details).Cells).Matched);
            }

            //◆ The literal law is untouched: one observation of a real mismatch is still a settled Failed.
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "loading");
            EffectFacts literal = world.Pages.Perform(world.SingleVerification(session, "#status",
                ImmutableArray.Create("ready"), Budget, selection: text), CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, literal.Status);
            Assert.Equal(ObjectiveResultKind.Failed, literal.Conclusion);

            //◆ And a flagged position whose cell read no text was never asked, so it keeps the unread cell's own
            //◆ law: one observation of it is still settled, under both polarities.
            page.OnObserve = call => ScriptedPage.AbsentCell("text");
            foreach (bool negated in new[] { false, true })
            {
                EffectFacts unread = world.Pages.Perform(Patterned(world, session, text,
                    ImmutableArray.Create("^ready$"), negated), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, unread.Status);
                Assert.Equal(ObjectiveResultKind.Failed, unread.Conclusion);
            }

            //◆ Healthy afterwards: the same page answers an ordinary literal verification and a decided pattern.
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "ready");
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(world.SingleVerification(session,
                "#status", ImmutableArray.Create("ready"), Budget, selection: text),
                CancellationToken.None).Conclusion);
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create("^rea.y$"), false), CancellationToken.None).Conclusion);
        }

        //◆ A WAIT is not exempt from an undecided pattern at expiry either: WaitExpired is not neutral on its
        //◆ own, and under every WaitIntent but Neutral the authored line's own policy reduces it to a definite
        //◆ failure -- so an engine that answered nothing would arrive there as a proven negative.
        //◆ The literal expiry law beside it is untouched, which is the behaviour real runs depend on: a literal
        //◆ verification that expired is Failed whether its value mismatched OR would have matched, and a
        //◆ literal wait that expired is still WaitExpired. Every leg still states the expired budget itself,
        //◆ because the caller's own execution-deadline rule reads that fact.
        //◇ The clock is advanced INSIDE the observe call, so the budget ends after the page was read and before
        //◇ the comparison -- the one ordering in which the old rule turned an unestablished reading into a
        //◇ settled failure. The pattern used here genuinely MATCHES the observed value, so neither a mismatch
        //◇ nor a bad pattern can account for the outcome: only the fact that it was never asked.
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
                //◆ The expired budget is still stated: it is a fact about the budget, not about the objective.
                Assert.True(expired.BudgetExpired);
                //◆ The page WAS read, and the one cell matched under neither polarity.
                Assert.True(expired.CompletionObserved);
                Assert.False(Assert.Single(Assert.Single(expired.Details).Cells).Matched);
            }

            //◆ A literal verification expiring the same way is Failed, exactly as it always was -- both when its
            //◆ value mismatched and when it would have matched, because the cut is read elapsed-first.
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

            //◆ A WAIT whose pattern was never asked concludes nothing either. Its own flags make it a typed
            //◆ regex wait, which this box's accepted layout admits on TextContent, and WaitExpired there is not
            //◆ a neutral statement: the authored line reduces it to a definite failure under every WaitIntent
            //◆ but Neutral, so an engine that answered nothing must not reach that reduction.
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

            //◆ The same wait with no flags at all is a LITERAL wait, and it keeps WaitExpired exactly as it
            //◆ always had. One variable differs between this leg and the one above -- whether the row's value is
            //◆ read as a pattern -- so the change above cannot be reaching ordinary waits.
            EffectFacts literalWait = world.Pages.Perform(PatternWait(world, session, text,
                ImmutableArray.Create("^ready$"), default(ImmutableArray<bool>), TimeSpan.FromMilliseconds(10),
                Budget), CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, literalWait.Status);
            Assert.Equal(ObjectiveResultKind.WaitExpired, literalWait.Conclusion);
            Assert.True(literalWait.BudgetExpired);
        }

        //◆ One polling wait on a text read, with or without a pattern vector.
        private static PerformRequest PatternWait(PageLifecycleWorld world, SessionRef session,
            BrowserReadSelection selection, ImmutableArray<string> expected, ImmutableArray<bool> flags,
            TimeSpan interval, TimeSpan bound)
        {
            return new PerformRequest(session, CommandIntent.WaitCondition, "#status", null, expected, null,
                interval, world.Cut(bound), selection, false, MatchRule.OrdinalEquals, false, flags);
        }

        //◇ Only the reading after the engine is scripted unreadable, and the threshold is calibrated from the
        //◇ count observed INSIDE the observe call, so the case does not depend on counting the reads this
        //◇ Protocol makes before it. The pattern genuinely matches the observed value, so the same request with
        //◇ every reading available concludes Succeeded -- which is exactly what the old fallback would have
        //◇ concluded here, from a clock that no longer stood for when the comparison happened.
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
            //◆ The observation it did make is still carried: this is an unknown about the clock, not about the page.
            Assert.Single(Assert.Single(unread.Details).Cells);

            //◆ The discriminator: with every reading available the same request concludes Succeeded.
            world.Host.Unreadable = null;
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "ready");
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(Patterned(world, session, text,
                ImmutableArray.Create("^ready$"), false), CancellationToken.None).Conclusion);
        }

        //◆ A polling regex wait whose engine ACTUALLY timed out concludes nothing when the budget then ends, and
        //◆ the same wait whose engine answered concludes WaitExpired. That is the whole distinction: not whether
        //◆ a wait expired, but whether the thing it was waiting on was ever decided. A wait reduced to a
        //◆ definite failure on an answer the engine never gave is the hole this closes.
        //◆ A LATER settled read governs, because the answer is the last read's: a poll whose pattern timed out
        //◆ followed by a poll that settled a real mismatch is a known negative and stays WaitExpired. Nothing
        //◆ accumulates, so one slow poll cannot make a decided wait unestablished.
        //◇ Three legs over one arrangement, each ending by the cut and differing in ONE thing. The timeout is a
        //◇ real catastrophic backtracker against a real non-matching value under the engine's own ceiling, with
        //◇ the operation cut still wide open -- so it is the engine that failed to answer, not the budget that
        //◇ ran out before it was asked, which is the other case and has its own Fact above. The budget then ends
        //◇ while the operation waits between polls, so the provider use is refused rather than re-read, and the
        //◇ answer rests on the last poll that actually happened. No sleep and no clock ordinal is used.
        [Fact]
        public void PageLifecycle_ConcludesNothingForATimedOutRegexWait_AndStillExpiresOneThatWasAnswered()
        {
            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);
            const string Catastrophic = "^(a+)+$";
            string undecidable = new string('a', 40) + "!";
            TimeSpan interval = TimeSpan.FromMilliseconds(100);
            TimeSpan bound = TimeSpan.FromSeconds(1);

            //◆ Every poll's engine times out, and the budget ends between polls: unestablished, with the expired
            //◆ budget still stated and no conclusion of any kind.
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
                //◆ The page was read and the value observed; what the row asked about it was never decided.
                Assert.True(timedOut.CompletionObserved);
                Assert.False(Assert.Single(Assert.Single(timedOut.Details).Cells).Matched);
                Assert.Equal(undecidable, Assert.Single(Assert.Single(timedOut.Details).Cells).ProtectedObserved);
            }

            //◆ One variable changed: a LATER poll settles a real mismatch. The wait expires as it always did,
            //◆ because a settled read followed by the budget ending is a known negative.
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
                //◆ The first advance leaves the cut open, so a second poll really happens; the second ends it.
                world.Clock.AwaitArmed(interval, 1);
                world.Clock.Advance(interval);
                world.Clock.AwaitArmed(interval, 2);
                world.Clock.Advance(bound);
                EffectFacts settled = run.Result();
                Assert.Equal(EffectStatus.Concluded, settled.Status);
                Assert.Equal(ObjectiveResultKind.WaitExpired, settled.Conclusion);
                Assert.True(settled.BudgetExpired);
                //◆ Two real polls, neither satisfied, and the last one's own observed value is the recorded one.
                Assert.Equal(2, settled.Polls.Length);
                Assert.All(settled.Polls, poll => Assert.False(poll.Satisfied));
                Assert.Equal("b", Assert.Single(Assert.Single(settled.Details).Cells).ProtectedObserved);
            }

            //◆ And the literal wait this change must not reach: the same spelling, read as text rather than as a
            //◆ pattern, never matching, ending the same way. WaitExpired, exactly as before.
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

        //◆ A multi-cell row one of whose positions was never decided is unestablished as a whole, however well
        //◆ the others went: a row is satisfied only when every position is, and an undecided one is not a
        //◆ mismatch this operation may settle on.
        //◇ The first position is the catastrophic pattern, so the engine's own cap ends it unestablished; the
        //◇ other two are patterns that genuinely DO match their values, so the row's failure to pass can only
        //◇ come from the first. This is also the shape in which a decision vector left at its own default would
        //◇ have been dangerous: a position the evaluation never reached still read text, so `read` is true for
        //◇ it and a default asserting a match would have become real match evidence.
        [Fact]
        public void PageLifecycle_RecordsNoMatchForAPositionItNeverAsked_WhenEvaluationStopsPartway()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var row = new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "r1",
                ImmutableArray.Create("a", "b", "c"));
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed,
                new string('a', 40) + "!", "second", "third");

            EffectFacts partial = world.Pages.Perform(new PerformRequest(session,
                CommandIntent.VerifyCollection, "#table", null,
                ImmutableArray.Create("^(a+)+$", "^second$", "^third$"), null, TimeSpan.Zero,
                world.Cut(Budget), row, true, MatchRule.OrdinalEquals, false,
                ImmutableArray.Create(true, true, true)), CancellationToken.None);

            //◆ The row is not satisfied, and it is not a settled negative either: its own evaluation did not
            //◆ finish, so nothing about it was established.
            Assert.NotEqual(ObjectiveResultKind.Succeeded, partial.Conclusion);
            Assert.Equal(EffectStatus.CompletionUnknown, partial.Status);
            Assert.Null(partial.Conclusion);
        }

        //◆ One single-observation property verification whose one expected value is a pattern.
        private static PerformRequest Patterned(PageLifecycleWorld world, SessionRef session,
            BrowserReadSelection selection, ImmutableArray<string> expected, bool negated)
        {
            return new PerformRequest(session, CommandIntent.VerifyProperty, "#status", null, expected, null,
                TimeSpan.Zero, world.Cut(Budget), selection, true, MatchRule.OrdinalEquals, negated,
                ImmutableArray.Create(true));
        }

        //◆ A selector count is admitted on the three reading intents and nowhere else, with the authored count
        //◆ each of them does or does not carry, and only ever compared by exact equality. The negated polarity
        //◆ belongs to its comparing intents alone: a pure read compares nothing, so a negated one is refused.
        //◇ Every refusal is checked against the scripted port, so one admitted and quietly ignored would show
        //◇ as a dispatch here rather than as a passing assertion.
        [Fact]
        public void PageLifecycle_AdmitsASelectorCountOnItsThreeReadingIntents_AndRefusesANoncanonicalCount()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var counting = new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty);

            //◆ Admitted: a comparing verification, a wait and a pure read, each with its own expected count.
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "3");
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(world.SingleVerification(session,
                "#rows", ImmutableArray.Create("3"), Budget, selection: counting),
                CancellationToken.None).Conclusion);
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(world.Getter(session, "#rows",
                counting, Budget), CancellationToken.None).Conclusion);
            Assert.Equal(2, world.Log.Count("page1.Observe:SelectorMatchCount"));

            //◆ The negated polarity is this count's own condition on its comparing intents.
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "2");
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(new PerformRequest(session,
                CommandIntent.VerifyProperty, "#rows", null, ImmutableArray.Create("0"), null, TimeSpan.Zero,
                world.Cut(Budget), counting, true, MatchRule.OrdinalEquals, true),
                CancellationToken.None).Conclusion);

            int dispatched = world.Log.Count("page1.Observe:SelectorMatchCount");

            //◆ A pure read compares nothing, so neither a rule nor a polarity attaches to it.
            foreach (PerformRequest refused in new[]
            {
                //◆ The three searching rules mean nothing over a number, on either comparing intent.
                Counted(world, session, counting, CommandIntent.VerifyProperty, ImmutableArray.Create("3"),
                    MatchRule.Contains, false),
                Counted(world, session, counting, CommandIntent.VerifyProperty, ImmutableArray.Create("3"),
                    MatchRule.StartsWith, false),
                Counted(world, session, counting, CommandIntent.WaitCondition, ImmutableArray.Create("3"),
                    MatchRule.EqualsAsciiIgnoreCase, false),
                Counted(world, session, counting, CommandIntent.ObserveValue, ImmutableArray<string>.Empty,
                    MatchRule.OrdinalEquals, true),
                //◆ And each intent's own expected-count arity stands: a comparing one needs exactly one, a pure
                //◆ read none, and a collection verification does not admit this kind at all.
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

            //◆ Only the canonical spelling crosses; everything else is refused before any provider call.
            foreach (string noncanonical in new[] { "", " ", "0 ", " 0", "00", "01", "+1", "-1", "1.0", "1,0",
                "1e3", "one", "١", "2147483648", "99999999999999999999" })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(world.SingleVerification(session, "#rows",
                    ImmutableArray.Create(noncanonical), Budget, selection: counting),
                    CancellationToken.None).Status);
            //◆ Zero, one and the largest Int32 are canonical.
            foreach (string canonical in new[] { "0", "1", "2147483647" })
            {
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, canonical);
                Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(world.SingleVerification(session,
                    "#rows", ImmutableArray.Create(canonical), Budget, selection: counting),
                    CancellationToken.None).Conclusion);
            }

            //◆ Not one of the refusals above reached the browser.
            Assert.Equal(dispatched + 3, world.Log.Count("page1.Observe:SelectorMatchCount"));

            //◆ The negated polarity is still refused for the wait shapes that are not counts, so nothing else
            //◆ gained it: this admission is the counting kind's own.
            foreach (BrowserReadKind other in new[] { BrowserReadKind.Visibility, BrowserReadKind.TextContent })
                Assert.Equal(EffectStatus.Refused, world.Pages.Perform(new PerformRequest(session,
                    CommandIntent.WaitCondition, "#rows", null,
                    other == BrowserReadKind.Visibility
                        ? ImmutableArray<string>.Empty : ImmutableArray.Create("x"),
                    null, TimeSpan.FromMilliseconds(50), world.Cut(Budget),
                    new BrowserReadSelection(other, null, null, ImmutableArray<string>.Empty), false,
                    MatchRule.OrdinalEquals, true), CancellationToken.None).Status);
        }

        //◆ A missing target, a cell carrying no text and an unreadable evaluation each establish no number,
        //◆ so none of them is this operation's negative and none of them becomes a pass under the negated
        //◆ polarity either. That is the whole reason zero is a counted value rather than an absence -- an
        //◆ absence is not a zero.
        //◇ The two completed-but-countless shapes answer the existing unestablished path rather than Failed.
        //◇ They were asserted as Failed when only the provider's status was consulted; a completed call that
        //◇ answered no count supports neither "this many" nor "not this many".
        [Fact]
        public void PageLifecycle_SettlesASelectorCountOnlyOnACompletedObservation_NeverOnAnUnreadOne()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "page1");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var counting = new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty);

            //◆ Zero is an observed count, and it satisfies an authored zero.
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "0");
            EffectFacts none = world.Pages.Perform(world.SingleVerification(session, "#rows",
                ImmutableArray.Create("0"), Budget, selection: counting), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Succeeded, none.Conclusion);
            ComparisonCell counted = Assert.Single(Assert.Single(none.Details).Cells);
            Assert.Equal("0", counted.ProtectedObserved);
            Assert.Equal("0", counted.ProtectedExpected);
            Assert.True(counted.Matched);

            //◆ A different count is a settled mismatch, not an expiry.
            EffectFacts other = world.Pages.Perform(world.SingleVerification(session, "#rows",
                ImmutableArray.Create("1"), Budget, selection: counting), CancellationToken.None);
            Assert.Equal(ObjectiveResultKind.Failed, other.Conclusion);
            Assert.False(other.BudgetExpired);

            //◆ Under negation an observed zero is the one thing that does NOT pass, and any other observed
            //◆ count does.
            Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(Counted(world, session, counting,
                CommandIntent.VerifyProperty, ImmutableArray.Create("0"), MatchRule.OrdinalEquals, true),
                CancellationToken.None).Conclusion);
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "4");
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Pages.Perform(Counted(world, session, counting,
                CommandIntent.VerifyProperty, ImmutableArray.Create("0"), MatchRule.OrdinalEquals, true),
                CancellationToken.None).Conclusion);

            //◆ No cell at all, a cell carrying no text, and an unreadable evaluation each establish NO count,
            //◆ under BOTH polarities: none is read as a number, so none passes a negated check and none is this
            //◆ operation's negative either. The first two are COMPLETED calls, which is the point: the provider
            //◆ finishing is not the same as the count being answered.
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

            //◆ And the ordinary text verification beside them is untouched: a completed read of a value that
            //◆ does not match IS that row's settled negative, because a text read's negative rests on the text
            //◆ it read and this narrowing is the counting kind's alone.
            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);
            page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "loading");
            EffectFacts literal = world.Pages.Perform(world.SingleVerification(session, "#status",
                ImmutableArray.Create("ready"), Budget, selection: text), CancellationToken.None);
            Assert.Equal(EffectStatus.Concluded, literal.Status);
            Assert.Equal(ObjectiveResultKind.Failed, literal.Conclusion);
        }

        //◆ A count's expiry answer depends on whether a count was ever READ, not on how the time ran out. Four
        //◆ shapes establish no count and each answers the existing unestablished path with the expired budget
        //◆ still stated: the cut ending before the operation was even registered, so no read was attempted at
        //◆ all; one single observation that answered no count; every poll of a polling wait answering none; and
        //◆ a poll that DID observe a count followed by a later attempted read that established none.
        //◆ That last one is the distinction this Fact exists for. A prior miss is not this operation's current
        //◆ answer: a later attempted read that came back unresolved leaves the comparison unestablished, because
        //◆ the count it may conclude from is the one its last attempted read established.
        //◆ Expiry merely BETWEEN polls after a miss observed WITHIN the cut, with no later attempted read, keeps
        //◆ P29's WaitExpired and its recorded count -- asserted here beside the others so the two are told
        //◆ apart in one place. A count whose number first arrives AT expiry is the other side of that same
        //◆ line: it is retained as evidence and establishes neither polarity, match or miss.
        //◇ Every leg ends by the same cut and differs in ONE thing: whether a count was read, and when. The
        //◇ unresolved polls take the two shapes a real provider gives -- a settled-looking cell under an
        //◇ unsettled status, and an answer carrying no cell -- so neither the status gate nor the observed-cell
        //◇ gate can be the only thing holding. No sleep and no clock ordinal is used.
        [Fact]
        public void PageLifecycle_ConcludesNothingForACountItNeverRead_AndStillExpiresOneItDid()
        {
            var counting = new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty);
            TimeSpan interval = TimeSpan.FromMilliseconds(100);
            TimeSpan bound = TimeSpan.FromSeconds(1);

            //◆ Expired before registration: no read was attempted, so there is no number to be wrong about.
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
                //◆ Nothing was read, and the browser was never asked.
                Assert.Empty(unregistered.Polls);
                Assert.Equal(0, world.Log.Count("page1.Observe:SelectorMatchCount"));
            }

            //◆ One single observation that answered no count, with the budget ending in the same read.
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

            //◆ Every poll answers no count: two real attempts, neither establishing one.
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

            //◆ An observed miss followed by a later attempted read that established nothing. The later read
            //◆ carries a count-shaped cell under an UNSETTLED status, which establishes no count at all.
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
                //◆ The earlier miss was real and is still recorded; it is simply not this operation's answer.
                Assert.Equal(2, overtaken.Polls.Length);
                Assert.All(overtaken.Polls, poll => Assert.False(poll.Satisfied));
            }

            //◆ P29's case, unchanged: an observed miss and then expiry BETWEEN polls, with no later attempted
            //◆ read. One real count was read, nothing later put it in doubt, and the budget ran out.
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

            //◆ And a count whose number first arrives AT expiry establishes NEITHER polarity. The operation was
            //◆ already over, so "this many" and "not this many" are both claims about a page state nobody was
            //◆ still entitled to read -- and that holds whether the late number matches or misses. It is kept as
            //◆ evidence: the cell, its observed value and the match it would have made all read back.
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
                //◆ Retained, not discarded: the number that arrived is still this fact's own observation.
                ComparisonCell lateCell = Assert.Single(Assert.Single(late.Details).Cells);
                Assert.Equal("0", lateCell.ProtectedObserved);
                Assert.Equal(authored, lateCell.ProtectedExpected);
                Assert.Equal(authored == "0", lateCell.Matched);
            }
        }

        //◆ The conclusion is Unobservable, carrying the observations the read did make. The same provider
        //◆ answer must not mean one thing inside the budget and another at its edge, which is what it did when
        //◆ the expiry branch reached it first.
        //◇ Three legs, one variable: whether the cut had lapsed when the failure was answered, and whether the
        //◇ read is a count at all. The expired leg advances the clock inside the observe call, so the failure
        //◇ and the expiry are coincident rather than ordered -- the case in which the old answer flipped.
        [Fact]
        public void PageLifecycle_ConcludesACountUnobservable_WhenItsProviderDefinitelyFailed()
        {
            var counting = new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty);
            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);

            //◆ Inside the budget: Unobservable, with the budget's own fact false.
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
                //◆ The observations the read did make are carried, and the provider's own completion fact stands.
                Assert.True(failed.CompletionObserved);
                Assert.Single(failed.Polls);
                Assert.Single(failed.Details);
            }

            //◆ Coincident with expiry: the SAME conclusion, with the budget's own fact true.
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

            //◆ And the control: a text read's provider failure is still that row's Failed, inside the budget and
            //◆ at its edge alike. One variable differs from the legs above -- the read kind.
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

        //◆ A polling count wait settles on a LATER poll when the page's own count changes to the awaited one,
        //◆ and the first number is witnessed unsatisfied before that: one poll recorded against an observed
        //◆ count that is not the awaited one, then a second against one that is. Both directions are proved on
        //◆ real observed numbers -- a removal awaiting zero, and an appearance awaiting not-zero -- because a
        //◆ count wait that only ever settled on its first read, or that read the clock instead of the page,
        //◆ would show as one poll here.
        //◇ The whole cut is this world's own budget and the clock is advanced exactly once, by the authored
        //◇ interval, so the second read happens because the interval elapsed and not because anything slept.
        //◇ The expected numbers are literals authored here; nothing computes them from the subject.
        [Fact]
        public void PageLifecycle_SettlesACountWaitOnTheLaterPoll_AfterWitnessingTheFirstNumberUnsatisfied()
        {
            var counting = new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty);
            TimeSpan interval = TimeSpan.FromMilliseconds(100);

            //◆ A removal: three matches, then none, awaiting zero.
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
            //◆ The settling observation is the changed count, compared against the authored one.
            ComparisonCell settled = Assert.Single(Assert.Single(facts.Details).Cells);
            Assert.Equal("0", settled.ProtectedObserved);
            Assert.Equal("0", settled.ProtectedExpected);
            Assert.True(settled.Matched);
            Assert.True(facts.CompletionObserved);
            Assert.False(facts.DeliveryObserved);

            //◆ An appearance: none, then two, awaiting NOT zero. The negated polarity is this wait's whole
            //◆ condition, and an observed zero is what must leave it unsatisfied on the first poll.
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

        //◆ A count wait whose number never arrives is decided by its own cut, not by a settled negative: the
        //◆ single-observation shortcut cannot fire on a polling request, so the mismatch is observed and the
        //◆ wait then expires. This box reports that as WaitExpired with the budget recorded expired and the
        //◆ last observed count kept, under either polarity; what an expiry MEANS for the caller is the authored
        //◆ line's own WaitIntent rule, which this request does not carry and this box never decides.
        //◇ The clock is advanced by the whole bound exactly once, so the expiry is the cut's and the recorded
        //◇ poll is a real completed read of a real number -- a wait that expired without observing anything, or
        //◇ one that turned the mismatch into a settled failure, would each differ here.
        [Fact]
        public void PageLifecycle_ExpiresACountWaitOnAPersistentMismatch_KeepingItsObservedCount()
        {
            var counting = new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty);
            foreach (bool negated in new[] { false, true })
            {
                var world = World();
                var page = new ScriptedPage(world.Log, "page1");
                //◆ The one number this page ever reports, and the authored one it never equals.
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
                //◆ The mismatch was observed: one completed poll, unsatisfied, over a real counted cell.
                Assert.False(Assert.Single(facts.Polls).Satisfied);
                Assert.True(facts.CompletionObserved);
                ComparisonCell mismatched = Assert.Single(Assert.Single(facts.Details).Cells);
                Assert.Equal(negated ? "0" : "3", mismatched.ProtectedObserved);
                Assert.Equal("0", mismatched.ProtectedExpected);
                Assert.False(mismatched.Matched);
                Assert.Equal(1, world.Log.Count("page1.Observe:SelectorMatchCount"));
            }
        }

        //◆ One polling selector-count wait with the stated authored count, polarity, interval and whole bound.
        private static PerformRequest CountWait(PageLifecycleWorld world, SessionRef session,
            BrowserReadSelection counting, ImmutableArray<string> expected, bool negated, TimeSpan interval,
            TimeSpan bound)
        {
            return new PerformRequest(session, CommandIntent.WaitCondition, "#rows", null, expected, null,
                interval, world.Cut(bound), counting, false, MatchRule.OrdinalEquals, negated);
        }

        //◆ One selector-count request on the stated intent, expectation, rule and polarity.
        private static PerformRequest Counted(PageLifecycleWorld world, SessionRef session,
            BrowserReadSelection counting, CommandIntent intent, ImmutableArray<string> expected,
            MatchRule match, bool negated)
        {
            bool single = intent == CommandIntent.VerifyProperty || intent == CommandIntent.ObserveValue;
            return new PerformRequest(session, intent, "#rows", null, expected, null,
                single ? TimeSpan.Zero : TimeSpan.FromMilliseconds(50), world.Cut(Budget), counting, single,
                match, negated);
        }

        //◆ A text probe is decided against the fixed true this box states, and only a COMPLETED observation of
        //◆ "false" is a settled negative. A target that is not there, a cell with no text and an unreadable page
        //◆ each keep their own answer: none of them becomes false, which is the whole reason the predicate is a
        //◆ boolean rather than a comparison over candidate text.
        //◇ Frozen single here, which is how the ambient verification point issues this row, so each outcome is one
        //◇ observation's own and no clock choreography is needed to attribute it. The sides are a non-breaking
        //◇ space and an em space, which are real text to this boundary, so a member refusing them as blank would
        //◇ fail here rather than quietly refusing a legitimate probe.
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
                    //◆ The provider receives this selection whole, including both sides: the predicate it is
                    //◆ asked for is the one the row authored, not a kind alone.
                    Assert.Equal(kind, call.ReadSelection.Kind);
                    Assert.Equal(" ", call.ReadSelection.ProbeValue);
                    Assert.Equal(" ", call.ReadSelection.ProbeText);
                    //◆ And no expected value crosses: comparison is this box's.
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

                //◆ A completed false is the settled negative, and it is settled rather than expired.
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Completed, "false");
                EffectFacts denied = world.Pages.Perform(world.SingleVerification(session, "#cell",
                    ImmutableArray<string>.Empty, Budget, selection: probe), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, denied.Status);
                Assert.Equal(ObjectiveResultKind.Failed, denied.Conclusion);
                Assert.False(denied.BudgetExpired);
                ComparisonCell refused = Assert.Single(Assert.Single(denied.Details).Cells);
                Assert.Equal("false", refused.ProtectedObserved);
                Assert.False(refused.Matched);

                //◆ A target that is not there carries no cell, and is Failed WITHOUT an observed false.
                page.OnObserve = call => ScriptedPage.NoCell("target-missing");
                EffectFacts missing = world.Pages.Perform(world.SingleVerification(session, "#cell",
                    ImmutableArray<string>.Empty, Budget, selection: probe), CancellationToken.None);
                Assert.Equal(ObjectiveResultKind.Failed, missing.Conclusion);
                Assert.Empty(Assert.Single(missing.Details).Cells);

                //◆ A cell with no text establishes no boolean, so it matches nothing and is never read as false.
                page.OnObserve = call => ScriptedPage.AbsentCell(kind.ToString());
                EffectFacts absent = world.Pages.Perform(world.SingleVerification(session, "#cell",
                    ImmutableArray<string>.Empty, Budget, selection: probe), CancellationToken.None);
                Assert.Equal(ObjectiveResultKind.Failed, absent.Conclusion);
                Assert.Null(Assert.Single(Assert.Single(absent.Details).Cells).ProtectedObserved);

                //◆ A provider refusal -- an ambiguous target -- stays its own Failed, with no boolean claimed.
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.Failed, "false");
                Assert.Equal(ObjectiveResultKind.Failed, world.Pages.Perform(world.SingleVerification(session,
                    "#cell", ImmutableArray<string>.Empty, Budget, selection: probe),
                    CancellationToken.None).Conclusion);

                //◆ An unreadable page established nothing: unknown, never a false, however the query failed.
                page.OnObserve = call => ScriptedPage.Observation(ProviderOperationStatus.CompletionUnknown, "false");
                EffectFacts unknown = world.Pages.Perform(world.SingleVerification(session, "#cell",
                    ImmutableArray<string>.Empty, Budget, selection: probe), CancellationToken.None);
                Assert.Equal(EffectStatus.CompletionUnknown, unknown.Status);
                Assert.Null(unknown.Conclusion);
            }
        }

        //◆ A polling text probe keeps the engine's existing law: one original cut, one poll entry per observation,
        //◆ an unsatisfied first read waiting the authored interval rather than settling, and the fixed true
        //◆ compared on each. This is the shape the authored probe row issues, which asks for no single observation
        //◆ of its own because the retry it replaces polled.
        //◇ Copied choreography from the visibility case on purpose: the clock is advanced exactly once, so a
        //◇ member that settled on the first false, or that re-cut per poll, would fail here.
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
            int provider = world.Log.IndexOf("Retire");
            Assert.InRange(provider, 0, world.Log.IndexOf("page1.Unsubscribe") - 1);
            Assert.True(world.Log.IndexOf("page1.Unsubscribe") < world.Log.IndexOf("page1.Close"));
            Assert.Same(world.Scope, Assert.Single(world.Processes.RetiresOn(Thread.CurrentThread.ManagedThreadId)).Scope);
            Assert.Equal(BrowserRetireStatus.Retired, world.Pages.RetireBrowser(world.Retire(Budget), CancellationToken.None).Status);
            Assert.Equal(1, world.Log.Count("page1.Close"));
            EffectFacts after = world.Pages.Perform(world.Action(session, CommandIntent.EnterText, "#user", "alice", "type-1", Budget), CancellationToken.None);
            Assert.Equal(BrowserRefusal.SessionClosed, after.Refusal);
        }

        //◇ Its twin with Exact membership is the case above.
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

        //◇ The clock moves between each request and its call, so a substitute cut would differ.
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

        //◆ Only the expected origin context changes; the real protocol still reaches the issuance port.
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

        //◇ Each line authors a nonempty "remember-me" the provider never consumes, so a digest of the authored value
        //◇ would differ from the empty consumed sequence.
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

        //◇ Under a lapsed cut B1 submits no termination, so a close that waits out its whole cut must not leave the
        //◇ owned-process stop to be requested after it.
        [Fact]
        public void PageLifecycle_RequestsProcessRetirementUnderTheLiveCut_WhenAPageCloseWaitsItsWholeCut()
        {
            var world = World();
            int caller = Thread.CurrentThread.ManagedThreadId;
            var page = new ScriptedPage(world.Log, "page1");
            page.OnClose = call =>
            {
                //◇ This fault spends only the public caller's close cut, not an independent cleanup
                //◇ attempt's own budget. A nonzero caller close would still lapse its later B1 request.
                if (Thread.CurrentThread.ManagedThreadId == caller)
                    world.Clock.Advance(call.Cut.Remaining(world.Clock.GetElapsedTime(call.Cut.EntryTimestamp)));
                return new ProviderCloseOutcome(ProviderStatus.Expired, 1);
            };
            world.Chrome.Prepare(page);
            world.Established();
            world.Pages.RetireBrowser(world.Retire(TimeSpan.FromSeconds(5)), CancellationToken.None);
            Assert.True(Assert.Single(world.Processes.LiveOn(Thread.CurrentThread.ManagedThreadId)));
            int provider = world.Log.IndexOf("Retire");
            Assert.InRange(provider, 0, world.Log.IndexOf("page1.Close") - 1);
        }

        //◇ The request pass gives the owned-process stop no budget of its own, so it must not be left to a lapsed cut.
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
            int provider = world.Log.IndexOf("Retire");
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

        //◇ Its twin with Done is Retired.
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

        //◆ Direct on BoundaryLosses, not through PageLifecycle: two sessions share an ExecutionId and a
        //◆  SessionId but differ only by Occurrence, so ExactIdentity.SameSession tells them apart only on that
        //◆  field. Both are begun, one Begin is repeated, their page closures are recorded in the opposite order,
        //◆  and one RecordPageClosed is repeated, so a row selected by position or by a partial identity match
        //◆  (e.g. always the first row, or SessionId alone) returns the wrong sequence, target or began for one of
        //◆  the two -- which the Assert.Same identity checks below catch, since both sessions' SessionId string is
        //◆  identical and cannot itself distinguish them.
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
