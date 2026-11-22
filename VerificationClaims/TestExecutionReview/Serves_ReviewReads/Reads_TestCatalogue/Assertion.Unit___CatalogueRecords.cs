//◆ Scope: Check native catalogue labels, incomplete and unreadable results, ambiguity, entry limits and expiry.
using System.Linq;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    public sealed class CatalogueRecordsUnitTest
    {
        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.NativeCatalogueSelection@1
        //◇   Fact: Overview establishes the terminal. Opaque attempts, running and unreadable sources stay distinct.
        [Fact]
        public void Native_UsesLiteralSelectionAndOverview_WithoutGuessingAttemptsOrEvidenceAvailability()
        {
            using (var course = new CatalogueRecordCourse("Persists", "Rejects", "Unfinished", "Interrupted", "Unreadable"))
            {
                course.Add("a", "Persists", TerminalOutcome.Succeeded);
                course.Add("b", "Rejects", TerminalOutcome.Failed);
                course.Add("c", "Unfinished", null, running: true);
                course.Add("d", "Interrupted", TerminalOutcome.Interrupted);
                course.Add("e", "Unreadable", null, unavailable: true);
                TestCatalogueAnswer answer = course.Read();
                Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                Assert.Equal(4, course.OverviewCalls);
                CatalogueTest passed = answer.Document.Tests.Single(test => test.Identity.Member == "Persists");
                Assert.Equal("Succeeded", passed.Result.RawOutcome);
                Assert.Equal(CatalogueOutcome.Pass, passed.Result.Outcome);
                Assert.Equal("z before a", passed.Result.AttemptLabel);
                Assert.Empty(passed.Result.Attempts);
                Assert.Equal("a", passed.Result.Evidence.NativeBinding.ExecutionId);
                Assert.Null(passed.Result.Evidence.ExternalUri);
                Assert.Equal(CatalogueOutcome.Fail, answer.Document.Tests.Single(test => test.Identity.Member == "Rejects").Result.Outcome);
                Assert.Equal(CatalogueResultStanding.Incomplete,
                    answer.Document.Tests.Single(test => test.Identity.Member == "Unfinished").Standing);
                Assert.Equal(CatalogueResultStanding.Unmapped,
                    answer.Document.Tests.Single(test => test.Identity.Member == "Interrupted").Standing);
                Assert.Equal("Interrupted", answer.Document.Tests.Single(test => test.Identity.Member == "Interrupted").Result.RawOutcome);
                Assert.Equal(CatalogueResultStanding.Unmapped,
                    answer.Document.Tests.Single(test => test.Identity.Member == "Unreadable").Standing);
                Assert.Contains(answer.Document.Findings, finding => finding.File == "e"
                    && finding.Kind == CatalogueFindingKind.InputUnavailable);
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.NativeCatalogueSelection@1
        //◇   Fact: Sibling results are retained and contradictory; a passing sibling never hides a failing one.
        [Fact]
        public void Native_DuplicateTestLabelsRetainBothResults_AndEstablishNeitherAsLatest()
        {
            using (var course = new CatalogueRecordCourse("Persists"))
            {
                course.Add("a", "Persists", TerminalOutcome.Succeeded);
                course.Add("b", "Persists", TerminalOutcome.Failed);
                TestCatalogueAnswer answer = course.Read();
                Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                Assert.Equal(2, answer.Document.Tests.Length);
                Assert.All(answer.Document.Tests, test => {
                    Assert.Equal(CatalogueResultStanding.Contradictory, test.Standing);
                    Assert.Equal(CatalogueOutcome.None, test.Result.Outcome);
                    Assert.Empty(test.Result.Attempts);
                });
                Assert.Contains(answer.Document.Tests, test => test.Result.RawOutcome == "Failed");
                Assert.Contains(answer.Document.Tests, test => test.Result.RawOutcome == "Succeeded");
                Assert.Contains(answer.Document.Findings, finding => finding.Kind == CatalogueFindingKind.DuplicateIdentity);
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.NativeCatalogueSelection@1
        //◇   Fact: A partial folder traversal is disclosed on the home without changing an established terminal.
        [Fact]
        public void Native_UnreadableFoldersKeepTheObservedResult_AndDiscloseThePartialTraversal()
        {
            using (var course = new CatalogueRecordCourse("Persists"))
            {
                course.Partial = true;
                course.Add("a", "Persists", TerminalOutcome.Succeeded);
                course.Add("unlabelled", null, TerminalOutcome.Succeeded, missingLabel: true);
                TestCatalogueAnswer answer = course.Read();
                Assert.Equal(CatalogueOutcome.Pass, Assert.Single(answer.Document.Tests).Result.Outcome);
                Assert.Contains("partial", Assert.Single(answer.Document.Homes).Reason);
                Assert.Contains("without a test label", Assert.Single(answer.Document.Homes).Reason);
                Assert.Contains(answer.Document.Findings, finding => finding.File == "unreadable-folder");
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.NativeCatalogueSelection@1
        //◇   Fact: One extra execution detects the entry bound before overviews or a partial matrix are returned.
        [Fact]
        public void Native_EntryBoundRefusesTheWholeDocument_BeforeReadingReturnedOverviews()
        {
            using (var course = new CatalogueRecordCourse("Persists"))
            {
                course.Add("a", "Persists", TerminalOutcome.Succeeded);
                course.Add("b", "Persists", TerminalOutcome.Failed);
                TestCatalogueAnswer answer = course.Read(files: 3);
                Assert.Equal(CatalogueReadStatus.Refused, answer.Status);
                Assert.Null(answer.Document);
                Assert.Equal(0, course.OverviewCalls);
                Assert.Equal(2, course.Selection.MaximumItems);
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.NativeCatalogueSelection@1
        //◇   Fact: An expired overview establishes no catalogue, including no earlier passing fragment.
        [Fact]
        public void Native_ExpiredOverviewReturnsNoDocument()
        {
            using (var course = new CatalogueRecordCourse("Persists"))
            {
                course.Add("a", "Persists", TerminalOutcome.Succeeded);
                course.OverviewStatus = ReviewStatus.Expired;
                TestCatalogueAnswer answer = course.Read();
                Assert.Equal(CatalogueReadStatus.Expired, answer.Status);
                Assert.Null(answer.Document);
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.NativeCatalogueSelection@1
        //◇   Fact: A partial fold that has not reached a terminal cannot establish that an execution is unfinished.
        [Fact]
        public void Native_PartialOverviewWithoutTerminal_IsUnknownRatherThanIncomplete()
        {
            using (var course = new CatalogueRecordCourse("Persists"))
            {
                course.Add("a", "Persists", null);
                course.OverviewStatus = ReviewStatus.Partial;
                CatalogueTest test = Assert.Single(course.Read().Document.Tests);
                Assert.Equal(CatalogueResultStanding.Unmapped, test.Standing);
                Assert.Equal(CatalogueOutcome.None, test.Result.Outcome);
                Assert.Contains("partial", test.Result.Message);
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.NativeCatalogueSelection@1
        //◇   Fact: An unreadable overview leaves its outcome unknown; another execution's known terminal survives.
        [Fact]
        public void Native_NullOrCapacityOverview_DoesNotRefuseHealthySiblingResults()
        {
            foreach (bool noAnswer in new[] { false, true })
                using (var course = new CatalogueRecordCourse("Unreadable", "Persists"))
                {
                    course.Add("a", "Unreadable", TerminalOutcome.Succeeded);
                    course.Add("b", "Persists", TerminalOutcome.Succeeded);
                    course.OverrideExecution = "a";
                    course.NullOverview = noAnswer;
                    course.OverviewStatus = ReviewStatus.Unavailable;
                    course.OverviewFault = ReviewFault.Capacity;
                    TestCatalogueAnswer answer = course.Read();
                    Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                    CatalogueTest unknown = answer.Document.Tests.Single(test => test.Identity.Member == "Unreadable");
                    Assert.Equal(CatalogueResultStanding.Unmapped, unknown.Standing);
                    Assert.Equal(CatalogueOutcome.None, unknown.Result.Outcome);
                    Assert.False(string.IsNullOrEmpty(unknown.Result.Message));
                    Assert.Equal(CatalogueOutcome.Pass,
                        answer.Document.Tests.Single(test => test.Identity.Member == "Persists").Result.Outcome);
                }
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.NativeCatalogueSelection@1
        //◇   Fact: Attaching a native result cannot change a defined page's configured rule spelling.
        [Fact]
        public void Native_PageKeepsItsCustomSeparator_BeforeAndAfterAResultExists()
        {
            foreach (bool withResult in new[] { false, true })
                using (var course = new CatalogueRecordCourse(true, "Area_Save_Persists"))
                {
                    if (withResult) course.Add("a", "Area_Save_Persists", TerminalOutcome.Succeeded);
                    CatalogueTest test = Assert.Single(course.Read().Document.Tests);
                    Assert.Equal("Area/Save/Persists", test.Metadata.Rule);
                    Assert.Equal(withResult, test.Result != null);
                }
        }
    }
}
