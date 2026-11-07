//◆ Proves one accepted video finishing naturally while the successor execution's own command is outstanding.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One held real command avoids guessed-phase scheduling pauses.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionReview.Serves_ReviewReads;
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
        //◆  replace the completed Evidence page required by VideoRows.
        private const string RowPageItems = "4608";

        //◆ The held-deletion case's own authored labels, distinct from the case above so each selects its own
        //◆ execution by its own attempt label.
        private const string HeldOriginalPage = "HeldInputReclamationOriginal";
        private const string HeldSuccessorPage = "HeldInputReclamationSuccessor";
        private const string HeldOriginalAttempt = "hir-attempt-original";
        private const string HeldSuccessorAttempt = "hir-attempt-successor";
        //◆ Both inner final-wait limits sit inside StockRunnerCase's own 60 s ReviewBoundMs for the command's
        //◆ owned Job, leaving its report write and retirement their own headroom. The owed limit is still long
        //◆ enough that a body which DID seal over the held input has published and would answer Ready inside
        //◆ it, so exit 3 is a positive observation rather than a race this case happened to win.
        private const string OwedWaitSeconds = "30";
        private const string ReadyWaitSeconds = "30";
        //◆ COMMAND-LINE: --mega-recover takes EXECUTION ACTIVATION and no idle argument, so the worker it
        //◆ launches lingers on its documented 60 s operational default; this watch bound lets that worker
        //◆ reclaim, finalize, publish and then end by itself.
        private const int RecoveryWatchMs = 180000;

        //◆ This case's own waits. Each one bounds a positively observed rendezvous, never a scheduling guess.
        private static readonly TimeSpan CompletionWait = TimeSpan.FromMinutes(3);
        private static readonly TimeSpan PollStep = TimeSpan.FromMilliseconds(250);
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
                    Assert.Equal(VideoRules.Mp4V1RuleId,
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

        //◆ One accepted video finishes while this process holds its own promised input against deletion, and
        //◆ that execution's finalization then stays OWED through the successor, the runner drain and the public
        //◆ final wait rather than being sealed over an input that is still there. One named shipping recovery
        //◆ after release settles it, the input is actually gone, and the original verdict and the very same
        //◆ encoded output stand unchanged.
        //◇ The rows projection carries no input-absence key at all (a VideoInput row is projected from the
        //◇ window fact alone), so this case asserts the FILE and the readiness it does carry; the durable row
        //◇ count is the real Cooperation case's claim. The hold is FileShare.Read, which denies every delete of
        //◇ that name while admitting the encoder's own Open/Read/FileShare.Read, so an encode that fails under
        //◇ it is a setup failure. Nothing is killed, seeded or patched.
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
                        StockRunnerCase.Step("call-as", "original", "BeginExecution", HeldOriginalAttempt, "",
                            "hir-invocation-1", "hir-runner-1", "hir-script-1", "", "", ""),
                        StockRunnerCase.Step("call-as", "original", "ExecutionIdentity"),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", HeldOriginalPage, "1",
                            CourseGroup, "SetOperationTimeout", "\t" + SessionBoundMs),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", HeldOriginalPage, "2",
                            CourseGroup, "EstablishSession", runnerCase.Page),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", HeldOriginalPage, "3",
                            CourseGroup, "ResetOperationTimeout", ""),
                        //◆ The same authored-wrong verification as the case above: a continuation-permitted
                        //◆  failure, so its boundary's class is ContinuedFailure and these settings owe a
                        //◆  Required FailureVideo for exactly that class.
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", HeldOriginalPage, "4",
                            CourseGroup, "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                        StockRunnerCase.Step("await-marker", course.MarkerFile, course.MarkerNonce, MarkerBoundMs),
                        StockRunnerCase.Step("call-as", "original", "ExecuteAuthoredRow", HeldOriginalPage, "5",
                            CourseGroup, "EndSession", ""),
                        StockRunnerCase.Step("call-as", "original", "EndExecution"),
                        StockRunnerCase.Step("call-as", "original", "Dispose"),
                        StockRunnerCase.Step("make-as", "successor"),
                        StockRunnerCase.Step("call-as", "successor", "BeginExecution", HeldSuccessorAttempt, "",
                            "hir-invocation-2", "hir-runner-2", "hir-script-2", "", "", ""),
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

                    //◆ The successor's own authored command actually started and nothing has answered it.
                    Assert.True(course.AwaitNavigationRequest(NavigationWait),
                        "the successor's navigation never reached " + course.StartLocation
                            + "; other connections answered: "
                            + course.OtherRequests.ToString(CultureInfo.InvariantCulture));
                    Assert.Equal("/" + course.NavigationNonce, course.RequestTarget);

                    //◆ The original execution, selected by its own authored attempt label and never by a folder.
                    CommandRun located = runnerCase.Command(read, "--mega-review", "locate", "--attempt",
                        HeldOriginalAttempt, "--max-items", "2", "--max-bytes", "1048576", "--format", "json");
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

                    //◆ The frame held belongs to that exact original execution, so this hold is on the
                    //◆  original's own source and not the successor's.
                    Assert.StartsWith(Path.Combine(runnerCase.DataRoot, execution) + Path.DirectorySeparatorChar,
                        course.HeldFrame, StringComparison.OrdinalIgnoreCase);
                }

                //◆ PREREQUISITE 1, the real work this proof stands on: with the worker exclusion released the
                //◆  original's own job is defined, encoded and recorded Completed with its own qualified output,
                //◆  under the hold. A failure to reach this is a setup failure and earns no product claim.
                string job;
                string[] jobWindows;
                string relativePath;
                string length;
                string sha256;
                AwaitCompletedVideo(runnerCase, read, execution, activation, course.HeldFrame,
                    out job, out jobWindows, out relativePath, out length, out sha256);

                //◆ PREREQUISITE 2: the held file is still there, is a promised input of THAT completed job
                //◆  through the window its own VideoInput row names, and no admitted still also consumes it.
                Assert.True(File.Exists(course.HeldFrame),
                    "the held promised input must still stand: " + course.HeldFrame);
                Assert.Contains(HeldInputWindow(runnerCase, read, execution, activation, course.HeldFrame),
                    jobWindows);
                AssertNoStillConsumes(runnerCase, read, execution, activation, course.HeldFrame);

                //◆ The output is an actual supported container at its own execution-relative name, and these
                //◆  exact bytes are what every later phase is compared against.
                string produced = Produced(runnerCase.DataRoot, execution, relativePath);
                byte[] encoded = File.ReadAllBytes(produced);
                Assert.Equal(encoded.Length.ToString(CultureInfo.InvariantCulture), length);
                Assert.False(string.IsNullOrEmpty(sha256), produced);
                Assert.True(encoded.Length > 12, "the encoded output carries no container: " + produced);
                Assert.Equal("ftyp", Encoding.ASCII.GetString(encoded, 4, 4));

                //◆ The real successor runs and releases, and the runner's own owned course drains - observed,
                //◆  not inferred from any worker's exit code - all while the hold still stands.
                course.AnswerNavigation();
                Assert.Null(course.AnswerFault);
                SlimRun run = course.AwaitCourse(CourseJoin);
                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Null(run.Transport);
                Assert.Equal(18, run.Answers.Length);
                Assert.Equal(execution, run.Answers[2], true);
                //◆ The authored verification really failed and permitted continuation.
                Assert.StartsWith(SlimException, run.Answers[6]);
                Assert.Contains("FailedContinue", run.Answers[6]);
                string successor = run.Answers[12];
                Assert.False(string.IsNullOrEmpty(successor)
                    || successor.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
                Assert.NotEqual(execution, successor);
                Assert.StartsWith("Passed: ", run.Answers[14]);
                //◆ PREREQUISITE 3, cleanup: the stock runner exited normally, its owned Job drained to the
                //◆  child alone and its cleanup was confirmed without force.
                Assert.Equal("0", run.RunnerExit);
                Assert.True(run.Drained, run.Describe());
                Assert.True(run.Launch.CleanupConfirmed && !run.Launch.ForcedCleanup, run.Describe());
                //◆ The original's own durable verdict, which nothing below may change.
                AssertDurableNormalEnd(runnerCase, read, execution, activation, "Failed");
                Assert.True(File.Exists(course.HeldFrame),
                    "the held promised input must still stand after the drain: " + course.HeldFrame);

                //◆ THE NAMED READINESS CONTROL. The public final wait does not call this execution ready while
                //◆  an input its completed output stands in for is still there: a sealed prefix could never
                //◆  afterwards record that reclamation, so Ready here would mean the opposite was done.
                //◇ Completed is not Finalized: one is the job's standing above, the other this readiness.
                AssertFinalWaitUnresolved(runnerCase, read, execution, activation, course.HeldFrame,
                    "while this execution's own promised input was held against deletion");

                //◆ Release the exact holder. Nothing else is touched: no kick yet, nothing killed.
                course.ReleaseFrameRead();

                //◆ Releasing changes nothing by itself: one ordinary current readiness read, with no waiting,
                //◆  still finds this execution's finalization owed and its input in place, so whatever settles
                //◆  below is the named recovery's own work and not a pass that retried on its own.
                AssertOwedReadiness(runnerCase, read, course.HeldFrame,
                    "after the hold was released and before any recovery was asked for");
                Assert.True(File.Exists(course.HeldFrame),
                    "the released input must still stand before any kick: " + course.HeldFrame);

                //◆ ONE named shipping recovery of exactly this binding, watched through its whole owned process
                //◆  cohort: every observed member ended by itself, and the one shared worker it owns names this
                //◆  execution's own root and binding and reached ordinary retirement rather than containment.
                //◇ No exit code here is the settlement: a pass that reported custody before its normal
                //◇ retirement exits 1 on this route, so 0 and 1 are both ordinary outcomes and the readiness,
                //◇ the file and the digest below are what establish what happened.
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

                //◆ Now the public final wait calls it ready, the input is actually gone, and the original
                //◆  verdict and the very same qualified output are retained: the same job, the same recorded
                //◆  artifact and byte-for-byte the same encoded file. A re-encode would change those bytes.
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

        //◆ This execution's one video job once its rows carry exactly one job standing Completed with its own
        //◆ qualified output, within a bound: the job identity, the windows that job names, and the recorded
        //◆ artifact's own relative path, length and digest. The only observation is the public rows read.
        //◇ A bound that elapses is this prerequisite failing, never a skipped one. The held path is named in
        //◇ that message because whether the input still stands is what a reader needs beside it.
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
                        Assert.Equal(VideoRules.Mp4V1RuleId,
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

        //◆ The window named by the one VideoInput row of exactly this held frame, which is what binds the file
        //◆ this case holds to a job's own promised input set. Exactly one row may name it.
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

        //◆ No admitted still of this execution names the held frame, so a retained still's own protection of
        //◆ those bytes is excluded as the reason the file is still there.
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

        //◆ This execution's own CURRENT readiness, through the public locate selection by its authored attempt
        //◆ label and with no waiting at all: its finalization is owed and its kind is terminal-with-work.
        private static void AssertOwedReadiness(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string held, string phase)
        {
            CommandRun located = runnerCase.Command(read, "--mega-review", "locate", "--attempt",
                HeldOriginalAttempt, "--max-items", "2", "--max-bytes", "1048576", "--format", "json");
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

        //◆ One bounded public final wait that must answer DeadlineUnresolved: the exit code, the report's own
        //◆ fixed exit line, the selected execution's TerminalPendingWork kind and FinalizeOwed among its named
        //◆ duties. A Ready answer here is the behaviour this case exists to refuse, so the witness carries the
        //◆ whole report and whether the input actually stood.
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

        //◆ Whether this watched member is the recovery child's own shared worker for exactly this root and
        //◆ binding: started from the launched image, a child of that recovery process, and carrying the literal
        //◆ shared-worker vector of this data root, execution and activation.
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

        //◇ Compared by hand so a mismatch reports the two lengths rather than rendering a whole media payload.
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
            string path = runnerCase.SettingsFile;
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        //◆ A Commands-only prefix may spend the read budget before Evidence. Keep following its
        //◆  exact cursor until one complete Evidence page can support the job and artifact counts.
        private static CommandRun VideoRows(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, string role)
        {
            var arguments = new List<string> { "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--role", role, "--max-items", RowPageItems,
                "--max-bytes", "1048576", "--format", "json" };
            var cursors = new HashSet<string>(StringComparer.Ordinal);
            for (int page = 0; page < 8; page++)
            {
                CommandRun rows = runnerCase.Command(read, arguments.ToArray());
                Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
                Assert.Equal(0, rows.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(rows.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("None", answer.GetProperty("fault").GetString());
                    string after = answer.GetProperty("after").GetString();
                    if (after == null)
                    {
                        Assert.Equal("Found", answer.GetProperty("status").GetString());
                        return rows;
                    }
                    Assert.Equal("Partial", answer.GetProperty("status").GetString());
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("index").ValueKind);
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("jobs").ValueKind);
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("gaps").ValueKind);
                    Assert.True(cursors.Add(after), "the command prefix repeated its cursor");
                    if (page == 0) { arguments.Add("--after"); arguments.Add(after); }
                    else arguments[arguments.Count - 1] = after;
                }
            }
            throw new InvalidOperationException("No complete Evidence page for " + role + " within eight rows pages.");
        }

        //◆ These courses need a new physical frame during the original verification call.
        private static void AnimateOriginalPage(StockRunnerCase runnerCase)
        {
            File.AppendAllText(new Uri(runnerCase.Page).LocalPath,
                "<style>@keyframes capture-motion{from{transform:translateX(0)}to{transform:translateX(24px)}}"
                + "#capture-motion{width:16px;height:16px;background:#a40;animation:capture-motion .5s linear infinite alternate}"
                + "</style><div id=\"capture-motion\"></div>", new UTF8Encoding(false));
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
