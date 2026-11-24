//◆ Scope: Check native page identity, reported timing and distinct established or unestablished outcome bases.
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    public sealed class FitNesseResultsUnitTest
    {
        //◇ CiteReliedOnFact:
        //◇   Source: FitNesse.NativeJUnit@20260313
        //◇   Fact: The pinned native six-page course reports full page paths and a mixed error/failure page.
        [Fact]
        public void MixedNativePage_KeepsBothFactsInOrder_AndProjectsFailureWithoutInventingAClassname()
        {
            CatalogueReportedCase page = Page("assertions='0'", "<error message='1 exceptions'/><failure message='1 errors'/>");
            Assert.Equal("SuiteNative.MixedTest", page.Member);
            Assert.Equal("", page.ClassName);
            Assert.Equal("error+failure", page.RawOutcome);
            Assert.Equal("error: 1 exceptions\nfailure: 1 errors", page.Message);
            Assert.Equal(CatalogueOutcome.Fail, ReportedOutcomes.Project(page, CatalogueReportKind.FitNesse).Outcome);
            Assert.Equal(CatalogueResultStanding.Established, ReportedOutcomes.Project(page, CatalogueReportKind.FitNesse).Standing);
            Assert.Empty(page.Attempts);
            Assert.Equal(CatalogueOutcome.Broken,
                ReportedOutcomes.Project(Page("assertions='0'", "<error message='1 exceptions'/>") , CatalogueReportKind.FitNesse).Outcome);
        }

        //◇ CiteReliedOnFact:
        //◇   Source: FitNesse.NativeJUnit@20260313
        //◇   Fact: Inputs-only pages have no terminal element and zero assertions; suite totals do not locate a skip.
        [Fact]
        public void APassNeedsAPositiveRightCount_WithoutBorrowingTheSuitesDisabledTotal()
        {
            foreach (string count in new[] { "assertions='0'", "", "assertions='unknown'" })
            {
                CatalogueProjection projection = ReportedOutcomes.Project(Page(count, ""), CatalogueReportKind.FitNesse);
                Assert.Equal(CatalogueOutcome.None, projection.Outcome);
                Assert.Equal(CatalogueResultStanding.Unmapped, projection.Standing);
            }
            CatalogueReportedCase passed = Page("assertions='1'", "");
            Assert.Equal(1, passed.Assertions);
            Assert.Equal("right assertions: 1", passed.Message);
            Assert.Equal(CatalogueOutcome.Pass, ReportedOutcomes.Project(passed, CatalogueReportKind.FitNesse).Outcome);
        }

        //◇ CiteReliedOnFact:
        //◇   Source: FitNesse.TestResponder@20260313
        //◇   Fact: The exact-page XML carries assertion counts separately from its final page totals.
        [Fact]
        public void ExactPageXml_UsesSameOutcomeRulesAndRefusesAnAggregateOrConflictingIdentity()
        {

            CatalogueParsedReport Read(string source) { return CatalogueFiles.DecodeReport(source, CatalogueReportKind.FitNesse, true, 10); }
            CatalogueOutcome Outcome(string source) { return ReportedOutcomes.Project(Assert.Single(Read(source).Cases), CatalogueReportKind.FitNesse).Outcome; }
            string green = NativePage(3, 0, 0);
            CatalogueReportedCase passed = Assert.Single(Read(green).Cases);
            Assert.Equal("Orders.Save.PageTest", passed.Member);
            Assert.Equal("right assertions: 3", passed.Message);
            Assert.Null(Read(green).Version);
            Assert.Equal(CatalogueOutcome.Pass, Outcome(green));
            Assert.Equal(CatalogueOutcome.None, Outcome(NativePage(0, 0, 0)));
            Assert.Equal(CatalogueOutcome.Broken, Outcome(NativePage(2, 0, 1)));
            Assert.Equal(CatalogueOutcome.Fail, Outcome(NativePage(2, 1, 1)));
            foreach (string invalid in new[] { green.Replace("v20260313", "vOther"),
                green.Replace("</result>", "</result><result/>"), green.Replace(">PageTest<", ">OtherTest<"),
                green.Replace("<counts><right>3", "<counts><right>-3") })
            {
                CatalogueParsedReport refused = Read(invalid);
                Assert.Empty(refused.Cases);
                Assert.NotNull(refused.Reason);
            }
            Assert.Empty(Read("<testsuite name='Orders.Save.PageTest' tests='0' failures='0'/>").Cases);
        }

        [Fact]
        public void ExactPageXml_TakesOneDirectPageTime_WithoutUsingTotalsOrChangingTheOutcome()
        {
            CatalogueReportedCase Read(string time)
            {
                CatalogueParsedReport report = CatalogueFiles.DecodeReport(NativePage(1, 0, 0, time),
                    CatalogueReportKind.FitNesse, true, 10);
                return Assert.Single(report.Cases);
            }

            Assert.Equal(2653, Read("<runTimeInMillis>2653</runTimeInMillis>").ReportedPageElapsedMilliseconds);
            Assert.Equal(0, Read("<runTimeInMillis>0</runTimeInMillis>").ReportedPageElapsedMilliseconds);
            Assert.Equal(int.MaxValue, Read("<runTimeInMillis>2147483647</runTimeInMillis>").ReportedPageElapsedMilliseconds);
            foreach (string time in new[] { "", "<runTimeInMillis/>", "<runTimeInMillis>-1</runTimeInMillis>",
                "<runTimeInMillis> 1 </runTimeInMillis>", "<runTimeInMillis>2147483648</runTimeInMillis>",
                "<runTimeInMillis>1</runTimeInMillis><runTimeInMillis>2</runTimeInMillis>",
                "<runTimeInMillis><number>2</number></runTimeInMillis>",
                "<n:runTimeInMillis xmlns:n='urn:foreign'>2</n:runTimeInMillis>",
                "<runTimeInMillis unit='ms'>2</runTimeInMillis>",
                "<runTimeInMillis>1</runTimeInMillis><n:runTimeInMillis xmlns:n='urn:foreign'>2</n:runTimeInMillis>",
                "<history><runTimeInMillis>2530</runTimeInMillis></history>" })
            {
                CatalogueReportedCase page = Read(time);
                Assert.Null(page.ReportedPageElapsedMilliseconds);
                Assert.Equal(CatalogueOutcome.Pass, ReportedOutcomes.Project(page, CatalogueReportKind.FitNesse).Outcome);
            }
            Assert.Null(Page("assertions='1'", "").ReportedPageElapsedMilliseconds);
        }

        private static string NativePage(int right, int wrong, int errors, string elapsed = "")
        {
            string counts = $"<right>{right}</right><wrong>{wrong}</wrong><ignores>0</ignores><exceptions>{errors}</exceptions>";
            return "<testResults><FitNesseVersion>v20260313</FitNesseVersion><rootPath>Orders.Save.PageTest</rootPath>"
                + "<result><relativePageName>PageTest</relativePageName><date>2026-11-23T22:59:40-05:00</date>"
                + elapsed + "<content>raw witness text</content><counts>" + counts + "</counts></result>"
                + "<finalCounts><right>1</right><wrong>0</wrong><ignores>0</ignores><exceptions>0</exceptions></finalCounts>"
                + "<totalRunTimeInMillis>4512</totalRunTimeInMillis></testResults>";
        }

        private static CatalogueReportedCase Page(string count, string children)
        {
            CatalogueParsedReport report = CatalogueFiles.DecodeReport("<testsuite name='SuiteNative' disabled='1'>"
                + "<testcase name='SuiteNative.MixedTest' " + count + ">" + children + "</testcase></testsuite>",
                CatalogueReportKind.FitNesse, true, 10);
            Assert.Null(report.Reason);
            return Assert.Single(report.Cases);
        }
    }
}
