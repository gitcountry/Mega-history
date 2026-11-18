//◆ Scope: Checks the first frame after an established page's Load through the real ingress, Capture and Browser route.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    [Collection("Mega real Chrome provider")]
    public sealed class CastRestartAfterLoadCooperationTest
    {
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan RetireStep = TimeSpan.FromMilliseconds(50);
        //◆ Invariant:    A restarted cast's first frame came 8 to 33 ms after its start in 400 measured restarts. The
        //◆               bound only limits a case that never gets one.
        private static readonly TimeSpan RestartWatch = TimeSpan.FromSeconds(10);
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Score the static page by 1.5 s after establishment.
        //◇   Because:    The measured outcome is two-valued: page frames came 12 to 68 ms after Load, or none
        //◇               came within a 1.7 s hold.
        private static readonly TimeSpan PageFrameWatch = TimeSpan.FromMilliseconds(1500);
        //◇ CiteReliedOnFact:
        //◇   Source:     BuildVerification/evidence.settings.default
        //◇   Fact:       The shipped frame terms are 250 ms cadence, 960 by 600, JPEG quality 55 and 196608 bytes.
        private static readonly FrameBounds ShippedBounds = new FrameBounds(196608, 960, 600,
            TimeSpan.FromMilliseconds(250), 55);
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the real stream a one-hour cadence.
        //◇   Because:    Within a case only a cast start's own first point can then admit a frame, so the admitted
        //◇               count counts the cast starts that delivered a frame.
        private static readonly FrameBounds HourBounds = new FrameBounds(10000000, 800, 600, TimeSpan.FromHours(1), 60);
        private static readonly TimeSpan RepaintHold = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan SlowLoad = TimeSpan.FromMilliseconds(1500);
        //◆ Invariant:    The repainting page moves its square every 30 ms from its load event, so a two-second hold
        //◆               supersedes far more candidates than this. A cast silent after the restart supersedes almost
        //◆               none.
        private const long RepaintsSuperseded = 10;
        private static readonly int[] PageFill = { 0, 160, 0 };
        private static readonly int[] OtherFill = { 0, 0, 200 };
        private static readonly int[] LoadingFill = { 200, 0, 0 };
        private static readonly int[] BlankWhite = { 255, 255, 255 };
        private static readonly int[] BlankBlack = { 0, 0, 0 };

        //◆ Scope:
        //◆   Covers:     Real Chrome, Browser and ingress. After the first document loads, the restarted cast's first
        //◆               frame is admitted at once and shows the page; the repaints after it take no further point.
        //◆   Excludes:   A still, Capture and the shipped cadence value.
        //◆ Precondition: Use the declared pinned Chrome provider on the run owner's native proof route.
        [Fact]
        public void EstablishSession_GivesTheRestartedCastsFirstFrameItsOwnCadencePoint_AndKeepsTheCadenceAfterIt()
        {
            var contained = new ContainedBrowserParticipants();
            var sink = new RecordingFrameSink();
            contained.Run(participants =>
            {
                StartHourFrames(participants, sink);
                Establish(participants, RepaintingPage(PageFill));
                Assert.True(AwaitFrames(sink, 2), Frames(sink).Length + " frame(s) took a cadence point by "
                    + RestartWatch.TotalSeconds + " s after Load: no restarted cast's first frame got its own point");
                Thread.Sleep(RepaintHold);
                Assert.Equal(2, Frames(sink).Length);
                Assert.Equal(2L, participants.Browser.Frames.ReadAdmitted(participants.Binding));
                AssertShows(Frames(sink)[1], PageFill, "the restarted cast's first admitted frame");
            });
            Assert.True(contained.FrameRetirement.Discarded >= RepaintsSuperseded, "only "
                + contained.FrameRetirement.Discarded + " candidates were superseded, so the page did not keep"
                + " repainting and the cadence after the restart was not exercised");
        }

        //◆ Scope:
        //◆   Covers:     The page paints a loading colour until Load, held about 1.5 s by one late image, and the
        //◆               loaded colour in its load handler. Exactly one restart follows the Load, and its point goes to
        //◆               the restarted cast's first frame, not to a loading frame queued before it.
        //◆   Excludes:   A late callback of the old cast beside the first new frame. The provider dispatches cast
        //◆               callbacks one at a time, so that order needs the ingress unit's own case.
        //◆ Precondition: Use the declared pinned Chrome provider on the run owner's native proof route.
        [Fact]
        public void EstablishSession_GivesItsOneRestartPointToTheLoadedPage_NotToALoadingFrameQueuedBeforeIt()
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/slow", new LoopbackHttpAnswer(200, SlowPageBody(), "text/html; charset=utf-8"));
                server.Answer("/late.png", new LoopbackHttpAnswer(200, "late", "image/png", SlowLoad));
                var sink = new RecordingFrameSink();
                new ContainedBrowserParticipants().Run(participants =>
                {
                    StartHourFrames(participants, sink);
                    Stopwatch loading = Stopwatch.StartNew();
                    Establish(participants, server.Origin + "/slow");
                    loading.Stop();
                    Assert.True(loading.Elapsed >= SlowLoad - TimeSpan.FromMilliseconds(100), "the page reached Load"
                        + " after " + loading.ElapsedMilliseconds + " ms, so it was not slow");
                    Assert.True(AwaitFrames(sink, 2), "no restarted cast's first frame took a point after the slow"
                        + " Load; " + Frames(sink).Length + " frame(s) were admitted");
                    Thread.Sleep(RepaintHold);
                    Assert.Equal(2, Frames(sink).Length);
                    AssertShows(Frames(sink)[1], PageFill, "the frame that took the restart's point", LoadingFill);
                });
            }
        }

        //◆ Scope:
        //◆   Covers:     A second cross-document navigation on the same page, with the first document's frames
        //◆               still arriving and waiting in custody, gets its own restart and point, and that frame shows
        //◆               the second document.
        //◆   Excludes:   Same-document changes and more than two documents.
        //◆ Precondition: Use the declared pinned Chrome provider on the run owner's native proof route.
        [Fact]
        public void Navigate_RestartsTheCastAgain_AfterASecondCrossDocumentLoad_WithTheFirstDocumentsFramesHeld()
        {
            var sink = new RecordingFrameSink();
            new ContainedBrowserParticipants().Run(participants =>
            {
                StartHourFrames(participants, sink);
                SessionAnswer session = Establish(participants, RepaintingPage(PageFill));
                Assert.True(AwaitFrames(sink, 2), "the first document's restarted cast got no point; "
                    + Frames(sink).Length + " frame(s) were admitted");
                Thread.Sleep(RepaintHold);
                EffectFacts navigated = participants.Browser.Effects.Perform(new PerformRequest(session.Session,
                    CommandIntent.Navigate, RepaintingPage(OtherFill), null, ImmutableArray<string>.Empty,
                    participants.Attempt("navigate"), TimeSpan.FromMilliseconds(100), participants.Cut(Budget),
                    BrowserReadSelection.None), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, navigated.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, navigated.Conclusion);
                Assert.True(AwaitFrames(sink, 3), "the second document's restarted cast got no point; "
                    + Frames(sink).Length + " frame(s) were admitted");
                Thread.Sleep(RepaintHold);
                Assert.Equal(3, Frames(sink).Length);
                AssertShows(Frames(sink)[2], OtherFill, "the second document's restarted first frame", PageFill);
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Freeze a one-hour frame cadence.
        //◇   Because:    The ingress can then admit a frame during the case only at a cast start's own first point,
        //◇               so the still's frame names which start delivered it.
        private static CaptureTerms Terms()
        {
            return new CaptureTerms(TimeSpan.FromHours(1), 800, 600, 60, 4194304L, TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368L, 0L, TimeSpan.FromSeconds(5), 64);
        }

        //◆ Invariant:    A full fill whose middle holds no element; the state text sits off screen.
        private static string FilledPage()
        {
            string html = "<style>html,body{margin:0;height:100%;overflow:hidden;background:rgb(" + PageFill[0] + ","
                + PageFill[1] + "," + PageFill[2] + ")}#state{position:fixed;left:-9999px;top:0}</style>"
                + "<div id='state'>ready</div>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ Scope:
        //◆   Covers:     Real Chrome, Browser, ingress, Capture and Record. A verification row after establishment
        //◆               ends once the restarted cast's first frame has been admitted, passes, and its still is that
        //◆               frame, showing the navigated page.
        //◆   Excludes:   A row ending before any post-navigation frame, and the shipped cadence value.
        //◆ Precondition: Use the declared pinned Chrome provider on the run owner's native proof route.
        [Fact]
        public void AnEarlyVerificationStill_ShowsTheNavigatedPage_FromTheRestartedCastsFirstCadencePoint()
        {
            var course = new ReadSelectionRecordCourse("cast-restart-still");
            course.Run(c => CapturedFootageParticipants.Run(c, participants =>
            {
                ActivationSnapshot activation = c.Activation(Terms(), "policy-cast-restart-still",
                    new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required, null));
                Assert.Equal(RecordOpenStatus.Opened, c.Open(participants.Records).Status);
                Assert.Equal(FactWriteStatus.Committed, participants.Records.Commands
                    .Activate(activation, c.Cut(), CancellationToken.None).Status);
                var row = new CommandReference(c.Binding.ExecutionId, "row-check", 2L);
                ObservationTime cutoff = null;
                bool retired = false;
                EffectFacts check;
                long forwarded;
                try
                {
                    Assert.Equal(CaptureStanding.Started, participants.Capture.Control
                        .StartCapture(activation, participants.Cut(Budget), participants.Cut(Budget),
                            CancellationToken.None).Standing);
                    SessionAnswer session = participants.Browser.Sessions.EstablishSession(
                        new EstablishSessionRequest(c.Binding, participants.Scope, FilledPage(),
                            participants.Attempt("establish", 1L), participants.Cut(Budget)), CancellationToken.None);
                    Assert.Equal(SessionStatus.Established, session.Status);
                    Assert.Equal(CaptureStanding.Protected, participants.Capture.Control
                        .RecordCommandBoundary(row, BoundaryPhase.Start, null, true, participants.Now(),
                            participants.Cut(Budget), CancellationToken.None).Standing);
                    check = participants.Browser.Effects.Perform(new PerformRequest(session.Session,
                        CommandIntent.VerifyProperty, "#state", null, ImmutableArray.Create("ready"), null,
                        TimeSpan.FromMilliseconds(100), participants.Cut(Budget),
                        new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty)),
                        CancellationToken.None);
                    forwarded = AwaitForwarded(participants, 2L);
                    Assert.Equal(CaptureStanding.Recorded, participants.Capture.Control
                        .RecordCommandBoundary(row, BoundaryPhase.EndSucceeded, null, true, participants.Now(),
                            participants.Cut(Budget), CancellationToken.None).Standing);
                    cutoff = participants.Now();
                    Assert.Equal(CaptureStanding.StopRequested,
                        participants.Capture.Control.StopCaptureSources(cutoff).Standing);
                    Retired(participants, c.Binding, Ending(cutoff), cutoff);
                    retired = true;
                }
                finally
                {
                    //◆ Duty:
                    //◆   Actor:      The fixture
                    //◆   Do:         Attempt Capture retirement even when establishment or the row fails.
                    if (!retired)
                    {
                        ObservationTime last = cutoff ?? participants.Now();
                        participants.Capture.Control.StopCaptureSources(last);
                        participants.Capture.Control.RetireCapture(Ending(last), last, participants.Cut(Budget),
                            CancellationToken.None);
                    }
                }

                RecordCloseAnswer closed = participants.Records.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                    "the course did not close both streams: " + closed.Fault);
                Assert.Equal(EffectStatus.Concluded, check.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, check.Conclusion);
                StillFact still = Assert.Single(Evidence(c, participants.Records).Where(each => each.Still != null)
                    .Select(each => each.Still));
                Assert.True(still.Frame.Sequence >= 2L, "the row's still is admitted frame "
                    + still.Frame.Sequence + ", the cast's first frame from before navigation; " + forwarded
                    + " admitted frame(s) reached Capture by the row's end");
                int[] middle = Middle(File.ReadAllBytes(participants.ExecutionPath(still.Frame.RelativePath)));
                Assert.True(Shows(middle), "the row's still (frame " + still.Frame.Sequence + ") has middle "
                    + Text(middle) + ", not the navigated page's " + Text(PageFill));
            }));
        }

        //◆ Scope:
        //◆   Covers:     The product route's own establishment of a static page under the shipped frame terms: a
        //◆               frame of the loaded page reaches the frame sink. A silent cast start leaves only the frame
        //◆               from before navigation.
        //◆   Excludes:   The silent start's rate. It was 2 in 200 opens on this route before the repair, so a single
        //◆               open usually passes either way; this case is a witness, not a stress run.
        //◆ Precondition: Use the declared pinned Chrome provider on the run owner's native proof route.
        [Fact]
        public void EstablishSession_DeliversAFrameOfTheLoadedStaticPage_UnderTheShippedFrameTerms()
        {
            new ContainedBrowserParticipants().Run(participants =>
            {
                var sink = new RecordingFrameSink();
                Assert.Equal(FrameControlStatus.Started, participants.Browser.Frames.StartFrames(
                    new StartFramesRequest(participants.Binding, ShippedBounds, participants.Cut(Budget)), sink,
                    CancellationToken.None).Status);
                SessionAnswer session = participants.Browser.Sessions.EstablishSession(new EstablishSessionRequest(
                    participants.Binding, participants.Scope, FilledPage(), participants.Attempt("establish"),
                    participants.Cut(Budget)), CancellationToken.None);
                Assert.Equal(SessionStatus.Established, session.Status);
                Stopwatch since = Stopwatch.StartNew();
                bool seen = false;
                while (!seen)
                {
                    seen = sink.Offers().Any(offer => offer.Kind == FrameOfferKind.Frame
                        && Shows(Middle(offer.Jpeg.ToArray())));
                    if (seen || since.Elapsed >= PageFrameWatch) break;
                    Thread.Sleep(20);
                }
                FrameOffer[] offers = sink.Offers().Where(offer => offer.Kind == FrameOfferKind.Frame).ToArray();
                Assert.True(seen, "no frame of the loaded page reached the sink within "
                    + PageFrameWatch.TotalMilliseconds + " ms of establishment; " + offers.Length
                    + " frame(s) arrived, with middles " + string.Join(" ", offers.Select(offer =>
                        Text(Middle(offer.Jpeg.ToArray())))));
            });
        }

        //◆ BoundInference:
        //◆   From:       The count of offers Capture's sink has answered.
        //◆   Warrants:   That many admitted frames reached Capture before the row ends. A smaller count within the
        //◆               bound establishes only that they had not by then.
        private static long AwaitForwarded(CapturedFootageParticipants participants, long count)
        {
            DateTime deadline = DateTime.UtcNow + RestartWatch;
            long forwarded = participants.Stream.Forwarded;
            while (forwarded < count && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(20);
                forwarded = participants.Stream.Forwarded;
            }
            return forwarded;
        }

        private static void StartHourFrames(ContainedBrowserParticipants participants, RecordingFrameSink sink)
        {
            Assert.Equal(FrameControlStatus.Started, participants.Browser.Frames.StartFrames(
                new StartFramesRequest(participants.Binding, HourBounds, participants.Cut(Budget)), sink,
                CancellationToken.None).Status);
        }

        private static SessionAnswer Establish(ContainedBrowserParticipants participants, string location)
        {
            SessionAnswer session = participants.Browser.Sessions.EstablishSession(new EstablishSessionRequest(
                participants.Binding, participants.Scope, location, participants.Attempt("establish"),
                participants.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionStatus.Established, session.Status);
            return session;
        }

        private static FrameOffer[] Frames(RecordingFrameSink sink)
        {
            return sink.Offers().Where(offer => offer.Kind == FrameOfferKind.Frame).ToArray();
        }

        //◆ BoundInference:
        //◆   From:       True
        //◆   Warrants:   The sink was offered at least that many frames within the bound. False establishes only that
        //◆               it had not been by then.
        private static bool AwaitFrames(RecordingFrameSink sink, int count)
        {
            DateTime deadline = DateTime.UtcNow + RestartWatch;
            while (Frames(sink).Length < count)
            {
                if (DateTime.UtcNow >= deadline) return false;
                Thread.Sleep(20);
            }
            return true;
        }

        //◆ Invariant:    The middle of the offered picture is nearer the fill than a blank page and every named other.
        private static void AssertShows(FrameOffer offer, int[] fill, string label, params int[][] others)
        {
            int[] middle = Middle(offer.Jpeg.ToArray());
            string seen = label + " (sequence " + offer.Sequence + ") has middle " + Text(middle) + ", not "
                + Text(fill);
            Assert.True(Shows(middle, fill), seen);
            foreach (int[] other in others) Assert.True(Distance(middle, fill) < Distance(middle, other), seen);
        }

        //◆ Invariant:    A full fill with a 16-pixel square in the top-left corner that moves every 30 ms from the load
        //◆               event. The cast keeps sending frames; the middle of each frame stays the fill.
        private static string RepaintingPage(int[] fill)
        {
            string html = "<style>html,body{margin:0;height:100%;overflow:hidden;background:" + Text(fill) + "}"
                + "#tick{position:fixed;left:0;top:0;width:16px;height:16px;background:#000}</style>"
                + "<div id='tick'></div><script>var t=document.getElementById('tick'),n=0;"
                + "addEventListener('load',function(){setInterval(function(){n++;t.style.left=(n%2?16:0)+'px';},30);"
                + "});</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ Invariant:    Paint the loading fill with the moving square until the load event, then the page fill. The
        //◆               late image holds Load.
        private static string SlowPageBody()
        {
            return "<!doctype html><style>html,body{margin:0;height:100%;overflow:hidden;background:"
                + Text(LoadingFill) + "}#tick{position:fixed;left:0;top:0;width:16px;height:16px;background:#000}"
                + "#late{position:fixed;left:-9999px;top:0}</style><div id='tick'></div>"
                + "<script>var t=document.getElementById('tick'),n=0;"
                + "setInterval(function(){n++;t.style.left=(n%2?16:0)+'px';},30);"
                + "addEventListener('load',function(){document.body.style.background='" + Text(PageFill) + "';"
                + "document.documentElement.style.background='" + Text(PageFill) + "';});</script>"
                + "<img id='late' src='/late.png'>";
        }

        //◆ Invariant:    Average a 9 by 9 block at the middle of the decoded picture.
        private static int[] Middle(byte[] jpeg)
        {
            using (var stream = new MemoryStream(jpeg))
            using (var picture = new Bitmap(stream))
            {
                int x = picture.Width / 2;
                int y = picture.Height / 2;
                int red = 0, green = 0, blue = 0, count = 0;
                for (int dy = -4; dy <= 4; dy++)
                    for (int dx = -4; dx <= 4; dx++)
                    {
                        Color pixel = picture.GetPixel(Math.Min(Math.Max(x + dx, 0), picture.Width - 1),
                            Math.Min(Math.Max(y + dy, 0), picture.Height - 1));
                        red += pixel.R;
                        green += pixel.G;
                        blue += pixel.B;
                        count++;
                    }
                return new[] { red / count, green / count, blue / count };
            }
        }

        private static bool Shows(int[] middle)
        {
            return Shows(middle, PageFill);
        }

        private static bool Shows(int[] middle, int[] fill)
        {
            return Distance(middle, fill) < Distance(middle, BlankWhite)
                && Distance(middle, fill) < Distance(middle, BlankBlack);
        }

        private static int Distance(int[] left, int[] right)
        {
            int total = 0;
            for (int at = 0; at < 3; at++) total += (left[at] - right[at]) * (left[at] - right[at]);
            return total;
        }

        private static string Text(int[] colour)
        {
            return "rgb(" + colour[0] + "," + colour[1] + "," + colour[2] + ")";
        }

        private static TerminalSnapshot Ending(ObservationTime observed)
        {
            return new TerminalSnapshot("cast-restart-terminal", TerminalOutcome.Succeeded, 2L, 2L, observed,
                new TerminalBasis(BasisKind.Lifecycle, "cast-restart-close"));
        }

        //◆ Duty:
        //◆   Actor:      The retirement pass
        //◆   Do:         Attempt Capture retirement, retire Browser when Capture answers Owed, and retry under the same
        //◆               terminal and original cut.
        private static void Retired(CapturedFootageParticipants participants, ExecutionBinding binding,
            TerminalSnapshot ending, ObservationTime cutoff)
        {
            MonotonicCut retirement = participants.Cut(Budget);
            DateTime bound = DateTime.UtcNow + Budget;
            while (true)
            {
                CaptureAnswer answer = participants.Capture.Control.RetireCapture(ending, cutoff, retirement,
                    CancellationToken.None);
                Assert.NotNull(answer);
                if (answer.Standing == CaptureStanding.Retired) return;
                Assert.True(answer.Standing == CaptureStanding.Owed, "retirement answered " + answer.Standing + "/"
                    + answer.Fault + ": " + answer.Reason);
                participants.Browser.Sessions.RetireBrowser(new RetireBrowserRequest(binding, participants.Scope,
                    retirement), CancellationToken.None);
                Assert.True(DateTime.UtcNow < bound, "retirement stayed Owed for its whole original cut: "
                    + answer.Reason);
                Thread.Sleep(RetireStep);
            }
        }

        private static ImmutableArray<RecordedEvidence> Evidence(ReadSelectionRecordCourse course,
            ExecutionFactsOffer facts)
        {
            SourceRead sources = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, sources.Status);
            Assert.Equal(RecordReadStatus.Read, facts.Read.OpenEvidence(course.Root, sources.Evidence,
                out IEvidenceFactReader reader, out _, out _, course.Cut(), CancellationToken.None));
            var rows = ImmutableArray.CreateBuilder<RecordedEvidence>();
            try
            {
                while (true)
                {
                    EvidencePage page = reader.ReadNext(64, sources.Evidence.End, course.Cut(),
                        CancellationToken.None);
                    Assert.NotNull(page);
                    foreach (RecordedEvidence each in page.Facts) if (each != null) rows.Add(each);
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                Assert.Equal(ReaderCloseStatus.Retired, reader.Close(course.Cut(), CancellationToken.None).Status);
            }
            return rows.ToImmutable();
        }
    }
}
