//◆ Scope: Check catalogue pages, safe content, explicit standings and preservation of existing output.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed partial class JenkinsEvidenceToolProductTest
    {
        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.CatalogueViewer@1
        //◇   Fact: Matrix and rule pagination keep all declared cases, standings and safe text without inventing media.
        [Fact]
        public void CatalogueReport_PagesWholeRulesAndTests_PreservesUnknownsAndEscapesMessages_WithoutInventedMedia()
        {
            RunInOwnedWork(work =>
            {
                string input = Path.Combine(work, "catalogue-input.json");
                JsonObject envelope = CatalogueViewerInput();
                WriteJson(input, envelope);
                string output = Path.Combine(work, "output");
                using (JsonDocument operation = RunTool(work, "-Mode Report " + Arg("InputFile", input) + " "
                    + Arg("OutputDirectory", output) + " " + JsonAssetArgs(work), true))
                    Assert.Equal("Catalogue", operation.RootElement.GetProperty("result").GetProperty("kind").GetString());
                string root = Path.Combine(output, "catalogue");
                Assert.Equal(File.ReadAllBytes(input), File.ReadAllBytes(Path.Combine(root, "catalogue.json")));
                Assert.True(File.Exists(Path.Combine(root, "all-2.html")));
                string index = File.ReadAllText(Path.Combine(root, "index.html"));
                Assert.Contains("Partial definitions", index);
                Assert.Contains("Results only", index);
                Assert.Contains("Reported runs: declared fixture", index);
                string[] pages = Directory.GetFiles(root, "*.html");
                var seen = new Dictionary<int, int>();
                foreach (string page in Directory.GetFiles(root, "rule-*.html"))
                    foreach (Match link in Regex.Matches(File.ReadAllText(page), "href=\"test-([0-9]{5})\\.html\""))
                    {
                        int number = int.Parse(link.Groups[1].Value);
                        seen[number] = seen.ContainsKey(number) ? seen[number] + 1 : 1;
                    }
                Assert.Equal(61, seen.Count);
                Assert.All(seen.Values, count => Assert.Equal(1, count));
                foreach (string page in pages)
                {
                    string html = File.ReadAllText(page);
                    Assert.DoesNotContain("<script>", html);
                    Assert.DoesNotContain("<video", html);
                    Assert.DoesNotContain("<img", html);
                    foreach (Match link in Regex.Matches(html, "href=\"([^\"]+)\""))
                        Assert.True(File.Exists(Path.Combine(root, link.Groups[1].Value)), page + " -> " + link.Groups[1].Value);
                }
                string failed = File.ReadAllText(Path.Combine(root, "test-00000.html"));
                Assert.Contains("&lt;script&gt;", failed);
                Assert.Contains("raw: failure", failed);
                Assert.Contains("viewer-logo\" for=\"dark-theme", failed);
                Assert.Contains("<label class=\"viewer-word\" for=\"dark-theme\">MEGA</label>", failed);
                Assert.DoesNotContain("<input hidden", failed);
                const string errorNote = "Broken means the report recorded an error for this test and no failure.";
                Assert.DoesNotContain(errorNote, failed);
                Assert.Contains(errorNote, File.ReadAllText(Path.Combine(root, "test-00006.html")));
                Assert.Contains("Unmapped", File.ReadAllText(Path.Combine(root, "test-00002.html")));
                Assert.Contains("Reported attempts", File.ReadAllText(Path.Combine(root, "test-00003.html")));
                Assert.Contains("Missing", File.ReadAllText(Path.Combine(root, "test-00004.html")));
                string missing = File.ReadAllText(Path.Combine(root, "test-00004.html"));
                Assert.Contains("checks.txt (marker line not recorded)", missing);
                Assert.DoesNotContain(":0&ndash;0", missing);
                Assert.Contains("checks.txt:1&ndash;2", failed);
                Assert.Contains("Declared skeleton", File.ReadAllText(Path.Combine(root, "test-00005.html")));
            });
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.CatalogueViewer@1
        //◇   Fact: A viewer cannot turn an unestablished result green or replace an existing archived report.
        [Fact]
        public void CatalogueReport_RefusesInconsistentOutcome_AndPreservesExistingOutputOnAnotherReport()
        {
            RunInOwnedWork(work =>
            {
                JsonObject envelope = CatalogueViewerInput();
                string input = Path.Combine(work, "catalogue-input.json");
                envelope["answer"]["document"]["tests"][2]["result"]["outcome"] = "Pass";
                WriteJson(input, envelope);
                string rejected = Path.Combine(work, "rejected");
                ToolRun refusal = RunToolRaw(work, "-Mode Report " + Arg("InputFile", input) + " "
                    + Arg("OutputDirectory", rejected) + " " + JsonAssetArgs(work));
                Assert.True(refusal.Launch.NormalCompletion, refusal.Describe());
                Assert.Equal(2, refusal.ExitCode);
                Assert.Contains("unestablished-catalogue-outcome", refusal.Stderr);
                Assert.False(Directory.Exists(rejected));
                envelope["answer"]["document"]["tests"][2]["result"]["outcome"] = "None";
                WriteJson(input, envelope);
                string output = Path.Combine(work, "valid");
                string arguments = "-Mode Report " + Arg("InputFile", input) + " " + Arg("OutputDirectory", output)
                    + " " + JsonAssetArgs(work);
                using (RunTool(work, arguments, true)) { }
                string path = Path.Combine(output, "catalogue", "index.html");
                byte[] before = File.ReadAllBytes(path);
                ToolRun existing = RunToolRaw(work, arguments);
                Assert.Equal(2, existing.ExitCode);
                Assert.True(existing.Launch.NormalCompletion, existing.Describe());
                Assert.Contains("catalogue-output-already-exists", existing.Stderr);
                Assert.Equal(before, File.ReadAllBytes(path));
                Assert.Empty(Directory.GetDirectories(output, ".catalogue-*.stage"));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice: One rule has 41 cases; 20 more rules cross the matrix boundary.
        //◇   Because: A large rule and many small rules need distinct pagination without losing any test identity.
        private static JsonObject CatalogueViewerInput()
        {
            var tests = new JsonArray();
            for (int i = 0; i < 61; i++)
            {
                bool odd = i % 2 == 1;
                string raw = i == 0 ? "failure" : i == 2 ? "Interrupted" : i == 3 ? "flakyFailure"
                    : i == 6 ? "error" : "testcase";
                var attempts = new JsonArray();
                if (i == 3)
                {
                    attempts.Add(new JsonObject { ["ordinal"] = 1, ["rawOutcome"] = "flakyFailure", ["message"] = "first miss" });
                    attempts.Add(new JsonObject { ["ordinal"] = 2, ["rawOutcome"] = "testcase", ["message"] = null });
                }
                tests.Add(new JsonObject {
                    ["identity"] = new JsonObject { ["home"] = odd ? "browser" : "unit", ["container"] = "selected",
                        ["className"] = "Checks.Orders.Save", ["member"] = "Case" + i, ["file"] = "checks.txt" },
                    ["metadata"] = new JsonObject { ["rule"] = i < 41 ? "Orders/Save/Persists" : "Orders/Rule" + i + "/Persists",
                        ["level"] = odd ? "browser" : "unit", ["scope"] = CatalogueViewerText("save"),
                        ["source"] = CatalogueViewerText(i == 4 ? null : "orders@1"), ["skeleton"] = i == 5,
                        ["costReason"] = odd ? "real browser boundary" : null },
                    ["standing"] = i == 2 ? "Unmapped" : "Established", ["filters"] = (i < 41 ? 8 : 0)
                        | (i == 0 || i == 6 ? 4 : 0)
                        | (i == 4 ? 2 : 0) | (i == 5 ? 1 : 0),
                    ["result"] = new JsonObject { ["run"] = "declared fixture", ["observedAt"] = null, ["rawOutcome"] = raw,
                        ["outcome"] = i == 0 ? "Fail" : i == 2 ? "None" : i == 3 ? "Flaky" : i == 6 ? "Broken" : "Pass",
                        ["message"] = i == 0 ? "expected <script> & observed draft" : null, ["attemptLabel"] = null,
                        ["nativeTerminal"] = null, ["attempts"] = attempts, ["evidence"] = null, ["reportedPageElapsedMilliseconds"] = null }
                });
            }
            return new JsonObject { ["schema"] = "mega.offline-review", ["schemaVersion"] = 2, ["view"] = "catalogue",
                ["request"] = new JsonObject { ["homesFile"] = "C:\\declared\\homes.json", ["home"] = null,
                    ["maximumTests"] = 100, ["maximumFiles"] = 100, ["maximumBytes"] = "1048576" }, ["entryExit"] = 0,
                ["answer"] = new JsonObject { ["status"] = "Established", ["reason"] = null, ["document"] = new JsonObject {
                    ["homes"] = new JsonArray(new JsonObject { ["name"] = "unit", ["inventory"] = "ResultsOnly", ["reason"] = null },
                        new JsonObject { ["name"] = "browser", ["inventory"] = "PartialDefinitions", ["reason"] = "selected closure" }),
                    ["tests"] = tests, ["findings"] = new JsonArray(), ["inputs"] = new JsonArray() } }
            };
        }

        [Fact]
        public void CatalogueReport_GroupsDimensions_WithoutApplyingThePageVerdictToNotRunCases()
        {
            RunInOwnedWork(work =>
            {
                JsonObject envelope = CatalogueViewerInput();
                JsonNode document = envelope["answer"]["document"];
                document["tests"][1]["result"]["reportedPageElapsedMilliseconds"] = 2653;
                document["tests"][2]["metadata"]["rule"] = "Orders/Review/Audit";
                document["tests"][5]["metadata"]["rule"] = "Orders/Review/Audit";
                JsonNode conflict = document["tests"][4];
                conflict["standing"] = "Contradictory";
                conflict["result"]["outcome"] = "None";
                document["tests"].AsArray().Add(conflict.DeepClone());
                document["authoring"] = new JsonObject
                {
                    ["dimensionPages"] = new JsonArray(
                        DimensionViewerPage("browser", "Case1", DimensionViewerRow(12, "Selected", "Chosen"),
                            DimensionViewerRow(13, "NotRun", "Omitted"), DimensionViewerRow(14, "Selected", "Chosen")),
                        DimensionViewerPage("unit", "Case0", DimensionViewerRow(2, "Selected", "Chosen"),
                            DimensionViewerRow(3, "NotRun", "Chosen")),
                        DimensionViewerPage("unit", "Case2", DimensionViewerRow(4, null, "<unknown>"),
                            DimensionViewerRow(5, "Selected", "Acknowledge")),
                        DimensionViewerPage("unit", "Case4", DimensionViewerRow(8, null, "Conflict")),
                        DimensionViewerPage("unit", "Unbound", DimensionViewerRow(9, null, "Unbound"))),
                    ["scenarios"] = new JsonArray(new JsonObject
                    {
                        ["home"] = "browser", ["page"] = "ScenarioLibrary", ["file"] = "ScenarioLibrary.wiki",
                        ["name"] = "example <alias>", ["depth"] = 1, ["line"] = 3,
                        ["inputs"] = new JsonArray("input"), ["outputs"] = new JsonArray(),
                        ["bodySha256"] = new string('b', 64)
                    }),
                };
                string input = Path.Combine(work, "catalogue-input.json");
                string output = Path.Combine(work, "output");
                WriteJson(input, envelope);
                using (RunTool(work, "-Mode Report " + Arg("InputFile", input) + " "
                    + Arg("OutputDirectory", output) + " " + JsonAssetArgs(work), true)) { }
                string root = Path.Combine(output, "catalogue");
                string view = File.ReadAllText(Assert.Single(Directory.GetFiles(root, "dimension-*-1.html")));
                string selected = Regex.Match(view, "<tr><th scope=\"row\">Chosen.*?</tr>").Value;
                string excluded = Regex.Match(view, "<tr><th scope=\"row\">Omitted.*?</tr>").Value;
                string unknownSelection = Regex.Match(view, "<tr><th scope=\"row\">&lt;unknown&gt;.*?</tr>").Value;
                Assert.Contains("Page result", view);
                Assert.Contains("Selected", selected);
                Assert.Contains("Pass", selected);
                Assert.Contains("Not Run", excluded);
                Assert.DoesNotContain("Pass", excluded);
                Assert.Contains("Selection not established", unknownSelection);
                Assert.Contains("example &lt;alias&gt;", File.ReadAllText(Path.Combine(root, "scenarios-1.html")));
                Assert.Contains("Reported page time: 2653 ms", File.ReadAllText(Path.Combine(root, "test-00001.html")));

                string coverage = File.ReadAllText(Assert.Single(Directory.GetFiles(root, "coverage-*-1.html")));
                string combined = Regex.Match(coverage, "<tr><th scope=\"row\">Orders/Save/Persists</th><td>Chosen.*?</tr>").Value;
                Assert.Contains(">4</a></td><td>3</td>", combined);
                Assert.Contains("1 Pass", combined);
                Assert.Contains("1 Fail", combined);
                Assert.DoesNotContain("2 Pass", combined);
                string skipped = Regex.Match(coverage, "<tr><th scope=\"row\">Orders/Save/Persists</th><td>Omitted.*?</tr>").Value;
                Assert.Contains(">1</a></td><td>0</td><td>No eligible page", skipped);
                string undeclared = Regex.Match(coverage, "<tr><th scope=\"row\">Orders/Review/Audit</th><td>&lt;unknown&gt;.*?</tr>").Value;
                Assert.Contains(">1</a></td><td>Selection not established</td><td>1 Unmapped", undeclared);
                string unknown = Regex.Match(coverage, "<tr><th scope=\"row\">Orders/Review/Audit</th><td>Acknowledge.*?</tr>").Value;
                Assert.Contains(">1</a></td><td>1</td><td>1 Unmapped", unknown);
                string ambiguous = Regex.Match(coverage, "<tr><th scope=\"row\">Orders/Save/Persists</th><td>Conflict.*?</tr>").Value;
                Assert.Contains("<td>1 Conflicting catalogue entries</td>", ambiguous);
                string unbound = Regex.Match(coverage, "<tr><th scope=\"row\">\\[unresolved rule\\]</th><td>Unbound.*?</tr>").Value;
                Assert.Contains("<td>1 Unbound page</td>", unbound);
                Match drillDown = Regex.Match(combined, "href=\"([^\"]+\\.html)#(case-[0-9]+)\"");
                Assert.True(drillDown.Success);
                Assert.Contains("id=\"" + drillDown.Groups[2].Value + "\"",
                    File.ReadAllText(Path.Combine(root, drillDown.Groups[1].Value)));
                Assert.Contains("href=\"skeleton-1.html\">Unassigned skeletons", coverage);
                string skeletons = File.ReadAllText(Path.Combine(root, "skeleton-1.html"));
                Assert.Contains("Orders/Review/Audit", skeletons);
                Assert.Contains("1 test", skeletons);
            });
        }

        private static JsonObject DimensionViewerPage(string home, string page, params JsonNode[] rows)
        {
            return new JsonObject { ["home"] = home, ["page"] = page, ["file"] = "checks.wiki",
                ["sourceSha256"] = new string('a', 64), ["reason"] = null, ["rows"] = new JsonArray(rows) };
        }

        private static JsonObject DimensionViewerRow(int line, string selection, string value)
        {
            return new JsonObject
            {
                ["line"] = line, ["selection"] = selection,
                ["dimensions"] = new JsonArray(new JsonObject { ["name"] = "report", ["value"] = value })
            };
        }

        private static JsonObject CatalogueViewerText(string text)
        { return new JsonObject { ["value"] = text, ["origin"] = text == null ? "None" : "Test",
            ["standing"] = text == null ? "Missing" : "Present", ["file"] = "checks.txt",
            ["firstLine"] = text == null ? 0 : 1, ["lastLine"] = text == null ? 0 : 2 }; }
    }
}
