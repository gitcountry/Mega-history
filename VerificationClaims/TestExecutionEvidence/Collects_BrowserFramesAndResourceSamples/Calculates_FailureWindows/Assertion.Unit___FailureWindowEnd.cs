// ◆ Unit cases for FailureWindowBounds.OnEnd: release, window, the cap clamp and the unestablished answer. Pure.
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
        public void OnEnd_AnswersUnestablishedWithTheOriginalEndpoints_WhenNoCommonKnownDomainEstablishesTheSpan()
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

            Assert.Equal(WindowDecisionKind.Unestablished, differentDomains.Kind);
            Assert.Same(protection.From, differentDomains.From);
            Assert.Same(otherDomain, differentDomains.To);
            Assert.False(differentDomains.Clamped);
            Assert.Equal(WindowDecisionKind.Unestablished, endWithoutDomain.Kind);
            Assert.Same(protection.From, endWithoutDomain.From);
            Assert.Same(noDomain, endWithoutDomain.To);
            Assert.False(endWithoutDomain.Clamped);
            Assert.Equal(WindowDecisionKind.Unestablished, startWithoutDomain.Kind);
            Assert.Same(unknownStart.From, startWithoutDomain.From);
            Assert.Same(sameDomain, startWithoutDomain.To);
            Assert.False(startWithoutDomain.Clamped);
            Assert.Equal(WindowDecisionKind.Unestablished, neitherHasDomain.Kind);
            Assert.Same(unknownStart.From, neitherHasDomain.From);
            Assert.Same(noDomain, neitherHasDomain.To);
            Assert.False(neitherHasDomain.Clamped);
        }

        [Fact]
        public void OnEnd_AnswersAWindow_WhenTheEndSharesTheProtectionDomain()
        {
            ProtectionSpec protection = Protect(1000, 30);
            ObservationTime withinCap = WindowSpecimen.Ticks(WindowSpecimen.Domain, true, 1020 * Second, 1023 * Second);
            ObservationTime beyondCap = WindowSpecimen.Ticks(WindowSpecimen.Domain, true, 1100 * Second, 1103 * Second);

            WindowDecision within = End(protection, BoundaryPhase.EndFailed, withinCap);
            WindowDecision beyond = End(protection, BoundaryPhase.EndFailed, beyondCap);

            Assert.Equal(WindowDecisionKind.Window, within.Kind);
            Assert.Same(protection.From, within.From);
            Assert.Same(withinCap, within.To);
            Assert.False(within.Clamped);
            Assert.Equal(WindowDecisionKind.Window, beyond.Kind);
            Assert.True(beyond.Clamped);
            Assert.Equal(1030 * Second, beyond.To.SourceTick);
            Assert.Equal(1033 * Second, beyond.To.ReceiptTick);
        }

        [Fact]
        public void OnEnd_AnswersUnestablishedWithTheOriginalEndpoints_WhenTheEndPrecedesProtectionStart()
        {
            ProtectionSpec protection = Protect(1000, 30);
            ObservationTime farBefore = WindowSpecimen.At(900);
            ObservationTime oneUnitBefore = WindowSpecimen.Ticks(WindowSpecimen.Domain, true, 990 * Second - 1, 993 * Second - 1);

            WindowDecision far = End(protection, BoundaryPhase.EndFailed, farBefore);
            WindowDecision near = End(protection, BoundaryPhase.EndFailed, oneUnitBefore);

            Assert.Equal(WindowDecisionKind.Unestablished, far.Kind);
            Assert.Same(protection.From, far.From);
            Assert.Same(farBefore, far.To);
            Assert.False(far.Clamped);
            Assert.Equal(WindowDecisionKind.Unestablished, near.Kind);
            Assert.Same(protection.From, near.From);
            Assert.Same(oneUnitBefore, near.To);
            Assert.False(near.Clamped);
        }

        [Fact]
        public void OnEnd_AnswersAWindow_WhenTheEndIsAtProtectionStartOrJustAfterIt()
        {
            ProtectionSpec protection = Protect(1000, 30);
            ObservationTime atStart = WindowSpecimen.Ticks(WindowSpecimen.Domain, true, 990 * Second, 993 * Second);
            ObservationTime oneUnitAfter = WindowSpecimen.Ticks(WindowSpecimen.Domain, true, 990 * Second + 1, 993 * Second + 1);

            WindowDecision zero = End(protection, BoundaryPhase.EndFailed, atStart);
            WindowDecision tiny = End(protection, BoundaryPhase.EndFailed, oneUnitAfter);

            Assert.Equal(WindowDecisionKind.Window, zero.Kind);
            Assert.Same(protection.From, zero.From);
            Assert.Same(atStart, zero.To);
            Assert.False(zero.Clamped);
            Assert.Equal(WindowDecisionKind.Window, tiny.Kind);
            Assert.Same(oneUnitAfter, tiny.To);
            Assert.False(tiny.Clamped);
        }

        [Fact]
        public void OnEnd_AnswersUnestablished_WhenTheSpanOrItsClampedBoundCannotBeComputed()
        {
            var cap = TimeSpan.FromSeconds(10);
            var unrepresentableBound = new ProtectionSpec(WindowSpecimen.Ticks(WindowSpecimen.Domain, true, 0, long.MaxValue - 5 * Second), cap);
            var representableBound = new ProtectionSpec(WindowSpecimen.Ticks(WindowSpecimen.Domain, true, 0, 1000 * Second), cap);
            var overflowingSpan = new ProtectionSpec(WindowSpecimen.Ticks(WindowSpecimen.Domain, true, -4611686018427387904L, 0), cap);
            ObservationTime end = WindowSpecimen.Ticks(WindowSpecimen.Domain, true, 100 * Second, 100 * Second);
            ObservationTime farEnd = WindowSpecimen.Ticks(WindowSpecimen.Domain, true, 4611686018427387904L, 0);

            WindowDecision boundFails = End(unrepresentableBound, BoundaryPhase.EndFailed, end);
            WindowDecision boundHolds = End(representableBound, BoundaryPhase.EndFailed, end);
            WindowDecision spanFails = End(overflowingSpan, BoundaryPhase.EndFailed, farEnd);
            WindowDecision spanHolds = End(overflowingSpan, BoundaryPhase.EndFailed, WindowSpecimen.Ticks(WindowSpecimen.Domain, true, -4611686018427387904L + 5 * Second, 0));

            Assert.Equal(WindowDecisionKind.Unestablished, boundFails.Kind);
            Assert.Same(unrepresentableBound.From, boundFails.From);
            Assert.Same(end, boundFails.To);
            Assert.False(boundFails.Clamped);
            Assert.Equal(WindowDecisionKind.Window, boundHolds.Kind);
            Assert.True(boundHolds.Clamped);
            Assert.Equal(10 * Second, boundHolds.To.SourceTick);
            Assert.Equal(1010 * Second, boundHolds.To.ReceiptTick);
            Assert.Equal(WindowDecisionKind.Unestablished, spanFails.Kind);
            Assert.Same(overflowingSpan.From, spanFails.From);
            Assert.Same(farEnd, spanFails.To);
            Assert.False(spanFails.Clamped);
            Assert.Equal(WindowDecisionKind.Window, spanHolds.Kind);
            Assert.False(spanHolds.Clamped);
        }

        [Fact]
        public void OnEnd_AnswersUnestablishedWithTheOriginalEndpoints_WhenTheProtectionCapIsNegative()
        {
            ObservationTime from = WindowSpecimen.At(990);
            ObservationTime[] ends = { WindowSpecimen.At(990), WindowSpecimen.At(1020), WindowSpecimen.At(1100) };

            foreach (TimeSpan cap in new[] { TimeSpan.FromTicks(-1), TimeSpan.FromSeconds(-10), TimeSpan.MinValue })
            {
                var protection = new ProtectionSpec(from, cap);
                foreach (ObservationTime end in ends)
                {
                    WindowDecision decision = End(protection, BoundaryPhase.EndFailed, end);

                    Assert.Equal(WindowDecisionKind.Unestablished, decision.Kind);
                    Assert.Same(from, decision.From);
                    Assert.Same(end, decision.To);
                    Assert.False(decision.Clamped);
                }
            }
        }

        [Fact]
        public void OnEnd_AnswersAWindow_WhenTheProtectionCapIsZero()
        {
            var protection = new ProtectionSpec(WindowSpecimen.At(990), TimeSpan.Zero);
            ObservationTime atStart = WindowSpecimen.At(990);
            ObservationTime later = WindowSpecimen.At(1020);

            WindowDecision zeroDuration = End(protection, BoundaryPhase.EndFailed, atStart);
            WindowDecision afterStart = End(protection, BoundaryPhase.EndFailed, later);

            Assert.Equal(WindowDecisionKind.Window, zeroDuration.Kind);
            Assert.Same(protection.From, zeroDuration.From);
            Assert.Same(atStart, zeroDuration.To);
            Assert.False(zeroDuration.Clamped);
            Assert.Equal(WindowDecisionKind.Window, afterStart.Kind);
            Assert.True(afterStart.Clamped);
            Assert.Equal(990 * Second, afterStart.To.SourceTick);
            Assert.Equal(993 * Second, afterStart.To.ReceiptTick);
        }

        [Fact]
        public void OnEnd_AnswersUnestablishedWithoutInventingTime_WhenTheProtectionHasNoStart()
        {
            var protection = new ProtectionSpec(null, TimeSpan.FromSeconds(40));
            ObservationTime end = WindowSpecimen.At(1020);

            WindowDecision failed = End(protection, BoundaryPhase.EndFailed, end);
            WindowDecision succeeded = End(protection, BoundaryPhase.EndSucceeded, end);

            Assert.Equal(WindowDecisionKind.Unestablished, failed.Kind);
            Assert.Null(failed.From);
            Assert.Same(end, failed.To);
            Assert.False(failed.Clamped);
            Assert.Equal(WindowDecisionKind.Release, succeeded.Kind);
        }

        [Fact]
        public void OnEnd_AnswersUnestablishedWithANullEnd_WhenAFailedEndHasNoObservedEndpoint()
        {
            foreach (TimeSpan cap in new[] { TimeSpan.Zero, TimeSpan.FromSeconds(40) })
            {
                var protection = new ProtectionSpec(WindowSpecimen.At(990), cap);

                WindowDecision decision = End(protection, BoundaryPhase.EndFailed, null);

                Assert.Equal(WindowDecisionKind.Unestablished, decision.Kind);
                Assert.Same(protection.From, decision.From);
                Assert.Null(decision.To);
                Assert.False(decision.Clamped);
            }
            WindowDecision unprotected = End(new ProtectionSpec(null, TimeSpan.FromSeconds(40)), BoundaryPhase.EndFailed, null);
            Assert.Equal(WindowDecisionKind.Unestablished, unprotected.Kind);
            Assert.Null(unprotected.From);
            Assert.Null(unprotected.To);
        }

        [Fact]
        public void OnEnd_ReleasesOrRefusesByPhaseAlone_WhenTheEndIsAbsent()
        {
            ProtectionSpec protection = Protect(1000, 30);

            Assert.Equal(WindowDecisionKind.Release, End(protection, BoundaryPhase.EndSucceeded, null).Kind);
            Assert.Equal(WindowDecisionKind.Release, End(protection, BoundaryPhase.NotPerformed, null).Kind);
            Assert.Throws<ArgumentException>(() => End(protection, BoundaryPhase.Start, null));
            Assert.Throws<ArgumentException>(() => End(protection, (BoundaryPhase)99, null));
        }
    }
}
