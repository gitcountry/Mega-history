//◆ Scope: Checks the provider's one cast restart after a navigation settles with Load.
using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed partial class ChromeProviderUnitTest
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the real stream a one-hour cadence.
        //◇   Because:    Within a case only a cast start's own first point can then admit a frame, so the admitted
        //◇               count counts the cast starts that delivered a frame.
        private static readonly FrameBounds CastBounds = new FrameBounds(10000000, 800, 600, TimeSpan.FromHours(1), 60);
        private static readonly ExecutionBinding CastBinding = new ExecutionBinding(new StorageRoot("cast-restart-root"),
            "exec-1", "activation-cast-restart");
        //◆ Invariant:    A restarted cast's first frame came 8 to 33 ms after its start in 400 measured restarts. The
        //◆               bound only limits a case that never gets one.
        private static readonly TimeSpan RestartWatch = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan RepaintHold = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan SlowLoad = TimeSpan.FromMilliseconds(1500);
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Find the restart's waits by the provider's restart course on the stack.
        //◇   Because:    Its stop and start waits arm their timers on the course's own thread while the reply is
        //◇               outstanding, so the case can hold that thread or lapse the cut exactly there.
        private const string RestartCourse = "RestartCast";
        private static readonly int[] PageFill = { 0, 160, 0 };
        private static readonly int[] OtherFill = { 0, 0, 200 };
        private static readonly int[] LoadingFill = { 200, 0, 0 };
        private static readonly int[] BlankWhite = { 255, 255, 255 };
        private static readonly int[] BlankBlack = { 0, 0, 0 };

        //◆ Scope:
        //◆   Covers:     After the first document loads, the restarted cast's first frame is admitted at once by the
        //◆               real ingress and shows the page; later repaints of the same cast take no further point.
        //◆   Excludes:   A still, Capture and the shipped cadence value.
        [Fact]
        public void ChromeProvider_GivesTheRestartedCastsFirstFrameItsOwnCadencePoint_AndKeepsTheCadenceAfterIt()
        {
            RestartCase((provider, page, frames) =>
            {
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    RepaintingPage(PageFill), null, Cut(Budget), CancellationToken.None).Status);
                Assert.True(frames.AwaitAdmitted(2, RestartWatch), "only " + frames.Admitted.ToString(
                    CultureInfo.InvariantCulture) + " frame took a cadence point after Load: no restarted cast's"
                    + " first frame got its own point; " + frames.Describe());
                int before = frames.Frames();
                Thread.Sleep(RepaintHold);
                Assert.True(frames.Frames() > before + 2, "the page did not keep repainting, so the cadence after"
                    + " the restart was not exercised: " + frames.Describe());
                Assert.Equal(2L, frames.Admitted);
                AssertShows(page, frames.Offered(2), PageFill, "the restarted cast's first admitted frame");
            });
        }

        //◆ Scope:
        //◆   Covers:     A navigation refused by the server does not reach Load: nothing is restarted and the frame
        //◆               admitted before it stays delivered.
        //◆   Excludes:   Frames of the browser's own error page.
        [Fact]
        public void ChromeProvider_RestartsNoCast_WhenTheNavigationFails_AndKeepsTheFrameItHadAdmitted()
        {
            string refused;
            using (var closed = new LoopbackHttpServer()) refused = closed.Origin + "/refused";
            RestartCase((provider, page, frames) =>
            {
                ProviderOperationOutcome failed = page.Execute(CommandIntent.Navigate, refused, null, Cut(Budget),
                    CancellationToken.None);
                _output.WriteLine("the refused navigation answered " + failed.Status + " " + failed.ProviderCode);
                Assert.NotEqual(ProviderOperationStatus.Completed, failed.Status);
                Thread.Sleep(RepaintHold);
                Assert.Equal(1L, frames.Admitted);
                FrameOffer kept = Assert.Single(frames.Offers());
                Assert.Equal(1L, kept.Sequence);
                Assert.DoesNotContain(frames.Events(), each => each.Kind == FrameEventKind.Degradation);
            });
        }

        //◆ Scope:
        //◆   Covers:     A navigation held about 1.5 s by one late image keeps casting while it loads, then gets
        //◆               exactly one restart, whose first frame takes the second point.
        //◆   Excludes:   Which loading frames a cadence would keep.
        [Fact]
        public void ChromeProvider_KeepsASlowNavigationsLoadingFrames_AndRestartsTheCastOnceAfterItsLoad()
        {
            SlowCase((page, frames, address) =>
            {
                int before = frames.Frames();
                Stopwatch loading = Stopwatch.StartNew();
                ProviderOperationOutcome slow = page.Execute(CommandIntent.Navigate, address, null, Cut(Budget),
                    CancellationToken.None);
                loading.Stop();
                int during = frames.Frames() - before;
                _output.WriteLine("the slow navigation reached Load after " + loading.ElapsedMilliseconds.ToString(
                    CultureInfo.InvariantCulture) + " ms with " + during.ToString(CultureInfo.InvariantCulture)
                    + " frames handed over while it loaded");
                Assert.Equal(ProviderOperationStatus.Completed, slow.Status);
                Assert.True(loading.Elapsed >= SlowLoad - TimeSpan.FromMilliseconds(100), "the navigation reached"
                    + " Load after " + loading.ElapsedMilliseconds + " ms, so it was not slow");
                Assert.True(during >= 2, "only " + during + " frames were handed over while the page loaded, so"
                    + " the cast did not keep running through the navigation: " + frames.Describe());
                Assert.True(frames.AwaitAdmitted(2, RestartWatch), "no restarted cast's first frame took a point"
                    + " after the slow Load; " + frames.Describe());
                Thread.Sleep(RepaintHold);
                Assert.Equal(2L, frames.Admitted);
            });
        }

        //◆ Scope:
        //◆   Covers:     The page paints a loading colour until Load and the loaded colour in its load handler. A
        //◆               loading frame queued from before the restart does not take the restart's point; the
        //◆               restarted cast's first frame does.
        //◆   Excludes:   A late callback of the old cast beside the first new frame. The provider dispatches cast
        //◆               callbacks one at a time, so that order needs the ingress unit's own case.
        [Fact]
        public void ChromeProvider_GivesTheRestartPointToTheRestartedCastsFirstFrame_NotToALoadingFrameQueuedBeforeIt()
        {
            SlowCase((page, frames, address) =>
            {
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, address, null,
                    Cut(Budget), CancellationToken.None).Status);
                Assert.True(frames.AwaitAdmitted(2, RestartWatch), "no restarted cast's first frame took a point"
                    + " after the slow Load; " + frames.Describe());
                AssertShows(page, frames.Offered(2), PageFill, "the frame that took the restart's point", LoadingFill);
            });
        }

        //◆ Scope:
        //◆   Covers:     A second cross-document navigation on the same page, with the first document's admitted and
        //◆               waiting frames still in custody, gets its own restart and point, and that frame shows the
        //◆               second document.
        //◆   Excludes:   Same-document changes and more than two documents.
        [Fact]
        public void ChromeProvider_RestartsTheCastAgain_AfterASecondCrossDocumentNavigation_WithTheFirstDocumentsFramesHeld()
        {
            RestartCase((provider, page, frames) =>
            {
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    RepaintingPage(PageFill), null, Cut(Budget), CancellationToken.None).Status);
                Assert.True(frames.AwaitAdmitted(2, RestartWatch), "the first document's restarted cast got no"
                    + " point; " + frames.Describe());
                int waiting = frames.Frames();
                Assert.True(Within(() => frames.Frames() > waiting), "the first document handed over no frame to"
                    + " wait in custody: " + frames.Describe());
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    RepaintingPage(OtherFill), null, Cut(Budget), CancellationToken.None).Status);
                Assert.True(frames.AwaitAdmitted(3, RestartWatch), "the second document's restarted cast got no"
                    + " point; " + frames.Describe());
                Thread.Sleep(RepaintHold);
                Assert.Equal(3L, frames.Admitted);
                Assert.NotNull(frames.Offered(2));
                AssertShows(page, frames.Offered(3), OtherFill, "the second document's restarted first frame",
                    PageFill);
            });
        }

        //◆ Scope:
        //◆   Covers:     Navigate returns Completed while the restart's stop reply is held on the restart's own
        //◆               thread; that cut then lapses before the stop is confirmed.
        //◆   Excludes:   The session's own decision, which is the lifecycle's.
        [Fact]
        public void ChromeProvider_ReturnsTheNavigationCompleted_WhileItsRestartIsHeldPastTheNavigationsCut()
        {
            UnconfirmedStopCourse(true);
        }

        //◆ Scope:
        //◆   Covers:     The navigation's cut lapses while the restart's stop reply is outstanding: one unconfirmed
        //◆               cast report, and no start, so the repainting page hands over no later frame.
        [Fact]
        public void ChromeProvider_ReportsTheCastUnconfirmed_AndSendsNoStart_WhenTheRestartsStopIsNotConfirmed()
        {
            UnconfirmedStopCourse(false);
        }

        //◆ Scope:
        //◆   Covers:     The navigation's cut lapses while the restart's start reply is outstanding: one unconfirmed
        //◆               cast report, and retirement still joins.
        [Fact]
        public void ChromeProvider_ReportsTheCastUnconfirmed_WhenTheRestartsStartIsNotConfirmed()
        {
            ClockedCase((provider, launcher, clock, ingress, page) =>
            {
                Func<bool> reached = AtRestartTimer(clock, 2, () => clock.Jump(TimeSpan.FromHours(1)));
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    RepaintingPage(PageFill), null, clock.Cut(Budget), CancellationToken.None).Status);
                Assert.True(Within(reached), "the provider armed no second timer inside its restart course, so no"
                    + " restart start was awaited: " + ingress.Describe());
                AssertUnconfirmedCast(AwaitStage(ingress, "restart-start-unconfirmed"));
                Assert.Single(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
            });
        }

        //◆ Scope:
        //◆   Covers:     Retirement is asked while the restart's stop reply is held. It stays unfinished until the
        //◆               restart returns, then joins, and the cast is never started after the close.
        [Fact]
        public void ChromeProvider_SendsNoStartAfterClose_AndRetires_WhenRetirementMeetsTheRestartsLateStopReply()
        {
            var held = new Hold();
            int atRelease = -1;
            ClockedCase((provider, launcher, clock, ingress, page) =>
            {
                AtRestartTimer(clock, 1, () => held.Enter(CancellationToken.None, false));
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    RepaintingPage(PageFill), null, clock.Cut(Budget), CancellationToken.None).Status);
                held.AwaitEntered(() => "no restart stop was awaited: " + ingress.Describe());
                ProviderCloseOutcome early = provider.Retire(null, null, clock.Cut(TimeSpan.FromSeconds(3)),
                    CancellationToken.None);
                Assert.NotEqual(ProviderStatus.Done, early.Status);
                atRelease = ingress.Events().Length;
                held.Release();
            }, held, ingress =>
            {
                Assert.True(atRelease >= 0, "the case never released the restart");
                Assert.DoesNotContain(ingress.Events().Skip(atRelease), each => each.Kind == FrameEventKind.Frame);
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the stop on the restart's thread and lapse the cut only after Navigate returned.
        //◇   Because:    Navigate's answer is then fixed while its restart is outstanding; a restart awaited inside
        //◇               Navigate would hold Navigate too.
        private void UnconfirmedStopCourse(bool holdPastTheCut)
        {
            var held = new Hold();
            ClockedCase((provider, launcher, clock, ingress, page) =>
            {
                Func<bool> reached = AtRestartTimer(clock, 1, () =>
                {
                    if (holdPastTheCut) held.Enter(CancellationToken.None, false);
                    else clock.Jump(TimeSpan.FromHours(1));
                });
                var navigation = new Background<ProviderOperationOutcome>(() => page.Execute(CommandIntent.Navigate,
                    RepaintingPage(PageFill), null, clock.Cut(Budget), CancellationToken.None));
                if (holdPastTheCut)
                {
                    held.AwaitEntered(() => "no restart stop was awaited: " + ingress.Describe());
                    ProviderOperationOutcome returned = navigation.Result();
                    Assert.Equal(ProviderOperationStatus.Completed, returned.Status);
                    clock.Jump(TimeSpan.FromHours(1));
                    held.Release();
                }
                else
                {
                    Assert.Equal(ProviderOperationStatus.Completed, navigation.Result().Status);
                    Assert.True(Within(reached), "the provider armed no timer inside its restart course, so no restart"
                        + " stop was awaited: " + ingress.Describe());
                }
                FrameEvent report = AwaitStage(ingress, "restart-stop-unconfirmed");
                AssertUnconfirmedCast(report);
                int at = Array.IndexOf(ingress.Events(), report);
                Thread.Sleep(RepaintHold);
                Assert.DoesNotContain(ingress.Events().Skip(at + 1), each => each.Kind == FrameEventKind.Frame);
                Assert.Single(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
            }, held);
        }

        //◆ Invariant:    Retain the case's own failure if cleanup also fails. The provider retires before the stream.
        private void RestartCase(Action<ChromeProvider, IProviderPage, ObservedFrameStream> body)
        {
            Exception failure = null;
            using (var launcher = new JobLaunchedChrome())
            {
                var observation = new ScriptedHostObservation(TimeProvider.System);
                ObservedFrameStream frames = null;
                ChromeProvider provider = null;
                try
                {
                    frames = new ObservedFrameStream(CastBinding, CastBounds);
                    provider = new ChromeProvider(launcher, observation, frames, TimeProvider.System);
                    IProviderPage page = Opened(provider, launcher);
                    Assert.Equal(ProviderStatus.Done, page.Subscribe(CastBounds, Session, Cut(Budget),
                        CancellationToken.None).Status);
                    Assert.True(frames.AwaitAdmitted(1, RestartWatch), "the cast's first frame took no point: "
                        + frames.Describe());
                    body(provider, page, frames);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    if (provider != null)
                        try { RetiredWithAccountedCleanup(provider, launcher); }
                        catch (Exception cleanup) { failure = Joined(failure, cleanup); }
                    if (frames != null)
                        try { frames.Retire(observation.Now()); }
                        catch (Exception cleanup) { failure = Joined(failure, cleanup); }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        //◆ Invariant:    The image answer is late by SlowLoad, so Load waits for it while the page keeps painting.
        private void SlowCase(Action<IProviderPage, ObservedFrameStream, string> body)
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/slow", new LoopbackHttpAnswer(200, SlowPageBody(), "text/html; charset=utf-8"));
                server.Answer("/late.png", new LoopbackHttpAnswer(200, "late", "image/png", SlowLoad));
                RestartCase((provider, page, frames) => body(page, frames, server.Origin + "/slow"));
            }
        }

        //◆ Invariant:    Retain the case's own failure if cleanup also fails. Every hold is released before
        //◆               retirement; the retired check runs only after a clean retirement.
        private void ClockedCase(Action<ChromeProvider, JobLaunchedChrome, HookedSystemClock, RecordingIngress,
            IProviderPage> body, Hold held, Action<RecordingIngress> retired = null)
        {
            Exception failure = null;
            var ingress = new RecordingIngress();
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress,
                    clock);
                try
                {
                    IProviderPage page = Opened(provider, launcher);
                    Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, clock.Cut(Budget),
                        CancellationToken.None).Status);
                    AssertFrameForSession(ingress.AwaitFrame());
                    body(provider, launcher, clock, ingress, page);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    clock.AtNextTimer(null);
                    held.Release();
                    try { RetiredWithAccountedCleanup(provider, launcher, clock.Cut(Budget), clock); }
                    catch (Exception cleanup) { failure = Joined(failure, cleanup); }
                }
            }
            if (failure == null && retired != null)
            {
                try { retired(ingress); }
                catch (Exception after) { failure = after; }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private void ClockedCase(Action<ChromeProvider, JobLaunchedChrome, HookedSystemClock, RecordingIngress,
            IProviderPage> body)
        {
            ClockedCase(body, new Hold());
        }

        private static Exception Joined(Exception first, Exception next)
        {
            return first == null ? next : new AggregateException("the case and its cleanup failed", first, next);
        }

        //◆ Invariant:    Act once, at the given timer armed with the restart course on the stack; re-arm past every
        //◆               other timer.
        private static Func<bool> AtRestartTimer(HookedSystemClock clock, int timer, Action act)
        {
            int seen = 0;
            int reached = 0;
            Action hook = null;
            hook = () =>
            {
                if (Environment.StackTrace.Contains(RestartCourse) && ++seen == timer)
                {
                    Interlocked.Exchange(ref reached, 1);
                    act();
                }
                else clock.AtNextTimer(hook);
            };
            clock.AtNextTimer(hook);
            return () => Volatile.Read(ref reached) == 1;
        }

        private static FrameEvent AwaitStage(RecordingIngress ingress, string stage)
        {
            FrameEvent found = null;
            Assert.True(Within(() =>
            {
                found = ingress.Events().FirstOrDefault(each => each.Kind == FrameEventKind.Degradation
                    && each.DegradationStage == stage);
                return found != null;
            }), "no " + stage + " report reached ingress; " + ingress.Describe());
            return found;
        }

        //◆ Invariant:    The same typed shape as an unconfirmed subscribe: provider stage, unknown count and extent.
        private static void AssertUnconfirmedCast(FrameEvent report)
        {
            Assert.Equal(FrameEventKind.Degradation, report.Kind);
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
        }

        //◆ Invariant:    The middle of the offered picture is nearer the page's fill than a blank page and every
        //◆               named other fill.
        private void AssertShows(IProviderPage page, FrameOffer offer, int[] fill, string label, params int[][] others)
        {
            Assert.True(offer != null, label + " was never offered");
            DeliveredPicture picture = ReadPicture(page, Convert.ToBase64String(offer.Jpeg.ToArray()));
            string seen = label + " (sequence " + offer.Sequence.ToString(CultureInfo.InvariantCulture) + ") is "
                + picture.Width.ToString(CultureInfo.InvariantCulture) + "x"
                + picture.Height.ToString(CultureInfo.InvariantCulture) + " mean " + Rgb(picture.Mean)
                + ", not the page's " + Rgb(fill);
            Assert.True(Nearer(picture.Mean, fill, BlankWhite) && Nearer(picture.Mean, fill, BlankBlack), seen);
            foreach (int[] other in others) Assert.True(Nearer(picture.Mean, fill, other), seen);
        }

        //◆ Invariant:    A full fill with a 16-pixel square in the top-left corner that moves every 30 ms. The cast
        //◆               keeps sending frames; the middle of each frame stays the fill.
        private static string RepaintingPage(int[] fill)
        {
            string html = "<style>html,body{margin:0;height:100%;overflow:hidden;background:" + Rgb(fill) + "}"
                + "#tick{position:fixed;left:0;top:0;width:16px;height:16px;background:#000}</style>"
                + "<div id='tick'></div><script>var t=document.getElementById('tick'),n=0;"
                + "setInterval(function(){n++;t.style.left=(n%2?16:0)+'px';},30)</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ Invariant:    Paint the loading fill with the moving square until the load event, then the page fill. The
        //◆               late image holds Load.
        private static string SlowPageBody()
        {
            return "<!doctype html><style>html,body{margin:0;height:100%;overflow:hidden;background:"
                + Rgb(LoadingFill) + "}#tick{position:fixed;left:0;top:0;width:16px;height:16px;background:#000}"
                + "#late{position:fixed;left:-9999px;top:0}</style><div id='tick'></div>"
                + "<script>var t=document.getElementById('tick'),n=0;"
                + "setInterval(function(){n++;t.style.left=(n%2?16:0)+'px';},30);"
                + "addEventListener('load',function(){document.body.style.background='" + Rgb(PageFill) + "';"
                + "document.documentElement.style.background='" + Rgb(PageFill) + "';});</script>"
                + "<img id='late' src='/late.png'>";
        }
    }
}
