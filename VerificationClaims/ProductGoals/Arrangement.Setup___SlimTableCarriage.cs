//◆ Scope:        Authors one native table call for the pinned stock runner and reads its composed answer as rows.
//◆ Best-known arts: consumer-driven protocol testing; length-framed nested serialization.
//◇ Minimal sufficiency: One table author/reader over the existing step and list grammar; no second parser.
using System.Collections.Generic;
using System.IO;

namespace Mega.Tests.ProductGoals
{
    //◇ Assumption:
    //◇   Source:     Pinned FitSharp 2022.11.13 IdentifierName, ParseList and ComposeList metadata and IL.
    //◇   Fact:       The trimmed member name binds case-insensitively. The table is carried as one argument and
    //◇               composed as an IList result. The binder constructs each declared branch, so an interface parameter
    //◇               cannot supply its own instance.

    //◇ Assumption:
    //◇   Source:     Pinned FitNesse 5.3.26 table-table reference.
    //◇   Fact:       The fixture-name row is consumed by make. The rows passed to DoTable start at the first authored
    //◇               row.

    //◆ Scope:
    //◆   Owns:       Authored and parsed table carriage through the pinned runner.
    //◆   Excludes:   General binder compatibility inferred from source metadata alone.
    internal static class SlimTableCarriage
    {
        internal const string TableMethod = "DoTable";

        //◆ Invariant:    Author fresh lifecycle row arrays using the existing public member spelling and pinned
        //◆               argument order.
        internal static string[] BeginRow(string attempt, string invocation, string runner, string test)
        {
            return new[] { "BeginExecution", attempt, "", invocation, runner, test, "", "", "" };
        }

        internal static string[] EndRow()
        {
            return new[] { "EndExecution" };
        }

        //◆ Invariant:    Accumulate the supplied rows, then issue one call-table. Preserve all cells and ordering
        //◆               without padding or trimming.
        internal static IEnumerable<string> Steps(string instance, params string[][] rows)
        {
            foreach (string[] row in rows) yield return StockRunnerCase.Step("table-row", row);
            yield return StockRunnerCase.Step("call-table", instance, TableMethod);
        }

        //◆ Meaning:
        //◆   From:       Null from the composed answer reader.
        //◆   Warrants:   The raw answer was a throw, flat list or leaf.
        //◆   Excludes:   A legitimately empty table.
        internal static string[][] Rows(string answer)
        {
            if (answer == null) return null;
            try
            {
                List<string> rows = SlimSteps.Parse(answer);
                var table = new string[rows.Count][];
                for (int at = 0; at < rows.Count; at++) table[at] = SlimSteps.Parse(rows[at]).ToArray();
                return table;
            }
            catch (InvalidDataException)
            {
                return null;
            }
        }

        //◆ Invariant:    A directive is the cell text before its first colon, or the full cell without one. Empty
        //◆               leaves the authored cell intact.
        internal static string Verdict(string cell)
        {
            int colon = cell.IndexOf(':');
            return colon < 0 ? cell : cell.Substring(0, colon);
        }
    }
}
