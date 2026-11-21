//◆ Scope: Checks distinct storage losses survive one durable identity and reach Review alongside retained footage.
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
        //◆ Scope:        Exercises window attribution through comparable producer loss extent, without a command or
        //◆               window ID on the loss.
        [Fact]
        public void DistinctPoolRefusalsInsideARetainedWindow_KeepBothCausesThroughOneDurableGapAndPublicAssessment()
        {
            var course = new ReadSelectionRecordCourse("retained-window-source-loss");
            course.Run(c =>
            {
                ImmutableArray<byte> jpeg = SmallJpeg();
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Set the bound to one JPEG with no reserve.
                //◇   Because:    The real frame pool retains one frame and refuses the next.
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

                SinkAnswer kept, refused, oversized;
                CaptureClosure closure;
                c.OwnCapture(capture.Control, terminal, cutoff);
                Assert.Equal(CaptureStanding.Started, capture.Control.StartCapture(activation, c.Cut(),
                    c.Cut(), CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Protected, capture.Control.RecordCommandBoundary(failure,
                    BoundaryPhase.Start, null, false, c.Observed(330000000L),
                    c.Cut(), CancellationToken.None).Standing);
                kept = stream.Offer(new FrameOffer(FrameOfferKind.Frame, c.Binding.ExecutionId, session,
                    jpeg, 16, 16, c.Observed(335000000L), 1L));
                refused = stream.Offer(new FrameOffer(FrameOfferKind.Frame, c.Binding.ExecutionId, session,
                    jpeg, 16, 16, c.Observed(336000000L), 2L));
                oversized = stream.Offer(new FrameOffer(FrameOfferKind.Frame, c.Binding.ExecutionId, session,
                    jpeg.Add(0), 16, 16, c.Observed(337000000L), 3L));
                Assert.Equal(CaptureStanding.Recorded, capture.Control.RecordCommandBoundary(failure,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false,
                    c.Observed(340000000L), c.Cut(), CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.StopRequested,
                    capture.Control.StopCaptureSources(cutoff).Standing);
                CaptureAnswer close = capture.Control.RetireCapture(terminal, cutoff, c.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, close.Standing);
                closure = close.Closure;

                Assert.Equal(SinkAnswer.Accepted, kept);
                Assert.Equal(SinkAnswer.OverBound, refused);
                Assert.Equal(SinkAnswer.OverBound, oversized);

                RecordCloseAnswer closed = record.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                    "the live course did not close both streams: " + closed.Fault);

                //◆ Precondition: Read the closed Commands/Evidence pair through the public reader.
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
                //◆ Invariant:    The typed BrowserFrames origin identifies the loss independently of opaque source
                //◆               text.
                GapFact loss = Assert.Single(page.Facts.Where(row => row.Gap != null
                    && row.Gap.Origin == EvidenceSourceKind.BrowserFrames).Select(row => row.Gap));
                Assert.Equal("gap-frames-TemporaryStorage-Ordinary", loss.Identity);
                Assert.Equal("the TemporaryStorage stage reported Full, OverBound", loss.Reason);
                Assert.Contains(loss.Identity, closure.GapIds);
                Assert.DoesNotContain(page.Facts, row => row.Gap != null
                    && row.Gap.Identity == "capture-gap-disclosure:" + loss.Identity);
                Assert.Equal(c.Observed(336000000L).ReceiptTick, loss.Extent.From.ReceiptTick);
                Assert.Equal(c.Observed(337000000L).ReceiptTick, loss.Extent.To.ReceiptTick);

                Assert.Equal(EvidenceRequirement.Required, window.Obligation.Requirement);
                Assert.Contains(window.WindowId, closure.WindowIds);
                FrameReference retained = Assert.Single(window.Frames);
                Assert.Equal(1L, retained.Sequence);

                //◆ BoundInference:
                //◆   From:       The two recorded local missing spans around the one retained point.
                //◆   Warrants:   The lead ends before the retained image; trailing uncertainty starts on it.
                //◆   LeavesOpen: The effect of varying only the local spans on Review.
                Assert.Equal(2, window.Missing.Length);
                Assert.Equal(window.From.ReceiptTick, window.Missing[0].From.ReceiptTick);
                Assert.Equal(window.To.ReceiptTick, window.Missing[1].To.ReceiptTick);
                Assert.Equal(window.Missing[0].To.ReceiptTick + 1, window.Missing[1].From.ReceiptTick);
                Assert.Equal(retained.Represented.ReceiptTick, window.Missing[1].From.ReceiptTick);

                Assert.Null(loss.Command);
                Assert.Null(loss.WindowId);
                Assert.NotNull(loss.Extent);
                Assert.NotNull(loss.Extent.From);
                Assert.NotNull(loss.Extent.To);
                Assert.Equal(window.From.ClockDomain, loss.Extent.From.ClockDomain);
                Assert.Equal(window.From.ClockDomain, loss.Extent.To.ClockDomain);
                Assert.InRange(loss.Extent.From.ReceiptTick, window.From.ReceiptTick, window.To.ReceiptTick);
                Assert.InRange(loss.Extent.To.ReceiptTick, window.From.ReceiptTick, window.To.ReceiptTick);

                //◆ Scope:
                //◆   Covers:     Seeds accepted job progress through real Record to isolate the loss effect on
                //◆               coverage.
                //◆   Excludes:   Native media, byte integrity, loss band and freshness.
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

                //◆ BoundInference:
                //◆   From:       The one producer certainty recorded in this run.
                //◆   Warrants:   The expected public standing for that branch is Missing for known loss or Unknown for
                //◆               unestablished loss. The observed item cannot be Complete.
                //◆   LeavesOpen: The outcome under the other producer certainty.
                if (loss.Kind == GapKind.Missing)
                    Assert.Equal(CoverageStanding.Missing, video.Standing);
                else if (loss.Kind == GapKind.Unknown)
                    Assert.Equal(CoverageStanding.Unknown, video.Standing);
                else
                    Assert.True(false, "the pool's own refusal was recorded as kind " + loss.Kind
                        + ", which is neither a known nor an unestablished frame loss");
                Assert.NotEqual(CoverageStanding.Complete, video.Standing);
                //◆ Scope:        Claims only overall non-completeness because the case supplies no resource series.
                Assert.NotEqual(EvidenceCompleteness.Complete, answer.Overview.Completeness.Completeness);
            });
            Assert.False(Directory.Exists(course.OwnedRoot), "the course left its owned root behind");
        }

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
