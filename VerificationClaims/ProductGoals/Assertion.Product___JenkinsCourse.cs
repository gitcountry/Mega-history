// ◆ Independent offline oracles for the repository operator tool. Real three-runner/browser/Jenkins acceptance
//   remains a separate course and is not established by these controlled public-format inputs.
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class JenkinsEvidenceToolProductTest
    {
        [Fact]
        public void PublicExports_KeepExactRepeatedNamesAndUtf16Int64_WhileOnlyReservedHttpKindsBecomeQueryable()
        {
            var live = new JenkinsArtifactCase();
            string name = "Exact <script>alert(1)</script> <&> \"" + '\u96ea' + '\ud83d' + '\ude42' + "\"";
            live.Add("first", JsonValue.Create(name), "Failed"); live.Add("second", JsonValue.Create(name));
            live.Add("unpaired", new JsonObject { ["encoding"] = "utf16le-base64", ["data"] = "ANg=" });
            live.Add("composed", JsonValue.Create("caf\u00e9")); live.Add("decomposed", JsonValue.Create("cafe\u0301"));
            live.Add("fragment", JsonValue.Create("uncertain fragment"));
            JsonObject fragmentRows = live.Rows(5); JsonNode fragmentCommand = fragmentRows["answer"]["timeline"][0]["command"];
            fragmentCommand["observations"] = fragmentCommand["result"]["observations"].DeepClone(); fragmentCommand["result"] = null;
            fragmentCommand["stage"] = "Uncertain"; fragmentCommand["uncertainty"] = "CompletionUnobserved"; live.SetRows(5, fragmentRows);
            live.Occurrence(5)["assertion"]["status"] = "Unknown";
            JsonObject fragmentOverview = live.Read(Path.Combine(live.Root, "overview-5.json")).AsObject(); fragmentOverview["answer"]["overview"]["spine"]["terminal"]["outcome"] = "Interrupted"; live.SetOverview(5, fragmentOverview);
            live.Add("duplicate-slots", JsonValue.Create("same recorded fact in both slots"));
            JsonObject duplicateRows = live.Rows(6); JsonNode duplicateCommand = duplicateRows["answer"]["timeline"][0]["command"];
            duplicateCommand["observations"] = duplicateCommand["result"]["observations"].DeepClone(); live.SetRows(6, duplicateRows);
            live.Add("repeat-endpoint", JsonValue.Create("same endpoint distinct responses"));
            JsonObject repeatedRows = live.Rows(7); JsonNode repeatedCommand = repeatedRows["answer"]["timeline"][0]["command"];
            JsonArray repeatedDiagnostics = repeatedCommand["result"]["observations"]["diagnostics"].AsArray();
            string repeatedPayload = JenkinsArtifactCase.Response(500, 2, "http://127.0.0.1:12345/error").ToJsonString();
            repeatedDiagnostics[2] = JenkinsArtifactCase.Diagnostic("mega.http.response.v1", repeatedPayload);
            JsonNode repeatedEnd = JsonNode.Parse(repeatedDiagnostics[4]["message"].GetValue<string>());
            repeatedEnd["retainedBytes"] = Encoding.UTF8.GetByteCount(repeatedDiagnostics[1]["message"].GetValue<string>() + repeatedPayload) + 2 * Encoding.UTF8.GetByteCount("mega.http.response.v1");
            repeatedDiagnostics[4]["message"] = repeatedEnd.ToJsonString();
            repeatedCommand["result"]["observations"]["session"] = null;
            repeatedCommand["admission"]["meaning"] = new JsonObject { ["sessionId"] = "session-1" }; live.SetRows(7, repeatedRows);
            JsonObject overlap = live.Rows(0);
            JsonNode originalCommand = overlap["answer"]["timeline"][0]["command"];
            var reorderedCommand = new JsonObject();
            foreach (var property in originalCommand.AsObject().Reverse()) reorderedCommand[property.Key] = property.Value?.DeepClone();
            var reorderedReference = new JsonObject();
            foreach (var property in originalCommand["admission"]["reference"].AsObject().Reverse()) reorderedReference[property.Key] = property.Value?.DeepClone();
            reorderedCommand["admission"]["reference"] = reorderedReference;
            overlap["answer"]["timeline"] = new JsonArray(new JsonObject { ["kind"] = "Command", ["command"] = reorderedCommand, ["lifecycle"] = null });
            live.AddRowsPage(0, "rows-overlap.json", overlap);
            CommandRun beforeReport = live.QueryInput("-TestName", name, "-HttpStatus", "500"); Completed(beforeReport, 0, "Query");
            JsonNode rawAnswer = JsonNode.Parse(beforeReport.Output)["result"];
            Assert.Equal("VersionedPublicExportInput", rawAnswer["source"]["kind"].GetValue<string>());
            Assert.Equal(2, rawAnswer["matches"].AsArray().Count);
            Assert.Null(rawAnswer["matches"][0]["dossierUrl"]);
            Assert.False(Directory.Exists(Path.Combine(live.Root, "run")));
            Completed(live.Report("report"), 0);
            JsonNode facts = live.Read(live.Facts("report"));
            Assert.Equal(8, facts["occurrences"].AsArray().Count);
            Assert.Equal(name, facts["occurrences"][0]["testName"].GetValue<string>());
            Assert.Equal(name, facts["occurrences"][1]["testName"].GetValue<string>());
            Assert.Equal(Hash(Encoding.Unicode.GetBytes(name)), facts["occurrences"][0]["testKey"].GetValue<string>());
            Assert.Equal(Hash(new byte[] { 0, 216 }), facts["occurrences"][2]["testKey"].GetValue<string>());
            Assert.Equal("ANg=", facts["occurrences"][2]["testName"]["data"].GetValue<string>());
            string run = Path.GetDirectoryName(live.Facts("report"));
            string dossier = Path.Combine(run, facts["occurrences"][0]["dossierPath"].GetValue<string>().Replace('/', Path.DirectorySeparatorChar));
            string html = File.ReadAllText(dossier, new UTF8Encoding(false, true));
            Assert.Equal(name, WebUtility.HtmlDecode(OnlyElement(html, "title")));
            Assert.Equal(name, WebUtility.HtmlDecode(OnlyElement(html, "h1")));
            Assert.DoesNotMatch("(?i)<script(?:\\s|>)", html);
            Assert.Contains("../../occurrences/first/sources/read-002.json", html);
            string[] jsonl = File.ReadAllLines(Path.Combine(run, "occurrences.jsonl"), new UTF8Encoding(false, true));
            Assert.Equal(8, jsonl.Length);
            Assert.Equal(name, JsonNode.Parse(jsonl[0])["occurrence"]["testName"].GetValue<string>());
            JsonNode command = facts["occurrences"][0]["http"]["commands"][0]["command"];
            Assert.Equal("9223372036854775807", command["admission"]["reference"]["sequence"].GetValue<string>());
            Assert.Null(command["observations"]);
            Assert.Equal("-9223372036854775808", command["result"]["observations"]["elapsedTicks"].GetValue<string>());
            Assert.Single(facts["occurrences"][0]["http"]["commands"].AsArray());
            JsonArray commandSources = facts["occurrences"][0]["http"]["commands"][0]["sources"].AsArray();
            Assert.Equal(2, commandSources.Count);
            Assert.Equal(2, commandSources.Select(source => source["exportPath"].GetValue<string>()).Distinct().Count());
            Assert.All(commandSources, source => { Assert.Equal(64, source["exportSha256"].GetValue<string>().Length); Assert.Equal(0, source["timelineIndex"].GetValue<int>()); });
            Assert.Equal(2, facts["occurrences"][0]["http"]["responses"][0]["sources"].AsArray().Count);
            Assert.Contains("Exact recorded row</a>", html);
            Assert.DoesNotContain("recorded row link unavailable or ambiguous", html);
            JsonNode review = facts["occurrences"][0]["review"];
            Assert.Equal(1234, review["lifecycle"][0]["fact"]["participant"]["pid"].GetValue<int>());
            Assert.Equal("2026-01-02T03:04:05.0000000+03:00", review["lifecycle"][0]["fact"]["participant"]["startTime"].GetValue<string>());
            Assert.Equal("runtime-host", review["lifecycle"][0]["fact"]["participant"]["role"].GetValue<string>());
            Assert.Equal("150", review["lifecycle"][0]["fact"]["ownClosureBegan"]["sourceTick"].GetValue<string>());
            JsonNode unavailable = review["resourceSeries"][0]["answer"]["samples"][1]["cpuPercent"];
            Assert.Equal("Unavailable", unavailable["disposition"].GetValue<string>());
            Assert.Equal("987.75", unavailable["recordedValue"].GetValue<string>());
            Assert.Equal("percent-of-machine", unavailable["unit"].GetValue<string>());
            Assert.Equal("9007199254740993", review["resourceSeries"][0]["answer"]["samples"][0]["own"][0]["privateBytes"]["recordedValue"].GetValue<string>());
            Assert.Equal("controlled-gap", review["gaps"][0]["gap"]["gapId"].GetValue<string>());
            Assert.NotNull(review["aroundFailures"][0]["failureObservation"]);
            Assert.DoesNotContain(review["aroundFailures"][0]["limits"].AsArray(), limit => limit.GetValue<string>() == "failure-row-missing-or-ambiguous");
            Assert.Contains("Process, loss and own-closure observations", html);
            Assert.Contains("Resource series and observation gaps", html);
            CommandRun query = live.Query("report", "-TestName", name, "-HttpStatus", "500"); Completed(query, 0, "Query");
            JsonNode answer = JsonNode.Parse(query.Output)["result"];
            Assert.Equal(2, answer["matches"].AsArray().Count);
            foreach (JsonNode match in answer["matches"].AsArray())
            {
                Assert.Equal(name, match["testName"].GetValue<string>());
                Assert.Equal("1", match["observedMatchingCount"].GetValue<string>());
                Assert.Equal(500, match["responses"][0]["payload"]["status"].GetValue<int>());
                Assert.Equal("ObservedWindows", match["collectionStanding"].GetValue<string>());
                Assert.Equal("result.observations", match["responses"][0]["sources"][0]["observationSlot"].GetValue<string>());
            }
            CommandRun all = live.Query("report", "-TestName", name, "-Http5xx"); Completed(all, 0, "Query");
            Assert.All(JsonNode.Parse(all.Output)["result"]["matches"].AsArray(), match => Assert.Equal("2", match["observedMatchingCount"].GetValue<string>()));
            CommandRun tagged = live.Query("report", "-TestNameUtf16Base64", "ANg="); Completed(tagged, 0, "Query");
            Assert.Equal("unpaired", JsonNode.Parse(tagged.Output)["result"]["matches"][0]["occurrenceId"].GetValue<string>());
            CommandRun composed = live.Query("report", "-TestName", "caf\u00e9"); Completed(composed, 0, "Query");
            Assert.Single(JsonNode.Parse(composed.Output)["result"]["matches"].AsArray());
            Assert.Equal("composed", JsonNode.Parse(composed.Output)["result"]["matches"][0]["occurrenceId"].GetValue<string>());
            CommandRun fragment = live.Query("report", "-TestName", "uncertain fragment", "-HttpStatus", "500"); Completed(fragment, 0, "Query");
            JsonNode fragmentMatch = JsonNode.Parse(fragment.Output)["result"]["matches"][0];
            Assert.Equal("1", fragmentMatch["observedMatchingCount"].GetValue<string>());
            Assert.Equal("observations", fragmentMatch["responses"][0]["sources"][0]["observationSlot"].GetValue<string>());
            Assert.Equal("Uncertain", fragmentMatch["responses"][0]["sources"][0]["commandStage"].GetValue<string>());
            CommandRun duplicate = live.Query("report", "-TestName", "same recorded fact in both slots", "-HttpStatus", "500"); Completed(duplicate, 0, "Query");
            JsonNode duplicateMatch = JsonNode.Parse(duplicate.Output)["result"]["matches"][0];
            Assert.Equal("1", duplicateMatch["observedMatchingCount"].GetValue<string>());
            Assert.Equal(2, duplicateMatch["responses"][0]["sources"].AsArray().Count);
            Assert.Equal(new[] { "result.observations", "observations" }, duplicateMatch["responses"][0]["sources"].AsArray().Select(source => source["observationSlot"].GetValue<string>()).ToArray());
            CommandRun repeated = live.Query("report", "-TestName", "same endpoint distinct responses", "-HttpStatus", "500"); Completed(repeated, 0, "Query");
            JsonNode repeatedMatch = JsonNode.Parse(repeated.Output)["result"]["matches"][0];
            Assert.Equal("2", repeatedMatch["observedMatchingCount"].GetValue<string>());
            Assert.Equal(2, repeatedMatch["responses"].AsArray().Select(response => response["identity"].GetValue<string>()).Distinct().Count());
            Assert.All(repeatedMatch["responses"].AsArray(), response => Assert.Null(response["sources"][0]["carrierSession"]));
            Assert.True(File.Exists(Path.Combine(live.Root, "report", "mega-run.json")));
            Assert.True(File.Exists(Path.Combine(live.Root, "report", "mega-index.html")));
            Assert.All(live.Jobs, job => Assert.True(job.NormalCompletion && job.CleanupConfirmed && job.LiveMembers == 0 && !job.ForcedCleanup, job.Describe()));
        }

        [Fact]
        public void ControlledMalformedHttpAndConsoleClones_KeepRawProvenanceAndUnknownCollectionWithoutInventing500s()
        {
            var live = new JenkinsArtifactCase();
            for (int i = 0; i < 7; i++) live.Add("negative-" + i, JsonValue.Create("negative " + i));
            for (int i = 0; i < 7; i++)
            {
                JsonObject rows = live.Rows(i);
                JsonArray diagnostics = rows["answer"]["timeline"][0]["command"]["result"]["observations"]["diagnostics"].AsArray();
                JsonObject payload = JenkinsArtifactCase.Response(500, 1, "http://127.0.0.1:12345/error");
                diagnostics.Clear();
                if (i == 0) diagnostics.Add(JenkinsArtifactCase.Diagnostic("console.log", payload.ToJsonString()));
                if (i == 1) { payload["status"] = 200; diagnostics.Add(JenkinsArtifactCase.Diagnostic("mega.http.response.v1", payload.ToJsonString())); }
                if (i == 2) { payload["status"] = "500"; diagnostics.Add(JenkinsArtifactCase.Diagnostic("mega.http.response.v1", payload.ToJsonString())); }
                if (i == 3) { JsonObject item = JenkinsArtifactCase.Diagnostic("mega.http.response.v1", payload.ToJsonString()); item["omittedBytes"] = 1; diagnostics.Add(item); }
                if (i == 4) diagnostics.Add(JenkinsArtifactCase.Diagnostic("mega.http.response.v2", payload.ToJsonString()));
                if (i == 5) diagnostics.Add(JenkinsArtifactCase.Diagnostic("mega.http.response.v1", payload.ToJsonString().Replace("\"status\":500", "\"status\":500,\"status\":500")));
                if (i == 6) diagnostics.Add(JenkinsArtifactCase.Diagnostic("mega.http.response.v1\0", payload.ToJsonString()));
                live.SetRows(i, rows);
            }
            Completed(live.Report("negative"), 0);
            JsonNode facts = live.Read(live.Facts("negative"));
            for (int i = 0; i < 7; i++)
            {
                JsonNode http = facts["occurrences"][i]["http"];
                Assert.Empty(http["responses"].AsArray());
                Assert.Single(http["rawDiagnostics"].AsArray());
                Assert.Equal(i == 0 ? "NotCollected" : "Unknown", http["standing"].GetValue<string>());
                if (i == 0) Assert.Empty(http["rejections"].AsArray()); else Assert.Single(http["rejections"].AsArray());
                Assert.Contains("tail unknown", http["scope"].GetValue<string>());
            }
        }

        [Fact]
        public void ChangedHashDuplicatePropertyBindingAndTraversal_AreRefusedBeforeAFrontDoorCanClaimTheRun()
        {
            for (int fault = 0; fault < 6; fault++)
            {
                var live = new JenkinsArtifactCase(); live.Add("one", JsonValue.Create("integrity"));
                if (fault == 0) live.Occurrence(0)["reads"][1]["sha256"] = new string('0', 64);
                if (fault == 1) live.SetRowsText(0, live.Rows(0).ToJsonString().Replace("\"schemaVersion\":1", "\"schemaVersion\":1,\"schemaVersion\":1"));
                if (fault == 2) { JsonObject rows = live.Rows(0); rows["request"]["binding"]["activationId"] = "wrong-activation"; live.SetRows(0, rows); }
                if (fault == 3) live.Occurrence(0)["reads"][1]["path"] = "../foreign.json";
                if (fault == 4 || fault == 5)
                {
                    JsonObject changed = live.Rows(0);
                    if (fault == 4) changed["answer"]["timeline"][0]["command"]["revision"] = "3";
                    else changed["answer"]["timeline"][0]["command"]["result"]["observations"]["elapsedTicks"] = "123";
                    live.AddRowsPage(0, "rows-conflict.json", changed);
                }
                CommandRun refused = live.Report("refused"); Completed(refused, 2);
                Assert.False(File.Exists(Path.Combine(live.Root, "refused", "mega-run.json")));
                Assert.Contains("refused:", refused.Error);
                if (fault == 4 || fault == 5) Assert.Contains("conflicting-command-reference", refused.Error);
            }
        }

        [Fact]
        public void ComparisonRetainsMissingOccurrencesAsUnknown_AndDoesNotResolveByNameOrOrdinal()
        {
            var live = new JenkinsArtifactCase(); live.Add("failed", JsonValue.Create("same name"), "Failed"); live.Add("healthy", JsonValue.Create("same name"));
            Completed(live.Report("before"), 0); string prior = live.Facts("before");
            live.Input["context"]["runId"] = "selected-current"; live.Input["context"]["buildNumber"] = "2"; live.Input["context"]["buildUrl"] = "http://127.0.0.1:4179/job/controlled/2/"; live.Input["context"]["stimulusId"] = "changed-stimulus";
            live.Input["occurrences"].AsArray().RemoveAt(0);
            Completed(live.Report("after"), 0);
            CommandRun compared = live.CompareFiles(live.Facts("after"), prior); Completed(compared, 0, "Compare");
            JsonNode result = JsonNode.Parse(compared.Output)["result"];
            Assert.NotNull(result);
            Assert.Equal("mega.jenkins-evidence.compare", result["schema"].GetValue<string>());
            Assert.True(result["stimulusChanged"].GetValue<bool>());
            Assert.Single(result["groups"].AsArray());
            Assert.Equal("MissingOrUnselectedUnknown", result["groups"][0]["standing"].GetValue<string>());
            Assert.Equal(2, result["groups"][0]["priorOccurrences"].AsArray().Count);
            Assert.Single(result["groups"][0]["currentOccurrences"].AsArray());
            Assert.Equal("Failed", result["groups"][0]["priorOccurrences"][0]["assertion"]["status"].GetValue<string>());
            JsonNode resource = result["groups"][0]["currentResources"][0]["summary"];
            Assert.Equal("9007199254740993", resource["memoryInUseBytes"]["observedFiniteMaximum"].GetValue<string>());
            Assert.Equal("12.5", resource["cpuPercent"]["observedFiniteMaximum"].GetValue<string>());
            Assert.Equal("1", resource["cpuPercent"]["unobservedCount"].GetValue<string>());
            Assert.Null(resource["freeDiskBytes"]["observedFiniteMinimum"]);
            JsonNode around = result["groups"][0]["priorResources"][0]["aroundFailures"][0];
            Assert.Equal("Before", around["samples"][0]["relativeToFailure"].GetValue<string>());
            Assert.Equal("Unordered", around["samples"][1]["relativeToFailure"].GetValue<string>());
            Assert.Equal("After", around["samples"][2]["relativeToFailure"].GetValue<string>());
            Assert.Equal("0", resource["cpuPercent"]["observedFiniteMinimum"].GetValue<string>());
            Assert.Contains("do not establish causation", around["meaning"].GetValue<string>());
        }

        private static void Completed(CommandRun command, int exit, string operation = "Report")
        {
            Assert.True(command.Launch.NormalCompletion && command.Launch.RootExitEstablished && command.Launch.CleanupConfirmed && !command.Launch.ForcedCleanup && command.Launch.LiveMembers == 0, command.Describe());
            Assert.Equal(exit, command.Launch.ExitCode);
            if (exit == 0)
            {
                Assert.False(string.IsNullOrWhiteSpace(command.Output));
                JsonNode envelope = JsonNode.Parse(command.Output);
                Assert.NotNull(envelope);
                Assert.Equal("mega.jenkins-evidence.operation", envelope["schema"].GetValue<string>());
                Assert.Equal(1, envelope["schemaVersion"].GetValue<int>());
                Assert.Equal(operation, envelope["operation"].GetValue<string>());
                Assert.Equal("Completed", envelope["status"].GetValue<string>());
                Assert.NotNull(envelope["result"]);
                if (operation == "Report") Assert.True(envelope["result"]["generated"].GetValue<bool>());
                else Assert.Equal("mega.jenkins-evidence." + operation.ToLowerInvariant(), envelope["result"]["schema"].GetValue<string>());
            }
        }
        private static string Hash(byte[] bytes) { using (SHA256 hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        private static string OnlyElement(string html, string element)
        {
            MatchCollection matches = Regex.Matches(html, "<" + element + ">(.*?)</" + element + ">", RegexOptions.Singleline);
            Assert.Single(matches.Cast<Match>()); return matches[0].Groups[1].Value;
        }
    }
}
