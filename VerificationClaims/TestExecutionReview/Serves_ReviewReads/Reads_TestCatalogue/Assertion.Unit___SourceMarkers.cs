//◆ Scope: Check source attribution from explicit spans and literal comment markers without parsing a foreign language.
using System.Collections.Immutable;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    //◇ CiteReliedOnFact:
    //◇   Source: MEGA.CatalogueMarkers@1
    //◇   Fact: Source belongs to a located test; file Scope can apply to each test without guessing a method name.
    public sealed class SourceMarkersUnitTest
    {
        private static readonly CatalogueMarkers Syntax = new CatalogueMarkers("//", "Scope:", "Source:", "Because:");

        [Fact]
        public void ExplicitSpans_SelectTheirOwnCitations_AndShareOnlyTheFileScope()
        {
            ImmutableArray<CatalogueMarker> markers = CatalogueFiles.DecodeMarkers(
                "// Scope: Covers saves; excludes navigation\n// Source: rules@a\nfirst()\n// Source: rules@b\nsecond()", Syntax, false);
            var first = new CatalogueSpan(2, 3);
            var second = new CatalogueSpan(4, 5);
            ImmutableArray<CatalogueSpan> spans = ImmutableArray.Create(first, second);
            Assert.Equal("rules@a", SourceMarkers.Select(markers, CatalogueMarkerKind.Source, "tests", first, spans).Value);
            Assert.Equal("rules@b", SourceMarkers.Select(markers, CatalogueMarkerKind.Source, "tests", second, spans).Value);
            CatalogueText scope = SourceMarkers.Select(markers, CatalogueMarkerKind.Scope, "tests", second, spans);
            Assert.Equal(CatalogueTextOrigin.File, scope.Origin);
            Assert.Equal(CatalogueTextStanding.Present, scope.Standing);
            Assert.Equal("Covers saves; excludes navigation", scope.Value);
        }

        [Fact]
        public void UnpositionedTests_NeverBorrowAnotherCitation_WhileOneTestCanUseItsOnlyCitation()
        {
            ImmutableArray<CatalogueMarker> markers = CatalogueFiles.DecodeMarkers("// Source: rule@1\nanything", Syntax, false);
            var unknown = new CatalogueSpan(0, 0);
            CatalogueText single = SourceMarkers.Select(markers, CatalogueMarkerKind.Source, "tests", unknown,
                ImmutableArray.Create(unknown));
            Assert.Equal(CatalogueTextStanding.Present, single.Standing);
            CatalogueText several = SourceMarkers.Select(markers, CatalogueMarkerKind.Source, "tests", unknown,
                ImmutableArray.Create(unknown, unknown));
            Assert.Equal(CatalogueTextStanding.Ambiguous, several.Standing);
            Assert.Null(several.Value);
            Assert.Equal(CatalogueTextStanding.Missing, SourceMarkers.Select(ImmutableArray<CatalogueMarker>.Empty,
                CatalogueMarkerKind.Source, "tests", unknown, ImmutableArray.Create(unknown, unknown)).Standing);
        }

        [Fact]
        public void TestScopeOverridesFileScope_AndDuplicateOrMalformedSourcesStayExplicit()
        {
            var own = new CatalogueSpan(2, 4);
            ImmutableArray<CatalogueSpan> spans = ImmutableArray.Create(own);
            ImmutableArray<CatalogueMarker> markers = CatalogueFiles.DecodeMarkers(
                "// Scope: file\n// Scope: this test\n// Source: no version\ncall()", Syntax, false);
            CatalogueText scope = SourceMarkers.Select(markers, CatalogueMarkerKind.Scope, "tests", own, spans);
            Assert.Equal(CatalogueTextOrigin.Test, scope.Origin);
            Assert.Equal("this test", scope.Value);
            Assert.Equal(CatalogueTextStanding.Malformed,
                SourceMarkers.Select(markers, CatalogueMarkerKind.Source, "tests", own, spans).Standing);
            markers = CatalogueFiles.DecodeMarkers("// Source: rule@a\n// Source: rule@b", Syntax, false);
            own = new CatalogueSpan(1, 2);
            CatalogueText duplicate = SourceMarkers.Select(markers, CatalogueMarkerKind.Source, "tests", own, ImmutableArray.Create(own));
            Assert.Equal(CatalogueTextStanding.Ambiguous, duplicate.Standing);
            Assert.Null(duplicate.Value);
        }

        [Fact]
        public void NativeComments_ReadScopeAndCitationsFromTheirActualRoles_WithoutPromotingAnotherSourceField()
        {
            ImmutableArray<CatalogueMarker> markers = CatalogueFiles.DecodeMarkers(
                "//◆ Scope:\n//◆   Covers: Saves.\n//◆   Excludes: Navigation.\n"
                + "//◇ BoundInference:\n//◇   Source: not-a-citation@1\n"
                + "//◇ CiteReliedOnFact:\n//◇   Source: saves@2\n//◇   Fact: The actual rule.\n"
                + "//◇ JustifyNonobviousChoice:\n//◇   Choice: Real browser.\n//◇   Because: The provider is the claim.", Syntax, true);
            Assert.Equal(2, markers.Length);
            Assert.Equal("Covers: Saves. Excludes: Navigation.", markers[0].Value);
            Assert.Equal("saves@2", markers[1].Value);
            Assert.Equal(CatalogueMarkerKind.Source, markers[1].Kind);
            Assert.DoesNotContain(markers, marker => marker.Kind == CatalogueMarkerKind.CostReason);
            markers = CatalogueFiles.DecodeMarkers(
                "//◇ JustifyNonobviousChoice:\n//◇   Choice: Required test level: browser.\n"
                + "//◇   Because: The provider is the claim.",
                new CatalogueMarkers("//", "Scope:", "Source:", "Required test level:"), true);
            Assert.Equal("The provider is the claim.", Assert.Single(markers).Value);
            Assert.Equal(CatalogueMarkerKind.CostReason, markers[0].Kind);
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.CatalogueMarkers@1
        //◇   Fact: Native file Scope is the header; a class or helper Scope cannot compete with it for a test.
        [Fact]
        public void NativeFileScope_IgnoresClassAndHelperScopes_WhileAnExplicitTestScopeStillWins()
        {
            ImmutableArray<CatalogueMarker> markers = CatalogueFiles.DecodeMarkers(
                "//◆ Scope: file duty\n//◆ Scope: class duty\nclass\nfirst test\n"
                + "//◆ Scope: second test duty\nsecond test\n//◆ Scope: helper duty", Syntax, true);
            var first = new CatalogueSpan(4, 4);
            var second = new CatalogueSpan(5, 6);
            var spans = ImmutableArray.Create(first, second);
            CatalogueText file = SourceMarkers.Select(markers, CatalogueMarkerKind.Scope, "native", first, spans, true);
            Assert.Equal(CatalogueTextStanding.Present, file.Standing);
            Assert.Equal(CatalogueTextOrigin.File, file.Origin);
            Assert.Equal("file duty", file.Value);
            CatalogueText own = SourceMarkers.Select(markers, CatalogueMarkerKind.Scope, "native", second, spans, true);
            Assert.Equal(CatalogueTextOrigin.Test, own.Origin);
            Assert.Equal("second test duty", own.Value);
        }
    }
}
