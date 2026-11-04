//◆ Proves one accepted video finishing naturally while the successor execution's own command is outstanding.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One held real command avoids guessed-phase scheduling pauses.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class LiveSuccessorEncodingCompletionProductTest
    {
        //◆ This case's own authored labels. The two attempt labels are what the shipping locate selects each
        //◆  execution by, so neither execution is ever identified by a folder name or a guessed order.
        private const string OriginalPage = "LiveSuccessorEncodingCompletionOriginal";
        private const string SuccessorPage = "LiveSuccessorEncodingCompletionSuccessor";
        private const string CourseGroup = "Successor";
        private const string OriginalAttempt = "lsc-attempt-original";
        private const string SuccessorAttempt = "lsc-attempt-successor";
        private const string SlimException = "__EXCEPTION__:";
        private const string Void = "/__VOID__/";

        //◆ The authored operation budgets of this course, in milliseconds. A session needs more than the
        //◆  product's own 10 s default because a real Chrome launch happens inside that one line cut; the held
        //◆  navigation gets the largest setting the product accepts at all (REQ-021's 90 s ceiling), which is what
        //◆  bounds the whole overlap below and is still well inside the fixture's own 120 s row budget.
        private const string SessionBoundMs = "45000";
        private const string HeldSessionBoundMs = "90000";
        private const string MarkerBoundMs = "60000";

        //◆ The ordinal, among this script's own next-call/next-make lines in order, of VerifyProperty's own
        //◆  call: 1 make-as (original) + 5 call-as (BeginExecution, ExecutionIdentity, rows 1-3) land before
        //◆  it, so it is the 7th. BeginHeldCourse checks only this count, never which row it names.
        private const int VerifyPropertyOutstandingOrdinal = 7;

        //◆ The rows-view page bound for this course's own cardinality-sensitive reads: this deployment's own
        //◆  max-execution-frames=4096 ceiling (RequiredContinuedFailureVideo), plus headroom for every
        //◆  command/trigger/job row one execution can also carry. Chosen to make truncation unlikely, never to
        //◆  excuse the after-null assert VideoRows still makes: that assert is the actual proof.
        private const string RowPageItems = "4608";

        //◆ This case's own waits. Each one bounds a positively observed rendezvous, never a scheduling guess.
        private static readonly TimeSpan FrameWait = TimeSpan.FromSeconds(120);
        private static readonly TimeSpan ConflictingOpenWait = TimeSpan.FromSeconds(120);
        private static readonly TimeSpan NavigationWait = TimeSpan.FromSeconds(120);
        private static readonly TimeSpan CourseJoin = TimeSpan.FromMinutes(5);

        //◆ Witness a held conflicting open of this job's own frame and a real outstanding successor command;
        //◆ the original attempt completes naturally without rescue.
        //◇ The owed intent asked for a Processing witness. No worker records a Pending or Processing standing in
        //◇ this product: between accepting a job and its outcome the record carries no progress row at all, so a
        //◇ held conflicting open plus that absent row is what this case can and does establish.
        //◆ One stock runner carries two same-runner executions: the original's own FailureVideo job finishes
        //◆ naturally - observed terminal-with-work-pending, then Published, through the shipping read surface
        //◆ alone - while the successor's EstablishSession is held outstanding behind a loopback barrier that
        //◆ only releases after that completion; each step's own detail is asserted at its own site below.
        //◇ Expected values are this case's own: the page, group, attempt labels, the wrong expectation, both
        //◇ authored budgets and the two nonces are authored here. The record is only observed - no accepted job,
        //◇ grant, process event or artifact is ever seeded.
        [Fact]
        public void AcceptedVideoCompletes_WhileTheSuccessorExecutionsOwnAuthoredCommandIsOutstanding_ThenThatCommandPassesAndReleases()
        {
            var runnerCase = new StockRunnerCase();
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            live["MEGA_EVIDENCE_SETTINGS"] = RequiredContinuedFailureVideo(runnerCase);

            LiveSuccessorVideoCourse.Run(runnerCase, course =>
            {
                string exclusion = Path.Combine(runnerCase.DataRoot, ".worker-exclusion");
                Directory.CreateDirectory(exclusion);
                Dictionary<string, string> read = Reading(runnerCase);
                string execution;
                string activation;
                using (var dispatch = new FileStream(Path.Combine(exclusion, "run.lock"),
                    FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                {
                    course.BeginHeldCourse(live, new[]
                    {
                        StockRunnerCase.Step("make-as", "original"),
                        StockRunnerCase.Step("call-as", "original", "BeginExecution", OriginalAttempt, "",
                            "lsc-invocation-1", "lsc-runner-1", "lsc-script-1", "", "", ""),
                        StockRunnerCase.Step("call-as", "original", "ExecutionIdentity"),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", OriginalPage, "1", CourseGroup,
                            "SetOperationTimeout", "\t" + SessionBoundMs),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", OriginalPage, "2", CourseGroup,
                            "EstablishSession", runnerCase.Page),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", OriginalPage, "3", CourseGroup,
                            "ResetOperationTimeout", ""),
                        //◆ A real failing verification: this case's own page says exactly "Hello Mega" at #greeting,
                        //◆  so this expectation is authored wrong on purpose. A verification is continuation
                        //◆  permitted, so its boundary's trigger class is ContinuedFailure and the deployed settings
                        //◆  owe a FailureVideo for exactly that class.
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", OriginalPage, "4", CourseGroup,
                            "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                        //◆ Armed only once BeginHeldCourse's own hold is confirmed standing, so the script cannot
                        //◆  reach EndSession's own capture-closing retirement before that hold exists.
                        StockRunnerCase.Step("await-marker", course.MarkerFile, course.MarkerNonce, MarkerBoundMs),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", OriginalPage, "5", CourseGroup,
                            "EndSession", ""),
                        StockRunnerCase.Step("call-as", "original", "EndExecution"),
                        StockRunnerCase.Step("call-as", "original", "Dispose"),
                        StockRunnerCase.Step("make-as", "successor"),
                        StockRunnerCase.Step("call-as", "successor", "BeginExecution", SuccessorAttempt, "",
                            "lsc-invocation-2", "lsc-runner-2", "lsc-script-2", "", "", ""),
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

                    //◆ The successor's own authored command actually started: its navigation reached this case's own
                    //◆  loopback address asking for exactly this course's nonce path, and nothing has answered it.
                    Assert.True(course.AwaitNavigationRequest(NavigationWait),
                        "the successor's navigation never reached " + course.StartLocation
                            + "; other connections answered: "
                            + course.OtherRequests.ToString(CultureInfo.InvariantCulture));
                    Assert.Equal("/" + course.NavigationNonce, course.RequestTarget);

                    CommandRun located = runnerCase.Command(read, "--mega-review", "locate", "--attempt",
                        OriginalAttempt, "--max-items", "2", "--max-bytes", "1048576", "--format", "json");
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

                        //◆ The original is already terminal, released and retired, and its own finalization is
                        //◆  still outstanding, read from the record alone.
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

                    //◆ The same runner reached the successor while no worker could define the original's job.
                    using (JsonDocument document = JsonDocument.Parse(VideoRows(runnerCase, read, execution,
                        activation, "VideoOutput").Output))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        Assert.Equal("Found", answer.GetProperty("status").GetString());
                        Assert.Equal(0, answer.GetProperty("jobs").GetArrayLength());
                    }
                }

                //◆ An unattributed conflicting open of the exact frame this case holds arrived and is held
                //◆  inside CreateFile: the OS fact an RWH oplock break proves, naming no opener.
                Assert.True(course.AwaitConflictingFrameOpen(ConflictingOpenWait),
                    "no conflicting open of the held frame " + course.HeldFrame + " arrived");

                //◆ Its one accepted video job has no recorded outcome of any kind and no qualified output yet,
                //◆  so the encoding whose frame open is held above has genuinely not finished.
                //◇ No Pending or Processing standing exists in this product, so the absent progress row, not a
                //◇ standing, is what the record can say here.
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
                    Assert.Equal(JsonValueKind.Null, jobs[0].GetProperty("progress").ValueKind);
                }

                //◆ The frame whose open is held belongs to that exact original execution, so the hold this
                //◆  case takes is on the original's own source and not the successor's.
                Assert.StartsWith(Path.Combine(runnerCase.DataRoot, execution) + Path.DirectorySeparatorChar,
                    course.HeldFrame, StringComparison.OrdinalIgnoreCase);

                //◆ Release only the held open. From here the original's own worker finishes by itself: no
                //◆  recovery is invoked, nothing is killed and no teardown runs.
                course.ReleaseFrameRead();
                CommandRun wait = runnerCase.Command(read, "--mega-final-wait", "--report-file",
                    runnerCase.NewFile("live-successor-final-wait.txt"), "--execution", execution, activation,
                    "--timeout-seconds", "30", "--poll-ms", "250");
                Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
                //◆ Exit 0 is this one read-only wait's Ready: the original execution reached Published, so its
                //◆  accepted video really completed.
                Assert.Equal(0, wait.Launch.ExitCode);

                //◆ That completion happened while the successor's command was still outstanding: this case has
                //◆  not answered the held response, and the course itself is still inside its own steps, so the
                //◆  held row cannot have settled.
                Assert.False(course.CourseEnded, "the course ended before the held navigation was answered");

                course.AnswerNavigation();
                Assert.Null(course.AnswerFault);
                SlimRun run = course.AwaitCourse(CourseJoin);

                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Null(run.Transport);
                //◆ Eighteen of the nineteen steps answer; the barrier is a driver action and answers nothing.
                Assert.Equal(18, run.Answers.Length);

                //◆ The identity this case read from the record mid-course is the fixture's own answered
                //◆  execution, so every read above was about the original execution and nothing else.
                //◇ Compared ignoring ASCII letter case, which is the record's own aliasing of an execution
                //◇ identity (its folder name is the lowercased form of it).
                Assert.Equal(execution, run.Answers[2], true);
                Assert.StartsWith("Passed: ", run.Answers[3]);
                Assert.StartsWith("Passed: ", run.Answers[4]);
                Assert.StartsWith("Passed: ", run.Answers[5]);
                //◆ The authored verification really failed, rather than being refused, expired or left
                //◆  unestablished, and it permitted continuation: that is the ContinuedFailure boundary whose
                //◆  FailureVideo this course owes.
                Assert.StartsWith(SlimException, run.Answers[6]);
                Assert.Contains("FailedContinue", run.Answers[6]);
                Assert.StartsWith("Passed: ", run.Answers[7]);
                //◆ Release admits the next test. The durable terminal below establishes the outcome.
                Assert.Contains(run.Answers[8], new[] { "Released: Failed", "Released: outcome unknown" });
                Assert.Equal(Void, run.Answers[9]);

                //◆ The successor is a fresh durable execution of the same runner, not an adopted one.
                string successor = run.Answers[12];
                Assert.False(string.IsNullOrEmpty(successor)
                    || successor.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
                Assert.NotEqual(execution, successor);
                //◆ The authored 90 s operation setting was accepted, so the held line's own budget is the one
                //◆  this case authored and the overlap above stood inside it.
                Assert.StartsWith("Passed: ", run.Answers[13]);
                //◆ The held authored command passed once its response was answered, and the successor's own
                //◆  session ended and its execution released.
                Assert.StartsWith("Passed: ", run.Answers[14]);
                Assert.StartsWith("Passed: ", run.Answers[15]);
                Assert.Contains(run.Answers[16], new[] { "Released: Succeeded", "Released: outcome unknown" });
                Assert.Equal(Void, run.Answers[17]);

                //◆ Owned cleanup, observed rather than assumed: the stock runner exited normally, the owned Job
                //◆  drained to the child alone and its own cleanup was confirmed without force.
                Assert.Equal("0", run.RunnerExit);
                Assert.True(run.Drained, run.Describe());
                Assert.True(run.Launch.CleanupConfirmed && !run.Launch.ForcedCleanup, run.Describe());

                AssertDurableNormalEnd(runnerCase, read, execution, activation, "Failed");

                CommandRun successorLocated = runnerCase.Command(read, "--mega-review", "locate", "--attempt",
                    SuccessorAttempt, "--max-items", "2", "--max-bytes", "1048576", "--format", "json");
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

                //◆ That same one job is now Completed with exactly one qualified output of the declared encoder
                //◆  layout rule, and the completion names that very artifact: so the held encoding finished once,
                //◆  naturally. A replayed or duplicated attempt would carry a second job or a second artifact.
                //◇ A rows read never stats a payload, so an index entry's availability is the record's own
                //◇ Unknown; the bytes below, not that field, are what establishes the produced file.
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
                    Assert.Equal(RepresentationRules.Mp4V1RuleId,
                        artifact.GetProperty("qualificationRule").GetString());
                    Assert.Equal(job, artifact.GetProperty("jobId").GetString());
                    relativePath = artifact.GetProperty("relativePath").GetString();
                    length = artifact.GetProperty("content").GetProperty("length").GetString();
                    sha256 = artifact.GetProperty("content").GetProperty("sha256").GetString();
                    Assert.Equal(relativePath,
                        progress.GetProperty("output").GetProperty("relativePath").GetString());
                }

                //◆ The frame this case held was a promised source of that job, by its own indexed name, which
                //◆  excludes retirement's own deletion as the cause of the earlier conflicting open
                //◆  (RemoveUnpromised deletes only unpromised frames and refuses while any frame write acts).
                //◇ It does not exclude every other opener the OS admits, such as a scanner or a hash read of
                //◇ the frame's own bytes; this case claims only what it establishes.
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

                //◆ The output is an actual file at its own execution-relative name, and the record's binding is
                //◆  checked against those bytes rather than taken from the answer.
                string produced = Produced(runnerCase.DataRoot, execution, relativePath);
                byte[] bytes = File.ReadAllBytes(produced);
                Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture), length);
                Assert.False(string.IsNullOrEmpty(sha256), produced);
                //◆ A supported MediaFoundation output, by its own container signature rather than its name.
                Assert.True(bytes.Length > 12, "the encoded output is too small to carry a container: " + produced);
                Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));

                //◆ Reclamation follows that verified completion and nothing else: the frames this execution
                //◆  promised, the one this case held included, are gone once the output stands.
                string frames = Path.Combine(runnerCase.DataRoot, execution, "frames");
                Assert.Empty(Directory.Exists(frames) ? Directory.GetFiles(frames, "*.jpg") : new string[0]);
                Assert.False(File.Exists(course.HeldFrame), course.HeldFrame);
            });
        }

        private static void AssertDurableNormalEnd(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, string outcome)
        {
            CommandRun rows = runnerCase.Command(read, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--max-items", RowPageItems, "--max-bytes", "1048576", "--format", "json");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(rows.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                JsonElement terminal = Assert.Single(answer.GetProperty("timeline").EnumerateArray(),
                    row => row.GetProperty("terminal").ValueKind != JsonValueKind.Null);
                Assert.Equal("NormalEnd", terminal.GetProperty("lifecycle").GetProperty("kind").GetString());
                Assert.Equal(outcome, terminal.GetProperty("terminal").GetProperty("outcome").GetString());
            }
        }

        //◆ This case's own deployed settings plus a required FailureVideo for the one trigger class its authored
        //◆  verification failure actually produces, written as its own file so the neutral profile is unchanged.
        //◆  The obligation line precedes end.
        private static string RequiredContinuedFailureVideo(StockRunnerCase runnerCase)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            string path = runnerCase.NewFile("evidence-settings-continued-failure-video.txt");
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        //◆ The live profile plus the read-root allowances a review or final-wait mode requires.
        private static Dictionary<string, string> Reading(StockRunnerCase runnerCase)
        {
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            environment["MEGA_REVIEW_MAX_CONCURRENT_READS"] = "4";
            environment["MEGA_REVIEW_PAGE_ITEMS"] = RowPageItems;
            environment["MEGA_REVIEW_PAGE_BYTES"] = "1048576";
            environment["MEGA_REVIEW_SOURCE_PAGE_FACTS"] = "2048";
            environment["MEGA_REVIEW_SOURCE_PAGE_BYTES"] = "65536";
            environment["MEGA_REVIEW_OUTPUT_BUFFER_BYTES"] = "8192";
            environment["MEGA_REVIEW_MAX_OUTPUT_BYTES"] = "16777216";
            return environment;
        }

        //◆ One bounded rows read of this execution's own media rows in one artifact role, which must complete
        //◆  normally in its own single process and fold the whole page: a read that refuses, pages out or
        //◆  truncates is that failure, never an answer this case's own cardinality asserts can trust.
        private static CommandRun VideoRows(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, string role)
        {
            CommandRun rows = runnerCase.Command(read, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--role", role, "--max-items", RowPageItems,
                "--max-bytes", "1048576", "--format", "json");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            //◆ Found alone is not a complete fold: a truncated evidence page still reports Found with a
            //◆  non-null continuation, which would let a second job or artifact past this page vanish silently.
            using (JsonDocument document = JsonDocument.Parse(rows.Output))
                Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("answer")
                    .GetProperty("after").ValueKind);
            return rows;
        }

        //◆ The text values of one JSON array, so a named reason is read from the array itself.
        private static string[] Texts(JsonElement array)
        {
            var values = new List<string>();
            foreach (JsonElement item in array.EnumerateArray()) values.Add(item.GetString());
            return values.ToArray();
        }

        //◆ An artifact's relative path is execution-relative by its producing contract, so it resolves under one
        //◆  root and that execution's own folder and nowhere else.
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
