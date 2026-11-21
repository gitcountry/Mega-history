//◆ Scope: Checks boundary frame availability after stop, during a deferred tail and on borrow refusal.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    public sealed partial class CaptureFactCustodyTest
    {
        //◆ Scope:        A quiet scripted selection cannot establish footage beyond the latched frame cutoff.
        [Fact]
        public void RecordExecutionBoundary_DisclosesTheSpanAfterFrameStop_WithoutShorteningTheRequestedWindow()
        {
            foreach (long stop in new[] { 0L, 10000L, 9000L, 7000L, 1000L })
            {
                var arrangement = new CaptureLifecycleArrangement("boundary-after-frame-stop-" + stop);
                arrangement.Run(() =>
                {
                    ICaptureControl control = arrangement.Capture();
                    arrangement.Rules.AnswerOnExecutionBoundary(arrangement.Window(1000L, 9000L, false));
                    arrangement.Stream.AnswerAdmitted(4L);
                    arrangement.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                        ImmutableArray.Create(arrangement.Frame(4L, 500L)), ImmutableArray<MissingExtent>.Empty));
                    Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                        CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout, EvidenceRequirement.Required)),
                        arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);
                    if (stop != 0L)
                        Assert.Equal(CaptureStanding.StopRequested,
                            control.StopCaptureSources(arrangement.Sample(stop)).Standing);
                    Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(
                        Deadline(arrangement, "deadline-after-stop", 9000L), arrangement.Cut(),
                        CancellationToken.None).Standing);
                    WindowFact window = Assert.Single(arrangement.Record.Windows);
                    Assert.Equal(1000L, window.From.ReceiptTick);
                    Assert.Equal(9000L, window.To.ReceiptTick);
                    Assert.Equal(4L, Assert.Single(window.Frames).Sequence);
                    WindowDecision selected = Assert.Single(arrangement.Pool.Selections);
                    Assert.Equal(1000L, selected.From.ReceiptTick);
                    bool shortened = stop != 0L && stop < 9000L;
                    Assert.Equal(shortened ? stop : 9000L, selected.To.ReceiptTick);
                    if (shortened)
                    {
                        MissingExtent missing = Assert.Single(window.Missing);
                        Assert.Equal(stop, missing.From.ReceiptTick);
                        Assert.Equal(9000L, missing.To.ReceiptTick);
                        Assert.Equal("frame capture stopped before this boundary window ended", missing.Reason);
                    }
                    else Assert.Empty(window.Missing);
                    Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                        arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(10000L),
                        arrangement.Cut(), CancellationToken.None).Standing);
                });
            }
        }

        [Fact]
        public void RecordExecutionBoundary_BorrowsNothing_WhenFrameStopPrecedesTheWindowOrHasNoComparableCutoff()
        {
            foreach (string shape in new[] { "before", "unknown", "foreign" })
            {
                var owner = new CaptureLifecycleArrangement("boundary-unavailable-" + shape);
                owner.Run(() =>
                {
                    ICaptureControl capture = BoundaryVideo(owner);
                    ObservationTime cutoff = shape == "unknown" ? null : shape == "before" ? owner.Sample(500L)
                        : new ObservationTime("other-domain", false, 0L, 7000L, Disposition.Unavailable,
                            default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
                    Assert.Equal(CaptureStanding.StopRequested, capture.StopCaptureSources(cutoff).Standing);
                    Assert.Equal(CaptureStanding.Recorded, capture.RecordExecutionBoundary(
                        Deadline(owner, "deadline", 9000L), owner.Cut(), CancellationToken.None).Standing);
                    WindowFact window = Assert.Single(owner.Record.Windows);
                    Assert.Empty(window.Frames);
                    Assert.Empty(owner.Pool.Selections);
                    MissingExtent missing = Assert.Single(window.Missing);
                    Assert.Equal(1000L, missing.From.ReceiptTick);
                    Assert.Equal(9000L, missing.To.ReceiptTick);
                    Assert.Equal(shape == "before" ? "frame capture stopped before this boundary window ended"
                        : "the frame cutoff was not established for this boundary window", missing.Reason);
                    Assert.Equal(CaptureStanding.Retired, capture.RetireCapture(
                        owner.Terminal(TerminalOutcome.Failed), owner.Sample(10000L), owner.Cut(),
                        CancellationToken.None).Standing);
                });
            }
        }

        [Fact]
        public void RecordExecutionBoundary_KeepsTheBorrowFailureReason_WhenTheFrameStopAlsoShortensTheWindow()
        {
            foreach (bool refuseProtection in new[] { false, true })
            {
                var owner = new CaptureLifecycleArrangement("boundary-borrow-refusal-" + refuseProtection);
                owner.Run(() =>
                {
                    ICaptureControl capture = BoundaryVideo(owner);
                    owner.Pool.AnswerSelect(null);
                    if (refuseProtection) owner.Pool.RefuseProtect();
                    Assert.Equal(CaptureStanding.StopRequested,
                        capture.StopCaptureSources(owner.Sample(7000L)).Standing);
                    Assert.Equal(CaptureStanding.Recorded, capture.RecordExecutionBoundary(
                        Deadline(owner, "deadline", 9000L), owner.Cut(), CancellationToken.None).Standing);
                    WindowFact window = Assert.Single(owner.Record.Windows);
                    Assert.Empty(window.Frames);
                    MissingExtent missing = Assert.Single(window.Missing);
                    Assert.Equal(1000L, missing.From.ReceiptTick);
                    Assert.Equal(9000L, missing.To.ReceiptTick);
                    Assert.Equal("no frame of this window could be borrowed from a standing protected extent",
                        missing.Reason);
                    if (refuseProtection) Assert.Empty(owner.Pool.Selections);
                    else Assert.Equal(7000L, Assert.Single(owner.Pool.Selections).To.ReceiptTick);
                    Assert.Equal(CaptureStanding.Retired, capture.RetireCapture(
                        owner.Terminal(TerminalOutcome.Failed), owner.Sample(10000L), owner.Cut(),
                        CancellationToken.None).Standing);
                });
            }
        }

        [Fact]
        public void RecordExecutionBoundary_LeavesAvailabilityUnchanged_WhileAnAdmittedFailureTailStillCaptures()
        {
            var owner = new CaptureLifecycleArrangement("boundary-during-tail");
            owner.Run(() =>
            {
                ICaptureControl capture = owner.Capture();
                owner.Rules.AnswerOnStart(owner.Protection(1000L, 90000000L));
                owner.Rules.AnswerOnEnd(owner.Window(1000L, 5000L, false), owner.Window(1000L, 15005000L, false));
                owner.Rules.AnswerOnExecutionBoundary(owner.Window(1000L, 9000L, false));
                owner.Stream.AnswerAdmitted(4L);
                owner.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray.Create(owner.Frame(4L, 500L)), ImmutableArray<MissingExtent>.Empty));
                Assert.Equal(CaptureStanding.Started, capture.StartCapture(owner.Activation(64,
                    TimeSpan.FromMilliseconds(1500),
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure, EvidenceRequirement.Required),
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout, EvidenceRequirement.Required)),
                    owner.Cut(), owner.Cut(), CancellationToken.None).Standing);
                CommandReference command = owner.Command("failed", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(capture, owner, command, BoundaryPhase.Start, null, false, 1500L).Standing);
                Assert.Equal(CaptureStanding.Owed,
                    Boundary(capture, owner, command, BoundaryPhase.EndFailed,
                        TriggerClass.BlockingFailure, false, 5000L).Standing);
                Assert.Equal(CaptureStanding.StopRequested, capture.StopCaptureSources(owner.Sample(6000L), true).Standing);
                Assert.Empty(owner.Stream.Cutoffs);
                Assert.Equal(CaptureStanding.Recorded, capture.RecordExecutionBoundary(
                    Deadline(owner, "deadline", 9000L), owner.Cut(), CancellationToken.None).Standing);
                WindowFact window = Assert.Single(owner.Record.Windows);
                Assert.Empty(window.Missing);
                Assert.Equal(4L, Assert.Single(window.Frames).Sequence);
                Assert.Equal(9000L, Assert.Single(owner.Pool.Selections).To.ReceiptTick);
                capture.StopCaptureSources(owner.Sample(16000000L));
                Assert.Equal(CaptureStanding.Retired, capture.RetireCapture(
                    owner.Terminal(TerminalOutcome.Failed), owner.Sample(16000000L), owner.Cut(),
                    CancellationToken.None).Standing);
            });
        }

        private static ICaptureControl BoundaryVideo(CaptureLifecycleArrangement owner)
        {
            ICaptureControl capture = owner.Capture();
            owner.Rules.AnswerOnExecutionBoundary(owner.Window(1000L, 9000L, false));
            owner.Stream.AnswerAdmitted(4L);
            owner.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                ImmutableArray.Create(owner.Frame(4L, 500L)), ImmutableArray<MissingExtent>.Empty));
            Assert.Equal(CaptureStanding.Started, capture.StartCapture(owner.Activation(64,
                CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout, EvidenceRequirement.Required)),
                owner.Cut(), owner.Cut(), CancellationToken.None).Standing);
            return capture;
        }

    }
}
