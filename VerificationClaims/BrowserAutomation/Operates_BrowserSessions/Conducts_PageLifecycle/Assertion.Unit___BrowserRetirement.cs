//◆ Scope: Check retirement over PageLifecycle and its real outstanding-operation owner.
using System;
using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class BrowserRetirementUnitTest : IDisposable
    {
        private readonly PageLifecycleCaseResources _resources = new PageLifecycleCaseResources();
        private PageLifecycleWorld World() { return _resources.World(); }
        public void Dispose() { _resources.Dispose(); }
        [Fact]
        public void RetireBrowser_RequestsEveryStop_WhenRetirementClockThrows()
        {
            var world = World();
            world.Established();
            world.Host.ThrowOnRead = true;
            try { world.Pages.RetireBrowser(world.Retire(TimeSpan.Zero), CancellationToken.None); }
            catch (InvalidOperationException) { }
            Assert.True(world.Log.Count("CloseOwnPages") > 0, "clock failure omitted the provider stop");
            Assert.NotEmpty(world.Processes.Retires());
        }

        [Fact]
        public void RetireBrowser_RemovesAutonomouslyAfterAllJoins_WhenFirstCallHasZeroBudget() { Autonomous(0); }

        [Fact]
        public void RetireBrowser_RemovesAutonomouslyAfterAllJoins_WhenFirstCallHadLapsed() { Autonomous(1); }

        [Fact]
        public void RetireBrowser_RemovesAutonomouslyAfterAllJoins_WhenFirstCallerWasCancelled() { Autonomous(2); }

        private void Autonomous(int ending)
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "held-page");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            var use = new Hold();
            var cancellation = new Hold();
            var deletion = new Hold();
            var providerQuiet = new ManualResetEventSlim(false);
            var processesQuiet = new ManualResetEventSlim(false);
            var attempted = new ManualResetEventSlim(false);
            var independentAttempt = new ManualResetEventSlim(false);
            int caller = Thread.CurrentThread.ManagedThreadId;
            world.Chrome.Profiles = ImmutableArray.Create(new BrowserProfileCleanup("owned-leaf", BrowserProfileCleanupStatus.Pending, null));
            world.Chrome.OnRetire = (cut, token) => new ProviderCloseOutcome(providerQuiet.IsSet ? ProviderStatus.Done : ProviderStatus.Expired, providerQuiet.IsSet ? 0 : 1);
            world.Processes.OnRetire = (request, token) =>
            {
                bool settled = processesQuiet.IsSet;
                attempted.Set();
                if (Thread.CurrentThread.ManagedThreadId != caller) independentAttempt.Set();
                return new RetireOwnedResult(settled ? RetireOwnedStatus.Retired : RetireOwnedStatus.Owed, ImmutableArray<ProcessRef>.Empty);
            };
            world.Chrome.OnRemoveProfiles = () =>
            {
                deletion.Enter(CancellationToken.None, false);
                return ImmutableArray.Create(new BrowserProfileCleanup("owned-leaf", BrowserProfileCleanupStatus.Removed, null));
            };
            page.OnExecute = call =>
            {
                call.Token.Register(() => cancellation.Enter(CancellationToken.None, false));
                use.Enter(CancellationToken.None, false);
                return ScriptedPage.Outcome(ProviderOperationStatus.CompletionUnknown, false);
            };
            var action = new Background<EffectFacts>(() => world.Pages.Perform(world.Action(session, CommandIntent.ActivateTarget, "#held", null, "held", PageLifecycleWorld.Budget), CancellationToken.None));
            use.AwaitEntered();
            Exception failure = null;
            try
            {
                RetireBrowserRequest request = world.Retire(ending == 0 ? TimeSpan.Zero : PageLifecycleWorld.Budget);
                if (ending == 1) world.Clock.Advance(PageLifecycleWorld.Budget);
                using (var withdrawn = new CancellationTokenSource())
                {
                    if (ending == 2) withdrawn.Cancel();
                    BrowserRetireAnswer answer = world.Pages.RetireBrowser(request, withdrawn.Token);
                    Assert.Equal(ending == 2 ? BrowserRetireStatus.Cancelled : BrowserRetireStatus.Expired, answer.Status);
                    Assert.Equal(1, answer.PageUsesActing);
                    Assert.Equal(1, answer.OutstandingOperations);
                    Assert.Equal(BrowserProfileCleanupStatus.Pending, Assert.Single(answer.Profiles).Status);
                }
                cancellation.AwaitEntered();
                Assert.True(attempted.IsSet);
                Assert.True(independentAttempt.Wait(ArmedTimerClock.Watchdog));
                Assert.Equal(0, world.Log.Count("RemoveProfiles"));
                processesQuiet.Set();
                providerQuiet.Set();
                use.Release();
                Assert.Equal(0, world.Log.Count("RemoveProfiles"));
                cancellation.Release();
                action.Result();
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Advance only the owner’s pause.
                    //◇   Because:    The original retirement must progress without another request.
                world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 1);
                world.Clock.Advance(TimeSpan.FromMilliseconds(100));
                deletion.AwaitEntered();
                Assert.Equal(1, world.Log.Count("RemoveProfiles"));
                Assert.Equal(BrowserProfileCleanupStatus.Pending, Assert.Single(world.Chrome.ReadProfiles()).Status);
                Assert.NotEqual(BrowserRetireStatus.Retired, world.Cleanup.Retire(world.Cut(TimeSpan.Zero), CancellationToken.None).Status);
            }
            catch (Exception primary) { failure = primary; }
            finally
            {
                use.Release();
                cancellation.Release();
                deletion.Release();
                processesQuiet.Set();
                providerQuiet.Set();
                try { action.Result(); }
                catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("autonomous retirement assertion and cleanup failed", failure, cleanup); }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            Assert.Equal(BrowserRetireStatus.Retired, world.Cleanup.Retire(world.Cut(PageLifecycleWorld.Budget), CancellationToken.None).Status);
            Assert.Equal(BrowserProfileCleanupStatus.Removed, Assert.Single(world.Chrome.ReadProfiles()).Status);
        }

        [Fact]
        public void BrowserRoot_RetiresAdmittedSetupWithoutAnyPublicRetirement_AndPreservesSettledRefusal()
        {
            var world = World();
            world.Established();
            world.Chrome.Profiles = ImmutableArray.Create(new BrowserProfileCleanup("retained-leaf", BrowserProfileCleanupStatus.Pending, null));
            world.Chrome.OnRemoveProfiles = () => ImmutableArray.Create(new BrowserProfileCleanup("retained-leaf", BrowserProfileCleanupStatus.Retained, "filesystem-refused"));
            BrowserRetireAnswer retired = world.Cleanup.Retire(world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
            Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
            Assert.Equal(BrowserProfileCleanupStatus.Retained, Assert.Single(retired.Profiles).Status);
            Assert.Equal("filesystem-refused", retired.Profiles[0].Reason);
            Assert.Equal(1, world.Log.Count("RemoveProfiles"));
            Assert.Equal(BrowserRetireStatus.Retired, world.Pages.RetireBrowser(world.Retire(TimeSpan.Zero), CancellationToken.None).Status);
            Assert.Equal(1, world.Log.Count("RemoveProfiles"));
        }

        [Fact]
        public void BrowserRoot_IsInertWhenUnused_AndClosesSubsequentSetupAdmission()
        {
            var world = World();
            BrowserRetireAnswer retired = world.Cleanup.Retire(world.Cut(TimeSpan.Zero), CancellationToken.None);
            Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
            Assert.Empty(retired.Profiles);
            Assert.Empty(world.Log.Calls());
            Assert.Equal(SessionStatus.Refused, world.Pages.EstablishSession(world.Establish(PageLifecycleWorld.Budget), CancellationToken.None).Status);
            Assert.Empty(world.Log.Calls());
        }

        [Fact]
        public void RetireBrowser_ContinuesStopFanout_WhenPageUnsubscribeThrows()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "throwing-page");
            world.Chrome.Prepare(page);
            world.Established();
            page.OnUnsubscribe = call => { throw new InvalidOperationException("scripted unsubscribe failure"); };
            Assert.Equal(BrowserRetireStatus.Retired, world.Pages.RetireBrowser(world.Retire(PageLifecycleWorld.Budget), CancellationToken.None).Status);
            Assert.True(world.Log.Count("throwing-page.Close") > 0);
            Assert.True(world.Log.Count("CloseOwnPages") > 0);
            Assert.NotEmpty(world.Processes.Retires());
        }

        [Fact]
        public void RetireBrowser_ClosesTheProvidersUnpublishedPageAfterAnotherOwnedPageFaults()
        {
            var world = World();
            var published = new ScriptedPage(world.Log, "published");
            world.Chrome.Prepare(published);
            world.Established();
            var unpublished = new ScriptedPage(world.Log, "unpublished");
            world.Chrome.OwnUnpublished(unpublished);
            published.OnUnsubscribe = call => { throw new InvalidOperationException("the earlier owned page faulted"); };

            Assert.Equal(BrowserRetireStatus.Retired,
                world.Pages.RetireBrowser(world.Retire(PageLifecycleWorld.Budget), CancellationToken.None).Status);
            Assert.Equal(1, world.Log.Count("published.Close"));
            Assert.Equal(1, world.Log.Count("unpublished.Close"));
            Assert.True(world.Log.IndexOf("CloseOwnPages") < world.Log.IndexOf("unpublished.Close"));
            Assert.NotEmpty(world.Processes.Retires());
        }

        [Fact]
        public void ChromeProvider_RetireKeepsWholeAdmittedSetupOwed_BeforeAnyFilesystemOrLaunch()
        {
            var clock = new HeldSetupClock();
            var processes = new ScriptedOwnedProcessControl(clock);
            var provider = new ChromeProvider(processes, new ScriptedHostObservation(clock), new RecordingIngress(), clock);
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));
            using (var withdrawn = new CancellationTokenSource())
            {
                clock.HoldNext();
                var open = new Background<ProviderStatus>(() =>
                {
                    IProviderPage page;
                    ImmutableArray<ProcessRef> members;
                    string code;
            ProviderDiagnostics diagnostics;
                    return provider.Open(PageLifecycleWorld.Launch, new OwnedScope("held-setup", OwnedScopeKind.Execution), new SessionRef("exec-held", "session-1", 1), cut, withdrawn.Token, out page, out members, out code, out diagnostics);
                });
                clock.Reading.AwaitEntered();
                Exception failure = null;
                ProviderStatus opened = ProviderStatus.Unknown;
                try
                {
                    ProviderCloseOutcome pending = provider.Retire(null, null, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1)), CancellationToken.None);
                    Assert.Equal(ProviderStatus.Expired, pending.Status);
                    Assert.Equal(0, pending.CallbacksStillRunning);
                    Assert.False(open.Finished);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    withdrawn.Cancel();
                    clock.Reading.Release();
                    try
                    {
                        opened = open.Result();
                        Assert.Equal(ProviderStatus.Done, provider.Retire(null, null, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None).Status);
                    }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("setup assertion and cleanup failed", failure, cleanup); }
                }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
                Assert.Equal(ProviderStatus.Unknown, opened);
                Assert.Empty(provider.ReadProfiles());
            }
        }

        [Fact]
        public void RetireBrowser_KeepsJoinedTerminalFacts_WhenAnEarlierB1SnapshotArrivesAfterRootJoin()
        {
            var world = World();
            world.Established();
            var response = new Hold();
            var removal = new Hold();
            int caller = 0;
            var member = new ProcessRef(4242, new DateTimeOffset(2026, 10, 28, 0, 0, 0, TimeSpan.Zero), world.Scope);
            world.Processes.OnRetire = (request, token) =>
            {
                if (Thread.CurrentThread.ManagedThreadId == Volatile.Read(ref caller))
                {
                    var earlier = new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(member));
                    response.Enter(CancellationToken.None, false);
                    return earlier;
                }
                return new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
            };
            world.Chrome.OnRemoveProfiles = () =>
            {
                removal.Enter(CancellationToken.None, false);
                return ImmutableArray<BrowserProfileCleanup>.Empty;
            };
            var publicCall = new Background<BrowserRetireAnswer>(() =>
            {
                Volatile.Write(ref caller, Thread.CurrentThread.ManagedThreadId);
                return world.Pages.RetireBrowser(world.Retire(PageLifecycleWorld.Budget), CancellationToken.None);
            });
            Exception failure = null;
            try
            {
                response.AwaitEntered();
                removal.AwaitEntered();
                removal.Release();
                Assert.Equal(BrowserRetireStatus.Retired, world.Cleanup.Retire(world.Cut(PageLifecycleWorld.Budget), CancellationToken.None).Status);
                response.Release();
                BrowserRetireAnswer answer = publicCall.Result();
                Assert.Equal(BrowserRetireStatus.Retired, answer.Status);
                Assert.False(answer.StillOwned.IsDefault);
                Assert.Empty(answer.StillOwned);
                Assert.Equal(0, answer.PageUsesActing);
                Assert.Equal(0, answer.OutstandingOperations);
            }
            catch (Exception primary) { failure = primary; }
            finally
            {
                response.Release();
                removal.Release();
                try { publicCall.Result(); }
                catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("snapshot assertion and cleanup failed", failure, cleanup); }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        [Fact]
        public void RetireBrowser_AttributesStopFanoutLossToExecution_WithThePreStopClockReading()
        { StopFanoutLoss(false, false); }

        [Fact]
        public void RetireBrowser_KeepsExecutionIntentAndStops_WhenThePreStopClockThrows()
        { StopFanoutLoss(false, true); }

        [Fact]
        public void BrowserRoot_AttributesItsStopFanoutLossToExecution_WithoutAPublicRetirementRequest()
        { StopFanoutLoss(true, false); }

        private void StopFanoutLoss(bool root, bool failedClock)
        {
            var world = World();
            world.Established();
            world.Host.ThrowOnRead = failedClock;
            int published = 0;
            world.Chrome.OnRetire = (cut, token) =>
            {
                if (Interlocked.Exchange(ref published, 1) == 0)
                    world.Chrome.Disconnect(failedClock ? null : world.Host.Now());
                return new ProviderCloseOutcome(ProviderStatus.Done, 0);
            };
            BrowserRetireAnswer retired = root ? world.Cleanup.Retire(world.Cut(PageLifecycleWorld.Budget), CancellationToken.None) :
                world.Pages.RetireBrowser(world.Retire(PageLifecycleWorld.Budget), CancellationToken.None);
            Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
            var boundary = world.Pages.ReadBoundary(new ReadBoundaryRequest(world.Binding, 0, world.Cut(PageLifecycleWorld.Budget)), CancellationToken.None);
            BrowserLoss loss = Assert.Single(boundary.Losses);
            Assert.Equal(BrowserLossKind.ControlDisconnected, loss.Kind);
            Assert.Equal(ClosureScope.Execution, loss.ClosureScope);
            if (failedClock) Assert.Null(loss.ClosureBegan);
            else Assert.NotNull(loss.ClosureBegan);
            Assert.NotEmpty(world.Processes.Retires());
        }

        [Fact]
        public void RetireBrowser_KeepsUnknownClosureTime_WhenConcurrentRootStopsBeforeTheHeldReadingReturns()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "late-page-loss");
            world.Chrome.Prepare(page);
            world.Established();
            var reading = new Hold();
            var removed = new ManualResetEventSlim(false);
            Thread activity = null;
            int observed = 0, published = 0;
            world.Host.Unreadable = call =>
            {
                if (Interlocked.Increment(ref observed) == 1) reading.Enter(CancellationToken.None, false);
                return false;
            };
            world.Chrome.OnRetire = (cut, token) =>
            {
                if (Interlocked.Exchange(ref published, 1) == 0) world.Chrome.Disconnect(world.Host.Now());
                return new ProviderCloseOutcome(ProviderStatus.Done, 0);
            };
            world.Chrome.OnRemoveProfiles = () =>
            {
                Volatile.Write(ref activity, Thread.CurrentThread);
                removed.Set();
                return ImmutableArray<BrowserProfileCleanup>.Empty;
            };
            var original = new Background<BrowserRetireAnswer>(() =>
                world.Pages.RetireBrowser(world.Retire(PageLifecycleWorld.Budget), CancellationToken.None));
            Exception failure = null;
            try
            {
                reading.AwaitEntered();
                BrowserRetireAnswer pending = world.Cleanup.Retire(world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
                Assert.Equal(BrowserRetireStatus.Owed, pending.Status);
                Assert.False(original.Finished);
                Assert.Equal(1, Volatile.Read(ref published));
                Assert.Equal(0, world.Log.Count("RemoveProfiles"));
                var before = world.Pages.ReadBoundary(new ReadBoundaryRequest(world.Binding, 0, world.Cut(PageLifecycleWorld.Budget)), CancellationToken.None);
                BrowserLoss loss = Assert.Single(before.Losses);
                Assert.Equal(ClosureScope.Execution, loss.ClosureScope);
                Assert.Null(loss.ClosureBegan);
                Assert.NotNull(loss.Received);
                world.Clock.Advance(TimeSpan.FromSeconds(1));
                Assert.True(world.Host.Now().ReceiptTick > loss.Received.ReceiptTick);
                reading.Release();
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Observe the actual activity through the held provider call and join its thread.
                //◇   Because:    The original caller can answer Owed before cleanup ends. A new request must not enable
                //◇               progress.
                Assert.True(removed.Wait(ArmedTimerClock.Watchdog));
                Thread cleanup = Volatile.Read(ref activity);
                Assert.NotNull(cleanup);
                Assert.True(cleanup.Join(ArmedTimerClock.Watchdog));
                BrowserRetireAnswer retired = original.Result();
                Assert.True(retired.Status == BrowserRetireStatus.Retired || retired.Status == BrowserRetireStatus.Owed);
                Assert.Equal(1, world.Log.Count("RemoveProfiles"));
                var after = world.Pages.ReadBoundary(new ReadBoundaryRequest(world.Binding, 0, world.Cut(PageLifecycleWorld.Budget)), CancellationToken.None);
                BrowserLoss kept = Assert.Single(after.Losses);
                Assert.Equal(loss.Sequence, kept.Sequence);
                Assert.Equal(ClosureScope.Execution, kept.ClosureScope);
                Assert.Null(kept.ClosureBegan);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use a fresh later loss.
                //◇   Because:    It distinguishes current closure context from the earlier retained object.
                world.Clock.Advance(TimeSpan.FromSeconds(1));
                page.Closure = new ProviderPageClosure(true, world.Host.Now());
                var fresh = world.Pages.ReadBoundary(new ReadBoundaryRequest(world.Binding, kept.Sequence, world.Cut(PageLifecycleWorld.Budget)), CancellationToken.None);
                BrowserLoss later = Assert.Single(fresh.Losses);
                Assert.True(later.Sequence > kept.Sequence);
                Assert.Equal(BrowserLossKind.PageClosed, later.Kind);
                Assert.Equal(ClosureScope.Execution, later.ClosureScope);
                Assert.Null(later.ClosureBegan);
            }
            catch (Exception primary) { failure = primary; }
            finally
            {
                reading.Release();
                try { original.Result(); }
                catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("clock assertion and cleanup failed", failure, cleanup); }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        [Fact]
        public void RetireBrowser_KeepsAnEarlierObservedLossOutsideTheLaterRetirement()
        {
            var world = World();
            world.Established();
            world.Chrome.Disconnect(world.Host.Now());
            world.Clock.Advance(TimeSpan.FromSeconds(1));
            world.Pages.RetireBrowser(world.Retire(PageLifecycleWorld.Budget), CancellationToken.None);
            var boundary = world.Pages.ReadBoundary(new ReadBoundaryRequest(world.Binding, 0, world.Cut(PageLifecycleWorld.Budget)), CancellationToken.None);
            Assert.Equal(ClosureScope.None, Assert.Single(boundary.Losses).ClosureScope);
        }

        [Fact]
        public void RetireBrowser_StillStopsTheProcessesWithTheCallersExactCut_WhenItsOwnJoinedStageLapsed() { JoinedStageBeforeOwnedProcesses(0); }

        [Fact]
        public void RetireBrowser_StillStopsTheProcessesWithTheCallersExactCut_WhenItsOwnJoinedStageWasWithdrawn() { JoinedStageBeforeOwnedProcesses(1); }

        [Fact]
        public void RetireBrowser_StillStopsTheProcessesWithTheCallersExactCut_WhenItsOwnJoinedStageFailed() { JoinedStageBeforeOwnedProcesses(2); }

        [Fact]
        public void RetireBrowser_StillStopsTheProcessesWithTheCallersExactCut_WhenItsOwnJoinedStageThrew() { JoinedStageBeforeOwnedProcesses(3); }

        [Fact]
        public void RetireBrowser_DoesNotRepeatItsPreStopJoin_AfterTheOwnerAnswersExpired() { StopHandover(RetireOwnedStatus.Expired); }

        [Fact]
        public void RetireBrowser_DoesNotRepeatItsPreStopJoin_AfterTheOwnerAnswersOwed() { StopHandover(RetireOwnedStatus.Owed); }

        [Fact]
        public void RetireBrowser_RepeatsItsPreStopJoin_WhenTheOwnerAnswersUnavailable() { StopHandover(RetireOwnedStatus.Unavailable); }

        [Fact]
        public void RetireBrowser_RepeatsItsPreStopJoin_WhenTheOwnerReturnsNoAnswer() { StopHandover(null); }

        [Fact]
        public void RetireBrowser_RepeatsItsPreStopJoin_WhenTheOwnerThrows() { StopHandover(null, true); }

        //◆ Scope:
        //◆   Covers:     Only an established stop handover suppresses a later caller's pre-stop join.
        //◆   Excludes:   Native stop acceptance, release eligibility and the provider's actual join mechanics.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the activity before its process request; expire both caller cuts.
        //◇   Because:    Only the caller's controlled answer can establish handover, and no timed wait is needed.
        //◇               The post-call barrier assertion exposes a failed handshake that the provider catch could hide.
        private void StopHandover(RetireOwnedStatus? status, bool throws = false)
        {
            var world = World();
            world.Established();
            int caller = Thread.CurrentThread.ManagedThreadId;
            var activity = new Hold();
            world.Chrome.OnJoinOwnPagesThenDetach = (cut, token) =>
            {
                if (Thread.CurrentThread.ManagedThreadId != caller) activity.Enter(CancellationToken.None, false);
                else activity.AwaitEntered();
                return new ProviderCloseOutcome(ProviderStatus.Expired, 1);
            };
            world.Processes.OnRetire = (request, token) =>
            {
                if (throws) throw new InvalidOperationException("the process owner did not answer");
                return status.HasValue ? new RetireOwnedResult(status.Value, ImmutableArray<ProcessRef>.Empty) : null;
            };
            try
            {
                Assert.Equal(BrowserRetireStatus.Expired,
                    world.Pages.RetireBrowser(world.Retire(TimeSpan.Zero), CancellationToken.None).Status);
                activity.AwaitEntered();
                Assert.Single(world.Chrome.JoinsOn(caller));

                Assert.Equal(BrowserRetireStatus.Expired,
                    world.Pages.RetireBrowser(world.Retire(TimeSpan.Zero), CancellationToken.None).Status);

                bool handed = !throws && status.HasValue && status.Value != RetireOwnedStatus.Unavailable;
                Assert.Equal(handed ? 1 : 2, world.Chrome.JoinsOn(caller).Length);
                Assert.Equal(2, world.Processes.RetiresOn(caller).Length);
            }
            finally
            {
                world.Processes.OnRetire = null;
                world.Chrome.OnJoinOwnPagesThenDetach = null;
                activity.Release();
            }
        }

        //◆ Scope:
        //◆   Covers:     The composed order on the public caller's own thread: the provider's joined stage is asked
        //◆               for with that caller's exact cut and token, and the owned-process stop then goes out with
        //◆               that same exact cut and token, for a lapsed, withdrawn, failed or thrown join. No full
        //◆               retirement runs on that thread before the stop.
        //◆   Excludes:   The provider's own close and teardown mechanics, which it orders within that one operation,
        //◆               the activity thread's later passes, and any diagnostics standing.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Answer the joined stage unsuccessfully in four ways, and record only the caller's thread.
        //◇   Because:    Each is a way the stop could be skipped and the browser processes stranded, and the
        //◇               retirement activity issues the same sequence concurrently on its own thread, so only the
        //◇               caller's own entries establish this order.
        private void JoinedStageBeforeOwnedProcesses(int ending)
        {
            var world = World();
            world.Chrome.Prepare(new ScriptedPage(world.Log, "order-page"));
            world.Established();
            int caller = Thread.CurrentThread.ManagedThreadId;
            world.Chrome.OnJoinOwnPagesThenDetach = (cut, token) =>
            {
                if (Thread.CurrentThread.ManagedThreadId == caller) world.Log.Add("caller-join");
                if (ending == 3) throw new InvalidOperationException("the joined stage threw");
                return new ProviderCloseOutcome(ending == 0 ? ProviderStatus.Expired : ending == 1 ? ProviderStatus.Unknown : ProviderStatus.Failed, 1);
            };
            world.Processes.OnRetire = (ownedRequest, token) =>
            {
                if (Thread.CurrentThread.ManagedThreadId == caller) world.Log.Add("caller-owned");
                return new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
            };

            RetireBrowserRequest request = world.Retire(PageLifecycleWorld.Budget);
            using (var withdrawn = new CancellationTokenSource())
            {
                world.Pages.RetireBrowser(request, withdrawn.Token);

                string[] calls = world.Log.Calls();
                string order = string.Join(",", calls);
                int join = Array.LastIndexOf(calls, "caller-join");
                int owned = Array.IndexOf(calls, "caller-owned");
                Assert.True(join >= 0, "the caller never asked for its joined stage: " + order);
                Assert.True(owned > join, "the caller reached the process owner before its joined stage: " + order);
                Assert.Equal(0, world.Chrome.RetiresOn(caller));

                Assert.Contains(request.Cut, world.Chrome.JoinsOn(caller));
                Assert.Contains(withdrawn.Token, world.Chrome.JoinTokensOn(caller));
                RetireOwnedRequest[] stops = world.Processes.RetiresOn(caller);
                Assert.NotEmpty(stops);
                Assert.Equal(request.Cut, stops[stops.Length - 1].Cut);
                Assert.Contains(withdrawn.Token, world.Processes.TokensOn(caller));
            }
        }

        [Fact]
        public void RetireBrowser_EndingCaller_EndsOwedAndReleaseEligible_OnceAPassSawEveryJoinAndAnAcceptedStop_AndARepeatJoinsNothing()
        {
            var world = World();
            world.Established();
            int caller = Thread.CurrentThread.ManagedThreadId;
            CallerStopsFirst(world, caller);

            BrowserRetireAnswer first = world.Pages.RetireBrowser(Ending(world, PageLifecycleWorld.Budget), CancellationToken.None);

            Assert.Equal(BrowserRetireStatus.Owed, first.Status);
            Assert.True(first.ReleaseEligible, "a pass that saw every join and an accepted stop left the ending caller ineligible");
            Assert.True(Assert.Single(world.Processes.RetiresOn(caller)).StopAcceptedEndsWait);
            Assert.Equal(0, world.Log.Count("RemoveProfiles"));
            int joins = world.Chrome.JoinsOn(caller).Length;

            BrowserRetireAnswer again = world.Pages.RetireBrowser(Ending(world, PageLifecycleWorld.Budget), CancellationToken.None);

            Assert.Equal(BrowserRetireStatus.Owed, again.Status);
            Assert.True(again.ReleaseEligible);
            Assert.Equal(joins, world.Chrome.JoinsOn(caller).Length);
            Assert.Single(world.Processes.RetiresOn(caller));
            BrowserRetireAnswer lapsed = world.Pages.RetireBrowser(Ending(world, TimeSpan.Zero), CancellationToken.None);
            Assert.Equal(BrowserRetireStatus.Expired, lapsed.Status);
            Assert.False(lapsed.ReleaseEligible);
            Assert.Equal(0, world.Log.Count("RemoveProfiles"));
        }

        [Fact]
        public void RetireBrowser_EndingCaller_WithoutAnAcceptedStop_GrantsNothing()
        {
            NotEligible(world => world.Processes.RetireResult = new RetireOwnedResult(RetireOwnedStatus.Owed,
                AcceptedStop(world).StillOwned));
        }

        [Fact]
        public void RetireBrowser_EndingCaller_AProviderWithoutItsDriverWitness_GrantsNothing()
        {
            NotEligible(world => world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Expired, 0));
        }

        [Fact]
        public void RetireBrowser_EndingCaller_AProviderCallbackStillRunning_GrantsNothing()
        {
            NotEligible(world => world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 1));
        }

        [Fact]
        public void RetireBrowser_EndingCaller_APartlyContainedLaunch_GrantsNothing()
        {
            NotEligible(world => world.Chrome.Containment = BrowserLaunchContainment.Partial);
        }

        [Fact]
        public void RetireBrowser_EndingCaller_APageUseStillActing_GrantsNothing_UntilALaterPassSeesItEnd()
        {
            var world = World();
            var page = new ScriptedPage(world.Log, "held-page");
            world.Chrome.Prepare(page);
            SessionRef session = world.Established();
            world.Processes.RetireResult = AcceptedStop(world);
            var use = new Hold();
            page.OnExecute = call =>
            {
                use.Enter(CancellationToken.None, false);
                return ScriptedPage.Outcome(ProviderOperationStatus.CompletionUnknown, false);
            };
            var action = new Background<EffectFacts>(() => world.Pages.Perform(world.Action(session, CommandIntent.ActivateTarget, "#held", null, "held", PageLifecycleWorld.Budget), CancellationToken.None));
            try
            {
                use.AwaitEntered();
                var ending = new Background<BrowserRetireAnswer>(() => world.Pages.RetireBrowser(Ending(world, PageLifecycleWorld.Budget), CancellationToken.None));
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Lapse only the activity pass's own five-second cut.
                //◇   Because:    Its operation wait is the one armed timer of that length.
                world.Clock.AwaitArmed(TimeSpan.FromSeconds(5), 1);
                world.Clock.Advance(TimeSpan.FromSeconds(5));
                BrowserRetireAnswer held = ending.Result();
                Assert.Equal(BrowserRetireStatus.Owed, held.Status);
                Assert.False(held.ReleaseEligible, "an acting page use left the ending caller eligible");
                Assert.Equal(1, held.PageUsesActing);
            }
            finally { use.Release(); }
            action.Result();

            BrowserRetireAnswer later = world.Pages.RetireBrowser(Ending(world, PageLifecycleWorld.Budget), CancellationToken.None);

            Assert.Equal(BrowserRetireStatus.Owed, later.Status);
            Assert.True(later.ReleaseEligible, "a later pass with the use ended and an accepted stop stayed ineligible");
            Assert.Equal(0, world.Log.Count("RemoveProfiles"));
        }

        [Fact]
        public void RetireBrowser_AfterTheLatch_ACallerWithoutTheEndingFlagWaitsForTheHeldPass_WhileAnEndingCallerAnswersAtOnce()
        {
            var world = World();
            world.Established();
            int caller = Thread.CurrentThread.ManagedThreadId;
            CallerStopsFirst(world, caller);
            Assert.True(world.Pages.RetireBrowser(Ending(world, PageLifecycleWorld.Budget), CancellationToken.None).ReleaseEligible);
            int flagged = Flagged(world);
            var provider = new Hold();
            world.Chrome.OnRetire = (cut, token) =>
            {
                provider.Enter(CancellationToken.None, false);
                return new ProviderCloseOutcome(ProviderStatus.Done, 0);
            };
            Background<BrowserRetireAnswer> waiting;
            try
            {
                waiting = new Background<BrowserRetireAnswer>(() => world.Pages.RetireBrowser(world.Retire(PageLifecycleWorld.Budget), CancellationToken.None));
                provider.AwaitEntered();
                int joins = world.Chrome.JoinsOn(caller).Length;

                BrowserRetireAnswer ending = world.Pages.RetireBrowser(Ending(world, PageLifecycleWorld.Budget), CancellationToken.None);

                Assert.Equal(BrowserRetireStatus.Owed, ending.Status);
                Assert.True(ending.ReleaseEligible);
                Assert.Equal(joins, world.Chrome.JoinsOn(caller).Length);
                Assert.Single(world.Processes.RetiresOn(caller));
                Assert.False(waiting.Finished, "a caller without the ending flag ended its wait at the latch");
            }
            finally { provider.Release(); }
            Assert.Equal(BrowserRetireStatus.Owed, waiting.Result().Status);
            Assert.Equal(flagged, Flagged(world));
            Assert.Equal(0, world.Log.Count("RemoveProfiles"));
        }

        private void NotEligible(Action<PageLifecycleWorld> arrange)
        {
            var world = World();
            world.Established();
            world.Processes.RetireResult = AcceptedStop(world);
            arrange(world);

            BrowserRetireAnswer answer = world.Pages.RetireBrowser(Ending(world, PageLifecycleWorld.Budget), CancellationToken.None);

            Assert.Equal(BrowserRetireStatus.Owed, answer.Status);
            Assert.False(answer.ReleaseEligible, "a pass missing one release prerequisite left the ending caller eligible");
            Assert.Equal(0, world.Log.Count("RemoveProfiles"));
        }

        private static RetireOwnedResult AcceptedStop(PageLifecycleWorld world)
        {
            var chrome = new ProcessRef(4100, new DateTimeOffset(2026, 10, 28, 0, 0, 0, TimeSpan.Zero), world.Scope);
            return new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(chrome), true);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the activity's owned-process request until the ending caller has made its own, and
        //◇               answer both with an accepted stop.
        //◇   Because:    Request starts the activity before the caller enters Await. A pass that latched first
        //◇               would let Await skip the caller's own join and stop by design, so the caller's stop these
        //◇               cases count would be missing for a reason the case did not arrange.
        private static void CallerStopsFirst(PageLifecycleWorld world, int caller)
        {
            RetireOwnedResult accepted = AcceptedStop(world);
            var asked = new ManualResetEventSlim(false);
            world.Processes.OnRetire = (request, token) =>
            {
                if (Thread.CurrentThread.ManagedThreadId == caller) asked.Set();
                else if (!asked.IsSet && !asked.Wait(ArmedTimerClock.Watchdog))
                    throw new TimeoutException("the ending caller never made its own owned-process request");
                return accepted;
            };
        }

        private static RetireBrowserRequest Ending(PageLifecycleWorld world, TimeSpan bound)
        {
            return new RetireBrowserRequest(world.Binding, world.Scope, world.Cut(bound), true);
        }

        private static int Flagged(PageLifecycleWorld world)
        {
            int flagged = 0;
            foreach (RetireOwnedRequest request in world.Processes.Retires())
                if (request.StopAcceptedEndsWait) flagged++;
            return flagged;
        }
    }
}
