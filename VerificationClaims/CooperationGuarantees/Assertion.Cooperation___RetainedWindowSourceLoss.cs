//◆ Declares that a frame the real pool refused inside a window that kept its footage reaches public review.
//◆ Best-known arts: real owner contracts; actual producer values at the seam; durable reread before claims.
//◇ Minimal sufficiency: one real refusal and one seeded accepted encode; no browser, encoder or media launch.
using System;
using System.Collections.Immutable;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class RetainedWindowSourceLossCooperationTest
    {
        //◆ A source loss is scoped by its extent alone, so the one arrangement that can prove the join is a
        //◆ window that KEPT its footage and still overlaps a refused frame. A window left with nothing is
        //◆ already a member loss and would answer for a different reason.
        [Fact]
        public void AFrameTheRealPoolRefusedInsideARetainedWindow_ReachesThePublicAssessmentThroughTheDurableRecord()
        {
            var course = new ReadSelectionRecordCourse("retained-window-source-loss");
            course.Run(c =>
            {
                ImmutableArray<byte> jpeg = SmallJpeg();
                //◆ The byte bound admits one frame of this size and holds back no reserve, so the pool itself
                //◆ refuses the second offer of the same window. The refusal is the real participant's own
                //◆ answer at its own bound; no gap is authored here and no producer is scripted.
                var terms = new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, jpeg.Length,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 8, 4, 8, jpeg.Length, 0L,
                    TimeSpan.FromSeconds(5), 64);
                var required = new EvidenceObligation(EvidenceSourceKind.FailureVideo,
                    EvidenceRequirement.Required, TriggerClass.BlockingFailure);
                ActivationSnapshot activation = c.Activation(terms, "policy-retained-window", required);

                ExecutionFactsOffer record = c.Records();
                Assert.Equal(RecordOpenStatus.Opened, c.Open(record).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    record.Commands.Activate(activation, c.Cut(), CancellationToken.None).Status);

                var stream = new OfferingFrameStream();
                CaptureOffer capture = CaptureBox.Create(new CaptureOptions(c.Root, c.Clock), record.Capture,
                    stream, new LocalHostObservation(), new LocalOwnedProcessRead(),
                    EvidenceBytesBox.CreateJpegRules());
                var session = new SessionRef(c.Binding.ExecutionId, "retained-session", 1);
                var failure = new CommandReference(c.Binding.ExecutionId, "failure-command", 1L);
                var cutoff = c.Observed(350000000L);
                var terminal = new TerminalSnapshot("retained-terminal", TerminalOutcome.Failed, 1L, 1L, cutoff,
                    new TerminalBasis(BasisKind.Lifecycle, "retained-close"));

                SinkAnswer kept, refused;
                CaptureClosure closure;
                bool retired = false;
                try
                {
                    Assert.Equal(CaptureStanding.Started, capture.Control.StartCapture(activation, c.Cut(),
                        c.Cut(), CancellationToken.None).Standing);
                    Assert.Equal(CaptureStanding.Protected, capture.Control.RecordCommandBoundary(failure,
                        BoundaryPhase.Start, null, false, TimeSpan.FromSeconds(3), c.Observed(330000000L),
                        c.Cut(), CancellationToken.None).Standing);
                    kept = stream.Offer(new FrameOffer(FrameOfferKind.Frame, c.Binding.ExecutionId, session,
                        jpeg, 16, 16, c.Observed(335000000L), 1L));
                    refused = stream.Offer(new FrameOffer(FrameOfferKind.Frame, c.Binding.ExecutionId, session,
                        jpeg, 16, 16, c.Observed(336000000L), 2L));
                    Assert.Equal(CaptureStanding.Recorded, capture.Control.RecordCommandBoundary(failure,
                        BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, TimeSpan.FromSeconds(3),
                        c.Observed(340000000L), c.Cut(), CancellationToken.None).Standing);
                    Assert.Equal(CaptureStanding.StopRequested,
                        capture.Control.StopCaptureSources(cutoff).Standing);
                    CaptureAnswer close = capture.Control.RetireCapture(terminal, cutoff, c.Cut(),
                        CancellationToken.None);
                    Assert.Equal(CaptureStanding.Retired, close.Standing);
                    retired = true;
                    closure = close.Closure;
                }
                finally
                {
                    if (!retired)
                    {
                        capture.Control.StopCaptureSources(cutoff);
                        capture.Control.RetireCapture(terminal, cutoff, c.Cut(), CancellationToken.None);
                    }
                }

                //◆ The pool's own two answers. Nothing below means anything if these are not what happened:
                //◆ one frame retained, the next refused for want of room.
                Assert.Equal(SinkAnswer.Accepted, kept);
                Assert.Equal(SinkAnswer.OverBound, refused);

                RecordCloseAnswer closed = record.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                    "the live course did not close both streams: " + closed.Fault);

                //◆ Everything asserted from here is read back out of the closed v4 streams through the public
                //◆ record read, not kept from the live objects.
                SourceRead source = record.Read.ReadSources(c.Root, c.Binding, c.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, source.Status);
                Assert.Equal(RecordReadStatus.Read, record.Read.OpenEvidence(c.Root, source.Evidence,
                    out IEvidenceFactReader reader, out _, out _, c.Cut(), CancellationToken.None));
                EvidencePage page;
                try
                {
                    page = reader.ReadNext(32, source.Evidence.End, c.Cut(), CancellationToken.None);
                    Assert.Equal(RecordReadStatus.Read, page.Status);
                    Assert.Equal(RecordReadStatus.End, reader.ReadNext(32, source.Evidence.End, c.Cut(),
                        CancellationToken.None).Status);
                }
                finally
                {
                    Assert.Equal(ReaderCloseStatus.Retired, reader.Close(c.Cut(), CancellationToken.None).Status);
                }

                WindowFact window = Assert.Single(page.Facts.Where(row => row.Window != null)
                    .Select(row => row.Window));
                //◆ Selected by the typed origin the producer recorded, never by the opaque Source text.
                GapFact loss = Assert.Single(page.Facts.Where(row => row.Gap != null
                    && row.Gap.Origin == EvidenceSourceKind.BrowserFrames).Select(row => row.Gap));

                //◆ The window kept the frame it was given and declared no missing extent of its own, so no
                //◆ member-level absence can be what the assessment answers for below.
                Assert.Equal(EvidenceRequirement.Required, window.Obligation.Requirement);
                Assert.Equal(1L, Assert.Single(window.Frames).Sequence);
                Assert.Empty(window.Missing);
                Assert.Contains(window.WindowId, closure.WindowIds);

                //◆ The loss is the pool's own: it names no member at all, and its extent lies inside this
                //◆ window's own recorded bounds in the same clock domain -- the actual overlap the assessment
                //◆ has to find, carried by the real producer rather than arranged here.
                Assert.Null(loss.Command);
                Assert.Null(loss.WindowId);
                Assert.NotNull(loss.Extent);
                Assert.NotNull(loss.Extent.From);
                Assert.NotNull(loss.Extent.To);
                Assert.Equal(window.From.ClockDomain, loss.Extent.From.ClockDomain);
                Assert.Equal(window.From.ClockDomain, loss.Extent.To.ClockDomain);
                Assert.InRange(loss.Extent.From.ReceiptTick, window.From.ReceiptTick, window.To.ReceiptTick);
                Assert.InRange(loss.Extent.To.ReceiptTick, window.From.ReceiptTick, window.To.ReceiptTick);

                //◆ One accepted encode for this window, seeded through the real record so the video item would
                //◆ otherwise be Complete and the loss is the only thing that can move it. SEAM CONTROL ONLY:
                //◆ nothing is encoded, so it certifies no media bytes, no loss band, no freshness and no
                //◆ shipping path.
                ExecutionFactsOffer settle = c.Records();
                Assert.Equal(RecordOpenStatus.Opened, settle.Control.Open(c.Binding,
                    RecordOpenPurpose.Recovery, c.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, settle.Work.DefineRecoveredJob(
                    c.VideoJobOver("job-retained", window.WindowId), c.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, settle.Work.RecordProgress(
                    c.AcceptedProgress("job-retained"), c.Cut(), CancellationToken.None).Status);
                RecordCloseAnswer settled = settle.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(settled.CommandsClosed && settled.EvidenceClosed,
                    "the recovery course did not close both streams: " + settled.Fault);

                ReviewReadsOffer review = c.Reviews(settle.Read);
                ReviewAnswer answer = review.Review.OpenReview(new OpenReviewRequest(c.Binding, c.Cut()),
                    CancellationToken.None);
                Assert.True(answer.Status == ReviewStatus.Found, "the public overview answered "
                    + answer.Status + "/" + answer.Fault + ": " + answer.Reason);

                CoverageItem video = null;
                foreach (CoverageItem item in answer.Overview.Completeness.Items)
                    if (item.Source == EvidenceSourceKind.FailureVideo) video = item;
                Assert.NotNull(video);
                Assert.Equal(TriggerClass.BlockingFailure, video.TriggerClass);
                Assert.Equal(EvidenceRequirement.Required, video.Requirement);

                //◆ The producer's own certainty decides which answer is correct, and this case reads that
                //◆ certainty rather than demanding the stronger one: a counted refusal with an established
                //◆ source envelope is a KNOWN loss of this window's footage and must read Missing, while one
                //◆ whose source extent the producer could not establish is Unknown. No other kind belongs to
                //◆ an actual refusal, and Complete is wrong under either.
                if (loss.Kind == GapKind.Missing)
                    Assert.Equal(CoverageStanding.Missing, video.Standing);
                else if (loss.Kind == GapKind.Unknown)
                    Assert.Equal(CoverageStanding.Unknown, video.Standing);
                else
                    Assert.True(false, "the pool's own refusal was recorded as kind " + loss.Kind
                        + ", which is neither a known nor an unestablished frame loss");
                Assert.NotEqual(CoverageStanding.Complete, video.Standing);
                //◇ The overall answer is not this case's subject: this execution arranges no resource series,
                //◇ which that answer also depends on. Only "not Complete" is claimed for it.
                Assert.NotEqual(EvidenceCompleteness.Complete, answer.Overview.Completeness.Completeness);
            });
            Assert.False(Directory.Exists(course.OwnedRoot), "the course left its owned root behind");
        }

        //◆ This case's own smallest real JPEG; the pool's byte bound is set from its actual length.
        private static ImmutableArray<byte> SmallJpeg()
        {
            using (var bitmap = new Bitmap(16, 16))
            using (var encoded = new MemoryStream())
            {
                bitmap.SetPixel(8, 8, Color.White);
                bitmap.Save(encoded, ImageFormat.Jpeg);
                return ImmutableArray.Create(encoded.ToArray());
            }
        }
    }
}
