// ◆ Unit cases for FailureWindowBounds.OnEnd: release or window, the cap clamp, and the unknown-domain answer. Pure.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    // [Constraint] Protections come from OnStart at the v1 terms (10 s lead-in, 90 s maximum) with a 30 s line timeout
    //   at second 1000 unless a case says otherwise: they begin at second 990 and protect 40 s, so the window can reach
    //   second 1030. Every expected tick and instant is a hand-written literal.
    public sealed class FailureWindowEndUnitTest
    {
        private const long Second = WindowSpecimen.Second;

        private static ProtectionSpec Protect(long startSeconds, long lineTimeoutSeconds)
        {
            return new FailureWindowBounds().OnStart(WindowSpecimen.FrozenTerms(), TimeSpan.FromSeconds(lineTimeoutSeconds), WindowSpecimen.At(startSeconds));
        }

        private static WindowDecision End(ProtectionSpec protection, BoundaryPhase phase, ObservationTime end)
        {
            return new FailureWindowBounds().OnEnd(WindowSpecimen.FrozenTerms(), protection, phase, end);
        }

        [Fact]
        public void OnEnd_ReleasesWithNoWindow_WhenTheOperationSucceededOrWasNeverPerformed()
        {
            ProtectionSpec protection = Protect(1000, 30);

            foreach (BoundaryPhase phase in new[] { BoundaryPhase.EndSucceeded, BoundaryPhase.NotPerformed })
            {
                foreach (ObservationTime end in new[] { WindowSpecimen.At(1020), WindowSpecimen.At(2000), WindowSpecimen.Ticks("boot-z", false, 5, 5) })
                {
                    WindowDecision decision = End(protection, phase, end);
                    Assert.Equal(WindowDecisionKind.Release, decision.Kind);
                    Assert.Null(decision.From);
                    Assert.Null(decision.To);
                    Assert.False(decision.Clamped);
                }
            }
        }

        [Fact]
        public void OnEnd_RefusesWithArgumentException_WhenThePhaseIsNotAnEndingPhase()
        {
            ProtectionSpec protection = Protect(1000, 30);

            Assert.Throws<ArgumentException>(() => End(protection, BoundaryPhase.Start, WindowSpecimen.At(1020)));
            Assert.Throws<ArgumentException>(() => End(protection, (BoundaryPhase)99, WindowSpecimen.At(1020)));
        }

        [Fact]
        public void OnEnd_WindowsFromProtectionStartThroughTheObservedEndUnchanged_WhenTheFailureIsWithinTheCap()
        {
            ProtectionSpec protection = Protect(1000, 30);
            ObservationTime end = WindowSpecimen.At(1020);

            WindowDecision decision = End(protection, BoundaryPhase.EndFailed, end);

            Assert.Equal(WindowDecisionKind.Window, decision.Kind);
            Assert.Same(protection.From, decision.From);
            Assert.Same(end, decision.To);
            Assert.False(decision.Clamped);
            Assert.Equal(990 * Second, decision.From.SourceTick);
            Assert.Equal(1020 * Second, decision.To.SourceTick);
        }

        [Fact]
        public void OnEnd_ReachesBackTheLeadInAndNoFurther_WhenTheFailureIsObservedAtOperationStart()
        {
            ProtectionSpec protection = Protect(1000, 30);
            ObservationTime end = WindowSpecimen.At(1000);

            WindowDecision decision = End(protection, BoundaryPhase.EndFailed, end);

            Assert.Equal(990 * Second, decision.From.SourceTick);
            Assert.Same(end, decision.To);
            Assert.False(decision.Clamped);
        }

        [Fact]
        public void OnEnd_ClampsToProtectionStartPlusCap_WhenTheFailureIsObservedBeyondIt()
        {
            ProtectionSpec protection = Protect(1000, 30);

            WindowDecision decision = End(protection, BoundaryPhase.EndFailed, WindowSpecimen.At(1100));

            Assert.Equal(WindowDecisionKind.Window, decision.Kind);
            Assert.Same(protection.From, decision.From);
            Assert.True(decision.Clamped);
            Assert.Equal(WindowSpecimen.Domain, decision.To.ClockDomain);
            Assert.True(decision.To.SourceKnown);
            Assert.Equal(1030 * Second, decision.To.SourceTick);
            Assert.Equal(1033 * Second, decision.To.ReceiptTick);
            Assert.Equal(Disposition.Observed, decision.To.UtcDisposition);
            Assert.Equal(new DateTimeOffset(2026, 10, 25, 12, 17, 10, TimeSpan.Zero), decision.To.UtcBefore);
            Assert.Equal(new DateTimeOffset(2026, 10, 25, 12, 17, 10, 1, TimeSpan.Zero), decision.To.UtcAfter);
        }

        [Fact]
        public void OnEnd_ClampsOnlyWhenTheSpanIsLongerThanTheCap_NotWhenItEqualsIt()
        {
            ProtectionSpec protection = Protect(1000, 30);
            ObservationTime atCap = WindowSpecimen.At(1030);
            ObservationTime oneUnitBeyond = WindowSpecimen.Ticks(WindowSpecimen.Domain, true, 1030 * Second + 1, 1033 * Second + 1);

            WindowDecision exact = End(protection, BoundaryPhase.EndFailed, atCap);
            WindowDecision beyond = End(protection, BoundaryPhase.EndFailed, oneUnitBeyond);

            Assert.False(exact.Clamped);
            Assert.Same(atCap, exact.To);
            Assert.True(beyond.Clamped);
            Assert.NotSame(oneUnitBeyond, beyond.To);
            Assert.Equal(1030 * Second, beyond.To.SourceTick);
            Assert.Equal(1033 * Second, beyond.To.ReceiptTick);
        }

        [Fact]
        public void OnEnd_ClampsToLeadInPlusTheMaximum_WhenTheLineTimeoutIsLongerThanTheMaximum()
        {
            ProtectionSpec protection = Protect(1000, 200);

            WindowDecision atMaximum = End(protection, BoundaryPhase.EndFailed, WindowSpecimen.At(1090));
            WindowDecision beyondMaximum = End(protection, BoundaryPhase.EndFailed, WindowSpecimen.At(1200));

            Assert.False(atMaximum.Clamped);
            Assert.Equal(1090 * Second, atMaximum.To.SourceTick);
            Assert.True(beyondMaximum.Clamped);
            Assert.Equal(1090 * Second, beyondMaximum.To.SourceTick);
        }

        [Fact]
        public void OnEnd_ClampsAnyLaterFailureToTheOperationStart_WhenLeadInAndActivePartAreBothZero()
        {
            ProtectionSpec protection = new FailureWindowBounds().OnStart(WindowSpecimen.Terms(TimeSpan.Zero, TimeSpan.FromSeconds(90)), TimeSpan.Zero, WindowSpecimen.At(1000));

            WindowDecision atStart = End(protection, BoundaryPhase.EndFailed, WindowSpecimen.At(1000));
            WindowDecision later = End(protection, BoundaryPhase.EndFailed, WindowSpecimen.At(1001));

            Assert.False(atStart.Clamped);
            Assert.Equal(1000 * Second, atStart.To.SourceTick);
            Assert.True(later.Clamped);
            Assert.Equal(1000 * Second, later.To.SourceTick);
            Assert.Equal(1000 * Second, later.From.SourceTick);
        }

        [Fact]
        public void OnEnd_KeepsOverlappingWindowsWhole_WhenSeveralProtectionsFailTogether()
        {
            ProtectionSpec first = Protect(1000, 30);
            ProtectionSpec second = Protect(1005, 30);

            WindowDecision firstWithinCap = End(first, BoundaryPhase.EndFailed, WindowSpecimen.At(1010));
            WindowDecision secondWithinCap = End(second, BoundaryPhase.EndFailed, WindowSpecimen.At(1010));
            WindowDecision secondBeyondCap = End(second, BoundaryPhase.EndFailed, WindowSpecimen.At(1100));
            WindowDecision firstBeyondCap = End(first, BoundaryPhase.EndFailed, WindowSpecimen.At(1100));

            Assert.Equal(990 * Second, firstWithinCap.From.SourceTick);
            Assert.Equal(1010 * Second, firstWithinCap.To.SourceTick);
            Assert.Equal(995 * Second, secondWithinCap.From.SourceTick);
            Assert.Equal(1010 * Second, secondWithinCap.To.SourceTick);
            Assert.False(firstWithinCap.Clamped);
            Assert.False(secondWithinCap.Clamped);
            Assert.Equal(990 * Second, firstBeyondCap.From.SourceTick);
            Assert.Equal(1030 * Second, firstBeyondCap.To.SourceTick);
            Assert.Equal(995 * Second, secondBeyondCap.From.SourceTick);
            Assert.Equal(1035 * Second, secondBeyondCap.To.SourceTick);
            Assert.True(firstBeyondCap.Clamped);
            Assert.True(secondBeyondCap.Clamped);
        }

        [Fact]
        public void OnEnd_ComparesSourceCoordinates_WhenBothEndsKnowTheirSource()
        {
            ProtectionSpec protection = Protect(1000, 30);
            ObservationTime end = WindowSpecimen.Ticks(WindowSpecimen.Domain, true, 1020 * Second, 5000 * Second);

            WindowDecision decision = End(protection, BoundaryPhase.EndFailed, end);

            Assert.False(decision.Clamped);
            Assert.Same(end, decision.To);
        }

        [Fact]
        public void OnEnd_ComparesReceiptCoordinates_WhenTheEndDoesNotKnowItsSource()
        {
            ProtectionSpec protection = Protect(1000, 30);
            ObservationTime end = WindowSpecimen.Ticks(WindowSpecimen.Domain, false, 1020 * Second, 5000 * Second);

            WindowDecision decision = End(protection, BoundaryPhase.EndFailed, end);

            Assert.True(decision.Clamped);
            Assert.Equal(1030 * Second, decision.To.SourceTick);
            Assert.Equal(1033 * Second, decision.To.ReceiptTick);
        }

        [Fact]
        public void OnEnd_KeepsTheEndUnchangedAndUnclamped_WhenNoCommonKnownDomainEstablishesTheSpan()
        {
            ProtectionSpec protection = Protect(1000, 30);
            ProtectionSpec unknownStart = new FailureWindowBounds().OnStart(WindowSpecimen.FrozenTerms(), TimeSpan.FromSeconds(30), WindowSpecimen.Ticks("", true, 1000 * Second, 1003 * Second));
            ObservationTime otherDomain = WindowSpecimen.Ticks("boot-b", true, 1100 * Second, 1103 * Second);
            ObservationTime noDomain = WindowSpecimen.Ticks("", true, 1100 * Second, 1103 * Second);
            ObservationTime sameDomain = WindowSpecimen.At(1100);

            WindowDecision differentDomains = End(protection, BoundaryPhase.EndFailed, otherDomain);
            WindowDecision endWithoutDomain = End(protection, BoundaryPhase.EndFailed, noDomain);
            WindowDecision startWithoutDomain = End(unknownStart, BoundaryPhase.EndFailed, sameDomain);
            WindowDecision neitherHasDomain = End(unknownStart, BoundaryPhase.EndFailed, noDomain);

            Assert.Equal(WindowDecisionKind.Window, differentDomains.Kind);
            Assert.Same(protection.From, differentDomains.From);
            Assert.Same(otherDomain, differentDomains.To);
            Assert.False(differentDomains.Clamped);
            Assert.Same(noDomain, endWithoutDomain.To);
            Assert.False(endWithoutDomain.Clamped);
            Assert.Same(unknownStart.From, startWithoutDomain.From);
            Assert.Same(sameDomain, startWithoutDomain.To);
            Assert.False(startWithoutDomain.Clamped);
            Assert.Same(noDomain, neitherHasDomain.To);
            Assert.False(neitherHasDomain.Clamped);
        }

        [Fact]
        public void OnEnd_PassesAReversedSpanThroughUnrepaired_WhenTheEndPrecedesProtectionStart()
        {
            ProtectionSpec protection = Protect(1000, 30);
            ObservationTime end = WindowSpecimen.At(900);

            WindowDecision decision = End(protection, BoundaryPhase.EndFailed, end);

            Assert.Same(protection.From, decision.From);
            Assert.Same(end, decision.To);
            Assert.False(decision.Clamped);
        }
    }
}
