//◆ Scope: Checks ChromeProvider frame delivery, viewport coverage and screencast loss.
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed partial class ChromeProviderUnitTest
    {

        //◆ Scope:
        //◆   Covers:     One real sample of this session, then observed settling on a quiet page within fixture
        //◆               windows. Record quiet-window count without a new threshold.
        //◆   Excludes:   Final visual paint, native cadence promise or queue retention; this case does not decode the
        //◆               sample.
        [Fact]
        public void ChromeProvider_HandsOverASample_AndTheCastIsThenSilentAcrossItsOwnSettleWindow()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System),
                    ingress, TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderStatus.Done,
                    page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    SettlingPage(), null, Cut(Budget), CancellationToken.None).Status);

                AssertFrameForSession(ingress.AwaitFrame());

                int settled = 0;
                Assert.True(Within(() =>
                {
                    int seen = FramesHandedOver(ingress);
                    if (seen == settled && seen > 0) return true;
                    settled = seen;
                    Thread.Sleep(SettleQuietMs);
                    return false;
                }), "the page never stopped handing over samples within the watchdog: "
                    + ingress.Describe());

                FrameEvent last = LastFrameHandedOver(ingress);
                AssertFrameForSession(last);
                Assert.Equal(ScriptedHostObservation.Domain, last.Source.ClockDomain);
                Assert.False(last.Source.SourceKnown);

                Thread.Sleep(QuietObservationMs);
                int afterQuiet = FramesHandedOver(ingress);
                _output.WriteLine("settling page handed over " + settled.ToString(CultureInfo.InvariantCulture)
                    + " samples before it settled and "
                    + (afterQuiet - settled).ToString(CultureInfo.InvariantCulture) + " more in the following "
                    + QuietObservationMs.ToString(CultureInfo.InvariantCulture)
                    + " ms of a page already still; the cadence this provider was asked for is "
                    + Bounds.Cadence.TotalMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms");
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
                Assert.Equal(0, ingress.LateEnqueues);

                RetiredWithAccountedCleanup(provider, launcher);
                Assert.Equal(0, ingress.LateEnqueues);
            }
        }

        private const int SettleQuietMs = 1500;
        private const int QuietObservationMs = 3000;

        private static int FramesHandedOver(RecordingIngress ingress)
        {
            int frames = 0;
            foreach (FrameEvent each in ingress.Events())
                if (each.Kind == FrameEventKind.Frame) frames++;
            return frames;
        }

        private static FrameEvent LastFrameHandedOver(RecordingIngress ingress)
        {
            FrameEvent last = null;
            foreach (FrameEvent each in ingress.Events())
                if (each.Kind == FrameEventKind.Frame) last = each;
            Assert.NotNull(last);
            return last;
        }

        //◆ Scope:
        //◆   Covers:     After witnessed source flow and start/final paints, decode the handed-over sample and compare
        //◆               its relative color to the independent document colors. Observe bounded geometry and custody
        //◆               before reader navigation.
        //◆   Excludes:   Initial static delivery, held-frame policy or proving silence excludes unprocessed callbacks.
        //◆               The browser decodes its own output; shared encoder/decoder bias is outside this oracle.
        //◆               Frame geometry: a sample's size follows the browser's content view, which can briefly
        //◆               include a blank strip below the page just after a fresh window's first load, and a still
        //◆               page may receive no sample at the new size until it next paints.
        [Fact]
        public void ChromeProvider_HandsOverAPictureOfThePagesOwnFinalState_WhenItStopsAtAWitnessedEndState()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System),
                    ingress, TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderStatus.Done,
                    page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    TwoStatePage(), null, Cut(Budget), CancellationToken.None).Status);

                AssertFrameForSession(ingress.AwaitFrame());

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget,
                    "#stopMargin", null, Cut(Budget), CancellationToken.None).Status);

                Assert.True(Within(() =>
                    Actual(Read(page, BrowserReadKind.TextContent, "#state")) == "start"), ingress.Describe());
                int atStart = SettledCount(ingress);
                FrameEvent startSample = LastFrameHandedOver(ingress);

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget,
                    "#fill", null, Cut(Budget), CancellationToken.None).Status);
                Assert.True(Within(() =>
                    Actual(Read(page, BrowserReadKind.TextContent, "#state")) == "final"), ingress.Describe());
                //◆ Invariant:    Read the final sample after the cast settles and before the decoder navigations can
                //◆               change it.
                int atFinal = SettledCount(ingress);
                FrameEvent finalSample = LastFrameHandedOver(ingress);

                AssertFrameForSession(startSample);
                AssertFrameForSession(finalSample);
                Assert.Equal(ScriptedHostObservation.Domain, startSample.Source.ClockDomain);
                Assert.Equal(ScriptedHostObservation.Domain, finalSample.Source.ClockDomain);
                Assert.False(startSample.Source.SourceKnown);
                Assert.False(finalSample.Source.SourceKnown);
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
                Assert.Equal(0, ingress.LateEnqueues);
                _output.WriteLine("samples handed over: " + atStart.ToString(CultureInfo.InvariantCulture)
                    + " by the settled start state and "
                    + (atFinal - atStart).ToString(CultureInfo.InvariantCulture)
                    + " more after the page witnessed its final paint");

                DeliveredPicture start = ReadPicture(page, startSample.Encoded);
                DeliveredPicture final = ReadPicture(page, finalSample.Encoded);
                Assert.InRange(start.Width, 1, Bounds.MaxWidth);
                Assert.InRange(start.Height, 1, Bounds.MaxHeight);
                Assert.InRange(final.Width, 1, Bounds.MaxWidth);
                Assert.InRange(final.Height, 1, Bounds.MaxHeight);
                Assert.True(Nearer(start.Mean, StartFill, FinalFill),
                    "the sample handed over at the start state is not a picture of it: " + PictureText(start));
                Assert.True(Nearer(final.Mean, FinalFill, StartFill),
                    "the cast's last sample is not a picture of the page's witnessed final state: "
                    + PictureText(final));

                RetiredWithAccountedCleanup(provider, launcher);
                Assert.Equal(0, ingress.LateEnqueues);
            }
        }

        //◆ Invariant:    Settled means handed-over count held still for the fixture’s quiet interval, within its
        //◆               watchdog.
        private static int SettledCount(RecordingIngress ingress)
        {
            int settled = 0;
            Assert.True(Within(() =>
            {
                int seen = FramesHandedOver(ingress);
                if (seen == settled && seen > 0) return true;
                settled = seen;
                Thread.Sleep(SettleQuietMs);
                return false;
            }), "the page never stopped handing over samples within the watchdog: " + ingress.Describe());
            return settled;
        }

        //◆ Scope:
        //◆   Covers:     The first page frame after open, a distinct repaint about a second later and a
        //◆               repaint after a viewport change each show the whole configured viewport.
        //◆   Excludes:   Frames before the page's first paint; a cast cap may downscale and pad the view. A frame
        //◆               between the driver's own resize and the contents sizing during a viewport change, which
        //◆               can still be cropped.
        [Fact]
        public void ChromeProvider_CastsTheWholeViewport_FromTheFirstPageFrame_AndAfterAViewportChange()
        {
            WholeViewportCourse(false);
        }

        //◆ Scope:
        //◆   Covers:     A viewport change made before the first navigation still shows the whole changed
        //◆               viewport in the first page frame and in a later repaint.
        [Fact]
        public void ChromeProvider_CastsTheWholeChangedViewport_WhenTheViewportChangesBeforeTheFirstNavigation()
        {
            WholeViewportCourse(true);
        }

        //◆ Invariant:    Retain the original assertion if owned cleanup also fails.
        private void WholeViewportCourse(bool changeFirst)
        {
            if (Environment.GetEnvironmentVariable("MEGA_CT_TRACE_ORIGINAL") == "1")
            {
                string dir = CastTraceFiles.Root("original-" + (changeFirst ? "changed" : "default"));
                Exception traced = TracedCourse(dir, "original", 1, changeFirst, true);
                if (traced != null) ExceptionDispatchInfo.Capture(traced).Throw();
                return;
            }
            Exception failure = null;
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System),
                    ingress, TimeProvider.System);
                try
                {
                    WholeViewport(provider, launcher, ingress, changeFirst);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { RetiredWithAccountedCleanup(provider, launcher); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("cast view assertion and retirement failed", failure, cleanup); }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private CastTraceMarks _marks;
        private bool _chromeTrace;
        private string _chromeTraceEvents;
        private const string ChromeTraceCategories = "gpu.capture,viz,devtools";

        private const string PaintProbe = "JSON.stringify({timeOrigin:performance.timeOrigin,now:performance.now(),"
            + "paint:performance.getEntriesByType('paint').map(function(e){return [e.name,e.startTime];}),"
            + "nav:(function(){var n=performance.getEntriesByType('navigation')[0];return n?{start:n.startTime,"
            + "responseEnd:n.responseEnd,domInteractive:n.domInteractive,dcl:n.domContentLoadedEventEnd,"
            + "loadStart:n.loadEventStart,loadEnd:n.loadEventEnd,type:n.type}:null;})(),"
            + "vis:document.visibilityState,hidden:document.hidden,inner:innerWidth+'x'+innerHeight,"
            + "outer:outerWidth+'x'+outerHeight,dpr:devicePixelRatio,"
            + "outerText:(document.getElementById('outer')||{}).textContent,"
            + "state:(document.getElementById('state')||{}).textContent,urlLength:location.href.length})";

        private void WholeViewport(ChromeProvider provider, JobLaunchedChrome launcher, RecordingIngress ingress,
            bool changeFirst)
        {
            CastTraceMarks marks = _marks;
            if (marks != null) marks.Mark("open-begin");
            IProviderPage page = Opened(provider, launcher);
            if (marks != null) marks.Mark("open-done");
            if (marks != null && _chromeTrace)
            {
                marks.Note("chrome-trace-start", provider.ChromeTraceStart(ChromeTraceCategories));
                marks.Mark("chrome-trace-started");
            }
            if (changeFirst) Assert.Equal(ProviderOperationStatus.Completed, page.Execute(
                CommandIntent.ConfigureViewport, null, "800x500", Cut(Budget), CancellationToken.None).Status);
            if (marks != null && changeFirst) marks.Mark("viewport-done");
            int height = changeFirst ? 500 : 600;
            Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget),
                CancellationToken.None).Status);
            if (marks != null) { marks.Mark("subscribe-done"); marks.Note("job-before-navigate", launcher.ProcessSnapshot()); marks.Mark("navigate-begin"); }
            Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                FiveMarkerPage(), null, Cut(Budget), CancellationToken.None).Status);
            if (marks != null) marks.Mark("navigate-done");
            Painted(page, ingress, "white", marks);
            if (marks != null)
            {
                string afterWhite = launcher.ProcessSnapshot();
                marks.Note("job-after-white", afterWhite);
                marks.Mark("probe-begin");
                marks.Note("paint-probe", provider.TraceEvaluate(page, PaintProbe));
                marks.Mark("probe-done");
                marks.Note("job-after-white-detail", JobLaunchedChrome.ProcessDetails(afterWhite));
                marks.Mark("detail-done");
                if (_chromeTrace)
                {
                    string events;
                    marks.Note("chrome-trace-stop", provider.ChromeTraceStop(out events));
                    _chromeTraceEvents = events;
                    marks.Mark("chrome-trace-stopped");
                }
            }
            FrameEvent[] opening = Painted(page, ingress, "cyan", marks);
            FrameEvent repaint = opening.Last();
            FrameEvent changed = null;
            if (!changeFirst)
            {
                if (marks != null) marks.Mark("viewport2-begin");
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ConfigureViewport,
                    null, "800x500", Cut(Budget), CancellationToken.None).Status);
                if (marks != null) marks.Mark("viewport2-done");
                changed = Painted(page, ingress, "magenta", marks).Last();
            }
            if (marks != null) marks.Mark("readers-begin");
            AssertWholeView(FirstPageFrame(page, opening), "W", 800, height, "first page frame, 800x"
                + height.ToString(CultureInfo.InvariantCulture) + ", paint white");
            AssertWholeView(ReadMarkers(page, repaint), "C", 800, height, "last frame after the repaint, 800x"
                + height.ToString(CultureInfo.InvariantCulture) + ", paint cyan");
            if (changed != null) AssertWholeView(ReadMarkers(page, changed), "M", 800, 500,
                "last frame after the change to 800x500, paint magenta");
        }

        //◆ Scope:
        //◆   Covers:     A window-id answer that arrives only after the viewport change's cut lapsed is
        //◆               followed by no contents-size call, and the change reports expiry.
        [Fact]
        public void ChromeProvider_SendsNoContentsSize_WhenTheWindowLookupEndsAfterTheViewportChangesCutLapsed()
        {
            ContentsSizeCourse(2, "contents-window:Expired", false);
        }

        //◆ Scope:
        //◆   Covers:     A contents-size answer that arrives only after the viewport change's cut lapsed
        //◆               does not make the change report success, although the browser applied it.
        [Fact]
        public void ChromeProvider_DoesNotReportTheViewportChangeCompleted_WhenTheContentsSizeAnswerEndsAfterItsCutLapsed()
        {
            ContentsSizeCourse(3, "contents-size:Expired", true);
        }

        //◆ Invariant:    Retain the original assertion if owned cleanup also fails.
        private void ContentsSizeCourse(int timer, string code, bool applied)
        {
            Exception failure = null;
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System),
                    new RecordingIngress(), clock);
                try
                {
                    ContentsSize(provider, launcher, clock, timer, code, applied);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    clock.AtNextTimer(null);
                    try { RetiredWithAccountedCleanup(provider, launcher, clock); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("contents-size assertion and retirement failed", failure, cleanup); }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Jump the clock at the n-th timer armed inside the contents-size helper and read
        //◇               the window's outer size from the page.
        //◇   Because:    The jump lapses the cut while that call is in flight. The driver's own resize leaves the
        //◇               window exactly 800 by 500; only a received contents size adds the window furniture.
        private void ContentsSize(ChromeProvider provider, JobLaunchedChrome launcher, HookedSystemClock clock,
            int timer, string code, bool applied)
        {
            IProviderPage page = Opened(provider, launcher);
            Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                FiveMarkerPage(), null, clock.Cut(Budget), CancellationToken.None).Status);
            string before = Outer(page, clock, outer => true);
            int seen = 0;
            bool jumped = false;
            Action hook = null;
            hook = () =>
            {
                if (Environment.StackTrace.Contains("FitContents") && ++seen == timer)
                {
                    jumped = true;
                    clock.Jump(TimeSpan.FromHours(1));
                }
                else clock.AtNextTimer(hook);
            };
            clock.AtNextTimer(hook);
            ProviderOperationOutcome change = page.Execute(CommandIntent.ConfigureViewport, null, "800x500",
                clock.Cut(Budget), CancellationToken.None);
            clock.AtNextTimer(null);
            Assert.True(jumped, "the hook never reached contents-size timer " + timer.ToString(
                CultureInfo.InvariantCulture) + "; it saw " + seen.ToString(CultureInfo.InvariantCulture));
            Assert.Equal(ProviderOperationStatus.Expired, change.Status);
            Assert.Equal(code, change.ProviderCode);
            Thread.Sleep(1000);
            Func<string, bool> settled = outer =>
            {
                if (!applied) return outer == "800x500";
                string[] size = outer.Split('x');
                int width = int.Parse(size[0], CultureInfo.InvariantCulture);
                int height = int.Parse(size[1], CultureInfo.InvariantCulture);
                return width > 800 && height > 500 && height < 700;
            };
            string after = Outer(page, clock, settled);
            _output.WriteLine("outer before " + before + ", after the lapsed change " + after);
            Assert.True(settled(after), "the window's outer size after the lapsed change is " + after);
        }

        private static string Outer(IProviderPage page, HookedSystemClock clock, Func<string, bool> settled)
        {
            string outer = null;
            Within(() =>
            {
                outer = Actual(page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty), "#outer", clock.Cut(Budget), CancellationToken.None));
                return outer.Length > 0 && settled(outer);
            });
            return outer;
        }

        //◆ Invariant:    Four 40-pixel corner blocks and a 10-pixel centre mark that ignore the pointer;
        //◆               each click on the fill paints the next background and names it after two frames.
        private static string FiveMarkerPage()
        {
            const string html = "<style>html,body{margin:0;height:100%;overflow:hidden}"
                + "#fill{position:fixed;left:0;top:0;width:100%;height:100%;background:#fff}"
                + ".m{position:fixed;width:40px;height:40px;pointer-events:none}"
                + "#state,#outer{position:fixed;left:-9999px;top:0}</style><div id='fill'></div>"
                + "<div class='m' style='left:0;top:0;background:#f00'></div>"
                + "<div class='m' style='right:0;top:0;background:#0c0'></div>"
                + "<div class='m' style='left:0;bottom:0;background:#00f'></div>"
                + "<div class='m' style='right:0;bottom:0;background:#ff0'></div>"
                + "<div class='m' style='left:50%;top:50%;width:10px;height:10px;margin:-5px 0 0 -5px;"
                + "background:#000'></div><div id='state'></div><div id='outer'></div><script>"
                + "var f=document.getElementById('fill'),s=document.getElementById('state'),"
                + "o=document.getElementById('outer'),c=['white','cyan','magenta'],v=['#fff','#0ff','#f0f'],n=0;"
                + "function painted(){requestAnimationFrame(function(){requestAnimationFrame(function(){"
                + "s.textContent=c[n];});});}f.addEventListener('click',function(){n=Math.min(n+1,2);"
                + "f.style.background=v[n];painted();});painted();"
                + "setInterval(function(){o.textContent=outerWidth+'x'+outerHeight;},50);</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ Invariant:    Paint the named state (a click on the fill after the first), witness it, wait until
        //◆               the cast settles and return every frame handed over so far.
        private static FrameEvent[] Painted(IProviderPage page, RecordingIngress ingress, string state,
            CastTraceMarks marks = null)
        {
            if (marks != null && state != "white") marks.Mark(state + "-click-begin");
            if (state != "white") Assert.Equal(ProviderOperationStatus.Completed, page.Execute(
                CommandIntent.ActivateTarget, "#fill", null, Cut(Budget), CancellationToken.None).Status);
            if (marks != null && state != "white") marks.Mark(state + "-click-done");
            Assert.True(Within(() => Actual(Read(page, BrowserReadKind.TextContent, "#state")) == state),
                ingress.Describe());
            if (marks != null) marks.Mark(state + "-witnessed");
            SettledCount(ingress);
            if (marks != null) marks.Mark(state + "-settled");
            return ingress.Events().Where(each => each.Kind == FrameEventKind.Frame).ToArray();
        }

        private MarkedView FirstPageFrame(IProviderPage page, FrameEvent[] frames)
        {
            for (int at = 0; at < frames.Length && at < 12; at++)
            {
                MarkedView view = ReadMarkers(page, frames[at].Encoded);
                _output.WriteLine("frame #" + (at + 1).ToString(CultureInfo.InvariantCulture) + ": " + view.Text);
                if (_marks != null) _marks.Note("first-page-frame-read", "#" + (at + 1).ToString(CultureInfo.InvariantCulture) + " " + view.Text);
                if (view.Background == "W" && view.Boxes[0][2] >= 0) return view;
            }
            Assert.True(false, "none of the first frames shows the page");
            return null;
        }

        private MarkedView ReadMarkers(IProviderPage page, FrameEvent frame)
        {
            return ReadMarkers(page, frame.Encoded);
        }

        private MarkedView ReadMarkers(IProviderPage page, string encoded)
        {
            Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                MarkerReaderPage(encoded), null, Cut(Budget), CancellationToken.None).Status);
            string published = null;
            Assert.True(Within(() =>
            {
                published = Actual(Read(page, BrowserReadKind.TextContent, "#probe"));
                return published.Length > 0;
            }), "the marker reader published nothing");
            string[] parts = published.Split(',');
            Assert.True(parts.Length == 22, "the marker reader answered " + published);
            var read = new int[22];
            for (int at = 0; at < 22; at++)
                if (at != 2) Assert.True(int.TryParse(parts[at], NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out read[at]), "the marker reader answered " + published);
            return new MarkedView(published, read, parts[2]);
        }

        //◆ Invariant:    Decode the delivered base64 in the browser and report the frame size, the
        //◆               dominant background, each corner colour's bounding box and the centre mark's centroid.
        private static string MarkerReaderPage(string encoded)
        {
            const string head = "<style>html,body{margin:0;background:#000}</style><img id='picture'>"
                + "<div id='probe'></div><script>var i=document.getElementById('picture'),"
                + "out=document.getElementById('probe');function k(r,g,b){"
                + "if(r>170&&g<90&&b<90)return 0;if(r<90&&g>140&&b<90)return 1;if(r<90&&g<90&&b>170)return 2;"
                + "if(r>170&&g>170&&b<100)return 3;if(r<50&&g<50&&b<50)return 4;if(r>200&&g>200&&b>200)return 5;"
                + "if(r<90&&g>170&&b>170)return 6;if(r>170&&g<90&&b>170)return 7;return -1;}"
                + "i.onload=function(){try{var c=document.createElement('canvas');c.width=i.naturalWidth;"
                + "c.height=i.naturalHeight;var x=c.getContext('2d');x.drawImage(i,0,0);var w=c.width,h=c.height,"
                + "d=x.getImageData(0,0,w,h).data,box=[],count=[0,0,0,0,0,0,0,0];for(var q=0;q<4;q++)"
                + "box.push([w,h,-1,-1]);for(var y=0;y<h;y++)for(var z=0;z<w;z++){var p=(y*w+z)*4,"
                + "t=k(d[p],d[p+1],d[p+2]);if(t<0)continue;count[t]++;if(t<4){var b=box[t];"
                + "if(z<b[0])b[0]=z;if(y<b[1])b[1]=y;if(z>b[2])b[2]=z;if(y>b[3])b[3]=y;}}"
                + "var bg=['K','W','C','M'][[count[4],count[5],count[6],count[7]].indexOf(Math.max(count[4],"
                + "count[5],count[6],count[7]))],l=box[0][2]<0?0:box[0][0]+45,tp=box[0][2]<0?0:box[0][1]+45,"
                + "r=box[3][2]<0?w-1:box[3][2]-45,bt=box[3][2]<0?h-1:box[3][3]-45,sx=0,sy=0,n=0;"
                + "for(var y2=tp;y2<=bt;y2++)for(var z2=l;z2<=r;z2++){var p2=(y2*w+z2)*4;"
                + "if(k(d[p2],d[p2+1],d[p2+2])==4){sx+=z2;sy+=y2;n++;}}var a=[w,h,bg];"
                + "for(var q2=0;q2<4;q2++)a=a.concat(box[q2]);a.push(n?Math.round(sx/n*10):-1,"
                + "n?Math.round(sy/n*10):-1,n);out.textContent=a.join(',');}"
                + "catch(e){out.textContent='read-failed:'+e.message;}};"
                + "i.onerror=function(){out.textContent='decode-failed';};i.src='data:image/jpeg;base64,";
            const string tail = "';</script>";
            return "data:text/html," + Uri.EscapeDataString(head) + encoded + Uri.EscapeDataString(tail);
        }

        //◆ Invariant:    Boxes are red, green, blue and yellow as left, top, right, bottom; an absent
        //◆               colour has right -1. The centroid is in pixels.
        private sealed class MarkedView
        {
            internal MarkedView(string text, int[] read, string background)
            {
                Text = text;
                Width = read[0];
                Height = read[1];
                Background = background;
                Boxes = new int[4][];
                for (int at = 0; at < 4; at++) Boxes[at] = new[] { read[3 + 4 * at], read[4 + 4 * at],
                    read[5 + 4 * at], read[6 + 4 * at] };
                CentreX = read[19] / 10.0;
                CentreY = read[20] / 10.0;
            }
            internal string Text { get; }
            internal int Width { get; }
            internal int Height { get; }
            internal string Background { get; }
            internal int[][] Boxes { get; }
            internal double CentreX { get; }
            internal double CentreY { get; }
        }

        //◆ Invariant:    The four corner blocks bound one rectangle with the viewport's aspect, each block
        //◆               scaled with it, and the centre mark lies at its middle, each within 3 pixels.
        private void AssertWholeView(MarkedView view, string background, int width, int height, string label)
        {
            _output.WriteLine(label + ": " + view.Text);
            string why = label + " is not the whole viewport: " + view.Text;
            Assert.True(view.Width <= Bounds.MaxWidth && view.Height <= Bounds.MaxHeight, why);
            Assert.True(view.Background == background, why);
            string[] names = { "red top-left", "green top-right", "blue bottom-left", "yellow bottom-right" };
            for (int at = 0; at < 4; at++) Assert.True(view.Boxes[at][2] >= 0, names[at] + " block absent; " + why);
            int[] red = view.Boxes[0], green = view.Boxes[1], blue = view.Boxes[2], yellow = view.Boxes[3];
            double scale = (yellow[2] - red[0] + 1) / (double)width;
            Assert.True(Math.Abs(green[2] - yellow[2]) <= 3 && Math.Abs(green[1] - red[1]) <= 3, why);
            Assert.True(Math.Abs(blue[0] - red[0]) <= 3 && Math.Abs(blue[3] - yellow[3]) <= 3, why);
            Assert.True(Math.Abs(yellow[3] - red[1] + 1 - height * scale) <= 3, "aspect; " + why);
            for (int at = 0; at < 4; at++)
                Assert.True(Math.Abs(view.Boxes[at][2] - view.Boxes[at][0] + 1 - 40 * scale) <= 3
                    && Math.Abs(view.Boxes[at][3] - view.Boxes[at][1] + 1 - 40 * scale) <= 3,
                    names[at] + " block cut; " + why);
            Assert.True(Math.Abs(view.CentreX - (red[0] + yellow[2]) / 2.0) <= 3
                && Math.Abs(view.CentreY - (red[1] + yellow[3]) / 2.0) <= 3, "centre; " + why);
        }

        private static readonly int[] StartFill = { 255, 0, 0 };
        private static readonly int[] FinalFill = { 0, 0, 255 };

        private static string Rgb(int[] colour)
        {
            return "rgb(" + colour[0].ToString(CultureInfo.InvariantCulture) + ","
                + colour[1].ToString(CultureInfo.InvariantCulture) + ","
                + colour[2].ToString(CultureInfo.InvariantCulture) + ")";
        }

        private sealed class DeliveredPicture
        {
            internal DeliveredPicture(int width, int height, int[] mean)
            {
                Width = width;
                Height = height;
                Mean = mean;
            }
            internal int Width { get; }
            internal int Height { get; }
            internal int[] Mean { get; }
        }

        private DeliveredPicture ReadPicture(IProviderPage page, string encoded)
        {
            Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                PictureReaderPage(encoded), null, Cut(Budget), CancellationToken.None).Status);
            string published = null;
            Assert.True(Within(() =>
            {
                published = Actual(Read(page, BrowserReadKind.TextContent, "#probe"));
                return published.Length > 0;
            }), "the picture reader published nothing for a sample of "
                + encoded.Length.ToString(CultureInfo.InvariantCulture) + " base64 characters");
            string[] parts = published.Split(',');
            Assert.True(parts.Length == 5, "the picture reader answered " + published);
            var read = new int[5];
            for (int at = 0; at < 5; at++)
                Assert.True(int.TryParse(parts[at], NumberStyles.None, CultureInfo.InvariantCulture,
                    out read[at]), "the picture reader answered " + published);
            _output.WriteLine("delivered picture " + published + " from "
                + encoded.Length.ToString(CultureInfo.InvariantCulture) + " base64 characters");
            return new DeliveredPicture(read[0], read[1], new[] { read[2], read[3], read[4] });
        }

        private static bool Nearer(int[] mean, int[] colour, int[] other)
        {
            return Distance(mean, colour) < Distance(mean, other);
        }

        private static int Distance(int[] left, int[] right)
        {
            int total = 0;
            for (int at = 0; at < 3; at++) total += (left[at] - right[at]) * (left[at] - right[at]);
            return total;
        }

        private static string PictureText(DeliveredPicture picture)
        {
            return picture.Width.ToString(CultureInfo.InvariantCulture) + "x"
                + picture.Height.ToString(CultureInfo.InvariantCulture) + " mean " + Rgb(picture.Mean)
                + ", start " + Rgb(StartFill) + ", final " + Rgb(FinalFill);
        }

        //◆ Scope:
        //◆   Covers:     One unconfirmed reserved subscribe and a retired provider’s deliberate silence. Lapse the
        //◆               native await to take the reservation without starting cast.
        //◆   Excludes:   All unconfirmed paths, actual ingress admission or counted lost frames.
        [Fact]
        public void ChromeProvider_ReportsOneUnknownCountDegradation_WhenItsReservedSubscribeIsNotConfirmed()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, clock);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(Budget), CancellationToken.None).Status);

                bool jumped = false;
                clock.AtNextTimer(() =>
                {
                    jumped = true;
                    clock.Jump(TimeSpan.FromHours(1));
                });
                ScreencastOutcome cast = page.Subscribe(Bounds, Session, clock.Cut(NeverActionableBudget), CancellationToken.None);
                Assert.True(jumped, "the clock-jump hook never ran, so this subscribe did not lapse at its own cut");
                Assert.NotEqual(ProviderStatus.Done, cast.Status);
                Assert.Equal(1, ingress.Begins);

                FrameEvent report = Assert.Single(ingress.Events());
                Assert.Equal(FrameEventKind.Degradation, report.Kind);
                Assert.Equal("subscribe-unconfirmed", report.DegradationStage);
                Assert.Same(Session, report.Session);
                Assert.Equal("exec-1", report.ExecutionId);
                Assert.Null(report.Encoded);
                Assert.Null(report.Source);
                Assert.Equal(FrameLossStage.Provider, report.Loss.Stage);
                Assert.Equal(FrameLossGroup.Ordinary, report.Loss.Group);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Assert typed StartUnconfirmed.
                //◇   Because:    The summary omits stage text, so only the typed reason preserves it.
                Assert.Equal("Provider, StartUnconfirmed", report.Loss.Reasons.ToString());
                Assert.Equal(0, report.Loss.KnownCount);
                Assert.False(report.Loss.CountComplete);
                Assert.Equal(1, report.Loss.Reports);
                Assert.Equal(1, report.Loss.UnknownCountReports);
                Assert.Equal(0, report.Loss.KnownSourceCount);
                Assert.False(report.Loss.SourceComplete);
                Assert.Null(report.Loss.FirstSource);
                Assert.Null(report.Loss.LastSource);
                Assert.Null(report.Loss.FirstReceipt);
                Assert.Null(report.Loss.LastReceipt);

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, HiddenTargetPage(), null, clock.Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("", Actual(page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty), "#clicks", clock.Cut(Budget), CancellationToken.None)));

                RetiredWithAccountedCleanup(provider, launcher, clock.Cut(Budget), clock);
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
                Assert.Single(ingress.Events());

                ScreencastOutcome afterRetirement = page.Subscribe(Bounds, Session, clock.Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Failed, afterRetirement.Status);
                Assert.Equal(1, ingress.Begins);
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
                Assert.Single(ingress.Events());
            }
        }

        //◆ Invariant:    Enable throwing clock reads only while awaiting animated frame callbacks.
        [Fact]
        public void ChromeProvider_ReportsAFrameItCouldNotProcess_AsAProviderLoss_WhenTheClockThrowsInTheCallback()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var observation = new ScriptedHostObservation(TimeProvider.System);
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, observation, ingress, TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, AnimatedPage(), null, Cut(Budget), CancellationToken.None).Status);
                ingress.AwaitFrame();
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
                observation.ThrowOnRead = true;
                FrameEvent report;
                try
                {
                    report = ingress.AwaitDegradation();
                }
                finally
                {
                    observation.ThrowOnRead = false;
                }
                Assert.Equal(FrameEventKind.Degradation, report.Kind);
                Assert.Equal("frame-unprocessed", report.DegradationStage);
                Assert.Same(Session, report.Session);
                Assert.Null(report.Source);
                Assert.Equal(FrameLossStage.Provider, report.Loss.Stage);
                Assert.Equal(1, report.Loss.KnownCount);
                Assert.True(report.Loss.CountComplete);
                Assert.Equal(1, report.Loss.Reports);
                Assert.Equal(0, report.Loss.UnknownCountReports);
                Assert.Equal(0, ingress.LateEnqueues);
                RetiredWithAccountedCleanup(provider, launcher);
                Assert.Equal(0, ingress.LateEnqueues);
            }
        }

        [Fact]
        public void ChromeProvider_ReportsAFrameWhoseEnqueueFailed_AsAProviderLossWithNoCount()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress { ThrowOnFrames = true };
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, AnimatedPage(), null, Cut(Budget), CancellationToken.None).Status);
                FrameEvent report = ingress.AwaitDegradation();
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Frame);
                ingress.ThrowOnFrames = false;
                Assert.Equal("enqueue-failed", report.DegradationStage);
                Assert.Same(Session, report.Session);
                Assert.Null(report.Source);
                Assert.Equal(FrameLossStage.Provider, report.Loss.Stage);
                Assert.Equal(0, report.Loss.KnownCount);
                Assert.False(report.Loss.CountComplete);
                Assert.Equal(1, report.Loss.Reports);
                Assert.Equal(1, report.Loss.UnknownCountReports);
                RetiredWithAccountedCleanup(provider, launcher);
                Assert.Equal(0, ingress.LateEnqueues);
            }
        }
    }
}
