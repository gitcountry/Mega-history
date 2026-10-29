// ◆ Pure projections of admitted ordering keys and the sealed descriptor; ledger streaming belongs to its copier.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation
{
    public sealed class ProjectionRulesUnitTest
    {
        private readonly IProjectionRules _rules = new ProjectionRules();

        [Fact]
        public void Derive_SelectsSuccessContent_ForASucceededTerminal()
        { Assert.Equal(ContentKind.Success, _rules.SelectContent(Terminal(TerminalOutcome.Succeeded))); }

        [Fact]
        public void Derive_SelectsFailureOrInterruptionContent_ForFailedAndInterruptedTerminals()
        {
            Assert.Equal(ContentKind.FailureOrInterruption, _rules.SelectContent(Terminal(TerminalOutcome.Failed)));
            Assert.Equal(ContentKind.FailureOrInterruption, _rules.SelectContent(Terminal(TerminalOutcome.Interrupted)));
        }

        [Fact]
        public void Derive_CarriesTheRecordTerminalAndFrozenExecutionContextUnchanged()
        {
            SourceManifest source = Source(); ExecutionSpine spine = _rules.ProjectSpine(source);
            Assert.Equal(source.Reference.Binding.ExecutionId, spine.ExecutionId);
            Assert.Same(source.Execution.Legacy.Terminal, spine.Terminal);
            Assert.Same(source.Execution.Legacy.ExternalReferences, spine.ExternalReferences);
            Assert.Same(source.Policy, spine.Policy); Assert.Same(source.Series, spine.Series);
            Assert.Equal(source.Completeness, spine.Completeness);
        }

        [Fact]
        public void Derive_MergesTimelineByAdmissionAndLifecycleRevision_WhenCommandResultsWereRecordedLater()
        {
            var keys = ImmutableArray.Create(new TimelineOrderKey(2, TimelineEntryKind.Command, 0),
                new TimelineOrderKey(4, TimelineEntryKind.Command, 1), new TimelineOrderKey(3, TimelineEntryKind.Lifecycle, 0));
            Assert.Equal(new[] { 0, 2, 1 }, _rules.OrderRun(keys, 3));
        }

        [Fact]
        public void Derive_MergesTimelineByRevision_WhenSourceListsAreNotInRevisionOrder()
        {
            var keys = ImmutableArray.Create(new TimelineOrderKey(9, TimelineEntryKind.Command, 0),
                new TimelineOrderKey(1, TimelineEntryKind.Command, 1), new TimelineOrderKey(4, TimelineEntryKind.Lifecycle, 0),
                new TimelineOrderKey(1, TimelineEntryKind.Lifecycle, 1));
            Assert.Equal(new[] { 1, 3, 2, 0 }, _rules.OrderRun(keys, 4));
        }

        [Fact]
        public void Derive_MergesALargeInterleavedHistoryInRevisionOrder_WhetherOrderedOrReversed()
        {
            foreach (bool reverse in new[] { false, true })
            {
                var keys = new TimelineOrderKey[2049];
                for (int at = 0; at < keys.Length; at++)
                    keys[at] = new TimelineOrderKey(reverse ? keys.Length - at : at + 1, at % 2 == 0 ? TimelineEntryKind.Command : TimelineEntryKind.Lifecycle, at);
                var frozen = ImmutableArray.Create(keys); ImmutableArray<int> order = _rules.OrderRun(frozen, keys.Length);
                for (int at = 0; at < keys.Length; at++) Assert.Equal(at + 1, frozen[order[at]].Revision);
                Assert.Equal(reverse ? keys.Length : 1, frozen[0].Revision);
            }
        }

        [Fact]
        public void Derive_ListsNoCoverageLimit_ForAResolvedPolicyWithoutGaps()
        { Assert.Null(_rules.PolicyLimit(new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "digest", null, InvalidSettingsReason.None))); }

        [Fact]
        public void Derive_ListsEachGapInSourceOrderWithItsKindSourceRequirementAndInterval()
        {
            var gap = new EvidenceGap("gap", new EvidenceObligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional, null),
                EvidenceRequirement.Required, GapKind.CaptureMissing, "stage", null, null, "diagnostic");
            Assert.Equal("Gap CaptureMissing source=BrowserFrames requirement=Required from=unavailable to=unavailable", _rules.GapLimit(gap));
        }

        [Fact]
        public void Derive_ListsTheFailedResolutionBeforeTheGaps_AndKeepsNoConfiguredCoverageDistinct()
        {
            Assert.Equal("Policy Invalid reason=OldFormat", _rules.PolicyLimit(new FrozenPolicyResolution(FrozenPolicyKind.Invalid, "digest", null, InvalidSettingsReason.OldFormat)));
            Assert.Equal("Policy NoConfiguredCoverage", _rules.PolicyLimit(new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None)));
            Assert.Equal("Policy Unavailable", _rules.PolicyLimit(new FrozenPolicyResolution(FrozenPolicyKind.Unavailable, null, null, InvalidSettingsReason.None)));
        }

        [Fact]
        public void Derive_RepeatsIdentically_AndLeavesTheSourceUnchanged()
        {
            SourceManifest source = Source(); ExecutionSpine first = _rules.ProjectSpine(source), second = _rules.ProjectSpine(source);
            Assert.Same(first.Terminal, second.Terminal); Assert.Same(first.Policy, second.Policy);
            Assert.Same(source.Execution.Legacy.ExternalReferences, first.ExternalReferences);
            Assert.Null(source.Counts.Commands); Assert.Equal("manifest", source.Reference.ManifestDigest);
        }

        [Fact]
        public void Derive_RefusesAMissingSource()
        { Assert.Throws<ArgumentNullException>(() => _rules.ProjectSpine(null)); }

        [Fact]
        public void Derive_RefusesAProposalWithoutItsSealedDigest()
        { SourceManifest source = Source(); Assert.Throws<ArgumentException>(() => _rules.ProjectSpine(new SourceManifest(new SealedSourceReference(source.Reference.Binding, null, 1, 6), source.Counts, source.Policy, source.Series, source.Completeness, source.Execution))); }

        [Fact]
        public void Derive_RefusesASourceWithoutItsExecutionTerminalOrFrozenPolicy()
        {
            SourceManifest source = Source();
            Assert.Throws<ArgumentException>(() => _rules.ProjectSpine(new SourceManifest(source.Reference, source.Counts, null, null, source.Completeness, source.Execution)));
            Assert.Throws<ArgumentException>(() => _rules.ProjectSpine(new SourceManifest(source.Reference, source.Counts, source.Policy, null, source.Completeness, null)));
            Assert.Throws<ArgumentNullException>(() => _rules.ProjectSpine(new SourceManifest(source.Reference, source.Counts, source.Policy, null, source.Completeness,
                new SealedExecution(new LegacySealedExecutionHeader(1, null, null)))));
        }

        private static TerminalSnapshot Terminal(TerminalOutcome outcome)
        { return new TerminalSnapshot("end", outcome, 8, 9, null, null); }
        private static SourceManifest Source()
        {
            var binding = new Mega.TestExecution.Enforces_SingleExecutionWriter.ExecutionBinding(new Mega.TestExecution.Enforces_SingleExecutionWriter.StorageRoot("source"), "execution", "activation");
            return new SourceManifest(new SealedSourceReference(binding, "manifest", 4, 6), new SealedSourceCounts(null, null, null, null, null, null),
                new FrozenPolicyResolution(FrozenPolicyKind.Invalid, "policy", null, InvalidSettingsReason.OldFormat), new SampleSeriesReference(2, "series", 3), Completeness.Incomplete,
                new SealedExecution(new LegacySealedExecutionHeader(9, new ExternalReferences("run", "雪\uD800", null), Terminal(TerminalOutcome.Failed))));
        }
    }
}
