//◆ Scope: Project supported reported results while keeping absent, contradictory and unmapped facts distinct.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal static class ReportedOutcomes
    {
        internal static string NativeSourceNote(string run, string attempt, int count)
        { return "native run label: " + run + "; attempt label: " + (attempt ?? "not selected")
            + "; located executions observed: " + count.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + "; no measured physical-byte count or retry order"; }

        internal static CatalogueResult Native(ExternalReferences labels, TerminalSnapshot terminal,
            ExecutionBinding binding, string unavailable)
        {
            string raw = terminal == null ? null : terminal.Outcome == TerminalOutcome.Succeeded ? "Succeeded"
                : terminal.Outcome == TerminalOutcome.Failed ? "Failed"
                : terminal.Outcome == TerminalOutcome.Interrupted ? "Interrupted" : null;
            CatalogueOutcome outcome = terminal == null ? CatalogueOutcome.None
                : terminal.Outcome == TerminalOutcome.Succeeded ? CatalogueOutcome.Pass
                : terminal.Outcome == TerminalOutcome.Failed ? CatalogueOutcome.Fail
                : CatalogueOutcome.None;
            return new CatalogueResult(labels.Run, null, raw, outcome, unavailable,
                ImmutableArray<CatalogueAttempt>.Empty, new CatalogueEvidenceLink(binding, null), labels.Attempt, terminal);
        }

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
