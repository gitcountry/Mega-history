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
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed partial class ChromeProviderUnitTest
    {
        //◆ Invariant:    A restarted cast's first frame came 8 to 33 ms after its start in 400 measured restarts. The
        //◆               bound only limits a case that never gets one.
        private static readonly TimeSpan RestartWatch = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan RepaintHold = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan SlowLoad = TimeSpan.FromMilliseconds(1500);
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Find the restart's waits by the provider's restart course on the stack.
        //◇   Because:    Its stop and start waits arm their timers on the course's own thread while the reply is
        //◇               outstanding, so the case can count them, hold that thread or lapse the cut exactly there.
        private const string RestartCourse = "RestartCast";
        private static readonly int[] PageFill = { 0, 160, 0 };
        private static readonly int[] LoadingFill = { 200, 0, 0 };

        //◆ Scope:
        //◆   Covers:     A navigation refused by the server does not reach Load: no restart course arms a wait, and
        //◆               no cast report is made.
        //◆   Excludes:   Frames of the browser's own error page.
        [Fact]
        public void ChromeProvider_RestartsNoCast_WhenTheNavigationFails()
        {
            string refused;
            using (var closed = new LoopbackHttpServer()) refused = closed.Origin + "/refused";
            ClockedCase((provider, launcher, clock, ingress, page) =>
            {
                Func<int> restartWaits = RestartWaits(clock);
                ProviderOperationOutcome failed = page.Execute(CommandIntent.Navigate, refused, null,
                    clock.Cut(Budget), CancellationToken.None);
                _output.WriteLine("the refused navigation answered " + failed.Status + " " + failed.ProviderCode);
                Assert.NotEqual(ProviderOperationStatus.Completed, failed.Status);
                Thread.Sleep(RepaintHold);
                Assert.Equal(0, restartWaits());
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
            });
        }

        //◆ Scope:
        //◆   Covers:     A navigation held about 1.5 s by one late image keeps casting while it loads, then runs
        //◆               exactly one restart course: one stop wait and one start wait, both after Navigate returned.
        //◆   Excludes:   Which frame takes a cadence point, which is the cooperation case's.
        [Fact]
        public void ChromeProvider_KeepsASlowNavigationsLoadingFrames_AndRestartsTheCastOnceAfterItsLoad()
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/slow", new LoopbackHttpAnswer(200, SlowPageBody(), "text/html; charset=utf-8"));
                server.Answer("/late.png", new LoopbackHttpAnswer(200, "late", "image/png", SlowLoad));
                ClockedCase((provider, launcher, clock, ingress, page) =>
                {
                    Func<int> restartWaits = RestartWaits(clock);
                    int before = Frames(ingress);
                    Stopwatch loading = Stopwatch.StartNew();
                    ProviderOperationOutcome slow = page.Execute(CommandIntent.Navigate, server.Origin + "/slow", null,
                        clock.Cut(Budget), CancellationToken.None);
                    loading.Stop();
                    int during = Frames(ingress) - before;
                    int waitsDuring = restartWaits();
                    _output.WriteLine("the slow navigation reached Load after " + loading.ElapsedMilliseconds.ToString(
                        CultureInfo.InvariantCulture) + " ms with " + during.ToString(CultureInfo.InvariantCulture)
                        + " frames handed over while it loaded");
                    Assert.Equal(ProviderOperationStatus.Completed, slow.Status);
                    Assert.True(loading.Elapsed >= SlowLoad - TimeSpan.FromMilliseconds(100), "the navigation reached"
                        + " Load after " + loading.ElapsedMilliseconds + " ms, so it was not slow");
                    Assert.True(during >= 2, "only " + during + " frames were handed over while the page loaded, so"
                        + " the cast did not keep running through the navigation: " + ingress.Describe());
                    Assert.True(Within(() => restartWaits() >= 2), "no restart course waited for a stop and a start"
                        + " after the slow Load; " + restartWaits() + " restart wait(s) were armed: "
                        + ingress.Describe());
                    Thread.Sleep(RepaintHold);
                    Assert.Equal(0, waitsDuring);
                    Assert.Equal(2, restartWaits());
                    Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
                });
            }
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

        private static int Frames(RecordingIngress ingress)
        {
            return ingress.Events().Count(each => each.Kind == FrameEventKind.Frame);
        }

        //◆ Invariant:    Count every timer armed with the restart course on the stack, and re-arm past each timer.
        private static Func<int> RestartWaits(HookedSystemClock clock)
        {
            int armed = 0;
            Action hook = null;
            hook = () =>
            {
                if (Environment.StackTrace.Contains(RestartCourse)) Interlocked.Increment(ref armed);
                clock.AtNextTimer(hook);
            };
            clock.AtNextTimer(hook);
            return () => Volatile.Read(ref armed);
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
