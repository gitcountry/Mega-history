// ◆ Product case for AcceptedVideoWorkerLoss: the victim releases normally while its own shared worker is
//   interrupted at a held frame read, and a later real recovery completes the retained job exactly once.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class AcceptedVideoWorkerLossProductTest
    {
        private const string Run = "runner-victim";
        private const string Test = "script-victim";
        private const string Attempt = "attempt-victim";
        private const int RecoveryBoundMs = 300000;
        private const int ReadBoundMs = 180000;

        // [Constraint] The evidence view's own disclosed --max-bytes ceiling (OfflineReviewEntry's evidence
        //   Constraint): a published output longer than this needs more than one read, which this case refuses
        //   rather than exporting a prefix whose digest the entry would not check.
        private const long MaxEvidenceBytes = 23592960;

        // [Constraint] Composition: the stock FitSharp runner drives the pinned fixture, whose private host runs an
        //   owned Chrome session under evidence terms that require FailureVideo. One authored verification fails, so
        //   the host accepts its failure window as retained-video work and the job stays Pending while the script
        //   runs. Before the scripted EndExecution the case holds exactly one of that window's published accepted
        //   frames open, the one HeldPayloadWorkerInterruption selects by the encoder's own ReceiptTick order; how
        //   many frames the product accepted is no precondition and every other accepted input is left untouched.
        //   The victim then ends normally, and that release is what kicks this execution's own shared worker
        //   (ExecutionLifecycle step 9), which opens the held payload after it has durably committed Processing.
        //   Selecting a frame is not proof that the encoder read it: only the actual break establishes that, and no
        //   break within the bound is a failed prerequisite, never a pass.
        // [Constraint] Stimulus, not contract: the held path is composed here from the public execution identity, the
        //   selected frame's published generation and this case's own configured data root with InventoryStore's current
        //   inventory/payloads segments. The case asserts that path only against its own composition; no product
        //   promise, oracle or private read depends on the layout, and a different storage adapter is an explicit
        //   unsupported prerequisite. The selection and witness reads are shipping locate/rows/overview views, which
        //   read records and never a payload: the at-break rows read completes with the hold still standing, which is
        //   the positive observation that witnessing cannot consume or qualify the held bytes.
        // [Constraint] Enforced precondition, all three together: the oplock break (a real open of that exact file
        //   has arrived and is held), the durable rows read naming the same job Processing with no output, and one
        //   own Job member whose argument vector is exactly this runtime image, --mega-shared-worker, this data root
        //   and this located binding, revalidated through the handle that terminates it. A break alone names no phase
        //   and no process, and none of the three is inferred from another.
        // [Constraint] Oracle:
        //   - the victim's own EndExecution answers Released with the Failed automation outcome the verification
        //     earned, while its accepted video obligation is still outstanding: REQ-017's release without waiting for
        //     deferrable materialization, asserted positively. The no-release expectation belongs only to the
        //     host-killed-before-encode precondition (RecoverAcceptedEvidenceProductTest), where no host remains to
        //     answer a release;
        //   - exactly that owned worker is interrupted, by pid and birth, and its actual exit is observed;
        //   - one job identity carries the whole course: the durably Processing job the Setup already chained to the
        //     job that was Pending at the hold is the same job the post-loss rows retain and the same job recovery
        //     completes. Sole-job-plus-append-only-storage is an inference, so the identity is asserted, not inferred;
        //   - after the loss the job is still retained with no output and is not Irrecoverable (REQ-028: accepted work
        //     is durable and recoverable, and this course invents no irrecoverable failure), the execution is not
        //     final, and its readiness still names the same pending job;
        //   - the operator's exact recovery completes it: readiness Published, the job Completed with a verified
        //     output, a published VideoOutput item, the recovery Job's worker exit 0 and no browser process in it;
        //   - encoder loss and recovery leave the automation outcome unchanged: the spine's terminal identity and
        //     Failed outcome read after the loss and before recovery are the spine's terminal after recovery;
        //   - recovery neither replayed nor appended automation: the three authored command timeline lines read back
        //     byte for byte identical before and after recovery, and a repeated exact recovery leaves the sealed rows
        //     and overview unchanged: completed exactly once;
        //   - the recovered VideoOutput is retrievable and byte-bound: the completed job's own verified output
        //     reference is the published index reference, token for token, and one shipping evidence export of it
        //     writes bytes whose length and SHA-256 equal the published ones.
        // [Constraint] The three timeline lines establish automation preservation only. They do NOT establish that
        //   the dead EncodingAttempt A is preserved verbatim or that no deferral was fabricated to close it: the rows
        //   rendering carries no AttemptId or predecessor, so no public view can witness those. That promise is not
        //   waived; it stays at its owner, where the predecessor rule lives (JobRules.Progress opening Constraint,
        //   Component.Computation___JobRules.cs:104-110: the open predecessor becomes FoundUnclosed keeping its own
        //   recorded facts, and an opening naming any other predecessor is Changed/Refused) and is asserted over
        //   closed values by Decides_VideoJobTransitionsUnitTest, whose
        //   Progress_ALaterOpening_FindsItsStatedPredecessorUnclosed_AndRefusesChangedForAnyOtherPredecessor case
        //   names it with its sibling deferral and closure cases. That controlled transition scope carries its own
        //   run; this live-interruption Fact claims none of it and is not evidence for it.
        // [Constraint] Proof limits: the first-read Fact establishes interruption after a durable attempt-open at the
        //   first payload read, before any frame write (the payload read precedes the decode, MediaFoundationEncoder's
        //   frame Constraint). The mid-encode Fact holds a later frame instead and requires a nonempty scratch
        //   output at the break: an encode session was active and, by source order, at least one sample had been
        //   submitted to the live sink writer. A nonempty scratch may hold only container bytes and the kill lands in
        //   the held payload read, not inside WriteSample or the codec, so neither Fact establishes encoded sample
        //   data on disk or an interruption inside a native write. Neither establishes a concurrently live peer
        //   execution; the shared encoder exclusion's release on holder death is the owner's
        //   real-process Unit case (EncoderExclusionUnitTest
        //   RealSecondProcess_KilledWhileHolding_ReleasesTheOsHold_ThenThisProcessAcquires), and peer isolation after
        //   runner or host loss is ConcurrentRunnerIsolationProductTest's. "Qualified" is the product's own
        //   attestation and is real: completion runs only after
        //   EncodingAttempt's Decode actually decodes the output back, its timeline Matches and its content binding
        //   holds, before IVideoJobs.RecordWorkProgress qualifies the producer-bound MP4 once and issues the verified
        //   output. Independent consumer playback or export is NOT established here, by the digest export either; it
        //   stays owned by the portable review/decoder course
        //   (ReviewTimelineProductTest.OfflineReview_ReadsCopiedQualifiedArtifactsAndWholeSeries_WithoutSourceRecords_AndReloadsFromStage)
        //   and remains a final delivery obligation.
        // [Constraint] The shipping/portable leg of the bounded AttemptSummary disclosure: a separate "job-attempts"
        //   line, qualified by the SAME job identity as the "job " line (never by adjacency or count alone), binds
        //   the recorded attempt facts to the exact held job and the exact interrupted process. The attempt actually
        //   held is NOT assumed to be attempt number one: EncodingAttempt.Begin can answer EncodeStatus.StartupFailed
        //   with Defer(request, StartupFailed, null, HeldOpening(...)) after an opening and before any payload read,
        //   so a self-deferred retry can validly precede the attempt that reaches the hold (JobRules.cs's Deferred
        //   state is a planned stop by the attempt's own holder, never FoundUnclosed, so it leaves no open
        //   predecessor for a later opener to find). The one producer-justified relation held before recovery is
        //   internal coherence: the Latest attempt's Number equals the current Opened count, whatever that count
        //   actually is; one process identity (a PID) is never read as an attempt number. After recovery the SAME
        //   identity (number, id, pid, birth and its original Opened instant, compared byte for byte, not
        //   re-derived) reappears as LastFoundOpen, now State FoundUnclosed with a newly present FoundOpen instant,
        //   and a genuinely new Latest carries State Completed. FoundOpen is asserted only as a later opener's
        //   finding (a presence and an identity fact); it is never read as an exit, a cause or a death time, and no
        //   resource deferral is assumed to open a new attempt. The total opened count is asserted only to have
        //   increased, not to an exact literal, since a real resource pause may add attempts; found-open-count is
        //   exact because exactly one attempt was ever actually interrupted, and deferrals-before-first is asserted
        //   only to be unchanged (a field fixed before any attempt ever opens). Birth is compared twice: the
        //   product's own two renderings of the same recorded ProcessStart (before vs. after), and directly against
        //   this case's own OS read loss["worker-birth"] by parsing the rendered instant (invariant culture, exact
        //   round-trip format) and comparing UtcTicks -- the same absolute creation-time identity Pid already binds
        //   to the OS observation, not an assumption left unproved.
        // [Constraint] No duplicate output, both Facts: before recovery the rows publish no VideoOutput item, so an
        //   interrupted attempt's partial scratch is never presented as output; after the first and the repeated
        //   recovery exactly one VideoOutput item exists and it is the completed job's own verified reference.
        [Fact]
        public void AcceptedVideoWorkerLoss_RecoversTheRetainedJobExactlyOnce_WhenItsOwnWorkerIsInterruptedAtTheHeldPayloadRead()
        {
            Course("hold-payload", false);
        }

        // [Constraint] Mid-encode: the hold takes the accepted frame with the second-latest ReceiptTick among
        //   at least three, so the encoder's ordered slice has already composed and submitted every earlier interval
        //   to its live sink writer when the held read arrives (MediaFoundationEncoder.Slice writes each interval
        //   before composing the next). Selection is not the proof: the interruption additionally requires, at the
        //   break, exactly one scratch output under the data root's .video-scratch child whose actual length is
        //   positive (an active session; not proof of encoded sample bytes). A zero or unreadable length is a failed
        //   prerequisite, never a pass. The later attempt must recognize the interrupted attempt as FoundUnclosed and
        //   end verified; these accepted inputs are intact, so an Irrecoverable ending would be a product failure
        //   here, not an alternative pass.
        [Fact]
        public void AcceptedVideoWorkerLoss_RecoversTheRetainedJobExactlyOnce_WhenItsOwnWorkerIsInterruptedMidEncodeAfterASampleWasSubmitted()
        {
            Course("hold-payload-during-write", true);
        }

        private static void Course(string holdStep, bool duringWrite)
        {
            // [Constraint] Static subject-navigation anchors only: they bind the two composition roots this course
            //   reaches through the shipping EXE so a reader and links.json can find them. Actual runtime reach is
            //   through the stock runner's own child processes and is not established by these static edges.
            _ = nameof(global::Mega.TestExecution.Runs_RuntimeCommands.RuntimeHostComposition.CreateLiveHost);
            _ = nameof(global::Mega.TestExecution.Runs_RuntimeCommands.RuntimeHostComposition.CreateRecovery);
            var live = new StockRunnerCase();
            var terms = new List<string>(StockRunnerCase.EvidenceSettings.Where(line => line != "end"));
            terms.Add("obligation=FailureVideo,Required,ContinuedFailure");
            terms.Add("obligation=FailureVideo,Required,BlockingFailure");
            terms.Add("obligation=FailureVideo,Required,ContinuationThreshold");
            terms.Add("end");
            File.WriteAllText(live.SettingsFile, string.Join("\n", terms) + "\n", new UTF8Encoding(false));
            string holdPath = live.NewFile("held-payload-hold.txt");
            string interruptPath = live.NewFile("held-payload-interrupt.txt");
            string pinRelease = live.NewFile("worker-pin-release.txt");
            string nonce = Guid.NewGuid().ToString("N");
            var announced = new TaskCompletionSource<string>();
            Task<WatchedRecovery> recoveryTask = null;
            Task<SlimRun> running = Task.Run(() => live.Run(live.CompleteEnvironment(), path => announced.SetResult(path),
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", Attempt, "", "invocation-victim", Run, Test, "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Victim", "1", "Session", "SetOperationTimeout", "\t3000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Victim", "2", "Session", "EstablishSession", live.Page),
                StockRunnerCase.Step("pause", "2000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Victim", "3", "Session", "VerifyProperty", "#greeting\ttext\tGoodbye Victim"),
                StockRunnerCase.Step("pause", "3000"),
                StockRunnerCase.Step(holdStep, holdPath, Run, Test, Attempt),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("interrupt-held-worker", interruptPath),
                StockRunnerCase.Step("observe-clock", "worker-pin-ready"),
                StockRunnerCase.Step("await-marker", pinRelease, nonce, "90000"),
                StockRunnerCase.Step("call", "Dispose")));
            Exception primary = null;
            var failures = new List<Exception>();
            try
            {
                Assert.True(announced.Task.Wait(30000), "the owned Slim launch did not announce its report");
                var ready = Stopwatch.StartNew();
                StockRunnerProgress progress;
                do
                {
                    progress = StockRunnerProgress.Read(announced.Task.Result);
                    if (progress.ClockLabels.Contains("worker-pin-ready")) break;
                    if (running.IsCompleted) Assert.True(false, "the script ended before retaining the interrupted worker: " + running.Result.Describe());
                    Thread.Sleep(100);
                } while (ready.ElapsedMilliseconds < 180000);
                Assert.Contains("worker-pin-ready", progress.ClockLabels);
                Dictionary<string, string> held = HeldPayloadWorkerInterruption.ReadFields(holdPath);
                Dictionary<string, string> loss = HeldPayloadWorkerInterruption.ReadFields(interruptPath);
                AssertNoFault(held, holdPath);
                AssertNoFault(loss, interruptPath);
                LocatedExecution execution = live.Locate().ByReferences("run " + Run + ", test " + Test + ", attempt " + Attempt);
                Assert.NotNull(execution);
                Assert.Equal(execution.ExecutionId, held["execution"]);
                Assert.Equal(execution.ActivationId, held["activation"]);
                Assert.Equal("true", held["armed"]);
                Assert.Equal(Path.Combine(live.DataRoot, Folded(execution.ExecutionId), "inventory", "payloads", held["generation"]), held["payload-path"]);
                Assert.Equal(held["item-length"], held["payload-length"]);
                Assert.EndsWith(" ContinuedFailure Pending output none", held["pending-job"]);

                Assert.Equal("true", loss["break-observed"]);
                Assert.Equal("0", loss["window-rows-at-break-exit"]);
                Assert.EndsWith(" ContinuedFailure Processing output none", loss["processing-job"]);
                Assert.Equal("1", loss["worker-candidates"]);
                Assert.Equal("true", loss["worker-live-at-break"]);
                Assert.Equal("true", loss["worker-interrupted"]);
                Assert.Equal("true", loss["worker-exit-observed"]);
                Assert.Equal("9", loss["worker-exit"]);
                Assert.Equal("true", loss["hold-released"]);
                Assert.Equal(duringWrite ? "mid-encode" : "first-read", held["boundary"]);
                if (duringWrite)
                {
                    Assert.True(int.Parse(held["candidate-count"], CultureInfo.InvariantCulture) >= 3, holdPath);
                    Assert.Equal("1", loss["scratch-files"]);
                    Assert.True(long.Parse(loss["scratch-length"], CultureInfo.InvariantCulture) > 0, interruptPath);
                }
                Assert.Equal(0, VideoOutputs(live.Command("--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "4368")));

                CommandRun after = live.Command("--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                AssertCompleted(after);
                string[] retained = Lines(after.Output).Where(line => line.StartsWith("job ", StringComparison.Ordinal)).ToArray();
                Assert.True(retained.Length == 1 && retained[0].EndsWith(" output none", StringComparison.Ordinal) && !retained[0].Contains(" Irrecoverable "), after.Describe());
                Assert.Equal(Job(loss["processing-job"]), Job(retained[0]));
                string jobIdentity = Job(retained[0]);
                JobAttempts attemptsBeforeRecovery = JobAttempts.Find(after.Output, jobIdentity);
                Assert.True(attemptsBeforeRecovery.Opened >= 1, "expected at least one opened attempt before recovery");
                Assert.Equal(0, attemptsBeforeRecovery.FoundOpenCount);
                Assert.Null(attemptsBeforeRecovery.LastFoundOpen);
                Assert.NotNull(attemptsBeforeRecovery.Latest);
                // [Constraint] Coherent, not assumed: a self-deferred StartupFailed retry can validly precede the held
                //   attempt (see the class Constraint above), so Number is bound to the actually observed Opened count,
                //   never to a literal first.
                Assert.Equal(attemptsBeforeRecovery.Opened, attemptsBeforeRecovery.Latest.Number);
                Assert.Equal("Open", attemptsBeforeRecovery.Latest.State);
                Assert.Equal(loss["worker-pid"], attemptsBeforeRecovery.Latest.Pid);
                Assert.Equal(long.Parse(loss["worker-birth"], CultureInfo.InvariantCulture), ParseInstantTicks(attemptsBeforeRecovery.Latest.Birth));
                Assert.NotEqual("none", attemptsBeforeRecovery.Latest.Opened);
                Assert.Equal("none", attemptsBeforeRecovery.Latest.FoundOpen);
                string[] automation = Lines(after.Output).Where(line => line.StartsWith("timeline command ", StringComparison.Ordinal)).ToArray();
                Assert.Equal(3, automation.Length);
                CommandRun standing = live.Command("--mega-review", "overview", "--execution", execution.ExecutionId, execution.ActivationId);
                AssertCompleted(standing);
                Assert.Contains("final: false", standing.Output);
                Assert.Contains(Lines(standing.Output), line => line.StartsWith("  readiness: TerminalPendingWork", StringComparison.Ordinal) && line.Contains(" job " + Job(retained[0]) + " "));
                string terminalBeforeLoss = SpineTerminal(standing.Output);
                Assert.EndsWith(" Failed", terminalBeforeLoss);

                // [Constraint] The recovery and every later read run under one publication root short enough for the
                //   publication owner's staging paths. The victim host published nothing; its root stays the case's own.
                string publication = live.NewRetainedPublicationRoot();
                Dictionary<string, string> recovering = live.CompleteEnvironment();
                recovering["MEGA_PUBLICATION_ROOT"] = publication;
                ShippingRuntimeCommand.WithRoots("reads", reads =>
                {
                    recoveryTask = Task.Run(() => RecoveryWatchLaunch.Run(live.NewFile(""), recovering, RecoveryBoundMs,
                        "--mega-recover", execution.ExecutionId, execution.ActivationId));
                    // [Constraint] The existing interruption handle remains open until this actual public finding.
                    //   StateFoundUnclosed is not an OS exit observation. Release the pin before waiting for encode.
                    TimelineLifecycle exited = null;
                    var finding = Stopwatch.StartNew();
                    do
                    {
                        int remaining = 90000 - (int)finding.ElapsedMilliseconds;
                        if (remaining <= 0) break;
                        CommandRun observed = reads.Run(recovering, Math.Min(30000, remaining), "--mega-review", "rows", "--execution",
                            execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                        AssertCompleted(observed);
                        exited = TimelineText.Lifecycles(observed.Output).SingleOrDefault(fact => fact.Kind == "BoundaryObservation" &&
                            fact.Fact["boundary"].Value == "Encoder" && fact.Fact["observation"].Value == "ProcessExitObserved" &&
                            !fact.Fact["participant"].IsNone && fact.Fact["participant"]["pid"].Value == loss["worker-pid"]);
                        if (exited != null) { AssertWorkerProcess(observed.Output, execution.ExecutionId, loss); break; }
                        Thread.Sleep(100);
                    } while (finding.ElapsedMilliseconds < 90000);
                    Assert.NotNull(exited);
                    File.WriteAllText(pinRelease, nonce, new UTF8Encoding(false));
                    SlimRun run = running.GetAwaiter().GetResult();
                    Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
                    Assert.True(run.Transport == null && run.RunnerExit == "0" && run.Drained, run.Describe());
                    Assert.Equal("OK", run.Answers[0]);
                    Assert.StartsWith("Passed: ", run.Answers[3]);
                    Assert.Contains("__EXCEPTION__", run.Answers[4]);
                    Assert.StartsWith("Released: Failed", run.Answers[5]);
                    Assert.Equal("Mega " + execution.ExecutionId, run.Answers[1]);
                    WatchedRecovery recovery = recoveryTask.GetAwaiter().GetResult();
                    AssertRecovered(recovery);

                    string report = live.NewFile("final-wait.txt");
                    CommandRun wait = reads.Run(recovering, ReadBoundMs, "--mega-final-wait", "--report-file", report, "--execution", execution.ExecutionId, execution.ActivationId, "--timeout-seconds", "120", "--poll-ms", "500");
                    string waited = File.Exists(report) ? File.ReadAllText(report) : "(no report)";
                    Assert.True(wait.Launch.NormalCompletion && wait.Launch.ExitCode == 0 && waited.Contains("readiness: Published"), wait.Describe() + " report: " + waited);

                    CommandRun rows = reads.Run(recovering, ReadBoundMs, "--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                    AssertCompleted(rows);
                    Assert.Equal(exited.Line, AssertWorkerProcess(rows.Output, execution.ExecutionId, loss).Line);
                    string[] completed = Lines(rows.Output).Where(line => line.StartsWith("job " + Job(retained[0]) + " ", StringComparison.Ordinal)).ToArray();
                    Assert.True(completed.Length == 1 && completed[0].Contains(" Completed output --item-id ") &&
                        !completed[0].EndsWith(" output none", StringComparison.Ordinal), rows.Describe());
                    JobAttempts attemptsAfterRecovery = JobAttempts.Find(rows.Output, jobIdentity);
                    Assert.True(attemptsAfterRecovery.Opened > attemptsBeforeRecovery.Opened, rows.Describe());
                    Assert.Equal(1, attemptsAfterRecovery.FoundOpenCount);
                    Assert.Equal(attemptsBeforeRecovery.DeferralsBeforeFirst, attemptsAfterRecovery.DeferralsBeforeFirst);
                    JobAttempts.AttemptFound foundOpen = attemptsAfterRecovery.LastFoundOpen;
                    Assert.NotNull(foundOpen);
                    Assert.Equal(attemptsBeforeRecovery.Latest.Number, foundOpen.Number);
                    Assert.Equal(attemptsBeforeRecovery.Latest.Id, foundOpen.Id);
                    Assert.Equal(attemptsBeforeRecovery.Latest.Pid, foundOpen.Pid);
                    Assert.Equal(attemptsBeforeRecovery.Latest.Birth, foundOpen.Birth);
                    Assert.Equal(attemptsBeforeRecovery.Latest.Opened, foundOpen.Opened);
                    Assert.Equal("FoundUnclosed", foundOpen.State);
                    Assert.NotEqual("none", foundOpen.FoundOpen);
                    JobAttempts.AttemptFound latestSuccessor = attemptsAfterRecovery.Latest;
                    Assert.NotNull(latestSuccessor);
                    Assert.NotEqual(attemptsBeforeRecovery.Latest.Number, latestSuccessor.Number);
                    Assert.Equal("Completed", latestSuccessor.State);
                    Assert.Equal("none", latestSuccessor.FoundOpen);
                    // [Constraint] The job's own verified output reference, the seven job fields then the evidence view's
                    //   five flag/value pairs (ReviewText's job and reference renderings). The index line for the export
                    //   is then selected by equality with all ten of those canonical tokens, so the exported bytes are
                    //   bound to this job's output by identity; being the only VideoOutput item would not establish it.
                    string[] reference = completed[0].Split(' ').Skip(7).Take(10).ToArray();
                    Assert.Equal(new[] { "--item-id", "--inventory-revision", "--generation", "--length", "--sha256" },
                        new[] { reference[0], reference[2], reference[4], reference[6], reference[8] });
                    string[] indexed = Lines(rows.Output).Where(line => line.StartsWith("index " + string.Join(" ", reference) + " ", StringComparison.Ordinal)).ToArray();
                    Assert.True(indexed.Length == 1 && indexed[0].Contains(" payload Present ") && indexed[0].Contains(" use VideoOutput "), rows.Describe());
                    Assert.Equal(automation, Lines(rows.Output).Where(line => line.StartsWith("timeline command ", StringComparison.Ordinal)).ToArray());
                    CommandRun overview = reads.Run(recovering, ReadBoundMs, "--mega-review", "overview", "--execution", execution.ExecutionId, execution.ActivationId);
                    AssertCompleted(overview);
                    Assert.Contains("final: true", overview.Output);
                    Assert.Contains("spine: execution " + execution.ExecutionId + ", references ", overview.Output);
                    Assert.Equal(terminalBeforeLoss, SpineTerminal(overview.Output));

                    WatchedRecovery again = RecoveryWatchLaunch.Run(live.NewFile(""), recovering, RecoveryBoundMs, "--mega-recover", execution.ExecutionId, execution.ActivationId);
                    AssertRecovered(again);
                    CommandRun repeatedRows = reads.Run(recovering, ReadBoundMs, "--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                    AssertCompleted(repeatedRows);
                    Assert.Equal(rows.Output, repeatedRows.Output);
                    CommandRun repeatedOverview = reads.Run(recovering, ReadBoundMs, "--mega-review", "overview", "--execution", execution.ExecutionId, execution.ActivationId);
                    AssertCompleted(repeatedOverview);
                    Assert.Equal(overview.Output, repeatedOverview.Output);
                    Assert.Equal(1, VideoOutputs(reads.Run(recovering, ReadBoundMs, "--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "4368")));

                    // [Constraint] One shipping evidence export of exactly that reference. The entry hands back only
                    //   digest-checked bytes, and the case independently recomputes the file's length and SHA-256
                    //   against the published ones: real byte binding and retrievability of the recovered output after
                    //   the interruption. It is not playback, and it adds no decoder, diagnostic or portable-review
                    //   arrangement; the hash helper is the existing neutral Setup export.
                    long length = long.Parse(reference[7], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture);
                    Assert.True(length > 0 && length <= MaxEvidenceBytes, "the recovered output's published length " + length + " is outside one evidence read: " + indexed[0]);
                    string exported = live.NewFile("recovered-video-output.mp4");
                    var arguments = new List<string> { "--mega-review", "evidence", "--execution", execution.ExecutionId, execution.ActivationId };
                    arguments.AddRange(reference);
                    arguments.AddRange(new[] { "--offset", "0", "--max-bytes", length.ToString(System.Globalization.CultureInfo.InvariantCulture), "--out-file", exported });
                    CommandRun extracted = reads.Run(recovering, ReadBoundMs, arguments.ToArray());
                    AssertCompleted(extracted);
                    Assert.Contains("evidence: Bytes", extracted.Output);
                    Assert.True(File.Exists(exported), extracted.Describe());
                    Assert.Equal(length, new FileInfo(exported).Length);
                    Assert.Equal(reference[9], NextTestReleaseCase.Hash(exported));
                    AssertCopiedProcessFact(reads, recovering, publication, execution, rows.Output, exited);
                });
            }
            catch (Exception failure) { primary = failure; }
            // [Constraint] Every failure releases the driver first, then joins both actual activities independently.
            //   Their existing launch bounds own forced cleanup; a forced or unknown result fails the prerequisite.
            try { File.WriteAllText(pinRelease, nonce, new UTF8Encoding(false)); } catch (Exception failure) { failures.Add(failure); }
            try
            {
                SlimRun joined = running.GetAwaiter().GetResult();
                Assert.True(joined.Launch.NormalCompletion && joined.Launch.ExitCode == FixtureEntryChild.Completed && joined.Drained, joined.Describe());
                Assert.True(joined.Transport == null && joined.RunnerExit == "0", joined.Describe());
            }
            catch (Exception failure) { failures.Add(failure); }
            if (recoveryTask != null)
                try { AssertRecovered(recoveryTask.GetAwaiter().GetResult()); } catch (Exception failure) { failures.Add(failure); }
            if (primary != null) failures.Insert(0, primary);
            if (failures.Count != 0) throw new AggregateException("worker-loss course or owned cleanup failed", failures);
        }

        // [Constraint] This OS exit was observed while the existing interruption handle was retained. The attempt's
        //   FoundUnclosed relation is checked separately above and never supplies death, identity or occurrence time.
        private static TimelineLifecycle AssertWorkerProcess(string rows, string execution, Dictionary<string, string> loss)
        {
            TimelineLifecycle[] facts = TimelineText.Lifecycles(rows).ToArray();
            long birth = long.Parse(loss["worker-birth"], CultureInfo.InvariantCulture);
            Assert.DoesNotContain(facts, fact => fact.Kind == "Participant" && !fact.Fact["participant"].IsNone &&
                fact.Fact["participant"]["pid"].Value == loss["worker-pid"] &&
                long.Parse(fact.Fact["participant"]["start-ticks"].Value, CultureInfo.InvariantCulture) -
                long.Parse(fact.Fact["participant"]["start-offset-ticks"].Value, CultureInfo.InvariantCulture) == birth);
            TimelineLifecycle exited = Assert.Single(facts.Where(fact => fact.Kind == "BoundaryObservation" &&
                fact.Fact["boundary"].Value == "Encoder" && fact.Fact["observation"].Value == "ProcessExitObserved" &&
                !fact.Fact["participant"].IsNone && fact.Fact["participant"]["pid"].Value == loss["worker-pid"]));
            TimelineNode process = exited.Fact["participant"];
            Assert.Equal(birth, long.Parse(process["start-ticks"].Value, CultureInfo.InvariantCulture) -
                long.Parse(process["start-offset-ticks"].Value, CultureInfo.InvariantCulture));
            Assert.Equal("SharedVideoWorker", process["role"].Value);
            Assert.Equal("None", exited.Fact["effect"].Value);
            Assert.Equal("None", exited.Fact["delivery"].Value);
            Assert.Equal("None", exited.Fact["closure-scope"].Value);
            Assert.True(exited.Fact["participant-id"].IsNone && exited.Fact["command"].IsNone && exited.Fact["authority-end"].IsNone);
            Assert.Equal(ValueDigest.Of(ImmutableArray.Create(Folded(execution), "process-observation", "SharedVideoWorker",
                loss["worker-pid"], loss["worker-birth"], "ProcessExitObserved")), exited.Identity);
            string[] source = exited.Fact["source"].TimeFields;
            string[] observed = exited.Fact["observed"].TimeFields;
            Assert.Equal(9, source.Length);
            Assert.Equal(9, observed.Length);
            Assert.Equal("Observed", source[4]);
            Assert.Equal("false", source[1]);
            Assert.Equal(long.Parse(loss["worker-exit-utc-ticks"], CultureInfo.InvariantCulture), ParseInstantTicks(source[5]));
            Assert.True(ParseInstantTicks(source[6]) > ParseInstantTicks(source[5]));
            Assert.Equal("Interval", source[7]);
            Assert.Equal(observed[0], source[0]);
            Assert.Equal(observed[3], source[3]);
            return exited;
        }

        // [Constraint] A fresh EXE reads this killed worker's actual sealed publication from a checked complete copy,
        //   with an empty receiving record root. Text and JSON bind the same exact event and both complete time
        //   objects; the source and copied bytes remain unchanged. This adds no independent video playback claim.
        private static void AssertCopiedProcessFact(ShippingRuntimeCommand reads, Dictionary<string, string> original,
            string publication, LocatedExecution execution, string rows, TimelineLifecycle exited)
        {
            CommandRun sourceJson = reads.Run(original, ReadBoundMs, "--mega-review", "rows", "--format", "json", "--execution",
                execution.ExecutionId, execution.ActivationId, "--max-items", "100");
            AssertCompleted(sourceJson);
            JsonElement source = ProcessJson(sourceJson.Output, exited.Identity);
            Assert.Equal("ProcessExitObserved", source.GetProperty("observation").GetString());
            Assert.Equal("Encoder", source.GetProperty("boundary").GetString());
            Assert.Equal("SharedVideoWorker", source.GetProperty("participant").GetProperty("role").GetString());
            Assert.Equal(int.Parse(exited.Fact["participant"]["pid"].Value, CultureInfo.InvariantCulture),
                source.GetProperty("participant").GetProperty("pid").GetInt32());
            Assert.Equal(long.Parse(exited.Fact["participant"]["start-ticks"].Value, CultureInfo.InvariantCulture) -
                long.Parse(exited.Fact["participant"]["start-offset-ticks"].Value, CultureInfo.InvariantCulture),
                ParseInstantTicks(source.GetProperty("participant").GetProperty("startTime").GetString()));
            AssertJsonTime(source.GetProperty("source"), exited.Fact["source"].TimeFields);
            AssertJsonTime(source.GetProperty("observed"), exited.Fact["observed"].TimeFields);
            string[] originalMap = PublicationFiles(publication);
            Assert.NotEmpty(originalMap);
            string copied = reads.PublicationRootOfLength(reads.PublicationRoot.Length);
            CopyPublication(publication, copied);
            Assert.Equal(originalMap, PublicationFiles(copied));
            string[] emptyData = PublicationFiles(reads.DataRoot);
            Assert.Equal(new[] { ".frames/:directory" }, emptyData);
            Dictionary<string, string> receiving = reads.CompleteEnvironment();
            receiving["MEGA_PUBLICATION_ROOT"] = copied;
            CommandRun copiedRows = reads.Run(receiving, ReadBoundMs, "--mega-review", "rows", "--execution",
                execution.ExecutionId, execution.ActivationId, "--max-items", "100");
            AssertCompleted(copiedRows);
            Assert.Contains("final: true", copiedRows.Output);
            Assert.Equal(rows, copiedRows.Output);
            Assert.Equal(exited.Line, TimelineText.Lifecycles(copiedRows.Output).Single(fact => fact.Identity == exited.Identity).Line);
            CommandRun copiedJson = reads.Run(receiving, ReadBoundMs, "--mega-review", "rows", "--format", "json", "--execution",
                execution.ExecutionId, execution.ActivationId, "--max-items", "100");
            AssertCompleted(copiedJson);
            Assert.Equal(source.GetRawText(), ProcessJson(copiedJson.Output, exited.Identity).GetRawText());
            Assert.Equal(emptyData, PublicationFiles(reads.DataRoot));
            Assert.Equal(originalMap, PublicationFiles(publication));
            Assert.Equal(originalMap, PublicationFiles(copied));
        }

        private static JsonElement ProcessJson(string output, string identity)
        {
            using (JsonDocument json = JsonDocument.Parse(output))
            {
                Assert.True(json.RootElement.GetProperty("answer").GetProperty("final").GetBoolean());
                return Assert.Single(json.RootElement.GetProperty("answer").GetProperty("timeline").EnumerateArray()
                    .Select(entry => entry.GetProperty("lifecycle")).Where(fact => fact.ValueKind == JsonValueKind.Object &&
                        fact.GetProperty("identity").GetString() == identity)).Clone();
            }
        }

        private static void AssertJsonTime(JsonElement time, string[] fields)
        {
            Assert.Equal(fields[0], time.GetProperty("clockDomain").GetString());
            Assert.Equal(fields[1] == "true", time.GetProperty("sourceKnown").GetBoolean());
            Assert.Equal(fields[2], time.GetProperty("sourceTick").GetString());
            Assert.Equal(fields[3], time.GetProperty("receiptTick").GetString());
            Assert.Equal(fields[4], time.GetProperty("utcDisposition").GetString());
            Assert.Equal(fields[5], time.GetProperty("utcBefore").GetString());
            Assert.Equal(fields[6], time.GetProperty("utcAfter").GetString());
            Assert.Equal(fields[7], time.GetProperty("shape").GetString());
            Assert.Equal(fields[8], time.GetProperty("precisionTicks").GetString());
        }

        // [Constraint] These are copies of this completed course's operator-owned publication only. As in the
        //   existing portable course, refuse reparse entries; record directories plus every file length and digest.
        private static void CopyPublication(string source, string target)
        {
            if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0) throw new IOException("reparse publication: " + source);
            foreach (string entry in Directory.GetFileSystemEntries(source))
            {
                FileAttributes attributes = File.GetAttributes(entry);
                if ((attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("reparse publication entry: " + entry);
                string copied = Path.Combine(target, Path.GetFileName(entry));
                if ((attributes & FileAttributes.Directory) != 0) { Directory.CreateDirectory(copied); CopyPublication(entry, copied); }
                else File.Copy(entry, copied);
            }
        }

        private static string[] PublicationFiles(string root)
        {
            if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0) throw new IOException("reparse publication: " + root);
            var entries = new List<string>();
            foreach (string path in Directory.GetFileSystemEntries(root))
            {
                FileAttributes attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("reparse publication entry: " + path);
                string name = Path.GetFileName(path);
                if ((attributes & FileAttributes.Directory) != 0)
                {
                    entries.Add(name + "/:directory");
                    entries.AddRange(PublicationFiles(path).Select(entry => name + "/" + entry));
                }
                else entries.Add(name + ":" + new FileInfo(path).Length.ToString(CultureInfo.InvariantCulture) + ":" + NextTestReleaseCase.Hash(path));
            }
            return entries.OrderBy(entry => entry, StringComparer.Ordinal).ToArray();
        }

        // [Constraint] One exact recovery: its kick admitted and its one launched attempt retired, exactly one worker
        //   started by that recovery to exit 0, every Job creation accounted by a fully identified exited member, and
        //   no browser process. An unaccounted or unknown member cannot substantiate the no-replay claim.
        private static void AssertRecovered(WatchedRecovery recovery)
        {
            Assert.True(recovery.Launch.NormalCompletion && recovery.Launch.ExitCode == RecoveryWatch.Settled && recovery.RecoveryExitCode == 0, recovery.Describe());
            Assert.Contains("mega: kick retired: finished attempts 1; last attempt disposition Launched, creation Created", recovery.Output);
            WatchedMember[] workers = Array.FindAll(recovery.Members, member => member.StartedImage);
            Assert.True(workers.Length == 1 && workers[0].Parent == recovery.RecoveryPid && workers[0].ExitCode == 0, recovery.Describe());
            Assert.True(!recovery.Launch.MembershipChanged && recovery.Launch.TotalProcesses == recovery.Members.Length + 2, recovery.Describe());
            Assert.All(recovery.Members, member => Assert.True(member.Created.HasValue && member.Parent >= 0 && !string.IsNullOrEmpty(member.Image) &&
                !string.IsNullOrEmpty(member.CommandLine) && member.State == "exited" && member.ExitCode.HasValue && member.Exited.HasValue, recovery.Describe()));
            Assert.DoesNotContain(recovery.Members, member => string.Equals(member.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase));
        }

        // [Constraint] The child's retained observation report is the evidence; a recorded fault names the phase that
        //   failed and keeps every read it captured, so it is reported rather than reduced to a missing key.
        private static void AssertNoFault(Dictionary<string, string> fields, string path)
        {
            string fault;
            Assert.False(fields.TryGetValue("fault", out fault), path + " phase " + fields["phase"] + " faulted: " + fault);
            string release;
            Assert.False(fields.TryGetValue("release-fault", out release), path + " hold release faulted: " + release);
        }

        private static void AssertCompleted(CommandRun run)
        {
            Assert.True(run.Launch.NormalCompletion && !run.Launch.MembershipChanged && run.Launch.ExitCode == 0, run.Describe());
        }

        // [Constraint] The job's identity as the rows grammar writes it: "<execution>/<job> trigger <trigger>".
        private static string Job(string jobLine)
        {
            string[] parts = jobLine.Split(' ');
            return parts[1] + " trigger " + parts[3];
        }

        private static string[] Lines(string output)
        {
            return output.Split(new[] { "\r\n" }, StringSplitOptions.None);
        }

        // [Constraint] The "<identity> <outcome>" between ", terminal " and ", completeness " on the overview's one
        //   spine line (ReviewText.OverviewSpine), so recovery is held to the durable terminal itself, not to its presence.
        private static string SpineTerminal(string overview)
        {
            string spine = Assert.Single(Lines(overview), line => line.StartsWith("spine: ", StringComparison.Ordinal));
            int start = spine.IndexOf(", terminal ", StringComparison.Ordinal);
            int end = spine.LastIndexOf(", completeness ", StringComparison.Ordinal);
            Assert.True(start > 0 && end > start + ", terminal ".Length, spine);
            string terminal = spine.Substring(start + ", terminal ".Length, end - start - ", terminal ".Length);
            Assert.NotEqual("none", terminal);
            return terminal;
        }

        // [Constraint] Published VideoOutput items in one completed rows read at the arrangement's own item bound.
        private static int VideoOutputs(CommandRun rows)
        {
            AssertCompleted(rows);
            return Lines(rows.Output).Count(line => line.StartsWith("index ", StringComparison.Ordinal) && line.Contains(" use VideoOutput "));
        }

        // [Constraint] The rendered birth token is ObservationTimeText.Instant's exact round-trip shape
        //   (yyyy-MM-ddTHH:mm:ss.fffffffzzz, invariant culture, no local-clock or default-format guess). A value
        //   that does not parse is an explicit failure to establish, never a fabricated birth.
        private static long ParseInstantTicks(string instant)
        {
            DateTimeOffset parsed;
            bool ok = DateTimeOffset.TryParseExact(instant, "yyyy-MM-dd\\THH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed);
            Assert.True(ok, "the rendered birth instant could not be parsed as an exact round-trip instant: " + instant);
            return parsed.UtcTicks;
        }

        // [Constraint] The single-writer authority's folding rule for an execution's directory segment, as
        //   InventoryStore locates its own folder; the case composes the held path, it does not read it from product.
        private static string Folded(string executionId)
        {
            var folded = new char[executionId.Length];
            for (int i = 0; i < executionId.Length; i++)
            {
                char c = executionId[i];
                folded[i] = c >= 'A' && c <= 'Z' ? (char)(c - 'A' + 'a') : c;
            }
            return new string(folded);
        }

        // [Constraint] A read-only parse of the settled grammar: "job-attempts <execution>/<job> trigger <trigger>
        //   opened <count> found-open-count <count> deferrals-before-first <count> latest <AttemptFact-or-none>
        //   last-found-open <AttemptFact-or-none>", where an AttemptFact is "number <n> id <id> pid <pid> birth
        //   <instant> <state> opened <ObservationTime-or-none> found-open <ObservationTime-or-none>" and an
        //   ObservationTime is its own nine space-separated fields or the literal "none". The grammar's typed
        //   "unavailable" (a whole absent AttemptSummary) is recognized and named explicitly, not left to fail on a
        //   confusing "expected opened" token mismatch: this course positively requires the summary to be
        //   available. Qualified by the exact job identity the caller supplies, never by position or count alone.
        //   This parser is scoped to this Fact only; it shares no code with the portable scenario's own, separate,
        //   lighter parse.
        private sealed class JobAttempts
        {
            internal int Opened, FoundOpenCount, DeferralsBeforeFirst;
            internal AttemptFound Latest, LastFoundOpen;

            internal static JobAttempts Find(string output, string jobIdentity)
            {
                string prefix = "job-attempts " + jobIdentity + " ";
                string[] lines = Lines(output).Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
                Assert.True(lines.Length == 1, "expected exactly one job-attempts line for " + jobIdentity + " in the rows output");
                string[] tokens = lines[0].Split(' ');
                int i = 0;
                Expect(tokens, ref i, "job-attempts");
                i += 3; // the qualified job identity: "<execution>/<job>", "trigger", "<triggerId>"
                Assert.False(tokens.Length > i && tokens[i] == "unavailable",
                    "this course requires an available attempt summary for " + jobIdentity + ", but the job-attempts line reports it unavailable");
                Expect(tokens, ref i, "opened");
                var attempts = new JobAttempts { Opened = int.Parse(tokens[i++], CultureInfo.InvariantCulture) };
                Expect(tokens, ref i, "found-open-count");
                attempts.FoundOpenCount = int.Parse(tokens[i++], CultureInfo.InvariantCulture);
                Expect(tokens, ref i, "deferrals-before-first");
                attempts.DeferralsBeforeFirst = int.Parse(tokens[i++], CultureInfo.InvariantCulture);
                Expect(tokens, ref i, "latest");
                attempts.Latest = AttemptFound.Parse(tokens, ref i);
                Expect(tokens, ref i, "last-found-open");
                attempts.LastFoundOpen = AttemptFound.Parse(tokens, ref i);
                Assert.Equal(tokens.Length, i);
                return attempts;
            }

            private static void Expect(string[] tokens, ref int i, string literal)
            {
                Assert.True(i < tokens.Length && tokens[i] == literal, "expected \"" + literal + "\" at token " + i);
                i++;
            }

            // [Constraint] Number/Id/Pid/Birth/Opened are kept as their exact rendered tokens, never reparsed into a
            //   value this test would then have to trust its own conversion of; State is read, never interpreted as
            //   an exit or death. FoundOpen is a later opener's finding, read only for presence/identity.
            internal sealed class AttemptFound
            {
                internal int Number;
                internal string Id, Pid, Birth, State, Opened, FoundOpen;

                internal static AttemptFound Parse(string[] tokens, ref int i)
                {
                    if (tokens[i] == "none") { i++; return null; }
                    var found = new AttemptFound();
                    Expect(tokens, ref i, "number");
                    found.Number = int.Parse(tokens[i++], CultureInfo.InvariantCulture);
                    Expect(tokens, ref i, "id");
                    found.Id = tokens[i++];
                    Expect(tokens, ref i, "pid");
                    found.Pid = tokens[i++];
                    Expect(tokens, ref i, "birth");
                    found.Birth = tokens[i++];
                    found.State = tokens[i++];
                    Expect(tokens, ref i, "opened");
                    found.Opened = ParseInstant(tokens, ref i);
                    Expect(tokens, ref i, "found-open");
                    found.FoundOpen = ParseInstant(tokens, ref i);
                    return found;
                }

                private static string ParseInstant(string[] tokens, ref int i)
                {
                    if (tokens[i] == "none") { i++; return "none"; }
                    string joined = string.Join(" ", tokens, i, 9);
                    i += 9;
                    return joined;
                }
            }
        }
    }
}
