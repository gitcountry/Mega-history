//◆ Scope: Check shipping recovery launch, replacement of accepted video work, and exact payload reads.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class RecoverAcceptedEvidenceProductTest
    {
        private static readonly string[] RetiredInputs =
        {
            "MEGA_RUNTIME_EXECUTABLE", "MEGA_EVIDENCE_SETTINGS",
            "MEGA_BROWSER_VIEWPORT_WIDTH", "MEGA_BROWSER_VIEWPORT_HEIGHT", "MEGA_CHANNEL_MAX_FRAME_BYTES",
            "MEGA_EXCHANGE_TIMEOUT_MS", "MEGA_WORKER_LAUNCH_TIMEOUT_MS", "MEGA_RECONCILIATION_TIMEOUT_MS",
            "MEGA_RETIRE_ATTEMPT_TIMEOUT_MS", "MEGA_OPERATOR_READ_TIMEOUT_MS", "MEGA_REPORT_WRITE_TIMEOUT_MS",
            "MEGA_RECORD_MAX_ROW_BYTES", "MEGA_DISPATCH_WINDOW_ITEMS", "MEGA_REVIEW_MAX_CONCURRENT_READS",
            "MEGA_REVIEW_MAX_FOLD_ENTRIES", "MEGA_REVIEW_PAGE_ITEMS", "MEGA_REVIEW_PAGE_BYTES",
            "MEGA_REVIEW_SOURCE_PAGE_FACTS", "MEGA_REVIEW_SOURCE_PAGE_BYTES", "MEGA_REVIEW_OUTPUT_BUFFER_BYTES",
            "MEGA_REVIEW_MAX_OUTPUT_BYTES", "MEGA_WORKER_WAITER_TIMEOUT_MS",
        };

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Write the internal 30-second pass budget independently of source.
        //◇   Because:    The worker-life floor must exceed it to distinguish the two bounds.
        private const int PassBudgetMs = 30000;
        //◇ CiteReliedOnFact:
        //◇   Source:     The documented shipping worker command.
        //◇   Fact:       An omitted IDLE_MS uses the 60-second operational default.
        private const int IdleDefaultMs = 60000;
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Watch beyond the documented idle default.
        //◇   Because:    The watch must observe natural drain and exit before containment.
        private const int DrainWatchMs = 180000;
        private const int RecoveryWatchMs = 180000;
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Require at least 45 seconds of observed worker life.
        //◇   Because:    The floor lies above the 30-second pass budget and below the 60-second idle default.
        private const int LingeredMs = 45000;

        private const string CoursePage = "RecoverAcceptedEvidence";
        private const string CourseGroup = "Recover";
        private const string SlimException = "__EXCEPTION__:";
        private const string Run = "ra-runner-1";
        private const string Test = "ra-script-1";
        private const string Attempt = "ra-attempt-a";
        //◆ BoundInference:
        //◆   From:       SlimSteps' known termination code on the revalidated process identity.
        //◆   Warrants:   The stimulus ended that owned member.
        private const int KilledExitCode = 9;
        private const string WorkerRole = "shared-video-worker";
        private const string IdentityObserved = "ProcessIdentityObserved";
        private const string ExitObserved = "ProcessExitObserved";
        private const string NotPresent = "ProcessNotPresent";

        //◆ Scope:
        //◆   Covers:     A real recovery launch with one worker, its exact five-argument vector and natural life beyond
        //◆               the internal pass budget, despite invalid former image, policy and limit inputs.
        //◆   Excludes:   A variable pass input, a measured pass duration, or recovery of work. The requested execution
        //◆               is absent from the empty root.
        [Fact]
        public void RecoverAcceptedEvidence_IgnoresFormerInputs_AndKeepsItsOwnWorkerVectorAndNaturalIdleLifetime()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string drained = "mega-" + Guid.NewGuid().ToString("N");
                const string Activation = "a1";

                Dictionary<string, string> admitted = command.CompleteEnvironment();
                foreach (string retired in RetiredInputs)
                    Assert.False(admitted.ContainsKey(retired), retired + " is still part of a complete environment");
                admitted["MEGA_RUNTIME_EXECUTABLE"] = Path.Combine(command.Root, "no-such-build", "Mega.Other.exe");
                admitted["MEGA_EVIDENCE_SETTINGS"] = Path.Combine(command.Root, "no-such-policy.settings");
                foreach (string zeroed in new[] { "MEGA_RECONCILIATION_TIMEOUT_MS", "MEGA_RETIRE_ATTEMPT_TIMEOUT_MS",
                    "MEGA_RECORD_MAX_ROW_BYTES", "MEGA_DISPATCH_WINDOW_ITEMS", "MEGA_CHANNEL_MAX_FRAME_BYTES" })
                    admitted[zeroed] = "0";
                foreach (string past in new[] { "MEGA_REVIEW_PAGE_ITEMS", "MEGA_REVIEW_MAX_OUTPUT_BYTES",
                    "MEGA_OPERATOR_READ_TIMEOUT_MS", "MEGA_REPORT_WRITE_TIMEOUT_MS" })
                    admitted[past] = "2147483648";
                WatchedRecovery kicked = RecoveryWatchLaunch.Run(command.Root, admitted, DrainWatchMs,
                    "--mega-recover", drained, Activation);
                Console.Error.WriteLine("kicked recovery: " + kicked.Describe());

                //◆ Precondition: Observe each associated process through its own identity and natural exit before
                //◆               drawing a cohort conclusion.
                Assert.True(kicked.Launch.LauncherConsoleAttached, kicked.Describe());
                Assert.True(kicked.Launch.NormalCompletion, kicked.Describe());
                Assert.Equal(RecoveryWatch.Settled, kicked.Launch.ExitCode);
                Assert.True(kicked.RecoveryExitCode == 0, kicked.Describe());
                Assert.True(CompleteProcessObservation(kicked), kicked.Describe());

                WatchedMember worker = SharedWorkerMember(kicked);
                //◆ BoundInference:
                //◆   From:       The root on its launcher's console and a complete count whose one watched member is
                //◆               the worker.
                //◆   Warrants:   The Job held the root, the recovery and this worker only, and no console host.
                Assert.True(kicked.RootConsoleAttached, kicked.Describe());
                Assert.True(kicked.Members.Length == 1 && kicked.Members[0].Pid == worker.Pid, kicked.Describe());
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Compare the entire actual worker argument vector position by position.
                //◇   Because:    An extra idle argument or mismatched root or execution identity would otherwise pass.
                string[] vector = worker.Arguments();
                Assert.Equal(5, vector.Length);
                Assert.True(string.Equals(vector[0], Path.GetFullPath(ShippingRuntimeCommand.ExecutablePath),
                    StringComparison.OrdinalIgnoreCase), "MEGA_RUNTIME_EXECUTABLE must not replace the owned image: "
                        + worker.Describe());
                Assert.Equal(new[] { WorkerLaunchTerms.SharedWorkerMode, command.DataRoot, drained, Activation },
                    new[] { vector[1], vector[2], vector[3], vector[4] });
                //◆ BoundInference:
                //◆   From:       The observed parent-child relationship.
                //◆   Warrants:   The vector belongs to the worker this kick launched.
                Assert.Equal(kicked.RecoveryPid, worker.Parent);
                Assert.True(worker.StartedImage, worker.Describe());
                //◆ BoundInference:
                //◆   From:       The watched worker's Drained response and natural exit.
                //◆   Warrants:   This launched worker drained. The pass-bound mechanism has its own owner case.
                Assert.True(worker.ExitCode == 0, worker.Describe());
                double lingered = (worker.Exited.Value - worker.Created.Value).TotalMilliseconds;
                Assert.True(lingered >= LingeredMs, "the kicked worker lived " + Milliseconds(lingered)
                    + " ms, so its life was not the documented " + IdleDefaultMs + " ms idle default but something"
                    + " nearer the program's own " + PassBudgetMs + " ms reconciliation pass budget: "
                    + worker.Describe());
            });
        }

        //◆ Scope:
        //◆   Covers:     Shipping launch shape and observed worker life.
        //◆   Excludes:   The dispatcher's controlled-clock case owns a genuinely lapsed pass and fresh-cut progress.
        //◆ Scope:        Fresh shipping recovery of the one accepted job after exact worker loss, without duplicate
        //◆               durable results or authored replay.
        //◆ Precondition: Verify the killed member's image, worker mode, subject root, PID and birth through its
        //◆               termination handle, and bind the held file to this job's recorded input.
        //◆ BoundInference:
        //◆   From:       The real oplock break and the pre-recovery rows with no output and no progress beyond a
        //◆               first pass's CPU hold.
        //◆   Warrants:   A native open was held on a promised source while no encoded outcome stood.
        //◆   LeavesOpen: Identity of the opener or the worker's native encode phase.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Calibrate complete process accounting with the live browser observation.
        //◇   Because:    A browser-absence claim requires every associated process to be established.
        //◇               Tool___RecoveryProcessAccounting rejects a missing member.
        //◆ Scope:
        //◆   Covers:     Exact payload at the origin and in the finalized copy, followed by a same-length damaged
        //◆               origin read.
        //◆   Excludes:   A damaged neighboring execution or a claim that the copy acknowledges origin release.

        [Fact]
        public void RecoverAcceptedEvidence_CompletesInAReplacementRuntimeAndRefusesACorruptSelectedSource_WhenTheNamedWorkerDiesBeforeAnyEncodedOutputStands()
        {
            var runnerCase = StockRunnerCase.OwnStage();
            string caseRoot = Path.GetDirectoryName(runnerCase.NewFile("recovery-watch-root"));
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            Assert.True(File.Exists(RequiredFailureVideo(runnerCase)), "the owned stage policy was not written");
            string held = runnerCase.NewFile("recover-held-payload-report.txt");

            SlimRun run = runnerCase.Run(live,
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", Attempt, "ra-invocation-1", Run, Test),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Observe the live cohort while the browser session actually holds.
                //◇   Because:    The recovery probe needs a positive sighting of the browser through the same
                //◇               mechanism.
                StockRunnerCase.Step("observe"),
                //◆ Precondition: Establish the browser session and arm the hold immediately before the authored
                //◆               failure.
                StockRunnerCase.Step("hold-payload", held, Run, Test, Attempt),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup, "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("interrupt-held-worker", held),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(8, run.Answers.Length);
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution)
                || execution.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
            Assert.StartsWith("Passed: ", run.Answers[3]);
            Assert.StartsWith(SlimException, run.Answers[4]);
            Assert.Contains("Failed", run.Answers[4]);
            Assert.StartsWith("Passed: ", run.Answers[5]);
            Assert.StartsWith("Released: Failed", run.Answers[6]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            //◆ BoundInference:
            //◆   From:       A listed live Job member matches the pinned browser.
            //◆   Warrants:   The observation mechanism can see the relevant browser image.
            Assert.NotEmpty(run.Observations);
            Assert.Contains(run.Observations[0].Members,
                member => string.Equals(member.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase));

            //◆ BoundInference:
            //◆   From:       The held-open report and the ended worker identity.
            //◆   Warrants:   A real open reached this execution's frame and one owned worker was terminated.
            string[] phases = Phases(held);
            string heldFrame = HeldFrame(SinglePhase(phases, "held "), runnerCase.DataRoot, execution);
            Assert.Contains("break observed", phases);
            string interrupted = SinglePhase(phases, "interrupted ");
            Assert.False(interrupted.StartsWith("interrupted none", StringComparison.Ordinal), interrupted);
            ProcessPin killed = Ended(interrupted);
            Assert.Equal("interrupted-exit " + KilledExitCode.ToString(CultureInfo.InvariantCulture),
                SinglePhase(phases, "interrupted-exit "));

            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            string activation = Activation(runnerCase, read, execution);

            string jobId;
            string authoredRows;
            string killedIdentity;
            string killedParticipant;
            string killedObserved;
            using (JsonDocument document = Rows(runnerCase, read, execution, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);
                JsonElement jobs = answer.GetProperty("jobs");
                Assert.Equal(1, jobs.GetArrayLength());
                JsonElement entry = jobs[0];
                //◆ BoundInference:
                //◆   From:       No indexed output at death, and no progress row or only the outputless Pending row a
                //◆               first pass deferred for processor capacity records.
                //◆   Warrants:   No encoded result was established before replacement. A CPU hold can already stand.
                JsonElement beforeRecovery = entry.GetProperty("progress");
                if (beforeRecovery.ValueKind != JsonValueKind.Null)
                {
                    Assert.Equal("Pending", beforeRecovery.GetProperty("standing").GetString());
                    Assert.Equal("Held for processor capacity", beforeRecovery.GetProperty("reason").GetString());
                    Assert.Equal(JsonValueKind.Null, beforeRecovery.GetProperty("output").ValueKind);
                }
                jobId = entry.GetProperty("job").GetProperty("jobId").GetString();
                Assert.False(string.IsNullOrEmpty(jobId));
                Assert.Equal(0, Roles(answer, "VideoOutput").Count);
                authoredRows = AuthoredRows(answer);
                //◆ Precondition: Bind the held frame to the accepted job through its recorded window.
                HeldInput(answer, entry.GetProperty("job"), heldFrame);
                //◆ BoundInference:
                //◆   From:       The killed worker's exact own identity row.
                //◆   Warrants:   Its recovery pass reached this execution.
                //◆   LeavesOpen: An observed native encoding phase.
                JsonElement identity = OwnIdentity(answer, killed, WorkerRole);
                killedIdentity = identity.GetProperty("identity").GetString();
                killedParticipant = identity.GetProperty("participant").GetRawText();
                killedObserved = identity.GetProperty("observed").GetRawText();
                //◆ Precondition: Witness absence of an existing loss observation before expecting the later read to
                //◆               show a transition.
                Assert.Empty(About(answer, killed));
            }
            Assert.True(File.Exists(heldFrame), "the held promised frame did not outlive the killed worker: "
                + heldFrame);

            //◆ Scope:
            //◆   Covers:     One fresh shipping --mega-recover over the original binding and a watched Job, with the
            //◆               browser image still configured.
            //◆   Excludes:   A seeded job, manual encode request or second live execution.
            Dictionary<string, string> recovering = runnerCase.CompleteEnvironment();
            WatchedRecovery recovered = RecoveryWatchLaunch.Run(caseRoot, recovering, RecoveryWatchMs,
                "--mega-recover", execution, activation);
            Console.Error.WriteLine("replacement recovery: " + recovered.Describe());

            //◆ Precondition: Use the calibrated console-attached command route for cohort completeness.
            Assert.True(recovered.Launch.LauncherConsoleAttached, recovered.Describe());
            Assert.True(recovered.Launch.NormalCompletion, recovered.Describe());
            Assert.Equal(RecoveryWatch.Settled, recovered.Launch.ExitCode);
            Assert.True(recovered.RecoveryExitCode == 0, recovered.Describe());
            //◆ Precondition: Establish every associated process's identity and exit before asserting a browser absence.
            Assert.True(CompleteProcessObservation(recovered), recovered.Describe());
            WatchedMember replacement = SharedWorkerMember(recovered);
            string[] vector = replacement.Arguments();
            Assert.Equal(5, vector.Length);
            Assert.Equal(new[] { WorkerLaunchTerms.SharedWorkerMode, runnerCase.DataRoot, execution, activation },
                new[] { vector[1], vector[2], vector[3], vector[4] });
            Assert.Equal(recovered.RecoveryPid, replacement.Parent);
            //◆ BoundInference:
            //◆   From:       Worker exit 0 after this reached execution.
            //◆   Warrants:   Its course drained or coalesced and its retirement joined every constructed owner. A
            //◆               confirmed shutdown failure would exit 3.
            //◆   LeavesOpen: Completion, which the durable result and output must establish.
            Assert.True(replacement.ExitCode == 0, replacement.Describe());
            ProcessPin successor = new ProcessPin(replacement.Pid, replacement.Created.Value.Ticks);
            Assert.False(successor.Pid == killed.Pid && successor.CreatedTicks == killed.CreatedTicks,
                "the recovery ran in the very process this case ended: " + replacement.Describe());
            //◆ BoundInference:
            //◆   From:       The root on its launcher's console and complete recovery-cohort accounting with the
            //◆               replacement as its one watched member.
            //◆   Warrants:   No pinned browser, second runtime member or console host. Incomplete sightings cannot
            //◆               establish absence.
            Assert.True(recovered.RootConsoleAttached, recovered.Describe());
            Assert.True(recovered.Members.Length == 1 && recovered.Members[0].Pid == replacement.Pid,
                recovered.Describe());
            Assert.False(NamesBrowser(replacement), replacement.Describe());

            string relativePath;
            string recordedLength;
            string recordedSha256;
            string artifactId;
            string representation;
            string qualificationRule;
            using (JsonDocument document = Rows(runnerCase, read, execution, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);
                JsonElement jobs = answer.GetProperty("jobs");
                //◆ Scope:        The same accepted job reaches its one durable completion and named output.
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

                List<JsonElement> outputs = Roles(answer, "VideoOutput");
                Assert.Equal(1, outputs.Count);
                JsonElement artifact = outputs[0].GetProperty("artifact");
                Assert.NotEqual(JsonValueKind.Null, artifact.ValueKind);
                Assert.Equal(jobId, artifact.GetProperty("jobId").GetString());
                Assert.Equal(VideoRules.Mp4V2RuleId,
                    artifact.GetProperty("qualificationRule").GetString());
                Assert.Equal(output.GetProperty("artifactId").GetString(),
                    artifact.GetProperty("artifactId").GetString());
                Assert.Equal(0, Roles(answer, "AdmittedStill").Count);
                artifactId = artifact.GetProperty("artifactId").GetString();
                representation = artifact.GetProperty("representation").GetString();
                qualificationRule = artifact.GetProperty("qualificationRule").GetString();
                relativePath = artifact.GetProperty("relativePath").GetString();
                recordedLength = artifact.GetProperty("content").GetProperty("length").GetString();
                recordedSha256 = artifact.GetProperty("content").GetProperty("sha256").GetString();

                //◆ BoundInference:
                //◆   From:       The original admission identities and effect issuance survive recovery.
                //◆   Warrants:   The durable authored rows show no replay.
                Assert.Equal(authoredRows, AuthoredRows(answer));
                //◆ BoundInference:
                //◆   From:       The predecessor's identity row before and after recovery.
                //◆   Warrants:   Its durable key and subject survived.
                JsonElement preserved = OwnIdentity(answer, killed, WorkerRole);
                Assert.Equal(killedIdentity, preserved.GetProperty("identity").GetString());
                Assert.Equal(killedParticipant, preserved.GetProperty("participant").GetRawText());
                Assert.Equal(killedObserved, preserved.GetProperty("observed").GetRawText());
                //◆ Precondition: Match the later owner's recorded identity to the watched replacement PID and birth.
                OwnIdentity(answer, successor, WorkerRole);
                TruthfulLoss(answer, killed, WorkerRole);
            }

            //◆ Precondition: Read the actual execution-relative output and independently match its full length and
            //◆               digest.
            string produced = Produced(runnerCase.DataRoot, execution, relativePath);
            byte[] bytes = File.ReadAllBytes(produced);
            Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture), recordedLength);
            string digest = Digest(bytes);
            Assert.True(string.Equals(digest, recordedSha256, StringComparison.OrdinalIgnoreCase),
                "the recorded digest " + recordedSha256 + " is not the SHA-256 " + digest + " of " + produced);
            //◆ BoundInference:
            //◆   From:       The observed bytes at offset four.
            //◆   Warrants:   The output carries the MP4 file-type marker.
            //◆   LeavesOpen: Decodability.
            Assert.True(bytes.Length > 12, "the encoded output is too small to carry a container: " + produced);
            Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));

            //◆ BoundInference:
            //◆   From:       Verified output and the promised sources absent afterwards.
            //◆   Warrants:   The required payload survives the reclamation result.
            string frames = Path.Combine(runnerCase.DataRoot, execution.ToLowerInvariant(), "frames");
            Assert.False(File.Exists(heldFrame), "the held promised frame was not reclaimed: " + heldFrame);
            Assert.Empty(Directory.Exists(frames) ? Directory.GetFiles(frames, "frame-*.jpg") : new string[0]);

            //◆ Scope:        The origin's public readiness and unchanged original automation outcome.
            using (JsonDocument document = Overview(runnerCase, read, execution, activation, 0))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                JsonElement readiness = answer.GetProperty("readiness");
                Assert.Equal("Published", readiness.GetProperty("kind").GetString());
                Assert.Equal(0, readiness.GetProperty("pending").GetArrayLength());
                Assert.Equal(0, readiness.GetProperty("pendingJobs").GetArrayLength());
                Assert.Equal("None", readiness.GetProperty("unavailable").GetString());
                JsonElement body = answer.GetProperty("overview");
                JsonElement terminal = body.GetProperty("terminal");
                Assert.Equal("Failed", terminal.GetProperty("outcome").GetString());
                Assert.Equal("Lifecycle", terminal.GetProperty("basis").GetProperty("kind").GetString());
                Assert.Equal("1", body.GetProperty("counts").GetProperty("jobs").GetString());
                JsonElement local = body.GetProperty("localPublication");
                Assert.NotEqual(JsonValueKind.Null, local.ValueKind);
                Assert.Equal("Verified", local.GetProperty("standing").GetString());
            }

            //◆ Precondition: Verify the origin serves the exact recorded artifact and digest into one create-new
            //◆               destination.
            string servedPath = runnerCase.NewFile("recovered-output-origin.mp4");
            using (JsonDocument document = EvidenceRead(runnerCase, read, execution, activation, artifactId,
                representation, qualificationRule, recordedLength, recordedSha256, servedPath, 0))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Read", answer.GetProperty("status").GetString());
                Assert.True(answer.GetProperty("wholeDigestMatched").GetBoolean());
                Assert.Equal("Written", answer.GetProperty("output").GetProperty("writeStatus").GetString());
            }
            Assert.Equal(bytes, File.ReadAllBytes(servedPath));

            //◆ BoundInference:
            //◆   From:       The finalized copy lacks the origin's later publication acknowledgement.
            //◆   Warrants:   It answers AcceptanceUnknown despite complete readable history and payload.
            //◆   LeavesOpen: Origin Published standing.
            Dictionary<string, string> offline = runnerCase.CompleteEnvironment();
            offline["MEGA_DATA_ROOT"] = runnerCase.PublicationRoot;
            offline.Remove("MEGA_PUBLICATION_ROOT");
            using (JsonDocument document = Overview(runnerCase, offline, execution, activation, 0))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                JsonElement readiness = answer.GetProperty("readiness");
                Assert.Equal("Unavailable", readiness.GetProperty("kind").GetString());
                Assert.Equal("AcceptanceUnknown", readiness.GetProperty("unavailable").GetString());
            }
            //◆ BoundInference:
            //◆   From:       The copy serves the same bound bytes.
            //◆   Warrants:   Its acceptance uncertainty is separate from representation qualification.
            string offlinePath = runnerCase.NewFile("recovered-output-offline.mp4");
            using (JsonDocument document = EvidenceRead(runnerCase, offline, execution, activation, artifactId,
                representation, qualificationRule, recordedLength, recordedSha256, offlinePath, 0))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Read", answer.GetProperty("status").GetString());
                Assert.True(answer.GetProperty("wholeDigestMatched").GetBoolean());
            }
            Assert.Equal(bytes, File.ReadAllBytes(offlinePath));

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Change only the origin payload bytes and keep the accepted length.
            //◇   Because:    A refusal then discriminates digest mismatch from short content.
            byte[] damaged = (byte[])bytes.Clone();
            damaged[damaged.Length / 2] = (byte)(damaged[damaged.Length / 2] ^ 0xFF);
            File.WriteAllBytes(produced, damaged);
            string damagedDigest = Digest(damaged);
            Assert.Equal(recordedLength, new FileInfo(produced).Length.ToString(CultureInfo.InvariantCulture));
            Assert.False(string.Equals(damagedDigest, recordedSha256, StringComparison.OrdinalIgnoreCase),
                "the damage left the accepted digest unchanged, so nothing was actually damaged");
            string refusedPath = runnerCase.NewFile("recovered-output-damaged.mp4");
            using (JsonDocument document = EvidenceRead(runnerCase, read, execution, activation, artifactId,
                representation, qualificationRule, recordedLength, recordedSha256, refusedPath, 2))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Changed", answer.GetProperty("status").GetString());
                Assert.False(answer.GetProperty("wholeDigestMatched").GetBoolean());
                //◆ BoundInference:
                //◆   From:       The damaged read returns the actual changed digest and writes no destination.
                //◆   Warrants:   The qualifier observed the corrupted source and refused delivery.
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("byteCount").ValueKind);
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("output").GetProperty("writeStatus").ValueKind);
                JsonElement content = answer.GetProperty("content");
                Assert.Equal(recordedLength, content.GetProperty("length").GetString());
                Assert.True(string.Equals(damagedDigest, content.GetProperty("sha256").GetString(),
                    StringComparison.OrdinalIgnoreCase), content.GetRawText());
            }
            Assert.False(File.Exists(refusedPath), "a damaged source must never publish its destination");

            //◆ Scope:        Healthy follow-up with the original completed job and unchanged accepted binding.
            using (JsonDocument document = Rows(runnerCase, read, execution, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);
                Assert.Equal(1, answer.GetProperty("jobs").GetArrayLength());
                Assert.Equal("Completed", answer.GetProperty("jobs")[0].GetProperty("progress")
                    .GetProperty("standing").GetString());
                List<JsonElement> outputs = Roles(answer, "VideoOutput");
                Assert.Equal(1, outputs.Count);
                JsonElement content = outputs[0].GetProperty("artifact").GetProperty("content");
                Assert.Equal(recordedLength, content.GetProperty("length").GetString());
                Assert.Equal(recordedSha256, content.GetProperty("sha256").GetString());
            }
            runnerCase.RemovePrivateStage();
        }

        //◆ BoundInference:
        //◆   From:       CompleteProcessObservation returning true.
        //◆   Warrants:   Stable membership and known identities and exits for observed members, with the root
        //◆               and started recovery counted separately. This is the prerequisite for browser absence.
        private static bool CompleteProcessObservation(WatchedRecovery run)
        {
            return run.Launch.NormalCompletion && !run.Launch.MembershipChanged
                && run.Launch.TotalProcesses == run.Members.Length + 2
                && run.Members.All(member => member.Created.HasValue && member.Parent >= 0
                    && !string.IsNullOrEmpty(member.Image) && !string.IsNullOrEmpty(member.CommandLine)
                    && member.State == "exited" && member.ExitCode.HasValue && member.Exited.HasValue);
        }

        //◆ Precondition: Identify the worker using its own command line split by the OS parser.
        private static WatchedMember SharedWorkerMember(WatchedRecovery run)
        {
            var found = new List<WatchedMember>();
            foreach (WatchedMember member in run.Members)
            {
                string[] arguments = member.Arguments();
                if (arguments != null && arguments.Length >= 2
                    && string.Equals(arguments[1], WorkerLaunchTerms.SharedWorkerMode, StringComparison.Ordinal))
                    found.Add(member);
            }
            Assert.True(found.Count == 1, "this kick's own observed cohort holds " + found.Count
                + " shared-worker launches: " + run.Describe());
            Assert.True(found[0].Created.HasValue, found[0].Describe());
            return found[0];
        }

        //◆ Scope:        Recognize the pinned browser from its observed image or command line.
        private static bool NamesBrowser(WatchedMember member)
        {
            return (member.Image != null
                    && string.Equals(member.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase))
                || (member.CommandLine != null
                    && member.CommandLine.IndexOf(PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static string Milliseconds(double value)
        {
            return ((long)value).ToString(CultureInfo.InvariantCulture);
        }

        //◆ Scope:        One required FailureVideo for the continued failure class under this case's deployed settings.
        private static string RequiredFailureVideo(StockRunnerCase runnerCase)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            string path = runnerCase.SettingsFile;
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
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

        //◆ Scope:        Read the exact binding under the case's bounded item allowance.
        private static JsonDocument Rows(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation)
        {
            CommandRun rows = runnerCase.Command(read, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--format", "json", "--max-items", "4000", "--max-bytes", "8388608");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            return JsonDocument.Parse(rows.Output);
        }

        private static JsonDocument Overview(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, int expectedExit)
        {
            CommandRun overview = runnerCase.Command(read, "--mega-review", "overview", "--execution", execution,
                "--activation", activation, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(expectedExit, overview.Launch.ExitCode);
            return JsonDocument.Parse(overview.Output);
        }

        //◆ Precondition: Read the exact recorded artifact and binding into a create-new destination.
        private static JsonDocument EvidenceRead(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, string artifactId, string representation,
            string qualificationRule, string length, string sha256, string outFile, int expectedExit)
        {
            string maximumBytes = (long.Parse(length, NumberStyles.None, CultureInfo.InvariantCulture) + 1)
                .ToString(CultureInfo.InvariantCulture);
            CommandRun evidence = runnerCase.Command(read, "--mega-review", "evidence", "--execution", execution,
                "--activation", activation, "--artifact", artifactId, "--role", "VideoOutput",
                "--representation", representation, "--rule", qualificationRule, "--length", length,
                "--sha256", sha256, "--offset", "0", "--max-bytes", maximumBytes, "--out-file", outFile,
                "--format", "json");
            Assert.True(evidence.Launch.NormalCompletion && evidence.Launch.SingleProcess, evidence.Describe());
            Assert.Equal(expectedExit, evidence.Launch.ExitCode);
            return JsonDocument.Parse(evidence.Output);
        }

        //◆ Precondition: Require a null continuation before treating Found as a complete page.
        private static void CompletePage(JsonElement answer)
        {
            Assert.Equal("Found", answer.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
        }

        private static List<JsonElement> Roles(JsonElement answer, string role)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in answer.GetProperty("index").EnumerateArray())
                if (entry.GetProperty("role").GetString() == role) found.Add(entry);
            return found;
        }

        //◆ Precondition: Match the held file's indexed path and its carrying window to the accepted job.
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

        //◆ Invariant:    Compare process PID and creation instant on the shared OS UTC basis.
        private static bool Names(JsonElement participant, ProcessPin pin)
        {
            if (participant.ValueKind == JsonValueKind.Null) return false;
            return participant.GetProperty("pid").GetInt32() == pin.Pid
                && participant.GetProperty("startTime").GetDateTimeOffset().UtcTicks == pin.CreatedTicks;
        }

        //◆ Scope:
        //◆   Covers:     Observed exit and nonpresence about the process.
        //◆   Excludes:   Its separate own-identity record.
        private static List<JsonElement> About(JsonElement answer, ProcessPin pin)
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

        //◆ Scope:        One durable own-identity record for the exact process.
        private static JsonElement OwnIdentity(JsonElement answer, ProcessPin pin, string role)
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

        //◆ Invariant:    A participant observation carries no command, effect, delivery or closure.
        private static void Inert(JsonElement row, string role)
        {
            Assert.Equal(role, row.GetProperty("participant").GetProperty("role").GetString());
            Assert.Equal(role, row.GetProperty("participantId").GetString());
            Assert.Equal("SharedVideoWorker", row.GetProperty("boundary").GetString());
            Assert.Equal(JsonValueKind.Null, row.GetProperty("command").ValueKind);
            Assert.Equal("None", row.GetProperty("effect").GetString());
            Assert.Equal("None", row.GetProperty("delivery").GetString());
            Assert.Equal("None", row.GetProperty("closureScope").GetString());
        }

        //◆ BoundInference:
        //◆   From:       One later observation of the exact lost process.
        //◆   Warrants:   Either observed exit with established occurrence or nonpresence without one.
        private static void TruthfulLoss(JsonElement answer, ProcessPin pin, string role)
        {
            List<JsonElement> found = About(answer, pin);
            Assert.True(found.Count == 1, "this execution's record holds " + found.Count + " observations about "
                + pin.Describe() + " after its loss, so none of them is the one answer a later owner recorded");
            JsonElement row = found[0];
            Inert(row, role);
            string observation = row.GetProperty("observation").GetString();
            JsonElement source = row.GetProperty("source");
            if (observation == NotPresent)
            {
                //◆ BoundInference:
                //◆   From:       Nonpresence.
                //◆   Warrants:   The reader did not observe the process at that time.
                //◆   LeavesOpen: An inferred prior existence, exit time or cause.
                Assert.Equal(JsonValueKind.Null, source.ValueKind);
                return;
            }
            Assert.True(observation == ExitObserved, "a later owner recorded " + observation + " about "
                + pin.Describe() + ", which is neither an observed exit nor a nonpresence");
            Assert.NotEqual(JsonValueKind.Null, source.ValueKind);
            Assert.Equal("Observed", source.GetProperty("utcDisposition").GetString());
            Assert.Equal("Interval", source.GetProperty("shape").GetString());
            DateTimeOffset opened = source.GetProperty("utcBefore").GetDateTimeOffset();
            DateTimeOffset closed = source.GetProperty("utcAfter").GetDateTimeOffset();
            Assert.True(closed > opened, "the recorded exit occurrence spans no interval: " + source.GetRawText());
            //◆ Invariant:    Compare exit with pinned birth on one UTC clock.
            Assert.True(opened.UtcTicks >= pin.CreatedTicks, "the recorded exit occurrence precedes the"
                + " process's own birth, so it is no occurrence of " + pin.Describe() + ": "
                + source.GetRawText());
        }

        //◆ Scope:        Authored admission identities, results and issued effects as presented by the record.
        private static string AuthoredRows(JsonElement answer)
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
                //◆ Invariant:    Append order determines which recorded version of an authored row is latest.
                results[row] = result.GetProperty("kind").GetString();
                JsonElement issuance = command.GetProperty("issuance");
                issuances[row] = issuance.ValueKind == JsonValueKind.Null ? "no-issuance"
                    : "attempt " + issuance.GetProperty("attemptId").GetString();
            }
            Assert.Equal(3, results.Count);
            Assert.Equal("Succeeded", results[1]);
            Assert.Equal("Failed", results[2]);
            Assert.Equal("Succeeded", results[3]);
            //◆ Precondition: Observe a real effect attempt for the established session before comparing its later
            //◆               identity.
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

        private static string[] Phases(string path)
        {
            Assert.True(File.Exists(path), "the held-payload arrangement wrote no report: " + path);
            return File.ReadAllLines(path).Where(line => line.Length > 0).ToArray();
        }

        private static string SinglePhase(string[] phases, string prefix)
        {
            string[] matching = phases.Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            Assert.Single(matching);
            return matching[0];
        }

        //◆ Precondition: Bind the held frame report to this execution's recorded identity.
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

        //◆ Precondition: Establish the ended worker from actual PID and birth, independently of absence.
        private static ProcessPin Ended(string line)
        {
            string[] parts = line.Split(' ');
            Assert.Equal(3, parts.Length);
            int pid;
            long createdTicks;
            Assert.True(int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out pid)
                && pid > 0, line);
            Assert.True(long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out createdTicks)
                && createdTicks > 0, line);
            return new ProcessPin(pid, createdTicks);
        }

        //◆ Precondition: Resolve artifact paths beneath their own execution folder.
        private static string Produced(string root, string execution, string relativePath)
        {
            Assert.False(string.IsNullOrEmpty(relativePath));
            Assert.False(Path.IsPathRooted(relativePath), "an artifact path is relative: " + relativePath);
            string resolved = Path.Combine(root, execution.ToLowerInvariant(), relativePath.Replace('/', '\\'));
            Assert.True(File.Exists(resolved), "the execution-relative artifact names no file: " + resolved);
            return resolved;
        }

        private static string Digest(byte[] bytes)
        {
            using (SHA256 hash = SHA256.Create())
                return string.Concat(hash.ComputeHash(bytes)
                    .Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }

        //◆ Scope:        One pinned OS process identity as PID and UTC birth.
        private sealed class ProcessPin
        {
            internal ProcessPin(int pid, long createdTicks) { Pid = pid; CreatedTicks = createdTicks; }
            internal int Pid { get; }
            internal long CreatedTicks { get; }
            internal string Describe()
            {
                return "pid " + Pid.ToString(CultureInfo.InvariantCulture) + " born "
                    + CreatedTicks.ToString(CultureInfo.InvariantCulture);
            }
        }
    }
}
