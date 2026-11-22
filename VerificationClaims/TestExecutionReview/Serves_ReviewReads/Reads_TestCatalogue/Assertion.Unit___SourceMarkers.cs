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
            Assert.Equal(3, markers.Length);
            Assert.Equal("Covers: Saves. Excludes: Navigation.", markers[0].Value);
            Assert.Equal("saves@2", markers[1].Value);
            Assert.Equal(CatalogueMarkerKind.Source, markers[1].Kind);
            Assert.Equal("The provider is the claim.", markers[2].Value);
            Assert.Equal(CatalogueMarkerKind.CostReason, markers[2].Kind);
        }
    }
}
