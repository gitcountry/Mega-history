//◆ Scope: Check the offered catalogue read across two declared inventories, outcomes, metadata and document bounds.
using System;
using System.IO;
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

        //◇ CiteReliedOnFact:
        //◇   Source: FitNesse.NativeInventory@20260313
        //◇   Fact: Page definitions use native properties; suite Scope may apply below it, but its Source does not.
        [Fact]
        public void Read_NativePagesInheritOnlySuiteScope_AndRetainASetupResultWithoutATestDefinition()
        {
            using (var files = new CatalogueInputFiles())
            {
                files.Text("wiki/SuiteArea.wiki", "---\nSuite\n---\n!comment Scope: outer\n");
                files.Text("wiki/SuiteArea/Orders/Save.wiki", "---\nSuite\n---\n!comment Scope: saves\n!comment Source: suite-only@1\n");
                files.Text("wiki/SuiteArea/Orders/Save/Persists.wiki", "---\nTest\n---\n!comment Source: orders@1\n|not executed|\n");
                files.Text("wiki/SuiteArea/Orders/Save/NoCitation.wiki", "---\nTest\n---\n!comment Scope: own scope\n|not executed|\n");
                files.Text("wiki/SuiteArea/Orders/Save/LegacyRule/content.txt", "!comment Source: legacy@1\n|not executed|\n");
                files.Text("wiki/SuiteArea/Orders/Save/LegacyRule/properties.xml", "<properties><Test>false</Test></properties>");
                files.Text("wiki/SuiteArea/Orders/Save/SetUp.wiki", "---\nHelp: setup\n---\n|not executed|\n");
                files.Text("wiki/selected.xml", "<testsuite name='SuiteArea'><testcase name='SuiteArea.Orders.Save.Persists' assertions='1'/>"
                    + "<testcase name='SuiteArea.SuiteSetUp' assertions='1'/></testsuite>");
                string homes = files.Text("homes-native.json", "{\"version\":1,\"homes\":[{\"name\":\"wiki\",\"root\":\"wiki\","
                    + "\"kind\":\"fitnesse\",\"prefix\":[\"SuiteArea\"],\"parts\":[0,1,-1],"
                    + "\"markers\":{\"prefix\":\"!comment\",\"scope\":\"Scope:\",\"source\":\"Source:\",\"costReason\":\"Because:\"},"
                    + "\"levels\":[{\"prefix\":\"\",\"name\":\"acceptance\",\"cost\":1}],"
                    + "\"result\":{\"path\":\"selected.xml\",\"kind\":\"fitnesse\",\"run\":\"native-shape\"}}]}");
                ITestCatalogueRead reader;
                IReviewRetirement retirement;
                UnitFactory.Create(null, null, null, TimeProvider.System, out reader, out retirement);
                try
                {
                    TestCatalogueAnswer answer = reader.Read(Request(homes, 10), CancellationToken.None);
                    Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                    Assert.Equal(CatalogueInventory.Definitions, Assert.Single(answer.Document.Homes).Inventory);
                    Assert.Equal(4, answer.Document.Tests.Length);
                    CatalogueTest persisted = answer.Document.Tests.Single(test => test.Identity.Member == "SuiteArea.Orders.Save.Persists");
                    Assert.Equal("Orders/Save/Persists", persisted.Metadata.Rule);
                    Assert.Equal(CatalogueOutcome.Pass, persisted.Result.Outcome);
                    Assert.Equal("saves", persisted.Metadata.Scope.Value);
                    Assert.Equal(CatalogueTextOrigin.File, persisted.Metadata.Scope.Origin);
                    Assert.EndsWith("Save.wiki", persisted.Metadata.Scope.File);
                    Assert.Equal("orders@1", persisted.Metadata.Source.Value);
                    CatalogueTest noCitation = answer.Document.Tests.Single(test => test.Identity.Member == "SuiteArea.Orders.Save.NoCitation");
                    Assert.Equal("own scope", noCitation.Metadata.Scope.Value);
                    Assert.Equal(CatalogueTextStanding.Missing, noCitation.Metadata.Source.Standing);
                    CatalogueTest legacy = answer.Document.Tests.Single(test => test.Identity.Member == "SuiteArea.Orders.Save.LegacyRule");
                    Assert.Equal("legacy@1", legacy.Metadata.Source.Value);
                    Assert.Equal(CatalogueResultStanding.NoResult, legacy.Standing);
                    Assert.DoesNotContain(answer.Document.Tests, test => test.Identity.Member == "SuiteArea.Orders.Save.SetUp");
                    Assert.Contains(answer.Document.Findings, finding => finding.Kind == CatalogueFindingKind.UnmatchedResult);
                    Assert.Contains(answer.Document.Tests, test => test.Identity.Member == "SuiteArea.SuiteSetUp" && test.Result != null);
                }
                finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
            }
        }

        [Fact]
        public void Read_DuplicateFitNessePageReports_DoNotEstablishEitherReportedTime()
        {
            using (var files = new CatalogueInputFiles())
            {
                files.Text("wiki/Orders/Save/PageTest.wiki", "---\nTest\n---\n|not executed|\n");
                const string report = "<testResults><FitNesseVersion>v20260313</FitNesseVersion><rootPath>Orders.Save.PageTest</rootPath>"
                    + "<result><relativePageName>PageTest</relativePageName><date>2026-11-24T11:25:21-05:00</date>"
                    + "<runTimeInMillis>{0}</runTimeInMillis><counts><right>1</right><wrong>0</wrong><ignores>0</ignores>"
                    + "<exceptions>0</exceptions></counts></result></testResults>";
                files.Text("wiki/reports/first.xml", string.Format(report, "2653"));
                files.Text("wiki/reports/second.xml", string.Format(report, "2530"));
                string homes = files.Text("homes.json", "{\"version\":1,\"homes\":[{\"name\":\"wiki\",\"root\":\"wiki\","
                    + "\"kind\":\"fitnesse\",\"prefix\":[],\"parts\":[0,1,-1],"
                    + "\"markers\":{\"prefix\":\"#\",\"scope\":\"Scope:\",\"source\":\"Source:\",\"costReason\":\"Because:\"},"
                    + "\"levels\":[{\"prefix\":\"\",\"name\":\"acceptance\",\"cost\":0}],"
                    + "\"result\":{\"path\":\"reports\",\"kind\":\"fitnesse\",\"run\":\"declared\"}}]}");
                UnitFactory.Create(null, null, null, TimeProvider.System, out ITestCatalogueRead reader, out IReviewRetirement retirement);
                try
                {
                    TestCatalogueAnswer answer = reader.Read(Request(homes, 10), CancellationToken.None);
                    Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                    Assert.Equal(2, answer.Document.Tests.Length);
                    Assert.All(answer.Document.Tests, test =>
                    {
                        Assert.Equal(CatalogueResultStanding.Contradictory, test.Standing);
                        Assert.Equal(CatalogueOutcome.None, test.Result.Outcome);
                        Assert.Null(test.Result.ReportedPageElapsedMilliseconds);
                    });
                }
                finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
            }
        }

        [Fact]
        public void Read_FitNesseLeafSeparatorKeepsTheWholePageIdentity()
        {
            using (var files = new CatalogueInputFiles())
            {
                const string document = "---\nTest\n---\n!comment Source: supplier@1\n|not executed|\n";
                files.Text("wiki/Orders/Save/Assertion_Box___Persists.wiki", document);
                files.Text("wiki/Orders/Save/Arrangement_Setup___Persists.wiki", document);
                files.Text("wiki/Orders/Save/UsesDefault.wiki", document);
                files.Text("wiki/Orders/Save/Assertion_Box___More___Parts.wiki", document);
                files.Text("wiki/Orders/Save/___EmptyRole.wiki", document);
                files.Text("wiki/Orders/Save/EmptyRule___.wiki", document);
                files.Text("wiki/selected.xml", "<testsuite name='Orders'><testcase name='Orders.Save.Assertion_Box___Persists' assertions='1'/>"
                    + "<testcase name='Orders.Save.Arrangement_Setup___Persists' assertions='1'><failure message='row failed'/></testcase></testsuite>");
                string homes = files.Text("homes.json", "{\"version\":1,\"homes\":[{\"name\":\"wiki\",\"root\":\"wiki\","
                    + "\"kind\":\"fitnesse\",\"prefix\":[],\"parts\":[0,1,-1],\"leafSeparator\":\"___\","
                    + "\"markers\":{\"prefix\":\"!comment\",\"scope\":\"Scope:\",\"source\":\"Source:\",\"costReason\":\"Because:\"},"
                    + "\"levels\":[{\"prefix\":\"\",\"name\":\"acceptance\",\"cost\":0}],"
                    + "\"result\":{\"path\":\"selected.xml\",\"kind\":\"fitnesse\",\"run\":\"native-shape\"}}]}");
                ITestCatalogueRead reader;
                IReviewRetirement retirement;
                UnitFactory.Create(null, null, null, TimeProvider.System, out reader, out retirement);
                try
                {
                    TestCatalogueAnswer answer = reader.Read(Request(homes, 10), CancellationToken.None);
                    Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                    Assert.Equal(6, answer.Document.Tests.Length);
                    CatalogueTest recordedPass = answer.Document.Tests.Single(test => test.Identity.Member == "Orders.Save.Assertion_Box___Persists");
                    CatalogueTest recordedFailure = answer.Document.Tests.Single(test => test.Identity.Member == "Orders.Save.Arrangement_Setup___Persists");
                    Assert.Equal("Orders/Save/Persists", recordedPass.Metadata.Rule);
                    Assert.Equal(recordedPass.Metadata.Rule, recordedFailure.Metadata.Rule);
                    Assert.Equal(CatalogueOutcome.Pass, recordedPass.Result.Outcome);
                    Assert.Equal(CatalogueOutcome.Fail, recordedFailure.Result.Outcome);
                    CatalogueTest plain = answer.Document.Tests.Single(test => test.Identity.Member == "Orders.Save.UsesDefault");
                    Assert.Equal("Orders/Save/UsesDefault", plain.Metadata.Rule);
                    Assert.Equal(new[]
                    {
                        "Orders.Save.Assertion_Box___More___Parts",
                        "Orders.Save.EmptyRule___",
                        "Orders.Save.___EmptyRole"
                    }, answer.Document.Findings.Where(finding => finding.Kind == CatalogueFindingKind.RuleName)
                        .Select(finding => finding.Test.Member).OrderBy(name => name, StringComparer.Ordinal));
                }
                finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.CatalogueRead@1
        //◇   Fact: Each home applies its own declaration to the source it captures.
        [Fact]
        public void Read_SuiteOwnedRulesControlOnlyTheirHome()
        {
            using (var files = new CatalogueInputFiles())
            {
                const string page = "---\nTest\n---\n";
                const string body = "\n|not executed|\n";
                files.Text("suite/Orders/Save/Persists.wiki", page + "# Cite: supplier@1" + body);
                files.Text("suite/Orders/Save/Rejects.wiki", page + "# Source: supplier@1" + body);
                files.Text("legacy/Orders/Save/Persists.wiki", page + "# Source: supplier@1" + body);
                string rules = files.Text("suite/authoring.json", "{\"version\":1,\"markers\":{\"prefix\":\"#\","
                    + "\"scope\":\"Scope:\",\"source\":\"Cite:\",\"costReason\":\"Because:\"},"
                    + "\"levels\":[{\"prefix\":\"\",\"name\":\"policy\",\"cost\":0}]}");
                string homes = files.Text("homes.json", "{\"version\":1,\"homes\":["
                    + "{\"name\":\"suite\",\"root\":\"suite\",\"kind\":\"fitnesse\",\"prefix\":[],\"parts\":[0,1,2],"
                    + "\"rulesFile\":\"authoring.json\"},"
                    + "{\"name\":\"legacy\",\"root\":\"legacy\",\"kind\":\"fitnesse\",\"prefix\":[],\"parts\":[0,1,2],"
                    + "\"markers\":{\"prefix\":\"#\",\"scope\":\"Scope:\",\"source\":\"Source:\",\"costReason\":\"Because:\"},"
                    + "\"levels\":[{\"prefix\":\"\",\"name\":\"legacy\",\"cost\":0}]}]}");
                ITestCatalogueRead reader;
                IReviewRetirement retirement;
                UnitFactory.Create(null, null, null, TimeProvider.System, out reader, out retirement);
                try
                {
                    TestCatalogueAnswer answer = reader.Read(Request(homes, 10), CancellationToken.None);
                    Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                    Assert.Equal(3, answer.Document.Tests.Length);
                    CatalogueTest suitePass = answer.Document.Tests.Single(test =>
                        test.Identity.Home == "suite" && test.Identity.Member == "Orders.Save.Persists");
                    CatalogueTest suiteFail = answer.Document.Tests.Single(test =>
                        test.Identity.Home == "suite" && test.Identity.Member == "Orders.Save.Rejects");
                    CatalogueTest legacy = answer.Document.Tests.Single(test => test.Identity.Home == "legacy");
                    Assert.Equal(CatalogueFilter.None, suitePass.Filters & CatalogueFilter.Unsourced);
                    Assert.Equal(CatalogueFilter.Unsourced, suiteFail.Filters & CatalogueFilter.Unsourced);
                    Assert.Equal(CatalogueFilter.None, legacy.Filters & CatalogueFilter.Unsourced);
                    Assert.Equal("policy", suitePass.Metadata.Level);
                    Assert.Equal("legacy", legacy.Metadata.Level);
                    Assert.Equal(suitePass.Metadata.Rule, legacy.Metadata.Rule);
                    CatalogueInput input = Assert.Single(answer.Document.Inputs.Where(item => item.Role == CatalogueInputRole.Rules));
                    Assert.Equal("suite", input.Home);
                    Assert.Equal(Path.GetFullPath(rules), input.Path, ignoreCase: true);
                    Assert.Matches("^[a-f0-9]{64}$", input.Sha256);
                }
                finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.CatalogueRead@1
        //◇   Fact: A selected rules file must be admitted and decoded before source findings are projected.
        [Fact]
        public void Read_SelectedRulesDoNotFallBackWhenUnavailableOrInvalid()
        {
            using (var files = new CatalogueInputFiles())
            {
                files.Text("suite/Orders/Save/Persists.wiki", "---\nTest\n---\n|not executed|\n");
                files.Text("suite/invalid.json", "{\"version\":2}");
                files.Text("outside.json", "{\"version\":1,\"markers\":{\"prefix\":\"#\","
                    + "\"scope\":\"Scope:\",\"source\":\"Cite:\",\"costReason\":\"Because:\"},"
                    + "\"levels\":[{\"prefix\":\"\",\"name\":\"policy\",\"cost\":0}]}");
                ITestCatalogueRead reader;
                IReviewRetirement retirement;
                UnitFactory.Create(null, null, null, TimeProvider.System, out reader, out retirement);
                try
                {
                    var cases = new[]
                    {
                        new { File = "missing.json", Status = CatalogueReadStatus.Unavailable },
                        new { File = "invalid.json", Status = CatalogueReadStatus.Refused },
                        new { File = "../outside.json", Status = CatalogueReadStatus.Refused }
                    };
                    for (int at = 0; at < cases.Length; at++)
                    {
                        string homes = files.Text("homes" + at + ".json", "{\"version\":1,\"homes\":["
                            + "{\"name\":\"suite\",\"root\":\"suite\",\"kind\":\"fitnesse\",\"prefix\":[],\"parts\":[0,1,2],"
                            + "\"rulesFile\":\"" + cases[at].File + "\"}]}");
                        TestCatalogueAnswer answer = reader.Read(Request(homes, 10), CancellationToken.None);
                        Assert.Equal(cases[at].Status, answer.Status);
                        Assert.Contains("authoring rules", answer.Reason);
                        Assert.Null(answer.Document);
                    }
                }
                finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.CatalogueRead@1
        //◇   Fact: An opted-in home requires each test to declare its own level, even when peers share its folder.
        [Fact]
        public void Read_ExplicitLevelsKeepIndependentResultsAndSkeletons()
        {
            using (var files = new CatalogueInputFiles())
            {
                const string page = "---\nTest\n---\n";
                const string body = "\n|not executed|\n";
                files.Text("wiki/Orders/Save/Fast.wiki", page + "# Level: unit" + body);
                files.Text("wiki/Orders/Save/Browser.wiki", page + "# Level: browser\n# Because: real browser only" + body);
                files.Text("wiki/Orders/Save/Missing.wiki", page + "# Source: orders@1" + body);
                files.Text("wiki/Orders/Save/Duplicate.wiki", page + "# Level: unit\n# Level: unit" + body);
                files.Text("wiki/Orders/Save/Unknown.wiki", page + "# Level: unsupported" + body);
                files.Text("wiki/Orders/Save/Skeleton.wiki", page + "# Level: unit\n");
                files.Text("wiki/results.xml", "<testsuite name='Orders'><testcase name='Orders.Save.Missing' assertions='1'>"
                    + "<failure message='the row failed'/></testcase></testsuite>");
                string homes = files.Text("homes.json", "{\"version\":1,\"homes\":[{\"name\":\"wiki\",\"root\":\"wiki\","
                    + "\"kind\":\"fitnesse\",\"prefix\":[],\"parts\":[0,1,2],"
                    + "\"markers\":{\"prefix\":\"#\",\"scope\":\"Scope:\",\"source\":\"Source:\","
                    + "\"costReason\":\"Because:\",\"level\":\"Level:\"},"
                    + "\"levels\":[{\"name\":\"unit\",\"cost\":0},{\"name\":\"browser\",\"cost\":1}],"
                    + "\"result\":{\"path\":\"results.xml\",\"kind\":\"fitnesse\",\"run\":\"r2-levels\"}}]}");
                ITestCatalogueRead reader;
                IReviewRetirement retirement;
                UnitFactory.Create(null, null, null, TimeProvider.System, out reader, out retirement);
                try
                {
                    TestCatalogueAnswer answer = reader.Read(Request(homes, 10), CancellationToken.None);
                    Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                    Assert.Equal(6, answer.Document.Tests.Length);
                    var byPage = answer.Document.Tests.ToDictionary(test => test.Identity.Member);
                    Assert.Equal("unit", byPage["Orders.Save.Fast"].Metadata.Level);
                    Assert.Equal("browser", byPage["Orders.Save.Browser"].Metadata.Level);
                    Assert.True(byPage["Orders.Save.Skeleton"].Metadata.Skeleton);
                    Assert.Equal("unit", byPage["Orders.Save.Skeleton"].Metadata.Level);
                    Assert.Equal(CatalogueOutcome.Fail, byPage["Orders.Save.Missing"].Result.Outcome);
                    foreach (string name in new[] { "Missing", "Duplicate", "Unknown" })
                    {
                        Assert.Null(byPage["Orders.Save." + name].Metadata.Level);
                        Assert.Contains(answer.Document.Findings, finding =>
                            finding.Kind.ToString() == "Level" + name && finding.Test.Member == "Orders.Save." + name);
                    }
                }
                finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.CatalogueRead@1
        //◇   Fact: Bad UTF-8 still consumes captured bytes; several unavailable sources cannot bypass a request bound.
        [Fact]
        public void Read_BadSourceBytesStillConsumeTheBudget_AndARefusalReturnsNoPartialMatrix()
        {
            using (var files = new CatalogueInputFiles())
            {
                string homes = Arrange(files);
                files.Bytes("unit-home/source.txt", new byte[] { 0xc3, 0x28 });
                files.Bytes("browser-home/source.txt", new byte[] { 0xc3, 0x28 });
                long nonSourceBytes = files.Lengths("homes.json", "unit-home/definitions.xml", "unit-home/results.xml",
                    "browser-home/definitions.xml", "browser-home/results.xml");
                ITestCatalogueRead reader;
                IReviewRetirement retirement;
                UnitFactory.Create(null, null, null, TimeProvider.System, out reader, out retirement);
                try
                {
                    TestCatalogueAnswer answer = reader.Read(new TestCatalogueRequest(homes, null, 10, 100,
                        nonSourceBytes + 3, Cut()), CancellationToken.None);
                    Assert.Equal(CatalogueReadStatus.Refused, answer.Status);
                    Assert.Null(answer.Document);
                }
                finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.NativeCatalogueSelection@1
        //◇   Fact: Missing native results never discard an otherwise readable foreign inventory.
        [Fact]
        public void Read_RecordResultsWithoutADataRoot_KeepDefinitionsAndNameTheUnavailableSource()
        {
            using (var files = new CatalogueInputFiles())
            {
                files.Text("unit-home/definitions.xml", "<testsuite name='checks'><testcase classname='Checks.Orders.Save' name='Persists'"
                    + " file='source.txt' line='2' endLine='3'/></testsuite>");
                files.Text("unit-home/source.txt", "// Scope: Save\n// Source: orders@1\nopaque test body");
                string configuration = "{\"version\":1,\"homes\":[{\"name\":\"unit\",\"root\":\"unit-home\","
                    + "\"kind\":\"junit\",\"prefix\":[\"Checks\"],\"parts\":[0,1,-1],"
                    + "\"markers\":{\"prefix\":\"//\",\"scope\":\"Scope:\",\"source\":\"Source:\",\"costReason\":\"Because:\"},"
                    + "\"levels\":[{\"prefix\":\"\",\"name\":\"unit\",\"cost\":0}],\"definitions\":[\"definitions.xml\"],"
                    + "\"result\":{\"kind\":\"record\",\"run\":\"selected\",\"attempt\":\"retry label\"}}]}";
                string homes = files.Text("homes-native-record.json", configuration);
                ITestCatalogueRead reader;
                IReviewRetirement retirement;
                UnitFactory.Create(null, null, null, TimeProvider.System, out reader, out retirement);
                try
                {
                    TestCatalogueAnswer answer = reader.Read(Request(homes, 10), CancellationToken.None);
                    Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                    CatalogueHome home = Assert.Single(answer.Document.Homes);
                    Assert.Equal(CatalogueInventory.Definitions, home.Inventory);
                    Assert.Contains("native results unavailable", home.Reason);
                    CatalogueTest test = Assert.Single(answer.Document.Tests);
                    Assert.Equal(CatalogueResultStanding.NoResult, test.Standing);
                    Assert.Null(test.Result);
                    Assert.Contains(answer.Document.Findings, finding => finding.Kind == CatalogueFindingKind.InputUnavailable);
                }
                finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.CatalogueMarkers@1
        //◇   Fact: Class locators associate tests by actual file, even when every report file attribute is missing.
        [Fact]
        public void Read_ClassSourceLocatorsKeepSeparateFileAssociations_WhenReportsOmitFileAndLine()
        {
            using (var files = new CatalogueInputFiles())
            {
                files.Text("definitions.xml", "<testsuite name='checks'>"
                    + "<testcase classname='Checks.OrdersA.Save' name='Persists'/>"
                    + "<testcase classname='Checks.OrdersB.Save' name='Persists'/></testsuite>");
                files.Text("src/Checks/OrdersA/Save.cs", "// Scope: A\n// Source: ordersA@1\nopaque body");
                files.Text("src/Checks/OrdersB/Save.cs", "// Scope: B\n// Source: ordersB@1\nopaque body");
                string homes = SourceHomes(files, true);
                ITestCatalogueRead reader;
                IReviewRetirement retirement;
                UnitFactory.Create(null, null, null, TimeProvider.System, out reader, out retirement);
                try
                {
                    TestCatalogueAnswer answer = reader.Read(Request(homes, 10), CancellationToken.None);
                    Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                    Assert.Equal(2, answer.Document.Tests.Length);
                    foreach (CatalogueTest test in answer.Document.Tests)
                    {
                        Assert.Equal(CatalogueTextStanding.Present, test.Metadata.Source.Standing);
                        Assert.Equal(test.Identity.ClassName == "Checks.OrdersA.Save" ? "ordersA@1" : "ordersB@1",
                            test.Metadata.Source.Value);
                    }
                    Assert.DoesNotContain(answer.Document.Findings, finding => finding.Kind == CatalogueFindingKind.UnmatchedMarker);
                }
                finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.CatalogueMarkers@1
        //◇   Fact: Duplicate declarations and an unassociated marker are authoring findings, not executed outcomes.
        [Fact]
        public void Read_DuplicateDefinitionsAndAnOrphanCitation_RemainFindingsWithoutManufacturingResults()
        {
            using (var files = new CatalogueInputFiles())
            {
                const string test = "<testcase classname='Checks.Orders.Save' name='Persists' file='source.txt' line='4' endLine='5'/>";
                files.Text("definitions.xml", "<testsuite name='checks'>" + test + test + "</testsuite>");
                files.Text("source.txt", "// Scope: file\n// Source: orphan@1\nhelper\n// Source: test@2\ntest");
                string homes = SourceHomes(files, false);
                ITestCatalogueRead reader;
                IReviewRetirement retirement;
                UnitFactory.Create(null, null, null, TimeProvider.System, out reader, out retirement);
                try
                {
                    TestCatalogueAnswer answer = reader.Read(Request(homes, 10), CancellationToken.None);
                    Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                    Assert.Equal(2, answer.Document.Tests.Length);
                    Assert.All(answer.Document.Tests, item => {
                        Assert.Equal(CatalogueResultStanding.NoResult, item.Standing);
                        Assert.Null(item.Result);
                        Assert.Equal("test@2", item.Metadata.Source.Value);
                    });
                    Assert.Single(answer.Document.Findings.Where(finding => finding.Kind == CatalogueFindingKind.DuplicateIdentity));
                    CatalogueFinding orphan = Assert.Single(answer.Document.Findings.Where(
                        finding => finding.Kind == CatalogueFindingKind.UnmatchedMarker));
                    Assert.Equal(2, orphan.Line);
                    Assert.EndsWith("source.txt", orphan.File);
                    Assert.Null(orphan.Test);
                }
                finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.NativeDefinitions@1
        //◇   Fact: Compiler declaration positions separate leading test metadata from comments inside a method.
        [Fact]
        public void Read_NativeLeadingMetadataExcludesBodyComments_AndAnAbsentBoundaryBorrowsOnlyFileScope()
        {
            using (var files = new CatalogueInputFiles())
            {
                files.Text("native.txt", "//◆ Scope: file duty\n//◆ Scope: leading duty\n"
                    + "//◇ CiteReliedOnFact:\n//◇   Source: leading@1\n//◇ JustifyNonobviousChoice:\n"
                    + "//◇   Choice: Required test level: browser\n//◇   Because: native interaction\n[Fact]\n"
                    + "//◆ Scope: body phase\n//◇ CiteReliedOnFact:\n//◇   Source: body@1\n"
                    + "//◇ JustifyNonobviousChoice:\n//◇   Choice: Required test level: browser\n"
                    + "//◇   Because: body phase only\nend\n//◆ Scope: first leading\n"
                    + "//◆ Scope: second leading\n[Fact]\nend");
                files.Text("definitions.xml", "<testsuite name='checks'>"
                    + "<testcase classname='Checks.Orders.Save' name='Leading' file='native.txt'"
                    + " line='2' declarationLine='8' endLine='15'/>"
                    + "<testcase classname='Checks.Orders.Save' name='NoBoundary' file='native.txt' line='2' endLine='15'/>"
                    + "<testcase classname='Checks.Orders.Save' name='TwoLeading' file='native.txt'"
                    + " line='16' declarationLine='18' endLine='19'/></testsuite>");
                string homes = files.Text("homes.json", "{\"version\":1,\"homes\":[{\"name\":\"native\",\"root\":\".\","
                    + "\"kind\":\"junit\",\"prefix\":[\"Checks\"],\"parts\":[0,1,-1],\"definitions\":[\"definitions.xml\"],"
                    + "\"definitionsKind\":\"mega\",\"markers\":{\"prefix\":\"//\",\"scope\":\"Scope:\","
                    + "\"source\":\"Source:\",\"costReason\":\"Required test level:\"},"
                    + "\"levels\":[{\"prefix\":\"\",\"name\":\"browser\",\"cost\":1}]}]}");
                ITestCatalogueRead reader;
                IReviewRetirement retirement;
                UnitFactory.Create(null, null, null, TimeProvider.System, out reader, out retirement);
                try
                {
                    TestCatalogueAnswer answer = reader.Read(Request(homes, 10), CancellationToken.None);
                    Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                    CatalogueMetadata leading = answer.Document.Tests.Single(test => test.Identity.Member == "Leading").Metadata;
                    Assert.Equal("leading duty", leading.Scope.Value);
                    Assert.Equal("leading@1", leading.Source.Value);
                    Assert.Equal("native interaction", leading.CostReason);
                    CatalogueMetadata absent = answer.Document.Tests.Single(test => test.Identity.Member == "NoBoundary").Metadata;
                    Assert.Equal("file duty", absent.Scope.Value);
                    Assert.Equal(CatalogueTextOrigin.File, absent.Scope.Origin);
                    Assert.Equal(CatalogueTextStanding.Missing, absent.Source.Standing);
                    Assert.Null(absent.CostReason);
                    Assert.Equal(CatalogueTextStanding.Ambiguous,
                        answer.Document.Tests.Single(test => test.Identity.Member == "TwoLeading").Metadata.Scope.Standing);
                }
                finally { Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status); }
            }
        }

        private static string SourceHomes(CatalogueInputFiles files, bool locators)
        {
            return files.Text("source-homes.json", "{\"version\":1,\"homes\":[{\"name\":\"unit\",\"root\":\".\","
                + "\"kind\":\"junit\",\"prefix\":[\"Checks\"],\"parts\":[0,1,-1],\"definitions\":[\"definitions.xml\"],"
                + "\"markers\":{\"prefix\":\"//\",\"scope\":\"Scope:\",\"source\":\"Source:\",\"costReason\":\"Because:\"},"
                + "\"levels\":[{\"prefix\":\"\",\"name\":\"unit\",\"cost\":0}]"
                + (locators ? ",\"sourcePrefix\":\"src\",\"sourceExtension\":\".cs\"" : "") + "}]}");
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
