//◆ Scope: Checks quiet and uncertain windows through real Capture, Record, native video and public description.
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class QuietFrameWindowCooperationTest
    {
        //◆ Scope:
        //◆   Covers:     Physical JPEG retention, an actual prior image held at protection, the closed Record pair,
        //◆               native qualification and the public coverage description for quiet and pending snapshots.
        //◆   Excludes:   Chrome delivery, decoded video pixels and later-writer publication. The case offers authored
        //◆               frames and source facts, then records the native candidate's completion itself. Coverage
        //◆               standing for an unsettled window remains outside this claim.
        [Fact]
        public void ProtectedPriorImage_EncodesQuietOrUnsettledCoverage_AndPublicReviewDisclosesTheDifference()
        {
            foreach (bool pending in new[] { false, true })
            new ReadSelectionRecordCourse("quiet-prior-window-" + pending).Run(c =>
                QueuedVideoMedia.Run(c, 300000000L, media =>
            {
                var required = new EvidenceObligation(EvidenceSourceKind.FailureVideo,
                    EvidenceRequirement.Required, TriggerClass.BlockingFailure);
                var terms = new PolicyTerms(EvidenceSettingsSchema.Current, ImmutableArray.Create(required),
                    media.Capture, media.Specification, media.Admission);
                ActivationSnapshot activation = c.Activation(new FrozenPolicyResolution(FrozenPolicyKind.Resolved,
                    QueuedVideoMedia.ProfileDigest, terms, InvalidSettingsReason.None));
                ExecutionFactsOffer record = c.Records();
                Assert.Equal(RecordOpenStatus.Opened, c.Open(record).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    record.Commands.Activate(activation, c.Cut(), CancellationToken.None).Status);
                var stream = new OfferingFrameStream();
                CaptureOffer capture = CaptureBox.Create(new CaptureOptions(c.Root, c.Clock), record.Capture,
                    stream, new LocalHostObservation(), new LocalOwnedProcessRead(), EvidenceBytesBox.CreateJpegRules());
                var failure = new CommandReference(c.Binding.ExecutionId, "quiet-failure", 1L);
                var cutoff = c.Observed(350000000L);
                var terminal = new TerminalSnapshot("quiet-terminal", TerminalOutcome.Failed, 1L, 1L, cutoff,
                    new TerminalBasis(BasisKind.Lifecycle, "quiet-close"));
                c.OwnCapture(capture.Control, terminal, cutoff);
                Assert.Equal(CaptureStanding.Started, capture.Control.StartCapture(activation, c.Cut(), c.Cut(),
                    CancellationToken.None).Standing);
                var session = new SessionRef(c.Binding.ExecutionId, "quiet-session", 1);
                ImmutableArray<byte> jpeg = ImmutableArray.Create(File.ReadAllBytes(media.FirstFramePath));
                Assert.Equal(SinkAnswer.Accepted, stream.Offer(new FrameOffer(FrameOfferKind.Frame,
                    c.Binding.ExecutionId, session, jpeg, 320, 200, c.Observed(200000000L), 3L)));
                Assert.Equal(CaptureStanding.Protected, capture.Control.RecordCommandBoundary(failure,
                    BoundaryPhase.Start, null, false, c.Observed(330000000L), c.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(SinkAnswer.Accepted, stream.Offer(new FrameOffer(FrameOfferKind.Frame,
                    c.Binding.ExecutionId, session, jpeg, 320, 200, c.Observed(500000000L), 4L)));
                stream.UnnumberedImageMayRemain = pending;
                Assert.Equal(CaptureStanding.Recorded, capture.Control.RecordCommandBoundary(failure,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, c.Observed(340000000L),
                    c.Cut(), CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.StopRequested, capture.Control.StopCaptureSources(cutoff).Standing);
                Assert.Equal(CaptureStanding.Retired, capture.Control.RetireCapture(terminal, cutoff, c.Cut(),
                    CancellationToken.None).Standing);
                RecordCloseAnswer closed = record.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
                RecordedEvidenceRead evidence = QueuedVideoMedia.ReadEvidence(c, record);
                Assert.Equal(RecordReadStatus.Read, evidence.SourceStatus);
                Assert.Equal(RecordReadStatus.Read, evidence.OpenStatus);
                Assert.Equal(ReaderCloseStatus.Retired, evidence.CloseStatus);
                WindowFact window = Assert.Single(evidence.Rows.Where(row => row.Window != null)
                    .Select(row => row.Window));
                Assert.Equal(3L, Assert.Single(window.Frames).Sequence);
                Assert.True(window.Frames[0].Represented.ReceiptTick < window.From.ReceiptTick);
                if (pending)
                {
                    var span = Assert.Single(window.Missing);
                    Assert.Equal(window.From.ReceiptTick, span.From.ReceiptTick);
                    Assert.Equal(window.To.ReceiptTick, span.To.ReceiptTick);
                    Assert.Contains("an arrived image had no number", span.Reason);
                }
                else Assert.Empty(window.Missing);
                Assert.DoesNotContain(evidence.Rows, row => row.Gap != null
                    && row.Gap.Origin == EvidenceSourceKind.BrowserFrames);
                ImmutableArray<WindowFact> windows = ImmutableArray.Create(window);
                VideoJob job = Assert.Single(CaptureBox.CreateWindowUnion().Merge(windows));
                VideoProcessingAnswer encoded = media.Encoded(media.Request(c.Binding, job, windows,
                    "quiet-attempt", c.Cut()));
                Assert.True(encoded.Status == VideoProcessingStatus.Verified,
                    encoded.Status + "/" + encoded.Pending + ": " + encoded.IrrecoverableReason);
                Assert.NotNull(encoded.VerifiedOutput);
                ExecutionFactsOffer settle = c.Records();
                Assert.Equal(RecordOpenStatus.Opened, settle.Control.Open(c.Binding, RecordOpenPurpose.Recovery,
                    c.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, settle.Work.DefineRecoveredJob(job, c.Cut(),
                    CancellationToken.None).Status);
                var artifact = new QualifiedArtifact("quiet-video", job.JobId, null, "video", VideoRules.Mp4V2RuleId,
                    "quiet.mp4", encoded.VerifiedOutput.Content, "quiet-inputs", c.Observed(510000000L));
                string output = Path.Combine(c.RootPath, c.Binding.ExecutionId.ToLowerInvariant(), "quiet.mp4");
                File.Copy(encoded.VerifiedOutput.Locator, output);
                Assert.Equal(artifact.Content.Length, new FileInfo(output).Length);
                Assert.Equal(FactWriteStatus.Committed, settle.Work.RecordProgress(new JobProgress(job.JobId,
                    "quiet-attempt", JobStanding.Completed, null, null, null, artifact, c.Observed(510000000L)),
                    c.Cut(), CancellationToken.None).Status);
                RecordCloseAnswer settled = settle.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(settled.CommandsClosed && settled.EvidenceClosed);
                ReviewAnswer answer = c.Reviews(settle.Read).Review.OpenReview(
                    new OpenReviewRequest(c.Binding, c.Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, answer.Status);
                CoverageItem video = Assert.Single(answer.Overview.Completeness.Items
                    .Where(item => item.Source == EvidenceSourceKind.FailureVideo));
                if (!pending) Assert.Equal(CoverageStanding.Complete, video.Standing);
                if (pending) Assert.Contains("an arrived image had no number", video.Reason);
                else Assert.Null(video.Reason);
                Assert.Equal(VideoRetirementStatus.Retired, media.Retire(c.Cut()));
            }));
        }
    }
}
