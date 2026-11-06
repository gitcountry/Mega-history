//◆ Authors one native table call for the pinned stock runner and reads its composed answer as rows.
//◆ Best-known arts: consumer-driven protocol testing; length-framed nested serialization.
//◇ Minimal sufficiency: One table author/reader over the existing step and list grammar; no second parser.
using System.Collections.Generic;
using System.IO;

namespace Mega.Tests.ProductGoals
{
    //◆ The native authoring surface a FitNesse Table table reaches: one call whose single argument is the
    //◆  whole table and whose answer is the composed result table. Stock 2022.11.13 binds it by the member
    //◆  name alone, case-insensitively after trimming (fitSharp.Machine.Model.IdentifierName.Matches), so a
    //◆  page's "doTable" reaches a public DoTable; the argument binds because the declared parameter type is
    //◆  assignable to IList, has a public parameterless constructor and has one generic argument that each
    //◆  branch is parsed as in turn (fitSharp.Slim.Operators.ParseList), and the answer composes back because
    //◆  the returned value is an IList composed element by element (ComposeList). An interface parameter type
    //◆  would have no instance to create and is not bindable.
    //◇ Read from the pinned fitSharp.dll's own metadata and IL, not from a fixture or a guessed binder; the
    //◇  real carriage is still only what the pinned runner actually does when these cases run.
    //◆ The rows this author sends are the rows a FitNesse table table passes: that list begins at the wiki
    //◆  table's second row, the fixture-name row being consumed by the make, so row 0 here is the first
    //◆  authored row. Taken from the pinned FitNesse 5.3.26 reference page, not from this driver's own shape.
    internal static class SlimTableCarriage
    {
        internal const string TableMethod = "DoTable";

        //◆ The lifecycle rows, spelled exactly as the existing public members and in their pinned parameter
        //◆  order, so a table authors the same begin and end the packed route already offers. Fresh arrays per
        //◆  call: no case shares a cell with another.
        internal static string[] BeginRow(string attempt, string invocation, string runner, string test)
        {
            return new[] { "BeginExecution", attempt, "", invocation, runner, test, "", "", "" };
        }

        internal static string[] EndRow()
        {
            return new[] { "EndExecution" };
        }

        //◆ The step lines that send these rows as one table to instance: each row is accumulated, then one
        //◆  call-table consumes them all. The rows cross verbatim; nothing here pads, trims or orders them.
        internal static IEnumerable<string> Steps(string instance, params string[][] rows)
        {
            foreach (string[] row in rows) yield return StockRunnerCase.Step("table-row", row);
            yield return StockRunnerCase.Step("call-table", instance, TableMethod);
        }

        //◆ The answer read as rows of cells, or null when it is not a composed table at all: a thrown refusal,
        //◆  a flat list or a leaf is reported as the absence of a table so the caller asserts on the raw answer
        //◆  rather than on an invented empty one.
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

        //◆ One result cell's directive: the text before its first colon, or the whole cell when it carries
        //◆  none. "" is the directive of a cell the fixture leaves as the author wrote it.
        internal static string Verdict(string cell)
        {
            int colon = cell.IndexOf(':');
            return colon < 0 ? cell : cell.Substring(0, colon);
        }
    }
}
