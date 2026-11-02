//◆ Declares owed shipping-path queued media, process evidence and direct Jenkins investigation courses.
//◆ Best-known arts: acceptance testing; independent observation; real process and artifact provenance.
//◇ Minimal sufficiency: existing shipping entries and structured artifacts need no query engine or new dashboard.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class TransferAcceptanceTest
    {
        //◆ The same real stock runner starts the successor while predecessor video is queued or encoding.
        //◆ Then natural owned Worker/native Encoder completion yields a verified MP4 and observed cleanup.
        [Fact]
        public void QueuedMergedVideo_AllowsRealNextTestAndLaterVerifiedNaturalCompletion()
        { throw new System.NotImplementedException(); }

        //◆ Two continued failures produce one union video; every still promise has qualified retained bytes.
        //◆ This checks final files; encoder and recovery cases establish decoded timing and deletion ordering.
        //◇ Visual activity supplies reclaimable inputs while the verification text stays fixed.
        [Fact]
        public void FailureFootage_ContainsTheClosedWindowUnionOnceAndPreservesRetainedStills()
        {
            var runnerCase = new StockRunnerCase();
            File.AppendAllText(new Uri(runnerCase.Page).LocalPath,
                "<style>@keyframes footage-motion{from{transform:translateX(0)}to{transform:translateX(24px)}}"
                + "#footage-motion{width:16px;height:16px;background:#08a;animation:footage-motion .5s linear infinite alternate}"
                + "</style><div id=\"footage-motion\"></div>", new UTF8Encoding(false));
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            live["MEGA_EVIDENCE_SETTINGS"] = FootageAndStills(runnerCase);

            SlimRun run = runnerCase.Run(live,
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", CourseAttempt, "", CourseInvocation, CourseRun,
                    CourseTest, "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "SetOperationTimeout", "\t" + ColdSessionBoundMs),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "SetOperationTimeout", "\t" + FailingVerifyBoundMs),
                //◆ This case's own page says exactly "Hello Mega" at #greeting, so both expectations below are
                //◆  authored wrong on purpose, and each names a different wrong value so neither row can be
                //◆  mistaken for a replay of the other.
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "4", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "5", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tFarewell Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "6", CourseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Null(run.Transport);
            //◆ Eleven steps, each answering: the fixture, its execution, six authored rows and the two endings.
            Assert.Equal(11, run.Answers.Length);
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution), run.Describe());
            Assert.StartsWith("Passed: ", run.Answers[3]);
            Assert.StartsWith("Passed: ", run.Answers[4]);
            Assert.StartsWith("Passed: ", run.Answers[5]);
            //◆ Both verifications really failed, rather than being refused, expired or left unestablished, and
            //◆ both permitted continuation: that is the ContinuedFailure boundary each window answers to.
            Assert.StartsWith(SlimException, run.Answers[6]);
            Assert.Contains("Failed", run.Answers[6]);
            Assert.StartsWith(SlimException, run.Answers[7]);
            Assert.Contains("Failed", run.Answers[7]);
            //◆ Capture ends through the authored session ending and the execution's own release, which is where
            //◆ the closed membership is frozen; no merged job can exist before it.
            Assert.StartsWith("Passed: ", run.Answers[8]);
            Assert.StartsWith("Released: Failed", run.Answers[9]);
            Assert.Equal(Void, run.Answers[10]);
            //◆ Owned cleanup, observed rather than assumed: the stock runner exited normally, the owned Job
            //◆ drained to the child alone - so the worker it kicked finished and exited by itself - and that
            //◆ cleanup was confirmed without force.
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.True(run.Launch.CleanupConfirmed && !run.Launch.ForcedCleanup, run.Describe());

            Dictionary<string, string> read = Reading(runnerCase);
            string activation = Activation(runnerCase, read, execution);

            //◆ One bounded public wait: exit 0 is accepted source plus verified local final review, which only a
            //◆ finalized and published execution reaches, so the whole accepted materialization finished.
            CommandRun wait = runnerCase.Command(read, "--mega-final-wait", "--report-file",
                runnerCase.NewFile("footage-union-final-wait.txt"), "--execution", execution, activation,
                "--timeout-seconds", "45", "--poll-ms", "250");
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
            Assert.Equal(0, wait.Launch.ExitCode);

            CommandRun overview = runnerCase.Command(read, "--mega-review", "overview", "--execution", execution,
                "--activation", activation, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                JsonElement readiness = answer.GetProperty("readiness");
                //◆ Readiness is the typed object the writer declares, never a bare status text.
                Assert.Equal("Published", readiness.GetProperty("kind").GetString());
                Assert.Equal(0, readiness.GetProperty("pending").GetArrayLength());
                Assert.Equal(0, readiness.GetProperty("pendingJobs").GetArrayLength());
                Assert.Equal("None", readiness.GetProperty("unavailable").GetString());
                JsonElement body = answer.GetProperty("overview");
                //◆ One accepted job for the whole execution, by the overview's own unbounded count rather than
                //◆ by a bounded page: the two windows defined one merged job and not two.
                Assert.Equal("1", body.GetProperty("counts").GetProperty("jobs").GetString());
                //◆ The automation outcome is the failure the script produced, elected from this execution's own
                //◆ ending fact; evidence work never rewrote it.
                JsonElement terminal = body.GetProperty("terminal");
                Assert.Equal("Failed", terminal.GetProperty("outcome").GetString());
                Assert.Equal("Lifecycle", terminal.GetProperty("basis").GetProperty("kind").GetString());
            }

            var retainedStills = new List<string>();
            var reclaimed = new List<string>();
            using (JsonDocument document = Rows(runnerCase, read, execution, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);

                //◆ The six authored rows as this page records them: exactly rows 4 and 5 failed, each admitted
                //◆ once, so the premise of two independent continued failures is established and not assumed.
                Dictionary<int, AuthoredOperation> rows = Operations(answer);
                Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, rows.Keys.OrderBy(row => row).ToArray());
                foreach (KeyValuePair<int, AuthoredOperation> row in rows)
                    Assert.True(row.Value.Admissions.Count == 1, "authored row " + row.Key + " carries "
                        + row.Value.Admissions.Count + " admission identities, so one of them is a replay");
                Assert.Equal(new[] { "Succeeded", "Succeeded", "Succeeded", "Failed", "Failed", "Succeeded" },
                    rows.OrderBy(row => row.Key).Select(row => row.Value.ResultKind).ToArray());
                AuthoredOperation first = Failing(rows, 4);
                AuthoredOperation second = Failing(rows, 5);
                Assert.True(first.StartedTick < second.StartedTick, "the second failing operation did not start"
                    + " after the first: " + first.StartedTick + " then " + second.StartedTick);
                Assert.Equal(first.StartedDomain, second.StartedDomain);

                //◆ The overlap premise itself, from the two observations and the declared lead-in alone: the
                //◆ later window begins before the earlier one ends. A gap longer than the lead-in plus the
                //◆ frozen operation budget would make these two disjoint windows and two jobs instead.
                long firstFrom = WindowFrom(first);
                long firstTo = WindowTo(first);
                long secondFrom = WindowFrom(second);
                long secondTo = WindowTo(second);
                Assert.True(secondFrom <= firstTo, "the two configured capture windows do not overlap or touch: ["
                    + firstFrom + "," + firstTo + "] then [" + secondFrom + "," + secondTo + "]");
                long unionFrom = firstFrom;
                long unionTo = secondTo < firstTo ? firstTo : secondTo;
                //◆ A union, not a concatenation: the merged extent is strictly shorter than the two windows'
                //◆ own durations added together, which is what the shared overlap costs.
                Assert.True(unionTo - unionFrom < firstTo - firstFrom + (secondTo - secondFrom),
                    "the merged extent " + (unionTo - unionFrom) + " is not shorter than the two windows' sum");

                //◆ Exactly two recorded windows, each the promised footage of one of those two failures, read
                //◆ off this execution's own raw-input index; frames establish that membership, so a window with
                //◆ no footage at all would be absent here and named by this failure rather than passed over.
                Dictionary<string, WindowMembership> windows = Windows(answer);
                Assert.Equal(2, windows.Count);
                string firstWindow = Window(windows, first, "the first failing operation");
                string secondWindow = Window(windows, second, "the second failing operation");
                Assert.NotEqual(firstWindow, secondWindow);

                //◆ The overlap is real in actual footage too, not only in coordinates: both windows carry
                //◆ frames and at least one frame identity is a source of both.
                Assert.NotEmpty(windows[firstWindow].Frames);
                Assert.NotEmpty(windows[secondWindow].Frames);
                Assert.NotEmpty(windows[firstWindow].Frames.Intersect(windows[secondWindow].Frames).ToArray());

                //◆ One merged job, naming exactly those two windows once each, over the computed union extent.
                JsonElement jobs = answer.GetProperty("jobs");
                Assert.Equal(1, jobs.GetArrayLength());
                JsonElement job = jobs[0].GetProperty("job");
                string[] merged = Texts(job.GetProperty("windowIds"));
                //◇ The two ids are already established distinct, so two entries holding both is each once.
                Assert.Equal(2, merged.Length);
                Assert.Contains(firstWindow, merged);
                Assert.Contains(secondWindow, merged);
                Assert.Equal(unionFrom, Number(job.GetProperty("firstTick")));
                Assert.Equal(unionTo, Number(job.GetProperty("lastTick")));
                Assert.Equal(first.StartedDomain, job.GetProperty("clockDomain").GetString());
                string jobId = job.GetProperty("jobId").GetString();
                Assert.False(string.IsNullOrEmpty(jobId));

                //◆ That one job completed once, and the completion names the one qualified output below: a
                //◆ replayed or duplicated encode would carry a second job, completion or artifact.
                JsonElement progress = jobs[0].GetProperty("progress");
                Assert.NotEqual(JsonValueKind.Null, progress.ValueKind);
                Assert.Equal(jobId, progress.GetProperty("jobId").GetString());
                Assert.Equal("Completed", progress.GetProperty("standing").GetString());
                JsonElement output = progress.GetProperty("output");
                Assert.NotEqual(JsonValueKind.Null, output.ValueKind);

                List<JsonElement> outputs = Roles(answer, "VideoOutput");
                Assert.Equal(1, outputs.Count);
                //◆ A rows read never stats a payload, so an index entry's availability is the record's own
                //◆  Unknown; the bytes read below, not that field, establish the produced file.
                Assert.Equal("Unknown", outputs[0].GetProperty("availability").GetString());
                JsonElement encoded = outputs[0].GetProperty("artifact");
                Assert.NotEqual(JsonValueKind.Null, encoded.ValueKind);
                Assert.Equal(jobId, encoded.GetProperty("jobId").GetString());
                Assert.Equal(RepresentationRules.Mp4V1RuleId,
                    encoded.GetProperty("qualificationRule").GetString());
                Assert.Equal(output.GetProperty("artifactId").GetString(),
                    encoded.GetProperty("artifactId").GetString());
                Verified(runnerCase.DataRoot, execution, encoded, Mp4Signature, 4);

                //◆ Two still promises, one per failing verification and each attributed to its own command, so
                //◆ neither promise is dropped. Their frames are the independently recorded producer selections
                //◆ the retained set is derived from. Two promises may lawfully select the SAME captured frame,
                //◆ and the retained payload then keeps ONE authoritative identity rather than a second copy of
                //◆ the same bytes (REQ-029). So the qualified side is judged by coverage per promise and by one
                //◆ artifact per DISTINCT promised frame, never by a count of promises.
                var candidates = new List<JsonElement>();
                var qualified = new List<JsonElement>();
                foreach (JsonElement entry in Roles(answer, "AdmittedStill"))
                    (entry.GetProperty("rawFrame").ValueKind == JsonValueKind.Null ? qualified : candidates)
                        .Add(entry);
                Assert.Equal(2, candidates.Count);
                var promised = windows[firstWindow].Frames.Union(windows[secondWindow].Frames).ToList();
                var owning = new List<string>();
                foreach (JsonElement candidate in candidates)
                {
                    JsonElement raw = candidate.GetProperty("rawFrame");
                    //◆ Each still belongs to its own failure window, even when both windows share a frame.
                    string admission = Attributed(candidate);
                    Assert.Contains(admission, new[] { first.Admissions[0], second.Admissions[0] });
                    string ownWindow = admission == first.Admissions[0] ? firstWindow : secondWindow;
                    Assert.Contains(raw.GetProperty("identity").GetString(), windows[ownWindow].Frames);
                    string path = raw.GetProperty("relativePath").GetString();
                    Assert.False(string.IsNullOrEmpty(path));
                    if (!retainedStills.Contains(path)) retainedStills.Add(path);
                    owning.Add(admission);
                }
                Assert.NotEqual(first.Admissions[0], second.Admissions[0]);
                Assert.Contains(first.Admissions[0], owning);
                Assert.Contains(second.Admissions[0], owning);

                //◆ One qualified artifact per distinct retained frame and nothing else: a missing one would
                //◆ leave a promise unqualified, a second one for the same frame would be the duplicate
                //◆ authoritative identity the record forbids, and a stray one would name bytes no promise
                //◆ selected.
                Assert.Equal(retainedStills.Count, qualified.Count);
                foreach (JsonElement entry in qualified)
                {
                    JsonElement still = entry.GetProperty("artifact");
                    Assert.NotEqual(JsonValueKind.Null, still.ValueKind);
                    //◆ A still belongs to no video job, so it names none and can never stand in for footage.
                    Assert.Equal(JsonValueKind.Null, still.GetProperty("jobId").ValueKind);
                    Assert.Equal("Jpeg", still.GetProperty("representation").GetString());
                    Assert.Equal(RepresentationRules.JpegV1RuleId,
                        still.GetProperty("qualificationRule").GetString());
                    Assert.Contains(still.GetProperty("relativePath").GetString(), retainedStills);
                }

                //◆ Coverage is per promise and by content identity, not by attribution: a deduplicated payload
                //◆ answers for every promise that selected that frame while carrying only the command of the
                //◆ promise that first qualified it. Each promise's own frame path, length and digest must be
                //◆ bound by exactly one qualified artifact, so a lost promise association surfaces here.
                foreach (JsonElement candidate in candidates)
                {
                    JsonElement raw = candidate.GetProperty("rawFrame");
                    JsonElement[] covering = qualified
                        .Where(entry => Binds(entry.GetProperty("artifact"), raw)).ToArray();
                    Assert.True(covering.Length == 1, "the still promise "
                        + candidate.GetProperty("identity").GetString() + " is bound by " + covering.Length
                        + " qualified artifacts rather than exactly one");
                    //◆ The retained still's own bytes still stand where its binding names them, and the whole
                    //◆ binding - length and digest - is checked against the file rather than taken from here.
                    Assert.True(Verified(runnerCase.DataRoot, execution,
                        covering[0].GetProperty("artifact"), JpegSignature, 0) > 0,
                        raw.GetProperty("relativePath").GetString());
                }

                //◆ Every other promised input of that job is the reclaimable set, and it is not empty, so the
                //◆ absence asserted below is a real removal and not a vacant claim.
                foreach (string frame in promised)
                {
                    string relativePath = windows[firstWindow].Paths.ContainsKey(frame)
                        ? windows[firstWindow].Paths[frame] : windows[secondWindow].Paths[frame];
                    if (!retainedStills.Contains(relativePath)) reclaimed.Add(relativePath);
                }
                Assert.NotEmpty(reclaimed);
            }

            //◆ Reclamation is selective: the promised inputs this execution's own completed output stands in
            //◆ for are gone, and only the frames a retained still names are still there, with their recorded
            //◆ bytes intact. A blanket sweep would have taken the stills too; no sweep at all would leave the
            //◆ reclaimed frames standing.
            string folder = Path.Combine(runnerCase.DataRoot, execution.ToLowerInvariant(), "frames");
            foreach (string relativePath in reclaimed)
                Assert.False(File.Exists(Resolved(runnerCase.DataRoot, execution, relativePath)),
                    "a promised input of the completed job was not reclaimed: " + relativePath);
            Assert.Equal(retainedStills.Select(path => Resolved(runnerCase.DataRoot, execution, path))
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray(),
                (Directory.Exists(folder) ? Directory.GetFiles(folder, "frame-*.jpg") : new string[0])
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray());
        }

        //◆ Establish the selected runner/host/browser/worker/encoder loss at its exact PID+birth boundary.
        //◆ Missing samples and unknown causes remain visible; resource correlation is evidence, not invented causation.
        [Fact]
        public void ProcessLoss_RetainsExactBoundaryAndCpuMemoryCoverageWithoutInventedCausality()
        { throw new System.NotImplementedException(); }

        //◆ Actual Jenkins18/3 archives this run only; repeated/escaped names resolve exact build/test occurrences.
        //◆ Direct links retrieve artifacts without root browsing; structured HTTP500 differs from console text/unknown.
        [Fact]
        public void JenkinsFailures_ResolveExactRunArtifactsAndStructuredErrorsByDirectLinks()
        { throw new System.NotImplementedException(); }

        //◆ A human and fresh AI locate failures, boundaries, resources and qualified evidence using shipped artifacts.
        //◆ Use a packaged selected pair and qualified bytes with the origin unavailable.
        //◆ No private chat, developer cache or live source tree; preserve missing-input limits.
        [Fact]
        public void OfflineInvestigation_FindsFailureEvidenceFromTestNameWithoutPrivateContext()
        { throw new System.NotImplementedException(); }

        private const string CoursePage = "FailureFootageClosedWindowUnion";
        private const string CourseGroup = "Footage";
        private const string CourseRun = "ff-runner-1";
        private const string CourseTest = "ff-script-1";
        private const string CourseAttempt = "ff-attempt-1";
        private const string CourseInvocation = "ff-invocation-1";
        private const string SlimException = "__EXCEPTION__:";
        private const string Void = "/__VOID__/";

        //◆ The two window terms of the profile this case deploys, as the frozen rule reads them: the lead-in
        //◆  SETTINGS-FILE-V1 fixes at exactly 10000 ms, and the 90000 ms active-protection maximum deployed
        //◆  below. Every expected extent here is these two numbers plus the record's own observations.
        private const long LeadInTicks = 10000L * TimeSpan.TicksPerMillisecond;
        private const long ActiveMaximumTicks = 90000L * TimeSpan.TicksPerMillisecond;

        //◆ The cold EstablishSession carries a real Chrome launch inside one authored line cut, so it needs the
        //◆  large setting; the two failing verifications then poll out a short bounded cut of their own. Their
        //◆  10 s lead-ins are much longer than the gap those cuts leave between the two operation starts, which
        //◆  is what makes the overlap positive without a slow test.
        private const string ColdSessionBoundMs = "45000";
        private const string FailingVerifyBoundMs = "3000";

        //◆ Each format's own leading bytes, checked at their own offset so a payload is recognised by its
        //◆  container rather than by the name the record gave it: an ISO base-media "ftyp" box type at 4, and
        //◆  a JPEG start-of-image marker followed by the first segment's marker prefix at 0.
        private static readonly byte[] Mp4Signature = { 0x66, 0x74, 0x79, 0x70 };
        private static readonly byte[] JpegSignature = { 0xFF, 0xD8, 0xFF };

        //◆ This case's own deployed settings plus the two obligations its authored failures actually produce.
        //◆  Both are scoped to ContinuedFailure, the class a continuation-permitted verification failure
        //◆  carries, so a succeeding row asks for nothing and exactly two windows and two still promises are
        //◆  owed. The obligation lines precede end; every other term, the zero worker idle bound included,
        //◆  stays the neutral profile's own.
        private static string FootageAndStills(StockRunnerCase runnerCase)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            lines.Insert(lines.Count - 1, "obligation=VerificationStills,Optional,ContinuedFailure");
            string path = runnerCase.NewFile("evidence-settings-footage-and-stills.txt");
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        //◆ The live profile plus the read-root allowances a review or final-wait mode requires. The page
        //◆  allowances are this case's own: one complete page must hold the whole execution, whose index carries
        //◆  one entry per promised frame of each window, so the cardinality claims rest on a page with no
        //◆  continuation rather than on a bounded slice.
        private static Dictionary<string, string> Reading(StockRunnerCase runnerCase)
        {
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            environment["MEGA_REVIEW_MAX_CONCURRENT_READS"] = "4";
            environment["MEGA_REVIEW_PAGE_ITEMS"] = "8192";
            environment["MEGA_REVIEW_PAGE_BYTES"] = "8388608";
            environment["MEGA_REVIEW_SOURCE_PAGE_FACTS"] = "2048";
            environment["MEGA_REVIEW_SOURCE_PAGE_BYTES"] = "1048576";
            environment["MEGA_REVIEW_OUTPUT_BUFFER_BYTES"] = "65536";
            environment["MEGA_REVIEW_MAX_OUTPUT_BYTES"] = "33554432";
            return environment;
        }

        //◆ One rows read of exactly this execution's own binding, bounded by this case's own page allowance. No
        //◆  role or availability filter is applied: every group this case counts has to come from one fold.
        private static JsonDocument Rows(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation)
        {
            CommandRun rows = runnerCase.Command(read, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--max-items", "8000", "--max-bytes", "8388608", "--format", "json");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            return JsonDocument.Parse(rows.Output);
        }

        //◆ One whole page: Found alone is not completeness, because a truncated evidence page still reports
        //◆  Found with a non-null continuation, which would silently hide a second window, job or artifact.
        private static void CompletePage(JsonElement answer)
        {
            Assert.Equal("Found", answer.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
        }

        //◆ The activation this execution actually recorded, located by its execution alone.
        private static string Activation(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution)
        {
            CommandRun locate = runnerCase.Command(read, "--mega-review", "locate", "--execution", execution,
                "--max-items", "2", "--max-bytes", "1048576", "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
            {
                JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                Assert.Equal(1, items.GetArrayLength());
                JsonElement binding = items[0].GetProperty("binding");
                Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                string activation = binding.GetProperty("activationId").GetString();
                Assert.False(string.IsNullOrEmpty(activation), locate.Describe());
                return activation;
            }
        }

        //◆ One authored row per row number, as this page records it: its distinct admission identities, the
        //◆  frozen operation budget, the operation-start observation the window rule derives From from, and the
        //◆  ending observation that bounds To. The record's own append order is the version order, so the last
        //◆  recorded version of an admission carries that row's standing result and ending.
        private static Dictionary<int, AuthoredOperation> Operations(JsonElement answer)
        {
            var rows = new Dictionary<int, AuthoredOperation>();
            foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
            {
                JsonElement command = entry.GetProperty("command");
                if (command.ValueKind == JsonValueKind.Null) continue;
                JsonElement admission = command.GetProperty("admission");
                if (admission.ValueKind == JsonValueKind.Null) continue;
                JsonElement meaning = admission.GetProperty("meaning");
                int row = meaning.GetProperty("row").GetInt32();
                AuthoredOperation operation;
                if (!rows.TryGetValue(row, out operation))
                {
                    operation = new AuthoredOperation();
                    rows[row] = operation;
                }
                string identity = admission.GetProperty("reference").GetProperty("admissionId").GetString();
                if (!operation.Admissions.Contains(identity)) operation.Admissions.Add(identity);
                operation.BudgetTicks = Number(meaning.GetProperty("effectiveTimeoutTicks"));
                JsonElement started = admission.GetProperty("started");
                if (started.ValueKind != JsonValueKind.Null)
                {
                    operation.StartedDomain = started.GetProperty("clockDomain").GetString();
                    operation.StartedTick = Number(started.GetProperty("receiptTick"));
                }
                JsonElement result = command.GetProperty("result");
                if (result.ValueKind == JsonValueKind.Null) continue;
                operation.ResultKind = result.GetProperty("kind").GetString();
                JsonElement observations = result.GetProperty("observations");
                if (observations.ValueKind == JsonValueKind.Null) continue;
                JsonElement ended = observations.GetProperty("observed");
                if (ended.ValueKind == JsonValueKind.Null) continue;
                operation.EndedDomain = ended.GetProperty("clockDomain").GetString();
                operation.EndedTick = Number(ended.GetProperty("receiptTick"));
            }
            return rows;
        }

        //◆ One recorded failing operation whose own start, ending and budget are all established in one clock
        //◆  domain. An absent coordinate cannot be substituted, so it is this failure rather than a guess.
        private static AuthoredOperation Failing(Dictionary<int, AuthoredOperation> rows, int row)
        {
            AuthoredOperation operation = rows[row];
            Assert.Equal("Failed", operation.ResultKind);
            Assert.False(string.IsNullOrEmpty(operation.StartedDomain), "authored row " + row
                + " records no operation start, so no window extent can be derived for it");
            Assert.Equal(operation.StartedDomain, operation.EndedDomain);
            Assert.True(operation.BudgetTicks > 0, "authored row " + row + " froze no operation budget");
            Assert.True(operation.EndedTick >= operation.StartedTick, "authored row " + row + " ended before"
                + " it started: " + operation.StartedTick + " then " + operation.EndedTick);
            return operation;
        }

        //◆ This failing operation's promised extent as the frozen rule derives it: From is its own operation
        //◆  start less the declared lead-in, and To is its ending clamped by the lead-in plus the smaller of
        //◆  its frozen budget and the declared active-protection maximum.
        private static long WindowFrom(AuthoredOperation operation)
        {
            return operation.StartedTick - LeadInTicks;
        }

        private static long WindowTo(AuthoredOperation operation)
        {
            long active = operation.BudgetTicks < ActiveMaximumTicks ? operation.BudgetTicks
                : ActiveMaximumTicks;
            long capped = WindowFrom(operation) + LeadInTicks + active;
            return capped < operation.EndedTick ? capped : operation.EndedTick;
        }

        //◆ Each recorded window's own command and promised frames, read off this execution's raw-input index:
        //◆  one entry per window-and-frame pair, carrying that window's own recorded command. A window naming
        //◆  no command, several, or a frame without an identity is that failure, never a silent skip.
        private static Dictionary<string, WindowMembership> Windows(JsonElement answer)
        {
            var windows = new Dictionary<string, WindowMembership>();
            foreach (JsonElement entry in Roles(answer, "VideoInput"))
            {
                JsonElement raw = entry.GetProperty("rawFrame");
                Assert.NotEqual(JsonValueKind.Null, raw.ValueKind);
                JsonElement ids = entry.GetProperty("windowIds");
                Assert.NotEqual(JsonValueKind.Null, ids.ValueKind);
                Assert.Equal(1, ids.GetArrayLength());
                string windowId = ids[0].GetString();
                WindowMembership membership;
                if (!windows.TryGetValue(windowId, out membership))
                {
                    membership = new WindowMembership();
                    membership.Admission = Attributed(entry);
                    windows[windowId] = membership;
                }
                Assert.Equal(membership.Admission, Attributed(entry));
                string frame = raw.GetProperty("identity").GetString();
                Assert.False(string.IsNullOrEmpty(frame));
                if (!membership.Frames.Contains(frame)) membership.Frames.Add(frame);
                membership.Paths[frame] = raw.GetProperty("relativePath").GetString();
            }
            return windows;
        }

        //◆ The one window of that failing operation; a second window of the same command would mean two
        //◆  promised extents for one failure, so exactly one is required.
        private static string Window(Dictionary<string, WindowMembership> windows, AuthoredOperation operation,
            string which)
        {
            string[] named = windows.Where(window => window.Value.Admission == operation.Admissions[0])
                .Select(window => window.Key).ToArray();
            Assert.True(named.Length == 1, which + " has " + named.Length + " recorded windows carrying frames,"
                + " so its promised footage is not one closed window");
            return named[0];
        }

        //◆ The one command an index entry is attributed to: an established single attribution, never an
        //◆  unknown or shared one.
        private static string Attributed(JsonElement entry)
        {
            JsonElement commands = entry.GetProperty("commands");
            Assert.NotEqual(JsonValueKind.Null, commands.ValueKind);
            Assert.Equal(1, commands.GetArrayLength());
            string admission = commands[0].GetProperty("admissionId").GetString();
            Assert.False(string.IsNullOrEmpty(admission));
            return admission;
        }

        //◆ Whether this qualified artifact binds exactly that promised frame: the frame's own recorded path and
        //◆  its whole content binding. The path alone would accept a rewritten payload of another length or
        //◆  digest at the same name, so both are compared.
        private static bool Binds(JsonElement artifact, JsonElement frame)
        {
            if (artifact.ValueKind == JsonValueKind.Null) return false;
            JsonElement bound = artifact.GetProperty("content");
            JsonElement produced = frame.GetProperty("content");
            return artifact.GetProperty("relativePath").GetString()
                    == frame.GetProperty("relativePath").GetString()
                && bound.GetProperty("length").GetString() == produced.GetProperty("length").GetString()
                && string.Equals(bound.GetProperty("sha256").GetString(),
                    produced.GetProperty("sha256").GetString(), StringComparison.OrdinalIgnoreCase);
        }

        //◆ The index entries of one role, in page order.
        private static List<JsonElement> Roles(JsonElement answer, string role)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in answer.GetProperty("index").EnumerateArray())
                if (entry.GetProperty("role").GetString() == role) found.Add(entry);
            return found;
        }

        //◆ This artifact's own file, with its whole recorded binding checked against the bytes on disk and the
        //◆  declared signature at its own offset. A nonempty digest alone would accept any payload of the same
        //◆  length, so both length and digest are compared; the signature is the format's own, not a name.
        private static long Verified(string root, string execution, JsonElement artifact, byte[] signature,
            int offset)
        {
            string resolved = Resolved(root, execution, artifact.GetProperty("relativePath").GetString());
            Assert.True(File.Exists(resolved), "the execution-relative artifact names no file: " + resolved);
            byte[] bytes = File.ReadAllBytes(resolved);
            JsonElement content = artifact.GetProperty("content");
            Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture),
                content.GetProperty("length").GetString());
            string recorded = content.GetProperty("sha256").GetString();
            string digest = Digest(bytes);
            Assert.True(string.Equals(digest, recorded, StringComparison.OrdinalIgnoreCase),
                "the recorded digest " + recorded + " is not the SHA-256 " + digest + " of " + resolved);
            Assert.True(bytes.Length >= offset + signature.Length,
                "the artifact is too small to carry its own signature: " + resolved);
            var leading = new byte[signature.Length];
            Array.Copy(bytes, offset, leading, 0, signature.Length);
            Assert.Equal(signature, leading);
            return bytes.Length;
        }

        //◆ An artifact path is execution-relative by its producing contract, so it resolves under one root and
        //◆  that execution's own lower-case folder and nowhere else.
        private static string Resolved(string root, string execution, string relativePath)
        {
            Assert.False(string.IsNullOrEmpty(relativePath));
            Assert.False(Path.IsPathRooted(relativePath), "an artifact path is relative: " + relativePath);
            return Path.Combine(root, execution.ToLowerInvariant(), relativePath.Replace('/', '\\'));
        }

        //◆ The payload's own SHA-256 as lowercase hex, the exact form every content-binding producer writes,
        //◆  computed from the read bytes alone so a recorded digest is never compared with itself.
        private static string Digest(byte[] bytes)
        {
            using (SHA256 hash = SHA256.Create())
                return string.Concat(hash.ComputeHash(bytes)
                    .Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }

        //◆ The text values of one JSON array, read from the array itself.
        private static string[] Texts(JsonElement array)
        {
            Assert.NotEqual(JsonValueKind.Null, array.ValueKind);
            var values = new List<string>();
            foreach (JsonElement item in array.EnumerateArray()) values.Add(item.GetString());
            return values.ToArray();
        }

        //◆ One Int64 field of this answer, which the review writer emits as invariant decimal text rather than
        //◆  a JSON number, so a coordinate is never read through a double.
        private static long Number(JsonElement value)
        {
            return long.Parse(value.GetString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        }

        //◆ One authored row's recorded coordinates. StartedTick and EndedTick are meaningful only with their
        //◆  own domain established; Failing is what establishes that before either is used.
        private sealed class AuthoredOperation
        {
            internal readonly List<string> Admissions = new List<string>();
            internal string ResultKind;
            internal string StartedDomain;
            internal string EndedDomain;
            internal long StartedTick;
            internal long EndedTick;
            internal long BudgetTicks;
        }

        //◆ One recorded window's attributed command and its promised frames by identity, with each identity's
        //◆  own recorded relative path.
        private sealed class WindowMembership
        {
            internal readonly List<string> Frames = new List<string>();
            internal readonly Dictionary<string, string> Paths = new Dictionary<string, string>();
            internal string Admission;
        }
    }
}
