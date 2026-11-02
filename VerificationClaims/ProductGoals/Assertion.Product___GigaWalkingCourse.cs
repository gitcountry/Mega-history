//◆ Declares owed real GIGA completion against independent pinned-wiki business truth.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: Independent oracle truth avoids duplicating verdicts inside the driver.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Xunit;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    public sealed class GigaWalkingCourseProductTest
    {
        private const string GigaCheckoutRoot = @"D:\GW\gp-9213177";
        private const string GigaLauncherRelativePath = @"scripts\giga-fitnesse-vs1.ps1";

        //◆ The pinned external-runner contract bounds GIGA's own child at200000ms; this outer watchdog
        //◇  additionally covers PowerShell/node startup and the launcher's own oracle finalization/cleanup, which run
        //◇  outside that inner bound.
        private const int LauncherBoundMs = 300000;

        //◆ Independent pinned-wiki truth, all business rows and sealed final state must hold. Timing idles remain
        //◆ assumptions.
        [Fact]
        public void GigaDrivenWalkingCourse_PassesEveryTranscribedRowAndReleasesSucceeded_AndTheSealedGigaRecordShowsTheCompletedFinalState()
        {
            string script = Path.Combine(GigaCheckoutRoot, GigaLauncherRelativePath);
            Assert.True(File.Exists(script), "the pinned GIGA checkout has no VS1 walking launcher: " + script);
            string runner = FixtureEntryCase.ExecutablePath;
            Assert.True(File.Exists(runner), "this test executable is not built beside its own assembly: " + runner);
            string powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                "WindowsPowerShell", "v1.0", "powershell.exe");
            Assert.True(File.Exists(powershell), "the fixed PowerShell route is unavailable: " + powershell);

            string runIdentity = "giga-acc-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string temp = Path.GetTempPath().TrimEnd('\\');
            string caseRoot = Path.Combine(temp, "mega-giga-" + runIdentity);
            string oracleRecordPath = Path.Combine(temp, "giga-vs1-oracle-" + runIdentity + ".json");
            int port = 20000 + (int)((uint)runIdentity.GetHashCode() % 20000);

            string line = Quoted(powershell) + " -NoProfile -ExecutionPolicy Bypass -File " + Quoted(script) +
                " -RunnerMode external -ExternalRunnerPath " + Quoted(runner) +
                " -Profile walking-green -RunIdentity " + Quoted(runIdentity) +
                " -OracleRecordPath " + Quoted(oracleRecordPath) +
                " -GigaRuntimeCoordinate " + Quoted(GigaWalkingTruth.RuntimeCoordinate) +
                " -GigaPort " + port.ToString(CultureInfo.InvariantCulture);
            string stdoutPath = Path.Combine(temp, "giga-launcher-" + runIdentity + ".out");
            string stderrPath = Path.Combine(temp, "giga-launcher-" + runIdentity + ".err");
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(line, GigaCheckoutRoot, LauncherEnvironment(),
                stdoutPath, stderrPath, LauncherBoundMs);
            string stdout = File.Exists(stdoutPath) ? File.ReadAllText(stdoutPath) : "";
            string stderr = File.Exists(stderrPath) ? File.ReadAllText(stderrPath) : "";

            Assert.True(launch.NormalCompletion,
                "the GIGA launcher did not cleanly complete and release every owned process: " + launch.Describe() +
                " stdout=[" + stdout + "] stderr=[" + stderr + "]");
            Assert.Equal(0, launch.ExitCode);
            Assert.Contains("GIGA_READY", stdout);
            Assert.Contains(
                "GIGA_FITNESSE_VS1_PASS profile=walking-green runIdentity=" + runIdentity +
                " runnerMode=external cleanup=complete", stdout);

            Assert.True(File.Exists(oracleRecordPath), "the sealed GIGA oracle record was not published: " + stdout);
            AssertSealedOracleRecord(oracleRecordPath, runIdentity);

            CourseTranscript transcript = CourseTranscript.Read(caseRoot);
            string publicationParentPath = Path.Combine(caseRoot, GigaWalkingCourse.PublicationParentFile);
            string publicationParent = File.Exists(publicationParentPath) ? File.ReadAllText(publicationParentPath).Trim() : null;
            try
            {
                Assert.True(transcript.Truth("launch-complete"), "the owned Slim envelope did not cleanly complete");
                Assert.True(transcript.Truth("drained"), "an owned process remained after the driven course");
                Assert.Equal("complete", transcript.End);

                CourseScript expected = GigaWalkingCourse.Script(
                    "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/vs1/walking" +
                    GigaWalkingCourse.ApplicationQuery(runIdentity), runIdentity);
                Assert.Equal(expected.Calls, transcript.Answers.Count);
                //◆ Every authored row of this script contracts exactly LineStatus.Passed with a null detail
                //◇  message (no WaitCondition row here authors wait-kind "Neutral"), which FitSharpVocabulary.Answer
                //◇  renders as the literal wire text "Passed: " (status + ": " + ""); a weaker not-an-exception check
                //◇  would also pass an empty or null future answer, so the exact literal is asserted instead.
                for (int row = 1; row <= expected.Rows.Count; row++)
                {
                    string answer = transcript.Answers[row + 1];
                    Assert.True("Passed: " == answer,
                        "authored row " + row.ToString(CultureInfo.InvariantCulture) +
                        " (" + string.Join("\t", expected.Rows[row - 1]) + ") did not answer the literal 'Passed: ': " + answer);
                }
                string endExecutionAnswer = transcript.Answers[expected.Rows.Count + 2];
                Assert.Equal("Released: Succeeded", endExecutionAnswer);
                //◆ Dispose returns void; the Slim wire marks a void member's answer with the fixed literal
                //◇  "/__VOID__/" (shared with Assertion.Product___RuntimeCommandStartup.cs's own Dispose check), never
                //◇  inferred from a clean exit code.
                string disposeAnswer = transcript.Answers[expected.Rows.Count + 3];
                Assert.Equal("/__VOID__/", disposeAnswer);

                bool sawBrowser = false;
                foreach (string image in transcript.MemberImages)
                    if (image != null && image.IndexOf("chrome.exe", StringComparison.OrdinalIgnoreCase) >= 0) sawBrowser = true;
                Assert.True(sawBrowser, "no owned Chromium member was ever observed during the course");

                string[] execution = transcript.Execution;
                Assert.NotNull(execution);
                AssertRowsCompleteness(caseRoot, expected);
                AssertOverviewPublication(caseRoot, execution[0], execution[1]);
                AssertFinalWait(transcript);
            }
            finally
            {
                //◆ RULING65: this short process-owned publication parent is this Fact's own to reclaim; the
                //◇  case root's remaining diagnostic files (transcript, review reads) stay for independent inspection.
                if (publicationParent != null && Directory.Exists(publicationParent))
                {
                    try { Directory.Delete(publicationParent, true); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        //◆ Cross-checks the public rows review surface against the same 39 authored commands/targets the
        //◆ driver transcribed from the pinned wiki, independently of the raw Slim answers above; a truncated or
        //◆ still-Partial public page, or a missing/duplicate authored command, fails here.
        //◇ Dependency gate (unadopted in this base): Root Recovery22/Record25 are not yet integrated, so a public
        //◇ review read that depends on their finalization/publication convergence can legitimately stay red here
        //◇ until that work lands; this Fact must not be weakened to tolerate it silently.
        private static void AssertRowsCompleteness(string caseRoot, CourseScript expected)
        {
            string rowsPath = Path.Combine(caseRoot, GigaWalkingCourse.RowsRead);
            Assert.True(File.Exists(rowsPath), "the shipping rows review read was never retained");
            string[] pages = File.ReadAllText(rowsPath).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.True(pages.Length > 0, "the shipping rows review read is empty");
            var documents = new List<JsonDocument>();
            try
            {
                var commands = new List<JsonElement>();
                string lastStatus = null;
                foreach (string page in pages)
                {
                    JsonDocument document = JsonDocument.Parse(page);
                    documents.Add(document);
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    lastStatus = answer.GetProperty("status").GetString();
                    foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
                    {
                        JsonElement commandElement;
                        if (!entry.TryGetProperty("command", out commandElement) || commandElement.ValueKind == JsonValueKind.Null) continue;
                        JsonElement resultElement;
                        if (!commandElement.TryGetProperty("result", out resultElement) || resultElement.ValueKind == JsonValueKind.Null) continue;
                        commands.Add(commandElement);
                    }
                }
                Assert.True(lastStatus == "Found", "the public rows read never reached a complete (non-Partial) page: " + lastStatus);
                Assert.Equal(expected.Rows.Count, commands.Count);
                for (int i = 0; i < expected.Rows.Count; i++)
                {
                    JsonElement meaning = commands[i].GetProperty("admission").GetProperty("meaning");
                    Assert.Equal(expected.Rows[i][0], meaning.GetProperty("originalCommand").GetString());
                    Assert.Equal(expected.Rows[i][1], meaning.GetProperty("originalTarget").GetString());
                    Assert.Equal("Succeeded", commands[i].GetProperty("result").GetProperty("kind").GetString());
                }
            }
            finally
            {
                foreach (JsonDocument document in documents) document.Dispose();
            }
        }

        //◆ Mega's own sealed artifact publication, distinct from GIGA's business-side oracle: a local
        //◆ publication must show Verified standing with its original binding, and a configured one too whenever
        //◆ the overview actually names one.
        private static void AssertOverviewPublication(string caseRoot, string executionId, string activationId)
        {
            string overviewPath = Path.Combine(caseRoot, GigaWalkingCourse.OverviewRead);
            Assert.True(File.Exists(overviewPath), "the shipping overview review read was never retained");
            string overviewText = File.ReadAllText(overviewPath);
            Assert.False(string.IsNullOrEmpty(overviewText), "the shipping overview review read is empty");
            using (JsonDocument document = JsonDocument.Parse(overviewText))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                string status = answer.GetProperty("status").GetString();
                Assert.True(status == "Found" || status == "Partial", "overview status: " + status);
                JsonElement overview = answer.GetProperty("overview");

                JsonElement local = overview.GetProperty("localPublication");
                Assert.NotEqual(JsonValueKind.Null, local.ValueKind);
                Assert.Equal("Verified", local.GetProperty("standing").GetString());
                JsonElement localBinding = local.GetProperty("commands").GetProperty("binding");
                Assert.Equal(executionId, localBinding.GetProperty("executionId").GetString());
                Assert.Equal(activationId, localBinding.GetProperty("activationId").GetString());

                JsonElement configured;
                if (overview.TryGetProperty("configuredPublication", out configured) && configured.ValueKind != JsonValueKind.Null)
                    Assert.Equal("Verified", configured.GetProperty("standing").GetString());
            }
        }

        //◆ The real --mega-final-wait invocation over the same execution/activation, proving accepted
        //◆ source and verified local final review (COMMAND-LINE.md exit 0), not merely a GIGA-side COMPLETED claim.
        private static void AssertFinalWait(CourseTranscript transcript)
        {
            Assert.True(transcript.Truth("final-wait-complete"), "the shipping final-wait process did not cleanly complete");
            Assert.Equal("0", transcript.Token("final-wait-exit"));
            Assert.False(string.IsNullOrEmpty(transcript.FinalWaitText), "the final-wait report file was never written");
        }

        private static void AssertSealedOracleRecord(string oracleRecordPath, string runIdentity)
        {
            using (JsonDocument document = JsonDocument.Parse(File.ReadAllText(oracleRecordPath)))
            {
                JsonElement root = document.RootElement;
                Assert.Equal("giga-independent-oracle/v1", root.GetProperty("schemaVersion").GetString());
                Assert.Equal(runIdentity, root.GetProperty("runIdentity").GetString());
                Assert.Equal(GigaWalkingTruth.RuntimeCoordinate, root.GetProperty("gigaRepositoryCoordinate").GetString());
                Assert.Equal("COMPLETED", root.GetProperty("terminalDisposition").GetString());
                Assert.Equal("COMPLETE", root.GetProperty("completeness").GetProperty("status").GetString());

                JsonElement scenario = root.GetProperty("scenario");
                Assert.Equal(GigaWalkingTruth.ScenarioId, scenario.GetProperty("id").GetString());
                Assert.Equal(int.Parse(GigaWalkingTruth.ScenarioVersion, CultureInfo.InvariantCulture),
                    scenario.GetProperty("version").GetInt32());
                Assert.Equal(GigaWalkingTruth.RuntimeProfile, scenario.GetProperty("profile").GetString());

                JsonElement correlation = root.GetProperty("correlation");
                Assert.Equal(runIdentity, correlation.GetProperty("runIdentity").GetString());
                Assert.Equal(GigaWalkingTruth.ScenarioId, correlation.GetProperty("scenarioId").GetString());
                Assert.Equal(GigaWalkingTruth.RuntimeProfile, correlation.GetProperty("profile").GetString());
                Assert.Equal(GigaWalkingTruth.RuntimeCoordinate,
                    correlation.GetProperty("gigaRepositoryCoordinate").GetString());

                JsonElement finalState = root.GetProperty("finalGigaState");
                foreach (KeyValuePair<string, string> field in GigaWalkingTruth.FinalState())
                    Assert.Equal(field.Value, finalState.GetProperty(field.Key).GetRawText());
            }
        }

        //◆ The fixed minimal environment GIGA's own external-runner supervisor already forwards to every
        //◆ child it starts (ChildEnvironmentNames in giga-fitnesse-vs1.ps1); PowerShell/node need the same set to
        //◆ start GIGA itself, and nothing more of this host's environment is admitted.
        private static Dictionary<string, string> LauncherEnvironment()
        {
            string[] names =
            {
                "APPDATA", "COMSPEC", "LOCALAPPDATA", "PATH", "PATHEXT", "PLAYWRIGHT_BROWSERS_PATH",
                "PROGRAMDATA", "PROGRAMFILES", "PROGRAMFILES(X86)", "PROGRAMW6432",
                "SYSTEMDRIVE", "SYSTEMROOT", "TEMP", "TMP", "USERPROFILE", "WINDIR",
            };
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in names)
            {
                string value = Environment.GetEnvironmentVariable(name);
                if (value != null) environment[name] = value;
            }
            Assert.True(environment.ContainsKey("SystemRoot"), "the bounded launcher environment requires SystemRoot");
            Assert.True(environment.ContainsKey("PATH"), "the bounded launcher environment requires PATH");
            Assert.True(environment.ContainsKey("TEMP") || environment.ContainsKey("TMP"),
                "the bounded launcher environment requires TEMP or TMP");
            return environment;
        }

        //◆ The standard Windows argument quoting that CommandLineToArgvW and the CLR invert exactly.
        private static string Quoted(string argument)
        {
            if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return argument;
            var text = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in argument)
            {
                if (c == '\\') { slashes++; continue; }
                text.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
                slashes = 0;
                text.Append(c);
            }
            return text.Append('\\', slashes * 2).Append('"').ToString();
        }
    }
}
