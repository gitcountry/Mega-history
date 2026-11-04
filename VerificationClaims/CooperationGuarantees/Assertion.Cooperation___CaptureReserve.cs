//◆ Exercise competition between optional stills and required windows at the real shared frame bound.
//◆ Best-known arts: matched controls; real owner contracts; durable fact assertions.
//◇ Minimal sufficiency: one pair of frame offers per leg, with no browser or encoder launch.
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
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class CaptureReserveCooperationTest
    {
        private readonly ITestOutputHelper output;

        public CaptureReserveCooperationTest(ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void OptionalVerificationStill_LeavesTheRequiredReserveForTheNextRequiredFailureWindow()
        {
            ImmutableArray<byte> jpeg;
            using (var bitmap = new Bitmap(16, 16))
            using (var encoded = new MemoryStream())
            {
                bitmap.SetPixel(8, 8, Color.White);
                bitmap.Save(encoded, ImageFormat.Jpeg);
                jpeg = ImmutableArray.Create(encoded.ToArray());
            }

            RunLeg("zero", jpeg, jpeg.Length, 8, 0, true, true, true);
            RunLeg("no-still", jpeg, jpeg.Length, 8, jpeg.Length, false, false, false);
            RunLeg("room", jpeg, 2L * jpeg.Length, 8, jpeg.Length, true, true, false);
            RunLeg("bytes", jpeg, jpeg.Length, 8, jpeg.Length, true, false, false);
            RunLeg("count", jpeg, 2L * jpeg.Length, 1, jpeg.Length, true, false, false);
        }

        private void RunLeg(string name, ImmutableArray<byte> jpeg, long byteBound, int frameBound, long reserve,
            bool verification, bool keepStill, bool full)
        {
            var course = new ReadSelectionRecordCourse("capture-reserve-" + name);
            course.Run(c =>
            {
                var terms = new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, jpeg.Length,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 4, 4, frameBound, byteBound, reserve,
                    TimeSpan.FromSeconds(5), 64);
                ActivationSnapshot activation = c.Activation(terms, "policy-reserve-" + name,
                    new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null),
                    new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                        TriggerClass.BlockingFailure));
                ExecutionFactsOffer record = c.Records();
                Assert.Equal(RecordOpenStatus.Opened, c.Open(record).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    record.Commands.Activate(activation, c.Cut(), CancellationToken.None).Status);
                var stream = new OfferingFrameStream();
                CaptureOffer capture = CaptureBox.Create(new CaptureOptions(c.Root, c.Clock), record.Capture,
                    stream, new LocalHostObservation(), new LocalOwnedProcessRead(), EvidenceBytesBox.CreateJpegRules());
                var session = new SessionRef(c.Binding.ExecutionId, "capacity-session", 1);
                var stillCommand = new CommandReference(c.Binding.ExecutionId, "still-command", 1L);
                var failureCommand = new CommandReference(c.Binding.ExecutionId, "failure-command", 2L);
                var cutoff = c.Observed(350000000L);
                var terminal = new TerminalSnapshot("capacity-terminal", TerminalOutcome.Failed, 2L, 2L, cutoff,
                    new TerminalBasis(BasisKind.Lifecycle, "capacity-close"));
                bool retired = false;
                try
                {
                    Assert.Equal(CaptureStanding.Started,
                        capture.Control.StartCapture(activation, c.Cut(), c.Cut(), CancellationToken.None).Standing);
                    Assert.Equal(CaptureStanding.Protected, capture.Control.RecordCommandBoundary(stillCommand,
                        BoundaryPhase.Start, null, verification, TimeSpan.FromSeconds(3), c.Observed(200000000L),
                        c.Cut(), CancellationToken.None).Standing);
                    Assert.Equal(SinkAnswer.Accepted, stream.Offer(new FrameOffer(FrameOfferKind.Frame,
                        c.Binding.ExecutionId, session, jpeg, 16, 16, c.Observed(205000000L), 1L)));
                    CaptureAnswer stillEnd = capture.Control.RecordCommandBoundary(stillCommand,
                        BoundaryPhase.EndSucceeded, null, verification, TimeSpan.FromSeconds(3),
                        c.Observed(210000000L), c.Cut(), CancellationToken.None);
                    Assert.Equal(keepStill ? CaptureStanding.Recorded
                        : verification ? CaptureStanding.Degraded : CaptureStanding.Started, stillEnd.Standing);
                    if (verification && !keepStill) Assert.Contains("required reserve", stillEnd.Reason);
                    Assert.Equal(CaptureStanding.Protected, capture.Control.RecordCommandBoundary(failureCommand,
                        BoundaryPhase.Start, null, false, TimeSpan.FromSeconds(3), c.Observed(330000000L),
                        c.Cut(), CancellationToken.None).Standing);
                    Assert.Equal(full ? SinkAnswer.OverBound : SinkAnswer.Accepted,
                        stream.Offer(new FrameOffer(FrameOfferKind.Frame, c.Binding.ExecutionId, session, jpeg,
                            16, 16, c.Observed(335000000L), 2L)));
                    Assert.Equal(CaptureStanding.Recorded, capture.Control.RecordCommandBoundary(failureCommand,
                        BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, TimeSpan.FromSeconds(3),
                        c.Observed(340000000L), c.Cut(), CancellationToken.None).Standing);
                    Assert.Equal(CaptureStanding.StopRequested, capture.Control.StopCaptureSources(cutoff).Standing);
                    CaptureAnswer close = capture.Control.RetireCapture(terminal, cutoff, c.Cut(),
                        CancellationToken.None);
                    Assert.Equal(CaptureStanding.Retired, close.Standing);
                    retired = true;
                    Assert.Equal(keepStill ? 1 : 0, close.Closure.StillIds.Length);
                    Assert.Single(close.Closure.WindowIds);
                }
                finally
                {
                    if (!retired)
                    {
                        capture.Control.StopCaptureSources(cutoff);
                        capture.Control.RetireCapture(terminal, cutoff, c.Cut(), CancellationToken.None);
                    }
                }

                RecordCloseAnswer closed = record.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
                SourceRead source = record.Read.ReadSources(c.Root, c.Binding, c.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, source.Status);
                Assert.Equal(RecordReadStatus.Read, record.Read.OpenEvidence(c.Root, source.Evidence,
                    out IEvidenceFactReader reader, out _, out _, c.Cut(), CancellationToken.None));
                EvidencePage page;
                try
                {
                    page = reader.ReadNext(16, source.Evidence.End, c.Cut(), CancellationToken.None);
                    Assert.Equal(RecordReadStatus.Read, page.Status);
                    Assert.Equal(RecordReadStatus.End, reader.ReadNext(16, source.Evidence.End,
                        c.Cut(), CancellationToken.None).Status);
                }
                finally
                {
                    Assert.Equal(ReaderCloseStatus.Retired, reader.Close(c.Cut(), CancellationToken.None).Status);
                }

                var stills = page.Facts.Where(row => row.Still != null).Select(row => row.Still).ToArray();
                Assert.Equal(keepStill ? 1 : 0, stills.Length);
                if (keepStill)
                {
                    Assert.Equal(EvidenceRequirement.Optional, stills[0].Obligation.Requirement);
                    Assert.Equal(1L, stills[0].Frame.Sequence);
                    AssertRetained(c, stills[0].Frame, jpeg);
                }
                WindowFact window = Assert.Single(page.Facts.Where(row => row.Window != null)).Window;
                Assert.Equal(EvidenceRequirement.Required, window.Obligation.Requirement);
                var capacityGaps = page.Facts.Where(row => row.Gap != null
                    && row.Gap.Source == nameof(EvidenceSourceKind.BrowserFrames)).ToArray();
                if (full)
                {
                    Assert.Empty(window.Frames);
                    MissingExtent missing = Assert.Single(window.Missing);
                    Assert.Equal(window.From.ReceiptTick, missing.From.ReceiptTick);
                    Assert.Equal(window.To.ReceiptTick, missing.To.ReceiptTick);
                    GapFact gap = Assert.Single(capacityGaps).Gap;
                    Assert.Contains("reported Full", gap.Reason);
                    Assert.Equal(c.Observed(335000000L).ReceiptTick, gap.Extent.From.ReceiptTick);
                    Assert.Equal(gap.Extent.From.ReceiptTick, gap.Extent.To.ReceiptTick);
                }
                else
                {
                    Assert.Empty(capacityGaps);
                    FrameReference frame = Assert.Single(window.Frames);
                    Assert.Equal(2L, frame.Sequence);
                    AssertRetained(c, frame, jpeg);
                }
                output.WriteLine("{0}: stills={1}; required frames={2}; capacity gaps={3}",
                    name, stills.Length, window.Frames.Length, capacityGaps.Length);
            });
            Assert.False(Directory.Exists(course.OwnedRoot));
        }

        private static void AssertRetained(ReadSelectionRecordCourse course, FrameReference frame,
            ImmutableArray<byte> jpeg)
        {
            string path = Path.Combine(course.RootPath, course.Binding.ExecutionId.ToLowerInvariant(),
                frame.RelativePath);
            Assert.Equal(jpeg.ToArray(), File.ReadAllBytes(path));
        }
    }
}
