//◆ Scope: Recognize authored scenario blocks and one opt-in, plain FitNesse Decision Table per case page.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed partial class CatalogueFiles
    {
        private sealed class AuthoringScan
        {
            internal readonly List<FitNesseScenario> Scenarios = new List<FitNesseScenario>();
            internal readonly List<int> UnsupportedScenarios = new List<int>();
            internal ImmutableArray<CatalogueDimensionRow> Dimensions;
            internal string DimensionReason;
            internal int DimensionLine;

            internal FitNesseAuthoringPage Answer(bool exceeded = false)
            {
                return new FitNesseAuthoringPage(ImmutableArray.Create(Scenarios.ToArray()),
                    ImmutableArray.Create(UnsupportedScenarios.ToArray()), Dimensions, DimensionReason, DimensionLine, exceeded);
            }
        }

        public FitNesseAuthoringPage Authoring(string text, int bodyFirstLine, bool isTest, int maximumEntries)
        { return DecodeAuthoring(text, bodyFirstLine, isTest, maximumEntries); }

        internal static FitNesseAuthoringPage DecodeAuthoring(string text, int bodyFirstLine, bool isTest, int maximumEntries)
        {
            var output = new AuthoringScan();
            string[] lines = text.Split('\n');
            int dimensionEntries = 0;
            bool anotherCaseTable = false;
            for (int start = bodyFirstLine - 1; start < lines.Length;)
            {
                bool marked = isTest && start + 1 < lines.Length && PipeStart(lines[start]) >= 0
                    && MarkedHeader(lines[start + 1]);
                if (!TableLine(lines[start], out _))
                {
                    if (marked) RefuseMalformedTable(output, start);
                    start++;
                    continue;
                }
                int end = start + 1;
                while (end < lines.Length && TableLine(lines[end], out bool opening) && !opening) end++;
                string[] first = Cells(lines[start]);
                string kind = first.Length == 0 ? "" : first[0];
                if (kind.Equals("scenario", StringComparison.OrdinalIgnoreCase))
                {
                    if (output.Scenarios.Count + output.UnsupportedScenarios.Count >= maximumEntries)
                    return output.Answer(true);
                    FitNesseScenario scenario = DecodeScenario(first, lines, start, end);
                    if (scenario == null) output.UnsupportedScenarios.Add(start + 1);
                    else output.Scenarios.Add(scenario);
                }
                else if (isTest)
                {
                    string[] header = end > start + 1 ? Cells(lines[start + 1]) : Array.Empty<string>();
                    if (marked)
                    {
                        if (header.Length == 0 || (end < lines.Length && PipeStart(lines[end]) == 0)
                            || char.IsWhiteSpace(lines[start][0]) || char.IsWhiteSpace(lines[start + 1][0]))
                            RefuseMalformedTable(output, start);
                        else if (output.DimensionLine != 0 || !Decision(kind)
                            || UnsupportedMarkup(lines[start]) || UnsupportedMarkup(lines[start + 1]))
                            output.DimensionReason = "a sliceable page needs exactly one marked Decision Table";
                        else
                        {
                            output.DimensionLine = start + 2;
                            output.Dimensions = Rows(header, lines, start + 2, end, maximumEntries,
                                out output.DimensionReason, out dimensionEntries);
                            if (dimensionEntries > maximumEntries) return output.Answer(true);
                        }
                        if (output.DimensionLine == 0) output.DimensionLine = start + 2;
                    }
                    else if (!Auxiliary(kind)) anotherCaseTable = true;
                }
                start = end;
            }
            if (output.DimensionLine != 0 && (anotherCaseTable || HasUnsupportedSliceContext(lines, bodyFirstLine - 1)))
                output.DimensionReason = "a sliceable page cannot contain another case table, an explicit include or multiline wiki markup";
            if (output.DimensionReason != null) output.Dimensions = ImmutableArray<CatalogueDimensionRow>.Empty;
            return output.Answer();
        }

        private static bool HasUnsupportedSliceContext(string[] lines, int first)
        {
            for (int at = first; at < lines.Length; at++)
            {
                string line = lines[at].TrimStart();
                if (line.StartsWith("!include", StringComparison.OrdinalIgnoreCase)
                    || Unclosed(line, "{{{", "}}}") || Unclosed(line, "!-", "-!")
                    || (line.StartsWith("!define", StringComparison.OrdinalIgnoreCase)
                        && (Unclosed(line, "{", "}") || Unclosed(line, "(", ")") || Unclosed(line, "[", "]")))) return true;
            }
            return false;
        }

        private static bool Unclosed(string line, string open, string close)
        {
            int at = line.LastIndexOf(open, StringComparison.Ordinal);
            return at >= 0 && line.IndexOf(close, at + open.Length, StringComparison.Ordinal) < 0;
        }

        private static void RefuseMalformedTable(AuthoringScan output, int start)
        {
            if (output.DimensionLine == 0) output.DimensionLine = start + 2;
            output.DimensionReason = "a marked case table has a malformed opening, header or row";
        }

        private static bool MarkedHeader(string line)
        {
            if (PipeStart(line) != 0) return false;
            foreach (string cell in line.Split('|'))
                if (cell.TrimStart().StartsWith("#@", StringComparison.Ordinal)) return true;
            return false;
        }

        private static ImmutableArray<CatalogueDimensionRow> Rows(string[] header, string[] lines, int first,
            int end, int maximumEntries, out string reason, out int count)
        {
            count = end - first;
            var indexes = new Dictionary<int, string>();
            var unique = new HashSet<string>(StringComparer.Ordinal);
            reason = null;
            for (int col = 0; col < header.Length; col++)
            {
                if (!header[col].StartsWith("#@", StringComparison.Ordinal)) continue;
                string name = header[col].Substring(2);
                if (!SelectorName(name) || !unique.Add(name))
                { reason = "the dimension header name is invalid or repeated"; return default; }
                indexes.Add(col, name);
            }
            if (count > maximumEntries) return default;
            if (first == end) { reason = "a marked case table needs at least one data row"; return default; }
            var rows = ImmutableArray.CreateBuilder<CatalogueDimensionRow>();
            for (int at = first; at < end; at++)
            {
                string[] cells = Cells(lines[at]);
                if (char.IsWhiteSpace(lines[at][0]) || UnsupportedMarkup(lines[at]) || cells.Length < header.Length)
                { reason = "a marked case row has unsupported markup or too few cells"; return default; }
                var values = ImmutableArray.CreateBuilder<CatalogueDimensionValue>();
                foreach (KeyValuePair<int, string> dimension in indexes)
                {
                    string value = cells[dimension.Key];
                    if (!SelectorValue(value))
                    { reason = "a marked case row needs a bounded, literal dimension value"; return default; }
                    values.Add(new CatalogueDimensionValue(dimension.Value, value));
                }
                rows.Add(new CatalogueDimensionRow(at + 1, values.ToImmutable()));
            }
            return rows.ToImmutable();
        }

        internal static bool SelectorName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 64 || !Letter(name[0])) return false;
            foreach (char ch in name)
                if (!Letter(ch) && (ch < '0' || ch > '9') && ch != '-' && ch != '_') return false;
            return true;
        }

        internal static bool SelectorValue(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 128 || text.Trim() != text
                || text.IndexOfAny(new[] { '$', '@', '|' }) >= 0 || UnsupportedMarkup(text)) return false;
            foreach (char ch in text) if (char.IsControl(ch)) return false;
            return true;
        }

        private static bool Letter(char ch)
        { return (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z'); }

        internal static bool UnsupportedMarkup(string line)
        {
            return line.Contains("!-") || line.Contains("{{{") || line.Contains("!{")
                || line.Contains("!(") || line.Contains("![") || line.Contains("!<");
        }

        private static bool Decision(string kind)
        {
            if (kind.Length == 0) return false;
            if (kind.StartsWith("decision:", StringComparison.OrdinalIgnoreCase)
                || kind.StartsWith("dt:", StringComparison.OrdinalIgnoreCase)) return true;
            return !Auxiliary(kind) && kind.IndexOf(':') < 0
                && !kind.Equals("decision", StringComparison.OrdinalIgnoreCase)
                && !kind.Equals("query", StringComparison.OrdinalIgnoreCase)
                && !kind.Equals("baseline decision", StringComparison.OrdinalIgnoreCase)
                && !kind.Equals("define alias", StringComparison.OrdinalIgnoreCase)
                && !kind.Equals("define table type", StringComparison.OrdinalIgnoreCase)
                && !kind.Equals("verify script", StringComparison.OrdinalIgnoreCase);
        }

        private static bool Auxiliary(string kind)
        {
            int colon = kind.IndexOf(':');
            string prefix = (colon < 0 ? kind : kind.Substring(0, colon)).Trim().ToLowerInvariant();
            return prefix == "script" || prefix == "scenario" || prefix == "import" || prefix == "library"
                || prefix == "comment";
        }

        private static bool TableLine(string line, out bool opening)
        {
            string cells = line.Trim();
            int pipe = PipeStart(cells);
            opening = pipe > 0;
            return pipe >= 0 && cells.Length > pipe + 1 && cells[cells.Length - 1] == '|';
        }

        private static int PipeStart(string line)
        {
            string cells = line.TrimStart();
            int pipe = cells.IndexOf('|');
            return pipe == 0 || (pipe >= 1 && pipe <= 2 && (cells.Substring(0, pipe) == "!"
                || cells.Substring(0, pipe) == "-" || cells.Substring(0, pipe) == "-!")) ? pipe : -1;
        }

        internal static string[] Cells(string line)
        {
            string cells = line.Trim();
            int pipe = cells.IndexOf('|');
            if (pipe < 0 || pipe + 1 >= cells.Length) return Array.Empty<string>();
            string[] found = cells.Substring(pipe + 1, cells.Length - pipe - 2).Split('|');
            for (int at = 0; at < found.Length; at++) found[at] = found[at].Trim();
            return found;
        }
    }
}
