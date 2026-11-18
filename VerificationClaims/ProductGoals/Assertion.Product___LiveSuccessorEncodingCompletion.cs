//◆ Scope: Owed video beside a successor: outstanding command, held deletion, unconfirmed release, concluded course.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class LiveSuccessorEncodingCompletionProductTest
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give both attempts distinct authored labels.
        //◇   Because:    Shipping Locate can select each execution independently of folder name or observed order.
        private const string OriginalPage = "LiveSuccessorEncodingCompletionOriginal";
        private const string SuccessorPage = "LiveSuccessorEncodingCompletionSuccessor";
        private const string CourseGroup = "Successor";
        private const string OriginalAttempt = "lsc-attempt-original";
        private const string SuccessorAttempt = "lsc-attempt-successor";
        private const string SlimException = "__EXCEPTION__:";
        private const string Void = "/__VOID__/";

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Allow the real Chrome launch its own line budget and give the held navigation 90 seconds.
        //◇   Because:    The held line stays inside REQ-021 and the fixture's 120-second row budget.
        private const string SessionBoundMs = "45000";
        private const string HeldSessionBoundMs = "90000";
        private const string MarkerBoundMs = "60000";

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Count the authored calls to the verification ordinal.
        //◇   Because:    BeginHeldCourse recognizes the seventh next-call or next-make entry, not its method name.
        private const int VerifyPropertyOutstandingOrdinal = 7;

        //◆ Precondition: Require a complete Evidence page for cardinality. A larger item allowance does not establish
        //◆               completeness.
        private const string RowPageItems = "4608";
        private const string RowPageBytes = "4194304";

        private const string HeldOriginalPage = "HeldInputReclamationOriginal";
        private const string HeldSuccessorPage = "HeldInputReclamationSuccessor";
        private const string HeldOriginalAttempt = "hir-attempt-original";
        private const string HeldSuccessorAttempt = "hir-attempt-successor";
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the Ready and Owed waits distinct inner bounds within the review Job's 60 seconds.
        //◇   Because:    The Owed control gives premature publication time to surface while preserving budget for
        //◇               report writing and retirement.
        private const string OwedWaitSeconds = "30";
        private const string ReadyWaitSeconds = "30";
        //◇ CiteReliedOnFact:
        //◇   Source:     The shipping recovery command shape.
        //◇   Fact:       It takes EXECUTION ACTIVATION without an idle argument. The watch allows the worker's
        //◇               60-second default and natural exit.
        private const int RecoveryWatchMs = 180000;

        private static readonly TimeSpan CompletionWait = TimeSpan.FromMinutes(3);
        private static readonly TimeSpan PollStep = TimeSpan.FromMilliseconds(250);
        private static readonly TimeSpan FrameWait = TimeSpan.FromSeconds(120);
        private static readonly TimeSpan ConflictingOpenWait = TimeSpan.FromSeconds(120);
        private static readonly TimeSpan NavigationWait = TimeSpan.FromSeconds(120);

        private const string ReleasedPage = "UnconfirmedReleaseOriginal";
        private const string ReleasedSuccessorPage = "UnconfirmedReleaseSuccessor";
        private const string ReleasedAttempt = "ucr-attempt-original";
        private const string ReleasedSuccessorAttempt = "ucr-attempt-successor";
        private const string ReleasedRunner = "ucr-runner-1";
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the original 150 authored seconds and wait up to two minutes for its host's exit.
        //◇   Because:    Its rows and the fixture's 60-second retire budget then end before its own deadline,
        //◇               so Dispose answers owed and the release stays unconfirmed.
        private const string ReleasedDurationSeconds = "150";
        private const string ReleasedHostExitBoundMs = "120000";
        private const string ReleaseMarkerBoundMs = "180000";
        private const int ReleaseStepsBudgetMs = 420000;
        private const int ReleaseCourseBoundMs = 540000;
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Join the course within its own outer bound plus one minute.
        //◇   Because:    The owned Job ends the course at that bound at the latest, and the minute covers its
        //◇               termination, drain observation and report reads.
        private static readonly TimeSpan ReleaseCourseJoin = TimeSpan.FromMilliseconds(ReleaseCourseBoundMs + 60000);
        private const int SharingViolation = unchecked((int)0x80070020);
        private static readonly TimeSpan WriterWait = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan ReportWait = TimeSpan.FromMinutes(5);

        private const string ConcludedStarterPage = "ConcludedCourseStarter";
        private const string ConcludedPage = "ConcludedCourseOriginal";
        private const string ConcludedSuccessorPage = "ConcludedCourseSuccessor";
        private const string ConcludedStarterAttempt = "ccr-attempt-starter";
        private const string ConcludedAttempt = "ccr-attempt-original";
        private const string ConcludedSuccessorAttempt = "ccr-attempt-successor";
        private const string ConcludedRunner = "ccr-runner-1";
        private const string ConcludedReleaseTimeoutMs = "5000";
        private const string ConcludedFailureTailMs = "10000";
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the worker a 20-second idle bound.
        //◇   Because:    It outlasts the steps from the predecessor's publication to the successor's first row,
        //◇               and the starter's worker and the predecessor's queued one, each retiring after its own idle
        //◇               bound in turn, still exit within the course's 60-second drain after the runner exits.
        private const string ConcludedWorkerIdleBoundMs = "20000";
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Wait at most 10 seconds for the predecessor's Commands writer to be given back.
        //◇   Because:    A worker that keeps the course until it retires holds it for its whole 20-second idle
        //◇               bound after the pass that published, so the wait tells a pass-boundary release from one at
        //◇               exit.
        private static readonly TimeSpan ConcludedWriterWait = TimeSpan.FromSeconds(10);

        //◆ Scope:
        //◆   Covers:     A held open on the original's promised frame, a real outstanding successor command, and
        //◆               natural completion through the shipping read.
        //◆   Excludes:   An inferred native processing phase or seeded job, grant, process event or artifact.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe an absent outcome and held open rather than a Processing row.
        //◇   Because:    Recovery never records a Processing row. Before an outcome it records at most one
        //◇               outputless Pending row, a first pass's CPU hold, which names no native phase.
        [Fact]
        public void AcceptedVideoCompletes_WhileTheSuccessorExecutionsOwnAuthoredCommandIsOutstanding_ThenThatCommandPassesAndReleases()
        {
            JsonElement loadProof = ReadPrivateLoadProof();
            var runnerCase = StockRunnerCase.OwnStage();
            AnimateOriginalPage(runnerCase);
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            WritePrivateReceivingPolicy(loadProof, runnerCase);
            WritePrivateLoadPhase(loadProof, "case-start", runnerCase, null, null);

            LiveSuccessorVideoCourse.Run(runnerCase, course =>
            {
                string exclusion = Path.Combine(runnerCase.DataRoot, ".worker-exclusion");
                Directory.CreateDirectory(exclusion);
                Dictionary<string, string> read = runnerCase.CompleteEnvironment();
                string execution;
                string activation;
                using (var dispatch = new FileStream(Path.Combine(exclusion, "run.lock"),
                    FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                {
                    course.BeginHeldCourse(live, new[]
                    {
                        StockRunnerCase.Step("make-as", "original"),
                        StockRunnerCase.Step("call-as", "original", "BeginExecution", OriginalAttempt,
                            "lsc-invocation-1", "lsc-runner-1", "lsc-script-1"),
                        StockRunnerCase.Step("call-as", "original", "ExecutionIdentity"),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", OriginalPage, "1", CourseGroup,
                            "SetOperationTimeout", "\t" + SessionBoundMs),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", OriginalPage, "2", CourseGroup,
                            "EstablishSession", runnerCase.Page),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", OriginalPage, "3", CourseGroup,
                            "ResetOperationTimeout", ""),
                        //◇ JustifyNonobviousChoice:
                        //◇   Choice:     Author the wrong expectation for the page's known greeting.
                        //◇   Because:    The fixture must produce a continued failure before the frame can be held.
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", OriginalPage, "4", CourseGroup,
                            "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                        //◆ Precondition: Observe BeginHeldCourse's hold marker before dispatching the original
                        //◆               EndSession that closes capture.
                        StockRunnerCase.Step("await-marker", course.MarkerFile, course.MarkerNonce, MarkerBoundMs),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", OriginalPage, "5", CourseGroup,
                            "EndSession", ""),
                        StockRunnerCase.Step("call-as", "original", "EndExecution"),
                        StockRunnerCase.Step("call-as", "original", "Dispose"),
                        StockRunnerCase.Step("make-as", "successor"),
                        StockRunnerCase.Step("call-as", "successor", "BeginExecution", SuccessorAttempt,
                            "lsc-invocation-2", "lsc-runner-2", "lsc-script-2"),
                        StockRunnerCase.Step("call-as", "successor", "ExecutionIdentity"),
                        StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", SuccessorPage, "1",
                            CourseGroup, "SetOperationTimeout", "\t" + HeldSessionBoundMs),
                        StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", SuccessorPage, "2",
                            CourseGroup, "EstablishSession", course.StartLocation),
                        StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", SuccessorPage, "3",
                            CourseGroup, "EndSession", ""),
                        StockRunnerCase.Step("call-as", "successor", "EndExecution"),
                        StockRunnerCase.Step("call-as", "successor", "Dispose"),
                    }, VerifyPropertyOutstandingOrdinal, FrameWait);

                    //◆ BoundInference:
                    //◆   From:       The held navigation reaches the loopback barrier.
                    //◆   Warrants:   The successor's own authored command is outstanding.
                    Assert.True(course.AwaitNavigationRequest(NavigationWait),
                        "the successor's navigation never reached " + course.StartLocation
                            + "; other connections answered: "
                            + course.OtherRequests.ToString(CultureInfo.InvariantCulture));
                    Assert.Equal("/" + course.NavigationNonce, course.RequestTarget);

                    CommandRun located = LocateAttempt(runnerCase, read, OriginalAttempt);
                    Assert.True(located.Launch.NormalCompletion && located.Launch.SingleProcess, located.Describe());
                    Assert.Equal(0, located.Launch.ExitCode);
                    using (JsonDocument document = JsonDocument.Parse(located.Output))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        Assert.Equal("Page", answer.GetProperty("status").GetString());
                        JsonElement items = answer.GetProperty("items");
                        Assert.Equal(1, items.GetArrayLength());
                        JsonElement binding = items[0].GetProperty("binding");
                        execution = binding.GetProperty("executionId").GetString();
                        activation = binding.GetProperty("activationId").GetString();
                        Assert.False(string.IsNullOrEmpty(execution) || string.IsNullOrEmpty(activation),
                            located.Describe());
                        Assert.Equal(OriginalAttempt, items[0].GetProperty("activation")
                            .GetProperty("externalReferences").GetProperty("attempt").GetString());

                        //◆ Scope:        The original's already recorded terminal, release and retirement while
                        //◆               finalization remains owed.
                        JsonElement readiness = items[0].GetProperty("readiness");
                        Assert.Equal("TerminalPendingWork", readiness.GetProperty("kind").GetString());
                        Assert.Equal("None", readiness.GetProperty("unavailable").GetString());
                        Assert.Contains("FinalizeOwed", Texts(readiness.GetProperty("pending")));
                        int videoItems = 0;
                        foreach (JsonElement item in readiness.GetProperty("completeness").GetProperty("items").EnumerateArray())
                        {
                            if (item.GetProperty("source").GetString() != "FailureVideo") continue;
                            videoItems++;
                            Assert.Equal("Pending", item.GetProperty("standing").GetString());
                            Assert.Equal("0", item.GetProperty("missing").GetString());
                        }
                        Assert.Equal(1, videoItems);
                    }

                    string pendingReport = runnerCase.NewFile("live-successor-pending-wait.txt");
                    CommandRun pending = runnerCase.Command(read, "--mega-final-wait", "--report-file",
                        pendingReport, "--execution", execution, activation, "--timeout-seconds", "2", "--poll-ms", "250");
                    Assert.True(pending.Launch.NormalCompletion && pending.Launch.SingleProcess, pending.Describe());
                    Assert.Equal(3, pending.Launch.ExitCode);
                    string selection = Assert.Single(Array.FindAll(File.ReadAllLines(pendingReport),
                        line => line.StartsWith("  0: TerminalPendingWork", StringComparison.Ordinal)));
                    int duties = selection.IndexOf("; pending: ", StringComparison.Ordinal);
                    Assert.True(duties >= 0, selection);
                    Assert.Contains("FinalizeOwed", selection.Substring(duties + "; pending: ".Length)
                        .Split(new[] { ", " }, StringSplitOptions.None));

                    using (JsonDocument document = JsonDocument.Parse(VideoRows(runnerCase, read, execution,
                        activation, "VideoOutput").Output))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        Assert.Equal("Found", answer.GetProperty("status").GetString());
                        Assert.Equal(0, answer.GetProperty("jobs").GetArrayLength());
                    }
                    WritePrivateLoadPhase(loadProof, "pending", runnerCase, execution, activation);
                    if (loadProof.GetProperty("arm").GetString() == "normal")
                    {
                        using (var joined = EventWaitHandle.OpenExisting(loadProof.GetProperty("ackEvent").GetString()))
                            Assert.True(joined.WaitOne(int.Parse(MarkerBoundMs, CultureInfo.InvariantCulture)),
                                "the separate Normal load Job did not confirm normal retirement");
                        WritePrivateLoadPhase(loadProof, "normal-joined", runnerCase, execution, activation);
                    }
                }

                Assert.True(course.AwaitConflictingFrameOpen(ConflictingOpenWait),
                    "no conflicting open of the held frame " + course.HeldFrame + " arrived");

                //◆ BoundInference:
                //◆   From:       One accepted job with no outcome row or qualified output.
                //◆   Warrants:   Acceptance without a completion or qualified output. A CPU hold can already stand.
                //◆   LeavesOpen: The job’s native phase.
                string job;
                using (JsonDocument document = JsonDocument.Parse(VideoRows(runnerCase, read, execution,
                    activation, "VideoOutput").Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Found", answer.GetProperty("status").GetString());
                    Assert.Equal(0, answer.GetProperty("index").GetArrayLength());
                    JsonElement jobs = answer.GetProperty("jobs");
                    Assert.Equal(1, jobs.GetArrayLength());
                    job = jobs[0].GetProperty("job").GetProperty("jobId").GetString();
                    Assert.False(string.IsNullOrEmpty(job), "the worker did not expose its job identity");
                    AssertWithoutOutcome(jobs[0]);
                }

                //◆ Precondition: Bind the held frame to the original execution before using the open as evidence.
                Assert.StartsWith(Path.Combine(runnerCase.DataRoot, execution) + Path.DirectorySeparatorChar,
                    course.HeldFrame, StringComparison.OrdinalIgnoreCase);

                //◆ Duty:
                //◆   Actor:      The case.
                //◆   Do:         Release only the held open, with no recovery launch, termination or teardown.
                course.ReleaseFrameRead();
                CommandRun wait = runnerCase.Command(read, "--mega-final-wait", "--report-file",
                    runnerCase.NewFile("live-successor-final-wait.txt"), "--execution", execution, activation,
                    "--timeout-seconds", "30", "--poll-ms", "250");
                Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
                //◆ BoundInference:
                //◆   From:       Exit zero of the bounded public read-only wait.
                //◆   Warrants:   The original reached Ready and its accepted video is Published.
                Assert.Equal(0, wait.Launch.ExitCode);
                WritePrivateLoadPhase(loadProof, "ready", runnerCase, execution, activation);

                //◆ BoundInference:
                //◆   From:       Published before the case answers the held successor response.
                //◆   Warrants:   Original completion occurs while the successor's command is still outstanding.
                Assert.False(course.CourseEnded, "the course ended before the held navigation was answered");

                course.AnswerNavigation();
                Assert.Null(course.AnswerFault);
                SlimRun run = course.AwaitCourse(LiveSuccessorVideoCourse.CourseJoin);

                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Null(run.Transport);
                Assert.Equal(18, run.Answers.Length);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Compare the identity read mid-course with the fixture's own answer.
                //◇   Because:    The case cannot attribute original completion to a different execution.
                Assert.Equal(execution, run.Answers[2], true);
                Assert.StartsWith("Passed: ", run.Answers[3]);
                Assert.StartsWith("Passed: ", run.Answers[4]);
                Assert.StartsWith("Passed: ", run.Answers[5]);
                Assert.StartsWith(SlimException, run.Answers[6]);
                Assert.Contains("FailedContinue", run.Answers[6]);
                Assert.StartsWith("Passed: ", run.Answers[7]);
                Assert.Contains(run.Answers[8], new[] { "Released: Failed", "Released: outcome unknown" });
                Assert.Equal(Void, run.Answers[9]);

                string successor = run.Answers[12];
                Assert.False(string.IsNullOrEmpty(successor)
                    || successor.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
                Assert.NotEqual(execution, successor);
                //◆ Precondition: Observe acceptance of the authored 90-second line setting before using that budget for
                //◆               the overlap.
                Assert.StartsWith("Passed: ", run.Answers[13]);
                Assert.StartsWith("Passed: ", run.Answers[14]);
                Assert.StartsWith("Passed: ", run.Answers[15]);
                Assert.Contains(run.Answers[16], new[] { "Released: Succeeded", "Released: outcome unknown" });
                Assert.Equal(Void, run.Answers[17]);

                //◆ Scope:        Normal stock runner exit, actual owned Job drain and observed cleanup.
                Assert.Equal("0", run.RunnerExit);
                Assert.True(run.Drained, run.Describe());
                Assert.True(run.Launch.CleanupConfirmed && !run.Launch.ForcedCleanup, run.Describe());

                AssertDurableNormalEnd(runnerCase, read, execution, activation, "Failed");

                CommandRun successorLocated = LocateAttempt(runnerCase, read, SuccessorAttempt);
                Assert.True(successorLocated.Launch.NormalCompletion && successorLocated.Launch.SingleProcess,
                    successorLocated.Describe());
                Assert.Equal(0, successorLocated.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(successorLocated.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Page", answer.GetProperty("status").GetString());
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                    JsonElement item = Assert.Single(answer.GetProperty("items").EnumerateArray());
                    JsonElement binding = item.GetProperty("binding");
                    Assert.Equal(successor, binding.GetProperty("executionId").GetString(), true);
                    Assert.Equal(SuccessorAttempt, item.GetProperty("activation")
                        .GetProperty("externalReferences").GetProperty("attempt").GetString());
                    string successorActivation = binding.GetProperty("activationId").GetString();
                    Assert.False(string.IsNullOrEmpty(successorActivation), successorLocated.Describe());
                    AssertDurableNormalEnd(runnerCase, read, successor, successorActivation, "Succeeded");
                }

                //◆ BoundInference:
                //◆   From:       One Completed job and its one qualified indexed output.
                //◆   Warrants:   The original job and its recorded output converge without duplicate durable
                //◆               membership. The record's Unknown availability needs a separate physical byte check.
                //◆   LeavesOpen: Whether an internal retry occurred.
                CommandRun rows = VideoRows(runnerCase, read, execution, activation, "VideoOutput");
                string relativePath;
                string length;
                string sha256;
                using (JsonDocument document = JsonDocument.Parse(rows.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Found", answer.GetProperty("status").GetString());
                    JsonElement jobs = answer.GetProperty("jobs");
                    Assert.Equal(1, jobs.GetArrayLength());
                    Assert.Equal(job, jobs[0].GetProperty("job").GetProperty("jobId").GetString());
                    JsonElement progress = jobs[0].GetProperty("progress");
                    Assert.NotEqual(JsonValueKind.Null, progress.ValueKind);
                    Assert.Equal("Completed", progress.GetProperty("standing").GetString());

                    JsonElement index = answer.GetProperty("index");
                    Assert.Equal(1, index.GetArrayLength());
                    JsonElement entry = index[0];
                    Assert.Equal("VideoOutput", entry.GetProperty("role").GetString());
                    Assert.Equal("Unknown", entry.GetProperty("availability").GetString());
                    JsonElement artifact = entry.GetProperty("artifact");
                    Assert.NotEqual(JsonValueKind.Null, artifact.ValueKind);
                    Assert.Equal(VideoRules.Mp4V2RuleId,
                        artifact.GetProperty("qualificationRule").GetString());
                    Assert.Equal(job, artifact.GetProperty("jobId").GetString());
                    relativePath = artifact.GetProperty("relativePath").GetString();
                    length = artifact.GetProperty("content").GetProperty("length").GetString();
                    sha256 = artifact.GetProperty("content").GetProperty("sha256").GetString();
                    Assert.Equal(relativePath,
                        progress.GetProperty("output").GetProperty("relativePath").GetString());
                }

                //◆ BoundInference:
                //◆   From:       The held path is one of the job's promised sources.
                //◆   Warrants:   Unpromised-frame cleanup could not select it.
                //◆   LeavesOpen: An identity for the process or code that opened the file.
                using (JsonDocument document = JsonDocument.Parse(VideoRows(runnerCase, read, execution,
                    activation, "VideoInput").Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Found", answer.GetProperty("status").GetString());
                    string held = "frames/" + Path.GetFileName(course.HeldFrame);
                    int found = 0;
                    foreach (JsonElement entry in answer.GetProperty("index").EnumerateArray())
                    {
                        Assert.Equal("VideoInput", entry.GetProperty("role").GetString());
                        if (entry.GetProperty("rawFrame").GetProperty("relativePath").GetString() == held) found++;
                    }
                    Assert.Equal(1, found);
                }

                string produced = Produced(runnerCase.DataRoot, execution, relativePath);
                byte[] bytes = File.ReadAllBytes(produced);
                Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture), length);
                Assert.False(string.IsNullOrEmpty(sha256), produced);
                Assert.True(bytes.Length > 12, "the encoded output is too small to carry a container: " + produced);
                Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));

                AssertPrivateRetainedStills(runnerCase, read, execution, activation, course.HeldFrame);
                WritePrivateLoadPhase(loadProof, "finished", runnerCase, execution, activation);
            });
        }

        //◇ Private measurement: one recorded input selects all arms of this same overlay binary.
        private const string PrivateReceivingSha256 = "d74116f8b32c7521ceac024997206a02567a012e308e1f456fe3450d0f433942";

        private static JsonElement ReadPrivateLoadProof()
        {
            string path = Environment.GetEnvironmentVariable("MEGA_B17_LOAD_PROOF");
            Assert.False(string.IsNullOrEmpty(path), "the private load-proof input is absent");
            byte[] bytes = File.ReadAllBytes(path);
            using (JsonDocument document = JsonDocument.Parse(bytes))
            {
                JsonElement input = document.RootElement.Clone();
                Assert.Equal("mega.b17.private-load/v1", input.GetProperty("schema").GetString());
                Assert.Contains(input.GetProperty("arm").GetString(), new[] { "gate", "normal", "idle" });
                string nonce = input.GetProperty("nonce").GetString();
                Guid parsed;
                Assert.True(Guid.TryParseExact(nonce, "N", out parsed));
                Assert.Equal(Path.GetFullPath(input.GetProperty("directory").GetString()),
                    Path.GetDirectoryName(Path.GetFullPath(path)));
                Assert.Equal("Local\\MegaB17Load-" + nonce + "-phase", input.GetProperty("phaseEvent").GetString());
                Assert.Equal("Local\\MegaB17Load-" + nonce + "-ack", input.GetProperty("ackEvent").GetString());
                Console.WriteLine("private-load arm=" + input.GetProperty("arm").GetString()
                    + " nonce=" + nonce + " input-sha256=" + PrivateLoadSha(bytes));
                return input;
            }
        }

        private static void WritePrivateReceivingPolicy(JsonElement proof, StockRunnerCase runner)
        {
            byte[] bytes = File.ReadAllBytes(proof.GetProperty("receivingSettings").GetString());
            Assert.Equal(PrivateReceivingSha256, PrivateLoadSha(bytes));
            File.WriteAllBytes(runner.SettingsFile, bytes);
            Assert.Equal(PrivateReceivingSha256, PrivateLoadSha(File.ReadAllBytes(runner.SettingsFile)));
        }

        private static string PrivateLoadSha(byte[] bytes)
        {
            using (SHA256 hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        private static void WritePrivateLoadPhase(JsonElement proof, string phase, StockRunnerCase runner,
            string execution, string activation)
        {
            string policy = PrivateLoadSha(File.ReadAllBytes(runner.SettingsFile));
            Assert.Equal(PrivateReceivingSha256, policy);
            string path = Path.Combine(proof.GetProperty("directory").GetString(), phase + ".json");
            using (var output = new FileStream(path + ".writing", FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new Utf8JsonWriter(output))
            {
                writer.WriteStartObject();
                writer.WriteString("phase", phase);
                writer.WriteString("arm", proof.GetProperty("arm").GetString());
                writer.WriteString("nonce", proof.GetProperty("nonce").GetString());
                writer.WriteString("utc", DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture));
                writer.WriteNumber("qpc", Stopwatch.GetTimestamp());
                writer.WriteNumber("qpcFrequency", Stopwatch.Frequency);
                writer.WriteString("dataRoot", runner.DataRoot);
                writer.WriteString("publicationRoot", runner.PublicationRoot);
                writer.WriteString("runtimeImage", runner.RuntimeImage);
                writer.WriteString("settingsFile", runner.SettingsFile);
                writer.WriteString("policySha256", policy);
                writer.WriteString("execution", execution);
                writer.WriteString("activation", activation);
                writer.WriteString("browserImage", runner.CompleteEnvironment()["MEGA_BROWSER_EXECUTABLE"]);
                writer.WriteEndObject();
            }
            File.Move(path + ".writing", path);
            using (var changed = EventWaitHandle.OpenExisting(proof.GetProperty("phaseEvent").GetString())) changed.Set();
            Console.WriteLine("private-load phase=" + phase + " arm=" + proof.GetProperty("arm").GetString());
        }

        //◇ TransferAcceptance's public raw-still projection owns the surviving set; no new reader.
        private static void AssertPrivateRetainedStills(StockRunnerCase runner, Dictionary<string, string> read,
            string execution, string activation, string heldFrame)
        {
            string folder = Path.GetFullPath(Path.Combine(runner.DataRoot, execution, "frames"));
            var retained = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (JsonDocument document = JsonDocument.Parse(VideoRows(runner, read, execution, activation,
                "AdmittedStill").Output))
            {
                foreach (JsonElement entry in document.RootElement.GetProperty("answer").GetProperty("index").EnumerateArray())
                {
                    Assert.Equal("AdmittedStill", entry.GetProperty("role").GetString());
                    JsonElement frame = entry.GetProperty("rawFrame");
                    if (frame.ValueKind == JsonValueKind.Null)
                    {
                        Assert.NotEqual(JsonValueKind.Null, entry.GetProperty("artifact").ValueKind);
                        continue;
                    }
                    string identity = frame.GetProperty("identity").GetString();
                    string relative = frame.GetProperty("relativePath").GetString();
                    Assert.False(string.IsNullOrEmpty(identity) || string.IsNullOrEmpty(relative));
                    Assert.False(Path.IsPathRooted(relative));
                    string path = Path.GetFullPath(Path.Combine(runner.DataRoot, execution, relative));
                    Assert.Equal(folder, Path.GetDirectoryName(path), StringComparer.OrdinalIgnoreCase);
                    string previous;
                    if (retained.TryGetValue(path, out previous)) Assert.Equal(previous, identity);
                    else retained.Add(path, identity);
                }
            }
            var actual = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in Directory.Exists(folder) ? Directory.GetFiles(folder, "*.jpg") : new string[0])
                actual.Add(Path.GetFullPath(path));
            Assert.True(actual.SetEquals(retained.Keys), "surviving JPEGs differ from the exact accepted-still set");
            Assert.Equal(retained.ContainsKey(Path.GetFullPath(heldFrame)), File.Exists(heldFrame));
        }

        //◆ Scope:
        //◆   Covers:     A completed video whose promised input cannot be deleted, then a named recovery that settles
        //◆               finalization after release.
        //◆   Excludes:   The durable input-absence row count. Public rows project VideoInput from window facts.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Share the held input for read and write, never delete.
        //◇   Because:    It denies deletion but admits the encoder's read and the capture's own write of that frame,
        //◇               which may still be open when the frame first appears. An encode failure would leave this
        //◇               setup unproved.
        [Fact]
        public void AcceptedVideosFinalization_StaysOwedWhileItsOwnPromisedInputCannotBeDeleted_ThenOneNamedRecoverySettlesItUnchanged()
        {
            var runnerCase = StockRunnerCase.OwnStage();
            AnimateOriginalPage(runnerCase);
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            Assert.True(File.Exists(RequiredContinuedFailureVideo(runnerCase)), "the owned stage policy was not written");

            LiveSuccessorVideoCourse.Run(runnerCase, course =>
            {
                string exclusion = Path.Combine(runnerCase.DataRoot, ".worker-exclusion");
                Directory.CreateDirectory(exclusion);
                Dictionary<string, string> read = runnerCase.CompleteEnvironment();
                string execution;
                string activation;
                using (var dispatch = new FileStream(Path.Combine(exclusion, "run.lock"),
                    FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                {
                    course.BeginDeniedDeleteCourse(live, new[]
                    {
                        StockRunnerCase.Step("make-as", "original"),
                        StockRunnerCase.Step("call-as", "original", "BeginExecution", HeldOriginalAttempt,
                            "hir-invocation-1", "hir-runner-1", "hir-script-1"),
                        StockRunnerCase.Step("call-as", "original", "ExecutionIdentity"),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", HeldOriginalPage, "1",
                            CourseGroup, "SetOperationTimeout", "\t" + SessionBoundMs),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", HeldOriginalPage, "2",
                            CourseGroup, "EstablishSession", runnerCase.Page),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", HeldOriginalPage, "3",
                            CourseGroup, "ResetOperationTimeout", ""),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", HeldOriginalPage, "4",
                            CourseGroup, "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                        StockRunnerCase.Step("await-marker", course.MarkerFile, course.MarkerNonce, MarkerBoundMs),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", HeldOriginalPage, "5",
                            CourseGroup, "EndSession", ""),
                        StockRunnerCase.Step("call-as", "original", "EndExecution"),
                        StockRunnerCase.Step("call-as", "original", "Dispose"),
                        StockRunnerCase.Step("make-as", "successor"),
                        StockRunnerCase.Step("call-as", "successor", "BeginExecution", HeldSuccessorAttempt,
                            "hir-invocation-2", "hir-runner-2", "hir-script-2"),
                        StockRunnerCase.Step("call-as", "successor", "ExecutionIdentity"),
                        StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", HeldSuccessorPage, "1",
                            CourseGroup, "SetOperationTimeout", "\t" + HeldSessionBoundMs),
                        StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", HeldSuccessorPage, "2",
                            CourseGroup, "EstablishSession", course.StartLocation),
                        StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", HeldSuccessorPage, "3",
                            CourseGroup, "EndSession", ""),
                        StockRunnerCase.Step("call-as", "successor", "EndExecution"),
                        StockRunnerCase.Step("call-as", "successor", "Dispose"),
                    }, VerifyPropertyOutstandingOrdinal, FrameWait);

                    Assert.True(course.AwaitNavigationRequest(NavigationWait),
                        "the successor's navigation never reached " + course.StartLocation
                            + "; other connections answered: "
                            + course.OtherRequests.ToString(CultureInfo.InvariantCulture));
                    Assert.Equal("/" + course.NavigationNonce, course.RequestTarget);

                    CommandRun located = LocateAttempt(runnerCase, read, HeldOriginalAttempt);
                    Assert.True(located.Launch.NormalCompletion && located.Launch.SingleProcess, located.Describe());
                    Assert.Equal(0, located.Launch.ExitCode);
                    using (JsonDocument document = JsonDocument.Parse(located.Output))
                    {
                        JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                        Assert.Equal(1, items.GetArrayLength());
                        JsonElement binding = items[0].GetProperty("binding");
                        execution = binding.GetProperty("executionId").GetString();
                        activation = binding.GetProperty("activationId").GetString();
                        Assert.False(string.IsNullOrEmpty(execution) || string.IsNullOrEmpty(activation),
                            located.Describe());
                        Assert.Equal(HeldOriginalAttempt, items[0].GetProperty("activation")
                            .GetProperty("externalReferences").GetProperty("attempt").GetString());
                    }

                    Assert.StartsWith(Path.Combine(runnerCase.DataRoot, execution) + Path.DirectorySeparatorChar,
                        course.HeldFrame, StringComparison.OrdinalIgnoreCase);
                }

                //◆ Precondition: Reach the original job's actual Completed standing and qualified output under the
                //◆               deletion hold before testing readiness.
                string job;
                string[] jobWindows;
                string relativePath;
                string length;
                string sha256;
                AwaitCompletedVideo(runnerCase, read, execution, activation, course.HeldFrame,
                    out job, out jobWindows, out relativePath, out length, out sha256);

                //◆ Precondition: The held file is still present, belongs to the completed job's named window, and is
                //◆               not shared by an admitted still.
                Assert.True(File.Exists(course.HeldFrame),
                    "the held promised input must still stand: " + course.HeldFrame);
                Assert.Contains(HeldInputWindow(runnerCase, read, execution, activation, course.HeldFrame),
                    jobWindows);
                AssertNoStillConsumes(runnerCase, read, execution, activation, course.HeldFrame);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Read the real supported output and retain its bytes.
                //◇   Because:    Every later phase compares the same output against this independent physical
                //◇               observation.
                string produced = Produced(runnerCase.DataRoot, execution, relativePath);
                byte[] encoded = File.ReadAllBytes(produced);
                Assert.Equal(encoded.Length.ToString(CultureInfo.InvariantCulture), length);
                Assert.False(string.IsNullOrEmpty(sha256), produced);
                Assert.True(encoded.Length > 12, "the encoded output carries no container: " + produced);
                Assert.Equal("ftyp", Encoding.ASCII.GetString(encoded, 4, 4));

                //◆ Precondition: Observe the successor complete and the runner's owned course drain while the deletion
                //◆               hold still stands.
                course.AnswerNavigation();
                Assert.Null(course.AnswerFault);
                SlimRun run = course.AwaitCourse(LiveSuccessorVideoCourse.CourseJoin);
                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Null(run.Transport);
                Assert.Equal(18, run.Answers.Length);
                Assert.Equal(execution, run.Answers[2], true);
                Assert.StartsWith(SlimException, run.Answers[6]);
                Assert.Contains("FailedContinue", run.Answers[6]);
                string successor = run.Answers[12];
                Assert.False(string.IsNullOrEmpty(successor)
                    || successor.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
                Assert.NotEqual(execution, successor);
                Assert.StartsWith("Passed: ", run.Answers[14]);
                //◆ Precondition: Confirm normal stock exit, owned drain and cleanup without force.
                Assert.Equal("0", run.RunnerExit);
                Assert.True(run.Drained, run.Describe());
                Assert.True(run.Launch.CleanupConfirmed && !run.Launch.ForcedCleanup, run.Describe());
                AssertDurableNormalEnd(runnerCase, read, execution, activation, "Failed");
                Assert.True(File.Exists(course.HeldFrame),
                    "the held promised input must still stand after the drain: " + course.HeldFrame);

                //◆ BoundInference:
                //◆   From:       Completed while the held input remains, with final wait DeadlineUnresolved.
                //◆   Warrants:   The video job has finished and execution finalization is still owed.
                AssertFinalWaitUnresolved(runnerCase, read, execution, activation, course.HeldFrame,
                    "while this execution's own promised input was held against deletion");

                course.ReleaseFrameRead();

                //◆ BoundInference:
                //◆   From:       An immediate readiness read after the hold is released and before a kick.
                //◆   Warrants:   Readiness remains owed and the input still exists at that boundary.
                AssertOwedReadiness(runnerCase, read, course.HeldFrame,
                    "after the hold was released and before any recovery was asked for");
                Assert.True(File.Exists(course.HeldFrame),
                    "the released input must still stand before any kick: " + course.HeldFrame);

                //◆ Scope:
                //◆   Covers:     One named shipping recovery of the exact binding, with natural end of its watched
                //◆               cohort.
                //◆   Excludes:   Using worker exit 0 or 1 as proof of settlement. Readiness, file absence and output
                //◆               unchanged recorded descriptor and physical bytes establish it.
                string watchFolder = runnerCase.NewFile("held-input-recovery-watch");
                Directory.CreateDirectory(watchFolder);
                WatchedRecovery kicked = RecoveryWatchLaunch.Run(watchFolder, live, RecoveryWatchMs,
                    "--mega-recover", execution, activation);
                Console.Error.WriteLine("held-input recovery: " + kicked.Describe());
                Assert.True(kicked.Launch.NormalCompletion, kicked.Describe());
                Assert.Equal(RecoveryWatch.Settled, kicked.Launch.ExitCode);
                Assert.True(kicked.Launch.CleanupConfirmed && !kicked.Launch.ForcedCleanup, kicked.Describe());
                Assert.True(kicked.RecoveryExitCode.HasValue, kicked.Describe());
                WatchedMember worker = Assert.Single(Array.FindAll(kicked.Members,
                    member => OwnedSharedWorker(member, kicked.RecoveryPid, runnerCase.DataRoot, execution,
                        activation)));
                Assert.Equal("exited", worker.State);
                Assert.True(worker.ExitCode == 0 || worker.ExitCode == 1, worker.Describe());

                //◆ BoundInference:
                //◆   From:       Ready after the named recovery, held input gone and unchanged verdict, job, artifact
                //◆               and file bytes.
                //◆   Warrants:   Reclamation settled without changing the accepted output.
                //◆   LeavesOpen: Whether the worker did any further internal processing.
                string readyReport = runnerCase.NewFile("held-input-ready-wait.txt");
                CommandRun ready = runnerCase.Command(read, "--mega-final-wait", "--report-file", readyReport,
                    "--execution", execution, activation, "--timeout-seconds", ReadyWaitSeconds,
                    "--poll-ms", "250");
                Assert.True(ready.Launch.NormalCompletion && ready.Launch.SingleProcess, ready.Describe());
                Assert.True(ready.Launch.ExitCode == 0, "the final wait after one named recovery answered exit "
                    + ready.Launch.ExitCode + "; its own report says: "
                    + string.Join(" | ", File.ReadAllLines(readyReport)) + "; the input "
                    + (File.Exists(course.HeldFrame) ? "still stands at " : "is gone from ") + course.HeldFrame);
                Assert.False(File.Exists(course.HeldFrame),
                    "the reclaimed input must actually be gone: " + course.HeldFrame);
                AssertDurableNormalEnd(runnerCase, read, execution, activation, "Failed");
                string settledJob;
                string[] settledWindows;
                string settledPath;
                string settledLength;
                string settledSha256;
                AwaitCompletedVideo(runnerCase, read, execution, activation, course.HeldFrame,
                    out settledJob, out settledWindows, out settledPath, out settledLength, out settledSha256);
                Assert.Equal(job, settledJob);
                Assert.Equal(relativePath, settledPath);
                Assert.Equal(length, settledLength);
                Assert.Equal(sha256, settledSha256);
                Assert.True(SameBytes(encoded, File.ReadAllBytes(Produced(runnerCase.DataRoot, execution,
                        settledPath))),
                    "the retained video is not the exact file this case already read: " + settledPath);
            });
        }

        //◆ Scope:
        //◆   Covers:     An original whose fixture channel closed without End, so its release is never confirmed,
        //◆               ends at its own deadline with its continued-failure video pending behind a held encoder
        //◆               admission. The kicked worker really holds the origin's Commands file, gives it back
        //◆               between its passes while the job stays pending, and the same runner's successor then
        //◆               begins and answers one authored row before the hold is lifted. The video is then
        //◆               published once and drained.
        //◆   Excludes:   A synchronous native encode owning a pass, and a course the worker already settled.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the admission lock of a fresh scope this run's own stage names, the same value in
        //◇               the policy and the held lock.
        //◇   Because:    The real exclusion mechanism is the same, and neither another course nor another copy
        //◇               of this Fact on the machine is stalled by this one's hold.
        [Fact]
        public void PendingVideoOfAnUnconfirmedRelease_LetsTheSameRunnersSuccessorBegin_WhileItsEncoderAdmissionIsHeld()
        {
            var runnerCase = StockRunnerCase.OwnStage();
            AnimateOriginalPage(runnerCase);
            string admissionScope = "unconfirmed-release-" + Guid.NewGuid().ToString("N");
            Assert.True(File.Exists(RequiredContinuedFailureVideo(runnerCase, admissionScope)),
                "the owned stage policy was not written");
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            string marker = runnerCase.NewFile("unconfirmed-release-marker.txt");
            string nonce = Guid.NewGuid().ToString("N");
            string admissionLock = AdmissionLock(admissionScope);
            bool created = false;
            LiveSuccessorVideoCourse owned = null;

            Exception failure = Caught(() => LiveSuccessorVideoCourse.RunUnheld(runnerCase, course =>
            {
                owned = course;
                string execution;
                string activation;
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Create the lock as a new file, then hand the held admission to the course, which
                //◇               releases it before its cleanup join.
                //◇   Because:    The case then owns exactly the file it may later remove. The course's owned work
                //◇               cannot drain while the original's video is held, and a failed release is then
                //◇               reported beside a failed assertion, never instead of it.
                var admission = new FileStream(admissionLock, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                created = true;
                course.TakeCaseHold(admission);
                course.BeginBoundedCourse(live, ReleaseCourseBoundMs, ReleaseStepsBudgetMs, ReleaseCourseJoin,
                    new[]
                    {
                        StockRunnerCase.Step("make-as", "original"),
                        StockRunnerCase.Step("call-as", "original", "BeginExecutionWithDuration", ReleasedAttempt, "ucr-invocation-1", ReleasedRunner, "ucr-script-1",
                            ReleasedDurationSeconds),
                        StockRunnerCase.Step("call-as", "original", "ExecutionIdentity"),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", ReleasedPage, "1",
                            CourseGroup, "SetOperationTimeout", "\t" + SessionBoundMs),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", ReleasedPage, "2",
                            CourseGroup, "EstablishSession", runnerCase.Page),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", ReleasedPage, "3",
                            CourseGroup, "ResetOperationTimeout", ""),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", ReleasedPage, "4",
                            CourseGroup, "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", ReleasedPage, "5",
                            CourseGroup, "EndSession", ""),
                        //◇ CiteReliedOnFact:
                        //◇   Source:     The lost-End release case in NextTestRelease.
                        //◇   Fact:       Dispose closes the channel without End or AwaitRelease, so the gate
                        //◇               holds no confirmed release and no reported terminal.
                        StockRunnerCase.Step("call-as", "original", "Dispose"),
                        StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, ReleasedHostExitBoundMs),
                        StockRunnerCase.Step("await-marker", marker, nonce, ReleaseMarkerBoundMs),
                        StockRunnerCase.Step("make-as", "successor"),
                        StockRunnerCase.Step("call-as", "successor", "BeginExecution", ReleasedSuccessorAttempt, "ucr-invocation-2", ReleasedRunner, "ucr-script-2"),
                        StockRunnerCase.Step("call-as", "successor", "ExecutionIdentity"),
                        StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", ReleasedSuccessorPage,
                            "1", CourseGroup, "SetOperationTimeout", "\t" + SessionBoundMs),
                        StockRunnerCase.Step("call-as", "successor", "EndExecution"),
                        StockRunnerCase.Step("call-as", "successor", "Dispose")
                    });

                AwaitReport(course, lines => Array.Exists(lines,
                    line => line.StartsWith("host-exit ", StringComparison.Ordinal)), "the original host's exit");
                Located(runnerCase, read, ReleasedAttempt, out execution, out activation);
                string commands = Path.Combine(runnerCase.DataRoot, execution, "commands.mrf");
                Assert.True(File.Exists(commands), "the original's own Commands file is absent: " + commands);

                //◆ BoundInference:
                //◆   From:       A deny-writer open refused for sharing, then admitted, then refused again, all
                //◆               while the one accepted job has no outcome.
                //◆   Warrants:   A present writer, the kicked worker, really held the origin and gave it back
                //◆               between its passes rather than by exiting.
                //◆   LeavesOpen: Which pass released it.
                AwaitWriter(commands, true, "no present writer of the original's Commands file was observed");
                AwaitWriter(commands, false,
                    "the original's Commands file stayed held while its video was pending");
                AssertVideoPending(runnerCase, read, execution, activation);
                AwaitWriter(commands, true, "the worker did not take the original's Commands file again");
                File.WriteAllText(marker, nonce, new UTF8Encoding(false));

                //◆ BoundInference:
                //◆   From:       The successor's own Begin, identity and first authored row answers, read
                //◆               while the hold stands.
                //◆   Warrants:   The same runner's next test began and made progress before this original's
                //◆               video could encode.
                string[] answered = Answers(AwaitReport(course, lines => Answers(lines).Length >= 13,
                    "the successor's Begin, identity and first row answers"));
                Assert.False(answered[10].StartsWith(SlimException, StringComparison.Ordinal),
                    "the successor's BeginExecution answered " + answered[10]);
                Assert.False(string.IsNullOrEmpty(answered[11])
                    || answered[11].StartsWith(SlimException, StringComparison.Ordinal), answered[11]);
                Assert.NotEqual(execution, answered[11]);
                Assert.StartsWith("Passed: ", answered[12]);
                AssertVideoPending(runnerCase, read, execution, activation);
                course.ReleaseCaseHold();

                string job;
                string[] windows;
                string relativePath;
                string length;
                string sha256;
                string frames = Path.Combine(runnerCase.DataRoot, execution, "frames");
                AwaitCompletedVideo(runnerCase, read, execution, activation, frames, out job, out windows,
                    out relativePath, out length, out sha256);
                SlimRun run = course.AwaitCourse(ReleaseCourseJoin);
                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Null(run.Transport);
                Assert.Equal(15, run.Answers.Length);
                Assert.Equal(execution, run.Answers[2], true);
                Assert.StartsWith(SlimException, run.Answers[6]);
                Assert.Contains("FailedContinue", run.Answers[6]);
                Assert.StartsWith(SlimException, run.Answers[8]);
                Assert.Contains("Mega fixture retirement is owed", run.Answers[8]);
                Assert.StartsWith("Released:", run.Answers[13]);
                Assert.Equal(Void, run.Answers[14]);
                Assert.Equal("0", run.RunnerExit);
                Assert.True(run.Drained, run.Describe());

                CommandRun wait = runnerCase.Command(read, "--mega-final-wait", "--report-file",
                    runnerCase.NewFile("unconfirmed-release-final-wait.txt"), "--execution", execution, activation,
                    "--timeout-seconds", ReadyWaitSeconds, "--poll-ms", "250");
                Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
                Assert.Equal(0, wait.Launch.ExitCode);
                byte[] bytes = File.ReadAllBytes(Produced(runnerCase.DataRoot, execution, relativePath));
                Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture), length);
                Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));
                Assert.Empty(Directory.Exists(frames) ? Directory.GetFiles(frames, "*.jpg") : new string[0]);
            }));

            Exception removal = created ? RemovedAdmission(admissionLock, owned) : null;
            if (removal != null)
                failure = failure == null ? removal : new AggregateException(
                    "this case failed and its own admission lock was not confirmed removed", failure, removal);
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        //◆ Scope:
        //◆   Covers:     A runner's predecessor whose End did not confirm its release. A shared worker that an
        //◆               earlier passing test of the same runner launched takes its course, encodes and publishes its
        //◆               video and concludes it. Once its publication reads Ready, the worker gives the Commands
        //◆               writer back while it lives, and the same runner's successor begins and answers its first row
        //◆               Passed while that worker is still a member of the course. After every member has exited,
        //◆               the predecessor's frames folder holds no frame.
        //◆   Excludes:   Two deviations from the passing shape, labelled here because no supported trigger leaves a
        //◆               passing End's release unconfirmed: the predecessor ends Failed with a video owed rather than
        //◆               Succeeded with none, and its release goes unconfirmed while its capture, handoff and Record
        //◆               close are still owed, so its streams close after End has answered. A Succeeded predecessor
        //◆               owing no video is the Box concluded-course case. The company's End-then-Dispose shape.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Set the release timeout to its 5-second floor and the failure tail to its 10-second
        //◇               ceiling, end the predecessor with End alone, and give this run's own stage policy a 20-second
        //◇               worker idle bound.
        //◇   Because:    These are supported settings and an existing test-side control, not a product hook. The tail
        //◇               outlives End's release budget, End alone lets the successor begin while the old host lives,
        //◇               and the idle bound keeps the starter's worker alive past the successor's first row.
        [Fact]
        public void ConcludedCourse_IsGivenBackWhileItsWorkerLives_SoTheSameRunnersSuccessorPassesItsFirstRow()
        {
            var runnerCase = StockRunnerCase.OwnStage();
            AnimateOriginalPage(runnerCase);
            Assert.True(File.Exists(ConcludedCoursePolicy(runnerCase)), "the owned stage policy was not written");
            //◇ CiteReliedOnFact:
            //◇   Source:     FixtureDeployment.TryReadTiming and the release-settings FixtureEntry case.
            //◇   Fact:       The fixture reads release-timeout-ms from its own stage's sibling .fixture.settings.
            File.WriteAllText(Path.GetDirectoryName(runnerCase.Deployment) + ".fixture.settings",
                "MEGA-FIXTURE-SETTINGS-V1\nrelease-timeout-ms=" + ConcludedReleaseTimeoutMs + "\nend\n");
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            string marker = runnerCase.NewFile("concluded-course-marker.txt");
            string nonce = Guid.NewGuid().ToString("N");

            LiveSuccessorVideoCourse.RunUnheld(runnerCase, course =>
            {
                course.BeginBoundedCourse(live, ReleaseCourseBoundMs, ReleaseStepsBudgetMs, ReleaseCourseJoin,
                    new[]
                    {
                        StockRunnerCase.Step("make-as", "starter"),
                        StockRunnerCase.Step("call-as", "starter", "BeginExecution", ConcludedStarterAttempt,
                            "ccr-invocation-0", ConcludedRunner, "ccr-script-0"),
                        StockRunnerCase.Step("call-as", "starter", "ExecutionIdentity"),
                        StockRunnerCase.Step("call-as", "starter", "ExecuteAuthoredRow", ConcludedStarterPage, "1",
                            CourseGroup, "SetOperationTimeout", "\t" + SessionBoundMs),
                        StockRunnerCase.Step("call-as", "starter", "EndExecution"),
                        StockRunnerCase.Step("call-as", "starter", "Dispose"),
                        StockRunnerCase.Step("make-as", "original"),
                        StockRunnerCase.Step("call-as", "original", "BeginExecution", ConcludedAttempt,
                            "ccr-invocation-1", ConcludedRunner, "ccr-script-1"),
                        StockRunnerCase.Step("call-as", "original", "ExecutionIdentity"),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", ConcludedPage, "1",
                            CourseGroup, "SetOperationTimeout", "\t" + SessionBoundMs),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", ConcludedPage, "2",
                            CourseGroup, "EstablishSession", runnerCase.Page),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", ConcludedPage, "3",
                            CourseGroup, "ResetOperationTimeout", ""),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", ConcludedPage, "4",
                            CourseGroup, "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", ConcludedPage, "5",
                            CourseGroup, "EndSession", ""),
                        StockRunnerCase.Step("call-as", "original", "EndExecution"),
                        StockRunnerCase.Step("await-marker", marker, nonce, ReleaseMarkerBoundMs),
                        StockRunnerCase.Step("make-as", "successor"),
                        StockRunnerCase.Step("call-as", "successor", "BeginExecution", ConcludedSuccessorAttempt, "ccr-invocation-2", ConcludedRunner, "ccr-script-2"),
                        StockRunnerCase.Step("call-as", "successor", "ExecutionIdentity"),
                        StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", ConcludedSuccessorPage,
                            "1", CourseGroup, "SetOperationTimeout", "\t" + SessionBoundMs),
                        StockRunnerCase.Step("observe"),
                        StockRunnerCase.Step("call-as", "successor", "EndExecution"),
                        StockRunnerCase.Step("call-as", "successor", "Dispose")
                    });

                string[] ended = Answers(AwaitReport(course, lines => Answers(lines).Length >= 15,
                    "the predecessor's End answer"));
                Assert.StartsWith(SlimException, ended[14]);
                Assert.Contains("Failed; release owed (Expired)", ended[14]);
                Assert.Contains("release timeout " + ConcludedReleaseTimeoutMs + " ms (settings)", ended[14]);
                string execution;
                string activation;
                Located(runnerCase, read, ConcludedAttempt, out execution, out activation);
                string frames = Path.Combine(runnerCase.DataRoot, execution, "frames");
                string job;
                string[] windows;
                string relativePath;
                string length;
                string sha256;
                AwaitCompletedVideo(runnerCase, read, execution, activation, frames, out job, out windows,
                    out relativePath, out length, out sha256);
                CommandRun wait = runnerCase.Command(read, "--mega-final-wait", "--report-file",
                    runnerCase.NewFile("concluded-course-final-wait.txt"), "--execution", execution, activation,
                    "--timeout-seconds", ReadyWaitSeconds, "--poll-ms", "250");
                Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
                Assert.Equal(0, wait.Launch.ExitCode);
                //◆ BoundInference:
                //◆   From:       A deny-writer open admitted within 10 seconds of the publication reading Ready,
                //◆               under a worker whose idle bound is 20 seconds.
                //◆   Warrants:   The worker gave the concluded course back at a pass boundary, not when it retired.
                AwaitWriter(Path.Combine(runnerCase.DataRoot, execution, "commands.mrf"), false,
                    "the predecessor's Commands file stayed held after its publication read Ready",
                    ConcludedWriterWait);
                File.WriteAllText(marker, nonce, new UTF8Encoding(false));

                SlimRun run = course.AwaitCourse(ReleaseCourseJoin);
                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Null(run.Transport);
                Assert.Equal(21, run.Answers.Length);
                Assert.StartsWith("Passed: ", run.Answers[3]);
                Assert.StartsWith("Released:", run.Answers[4]);
                Assert.Equal(execution, run.Answers[8], true);
                Assert.StartsWith(SlimException, run.Answers[12]);
                Assert.Contains("FailedContinue", run.Answers[12]);
                Assert.False(run.Answers[16].StartsWith(SlimException, StringComparison.Ordinal),
                    "the successor's BeginExecution answered " + run.Answers[16]);
                Assert.NotEqual(execution, run.Answers[17]);
                Assert.StartsWith("Passed: ", run.Answers[18]);
                Assert.StartsWith("Released:", run.Answers[19]);
                Assert.Equal(Void, run.Answers[20]);
                Assert.Equal("0", run.RunnerExit);
                Assert.True(run.Drained, run.Describe());
                //◆ BoundInference:
                //◆   From:       The course's own members, read right after the successor's first row answered,
                //◆               including the shared worker launched for the starter under this data root.
                //◆   Warrants:   That named worker was alive at that row. That it holds this root's Run exclusion and
                //◆               is the one that took the predecessor's course is inferred from the launch order, not
                //◆               observed here.
                Assert.True(Assert.Single(run.Observations).Members.Exists(member =>
                        StarterWorker(member, runnerCase.DataRoot, run.Answers[2])),
                    "no shared worker launched for the starter was alive at the successor's first row: "
                        + run.Describe());
                Assert.Empty(Directory.Exists(frames) ? Directory.GetFiles(frames, "frame-*.jpg") : new string[0]);
            });
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Remove only the admission lock this case created, and only once its course's containment
        //◆               is confirmed. Otherwise keep the file and name its exact path in the answered failure.
        private static Exception RemovedAdmission(string admissionLock, LiveSuccessorVideoCourse course)
        {
            if (course == null || !course.ContainmentConfirmed)
                return new InvalidOperationException("this case kept its admission lock because its course's"
                    + " containment was not confirmed: " + admissionLock);
            try { File.Delete(admissionLock); }
            catch (Exception failure)
            {
                return new IOException("this case could not remove its admission lock " + admissionLock, failure);
            }
            return File.Exists(admissionLock)
                ? new IOException("this case's admission lock still stands after its removal: " + admissionLock)
                : null;
        }

        private static Exception Caught(Action run)
        {
            try { run(); }
            catch (Exception failure) { return failure; }
            return null;
        }

        //◆ Invariant:    Locate selects exactly one execution of the authored attempt label.
        private static void Located(StockRunnerCase runnerCase, Dictionary<string, string> read, string attempt,
            out string execution, out string activation)
        {
            CommandRun located = LocateAttempt(runnerCase, read, attempt);
            Assert.True(located.Launch.NormalCompletion && located.Launch.SingleProcess, located.Describe());
            Assert.Equal(0, located.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(located.Output))
            {
                JsonElement item = Assert.Single(document.RootElement.GetProperty("answer").GetProperty("items")
                    .EnumerateArray());
                JsonElement binding = item.GetProperty("binding");
                execution = binding.GetProperty("executionId").GetString();
                activation = binding.GetProperty("activationId").GetString();
                Assert.False(string.IsNullOrEmpty(execution) || string.IsNullOrEmpty(activation),
                    located.Describe());
            }
        }

        //◆ BoundInference:
        //◆   From:       One accepted job with no outcome row and no qualified output.
        //◆   Warrants:   The job is still pending at this read.
        private static void AssertVideoPending(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation)
        {
            using (JsonDocument document = JsonDocument.Parse(VideoRows(runnerCase, read, execution, activation,
                "VideoOutput").Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal(0, answer.GetProperty("index").GetArrayLength());
                JsonElement jobs = answer.GetProperty("jobs");
                Assert.Equal(1, jobs.GetArrayLength());
                AssertWithoutOutcome(jobs[0]);
            }
        }

        //◆ BoundInference:
        //◆   From:       A job entry with no progress row, or with only the outputless Pending row a first pass
        //◆               deferred for processor capacity records.
        //◆   Warrants:   No outcome yet. A CPU hold can already stand.
        private static void AssertWithoutOutcome(JsonElement job)
        {
            JsonElement progress = job.GetProperty("progress");
            if (progress.ValueKind == JsonValueKind.Null) return;
            Assert.Equal("Pending", progress.GetProperty("standing").GetString());
            Assert.Equal("Held for processor capacity", progress.GetProperty("reason").GetString());
            Assert.Equal(JsonValueKind.Null, progress.GetProperty("output").ValueKind);
        }

        private static void AwaitWriter(string commands, bool present, string unmet)
        {
            AwaitWriter(commands, present, unmet, WriterWait);
        }

        //◆ Invariant:    Probe with the release read's own deny-writer open, closed at once. Only a sharing
        //◆               violation means a present writer; any other failure fails the case.
        private static void AwaitWriter(string commands, bool present, string unmet, TimeSpan bound)
        {
            Stopwatch waited = Stopwatch.StartNew();
            while (true)
            {
                bool held;
                try
                {
                    using (new FileStream(commands, FileMode.Open, FileAccess.Read, FileShare.Read)) held = false;
                }
                catch (IOException failure) when (failure.HResult == SharingViolation) { held = true; }
                if (held == present) return;
                Assert.True(waited.Elapsed < bound, unmet + " within "
                    + bound.TotalSeconds.ToString(CultureInfo.InvariantCulture) + " s: " + commands);
                Thread.Sleep(PollStep);
            }
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Read the live report's complete lines until the condition holds, failing on the
        //◆               bound or when the course ends first.
        private static string[] AwaitReport(LiveSuccessorVideoCourse course, Func<string[], bool> met,
            string awaited)
        {
            Stopwatch waited = Stopwatch.StartNew();
            while (true)
            {
                string[] lines = course.ReportLines();
                if (met(lines)) return lines;
                if (course.CourseEnded)
                    Assert.True(false, "the course ended before " + awaited + ": " + course.Ended());
                Assert.True(waited.Elapsed < ReportWait, "no " + awaited + " within "
                    + ReportWait.TotalSeconds.ToString(CultureInfo.InvariantCulture) + " s");
                Thread.Sleep(PollStep);
            }
        }

        private static string[] Answers(string[] lines)
        {
            var answers = new List<string>();
            foreach (string line in lines)
                if (line.StartsWith("answer ", StringComparison.Ordinal))
                    answers.Add(ChildText.Decode(line.Substring("answer ".Length)));
            return answers.ToArray();
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The encoder exclusion mechanism of Encodes_EvidenceVideos.
        //◇   Fact:       A scope's lock is encoder-<lowercase hex SHA-256 of its UTF-8>.lock under the machine's
        //◇               CommonApplicationData Mega\encoder-exclusion folder, and an encoder that cannot open
        //◇               it exclusively answers its job pending.
        private static string AdmissionLock(string scope)
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Mega", "encoder-exclusion");
            Directory.CreateDirectory(folder);
            var name = new StringBuilder("encoder-");
            using (var sha = SHA256.Create())
                foreach (byte unit in sha.ComputeHash(new UTF8Encoding(false).GetBytes(scope)))
                    name.Append(unit.ToString("x2", CultureInfo.InvariantCulture));
            return Path.Combine(folder, name.Append(".lock").ToString());
        }

        //◆ Scope:        Poll complete public rows for the one completed job, its windows and qualified path, length
        //◆               and digest.
        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Fail the prerequisite on elapsed bound and name the held input path in diagnostics.
        private static void AwaitCompletedVideo(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, string held, out string job, out string[] windows,
            out string relativePath, out string length, out string sha256)
        {
            Stopwatch waited = Stopwatch.StartNew();
            while (true)
            {
                using (JsonDocument document = JsonDocument.Parse(VideoRows(runnerCase, read, execution,
                    activation, "VideoOutput").Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Found", answer.GetProperty("status").GetString());
                    JsonElement jobs = answer.GetProperty("jobs");
                    JsonElement index = answer.GetProperty("index");
                    if (jobs.GetArrayLength() == 1 && index.GetArrayLength() == 1
                        && jobs[0].GetProperty("progress").ValueKind != JsonValueKind.Null
                        && jobs[0].GetProperty("progress").GetProperty("standing").GetString() == "Completed")
                    {
                        JsonElement progress = jobs[0].GetProperty("progress");
                        job = jobs[0].GetProperty("job").GetProperty("jobId").GetString();
                        windows = Texts(jobs[0].GetProperty("job").GetProperty("windowIds"));
                        JsonElement artifact = index[0].GetProperty("artifact");
                        Assert.Equal("VideoOutput", index[0].GetProperty("role").GetString());
                        Assert.NotEqual(JsonValueKind.Null, artifact.ValueKind);
                        Assert.Equal(VideoRules.Mp4V2RuleId,
                            artifact.GetProperty("qualificationRule").GetString());
                        Assert.Equal(job, artifact.GetProperty("jobId").GetString());
                        relativePath = artifact.GetProperty("relativePath").GetString();
                        length = artifact.GetProperty("content").GetProperty("length").GetString();
                        sha256 = artifact.GetProperty("content").GetProperty("sha256").GetString();
                        Assert.Equal(relativePath,
                            progress.GetProperty("output").GetProperty("relativePath").GetString());
                        return;
                    }
                }
                Assert.True(waited.Elapsed < CompletionWait, "no single completed video job with one qualified"
                    + " output appeared for " + execution + " within "
                    + CompletionWait.TotalSeconds.ToString(CultureInfo.InvariantCulture) + " s; the input "
                    + (File.Exists(held) ? "still stands at " : "is gone from ") + held);
                Thread.Sleep(PollStep);
            }
        }

        //◆ Precondition: Use the held frame's single VideoInput row to bind it to the completed job's window.
        private static string HeldInputWindow(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, string held)
        {
            using (JsonDocument document = JsonDocument.Parse(VideoRows(runnerCase, read, execution, activation,
                "VideoInput").Output))
            {
                string relative = "frames/" + Path.GetFileName(held);
                var windows = new List<string>();
                foreach (JsonElement entry in document.RootElement.GetProperty("answer")
                    .GetProperty("index").EnumerateArray())
                {
                    if (entry.GetProperty("rawFrame").GetProperty("relativePath").GetString() != relative) continue;
                    windows.AddRange(Texts(entry.GetProperty("windowIds")));
                }
                return Assert.Single(windows);
            }
        }

        //◆ Precondition: Rule out a retained still sharing this frame before treating continued presence as owed
        //◆               reclamation.
        private static void AssertNoStillConsumes(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, string held)
        {
            using (JsonDocument document = JsonDocument.Parse(VideoRows(runnerCase, read, execution, activation,
                "AdmittedStill").Output))
            {
                string relative = "frames/" + Path.GetFileName(held);
                foreach (JsonElement entry in document.RootElement.GetProperty("answer")
                    .GetProperty("index").EnumerateArray())
                {
                    JsonElement frame = entry.GetProperty("rawFrame");
                    if (frame.ValueKind == JsonValueKind.Null) continue;
                    Assert.NotEqual(relative, frame.GetProperty("relativePath").GetString());
                }
            }
        }

        private static void AssertOwedReadiness(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string held, string phase)
        {
            CommandRun located = LocateAttempt(runnerCase, read, HeldOriginalAttempt);
            Assert.True(located.Launch.NormalCompletion && located.Launch.SingleProcess, located.Describe());
            Assert.Equal(0, located.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(located.Output))
            {
                JsonElement item = Assert.Single(document.RootElement.GetProperty("answer")
                    .GetProperty("items").EnumerateArray());
                JsonElement readiness = item.GetProperty("readiness");
                string[] pending = Texts(readiness.GetProperty("pending"));
                Assert.True(readiness.GetProperty("kind").GetString() == "TerminalPendingWork"
                        && Array.IndexOf(pending, "FinalizeOwed") >= 0,
                    "this execution's readiness " + phase + " is "
                        + readiness.GetProperty("kind").GetString() + "/" + string.Join(",", pending)
                        + "; the promised input "
                        + (File.Exists(held) ? "still stands at " : "is gone from ") + held);
            }
        }

        //◆ BoundInference:
        //◆   From:       The public wait's exit and report at its bounded deadline.
        //◆   Warrants:   DeadlineUnresolved rather than Ready while the completed job's input remains.
        private static void AssertFinalWaitUnresolved(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, string held, string phase)
        {
            string report = runnerCase.NewFile("held-input-owed-wait-" + Guid.NewGuid().ToString("N")
                .Substring(0, 8) + ".txt");
            CommandRun wait = runnerCase.Command(read, "--mega-final-wait", "--report-file", report,
                "--execution", execution, activation, "--timeout-seconds", OwedWaitSeconds, "--poll-ms", "250");
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
            string[] lines = File.ReadAllLines(report);
            Assert.True(wait.Launch.ExitCode == (int)FinalWaitExit.DeadlineUnresolved,
                "the final wait " + phase + " answered exit " + wait.Launch.ExitCode + " where "
                    + (int)FinalWaitExit.DeadlineUnresolved + " (DeadlineUnresolved) was expected; its own report"
                    + " says: " + string.Join(" | ", lines) + "; the promised input "
                    + (File.Exists(held) ? "still stands at " : "is gone from ") + held);
            Assert.Equal("exit: " + FinalWaitExit.DeadlineUnresolved + " ("
                + (int)FinalWaitExit.DeadlineUnresolved + ")", lines[0]);
            string selection = Assert.Single(Array.FindAll(lines,
                line => line.StartsWith("  0: TerminalPendingWork", StringComparison.Ordinal)));
            int duties = selection.IndexOf("; pending: ", StringComparison.Ordinal);
            Assert.True(duties >= 0, selection);
            Assert.Contains("FinalizeOwed", selection.Substring(duties + "; pending: ".Length)
                .Split(new[] { ", " }, StringSplitOptions.None));
        }

        //◆ Scope:        Identify this recovery's exact shared-worker mode, root and binding from its command line.
        private static bool OwnedSharedWorker(WatchedMember member, int recovery, string dataRoot,
            string execution, string activation)
        {
            if (member == null || !member.StartedImage || member.Parent != recovery) return false;
            string[] vector = member.Arguments();
            return vector != null && vector.Length >= 5
                && string.Equals(vector[1], WorkerLaunchTerms.SharedWorkerMode, StringComparison.Ordinal)
                && string.Equals(vector[2], dataRoot, StringComparison.OrdinalIgnoreCase)
                && string.Equals(vector[3], execution, StringComparison.OrdinalIgnoreCase)
                && string.Equals(vector[4], activation, StringComparison.Ordinal);
        }

        //◆ Scope:        Identify a shared worker launched for the starter's execution under this data root.
        private static bool StarterWorker(SlimMember member, string dataRoot, string starter)
        {
            string[] vector = member == null ? null : JobLaunch.Arguments(member.CommandLine);
            return vector != null && vector.Length >= 4
                && string.Equals(vector[1], WorkerLaunchTerms.SharedWorkerMode, StringComparison.Ordinal)
                && string.Equals(vector[2], dataRoot, StringComparison.OrdinalIgnoreCase)
                && string.Equals(vector[3], starter, StringComparison.OrdinalIgnoreCase);
        }

        //◆ Scope:        This run's own stage policy: a required continued-failure video, the failure tail and the
        //◆               worker idle bound the concluded-course case names.
        private static string ConcludedCoursePolicy(StockRunnerCase runnerCase)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            lines.Insert(lines.Count - 1, "failure-tail-ms=" + ConcludedFailureTailMs);
            lines[lines.IndexOf("admission-worker-idle-bound-ms=0")] =
                "admission-worker-idle-bound-ms=" + ConcludedWorkerIdleBoundMs;
            string path = runnerCase.SettingsFile;
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare media bytes without rendering the payload.
        //◇   Because:    A mismatch reports lengths without flooding test output.
        private static bool SameBytes(byte[] expected, byte[] actual)
        {
            if (expected == null || actual == null || expected.Length != actual.Length) return false;
            for (int at = 0; at < expected.Length; at++) if (expected[at] != actual[at]) return false;
            return true;
        }

        private static void AssertDurableNormalEnd(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, string outcome)
        {
            CommandRun rows = runnerCase.Command(read, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--max-items", RowPageItems, "--max-bytes", RowPageBytes, "--format", "json");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(rows.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                JsonElement timeline = answer.GetProperty("timeline");
                JsonElement normalEnd = Assert.Single(timeline.EnumerateArray(), row =>
                    row.GetProperty("lifecycle").ValueKind != JsonValueKind.Null
                    && row.GetProperty("lifecycle").GetProperty("kind").GetString() == "NormalEnd");
                JsonElement terminal = normalEnd.GetProperty("terminal");
                string identity = terminal.GetProperty("identity").GetString();
                Assert.False(string.IsNullOrEmpty(identity));
                Assert.Equal(outcome, terminal.GetProperty("outcome").GetString());
                foreach (JsonElement row in timeline.EnumerateArray())
                {
                    JsonElement repeated = row.GetProperty("terminal");
                    if (repeated.ValueKind == JsonValueKind.Null) continue;
                    Assert.Equal(identity, repeated.GetProperty("identity").GetString());
                    Assert.Equal(outcome, repeated.GetProperty("outcome").GetString());
                }
            }
        }

        private static CommandRun LocateAttempt(StockRunnerCase runner, Dictionary<string, string> read, string attempt)
        {
            return runner.Command(read, "--mega-review", "locate", "--attempt", attempt,
                "--max-items", "2", "--max-bytes", "1048576", "--format", "json");
        }

        private static string RequiredContinuedFailureVideo(StockRunnerCase runnerCase, string admissionScope = null)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            if (admissionScope != null)
                lines[lines.IndexOf("admission-exclusion-scope=machine-wide")] =
                    "admission-exclusion-scope=" + admissionScope;
            string path = runnerCase.SettingsFile;
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        //◆ Precondition: Read one complete source view before asserting media cardinality.
        private static CommandRun VideoRows(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, string role)
        {
            CommandRun rows = runnerCase.Command(read, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--role", role, "--max-items", RowPageItems,
                "--max-bytes", RowPageBytes, "--format", "json");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(rows.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal("None", answer.GetProperty("fault").GetString());
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
            }
            return rows;
        }

        //◆ Precondition: The original verification must produce a fresh physical frame.
        private static void AnimateOriginalPage(StockRunnerCase runnerCase)
        {
            File.AppendAllText(new Uri(runnerCase.Page).LocalPath,
                "<style>@keyframes capture-motion{from{transform:translateX(0)}to{transform:translateX(24px)}}"
                + "#capture-motion{width:16px;height:16px;background:#a40;animation:capture-motion .5s linear infinite alternate}"
                + "</style><div id=\"capture-motion\"></div>", new UTF8Encoding(false));
        }

        private static string[] Texts(JsonElement array)
        {
            var values = new List<string>();
            foreach (JsonElement item in array.EnumerateArray()) values.Add(item.GetString());
            return values.ToArray();
        }

        //◆ Precondition: Resolve artifact paths relative to the producing execution folder.
        private static string Produced(string root, string execution, string relativePath)
        {
            Assert.False(string.IsNullOrEmpty(relativePath));
            Assert.False(Path.IsPathRooted(relativePath), "an artifact path is relative: " + relativePath);
            string resolved = Path.Combine(root, execution, relativePath.Replace('/', '\\'));
            Assert.True(File.Exists(resolved), "the execution-relative artifact names no file: " + resolved);
            return resolved;
        }
    }
}
