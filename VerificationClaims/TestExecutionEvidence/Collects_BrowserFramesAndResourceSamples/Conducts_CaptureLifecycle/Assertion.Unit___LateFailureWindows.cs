//◆ Scope: Check late command footage, still selection, cutoff and unresolved append custody.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    public sealed class LateFailureWindowsTest
    {
        private const long Start = 200000000L;
        private const long LeadInStart = 1150000000L;
        private const long Failure = 1250000000L;
        private const long TailEnd = 1265000000L;
        [Fact]
        public void LateFailure_UsesTheMovedExtentForTheStillAndItsTail()
        {
            ProveLateFailure(movable: true);
        }

        [Fact]
        public void LateFailure_RefusedMoveDisclosesTheWholeRequestedExtentAsMissing()
        {
            ProveLateFailure(movable: false);
        }

        private static void ProveLateFailure(bool movable)
        {
            var owner = new CaptureLifecycleArrangement("late-failure-frame-admission");
            owner.Run(() =>
            {
                FrameReference endingFrame = owner.Frame(42L, Failure);
                var (capture, row) = StartWait(owner, endingFrame, TimeSpan.FromMilliseconds(1500),
                    movable ? ProtectionStanding.Protected : ProtectionStanding.Refused, verification: true);

                CaptureAnswer ended = capture.RecordCommandBoundary(row, BoundaryPhase.EndFailed,
                    TriggerClass.ContinuedFailure, true, owner.Sample(Failure), owner.Cut(), CancellationToken.None);

                Assert.Equal(Failure, Assert.Single(owner.Pool.TerminalMoves).To.ReceiptTick);
                if (movable)
                {
                    Assert.Equal(CaptureStanding.Owed, ended.Standing);
                    Assert.Empty(owner.Record.Windows);
                    Assert.Equal(LeadInStart, Assert.Single(owner.Pool.Selections).From.ReceiptTick);
                    Assert.Same(endingFrame, Assert.Single(owner.Record.Stills).Frame);
                    Assert.Equal(CaptureStanding.Retired, capture.RetireCapture(owner.Terminal(TerminalOutcome.Failed),
                        owner.Sample(Failure), owner.Cut(), CancellationToken.None, owner.Sample(TailEnd)).Standing);
                    Assert.Same(endingFrame, Assert.Single(Assert.Single(owner.Record.Windows).Frames));
                }
                else
                {
                    Assert.Equal(CaptureStanding.Recorded, ended.Standing);
                    Assert.Empty(owner.Pool.Selections);
                    Assert.Empty(owner.Record.Stills);
                    Assert.NotNull(ended.StillNeed);
                    WindowFact missing = Assert.Single(owner.Record.Windows);
                    Assert.Empty(missing.Frames);
                    MissingExtent gap = Assert.Single(missing.Missing);
                    Assert.Equal(LeadInStart, gap.From.ReceiptTick);
                    Assert.Equal(TailEnd, gap.To.ReceiptTick);
                }
                WindowFact recorded = Assert.Single(owner.Record.Windows);
                Assert.Equal(LeadInStart, recorded.From.ReceiptTick);
                Assert.Equal(TailEnd, recorded.To.ReceiptTick);
                Assert.False(recorded.Clamped);
                Assert.Equal(ProtectionStanding.Selected, Assert.Single(owner.Pool.Endings));
            });
        }

        [Fact]
        public void LateFailure_WithoutATailRetriesTheExactWindowBeforeEndingTheMovedProtection()
        {
            var owner = new CaptureLifecycleArrangement("late-window-owed");
            owner.Run(() =>
            {
                FrameReference frame = owner.Frame(42L, Failure);
                var (capture, row) = StartWait(owner, frame, TimeSpan.Zero, ProtectionStanding.Protected);
                owner.Record.BusyOnceOnWindow();
                var ending = new MonotonicCut(owner.Clock.GetTimestamp(), TimeSpan.FromSeconds(30));

                Assert.Equal(CaptureStanding.Owed, capture.RecordCommandBoundary(row, BoundaryPhase.EndFailed,
                    TriggerClass.ContinuedFailure, false, owner.Sample(Failure), ending,
                    CancellationToken.None).Standing);
                WindowFact original = Assert.Single(owner.Record.Windows);
                Assert.Equal(Failure, original.To.ReceiptTick);
                Assert.Equal(LeadInStart, original.From.ReceiptTick);
                Assert.Same(frame, Assert.Single(original.Frames));
                Assert.Empty(owner.Pool.Promised);
                Assert.Equal(ProtectionStanding.Unresolved, Assert.Single(owner.Pool.Endings));

                Assert.Equal(SampleAdmissionStanding.Written, owner.Series.Admission.Admit(
                    owner.UnknownSample("following-sample", TailEnd), owner.Cut(), CancellationToken.None).Standing);

                Assert.Equal(2, owner.Record.Windows.Count);
                Assert.Same(original, owner.Record.Windows[1]);
                Assert.All(owner.Record.WindowCuts, cut => Assert.Equal(ending, cut));
                Assert.Single(owner.Pool.TerminalMoves);
                Assert.Single(owner.Pool.Selections);
                Assert.Single(owner.Pool.Promised);
                Assert.Equal(new[] { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    owner.Pool.Endings);
            });
        }

        [Fact]
        public void LateFailure_WithStableFramesBeforeSourceStopDisclosesTheTrailingGap()
        {
            var owner = new CaptureLifecycleArrangement("late-window-source-stop");
            owner.Run(() =>
            {
                long stop = Failure - TimeSpan.FromSeconds(2).Ticks;
                FrameReference frame = owner.Frame(42L, stop);
                var (capture, row) = StartWait(owner, frame, TimeSpan.Zero, ProtectionStanding.EvictionClosed);
                Assert.Equal(CaptureStanding.StopRequested, capture.StopCaptureSources(owner.Sample(stop)).Standing);

                Assert.Equal(CaptureStanding.Recorded, capture.RecordCommandBoundary(row, BoundaryPhase.EndFailed,
                    TriggerClass.ContinuedFailure, false, owner.Sample(Failure), owner.Cut(),
                    CancellationToken.None).Standing);

                Assert.Equal(stop, Assert.Single(owner.Pool.Selections).To.ReceiptTick);
                WindowFact window = Assert.Single(owner.Record.Windows);
                Assert.Same(frame, Assert.Single(window.Frames));
                MissingExtent missing = Assert.Single(window.Missing);
                Assert.Equal(stop, missing.From.ReceiptTick);
                Assert.Equal(Failure, missing.To.ReceiptTick);
                Assert.Equal(ProtectionStanding.Selected, Assert.Single(owner.Pool.Endings));
            });
        }

        private static (ICaptureControl, CommandReference) StartWait(CaptureLifecycleArrangement owner,
            FrameReference frame, TimeSpan tail, ProtectionStanding move, bool verification = false)
        {
            ICaptureControl capture = owner.Capture();
            owner.Rules.AnswerOnStart(new ProtectionSpec(owner.Derived(100000000L), TimeSpan.FromSeconds(100), true));
            owner.Rules.AnswerOnEnd(new WindowDecision(WindowDecisionKind.Window, owner.Derived(LeadInStart),
                owner.Sample(Failure), false, true), new WindowDecision(WindowDecisionKind.Window,
                owner.Derived(LeadInStart), owner.Derived(TailEnd), false, true));
            owner.Pool.AnswerReanchor(move);
            owner.Stream.AnswerAdmission(new FrameAdmissionSnapshot(42L, false));
            owner.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                ImmutableArray.Create(frame), ImmutableArray<MissingExtent>.Empty));
            var activation = owner.Activation(8, tail, CaptureLifecycleArrangement.Stills(EvidenceRequirement.Optional),
                CaptureLifecycleArrangement.Video(TriggerClass.ContinuedFailure, EvidenceRequirement.Required));
            var execution = new MonotonicCut(owner.Clock.GetTimestamp(), TimeSpan.FromMinutes(3));
            Assert.Equal(CaptureStanding.Started, capture.StartCapture(activation, execution, owner.Cut(),
                CancellationToken.None).Standing);
            CommandReference row = owner.Command("wait", 1L);
            Assert.Equal(CaptureStanding.Protected, capture.RecordCommandBoundary(row, BoundaryPhase.Start, null,
                verification, owner.Sample(Start), owner.Cut(), CancellationToken.None, TimeSpan.FromSeconds(105)).Standing);
            return (capture, row);
        }
    }
}
