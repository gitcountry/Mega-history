//◆ Scope: Check portable declared homes and strict configuration refusal before any catalogue file is read.
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    //◇ CiteReliedOnFact:
    //◇   Source: MEGA.CatalogueHomes@1
    //◇   Fact: Paths declared by the operator resolve from the homes file and then the home, not the process directory.
    public sealed class CatalogueConfigurationUnitTest
    {
        private const string Home = "{\"name\":\"unit\",\"root\":\"repo\",\"kind\":\"junit\","
            + "\"prefix\":[\"Tests\"],\"parts\":[0,1,-1],\"nameSeparator\":\".\","
            + "\"markers\":{\"prefix\":\"//\",\"scope\":\"Scope:\",\"source\":\"Source:\",\"costReason\":\"Because:\"},"
            + "\"levels\":[{\"prefix\":\"\",\"name\":\"unit\",\"cost\":0}],"
            + "\"definitions\":[\"inventory.xml\"],\"result\":{\"path\":\"../report.xml\",\"kind\":\"surefire\",\"run\":\"selected\"}}";

        [Fact]
        public void Decode_ResolvesDeclaredPathsAgainstTheHomesFile_AndPreservesTheSelectedResult()
        {
            CatalogueConfigurationAnswer answer = Decode(Home);
            Assert.Null(answer.Reason);
            CatalogueHomeConfiguration home = Assert.Single(answer.Homes);
            Assert.Equal(@"C:\catalogue\repo", home.Root);
            Assert.Equal(@"C:\catalogue\repo\inventory.xml", Assert.Single(home.Definitions));
            Assert.Equal(@"C:\catalogue\report.xml", home.Result.Path);
            Assert.Equal(CatalogueReportKind.Surefire, home.Result.Kind);
            Assert.Equal("selected", home.Result.Run);
            Assert.Equal(new[] { 0, 1, -1 }, home.Parts);
            Assert.Equal(".", home.NameSeparator);
            Assert.Equal("//", home.Markers.Prefix);
        }

        [Fact]
        public void Decode_RefusesUnknownDuplicateAndUnsupportedDeclarations_WithoutReturningPartialHomes()
        {
            foreach (string json in new[]
            {
                "{\"version\":1,\"homes\":[" + Home.Replace("\"unit\"", "\"\\ud800\"") + "]}",
                "{\"version\":1,\"homes\":[" + Home + "],\"\\ud800\":0}",
                "{\"version\":2,\"homes\":[" + Home + "]}",
                "{\"version\":1,\"extra\":0,\"homes\":[" + Home + "]}",
                "{\"version\":1,\"version\":1,\"homes\":[" + Home + "]}",
                "{\"version\":1,\"homes\":[" + Home + "," + Home + "]}",
                "{\"version\":1,\"homes\":[]}",
                "{\"version\":1,\"homes\":[" + Home.Replace("\"surefire\"", "\"guessed-retries\"") + "]}",
                "{\"version\":1,\"homes\":[" + Home.Replace("[0,1,-1]", "[0,1]") + "]}",
                "{\"version\":1,\"homes\":[" + Home.Replace("\"Tests\"", "\"Tests\\nOther\"") + "]}",
                "{\"version\":1,\"homes\":[" + Home.Replace("\"cost\":0", "\"cost\":-1") + "]}",
                "{\"version\":1,\"homes\":[" + Home.Replace("\"cost\":0", "\"cost\":\"0\"") + "]}"
                , "{\"version\":1,\"homes\":[" + Home.Replace("\"repo\"", "\"C:relative\"") + "]}"
                , "{\"version\":1,\"homes\":[" + Home.Replace("\"repo\"", "\"\\\\current-drive\"") + "]}"
            })
            {
                CatalogueConfigurationAnswer answer = CatalogueFiles.DecodeConfiguration(json, @"C:\catalogue\homes.json");
                Assert.NotNull(answer.Reason);
                Assert.Empty(answer.Homes);
            }
        }

        [Fact]
        public void Decode_RequiresBothSourceLocatorParts_WithoutInventingALanguageParser()
        {
            CatalogueConfigurationAnswer missing = Decode(Home.Replace("\"definitions\":", "\"sourcePrefix\":\"src\",\"definitions\":"));
            Assert.NotNull(missing.Reason);
            Assert.Empty(missing.Homes);
            CatalogueConfigurationAnswer declared = Decode(Home.Replace("\"definitions\":",
                "\"sourcePrefix\":\"src\",\"sourceExtension\":\".java\",\"definitions\":"));
            Assert.Null(declared.Reason);
            Assert.Equal(".java", Assert.Single(declared.Homes).SourceExtension);
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.NativeCatalogueSelection@1
        //◇   Fact: Record selection uses literal lookup labels; its optional attempt is neither an ordinal nor a path.
        [Fact]
        public void Decode_RecordSelectionKeepsLiteralLabels_AndDoesNotOverloadTheFilePath()
        {
            string home = Home.Replace("\"path\":\"../report.xml\",\"kind\":\"surefire\",\"run\":\"selected\"",
                "\"kind\":\"record\",\"run\":\"selected\",\"attempt\":\"retry label\"");
            CatalogueResultInput result = Assert.Single(Decode(home).Homes).Result;
            Assert.Equal(CatalogueReportKind.Record, result.Kind);
            Assert.Null(result.Path);
            Assert.Equal("selected", result.Run);
            Assert.Equal("retry label", result.Attempt);
            Assert.NotNull(Decode(home.Replace("\"kind\":\"record\"", "\"path\":\"records\",\"kind\":\"record\"")).Reason);
            Assert.NotNull(Decode(home.Replace("\"run\":\"selected\"", "\"run\":\"\"")).Reason);
            Assert.NotNull(Decode(home.Replace("\"retry label\"", "\"\"")).Reason);
        }

        private static CatalogueConfigurationAnswer Decode(string home)
        { return CatalogueFiles.DecodeConfiguration("{\"version\":1,\"homes\":[" + home + "]}", @"C:\catalogue\homes.json"); }
    }
}
