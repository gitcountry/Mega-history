//◆ Scope: Checks which loss boundaries the shipped default evidence policy turns into footage windows.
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
    //◆ Scope:
    //◆   Covers:     The shipped default settings file resolved by the real settings box, then real Capture, frame
    //◆               pool, JPEG rules, Record and Review. The case offers the frames.
    //◆   Excludes:   A native browser, a real loss stimulus, job formation and encoding.
    public sealed class ShippedLossFootagePolicyCooperationTest
    {
        //◆ BoundInference:
        //◆   From:       Windows read back from the real Evidence stream and the public overview.
        //◆   Warrants:   Under the shipped default, a loss-attributed command and an original execution-level loss
        //◆               each record a required InterruptionOrBoundaryLoss window over frames retained before that
        //◆               loss. A planned own closure and a normal end record none.
        //◆   LeavesOpen: Whether a real browser or driver loss reaches these calls, and the encoded video.
        [Fact]
        public void ShippedDefault_RecordsLossWindowsFromFramesRetainedBeforeTheLoss_AndNoneForAnOwnClosure()
        {
            ImmutableArray<byte> jpeg = TestJpeg();
            var course = new ReadSelectionRecordCourse("shipped-loss-footage");
            course.Run(c =>
            {
                PolicyResolutionResult resolved = EvidenceSettingsBox.Create(
                        new EvidenceSettingsOptions(ShippedDefault(), c.Clock))
                    .ResolvePolicy(new PolicyResolutionRequest(EvidenceSettingsSchema.Current, c.Cut()),
                        CancellationToken.None);
                Assert.Equal(PolicyResolutionStatus.Resolved, resolved.Status);
                ActivationSnapshot activation = c.Activation(new FrozenPolicyResolution(FrozenPolicyKind.Resolved,
                    resolved.Digest, resolved.Terms, InvalidSettingsReason.None));

                ExecutionFactsOffer record = c.Records();
                Assert.Equal(RecordOpenStatus.Opened, c.Open(record).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    record.Commands.Activate(activation, c.Cut(), CancellationToken.None).Status);
                LifecycleFact originalLoss = Boundary(c, "life-chrome-exit", OwnClosureScope.None, 220000000L);
                LifecycleFact ownClosure = Boundary(c, "life-own-chrome-exit", OwnClosureScope.Session, 230000000L);
                foreach (LifecycleFact fact in new[] { originalLoss, ownClosure })
                    Assert.Equal(FactWriteStatus.Committed, record.Commands.RecordLifecycle(fact, null, c.Cut(),
                        CancellationToken.None).Status);
                var stream = new OfferingFrameStream();
                CaptureOffer capture = CaptureBox.Create(new CaptureOptions(c.Root, c.Clock), record.Capture,
                    stream, new LocalHostObservation(), new LocalOwnedProcessRead(),
                    EvidenceBytesBox.CreateJpegRules());
                var session = new SessionRef(c.Binding.ExecutionId, "loss-session", 1);
                var lost = new CommandReference(c.Binding.ExecutionId, "lost-command", 1L);
                var cutoff = c.Observed(240000000L);
                var terminal = new TerminalSnapshot("loss-terminal", TerminalOutcome.Failed, 1L, 1L, cutoff,
                    new TerminalBasis(BasisKind.Lifecycle, originalLoss.Identity));
                bool retired = false;
                CaptureAnswer commandEnd, executionLoss, closure, ending;
                CaptureClosure closed;
                try
                {
                    Assert.Equal(CaptureStanding.Started,
                        capture.Control.StartCapture(activation, c.Cut(), c.Cut(), CancellationToken.None).Standing);
                    Assert.Equal(CaptureStanding.Protected, capture.Control.RecordCommandBoundary(lost,
                        BoundaryPhase.Start, null, false, c.Observed(200000000L), c.Cut(),
                        CancellationToken.None).Standing);
                    Assert.Equal(SinkAnswer.Accepted, stream.Offer(new FrameOffer(FrameOfferKind.Frame,
                        c.Binding.ExecutionId, session, jpeg, 16, 16, c.Observed(205000000L), 1L)));
                    //◇ CiteReliedOnFact:
                    //◇   Source:     AuthoredLineExecution.Trigger.
                    //◇   Fact:       An unsuccessful command with a positive loss sequence asks for this class.
                    commandEnd = capture.Control.RecordCommandBoundary(lost, BoundaryPhase.EndFailed,
                        TriggerClass.InterruptionOrBoundaryLoss, false, c.Observed(210000000L), c.Cut(),
                        CancellationToken.None);
                    Assert.Equal(SinkAnswer.Accepted, stream.Offer(new FrameOffer(FrameOfferKind.Frame,
                        c.Binding.ExecutionId, session, jpeg, 16, 16, c.Observed(215000000L), 2L)));
                    executionLoss = capture.Control.RecordExecutionBoundary(originalLoss, c.Cut(),
                        CancellationToken.None);
                    Assert.Equal(SinkAnswer.Accepted, stream.Offer(new FrameOffer(FrameOfferKind.Frame,
                        c.Binding.ExecutionId, session, jpeg, 16, 16, c.Observed(225000000L), 3L)));
                    closure = capture.Control.RecordExecutionBoundary(ownClosure, c.Cut(), CancellationToken.None);
                    ending = capture.Control.RecordExecutionBoundary(new LifecycleFact("life-normal-end",
                        LifecycleFactKind.NormalEnd, BoundaryKind.None, BoundaryObservationKind.None,
                        ObservedEffect.None, TerminalDeliveryStanding.None, null, null, null, c.Observed(235000000L),
                        null, null, OwnClosureScope.Execution, null, null, 0), c.Cut(), CancellationToken.None);
                    Assert.Equal(CaptureStanding.StopRequested, capture.Control.StopCaptureSources(cutoff).Standing);
                    CaptureAnswer retire = capture.Control.RetireCapture(terminal, cutoff, c.Cut(),
                        CancellationToken.None);
                    Assert.Equal(CaptureStanding.Retired, retire.Standing);
                    retired = true;
                    closed = retire.Closure;
                }
                finally
                {
                    if (!retired)
                    {
                        try { capture.Control.StopCaptureSources(cutoff); } catch { }
                        try { capture.Control.RetireCapture(terminal, cutoff, c.Cut(), CancellationToken.None); }
                        catch { }
                    }
                }

                Assert.True(commandEnd.Standing == CaptureStanding.Recorded,
                    "the loss-attributed command answered " + commandEnd.Standing + ": " + commandEnd.Reason);
                Assert.True(executionLoss.Standing == CaptureStanding.Recorded,
                    "the original execution-level loss answered " + executionLoss.Standing + ": "
                    + executionLoss.Reason);
                Assert.Equal(CaptureStanding.Refused, closure.Standing);
                Assert.Equal(CaptureStanding.Refused, ending.Standing);

                RecordCloseAnswer recordClosed = record.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(recordClosed.CommandsClosed && recordClosed.EvidenceClosed);
                WindowFact[] windows = Windows(c, record);
                Assert.Equal(2, windows.Length);
                Assert.Equal<string>(windows.Select(window => window.WindowId).OrderBy(id => id, StringComparer.Ordinal),
                    closed.WindowIds.OrderBy(id => id, StringComparer.Ordinal));
                foreach (WindowFact window in windows)
                {
                    Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, window.TriggerClass);
                    Assert.Equal(EvidenceSourceKind.FailureVideo, window.Obligation.Source);
                    Assert.Equal(EvidenceRequirement.Required, window.Obligation.Requirement);
                    Assert.Equal(resolved.Digest, window.ProfileDigest);
                }

                //◆ Invariant:    The command window ends at its loss with no failure tail, so it claims no later frame.
                WindowFact commandWindow = Assert.Single(windows, window => window.Command != null);
                Assert.Equal(lost.AdmissionId, commandWindow.Command.AdmissionId);
                Assert.Null(commandWindow.LifecycleFactIdentity);
                Assert.Equal(c.Observed(210000000L).ReceiptTick, commandWindow.To.ReceiptTick);
                Assert.Equal(new[] { 1L }, commandWindow.Frames.Select(frame => frame.Sequence).ToArray());

                //◆ Invariant:    The execution-level window holds the frames retained before its loss and none after.
                WindowFact lossWindow = Assert.Single(windows, window => window.Command == null);
                Assert.Equal(originalLoss.Identity, lossWindow.LifecycleFactIdentity);
                Assert.True(lossWindow.To.ReceiptTick <= originalLoss.Observed.ReceiptTick,
                    "the loss window reaches past its loss to " + lossWindow.To.ReceiptTick);
                Assert.Equal(new[] { 1L, 2L }, lossWindow.Frames.Select(frame => frame.Sequence).ToArray());

                //◆ BoundInference:
                //◆   From:       The public overview over the same bytes.
                //◆   Warrants:   The class now owes required video for its one qualifying cause and its command
                //◆               window, still pending before job formation. The own closure owes nothing.
                ReviewAnswer answer = c.Reviews(record.Read).Review.OpenReview(new OpenReviewRequest(c.Binding,
                    c.Cut()), CancellationToken.None);
                Assert.True(answer != null && answer.Status == ReviewStatus.Found,
                    "the public overview answered " + (answer == null ? "no result"
                        : answer.Status + "/" + answer.Fault + ": " + answer.Reason));
                CoverageItem video = Assert.Single(answer.Overview.Completeness.Items, item =>
                    item.Source == EvidenceSourceKind.FailureVideo
                    && item.TriggerClass == TriggerClass.InterruptionOrBoundaryLoss);
                Assert.Equal(EvidenceRequirement.Required, video.Requirement);
                Assert.Equal(2L, video.Expected);
                Assert.Equal(0L, video.Missing);
                Assert.Equal(2L, video.Pending);
                Assert.Equal(CoverageStanding.Pending, video.Standing);
            });
            Assert.False(Directory.Exists(course.OwnedRoot));
        }

        //◆ Precondition: The isolated assembly output sits under the source root that holds the shipped default.
        private static string ShippedDefault()
        {
            var folder = new DirectoryInfo(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\'));
            while (folder != null && !folder.Name.StartsWith("out-", StringComparison.Ordinal)) folder = folder.Parent;
            Assert.True(folder != null && folder.Parent != null, "no out-* folder above the test output");
            string path = Path.Combine(folder.Parent.FullName, "BuildVerification", "evidence.settings.default");
            Assert.True(File.Exists(path), "the shipped default is missing at " + path);
            return path;
        }

        private static LifecycleFact Boundary(ReadSelectionRecordCourse c, string identity, OwnClosureScope scope,
            long tick)
        {
            return new LifecycleFact(identity, LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                BoundaryObservationKind.ProcessExitObserved, ObservedEffect.Unknown, TerminalDeliveryStanding.None,
                "chrome-member", null, null, c.Observed(tick), c.Observed(tick),
                scope == OwnClosureScope.None ? null : c.Observed(tick - 1000000L), scope, null, null, 0);
        }

        private static WindowFact[] Windows(ReadSelectionRecordCourse c, ExecutionFactsOffer record)
        {
            SourceRead source = record.Read.ReadSources(c.Root, c.Binding, c.Cut(), CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, source.Status);
            Assert.Equal(RecordReadStatus.Read, record.Read.OpenEvidence(c.Root, source.Evidence,
                out IEvidenceFactReader reader, out _, out _, c.Cut(), CancellationToken.None));
            try
            {
                EvidencePage page = reader.ReadNext(64, source.Evidence.End, c.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                return page.Facts.Where(row => row.Window != null).Select(row => row.Window).ToArray();
            }
            finally
            {
                Assert.Equal(ReaderCloseStatus.Retired, reader.Close(c.Cut(), CancellationToken.None).Status);
            }
        }

        private static ImmutableArray<byte> TestJpeg()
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
