//◆ Scope: Check exact owned worker or host loss, later-owner video recovery and recorded participant facts.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One held open plus one healthy next execution avoid a synthetic worker-crash simulator.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.ProductGoals
{
    public sealed class AcceptedVideoWorkerLossProductTest
    {
        private readonly ITestOutputHelper _output;

        public AcceptedVideoWorkerLossProductTest(ITestOutputHelper output)
        {
            _output = output;
        }

        private const string CoursePage = "AcceptedVideoWorkerLoss";
        private const string CourseGroup = "Loss";
        private const string SlimException = "__EXCEPTION__:";
        //◆ Scope:        Caller labels for selection only. Binding comes from the fixture's execution answer and
        //◆               recorded activation.
        private const string Run = "wl-runner-1";
        private const string Test = "wl-script-1";
        private const string Attempt = "wl-attempt-a";
        private const string NextRun = "wl-runner-2";
        private const string NextTest = "wl-script-2";
        private const string NextAttempt = "wl-attempt-b";
        private const string HostRun = "hl-runner-1";
        private const string HostTest = "hl-script-1";
        private const string HostAttempt = "hl-attempt-a";
        private const string HostNextRun = "hl-runner-2";
        private const string HostNextTest = "hl-script-2";
        private const string HostNextAttempt = "hl-attempt-b";
        //◆ BoundInference:
        //◆   From:       SlimSteps' termination code on a revalidated PID and birth.
        //◆   Warrants:   This exact owned member was ended by the stimulus.
        private const int KilledExitCode = 9;
        private const string WorkerRole = "shared-video-worker";
        private const string HostRole = "runtime-host";
        //◆ Scope:        Participant identity records, observed exit and nonpresence as distinct observations.
        private const string IdentityObserved = "ProcessIdentityObserved";
        private const string ExitObserved = "ProcessExitObserved";
        private const string NotPresent = "ProcessNotPresent";

        //◆ Scope:
        //◆   Covers:     One continued failure, a promised frame held at a real open, exact owned worker death, and
        //◆               ordinary next-execution recovery of the same job.
        //◆   Excludes:   An opener identity or observed native encode phase.
        //◆ Precondition: Validate image, mode, subject root, PID and birth before ending the worker. Observe the held
        //◆               open first.
        //◆ Precondition: Observe real Job drain within the driver's 60-second bound. A drain failure cannot pass as
        //◆               slow completion.
        [Fact]
        public void AcceptedVideoWorkerLoss_RecoversTheRetainedJobExactlyOnce_WhenItsExactOwnedWorkerDiesWhileItsPromisedSourceFramesAreHeld()
        {
            var runnerCase = StockRunnerCase.OwnStage();
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            Assert.True(File.Exists(RequiredFailureVideo(runnerCase)), "the owned stage policy was not written");
            string held = runnerCase.NewFile("held-payload-report.txt");

            SlimRun run = runnerCase.Run(live,
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", Attempt, "", "wl-invocation-1", Run, Test, "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                //◆ Precondition: Establish the session and arm the hold before the failing row starts so the newest
                //◆               produced frame can be selected.
                StockRunnerCase.Step("hold-payload", held, Run, Test, Attempt),
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use an intentionally wrong expectation against the known page greeting.
                //◇   Because:    The case needs an actual continued failure, not an operation refusal.
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("interrupt-held-worker", held),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(8, run.Answers.Length);
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution), run.Describe());
            Assert.StartsWith("Passed: ", run.Answers[3]);
            Assert.StartsWith(SlimException, run.Answers[4]);
            Assert.Contains("Failed", run.Answers[4]);
            Assert.StartsWith("Passed: ", run.Answers[5]);
            Assert.StartsWith("Released: Failed", run.Answers[6]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            //◆ BoundInference:
            //◆   From:       The arrangement's native break and exact worker termination report.
            //◆   Warrants:   A real open was held on this execution's frame, and one owned worker's exit was observed.
            string[] phases = Phases(held);
            string heldFrame = HeldFrame(Single(phases, "held "), runnerCase.DataRoot, execution);
            Assert.Contains("break observed", phases);
            string interrupted = Single(phases, "interrupted ");
            Assert.False(interrupted.StartsWith("interrupted none", StringComparison.Ordinal), interrupted);
            ParticipantPin killed = Ended(interrupted);
            //◆ BoundInference:
            //◆   From:       The observed exit with the stimulus's code.
            //◆   Warrants:   A positively witnessed death, rather than process absence.
            Assert.Equal("interrupted-exit " + KilledExitCode.ToString(CultureInfo.InvariantCulture),
                Single(phases, "interrupted-exit "));

            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            ParticipantPin activationHost;
            string activation = Activation(runnerCase, read, execution, out activationHost);

            //◆ BoundInference:
            //◆   From:       One accepted job with no output before a later owner runs.
            //◆   Warrants:   Durable job acceptance without an encoded outcome. A CPU hold can already stand.
            //◆   LeavesOpen: The worker's native phase.
            string jobId;
            string pendingReason;
            string authoredRows;
            string killedIdentityKey;
            string killedIdentityParticipant;
            string killedIdentityObserved;
            using (JsonDocument document = Rows(runnerCase, read, execution, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);
                JsonElement jobs = answer.GetProperty("jobs");
                Assert.Equal(1, jobs.GetArrayLength());
                JsonElement entry = jobs[0];
                JsonElement progress = entry.GetProperty("progress");
                if (progress.ValueKind == JsonValueKind.Null)
                    pendingReason = "accepted; no progress recorded";
                else
                {
                    pendingReason = "Held for processor capacity";
                    Assert.Equal("Pending", progress.GetProperty("standing").GetString());
                    Assert.Equal(pendingReason, progress.GetProperty("reason").GetString());
                    Assert.Equal(JsonValueKind.Null, progress.GetProperty("output").ValueKind);
                }
                jobId = entry.GetProperty("job").GetProperty("jobId").GetString();
                Assert.False(string.IsNullOrEmpty(jobId));
                Assert.Equal(0, Roles(answer, "VideoOutput").Count);
                authoredRows = AuthoredResults(answer);
                //◆ Precondition: Bind the held frame to the accepted job through its recorded window before counting it
                //◆               as promised input.
                HeldInput(answer, entry.GetProperty("job"), heldFrame);

                //◆ BoundInference:
                //◆   From:       The killed worker's own identity row with exact PID and birth.
                //◆   Warrants:   The worker reached this execution's recovery pass.
                //◆   LeavesOpen: Any native encode phase or the identity of the opener.
                JsonElement killedIdentity = OwnIdentity(answer, killed, WorkerRole);
                killedIdentityKey = killedIdentity.GetProperty("identity").GetString();
                killedIdentityParticipant = killedIdentity.GetProperty("participant").GetRawText();
                killedIdentityObserved = killedIdentity.GetProperty("observed").GetRawText();
                //◆ Precondition: Observe the predecessor's identity but no loss observation before recovery, so the
                //◆               later read can show the transition.
                Assert.Empty(About(answer, killed));
                HostRowsNameActivation(answer, activationHost);
            }
            //◆ BoundInference:
            //◆   From:       The held source still exists after the worker's exit.
            //◆   Warrants:   Promised membership survived the loss.
            Assert.True(File.Exists(heldFrame), "the held promised frame did not outlive the killed worker: "
                + heldFrame);

            CommandRun pendingText = runnerCase.Command(read,
                "--mega-review", "overview", "--execution", execution, "--activation", activation, "--format", "text");
            Assert.True(pendingText.Launch.NormalCompletion && pendingText.Launch.SingleProcess, pendingText.Describe());
            Assert.Equal(0, pendingText.Launch.ExitCode);
            Assert.Contains("readiness: TerminalPendingWork pendingJobs: 1", pendingText.Output);
            Assert.Contains("pending job: " + jobId + " standing: Pending reason: " + pendingReason,
                pendingText.Output);

            //◆ Scope:
            //◆   Covers:     The ordinary shipping next execution opens a later owner on the same root.
            //◆   Excludes:   A manually requested retry or seeded job.
            SlimRun next = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", NextAttempt, "", "wl-invocation-2", NextRun,
                    NextTest, "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(next.Launch.NormalCompletion, next.Describe());
            Assert.Equal(FixtureEntryChild.Completed, next.Launch.ExitCode);
            Assert.Equal(8, next.Answers.Length);
            Assert.NotEqual(execution, next.Answers[2]);
            Assert.StartsWith("Passed: ", next.Answers[3]);
            Assert.StartsWith("Passed: ", next.Answers[4]);
            Assert.StartsWith("Passed: ", next.Answers[5]);
            Assert.StartsWith("Released: Succeeded", next.Answers[6]);
            Assert.Equal("0", next.RunnerExit);
            //◆ BoundInference:
            //◆   From:       The successor's runner exit and reported Job drain.
            //◆   Warrants:   The fixture Job reached the driver alone without a separate worker-exit wait.
            //◆   LeavesOpen: A worker identity or exit cause inferred from that count.
            Assert.True(next.Drained, next.Describe());

            //◆ Scope:        One bounded public final wait for the original accepted binding.
            CommandRun wait = runnerCase.Command(read, "--mega-final-wait", "--report-file",
                runnerCase.NewFile("worker-loss-final-wait.txt"), "--execution", execution, activation,
                "--timeout-seconds", "45", "--poll-ms", "250");
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
            Assert.Equal(0, wait.Launch.ExitCode);

            CommandRun overview = runnerCase.Command(read,
                "--mega-review", "overview", "--execution", execution, "--activation", activation,
                "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            string overviewTriggers;
            string overviewPrefixes;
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
                //◆ Scope:        The later owner preserves the original recorded automation outcome.
                JsonElement terminal = body.GetProperty("terminal");
                Assert.Equal("Failed", terminal.GetProperty("outcome").GetString());
                Assert.Equal("Lifecycle", terminal.GetProperty("basis").GetProperty("kind").GetString());
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Read the overview's unbounded job count.
                //◇   Because:    A bounded rows page cannot independently exclude an extra job.
                Assert.Equal("1", body.GetProperty("counts").GetProperty("jobs").GetString());
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Reconcile the unbounded trigger count to complete rows bound to the same finalized
                //◇               Commands and Evidence prefixes.
                //◇   Because:    The one authored ContinuedFailure is the scenario trigger. A contended host can also
                //◇               disclose a real missed ResourceSeries interval; any other extra classifier must fail.
                //◆ BoundInference:
                //◆   From:       The named participant observations and the reconciled trigger rows.
                //◆   Warrants:   The participant observations added no footage trigger. Only the authored failure asks
                //◆               for video.
                overviewTriggers = body.GetProperty("counts").GetProperty("triggers").GetString();
                overviewPrefixes = BoundPrefixes(body.GetProperty("source"));
                JsonElement local = body.GetProperty("localPublication");
                Assert.NotEqual(JsonValueKind.Null, local.ValueKind);
                Assert.Equal("Verified", local.GetProperty("standing").GetString());
                JsonElement binding = local.GetProperty("commands").GetProperty("binding");
                Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                Assert.Equal(activation, binding.GetProperty("activationId").GetString());
            }

            //◆ Scope:        The original accepted job and its one recorded completion and output.
            string relativePath;
            string length;
            string sha256;
            using (JsonDocument document = Rows(runnerCase, read, execution, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);
                //◆ Precondition: Require both reads to name the same finalized Commands and Evidence prefixes before
                //◆               reconciling counts.
                Assert.Equal(overviewPrefixes, BoundPrefixes(answer.GetProperty("source")));
                int degradations = QualifyingDegradations(answer, execution);
                _output.WriteLine("AVWL degradation triggers: "
                    + degradations.ToString(CultureInfo.InvariantCulture));
                Assert.Equal((1 + degradations).ToString(CultureInfo.InvariantCulture), overviewTriggers);
                JsonElement jobs = answer.GetProperty("jobs");
                Assert.Equal(1, jobs.GetArrayLength());
                JsonElement entry = jobs[0];
                Assert.Equal(jobId, entry.GetProperty("job").GetProperty("jobId").GetString());
                JsonElement progress = entry.GetProperty("progress");
                Assert.NotEqual(JsonValueKind.Null, progress.ValueKind);
                Assert.Equal(jobId, progress.GetProperty("jobId").GetString());
                Assert.Equal("Completed", progress.GetProperty("standing").GetString());
                JsonElement output = progress.GetProperty("output");
                Assert.NotEqual(JsonValueKind.Null, output.ValueKind);
                Assert.Equal(jobId, output.GetProperty("jobId").GetString());

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Match the only indexed output to the job's recorded completion.
                //◇   Because:    The observed file check is then about the same accepted output, not another payload.
                List<JsonElement> outputs = Roles(answer, "VideoOutput");
                Assert.Equal(1, outputs.Count);
                JsonElement indexed = outputs[0];
                Assert.Equal("Unknown", indexed.GetProperty("availability").GetString());
                JsonElement artifact = indexed.GetProperty("artifact");
                Assert.NotEqual(JsonValueKind.Null, artifact.ValueKind);
                Assert.Equal(JsonValueKind.Null, artifact.GetProperty("command").ValueKind);
                Assert.Equal(jobId, artifact.GetProperty("jobId").GetString());
                Assert.Equal(VideoRules.Mp4V1RuleId,
                    artifact.GetProperty("qualificationRule").GetString());
                Assert.Equal(output.GetProperty("artifactId").GetString(),
                    artifact.GetProperty("artifactId").GetString());
                //◆ Scope:        This case requested no verification stills.
                Assert.Equal(0, Roles(answer, "AdmittedStill").Count);
                relativePath = artifact.GetProperty("relativePath").GetString();
                length = artifact.GetProperty("content").GetProperty("length").GetString();
                sha256 = artifact.GetProperty("content").GetProperty("sha256").GetString();
                //◆ BoundInference:
                //◆   From:       Unchanged authored admission identities, results and effect attempt.
                //◆   Warrants:   The durable rows show no authored replay.
                Assert.Equal(authoredRows, AuthoredResults(answer));

                //◆ BoundInference:
                //◆   From:       The killed worker's original identity row before and after.
                //◆   Warrants:   Its durable key, subject and observation survived recovery.
                JsonElement preserved = OwnIdentity(answer, killed, WorkerRole);
                Assert.Equal(killedIdentityKey, preserved.GetProperty("identity").GetString());
                Assert.Equal(killedIdentityParticipant, preserved.GetProperty("participant").GetRawText());
                Assert.Equal(killedIdentityObserved, preserved.GetProperty("observed").GetRawText());
                //◆ Precondition: Observe a distinct later worker identity beside the exact predecessor.
                DistinctSuccessor(answer, killed);
                //◆ BoundInference:
                //◆   From:       A later observation of the exact predecessor.
                //◆   Warrants:   Observed exit preserves its occurrence; nonpresence preserves none.
                TruthfulLoss(answer, killed, WorkerRole);
                HostRowsNameActivation(answer, activationHost);
            }

            //◆ Precondition: Independently read the actual execution-relative output and match its whole length and
            //◆               digest to the recorded binding.
            string produced = Produced(runnerCase.DataRoot, execution, relativePath);
            byte[] bytes = File.ReadAllBytes(produced);
            Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture), length);
            string digest = Digest(bytes);
            Assert.True(string.Equals(digest, sha256, StringComparison.OrdinalIgnoreCase),
                "the recorded digest " + sha256 + " is not the SHA-256 " + digest + " of " + produced);
            //◆ BoundInference:
            //◆   From:       The observed bytes at offset four.
            //◆   Warrants:   The output carries the MP4 file-type marker.
            //◆   LeavesOpen: Decodability.
            Assert.True(bytes.Length > 12, "the encoded output is too small to carry a container: " + produced);
            Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));

            //◆ BoundInference:
            //◆   From:       Verified accepted output followed by the promised sources absent.
            //◆   Warrants:   Recovery reached the reclaimed result.
            string frames = Path.Combine(runnerCase.DataRoot, execution.ToLowerInvariant(), "frames");
            Assert.False(File.Exists(heldFrame), "the held promised frame was not reclaimed: " + heldFrame);
            Assert.Empty(Directory.Exists(frames)
                ? Directory.GetFiles(frames, "frame-*.jpg") : new string[0]);

            CommandRun again = runnerCase.Command(read,
                "--mega-review", "overview", "--execution", execution, "--activation", activation,
                "--format", "json");
            Assert.Equal(0, again.Launch.ExitCode);
        }

        //◆ Scope:        Loss of the exact activated host after passing authored rows and before normal end. Ordinary
        //◆               next-execution recovery establishes Interrupted without changing the authored record or adding
        //◆               footage.
        //◆ Precondition: Use the fixture's actual owned drain and fail if its bound elapses.
        //◆ Scope:
        //◆   Covers:     Normal exit of the later owner.
        //◆   Excludes:   A RunnerExit guarantee for the first child after its host was killed.
        [Fact]
        public void HostLoss_InterruptsWhenPassingCommandsSurviveWithoutNormalEnd()
        {
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", HostAttempt, "", "hl-invocation-1", HostRun,
                    HostTest, "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                //◆ Precondition: Identify and end the original private host using its image, parent and creation time
                //◆               through the termination handle.
                StockRunnerCase.Step("kill-host", runnerCase.RuntimeImage));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(5, run.Answers.Length);
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution)
                || execution.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
            Assert.StartsWith("Passed: ", run.Answers[3]);
            Assert.StartsWith("Passed: ", run.Answers[4]);
            //◆ BoundInference:
            //◆   From:       The end report names one revalidated owned PID and birth.
            //◆   Warrants:   The exact host termination is established.
            Assert.NotNull(run.Killed);
            Assert.Null(run.Killed.Refusal);
            Assert.True(run.Killed.Pid > 0 && run.Killed.CreatedTicks > 0, run.Describe());
            Assert.Equal(KilledExitCode, run.Killed.ExitCode);
            Assert.True(run.Drained, run.Describe());
            var killedHost = new ParticipantPin(run.Killed.Pid, run.Killed.CreatedTicks);

            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            ParticipantPin activationHost;
            string activation = Activation(runnerCase, read, execution, out activationHost);
            //◆ Precondition: Match the ended host to the host identity named by this execution's activation.
            Assert.Equal(activationHost.Pid, killedHost.Pid);
            Assert.Equal(activationHost.CreatedTicks, killedHost.CreatedTicks);

            //◆ Scope:        The pre-recovery authored record with no observation of the host loss yet.
            string admittedRows;
            using (JsonDocument document = Rows(runnerCase, read, execution, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);
                admittedRows = AdmittedRows(answer);
                Assert.Empty(About(answer, killedHost));
                HostRowsNameActivation(answer, activationHost);
            }

            //◆ Scope:        A healthy next execution uses the ordinary shipping route to the later owner.
            SlimRun next = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", HostNextAttempt, "", "hl-invocation-2",
                    HostNextRun, HostNextTest, "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(next.Launch.NormalCompletion, next.Describe());
            Assert.Equal(FixtureEntryChild.Completed, next.Launch.ExitCode);
            Assert.Equal(8, next.Answers.Length);
            Assert.NotEqual(execution, next.Answers[2]);
            Assert.StartsWith("Passed: ", next.Answers[3]);
            Assert.StartsWith("Passed: ", next.Answers[4]);
            Assert.StartsWith("Passed: ", next.Answers[5]);
            Assert.StartsWith("Released: Succeeded", next.Answers[6]);
            Assert.Equal("0", next.RunnerExit);
            Assert.True(next.Drained, next.Describe());

            using (JsonDocument document = Rows(runnerCase, read, execution, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);
                //◆ BoundInference:
                //◆   From:       The later observation of the exact activated host.
                //◆   Warrants:   Observed exit keeps the actual occurrence. Nonpresence carries no occurrence or
                //◆               inferred death instant.
                TruthfulLoss(answer, killedHost, HostRole);
                HostRowsNameActivation(answer, activationHost);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Require a worker own-identity row.
                //◇   Because:    The record names a recovery producer. Excluding the killed host from worker-role rows
                //◇               would be vacuous.
                int producers = 0;
                foreach (JsonElement row in ParticipantRows(answer))
                    if (row.GetProperty("observation").GetString() == IdentityObserved
                        && row.GetProperty("participant").GetProperty("role").GetString() == WorkerRole)
                        producers++;
                Assert.True(producers >= 1, "this execution's record names no worker identity at all, so the"
                    + " host observation it holds has no recorded producer of its own");
                //◆ BoundInference:
                //◆   From:       Identical admission identities and results before and after.
                //◆   Warrants:   The durable original commands were not replayed in the record.
                Assert.Equal(admittedRows, AdmittedRows(answer));
            }

            string reportPath = runnerCase.NewFile("host-loss-final-wait.txt");
            CommandRun wait = runnerCase.Command(read, "--mega-final-wait", "--report-file", reportPath,
                "--execution", execution, activation, "--timeout-seconds", "10", "--poll-ms", "250");
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
            Assert.Equal(0, wait.Launch.ExitCode);

            CommandRun overview = runnerCase.Command(read,
                "--mega-review", "overview", "--execution", execution, "--activation", activation,
                "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                JsonElement body = answer.GetProperty("overview");
                JsonElement terminal = body.GetProperty("terminal");
                Assert.Equal("Interrupted", terminal.GetProperty("outcome").GetString());
                Assert.Equal("Lifecycle", terminal.GetProperty("basis").GetProperty("kind").GetString());
                //◆ BoundInference:
                //◆   From:       Zero original triggers after passing authored rows and recorded host loss.
                //◆   Warrants:   The participant observation does not request footage.
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Assert the reached consumer's total rather than ignoring the host row.
                //◇   Because:    Reclassifying it as a boundary observation would add one trigger and fail here.
                Assert.Equal("0", body.GetProperty("counts").GetProperty("triggers").GetString());
            }
        }

        [Fact]
        public void HostLoss_FailsFromTheDurableCommandAndRecoversAcceptedVideo()
        {
            var runnerCase = StockRunnerCase.OwnStage();
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            Assert.True(File.Exists(RequiredFailureVideo(runnerCase)), "the owned stage policy was not written");
            SlimRun run = runnerCase.Run(live,
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", HostAttempt, "", "hl-invocation-1", HostRun,
                    HostTest, "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                //◆ Precondition: Revalidate the exact private host's image, parent and creation time through the
                //◆               termination handle.
                StockRunnerCase.Step("kill-host", runnerCase.RuntimeImage));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(5, run.Answers.Length);
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution)
                || execution.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
            Assert.StartsWith("Passed: ", run.Answers[3]);
            Assert.StartsWith(SlimException, run.Answers[4]);
            Assert.Contains("Failed", run.Answers[4]);
            //◆ BoundInference:
            //◆   From:       The end report's exact owned PID and birth.
            //◆   Warrants:   This stimulus actually ended that host.
            Assert.NotNull(run.Killed);
            Assert.Null(run.Killed.Refusal);
            Assert.True(run.Killed.Pid > 0 && run.Killed.CreatedTicks > 0, run.Describe());
            Assert.Equal(KilledExitCode, run.Killed.ExitCode);
            Assert.True(run.Drained, run.Describe());
            var killedHost = new ParticipantPin(run.Killed.Pid, run.Killed.CreatedTicks);

            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            ParticipantPin activationHost;
            string activation = Activation(runnerCase, read, execution, out activationHost);
            //◆ Precondition: Match the ended host to the exact public activation before attributing recovery to host
            //◆               loss.
            Assert.Equal(activationHost.Pid, killedHost.Pid);
            Assert.Equal(activationHost.CreatedTicks, killedHost.CreatedTicks);

            //◆ Scope:        Observe the original authored rows before any later loss answer.
            string windowId;
            string acceptedCommands;
            using (JsonDocument document = Rows(runnerCase, read, execution, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);
                Assert.Equal(0, answer.GetProperty("jobs").GetArrayLength());
                acceptedCommands = AdmittedRows(answer);
                Assert.EndsWith(" Failed", acceptedCommands);
                JsonElement input = Roles(answer, "VideoInput")[0];
                JsonElement windows = input.GetProperty("windowIds");
                Assert.True(windows.GetArrayLength() == 1, "Before takeover, input window links: " + windows);
                windowId = windows[0].GetString();
                Assert.False(string.IsNullOrEmpty(windowId));
                Assert.Empty(About(answer, killedHost));
                HostRowsNameActivation(answer, activationHost);
            }

            //◆ Scope:        A healthy next execution takes the ordinary shipping route to a later owner.
            SlimRun next = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", HostNextAttempt, "", "hl-invocation-2",
                    HostNextRun, HostNextTest, "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(next.Launch.NormalCompletion, next.Describe());
            Assert.Equal(FixtureEntryChild.Completed, next.Launch.ExitCode);
            Assert.Equal(8, next.Answers.Length);
            Assert.NotEqual(execution, next.Answers[2]);
            Assert.StartsWith("Passed: ", next.Answers[3]);
            Assert.StartsWith("Passed: ", next.Answers[4]);
            Assert.StartsWith("Passed: ", next.Answers[5]);
            Assert.StartsWith("Released: Succeeded", next.Answers[6]);
            Assert.True(next.RunnerExit == "0", next.Describe());
            Assert.True(next.Drained, next.Describe());

            using (JsonDocument document = Rows(runnerCase, read, execution, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);
                //◆ BoundInference:
                //◆   From:       The later observation of the activated host.
                //◆   Warrants:   An actual exit keeps its occurrence; nonpresence does not supply one.
                TruthfulLoss(answer, killedHost, HostRole);
                HostRowsNameActivation(answer, activationHost);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Require an own-identity worker row.
                //◇   Because:    The later observation has a recorded producer. Comparing a worker identity to the
                //◇               ended host would prove no distinctness.
                int producers = 0;
                foreach (JsonElement row in ParticipantRows(answer))
                    if (row.GetProperty("observation").GetString() == IdentityObserved
                        && row.GetProperty("participant").GetProperty("role").GetString() == WorkerRole)
                        producers++;
                Assert.True(producers >= 1, "this execution's record names no worker identity at all, so the"
                    + " host observation it holds has no recorded producer of its own");
                Assert.Equal(acceptedCommands, AdmittedRows(answer));
                JsonElement recoveredJobs = answer.GetProperty("jobs");
                Assert.True(recoveredJobs.GetArrayLength() == 1, "After takeover, recovered jobs: " + recoveredJobs);
                JsonElement job = recoveredJobs[0].GetProperty("job");
                Assert.Equal(windowId, Assert.Single(job.GetProperty("windowIds").EnumerateArray()).GetString());
                JsonElement progress = recoveredJobs[0].GetProperty("progress");
                Assert.Equal("Completed", progress.GetProperty("standing").GetString());
                JsonElement artifact = Assert.Single(Roles(answer, "VideoOutput")).GetProperty("artifact");
                Assert.Equal(job.GetProperty("jobId").GetString(), artifact.GetProperty("jobId").GetString());
                Assert.Equal(progress.GetProperty("output").GetProperty("artifactId").GetString(),
                    artifact.GetProperty("artifactId").GetString());
                Assert.Equal(VideoRules.Mp4V1RuleId, artifact.GetProperty("qualificationRule").GetString());
                byte[] bytes = File.ReadAllBytes(Produced(runnerCase.DataRoot, execution,
                    artifact.GetProperty("relativePath").GetString()));
                JsonElement content = artifact.GetProperty("content");
                Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture), content.GetProperty("length").GetString());
                Assert.Equal(content.GetProperty("sha256").GetString(), Digest(bytes));
                Assert.True(bytes.Length > 12, "the recovered video cannot hold an MP4 header");
                Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));
            }

            string reportPath = runnerCase.NewFile("host-loss-final-wait.txt");
            CommandRun wait = runnerCase.Command(read, "--mega-final-wait", "--report-file", reportPath,
                "--execution", execution, activation, "--timeout-seconds", "10", "--poll-ms", "250");
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
            Assert.Equal(0, wait.Launch.ExitCode);

            CommandRun overview = runnerCase.Command(read,
                "--mega-review", "overview", "--execution", execution, "--activation", activation,
                "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                JsonElement body = answer.GetProperty("overview");
                JsonElement terminal = body.GetProperty("terminal");
                Assert.Equal("Failed", terminal.GetProperty("outcome").GetString());
                Assert.Equal("Lifecycle", terminal.GetProperty("basis").GetProperty("kind").GetString());
                //◆ BoundInference:
                //◆   From:       The single counted trigger after recorded host loss.
                //◆   Warrants:   Only the authored failure requests footage.
                Assert.Equal("1", body.GetProperty("counts").GetProperty("triggers").GetString());
            }
        }

        //◆ Scope:        Each authored row's durable admission and latest recorded result, read in authored order.
        private static string AdmittedRows(JsonElement answer)
        {
            var results = new Dictionary<int, string>();
            var admissions = new Dictionary<int, List<string>>();
            foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
            {
                JsonElement command = entry.GetProperty("command");
                if (command.ValueKind == JsonValueKind.Null) continue;
                JsonElement admission = command.GetProperty("admission");
                if (admission.ValueKind == JsonValueKind.Null) continue;
                int row = admission.GetProperty("meaning").GetProperty("row").GetInt32();
                string identity = admission.GetProperty("reference").GetProperty("admissionId").GetString();
                if (!admissions.ContainsKey(row)) admissions[row] = new List<string>();
                if (!admissions[row].Contains(identity)) admissions[row].Add(identity);
                JsonElement result = command.GetProperty("result");
                //◆ Invariant:    Append order is version order for the same authored row.
                if (result.ValueKind != JsonValueKind.Null)
                    results[row] = result.GetProperty("kind").GetString();
            }
            var rows = new List<int>(admissions.Keys);
            rows.Sort();
            Assert.NotEmpty(rows);
            var projected = new List<string>();
            foreach (int row in rows)
            {
                List<string> identities = admissions[row];
                Assert.True(identities.Count == 1, "authored row " + row + " carries " + identities.Count
                    + " distinct admission identities, so one of them is a replay of that row");
                Assert.False(string.IsNullOrEmpty(identities[0]),
                    "authored row " + row + " was admitted without an identity");
                projected.Add(row.ToString(CultureInfo.InvariantCulture) + " " + identities[0] + " "
                    + (results.ContainsKey(row) ? results[row] : "no-result"));
            }
            return string.Join("|", projected);
        }

        //◆ Scope:        The case's deployed policy with one required FailureVideo for ContinuedFailure.
        private static string RequiredFailureVideo(StockRunnerCase runnerCase)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            string path = runnerCase.SettingsFile;
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        //◆ Scope:        Read rows for exactly the original binding under a case-owned item allowance.
        private static JsonDocument Rows(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation)
        {
            CommandRun rows = runnerCase.Command(read,
                "--mega-review", "rows", "--execution", execution, "--activation", activation,
                "--format", "json", "--max-items", "4000", "--max-bytes", "8388608");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            return JsonDocument.Parse(rows.Output);
        }

        //◆ Precondition: Require a null continuation before treating Found as one complete page.
        private static void CompletePage(JsonElement answer)
        {
            Assert.Equal("Found", answer.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
        }

        //◆ Scope:        The exact Commands and Evidence prefixes bound by the answer.
        private static string BoundPrefixes(JsonElement source)
        {
            return source.GetProperty("commands").GetRawText() + "\n"
                + source.GetProperty("evidence").GetRawText();
        }

        //◆ Duty:
        //◆   Actor:      The oracle.
        //◆   Do:         Find one ContinuedFailure linked to the authored wrong row's exact admission. Count other
        //◆               triggers only when each names a carried Missing ResourceSeries gap for this execution.
        //◆ Invariant:    A qualifying link names resource-gap-<execution> and a carried Missing ResourceSeries gap.
        private static int QualifyingDegradations(JsonElement answer, string execution)
        {
            //◆ Scope:        Row 2 is the authored failure whose admission must own the trigger.
            const int failingRow = 2;
            string failing = AdmissionOfAuthoredRow(answer, failingRow);
            var carried = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (JsonElement gap in answer.GetProperty("gaps").EnumerateArray())
                carried[gap.GetProperty("identity").GetString()] = gap;
            int scenario = 0;
            int degradations = 0;
            foreach (JsonElement trigger in answer.GetProperty("triggers").EnumerateArray())
            {
                string classed = trigger.GetProperty("class").GetString();
                Assert.False(string.IsNullOrEmpty(trigger.GetProperty("identity").GetString()),
                    "a trigger of class " + classed + " carries no identity of its own");
                if (classed == "ContinuedFailure")
                {
                    JsonElement command = trigger.GetProperty("command");
                    Assert.NotEqual(JsonValueKind.Null, command.ValueKind);
                    Assert.Equal(execution, command.GetProperty("executionId").GetString());
                    Assert.Equal(failing, command.GetProperty("admissionId").GetString());
                    scenario++;
                    continue;
                }
                Assert.Equal("EvidenceDegradation", classed);
                JsonElement named = trigger.GetProperty("gapIds");
                Assert.NotEqual(JsonValueKind.Null, named.ValueKind);
                Assert.Equal(1, named.GetArrayLength());
                string identity = named[0].GetString();
                JsonElement gap;
                Assert.True(carried.TryGetValue(identity, out gap),
                    "the degradation trigger names a gap this page does not carry: " + identity);
                Assert.Equal("resource-gap-" + execution, identity);
                Assert.Equal("ResourceSeries", gap.GetProperty("source").GetString());
                Assert.Equal("Missing", gap.GetProperty("kind").GetString());
                degradations++;
            }
            Assert.True(scenario == 1, "this execution carries " + scenario.ToString(CultureInfo.InvariantCulture)
                + " ContinuedFailure triggers, not the one its authored failure asks for");
            return degradations;
        }

        private static string AdmissionOfAuthoredRow(JsonElement answer, int row)
        {
            var identities = new List<string>();
            foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
            {
                JsonElement command = entry.GetProperty("command");
                if (command.ValueKind == JsonValueKind.Null) continue;
                JsonElement admission = command.GetProperty("admission");
                if (admission.ValueKind == JsonValueKind.Null) continue;
                if (admission.GetProperty("meaning").GetProperty("row").GetInt32() != row) continue;
                string identity = admission.GetProperty("reference").GetProperty("admissionId").GetString();
                if (!identities.Contains(identity)) identities.Add(identity);
            }
            Assert.True(identities.Count == 1, "authored row " + row.ToString(CultureInfo.InvariantCulture)
                + " carries " + identities.Count.ToString(CultureInfo.InvariantCulture)
                + " distinct admission identities");
            Assert.False(string.IsNullOrEmpty(identities[0]), "authored row "
                + row.ToString(CultureInfo.InvariantCulture) + " was admitted without an identity");
            return identities[0];
        }

        //◆ Precondition: Match the held frame's indexed path and window to this accepted job.
        private static void HeldInput(JsonElement answer, JsonElement job, string heldFrame)
        {
            string recorded = "frames/" + Path.GetFileName(heldFrame);
            var carrying = new List<JsonElement>();
            foreach (JsonElement entry in Roles(answer, "VideoInput"))
            {
                JsonElement raw = entry.GetProperty("rawFrame");
                if (raw.ValueKind == JsonValueKind.Null) continue;
                if (raw.GetProperty("relativePath").GetString() == recorded) carrying.Add(entry);
            }
            Assert.True(carrying.Count == 1, "the held frame " + recorded + " is a source of " + carrying.Count
                + " indexed inputs of this execution, so it is no established input of its accepted job");
            JsonElement jobWindows = job.GetProperty("windowIds");
            Assert.NotEqual(JsonValueKind.Null, jobWindows.ValueKind);
            var owned = new List<string>();
            foreach (JsonElement windowId in jobWindows.EnumerateArray()) owned.Add(windowId.GetString());
            JsonElement windows = carrying[0].GetProperty("windowIds");
            //◆ Precondition: Establish one recorded window for the held frame.
            Assert.NotEqual(JsonValueKind.Null, windows.ValueKind);
            Assert.Equal(1, windows.GetArrayLength());
            Assert.Contains(windows[0].GetString(), owned);
        }

        private static List<JsonElement> ParticipantRows(JsonElement answer)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
            {
                JsonElement lifecycle = entry.GetProperty("lifecycle");
                if (lifecycle.ValueKind == JsonValueKind.Null) continue;
                if (lifecycle.GetProperty("kind").GetString() == "Participant") found.Add(lifecycle);
            }
            return found;
        }

        //◆ Invariant:    Compare exact process PID and creation instant on the same OS UTC basis.
        private static bool Names(JsonElement participant, ParticipantPin pin)
        {
            if (participant.ValueKind == JsonValueKind.Null) return false;
            return participant.GetProperty("pid").GetInt32() == pin.Pid
                && participant.GetProperty("startTime").GetDateTimeOffset().UtcTicks == pin.CreatedTicks;
        }

        //◆ Scope:
        //◆   Covers:     Rows about the exact process.
        //◆   Excludes:   Its own identity record.
        private static List<JsonElement> About(JsonElement answer, ParticipantPin pin)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement row in ParticipantRows(answer))
            {
                if (row.GetProperty("observation").GetString() == IdentityObserved) continue;
                if (!Names(row.GetProperty("participant"), pin)) continue;
                found.Add(row);
            }
            return found;
        }

        //◆ Invariant:    A Participant row carries no command, effect, delivery or closure.
        private static void Inert(JsonElement row, string role)
        {
            Assert.Equal(role, row.GetProperty("participant").GetProperty("role").GetString());
            Assert.Equal(role, row.GetProperty("participantId").GetString());
            Assert.Equal(role == WorkerRole ? "SharedVideoWorker" : "RuntimeHost",
                row.GetProperty("boundary").GetString());
            Assert.Equal(JsonValueKind.Null, row.GetProperty("command").ValueKind);
            Assert.Equal("None", row.GetProperty("effect").GetString());
            Assert.Equal("None", row.GetProperty("delivery").GetString());
            Assert.Equal(JsonValueKind.Null, row.GetProperty("ownClosureBegan").ValueKind);
            Assert.Equal("None", row.GetProperty("closureScope").GetString());
            Assert.Equal(JsonValueKind.Null, row.GetProperty("session").ValueKind);
        }

        //◆ Scope:        The exact process's one durable own-identity record.
        private static JsonElement OwnIdentity(JsonElement answer, ParticipantPin pin, string role)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement row in ParticipantRows(answer))
            {
                if (row.GetProperty("observation").GetString() != IdentityObserved) continue;
                if (!Names(row.GetProperty("participant"), pin)) continue;
                found.Add(row);
            }
            Assert.True(found.Count == 1, "this execution's record holds " + found.Count
                + " own-identity participant rows for " + pin.Describe()
                + ", so none of them is that process's one durable identity record");
            Inert(found[0], role);
            Assert.Equal(JsonValueKind.Null, found[0].GetProperty("source").ValueKind);
            Assert.False(string.IsNullOrEmpty(found[0].GetProperty("identity").GetString()),
                "a participant identity row was recorded under no identity of its own");
            return found[0];
        }

        //◆ BoundInference:
        //◆   From:       One truthful later observation of the exact process.
        //◆   Warrants:   Either exit with its observed occurrence, or nonpresence without one.
        private static void TruthfulLoss(JsonElement answer, ParticipantPin pin, string role)
        {
            List<JsonElement> found = About(answer, pin);
            Assert.True(found.Count == 1, "this execution's record holds " + found.Count
                + " observations about " + pin.Describe() + " after its loss, so none of them is the one"
                + " answer a later owner recorded about it");
            JsonElement row = found[0];
            Inert(row, role);
            string observation = row.GetProperty("observation").GetString();
            JsonElement source = row.GetProperty("source");
            if (observation == NotPresent)
            {
                //◆ BoundInference:
                //◆   From:       Nonpresence.
                //◆   Warrants:   The process was not observed at the later read.
                //◆   LeavesOpen: Prior existence, exit code, occurrence or cause.
                Assert.Equal(JsonValueKind.Null, source.ValueKind);
                return;
            }
            Assert.True(observation == ExitObserved, "a later owner recorded " + observation + " about "
                + pin.Describe() + ", which is neither an observed exit nor a nonpresence");
            //◆ BoundInference:
            //◆   From:       An observed exit's UTC interval.
            //◆   Warrants:   The real occurrence can be carried without a source tick derived from UTC.
            Assert.NotEqual(JsonValueKind.Null, source.ValueKind);
            Assert.Equal("Observed", source.GetProperty("utcDisposition").GetString());
            Assert.Equal("Interval", source.GetProperty("shape").GetString());
            DateTimeOffset opened = source.GetProperty("utcBefore").GetDateTimeOffset();
            DateTimeOffset closed = source.GetProperty("utcAfter").GetDateTimeOffset();
            Assert.True(closed > opened, "the recorded exit occurrence spans no interval, so its own"
                + " resolution is not positive: " + source.GetRawText());
            //◆ Invariant:    Compare observed exit with the pinned birth on the same UTC basis.
            Assert.True(opened.UtcTicks >= pin.CreatedTicks, "the recorded exit occurrence precedes the"
                + " process's own birth, so it is no occurrence of " + pin.Describe() + ": "
                + source.GetRawText());
        }

        //◆ Precondition: Observe a distinct worker-role own-identity record after the predecessor dies.
        private static void DistinctSuccessor(JsonElement answer, ParticipantPin killed)
        {
            int successors = 0;
            foreach (JsonElement row in ParticipantRows(answer))
            {
                if (row.GetProperty("observation").GetString() != IdentityObserved) continue;
                JsonElement participant = row.GetProperty("participant");
                if (participant.GetProperty("role").GetString() != WorkerRole) continue;
                if (Names(participant, killed)) continue;
                successors++;
            }
            Assert.True(successors >= 1, "this execution's record names no worker identity other than the"
                + " killed " + killed.Describe() + ", so no later owner ever recorded itself");
        }

        //◆ Invariant:    Every runtime-host participant row identifies the exact host named by activation.
        private static void HostRowsNameActivation(JsonElement answer, ParticipantPin activationHost)
        {
            foreach (JsonElement row in ParticipantRows(answer))
            {
                JsonElement participant = row.GetProperty("participant");
                if (participant.GetProperty("role").GetString() != HostRole) continue;
                Assert.True(Names(participant, activationHost), "a runtime-host participant row names a"
                    + " process other than this execution's own activated host " + activationHost.Describe()
                    + ": " + participant.GetRawText());
            }
        }

        private static List<JsonElement> Roles(JsonElement answer, string role)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in answer.GetProperty("index").EnumerateArray())
                if (entry.GetProperty("role").GetString() == role) found.Add(entry);
            return found;
        }

        //◆ Scope:        Original authored rows and the established session's effect attempt, as presented by the
        //◆               record.
        private static string AuthoredResults(JsonElement answer)
        {
            var results = new Dictionary<int, string>();
            var issuances = new Dictionary<int, string>();
            var admissions = new Dictionary<int, List<string>>();
            foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
            {
                JsonElement command = entry.GetProperty("command");
                if (command.ValueKind == JsonValueKind.Null) continue;
                JsonElement admission = command.GetProperty("admission");
                if (admission.ValueKind == JsonValueKind.Null) continue;
                int row = admission.GetProperty("meaning").GetProperty("row").GetInt32();
                string identity = admission.GetProperty("reference").GetProperty("admissionId").GetString();
                if (!admissions.ContainsKey(row)) admissions[row] = new List<string>();
                if (!admissions[row].Contains(identity)) admissions[row].Add(identity);
                JsonElement result = command.GetProperty("result");
                if (result.ValueKind == JsonValueKind.Null) continue;
                //◆ Invariant:    Append order selects the latest recorded version for the same authored row.
                results[row] = result.GetProperty("kind").GetString();
                JsonElement issuance = command.GetProperty("issuance");
                issuances[row] = issuance.ValueKind == JsonValueKind.Null ? "no-issuance"
                    : "attempt " + issuance.GetProperty("attemptId").GetString();
            }
            Assert.Equal(3, results.Count);
            Assert.Equal("Succeeded", results[1]);
            Assert.Equal("Failed", results[2]);
            Assert.Equal("Succeeded", results[3]);
            //◆ Precondition: Observe an actual effect attempt in the established session before comparing it after
            //◆               recovery.
            Assert.StartsWith("attempt ", issuances[1]);
            Assert.NotEqual("attempt ", issuances[1]);
            var projected = new List<string>();
            for (int row = 1; row <= 3; row++)
            {
                List<string> identities = admissions[row];
                Assert.True(identities.Count == 1, "authored row " + row + " carries " + identities.Count
                    + " distinct admission identities, so one of them is a replay of that row");
                Assert.False(string.IsNullOrEmpty(identities[0]),
                    "authored row " + row + " was admitted without an identity");
                projected.Add(row.ToString(CultureInfo.InvariantCulture) + " " + identities[0] + " "
                    + results[row] + " " + issuances[row]);
            }
            return string.Join("|", projected);
        }

        //◆ Scope:        Activation and host identity actually recorded under the selected execution.
        private static string Activation(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, out ParticipantPin host)
        {
            CommandRun locate = runnerCase.Command(read,
                "--mega-review", "locate", "--execution", execution, "--max-items", "2",
                "--max-bytes", "1048576", "--format", "json");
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
                //◆ Precondition: A live activation must identify the host process that opened it.
                JsonElement recorded = items[0].GetProperty("activation").GetProperty("host");
                Assert.NotEqual(JsonValueKind.Null, recorded.ValueKind);
                int pid = recorded.GetProperty("pid").GetInt32();
                Assert.True(pid > 0, locate.Describe());
                Assert.Equal(HostRole, recorded.GetProperty("role").GetString());
                host = new ParticipantPin(pid, recorded.GetProperty("startTime").GetDateTimeOffset().UtcTicks);
                return activation;
            }
        }

        private static string[] Phases(string path)
        {
            Assert.True(File.Exists(path), "the held-payload arrangement wrote no report: " + path);
            return File.ReadAllLines(path).Where(line => line.Length > 0).ToArray();
        }

        private static string Single(string[] phases, string prefix)
        {
            string[] matching = phases.Where(line => line.StartsWith(prefix, StringComparison.Ordinal))
                .ToArray();
            Assert.Single(matching);
            return matching[0];
        }

        //◆ Precondition: Bind the held frame's exact reported path to this execution's public identity.
        private static string HeldFrame(string line, string dataRoot, string execution)
        {
            string[] parts = line.Split(' ');
            Assert.Equal(10, parts.Length);
            Assert.Equal("execution", parts[2]);
            Assert.Equal(execution.ToLowerInvariant(), ChildText.Decode(parts[3]));
            string frame = ChildText.Decode(parts[1]);
            string folder = Path.Combine(dataRoot, execution.ToLowerInvariant(), "frames");
            Assert.Equal(folder, Path.GetDirectoryName(frame));
            Assert.StartsWith("frame-", Path.GetFileName(frame));
            Assert.EndsWith(".jpg", Path.GetFileName(frame));
            return frame;
        }

        //◆ Precondition: Establish ended-worker PID and birth positively before claiming its loss.
        private static ParticipantPin Ended(string line)
        {
            string[] parts = line.Split(' ');
            Assert.Equal(3, parts.Length);
            int pid;
            long createdTicks;
            Assert.True(int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out pid)
                && pid > 0, line);
            Assert.True(long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture,
                out createdTicks) && createdTicks > 0, line);
            return new ParticipantPin(pid, createdTicks);
        }

        //◆ Scope:        An exact pinned OS process identity as PID and UTC creation instant.
        private sealed class ParticipantPin
        {
            internal ParticipantPin(int pid, long createdTicks) { Pid = pid; CreatedTicks = createdTicks; }
            internal int Pid { get; }
            internal long CreatedTicks { get; }
            internal string Describe()
            {
                return "pid " + Pid.ToString(CultureInfo.InvariantCulture) + " born "
                    + CreatedTicks.ToString(CultureInfo.InvariantCulture);
            }
        }

        private static string Digest(byte[] bytes)
        {
            using (SHA256 hash = SHA256.Create())
                return string.Concat(hash.ComputeHash(bytes)
                    .Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }

        //◆ Precondition: Resolve published artifact paths relative to the producing execution.
        private static string Produced(string root, string execution, string relativePath)
        {
            Assert.False(string.IsNullOrEmpty(relativePath));
            Assert.False(Path.IsPathRooted(relativePath), "an artifact path is relative: " + relativePath);
            string resolved = Path.Combine(root, execution.ToLowerInvariant(), relativePath.Replace('/', '\\'));
            Assert.True(File.Exists(resolved), "the execution-relative artifact names no file: " + resolved);
            return resolved;
        }
    }
}
