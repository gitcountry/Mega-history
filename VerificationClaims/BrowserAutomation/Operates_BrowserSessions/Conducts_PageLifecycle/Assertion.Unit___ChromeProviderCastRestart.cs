//◆ Scope: Checks the provider's one cast restart after a navigation settles with Load.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Watch the restart, and withhold its replies, on the wire, through a relay between the SDK
    //◇               driver and Chrome.
    //◇   Because:    The restart's stop and start are owned SDK calls whose late replies the provider must still
    //◇               handle. Only the wire can withhold one exact reply while every other call, the next command's
    //◇               included, still runs.
    public sealed partial class ChromeProviderUnitTest
    {
        private static readonly TimeSpan RepaintHold = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan SlowLoad = TimeSpan.FromMilliseconds(1500);
        private const string StopCast = "Page.stopScreencast";
        private const string StartCast = "Page.startScreencast";
        private static readonly int[] PageFill = { 0, 160, 0 };
        private static readonly int[] LoadingFill = { 200, 0, 0 };
        private static readonly ExecutionBinding LifecycleBinding = new ExecutionBinding(new StorageRoot("root-1"),
            "exec-1", "activation-1");
        private const string NavigateRequest = "Page.navigate";
        private const string LoadFired = "Page.loadEventFired";
        private const string Committed = "Page.frameNavigated";
        //◆ Invariant:    The cut of a Navigate whose document commits and then waits on a withheld image. It only
        //◆               needs to outlast the commit and the image's connection, which the case checks.
        private static readonly TimeSpan CommitBound = TimeSpan.FromSeconds(3);

        //◆ Scope:
        //◆   Covers:     A navigation refused by the server does not reach Load: no restart stop or start is sent,
        //◆               and no cast report is made.
        //◆   Excludes:   Frames of the browser's own error page.
        [Fact]
        public void ChromeProvider_RestartsNoCast_WhenTheNavigationFails()
        {
            string refused;
            using (var closed = new LoopbackHttpServer()) refused = closed.Origin + "/refused";
            RelayedCase((provider, clock, ingress, page, relay) =>
            {
                int starts = relay.Sent(StartCast);
                ProviderOperationOutcome failed = page.Execute(CommandIntent.Navigate, refused, null,
                    clock.Cut(Budget), CancellationToken.None);
                _output.WriteLine("the refused navigation answered " + failed.Status + " " + failed.ProviderCode);
                Assert.NotEqual(ProviderOperationStatus.Completed, failed.Status);
                Thread.Sleep(RepaintHold);
                Assert.Equal(0, relay.Sent(StopCast));
                Assert.Equal(starts, relay.Sent(StartCast));
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
            });
        }

        //◆ Scope:
        //◆   Covers:     A navigation held about 1.5 s by one late image keeps casting while it loads, then
        //◆               restarts the cast exactly once: one stop and one start on the wire.
        //◆   Excludes:   Which frame takes a cadence point, which is the cooperation case's.
        [Fact]
        public void ChromeProvider_KeepsASlowNavigationsLoadingFrames_AndRestartsTheCastOnceAfterItsLoad()
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/slow", new LoopbackHttpAnswer(200, SlowPageBody(), "text/html; charset=utf-8"));
                server.Answer("/late.png", new LoopbackHttpAnswer(200, "late", "image/png", SlowLoad));
                RelayedCase((provider, clock, ingress, page, relay) =>
                {
                    int starts = relay.Sent(StartCast);
                    int before = Frames(ingress);
                    Stopwatch loading = Stopwatch.StartNew();
                    ProviderOperationOutcome slow = page.Execute(CommandIntent.Navigate, server.Origin + "/slow", null,
                        clock.Cut(Budget), CancellationToken.None);
                    loading.Stop();
                    int during = Frames(ingress) - before;
                    _output.WriteLine("the slow navigation reached Load after " + loading.ElapsedMilliseconds.ToString(
                        CultureInfo.InvariantCulture) + " ms with " + during.ToString(CultureInfo.InvariantCulture)
                        + " frames handed over while it loaded");
                    Assert.Equal(ProviderOperationStatus.Completed, slow.Status);
                    Assert.True(loading.Elapsed >= SlowLoad - TimeSpan.FromMilliseconds(100), "the navigation reached"
                        + " Load after " + loading.ElapsedMilliseconds + " ms, so it was not slow");
                    Assert.True(during >= 2, "only " + during + " frames were handed over while the page loaded, so"
                        + " the cast did not keep running through the navigation: " + ingress.Describe());
                    Assert.True(Within(() => relay.Sent(StartCast) > starts), "no restart start was sent after the"
                        + " slow Load: " + relay.Describe() + "; " + ingress.Describe());
                    Thread.Sleep(RepaintHold);
                    Assert.Equal(1, relay.Sent(StopCast));
                    Assert.Equal(starts + 1, relay.Sent(StartCast));
                    Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
                });
            }
        }

        //◆ Scope:
        //◆   Covers:     A document loads before the page's cast starts. While the cast runs, a Navigate to a
        //◆               fragment of that document completes with no Load seen on the wire in between, and no
        //◆               restart stop or start is sent. The fragment requests no document of its own.
        [Fact]
        public void ChromeProvider_RestartsNoCast_WhenAFragmentNavigateCompletesWithNoLoad()
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/page", new LoopbackHttpAnswer(200, RepaintingBody(PageFill), "text/html; charset=utf-8"));
                Relayed(null, (provider, launcher, relayed, clock, ingress) =>
                {
                    IProviderPage page = Opened(provider, launcher);
                    DevToolsRelay relay = RelayOf(relayed);
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                        server.Origin + "/page", null, clock.Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, clock.Cut(Budget),
                        CancellationToken.None).Status);
                    AssertFrameForSession(ingress.AwaitFrame());
                    int loads = relay.Received(LoadFired);
                    Assert.True(loads > 0, "no Load of the document reached the driver through the relay, so the relay"
                        + " cannot witness one: " + relay.Describe());
                    int commits = relay.Received(Committed);
                    int starts = relay.Sent(StartCast);

                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                        server.Origin + "/page#next", null, clock.Cut(Budget), CancellationToken.None).Status);
                    Thread.Sleep(RepaintHold);
                    Assert.Equal(loads, relay.Received(LoadFired));
                    Assert.Equal(commits, relay.Received(Committed));
                    Assert.Equal(0, relay.Sent(StopCast));
                    Assert.Equal(starts, relay.Sent(StartCast));
                    Assert.Equal(1, Requested(server, "/page"));
                    Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
                }, null);
            }
        }

        //◆ Scope:
        //◆   Covers:     A Navigate whose document commits and then waits on one image ends without completing at
        //◆               its cut, and no Load has reached the driver. The case holds the image's request on a port it
        //◆               serves itself. A Navigate to a fragment of that document then starts: its Page.navigate
        //◆               passes the relay while no Load has, and it has not returned. Only then does the case answer
        //◆               the image request with a 404. The document's held Load reaches the driver, the fragment
        //◆               Navigate completes, and the cast restarts exactly once: one stop, one start and a frame of
        //◆               the restarted cast. The fragment requests no document of its own.
        //◆   Excludes:   Which navigation a Load belongs to. The provider counts the page's Loads; it does not
        //◆               attribute them.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Take the image's connection on the case's own thread and end the hold by answering it.
        //◇   Because:    The hold must end at one moment the case chooses while the browser stays open. An answered
        //◇               request ends the image without a retry. Disposing a loopback server, or closing a listening
        //◇               port, with the browser's connection still waiting did not end the hold in this lane's runs.
        [Fact]
        public void ChromeProvider_RestartsTheCastOnce_WhenAFragmentNavigateCompletesOnTheHeldLoadOfTheDocumentBeforeIt()
        {
            using (var server = new LoopbackHttpServer())
            {
                var images = new TcpListener(IPAddress.Loopback, 0);
                var held = new List<TcpClient>();
                images.Start();
                try
                {
                    string image = "http://127.0.0.1:" + ((IPEndPoint)images.LocalEndpoint).Port.ToString(
                        CultureInfo.InvariantCulture) + "/late.png";
                    server.Answer("/slow", new LoopbackHttpAnswer(200, SlowPageBody(image),
                        "text/html; charset=utf-8"));
                    RelayedCase((provider, clock, ingress, page, relay) =>
                        FragmentOnTheHeldLoad(server, images, held, clock, ingress, page, relay));
                }
                finally
                {
                    Closed(images, held);
                }
            }
        }

        //◆ Invariant:    Each step of the order is seen before the next is taken: the commit and the held image
        //◆               request, then the fragment's Page.navigate with no Load, then the image's answer.
        private void FragmentOnTheHeldLoad(LoopbackHttpServer server, TcpListener images, List<TcpClient> held,
            HookedSystemClock clock, RecordingIngress ingress, IProviderPage page, DevToolsRelay relay)
        {
            int navigations = relay.Sent(NavigateRequest);
            int commits = relay.Received(Committed);
            int loads = relay.Received(LoadFired);
            int starts = relay.Sent(StartCast);
            ProviderOperationOutcome loading = page.Execute(CommandIntent.Navigate, server.Origin + "/slow", null,
                clock.Cut(CommitBound), CancellationToken.None);
            _output.WriteLine("the Navigate held by its image answered " + loading.Status + " " + loading.ProviderCode);
            Assert.NotEqual(ProviderOperationStatus.Completed, loading.Status);
            Assert.True(relay.Received(Committed) > commits, "the document did not commit within its Navigate's cut: "
                + relay.Describe());
            commits = relay.Received(Committed);
            TcpClient request = Held(images, held);
            Assert.True(request != null, "no connection on the image's port carried the document's image request at"
                + " its Navigate's cut, so its Load is not held by that image: " + held.Count + " connection(s) taken; "
                + relay.Describe());
            Assert.Equal(loads, relay.Received(LoadFired));

            var fragment = new Background<ProviderOperationOutcome>(() => page.Execute(CommandIntent.Navigate,
                server.Origin + "/slow#settled", null, clock.Cut(Budget), CancellationToken.None));
            Assert.True(Within(() => relay.Sent(NavigateRequest) == navigations + 2), "the fragment Navigate's"
                + " Page.navigate never passed the relay: " + relay.Describe());
            Assert.Equal(loads, relay.Received(LoadFired));
            Assert.False(fragment.Finished, "the fragment Navigate returned before the document's Load");
            Assert.Equal(0, relay.Sent(StopCast));
            int released = ingress.Events().Length;
            NotFound(request);
            Closed(images, held);

            Assert.True(Within(() => relay.Received(LoadFired) > loads), "no Load reached the driver after the image"
                + " request was answered: " + relay.Describe());
            Assert.Equal(ProviderOperationStatus.Completed, fragment.Result().Status);
            Assert.True(Within(() => relay.Sent(StartCast) > starts), "no restart start was sent after the held Load: "
                + relay.Describe() + "; " + ingress.Describe());
            Assert.True(Within(() => ingress.Events().Skip(released).Any(each =>
                each.Kind == FrameEventKind.Frame && each.Restart > 0)), "no frame of the restarted cast followed the"
                + " held Load: " + ingress.Describe());
            Thread.Sleep(RepaintHold);
            Assert.Equal(1, relay.Sent(StopCast));
            Assert.Equal(starts + 1, relay.Sent(StartCast));
            Assert.Equal(commits, relay.Received(Committed));
            Assert.Equal(1, Requested(server, "/slow"));
            Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
        }

        //◆ Scope:
        //◆   Covers:     The restart's stop reply is withheld after Navigate returned Completed. The navigation's cut
        //◆               then lapses and the next command completes while the reply is still withheld. The late
        //◆               successful reply then sends exactly one start, a frame of the restarted cast follows, and
        //◆               nothing is reported.
        [Fact]
        public void ChromeProvider_RestartsTheCastOnce_WhenItsStopReplyArrivesAfterTheNavigationsCut_WhileTheNextCommandRuns()
        {
            RelayedCase((provider, clock, ingress, page, relay) =>
            {
                int starts = relay.Sent(StartCast);
                NavigatedWhileTheStopReplyIsHeld(clock, page, ingress, relay, CancellationToken.None);
                ReleasedIntoOneRestart(ingress, relay, starts);
            });
        }

        //◆ Scope:
        //◆   Covers:     The restart's stop reply is withheld after Navigate returned Completed, the navigation's cut
        //◆               lapses and the next command completes, and then the navigation's own token is cancelled
        //◆               while the page stays open. The late successful reply still sends exactly one start, a frame
        //◆               of the restarted cast follows, and nothing is reported: the caller's token alone never
        //◆               leaves a confirmed stopped cast that the provider still owns as open.
        [Fact]
        public void ChromeProvider_RestartsTheCastOnce_WhenItsStopReplyArrivesAfterTheNavigationsTokenIsCancelled_WhileThePageStaysOpen()
        {
            RelayedCase((provider, clock, ingress, page, relay) =>
            {
                int starts = relay.Sent(StartCast);
                using (var navigation = new CancellationTokenSource())
                {
                    NavigatedWhileTheStopReplyIsHeld(clock, page, ingress, relay, navigation.Token);
                    navigation.Cancel();
                    ReleasedIntoOneRestart(ingress, relay, starts);
                }
            });
        }

        //◆ Scope:
        //◆   Covers:     The real lifecycle over the relayed provider. The relay withholds the stop reply of the
        //◆               restart that follows the establishment's own Navigate, and EstablishSession returns
        //◆               Established. The lifecycle's own Intervene then answers NothingOutstanding, and a later
        //◆               authored command is refused as SessionClosed, so authored admission is closed. The late
        //◆               successful reply still sends exactly one start to the open cast, a frame of the restarted
        //◆               cast follows, nothing is reported, and the provider's ordinary retirement then drains it.
        //◆   Excludes:   A close or retirement that lands while the restart is still in flight.
        [Fact]
        public void PageLifecycle_RestartsTheOpenCastOnce_WhenItsStopReplyArrivesAfterIntervene_AndRetirementDrains()
        {
            Relayed(relay => relay.HoldNextReply(StopCast), (provider, launcher, relayed, clock, ingress) =>
            {
                Assert.Equal(PinnedChrome.Sha256, PinnedChrome.ActualSha256());
                PageLifecycle pages = Lifecycle(provider, relayed, clock);
                SessionAnswer established = pages.EstablishSession(new EstablishSessionRequest(LifecycleBinding, Scope,
                    RepaintingPage(PageFill), Attempt("establish"), clock.Cut(Budget)), CancellationToken.None);
                Assert.Equal(SessionStatus.Established, established.Status);
                DevToolsRelay relay = RelayOf(relayed);
                Assert.True(Within(() => relay.Holding), "no restart stop was answered after the establishment's"
                    + " Navigate: " + relay.Describe() + "; " + ingress.Describe());
                int starts = relay.Sent(StartCast);

                BrowserInterveneAnswer intervened = pages.Intervene(new BrowserInterveneRequest(LifecycleBinding,
                    clock.Cut(Budget)), CancellationToken.None);
                Assert.Equal(BrowserInterveneStatus.NothingOutstanding, intervened.Status);
                EffectFacts refused = pages.Perform(new PerformRequest(established.Session,
                    CommandIntent.ActivateTarget, "#next", null, ImmutableArray<string>.Empty, Attempt("next"),
                    TimeSpan.FromMilliseconds(100), clock.Cut(Budget), BrowserReadSelection.None),
                    CancellationToken.None);
                Assert.Equal(EffectStatus.Refused, refused.Status);
                Assert.Equal(BrowserRefusal.SessionClosed, refused.Refusal);
                Assert.True(relay.Holding, "the stop reply reached the driver before Intervene closed authored"
                    + " admission: " + relay.Describe());

                ReleasedIntoOneRestart(ingress, relay, starts);
            }, (ingress, relay) =>
            {
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
            });
        }

        //◆ Scope:
        //◆   Covers:     The restart's stop reply never reaches the driver. Navigate returns Completed, the next
        //◆               command completes past the navigation's cut, and nothing is reported or started while
        //◆               the session lives. Retirement then takes its ordinary owned path: one unconfirmed cast
        //◆               report, no start, and custody drains.
        [Fact]
        public void ChromeProvider_ReportsTheCastUnconfirmedOnce_AndSendsNoStart_WhenTheRestartsStopReplyNeverArrives()
        {
            int starts = -1;
            RelayedCase((provider, clock, ingress, page, relay) =>
            {
                starts = relay.Sent(StartCast);
                NavigatedWhileTheStopReplyIsHeld(clock, page, ingress, relay, CancellationToken.None);
                Thread.Sleep(RepaintHold);
                Assert.True(relay.Holding, "the stop reply reached the driver: " + relay.Describe());
                Assert.Equal(starts, relay.Sent(StartCast));
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
            }, (ingress, relay) =>
            {
                Assert.False(relay.Released, "the case released the stop reply");
                Assert.Equal("restart-stop-unconfirmed", AssertSingleUnconfirmedCast(ingress).DegradationStage);
                Assert.Equal(starts, relay.Sent(StartCast));
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
            });
        }

        //◆ Scope:
        //◆   Covers:     The restart's start reply never reaches the driver. Navigate returns Completed and nothing
        //◆               is reported while the session lives; retirement then reports the cast unconfirmed once and
        //◆               custody drains.
        [Fact]
        public void ChromeProvider_ReportsTheCastUnconfirmedOnce_WhenTheRestartsStartReplyNeverArrives()
        {
            RelayedCase((provider, clock, ingress, page, relay) =>
            {
                relay.HoldNextReply(StartCast);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    RepaintingPage(PageFill), null, clock.Cut(Budget), CancellationToken.None).Status);
                Assert.True(Within(() => relay.Holding), "no restart start was answered: " + relay.Describe() + "; "
                    + ingress.Describe());
                Assert.Equal(1, relay.Sent(StopCast));
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
            }, (ingress, relay) =>
            {
                Assert.Equal("restart-start-unconfirmed", AssertSingleUnconfirmedCast(ingress).DegradationStage);
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
            });
        }

        //◆ Scope:
        //◆   Covers:     The restart's stop reply is withheld until retirement is under way, then given to the
        //◆               driver, successful, just before retirement's first teardown request reaches Chrome. No start
        //◆               follows, no frame is handed over after the close, nothing is reported, and custody drains.
        [Fact]
        public void ChromeProvider_SendsNoStartAfterClose_AndRetires_WhenRetirementMeetsTheRestartsLateStopReply()
        {
            int starts = -1;
            int atRetire = -1;
            RelayedCase((provider, clock, ingress, page, relay) =>
            {
                starts = relay.Sent(StartCast);
                relay.HoldNextReply(StopCast);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    RepaintingPage(PageFill), null, clock.Cut(Budget), CancellationToken.None).Status);
                Assert.True(Within(() => relay.Holding), "no restart stop was answered: " + relay.Describe() + "; "
                    + ingress.Describe());
                Thread.Sleep(RepaintHold);
                relay.ReleaseBefore(TeardownRequest);
                atRetire = ingress.Events().Length;
                ProviderCloseOutcome retired = provider.Retire(null, null, clock.Cut(Budget), CancellationToken.None);
                _output.WriteLine("retirement with the stop reply withheld answered " + retired.Status);
            }, (ingress, relay) =>
            {
                Assert.True(relay.Released, "retirement sent no teardown request before it joined: " + relay.Describe());
                Assert.Equal(starts, relay.Sent(StartCast));
                Assert.DoesNotContain(ingress.Events().Skip(atRetire), each => each.Kind == FrameEventKind.Frame);
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
            });
        }

        //◆ Scope:
        //◆   Covers:     The restart's stop reply is withheld after Navigate returned Completed, and the page is
        //◆               then unsubscribed. Unsubscribe's own detach ends the cast's session with that reply still
        //◆               withheld, so the restart's stop is never answered. When Unsubscribe answers Done, with
        //◆               nothing running, the restart has already reported the cast unconfirmed exactly once, and
        //◆               the subscription has ended once. No start is sent.
        //◆   Excludes:   A successful stop reply that reaches the driver before that detach, and a close that lands
        //◆               while the restart's start is being submitted.
        [Fact]
        public void ChromeProvider_UnsubscribeJoinsARestartInFlight_AndItsUnansweredStopIsReportedOnce()
        {
            RelayedCase((provider, clock, ingress, page, relay) =>
            {
                int starts = relay.Sent(StartCast);
                relay.HoldNextReply(StopCast);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    RepaintingPage(PageFill), null, clock.Cut(Budget), CancellationToken.None).Status);
                Assert.True(Within(() => relay.Holding), "no restart stop was answered: " + relay.Describe() + "; "
                    + ingress.Describe());
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);

                ProviderCloseOutcome unsubscribed = page.Unsubscribe(clock.Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, unsubscribed.Status);
                Assert.Equal(0, unsubscribed.CallbacksStillRunning);
                Assert.Equal("restart-stop-unconfirmed", AssertSingleUnconfirmedCast(ingress).DegradationStage);
                Assert.Equal(1, ingress.Ends);
                Assert.True(relay.Holding, "the restart's stop reply reached the driver: " + relay.Describe());
                Thread.Sleep(RepaintHold);
                Assert.Equal(starts, relay.Sent(StartCast));
            }, (ingress, relay) =>
            {
                Assert.Equal("restart-stop-unconfirmed", AssertSingleUnconfirmedCast(ingress).DegradationStage);
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
            });
        }

        [Fact]
        public void ChromeProvider_DropsAnExpiredVerificationImage_AndLetsTheNextOperationRun()
        {
            const string screenshot = "Page.captureScreenshot";
            Relayed(relay => relay.HoldNextReply(screenshot), (provider, launcher, relayed, clock, ingress) =>
            {
                PageLifecycle pages = Lifecycle(provider, relayed, clock);
                SessionAnswer established = pages.EstablishSession(new EstablishSessionRequest(LifecycleBinding,
                    Scope, RepaintingPage(PageFill), Attempt("establish"), clock.Cut(Budget)),
                    CancellationToken.None);
                Assert.Equal(SessionStatus.Established, established.Status);
                DevToolsRelay relay = RelayOf(relayed);
                VerificationImageAnswer image = pages.CaptureVerificationImage(established.Session,
                    clock.Cut(TimeSpan.FromSeconds(2)), CancellationToken.None);

                Assert.Equal(VerificationImageStanding.Expired, image.Standing);
                Assert.True(image.Jpeg.IsDefault);
                Assert.True(relay.Holding, "the screenshot's reply was never withheld: " + relay.Describe());

                EffectFacts next = pages.Perform(new PerformRequest(established.Session,
                    CommandIntent.ActivateTarget, "#next", null, ImmutableArray<string>.Empty, Attempt("next"),
                    TimeSpan.FromMilliseconds(100), clock.Cut(Budget), BrowserReadSelection.None),
                    CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, next.Status);
                Assert.True(relay.Holding, "the next action waited for the held screenshot");
                relay.Release();
                Assert.Equal(1, relay.Sent(screenshot));
            }, (ingress, relay) =>
            {
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
            });
        }

        //◆ Invariant:    Navigate, under the given token, returns Completed while its restart's stop reply is
        //◆               withheld, then the navigation's cut lapses and the next command completes, and the reply is
        //◆               still withheld after it.
        private void NavigatedWhileTheStopReplyIsHeld(HookedSystemClock clock, IProviderPage page,
            RecordingIngress ingress, DevToolsRelay relay, CancellationToken navigation)
        {
            relay.HoldNextReply(StopCast);
            Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                RepaintingPage(PageFill), null, clock.Cut(Budget), navigation).Status);
            Assert.True(Within(() => relay.Holding), "no restart stop was answered: " + relay.Describe() + "; "
                + ingress.Describe());
            clock.Jump(TimeSpan.FromHours(1));
            Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#next", null,
                clock.Cut(Budget), CancellationToken.None).Status);
            Assert.True(relay.Holding, "the stop reply reached the driver before the next command ended: "
                + relay.Describe());
        }

        //◆ Invariant:    Give the withheld successful stop reply to the driver, then require one restart start on the
        //◆               wire, a frame of the restarted cast, exactly one stop and one start in all, and no report.
        private void ReleasedIntoOneRestart(RecordingIngress ingress, DevToolsRelay relay, int starts)
        {
            int released = ingress.Events().Length;
            relay.Release();
            Assert.True(Within(() => relay.Sent(StartCast) > starts), "no restart start was sent after the late"
                + " successful stop reply: " + relay.Describe() + "; " + ingress.Describe());
            FrameEvent restarted = null;
            Assert.True(Within(() =>
            {
                restarted = ingress.Events().Skip(released).FirstOrDefault(each => each.Kind == FrameEventKind.Frame);
                return restarted != null;
            }), "no frame followed the late stop reply: " + relay.Describe() + "; " + ingress.Describe());
            Assert.True(restarted.Restart > 0, "the first frame after the late stop reply came from the cast as"
                + " first started");
            Thread.Sleep(RepaintHold);
            Assert.Equal(1, relay.Sent(StopCast));
            Assert.Equal(starts + 1, relay.Sent(StartCast));
            Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Release a withheld reply just before the first request that tears the page down.
        //◇   Because:    The driver then reads the successful reply after retirement began, and before Chrome
        //◇               could end the session and turn that reply into a failure.
        private static bool TeardownRequest(string method)
        {
            return method == "Target.disposeBrowserContext" || method == "Target.closeTarget"
                || method == "Target.detachFromTarget" || method == "Browser.close";
        }

        //◆ Invariant:    Open the provider's page through the relay and subscribe it before the case runs.
        private void RelayedCase(Action<ChromeProvider, HookedSystemClock, RecordingIngress, IProviderPage,
            DevToolsRelay> body, Action<RecordingIngress, DevToolsRelay> retired = null)
        {
            Relayed(null, (provider, launcher, relayed, clock, ingress) =>
            {
                IProviderPage page = Opened(provider, launcher);
                DevToolsRelay relay = RelayOf(relayed);
                Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, clock.Cut(Budget),
                    CancellationToken.None).Status);
                AssertFrameForSession(ingress.AwaitFrame());
                body(provider, clock, ingress, page, relay);
            }, retired);
        }

        //◆ Invariant:    Retain the case's own failure if cleanup also fails. The retired check runs only after a
        //◆               clean retirement.
        private void Relayed(Action<DevToolsRelay> prepared, Action<ChromeProvider, JobLaunchedChrome, RelayedChrome,
            HookedSystemClock, RecordingIngress> body, Action<RecordingIngress, DevToolsRelay> retired)
        {
            Exception failure = null;
            var ingress = new RecordingIngress();
            using (var launcher = new JobLaunchedChrome())
            using (var relayed = new RelayedChrome(launcher, prepared))
            {
                var clock = new HookedSystemClock();
                var provider = new ChromeProvider(relayed, new ScriptedHostObservation(TimeProvider.System), ingress,
                    clock);
                try { body(provider, launcher, relayed, clock, ingress); }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { RetiredWithAccountedCleanup(provider, launcher, clock.Cut(Budget), clock); }
                    catch (Exception cleanup) { failure = Joined(failure, cleanup); }
                }
                if (failure == null && retired != null)
                {
                    try { retired(ingress, relayed.Relay); }
                    catch (Exception after) { failure = after; }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static DevToolsRelay RelayOf(RelayedChrome relayed)
        {
            DevToolsRelay relay = relayed.Relay;
            Assert.True(relay != null, "Chrome wrote no DevTools port file, so the provider is not relayed");
            return relay;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compose the lifecycle's own owners around the relayed provider, as the lifecycle world
        //◇               composes them around a scripted one, and retire through the provider's own owned path.
        //◇   Because:    Intervene and authored admission belong to the lifecycle. The late reply and the drain
        //◇               belong to the provider, whose retirement every relayed case already joins.
        private static PageLifecycle Lifecycle(ChromeProvider provider, RelayedChrome relayed, HookedSystemClock clock)
        {
            var host = new ScriptedHostObservation(clock);
            var operations = new OutstandingOperations(clock);
            var table = new PageTable();
            var losses = new BoundaryLosses();
            var frames = new ScriptedFrameStream
            {
                Reading = new FrameSubscriptionReading(FrameSubscriptionStatus.Active, Bounds)
            };
            var cleanup = new BrowserRetirement(relayed, provider, operations, table, losses, host, clock);
            return new PageLifecycle(host, frames, provider, new TextPatternMatch(), new ScriptedEffectAuthorization(),
                operations, cleanup, table, losses, Terms(), clock);
        }

        private static EffectAttempt Attempt(string id)
        {
            return new EffectAttempt(new CommandReference(LifecycleBinding.ExecutionId, "adm-" + id, 1), id,
                EffectReason.First, null);
        }

        private static Exception Joined(Exception first, Exception next)
        {
            return first == null ? next : new AggregateException("the case and its cleanup failed", first, next);
        }

        private static int Frames(RecordingIngress ingress)
        {
            return ingress.Events().Count(each => each.Kind == FrameEventKind.Frame);
        }

        //◆ Invariant:    Exactly one report, of the same typed shape as an unconfirmed subscribe: provider stage,
        //◆               unknown count and extent.
        private static FrameEvent AssertSingleUnconfirmedCast(RecordingIngress ingress)
        {
            FrameEvent report = Assert.Single(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
            Assert.Same(Session, report.Session);
            Assert.Equal("exec-1", report.ExecutionId);
            Assert.Null(report.Encoded);
            Assert.Null(report.Source);
            Assert.Equal(FrameLossStage.Provider, report.Loss.Stage);
            Assert.Equal(FrameLossGroup.Ordinary, report.Loss.Group);
            Assert.Equal("Provider, StartUnconfirmed", report.Loss.Reasons.ToString());
            Assert.Equal(0, report.Loss.KnownCount);
            Assert.False(report.Loss.CountComplete);
            Assert.Equal(1, report.Loss.Reports);
            Assert.Equal(1, report.Loss.UnknownCountReports);
            Assert.False(report.Loss.SourceComplete);
            Assert.Null(report.Loss.FirstSource);
            Assert.Null(report.Loss.LastSource);
            return report;
        }

        private static string RepaintingPage(int[] fill)
        {
            return "data:text/html," + Uri.EscapeDataString(RepaintingBody(fill));
        }

        //◆ Invariant:    A full fill with a 16-pixel square in the top-left corner that moves every 30 ms, and a
        //◆               still button in the bottom-right corner for the next command. The cast keeps sending frames.
        private static string RepaintingBody(int[] fill)
        {
            return "<style>html,body{margin:0;height:100%;overflow:hidden;background:" + Rgb(fill) + "}"
                + "#tick{position:fixed;left:0;top:0;width:16px;height:16px;background:#000}"
                + "#next{position:fixed;right:0;bottom:0}</style>"
                + "<div id='tick'></div><button id='next'>next</button><script>var t=document.getElementById('tick'),n=0;"
                + "setInterval(function(){n++;t.style.left=(n%2?16:0)+'px';},30)</script>";
        }

        //◆ Invariant:    Paint the loading fill with the moving square until the load event, then the page fill. The
        //◆               late image holds Load.
        private static string SlowPageBody(string image = "/late.png")
        {
            return "<!doctype html><style>html,body{margin:0;height:100%;overflow:hidden;background:"
                + Rgb(LoadingFill) + "}#tick{position:fixed;left:0;top:0;width:16px;height:16px;background:#000}"
                + "#late{position:fixed;left:-9999px;top:0}</style><div id='tick'></div>"
                + "<script>var t=document.getElementById('tick'),n=0;"
                + "setInterval(function(){n++;t.style.left=(n%2?16:0)+'px';},30);"
                + "addEventListener('load',function(){document.body.style.background='" + Rgb(PageFill) + "';"
                + "document.documentElement.style.background='" + Rgb(PageFill) + "';});</script>"
                + "<img id='late' src='" + image + "'>";
        }

        private static int Requested(LoopbackHttpServer server, string path)
        {
            return server.Requests().Count(each => each.Path == path);
        }

        //◆ Invariant:    Take every connection waiting on the image's port, answer none, and return the one whose
        //◆               received bytes start with the image request, or null. Nothing here waits.
        private static TcpClient Held(TcpListener images, List<TcpClient> held)
        {
            TcpClient request = null;
            while (images.Pending())
            {
                TcpClient taken = images.AcceptTcpClient();
                held.Add(taken);
                int available = taken.Available;
                if (request != null || available == 0) continue;
                var bytes = new byte[available];
                int read = taken.GetStream().Read(bytes, 0, available);
                if (Encoding.ASCII.GetString(bytes, 0, read).StartsWith("GET /late.png ", StringComparison.Ordinal))
                    request = taken;
            }
            return request;
        }

        //◆ Invariant:    A complete empty 404 that closes its connection, so the image fails without a retry.
        private static void NotFound(TcpClient request)
        {
            byte[] answer = Encoding.ASCII.GetBytes("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close"
                + "\r\n\r\n");
            NetworkStream stream = request.GetStream();
            stream.Write(answer, 0, answer.Length);
            stream.Flush();
        }

        //◆ Invariant:    Stop the image's port and close every held connection. Repeat calls are harmless.
        private static void Closed(TcpListener images, List<TcpClient> held)
        {
            images.Stop();
            foreach (TcpClient taken in held) taken.Close();
            held.Clear();
        }
    }
}
