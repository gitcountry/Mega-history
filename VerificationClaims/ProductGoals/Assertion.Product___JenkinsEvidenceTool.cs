//◆ Scope: Invokes the standalone Jenkins evidence tool through Query, Report and Compare.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    public sealed partial class JenkinsEvidenceToolProductTest
    {
        private const string CampaignId = "campaign-aa1";
        private const string ControllerId = "controller-aa1";
        private const string ProfileId = "profile-aa1";
        private const string StimulusId = "stim-aa1";
        private const string SourceCommit = "c3925f15dbd3d96caf470d0bd410b92d9c320eb3";
        private const string Provenance = "DesktopSimulationControlledAcceptanceTest";
        private static readonly string PolicySha256 = new string('a', 64);
        private static readonly string OracleSha256 = new string('b', 64);
        private static readonly string ParametersSha256 = new string('c', 64);

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Mix reserved HTTP500 with repeated plain and surrogate-bearing names and a console 500 decoy.
        //◇   Because:    Query must preserve their identities without inventing HTTP evidence from console text.
        [Fact]
        public void PublicExports_KeepExactRepeatedNamesAndUtf16Int64_WhileOnlyReservedHttpKindsBecomeQueryable()
        {
            RunInOwnedWork(work =>
            {
                JsonArray diagnostics = new JsonArray(
                    DiagnosticResponse(500, includeStatus: true),
                    DiagnosticRaw("console", "console line mentions 500 but is not a kind=mega.http diagnostic"));
                JsonObject envelopeA = RowsEnvelope("exec-a", "act-a", diagnostics);
                JsonObject readA = WriteExportAndRead(work, "rows-a.json", envelopeA);

                string loneSurrogateRaw = "Lone\uD800Surrogate";
                string loneSurrogateBase64 = Utf16LEBase64(loneSurrogateRaw);

                JsonObject occA = Occurrence("occ-a", "Repeated Name Case", "profile-shared", "Passed",
                    "9223372036854775807", "exec-a", "act-a", new JsonArray(readA));
                JsonObject occB = Occurrence("occ-b", "Repeated Name Case", "profile-shared", "Passed",
                    "2", "exec-b", "act-b", new JsonArray());
                JsonObject occC = Occurrence("occ-c", TagNode(loneSurrogateBase64), "profile-shared", "Passed",
                    "3", "exec-c", "act-c", new JsonArray());

                string manifestPath = Path.Combine(work, "manifest.json");
                WriteJson(manifestPath, Manifest(LocalContext("run-a1"), occA, occB, occC));

                using (JsonDocument document = Query(manifestPath, work))
                {
                    JsonElement[] matches = document.RootElement.GetProperty("result").GetProperty("matches")
                        .EnumerateArray().ToArray();
                    Assert.Equal(3, matches.Length);

                    JsonElement a = MatchFor(matches, "occ-a");
                    JsonElement b = MatchFor(matches, "occ-b");
                    JsonElement c = MatchFor(matches, "occ-c");
                    Assert.Equal("Repeated Name Case", a.GetProperty("testName").GetString());
                    Assert.Equal("Repeated Name Case", b.GetProperty("testName").GetString());
                    Assert.Equal("9223372036854775807", a.GetProperty("iteration").GetString());
                    Assert.Equal("2", b.GetProperty("iteration").GetString());

                    JsonElement cName = c.GetProperty("testName");
                    Assert.Equal(JsonValueKind.Object, cName.ValueKind);
                    Assert.Equal("utf16le-base64", cName.GetProperty("encoding").GetString());
                    Assert.Equal(loneSurrogateBase64, cName.GetProperty("data").GetString());

                    JsonElement[] aResponses = a.GetProperty("responses").EnumerateArray().ToArray();
                    Assert.Equal(1, aResponses.Length);
                    Assert.Equal(500, aResponses[0].GetProperty("payload").GetProperty("status").GetInt32());
                    Assert.Equal(0, b.GetProperty("responses").GetArrayLength());
                    Assert.Equal(0, c.GetProperty("responses").GetArrayLength());
                }

                using (JsonDocument document = Query(manifestPath, work, Arg("TestName", "Repeated Name Case")))
                {
                    JsonElement[] matches = document.RootElement.GetProperty("result").GetProperty("matches")
                        .EnumerateArray().ToArray();
                    Assert.Equal(2, matches.Length);
                    Assert.Contains(matches, m => m.GetProperty("occurrenceId").GetString() == "occ-a");
                    Assert.Contains(matches, m => m.GetProperty("occurrenceId").GetString() == "occ-b");
                }

                using (JsonDocument document = Query(manifestPath, work,
                    Arg("TestNameUtf16Base64", loneSurrogateBase64)))
                {
                    JsonElement[] matches = document.RootElement.GetProperty("result").GetProperty("matches")
                        .EnumerateArray().ToArray();
                    Assert.Equal(1, matches.Length);
                    Assert.Equal("occ-c", matches[0].GetProperty("occurrenceId").GetString());
                }

                using (JsonDocument document = Query(manifestPath, work, ArgRaw("HttpStatus", "500")))
                {
                    JsonElement[] matches = document.RootElement.GetProperty("result").GetProperty("matches")
                        .EnumerateArray().ToArray();
                    Assert.Equal(3, matches.Length);
                    JsonElement a = MatchFor(matches, "occ-a");
                    JsonElement b = MatchFor(matches, "occ-b");
                    Assert.Equal("1", a.GetProperty("observedMatchingCount").GetString());
                    Assert.Equal("0", b.GetProperty("observedMatchingCount").GetString());
                }
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Mix an incomplete reserved kind with an unpromoted clone kind.
        //◇   Because:    Both must retain their original text and distinct rejection reasons without inventing
        //◇               responses.
        [Fact]
        public void ControlledMalformedHttpAndConsoleClones_KeepRawProvenanceAndUnknownCollectionWithoutInventing500s()
        {
            RunInOwnedWork(work =>
            {
                JsonArray diagnostics = new JsonArray(
                    DiagnosticResponse(500, includeStatus: false),
                    DiagnosticRaw("mega.http.console.v1", "console clone states 500 but is an unsupported kind"));
                JsonObject envelopeM = RowsEnvelope("exec-m", "act-m", diagnostics);
                JsonObject readM = WriteExportAndRead(work, "rows-m.json", envelopeM);

                JsonObject occ = Occurrence("occ-m", "Malformed Case", "profile-m", "Passed", "1", "exec-m", "act-m",
                    new JsonArray(readM));
                string manifestPath = Path.Combine(work, "manifest.json");
                WriteJson(manifestPath, Manifest(LocalContext("run-m1"), occ));

                using (JsonDocument document = Query(manifestPath, work))
                {
                    JsonElement match = document.RootElement.GetProperty("result").GetProperty("matches")[0];
                    Assert.Equal(0, match.GetProperty("responses").GetArrayLength());
                    Assert.Equal("Unknown", match.GetProperty("collectionStanding").GetString());
                    JsonElement[] rejections = match.GetProperty("rejections").EnumerateArray().ToArray();
                    Assert.Equal(2, rejections.Length);
                    Assert.Contains(rejections, r => r.GetProperty("reason").GetString() == "missing-property:status");
                    JsonElement cloneRejection = rejections.Single(
                        r => r.GetProperty("reason").GetString() == "unsupported-http-kind");
                    Assert.Contains("500",
                        cloneRejection.GetProperty("diagnostic").GetProperty("message").GetString());
                }
            });
        }

        //◆ Scope:        Refusal before mega-run.json for changed export hash, duplicate manifest field, foreign
        //◆               binding, traversal path or unsupported envelope version.
        [Fact]
        public void ChangedHashDuplicatePropertyBindingAndTraversal_AreRefusedBeforeAFrontDoorCanClaimTheRun()
        {
            AssertRefusedBeforeFrontDoor(work =>
            {
                JsonObject envelope = RowsEnvelope("exec-h", "act-h", new JsonArray());
                JsonObject read = WriteExportAndRead(work, "export.json", envelope, FlipHexDigit);
                return Occurrence("occ-h", "Hash Case", "profile-h", "Passed", "1", "exec-h", "act-h",
                    new JsonArray(read));
            }, "public-export-hash-mismatch");

            AssertRefusedBeforeFrontDoorRawManifest(
                "{\"schema\":\"mega.jenkins-evidence.input\",\"schema\":\"mega.jenkins-evidence.input\","
                + "\"schemaVersion\":1,\"context\":{},\"occurrences\":[],\"course\":{}}",
                "duplicate-property:schema");

            AssertRefusedBeforeFrontDoor(work =>
            {
                JsonObject envelope = RowsEnvelope("exec-b", "act-b", new JsonArray(), "foreign-exec");
                JsonObject read = WriteExportAndRead(work, "export.json", envelope);
                return Occurrence("occ-b", "Binding Case", "profile-b", "Passed", "1", "exec-b", "act-b",
                    new JsonArray(read));
            }, "execution-binding-mismatch");

            AssertRefusedBeforeFrontDoor(work =>
                Occurrence("occ-t", "Traversal Case", "profile-t", "Passed", "1", "exec-t", "act-t",
                    new JsonArray(Read("../escape.json", new string('d', 64)))),
                "unsafe-relative-path");

            AssertRefusedBeforeFrontDoor(work =>
            {
                JsonObject envelope = RowsEnvelope("exec-v", "act-v", new JsonArray(), schemaVersion: 1);
                JsonObject read = WriteExportAndRead(work, "export.json", envelope);
                return Occurrence("occ-v", "Schema Version Case", "profile-v", "Passed", "1", "exec-v", "act-v",
                    new JsonArray(read));
            }, "unsupported-public-export");
        }

        //◆ Scope:
        //◆   Covers:     Rendering the archived jenkinsResult standing as an escaped Build/API link while leaving
        //◆               canonical facts unchanged.
        //◆   Excludes:   Learning a later final result or adding a sibling verdict file/link.
        [Fact]
        public void JenkinsFinalResult_LinksTheAuthoritativeBuildRecord_AndNeverClaimsItsOwnFinalResult()
        {
            RunInOwnedWork(work =>
            {
                const string jobName = "job&real";
                const string buildNumber = "1";
                string buildUrl = "http://127.0.0.1:1/job/" + jobName + "/" + buildNumber + "/";
                string apiUrl = buildUrl + "api/json";

                JsonObject occurrence = Occurrence("occ-jenkins", "Jenkins Standing Case", "profile-jenkins",
                    "Passed", "1", "exec-jenkins", "act-jenkins", new JsonArray());
                string manifestPath = Path.Combine(work, "manifest.json");
                WriteJson(manifestPath, Manifest(FullContext("run-jenkins1", buildNumber, jobName), occurrence));
                string outDir = Path.Combine(work, "out");
                Directory.CreateDirectory(outDir);
                RunReportExpectSuccess(manifestPath, outDir, work);

                string runRoot = Path.Combine(outDir, "run", "run-jenkins1");
                using (JsonDocument document = ReadJsonDocument(Path.Combine(runRoot, "facts.json")))
                {
                    JsonElement jenkinsResult = document.RootElement.GetProperty("jenkinsResult");
                    Assert.Equal("UnknownUntilCompletedBuildApi", jenkinsResult.GetProperty("status").GetString());
                    Assert.Equal(apiUrl, jenkinsResult.GetProperty("apiUrl").GetString());
                }

                string indexHtml = File.ReadAllText(Path.Combine(runRoot, "index.html"));
                Assert.DoesNotContain("pending its completed build API", indexHtml);
                Assert.DoesNotContain("unknown until the completed build API confirms it", indexHtml);
                Assert.Contains("Archived during the build", indexHtml);
                Assert.Contains(
                    "is the authoritative, current source for the final Jenkins result", indexHtml);
                Assert.Contains("separate from automation, evidence and process standing", indexHtml);
                Assert.Contains(
                    "<a href=\"" + System.Net.WebUtility.HtmlEncode(buildUrl) + "\">Build</a>", indexHtml);
                Assert.Contains(
                    "<a href=\"" + System.Net.WebUtility.HtmlEncode(apiUrl) + "\">API</a>", indexHtml);
                Assert.Contains("job&amp;real", indexHtml);
                Assert.DoesNotContain("job&real/", indexHtml);
                Assert.False(File.Exists(Path.Combine(runRoot, "jenkins-result.json")));
            });
        }

        //◆ Scope:
        //◆   Covers:     Rendering the byte-checked MP4 digest and length with download guidance, and refusing
        //◆               media without a known execution or activation.
        //◆   Excludes:   Independent decode or container qualification. Role, extension, Available and digest do not
        //◆               establish it.
        [Fact]
        public void Mp4Evidence_ShowsRecordedDigestAndLength_WithCspSafeGuidance_NeverClaimingDecodeQualification()
        {
            RunInOwnedWork(work =>
            {
                const string executionId = "exec-mp4";
                const string activationId = "act-mp4";
                string videoPath = Path.Combine(work, "video-evidence.mp4");
                byte[] ownedBytes = Encoding.ASCII.GetBytes("not a real decodable container, just owned test bytes");
                File.WriteAllBytes(videoPath, ownedBytes);
                string sha256 = Sha256Of(videoPath);
                string length = new FileInfo(videoPath).Length.ToString(CultureInfo.InvariantCulture);
                string requestedPath = Path.GetFullPath(videoPath);

                const string role = "VideoOutput";
                const string artifactId = "artifact-mp4";
                const string representation = "Mp4";
                const string qualificationRule = "mp4-mega-encoder-layout-v1";
                var binding = new JsonObject
                {
                    ["root"] = new JsonObject { ["identity"] = work },
                    ["executionId"] = executionId,
                    ["activationId"] = activationId
                };
                var content = new JsonObject { ["length"] = length, ["sha256"] = sha256 };

                JsonObject rowsWithIndex = new JsonObject
                {
                    ["schema"] = "mega.offline-review",
                    ["schemaVersion"] = 2,
                    ["view"] = "rows",
                    ["request"] = new JsonObject
                    {
                        ["binding"] = binding.DeepClone()
                    },
                    ["entryExit"] = 0,
                    ["answer"] = new JsonObject
                    {
                        ["status"] = "Found",
                        ["timeline"] = new JsonArray(),
                        ["gaps"] = null,
                        ["index"] = new JsonArray(new JsonObject
                        {
                            ["role"] = role,
                            ["identity"] = artifactId,
                            ["artifact"] = new JsonObject
                            {
                                ["artifactId"] = artifactId,
                                ["representation"] = representation,
                                ["qualificationRule"] = qualificationRule,
                                ["content"] = content.DeepClone()
                            }
                        })
                    }
                };
                JsonObject bytesExport = new JsonObject
                {
                    ["schema"] = "mega.offline-review",
                    ["schemaVersion"] = 2,
                    ["view"] = "evidence",
                    ["request"] = new JsonObject
                    {
                        ["artifact"] = new JsonObject
                        {
                            ["binding"] = binding,
                            ["role"] = role,
                            ["identity"] = artifactId,
                            ["representation"] = representation,
                            ["qualificationRule"] = qualificationRule,
                            ["content"] = content.DeepClone()
                        },
                        ["offset"] = "0",
                        ["maximumBytes"] = length
                    },
                    ["entryExit"] = 0,
                    ["answer"] = new JsonObject
                    {
                        ["status"] = "Read",
                        ["fault"] = "None",
                        ["reason"] = null,
                        ["content"] = content,
                        ["offset"] = "0",
                        ["byteCount"] = length,
                        ["wholeDigestMatched"] = true,
                        ["output"] = new JsonObject { ["requestedPath"] = requestedPath, ["writeStatus"] = "Written" }
                    }
                };

                JsonObject readRowsIndex = WriteExportAndRead(work, "rows-index.json", rowsWithIndex);
                JsonObject readBytes = WriteExportAndRead(work, "evidence-export.json", bytesExport);

                JsonObject occurrence = Occurrence("occ-mp4", "Mp4 Evidence Case", "profile-mp4", "Passed", "1",
                    executionId, activationId, new JsonArray(readRowsIndex, readBytes));
                occurrence["evidence"] = new JsonArray(new JsonObject
                {
                    ["role"] = role,
                    ["status"] = "Available",
                    ["readIndex"] = 1,
                    ["path"] = "video-evidence.mp4",
                    ["reason"] = null
                });

                string manifestPath = Path.Combine(work, "manifest.json");
                WriteJson(manifestPath, Manifest(FullContext("run-mp4-1", "1", "job-mp4"), occurrence));
                string outDir = Path.Combine(work, "out");
                Directory.CreateDirectory(outDir);
                RunReportExpectSuccess(manifestPath, outDir, work);

                string dossierPath = Path.Combine(outDir, "run", "run-mp4-1", "occurrences", "occ-mp4", "index.html");
                string dossierHtml = File.ReadAllText(dossierPath);
                Assert.Contains("<html lang=\"en\">", dossierHtml);
                Assert.Contains(">Failure video</a>", dossierHtml);
                Assert.Contains("<video hidden controls playsinline aria-label=\"Failure video\"></video>", dossierHtml);
                const string script = "<script defer src=\"../../mega-offline-player.js\"></script>";
                Assert.Contains(script, dossierHtml);
                Assert.Equal(dossierHtml.IndexOf("<script", StringComparison.Ordinal),
                    dossierHtml.LastIndexOf("<script", StringComparison.Ordinal));
                Assert.Equal(File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mega-offline-player.js")),
                    File.ReadAllBytes(Path.Combine(outDir, "run", "run-mp4-1", "mega-offline-player.js")));
                Assert.Contains("<summary>Technical details</summary>", dossierHtml);
                Assert.True(dossierHtml.IndexOf(">Failure video</a>", StringComparison.Ordinal)
                    < dossierHtml.IndexOf("<summary>Technical details</summary>", StringComparison.Ordinal));
                Assert.Contains("SHA256 " + sha256, dossierHtml);
                Assert.Contains(", " + length + " bytes.", dossierHtml);
                Assert.Contains(
                    "Download video; if Jenkins blocks playback, save it and open locally.", dossierHtml);
                Assert.Contains("Not a decode/container check.", dossierHtml);
                Assert.DoesNotContain("has been verified for playback", dossierHtml);

                foreach (string identity in new[] { "executionId", "activationId" })
                {
                    JsonObject unknown = occurrence.DeepClone().AsObject();
                    unknown[identity] = null;
                    JsonObject unknownRows = rowsWithIndex.DeepClone().AsObject();
                    unknownRows["request"]["binding"][identity] = null;
                    JsonObject unknownEvidence = bytesExport.DeepClone().AsObject();
                    unknownEvidence["request"]["artifact"]["binding"][identity] = null;
                    unknown["reads"] = new JsonArray(
                        WriteExportAndRead(work, identity + "-rows.json", unknownRows),
                        WriteExportAndRead(work, identity + "-evidence.json", unknownEvidence));
                    string refusedManifest = Path.Combine(work, identity + "-manifest.json");
                    WriteJson(refusedManifest, Manifest(FullContext("run-mp4-1", "1", "job-mp4"), unknown));
                    string refusedOut = Directory.CreateDirectory(Path.Combine(work, identity + "-out")).FullName;
                    AssertReportRefused(refusedManifest, refusedOut, work, "evidence-binding-unknown");
                }
            });
        }


        [Fact]
        public void Report_LeadsWithFailedTestsAndDistinguishesTheirEvidenceAndAttempts()
        {
            RunInOwnedWork(work =>
            {
                const string name = "Z change <&>";
                const string uncovered = "Requested footage incomplete (1 of 1 produced windows).";
                JsonObject rows = CommandRowsEnvelope("exec-first", "act-first",
                    CommandPhase("exec-first", "admission-first", "1", "Completed",
                        new JsonObject { ["kind"] = "Failed", ["observations"] = null }));
                JsonObject first = Occurrence("first-run", name, "profile-human", "Failed", "1",
                    "exec-first", "act-first", new JsonArray(
                        WriteExportAndRead(work, "first-rows.json", rows),
                        WriteExportAndRead(work, "first-overview.json",
                            FootageOverview("exec-first", "act-first", name, "Complete", uncovered))));
                first["assertion"]["failures"] = new JsonArray(new JsonObject
                {
                    ["code"] = "ExpectedValue",
                    ["rowSequence"] = "1",
                    ["expected"] = "Requested change",
                    ["actual"] = "Change unavailable"
                });
                first["evidence"] = new JsonArray(new JsonObject
                {
                    ["role"] = "Diagnostic <result>",
                    ["status"] = "Unavailable",
                    ["readIndex"] = null,
                    ["path"] = null,
                    ["reason"] = "The archive has no matching artifact."
                });
                JsonObject second = Occurrence("second-run", name, "profile-human", "Failed", "1",
                    "exec-second", "act-second", new JsonArray(WriteExportAndRead(work, "second-overview.json",
                        FootageOverview("exec-second", "act-second", name, "Missing", null))));
                JsonObject passed = Occurrence("healthy-run", "A healthy case", "profile-human", "Passed", "1",
                    "exec-healthy", "act-healthy", new JsonArray());
                JsonObject unknown = Occurrence("unknown-run", "M runner interrupted", "profile-human", "Unknown", "1",
                    null, null, new JsonArray());
                unknown["fitSharp"] = new JsonObject { ["exitKnown"] = false, ["exitCode"] = null };
                unknown["assertion"]["failures"] = new JsonArray(new JsonObject
                {
                    ["code"] = "EarlierAssertion",
                    ["rowSequence"] = null,
                    ["expected"] = "Matching value",
                    ["actual"] = "Observed earlier"
                });
                string manifest = Path.Combine(work, "human-manifest.json");
                WriteJson(manifest, Manifest(FullContext("run-human", "7", "job-human"), passed, first, unknown, second));
                string output = Directory.CreateDirectory(Path.Combine(work, "human-out")).FullName;
                RunReportExpectSuccess(manifest, output, work);

                string run = Path.Combine(output, "run", "run-human");
                string stylesheet = Path.Combine(run, "mega-viewer.css");
                Assert.Equal(File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mega-viewer.css")),
                    File.ReadAllBytes(stylesheet));
                string css = File.ReadAllText(stylesheet).ToLowerInvariant();
                Assert.DoesNotContain("url(", css);
                Assert.DoesNotContain("@import", css);
                Assert.DoesNotContain("@font-face", css);
                const string styleLink = "<link rel=\"stylesheet\" href=\"";
                const string themeInput = "id=\"dark-theme\" type=\"checkbox\" aria-label=\"Dark theme\"";
                foreach (string path in Directory.EnumerateFiles(output, "*.html", SearchOption.AllDirectories))
                {
                    string page = File.ReadAllText(path);
                    int linkAt = page.IndexOf(styleLink, StringComparison.Ordinal);
                    Assert.True(linkAt >= 0 && linkAt == page.LastIndexOf(styleLink, StringComparison.Ordinal), path);
                    int hrefStart = linkAt + styleLink.Length;
                    string href = page.Substring(hrefStart, page.IndexOf('"', hrefStart) - hrefStart);
                    Assert.Equal(stylesheet, Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path), href)));
                    int themeAt = page.IndexOf(themeInput, StringComparison.Ordinal);
                    Assert.True(themeAt > linkAt && themeAt < page.IndexOf("class=\"viewer-shell\"", StringComparison.Ordinal), path);
                    Assert.Contains("class=\"viewer-logo\" for=\"dark-theme\"", page);
                    Assert.Contains("<label class=\"viewer-word\" for=\"dark-theme\">MEGA</label>", page);
                    Assert.DoesNotContain("<input hidden", page);
                    Assert.DoesNotContain("<script", page);
                    Assert.DoesNotContain("<style", page);
                }
                string index = File.ReadAllText(Path.Combine(run, "index.html"));
                Assert.Contains("job-human #7", index);
                Assert.Contains("4 attempts &middot; 2 failed &middot; 1 unknown", index);
                int failedAt = index.IndexOf(">Z change &lt;&amp;&gt;</a></h2>", StringComparison.Ordinal);
                int unknownAt = index.IndexOf(">M runner interrupted</a></h2>", StringComparison.Ordinal);
                int passedAt = index.IndexOf(">A healthy case</a></h2>", StringComparison.Ordinal);
                Assert.True(failedAt >= 0 && failedAt < unknownAt && unknownAt < passedAt);
                Assert.Contains("Attempt attempt-1 &middot; Result first-run</a>", index);
                Assert.Contains("Attempt attempt-1 &middot; Result second-run</a>", index);
                string firstPage = File.ReadAllText(Path.Combine(run, "occurrences", "first-run", "index.html"));
                Assert.Contains("<dt>Expected</dt><dd>Requested change", firstPage);
                Assert.Contains("<dt>Observed</dt><dd>Change unavailable", firstPage);
                Assert.Contains("Diagnostic &lt;result&gt;: Unavailable", firstPage);
                Assert.Contains("Failure video (ContinuedFailure): " + uncovered, firstPage);
                using (JsonDocument facts = ReadJsonDocument(Path.Combine(run, "facts.json")))
                {
                    JsonElement occurrence = facts.RootElement.GetProperty("occurrences").EnumerateArray()
                        .Single(item => item.GetProperty("occurrenceId").GetString() == "first-run");
                    string rowId = "row-" + Assert.Single(occurrence.GetProperty("http").GetProperty("commands")
                        .EnumerateArray()).GetProperty("key").GetString();
                    Assert.Contains("href=\"#" + rowId + "\">Exact recorded row</a>", firstPage);
                    Assert.Contains("id=\"" + rowId + "\">Row 1</h3>", firstPage);
                }
                string secondPage = File.ReadAllText(Path.Combine(run, "occurrences", "second-run", "index.html"));
                Assert.Contains("recorded standing Missing. No requested footage coverage statement was recorded.",
                    secondPage);
                string unknownPage = File.ReadAllText(Path.Combine(run, "occurrences", "unknown-run", "index.html"));
                const string unknownOutcome = "Overall assertion outcome remains unknown.";
                Assert.Contains(unknownOutcome, unknownPage);
                Assert.Contains("<h2>Recorded failures</h2>", unknownPage);
                Assert.Contains("<dt>Observed</dt><dd>Observed earlier", unknownPage);
                string passedPage = File.ReadAllText(Path.Combine(run, "occurrences", "healthy-run", "index.html"));
                Assert.DoesNotContain(unknownOutcome, passedPage);
            });
        }

        [Fact]
        public void Report_DistinguishesNoRecordedFootageGapsFromUnestablishedCoverage()
        {
            RunInOwnedWork(work =>
            {
                JsonObject established = FootageOverview("exec-kept", "act-kept", "Known window", "Complete", null);
                established["answer"]["overview"]["completeness"]["items"][0]["present"] = "1";
                JsonObject unknown = FootageOverview("exec-unknown", "act-unknown", "Unknown window", "Complete", null);
                JsonObject missing = FootageOverview("exec-missing", "act-missing", "Missing window", "Missing", null);
                missing["answer"]["overview"]["completeness"]["items"][0]["present"] = "1";
                string manifest = Path.Combine(work, "coverage-manifest.json");
                WriteJson(manifest, Manifest(FullContext("run-coverage", "1", "job-coverage"),
                    Occurrence("kept", "Known window", "profile-human", "Failed", "1",
                        "exec-kept", "act-kept", new JsonArray(WriteExportAndRead(work, "kept.json", established))),
                    Occurrence("unknown", "Unknown window", "profile-human", "Failed", "1",
                        "exec-unknown", "act-unknown", new JsonArray(WriteExportAndRead(work, "unknown.json", unknown))),
                    Occurrence("missing", "Missing window", "profile-human", "Failed", "1",
                        "exec-missing", "act-missing", new JsonArray(WriteExportAndRead(work, "missing.json", missing)))));
                string output = Directory.CreateDirectory(Path.Combine(work, "coverage-out")).FullName;
                RunReportExpectSuccess(manifest, output, work);

                string occurrences = Path.Combine(output, "run", "run-coverage", "occurrences");
                Assert.Contains("Requested footage: no uncovered intervals recorded.",
                    File.ReadAllText(Path.Combine(occurrences, "kept", "index.html")));
                Assert.Contains("No requested footage coverage statement was recorded.",
                    File.ReadAllText(Path.Combine(occurrences, "unknown", "index.html")));
                Assert.Contains("recorded standing Missing. No requested footage coverage statement was recorded.",
                    File.ReadAllText(Path.Combine(occurrences, "missing", "index.html")));
            });
        }

        private static JsonObject FootageOverview(string executionId, string activationId, string testName,
            string standing, string reason)
        {
            JsonObject envelope = CommandRowsEnvelope(executionId, activationId);
            envelope["view"] = "overview";
            envelope["answer"] = new JsonObject
            {
                ["final"] = true,
                ["overview"] = new JsonObject
                {
                    ["activation"] = new JsonObject
                    {
                        ["binding"] = new JsonObject { ["executionId"] = executionId, ["activationId"] = activationId },
                        ["externalReferences"] = new JsonObject
                        {
                            ["run"] = "ext-run-1", ["test"] = testName, ["attempt"] = "ext-attempt-1"
                        }
                    },
                    ["completeness"] = new JsonObject
                    {
                        ["completeness"] = standing == "Complete" ? "Complete" : "Degraded",
                        ["items"] = new JsonArray(new JsonObject
                        {
                            ["source"] = "FailureVideo", ["triggerClass"] = "ContinuedFailure",
                            ["standing"] = standing, ["reason"] = reason
                        })
                    }
                }
            };
            return envelope;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     ReviewRetrieval.Series.
        //◇   Fact:       The literals match its two paged, non-stalled reason texts.
        private const string CapacityPageReason =
            "the page byte bound ended the fold early, and the continuation names the next unscanned address";
        private const string IoFailurePageReason =
            "a source reader close was not observed; its native custody is retained until retirement";

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a Partial/Capacity page with a nonempty cursor followed by Found/None with no cursor.
        //◇   Because:    Clean capacity alone cannot establish a complete prefix. Only the latter closes this page
        //◇               chain.
        [Fact]
        public void SeriesLaw_MidPageCapacityWithNonemptyAfterThenFoundNoneTerminal_QualifiesTheWholeChain()
        {
            RunInOwnedWork(work =>
            {
                const string executionId = "exec-series-pos";
                const string activationId = "act-series-pos";
                const string cursor = "series-cursor-page1";

                JsonObject page1 = SeriesPageEnvelope(executionId, activationId, "A", null, "Partial", "Capacity",
                    CapacityPageReason, cursor, new JsonArray());
                JsonObject page2 = SeriesPageEnvelope(executionId, activationId, "A", cursor, "Found", "None", null,
                    null, new JsonArray(RealShapedResourceSample("tick-1")));

                JsonObject occurrence = Occurrence("occ-series-pos", "Series Capacity Then Found Case",
                    "profile-series-pos", "Passed", "1", executionId, activationId,
                    new JsonArray(WriteExportAndRead(work, "series-page1.json", page1),
                        WriteExportAndRead(work, "series-page2.json", page2)));

                string manifestPath = Path.Combine(work, "manifest.json");
                WriteJson(manifestPath, Manifest(FullContext("run-series-pos", "1", "job-series-pos"), occurrence));
                string outDir = Path.Combine(work, "out");
                Directory.CreateDirectory(outDir);
                RunReportExpectSuccess(manifestPath, outDir, work);

                using (JsonDocument document =
                    ReadJsonDocument(Path.Combine(outDir, "run", "run-series-pos", "facts.json")))
                {
                    JsonElement review = document.RootElement.GetProperty("occurrences")[0].GetProperty("review");
                    Assert.Equal("WholePinnedReturnedSeries", review.GetProperty("seriesStanding").GetString());
                }
            });
        }

        //◆ Scope:        Reject late I/O damage, Capacity claiming terminal, repeated cursor, changed source pin and a
        //◆               terminal Found with a non-None fault.
        [Fact]
        public void SeriesLaw_RejectsDamagedCapacityWithoutAfterRepeatedCursorAndSourceChange()
        {
            RunInOwnedWork(work =>
            {
                AssertSeriesNotWhole(work, "damaged-io", "exec-series-io", "act-series-io", new[]
                {
                    SeriesPageEnvelope("exec-series-io", "act-series-io", "A", null, "Partial", "Capacity",
                        CapacityPageReason, "cursor-io-1", new JsonArray()),
                    SeriesPageEnvelope("exec-series-io", "act-series-io", "A", "cursor-io-1", "Partial", "IoFailure",
                        IoFailurePageReason, null, new JsonArray())
                });

                AssertSeriesNotWhole(work, "capacity-null-after", "exec-series-cn", "act-series-cn", new[]
                {
                    SeriesPageEnvelope("exec-series-cn", "act-series-cn", "A", null, "Found", "None", null,
                        "cursor-cn-1", new JsonArray(RealShapedResourceSample("tick-cn-1"))),
                    SeriesPageEnvelope("exec-series-cn", "act-series-cn", "A", "cursor-cn-1", "Partial", "Capacity",
                        CapacityPageReason, null, new JsonArray())
                });

                AssertSeriesNotWhole(work, "repeated-cursor", "exec-series-rc", "act-series-rc", new[]
                {
                    SeriesPageEnvelope("exec-series-rc", "act-series-rc", "A", null, "Partial", "Capacity",
                        CapacityPageReason, "cursor-rc-A", new JsonArray()),
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Make each adjacent request/After pair match while reusing the cursor.
                    //◇   Because:    Only remembering seen cursor values rejects this apparent progress.
                    SeriesPageEnvelope("exec-series-rc", "act-series-rc", "A", "cursor-rc-A", "Partial", "Capacity",
                        CapacityPageReason, "cursor-rc-A", new JsonArray()),
                    SeriesPageEnvelope("exec-series-rc", "act-series-rc", "A", "cursor-rc-A", "Found", "None", null,
                        null, new JsonArray(RealShapedResourceSample("tick-rc-1")))
                });

                AssertSeriesNotWhole(work, "source-change", "exec-series-sc", "act-series-sc", new[]
                {
                    SeriesPageEnvelope("exec-series-sc", "act-series-sc", "A", null, "Partial", "Capacity",
                        CapacityPageReason, "cursor-sc-1", new JsonArray()),
                    SeriesPageEnvelope("exec-series-sc", "act-series-sc", "B", "cursor-sc-1", "Found", "None", null,
                        null, new JsonArray(RealShapedResourceSample("tick-sc-1")))
                });

                AssertSeriesNotWhole(work, "found-corrupt", "exec-series-fc", "act-series-fc", new[]
                {
                    SeriesPageEnvelope("exec-series-fc", "act-series-fc", "A", null, "Partial", "Capacity",
                        CapacityPageReason, "cursor-fc-1", new JsonArray()),
                    SeriesPageEnvelope("exec-series-fc", "act-series-fc", "A", "cursor-fc-1", "Found", "Corrupt",
                        "the retained record disagreed with its own recorded identity on this page",
                        null, new JsonArray(RealShapedResourceSample("tick-fc-1")))
                });
            });
        }

        private static void AssertSeriesNotWhole(string work, string tag, string executionId, string activationId,
            JsonObject[] pages)
        {
            JsonArray reads = new JsonArray();
            for (int i = 0; i < pages.Length; i++)
                reads.Add(WriteExportAndRead(work, "series-" + tag + "-" + i + ".json", pages[i]));
            JsonObject occurrence = Occurrence("occ-series-" + tag, "Series " + tag + " Case", "profile-series-" + tag,
                "Passed", "1", executionId, activationId, reads);
            string manifestPath = Path.Combine(work, "manifest-" + tag + ".json");
            WriteJson(manifestPath, Manifest(FullContext("run-series-" + tag, "1", "job-series-" + tag), occurrence));
            string outDir = Path.Combine(work, "out-" + tag);
            Directory.CreateDirectory(outDir);
            RunReportExpectSuccess(manifestPath, outDir, work);
            using (JsonDocument document =
                ReadJsonDocument(Path.Combine(outDir, "run", "run-series-" + tag, "facts.json")))
            {
                JsonElement review = document.RootElement.GetProperty("occurrences")[0].GetProperty("review");
                string seriesStanding = review.GetProperty("seriesStanding").GetString();
                Assert.Equal("ReturnedPagesOnlyOrUnavailable", seriesStanding);
            }
        }

        private static JsonObject SeriesPageEnvelope(string executionId, string activationId, string pinTag,
            string requestAfter, string status, string fault, string reason, string answerAfter, JsonArray samples)
        {
            return new JsonObject
            {
                ["schema"] = "mega.offline-review",
                ["schemaVersion"] = 2,
                ["view"] = "series",
                ["request"] = new JsonObject
                {
                    ["binding"] = new JsonObject { ["root"] = new JsonObject { ["identity"] = "root-constructed" },
                        ["executionId"] = executionId, ["activationId"] = activationId },
                    ["source"] = SeriesSourcePin(pinTag, executionId, activationId),
                    ["maximumItems"] = 500,
                    ["maximumBytes"] = "1048576",
                    ["after"] = requestAfter
                },
                ["entryExit"] = 0,
                ["answer"] = new JsonObject
                {
                    ["status"] = status,
                    ["fault"] = fault,
                    ["reason"] = reason,
                    ["source"] = SeriesSourcePin(pinTag, executionId, activationId),
                    ["samples"] = samples,
                    ["gaps"] = new JsonArray(),
                    ["after"] = answerAfter
                }
            };
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     ReviewOutput ReviewSource and RecordPrefix.
        //◇   Fact:       End and lastSequence are Int64 text. operationalCommands may be null. The pinTag changes only
        //◇               in the source-pin negative.
        private static JsonObject SeriesSourcePin(string pinTag, string executionId, string activationId)
        {
            JsonObject RecordPrefix(string stream, string end, string lastSequence) => new JsonObject
            {
                ["binding"] = new JsonObject
                {
                    ["root"] = new JsonObject { ["identity"] = "root-" + pinTag },
                    ["executionId"] = executionId,
                    ["activationId"] = activationId
                },
                ["stream"] = stream,
                ["sourceId"] = "source-" + pinTag,
                ["end"] = end,
                ["lastSequence"] = lastSequence,
                ["chainDigest"] = new string(pinTag[0], 64)
            };
            return new JsonObject
            {
                ["commands"] = RecordPrefix("Commands", "9748", "9"),
                ["evidence"] = RecordPrefix("Evidence", "9881", "21"),
                ["final"] = true,
                ["operationalCommands"] = null
            };
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     ReviewOutput ResourceSample.
        //◇   Fact:       Each measured field carries disposition and unit. The own field may be null and the
        //◇               observation is a complete ObservationTime.
        private static JsonObject RealShapedResourceSample(string tickId)
        {
            JsonObject Measured(string unit, string recordedValue) => new JsonObject
            {
                ["disposition"] = "Observed", ["unit"] = unit, ["recordedValue"] = recordedValue
            };
            return new JsonObject
            {
                ["tickId"] = tickId,
                ["cpuPercent"] = Measured("percent-of-machine", "23.5"),
                ["cpuBusyTime"] = Measured("tick100ns", "1200000"),
                ["cpuCapacityTime"] = Measured("tick100ns", "10000000"),
                ["memoryInUseBytes"] = Measured("byte", "4294967296"),
                ["memoryAvailableBytes"] = Measured("byte", "8589934592"),
                ["freeDiskBytes"] = Measured("byte", "107374182400"),
                ["own"] = null,
                ["observed"] = new JsonObject
                {
                    ["clockDomain"] = "Monotonic",
                    ["sourceKnown"] = true,
                    ["sourceTick"] = "1000000",
                    ["receiptTick"] = "1000050",
                    ["utcDisposition"] = "Observed",
                    ["utcBefore"] = "2026-11-06T16:00:00.0000000+00:00",
                    ["utcAfter"] = "2026-11-06T16:00:00.0100000+00:00",
                    ["shape"] = "Point",
                    ["precisionTicks"] = "10000"
                }
            };
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use repeated names with different profiles and a same-profile pair at different positions.
        //◇   Because:    Only comparisonKey should pair them. Missing/unselected occurrences stay Unknown, and altered
        //◇               archived overview fields refuse.
        [Fact]
        public void ComparisonRetainsMissingOccurrencesAsUnknown_AndRejectsTamperedArchivedOverviews()
        {
            RunInOwnedWork(work =>
            {
                string priorOut = Path.Combine(work, "prior-out");
                string currentOut = Path.Combine(work, "current-out");
                Directory.CreateDirectory(priorOut);
                Directory.CreateDirectory(currentOut);

                JsonObject priorManifest = Manifest(FullContext("run-prior1", "1", "job-prior"),
                    Occurrence("p-beta", "Beta", "profile-vX", "Passed", "1", "exec-pb", "act-pb", new JsonArray()),
                    Occurrence("p-alpha", "Alpha", "profile-v1", "Passed", "1", "exec-pa", "act-pa", new JsonArray()));
                JsonObject overview = CommandRowsEnvelope("exec-ca2", "act-ca2");
                overview["view"] = "overview";
                overview["answer"] = new JsonObject
                {
                    ["final"] = false,
                    ["overview"] = new JsonObject
                    {
                        ["activation"] = new JsonObject
                        {
                            ["binding"] = new JsonObject { ["executionId"] = "exec-ca2", ["activationId"] = "act-ca2" },
                            ["externalReferences"] = new JsonObject
                            {
                                ["run"] = null, ["test"] = "Alpha", ["attempt"] = null
                            }
                        },
                        ["completeness"] = new JsonObject { ["completeness"] = "Unknown", ["items"] = new JsonArray() }
                    }
                };
                JsonObject overviewRead = WriteExportAndRead(work, "overview-ca2.json", overview);
                JsonObject withoutExternalRunOrAttempt = Occurrence("c-alpha-v2", "Alpha", "profile-v2",
                    "Passed", "1", "exec-ca2", "act-ca2", new JsonArray(overviewRead));
                withoutExternalRunOrAttempt["externalRun"] = null;
                withoutExternalRunOrAttempt["externalAttempt"] = null;
                JsonObject currentManifest = Manifest(FullContext("run-current1", "2", "job-current"),
                    Occurrence("c-alpha-v1", "Alpha", "profile-v1", "Passed", "1", "exec-ca1", "act-ca1",
                        new JsonArray()), withoutExternalRunOrAttempt);

                string priorManifestPath = Path.Combine(work, "prior-manifest.json");
                string currentManifestPath = Path.Combine(work, "current-manifest.json");
                WriteJson(priorManifestPath, priorManifest);
                WriteJson(currentManifestPath, currentManifest);

                RunReportExpectSuccess(priorManifestPath, priorOut, work);
                RunReportExpectSuccess(currentManifestPath, currentOut, work);

                string priorFacts = Path.Combine(priorOut, "run", "run-prior1", "facts.json");
                string currentFacts = Path.Combine(currentOut, "run", "run-current1", "facts.json");
                Assert.True(File.Exists(priorFacts), "prior facts.json missing at " + priorFacts);
                Assert.True(File.Exists(currentFacts), "current facts.json missing at " + currentFacts);

                string compareArgs = "-Mode Compare " + Arg("FactsFile", currentFacts) + " "
                    + Arg("BaselineFactsFile", priorFacts) + " " + JsonAssetArgs(work);
                using (JsonDocument document = RunTool(work, compareArgs, expectSuccess: true))
                {
                    JsonElement[] groups = document.RootElement.GetProperty("result").GetProperty("groups")
                        .EnumerateArray().ToArray();
                    Assert.Equal(3, groups.Length);

                    JsonElement betaGroup = GroupContainingPrior(groups, "p-beta");
                    Assert.Equal(0, betaGroup.GetProperty("currentOccurrences").GetArrayLength());
                    Assert.Equal("MissingOrUnselectedUnknown", betaGroup.GetProperty("standing").GetString());

                    JsonElement alphaV2Group = GroupContainingCurrent(groups, "c-alpha-v2");
                    Assert.Equal(0, alphaV2Group.GetProperty("priorOccurrences").GetArrayLength());
                    Assert.Equal("MissingOrUnselectedUnknown", alphaV2Group.GetProperty("standing").GetString());

                    JsonElement alphaV1Group = GroupContainingPrior(groups, "p-alpha");
                    Assert.Equal(1, alphaV1Group.GetProperty("currentOccurrences").GetArrayLength());
                    Assert.Equal("c-alpha-v1",
                        alphaV1Group.GetProperty("currentOccurrences")[0].GetProperty("occurrenceId").GetString());
                    Assert.Equal("ComparableGroup", alphaV1Group.GetProperty("standing").GetString());

                    Assert.NotEqual(alphaV1Group.GetProperty("comparisonKey").GetString(),
                        alphaV2Group.GetProperty("comparisonKey").GetString());
                }

                JsonNode tampered = JsonNode.Parse(File.ReadAllText(currentFacts));
                JsonObject withoutReferences = tampered["occurrences"][1].AsObject();
                Assert.True(withoutReferences.ContainsKey("externalRun"));
                Assert.Null(withoutReferences["externalRun"]);
                Assert.True(withoutReferences.ContainsKey("externalAttempt"));
                Assert.Null(withoutReferences["externalAttempt"]);
                Assert.Null(tampered["occurrences"][0]["overview"]);
                tampered["occurrences"][0]["overview"] = new JsonObject { ["final"] = true };
                string tamperedPath = Path.Combine(work, "tampered-facts.json");
                WriteJson(tamperedPath, tampered);
                ToolRun refused = RunToolRaw(work, "-Mode Compare " + Arg("FactsFile", tamperedPath) + " "
                    + Arg("BaselineFactsFile", priorFacts) + " " + JsonAssetArgs(work));
                Assert.True(refused.Launch.NormalCompletion, refused.Describe());
                Assert.True(refused.ExitCode == 2, refused.Describe());
                Assert.Contains("archived-overview-projection-mismatch", refused.Stderr);

                tampered = JsonNode.Parse(File.ReadAllText(currentFacts));
                Assert.False(tampered["occurrences"][1]["overview"]["final"].GetValue<bool>());
                tampered["occurrences"][1]["overview"]["final"] = true;
                WriteJson(tamperedPath, tampered);
                refused = RunToolRaw(work, "-Mode Compare " + Arg("FactsFile", tamperedPath) + " "
                    + Arg("BaselineFactsFile", priorFacts) + " " + JsonAssetArgs(work));
                Assert.True(refused.Launch.NormalCompletion, refused.Describe());
                Assert.True(refused.ExitCode == 2, refused.Describe());
                Assert.Contains("archived-overview-projection-mismatch", refused.Stderr);

                tampered = JsonNode.Parse(File.ReadAllText(currentFacts));
                tampered["occurrences"][1]["externalAttempt"] = "";
                WriteJson(tamperedPath, tampered);
                refused = RunToolRaw(work, "-Mode Compare " + Arg("FactsFile", tamperedPath) + " "
                    + Arg("BaselineFactsFile", priorFacts) + " " + JsonAssetArgs(work));
                Assert.True(refused.Launch.NormalCompletion && refused.ExitCode == 2, refused.Describe());
                Assert.Contains("external-reference-mismatch", refused.Stderr);
            });
        }

        //◆ Scope:
        //◆   Covers:     Real shipping Record/Review admitted, issued, Uncertain and Completed phases with the same
        //◆               command reference. The observed Result represents the row while the earlier Uncertain stays
        //◆               raw. Different same-phase duplicates refuse after a later phase too.
        //◆   Excludes:   Native CLI generation of the healthy admission-only duplicate. That control is source-derived
        //◆               synthetic.
        [Fact]
        public void RealPhaseSequence_MergesIntoOneQueryableCommand_WhileSamePhaseConflictRefusesAndNoResultStaysHealthy()
        {
            RunInOwnedWork(work =>
            {
                string realRowsPath = Path.Combine(work, "real-rows.json");
                string realExecutionId = null;
                string realActivationId = null;
                ShippingRuntimeCommand.WithRoots("data", command =>
                {
                    RecordedExecutionSeed seed = new RecordedExecutionSeed(command.DataRoot, "invocation-phase-seed");
                    Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                    Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                    seed.AdmitIssueUncertainThenResult("admission-phase", "attempt-1", 90000000000L);
                    RecordCloseAnswer closed = seed.Close();
                    Assert.True(closed.CommandsClosed && closed.EvidenceClosed, "course did not close cleanly");

                    Dictionary<string, string> environment = command.CompleteEnvironment();
                    CommandRun run = command.Run(environment, 30000, "--mega-review", "rows", "--execution",
                        seed.Binding.ExecutionId, "--activation", seed.Binding.ActivationId, "--format", "json",
                        "--max-items", "50", "--max-bytes", "1048576");
                    Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                    Assert.Equal(0, run.Launch.ExitCode);
                    File.WriteAllText(realRowsPath, run.Output, new UTF8Encoding(false));
                    realExecutionId = seed.Binding.ExecutionId;
                    realActivationId = seed.Binding.ActivationId;
                });

                string realOut = Path.Combine(work, "real-out");
                Directory.CreateDirectory(realOut);
                JsonObject realOccurrence = Occurrence("occ-real", "Real Phase Case", "profile-real", "Passed",
                    "1", realExecutionId, realActivationId,
                    new JsonArray(Read("real-rows.json", Sha256Of(realRowsPath))));
                string realManifest = Path.Combine(work, "real-manifest.json");
                WriteJson(realManifest, Manifest(FullContext("run-real1", "1", "job-real"), realOccurrence));
                RunReportExpectSuccess(realManifest, realOut, work);
                string realFactsPath = Path.Combine(realOut, "run", "run-real1", "facts.json");
                using (JsonDocument document = ReadJsonDocument(realFactsPath))
                {
                    JsonElement[] commands = document.RootElement.GetProperty("occurrences")[0]
                        .GetProperty("http").GetProperty("commands").EnumerateArray().ToArray();
                    Assert.Equal(1, commands.Length);
                    JsonElement realCommand = commands[0].GetProperty("command");
                    Assert.Equal("Completed", realCommand.GetProperty("stage").GetString());
                    Assert.Equal("Succeeded", realCommand.GetProperty("result").GetProperty("kind").GetString());
                    Assert.Equal("None", realCommand.GetProperty("uncertainty").GetString());
                    JsonElement retainedUncertain = commands[0].GetProperty("phases").GetProperty("Uncertain");
                    Assert.Equal("CompletionUnobserved", retainedUncertain.GetProperty("uncertainty").GetString());
                    Assert.Equal(JsonValueKind.Null, retainedUncertain.GetProperty("result").ValueKind);
                }

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Send Completed first, then two different Admitted phases.
                //◇   Because:    Duplicate checking must compare the second Admitted with the first, independently of
                //◇               the representative phase.
                JsonObject orderBlindEnvelope = CommandRowsEnvelope("exec-c", "act-c",
                    CommandPhase("exec-c", "admission-c", "1", "Completed",
                        new JsonObject { ["kind"] = "Failed", ["observations"] = null }),
                    CommandPhase("exec-c", "admission-c", "1", "Admitted", null, "None"),
                    CommandPhase("exec-c", "admission-c", "1", "Admitted", null, "ProviderLost"));
                JsonObject orderBlindRead = WriteExportAndRead(work, "orderblind-rows.json", orderBlindEnvelope);
                JsonObject orderBlindOccurrence = Occurrence("occ-orderblind", "Order Blind Case",
                    "profile-orderblind", "Passed", "1", "exec-c", "act-c", new JsonArray(orderBlindRead));
                string orderBlindManifest = Path.Combine(work, "orderblind-manifest.json");
                WriteJson(orderBlindManifest,
                    Manifest(FullContext("run-orderblind1", "2", "job-orderblind"), orderBlindOccurrence));
                string orderBlindOut = Path.Combine(work, "orderblind-out");
                Directory.CreateDirectory(orderBlindOut);
                ToolRun orderBlindRun = RunToolRaw(work, "-Mode Report " + Arg("InputFile", orderBlindManifest) + " "
                    + Arg("OutputDirectory", orderBlindOut) + " " + JsonAssetArgs(work));
                Assert.True(orderBlindRun.Launch.NormalCompletion, orderBlindRun.Describe());
                Assert.True(orderBlindRun.ExitCode == 2, orderBlindRun.Describe());
                Assert.True(orderBlindRun.Stderr.Contains("conflicting-command-reference"),
                    "expected reason 'conflicting-command-reference' not found; " + orderBlindRun.Describe());

                JsonObject noResultEnvelope = CommandRowsEnvelope("exec-n", "act-n",
                    CommandPhase("exec-n", "admission-n", "1", "Admitted", null),
                    CommandPhase("exec-n", "admission-n", "1", "Admitted", null));
                JsonObject noResultRead = WriteExportAndRead(work, "noresult-rows.json", noResultEnvelope);
                JsonObject noResultOccurrence = Occurrence("occ-noresult", "No Result Case", "profile-noresult",
                    "Passed", "1", "exec-n", "act-n", new JsonArray(noResultRead));
                string noResultManifest = Path.Combine(work, "noresult-manifest.json");
                WriteJson(noResultManifest,
                    Manifest(FullContext("run-noresult1", "3", "job-noresult"), noResultOccurrence));
                string noResultOut = Path.Combine(work, "noresult-out");
                Directory.CreateDirectory(noResultOut);
                RunReportExpectSuccess(noResultManifest, noResultOut, work);
                using (JsonDocument document =
                    ReadJsonDocument(Path.Combine(noResultOut, "run", "run-noresult1", "facts.json")))
                {
                    JsonElement[] commands = document.RootElement.GetProperty("occurrences")[0]
                        .GetProperty("http").GetProperty("commands").EnumerateArray().ToArray();
                    Assert.Equal(1, commands.Length);
                    Assert.Equal("Admitted", commands[0].GetProperty("command").GetProperty("stage").GetString());
                }
            });
        }


        //◆ Scope:        Preserve one raw series and failure anchors while independently growing both input dimensions.
        [Fact]
        public void Report_StoresResourcesOnceAndReopensItsOutputsWithAdditiveFailureAndSampleGrowth()
        {
            RunInOwnedWork(work =>
            {
                int[] failures = { 4, 40, 4, 40 };
                int[] samples = { 8, 8, 80, 80 };
                long[] sizes = new long[4];
                long[] htmlSizes = new long[4];
                string[] facts = new string[4];
                for (int i = 0; i < facts.Length; i++)
                {
                    string tag = ((char)('a' + i)).ToString();
                    facts[i] = ResourceReport(work, tag, failures[i], samples[i], false);
                    using (JsonDocument admitted = ReadJsonDocument(facts[i]))
                        Assert.NotEqual(JsonValueKind.Null, admitted.RootElement.GetProperty("occurrences")[0]
                            .GetProperty("review").GetProperty("aroundFailures")[0].GetProperty("failureObservation").ValueKind);
                    sizes[i] = new FileInfo(facts[i]).Length;
                    string htmlPath = Path.Combine(Path.GetDirectoryName(facts[i]), "occurrences", "occ-growth", "index.html");
                    htmlSizes[i] = new FileInfo(htmlPath).Length;
                    Console.WriteLine("resource-growth F={0} S={1} canonical={2} html={3}",
                        failures[i], samples[i], sizes[i], htmlSizes[i]);
                    string html = System.Net.WebUtility.HtmlDecode(File.ReadAllText(htmlPath));
                    Assert.Equal(samples[i], System.Text.RegularExpressions.Regex.Matches(html, "\"tickId\"\\s*:").Count);
                    Assert.Equal(samples[i], System.Text.RegularExpressions.Regex.Matches(html, "\"relativeToFailure\"\\s*:").Count);
                    Assert.Contains("first displayed failure in this export, recorded row sequence 0", html);
                    foreach (string order in new[] { "Before", "After", "Unordered" })
                        Assert.Contains("\"relativeToFailure\":\"" + order + "\"", html);
                    using (JsonDocument canonical = ReadJsonDocument(facts[i]))
                    {
                        Assert.Equal(samples[i], CountResourceSamples(canonical.RootElement));
                        Assert.Equal(2, canonical.RootElement.GetProperty("schemaVersion").GetInt32());
                        JsonElement review = canonical.RootElement.GetProperty("occurrences")[0].GetProperty("review");
                        Assert.Equal(failures[i], review.GetProperty("aroundFailures").GetArrayLength());
                        Assert.False(review.GetProperty("resourceSeries")[0].TryGetProperty("answer", out _));
                        foreach (JsonElement anchor in review.GetProperty("aroundFailures").EnumerateArray())
                            Assert.False(anchor.TryGetProperty("samples", out _));
                    }
                    using (JsonDocument query = RunTool(work,
                        "-Mode Query " + Arg("FactsFile", facts[i]) + " " + JsonAssetArgs(work), true))
                    {
                        JsonElement result = query.RootElement.GetProperty("result");
                        Assert.Equal(2, result.GetProperty("schemaVersion").GetInt32());
                        Assert.Equal(samples[i], CountResourceSamples(result));
                        JsonElement page = result.GetProperty("matches")[0].GetProperty("review")
                            .GetProperty("resourceSeries")[0].GetProperty("answer");
                        JsonElement sample = page.GetProperty("samples")[0];
                        Assert.Equal("Observed", sample.GetProperty("cpuPercent").GetProperty("disposition").GetString());
                        Assert.Equal("NaN", sample.GetProperty("cpuPercent").GetProperty("recordedValue").GetString());
                        Assert.Equal("Unavailable", page.GetProperty("samples")[1].GetProperty("memoryInUseBytes")
                            .GetProperty("disposition").GetString());
                        JsonElement own = sample.GetProperty("own")[0];
                        Assert.Equal(4242, own.GetProperty("process").GetProperty("pid").GetInt32());
                        Assert.Equal("2026-11-06T16:00:00.0000000+00:00",
                            own.GetProperty("process").GetProperty("startTime").GetString());
                        Assert.Equal("9223372036854775807", own.GetProperty("ioReadBytes").GetProperty("recordedValue").GetString());
                        Assert.Equal("sample interval unavailable", page.GetProperty("gaps")[0].GetProperty("reason").GetString());
                    }
                }
                Assert.True(sizes[1] > sizes[0]);
                Assert.True(sizes[2] > sizes[0]);
                Assert.Equal(sizes[1] - sizes[0], sizes[3] - sizes[2]);
                Assert.Equal(htmlSizes[1] - htmlSizes[0], htmlSizes[3] - htmlSizes[2]);
                string missingAnchor = ResourceReport(work, "z", 1, 8, true);
                using (JsonDocument missing = ReadJsonDocument(missingAnchor))
                {
                    JsonElement anchor = missing.RootElement.GetProperty("occurrences")[0].GetProperty("review")
                        .GetProperty("aroundFailures")[0];
                    Assert.Equal(JsonValueKind.Null, anchor.GetProperty("failureObservation").ValueKind);
                    Assert.Contains("failure-row-missing-or-ambiguous",
                        anchor.GetProperty("limits").EnumerateArray().Select(value => value.GetString()));
                }
                string unordered = System.Net.WebUtility.HtmlDecode(File.ReadAllText(Path.Combine(
                    Path.GetDirectoryName(missingAnchor), "occurrences", "occ-growth", "index.html")));
                Assert.Contains("\"relativeToFailure\":\"Unordered\"", unordered);
                Assert.DoesNotContain("\"relativeToFailure\":\"Before\"", unordered);
                Assert.DoesNotContain("\"relativeToFailure\":\"After\"", unordered);
                using (JsonDocument compared = RunTool(work, "-Mode Compare " + Arg("FactsFile", facts[3]) + " "
                    + Arg("BaselineFactsFile", facts[0]) + " " + JsonAssetArgs(work), true))
                {
                    JsonElement result = compared.RootElement.GetProperty("result");
                    Assert.Equal(2, result.GetProperty("schemaVersion").GetInt32());
                    Assert.Equal(88, CountResourceSamples(result));
                    Assert.Equal("1", result.GetProperty("groups")[0].GetProperty("priorResources")[0]
                        .GetProperty("summary").GetProperty("cpuPercent").GetProperty("unsupportedObservedCount").GetString());
                }
                JsonObject old = JsonNode.Parse(File.ReadAllText(facts[0])).AsObject();
                old["schemaVersion"] = 1;
                string oldPath = Path.Combine(work, "old-facts.json");
                WriteJson(oldPath, old);
                ToolRun refused = RunToolRaw(work, "-Mode Query " + Arg("FactsFile", oldPath) + " " + JsonAssetArgs(work));
                Assert.Equal(2, refused.ExitCode);
                Assert.Contains("unsupported-archived-facts", refused.Stderr);
            });
        }

        private static int CountResourceSamples(JsonElement value)
        {
            int count = 0;
            if (value.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty property in value.EnumerateObject())
                    count += property.Name == "tickId" ? 1 : CountResourceSamples(property.Value);
            else if (value.ValueKind == JsonValueKind.Array)
                foreach (JsonElement member in value.EnumerateArray()) count += CountResourceSamples(member);
            return count;
        }

        private static string ResourceReport(string work, string tag, int failureCount, int sampleCount, bool missingAnchor)
        {
            string folder = Path.Combine(work, tag);
            Directory.CreateDirectory(folder);
            JsonArray samples = new JsonArray();
            for (int i = 0; i < sampleCount; i++)
            {
                JsonObject sample = RealShapedResourceSample("tick-" + i.ToString(CultureInfo.InvariantCulture));
                sample["observed"]["sourceTick"] = (100L + i * 200L).ToString(CultureInfo.InvariantCulture);
                sample["observed"]["precisionTicks"] = "1";
                sample["observed"]["utcDisposition"] = "Absent";
                if (i == 2) sample["observed"]["clockDomain"] = "DifferentDomain";
                if (i == 0)
                {
                    sample["cpuPercent"]["recordedValue"] = "NaN";
                    sample["own"] = new JsonArray(new JsonObject
                    {
                        ["process"] = new JsonObject { ["pid"] = 4242,
                            ["startTime"] = "2026-11-06T16:00:00.0000000+00:00", ["role"] = "Self" },
                        ["cpuPercentOfMachine"] = sample["cpuPercent"].DeepClone(),
                        ["processorTime"] = sample["cpuBusyTime"].DeepClone(),
                        ["privateBytes"] = sample["memoryInUseBytes"].DeepClone(),
                        ["ioReadBytes"] = new JsonObject { ["disposition"] = "Observed", ["unit"] = "byte",
                            ["recordedValue"] = "9223372036854775807" },
                        ["ioWriteBytes"] = sample["freeDiskBytes"].DeepClone()
                    });
                }
                if (i == 1)
                {
                    sample["memoryInUseBytes"]["disposition"] = "Unavailable";
                    sample["memoryInUseBytes"]["recordedValue"] = "0";
                }
                samples.Add(sample);
            }
            JsonObject series = SeriesPageEnvelope("exec-growth", "act-growth", "A", null, "Found", "None", null,
                null, samples);
            JsonNode gapTime = samples[0]["observed"];
            series["answer"]["gaps"] = new JsonArray(new JsonObject
            {
                ["identity"] = "gap-resource", ["source"] = "resource", ["origin"] = "ResourceSeries",
                ["kind"] = "Missing", ["reason"] = "sample interval unavailable", ["command"] = null,
                ["windowId"] = null, ["extent"] = new JsonObject { ["from"] = gapTime.DeepClone(),
                    ["to"] = gapTime.DeepClone(), ["reason"] = "sample interval unavailable" },
                ["obligation"] = new JsonObject { ["source"] = "ResourceSeries", ["requirement"] = "Required",
                    ["triggerClass"] = null }, ["observed"] = gapTime.DeepClone()
            });
            JsonObject[] commands = new JsonObject[failureCount];
            JsonArray failures = new JsonArray();
            for (int i = 0; i < failureCount; i++)
            {
                string sequence = i.ToString(CultureInfo.InvariantCulture);
                commands[i] = CommandPhase("exec-growth", "admission-" + sequence, sequence, "Completed",
                    new JsonObject { ["kind"] = "Failed", ["observations"] = null });
                JsonObject observed = (JsonObject)samples[0]["observed"].DeepClone();
                observed["sourceTick"] = "200";
                commands[i]["result"]["observations"] = new JsonObject
                {
                    ["providerCode"] = null, ["details"] = null, ["diagnostics"] = null,
                    ["diagnosticsCollection"] = "NotCollected", ["polls"] = null, ["session"] = null,
                    ["effectStarted"] = null, ["effectObserved"] = true, ["completionObserved"] = true,
                    ["elapsedTicks"] = "1", ["observed"] = observed
                };
                commands[i]["observations"] = null;
                commands[i]["admission"]["started"] = observed.DeepClone();
                failures.Add(new JsonObject { ["code"] = "check", ["rowSequence"] = sequence,
                    ["expected"] = "saved", ["actual"] = "missing" });
            }
            JsonObject occurrence = Occurrence("occ-growth", "Resource Growth Case", "profile-growth", "Failed",
                "1", "exec-growth", "act-growth", new JsonArray(
                    WriteExportAndRead(folder, "rows.json", CommandRowsEnvelope("exec-growth", "act-growth", commands)),
                    WriteExportAndRead(folder, "series.json", series)));
            occurrence["assertion"]["failures"] = failures;
            if (missingAnchor) failures[0]["rowSequence"] = null;
            string manifest = Path.Combine(folder, "manifest.json");
            WriteJson(manifest, Manifest(FullContext("run-" + tag, "1", "job-growth"), occurrence));
            string output = Path.Combine(folder, "output");
            Directory.CreateDirectory(output);
            RunReportExpectSuccess(manifest, output, folder);
            return Path.Combine(output, "run", "run-" + tag, "facts.json");
        }

        //◆ Scope:        Admit reordered equal phases; refuse admission, issuance and result value mutations.
        [Fact]
        public void PublicCommandPhases_IgnoreObjectPropertyOrderButRefuseChangedAdmissionIssuanceOrResult()
        {
            RunInOwnedWork(work =>
            {
                JsonObject first = CommandPhase("exec-order", "admission-order", "1", "Completed",
                    new JsonObject { ["kind"] = "Succeeded", ["observations"] = null });
                first["admission"]["classification"] = "Neutral";
                first["admission"]["started"] = null;
                first["admission"]["revision"] = "1";
                first["issuance"] = new JsonObject
                {
                    ["attemptId"] = "attempt-1", ["reason"] = "First",
                    ["justification"] = null, ["issuedRevision"] = "1"
                };
                JsonObject reordered = (JsonObject)ReverseObjectProperties(first);
                string manifest = PhaseManifest(work, "equal", (JsonObject)first.DeepClone(), reordered);
                string equalOutput = Path.Combine(work, "out-equal");
                Directory.CreateDirectory(equalOutput);
                RunReportExpectSuccess(manifest, equalOutput, work);
                using (JsonDocument result = ReadJsonDocument(Path.Combine(equalOutput, "run", "run-equal", "facts.json")))
                {
                    JsonElement row = Assert.Single(result.RootElement.GetProperty("occurrences")[0]
                        .GetProperty("http").GetProperty("commands").EnumerateArray());
                    JsonElement command = row.GetProperty("command");
                    Assert.Equal("1", command.GetProperty("admission").GetProperty("revision").GetString());
                    Assert.Equal("1", command.GetProperty("issuance").GetProperty("issuedRevision").GetString());
                    Assert.Equal("Succeeded", command.GetProperty("result").GetProperty("kind").GetString());
                    Assert.Equal(1, row.GetProperty("phases").EnumerateObject().Count());
                    Assert.Equal(2, row.GetProperty("sources").GetArrayLength());
                }
                string[] mutations = { "admission", "issuance", "result" };
                foreach (string mutation in mutations)
                {
                    JsonObject changed = (JsonObject)ReverseObjectProperties(first);
                    if (mutation == "admission") changed["admission"]["revision"] = "2";
                    else if (mutation == "issuance") changed["issuance"]["issuedRevision"] = "2";
                    else changed["result"]["kind"] = "Failed";
                    string conflicting = PhaseManifest(work, mutation, (JsonObject)first.DeepClone(), changed);
                    string output = Path.Combine(work, "out-" + mutation);
                    Directory.CreateDirectory(output);
                    AssertReportRefused(conflicting, output, work, "conflicting-command-reference");
                }
            });
        }

        //◆ Scope:        Real reporting of constructed public exports; no browser or media qualification is exercised.
        [Fact]
        public void Report_PagesStillsByRecordedCommand_KeepingOversizedUnitsAndEveryAssetWhole()
        {
            RunInOwnedWork(work =>
            {
                JsonObject[] commands = { StillCommand("exec-pages", "8"), StillCommand("exec-pages", "4"),
                    StillCommand("exec-pages", "2") };
                commands[2]["admission"]["meaning"]["group"] = "";
                JsonObject rows = CommandRowsEnvelope("exec-pages", "act-pages", commands);
                rows["request"]["binding"]["root"] = new JsonObject { ["identity"] = work };
                rows["answer"]["status"] = "Partial";
                rows["answer"]["index"] = new JsonArray();
                JsonArray reads = new JsonArray();
                JsonArray assets = new JsonArray();
                int[] sequences = { 2, 2, 4, 4, 4, 8, 8, 8, 8, 8, 99, 0, -1 };
                for (int i = 0; i < sequences.Length; i++)
                    AddStillExport(work, "image-" + (i + 1), rows, reads, assets,
                        sequences[i] > 0 ? StillCommand("exec-pages", sequences[i].ToString(
                            CultureInfo.InvariantCulture))["admission"]["reference"].AsObject() : null,
                        recordCommand: sequences[i] != -1);
                AddStillExport(work, "non-image", rows, reads, assets,
                    commands[1]["admission"]["reference"].AsObject(), extension: ".bin");
                reads.Insert(0, WriteExportAndRead(work, "rows-pages.json", rows));
                foreach (JsonNode asset in assets) asset["readIndex"] = asset["readIndex"].GetValue<int>() + 1;
                assets.Add(new JsonObject { ["role"] = "AdmittedStill", ["status"] = "Unavailable",
                    ["readIndex"] = null, ["path"] = null, ["reason"] = "still <not received>" });
                assets.Add(new JsonObject { ["role"] = "VideoOutput", ["status"] = "Pending",
                    ["readIndex"] = null, ["path"] = null, ["reason"] = "video & work remains" });
                JsonObject occurrence = Occurrence("occ-pages", "Paged <stills>", "profile-stills", "Failed",
                    "1", "exec-pages", "act-pages", reads);
                occurrence["evidence"] = assets;
                occurrence["assertion"]["failures"] = new JsonArray(new JsonObject { ["code"] = "Mismatch",
                    ["rowSequence"] = "4", ["expected"] = "expected <value>", ["actual"] = "actual & value" });
                JsonObject otherRow = StillCommand("exec-other", "4");
                JsonObject otherRows = CommandRowsEnvelope("exec-other", "act-other", otherRow);
                otherRows["request"]["binding"]["root"] = new JsonObject { ["identity"] = work };
                otherRows["answer"]["status"] = "Found";
                otherRows["answer"]["index"] = new JsonArray();
                JsonArray otherReads = new JsonArray();
                JsonArray otherAssets = new JsonArray();
                for (int i = 1; i <= 5; i++)
                    AddStillExport(work, "other-" + i, otherRows, otherReads, otherAssets,
                        otherRow["admission"]["reference"].AsObject());
                otherReads.Insert(0, WriteExportAndRead(work, "rows-other.json", otherRows));
                foreach (JsonNode asset in otherAssets) asset["readIndex"] = asset["readIndex"].GetValue<int>() + 1;
                JsonObject other = Occurrence("occ-other", "Paged <stills>", "profile-stills", "Passed", "2",
                    "exec-other", "act-other", otherReads);
                other["attemptId"] = "attempt-2";
                other["evidence"] = otherAssets;
                string manifest = Path.Combine(work, "pages.json");
                WriteJson(manifest, Manifest(FullContext("run-pages", "1", "job-pages"), occurrence, other));
                string output = Directory.CreateDirectory(Path.Combine(work, "out-pages")).FullName;
                RunReportExpectSuccess(manifest, output, work);
                string folder = Path.Combine(output, "run", "run-pages", "occurrences", "occ-pages");
                Assert.Equal(new[] { "stills-001.html", "stills-002.html", "stills-003.html", "stills-004.html" },
                    Directory.GetFiles(folder, "stills-*.html").Select(Path.GetFileName).OrderBy(x => x).ToArray());
                string main = File.ReadAllText(Path.Combine(folder, "index.html"));
                Assert.DoesNotContain("<img ", main);
                Assert.Contains("still &lt;not received&gt;", main);
                Assert.Contains("video &amp; work remains", main);
                Assert.Contains("<summary>Technical details</summary>", main);
                Assert.Contains("expected &lt;value&gt;", main);
                int[][] pageItems = { new[] { 1, 2 }, new[] { 3, 4, 5, 14 }, new[] { 6, 7, 8, 9, 10 },
                    new[] { 11, 12, 13 } };
                for (int page = 0; page < pageItems.Length; page++)
                {
                    string html = File.ReadAllText(Path.Combine(folder, "stills-00" + (page + 1) + ".html"));
                    Assert.Contains("href=\"index.html\"", html);
                    Assert.Contains("href=\"../../mega-viewer.css\"", html);
                    Assert.Contains(" - stills " + (page + 1) + " of 4</title>", html);
                    Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(html,
                        "<nav class=\"viewer-page-nav\"").Count);
                    Assert.True(html.LastIndexOf("<nav class=\"viewer-page-nav\"", StringComparison.Ordinal)
                        > html.LastIndexOf("</section>", StringComparison.Ordinal));
                    if (page == 0) Assert.DoesNotContain("Authored group:", html);
                    if (page > 0) Assert.Contains("href=\"stills-00" + page + ".html\"", html);
                    if (page < 3) Assert.Contains("href=\"stills-00" + (page + 2) + ".html\"", html);
                    for (int item = 1; item <= 14; item++)
                    {
                        string link = "../../occurrences/occ-pages/media/item-" + item.ToString("000")
                            + (item == 14 ? ".bin" : ".png");
                        int expected = pageItems[page].Contains(item) ? 1 : 0;
                        Assert.Equal(expected, System.Text.RegularExpressions.Regex.Matches(html,
                            System.Text.RegularExpressions.Regex.Escape("href=\"" + link + "\"")).Count);
                        Assert.Equal(item == 14 ? 0 : expected, System.Text.RegularExpressions.Regex.Matches(html,
                            System.Text.RegularExpressions.Regex.Escape("src=\"" + link + "\"")).Count);
                    }
                }
                string second = File.ReadAllText(Path.Combine(folder, "stills-002.html"));
                Assert.Contains("&lt;Walking &amp; quoted&gt;", second);
                string fourth = File.ReadAllText(Path.Combine(folder, "stills-004.html"));
                Assert.Contains("Recorded row 99", fourth);
                Assert.DoesNotContain("index.html#row-", fourth);
                Assert.Contains("Not attributed to a recorded row", fourth);
                Assert.Contains("Row association was not recorded", fourth);
                string otherFolder = Path.Combine(output, "run", "run-pages", "occurrences", "occ-other");
                Assert.Single(Directory.GetFiles(otherFolder, "stills-*.html"));
                Assert.DoesNotContain("<img ", File.ReadAllText(Path.Combine(otherFolder, "index.html")));
                string otherPage = File.ReadAllText(Path.Combine(otherFolder, "stills-001.html"));
                Assert.Equal(5, System.Text.RegularExpressions.Regex.Matches(otherPage, "<img ").Count);
                Assert.Contains("Attempt attempt-2", otherPage);
                Assert.DoesNotContain("occ-pages/media/", otherPage);
                for (int item = 1; item <= 5; item++)
                    Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(otherPage,
                        System.Text.RegularExpressions.Regex.Escape("href=\"../../occurrences/occ-other/media/item-"
                            + item.ToString("000") + ".png\"")).Count);
                using (JsonDocument facts = ReadJsonDocument(Path.Combine(output, "run", "run-pages", "facts.json")))
                {
                    JsonElement result = facts.RootElement.GetProperty("occurrences")[0];
                    JsonElement row = result.GetProperty("http").GetProperty("commands").EnumerateArray()
                        .Single(x => x.GetProperty("command").GetProperty("admission")
                            .GetProperty("reference").GetProperty("sequence").GetString() == "4");
                    string key = row.GetProperty("key").GetString();
                    Assert.Contains("href=\"#row-" + key + "\"", main);
                    Assert.Contains("id=\"row-" + key + "\"", main);
                    Assert.Contains("href=\"stills-002.html#stills-" + key + "\"", main);
                    Assert.Contains("id=\"stills-" + key + "\"", second);
                    Assert.Contains("href=\"index.html#row-" + key + "\"", second);
                    JsonElement[] evidence = result.GetProperty("evidence").EnumerateArray().ToArray();
                    Assert.Equal(evidence[0].GetProperty("reference").GetProperty("sha256").GetString(),
                        evidence[2].GetProperty("reference").GetProperty("sha256").GetString());
                    Assert.Equal("2", evidence[0].GetProperty("reference").GetProperty("command")
                        .GetProperty("sequence").GetString());
                    Assert.Equal("4", evidence[2].GetProperty("reference").GetProperty("command")
                        .GetProperty("sequence").GetString());
                }
                for (int item = 1; item <= 14; item++)
                {
                    string original = item == 14 ? "non-image.bin" : "image-" + item + ".png";
                    Assert.Equal(File.ReadAllBytes(Path.Combine(work, original)), File.ReadAllBytes(Path.Combine(folder,
                        "media", "item-" + item.ToString("000") + (item == 14 ? ".bin" : ".png"))));
                }
            });
        }

        //◆ Scope:        Additive canonical association, old-field absence, exact shape and four-still inline boundary.
        [Fact]
        public void StillCommandAssociation_PreservesAbsentVersusNull_AndRefusesMalformedOrForeignReferences()
        {
            RunInOwnedWork(work =>
            {
                JsonObject row = StillCommand("exec-small", "1");
                JsonObject rows = CommandRowsEnvelope("exec-small", "act-small", row);
                rows["request"]["binding"]["root"] = new JsonObject { ["identity"] = work };
                rows["answer"]["status"] = "Found";
                rows["answer"]["index"] = new JsonArray();
                JsonArray reads = new JsonArray();
                JsonArray assets = new JsonArray();
                AddStillExport(work, "small-1", rows, reads, assets, row["admission"]["reference"].AsObject());
                AddStillExport(work, "small-2", rows, reads, assets, row["admission"]["reference"].AsObject());
                AddStillExport(work, "small-3", rows, reads, assets, null);
                AddStillExport(work, "small-4", rows, reads, assets, null, recordCommand: false);
                reads.Insert(0, WriteExportAndRead(work, "rows-small.json", rows));
                foreach (JsonNode asset in assets) asset["readIndex"] = asset["readIndex"].GetValue<int>() + 1;
                JsonObject occurrence = Occurrence("occ-small", "Small stills", "profile-stills", "Failed", "1",
                    "exec-small", "act-small", reads);
                occurrence["evidence"] = assets;
                occurrence["assertion"]["failures"] = new JsonArray(new JsonObject { ["code"] = "Mismatch",
                    ["rowSequence"] = "1", ["expected"] = "expected", ["actual"] = "observed" });
                string manifest = Path.Combine(work, "small.json");
                WriteJson(manifest, Manifest(FullContext("run-small", "1", "job-small"), occurrence));
                string output = Directory.CreateDirectory(Path.Combine(work, "out-small")).FullName;
                RunReportExpectSuccess(manifest, output, work);
                string folder = Path.Combine(output, "run", "run-small", "occurrences", "occ-small");
                Assert.Empty(Directory.GetFiles(folder, "stills-*.html"));
                string html = File.ReadAllText(Path.Combine(folder, "index.html"));
                Assert.Equal(4, System.Text.RegularExpressions.Regex.Matches(html, "<img ").Count);
                Assert.Contains("Not attributed to a recorded row", html);
                Assert.Contains("Row association was not recorded", html);
                string factsPath = Path.Combine(output, "run", "run-small", "facts.json");
                JsonObject facts = JsonNode.Parse(File.ReadAllText(factsPath)).AsObject();
                string rowKey = facts["occurrences"][0]["http"]["commands"][0]["key"].GetValue<string>();
                Assert.Contains("href=\"#stills-" + rowKey + "\"", html);
                Assert.Contains("id=\"stills-" + rowKey + "\"", html);
                JsonArray evidence = facts["occurrences"][0]["evidence"].AsArray();
                Assert.Equal("1", evidence[0]["reference"]["command"]["sequence"].GetValue<string>());
                Assert.True(evidence[2]["reference"].AsObject().ContainsKey("command"));
                Assert.Null(evidence[2]["reference"]["command"]);
                Assert.False(evidence[3]["reference"].AsObject().ContainsKey("command"));
                JsonObject original = row["admission"]["reference"].AsObject();
                JsonObject[] malformed = { original.DeepClone().AsObject(), original.DeepClone().AsObject(),
                    original.DeepClone().AsObject(), original.DeepClone().AsObject() };
                malformed[0].Remove("sequence");
                malformed[1]["identity"] = "extra";
                malformed[2]["sequence"] = 1;
                malformed[3]["executionId"] = "foreign";
                string[] reasons = { "missing-property:sequence", "unknown-property:identity", "invalid-int64-text",
                    "command-execution-mismatch" };
                for (int i = 0; i < malformed.Length; i++)
                {
                    evidence[0]["reference"]["command"] = malformed[i].DeepClone();
                    string changed = Path.Combine(work, "changed-" + i + ".json");
                    WriteJson(changed, facts);
                    ToolRun refused = RunToolRaw(work, "-Mode Query " + Arg("FactsFile", changed) + " "
                        + JsonAssetArgs(work));
                    Assert.True(refused.Launch.NormalCompletion, refused.Describe());
                    Assert.Equal(2, refused.ExitCode);
                    Assert.Contains(reasons[i], refused.Stderr);
                }
                foreach (JsonNode asset in evidence) asset["reference"].AsObject().Remove("command");
                string old = Path.Combine(work, "old-optional-absent.json");
                WriteJson(old, facts);
                using (JsonDocument accepted = RunTool(work, "-Mode Query " + Arg("FactsFile", old) + " "
                    + JsonAssetArgs(work), expectSuccess: true))
                    Assert.Equal("Completed", accepted.RootElement.GetProperty("status").GetString());
                rows["answer"]["index"][0]["artifact"]["command"] = malformed[3].DeepClone();
                reads[0] = WriteExportAndRead(work, "foreign-command-rows.json", rows);
                string foreign = Path.Combine(work, "foreign-command.json");
                WriteJson(foreign, Manifest(FullContext("run-foreign", "1", "job-small"),
                    occurrence.DeepClone().AsObject()));
                AssertReportRefused(foreign, Directory.CreateDirectory(Path.Combine(work, "out-foreign")).FullName,
                    work, "command-execution-mismatch");
            });
        }

        private static JsonObject StillCommand(string execution, string sequence)
        {
            JsonObject command = CommandPhase(execution, "admission-" + sequence, sequence, "Completed", null);
            command["admission"]["meaning"] = new JsonObject { ["group"] = "<Walking & quoted>" };
            return command;
        }

        //◆ Scope:        One constructed whole-payload/index pair; the reporter, not an image decoder, is the subject.
        private static void AddStillExport(string work, string id, JsonObject rows, JsonArray reads,
            JsonArray assets, JsonObject command, bool recordCommand = true, string extension = ".png")
        {
            string name = id + extension;
            string path = Path.Combine(work, name);
            File.WriteAllBytes(path, Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aN1sAAAAASUVORK5CYII="));
            string length = new FileInfo(path).Length.ToString(CultureInfo.InvariantCulture);
            JsonObject content = new JsonObject { ["length"] = length, ["sha256"] = Sha256Of(path) };
            JsonObject artifact = new JsonObject { ["artifactId"] = id, ["representation"] = "Png",
                ["qualificationRule"] = "constructed-public-index-rule", ["content"] = content.DeepClone() };
            if (recordCommand) artifact["command"] = command == null ? null : command.DeepClone();
            rows["answer"]["index"].AsArray().Add(new JsonObject { ["role"] = "AdmittedStill",
                ["identity"] = id, ["artifact"] = artifact });
            JsonObject bytes = new JsonObject { ["schema"] = "mega.offline-review", ["schemaVersion"] = 2,
                ["view"] = "evidence", ["request"] = new JsonObject { ["artifact"] = new JsonObject {
                    ["binding"] = rows["request"]["binding"].DeepClone(), ["role"] = "AdmittedStill",
                    ["identity"] = id, ["representation"] = "Png",
                    ["qualificationRule"] = "constructed-public-index-rule", ["content"] = content.DeepClone() },
                    ["offset"] = "0", ["maximumBytes"] = length }, ["entryExit"] = 0,
                ["answer"] = new JsonObject { ["status"] = "Read", ["fault"] = "None", ["reason"] = null,
                    ["content"] = content, ["offset"] = "0", ["byteCount"] = length, ["wholeDigestMatched"] = true,
                    ["output"] = new JsonObject { ["requestedPath"] = path, ["writeStatus"] = "Written" } } };
            int index = reads.Count;
            reads.Add(WriteExportAndRead(work, id + "-export.json", bytes));
            assets.Add(new JsonObject { ["role"] = "AdmittedStill", ["status"] = "Available", ["readIndex"] = index,
                ["path"] = name, ["reason"] = null });
        }

        private static JsonNode ReverseObjectProperties(JsonNode value)
        {
            if (value == null) return null;
            JsonObject original = value as JsonObject;
            if (original != null)
            {
                JsonObject reversed = new JsonObject();
                foreach (KeyValuePair<string, JsonNode> pair in original.Reverse())
                    reversed.Add(pair.Key, ReverseObjectProperties(pair.Value));
                return reversed;
            }
            JsonArray array = value as JsonArray;
            if (array != null)
                return new JsonArray(array.Select(ReverseObjectProperties).ToArray());
            return value.DeepClone();
        }

        private static string PhaseManifest(string work, string tag, params JsonObject[] phases)
        {
            JsonObject read = WriteExportAndRead(work, "phase-" + tag + ".json",
                CommandRowsEnvelope("exec-order", "act-order", phases));
            JsonObject occurrence = Occurrence("occ-" + tag, "Property Order Case", "profile-order", "Passed",
                "1", "exec-order", "act-order", new JsonArray(read));
            string path = Path.Combine(work, "manifest-" + tag + ".json");
            WriteJson(path, Manifest(FullContext("run-" + tag, "1", "job-order"), occurrence));
            return path;
        }

        //◆ Duty:
        //◆   Actor:      Case cleanup.
        //◆   Do:         Retain failed-case diagnostics; report unsuccessful healthy-case removal with its exact path.
        private static void RunInOwnedWork(Action<string> body)
        {
            string work = OwnedWorkDirectory();
            try { body(work); }
            catch (Exception failure)
            {
                throw new InvalidOperationException("Jenkins evidence assertion failed; owned work retained at "
                    + work, failure);
            }
            try { Directory.Delete(work, true); }
            catch (Exception cleanupFailure)
            { throw new IOException("owned work directory cleanup failed; retained at " + work, cleanupFailure); }
        }

        private void AssertRefusedBeforeFrontDoor(Func<string, JsonObject> buildOccurrence, string expectedReason)
        {
            RunInOwnedWork(work =>
            {
                string outDir = Path.Combine(work, "out");
                Directory.CreateDirectory(outDir);
                JsonObject manifest = Manifest(FullContext("run-r1", "9", "job-refused"), buildOccurrence(work));
                string manifestPath = Path.Combine(work, "manifest.json");
                WriteJson(manifestPath, manifest);
                AssertReportRefused(manifestPath, outDir, work, expectedReason);
            });
        }

        private void AssertRefusedBeforeFrontDoorRawManifest(string rawManifestText, string expectedReason)
        {
            RunInOwnedWork(work =>
            {
                string outDir = Path.Combine(work, "out");
                Directory.CreateDirectory(outDir);
                string manifestPath = Path.Combine(work, "manifest.json");
                File.WriteAllText(manifestPath, rawManifestText, new UTF8Encoding(false));
                AssertReportRefused(manifestPath, outDir, work, expectedReason);
            });
        }

        private static void AssertReportRefused(string manifestPath, string outDir, string work,
            string expectedReason)
        {
            ToolRun run = RunToolRaw(work, "-Mode Report " + Arg("InputFile", manifestPath) + " "
                + Arg("OutputDirectory", outDir) + " " + JsonAssetArgs(work));
            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.True(run.ExitCode == 2, "expected exit 2 (refused); " + run.Describe());
            Assert.True(run.Stderr.Contains(expectedReason),
                "expected reason '" + expectedReason + "' not found; " + run.Describe());
            Assert.False(File.Exists(Path.Combine(outDir, "mega-run.json")),
                "mega-run.json must not exist after a refusal; " + run.Describe());
        }

        private static void RunReportExpectSuccess(string manifestPath, string outDir, string work)
        {
            ToolRun run = RunToolRaw(work, "-Mode Report " + Arg("InputFile", manifestPath) + " "
                + Arg("OutputDirectory", outDir) + " " + JsonAssetArgs(work));
            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.True(run.ExitCode == 0, run.Describe());
        }

        private static JsonElement GroupContainingPrior(JsonElement[] groups, string occurrenceId)
        {
            return groups.Single(g => g.GetProperty("priorOccurrences").EnumerateArray()
                .Any(o => o.GetProperty("occurrenceId").GetString() == occurrenceId));
        }

        private static JsonElement GroupContainingCurrent(JsonElement[] groups, string occurrenceId)
        {
            return groups.Single(g => g.GetProperty("currentOccurrences").EnumerateArray()
                .Any(o => o.GetProperty("occurrenceId").GetString() == occurrenceId));
        }

        private static JsonElement MatchFor(JsonElement[] matches, string occurrenceId)
        {
            return matches.Single(m => m.GetProperty("occurrenceId").GetString() == occurrenceId);
        }

        private static JsonDocument Query(string manifestPath, string work, params string[] extraArgs)
        {
            string args = "-Mode Query " + Arg("InputFile", manifestPath) + " " + JsonAssetArgs(work);
            foreach (string extra in extraArgs) args += " " + extra;
            return RunTool(work, args, expectSuccess: true);
        }

        private static JsonDocument RunTool(string work, string arguments, bool expectSuccess)
        {
            ToolRun run = RunToolRaw(work, arguments);
            if (expectSuccess)
            {
                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.True(run.ExitCode == 0, run.Describe());
            }
            return JsonDocument.Parse(run.Stdout);
        }

        private static ToolRun RunToolRaw(string work, string arguments)
        {
            if (!File.Exists(ToolScriptPath))
                throw new FileNotFoundException("real Invoke-JenkinsEvidence.ps1 not deployed at " + ToolScriptPath);
            string stdoutPath = Path.Combine(work, "stdout-" + Guid.NewGuid().ToString("N") + ".txt");
            string stderrPath = Path.Combine(work, "stderr-" + Guid.NewGuid().ToString("N") + ".txt");
            string powerShell5 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                "WindowsPowerShell", "v1.0", "powershell.exe");
            string commandLine = "\"" + powerShell5 + "\" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \""
                + ToolScriptPath + "\" " + arguments;
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(commandLine, work, ChildEnvironment(), stdoutPath,
                stderrPath, 120000);
            string stdout = File.Exists(stdoutPath) ? File.ReadAllText(stdoutPath) : string.Empty;
            string stderr = File.Exists(stderrPath) ? File.ReadAllText(stderrPath) : string.Empty;
            return new ToolRun(launch, stdout, stderr, commandLine);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Override only the Windows PowerShell 5 child PSModulePath.
        //◇   Because:    The system Modules path lets Microsoft.PowerShell.Utility resolve Get-FileHash even when the
        //◇               test host lacks that path. Other child variables are inherited.
        private static IDictionary<string, string> ChildEnvironment()
        {
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
                environment[(string)entry.Key] = (string)entry.Value;
            environment["PSModulePath"] = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0",
                "Modules");
            return environment;
        }

        private static string JsonAssetArgs(string work)
        {
            return Arg("JsonLibraryDirectory", PrepareJsonLibraryDirectory(work)) + " "
                + Arg("UnsafeCompatibilityFile", LocateUnsafeCompatibilityFile());
        }

        private static string Arg(string name, string value)
        {
            return "-" + name + " \"" + value.Replace("\"", "\\\"") + "\"";
        }

        private static string ArgRaw(string name, string value)
        {
            return "-" + name + " " + value;
        }

        private sealed class ToolRun
        {
            internal readonly JobLaunchResult Launch;
            internal readonly string Stdout;
            internal readonly string Stderr;
            internal readonly string CommandLine;

            internal ToolRun(JobLaunchResult launch, string stdout, string stderr, string commandLine)
            {
                Launch = launch;
                Stdout = stdout;
                Stderr = stderr;
                CommandLine = commandLine;
            }

            internal int ExitCode { get { return Launch.RootExitEstablished ? Launch.ExitCode : -1; } }

            internal string Describe()
            {
                return Launch.Describe() + " command=" + CommandLine + " stdout=" + Stdout + " stderr=" + Stderr;
            }
        }

        private static string OwnedWorkDirectory()
        {
            string work = Path.Combine(Path.GetTempPath(), "mega-jenkins-evidence-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            return work;
        }

        private static JsonObject WriteExportAndRead(string work, string fileName, JsonObject envelope,
            Func<string, string> shaTransform = null)
        {
            string path = Path.Combine(work, fileName);
            WriteJson(path, envelope);
            string sha = Sha256Of(path);
            if (shaTransform != null) sha = shaTransform(sha);
            return Read(fileName, sha);
        }

        private static JsonObject Manifest(JsonObject context, params JsonObject[] occurrences)
        {
            JsonArray array = new JsonArray();
            foreach (JsonObject occurrence in occurrences) array.Add(occurrence);
            return new JsonObject
            {
                ["schema"] = "mega.jenkins-evidence.input",
                ["schemaVersion"] = 1,
                ["context"] = context,
                ["occurrences"] = array,
                ["course"] = new JsonObject()
            };
        }

        private static JsonObject LocalContext(string runId)
        {
            return new JsonObject
            {
                ["campaignId"] = CampaignId,
                ["controllerId"] = null,
                ["runId"] = runId,
                ["jobFullName"] = null,
                ["buildNumber"] = null,
                ["buildUrl"] = null,
                ["sourceCommit"] = SourceCommit,
                ["profileId"] = ProfileId,
                ["policySha256"] = PolicySha256,
                ["provenance"] = Provenance,
                ["stimulusId"] = StimulusId
            };
        }

        private static JsonObject FullContext(string runId, string buildNumber, string jobName)
        {
            string buildUrl = "http://127.0.0.1:1/job/" + jobName + "/" + buildNumber + "/";
            return new JsonObject
            {
                ["campaignId"] = CampaignId,
                ["controllerId"] = ControllerId,
                ["runId"] = runId,
                ["jobFullName"] = jobName,
                ["buildNumber"] = buildNumber,
                ["buildUrl"] = buildUrl,
                ["sourceCommit"] = SourceCommit,
                ["profileId"] = ProfileId,
                ["policySha256"] = PolicySha256,
                ["provenance"] = Provenance,
                ["stimulusId"] = StimulusId
            };
        }

        private static JsonObject Occurrence(string occurrenceId, JsonNode testName, string variantId,
            string status, string iteration, string executionId, string activationId, JsonArray reads)
        {
            return new JsonObject
            {
                ["occurrenceId"] = occurrenceId,
                ["testName"] = testName,
                ["caseProfile"] = new JsonObject
                {
                    ["variantId"] = variantId,
                    ["oracleSha256"] = OracleSha256,
                    ["parametersSha256"] = ParametersSha256
                },
                ["runnerId"] = "runner-1",
                ["iteration"] = iteration,
                ["attemptId"] = "attempt-1",
                ["invocationId"] = "invocation-1",
                ["externalRun"] = "ext-run-1",
                ["externalAttempt"] = "ext-attempt-1",
                ["executionId"] = executionId,
                ["activationId"] = activationId,
                ["assertion"] = new JsonObject { ["status"] = status, ["failures"] = new JsonArray() },
                ["fitSharp"] = new JsonObject { ["exitKnown"] = true, ["exitCode"] = 0 },
                ["process"] = GoodCompletion(),
                ["reads"] = reads,
                ["evidence"] = new JsonArray()
            };
        }

        private static JsonObject Occurrence(string occurrenceId, string testName, string variantId, string status,
            string iteration, string executionId, string activationId, JsonArray reads)
        {
            return Occurrence(occurrenceId, (JsonNode)testName, variantId, status, iteration, executionId,
                activationId, reads);
        }

        private static JsonNode TagNode(string base64)
        {
            return new JsonObject { ["encoding"] = "utf16le-base64", ["data"] = base64 };
        }

        private static JsonObject Read(string path, string sha256)
        {
            return new JsonObject { ["path"] = path, ["sha256"] = sha256, ["completion"] = GoodCompletion() };
        }

        private static JsonObject GoodCompletion()
        {
            return new JsonObject
            {
                ["normalCompletion"] = true,
                ["exitKnown"] = true,
                ["exitCode"] = 0,
                ["timedOut"] = false,
                ["forcedCleanup"] = false,
                ["cleanupConfirmed"] = true,
                ["liveMembers"] = "0",
                ["launcherConsoleAttached"] = true
            };
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The ReviewOutput V2 unassigned-diagnostics and timeline shape.
        //◇   Fact:       HTTP diagnostics can be sibling records without a fabricated command.
        private static JsonObject RowsEnvelope(string executionId, string activationId, JsonArray diagnostics,
            string wrongBindingExecutionId = null, int schemaVersion = 2)
        {
            JsonObject unassigned = new JsonObject
            {
                ["identity"] = "diag-1",
                ["session"] = null,
                ["diagnostics"] = diagnostics,
                ["collection"] = null,
                ["received"] = "0",
                ["dropped"] = "0",
                ["droppedBytes"] = "0",
                ["countsExact"] = true,
                ["callbacksActing"] = 0,
                ["observed"] = null
            };
            JsonObject timelineEntry = new JsonObject
            {
                ["position"] = "0",
                ["stream"] = "Evidence",
                ["command"] = null,
                ["lifecycle"] = null,
                ["terminal"] = null,
                ["diagnostics"] = unassigned
            };
            return new JsonObject
            {
                ["schema"] = "mega.offline-review",
                ["schemaVersion"] = schemaVersion,
                ["view"] = "rows",
                ["request"] = new JsonObject
                {
                    ["binding"] = new JsonObject
                    {
                        ["root"] = new JsonObject { ["identity"] = "root-constructed" },
                        ["executionId"] = wrongBindingExecutionId ?? executionId,
                        ["activationId"] = activationId
                    }
                },
                ["entryExit"] = 0,
                ["answer"] = new JsonObject { ["timeline"] = new JsonArray(timelineEntry), ["gaps"] = null }
            };
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     ReviewOutput CommandFact and CommandAdmission.
        //◇   Fact:       Each phase is a command-carried entry using that phase's reference.
        private static JsonObject CommandRowsEnvelope(string executionId, string activationId,
            params JsonObject[] commandPhases)
        {
            JsonArray timeline = new JsonArray();
            foreach (JsonObject phase in commandPhases)
            {
                timeline.Add(new JsonObject
                {
                    ["position"] = "0",
                    ["stream"] = "Commands",
                    ["command"] = phase,
                    ["lifecycle"] = null,
                    ["terminal"] = null,
                    ["diagnostics"] = null
                });
            }
            return new JsonObject
            {
                ["schema"] = "mega.offline-review",
                ["schemaVersion"] = 2,
                ["view"] = "rows",
                ["request"] = new JsonObject
                {
                    ["binding"] = new JsonObject { ["root"] = new JsonObject { ["identity"] = "root-constructed" },
                        ["executionId"] = executionId, ["activationId"] = activationId }
                },
                ["entryExit"] = 0,
                ["answer"] = new JsonObject { ["timeline"] = timeline, ["gaps"] = null }
            };
        }

        private static JsonObject CommandPhase(string executionId, string admissionId, string sequence,
            string stage, JsonObject result, string uncertainty = null)
        {
            return new JsonObject
            {
                ["admission"] = new JsonObject
                {
                    ["reference"] = new JsonObject
                    {
                        ["executionId"] = executionId,
                        ["admissionId"] = admissionId,
                        ["sequence"] = sequence
                    },
                    ["meaning"] = null
                },
                ["stage"] = stage,
                ["issuance"] = null,
                ["uncertainty"] = uncertainty,
                ["result"] = result,
                ["observations"] = null
            };
        }

        private static JsonObject DiagnosticResponse(int status, bool includeStatus)
        {
            JsonObject payload = new JsonObject
            {
                ["version"] = 1,
                ["sessionId"] = "sess-1",
                ["sessionOccurrence"] = 1,
                ["windowOrdinal"] = 1,
                ["association"] = "operation",
                ["responseOrdinal"] = 1,
                ["endpoint"] = null,
                ["endpointOmittedBytes"] = 0,
                ["endpointComplete"] = false,
                ["method"] = null,
                ["methodOmittedBytes"] = 0,
                ["resourceType"] = null,
                ["resourceTypeOmittedBytes"] = 0,
                ["requestId"] = null,
                ["requestIdOmittedBytes"] = 0
            };
            if (includeStatus) payload["status"] = status;
            return new JsonObject
            {
                ["kind"] = "mega.http.response.v1",
                ["message"] = payload.ToJsonString(),
                ["omittedBytes"] = 0,
                ["observed"] = null
            };
        }

        private static JsonObject DiagnosticRaw(string kind, string message)
        {
            return new JsonObject { ["kind"] = kind, ["message"] = message };
        }

        private static string Utf16LEBase64(string raw)
        {
            byte[] bytes = new byte[raw.Length * 2];
            for (int i = 0; i < raw.Length; i++)
            {
                int unit = raw[i];
                bytes[2 * i] = (byte)(unit & 0xFF);
                bytes[2 * i + 1] = (byte)(unit >> 8);
            }
            return Convert.ToBase64String(bytes);
        }

        private static string Sha256Of(string path)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(File.ReadAllBytes(path));
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }

        private static string FlipHexDigit(string hex)
        {
            char first = hex[0];
            char flipped = first == '0' ? '1' : '0';
            return flipped + hex.Substring(1);
        }

        private static void WriteJson(string path, JsonNode node)
        {
            File.WriteAllText(path, node.ToJsonString(), new UTF8Encoding(false));
        }

        private static JsonDocument ReadJsonDocument(string path)
        {
            return JsonDocument.Parse(File.ReadAllText(path));
        }

        private static readonly string ToolScriptPath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Invoke-JenkinsEvidence.ps1");

        private static string NugetPackagesRoot()
        {
            string fromEnvironment = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
            if (!string.IsNullOrEmpty(fromEnvironment)) return fromEnvironment;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget",
                "packages");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Stage the eight restored dependencies beside the standalone tool under the case's work
        //◇               directory.
        //◇   Because:    The child resolves its pinned packages without a shared suite cache.
        private static string PrepareJsonLibraryDirectory(string work)
        {
            string root = NugetPackagesRoot();
            string destination = Path.Combine(work, "json-lib");
            if (Directory.Exists(destination)) return destination;
            Directory.CreateDirectory(destination);
            CopyPinnedAsset(root, destination, "system.text.json", "8.0.5", "net462", "System.Text.Json.dll");
            CopyPinnedAsset(root, destination, "system.text.encodings.web", "8.0.0", "net462",
                "System.Text.Encodings.Web.dll");
            CopyPinnedAsset(root, destination, "microsoft.bcl.asyncinterfaces", "8.0.0", "net462",
                "Microsoft.Bcl.AsyncInterfaces.dll");
            CopyPinnedAsset(root, destination, "system.memory", "4.5.5", "net461", "System.Memory.dll");
            CopyPinnedAsset(root, destination, "system.buffers", "4.5.1", "net461", "System.Buffers.dll");
            CopyPinnedAsset(root, destination, "system.threading.tasks.extensions", "4.5.4", "net461",
                "System.Threading.Tasks.Extensions.dll");
            CopyPinnedAsset(root, destination, "system.numerics.vectors", "4.5.0", "net46",
                "System.Numerics.Vectors.dll");
            CopyPinnedAsset(root, destination, "system.runtime.compilerservices.unsafe", "6.0.0", "net461",
                "System.Runtime.CompilerServices.Unsafe.dll");
            return destination;
        }

        private static void CopyPinnedAsset(string nugetRoot, string destination, string packageId, string version,
            string targetFramework, string fileName)
        {
            string source = Path.Combine(nugetRoot, packageId, version, "lib", targetFramework, fileName);
            File.Copy(source, Path.Combine(destination, fileName), true);
        }

        private static string LocateUnsafeCompatibilityFile()
        {
            return Path.Combine(NugetPackagesRoot(), "system.runtime.compilerservices.unsafe", "4.5.3", "lib",
                "net461", "System.Runtime.CompilerServices.Unsafe.dll");
        }
    }
}
