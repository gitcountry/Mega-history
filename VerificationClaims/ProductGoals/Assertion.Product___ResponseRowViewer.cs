//◆ Scope: Check accepted response summaries, uncertain raw fragments and safe source-linked row presentation.
using System;
using System.Globalization;
using System.IO;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed partial class JenkinsEvidenceToolProductTest
    {
        //◆ Scope:
        //◆   Covers:     One data-only shipping report, present producer stages, status dispositions and raw controls.
        //◆   Excludes:   Native request submission, authenticity of this fixture and browser layout.
        [Fact]
        public void Report_ShowsAcceptedResponseOriginAndStatus_WithoutPromotingUncertainOrConsoleFragments()
        {
            RunInOwnedWork(work =>
            {
                string[] stages = { "frozen", "mock-status-observed", "permitted-live-status-observed",
                    "configured-mock-status-observed", "configured-mock-no-status",
                    "configured-permitted-live-status-observed", "configured-permitted-live-no-status",
                    "configured-denied-no-status", "status-observed-despite-denied-configuration", "unattributed" };
                string[] labels = { "Response profile selected for this session", "The status came from the profile's fake",
                    "The status came from a permitted live request",
                    "The profile's rule for this request is a fake. A status was observed",
                    "The profile's rule for this request is a fake. No status was observed",
                    "The profile permits this request to go live. A status was observed",
                    "The profile permits this request to go live. No status was observed",
                    "The profile denies this request. No status was observed",
                    "A status was observed although the profile denies this request",
                    "Response-profile origin was not established" };
                var commands = new JsonObject[16];
                for (int i = 0; i < commands.Length; i++)
                    commands[i] = CommandPhase("exec-response", "admission-" + i,
                        (i + 1).ToString(CultureInfo.InvariantCulture), "Completed",
                        new JsonObject { ["kind"] = "Succeeded", ["observations"] = new JsonObject
                        { ["details"] = new JsonArray(), ["diagnostics"] = null } });
                for (int i = 0; i < stages.Length; i++)
                    commands[i]["result"]["observations"]["details"].AsArray().Add(
                        ResponseViewerDetail("response-profile:<profile>&/rule", stages[i]));
                commands[1]["result"]["observations"]["details"].AsArray().Insert(0,
                    ResponseViewerDetail("api-request:GET https://example.test/value", "status-differs", "Observed", "503"));
                commands[4]["result"]["observations"]["details"].AsArray().Insert(0,
                    ResponseViewerDetail("observed-request:GET https://example.test/value", "no-response", "Unavailable"));
                commands[10]["result"]["observations"]["details"].AsArray().Add(
                    ResponseViewerDetail("response-profile:future", "future-route"));
                commands[11]["result"]["observations"]["providerCode"] = "response-profile:denied-request";
                commands[12]["stage"] = "Uncertain";
                commands[12]["uncertainty"] = "CompletionUnobserved";
                commands[12]["observations"] = commands[1]["result"]["observations"].DeepClone();
                commands[12]["result"] = null;
                commands[13]["result"]["observations"]["diagnostics"] = new JsonArray(
                    DiagnosticRaw("console", "response-profile:mock-status-observed expected HTTP status 200 observed 503"));
                commands[13]["result"]["observations"]["providerCode"] = "check:no-driver";
                commands[14]["result"]["observations"]["details"].AsArray().Add(
                    ResponseViewerDetail("api-request:GET https://example.test/value", "no-status", "Unavailable"));
                commands[14]["result"]["observations"]["details"].AsArray().Add(
                    ResponseViewerDetail("observed-request:GET https://example.test/value", "not-observed", "Absent"));
                JsonObject malformed = ResponseViewerDetail("response-profile:malformed", "frozen");
                malformed["stage"] = new JsonArray("frozen");
                commands[15]["result"]["observations"]["details"].AsArray().Add(malformed);

                JsonObject rows = CommandRowsEnvelope("exec-response", "act-response", commands);
                JsonObject occurrence = Occurrence("occ-response", "Response origins", "profile-response", "Passed",
                    "1", "exec-response", "act-response", new JsonArray(WriteExportAndRead(work, "rows.json", rows)));
                string input = Path.Combine(work, "manifest.json");
                string output = Path.Combine(work, "output");
                WriteJson(input, Manifest(FullContext("run-response", "1", "job-response"), occurrence));
                RunReportExpectSuccess(input, output, work);
                string page = File.ReadAllText(Path.Combine(output, "run", "run-response", "occurrences",
                    "occ-response", "index.html"));
                MatchCollection summaries = Regex.Matches(page,
                    "<h3 id=\"row-[^\"]+\">Row [0-9]+</h3>(.*?)<details><summary>Recorded values and source</summary>",
                    RegexOptions.Singleline);
                Assert.Equal(commands.Length, summaries.Count);
                for (int i = 0; i < stages.Length; i++)
                {
                    string visible = summaries[i].Groups[1].Value.Replace("&#39;", "'");
                    Assert.Contains(labels[i], visible);
                    Assert.Contains(stages[i], visible);
                    Assert.Contains("response-profile:&lt;profile&gt;&amp;/rule", visible);
                    Assert.DoesNotContain("response-profile:<profile>", visible);
                    if (stages[i].StartsWith("configured-", StringComparison.Ordinal))
                        Assert.Contains("does not show that the request was sent or answered by that rule", visible);
                }
                string observed = summaries[1].Groups[1].Value;
                Assert.Contains("Expected status 200. Observed 503.", observed);
                Assert.Contains("status-differs", observed);
                Assert.True(observed.IndexOf("api-request:", StringComparison.Ordinal)
                    < observed.IndexOf("response-profile:", StringComparison.Ordinal));
                Assert.Contains("Expected status 200. Observed: Unavailable.", summaries[4].Groups[1].Value);
                Assert.Contains("no-response", summaries[4].Groups[1].Value);
                Assert.Contains("future-route", summaries[10].Groups[1].Value);
                foreach (string label in labels)
                    Assert.DoesNotContain(label, summaries[10].Groups[1].Value);
                Assert.Contains("response-profile:denied-request", summaries[11].Groups[1].Value);
                Assert.Equal("", summaries[12].Groups[1].Value);
                Assert.Equal("", summaries[13].Groups[1].Value);
                Assert.Contains("Expected status 200. Observed: Unavailable.", summaries[14].Groups[1].Value);
                Assert.Contains("no-status", summaries[14].Groups[1].Value);
                Assert.Contains("Expected status 200. Observed: Absent.", summaries[14].Groups[1].Value);
                Assert.Contains("not-observed", summaries[14].Groups[1].Value);
                Assert.Contains("response-profile:malformed", summaries[15].Groups[1].Value);
                Assert.DoesNotContain(labels[0], summaries[15].Groups[1].Value);
                Assert.Contains("Original public rows export", page);
                Assert.Contains("response-profile:future", File.ReadAllText(Path.Combine(output, "run",
                    "run-response", "facts.json")));
            });
        }

        private static JsonObject ResponseViewerDetail(string identity, string stage,
            string observation = null, string actual = null)
        {
            return new JsonObject { ["identity"] = identity, ["parentIdentity"] = null, ["stage"] = stage,
                ["observation"] = observation ?? "Observed", ["observed"] = null,
                ["cells"] = observation == null ? null : new JsonArray(new JsonObject
                { ["row"] = 0, ["column"] = "httpStatus", ["protectedExpected"] = "200",
                    ["observation"] = observation, ["protectedObserved"] = actual,
                    ["matcher"] = "OrdinalEquals", ["matched"] = false }) };
        }
    }
}
