//◆ Scope: Checks original-root consistency across qualified public reads and preserves copied-root refusals.
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed partial class JenkinsEvidenceToolProductTest
    {
        //◆ Scope:
        //◆   Covers:     Identical execution/activation text cannot join qualified reads of different original roots.
        //◆               A failed discovery can name its physical lookup root without invalidating resolved content.
        //◆   Excludes:   Physical source authentication, simultaneous snapshots and root identity reuse at one path.
        [Fact]
        public void PublicExports_JoinOnlyQualifiedReadsFromOneOriginalRoot_AndKeepCopiedRootRefusals()
        {
            RunInOwnedWork(work =>
            {
                const string test = "root-join";
                JsonObject overview = FootageOverview("exec-root", "act-root", test, "Unknown", null);
                JsonObject rows = CommandRowsEnvelope("exec-root", "act-root");
                string ManifestFor(string tag, bool refused = false)
                {
                    JsonObject overviewRead = WriteExportAndRead(work, tag + "-overview.json", overview);
                    JsonObject rowsRead = WriteExportAndRead(work, tag + "-rows.json", rows);
                    if (refused) rowsRead["completion"]["exitCode"] = 2;
                    JsonObject other = CommandRowsEnvelope("exec-other", "act-other");
                    other["request"]["binding"]["root"]["identity"] = "independent-root";
                    JsonObject otherRead = WriteExportAndRead(work, tag + "-other.json", other);
                    string manifest = Path.Combine(work, tag + ".json");
                    WriteJson(manifest, Manifest(FullContext("run-root", "1", "root-check"),
                        Occurrence("root", test, "root-profile", "Unknown", "1", "exec-root", "act-root",
                            new JsonArray(overviewRead, rowsRead)),
                        Occurrence("other", "independent", "root-profile", "Unknown", "1", "exec-other",
                            "act-other", new JsonArray(otherRead))));
                    return manifest;
                }
                string positive = Path.Combine(work, "same-root");
                Directory.CreateDirectory(positive);
                RunReportExpectSuccess(ManifestFor("same-root"), positive, work);

                string factsPath = Path.Combine(positive, "run", "run-root", "facts.json");
                JsonObject facts = JsonNode.Parse(File.ReadAllText(factsPath)).AsObject();
                facts["occurrences"][0]["reads"][1]["envelope"]["request"]["binding"]["root"]["identity"] = "other-root";
                string archived = Path.Combine(work, "mixed-archive.json");
                WriteJson(archived, facts);
                ToolRun query = RunToolRaw(work, "-Mode Query " + Arg("FactsFile", archived) + " " + JsonAssetArgs(work));
                Assert.True(query.Launch.NormalCompletion, query.Describe());
                Assert.Equal(2, query.ExitCode);
                Assert.Contains("execution-root-mismatch", query.Stderr);

                foreach (JsonObject envelope in new[] { overview, rows })
                {
                    envelope["request"]["binding"]["root"]["identity"] = "other-root";
                    string tag = envelope == overview ? "overview-mixed" : "rows-mixed";
                    string output = Directory.CreateDirectory(Path.Combine(work, tag)).FullName;
                    AssertReportRefused(ManifestFor(tag), output, work, "execution-root-mismatch");
                    envelope["request"]["binding"]["root"]["identity"] = "root-constructed";
                }
                foreach (string identity in new[] { "", null })
                {
                    if (identity == null) rows["request"]["binding"].AsObject().Remove("root");
                    else rows["request"]["binding"]["root"]["identity"] = identity;
                    string tag = identity == null ? "missing-root" : "empty-root";
                    string output = Directory.CreateDirectory(Path.Combine(work, tag)).FullName;
                    AssertReportRefused(ManifestFor(tag), output, work, "execution-root-unknown");
                }

                rows["request"]["binding"]["root"] = new JsonObject { ["identity"] = "physical-copy" };
                rows["entryExit"] = 2;
                rows["answer"] = new JsonObject { ["status"] = "Absent", ["fault"] = "Unknown",
                    ["reason"] = "the execution's original binding could not be discovered at the physical data root",
                    ["timeline"] = null, ["source"] = null, ["gaps"] = null };
                string copy = Directory.CreateDirectory(Path.Combine(work, "copy-refusal")).FullName;
                RunReportExpectSuccess(ManifestFor("copy-refusal", refused: true), copy, work);
                JsonObject copiedFacts = JsonNode.Parse(File.ReadAllText(
                    Path.Combine(copy, "run", "run-root", "facts.json"))).AsObject();
                Assert.False(copiedFacts["occurrences"][0]["reads"][1]["qualified"].GetValue<bool>());
                Assert.Equal(rows["answer"]["reason"].GetValue<string>(),
                    copiedFacts["occurrences"][0]["reads"][1]["envelope"]["answer"]["reason"].GetValue<string>());
                using (JsonDocument result = RunTool(work, "-Mode Query "
                    + Arg("FactsFile", Path.Combine(copy, "run", "run-root", "facts.json")) + " "
                    + JsonAssetArgs(work), expectSuccess: true))
                    Assert.Equal("Completed", result.RootElement.GetProperty("status").GetString());
            });
        }
    }
}
