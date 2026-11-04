//◆ Exercises ROOT_JENKINS_COURSE_RULING66: 3 real stock runners, 10 scripts, T10's real HTTP 200-vs-500.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: reuses StockRunnerCase/SlimSteps/JobLaunch and the pinned evidence tool fully.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class JenkinsCourseProductTest
    {
        private const string SlimException = "__EXCEPTION__:";
        private const string Void = "/__VOID__/";

        private sealed class ScriptOccurrence
        {
            internal JenkinsCourseScript Script;
            internal string ScriptId;
            internal string TestName;
            internal string RunnerId;
            internal string AttemptId;
            internal string InvocationId;
            internal int Iteration;
            internal string ExecutionId;
            internal string ActivationId;
            internal List<string> Problems = new List<string>();
            internal List<JsonElement> Timeline;
            internal List<JenkinsCourseRead> Reads;
        }

        //◆ Real10scripts/18invocations/3runners; per-run direct artifacts bind exact repeated test occurrences after
        //◆ reporting and cleanup. One intended T10 red is distinguished from any process/evidence/cleanup failure
        //◆ by its exact "COURSE_ASSERTION_FAILURE:" message prefix; every other assertion message never uses it.
        [Fact]
        public void ThreeStockRunners_ExerciseTheDeclaredLocalCourse_AndRetainExactRunEvidence()
        {
            var env = new JenkinsCourseEnvironment();
            bool green = string.Equals(env.Stimulus, "green", StringComparison.Ordinal);
            int probeStatus = green ? 200 : 500;

            var stage = new JenkinsCourseStage(env.StageRoot, env.StageManifestSha256, env.SourceCommit);
            using (var probe = new JenkinsCourseHttpProbe(probeStatus))
            {
                var runner1 = new StockRunnerCase(stage.RunnerSourceFolder, stage.FixtureEntryFolder, stage.RuntimeImage);
                var runner2 = new StockRunnerCase(stage.RunnerSourceFolder, stage.FixtureEntryFolder, stage.RuntimeImage);
                var runner3 = new StockRunnerCase(stage.RunnerSourceFolder, stage.FixtureEntryFolder, stage.RuntimeImage);

                var steps1 = new List<string>();
                var steps2 = new List<string>();
                var steps3 = new List<string>();
                var iteration = new Dictionary<string, int>(StringComparer.Ordinal);
                var occurrences = new List<ScriptOccurrence>();

                //◇ ROOT_JENKINS_COURSE_RULING66's own declared per-runner order, registered runner by runner:
                //◇ T02/T05 trade places between runner1/runner2 by stimulus; every other script is fixed.
                ScriptOccurrence t01 = Register(occurrences, iteration, BuildT01(steps1, "runner1", runner1.Page));
                ScriptOccurrence t02 = green ? Register(occurrences, iteration, BuildT02(steps1, "runner1", runner1.Page)) : null;
                ScriptOccurrence t03 = green ? Register(occurrences, iteration, BuildT03(steps1, "runner1", runner1.Page)) : null;
                ScriptOccurrence t04 = green ? Register(occurrences, iteration, BuildT04(steps1, "runner1", runner1.Page)) : null;
                ScriptOccurrence t05 = !green ? Register(occurrences, iteration, BuildT05(steps1, "runner1", runner1.Page)) : null;

                if (!green) t02 = Register(occurrences, iteration, BuildT02(steps2, "runner2", runner2.Page));
                if (green) t05 = Register(occurrences, iteration, BuildT05(steps2, "runner2", runner2.Page));
                ScriptOccurrence t06 = Register(occurrences, iteration, BuildT06(steps2, "runner2", runner2.Page));
                ScriptOccurrence t07 = green ? Register(occurrences, iteration, BuildT07(steps2, "runner2", runner2.Page)) : null;
                ScriptOccurrence t08 = green ? Register(occurrences, iteration, BuildT08(steps2, "runner2", runner2.Page)) : null;

                ScriptOccurrence t09 = Register(occurrences, iteration, BuildT09(steps3, "runner3", runner3.Page));
                ScriptOccurrence t10 = Register(occurrences, iteration, BuildT10(steps3, "runner3", probe.Url));
                ScriptOccurrence t02b = green ? Register(occurrences, iteration, BuildT02(steps3, "runner3", runner3.Page)) : null;
                ScriptOccurrence t04b = green ? Register(occurrences, iteration, BuildT04(steps3, "runner3", runner3.Page)) : null;

                int expectedCount = green ? 12 : 6;
                Assert.Equal(expectedCount, occurrences.Count);

                DateTime launchedAtUtc = DateTime.UtcNow;
                SlimRun slim1 = null, slim2 = null, slim3 = null;
                DateTime done1 = DateTime.MinValue, done2 = DateTime.MinValue, done3 = DateTime.MinValue;
                Task task1 = Task.Run(() => { slim1 = runner1.Run(steps1.ToArray()); done1 = DateTime.UtcNow; });
                Task task2 = Task.Run(() => { slim2 = runner2.Run(steps2.ToArray()); done2 = DateTime.UtcNow; });
                Task task3 = Task.Run(() => { slim3 = runner3.Run(steps3.ToArray()); done3 = DateTime.UtcNow; });
                Task.WaitAll(task1, task2, task3);

                //◇ Actual overlap: each later birth precedes an earlier runner's own completion.
                //◇ RunnerCreatedTicks is already CLR-epoch UTC ticks (Process.StartTime / GetProcessTimes
                //◇ converted once via FromFileTimeUtc at the producer -- a second FromFileTimeUtc here would
                //◇ treat that CLR tick count as a raw 1601-epoch FILETIME and misdate it ~1600 years forward.
                DateTime born1 = new DateTime(slim1.RunnerCreatedTicks, DateTimeKind.Utc);
                DateTime born2 = new DateTime(slim2.RunnerCreatedTicks, DateTimeKind.Utc);
                DateTime born3 = new DateTime(slim3.RunnerCreatedTicks, DateTimeKind.Utc);
                bool overlapProved = born2 < done1 && born1 < done2 && born3 < done1 && born1 < done3 && born3 < done2 && born2 < done3;

                bool runner1Clean = slim1.Launch.NormalCompletion && slim1.Drained && slim1.RunnerExit == "0";
                bool runner2Clean = slim2.Launch.NormalCompletion && slim2.Drained && slim2.RunnerExit == "0";
                bool runner3Clean = slim3.Launch.NormalCompletion && slim3.Drained && slim3.RunnerExit == "0";
                bool allClean = runner1Clean && runner2Clean && runner3Clean;

                //◇ Each occurrence's own real runner id (which trades places by stimulus for T02/T05) selects the
                //◇ SlimRun it actually ran under; never a fixed runner1/runner2/runner3 assumption here.
                //◇ Every array below grew by exactly 2 new "Passed: " entries at its front (SetOperationTimeout,
                //◇ ResetOperationTimeout); the pre-existing EstablishSession row they now flank, and every entry
                //◇ after it, is unchanged -- never a retrofit of a prior row.
                CheckLifecycleAndRows(SlimRunFor(t01, slim1, slim2, slim3), t01, new[] { "Passed: ", "Passed: ", "Passed: ", "Passed: " });
                CheckLifecycleAndRows(SlimRunFor(t02, slim1, slim2, slim3), t02, new[] { "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: " });
                CheckLifecycleAndRows(SlimRunFor(t06, slim1, slim2, slim3), t06, new[] { "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Neutral: ", "Passed: ", "Passed: " });
                CheckLifecycleAndRows(SlimRunFor(t09, slim1, slim2, slim3), t09, new[] { "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: " });
                CheckLifecycleAndRows(SlimRunFor(t10, slim1, slim2, slim3), t10, new[] { "Passed: ", "Passed: ", "Passed: ", "Passed: " });
                if (green)
                {
                    CheckLifecycleAndRows(SlimRunFor(t03, slim1, slim2, slim3), t03, new[] { "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: " });
                    CheckLifecycleAndRows(SlimRunFor(t04, slim1, slim2, slim3), t04, new[] { "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: " });
                    CheckLifecycleAndRows(SlimRunFor(t05, slim1, slim2, slim3), t05, new[] { "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: " });
                    CheckLifecycleAndRows(SlimRunFor(t07, slim1, slim2, slim3), t07, new[] { "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: " });
                    CheckLifecycleAndRows(SlimRunFor(t08, slim1, slim2, slim3), t08, new[] { "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: " });
                    CheckLifecycleAndRows(SlimRunFor(t02b, slim1, slim2, slim3), t02b, new[] { "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: " });
                    CheckLifecycleAndRows(SlimRunFor(t04b, slim1, slim2, slim3), t04b, new[] { "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: " });
                }
                else
                {
                    CheckLifecycleAndRows(SlimRunFor(t05, slim1, slim2, slim3), t05, new[] { "Passed: ", "Passed: ", "Passed: ", "Passed: ", "Passed: " });
                }

                //◇ Every occurrence's own real --mega-review locate+rows read, retained as its canonical
                //◇ reads[] export; T09/T10 reuse this same fetched timeline for their own oracle, never a
                //◇ second redundant exec. A read failure stays this occurrence's own infra problem.
                //◇ The same occurrence also carries its own real overview export and ResourceSeries page(s)
                //◇ into this SAME reads[]: the artifact tool already renders a per-test dossier process/
                //◇ resources from reads[], so this is the producer-side export gap, not a tool change. A real
                //◇ Pending/Partial overview or a genuinely empty series is disclosed exactly as read, never
                //◇ forced toward Published or a fabricated nonzero sample.
                string manifestRoot = runner1.NewFile("jenkins-evidence-manifest-root");
                Directory.CreateDirectory(manifestRoot);
                foreach (ScriptOccurrence occ in occurrences)
                {
                    if (occ.Problems.Count != 0) continue;
                    try
                    {
                        StockRunnerCase runnerCase = RunnerCaseFor(occ, runner1, runner2, runner3);
                        occ.ActivationId = JenkinsCourseReview.LocateActivationId(runnerCase, occ.ExecutionId);
                        occ.Reads = new List<JenkinsCourseRead>();
                        string readsFolder = Path.Combine(manifestRoot, OccurrenceId(occ));
                        occ.Timeline = JenkinsCourseReview.RowsWithReads(runnerCase, occ.ExecutionId, occ.ActivationId, readsFolder, occ.Reads);
                        JenkinsCourseReview.Overview(runnerCase, occ.ExecutionId, occ.ActivationId, readsFolder, occ.Reads);
                        JenkinsCourseReview.Series(runnerCase, occ.ExecutionId, occ.ActivationId, readsFolder, occ.Reads);
                    }
                    catch (Exception failure) { occ.Problems.Add(occ.TestName + " real review read failed: " + failure.Message); }
                }

                //◇ The UTF-8 Slim wire carries Unicode scalars; isolated surrogates have no wire representation.
                const string nonAsciiGroup = "jenkins-café-résumé-雪-\U0001F642";
                if (t09.Problems.Count == 0)
                {
                    try
                    {
                        string observedGroup = FindVerifyPropertyGroup(t09.Timeline, t09.ExecutionId);
                        if (observedGroup != nonAsciiGroup)
                            t09.Problems.Add("T09 non-ASCII sourceGroup did not round-trip through the real export: expected "
                                + Describe(nonAsciiGroup) + " observed " + Describe(observedGroup));
                    }
                    catch (Exception failure) { t09.Problems.Add("T09 round-trip check failed: " + failure.Message); }
                }

                //◇ T10: the real captured HTTP diagnostic decides pass/fail, never console text or an invented status.
                int retained5xx = -1;
                bool httpMismatch = false;
                if (t10.Problems.Count == 0)
                {
                    try
                    {
                        bool coverageHealthy;
                        retained5xx = CountRetained5xxResponses(t10.Timeline, probe.Url, born3, done3, out coverageHealthy);
                        string copiedRoot = runner3.NewFile("t10-portable-data");
                        string executionFolder = t10.ExecutionId.ToLowerInvariant();
                        string copiedExecution = Path.Combine(copiedRoot, executionFolder);
                        Directory.CreateDirectory(copiedExecution);
                        foreach (string stream in new[] { "commands.mrf", "evidence.mrf" })
                            File.Copy(Path.Combine(runner3.DataRoot, executionFolder, stream),
                                Path.Combine(copiedExecution, stream));
                        List<JsonElement> copiedTimeline = JenkinsCourseReview.RowsWithReads(runner3, t10.ExecutionId,
                            t10.ActivationId, Path.Combine(manifestRoot, OccurrenceId(t10), "copied"),
                            new List<JenkinsCourseRead>(), copiedRoot);
                        Assert.Equal(DiagnosticRows(t10.Timeline), DiagnosticRows(copiedTimeline));
                        //◇ Only infra (coverage) problems join t10.Problems; the real 200-vs-500 mismatch itself
                        //◇ is tracked separately so the one intended red never shares AssertNoProblems' message.
                        if (!coverageHealthy)
                            t10.Problems.Add("T10 HTTP coverage is Unknown (no healthy mega.http.collection.v1 end marker observed); never promoted to a clean 200");
                        else
                            httpMismatch = retained5xx > 0;
                    }
                    catch (Exception failure) { t10.Problems.Add("T10 HTTP diagnostic check failed: " + failure.Message); }
                }

                string policySha256 = Sha256File(runner1.SettingsFile);
                var context = new JsonObject
                {
                    ["campaignId"] = env.CampaignId,
                    ["controllerId"] = env.ControllerId,
                    ["runId"] = env.RunId,
                    ["jobFullName"] = env.JobFullName,
                    ["buildNumber"] = env.BuildNumber,
                    ["buildUrl"] = env.BuildUrl,
                    ["sourceCommit"] = env.SourceCommit,
                    ["profileId"] = "mega-jenkins-course-v1",
                    ["policySha256"] = policySha256,
                    ["provenance"] = "mi31-jenkins-course-author02: real 3-runner/10-script course over the actual shipping fixture/runtime",
                    ["stimulusId"] = env.Stimulus,
                };
                var course = new JsonObject
                {
                    ["gates"] = new JsonObject { ["automationArtifactsCleanup"] = allClean ? "Passed" : "Failed", ["actualStockProcesses"] = 3 },
                    ["overlapProved"] = overlapProved,
                    ["overlapEvidence"] = new JsonObject
                    {
                        ["launchedAtUtc"] = launchedAtUtc.ToString("o"),
                        ["runner1"] = new JsonObject { ["bornUtc"] = born1.ToString("o"), ["doneUtc"] = done1.ToString("o") },
                        ["runner2"] = new JsonObject { ["bornUtc"] = born2.ToString("o"), ["doneUtc"] = done2.ToString("o") },
                        ["runner3"] = new JsonObject { ["bornUtc"] = born3.ToString("o"), ["doneUtc"] = done3.ToString("o") },
                    },
                };

                var occurrenceNodes = new JsonArray();
                foreach (ScriptOccurrence occ in occurrences)
                {
                    SlimRun slim = SlimRunFor(occ, slim1, slim2, slim3);
                    bool fitSharpExitKnown = slim.RunnerExit != "none";
                    bool isHttpMismatch = occ == t10 && httpMismatch;
                    string status = occ.Problems.Count == 0 && !isHttpMismatch ? "Passed" : "Failed";
                    var failures = new JsonArray();
                    foreach (string problem in occ.Problems)
                        failures.Add(new JsonObject { ["code"] = "CourseCheck", ["rowSequence"] = (JsonNode)null, ["expected"] = (JsonNode)null, ["actual"] = problem });
                    if (isHttpMismatch)
                        failures.Add(new JsonObject { ["code"] = "Http200Expected", ["rowSequence"] = (JsonNode)null, ["expected"] = "200", ["actual"] = retained5xx + " retained 5xx HTTP response(s)" });
                    string occurrenceId = OccurrenceId(occ);
                    var reads = new JsonArray();
                    if (occ.Reads != null)
                        foreach (JenkinsCourseRead read in occ.Reads)
                            reads.Add(new JsonObject
                            {
                                ["path"] = occurrenceId + "/" + read.FileName,
                                ["sha256"] = read.Sha256,
                                ["completion"] = JenkinsCourseCompletion.Of(read.Completion),
                            });
                    occurrenceNodes.Add(new JsonObject
                    {
                        ["occurrenceId"] = occurrenceId,
                        ["testName"] = occ.TestName,
                        ["caseProfile"] = new JsonObject { ["variantId"] = "v1", ["oracleSha256"] = env.OracleSha256, ["parametersSha256"] = env.OracleSha256 },
                        ["runnerId"] = occ.RunnerId,
                        ["iteration"] = occ.Iteration.ToString(CultureInfo.InvariantCulture),
                        ["attemptId"] = occ.AttemptId,
                        ["invocationId"] = occ.InvocationId,
                        ["externalRun"] = occ.RunnerId,
                        ["externalTest"] = occ.ScriptId,
                        ["externalAttempt"] = occ.AttemptId,
                        ["executionId"] = occ.ExecutionId,
                        ["activationId"] = occ.ActivationId,
                        ["assertion"] = new JsonObject { ["status"] = status, ["failures"] = failures },
                        ["fitSharp"] = new JsonObject { ["exitKnown"] = fitSharpExitKnown, ["exitCode"] = fitSharpExitKnown ? (JsonNode)int.Parse(slim.RunnerExit, CultureInfo.InvariantCulture) : null },
                        ["process"] = JenkinsCourseCompletion.Of(slim.Launch),
                        ["reads"] = reads,
                        ["evidence"] = new JsonArray(),
                    });
                }

                var manifest = new JsonObject
                {
                    ["schema"] = "mega.jenkins-evidence.input",
                    ["schemaVersion"] = 1,
                    ["context"] = context,
                    ["course"] = course,
                    ["occurrences"] = occurrenceNodes,
                };

                string manifestPath = Path.Combine(manifestRoot, "input.json");
                File.WriteAllText(manifestPath, manifest.ToJsonString(), new System.Text.UTF8Encoding(false));

                //◇ Artifact reporting has its own finite test watchdog, separate from product operation budgets.
                CommandRun report = JenkinsCourseReport.Run(env.ToolPath, manifestPath, env.Workspace, env.JsonLibraryDirectory,
                    env.JsonCompatibilityFile, manifestRoot, runner1.CompleteEnvironment(), 60000);
                Assert.True(report.Launch.NormalCompletion && report.Launch.ExitCode == 0,
                    "the real Invoke-JenkinsEvidence.ps1 -Mode Report did not succeed: " + report.Describe());

                //◇ Every real lifecycle/row/round-trip claim; T10's own intended red stays last and distinguishable.
                Assert.True(allClean, "a stock-runner process did not complete/drain cleanly");
                Assert.True(overlapProved, "the three stock-runner processes' real lifetimes did not actually overlap: born1="
                    + born1.ToString("o") + " born2=" + born2.ToString("o") + " born3=" + born3.ToString("o") + " done1="
                    + done1.ToString("o") + " done2=" + done2.ToString("o") + " done3=" + done3.ToString("o"));
                AssertNoProblems(t01); AssertNoProblems(t02); AssertNoProblems(t05); AssertNoProblems(t06); AssertNoProblems(t09);
                if (green) { AssertNoProblems(t03); AssertNoProblems(t04); AssertNoProblems(t07); AssertNoProblems(t08); AssertNoProblems(t02b); AssertNoProblems(t04b); }
                //◇ Infra (lifecycle/read/coverage) first, never COURSE_ASSERTION_FAILURE-prefixed; only once that is
                //◇ clean does the real 200-vs-500 mismatch get its own distinguishable, exactly-prefixed assertion.
                AssertNoProblems(t10);
                if (!green)
                    Assert.True(retained5xx == 0,
                        "COURSE_ASSERTION_FAILURE: T10 expected HTTP 200 (zero retained 5xx) but the real captured diagnostic observed "
                        + retained5xx + " retained 5xx HTTP response(s) on execution " + t10.ExecutionId);
            }
        }

        private static void AssertNoProblems(ScriptOccurrence occ)
        {
            Assert.True(occ.Problems.Count == 0, occ.TestName + " failed: " + string.Join("; ", occ.Problems));
        }

        private static string OccurrenceId(ScriptOccurrence occ)
        {
            return occ.ScriptId.ToLowerInvariant() + "-" + occ.RunnerId;
        }

        private static SlimRun SlimRunFor(ScriptOccurrence occ, SlimRun slim1, SlimRun slim2, SlimRun slim3)
        {
            return occ.RunnerId == "runner1" ? slim1 : occ.RunnerId == "runner2" ? slim2 : slim3;
        }

        private static StockRunnerCase RunnerCaseFor(ScriptOccurrence occ, StockRunnerCase runner1, StockRunnerCase runner2, StockRunnerCase runner3)
        {
            return occ.RunnerId == "runner1" ? runner1 : occ.RunnerId == "runner2" ? runner2 : runner3;
        }

        private static ScriptOccurrence Register(List<ScriptOccurrence> occurrences, Dictionary<string, int> iteration, ScriptOccurrence occurrence)
        {
            int next;
            iteration.TryGetValue(occurrence.TestName, out next);
            next++;
            iteration[occurrence.TestName] = next;
            occurrence.Iteration = next;
            occurrences.Add(occurrence);
            return occurrence;
        }

        private static ScriptOccurrence NewScript(List<string> steps, string scriptId, string testName, string runnerId)
        {
            string lower = scriptId.ToLowerInvariant();
            string attemptId = lower + "-" + runnerId + "-attempt";
            string invocationId = lower + "-" + runnerId + "-invocation";
            var script = new JenkinsCourseScript(steps, lower + "-" + runnerId, attemptId, invocationId, runnerId, scriptId);
            return new ScriptOccurrence { Script = script, ScriptId = scriptId, TestName = testName, RunnerId = runnerId, AttemptId = attemptId, InvocationId = invocationId };
        }

        private static ScriptOccurrence BuildT01(List<string> steps, string runnerId, string page)
        {
            ScriptOccurrence occ = NewScript(steps, "T01", "Jenkins.Script.T01SessionOpenClose", runnerId);
            occ.Script.EstablishSessionWithColdStartTimeout(page, runnerId);
            occ.Script.Row(page, runnerId, "EndSession", "");
            occ.Script.End();
            return occ;
        }

        private static ScriptOccurrence BuildT02(List<string> steps, string runnerId, string page)
        {
            ScriptOccurrence occ = NewScript(steps, "T02", "Jenkins.Script.T02TextEntryThenValueVerify", runnerId);
            occ.Script.EstablishSessionWithColdStartTimeout(page, runnerId);
            occ.Script.Row(page, runnerId, "EnterText", "#field", "mega-t02");
            occ.Script.Row(page, runnerId, "VerifyProperty", "#field", "value", "mega-t02");
            occ.Script.Row(page, runnerId, "EndSession", "");
            occ.Script.End();
            return occ;
        }

        private static ScriptOccurrence BuildT03(List<string> steps, string runnerId, string page)
        {
            ScriptOccurrence occ = NewScript(steps, "T03", "Jenkins.Script.T03ClearThenEmptyVerify", runnerId);
            occ.Script.EstablishSessionWithColdStartTimeout(page, runnerId);
            occ.Script.Row(page, runnerId, "EnterText", "#field", "");
            occ.Script.Row(page, runnerId, "VerifyProperty", "#field", "value", "");
            occ.Script.Row(page, runnerId, "EndSession", "");
            occ.Script.End();
            return occ;
        }

        private static ScriptOccurrence BuildT04(List<string> steps, string runnerId, string page)
        {
            ScriptOccurrence occ = NewScript(steps, "T04", "Jenkins.Script.T04TextPropertyVerify", runnerId);
            occ.Script.EstablishSessionWithColdStartTimeout(page, runnerId);
            occ.Script.Row(page, runnerId, "VerifyProperty", "#greeting", "text", "Hello Mega");
            occ.Script.Row(page, runnerId, "EndSession", "");
            occ.Script.End();
            return occ;
        }

        private static ScriptOccurrence BuildT05(List<string> steps, string runnerId, string page)
        {
            ScriptOccurrence occ = NewScript(steps, "T05", "Jenkins.Script.T05ElementPresentVerification", runnerId);
            occ.Script.EstablishSessionWithColdStartTimeout(page, runnerId);
            occ.Script.Row(page, runnerId, "WaitCondition", "#greeting", "Verification", "visible/v1");
            occ.Script.Row(page, runnerId, "EndSession", "");
            occ.Script.End();
            return occ;
        }

        private static ScriptOccurrence BuildT06(List<string> steps, string runnerId, string page)
        {
            ScriptOccurrence occ = NewScript(steps, "T06", "Jenkins.Script.T06ElementAbsentVerification", runnerId);
            occ.Script.EstablishSessionWithColdStartTimeout(page, runnerId);
            occ.Script.Row(page, runnerId, "SetOperationTimeout", "", "500");
            occ.Script.Row(page, runnerId, "WaitCondition", "#does-not-exist-t06", "Neutral", "visible/v1");
            occ.Script.Row(page, runnerId, "ResetOperationTimeout", "");
            occ.Script.Row(page, runnerId, "EndSession", "");
            occ.Script.End();
            return occ;
        }

        private static ScriptOccurrence BuildT07(List<string> steps, string runnerId, string page)
        {
            ScriptOccurrence occ = NewScript(steps, "T07", "Jenkins.Script.T07VerificationWaitConditionEarlySuccess", runnerId);
            occ.Script.EstablishSessionWithColdStartTimeout(page, runnerId);
            occ.Script.Row(page, runnerId, "WaitCondition", "#greeting", "Verification", "text_equals/v1", "Hello Mega");
            occ.Script.Row(page, runnerId, "EndSession", "");
            occ.Script.End();
            return occ;
        }

        private static ScriptOccurrence BuildT08(List<string> steps, string runnerId, string page)
        {
            ScriptOccurrence occ = NewScript(steps, "T08", "Jenkins.Script.T08OperationTimeoutSetReset", runnerId);
            occ.Script.EstablishSessionWithColdStartTimeout(page, runnerId);
            occ.Script.Row(page, runnerId, "SetOperationTimeout", "", "5000");
            occ.Script.Row(page, runnerId, "VerifyProperty", "#greeting", "text", "Hello Mega");
            occ.Script.Row(page, runnerId, "ResetOperationTimeout", "");
            occ.Script.Row(page, runnerId, "EndSession", "");
            occ.Script.End();
            return occ;
        }

        //◆ Exports the authored Unicode source group through a separate public read. The test name itself needs
        //◆  HTML, URL and non-ASCII escaping (including an astral code point), so the course produces an escaped
        //◆  name for the shipping report. This Fact does not read the name back: the campaign's exact-name query
        //◆  and the owed TransferAcceptance Jenkins case are its oracle.
        private static ScriptOccurrence BuildT09(List<string> steps, string runnerId, string page)
        {
            ScriptOccurrence occ = NewScript(steps, "T09", "Jenkins.Script.T09 escaped <&\"'> %2F#? café 雪 \U0001F642", runnerId);
            occ.Script.EstablishSessionWithColdStartTimeout(page, runnerId);
            occ.Script.Row(page, "jenkins-café-résumé-雪-\U0001F642", "VerifyProperty", "#greeting", "text", "Hello Mega");
            occ.Script.Row(page, runnerId, "EndSession", "");
            occ.Script.End();
            return occ;
        }

        //◆ The one real HTTP navigation target; the row itself always answers Passed (Chrome renders a 500
        //◆ page normally), so the actual 200-vs-500 discrimination happens later against the real captured
        //◆ mega.http.response.v1 diagnostic, never this row's own status.
        private static ScriptOccurrence BuildT10(List<string> steps, string runnerId, string probeUrl)
        {
            ScriptOccurrence occ = NewScript(steps, "T10", "Jenkins.Assertion.Http200AndConsole500", runnerId);
            occ.Script.EstablishSessionWithColdStartTimeout(probeUrl, runnerId);
            occ.Script.Row(probeUrl, runnerId, "EndSession", "");
            occ.Script.End();
            return occ;
        }

        private static void CheckLifecycleAndRows(SlimRun run, ScriptOccurrence occ, string[] expectedRowAnswers)
        {
            string begin = run.Answers[occ.Script.BeginAnswerIndex];
            if (IsException(begin)) { occ.Problems.Add(occ.TestName + " BeginExecution threw: " + ExceptionMessage(begin)); return; }
            string identity = run.Answers[occ.Script.ExecutionIdentityAnswerIndex];
            if (IsException(identity) || string.IsNullOrEmpty(identity))
            { occ.Problems.Add(occ.TestName + " ExecutionIdentity did not name a real execution: " + Describe(identity)); return; }
            occ.ExecutionId = identity;
            for (int at = 0; at < expectedRowAnswers.Length; at++)
            {
                string answer = run.Answers[occ.Script.RowAnswerIndices[at]];
                if (answer != expectedRowAnswers[at])
                    occ.Problems.Add(occ.TestName + " row " + (at + 1) + " expected " + Describe(expectedRowAnswers[at]) + " but observed " + Describe(answer));
            }
            string ended = run.Answers[occ.Script.EndExecutionAnswerIndex];
            if (!ended.StartsWith("Released:", StringComparison.Ordinal))
                occ.Problems.Add(occ.TestName + " EndExecution did not release: " + Describe(ended));
            string disposed = run.Answers[occ.Script.DisposeAnswerIndex];
            if (disposed != Void) occ.Problems.Add(occ.TestName + " Dispose did not answer void: " + Describe(disposed));
        }

        private static bool IsException(string answer)
        {
            return answer != null && answer.StartsWith(SlimException, StringComparison.Ordinal);
        }

        //◆ The whole first line of the ArgumentException a Slim exception answer carries (FitSharp prints
        //◆ "<type>: <message>" then the stack on the next line); null for any other answer.
        private static string ExceptionMessage(string answer)
        {
            const string Marker = "System.ArgumentException: ";
            int at = IsException(answer) ? answer.IndexOf(Marker, StringComparison.Ordinal) : -1;
            if (at < 0) return null;
            string text = answer.Substring(at + Marker.Length);
            int end = text.IndexOf("\r\n", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end);
        }

        private static string Describe(string answer)
        {
            if (answer == null) return "null";
            return IsException(answer) ? ("exception '" + ExceptionMessage(answer) + "'") : ("'" + answer + "'");
        }

        private static string FindVerifyPropertyGroup(List<JsonElement> timeline, string executionId)
        {
            foreach (JsonElement entry in timeline)
            {
                JsonElement command;
                if (!entry.TryGetProperty("command", out command) || command.ValueKind == JsonValueKind.Null) continue;
                JsonElement meaning = command.GetProperty("admission").GetProperty("meaning");
                if (meaning.GetProperty("intent").GetString() != "VerifyProperty") continue;
                JsonElement result;
                if (!command.TryGetProperty("result", out result) || result.ValueKind == JsonValueKind.Null) continue;
                return JenkinsCourseReview.DecodeText(meaning.GetProperty("group"));
            }
            throw new InvalidOperationException("no settled VerifyProperty row was found for execution " + executionId);
        }

        //◆ Read the execution's time-based diagnostics and require the unrelated console control.
        private static int CountRetained5xxResponses(List<JsonElement> timeline, string probeUrl,
            DateTime runnerBorn, DateTime runnerDone, out bool coverageHealthy)
        {
            int retained = 0;
            bool healthy = false;
            bool consoleControl = false;
            foreach (JsonElement entry in timeline)
            foreach ((JsonElement diagnostics, bool unassigned) in DiagnosticCarriers(entry))
            {
                foreach (JsonElement diagnostic in diagnostics.EnumerateArray())
                {
                    string kind = JenkinsCourseReview.DecodeText(diagnostic.GetProperty("kind"));
                    string message = JenkinsCourseReview.DecodeText(diagnostic.GetProperty("message"));
                    if (kind == "console.log" && message == "500 (control console text only; never an HTTP fact)")
                    {
                        Assert.Equal(JsonValueKind.Object, diagnostic.GetProperty("observed").ValueKind);
                        Assert.True(unassigned, "the console control must have no command");
                        consoleControl = true;
                    }
                    if (kind != "mega.http.response.v1" && kind != "mega.http.collection.v1") continue;
                    using (JsonDocument payload = JsonDocument.Parse(message))
                    {
                        JsonElement root = payload.RootElement;
                        if (kind == "mega.http.response.v1")
                        {
                            if (root.GetProperty("endpoint").GetString() != probeUrl) continue;
                            Assert.True(root.GetProperty("endpointComplete").GetBoolean());
                            Assert.Equal(500, root.GetProperty("status").GetInt32());
                            JsonElement observed = diagnostic.GetProperty("observed");
                            Assert.False(string.IsNullOrEmpty(observed.GetProperty("clockDomain").GetString()));
                            Assert.True(long.TryParse(observed.GetProperty("receiptTick").GetString(),
                                NumberStyles.Integer, CultureInfo.InvariantCulture, out _));
                            DateTimeOffset before = observed.GetProperty("utcBefore").GetDateTimeOffset();
                            DateTimeOffset after = observed.GetProperty("utcAfter").GetDateTimeOffset();
                            Assert.InRange(before, new DateTimeOffset(runnerBorn), after);
                            Assert.InRange(after, before, new DateTimeOffset(runnerDone));
                            retained++;
                        }
                        else if (root.GetProperty("phase").GetString() == "end"
                            && root.GetProperty("attached").GetBoolean()
                            && !root.GetProperty("interrupted").GetBoolean())
                        {
                            healthy = true;
                        }
                    }
                }
            }
            Assert.True(consoleControl, "the time-based console control was not retained");
            coverageHealthy = healthy;
            return retained;
        }

        private static IEnumerable<(JsonElement Diagnostics, bool Unassigned)> DiagnosticCarriers(JsonElement entry)
        {
            JsonElement command;
            bool hasCommand = entry.TryGetProperty("command", out command) && command.ValueKind == JsonValueKind.Object;
            JsonElement batch;
            JsonElement diagnostics;
            if (entry.TryGetProperty("diagnostics", out batch) && batch.ValueKind == JsonValueKind.Object
                && batch.TryGetProperty("diagnostics", out diagnostics) && diagnostics.ValueKind == JsonValueKind.Array)
            {
                Assert.False(hasCommand, "a time-based diagnostic row must have no command");
                yield return (diagnostics, true);
            }

            JsonElement result;
            JsonElement observations;
            if (hasCommand && command.TryGetProperty("result", out result) && result.ValueKind == JsonValueKind.Object
                && result.TryGetProperty("observations", out observations) && observations.ValueKind == JsonValueKind.Object
                && observations.TryGetProperty("diagnostics", out diagnostics) && diagnostics.ValueKind == JsonValueKind.Array)
                yield return (diagnostics, false);
        }

        private static List<string> DiagnosticRows(List<JsonElement> timeline)
        {
            var rows = new List<string>();
            foreach (JsonElement entry in timeline)
            foreach ((JsonElement diagnostics, bool unassigned) in DiagnosticCarriers(entry))
                rows.Add((unassigned ? "unassigned:" : "command:") + diagnostics.GetRawText());
            return rows;
        }

        private static string Sha256File(string path)
        {
            using (SHA256 hash = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] bytes = hash.ComputeHash(stream);
                var text = new System.Text.StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes) text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }
    }
}
