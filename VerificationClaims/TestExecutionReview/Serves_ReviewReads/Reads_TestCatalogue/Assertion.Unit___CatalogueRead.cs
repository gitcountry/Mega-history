//◆ Scope: Check the offered catalogue read across two declared inventories, outcomes, metadata and document bounds.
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
    public sealed class CatalogueReadUnitTest
    {
        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.CatalogueRead@1
        //◇   Fact: Shared rules keep distinct homes, selected outcomes and source standings.
        [Fact]
        public void Read_TwoHomesShareARule_WithoutSharingTheirResultsOrInventingSourceMetadata()
        {
            using (var files = new CatalogueInputFiles())
            {
                string homes = Arrange(files);
                ITestCatalogueRead reader;
                IReviewRetirement retirement;
                UnitFactory.Create(null, null, null, TimeProvider.System, out reader, out retirement);
                try
                {
                    TestCatalogueAnswer answer = reader.Read(Request(homes, 10), CancellationToken.None);
                    Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                    Assert.Equal(2, answer.Document.Homes.Length);
                    Assert.All(answer.Document.Homes, home => Assert.Equal(CatalogueInventory.Definitions, home.Inventory));
                    Assert.Equal(2, answer.Document.Tests.Length);
                    CatalogueTest unit = answer.Document.Tests.Single(test => test.Identity.Home == "unit");
                    CatalogueTest browser = answer.Document.Tests.Single(test => test.Identity.Home == "browser");
                    Assert.Equal("Orders/Save/Persists", unit.Metadata.Rule);
                    Assert.Equal(unit.Metadata.Rule, browser.Metadata.Rule);
                    Assert.Equal(CatalogueOutcome.Fail, unit.Result.Outcome);
                    Assert.Equal("failure", unit.Result.RawOutcome);
                    Assert.Equal("expected saved, observed draft", unit.Result.Message);
                    Assert.Equal(CatalogueOutcome.Pass, browser.Result.Outcome);
                    Assert.Equal("unit", unit.Metadata.Level);
                    Assert.Equal("browser", browser.Metadata.Level);
                    Assert.Equal(CatalogueTextStanding.Present, unit.Metadata.Source.Standing);
                    Assert.Equal("orders@1", unit.Metadata.Source.Value);
                    Assert.Equal(CatalogueTextStanding.Missing, browser.Metadata.Source.Standing);
                    Assert.True((unit.Filters & CatalogueFilter.MultipleLevels) != 0);
                    Assert.True((browser.Filters & CatalogueFilter.MultipleLevels) != 0);
                    Assert.True((unit.Filters & CatalogueFilter.Failing) != 0);
                    Assert.True((browser.Filters & CatalogueFilter.Unsourced) != 0);
                    Assert.Null(unit.Result.Evidence);
                    Assert.Equal(1, answer.Document.Inputs.Count(input => input.Role == CatalogueInputRole.Homes));
                }
                finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.CatalogueRead@1
        //◇   Fact: Capacity or an ended cut supplies no partial matrix, including after an earlier home was read.
        [Fact]
        public void Read_RefusesATestBoundAcrossHomes_AndPreservesExpiredOverCancelled()
        {
            using (var files = new CatalogueInputFiles())
            {
                string homes = Arrange(files);
                ITestCatalogueRead reader;
                IReviewRetirement retirement;
                UnitFactory.Create(null, null, null, TimeProvider.System, out reader, out retirement);
                try
                {
                    TestCatalogueAnswer bounded = reader.Read(Request(homes, 1), CancellationToken.None);
                    Assert.Equal(CatalogueReadStatus.Refused, bounded.Status);
                    Assert.Null(bounded.Document);
                    using (var cancellation = new CancellationTokenSource())
                    {
                        cancellation.Cancel();
                        var ended = new TestCatalogueRequest(homes, null, 10, 100, 65536,
                            new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero));
                        Assert.Equal(CatalogueReadStatus.Expired, reader.Read(ended, cancellation.Token).Status);
                    }
                }
                finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
            }
        }

        private static string Arrange(CatalogueInputFiles files)
        {
            const string definition = "<testsuite name='checks'><testcase classname='Checks.Orders.Save' name='Persists'"
                + " file='source.txt' line='2' endLine='3'/></testsuite>";
            files.Text("unit-home/definitions.xml", definition);
            files.Text("browser-home/definitions.xml", definition);
            files.Text("unit-home/source.txt", "// Scope: Save\n// Source: orders@1\nopaque test body");
            files.Text("browser-home/source.txt", "// Scope: Save\nopaque test body\nopaque test body");
            files.Text("unit-home/results.xml", "<testsuite name='checks'><testcase classname='Checks.Orders.Save' name='Persists'>"
                + "<failure message='expected saved, observed draft'/></testcase></testsuite>");
            files.Text("browser-home/results.xml", "<testsuite name='checks'><testcase classname='Checks.Orders.Save' name='Persists'/></testsuite>");
            const string common = "\"kind\":\"junit\",\"prefix\":[\"Checks\"],\"parts\":[0,1,-1],"
                + "\"markers\":{\"prefix\":\"//\",\"scope\":\"Scope:\",\"source\":\"Source:\",\"costReason\":\"Because:\"},"
                + "\"definitions\":[\"definitions.xml\"],\"result\":{\"path\":\"results.xml\",\"kind\":\"junit\",\"run\":\"selected\"}";
            return files.Text("homes.json", "{\"version\":1,\"homes\":[{\"name\":\"unit\",\"root\":\"unit-home\","
                + common + ",\"levels\":[{\"prefix\":\"\",\"name\":\"unit\",\"cost\":0}]},"
                + "{\"name\":\"browser\",\"root\":\"browser-home\"," + common
                + ",\"levels\":[{\"prefix\":\"\",\"name\":\"browser\",\"cost\":1}]}]}");
        }

        private static TestCatalogueRequest Request(string homes, int maximumTests)
        { return new TestCatalogueRequest(homes, null, maximumTests, 100, 65536, Cut()); }
        private static MonotonicCut Cut()
        { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(10)); }
    }
}
