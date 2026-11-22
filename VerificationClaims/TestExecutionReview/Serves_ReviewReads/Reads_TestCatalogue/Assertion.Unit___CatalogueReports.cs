//◆ Scope: Check selected XML result dialects, actual retry history and honest absence or contradiction of outcomes.
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    //◇ CiteReliedOnFact:
    //◇   Source: MavenSurefire.RerunFailingTests@2026-11-22
    //◇   Fact: Flaky elements report failed attempts before a final pass; rerun elements follow the first failure.
    public sealed class CatalogueReportsUnitTest
    {
        [Fact]
        public void EmptyCase_IsNoResultInDefinitions_AndRunnerReportedPassOnlyInResults()
        {
            CatalogueReportedCase definition = Case("<testcase name='Save' skeleton='true'/>", false);
            Assert.True(definition.Skeleton);
            Assert.Equal(CatalogueResultStanding.NoResult, ReportedOutcomes.Project(definition, CatalogueReportKind.JUnit).Standing);
            Assert.Equal(CatalogueOutcome.None, ReportedOutcomes.Project(definition, CatalogueReportKind.JUnit).Outcome);
            CatalogueReportedCase result = Case("<testcase name='Save'/>", true);
            Assert.Equal("testcase", result.RawOutcome);
            Assert.Equal(CatalogueOutcome.Pass, ReportedOutcomes.Project(result, CatalogueReportKind.JUnit).Outcome);
            Assert.Empty(result.Attempts);
        }

        [Fact]
        public void NativeRunnerWords_MapTheirOwnVocabulary_AndKeepMissingOrForeignWordsUnmapped()
        {
            foreach (string word in new[] { "Passed", "Failed", "NotExecuted", "Succeeded", "Interrupted", "FutureWord", "" })
            {
                CatalogueReportedCase test = Case("<testcase name='Save' outcome='" + word + "'/>", true, CatalogueReportKind.Mega);
                CatalogueProjection actual = ReportedOutcomes.Project(test, CatalogueReportKind.Mega);
                Assert.Equal(word, test.RawOutcome);
                if (word == "Passed") Assert.Equal(CatalogueOutcome.Pass, actual.Outcome);
                else if (word == "Failed") Assert.Equal(CatalogueOutcome.Fail, actual.Outcome);
                else if (word == "NotExecuted") Assert.Equal(CatalogueOutcome.Skip, actual.Outcome);
                else
                {
                    Assert.Equal(CatalogueOutcome.None, actual.Outcome);
                    Assert.Equal(CatalogueResultStanding.Unmapped, actual.Standing);
                }
            }
        }

        [Fact]
        public void OrdinaryResults_KeepFailureErrorAndSkipDistinct_AndRefuseAContradictoryGreen()
        {
            Assert.Equal(CatalogueOutcome.Fail, Project("<failure message='expected 2, observed 3'/>").Outcome);
            Assert.Equal(CatalogueOutcome.Broken, Project("<error>process disappeared</error>").Outcome);
            Assert.Equal(CatalogueOutcome.Skip, Project("<skipped message='not selected'/>").Outcome);
            CatalogueProjection conflict = Project("<failure/><skipped/>");
            Assert.Equal(CatalogueResultStanding.Contradictory, conflict.Standing);
            Assert.Equal(CatalogueOutcome.None, conflict.Outcome);
        }

        [Fact]
        public void SurefireFlaky_KeepsBothFailedAttemptsAndTheReportedFinalPass_InTheirOrder()
        {
            CatalogueReportedCase test = Case("<testcase classname='Orders' name='Save[2]'>"
                + "<flakyFailure message='first mismatch'/><flakyError message='second error'/><system-out>passed</system-out>"
                + "</testcase>", true, CatalogueReportKind.Surefire);
            Assert.Equal("Save[2]", test.Member);
            Assert.Equal(CatalogueOutcome.Flaky, ReportedOutcomes.Project(test, CatalogueReportKind.Surefire).Outcome);
            Assert.Collection(test.Attempts,
                first => { Assert.Equal(1, first.Ordinal); Assert.Equal("flakyFailure", first.RawOutcome); Assert.Equal("first mismatch", first.Message); },
                second => { Assert.Equal(2, second.Ordinal); Assert.Equal("flakyError", second.RawOutcome); Assert.Equal("second error", second.Message); },
                final => { Assert.Equal(3, final.Ordinal); Assert.Equal("testcase", final.RawOutcome); });
        }

        [Fact]
        public void SurefireExhaustedRetries_KeepTheFirstFailureClassification_AndAllActualFailures()
        {
            CatalogueReportedCase test = Case("<testcase name='Save'><failure message='first'/>"
                + "<rerunError message='retry'/><rerunFailure message='last'/></testcase>", true, CatalogueReportKind.Surefire);
            Assert.Equal(CatalogueOutcome.Fail, ReportedOutcomes.Project(test, CatalogueReportKind.Surefire).Outcome);
            Assert.Equal("first", test.Message);
            Assert.Equal(3, test.Attempts.Length);
            Assert.Equal("failure", test.Attempts[0].RawOutcome);
            Assert.Equal("rerunError", test.Attempts[1].RawOutcome);
            Assert.Equal("rerunFailure", test.Attempts[2].RawOutcome);
            CatalogueReportedCase conflict = Case("<testcase name='Save'><failure/><flakyFailure/></testcase>", true, CatalogueReportKind.Surefire);
            Assert.Equal(CatalogueResultStanding.Contradictory, ReportedOutcomes.Project(conflict, CatalogueReportKind.Surefire).Standing);
            Assert.Empty(conflict.Attempts);
        }

        [Fact]
        public void Decode_RefusesExternalEntitiesUnselectedRetryDialectsAndCapacity_WithoutPartialCases()
        {
            foreach (string xml in new[]
            {
                "<!DOCTYPE testsuite [<!ENTITY x SYSTEM 'file:///C:/not-authorized'>]><testsuite><testcase name='&x;'/></testsuite>",
                "<testsuite><testcase name='Save'><flakyFailure/></testcase></testsuite>",
                "<testsuites><testcase name='Save'/></testsuites>",
                "<testsuite><testcase name='A'/><testcase name='B'/></testsuite>",
                "<testsuite><testcase name='A' line='0'/></testsuite>",
                "<testsuite><testcase name='A' line='4' endLine='3'/></testsuite>"
            })
            {
                CatalogueParsedReport answer = CatalogueFiles.DecodeReport(xml, CatalogueReportKind.JUnit, true, 1);
                Assert.NotNull(answer.Reason);
                Assert.Empty(answer.Cases);
            }
            foreach (string position in new[] { "0", "1", "6", "unknown" })
            {
                CatalogueParsedReport answer = CatalogueFiles.DecodeReport(
                    "<testsuite><testcase name='A' line='2' endLine='5' declarationLine='"
                    + position + "'/></testsuite>", CatalogueReportKind.Mega, false, 1);
                Assert.NotNull(answer.Reason);
                Assert.Empty(answer.Cases);
            }
            Assert.Equal(2, Case("<testcase name='A' line='2' endLine='5' declarationLine='2'/>",
                false, CatalogueReportKind.Mega).DeclarationLine);
        }

        [Fact]
        public void Message_KeepsBoundedDirectText_WithoutRecursingIntoAnOutcomeBody()
        {
            string nested = new string('x', 5000);
            for (int at = 0; at < 2000; at++) nested = "<detail>" + nested + "</detail>";
            CatalogueReportedCase test = Case("<testcase name='Save'><failure>direct" + nested
                + "<![CDATA[ text]]></failure></testcase>", true);
            Assert.Equal("direct text", test.Message);
            test = Case("<testcase name='Save'><failure>" + new string('x', 5000) + "</failure></testcase>", true);
            Assert.Equal(4096, test.Message.Length);
        }

        [Fact]
        public void ReportProvenance_KeepsRunAndVersion_AndDoesNotGuessAClockZone()
        {
            CatalogueParsedReport report = CatalogueFiles.DecodeReport(
                "<testsuites run='selected-run' sourceVersion='commit-1' scope='selected-executions'"
                + " observedAt='2026-11-22T05:00:00Z'><testsuite name='assembly'><testcase name='Save' outcome='Passed'/>"
                + "</testsuite></testsuites>", CatalogueReportKind.Mega, true, 10);
            Assert.Null(report.Reason);
            Assert.Equal("selected-run", report.Run);
            Assert.Equal("commit-1", report.Version);
            Assert.Equal("selected-executions", report.Scope);
            Assert.Equal(0, report.ObservedAt.Value.Offset.TotalMinutes);
            report = CatalogueFiles.DecodeReport("<testsuite observedAt='2026-11-22T05:00:00'><testcase name='Save'/></testsuite>",
                CatalogueReportKind.JUnit, true, 10);
            Assert.Null(report.ObservedAt);
        }

        private static CatalogueProjection Project(string child)
        { return ReportedOutcomes.Project(Case("<testcase name='Save'>" + child + "</testcase>", true), CatalogueReportKind.JUnit); }

        private static CatalogueReportedCase Case(string xml, bool results, CatalogueReportKind kind = CatalogueReportKind.JUnit)
        {
            CatalogueParsedReport report = CatalogueFiles.DecodeReport("<testsuite name='suite'>" + xml + "</testsuite>", kind, results, 10);
            Assert.Null(report.Reason);
            return Assert.Single(report.Cases);
        }
    }
}
