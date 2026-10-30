// ◆ Unit cases for FailureWindowBounds.OnStart: the protected span's start and cap. Pure; expectations are literals.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    // [Constraint] Every expected tick, instant and span is written by hand from the lead-in plus bounded active-part
    //   rule (10 s lead-in, 90 s maximum: 100 s protected), never computed with the subject's operations.
    public sealed class ProtectionStartUnitTest
    {
        private const long Second = WindowSpecimen.Second;

        private static ProtectionSpec Start(CaptureTerms terms, TimeSpan lineTimeout, ObservationTime operationStart)
        {
            return new FailureWindowBounds().OnStart(terms, lineTimeout, operationStart);
        }

        [Fact]
        public void OnStart_ProtectsLeadInPlusLineTimeout_WhenLineTimeoutIsBelowTheMaximum()
        {
            ProtectionSpec spec = Start(WindowSpecimen.FrozenTerms(), TimeSpan.FromSeconds(30), WindowSpecimen.At(1000));

            Assert.Equal(WindowSpecimen.Domain, spec.From.ClockDomain);
            Assert.True(spec.From.SourceKnown);
            Assert.Equal(990 * Second, spec.From.SourceTick);
            Assert.Equal(993 * Second, spec.From.ReceiptTick);
            Assert.Equal(Disposition.Observed, spec.From.UtcDisposition);
            Assert.Equal(new DateTimeOffset(2026, 10, 25, 12, 16, 30, TimeSpan.Zero), spec.From.UtcBefore);
            Assert.Equal(new DateTimeOffset(2026, 10, 25, 12, 16, 30, 1, TimeSpan.Zero), spec.From.UtcAfter);
            Assert.Equal(TimeSpan.FromSeconds(40), spec.Cap);
        }

        [Fact]
        public void OnStart_ProtectsTheLeadInPlusTheFullMaximum_WhenLineTimeoutExceedsIt()
        {
            Assert.Equal(TimeSpan.FromSeconds(100), Start(WindowSpecimen.FrozenTerms(), TimeSpan.FromSeconds(120), WindowSpecimen.At(1000)).Cap);
            Assert.Equal(TimeSpan.FromSeconds(100), Start(WindowSpecimen.FrozenTerms(), TimeSpan.MaxValue, WindowSpecimen.At(1000)).Cap);
        }

        [Fact]
        public void OnStart_SwitchesFromLineTimeoutToTheMaximum_AtExactlyTheMaximum()
        {
            CaptureTerms terms = WindowSpecimen.FrozenTerms();
            ObservationTime start = WindowSpecimen.At(1000);

            Assert.Equal(TimeSpan.FromTicks(999999999L), Start(terms, TimeSpan.FromTicks(899999999L), start).Cap);
            Assert.Equal(TimeSpan.FromTicks(1000000000L), Start(terms, TimeSpan.FromTicks(900000000L), start).Cap);
            Assert.Equal(TimeSpan.FromTicks(1000000000L), Start(terms, TimeSpan.FromTicks(900000001L), start).Cap);
        }

        [Fact]
        public void OnStart_ReadsBothLimitsFromTheTermsItIsGiven_WhenTheyAreNotTheV1Values()
        {
            CaptureTerms terms = WindowSpecimen.Terms(TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(60));

            ProtectionSpec within = Start(terms, TimeSpan.FromSeconds(45), WindowSpecimen.At(1000));
            ProtectionSpec beyond = Start(terms, TimeSpan.FromSeconds(75), WindowSpecimen.At(1000));

            Assert.Equal(980 * Second, within.From.SourceTick);
            Assert.Equal(TimeSpan.FromSeconds(65), within.Cap);
            Assert.Equal(980 * Second, beyond.From.SourceTick);
            Assert.Equal(TimeSpan.FromSeconds(80), beyond.Cap);
        }

        [Fact]
        public void OnStart_StartsAtOperationStartWithNoLeadIn_WhenTheLeadInIsZero()
        {
            CaptureTerms terms = WindowSpecimen.Terms(TimeSpan.Zero, TimeSpan.FromSeconds(90));

            ProtectionSpec spec = Start(terms, TimeSpan.FromSeconds(5), WindowSpecimen.At(1000));

            Assert.Equal(1000 * Second, spec.From.SourceTick);
            Assert.Equal(1003 * Second, spec.From.ReceiptTick);
            Assert.Equal(new DateTimeOffset(2026, 10, 25, 12, 16, 40, TimeSpan.Zero), spec.From.UtcBefore);
            Assert.Equal(TimeSpan.FromSeconds(5), spec.Cap);
            Assert.Equal(TimeSpan.Zero, Start(terms, TimeSpan.Zero, WindowSpecimen.At(1000)).Cap);
        }

        [Fact]
        public void OnStart_ProtectsOnlyTheLeadIn_WhenLineTimeoutIsZeroOrNegative()
        {
            CaptureTerms terms = WindowSpecimen.FrozenTerms();

            Assert.Equal(TimeSpan.FromSeconds(10), Start(terms, TimeSpan.Zero, WindowSpecimen.At(1000)).Cap);
            Assert.Equal(TimeSpan.FromSeconds(10), Start(terms, TimeSpan.FromSeconds(-5), WindowSpecimen.At(1000)).Cap);
            Assert.Equal(TimeSpan.FromSeconds(10), Start(terms, TimeSpan.MinValue, WindowSpecimen.At(1000)).Cap);
        }

        [Fact]
        public void OnStart_SaturatesTheCap_WhenLeadInPlusTheActivePartDoesNotFitATimeSpan()
        {
            CaptureTerms terms = WindowSpecimen.Terms(TimeSpan.FromSeconds(10), TimeSpan.MaxValue);

            Assert.Equal(TimeSpan.MaxValue, Start(terms, TimeSpan.MaxValue, WindowSpecimen.At(1000)).Cap);
        }

        [Fact]
        public void OnStart_ShiftsOnlyTheReceiptTick_WhenTheSourceCoordinateIsUnknown()
        {
            ObservationTime start = WindowSpecimen.Ticks(WindowSpecimen.Domain, false, 777, 1003 * Second);

            ProtectionSpec spec = Start(WindowSpecimen.FrozenTerms(), TimeSpan.FromSeconds(30), start);

            Assert.False(spec.From.SourceKnown);
            Assert.Equal(777L, spec.From.SourceTick);
            Assert.Equal(993 * Second, spec.From.ReceiptTick);
            Assert.Equal(WindowSpecimen.Domain, spec.From.ClockDomain);
        }

        [Fact]
        public void OnStart_KeepsDomainShapeAndPrecision_AndLeavesAnUnobservedUtcUnchanged()
        {
            var start = new ObservationTime("boot-b", true, 1000 * Second, 1003 * Second, Disposition.Absent, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Interval, TimeSpan.FromMilliseconds(5));

            ObservationTime from = Start(WindowSpecimen.FrozenTerms(), TimeSpan.FromSeconds(30), start).From;

            Assert.Equal("boot-b", from.ClockDomain);
            Assert.Equal(TimeShape.Interval, from.Shape);
            Assert.Equal(TimeSpan.FromMilliseconds(5), from.Precision);
            Assert.Equal(Disposition.Absent, from.UtcDisposition);
            Assert.Equal(default(DateTimeOffset), from.UtcBefore);
            Assert.Equal(default(DateTimeOffset), from.UtcAfter);
            Assert.Equal(990 * Second, from.SourceTick);
        }

        [Fact]
        public void OnStart_DropsToAnEmptyDomain_WhenTheCoordinateCannotMoveBackByTheLeadIn()
        {
            var start = new ObservationTime(WindowSpecimen.Domain, true, long.MinValue + 5 * Second, long.MinValue + 8 * Second, Disposition.Observed, new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 10, 25, 12, 0, 1, TimeSpan.Zero), TimeShape.Point, TimeSpan.FromTicks(1));

            ProtectionSpec spec = Start(WindowSpecimen.FrozenTerms(), TimeSpan.FromSeconds(30), start);

            Assert.Equal("", spec.From.ClockDomain);
            Assert.False(spec.From.SourceKnown);
            Assert.Equal(new DateTimeOffset(2026, 10, 25, 11, 59, 50, TimeSpan.Zero), spec.From.UtcBefore);
            Assert.Equal(TimeSpan.FromSeconds(40), spec.Cap);
        }

        [Fact]
        public void OnStart_MarksUtcUnavailable_WhenTheBracketCannotMoveBackByTheLeadIn()
        {
            DateTimeOffset nearMinimum = DateTimeOffset.MinValue.AddSeconds(2);
            var start = new ObservationTime(WindowSpecimen.Domain, true, 1000 * Second, 1003 * Second, Disposition.Observed, nearMinimum, nearMinimum.AddSeconds(1), TimeShape.Point, TimeSpan.FromTicks(1));

            ObservationTime from = Start(WindowSpecimen.FrozenTerms(), TimeSpan.FromSeconds(30), start).From;

            Assert.Equal(Disposition.Unavailable, from.UtcDisposition);
            Assert.Equal(default(DateTimeOffset), from.UtcBefore);
            Assert.Equal(default(DateTimeOffset), from.UtcAfter);
            Assert.Equal(WindowSpecimen.Domain, from.ClockDomain);
            Assert.Equal(990 * Second, from.SourceTick);
        }

        [Fact]
        public void OnStart_KeepsAnEmptyDomainEmpty_WhenTheOperationStartHasNoKnownDomain()
        {
            ProtectionSpec spec = Start(WindowSpecimen.FrozenTerms(), TimeSpan.FromSeconds(30), WindowSpecimen.Ticks("", true, 1000 * Second, 1003 * Second));

            Assert.Equal("", spec.From.ClockDomain);
            Assert.Equal(TimeSpan.FromSeconds(40), spec.Cap);
        }
    }
}
