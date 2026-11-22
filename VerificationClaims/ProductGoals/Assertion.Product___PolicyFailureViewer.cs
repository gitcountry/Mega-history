//◆ Scope: Prove policy cause presentation from public exports, optional exact-session detail and honest absence.
using System;
using System.IO;
using System.Text.Json.Nodes;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed partial class JenkinsEvidenceToolProductTest
    {
        //◆ Scope:
        //◆   Covers:     The real data-only report tool, ordered primary comparison, cause and qualified source links.
        //◆   Excludes:   Native routing, public Review derivation, browser rendering and authenticity of this fixture.
        [Fact]
        public void Report_ShowsPolicyCauseBeforeEvidence_WithOnlyExactSessionRequestDetail_AndNoDeadlineGuess()
        {
            RunInOwnedWork(work =>
            {
                foreach (string control in new[] { "detail", "absent", "foreign-session", "foreign-occurrence",
                    "replayed", "unqualified", "deadline" })
                {
                    string name = "policy " + control;
                    JsonObject overview = FootageOverview("exec-policy", "act-policy", name, "Complete", null);
                    bool policy = control != "deadline";
                    overview["answer"]["failureItems"] = new JsonObject
                    {
                        ["status"] = "Found", ["fault"] = "None", ["total"] = policy ? "1" : "0",
                        ["after"] = null,
                        ["items"] = policy ? new JsonArray(new JsonObject
                        {
                            ["command"] = null, ["lifecycleIdentity"] = "end-policy",
                            ["kind"] = "response-policy-fault",
                            ["reason"] = "A response-profile request was denied in session session-policy.",
                            ["observed"] = null
                        }) : new JsonArray()
                    };
                    JsonArray detail = control == "absent" ? new JsonArray() : new JsonArray(
                        DiagnosticRaw("response-profile.denied", "GET https://example.test/private/<unsafe>"));
                    JsonObject rows = RowsEnvelope("exec-policy", "act-policy", detail);
                    rows["answer"]["timeline"][0]["diagnostics"]["session"] = new JsonObject
                    {
                        ["sessionId"] = control == "foreign-session" ? "another-session" : "session-policy",
                        ["occurrence"] = control == "foreign-occurrence" ? 2 : 1
                    };
                    ((JsonArray)rows["answer"]["timeline"]).Add(new JsonObject
                    {
                        ["command"] = null, ["diagnostics"] = null,
                        ["lifecycle"] = new JsonObject
                        {
                            ["identity"] = "end-policy", ["kind"] = policy ? "NormalEnd" : "Deadline",
                            ["effect"] = policy ? "Failed" : "None",
                            ["session"] = new JsonObject { ["sessionId"] = "session-policy", ["occurrence"] = 1 }
                        }
                    });
                    var reads = new JsonArray(WriteExportAndRead(work, control + "-overview.json", overview),
                        WriteExportAndRead(work, control + "-rows.json", rows));
                    if (control == "replayed")
                        reads.Add(WriteExportAndRead(work, control + "-overlap.json", rows.DeepClone().AsObject()));
                    if (control == "unqualified")
                    {
                        reads[1]["completion"]["normalCompletion"] = false;
                        JsonObject lifecycleOnly = rows.DeepClone().AsObject();
                        lifecycleOnly["answer"]["timeline"][0]["diagnostics"]["diagnostics"] = new JsonArray();
                        reads.Add(WriteExportAndRead(work, control + "-qualified-lifecycle.json", lifecycleOnly));
                    }
                    JsonObject occurrence = Occurrence("occ-policy", name, "profile-policy", "Failed", "1",
                        "exec-policy", "act-policy", reads);
                    occurrence["assertion"]["failures"] = new JsonArray(new JsonObject
                    {
                        ["code"] = "authored-mismatch", ["rowSequence"] = "1",
                        ["expected"] = "primary expected", ["actual"] = "primary observed"
                    });
                    string input = Path.Combine(work, control + "-input.json");
                    string output = Path.Combine(work, control + "-output");
                    WriteJson(input, Manifest(FullContext("run-policy", "1", "job-policy"), occurrence));
                    RunReportExpectSuccess(input, output, work);
                    string page = File.ReadAllText(Path.Combine(output, "run", "run-policy", "occurrences",
                        "occ-policy", "index.html"));
                    if (!policy)
                    {
                        Assert.DoesNotContain("Response-policy fault", page);
                        Assert.DoesNotContain("Request detail not collected", page);
                        continue;
                    }
                    int cause = page.IndexOf("Response-policy fault", StringComparison.Ordinal);
                    Assert.True(cause > page.IndexOf("primary observed", StringComparison.Ordinal));
                    Assert.True(cause < page.IndexOf("<h2>Evidence</h2>", StringComparison.Ordinal));
                    Assert.Contains("A response-profile request was denied in session session-policy", page);
                    Assert.Contains("end-policy", page);
                    string summary = page.Substring(cause, page.IndexOf("<h2>Evidence</h2>", StringComparison.Ordinal) - cause);
                    if (control == "detail" || control == "replayed")
                    {
                        Assert.Contains("GET https://example.test/private/&lt;unsafe&gt;", summary);
                        Assert.DoesNotContain("Request detail not collected", summary);
                        Assert.Equal(2, summary.Split(new[] { "GET https://example.test/private/&lt;unsafe&gt;" },
                            StringSplitOptions.None).Length);
                    }
                    else
                    {
                        Assert.Contains("Request detail not collected", summary);
                        Assert.DoesNotContain("GET https://example.test/private/", summary);
                    }
                }
            });
        }
    }
}
