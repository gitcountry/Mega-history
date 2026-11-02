//◆ Declares owed protected bounds and canonical closed-window union.
//◆ Best-known arts: interval algebra; independent boundary-value oracle.
//◇ Minimal sufficiency: One pure rule serves Capture and Recovery without duplicated grouping logic.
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

        private static CaptureTerms Terms(TimeSpan leadIn, TimeSpan activeMaximum)
        {
            return new CaptureTerms(TimeSpan.FromSeconds(1), 1, 1, 1, 1, leadIn, activeMaximum, 1, 1, 1, 1, 0,
                TimeSpan.FromSeconds(1), 1);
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

        //◆ Keep clock domain and uncertain represented-time distinctions carried through the derived From.
        [Fact]
        public void OnStart_UsesDeclaredLeadInCapAndOriginalOperationObservation()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            var operationStart = Time("proc-1", 1_000_000_000L);
            var spec = Bounds().OnStart(terms, TimeSpan.FromSeconds(30), operationStart);

            Assert.Equal(900_000_000L, spec.From.ReceiptTick);
            Assert.Equal("proc-1", spec.From.ClockDomain);
            Assert.False(spec.From.SourceKnown);
            Assert.Equal(Disposition.Unavailable, spec.From.UtcDisposition);
            Assert.Equal(TimeShape.Point, spec.From.Shape);
            Assert.Equal(TimeSpan.FromTicks(1), spec.From.Precision);
            Assert.Equal(TimeSpan.FromSeconds(40), spec.Cap);
        }

        //◆ A declared line timeout past the authored active-protection budget never extends the cap, and a
        //◆ lead-in subtraction legitimately produces a negative coordinate.
        [Fact]
        public void OnStart_CapsTheActivePartAtActiveProtectionMaximum()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            var operationStart = Time("proc-1", 50_000_000L);
            var spec = Bounds().OnStart(terms, TimeSpan.FromSeconds(120), operationStart);

            Assert.Equal(TimeSpan.FromSeconds(100), spec.Cap);
            Assert.Equal(-50_000_000L, spec.From.ReceiptTick);
        }

        //◆ Failed/NotPerformed/healthy ends and hard-cut timeout use independent expected bounds, not the
        //◆ subject algorithm.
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

        //◆ An execution-level boundary nothing authored caused is bounded by the RECENT lead-in before its own
        //◆ observation. A twenty-minute run's deadline is the decisive case: a fabricated execution start would
        //◆ have produced the run's first hundred protected seconds, which contain no footage of this event.
        [Fact]
        public void OnExecutionBoundary_UsesRecentLeadInForALateDeadlineNotTheFirstProtectedSeconds()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            var observed = Time("proc-1", 12_000_000_000L);

            var decision = Bounds().OnExecutionBoundary(terms, ImmutableArray<ProtectionSpec>.Empty, observed);

            Assert.Equal(WindowDecisionKind.Window, decision.Kind);
            //◆ Twenty minutes minus the ten-second lead-in, not the -100,000,000..0 extent an invented
            //◆ execution start plus its hundred-second protection budget would have given.
            Assert.Equal(11_900_000_000L, decision.From.ReceiptTick);
            Assert.Equal(100_000_000L, decision.To.ReceiptTick - decision.From.ReceiptTick);
            //◆ To is the caller's own observation object, and nothing is clamped by a protection budget here.
            Assert.Same(observed, decision.To);
            Assert.False(decision.Clamped);
            //◆ The unextended From is a derived coordinate: no source occurrence and no UTC is claimed for it.
            Assert.Equal("proc-1", decision.From.ClockDomain);
            Assert.False(decision.From.SourceKnown);
            Assert.Equal(Disposition.Unavailable, decision.From.UtcDisposition);
            Assert.Equal(TimeShape.Point, decision.From.Shape);
            Assert.Equal(TimeSpan.FromTicks(1), decision.From.Precision);

            //◆ A missing held array is no protection at all, never a dereference.
            var missingHeld = Bounds().OnExecutionBoundary(terms, default(ImmutableArray<ProtectionSpec>), observed);
            Assert.Equal(WindowDecisionKind.Window, missingHeld.Kind);
            Assert.Equal(11_900_000_000L, missingHeld.From.ReceiptTick);
        }

        //◆ Only a physically held protection of the observation's OWN clock that still covers it may pull the
        //◆ extent earlier, and then the extent carries that protection's own recorded coordinate rather than a
        //◆ derived stand-in. The earliest such protection wins, so the answer cannot depend on hold order.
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
            //◆ That protection's own observation, not a rebuilt coordinate: its provenance travels.
            Assert.Same(earlier.From, one.From);
            Assert.True(one.From.SourceKnown);
            Assert.Same(observed, one.To);
            Assert.False(one.Clamped);

            //◆ Earliest wins, in either hold order.
            var forward = Bounds().OnExecutionBoundary(terms, ImmutableArray.Create(earlier, earliest), observed);
            var reversed = Bounds().OnExecutionBoundary(terms, ImmutableArray.Create(earliest, earlier), observed);
            Assert.Equal(300_000_000L, forward.From.ReceiptTick);
            Assert.Equal(300_000_000L, reversed.From.ReceiptTick);

            //◆ Another clock's ticks are never measured against this observation, however early they look.
            var foreign = Bounds().OnExecutionBoundary(terms, ImmutableArray.Create(foreignClock), observed);
            Assert.Equal(900_000_000L, foreign.From.ReceiptTick);
            Assert.False(foreign.From.SourceKnown);

            //◆ A protection starting exactly at the lead-in floor adds no earlier coverage, so the extent keeps
            //◆ its own derived coordinate rather than silently adopting that protection's.
            var atFloor = new ProtectionSpec(Time("proc-1", 900_000_000L), TimeSpan.FromSeconds(100));
            var flush = Bounds().OnExecutionBoundary(terms, ImmutableArray.Create(atFloor), observed);
            Assert.Equal(900_000_000L, flush.From.ReceiptTick);
            Assert.False(flush.From.SourceKnown);
        }

        //◆ This rule reads no liveness and no resolution state: an extent whose command already ended but whose
        //◆ own coverage still reaches the observation is physically held context and applies, while a stale one
        //◆ whose coverage ended first applies to nothing. The two are separated by one tick.
        [Fact]
        public void OnExecutionBoundary_SeparatesAStillCoveringEndedExtentFromAStaleOne()
        {
            var terms = Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
            var observed = Time("proc-1", 1_000_000_000L);
            var from = Time("proc-1", 400_000_000L);

            //◆ Coverage ends exactly at the observation: inclusive, so it still provides context.
            var stillCovering = new ProtectionSpec(from, TimeSpan.FromTicks(600_000_000L));
            var covering = Bounds().OnExecutionBoundary(terms, ImmutableArray.Create(stillCovering), observed);
            Assert.Equal(400_000_000L, covering.From.ReceiptTick);
            Assert.Same(from, covering.From);

            //◆ One tick short of the observation: stale, and the extent falls back to its recent lead-in.
            var stale = new ProtectionSpec(from, TimeSpan.FromTicks(599_999_999L));
            var staleCase = Bounds().OnExecutionBoundary(terms, ImmutableArray.Create(stale), observed);
            Assert.Equal(WindowDecisionKind.Window, staleCase.Kind);
            Assert.Equal(900_000_000L, staleCase.From.ReceiptTick);
            Assert.False(staleCase.From.SourceKnown);
            Assert.Same(observed, staleCase.To);
        }

        //◆ A missing observation, an observation with no established clock, missing terms and a lead-in no tick
        //◆ coordinate can carry are each honestly unestablished rather than a guessed bound. An arithmetically
        //◆ invalid or inapplicable protection is simply skipped: the extent is still the plain recent lead-in.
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
            //◆ The unestablished answer carries the caller's own observation, not an invented stand-in.
            Assert.Same(noDomain, domainless.From);
            Assert.Same(noDomain, domainless.To);

            var termless = bounds.OnExecutionBoundary(null, none, Time("proc-1", 1_000_000_000L));
            Assert.Equal(WindowDecisionKind.Unestablished, termless.Kind);

            //◆ Subtracting the lead-in would leave no representable coordinate.
            var tinyLeadIn = Terms(TimeSpan.FromTicks(100), TimeSpan.FromSeconds(90));
            var underflow = bounds.OnExecutionBoundary(tinyLeadIn, none, Time("proc-1", long.MinValue + 50));
            Assert.Equal(WindowDecisionKind.Unestablished, underflow.Kind);

            //◆ A negative cap, a cap no coordinate can carry, a protection starting after the event and a
            //◆ missing entry are each inapplicable; none extends the extent and none throws.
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

        //◆ NotPerformed is a candidate like EndFailed; this rule never distinguishes footage from release on its
        //◆ own, since it has no trigger to qualify one.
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

        //◆ A mismatched or empty domain, a cap addition that cannot fit a long coordinate, an invalid phase and
        //◆ a missing end/From/protection are all Unestablished without dereferencing the missing value; the
        //◆ irrelevant payload coincides with From (or stays null when From itself is missing), never an
        //◆ invented value.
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

        //◆ 100..600 containing 250..500 unions to one job spanning the outer extent; transitive touching and
        //◆ equal endpoints cannot duplicate observations into separate jobs (the encoder's own union of frame
        //◆ observations is a distinct, separately-owned guarantee, not this extent).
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

        //◆ Equal numeric ticks are not cross-domain time or permission to mix executions/profiles.
        //◆ Domain compatibility is the exact ClockDomain string; mismatched domains never merge.
        [Fact]
        public void Merge_KeepsDisjointProfilesDomainsAndExecutionsSeparate()
        {
            var union = Union();
            var disjoint = ImmutableArray.Create(
                Window("w-a", "profile-1", "domain-1", 100, 200),
                Window("w-b", "profile-2", "domain-1", 100, 200),
                Window("w-c", "profile-1", "domain-2", 100, 200));

            var jobs = union.Merge(disjoint);
            Assert.Equal(3, jobs.Length);
            //◇ A body that dropped profile or domain from the JobId would still pass the length/extent checks
            //◇ above; distinct ids for three disjoint scopes discriminates that.
            var distinctJobIds = new HashSet<string> { jobs[0].JobId, jobs[1].JobId, jobs[2].JobId };
            Assert.Equal(3, distinctJobIds.Count);

            //◇ Those three already carry distinct WindowIds, so equal ids there would not by itself prove
            //◇ profile/domain participate in the digest. These two single-window Merge calls hold the
            //◇ WindowId/ticks/execution fixed and vary only one grouping key, so a BuildJob that dropped either
            //◇ would wrongly answer the same JobId here.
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

        //◆ The same frozen canonical windows produce the same job identity and original WindowIds after
        //◆ recovery.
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
            //◇ ImmutableArray<string>'s own IEquatable compares backing-array reference, not elements; xUnit's
            //◇ default comparer would prefer that over an order-sensitive elementwise check, so SequenceEqual is
            //◇ explicit here (the repo idiom in Assertion.Unit___AuthoredCommandRules.cs).
            Assert.True(inOrder[0].WindowIds.SequenceEqual(reordered[0].WindowIds));
            Assert.True(inOrder[0].WindowIds.SequenceEqual(retried[0].WindowIds));
            Assert.Equal(2, retried[0].WindowIds.Length);
        }

        //◆ A conflicting duplicate WindowId fails closed, mixed non-null execution identities are
        //◆ unestablished, and no malformed entry (empty id, inverted bounds, a window whose own From/To
        //◆ disagree on domain) is silently dropped from an otherwise-healthy result.
        [Fact]
        public void Merge_ReturnsDefault_ForConflictingDuplicateWindowIdsOrMixedExecutions()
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

        //◆ An empty closed-window set is genuinely no windows; a legal null-Command global failure window
        //◆ merges within the same execution's per-record scope as ordinary windows.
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
