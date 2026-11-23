//◆ Scope: Checks protected bounds and canonical closed-window union.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    public sealed class ClosedWindowRulesTest
    {
        private const long Max = long.MaxValue;

        private static CaptureTerms Terms(TimeSpan leadIn, TimeSpan activeMaximum, TimeSpan failureTail = default)
        {
            return new CaptureTerms(TimeSpan.FromSeconds(1), 1, 1, 1, 1, leadIn, activeMaximum, 1, 1, 1, 1, 0,
                TimeSpan.FromSeconds(1), 1, failureTail);
        }

        private static ObservationTime Time(string domain, long receiptTick, bool sourceKnown = true)
        {
            var before = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            var after = new DateTimeOffset(2026, 1, 1, 0, 0, 1, TimeSpan.Zero);
            return new ObservationTime(domain, sourceKnown, 777, receiptTick, Disposition.Observed, before, after,
                TimeShape.Point, TimeSpan.FromTicks(1));
        }

        private static WindowFact Window(string id, string profile, string domain, long from, long to,
            string executionId = null, string toDomain = null)
        {
            CommandReference command = executionId == null ? null
                : new CommandReference(executionId, "admission-1", 1);
            var obligation = new EvidenceObligation(EvidenceSourceKind.BrowserFrames,
                EvidenceRequirement.Optional, null);
            ObservationTime fromTime = Time(domain, from);
            ObservationTime toTime = Time(toDomain ?? domain, to);
            return new WindowFact(id, command, TriggerClass.BlockingFailure, obligation, profile, fromTime, toTime,
                false, fromTime, ImmutableArray<FrameReference>.Empty, ImmutableArray<MissingExtent>.Empty);
        }

        private static IWindowRules Bounds()
        {
            IWindowRules bounds; IWindowUnion union;
            UnitFactory.Create(out bounds, out union);
            return bounds;
        }

        private static IWindowUnion Union()
        {
            IWindowRules bounds; IWindowUnion union;
            UnitFactory.Create(out bounds, out union);
            return union;
        }

        //◆ Scope:        Derived lead-in preserves the clock domain and leaves represented occurrence unestablished.
        [Fact]
        public void OnStart_UsesDeclaredLeadInCapAndOriginalOperationObservation()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            var operationStart = Time("proc-1", 1_000_000_000L);
            var spec = Bounds().OnStart(terms, operationStart);

            Assert.Equal(900_000_000L, spec.From.ReceiptTick);
            Assert.Equal("proc-1", spec.From.ClockDomain);
            Assert.False(spec.From.SourceKnown);
            Assert.Equal(Disposition.Unavailable, spec.From.UtcDisposition);
            Assert.Equal(TimeShape.Point, spec.From.Shape);
            Assert.Equal(TimeSpan.FromTicks(1), spec.From.Precision);
            Assert.Equal(TimeSpan.FromSeconds(100), spec.Cap);
        }

        [Fact]
        public void OnStart_ShortensOnlyLeadInAndRetainsTheAbsoluteProtectionEnd()
        {
            const long Second = TimeSpan.TicksPerSecond;
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            ObservationTime start = Time("proc-1", 20 * Second);
            IWindowRules bounds = Bounds();

            Assert.Equal(10 * Second, bounds.OnStart(terms, start, Time("proc-1", 9 * Second)).From.ReceiptTick);
            Assert.Equal(10 * Second, bounds.OnStart(terms, start, Time("proc-2", 19 * Second)).From.ReceiptTick);

            ProtectionSpec early = bounds.OnStart(terms, start, Time("proc-1", 18 * Second));
            Assert.Equal(18 * Second, early.From.ReceiptTick);
            Assert.Equal(TimeSpan.FromSeconds(92), early.Cap);
            Assert.Equal(110 * Second, early.From.ReceiptTick + early.Cap.Ticks);

            ProtectionSpec noPriorActivity = bounds.OnStart(terms, start, start);
            Assert.Equal(start.ReceiptTick, noPriorActivity.From.ReceiptTick);
            Assert.Equal(TimeSpan.FromSeconds(90), noPriorActivity.Cap);
            Assert.Equal(start.ReceiptTick,
                bounds.OnStart(terms, start, Time("proc-1", 21 * Second)).From.ReceiptTick);
        }

        [Fact]
        public void OnEnd_KeepsTheLateFailureMomentOnlyForAWaitAdmittedBeyondTheCap()
        {
            const long Second = TimeSpan.TicksPerSecond;
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), TimeSpan.FromMilliseconds(1500));
            var rules = Bounds();
            ObservationTime start = Time("proc-1", 20 * Second);
            ObservationTime lateFailure = Time("proc-1", 125 * Second);
            ProtectionSpec ordinary = rules.OnStart(terms, start, admittedOperationBudget: TimeSpan.FromSeconds(90));
            ProtectionSpec longWait = rules.OnStart(terms, start, admittedOperationBudget: TimeSpan.FromSeconds(110));

            WindowDecision late = rules.OnEnd(terms, longWait, BoundaryPhase.EndFailed, lateFailure, true);
            Assert.True(late.EndAnchored);
            Assert.False(late.Clamped);
            Assert.Equal(115 * Second, late.From.ReceiptTick);
            Assert.Equal(lateFailure.ReceiptTick + TimeSpan.FromMilliseconds(1500).Ticks, late.To.ReceiptTick);
            Assert.Equal(ordinary.From.ReceiptTick, rules.OnEnd(terms, ordinary, BoundaryPhase.EndFailed, lateFailure).From.ReceiptTick);
            Assert.Equal(110 * Second, rules.OnEnd(terms, ordinary, BoundaryPhase.EndFailed, lateFailure).To.ReceiptTick);

            ObservationTime earlyFailure = Time("proc-1", 60 * Second);
            WindowDecision early = rules.OnEnd(terms, longWait, BoundaryPhase.EndFailed, earlyFailure);
            Assert.False(early.EndAnchored);
            Assert.False(early.Clamped);
            Assert.Equal(ordinary.From.ReceiptTick, early.From.ReceiptTick);
            Assert.Equal(earlyFailure.ReceiptTick, early.To.ReceiptTick);
        }

        [Fact]
        public void OnEnd_PreservesFailureTailWhenObservationFollowsTheLineTimeout()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), TimeSpan.FromMilliseconds(1500));
            var operationStart = Time("proc-1", 50_000_000L);
            var failure = Time("proc-1", 150_078_843L);
            IWindowRules rules = Bounds();
            ProtectionSpec protection = rules.OnStart(terms, operationStart);
            WindowDecision window = rules.OnEnd(terms, protection, BoundaryPhase.EndFailed, failure, true);

            Assert.False(window.Clamped);
            Assert.Equal(-50_000_000L, window.From.ReceiptTick);
            Assert.Equal(165_078_843L, window.To.ReceiptTick);
            Assert.Equal(window.From.ReceiptTick,
                rules.OnExecutionBoundary(terms, ImmutableArray.Create(protection), failure).From.ReceiptTick);
        }

        //◆ Scope:        Literal bounds for failed and healthy endings, including the protection-budget clamp.
        [Fact]
        public void OnEnd_ClampsToProtectionBudgetAndKeepsZeroTrail()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            var bounds = Bounds();
            var from = Time("proc-1", 1000);
            var protection = new ProtectionSpec(from, TimeSpan.FromTicks(500));

            var withinBudget = bounds.OnEnd(terms, protection, BoundaryPhase.EndFailed, Time("proc-1", 1400));
            Assert.Equal(WindowDecisionKind.Window, withinBudget.Kind);
            Assert.False(withinBudget.Clamped);
            Assert.Equal(1400L, withinBudget.To.ReceiptTick);
            Assert.True(withinBudget.To.SourceKnown);

            var pastBudget = bounds.OnEnd(terms, protection, BoundaryPhase.EndFailed, Time("proc-1", 5000));
            Assert.Equal(WindowDecisionKind.Window, pastBudget.Kind);
            Assert.True(pastBudget.Clamped);
            Assert.Equal(1500L, pastBudget.To.ReceiptTick);
            Assert.False(pastBudget.To.SourceKnown);
            Assert.Equal(Disposition.Unavailable, pastBudget.To.UtcDisposition);
            Assert.Equal("proc-1", pastBudget.To.ClockDomain);

            var healthy = bounds.OnEnd(terms, protection, BoundaryPhase.EndSucceeded, Time("proc-1", 5000));
            Assert.Equal(WindowDecisionKind.Release, healthy.Kind);

            var negative = new ProtectionSpec(Time("proc-1", -1000), TimeSpan.FromTicks(500));
            var negativeClamp = bounds.OnEnd(terms, negative, BoundaryPhase.EndFailed, Time("proc-1", -100));
            Assert.True(negativeClamp.Clamped);
            Assert.Equal(-500L, negativeClamp.To.ReceiptTick);
        }

        [Fact]
        public void OnEnd_ExtendsTheRequestedFailureExtentWithoutErasingTheOriginalProtectionClamp()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), TimeSpan.FromMilliseconds(1));
            var protection = new ProtectionSpec(Time("proc-1", 1000L), TimeSpan.FromTicks(500L));
            IWindowRules rules = Bounds();
            var end = Time("proc-1", 5000L);

            WindowDecision withoutTail = rules.OnEnd(terms, protection, BoundaryPhase.EndFailed, end);
            Assert.Equal(1500L, withoutTail.To.ReceiptTick);
            WindowDecision withTail = rules.OnEnd(terms, protection, BoundaryPhase.EndFailed, end, true);
            Assert.True(withTail.Clamped);
            Assert.Equal(15000L, withTail.To.ReceiptTick);
            Assert.False(withTail.To.SourceKnown);
            Assert.Equal(Disposition.Unavailable, withTail.To.UtcDisposition);
            Assert.Equal(WindowDecisionKind.Release,
                rules.OnEnd(terms, protection, BoundaryPhase.EndSucceeded, end, true).Kind);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use an observation twenty minutes into execution.
        //◇   Because:    A fabricated execution start would show the initial hundred seconds instead of the event's
        //◇               recent lead-in.
        [Fact]
        public void OnExecutionBoundary_UsesRecentLeadInForALateDeadlineNotTheFirstProtectedSeconds()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            var observed = Time("proc-1", 12_000_000_000L);

            var decision = Bounds().OnExecutionBoundary(terms, ImmutableArray<ProtectionSpec>.Empty, observed);

            Assert.Equal(WindowDecisionKind.Window, decision.Kind);
            Assert.Equal(11_900_000_000L, decision.From.ReceiptTick);
            Assert.Equal(100_000_000L, decision.To.ReceiptTick - decision.From.ReceiptTick);
            Assert.Same(observed, decision.To);
            Assert.False(decision.Clamped);
            Assert.Equal("proc-1", decision.From.ClockDomain);
            Assert.False(decision.From.SourceKnown);
            Assert.Equal(Disposition.Unavailable, decision.From.UtcDisposition);
            Assert.Equal(TimeShape.Point, decision.From.Shape);
            Assert.Equal(TimeSpan.FromTicks(1), decision.From.Precision);

            //◆ BoundInference:
            //◆   From:       An absent held array.
            //◆   Warrants:   No protection contributes.
            var missingHeld = Bounds().OnExecutionBoundary(terms, default(ImmutableArray<ProtectionSpec>), observed);
            Assert.Equal(WindowDecisionKind.Window, missingHeld.Kind);
            Assert.Equal(11_900_000_000L, missingHeld.From.ReceiptTick);
        }

        //◆ Scope:        Only physically held, same-domain, still-covering extents can extend the lead-in and supply
        //◆               their own provenance.
        [Fact]
        public void OnExecutionBoundary_ExtendsOnlyToAHeldSameClockCoveringProtectionAndKeepsItsOwnCoordinate()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            var observed = Time("proc-1", 1_000_000_000L);
            var earlier = new ProtectionSpec(Time("proc-1", 500_000_000L), TimeSpan.FromSeconds(100));
            var earliest = new ProtectionSpec(Time("proc-1", 300_000_000L), TimeSpan.FromSeconds(100));
            var foreignClock = new ProtectionSpec(Time("proc-2", 100_000_000L), TimeSpan.FromSeconds(100));

            var one = Bounds().OnExecutionBoundary(terms, ImmutableArray.Create(earlier), observed);
            Assert.Equal(WindowDecisionKind.Window, one.Kind);
            Assert.Equal(500_000_000L, one.From.ReceiptTick);
            Assert.Same(earlier.From, one.From);
            Assert.True(one.From.SourceKnown);
            Assert.Same(observed, one.To);
            Assert.False(one.Clamped);

            var forward = Bounds().OnExecutionBoundary(terms, ImmutableArray.Create(earlier, earliest), observed);
            var reversed = Bounds().OnExecutionBoundary(terms, ImmutableArray.Create(earliest, earlier), observed);
            Assert.Equal(300_000_000L, forward.From.ReceiptTick);
            Assert.Equal(300_000_000L, reversed.From.ReceiptTick);

            var foreign = Bounds().OnExecutionBoundary(terms, ImmutableArray.Create(foreignClock), observed);
            Assert.Equal(900_000_000L, foreign.From.ReceiptTick);
            Assert.False(foreign.From.SourceKnown);

            //◆ BoundInference:
            //◆   From:       A held extent begins exactly at the lead-in floor.
            //◆   Warrants:   No earlier coverage is gained, so the floor keeps its derived provenance.
            var atFloor = new ProtectionSpec(Time("proc-1", 900_000_000L), TimeSpan.FromSeconds(100));
            var flush = Bounds().OnExecutionBoundary(terms, ImmutableArray.Create(atFloor), observed);
            Assert.Equal(900_000_000L, flush.From.ReceiptTick);
            Assert.False(flush.From.SourceKnown);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Place two protection ends one tick apart at the observation.
        //◇   Because:    Coverage is inclusive. A still-held ended command can contribute, but stale coverage cannot.
        [Fact]
        public void OnExecutionBoundary_SeparatesAStillCoveringEndedExtentFromAStaleOne()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            var observed = Time("proc-1", 1_000_000_000L);
            var from = Time("proc-1", 400_000_000L);

            var stillCovering = new ProtectionSpec(from, TimeSpan.FromTicks(600_000_000L));
            var covering = Bounds().OnExecutionBoundary(terms, ImmutableArray.Create(stillCovering), observed);
            Assert.Equal(400_000_000L, covering.From.ReceiptTick);
            Assert.Same(from, covering.From);

            var stale = new ProtectionSpec(from, TimeSpan.FromTicks(599_999_999L));
            var staleCase = Bounds().OnExecutionBoundary(terms, ImmutableArray.Create(stale), observed);
            Assert.Equal(WindowDecisionKind.Window, staleCase.Kind);
            Assert.Equal(900_000_000L, staleCase.From.ReceiptTick);
            Assert.False(staleCase.From.SourceKnown);
            Assert.Same(observed, staleCase.To);
        }

        //◆ Scope:        Missing or unrepresentable inputs remain unestablished. Invalid held extents are skipped
        //◆               instead of moving the recent lead-in.
        [Fact]
        public void OnExecutionBoundary_IsUnestablishedForMissingObservationOrUnderflowAndIgnoresInvalidProtections()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            var bounds = Bounds();
            var none = ImmutableArray<ProtectionSpec>.Empty;

            var missing = bounds.OnExecutionBoundary(terms, none, null);
            Assert.Equal(WindowDecisionKind.Unestablished, missing.Kind);
            Assert.Null(missing.From);
            Assert.Null(missing.To);

            var noDomain = Time(string.Empty, 1_000_000_000L);
            var domainless = bounds.OnExecutionBoundary(terms, none, noDomain);
            Assert.Equal(WindowDecisionKind.Unestablished, domainless.Kind);
            Assert.Same(noDomain, domainless.From);
            Assert.Same(noDomain, domainless.To);

            var termless = bounds.OnExecutionBoundary(null, none, Time("proc-1", 1_000_000_000L));
            Assert.Equal(WindowDecisionKind.Unestablished, termless.Kind);

            var tinyLeadIn = Terms(TimeSpan.FromTicks(100), TimeSpan.FromSeconds(90));
            var underflow = bounds.OnExecutionBoundary(tinyLeadIn, none, Time("proc-1", long.MinValue + 50));
            Assert.Equal(WindowDecisionKind.Unestablished, underflow.Kind);

            var observed = Time("proc-1", 1_000_000_000L);
            var invalid = ImmutableArray.Create(
                new ProtectionSpec(Time("proc-1", 100_000_000L), TimeSpan.FromSeconds(-10)),
                new ProtectionSpec(Time("proc-1", 100_000_000L), TimeSpan.FromTicks(Max)),
                new ProtectionSpec(Time("proc-1", 1_100_000_000L), TimeSpan.FromSeconds(100)),
                null);
            var ignored = bounds.OnExecutionBoundary(terms, invalid, observed);
            Assert.Equal(WindowDecisionKind.Window, ignored.Kind);
            Assert.Equal(900_000_000L, ignored.From.ReceiptTick);
            Assert.False(ignored.From.SourceKnown);
            Assert.Same(observed, ignored.To);
        }

        //◆ Scope:        Literal lead-in floors at an execution boundary, with the ignored absent, earlier, equal,
        //◆               later and foreign bounds and the held extent that still outranks the floor.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Assert that an equal or later activity leaves the whole lead-in.
        //◇   Because:    Flooring there would make From equal To, so the only loss point would carry an empty
        //◇               request.
        [Fact]
        public void OnExecutionBoundary_FloorsTheLeadInOnlyForAComparableEarlierActivity()
        {
            const long Second = TimeSpan.TicksPerSecond;
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            ObservationTime observed = Time("proc-1", 20 * Second);
            var none = ImmutableArray<ProtectionSpec>.Empty;
            IWindowRules bounds = Bounds();

            Assert.Equal(10 * Second, bounds.OnExecutionBoundary(terms, none, observed).From.ReceiptTick);
            Assert.Equal(10 * Second, bounds.OnExecutionBoundary(terms, none, observed, null).From.ReceiptTick);
            Assert.Equal(10 * Second,
                bounds.OnExecutionBoundary(terms, none, observed, Time("proc-1", 3 * Second)).From.ReceiptTick);
            Assert.Equal(10 * Second,
                bounds.OnExecutionBoundary(terms, none, observed, observed).From.ReceiptTick);
            Assert.Equal(10 * Second,
                bounds.OnExecutionBoundary(terms, none, observed, Time("proc-1", 21 * Second)).From.ReceiptTick);
            Assert.Equal(10 * Second,
                bounds.OnExecutionBoundary(terms, none, observed, Time("proc-2", 18 * Second)).From.ReceiptTick);

            WindowDecision floored = bounds.OnExecutionBoundary(terms, none, observed,
                Time("proc-1", 18 * Second));
            Assert.Equal(WindowDecisionKind.Window, floored.Kind);
            Assert.Equal(18 * Second, floored.From.ReceiptTick);
            Assert.False(floored.From.SourceKnown);
            Assert.Same(observed, floored.To);
            Assert.False(floored.Clamped);

            //◆ BoundInference:
            //◆   From:       A held extent covering the observation from before the floor.
            //◆   Warrants:   It still extends the request and supplies its own coordinate.
            var held = ImmutableArray.Create(
                new ProtectionSpec(Time("proc-1", 5 * Second), TimeSpan.FromSeconds(90)));
            WindowDecision extended = bounds.OnExecutionBoundary(terms, held, observed,
                Time("proc-1", 18 * Second));
            Assert.Equal(5 * Second, extended.From.ReceiptTick);
            Assert.Same(held[0].From, extended.From);
            Assert.Same(observed, extended.To);

            Assert.Equal(WindowDecisionKind.Unestablished,
                bounds.OnExecutionBoundary(terms, none, null, Time("proc-1", 1L)).Kind);
        }

        //◆ BoundInference:
        //◆   From:       NotPerformed.
        //◆   Warrants:   A candidate window like EndFailed.
        //◆   LeavesOpen: Whether footage is requested, which depends on the caller's trigger.
        [Fact]
        public void OnEnd_TreatsNotPerformedAsTheSameCandidateBoundsAsEndFailed()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            var bounds = Bounds();
            var protection = new ProtectionSpec(Time("proc-1", 1000), TimeSpan.FromTicks(500));
            var end = Time("proc-1", 5000);

            var failed = bounds.OnEnd(terms, protection, BoundaryPhase.EndFailed, end);
            var notPerformed = bounds.OnEnd(terms, protection, BoundaryPhase.NotPerformed, end);

            Assert.Equal(failed.Kind, notPerformed.Kind);
            Assert.Equal(failed.Clamped, notPerformed.Clamped);
            Assert.Equal(failed.To.ReceiptTick, notPerformed.To.ReceiptTick);
        }

        //◆ Scope:        Malformed, incomparable or unrepresentable authored endings return Unestablished with the
        //◆               original From, including when absent.
        [Fact]
        public void OnEnd_IsUnestablished_WhenBoundsAreMissingNoncomparableOrOverflowing()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            var bounds = Bounds();
            var protection = new ProtectionSpec(Time("proc-1", 1000), TimeSpan.FromTicks(500));

            var mismatchedDomain = bounds.OnEnd(terms, protection, BoundaryPhase.EndFailed, Time("proc-2", 2000));
            Assert.Equal(WindowDecisionKind.Unestablished, mismatchedDomain.Kind);
            Assert.Equal(protection.From.ReceiptTick, mismatchedDomain.From.ReceiptTick);
            Assert.Equal(protection.From.ReceiptTick, mismatchedDomain.To.ReceiptTick);
            Assert.False(mismatchedDomain.Clamped);

            var overflowProtection = new ProtectionSpec(Time("proc-1", Max - 10), TimeSpan.FromTicks(1000));
            var overflow = bounds.OnEnd(terms, overflowProtection, BoundaryPhase.EndFailed, Time("proc-1", Max));
            Assert.Equal(WindowDecisionKind.Unestablished, overflow.Kind);

            var invalidPhase = bounds.OnEnd(terms, protection, BoundaryPhase.Start, Time("proc-1", 2000));
            Assert.Equal(WindowDecisionKind.Unestablished, invalidPhase.Kind);

            var emptyDomain = new ProtectionSpec(Time("", 1000), TimeSpan.FromTicks(500));
            var emptyDomainResult = bounds.OnEnd(terms, emptyDomain, BoundaryPhase.EndFailed, Time("", 2000));
            Assert.Equal(WindowDecisionKind.Unestablished, emptyDomainResult.Kind);

            var missingEnd = bounds.OnEnd(terms, protection, BoundaryPhase.EndFailed, null);
            Assert.Equal(WindowDecisionKind.Unestablished, missingEnd.Kind);
            Assert.Equal(protection.From.ReceiptTick, missingEnd.From.ReceiptTick);

            var missingFrom = new ProtectionSpec(null, TimeSpan.FromTicks(500));
            var missingFromResult = bounds.OnEnd(terms, missingFrom, BoundaryPhase.EndFailed, Time("proc-1", 2000));
            Assert.Equal(WindowDecisionKind.Unestablished, missingFromResult.Kind);
            Assert.Null(missingFromResult.From);
            Assert.Null(missingFromResult.To);

            var missingProtection = bounds.OnEnd(terms, null, BoundaryPhase.EndFailed, Time("proc-1", 2000));
            Assert.Equal(WindowDecisionKind.Unestablished, missingProtection.Kind);
            Assert.Null(missingProtection.From);
            Assert.Null(missingProtection.To);
            Assert.False(missingProtection.Clamped);
        }

        //◆ Scope:
        //◆   Covers:     Contained, touching and transitively overlapping extents union once.
        //◆   Excludes:   Selected frame deduplication, which belongs to the encoder.
        [Fact]
        public void Merge_UnionsTouchingAndOverlappingWindowsExactlyOnce()
        {
            var union = Union();
            var contained = ImmutableArray.Create(
                Window("w-outer", "profile-1", "domain-1", 100, 600),
                Window("w-inner", "profile-1", "domain-1", 250, 500));

            var jobs = union.Merge(contained);

            Assert.Equal(1, jobs.Length);
            Assert.Equal(100L, jobs[0].FirstTick);
            Assert.Equal(600L, jobs[0].LastTick);
            Assert.Equal(2, jobs[0].WindowIds.Length);
            Assert.Contains("w-outer", jobs[0].WindowIds);
            Assert.Contains("w-inner", jobs[0].WindowIds);

            var transitive = ImmutableArray.Create(
                Window("a", "profile-1", "domain-1", 0, 100),
                Window("b", "profile-1", "domain-1", 100, 200),
                Window("c", "profile-1", "domain-1", 200, 300));
            var transitiveJobs = union.Merge(transitive);
            Assert.Equal(1, transitiveJobs.Length);
            Assert.Equal(0L, transitiveJobs[0].FirstTick);
            Assert.Equal(300L, transitiveJobs[0].LastTick);
            Assert.Equal(3, transitiveJobs[0].WindowIds.Length);
        }

        //◆ Scope:        Profiles and clock domains split jobs, and mixed executions make the union unestablished.
        [Fact]
        public void Merge_SeparatesProfilesAndClockDomains_AndRefusesMixedExecutions()
        {
            var union = Union();
            var disjoint = ImmutableArray.Create(
                Window("w-a", "profile-1", "domain-1", 100, 200),
                Window("w-b", "profile-2", "domain-1", 100, 200),
                Window("w-c", "profile-1", "domain-2", 100, 200));

            var jobs = union.Merge(disjoint);
            Assert.Equal(3, jobs.Length);
            var distinctJobIds = new HashSet<string> { jobs[0].JobId, jobs[1].JobId, jobs[2].JobId };
            Assert.Equal(3, distinctJobIds.Count);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Vary one grouping key while fixing window id, execution and ticks.
            //◇   Because:    Different job ids then prove that the changed key participates in the digest.
            var sharedWindowBaseline = union.Merge(ImmutableArray.Create(
                Window("w-shared", "profile-1", "domain-1", 100, 200, "exec-1")))[0].JobId;
            var differentProfileOnly = union.Merge(ImmutableArray.Create(
                Window("w-shared", "profile-2", "domain-1", 100, 200, "exec-1")))[0].JobId;
            var differentDomainOnly = union.Merge(ImmutableArray.Create(
                Window("w-shared", "profile-1", "domain-2", 100, 200, "exec-1")))[0].JobId;
            Assert.NotEqual(sharedWindowBaseline, differentProfileOnly);
            Assert.NotEqual(sharedWindowBaseline, differentDomainOnly);

            var mixedExecutions = ImmutableArray.Create(
                Window("w-x", "profile-1", "domain-1", 100, 200, "exec-1"),
                Window("w-y", "profile-1", "domain-1", 300, 400, "exec-2"));
            Assert.True(union.Merge(mixedExecutions).IsDefault);
        }

        //◆ Scope:
        //◆   Covers:     Reordered frozen windows retain the canonical job id and original window ids.
        //◆   Excludes:   Recovery execution or job persistence.
        [Fact]
        public void Merge_IsCanonicalAcrossOrderRetryAndRecoveryInputs()
        {
            var union = Union();
            var first = Window("w-1", "profile-1", "domain-1", 100, 200, "exec-1");
            var second = Window("w-2", "profile-1", "domain-1", 150, 300, "exec-1");

            var inOrder = union.Merge(ImmutableArray.Create(first, second));
            var reordered = union.Merge(ImmutableArray.Create(second, first));
            var retried = union.Merge(ImmutableArray.Create(first, second, first));

            Assert.Equal(1, inOrder.Length);
            Assert.Equal(inOrder[0].JobId, reordered[0].JobId);
            Assert.Equal(inOrder[0].JobId, retried[0].JobId);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Compare window ids with explicit SequenceEqual.
            //◇   Because:    The immutable array's default equality can compare backing identity rather than element
            //◇               order.
            Assert.True(inOrder[0].WindowIds.SequenceEqual(reordered[0].WindowIds));
            Assert.True(inOrder[0].WindowIds.SequenceEqual(retried[0].WindowIds));
            Assert.Equal(2, retried[0].WindowIds.Length);
        }

        //◆ Scope:        Conflicting duplicate IDs and malformed entries leave the union unestablished.
        [Fact]
        public void Merge_RefusesConflictingDuplicateIdsAndMalformedWindows()
        {
            var union = Union();
            var conflicting = ImmutableArray.Create(
                Window("w-1", "profile-1", "domain-1", 100, 200),
                Window("w-1", "profile-1", "domain-1", 999, 1000));
            Assert.True(union.Merge(conflicting).IsDefault);

            var emptyId = ImmutableArray.Create(
                Window("w-ok", "profile-1", "domain-1", 100, 200),
                Window("", "profile-1", "domain-1", 300, 400));
            Assert.True(union.Merge(emptyId).IsDefault);

            var invertedBounds = ImmutableArray.Create(
                Window("w-ok", "profile-1", "domain-1", 100, 200),
                Window("w-bad", "profile-1", "domain-1", 500, 400));
            Assert.True(union.Merge(invertedBounds).IsDefault);

            var mismatchedWindowDomain = ImmutableArray.Create(
                Window("w-ok", "profile-1", "domain-1", 100, 200),
                Window("w-bad", "profile-1", "domain-1", 300, 400, toDomain: "domain-2"));
            Assert.True(union.Merge(mismatchedWindowDomain).IsDefault);
        }

        //◆ Scope:        Empty closed membership and a null-command global window are distinct legal inputs.
        [Fact]
        public void Merge_ReturnsEmpty_ForEmptyInput_AndParticipatesNullCommandGlobalWindow()
        {
            var union = Union();

            Assert.True(union.Merge(ImmutableArray<WindowFact>.Empty).IsEmpty);

            var globalAndOrdinary = ImmutableArray.Create(
                Window("w-global", "profile-1", "domain-1", 100, 200),
                Window("w-command", "profile-1", "domain-1", 150, 300, "exec-1"));
            var jobs = union.Merge(globalAndOrdinary);

            Assert.Equal(1, jobs.Length);
            Assert.Equal(100L, jobs[0].FirstTick);
            Assert.Equal(300L, jobs[0].LastTick);
        }
    }
}
