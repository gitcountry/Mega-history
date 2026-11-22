//◆ Scope: Check native page result identity, mixed error/failure precedence and unestablished zero-assertion outcomes.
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
