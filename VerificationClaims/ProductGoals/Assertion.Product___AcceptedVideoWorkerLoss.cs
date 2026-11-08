//◆ Declares exact owned-process death, later-owner recovery of one accepted video and its participant facts.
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
        //◆ Caller labels only, distinct per root (worker-loss/host-loss, original/next); the actual
        //◆  binding is the execution identity the fixture answers and the activation the record holds.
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
        //◆ SlimSteps' own chosen termination code for an owned member it ends. The revalidated pid and
        //◆  birth below establish WHICH process died; this exact code then rules out a coincidental
        //◆  unrelated death of that same already-identified process, not causality by itself.
        private const int KilledExitCode = 9;
        //◆ The exact role text every producer of a participant row names for these two boundaries, so one
        //◆  process reads the same whoever recorded it (ExecutionRecovery's own SubjectOf).
        private const string WorkerRole = "shared-video-worker";
        private const string HostRole = "runtime-host";
        //◆ The three participant observations this record can carry. An identity record names a subject; the
        //◆  other two are answers ABOUT a subject, and only an exit may carry an occurrence.
        private const string IdentityObserved = "ProcessIdentityObserved";
        private const string ExitObserved = "ProcessExitObserved";
        private const string NotPresent = "ProcessNotPresent";

        //◆ One continued failure makes the promised FailureVideo owed; one produced frame is held open,
        //◆ whose break is the positive witness of a real native hold, and only then is the shared worker
        //◆ ended by validated image/mode/subject-root/pid-birth identity, never by exit code alone.
        //◆ The ordinary next-execution recovery route then completes this same retained job exactly once,
        //◆ with its original authored results and effect attempt unchanged and its held frame reclaimed
        //◆ only after that output; each outcome's own detail is asserted at its own site below.
        //◇ The named condition is exactly what the evidence carries: the worker dies while this
        //◇ execution's own promised frames are held. An oplock break attributes no opener, so nothing
        //◇ here claims the open happened inside the worker's own frame read.
        //◇ Expected values (rows, page, references, killed exit code) are this case's own; the record is
        //◇ only observed, nothing is ever seeded.
        //◇ SlimSteps ends a child only once its Job holds nothing but itself within its own 60s drain, so
        //◇ this whole recovery must complete inside that bound; a slower host answers drained false, not a pass.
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
                //◆ Armed on the established session and immediately before the failing row starts, so the
                //◆  latest already-produced frame is at most one capture cadence (250 ms) older than that
                //◆  row's own operation start, while the extent that row opens reaches the configured 10 s
                //◆  lead-in back from it: this frame lies inside the failure window by construction rather
                //◆  than by winning a race against the window's own end.
                StockRunnerCase.Step("hold-payload", held, Run, Test, Attempt),
                //◆ A real continued failure: the page's own #greeting text is "Hello Mega", so this
                //◆  expectation is authored wrong on purpose and the FailureVideo its class names is owed.
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("interrupt-held-worker", held),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            //◆ Eight Slim steps answer; the two held-payload steps are driver actions and answer nothing.
            Assert.Equal(8, run.Answers.Length);
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution), run.Describe());
            Assert.StartsWith("Passed: ", run.Answers[3]);
            //◆ The verification really failed rather than being refused, expired or left unestablished.
            Assert.StartsWith(SlimException, run.Answers[4]);
            Assert.Contains("Failed", run.Answers[4]);
            //◆ Continuation was permitted, so the session still ended through its own authored row.
            Assert.StartsWith("Passed: ", run.Answers[5]);
            //◆ The foreground release still happens, and its outcome is the failure the script produced.
            Assert.StartsWith("Released: Failed", run.Answers[6]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            //◆ The arrangement's own phases: a real native open was held on a frame this exact execution
            //◆  produced, and exactly one owned worker was ended by its revalidated identity, with its own
            //◆  observed exit. "interrupted none" and "break none" are refusals to claim a loss.
            string[] phases = Phases(held);
            string heldFrame = HeldFrame(Single(phases, "held "), runnerCase.DataRoot, execution);
            Assert.Contains("break observed", phases);
            string interrupted = Single(phases, "interrupted ");
            Assert.False(interrupted.StartsWith("interrupted none", StringComparison.Ordinal), interrupted);
            ParticipantPin killed = Ended(interrupted);
            //◆ The killed worker's own exit was actually observed and carries this stimulus's own code, so the
            //◆  death is established rather than inferred from an absent process.
            Assert.Equal("interrupted-exit " + KilledExitCode.ToString(CultureInfo.InvariantCulture),
                Single(phases, "interrupted-exit "));

            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            ParticipantPin activationHost;
            string activation = Activation(runnerCase, read, execution, out activationHost);

            //◆ The record as it actually stands with the worker dead and no later owner yet: one accepted job
            //◆  of this execution, no progress row of any standing, and no output. Nothing here infers a
            //◆  native phase from metadata, and no Pending or Processing row is claimed: between
            //◆  acceptance and an outcome the product appends no progress row at all.
            string jobId;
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
                Assert.Equal(JsonValueKind.Null, entry.GetProperty("progress").ValueKind);
                jobId = entry.GetProperty("job").GetProperty("jobId").GetString();
                Assert.False(string.IsNullOrEmpty(jobId));
                Assert.Equal(0, Roles(answer, "VideoOutput").Count);
                authoredRows = AuthoredResults(answer);
                //◆ The held frame is a source of exactly this accepted job, by the record's own window
                //◆  membership: a frame outside the failure window would be removed as unpromised instead,
                //◆  and a break on that removal would prove nothing about any encode.
                HeldInput(answer, entry.GetProperty("job"), heldFrame);

                //◆ The killed worker's own identity row already stands PUBLICLY, recorded by that worker
                //◆  itself: the exact pid and birth this case ended, in the worker role. It establishes that
                //◆  this process RAN and owned this execution's recovery pass.
                //◇ It is NOT evidence that any native encode began, and nothing here reads it as such: its
                //◇ producer writes it before reaching anything native, so the held-payload break asserted
                //◇ above remains the one positive witness of a real held native read.
                JsonElement killedIdentity = OwnIdentity(answer, killed, WorkerRole);
                killedIdentityKey = killedIdentity.GetProperty("identity").GetString();
                killedIdentityParticipant = killedIdentity.GetProperty("participant").GetRawText();
                killedIdentityObserved = killedIdentity.GetProperty("observed").GetRawText();
                //◆ Nothing has answered about that loss yet: with the worker dead and no later owner, the
                //◆  record holds its identity and no observation of it at all, so the AFTER read below
                //◆  observes a real transition rather than restating what already stood here.
                Assert.Empty(About(answer, killed));
                //◆ Whatever host rows this prefix holds, they name this execution's own activated host.
                HostRowsNameActivation(answer, activationHost);
            }
            //◆ The retained source the recovery must read still exists after its own worker died, under this
            //◆  execution's own frame folder: the promised membership outlived the loss.
            Assert.True(File.Exists(heldFrame), "the held promised frame did not outlive the killed worker: "
                + heldFrame);

            CommandRun pendingText = runnerCase.Command(read,
                "--mega-review", "overview", "--execution", execution, "--activation", activation, "--format", "text");
            Assert.True(pendingText.Launch.NormalCompletion && pendingText.Launch.SingleProcess, pendingText.Describe());
            Assert.Equal(0, pendingText.Launch.ExitCode);
            Assert.Contains("readiness: TerminalPendingWork pendingJobs: 1", pendingText.Output);
            Assert.Contains("pending job: " + jobId + " standing: Pending reason: accepted; no progress recorded",
                pendingText.Output);

            //◆ The ordinary shipping route to a later owner: one healthy next execution on this same data
            //◆  root, under the frozen zero-idle profile with no FailureVideo obligation of its own. Its own
            //◆  normal release kicks a worker for itself, and that worker's own dispatch pass sweeps this root
            //◆  and reaches the original execution. No manual recovery request and no seeded job is used.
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

            //◆ Healthy next-test progress in its own right: every authored row of the next execution passed
            //◆  and it released succeeded, so the earlier loss blocked no later work.
            Assert.True(next.Launch.NormalCompletion, next.Describe());
            Assert.Equal(FixtureEntryChild.Completed, next.Launch.ExitCode);
            Assert.Equal(8, next.Answers.Length);
            Assert.NotEqual(execution, next.Answers[2]);
            Assert.StartsWith("Passed: ", next.Answers[3]);
            Assert.StartsWith("Passed: ", next.Answers[4]);
            Assert.StartsWith("Passed: ", next.Answers[5]);
            Assert.StartsWith("Released: Succeeded", next.Answers[6]);
            Assert.Equal("0", next.RunnerExit);
            //◆ The next child ends only once its own Job holds nothing but itself, so a true drain is also the
            //◆  observation that the worker it kicked finished and exited by itself.
            Assert.True(next.Drained, next.Describe());

            //◆ One bounded public wait on the original execution: exit 0 is accepted source and verified local
            //◆  final review, which only an actually recovered and finalized execution reaches.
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
                //◆ The terminal is reached with nothing owed, no job pending and no work reason outstanding.
                Assert.Equal("Published", readiness.GetProperty("kind").GetString());
                Assert.Equal(0, readiness.GetProperty("pending").GetArrayLength());
                Assert.Equal(0, readiness.GetProperty("pendingJobs").GetArrayLength());
                Assert.Equal("None", readiness.GetProperty("unavailable").GetString());
                JsonElement body = answer.GetProperty("overview");
                //◆ The original automation outcome is untouched by the later owner: the failure the script
                //◆  produced, still elected from this execution's own ending fact.
                JsonElement terminal = body.GetProperty("terminal");
                Assert.Equal("Failed", terminal.GetProperty("outcome").GetString());
                Assert.Equal("Lifecycle", terminal.GetProperty("basis").GetProperty("kind").GetString());
                //◆ One accepted job in total, counted by the overview's own unbounded count rather than by a
                //◆  bounded page, so the exactly-once claim below rests on the whole execution.
                Assert.Equal("1", body.GetProperty("counts").GetProperty("jobs").GetString());
                //◆ ONE original trigger for the whole execution, and it is the authored row's own continued
                //◆  failure. This count is the reached consumer's own unbounded tally over every classifier it
                //◆  has: a failing result, a recorded deadline, a boundary observation, an irrecoverable job
                //◆  and an evidence gap. So the participant rows asserted above added no original loss and
                //◆  requested no further footage, and this execution's only promised video stays the one its
                //◆  authored failure asked for.
                //◆ That count is carried to the rows read below rather than compared to a literal here: the
                //◆  trigger rows themselves stand in that read, so the tally is reconciled to the rows
                //◆  actually witnessed - this one scenario trigger, plus every further trigger shown there to
                //◆  be the product truthfully disclosing a missed resource-sampling interval of this same
                //◆  execution. The prefix pair is carried with it, because reconciling two reads is sound only
                //◆  while both bind the same finalized Commands and Evidence prefixes.
                //◇ The exact literal "1" was this case's own expectation of a QUIET host, not a claim about
                //◇ the product: on a contended host the sampler really does miss a 1000 ms interval, and the
                //◇ Required ResourceSeries obligation then records a Missing gap and the EvidenceDegradation
                //◇ trigger that discloses it. Nothing about this execution's own work changes, so that is a
                //◇ statement about the host. Every other classifier is still refused below: a participant row
                //◇ re-kinded to a boundary observation, a passed deadline or an irrecoverable job is neither
                //◇ the scenario's own class nor a qualifying degradation, and fails there.
                overviewTriggers = body.GetProperty("counts").GetProperty("triggers").GetString();
                overviewPrefixes = BoundPrefixes(body.GetProperty("source"));
                JsonElement local = body.GetProperty("localPublication");
                Assert.NotEqual(JsonValueKind.Null, local.ValueKind);
                Assert.Equal("Verified", local.GetProperty("standing").GetString());
                JsonElement binding = local.GetProperty("commands").GetProperty("binding");
                Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                Assert.Equal(activation, binding.GetProperty("activationId").GetString());
            }

            //◆ The same original accepted job, completed once, with its own output: a replayed or duplicated
            //◆  attempt would carry a second job, a second completion or a second qualified artifact.
            string relativePath;
            string length;
            string sha256;
            using (JsonDocument document = Rows(runnerCase, read, execution, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);
                //◆ The trigger rows read where they actually stand, and the overview's unbounded tally
                //◆  reconciled to them: exactly one scenario trigger, and beside it nothing but qualifying
                //◆  degradations. This page binds the same finalized Commands and Evidence prefixes the
                //◆  overview bound, so the count and the rows are statements about one record.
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

                //◆ Exactly one indexed video output for this execution, and it is the completion's own output.
                //◆  Availability is Unknown because a rows read never stats or fetches a payload, and a
                //◆  worker-written artifact carries no command: the execution link is this scoped read plus
                //◆  the job identity, never an attributed command.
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
                //◆ This case requested no VerificationStills obligation, so no still is promised and none may
                //◆  be presented; an invented still would also have held back the reclamation below.
                Assert.Equal(0, Roles(answer, "AdmittedStill").Count);
                relativePath = artifact.GetProperty("relativePath").GetString();
                length = artifact.GetProperty("content").GetProperty("length").GetString();
                sha256 = artifact.GetProperty("content").GetProperty("sha256").GetString();
                //◆ No browser effect was replayed by the recovery and no authored row was admitted again: the
                //◆  original rows keep their own admission identities, results and issuance shapes, and the
                //◆  one effectful session command keeps its original issuance attempt.
                Assert.Equal(authoredRows, AuthoredResults(answer));

                //◆ The killed worker's own identity row survived the whole recovery EXACTLY: the same durable
                //◆  key, and its participant and its first finding time byte for byte as its own producer
                //◆  wrote them. A later pass reuses an already accepted row instead of restamping it, so a
                //◆  rewritten identity or a refreshed observation time fails right here.
                JsonElement preserved = OwnIdentity(answer, killed, WorkerRole);
                Assert.Equal(killedIdentityKey, preserved.GetProperty("identity").GetString());
                Assert.Equal(killedIdentityParticipant, preserved.GetProperty("participant").GetRawText());
                Assert.Equal(killedIdentityObserved, preserved.GetProperty("observed").GetRawText());
                //◆ A later owner recorded its own distinct worker identity, so this output was produced by
                //◆  another process and not by the one this case ended.
                DistinctSuccessor(answer, killed);
                //◆ And that later owner answered truthfully about the predecessor it replaced: an observed
                //◆  exit keeping the occurrence its reading established, or a nonpresence keeping none. No
                //◆  fabricated cause, no invented death instant and no encoder child identity can pass.
                TruthfulLoss(answer, killed, WorkerRole);
                //◆ Every host row still names this execution's own activated runtime host.
                HostRowsNameActivation(answer, activationHost);
            }

            //◆ The output is an actual file at its own execution-relative name, and the record's whole binding
            //◆  - both its length and its digest - is checked against those bytes rather than taken from the
            //◆  answer: a nonempty digest alone would accept any other payload of the same length.
            string produced = Produced(runnerCase.DataRoot, execution, relativePath);
            byte[] bytes = File.ReadAllBytes(produced);
            Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture), length);
            string digest = Digest(bytes);
            Assert.True(string.Equals(digest, sha256, StringComparison.OrdinalIgnoreCase),
                "the recorded digest " + sha256 + " is not the SHA-256 " + digest + " of " + produced);
            //◆ A supported MediaFoundation output, by its own container signature rather than its name.
            Assert.True(bytes.Length > 12, "the encoded output is too small to carry a container: " + produced);
            Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));

            //◆ Reclamation follows the verified completion and nothing else: this execution's own promised
            //◆  frames, shown present while the job was still owed, are gone once that output stands. The
            //◆  folder read is this execution's own, so an absence elsewhere could not stand in for it.
            string frames = Path.Combine(runnerCase.DataRoot, execution.ToLowerInvariant(), "frames");
            Assert.False(File.Exists(heldFrame), "the held promised frame was not reclaimed: " + heldFrame);
            Assert.Empty(Directory.Exists(frames)
                ? Directory.GetFiles(frames, "frame-*.jpg") : new string[0]);

            //◆ Healthy progress after the loss: the same read root still answers for this execution.
            CommandRun again = runnerCase.Command(read,
                "--mega-review", "overview", "--execution", execution, "--activation", activation,
                "--format", "json");
            Assert.Equal(0, again.Launch.ExitCode);
        }

        //◆ The exact live runtime host of a healthy, still-open execution is ended outright after its
        //◆ activation and passing authored rows stand durably. The host writes no normal end.
        //◆ The same ordinary next-execution recovery route as the worker-loss case above then reaches
        //◆ this orphaned record, records its own identity and answers truthfully about the host the
        //◆ activation names.
        //◇ Exact host loss yields Interrupted without changing the authored results or adding a footage trigger.
        //◇ Expected values (page, references, rows, killed exit code) are this case's own; the record is
        //◇ only observed, nothing is ever seeded.
        //◇ SlimSteps ends a child only once its Job holds nothing but itself within its own drain, so a
        //◇ slower host answers drained false, not a pass.
        //◇ Asymmetry disclosed: unlike the worker-loss case, no RunnerExit is asserted for the first
        //◇ child — a runner exit code after its own host was killed under it is promised nowhere.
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
                //◆ A real passing row, so this execution has one positively completed authored command of its
                //◆  own standing in the record before anything is killed.
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                //◆ End the exact private host of this runner, by image, parent and a creation time re-read
                //◆  through the very handle that terminates it. No End, release, Dispose or bye is sent, so
                //◆  nothing ever asked this execution to stop and no ending fact can be recorded.
                StockRunnerCase.Step("kill-host", runnerCase.RuntimeImage));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            //◆ Five Slim steps answer; kill-host is a driver action and answers nothing.
            Assert.Equal(5, run.Answers.Length);
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution)
                || execution.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
            Assert.StartsWith("Passed: ", run.Answers[3]);
            Assert.StartsWith("Passed: ", run.Answers[4]);
            //◆ The kill is positive and exact: one owned member ended by its revalidated pid and birth, with
            //◆  this stimulus's own observed exit code. A refusal would carry no identity at all.
            Assert.NotNull(run.Killed);
            Assert.Null(run.Killed.Refusal);
            Assert.True(run.Killed.Pid > 0 && run.Killed.CreatedTicks > 0, run.Describe());
            Assert.Equal(KilledExitCode, run.Killed.ExitCode);
            Assert.True(run.Drained, run.Describe());
            var killedHost = new ParticipantPin(run.Killed.Pid, run.Killed.CreatedTicks);

            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            ParticipantPin activationHost;
            string activation = Activation(runnerCase, read, execution, out activationHost);
            //◆ The process this case ended IS the host this execution's own public activation names, so the
            //◆  loss asserted below is this execution's own host and not another process of the same image.
            Assert.Equal(activationHost.Pid, killedHost.Pid);
            Assert.Equal(activationHost.CreatedTicks, killedHost.CreatedTicks);

            //◆ The record as it stands with the host dead and no later owner: its authored rows, and no
            //◆  answer about the host at all. This is the baseline the AFTER read is a transition from.
            string admittedRows;
            using (JsonDocument document = Rows(runnerCase, read, execution, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);
                admittedRows = AdmittedRows(answer);
                Assert.Empty(About(answer, killedHost));
                HostRowsNameActivation(answer, activationHost);
            }

            //◆ The ordinary shipping route to a later owner, with no manual recovery request: one healthy
            //◆  next execution on this same data root, whose own normal release kicks a worker whose bounded
            //◆  dispatch pass sweeps this root by folder and so reaches the orphaned record above.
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

            //◆ The healthy next execution actually completed in its own right: every authored row passed, it
            //◆  released succeeded, and its child drained, so the earlier host loss blocked no later work.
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
                //◆ A later owner answered truthfully about this execution's own activated host: an observed
                //◆  exit keeping the occurrence its reading established, or a nonpresence keeping none at
                //◆  all. A nonpresence is not read as an exit and no death instant is inferred from it.
                TruthfulLoss(answer, killedHost, HostRole);
                HostRowsNameActivation(answer, activationHost);
                //◆ A worker identity row stands, so the host observation above has a durable producer in this
                //◆  record rather than an anonymous author. This claims existence only, and deliberately not
                //◆  distinctness: the process this case ended is the HOST, which no worker-role row can name,
                //◆  so excluding it would be a condition that could never fail. The exact distinct-predecessor
                //◆  condition belongs to the worker-loss case and is kept there.
                int producers = 0;
                foreach (JsonElement row in ParticipantRows(answer))
                    if (row.GetProperty("observation").GetString() == IdentityObserved
                        && row.GetProperty("participant").GetProperty("role").GetString() == WorkerRole)
                        producers++;
                Assert.True(producers >= 1, "this execution's record names no worker identity at all, so the"
                    + " host observation it holds has no recorded producer of its own");
                //◆ Nothing was replayed: the original authored rows keep their own admission identities and
                //◆  standing results, so no row was admitted or resolved a second time.
                Assert.Equal(admittedRows, AdmittedRows(answer));
            }

            string reportPath = runnerCase.NewFile("host-loss-final-wait.txt");
            CommandRun wait = runnerCase.Command(read, "--mega-final-wait", "--report-file", reportPath,
                "--execution", execution, activation, "--timeout-seconds", "10", "--poll-ms", "250");
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
            Assert.Equal(0, wait.Launch.ExitCode);

            //◆ The outcome follows accepted commands and the verified loss of the exact live owner.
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
                //◆ NO original trigger at all for the whole execution: both authored rows passed, no deadline
                //◆  passed, no job was ever accepted and nothing recorded a gap, so nothing of this execution
                //◆  owes footage. The host observation asserted above is an operational note and must stay
                //◆  outside this tally.
                //◇ This is the oracle for the one named wrong implementation. The reached consumer counts a
                //◇ boundary observation at the runtime-host boundary carrying an observed exit or a
                //◇ nonpresence as an original loss, so re-kinding that row from Participant to
                //◇ BoundaryObservation would make this count one and fail here, instead of silently adding a
                //◇ footage obligation to an execution that promised none.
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
                //◆ End the exact private host of this runner, by image, parent and a creation time re-read
                //◆  through the very handle that terminates it. No End, release, Dispose or bye is sent, so
                //◆  nothing ever asked this execution to stop and no ending fact can be recorded.
                StockRunnerCase.Step("kill-host", runnerCase.RuntimeImage));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            //◆ Five Slim steps answer; kill-host is a driver action and answers nothing.
            Assert.Equal(5, run.Answers.Length);
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution)
                || execution.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
            Assert.StartsWith("Passed: ", run.Answers[3]);
            Assert.StartsWith(SlimException, run.Answers[4]);
            Assert.Contains("Failed", run.Answers[4]);
            //◆ The kill is positive and exact: one owned member ended by its revalidated pid and birth, with
            //◆  this stimulus's own observed exit code. A refusal would carry no identity at all.
            Assert.NotNull(run.Killed);
            Assert.Null(run.Killed.Refusal);
            Assert.True(run.Killed.Pid > 0 && run.Killed.CreatedTicks > 0, run.Describe());
            Assert.Equal(KilledExitCode, run.Killed.ExitCode);
            Assert.True(run.Drained, run.Describe());
            var killedHost = new ParticipantPin(run.Killed.Pid, run.Killed.CreatedTicks);

            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            ParticipantPin activationHost;
            string activation = Activation(runnerCase, read, execution, out activationHost);
            //◆ The process this case ended IS the host this execution's own public activation names, so the
            //◆  loss asserted below is this execution's own host and not another process of the same image.
            Assert.Equal(activationHost.Pid, killedHost.Pid);
            Assert.Equal(activationHost.CreatedTicks, killedHost.CreatedTicks);

            //◆ The record as it stands with the host dead and no later owner: its authored rows, and no
            //◆  answer about the host at all. This is the baseline the AFTER read is a transition from.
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

            //◆ The ordinary shipping route to a later owner, with no manual recovery request: one healthy
            //◆  next execution on this same data root, whose own normal release kicks a worker whose bounded
            //◆  dispatch pass sweeps this root by folder and so reaches the orphaned record above.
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

            //◆ The healthy next execution actually completed in its own right: every authored row passed, it
            //◆  released succeeded, and its child drained, so the earlier host loss blocked no later work.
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
                //◆ A later owner answered truthfully about this execution's own activated host: an observed
                //◆  exit keeping the occurrence its reading established, or a nonpresence keeping none at
                //◆  all. A nonpresence is not read as an exit and no death instant is inferred from it.
                TruthfulLoss(answer, killedHost, HostRole);
                HostRowsNameActivation(answer, activationHost);
                //◆ A worker identity row stands, so the host observation above has a durable producer in this
                //◆  record rather than an anonymous author. This claims existence only, and deliberately not
                //◆  distinctness: the process this case ended is the HOST, which no worker-role row can name,
                //◆  so excluding it would be a condition that could never fail. The exact distinct-predecessor
                //◆  condition belongs to the worker-loss case and is kept there.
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

            //◆ The outcome follows accepted commands and the verified loss of the exact live owner.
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
                //◆ The authored failure is the sole trigger. Host loss adds no footage obligation.
                Assert.Equal("1", body.GetProperty("counts").GetProperty("triggers").GetString());
            }
        }

        //◆ This execution's own authored rows exactly as this page presents them: each row number with its
        //◆  one admission identity and its standing result, in row order. Two reads must agree across a
        //◆  recovery, so a re-admitted row or a rewritten identity fails whatever result it carries.
        //◆ Unlike AuthoredResults, this projects whatever rows the page holds rather than one scenario's own
        //◆  three, because this case authors two rows and claims no issuance shape of its own.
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
                //◆ The record's own append order is the version order, so the last recorded version of an
                //◆  admission carries that row's standing result.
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

        //◆ This case's own deployed settings plus a required FailureVideo for the class a failing
        //◆  VerifyProperty actually produces: AuthoredCommandRules classifies it ContinuationPermitted, whose
        //◆  own trigger class is ContinuedFailure, so a BlockingFailure obligation would match nothing and
        //◆  request no footage at all. The obligation line precedes end; every other term, the zero worker
        //◆  idle bound included, stays this profile's own.
        private static string RequiredFailureVideo(StockRunnerCase runnerCase)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            string path = runnerCase.SettingsFile;
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        //◆ One rows read of exactly this execution's own binding, bounded by this case's own page allowance.
        //◆  No availability filter is applied: a rows read establishes availability Unknown for every
        //◆  artifact, so a Retained filter would select nothing at all.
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

        //◆ One whole page: Found alone does not establish completeness, so a null continuation is required
        //◆  before anything below counts rows.
        private static void CompletePage(JsonElement answer)
        {
            Assert.Equal("Found", answer.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
        }

        //◆ The exact Commands and Evidence prefixes an answer bound, as the record's own source rows. The
        //◆  operational tail is deliberately left out: it lies past the finalized boundary and grows with the
        //◆  publication reports this execution exists to produce, while every row, trigger, gap and count
        //◆  compared across two reads here is folded from these two prefixes alone.
        private static string BoundPrefixes(JsonElement source)
        {
            return source.GetProperty("commands").GetRawText() + "\n"
                + source.GetProperty("evidence").GetRawText();
        }

        //◆ The trigger rows of this execution, named one at a time instead of counted: EXACTLY ONE scenario
        //◆  trigger, of the ContinuedFailure class a ContinuationPermitted row's failure produces, linked by
        //◆  its own command reference to this execution and to the one admission identity the authored row
        //◆  that fails on purpose carries. That is this execution's only promised video, and the participant
        //◆  rows asserted elsewhere add no original loss and request no further footage.
        //◆ Every OTHER trigger must be an EvidenceDegradation standing for one qualifying gap: a gap this
        //◆  same page carries, recorded on the ResourceSeries of this execution, of kind Missing. Returns how
        //◆  many of those there were, so the caller reconciles the unbounded tally to witnessed rows.
        //◆ Nothing is counted blindly. A gap no trigger names is not counted at all; a trigger naming a gap
        //◆  this page does not carry, naming more than one, or carrying any other class fails here, as does a
        //◆  second scenario trigger or none.
        //◇ The resource sampler names its gap "resource-gap-<execution>" (ResourceSampling's own naming), so
        //◇ the degradation's link to THIS execution is read from the record rather than assumed from the
        //◇ binding this read was scoped by.
        private static int QualifyingDegradations(JsonElement answer, string execution)
        {
            //◆ Row 2 is the row this case authors wrong on purpose, so its admission is the one the scenario
            //◆  trigger must name; AuthoredResults reads the same row's Failed result from this same page.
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

        //◆ The one admission identity this page carries for an authored row. AuthoredResults already refuses a
        //◆  row admitted twice; this names that single identity so a trigger's own command reference is
        //◆  matched against the admission rather than against a row number.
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

        //◆ The one indexed raw input that is this held file, and the window carrying it must be one this job
        //◆  owns. The recorded relative path is "frames/<name>" (TemporaryFrames), so the file name is the
        //◆  exact join; a held frame no window references would appear here not at all.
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
            //◆ One recorded window per frame; an unbound window link is a real absence, never a pass.
            Assert.NotEqual(JsonValueKind.Null, windows.ValueKind);
            Assert.Equal(1, windows.GetArrayLength());
            Assert.Contains(windows[0].GetString(), owned);
        }

        //◆ Every Participant lifecycle row of this page, in page order. A participant row is a lifecycle fact,
        //◆  so it occupies the timeline entry's own lifecycle slot and leaves its command slot null; that is
        //◆  why the authored-command projection above cannot see these rows at all.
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

        //◆ That exact pid and creation instant, compared on the one UTC basis both sides resolve from the OS
        //◆  creation FILETIME. No monotonic tick of any clock domain is read here.
        private static bool Names(JsonElement participant, ParticipantPin pin)
        {
            if (participant.ValueKind == JsonValueKind.Null) return false;
            return participant.GetProperty("pid").GetInt32() == pin.Pid
                && participant.GetProperty("startTime").GetDateTimeOffset().UtcTicks == pin.CreatedTicks;
        }

        //◆ Every row that is an answer ABOUT that exact process rather than its own identity record, so an
        //◆  identity is never read as an observation of itself.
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

        //◆ Inert by its own recorded shape, whatever it found: no command, no effect, no delivery and no
        //◆  closure, so a participant row elects nothing and attributes no cause to the process it names.
        //◆ The row's own participantId and its nested participant role must agree, and the boundary must be
        //◆  the one that owns that role, so a row cannot name one kind of process in the shape of another.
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

        //◆ The ONE row that is this exact process's own durable identity record: the identity observation of
        //◆  that pid and birth in its boundary's own role. A different count is this record's own failure to
        //◆  hold one producer identity, not a process identity this case may choose between.
        //◆ An identity finding is not an exit, so it carries no source at all.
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

        //◆ The ONE truthful answer this record holds about that exact process after its loss: either an
        //◆  observed exit carrying the occurrence the reading actually established, or a nonpresence carrying
        //◆  no occurrence at all. Those are the only two findings a reader may record, and this accepts
        //◆  exactly them: an Alive or unreadable participant records nothing and would fail the count.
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
                //◆ A nonpresence is knowledge, not an event: it asserts no prior existence, exit, exit code,
                //◆  occurrence or cause, so it carries no source and this case infers no death instant from
                //◆  it. Nothing below guesses when or why the process went.
                Assert.Equal(JsonValueKind.Null, source.ValueKind);
                return;
            }
            Assert.True(observation == ExitObserved, "a later owner recorded " + observation + " about "
                + pin.Describe() + ", which is neither an observed exit nor a nonpresence");
            //◆ An established exit keeps its genuine occurrence. The host reader states one as an Observed
            //◆  UTC interval [exit, exit + resolution] and derives NO source tick from UTC, so sourceKnown is
            //◆  deliberately NOT required here: requiring it would discard a real recorded exit time.
            Assert.NotEqual(JsonValueKind.Null, source.ValueKind);
            Assert.Equal("Observed", source.GetProperty("utcDisposition").GetString());
            Assert.Equal("Interval", source.GetProperty("shape").GetString());
            DateTimeOffset opened = source.GetProperty("utcBefore").GetDateTimeOffset();
            DateTimeOffset closed = source.GetProperty("utcAfter").GetDateTimeOffset();
            Assert.True(closed > opened, "the recorded exit occurrence spans no interval, so its own"
                + " resolution is not positive: " + source.GetRawText());
            //◆ One UTC clock on both sides of this comparison, never a tick of another domain: the recorded
            //◆  exit cannot precede the birth this case pinned through the handle that ended the process.
            Assert.True(opened.UtcTicks >= pin.CreatedTicks, "the recorded exit occurrence precedes the"
                + " process's own birth, so it is no occurrence of " + pin.Describe() + ": "
                + source.GetRawText());
        }

        //◆ At least one own-identity row of a DIFFERENT process of the worker role, and none of them is the
        //◆  killed one: the work was resumed by a later owner that recorded itself, never by a revived
        //◆  original. The killed identity is excluded by its exact pid and birth, not by its position.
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

        //◆ Every participant row of the runtime-host role names the exact host this execution's own
        //◆  activation recorded. This is that invariant and not an existence claim: a host still alive is
        //◆  neither an exit nor a nonpresence, so no row for it is recorded and none is required here.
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

        //◆ The index entries of one role, in page order.
        private static List<JsonElement> Roles(JsonElement answer, string role)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in answer.GetProperty("index").EnumerateArray())
                if (entry.GetProperty("role").GetString() == role) found.Add(entry);
            return found;
        }

        //◆ The original authored rows exactly as this page presents them: the session established, the
        //◆  verification failed and the session ended, with no fourth authored row, and each row admitted
        //◆  exactly once. Several recorded versions of one admission are ordinary and are not counted as
        //◆  replays; a second admission identity for an authored row is one, whatever result it carries, so a
        //◆  duplicate row 2 repeating the same Failed result cannot pass here.
        //◆ Returns the whole projection - row, admission identity, standing result and issuance shape - so a
        //◆  later read compares those identities and shapes rather than result kinds alone, which a rewritten
        //◆  identity or a second issued effect would leave unchanged.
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
                //◆ The record's own append order is the version order, so the last recorded version of an
                //◆  admission carries that row's standing result and issuance shape.
                results[row] = result.GetProperty("kind").GetString();
                JsonElement issuance = command.GetProperty("issuance");
                issuances[row] = issuance.ValueKind == JsonValueKind.Null ? "no-issuance"
                    : "attempt " + issuance.GetProperty("attemptId").GetString();
            }
            Assert.Equal(3, results.Count);
            Assert.Equal("Succeeded", results[1]);
            Assert.Equal("Failed", results[2]);
            Assert.Equal("Succeeded", results[3]);
            //◆ The established session really issued an effect attempt, so the shape compared later holds an
            //◆  actual identity for that row rather than the same absence on both sides.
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

        //◆ The activation this execution actually recorded, located by its execution alone, together with the
        //◆  exact runtime host that activation itself names. The host is read from the same one locate answer,
        //◆  so no second command is run and both facts come from one public read of one binding.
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
                //◆ A live activation always names the host process that opened it, so an absent or
                //◆  unestablished host identity here is a real failure rather than a tolerated absence.
                JsonElement recorded = items[0].GetProperty("activation").GetProperty("host");
                Assert.NotEqual(JsonValueKind.Null, recorded.ValueKind);
                int pid = recorded.GetProperty("pid").GetInt32();
                Assert.True(pid > 0, locate.Describe());
                Assert.Equal(HostRole, recorded.GetProperty("role").GetString());
                host = new ParticipantPin(pid, recorded.GetProperty("startTime").GetDateTimeOffset().UtcTicks);
                return activation;
            }
        }

        //◆ The arrangement's own owned report, read whole after the child ended.
        private static string[] Phases(string path)
        {
            Assert.True(File.Exists(path), "the held-payload arrangement wrote no report: " + path);
            return File.ReadAllLines(path).Where(line => line.Length > 0).ToArray();
        }

        //◆ Exactly one line of that phase, so a repeated or missing phase is not read as the one answer.
        private static string Single(string[] phases, string prefix)
        {
            string[] matching = phases.Where(line => line.StartsWith(prefix, StringComparison.Ordinal))
                .ToArray();
            Assert.Single(matching);
            return matching[0];
        }

        //◆ The held frame, bound to this execution's own public identity: the arrangement reports the exact
        //◆  path and the execution folder it found it under, and both must be this execution's own frame
        //◆  folder under the configured data root, by the product's own layout and name pattern.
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

        //◆ The ended worker is named by an actual pid and birth, so no interruption is claimed from absence.
        //◆ Those two values are returned because the public participant rows below are compared against this
        //◆  exact process and against no other of its role.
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

        //◆ One exact OS process identity this case pinned itself: its pid and its creation instant as UTC
        //◆  ticks, which is the same basis a recorded ParticipantIdentity carries in StartTime.UtcTicks
        //◆  (both sides resolve the one OS creation FILETIME), so every comparison below is exact rather
        //◆  than a tolerance, and no tick of a monotonic domain is ever involved.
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

        //◆ The payload's own SHA-256 as lowercase hex, which is the exact form every producer of a content
        //◆  binding writes, computed here from the read bytes alone so the recorded digest is compared with
        //◆  the file and never with itself.
        private static string Digest(byte[] bytes)
        {
            using (SHA256 hash = SHA256.Create())
                return string.Concat(hash.ComputeHash(bytes)
                    .Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }

        //◆ An artifact's relative path is execution-relative by its producing contract (WorkFiles publishes
        //◆  under the owned data root and this execution's own lower-case folder), so it resolves under one
        //◆  root and that execution's own folder and nowhere else.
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
