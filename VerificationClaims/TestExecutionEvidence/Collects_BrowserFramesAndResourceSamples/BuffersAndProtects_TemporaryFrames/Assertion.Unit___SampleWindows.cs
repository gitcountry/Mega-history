// ◆ SampleWindows' pure extent rules at the boundaries the buffer cases do not reach: wholly after, clipped to To,
//   an incomparable contribution and a saturated count.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames.FrameFacts;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    public sealed class SampleWindowsUnitTest
    {
        private const long T = 1000 * Second;
        private static readonly FrameWindow Window10To20 = Window("w", T + 10 * Second, T + 20 * Second);

        [Fact]
        public void EnvelopeExtent_ACompleteEnvelopeWhollyAfterTo_IsIrrelevant()
        {
            LossEnvelope after = Lost(Point(T + 25 * Second), Point(T + 30 * Second));

            Assert.Null(SampleWindows.EnvelopeExtent(after, Window10To20, 5));
        }

        [Fact]
        public void EnvelopeExtent_AnIncomparableContribution_KeepsAnInsideEnvelopeUnestablished()
        {
            LossEnvelope envelope = SampleWindows.Fold(Lost(Point(T + 12 * Second)), null, Receipt(T + 40 * Second), 2, FrameLossReason.WriteFailed);

            FrameWindow extent = SampleWindows.EnvelopeExtent(envelope, Window10To20, 5);

            Assert.False(envelope.SourceComplete);
            Assert.False(extent.From.SourceKnown);
            Assert.False(extent.To.SourceKnown);
            Assert.Equal(T + 1 * Second, extent.From.ReceiptTick);
            Assert.Equal(T + 40 * Second, extent.To.ReceiptTick);
        }

        [Fact]
        public void BeginExtent_IsClippedToTo_WhenTheWholeWindowPrecedesBegin()
        {
            var begin = new BeginReading(T + 30 * Second, 1, Domain, false);

            FrameWindow head = SampleWindows.BeginExtent(begin, Window10To20);

            Assert.Same(Window10To20.From, head.From);
            Assert.Same(Window10To20.To, head.To);
        }

        [Fact]
        public void Fold_SaturatesItsCount_AndMarksItIncomplete()
        {
            var full = new LossEnvelope(long.MaxValue, true, long.MaxValue, FrameLossReason.OverBound, 1, true, Point(T), Point(T), Receipt(T), Receipt(T), 1);

            LossEnvelope folded = SampleWindows.Fold(full, Point(T + Second), Receipt(T + Second), 2, FrameLossReason.WriteFailed);

            Assert.Equal(long.MaxValue, folded.Count);
            Assert.False(folded.CountComplete);
            Assert.Equal(FrameLossReason.OverBound | FrameLossReason.WriteFailed, folded.Reasons);
            Assert.False(SampleWindows.Summary(folded).SourceComplete);
        }

        private static LossEnvelope Lost(params ObservationTime[] points)
        {
            LossEnvelope envelope = SampleWindows.NoLoss();
            for (int i = 0; i < points.Length; i++) envelope = SampleWindows.Fold(envelope, points[i], Receipt(T + (i + 1) * Second), i + 1, FrameLossReason.WriteFailed);
            return envelope;
        }

        private static ObservationTime Receipt(long tick)
        {
            return new ObservationTime(Domain, false, 0, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, new TimeSpan(1));
        }
    }
}
