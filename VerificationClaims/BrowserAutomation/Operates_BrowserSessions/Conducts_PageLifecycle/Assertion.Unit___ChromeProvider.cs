// ◆ Real-child Unit cases for the ChromeProvider Mechanism on the pinned Chrome 149 image under test-owned Job
//   containment; native-slot runs only. A Mechanism result: never the B1 Pair, Box or shipping proof.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] each case launches its own Chrome into its own Job, verifies the pinned image hash first, and ends
    //   with the provider's Retire, the Job's retirement and zero active Job processes; profiles go under this run's
    //   TEMP.
    public sealed class ChromeProviderUnitTest
    {
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);
        private static readonly OwnedScope Scope = new OwnedScope("scope-chrome", OwnedScopeKind.Execution);
        private static readonly SessionRef Session = new SessionRef("exec-1", "session-1", 1);

        private static MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), bound);
        }

        private static BrowserLaunchTerms Terms()
        {
            return new BrowserLaunchTerms(PinnedChrome.Image, PinnedChrome.ProfileRoot(), 800, 600);
        }

        private static string GreetingPage()
        {
            const string html = "<title>mega</title><h1 id='greeting'>hello</h1><script>console.log('mega-console-fact')</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        private static IProviderPage Opened(ChromeProvider provider, JobLaunchedChrome launcher)
        {
            Assert.Equal(PinnedChrome.Sha256, PinnedChrome.ActualSha256());
            IProviderPage page;
            ImmutableArray<ProcessRef> members;
            string code;
            Assert.Equal(ProviderStatus.Done, provider.Open(Terms(), Scope, Cut(Budget), CancellationToken.None, out page, out members, out code));
            Assert.NotNull(page);
            Assert.Same(launcher.Root, Assert.Single(members));
            return page;
        }

        private static void RetiredWithNothingLeft(ChromeProvider provider, JobLaunchedChrome launcher)
        {
            ProviderCloseOutcome retired = provider.Retire(Cut(Budget), CancellationToken.None);
            Assert.Equal(ProviderStatus.Done, retired.Status);
            Assert.Equal(0, retired.CallbacksStillRunning);
            Assert.Equal(RetireOwnedStatus.Retired, launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None).Status);
            DateTime deadline = DateTime.UtcNow + ArmedTimerClock.Watchdog;
            while (launcher.ActiveProcesses() > 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
            Assert.Equal(0, launcher.ActiveProcesses());
        }

        private static void Eventually(Func<bool> condition, string what)
        {
            DateTime deadline = DateTime.UtcNow + ArmedTimerClock.Watchdog;
            while (!condition())
            {
                if (DateTime.UtcNow >= deadline) throw new TimeoutException(what);
                Thread.Sleep(20);
            }
        }

        // [Constraint] the initial proof as far as the Mechanism reaches: an actual blank page, capture attached before
        //   navigation, one effect and one read, a real frame and a real console fact, then every owned tail joined.
        [Fact]
        public void ChromeProvider_OpensABlankPageCapturesActsAndReads_AndJoinsEveryTailOnRetire()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                Assert.Equal(ProcessMembership.None, provider.ReadMembership());
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProcessMembership.Partial, provider.ReadMembership());
                ProviderObservation blank = page.Observe(CommandIntent.VerifyCollection, "body *", Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, blank.Status);
                Assert.Equal(Disposition.Absent, Assert.Single(blank.Details).Observation);
                ScreencastOutcome cast = page.Subscribe(new FrameBounds(10000000, 800, 600, TimeSpan.FromMilliseconds(200)), Session, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, cast.Status);
                Assert.Equal(1, ingress.Begins);
                page.BeginOperationSpan();
                ProviderOperationOutcome navigated = page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, navigated.Status);
                Assert.True(navigated.DeliveryObserved);
                Assert.Contains(navigated.Diagnostics, entry => entry.Kind == "console.log" && entry.Message == "mega-console-fact" && entry.Observed != null);
                Assert.Equal(DiagnosticsCollection.Observed, navigated.Collection);
                FrameEvent frame = ingress.AwaitFrame();
                Assert.Equal(0xFF, frame.Jpeg[0]);
                Assert.Equal(0xD8, frame.Jpeg[1]);
                Assert.True(frame.Width > 0 && frame.Height > 0 && frame.Width <= 800 && frame.Height <= 600);
                Assert.Same(Session, frame.Session);
                Assert.Equal("exec-1", frame.ExecutionId);
                Assert.Equal(ScriptedHostObservation.Domain, frame.Source.ClockDomain);
                Assert.False(frame.Source.SourceKnown);
                ProviderObservation read = page.Observe(CommandIntent.VerifyProperty, "#greeting", Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, read.Status);
                Assert.Equal("hello", Assert.Single(Assert.Single(read.Details).Cells).ProtectedObserved);
                ProviderOperationOutcome clicked = page.Execute(CommandIntent.ActivateTarget, "#greeting", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, clicked.Status);
                ProviderCloseOutcome unsubscribed = page.Unsubscribe(Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, unsubscribed.Status);
                Assert.Equal(1, ingress.Ends);
                ProviderCloseOutcome closed = page.Close(Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, closed.Status);
                Assert.False(page.ReadPageClosed().Closed);
                RetiredWithNothingLeft(provider, launcher);
                Assert.False(provider.ReadDisconnect().Disconnected);
                Assert.Equal(0, ingress.LateEnqueues);
                Assert.Equal(1, launcher.Launches);
            }
        }

        // [Constraint] discriminates disposal-as-join: while a screencast callback is held inside ingress the
        //   provider's Retire cannot answer Done; once it returns, Retire joins and the reservation ends after it.
        [Fact]
        public void ChromeProvider_RetireStaysUnfinished_WhileAScreencastCallbackIsHeld_ThenJoinsIt()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var held = new Hold();
                var ingress = new RecordingIngress { HoldFirst = held };
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderStatus.Done, page.Subscribe(new FrameBounds(10000000, 800, 600, TimeSpan.FromMilliseconds(200)), Session, Cut(Budget), CancellationToken.None).Status);
                var navigation = new Background<ProviderOperationOutcome>(() => page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(TimeSpan.FromSeconds(30)), CancellationToken.None));
                held.AwaitEntered();
                ProviderCloseOutcome early = provider.Retire(Cut(TimeSpan.FromSeconds(3)), CancellationToken.None);
                Assert.NotEqual(ProviderStatus.Done, early.Status);
                Assert.True(early.CallbacksStillRunning > 0);
                held.Release();
                ProviderCloseOutcome joined = provider.Retire(Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, joined.Status);
                Assert.Equal(0, joined.CallbacksStillRunning);
                string[] order = ingress.Order();
                Assert.True(Array.IndexOf(order, "enqueued") < Array.IndexOf(order, "end"));
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
                navigation.Result();
                RetiredWithNothingLeft(provider, launcher);
            }
        }

        // [Constraint] a native loss of the exact root is observed by the provider as its control connection's loss
        //   (with this box's receipt), and a later call answers ConnectionLost; the provider still joins everything.
        [Fact]
        public void ChromeProvider_KeepsTheControlLossAndAnswersConnectionLost_WhenTheRootIsKilled()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.False(provider.ReadDisconnect().Disconnected);
                launcher.KillRoot();
                Assert.True(launcher.RootExited);
                Eventually(() => provider.ReadDisconnect().Disconnected, "the control loss was never recorded");
                Assert.NotNull(provider.ReadDisconnect().Received);
                ProviderOperationOutcome after = page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.ConnectionLost, after.Status);
                Assert.False(after.DeliveryObserved);
                RetiredWithNothingLeft(provider, launcher);
            }
        }

        // [Constraint] a page crash is the page's closure, distinct from control and native loss: the connection and
        //   root stay up, the closure is kept with its receipt, and later calls answer PageClosed.
        [Fact]
        public void ChromeProvider_KeepsThePageClosureWithoutControlLoss_WhenThePageCrashes()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                page.Execute(CommandIntent.Navigate, "chrome://crash", null, Cut(TimeSpan.FromSeconds(10)), CancellationToken.None);
                Eventually(() => page.ReadPageClosed().Closed, "the page crash was never recorded");
                Assert.NotNull(page.ReadPageClosed().Received);
                Assert.False(provider.ReadDisconnect().Disconnected);
                Assert.False(launcher.RootExited);
                Assert.Equal(ProviderOperationStatus.PageClosed, page.Execute(CommandIntent.ActivateTarget, "#greeting", null, Cut(Budget), CancellationToken.None).Status);
                page.Close(Cut(Budget), CancellationToken.None);
                RetiredWithNothingLeft(provider, launcher);
            }
        }

        [Fact]
        public void ChromeProvider_LaunchesNothing_WhenRetireClosedOpenAdmissionFirst()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                Assert.Equal(ProviderStatus.Done, provider.Retire(Cut(Budget), CancellationToken.None).Status);
                IProviderPage page;
                ImmutableArray<ProcessRef> members;
                string code;
                Assert.Equal(ProviderStatus.Failed, provider.Open(Terms(), Scope, Cut(Budget), CancellationToken.None, out page, out members, out code));
                Assert.Null(page);
                Assert.Empty(members);
                Assert.Equal(0, launcher.Launches);
                Assert.Equal(ProcessMembership.None, provider.ReadMembership());
            }
        }
    }
}
