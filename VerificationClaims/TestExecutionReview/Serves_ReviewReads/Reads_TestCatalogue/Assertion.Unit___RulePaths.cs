//◆ Scope: Check explicit rule selection, ordinal home scope and invalid form without collapsing them into a result.
using System.Collections.Immutable;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    //◇ CiteReliedOnFact:
    //◇   Source: MEGA.RulePath@1
    //◇   Fact: A rule has three ASCII PascalCase segments selected explicitly after the declared root prefix.
    public sealed class RulePathsUnitTest
    {
        [Fact]
        public void Resolve_SelectsDeclaredTokensIncludingAnEndRelativePart_WithoutRewritingThem()
        {
            RuleResolution answer = RulePaths.Resolve(
                ImmutableArray.Create("Tests", "Browser", "Orders", "Unused", "Save"),
                ImmutableArray.Create("Tests"), ImmutableArray.Create(0, 1, -1));
            Assert.Equal(RuleResolutionStatus.Resolved, answer.Status);
            Assert.Equal("Browser/Orders/Save", answer.Rule);
            Assert.Null(answer.Reason);
        }

        [Fact]
        public void Resolve_SeparatesAnOrdinalPrefixNonmatch_FromAnInvalidRule()
        {
            RuleResolution outside = RulePaths.Resolve(
                ImmutableArray.Create("tests", "Browser", "Orders", "Save"),
                ImmutableArray.Create("Tests"), ImmutableArray.Create(0, 1, 2));
            Assert.Equal(RuleResolutionStatus.OutsidePrefix, outside.Status);
            Assert.Null(outside.Rule);
            Assert.NotNull(outside.Reason);
            Assert.Equal("tests outside the declared prefix: 7", RulePaths.OutsideScopeReason(7));
            Assert.Null(RulePaths.OutsideScopeReason(0));
            RuleResolution invalid = RulePaths.Resolve(
                ImmutableArray.Create("Tests", "Browser", "Orders"),
                ImmutableArray.Create("Tests"), ImmutableArray.Create(0, 1, 2));
            Assert.Equal(RuleResolutionStatus.Invalid, invalid.Status);
            Assert.Null(invalid.Rule);
            Assert.NotNull(invalid.Reason);
        }

        [Fact]
        public void Resolve_RefusesInvalidSegmentsAndSelections_WithoutInventingAnAlias()
        {
            foreach (string invalid in new[] { "lower", "Bad_Name", "9Rule", "Bad/Name", "\u00c9lite", "" })
            {
                RuleResolution answer = RulePaths.Resolve(
                    ImmutableArray.Create("Browser", "Orders", invalid), ImmutableArray<string>.Empty,
                    ImmutableArray.Create(0, 1, 2));
                Assert.Equal(RuleResolutionStatus.Invalid, answer.Status);
                Assert.Null(answer.Rule);
                Assert.NotNull(answer.Reason);
            }
            Assert.Equal(RuleResolutionStatus.Invalid, RulePaths.Resolve(default(ImmutableArray<string>),
                ImmutableArray<string>.Empty, ImmutableArray.Create(0, 1, 2)).Status);
            Assert.Equal(RuleResolutionStatus.Invalid, RulePaths.Resolve(ImmutableArray.Create("Browser", "Orders", "Save"),
                ImmutableArray<string>.Empty, ImmutableArray.Create(0, 1)).Status);
        }
    }
}
