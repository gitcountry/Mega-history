// ◆ Compact spine and one coverage text at a time; these assertions supply no execution or evidence ledger.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation
{
    public sealed class BoundedProjectionUnitTest
    {
        [Fact]
        public void BoundedRun_OrdersCanonicalKeysWithCommandFirstAndOriginalStableOrdinals()
        {
            IProjectionRules projection = new ProjectionRules();
            var keys = ImmutableArray.Create(
                new TimelineOrderKey(8, TimelineEntryKind.Lifecycle, 0),
                new TimelineOrderKey(8, TimelineEntryKind.Command, 7),
                new TimelineOrderKey(2, TimelineEntryKind.Command, 20),
                new TimelineOrderKey(8, TimelineEntryKind.Lifecycle, 1),
                new TimelineOrderKey(8, TimelineEntryKind.Command, 3));
            Assert.Equal(new[] { 2, 4, 1, 0, 3 }, projection.OrderRun(keys, 5));
            Assert.Equal(new[] { 0, 1 }, projection.OrderRun(ImmutableArray.Create(
                new TimelineOrderKey(3, TimelineEntryKind.Command, 9),
                new TimelineOrderKey(3, TimelineEntryKind.Command, 9)), 2));
        }

        [Fact]
        public void RunBoundaryComparison_PreservesTheSameGlobalTieRuleWithoutKeepingTheHistory()
        {
            IProjectionRules projection = new ProjectionRules();
            var first = new TimelineOrderKey(41, TimelineEntryKind.Command, 900);
            var next = new TimelineOrderKey(41, TimelineEntryKind.Lifecycle, 0);
            Assert.True(projection.CompareTimelineOrder(first, next) < 0);
            Assert.True(projection.CompareTimelineOrder(next, first) > 0);
            Assert.True(projection.CompareTimelineOrder(first, new TimelineOrderKey(41, TimelineEntryKind.Command, 901)) < 0);
            Assert.True(projection.CompareTimelineOrder(new TimelineOrderKey(40, TimelineEntryKind.Lifecycle, 1000), first) < 0);
            Assert.Equal(0, projection.CompareTimelineOrder(first, new TimelineOrderKey(41, TimelineEntryKind.Command, 900)));
        }

        [Fact]
        public void RunAdmission_PreservesEmptyAndRejectsMissingForeignKindsOrAnOversizedPrivateBatch()
        {
            IProjectionRules projection = new ProjectionRules();
            Assert.Empty(projection.OrderRun(ImmutableArray<TimelineOrderKey>.Empty, 2));
            Assert.Throws<ArgumentException>(() => projection.OrderRun(default(ImmutableArray<TimelineOrderKey>), 2));
            Assert.Throws<ArgumentException>(() => projection.OrderRun(ImmutableArray.Create(new TimelineOrderKey(1, TimelineEntryKind.Command, 0), new TimelineOrderKey(2, TimelineEntryKind.Command, 1)), 1));
            Assert.Throws<ArgumentException>(() => projection.OrderRun(ImmutableArray.Create<TimelineOrderKey>((TimelineOrderKey)null), 1));
            Assert.Throws<ArgumentException>(() => projection.CompareTimelineOrder(new TimelineOrderKey(1, (TimelineEntryKind)99, 0), new TimelineOrderKey(1, TimelineEntryKind.Command, 0)));
            Assert.Throws<ArgumentException>(() => projection.CompareTimelineOrder(new TimelineOrderKey(1, TimelineEntryKind.Command, -1), new TimelineOrderKey(1, TimelineEntryKind.Command, 0)));
        }

        [Fact]
        public void LegacyHeader_ProjectsOnlyItsRetainedFields_WithoutInventingAPinOrLoadingLedgers()
        {
            var references = new ExternalReferences("run", "雪\uD800", "attempt");
            var terminal = new TerminalSnapshot("end", TerminalOutcome.Failed, 7, 11, null, new TerminalBasis(BasisKind.Lifecycle, "normal-end"));
            var policy = new FrozenPolicyResolution(FrozenPolicyKind.Unavailable, null, null, InvalidSettingsReason.None);
            var execution = new SealedExecution(new LegacySealedExecutionHeader(11, references, terminal));
            var source = Header(execution, policy);
            IProjectionRules projection = new ProjectionRules();

            ExecutionSpine spine = projection.ProjectSpine(source);

            Assert.Equal("execution", spine.ExecutionId);
            Assert.Same(references, spine.ExternalReferences);
            Assert.Same(terminal, spine.Terminal);
            Assert.Same(policy, spine.Policy);
            Assert.Equal(Completeness.Incomplete, spine.Completeness);
            Assert.Null(spine.Series);
            Assert.Null(execution.Pin);
            Assert.Null(execution.Summary);
            Assert.Equal(ContentKind.FailureOrInterruption, projection.SelectContent(terminal));
        }

        [Fact]
        public void PinnedHeader_UsesTheExactSummaryActivationAndTerminal_WithoutCommandHighWaterAsCount()
        {
            var sourceBinding = new ExecutionBinding(new StorageRoot("root"), "execution", "activation");
            var references = new ExternalReferences(null, "script", null);
            var policy = new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None);
            var activation = new ActivationSnapshot(sourceBinding, "invocation", references, null, policy, null, null, 1, "meaning", 1);
            var terminal = new TerminalSnapshot("end", TerminalOutcome.Succeeded, 900, 901, null, null);
            var summary = new ExecutionSummary(activation, terminal, null, 2, 900, 40, null, false);
            var execution = new SealedExecution(new ExecutionHistoryPin(sourceBinding, 901, 4200, "tail"), summary);
            IProjectionRules projection = new ProjectionRules();

            ExecutionSpine spine = projection.ProjectSpine(Header(execution, policy));

            Assert.Same(references, spine.ExternalReferences);
            Assert.Same(terminal, spine.Terminal);
            Assert.Same(policy, spine.Policy);
            Assert.Equal(2L, summary.DistinctCommandCount);
            Assert.Equal(900, summary.CommandHighWater);
            Assert.Equal(ContentKind.Success, projection.SelectContent(terminal));
        }

        [Fact]
        public void CoverageText_ProjectsOnePolicyOrGapWithoutACollection_AndKeepsUnknownTiming()
        {
            IProjectionRules projection = new ProjectionRules();
            Assert.Null(projection.PolicyLimit(new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "digest", null, InvalidSettingsReason.None)));
            Assert.Equal("Policy Invalid reason=Malformed", projection.PolicyLimit(new FrozenPolicyResolution(FrozenPolicyKind.Invalid, "digest", null, InvalidSettingsReason.Malformed)));
            Assert.Equal("Policy NoConfiguredCoverage", projection.PolicyLimit(new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None)));
            var gap = new EvidenceGap("gap", null, EvidenceRequirement.Required, GapKind.SourceNeverStarted, "stage", null, null, "unavailable");
            Assert.Equal("Gap SourceNeverStarted source=unavailable requirement=Required from=unavailable to=unavailable", projection.GapLimit(gap));
        }

        [Fact]
        public void MissingOrUnrecognizedHeaders_AreNotCompletedByProjection()
        {
            IProjectionRules projection = new ProjectionRules();
            Assert.Throws<ArgumentNullException>(() => projection.ProjectSpine(null));
            Assert.Throws<ArgumentException>(() => projection.ProjectSpine(Header(null, new FrozenPolicyResolution(FrozenPolicyKind.Unavailable, null, null, InvalidSettingsReason.None))));
            Assert.Throws<ArgumentNullException>(() => projection.SelectContent(null));
            Assert.Throws<ArgumentException>(() => projection.SelectContent(new TerminalSnapshot("end", (TerminalOutcome)900, 0, 1, null, null)));
            Assert.Throws<ArgumentNullException>(() => projection.PolicyLimit(null));
            Assert.Throws<ArgumentException>(() => projection.PolicyLimit(new FrozenPolicyResolution((FrozenPolicyKind)900, null, null, InvalidSettingsReason.None)));
            Assert.Throws<ArgumentNullException>(() => projection.GapLimit(null));
        }

        private static SourceManifest Header(SealedExecution execution, FrozenPolicyResolution policy)
        {
            var binding = new ExecutionBinding(new StorageRoot("root"), "execution", "activation");
            return new SourceManifest(new SealedSourceReference(binding, "manifest", 12, execution != null && execution.Storage == SealedExecutionStorage.LegacyEmbedded ? 6 : 7),
                new SealedSourceCounts(null, null, null, null, null, null), policy, null, Completeness.Incomplete, execution);
        }
    }
}
