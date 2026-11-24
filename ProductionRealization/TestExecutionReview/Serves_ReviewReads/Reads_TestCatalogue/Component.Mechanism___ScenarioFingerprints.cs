//◆ Scope: Decode pinned Slim scenario signatures and fingerprint known body cells without exporting literals.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed partial class CatalogueFiles
    {
        public ImmutableArray<CatalogueFinding> ScenarioFindings(ImmutableArray<FitNesseScenarioOccurrence> occurrences)
        {
            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            var bodies = new Dictionary<string, string>(StringComparer.Ordinal);
            var shapes = new Dictionary<string, string>(StringComparer.Ordinal);
            var findings = ImmutableArray.CreateBuilder<CatalogueFinding>();
            foreach (FitNesseScenarioOccurrence occurrence in occurrences)
            {
                CatalogueScenario scenario = occurrence.Scenario;
                if (RememberDifferent(names, scenario.Name, scenario.Page))
                    findings.Add(ScenarioFinding(scenario, CatalogueFindingKind.ScenarioNameRepeated,
                        "the authored name also occurs on another page in this home"));
                if (RememberDifferent(bodies, scenario.BodySha256, scenario.Name))
                    findings.Add(ScenarioFinding(scenario, CatalogueFindingKind.ScenarioBodyRepeated,
                        "the canonical scenario body also occurs under another name"));
                if (occurrence.LiteralShape == null)
                    findings.Add(ScenarioFinding(scenario, CatalogueFindingKind.ScenarioUnsupported,
                        "the scenario body has no established literal-only comparison"));
                else if (RememberDifferent(shapes, occurrence.LiteralShape, scenario.BodySha256))
                    findings.Add(ScenarioFinding(scenario, CatalogueFindingKind.ScenarioLiteralVariants,
                        "a scenario has the same recognized structure with different literal values"));
            }
            return findings.ToImmutable();
        }

        private static CatalogueFinding ScenarioFinding(CatalogueScenario scenario, CatalogueFindingKind kind, string message)
        { return new CatalogueFinding(kind, scenario.Home, null, scenario.File, scenario.Line, message); }

        private static bool RememberDifferent(Dictionary<string, string> found, string key, string value)
        {
            if (found.TryGetValue(key, out string earlier)) return earlier != value;
            found.Add(key, value);
            return false;
        }

        private static FitNesseScenario DecodeScenario(string[] header, string[] lines, int start, int end)
        {
            if (header.Length < 2 || start + 1 == end || UnsupportedMarkup(lines[start])) return null;
            var name = new List<string>();
            var parameters = new List<string>();
            if (header[1].IndexOf('_') >= 0)
            {
                if (header.Length != 3) return null;
                int slots = 0;
                foreach (string part in header[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (part == "_") slots++;
                    else if (part.IndexOf('_') >= 0) return null;
                    else name.Add(part);
                }
                parameters.AddRange(header[2].Split(','));
                if (slots != parameters.Count) return null;
            }
            else
            {
                for (int at = 1; at < header.Length; at += 2)
                {
                    if (header[at].Length == 0) return null;
                    name.Add(header[at]);
                    if (at + 1 < header.Length) parameters.Add(header[at + 1]);
                }
            }
            if (name.Count == 0) return null;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var inputs = ImmutableArray.CreateBuilder<string>();
            var outputs = ImmutableArray.CreateBuilder<string>();
            foreach (string raw in parameters)
            {
                string parameter = raw.Trim();
                bool output = parameter.EndsWith("?", StringComparison.Ordinal);
                string label = output ? parameter.Substring(0, parameter.Length - 1) : parameter;
                if (!ArgumentLabel(label) || !seen.Add(label)) return null;
                if (output) outputs.Add(label);
                else inputs.Add(label);
            }
            var body = ImmutableArray.CreateBuilder<string>();
            var shape = ImmutableArray.CreateBuilder<string>();
            body.Add("fitnesse-scenario-body-v1");
            shape.Add("fitnesse-scenario-literals-v1");
            bool known = true;
            for (int at = start + 1; at < end; at++)
            {
                if (UnsupportedMarkup(lines[at])) return null;
                string[] row = Cells(lines[at]);
                body.Add(null);
                body.AddRange(row);
                if (known) known = AddShape(shape, row);
            }
            return new FitNesseScenario(start + 1, string.Join(" ", name), inputs.ToImmutable(),
                outputs.ToImmutable(), ValueDigest.Of(body.ToImmutable()), known ? ValueDigest.Of(shape.ToImmutable()) : null);
        }

        private static bool ArgumentLabel(string label)
        {
            if (label.Length > 64) return false;
            foreach (string word in label.Split(' ')) if (!SelectorName(word)) return false;
            return true;
        }

        private static bool AddShape(ImmutableArray<string>.Builder shape, string[] row)
        {
            string head = row[0].ToLowerInvariant();
            bool comment = head.Length == 0 || head == "note" || head[0] == '#' || head[0] == '*';
            int command = head == "check" || head == "check not" || head == "show" || head == "ensure"
                || head == "reject" || head == "start" || (head.StartsWith("$", StringComparison.Ordinal)
                    && head.EndsWith("=", StringComparison.Ordinal)) ? 1 : 0;
            if (!comment && (command >= row.Length || row[command].Length == 0
                || row[command].IndexOfAny(new[] { '@', '$', '{', '}' }) >= 0)) return false;
            bool rest = !comment && (head == "start" || row[command].EndsWith(";", StringComparison.Ordinal));
            bool check = head == "check" || head == "check not";
            if (check && row.Length <= command + 1) return false;
            shape.Add("row");
            for (int at = 0; at < row.Length; at++)
            {
                string value = row[at];
                bool operand = !comment && at > command && (rest || (at - command) % 2 == 1 || (check && at == row.Length - 1));
                if (operand && PlainLiteral(value)) shape.Add(null);
                else shape.Add("cell:" + value);
            }
            return true;
        }

        private static bool PlainLiteral(string value)
        {
            return value.Length > 0 && value.IndexOfAny(new[] { '$', '@', '<', '>', '=', '{', '}', '[', ']' }) < 0;
        }
    }
}
