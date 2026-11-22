//◆ Scope: Check the locally observed native test-page properties and marker-only skeleton boundaries.
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    //◇ CiteReliedOnFact:
    //◇   Source: FitNesse.PageProperties@20260313
    //◇   Fact: Local native properties queries distinguish literal false in wiki headers from legacy property presence.
    public sealed class FitNessePagesUnitTest
    {
        private static readonly CatalogueMarkers Markers = new CatalogueMarkers("!comment", "Scope:", "Source:", "Because:");

        [Fact]
        public void NativeWikiDefaultsAndExplicitFlags_KeepFalseAndReservedSetupPagesOutOfTestInventory()
        {
            foreach (string name in new[] { "TestPrefixPage", "PriceTest", "ExamplePrice", "PriceExample" })
                Assert.True(Page(name, "ordinary body").Test);
            Assert.False(Page("OrdinaryPage", "ordinary body").Test);
            CataloguePage explicitTest = Page("OrdinaryPage", "---\nTest\nHelp: explicit\n---\n!comment Source: spec@1");
            Assert.True(explicitTest.Test);
            Assert.Equal(5, explicitTest.BodyFirstLine);
            Assert.False(Page("PriceTest", "---\nTest: false\n---\nbody").Test);
            foreach (string name in new[] { "SetUp", "TearDown", "SuiteSetUp", "SuiteTearDown" })
            { Assert.False(Page(name, "body").Test); Assert.False(Page(name, "body").Suite); }
        }

        [Fact]
        public void LegacyTestPropertyPresence_IsNotParsedAsTheWikiFalseLiteral_AndPruningDoesNotExecuteASkip()
        {
            CataloguePage legacy = CatalogueFiles.DecodePage("OrdinaryPage", "body", "<properties><Test>false</Test></properties>", Markers);
            Assert.Null(legacy.Reason);
            Assert.True(legacy.Test);
            CataloguePage pruned = Page("PriceTest", "---\nPrune\n---\n|fixture|");
            Assert.True(pruned.Test);
            Assert.True(pruned.Pruned);
            Assert.False(pruned.Skeleton);
        }

        [Fact]
        public void Skeleton_RequiresAWholePlaceholderBody_AndDoesNotPromoteTodoInsideAnExecutablePage()
        {
            Assert.True(Page("PriceTest", "!comment Scope: saves\n!comment Source: spec@1\nTODO").Skeleton);
            Assert.False(Page("PriceTest", "!comment Scope: saves\n|script|\n|check|todo|").Skeleton);
            foreach (string unsupported in new[] { "---\nTest: yes\n---\nbody", "---\nTest\nTest\n---\nbody", "---\nTest" })
            {
                CataloguePage page = Page("PriceTest", unsupported);
                Assert.NotNull(page.Reason);
                Assert.False(page.Test);
            }
        }

        private static CataloguePage Page(string name, string text)
        { return CatalogueFiles.DecodePage(name, text, null, Markers); }
    }
}
