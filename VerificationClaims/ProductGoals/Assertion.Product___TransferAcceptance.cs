//◆ Scope: Checks accepted capture windows' exact union job, output binding and retained stills.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class TransferAcceptanceTest
    {
        //◆ Scope:
        //◆   Covers:     Two real continuing failures' accepted windows, their exact union job and output binding,
        //◆               and qualified still promises from window frames or each row's bounded verification image.
        //◆   Excludes:   Physical encoding attempt count, independently decoded sample timing and the full clipping
        //◆               rule matrix. Native encoder cases own decoded overlap; capture-layer cases own clipping.
        [Fact]
        public void FailureFootage_RecordsOneAcceptedUnionJobAndVerifiesItsOutputBindingAndRetainedStills()
        {
            var runnerCase = StockRunnerCase.OwnStage();
            File.AppendAllText(new Uri(runnerCase.Page).LocalPath,
                "<style>@keyframes footage-motion{from{transform:translateX(0)}to{transform:translateX(24px)}}"
                + "#footage-motion{width:16px;height:16px;background:#08a;animation:footage-motion .5s linear infinite alternate}"
                + "</style><div id=\"footage-motion\"></div>", new UTF8Encoding(false));
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            Assert.True(File.Exists(FootageAndStills(runnerCase)), "the owned stage policy was not written");

            SlimRun run = runnerCase.Run(live,
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", CourseAttempt, CourseInvocation, CourseRun,
                    CourseTest),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "SetOperationTimeout", "\t" + ColdSessionBoundMs),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "SetOperationTimeout", "\t" + FailingVerifyBoundMs),
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use two distinct deliberately wrong values against the page's fixed Hello Mega text.
                //◇   Because:    Both verifications must fail as separate authored operations.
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
            Assert.Equal(11, run.Answers.Length);
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution), run.Describe());
            Assert.StartsWith("Passed: ", run.Answers[3]);
            Assert.StartsWith("Passed: ", run.Answers[4]);
            Assert.StartsWith("Passed: ", run.Answers[5]);
            Assert.StartsWith(SlimException, run.Answers[6]);
            Assert.Contains("Failed", run.Answers[6]);
            Assert.StartsWith(SlimException, run.Answers[7]);
            Assert.Contains("Failed", run.Answers[7]);
            Assert.StartsWith("Passed: ", run.Answers[8]);
            Assert.StartsWith("Released: Failed", run.Answers[9]);
            Assert.Equal(Void, run.Answers[10]);
            //◆ BoundInference:
            //◆   From:       Normal stock-runner exit and owned Job drained without force.
            //◆   Warrants:   The owned course completed and no worker remains live.
            //◆   LeavesOpen: Attribution of file writes to a specific process.
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.True(run.Launch.CleanupConfirmed && !run.Launch.ForcedCleanup, run.Describe());

            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            string activation = Activation(runnerCase, read, execution);

            //◆ BoundInference:
            //◆   From:       The bounded shipping final-review wait completing successfully.
            //◆   Warrants:   The accepted source reached final review and publication for this execution.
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
                Assert.Equal("Published", readiness.GetProperty("kind").GetString());
                Assert.Equal(0, readiness.GetProperty("pending").GetArrayLength());
                Assert.Equal(0, readiness.GetProperty("pendingJobs").GetArrayLength());
                Assert.Equal("None", readiness.GetProperty("unavailable").GetString());
                JsonElement body = answer.GetProperty("overview");
                Assert.Equal("1", body.GetProperty("counts").GetProperty("jobs").GetString());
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

                Dictionary<string, WindowMembership> windows = Windows(answer);
                Assert.Equal(2, windows.Count);
                string firstWindow = Window(windows, first, "the first failing operation");
                string secondWindow = Window(windows, second, "the second failing operation");
                Assert.NotEqual(firstWindow, secondWindow);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Read Capture's accepted inputs before comparing the worker's job.
                //◇   Because:    Known frame activity can shorten lead-in; job bounds cannot establish their own union.
                List<WindowFact> accepted = AcceptedWindows(runnerCase.DataRoot, execution, activation,
                    answer.GetProperty("source").GetProperty("evidence"));
                Assert.Equal(2, accepted.Count);
                WindowFact firstInput = AcceptedWindow(accepted, firstWindow, first, windows[firstWindow]);
                WindowFact secondInput = AcceptedWindow(accepted, secondWindow, second, windows[secondWindow]);
                Assert.False(string.IsNullOrEmpty(firstInput.ProfileDigest));
                Assert.Equal(firstInput.ProfileDigest, secondInput.ProfileDigest);
                long firstFrom = firstInput.From.ReceiptTick;
                long firstTo = firstInput.To.ReceiptTick;
                long secondFrom = secondInput.From.ReceiptTick;
                long secondTo = secondInput.To.ReceiptTick;
                Console.WriteLine("accepted footage windows: {0} requestedFrom={1} acceptedFrom={2}; "
                    + "{3} requestedFrom={4} acceptedFrom={5}", firstWindow, first.StartedTick - LeadInTicks,
                    firstFrom, secondWindow, second.StartedTick - LeadInTicks, secondFrom);
                Assert.True(Math.Max(firstFrom, secondFrom) < Math.Min(firstTo, secondTo),
                    "the two accepted capture windows do not overlap positively: ["
                    + firstFrom + "," + firstTo + "] then [" + secondFrom + "," + secondTo + "]");
                long unionFrom = Math.Min(firstFrom, secondFrom);
                long unionTo = Math.Max(firstTo, secondTo);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Require the merged extent to be shorter than the sum of the individual intervals.
                //◇   Because:    Overlapping time must count once in the durable union.
                Assert.True(unionTo - unionFrom < firstTo - firstFrom + (secondTo - secondFrom),
                    "the merged extent " + (unionTo - unionFrom) + " is not shorter than the two windows' sum");

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Require a shared raw frame identity as well as coordinate overlap.
                //◇   Because:    The asserted intersection has recorded footage from both windows.
                Assert.NotEmpty(windows[firstWindow].Frames);
                Assert.NotEmpty(windows[secondWindow].Frames);
                Assert.NotEmpty(windows[firstWindow].Frames.Intersect(windows[secondWindow].Frames).ToArray());

                JsonElement jobs = answer.GetProperty("jobs");
                Assert.Equal(1, jobs.GetArrayLength());
                JsonElement job = jobs[0].GetProperty("job");
                string[] merged = Texts(job.GetProperty("windowIds"));
                Assert.Equal(2, merged.Length);
                Assert.Contains(firstWindow, merged);
                Assert.Contains(secondWindow, merged);
                Assert.Equal(unionFrom, Number(job.GetProperty("firstTick")));
                Assert.Equal(unionTo, Number(job.GetProperty("lastTick")));
                Assert.Equal(first.StartedDomain, job.GetProperty("clockDomain").GetString());
                Assert.Equal(firstInput.ProfileDigest, job.GetProperty("profileDigest").GetString());
                string jobId = job.GetProperty("jobId").GetString();
                Assert.False(string.IsNullOrEmpty(jobId));

                //◆ Scope:
                //◆   Covers:     One accepted completion for the merged job and its matching qualified output binding.
                //◆   Excludes:   Physical encoder invocation count. Idempotent work can leave one accepted record and
                //◆               artifact.
                JsonElement progress = jobs[0].GetProperty("progress");
                Assert.NotEqual(JsonValueKind.Null, progress.ValueKind);
                Assert.Equal(jobId, progress.GetProperty("jobId").GetString());
                Assert.Equal("Completed", progress.GetProperty("standing").GetString());
                JsonElement output = progress.GetProperty("output");
                Assert.NotEqual(JsonValueKind.Null, output.ValueKind);

                List<JsonElement> outputs = Roles(answer, "VideoOutput");
                Assert.Equal(1, outputs.Count);
                //◇ CiteReliedOnFact:
                //◇   Source:     The public Rows read.
                //◇   Fact:       Availability there can remain Unknown without inspecting the payload. The separate
                //◇               disk read establishes the produced file.
                Assert.Equal("Unknown", outputs[0].GetProperty("availability").GetString());
                JsonElement encoded = outputs[0].GetProperty("artifact");
                Assert.NotEqual(JsonValueKind.Null, encoded.ValueKind);
                Assert.Equal(jobId, encoded.GetProperty("jobId").GetString());
                Assert.Equal(VideoRules.Mp4V2RuleId,
                    encoded.GetProperty("qualificationRule").GetString());
                Assert.Equal(output.GetProperty("artifactId").GetString(),
                    encoded.GetProperty("artifactId").GetString());
                Verified(runnerCase.DataRoot, execution, encoded, Mp4Signature, 4);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Compare coverage per still promise and artifact count per distinct selected frame
                //◇               (REQ-029).
                //◇   Because:    Both failures may select one authoritative payload. The recorded producer selections,
                //◇               rather than two assumed distinct frames, determine the required set.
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
                    string admission = Attributed(candidate);
                    Assert.Contains(admission, new[] { first.Admissions[0], second.Admissions[0] });
                    string ownWindow = admission == first.Admissions[0] ? firstWindow : secondWindow;
                    string identity = raw.GetProperty("identity").GetString();
                    if (Number(raw.GetProperty("sequence")) >= 0)
                        Assert.Contains(identity, windows[ownWindow].Frames);
                    else
                    {
                        AuthoredOperation own = admission == first.Admissions[0] ? first : second;
                        AuthoredOperation next = rows[admission == first.Admissions[0] ? 5 : 6];
                        Assert.Equal("frame-still-" + admission, identity);
                        Assert.Equal("frames/" + identity + ".jpg", raw.GetProperty("relativePath").GetString());
                        Assert.Equal(~own.Command.Sequence, Number(raw.GetProperty("sequence")));
                        Assert.DoesNotContain(identity, promised);
                        JsonElement represented = raw.GetProperty("represented");
                        Assert.Equal(own.EndedDomain, represented.GetProperty("clockDomain").GetString());
                        Assert.Equal(own.EndedDomain, next.StartedDomain);
                        Assert.InRange(Number(represented.GetProperty("receiptTick")), own.EndedTick, next.StartedTick);
                    }
                    string path = raw.GetProperty("relativePath").GetString();
                    Assert.False(string.IsNullOrEmpty(path));
                    if (!retainedStills.Contains(path)) retainedStills.Add(path);
                    owning.Add(admission);
                }
                Assert.NotEqual(first.Admissions[0], second.Admissions[0]);
                Assert.Contains(first.Admissions[0], owning);
                Assert.Contains(second.Admissions[0], owning);

                Assert.Equal(retainedStills.Count, qualified.Count);
                foreach (JsonElement entry in qualified)
                {
                    JsonElement still = entry.GetProperty("artifact");
                    Assert.NotEqual(JsonValueKind.Null, still.ValueKind);
                    Assert.Equal(JsonValueKind.Null, still.GetProperty("jobId").ValueKind);
                    Assert.Equal("Jpeg", still.GetProperty("representation").GetString());
                    Assert.Equal(RepresentationRules.JpegV1RuleId,
                        still.GetProperty("qualificationRule").GetString());
                    Assert.Contains(still.GetProperty("relativePath").GetString(), retainedStills);
                }

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Match a still by its frame path, digest and length for each promise.
                //◇   Because:    A shared payload answers for every selecting promise even when its recorded command
                //◇               names only the first qualifier.
                foreach (JsonElement candidate in candidates)
                {
                    JsonElement raw = candidate.GetProperty("rawFrame");
                    JsonElement[] covering = qualified
                        .Where(entry => Binds(entry.GetProperty("artifact"), raw)).ToArray();
                    Assert.True(covering.Length == 1, "the still promise "
                        + candidate.GetProperty("identity").GetString() + " is bound by " + covering.Length
                        + " qualified artifacts rather than exactly one");
                    Assert.True(Verified(runnerCase.DataRoot, execution,
                        covering[0].GetProperty("artifact"), JpegSignature, 0) > 0,
                        raw.GetProperty("relativePath").GetString());
                }

                foreach (string frame in promised)
                {
                    string relativePath = windows[firstWindow].Paths.ContainsKey(frame)
                        ? windows[firstWindow].Paths[frame] : windows[secondWindow].Paths[frame];
                    if (!retainedStills.Contains(relativePath)) reclaimed.Add(relativePath);
                }
                Assert.NotEmpty(reclaimed);
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Compare the nonempty reclaimable inputs with the retained set.
            //◇   Because:    No sweep would leave the reclaimed frames. A blanket sweep would delete retained bytes
            //◇               too.
            string folder = Path.Combine(runnerCase.DataRoot, execution.ToLowerInvariant(), "frames");
            foreach (string relativePath in reclaimed)
                Assert.False(File.Exists(Resolved(runnerCase.DataRoot, execution, relativePath)),
                    "a promised input of the completed job was not reclaimed: " + relativePath);
            Assert.Equal(retainedStills.Select(path => Resolved(runnerCase.DataRoot, execution, path))
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray(),
                (Directory.Exists(folder) ? Directory.GetFiles(folder, "frame-*.jpg") : new string[0])
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray());
            runnerCase.RemovePrivateStage();
        }

        private const string CoursePage = "FailureFootageClosedWindowUnion";
        private const string CourseGroup = "Footage";
        private const string CourseRun = "ff-runner-1";
        private const string CourseTest = "ff-script-1";
        private const string CourseAttempt = "ff-attempt-1";
        private const string CourseInvocation = "ff-invocation-1";
        private const string SlimException = "__EXCEPTION__:";
        private const string Void = "/__VOID__/";

        //◇ CiteReliedOnFact:
        //◇   Source:     The deployed profile and SETTINGS-FILE-V1.
        //◇   Fact:       The lead-in maximum is 10000 ms and active-protection maximum 90000 ms. Authored observations
        //◇               independently bound the accepted capture inputs.
        private const long LeadInTicks = 10000L * TimeSpan.TicksPerMillisecond;
        private const long ActiveMaximumTicks = 90000L * TimeSpan.TicksPerMillisecond;

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give Chrome startup a larger cut and the two failing verifications short cuts.
        //◇   Because:    Up to ten seconds of lead-in permits overlap while the script stays bounded.
        private const string ColdSessionBoundMs = "45000";
        private const string FailingVerifyBoundMs = "3000";

        //◇ CiteReliedOnFact:
        //◇   Source:     Container marker positions used by the case.
        //◇   Fact:       ISO base-media ftyp begins at byte 4. JPEG's start-of-image and first segment marker prefix
        //◇               begin at byte 0.
        private static readonly byte[] Mp4Signature = { 0x66, 0x74, 0x79, 0x70 };
        private static readonly byte[] JpegSignature = { 0xFF, 0xD8, 0xFF };

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Deploy video and still obligations for ContinuedFailure before End.
        //◇   Because:    The two continuing failures owe both forms, while a successful row requests neither. Other
        //◇               terms retain the neutral profile.
        private static string FootageAndStills(StockRunnerCase runnerCase)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            lines.Insert(lines.Count - 1, "obligation=VerificationStills,Optional,ContinuedFailure");
            string path = runnerCase.SettingsFile;
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        private static JsonDocument Rows(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation)
        {
            CommandRun rows = runnerCase.Command(read, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--max-items", "8000", "--max-bytes", "8388608", "--format", "json");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            return JsonDocument.Parse(rows.Output);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Require a null continuation as well as Found.
        //◇   Because:    A truncated page may say Found while hiding a second accepted row.
        private static void CompletePage(JsonElement answer)
        {
            Assert.Equal("Found", answer.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
        }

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

        //◇ CiteReliedOnFact:
        //◇   Source:     Record append order.
        //◇   Fact:       The latest version of a row's admission carries its result and ending. Retain its identity,
        //◇               frozen budget and start observation.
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
                JsonElement reference = admission.GetProperty("reference");
                operation.Command = new CommandReference(reference.GetProperty("executionId").GetString(), identity,
                    Number(reference.GetProperty("sequence")));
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

        //◆ Precondition: The failing operation has its own start, ending and budget in one established clock domain.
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

        private static long WindowTo(AuthoredOperation operation)
        {
            long capped = operation.StartedTick + ActiveMaximumTicks;
            return capped < operation.EndedTick ? capped : operation.EndedTick;
        }

        private static WindowFact AcceptedWindow(List<WindowFact> accepted, string identity,
            AuthoredOperation operation, WindowMembership indexed)
        {
            WindowFact window = Assert.Single(accepted.Where(item => item.WindowId == identity));
            Assert.NotNull(window.Command);
            Assert.Equal(operation.Command.ExecutionId, window.Command.ExecutionId);
            Assert.Equal(operation.Command.AdmissionId, window.Command.AdmissionId);
            Assert.Equal(operation.Command.Sequence, window.Command.Sequence);
            Assert.Equal(TriggerClass.ContinuedFailure, window.TriggerClass);
            Assert.NotNull(window.From);
            Assert.NotNull(window.To);
            Assert.Equal(operation.StartedDomain, window.From.ClockDomain);
            Assert.Equal(operation.StartedDomain, window.To.ClockDomain);
            Assert.InRange(window.From.ReceiptTick, operation.StartedTick - LeadInTicks, operation.StartedTick);
            Assert.Equal(WindowTo(operation), window.To.ReceiptTick);
            Assert.True(window.From.ReceiptTick < window.To.ReceiptTick);
            Assert.Equal(operation.EndedTick > operation.StartedTick + ActiveMaximumTicks, window.Clamped);
            Assert.False(window.Frames.IsDefault);
            Assert.Equal(indexed.Frames.OrderBy(frame => frame, StringComparer.Ordinal).ToArray(),
                window.Frames.Select(frame => frame.Identity).Distinct().OrderBy(frame => frame,
                    StringComparer.Ordinal).ToArray());
            return window;
        }

        //◆ Scope: Reads all accepted windows from the final Rows Evidence prefix and retires its reader and Record.
        private static List<WindowFact> AcceptedWindows(string dataRoot, string execution, string activation,
            JsonElement source)
        {
            JsonElement binding = source.GetProperty("binding");
            var root = new StorageRoot(dataRoot);
            Assert.Equal(dataRoot, binding.GetProperty("root").GetProperty("identity").GetString());
            Assert.Equal(execution, binding.GetProperty("executionId").GetString());
            Assert.Equal(activation, binding.GetProperty("activationId").GetString());
            Assert.Equal("Evidence", source.GetProperty("stream").GetString());
            var prefix = new RecordPrefix(new ExecutionBinding(root, execution, activation), RecordStream.Evidence,
                source.GetProperty("sourceId").GetString(), Number(source.GetProperty("end")),
                Number(source.GetProperty("lastSequence")), source.GetProperty("chainDigest").GetString());
            var time = TimeProvider.System;
            var cut = new MonotonicCut(time.GetTimestamp(), TimeSpan.FromSeconds(10));
            ExecutionFactsOffer record = ExecutionFactsBox.Create(time, 1048576L);
            IEvidenceFactReader reader = null;
            Exception primary = null;
            try
            {
                RecordReadStatus opened = record.Read.OpenEvidence(root, prefix, out reader, out RecordFault fault,
                    out ReaderCloseAnswer close, cut, CancellationToken.None);
                Assert.True(opened == RecordReadStatus.Read && fault == RecordFault.None && close != null
                    && close.Status == ReaderCloseStatus.Retired && close.Fault == RecordFault.None,
                    "Evidence open: " + opened + "/" + fault + "; close: "
                    + (close == null ? "absent" : close.Status + "/" + close.Fault));
                Assert.NotNull(reader);
                var windows = new List<WindowFact>();
                long next = 0;
                while (true)
                {
                    EvidencePage page = reader.ReadNext(32, prefix.End, cut, CancellationToken.None);
                    Assert.NotNull(page);
                    Assert.Equal(RecordFault.None, page.Fault);
                    if (page.Status == RecordReadStatus.End)
                    {
                        Assert.Equal(prefix.LastSequence + 1, page.NextSequence);
                        break;
                    }
                    Assert.Equal(RecordReadStatus.Read, page.Status);
                    Assert.NotNull(page.Prefix);
                    Assert.Equal(prefix.SourceId, page.Prefix.SourceId);
                    Assert.Equal(prefix.End, page.Prefix.End);
                    Assert.Equal(prefix.LastSequence, page.Prefix.LastSequence);
                    Assert.Equal(prefix.ChainDigest, page.Prefix.ChainDigest);
                    Assert.True(page.NextSequence > next && page.NextSequence <= prefix.LastSequence + 1);
                    next = page.NextSequence;
                    Assert.False(page.Facts.IsDefault);
                    foreach (RecordedEvidence fact in page.Facts)
                    {
                        Assert.NotNull(fact);
                        if (fact.Kind != EvidenceFactKind.Window) continue;
                        Assert.NotNull(fact.Window);
                        windows.Add(fact.Window);
                    }
                }
                return windows;
            }
            catch (Exception failure)
            {
                primary = failure;
                throw;
            }
            finally
            {
                var cleanup = new List<Exception>();
                var closeCut = new MonotonicCut(time.GetTimestamp(), TimeSpan.FromSeconds(10));
                try
                {
                    if (reader != null)
                    {
                        ReaderCloseAnswer closed = reader.Close(closeCut, CancellationToken.None);
                        Assert.NotNull(closed);
                        Assert.Equal(ReaderCloseStatus.Retired, closed.Status);
                        Assert.Equal(RecordFault.None, closed.Fault);
                    }
                }
                catch (Exception failure) { cleanup.Add(failure); }
                try
                {
                    RecordCloseAnswer closed = record.Control.Close(closeCut, CancellationToken.None);
                    Assert.NotNull(closed);
                    Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
                    Assert.Equal(RecordFault.None, closed.Fault);
                }
                catch (Exception failure) { cleanup.Add(failure); }
                if (cleanup.Count != 0)
                {
                    if (primary != null) cleanup.Insert(0, primary);
                    throw new AggregateException("accepted-window read or retirement failed", cleanup);
                }
            }
        }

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

        private static string Window(Dictionary<string, WindowMembership> windows, AuthoredOperation operation,
            string which)
        {
            string[] named = windows.Where(window => window.Value.Admission == operation.Admissions[0])
                .Select(window => window.Key).ToArray();
            Assert.True(named.Length == 1, which + " has " + named.Length + " recorded windows carrying frames,"
                + " so its promised footage is not one closed window");
            return named[0];
        }

        private static string Attributed(JsonElement entry)
        {
            JsonElement commands = entry.GetProperty("commands");
            Assert.NotEqual(JsonValueKind.Null, commands.ValueKind);
            Assert.Equal(1, commands.GetArrayLength());
            string admission = commands[0].GetProperty("admissionId").GetString();
            Assert.False(string.IsNullOrEmpty(admission));
            return admission;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare path, byte length and digest to the promised frame.
        //◇   Because:    Path alone would accept different bytes written to the same name.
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

        private static List<JsonElement> Roles(JsonElement answer, string role)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in answer.GetProperty("index").EnumerateArray())
                if (entry.GetProperty("role").GetString() == role) found.Add(entry);
            return found;
        }

        //◆ Scope:
        //◆   Covers:     Compare the actual file's byte count, SHA-256 and expected marker at the format's offset
        //◆               against its recorded binding.
        //◆   Excludes:   Independent decoding or verifying the rendered sample timeline.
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

        //◇ CiteReliedOnFact:
        //◇   Source:     The artifact producing contract.
        //◇   Fact:       Resolve the execution-relative path under this root and the execution's lowercase folder.
        private static string Resolved(string root, string execution, string relativePath)
        {
            Assert.False(string.IsNullOrEmpty(relativePath));
            Assert.False(Path.IsPathRooted(relativePath), "an artifact path is relative: " + relativePath);
            return Path.Combine(root, execution.ToLowerInvariant(), relativePath.Replace('/', '\\'));
        }

        private static string Digest(byte[] bytes)
        {
            using (SHA256 hash = SHA256.Create())
                return string.Concat(hash.ComputeHash(bytes)
                    .Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }

        private static string[] Texts(JsonElement array)
        {
            Assert.NotEqual(JsonValueKind.Null, array.ValueKind);
            var values = new List<string>();
            foreach (JsonElement item in array.EnumerateArray()) values.Add(item.GetString());
            return values.ToArray();
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The shipping review representation.
        //◇   Fact:       Read Int64 from invariant decimal text so coordinates never pass through a double.
        private static long Number(JsonElement value)
        {
            return long.Parse(value.GetString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        }

        private sealed class AuthoredOperation
        {
            internal readonly List<string> Admissions = new List<string>();
            internal CommandReference Command;
            internal string ResultKind;
            internal string StartedDomain;
            internal string EndedDomain;
            internal long StartedTick;
            internal long EndedTick;
            internal long BudgetTicks;
        }

        private sealed class WindowMembership
        {
            internal readonly List<string> Frames = new List<string>();
            internal readonly Dictionary<string, string> Paths = new Dictionary<string, string>();
            internal string Admission;
        }
    }
}
