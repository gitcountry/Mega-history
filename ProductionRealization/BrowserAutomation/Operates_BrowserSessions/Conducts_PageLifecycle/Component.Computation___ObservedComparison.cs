//◆ Compares provider observations with authored expectations in cell order.
//◆ Best-known arts: pure functions; explicit comparison policy.
//◇ Minimal sufficiency: one ordinal comparison rule; no provider-side policy.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ the provider observes and never compares; this is the one comparison rule. Cells are taken in the
    //◆  provider's detail-then-cell order and paired with ExpectedValues by position.
    internal static class ObservedComparison
    {
        internal const string Matcher = "ordinal-equals";
        private static readonly ImmutableArray<string> Visible = ImmutableArray.Create("true");

        internal static ImmutableArray<string> Expected(BrowserReadSelection selection, ImmutableArray<string> authored)
        {
            return selection.Kind == BrowserReadKind.Visibility ? Visible : authored;
        }

        //◆ each cell keeps the provider's row, column, observation and observed text and gains its paired
        //◆  expected value (null when unpaired), this matcher and Matched: an Observed cell whose text equals its
        //◆  paired value ordinally. A missing (default) detail list compares as empty.
        internal static ImmutableArray<CommandDetail> Compare(ImmutableArray<CommandDetail> observed, ImmutableArray<string> expected)
        {
            if (observed.IsDefault) return ImmutableArray<CommandDetail>.Empty;
            var details = new CommandDetail[observed.Length];
            int paired = 0;
            for (int d = 0; d < observed.Length; d++)
            {
                CommandDetail detail = observed[d];
                if (detail == null || detail.Cells.IsDefault)
                {
                    details[d] = detail;
                    continue;
                }
                var cells = new ComparisonCell[detail.Cells.Length];
                for (int c = 0; c < detail.Cells.Length; c++)
                {
                    ComparisonCell cell = detail.Cells[c];
                    string wanted = paired < expected.Length ? expected[paired] : null;
                    bool matched = paired < expected.Length && cell != null && cell.Observation == Disposition.Observed && string.Equals(cell.ProtectedObserved, wanted);
                    cells[c] = cell == null ? null : new ComparisonCell(cell.Row, cell.Column, wanted, cell.Observation, cell.ProtectedObserved, Matcher, matched);
                    paired++;
                }
                details[d] = new CommandDetail(detail.Identity, detail.ParentIdentity, detail.Stage, detail.Observation, detail.Observed, ImmutableArray.Create(cells));
            }
            return ImmutableArray.Create(details);
        }

        //◆ Every expected value is paired with a matched cell and no cell is unpaired. Visibility's
        //◆  fixed expected true is supplied by Expected, never inferred from the presence of a detail.
        internal static bool Satisfied(ImmutableArray<CommandDetail> compared, ImmutableArray<string> expected)
        {
            if (compared.IsDefault || expected.IsDefault) return false;
            if (expected.Length == 0) return false;
            int cells = 0;
            for (int d = 0; d < compared.Length; d++)
            {
                CommandDetail detail = compared[d];
                if (detail == null || detail.Cells.IsDefault) continue;
                for (int c = 0; c < detail.Cells.Length; c++)
                {
                    ComparisonCell cell = detail.Cells[c];
                    if (cell == null || !cell.Matched) return false;
                    cells++;
                }
            }
            return cells == expected.Length;
        }
    }
}
