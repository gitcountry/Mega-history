//◆ Declares real GIGA completion: a green control, plus a soft course with an intended video failure.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: independent oracle truth avoids duplicating verdicts inside the driver.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.ProductGoals
{
    public sealed class GigaWalkingCourseProductTest
    {
        //◆ Test-side laptop portability only: an explicit override lets a different machine point at its own
        //◆  pinned GIGA checkout; the default fallback is the existing checkout path, unchanged when unset.
        //◆  Nothing downstream reads this variable's name, so it is not forwarded into LauncherEnvironment.
        private static readonly string GigaCheckoutRoot =
            Environment.GetEnvironmentVariable("GIGA_CHECKOUT_ROOT") ?? @"D:\GW\gp-9213177";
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
            AssertSealedOracleRecord(oracleRecordPath, runIdentity, GigaWalkingTruth.RuntimeProfile);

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
                Assert.Contains(endExecutionAnswer, new[] { "Released: Succeeded", "Released: outcome unknown" });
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
                AssertOverviewPublication(caseRoot, execution[0], execution[1], "Succeeded");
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

        //◆ The one-based row within GigaWalkingCourse.SoftScript's own fixed authored order (never computed,
        //◆  so a reordering there must deliberately update this too): the one real business-failing
        //◆  WaitCondition -- the save already positively established committed, but the real confirmation
        //◆  literal never arrives for this profile.
        private const int SoftConfirmationWaitRow = 25;
        //◆ A margin below that row's own 60000ms operation budget, tolerating observation jitter while still
        //◆  ruling out an instant return or a padded/fake span. Shared by the real-elapsed clock check and
        //◆  the job's own recorded window-extent check below.
        private const double SoftConfirmationFloorMs = 55000;
        private const int SourcePinBoundMs = 10000;

        //◆ Writes/preserves every actual public row, overview, resource series and qualified video below,
        //◆  then fails specifically on the one real business gap: the walking-soft profile never produces the
        //◆  real Quick Entry confirmation. Every assertion before the last one is a prerequisite; a failure
        //◆  there is a distinct defect, never this course's own intended red.
        [Fact]
        public void GigaDrivenWalkingSoftCourse_CapturesTheRequiredFailureVideoAcrossTheContinuedMissingConfirmation_ThenFailsOnTheRealQuickEntryConfirmation()
        {
            string script = Path.Combine(GigaCheckoutRoot, GigaLauncherRelativePath);
            Assert.True(File.Exists(script), "the pinned GIGA checkout has no VS1 walking launcher: " + script);
            string runner = FixtureEntryCase.ExecutablePath;
            Assert.True(File.Exists(runner), "this test executable is not built beside its own assembly: " + runner);
            string powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                "WindowsPowerShell", "v1.0", "powershell.exe");
            Assert.True(File.Exists(powershell), "the fixed PowerShell route is unavailable: " + powershell);
            AssertCheckoutPinned();

            string runIdentity = "giga-sft-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string temp = Path.GetTempPath().TrimEnd('\\');
            string caseRoot = Path.Combine(temp, "mega-giga-" + runIdentity);
            string oracleRecordPath = Path.Combine(temp, "giga-vs1-oracle-" + runIdentity + ".json");
            int port = 20000 + (int)((uint)runIdentity.GetHashCode() % 20000);

            string line = Quoted(powershell) + " -NoProfile -ExecutionPolicy Bypass -File " + Quoted(script) +
                " -RunnerMode external -ExternalRunnerPath " + Quoted(runner) +
                " -Profile walking-soft -RunIdentity " + Quoted(runIdentity) +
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
                "GIGA_FITNESSE_VS1_PASS profile=walking-soft runIdentity=" + runIdentity +
                " runnerMode=external cleanup=complete", stdout);

            Assert.True(File.Exists(oracleRecordPath), "the sealed GIGA oracle record was not published: " + stdout);
            AssertSealedOracleRecord(oracleRecordPath, runIdentity, GigaWalkingTruth.SoftRuntimeProfile);

            CourseTranscript transcript = CourseTranscript.Read(caseRoot);
            string publicationParentPath = Path.Combine(caseRoot, GigaWalkingCourse.PublicationParentFile);
            string publicationParent = File.Exists(publicationParentPath) ? File.ReadAllText(publicationParentPath).Trim() : null;
            try
            {
                Assert.True(transcript.Truth("launch-complete"), "the owned Slim envelope did not cleanly complete");
                Assert.True(transcript.Truth("drained"), "an owned process remained after the driven course");
                Assert.Equal("complete", transcript.End);

                CourseScript expected = GigaWalkingCourse.SoftScript(
                    "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/vs1/walking" +
                    GigaWalkingCourse.SoftApplicationQuery(runIdentity), runIdentity);
                Assert.Equal(expected.Calls, transcript.Answers.Count);

                AssertRowsCompleteness(caseRoot, expected, SoftExpectedResultKind);

                string[] execution = transcript.Execution;
                Assert.NotNull(execution);
                AssertOverviewPublication(caseRoot, execution[0], execution[1], "Failed");
                AssertFinalWait(transcript);
                AssertSoftVideoAndCleanup(caseRoot, execution[0]);
                AssertPublishedSeries(caseRoot, execution[0], execution[1]);

                string[] rawReport = File.ReadAllLines(Path.Combine(caseRoot, GigaWalkingCourse.RawReport));
                DriverClockReading waitStart = DriverClockObservation.Read(rawReport, "soft-confirmation-wait-start");
                DriverClockReading waitElapsed = DriverClockObservation.Read(rawReport, "soft-confirmation-wait-elapsed");
                double confirmationWaitMs = DriverClockObservation.MillisecondsBetween(waitStart, waitElapsed);
                Assert.True(confirmationWaitMs >= SoftConfirmationFloorMs,
                    "the real confirmation WaitCondition elapsed only " + confirmationWaitMs
                        + " ms, not a genuine ~60000ms poll");

                string endExecutionAnswer = transcript.Answers[expected.Rows.Count + 2];
                Assert.Contains(endExecutionAnswer, new[] { "Released: Failed", "Released: outcome unknown" });
                //◆ Dispose returns void; the Slim wire marks a void member's answer with the fixed literal
                //◇  "/__VOID__/", never inferred from a clean exit code.
                string disposeAnswer = transcript.Answers[expected.Rows.Count + 3];
                Assert.Equal("/__VOID__/", disposeAnswer);

                bool sawBrowser = false;
                foreach (string image in transcript.MemberImages)
                    if (image != null && image.IndexOf("chrome.exe", StringComparison.OrdinalIgnoreCase) >= 0) sawBrowser = true;
                Assert.True(sawBrowser, "no owned Chromium member was ever observed during the course");

                //◆ Both bases this ordinal is read under -- Answers[SoftConfirmationWaitRow + 1] here and
                //◇  SoftExpectedResultKind's zeroBasedRow + 1 == SoftConfirmationWaitRow above -- name the one
                //◇  row SoftScript actually authored at that position: confirmed here against the public rows
                //◇  record's own real command/target, not assumed from the constant alone.
                Assert.Equal("WaitCondition", expected.Rows[SoftConfirmationWaitRow - 1][0]);
                Assert.Contains("save-toast", expected.Rows[SoftConfirmationWaitRow - 1][1]);

                //◆ The one deliberately isolated business assertion: every prerequisite above already held
                //◇  (artifacts written and preserved, video qualified, resources complete, cleanup done, the
                //◇  script continued healthily to a normal release), so this is the real, exact failure -- the
                //◇  walking-soft profile never produces the real Quick Entry confirmation. The exact literal is
                //◇  asserted, not a prefix: AuthoredLineExecution.Message answers null for a Succeeded result
                //◇  (never Unobservable here), so FitSharpVocabulary.Answer's "status + ': ' + (Message ?? '')"
                //◇  renders precisely "Passed: " with no trailing payload -- exactly what the existing green
                //◇  Fact's own successful WaitCondition row already asserts via this same literal, above.
                string confirmationAnswer = transcript.Answers[SoftConfirmationWaitRow + 1];
                Assert.True("Passed: " == confirmationAnswer,
                    "the real Quick Entry confirmation ('" + GigaWalkingTruth.Toast + "') was required but the"
                        + " walking-soft profile never produces it; actual row answer: " + confirmationAnswer);
            }
            finally
            {
                if (publicationParent != null && Directory.Exists(publicationParent))
                {
                    try { Directory.Delete(publicationParent, true); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        //◆ Closes the author-owed source pin: the selected checkout's own actual git HEAD, read through a
        //◆  bounded owned process (never an unhashed self-echo of the constant), and both pinned wikis' own
        //◆  actual SHA-256, read directly off disk.
        private static void AssertCheckoutPinned()
        {
            string headOut = Path.Combine(Path.GetTempPath().TrimEnd('\\'), "giga-pin-head-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".out");
            string headErr = headOut + ".err";
            JobLaunchResult headLaunch = JobLaunch.RunWithEnvironment("git rev-parse HEAD", GigaCheckoutRoot,
                LauncherEnvironment(), headOut, headErr, SourcePinBoundMs);
            string headOutput = File.Exists(headOut) ? File.ReadAllText(headOut).Trim() : "";
            Assert.True(headLaunch.NormalCompletion && headLaunch.ExitCode == 0,
                "could not read the pinned GIGA checkout's own git HEAD: " + headLaunch.Describe());
            Assert.Equal(GigaWalkingTruth.CheckoutCoordinate, headOutput);

            AssertWikiPinned(GigaWalkingTruth.Wiki, GigaWalkingTruth.WikiSha256);
            AssertWikiPinned(GigaWalkingTruth.SoftWiki, GigaWalkingTruth.SoftWikiSha256);
        }

        private static void AssertWikiPinned(string relativePath, string expectedSha256)
        {
            string path = Path.Combine(GigaCheckoutRoot, relativePath);
            Assert.True(File.Exists(path), "the pinned GIGA checkout has no " + relativePath + ": " + path);
            using (SHA256 hash = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] digest = hash.ComputeHash(stream);
                var hex = new StringBuilder(digest.Length * 2);
                foreach (byte b in digest) hex.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                Assert.Equal(expectedSha256, hex.ToString());
            }
        }

        //◆ The public resource series CaptureLifecycle starts unconditionally on every run: a separate
        //◆  "--mega-review series" read from "--mega-review rows", retained by GigaWalkingCourse the same
        //◆  bounded paged way. Asserts real published sample(s), the answer's own source binding, and
        //◆  complete paging (terminal Found/fault None); an intermediate page may legitimately stay
        //◆  Partial/Capacity. Clock-domain-unsupported measurements and gaps are not claimed absent -- only
        //◆  that at least one real sample was published -- and no CPU-share value or threshold is asserted.
        private static void AssertPublishedSeries(string caseRoot, string execution, string activation)
        {
            string seriesPath = Path.Combine(caseRoot, GigaWalkingCourse.SeriesRead);
            Assert.True(File.Exists(seriesPath), "the shipping series review read was never retained");
            string[] pages = File.ReadAllText(seriesPath).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.True(pages.Length > 0, "the shipping series review read is empty");
            int sampleCount = 0;
            string lastStatus = null;
            foreach (string page in pages)
            {
                using (JsonDocument document = JsonDocument.Parse(page))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    lastStatus = answer.GetProperty("status").GetString();
                    string fault = answer.GetProperty("fault").GetString();
                    JsonElement afterElement = answer.GetProperty("after");
                    bool terminal = afterElement.ValueKind == JsonValueKind.Null;
                    Assert.True((lastStatus == "Found" && fault == "None") || (!terminal && lastStatus == "Partial" && fault == "Capacity"),
                        "an unexpected series page status/fault: " + lastStatus + "/" + fault);
                    JsonElement binding = answer.GetProperty("source").GetProperty("evidence").GetProperty("binding");
                    Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                    Assert.Equal(activation, binding.GetProperty("activationId").GetString());
                    sampleCount += answer.GetProperty("samples").GetArrayLength();
                }
            }
            Assert.True("Found" == lastStatus, "the public series read never reached a complete (non-Partial) page: " + lastStatus);
            Assert.True(sampleCount >= 1, "no resource sample was ever published for this execution");
        }

        //◆ "WaitExpired" for the one real confirmation WaitCondition (its own underlying objective result,
        //◆  whatever its ContinuationPermitted LineStatus renders as on the wire); "Succeeded" for every
        //◆  ordinary row, including every other Neutral readiness wait that actually meets its condition.
        private static string SoftExpectedResultKind(int zeroBasedRow)
        {
            return zeroBasedRow + 1 == SoftConfirmationWaitRow ? "WaitExpired" : "Succeeded";
        }

        //◆ The one required video job/output this course's own ContinuedFailure trigger produces, read from
        //◆  every already-retained rows page (never just the first): jobs/triggers/index may each fold as
        //◆  null on a page that answered none, concatenated where present and deduplicated by jobId.
        //◆  Checks the production qualifier's own recorded rule, the retained bytes' own recomputed hash,
        //◆  frame/window/trigger membership and post-completion reclamation. No MP4 box parsing is added.
        private static void AssertSoftVideoAndCleanup(string caseRoot, string execution)
        {
            string rowsPath = Path.Combine(caseRoot, GigaWalkingCourse.RowsRead);
            string[] pages = File.ReadAllText(rowsPath).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.True(pages.Length > 0, "the shipping rows review read is empty");

            var documents = new List<JsonDocument>();
            try
            {
                var jobsById = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                var outputs = new List<JsonElement>();
                var inputs = new List<JsonElement>();
                var stills = new List<JsonElement>();
                var continuedFailureTriggers = new List<JsonElement>();
                string lastStatus = null;
                bool gapsEstablished = false;
                foreach (string page in pages)
                {
                    JsonDocument document = JsonDocument.Parse(page);
                    documents.Add(document);
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    lastStatus = answer.GetProperty("status").GetString();

                    //◇ A page may fold a given array as null (not this page's question) rather than [];
                    //◇  only an actual array is ever walked.
                    foreach (JsonElement entry in Folded(answer, "jobs"))
                    {
                        string entryJobId = entry.GetProperty("job").GetProperty("jobId").GetString();
                        JsonElement earlier;
                        if (jobsById.TryGetValue(entryJobId, out earlier))
                            Assert.Equal(earlier.GetProperty("progress").GetRawText(), entry.GetProperty("progress").GetRawText());
                        else jobsById[entryJobId] = entry;
                    }
                    outputs.AddRange(Roles(answer, "VideoOutput"));
                    inputs.AddRange(Roles(answer, "VideoInput"));
                    stills.AddRange(Roles(answer, "AdmittedStill"));
                    foreach (JsonElement entryTrigger in Folded(answer, "triggers"))
                        if (entryTrigger.GetProperty("class").GetString() == "ContinuedFailure") continuedFailureTriggers.Add(entryTrigger);
                    if (answer.GetProperty("gaps").ValueKind == JsonValueKind.Array) gapsEstablished = true;
                }
                //◆ Established honestly over the complete read, never forced from a page where gaps was
                //◇  simply not this page's question: a real gap is not claimed impossible, only answered.
                Assert.True(gapsEstablished, "gaps was never established (non-null) on any retained page");
                //◆ The last retained page's own status is the terminal completeness signal here, matching
                //◇  AssertRowsCompleteness's own law: an earlier page may answer Found while still carrying a
                //◇  non-null "after" (more pages follow), so "after == null" alone is never the completeness
                //◇  check.
                Assert.True("Found" == lastStatus, "the public rows read never reached a complete (non-Partial) page: " + lastStatus);

                Assert.Equal(1, jobsById.Count);
                JsonElement job = default;
                foreach (JsonElement entry in jobsById.Values) job = entry;
                JsonElement progress = job.GetProperty("progress");
                Assert.NotEqual(JsonValueKind.Null, progress.ValueKind);
                Assert.Equal("Completed", progress.GetProperty("standing").GetString());
                JsonElement output = progress.GetProperty("output");
                Assert.NotEqual(JsonValueKind.Null, output.ValueKind);
                string jobId = job.GetProperty("job").GetProperty("jobId").GetString();
                Assert.False(string.IsNullOrEmpty(jobId));
                var ownedWindows = new List<string>();
                foreach (JsonElement windowId in job.GetProperty("job").GetProperty("windowIds").EnumerateArray())
                    ownedWindows.Add(windowId.GetString());
                Assert.Equal(1, ownedWindows.Count);

                Assert.Equal(1, continuedFailureTriggers.Count);
                JsonElement trigger = continuedFailureTriggers[0];
                Assert.Equal(SoftConfirmationWaitRow.ToString(CultureInfo.InvariantCulture),
                    trigger.GetProperty("command").GetProperty("sequence").GetString());

                Assert.Equal(1, outputs.Count);
                JsonElement artifact = outputs[0].GetProperty("artifact");
                Assert.NotEqual(JsonValueKind.Null, artifact.ValueKind);
                Assert.Equal(jobId, artifact.GetProperty("jobId").GetString());
                Assert.Equal(RepresentationRules.Mp4V1RuleId, artifact.GetProperty("qualificationRule").GetString());
                string relativePath = artifact.GetProperty("relativePath").GetString();
                string length = artifact.GetProperty("content").GetProperty("length").GetString();
                string sha256 = artifact.GetProperty("content").GetProperty("sha256").GetString();
                Assert.False(string.IsNullOrEmpty(sha256));
                string produced = Path.Combine(caseRoot, "data", execution.ToLowerInvariant(),
                    relativePath.Replace('/', '\\'));
                Assert.True(File.Exists(produced), "the execution-relative artifact names no file: " + produced);
                byte[] bytes = File.ReadAllBytes(produced);
                Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture), length);
                Assert.True(bytes.Length > 12, "the encoded output is too small to carry a container: " + produced);
                Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));
                string recomputedSha256;
                using (SHA256 hash = SHA256.Create())
                {
                    byte[] digest = hash.ComputeHash(bytes);
                    var hex = new StringBuilder(digest.Length * 2);
                    foreach (byte b in digest) hex.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                    recomputedSha256 = hex.ToString();
                }
                Assert.Equal(sha256, recomputedSha256);

                //◆ Retained beside the transcript (never deleted by this Fact's own publicationParent
                //◇  cleanup) so an independent reviewer can inspect the exact qualified bytes and confirm
                //◇  this recorded hash/relative-path binding after this run ends.
                File.Copy(produced, Path.Combine(caseRoot, "soft-failure-video.mp4"), true);
                File.WriteAllText(Path.Combine(caseRoot, "soft-failure-video.sha256.txt"),
                    recomputedSha256 + "  " + relativePath + "\n", new UTF8Encoding(false));

                //◇ CDP emits screen changes; source-frame density doesn't measure window duration.
                //◆ Check the recorded window extent separately from the actual MP4 playback.
                JsonElement jobDescriptor = job.GetProperty("job");
                string jobClockDomain = jobDescriptor.GetProperty("clockDomain").GetString();
                long firstTick = long.Parse(jobDescriptor.GetProperty("firstTick").GetString(), CultureInfo.InvariantCulture);
                long lastTick = long.Parse(jobDescriptor.GetProperty("lastTick").GetString(), CultureInfo.InvariantCulture);
                double jobExtentMs = (lastTick - firstTick) / (double)TimeSpan.TicksPerMillisecond;
                Assert.True(jobExtentMs >= SoftConfirmationFloorMs,
                    "the job's own recorded extent was only " + jobExtentMs + " ms, not a genuine ~60000ms+ window");

                Assert.True(inputs.Count > 0, "the accepted job named no source frame among the indexed inputs");
                var frameIdentities = new List<string>();
                foreach (JsonElement input in inputs)
                {
                    JsonElement windowIds = input.GetProperty("windowIds");
                    Assert.Equal(1, windowIds.GetArrayLength());
                    Assert.Contains(windowIds[0].GetString(), ownedWindows);
                    frameIdentities.Add(input.GetProperty("identity").GetString());
                    //◆ The same clockDomain the job's own extent is measured in -- a real cross-reference,
                    //◇  never an assumed-equal domain.
                    Assert.Equal(jobClockDomain, input.GetProperty("rawFrame").GetProperty("represented").GetProperty("clockDomain").GetString());
                }
                //◆ Every indexed source frame names a genuinely distinct identity: rules out an exact
                //◇  repeated frame, never a claim about cadence or gap-freedom by itself.
                Assert.Equal(frameIdentities.Count, new HashSet<string>(frameIdentities).Count);
                Assert.Equal(0, stills.Count);

                string frames = Path.Combine(caseRoot, "data", execution.ToLowerInvariant(), "frames");
                Assert.Empty(Directory.Exists(frames) ? Directory.GetFiles(frames, "frame-*.jpg") : new string[0]);
            }
            finally
            {
                foreach (JsonDocument document in documents) document.Dispose();
            }

            string overviewPath = Path.Combine(caseRoot, GigaWalkingCourse.OverviewRead);
            string overviewText = File.ReadAllText(overviewPath);
            Assert.False(string.IsNullOrEmpty(overviewText), "the shipping overview review read is empty");
            using (JsonDocument document = JsonDocument.Parse(overviewText))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                JsonElement readiness = answer.GetProperty("readiness");
                Assert.Equal("Published", readiness.GetProperty("kind").GetString());
                Assert.Equal(0, readiness.GetProperty("pending").GetArrayLength());
                Assert.Equal(0, readiness.GetProperty("pendingJobs").GetArrayLength());
                Assert.Equal("None", readiness.GetProperty("unavailable").GetString());
                JsonElement completeness = readiness.GetProperty("completeness");
                Assert.Equal("Complete", CompletenessItem(completeness, "ResourceSeries")
                    .GetProperty("standing").GetString());
                JsonElement videoItem = CompletenessItem(completeness, "FailureVideo");
                Assert.Equal("ContinuedFailure", videoItem.GetProperty("triggerClass").GetString());
                Assert.Equal("Complete", videoItem.GetProperty("standing").GetString());
                //◆ Exactly one ContinuedFailure trigger was ever raised: the one confirmation WaitCondition,
                //◇  never a second or absent one. ReviewOutput.JI64N emits expected/present as canonical
                //◇  quoted Int64 text (JsonValueKind.String), never a JSON number -- .GetInt64() throws here.
                Assert.Equal("1", videoItem.GetProperty("expected").GetString());
                Assert.Equal("1", videoItem.GetProperty("present").GetString());
            }
        }

        //◆ The one named completeness item of this source; absent is a real failure, not a skip.
        private static JsonElement CompletenessItem(JsonElement completeness, string source)
        {
            foreach (JsonElement item in completeness.GetProperty("items").EnumerateArray())
                if (item.GetProperty("source").GetString() == source) return item;
            Assert.True(false, "no completeness item named " + source + ": " + completeness);
            return default;
        }

        //◆ The index entries of one role, in page order; absent (null) on a page that folded none.
        private static List<JsonElement> Roles(JsonElement answer, string role)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in Folded(answer, "index"))
                if (entry.GetProperty("role").GetString() == role) found.Add(entry);
            return found;
        }

        //◆ A page-sharded array field that may legitimately be null (not this page's question) rather
        //◇  than []; a non-null, non-array value is a real schema violation, never silently skipped.
        private static JsonElement[] Folded(JsonElement answer, string field)
        {
            JsonElement value = answer.GetProperty(field);
            if (value.ValueKind == JsonValueKind.Null) return Array.Empty<JsonElement>();
            Assert.True(value.ValueKind == JsonValueKind.Array, "\"" + field + "\" was neither null nor an array: " + value.ValueKind);
            var items = new JsonElement[value.GetArrayLength()];
            int at = 0;
            foreach (JsonElement entry in value.EnumerateArray()) items[at++] = entry;
            return items;
        }

        //◆ Cross-checks the public rows review surface against the same 39 authored commands/targets the
        //◆ driver transcribed from the pinned wiki, independently of the raw Slim answers above; a truncated or
        //◆ still-Partial public page, or a missing/duplicate authored command, fails here.
        //◇ Dependency gate (unadopted in this base): Root Recovery22/Record25 are not yet integrated, so a public
        //◇ review read that depends on their finalization/publication convergence can legitimately stay red here
        //◇ until that work lands; this Fact must not be weakened to tolerate it silently.
        private static void AssertRowsCompleteness(string caseRoot, CourseScript expected)
        {
            AssertRowsCompleteness(caseRoot, expected, null);
        }

        //◆ expectedResultKind, when supplied, answers one row's own expected ObjectiveResultKind literal by
        //◆  its zero-based index (e.g. "Failed", "WaitExpired"); null for every ordinary row defaults to
        //◆  "Succeeded", exactly the green course's own unconditional expectation.
        private static void AssertRowsCompleteness(string caseRoot, CourseScript expected,
            Func<int, string> expectedResultKind)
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
                    string expectedKind = expectedResultKind == null ? "Succeeded" : expectedResultKind(i);
                    Assert.Equal(expectedKind, commands[i].GetProperty("result").GetProperty("kind").GetString());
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
        private static void AssertOverviewPublication(string caseRoot, string executionId, string activationId, string expectedTerminalOutcome)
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
                JsonElement binding = overview.GetProperty("activation").GetProperty("binding");
                Assert.Equal(executionId, binding.GetProperty("executionId").GetString());
                Assert.Equal(activationId, binding.GetProperty("activationId").GetString());
                Assert.Equal(expectedTerminalOutcome, overview.GetProperty("terminal").GetProperty("outcome").GetString());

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

        //◆ finalGigaState never carries a toast field (confirmed against the oracle writer for the green
        //◆  path), so the same literal FinalState() holds for every profile this runs against.
        private static void AssertSealedOracleRecord(string oracleRecordPath, string runIdentity, string runtimeProfile)
        {
            using (JsonDocument document = JsonDocument.Parse(File.ReadAllText(oracleRecordPath)))
            {
                JsonElement root = document.RootElement;
                Assert.Equal("giga-independent-oracle/v1", root.GetProperty("schemaVersion").GetString());
                Assert.Equal(runIdentity, root.GetProperty("runIdentity").GetString());
                Assert.Equal(GigaWalkingTruth.RuntimeCoordinate, root.GetProperty("gigaRepositoryCoordinate").GetString());
                string terminalDisposition = root.GetProperty("terminalDisposition").GetString();
                Assert.True("COMPLETED" == terminalDisposition,
                    "the sealed GIGA oracle record at " + oracleRecordPath + " for run " + runIdentity
                        + " was not COMPLETED: " + terminalDisposition);
                Assert.Equal("COMPLETE", root.GetProperty("completeness").GetProperty("status").GetString());

                JsonElement scenario = root.GetProperty("scenario");
                Assert.Equal(GigaWalkingTruth.ScenarioId, scenario.GetProperty("id").GetString());
                Assert.Equal(int.Parse(GigaWalkingTruth.ScenarioVersion, CultureInfo.InvariantCulture),
                    scenario.GetProperty("version").GetInt32());
                Assert.Equal(runtimeProfile, scenario.GetProperty("profile").GetString());

                JsonElement correlation = root.GetProperty("correlation");
                Assert.Equal(runIdentity, correlation.GetProperty("runIdentity").GetString());
                Assert.Equal(GigaWalkingTruth.ScenarioId, correlation.GetProperty("scenarioId").GetString());
                Assert.Equal(runtimeProfile, correlation.GetProperty("profile").GetString());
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
