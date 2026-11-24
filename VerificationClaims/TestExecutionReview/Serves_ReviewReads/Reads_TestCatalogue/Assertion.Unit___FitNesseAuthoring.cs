//◆ Scope: Checks declared Decision Table dimensions and scenario fingerprints against their authored boundaries.
using System;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    public sealed class FitNesseAuthoringUnitTest
    {
        //◇ CiteReliedOnFact:
        //◇   Source: FitNesse.DecisionTable@20260313
        //◇   Fact: A marked comment header can coexist with the script setup and normal scenario input cells.
        [Fact]
        public void Dimensions_RetainOriginalLinesAndTwoLiteralColumns()
        {
            const string source = "---\r\nTest\r\n---\r\n!|script|\r\n|note|setup|\r\n\r\n!|report case|\r\n"
                + "|input|#@report|#@view|\r\n|alpha|ExampleReport|Primary|\r\n|beta|OtherReport|Secondary|\r\n";
            var result = CatalogueFiles.DecodeAuthoring(source, 4, true, 10);
            Assert.Null(result.DimensionReason);
            Assert.Equal(8, result.DimensionLine);
            Assert.Equal(new[] { 9, 10 }, result.Dimensions.Select(row => row.Line));
            Assert.All(result.Dimensions, row => Assert.Null(row.Selection));
            Assert.Equal(new[] { "report", "view" }, result.Dimensions[0].Dimensions.Select(value => value.Name));
            Assert.Equal(new[] { "ExampleReport", "Primary" }, result.Dimensions[0].Dimensions.Select(value => value.Value));
        }

        [Fact]
        public void Dimensions_RefuseAmbiguousPageShapesAndBoundTheRows()
        {
            const string table = "!|case|\n|input|#@report|\n|one|A|\n|two|B|\n";
            foreach (string malformed in new[] {
                table + "\n!|other case|\n|arg|\n|x|\n",
                table + "\n!include .Shared\n",
                "{{{\n" + table + "}}}\n",
                "!define sample {\n" + table + "}\n",
                "!-\n" + table + "-!\n",
                "!|case\n|input|#@report|\n|one|A|\n",
                "!|case|\n|input|#@report\n|one|A|\n",
                "!|case|\n|input|#@report|\n|one|A|\n|two|B\n|three|A|\n",
                "!|case|\n|input|#@report|\n|one|A|\n  |two|A|\n",
                "!|case|\n|input|#@report|#@report|\n|one|A|B|\n",
                "!|case|\n|input|#@report|\n|one|$actual|\n",
                "!|case|\n|input|#@report|\n|one|\n",
                "!|case|\n|input|#@report|\n|one|!-x|y-!|\n" })
            {
                var result = CatalogueFiles.DecodeAuthoring(malformed, 1, true, 10);
                Assert.NotNull(result.DimensionReason);
                Assert.Empty(result.Dimensions);
            }
            Assert.True(CatalogueFiles.DecodeAuthoring(table, 1, true, 1).Exceeded);
            Assert.Equal(0, CatalogueFiles.DecodeAuthoring(table.Replace("#@report", "report"), 1, true, 10).DimensionLine);
        }

        [Fact]
        public void Scenarios_RecognizeBothNativeDeclarationsAndOnlyMaskLiteralOperands()
        {
            const string first = "!|scenario|look up|name|for|mode?|\n|check|lookup|alpha|with|@name|expected one|\n";
            const string second = "!|scenario|check _ with _|label,disposition?|\n|check|lookup|beta|with|@name|expected two|\n";
            var original = Assert.Single(CatalogueFiles.DecodeAuthoring(first, 1, false, 10).Scenarios);
            var variant = Assert.Single(CatalogueFiles.DecodeAuthoring(second, 1, false, 10).Scenarios);
            Assert.Equal("look up for", original.Name);
            Assert.Equal("name", Assert.Single(original.Inputs));
            Assert.Equal("mode", Assert.Single(original.Outputs));
            Assert.Equal("check with", variant.Name);
            Assert.Equal("label", Assert.Single(variant.Inputs));
            Assert.Equal("disposition", Assert.Single(variant.Outputs));
            Assert.Equal(original.LiteralShape, variant.LiteralShape);
            Assert.NotEqual(original.BodySha256, variant.BodySha256);
            Assert.Equal(original.BodySha256,
                Assert.Single(CatalogueFiles.DecodeAuthoring(first.Replace("look up", "look again"), 1, false, 10).Scenarios).BodySha256);
            foreach (string changed in new[] { first.Replace("@name", "@other"), first.Replace("|with|", "|around|") })
                Assert.NotEqual(original.LiteralShape, Assert.Single(CatalogueFiles.DecodeAuthoring(changed, 1, false, 10).Scenarios).LiteralShape);
            var unknown = CatalogueFiles.DecodeAuthoring("!|scenario|needs _ _|one|\n|note|x|\n", 1, false, 10);
            Assert.Empty(unknown.Scenarios);
            Assert.Equal(1, Assert.Single(unknown.UnsupportedScenarios));
        }

        [Fact]
        public void Scenarios_CapitalizedCheckKeepsTheMethodAndAcceptsAuthoredArgumentLabels()
        {
            const string body = "!|scenario|expect _|wiki text|\n|Check|value|first|\n";
            FitNesseScenario original = Assert.Single(CatalogueFiles.DecodeAuthoring(body, 1, false, 3).Scenarios);
            FitNesseScenario sameMethod = Assert.Single(CatalogueFiles.DecodeAuthoring(
                body.Replace("|first|", "|second|"), 1, false, 3).Scenarios);
            FitNesseScenario otherMethod = Assert.Single(CatalogueFiles.DecodeAuthoring(
                body.Replace("|value|", "|description|"), 1, false, 3).Scenarios);
            Assert.Equal("wiki text", Assert.Single(original.Inputs));
            Assert.Equal(original.LiteralShape, sameMethod.LiteralShape);
            Assert.NotEqual(original.LiteralShape, otherMethod.LiteralShape);
        }

        [Fact]
        public void Read_BindsSliceToTheSameSourceAndRun_WithoutLabellingAnyUnverifiedSelection()
        {
            const string page = "---\nTest\n---\n!|case|\n|input|#@report|\n|alpha|Keep|\n|beta|Drop|\n";
            const string result = "<testsuite name='Orders'><testcase name='Orders.Save.Keeps' assertions='1'/></testsuite>";
            using (var files = new CatalogueInputFiles())
            {
                files.Text("wiki/Orders/Save/Keeps.wiki", page);
                files.Text("wiki/Orders/Save/Excludes.wiki", page.Replace("|alpha|Keep|", "|alpha|Drop|"));
                files.Text("wiki/result.xml", result);
                TestCatalogueDocument original = Read(files, false);
                var included = original.DimensionPages.Single(item => item.Page == "Orders.Save.Keeps");
                var omitted = original.DimensionPages.Single(item => item.Page == "Orders.Save.Excludes");
                Assert.All(included.Rows, row => Assert.Null(row.Selection));
                string receipt = "{\"version\":1,\"home\":\"fit\",\"run\":\"this-run\",\"key\":\"report\",\"value\":\"Keep\",\"pages\":["
                    + "{\"page\":\"Orders.Save.Keeps\",\"sourceSha256\":\"" + included.SourceSha256 + "\",\"selected\":[6]},"
                    + "{\"page\":\"Orders.Save.Excludes\",\"sourceSha256\":\"" + omitted.SourceSha256 + "\",\"selected\":[]}]}";
                files.Text("wiki/selection.json", receipt);
                TestCatalogueDocument matching = Read(files, true);
                var matchingRows = matching.DimensionPages.Single(item => item.Page == included.Page).Rows;
                Assert.Equal(CatalogueSliceSelection.Selected, matchingRows[0].Selection);
                Assert.Equal(CatalogueSliceSelection.NotRun, matchingRows[1].Selection);
                Assert.All(matching.DimensionPages.Single(item => item.Page == omitted.Page).Rows,
                    row => Assert.Equal(CatalogueSliceSelection.NotRun, row.Selection));
                Assert.Equal(CatalogueOutcome.Pass, matching.Tests.Single(item => item.Identity.Member == included.Page).Result.Outcome);
                Assert.Null(matching.Tests.Single(item => item.Identity.Member == omitted.Page).Result);
                Assert.Contains(matching.Inputs, item => item.Role == CatalogueInputRole.Selection);

                foreach (string invalid in new[] { receipt.Replace("this-run", "other-run"),
                    receipt.Replace(included.SourceSha256, new string('0', 64)),
                    receipt.Replace("selected\":[6]", "selected\":[7]") })
                {
                    files.Text("wiki/selection.json", invalid);
                    AssertNoSelection(Read(files, true));
                }
                files.Text("wiki/selection.json", receipt);
                files.Text("wiki/result.xml", result.Replace("</testsuite>",
                    "<testcase name='Orders.Save.Excludes' assertions='1'/></testsuite>"));
                AssertNoSelection(Read(files, true));
                files.Text("wiki/result.xml", result.Replace("</testsuite>",
                    "<testcase name='Orders.Save.NoCaseTable' assertions='1'/></testsuite>"));
                AssertNoSelection(Read(files, true));
            }
        }

        [Fact]
        public void Read_IndexesLibraryDefinitionsOnceAndEmitsAllThreeAuthoringFindings()
        {
            using (var files = new CatalogueInputFiles())
            {
                files.Text("wiki/Orders/ScenarioLibrary.wiki", "!|scenario|receipt|\n|check|state|FirstLiteral|\n");
                files.Text("wiki/Other/ScenarioLibrary.wiki", "!|scenario|receipt|\n|check|state|SecondLiteral|\n\n"
                    + "!|scenario|same body|\n|check|state|FirstLiteral|\n\n"
                    + "!|scenario|different command|\n|check|other|FirstLiteral|\n");
                TestCatalogueDocument document = Read(files, false);
                Assert.Equal(4, document.Scenarios.Length);
                Assert.Equal(2, document.Scenarios.Count(item => item.Name == "receipt"));
                Assert.All(document.Scenarios, item => { Assert.Equal(2, item.Depth); Assert.EndsWith("ScenarioLibrary.wiki", item.File); });
                var duplicates = document.Findings.Where(item => item.Kind == CatalogueFindingKind.ScenarioNameRepeated
                    || item.Kind == CatalogueFindingKind.ScenarioBodyRepeated || item.Kind == CatalogueFindingKind.ScenarioLiteralVariants).ToArray();
                Assert.Contains(duplicates, item => item.Kind == CatalogueFindingKind.ScenarioNameRepeated);
                Assert.Contains(duplicates, item => item.Kind == CatalogueFindingKind.ScenarioBodyRepeated);
                Assert.Contains(duplicates, item => item.Kind == CatalogueFindingKind.ScenarioLiteralVariants);
                Assert.DoesNotContain(duplicates, item => item.Message.Contains("FirstLiteral") || item.Message.Contains("SecondLiteral"));
                Assert.DoesNotContain(duplicates, item => item.Line == 7);
            }
        }

        private static void AssertNoSelection(TestCatalogueDocument document)
        {
            Assert.Contains(document.Findings, item => item.Kind == CatalogueFindingKind.SliceSelectionMismatch);
            Assert.All(document.DimensionPages.SelectMany(item => item.Rows), row => Assert.Null(row.Selection));
        }

        private static TestCatalogueDocument Read(CatalogueInputFiles files, bool selection)
        {
            string path = files.Text("homes.json", "{\"version\":1,\"homes\":[{\"name\":\"fit\",\"root\":\"wiki\","
                + "\"kind\":\"fitnesse\",\"prefix\":[],\"parts\":[0,1,-1],"
                + "\"markers\":{\"prefix\":\"!comment\",\"scope\":\"Scope:\",\"source\":\"Source:\",\"costReason\":\"Because:\"},"
                + "\"levels\":[{\"prefix\":\"\",\"name\":\"acceptance\",\"cost\":1}],"
                + "\"result\":{\"path\":\"result.xml\",\"kind\":\"fitnesse\",\"run\":\"this-run\""
                + (selection ? ",\"selection\":\"selection.json\"" : "") + "}}]}");
            UnitFactory.Create(null, null, null, TimeProvider.System, out ITestCatalogueRead reader, out IReviewRetirement retirement);
            try
            {
                TestCatalogueAnswer answer = reader.Read(new TestCatalogueRequest(path, null, 100, 100, 65536, Cut()), CancellationToken.None);
                Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                return answer.Document;
            }
            finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
        }

        private static MonotonicCut Cut()
        { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(10)); }
    }
}
