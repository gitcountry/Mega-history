//◆ Scope: Project supported reported results while keeping absent, contradictory and unmapped facts distinct.
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal static class ReportedOutcomes
    {
        internal static CatalogueProjection Project(CatalogueReportedCase test, CatalogueReportKind kind)
        {
            if (!test.HasResult) return new CatalogueProjection(CatalogueOutcome.None, CatalogueResultStanding.NoResult);
            if (test.Contradictory)
                return new CatalogueProjection(CatalogueOutcome.None, CatalogueResultStanding.Contradictory);
            if (kind == CatalogueReportKind.FitNesse)
            {
                if (test.RawOutcome == "failure" || test.RawOutcome == "error+failure" || test.RawOutcome == "failure+error")
                    return Established(CatalogueOutcome.Fail);
                if (test.RawOutcome == "error") return Established(CatalogueOutcome.Broken);
                if (test.RawOutcome == "testcase" && test.Assertions.HasValue && test.Assertions.Value > 0)
                    return Established(CatalogueOutcome.Pass);
                return new CatalogueProjection(CatalogueOutcome.None, CatalogueResultStanding.Unmapped);
            }
            if (kind == CatalogueReportKind.Mega)
            {
                if (test.RawOutcome == "Passed") return Established(CatalogueOutcome.Pass);
                if (test.RawOutcome == "Failed") return Established(CatalogueOutcome.Fail);
                if (test.RawOutcome == "NotExecuted") return Established(CatalogueOutcome.Skip);
                return new CatalogueProjection(CatalogueOutcome.None, CatalogueResultStanding.Unmapped);
            }
            if (kind == CatalogueReportKind.Surefire && test.Attempts.Length > 1
                && test.Attempts[test.Attempts.Length - 1].RawOutcome == "testcase"
                && (test.RawOutcome == "flakyFailure" || test.RawOutcome == "flakyError"))
                return Established(CatalogueOutcome.Flaky);
            if (test.RawOutcome == "testcase") return Established(CatalogueOutcome.Pass);
            if (test.RawOutcome == "failure") return Established(CatalogueOutcome.Fail);
            if (test.RawOutcome == "error") return Established(CatalogueOutcome.Broken);
            if (test.RawOutcome == "skipped") return Established(CatalogueOutcome.Skip);
            return new CatalogueProjection(CatalogueOutcome.None, CatalogueResultStanding.Unmapped);
        }

        private static CatalogueProjection Established(CatalogueOutcome outcome)
        { return new CatalogueProjection(outcome, CatalogueResultStanding.Established); }
    }
}
