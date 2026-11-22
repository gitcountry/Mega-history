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
            string rule, reason;
            Assert.Equal(RulePaths.Resolution.Resolved, RulePaths.Resolve(
                ImmutableArray.Create("Tests", "Browser", "Orders", "Unused", "Save"),
                ImmutableArray.Create("Tests"), ImmutableArray.Create(0, 1, -1), out rule, out reason));
            Assert.Equal("Browser/Orders/Save", rule);
            Assert.Null(reason);
        }

        [Fact]
        public void Resolve_SeparatesAnOrdinalPrefixNonmatch_FromAnInvalidRule()
        {
            string rule, reason;
            Assert.Equal(RulePaths.Resolution.OutsidePrefix, RulePaths.Resolve(
                ImmutableArray.Create("tests", "Browser", "Orders", "Save"),
                ImmutableArray.Create("Tests"), ImmutableArray.Create(0, 1, 2), out rule, out reason));
            Assert.Null(rule);
            Assert.NotNull(reason);
            Assert.Equal(RulePaths.Resolution.Invalid, RulePaths.Resolve(
                ImmutableArray.Create("Tests", "Browser", "Orders"),
                ImmutableArray.Create("Tests"), ImmutableArray.Create(0, 1, 2), out rule, out reason));
            Assert.Null(rule);
            Assert.NotNull(reason);
        }

        [Fact]
        public void Resolve_RefusesInvalidSegmentsAndSelections_WithoutInventingAnAlias()
        {
            string rule, reason;
            foreach (string invalid in new[] { "lower", "Bad_Name", "9Rule", "Bad/Name", "\u00c9lite", "" })
            {
                Assert.Equal(RulePaths.Resolution.Invalid, RulePaths.Resolve(
                    ImmutableArray.Create("Browser", "Orders", invalid), ImmutableArray<string>.Empty,
                    ImmutableArray.Create(0, 1, 2), out rule, out reason));
                Assert.Null(rule);
                Assert.NotNull(reason);
            }
            Assert.Equal(RulePaths.Resolution.Invalid, RulePaths.Resolve(default(ImmutableArray<string>),
                ImmutableArray<string>.Empty, ImmutableArray.Create(0, 1, 2), out rule, out reason));
            Assert.Equal(RulePaths.Resolution.Invalid, RulePaths.Resolve(ImmutableArray.Create("Browser", "Orders", "Save"),
                ImmutableArray<string>.Empty, ImmutableArray.Create(0, 1), out rule, out reason));
        }
    }
}
