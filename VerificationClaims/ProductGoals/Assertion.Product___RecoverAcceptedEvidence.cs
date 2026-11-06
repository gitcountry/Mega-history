//◆ Proves the recovery kick, pass bound, and replacement recovery without replay or damaged output.
//◆ Best-known arts: real-path acceptance testing; complete owned-process accounting; independent expectations.
//◇ Minimal sufficiency: one watched kick per claim replaces a managed launch substitute and a process-name scan.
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
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class RecoverAcceptedEvidenceProductTest
    {
        //◆ Accepted pass budgets this case configures itself: one the kicked worker's own passes finish well
        //◆  inside, one a traversal of the bulk root below finishes inside, and the smallest value this setting
        //◆  admits at all. None is read back from the product.
        private const int PassBudgetMs = 2000;
        private const int BulkPassBudgetMs = 30000;
        private const int SpentPassBudgetMs = 1;
        //◆ COMMAND-LINE IDLE_MS: a shared worker launched with no idle argument lingers on its documented
        //◆  operational default of 60 s, which is what governs the kicked worker's own life below. The budget
        //◆  pair instead freezes that argument at zero, where a complete quiet census stops a worker at once.
        private const int IdleDefaultMs = 60000;
        private const string FrozenZeroIdle = "0";
        //◆ A watch bound that lets a drained worker reach that idle default and end by itself, and one that
        //◆  also holds a real encode and publication before the lingering worker ends.
        private const int DrainWatchMs = 180000;
        private const int RecoveryWatchMs = 180000;
        //◆ The floor this case requires between the kicked worker's own birth and its observed end: below the
        //◆  documented default by one launch margin, and far above every budget configured here.
        private const int LingeredMs = 45000;
        //◆ The bulk root's own size, and the two bounds its budget pair is observed within. One pass of this
        //◆  root enumerates every folder with the cut re-read before each native step and then probes each one,
        //◆  so the work per pass is this case's own input rather than a property of the host.
        private const int BulkFolders = 2000;
        private const string BulkFolderPrefix = "mega-bulk-";
        private const int BulkCompletedBoundMs = 60000;
        private const int BulkObservedBoundMs = 20000;

        private const string CoursePage = "RecoverAcceptedEvidence";
        private const string CourseGroup = "Recover";
        private const string SlimException = "__EXCEPTION__:";
        //◆ Caller labels only; the binding is the execution identity the fixture answers and the activation
        //◆  the record itself holds.
        private const string Run = "ra-runner-1";
        private const string Test = "ra-script-1";
        private const string Attempt = "ra-attempt-a";
        //◆ SlimSteps' own termination code for an owned member it ends. The revalidated pid and birth establish
        //◆  WHICH process died; this code then rules out a coincidental unrelated death of that same process.
        private const int KilledExitCode = 9;
        //◆ The role text every producer of a shared-worker participant row names (ExecutionRecovery's SubjectOf).
        private const string WorkerRole = "shared-video-worker";
        private const string IdentityObserved = "ProcessIdentityObserved";
        private const string ExitObserved = "ProcessExitObserved";
        private const string NotPresent = "ProcessNotPresent";

        //◆ One real --mega-recover launch, watched through its whole owned process cohort: the kick starts
        //◆ exactly one shared worker whose actual command line is the literal five-element vector the kicked
        //◆ binding names - the configured image, the mode, the canonical origin root and the two requested
        //◆ identities - and no sixth idle argument, so this launch freezes no idle bound of its own.
        //◆ That worker then drains and exits 0 having lived many multiples of the accepted
        //◆ MEGA_RECONCILIATION_TIMEOUT_MS this launch configures, so the configured pass budget is not what
        //◆ bounds its life: the documented idle default it was given no argument for is. Whether that same
        //◆ value actually bounds one dispatch pass is a separate claim, and the budget case below makes it over
        //◆ a root whose own traversal is large enough to tell the two apart.
        //◇ The kicked execution is absent from this empty root, which is a healthy absence, so this run claims
        //◇ the launch vector and the idle-governed life alone - nothing about recovering real work.
        [Fact]
        public void RecoverAcceptedEvidence_RoundTripsTheLiteralKickedVector_AndStopsOnItsOwnIdleDefaultRatherThanItsPassBudget()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string drained = "mega-" + Guid.NewGuid().ToString("N");
                const string Activation = "a1";

                Dictionary<string, string> admitted = command.CompleteEnvironment();
                admitted["MEGA_RECONCILIATION_TIMEOUT_MS"] = PassBudgetMs.ToString(CultureInfo.InvariantCulture);
                WatchedRecovery kicked = RecoveryWatchLaunch.Run(command.Root, admitted, DrainWatchMs,
                    "--mega-recover", drained, Activation);
                Console.Error.WriteLine("kicked recovery: " + kicked.Describe());

                //◆ Every process this kick created ended by itself and was observed with its own identity and
                //◆  exit facts, so the one worker named below is the whole cohort's only shared-worker launch.
                //◇ Complete accounting is claimed for the calibrated console-attached launcher of the local
                //◇ command route; a windowless runspace is a different composition, so it is refused here
                //◇ rather than silently counted as this cohort.
                Assert.True(kicked.Launch.LauncherConsoleAttached, kicked.Describe());
                Assert.True(kicked.Launch.NormalCompletion, kicked.Describe());
                Assert.Equal(RecoveryWatch.Settled, kicked.Launch.ExitCode);
                Assert.True(kicked.RecoveryExitCode == 0, kicked.Describe());
                Assert.True(CompleteProcessObservation(kicked), kicked.Describe());

                WatchedMember worker = SharedWorkerMember(kicked);
                //◆ The literal vector, position by position and whole: the kick's own four arguments compared
                //◆  exactly, and argument zero the configured runtime image this environment named. A fifth
                //◆  argument would be an idle bound this mode freezes nowhere.
                string[] vector = worker.Arguments();
                Assert.Equal(5, vector.Length);
                Assert.True(string.Equals(vector[0], Path.GetFullPath(ShippingRuntimeCommand.ExecutablePath),
                    StringComparison.OrdinalIgnoreCase), worker.Describe());
                Assert.Equal(new[] { WorkerLaunchTerms.SharedWorkerMode, command.DataRoot, drained, Activation },
                    new[] { vector[1], vector[2], vector[3], vector[4] });
                //◆ That worker is the recovery process's own child, so the vector above is this kick's launch
                //◆  and not another process of the same image.
                Assert.Equal(kicked.RecoveryPid, worker.Parent);
                Assert.True(worker.StartedImage, worker.Describe());
                //◆ It answered Drained, which only a worker whose passes actually completed inside the accepted
                //◆  budget can answer: an aborted pass leaves its census untrusted and never certifies quiet.
                //◇ Exit 0 is the whole answer here because this empty root reaches no execution at all, so no
                //◇ reconcile discloses owed record-course custody; a worker that reached one answers 1 instead,
                //◇ which is this product's ordinary healthy answer and is asserted as such in the case below.
                Assert.True(worker.ExitCode == 0, worker.Describe());
                //◆ And its life was governed by that documented idle default, not by the pass budget: the
                //◆  observed span between its own birth and its own end is many multiples of the budget.
                double lingered = (worker.Exited.Value - worker.Created.Value).TotalMilliseconds;
                Assert.True(lingered >= LingeredMs, "the kicked worker lived " + Milliseconds(lingered)
                    + " ms, so its life was not the documented " + IdleDefaultMs + " ms idle default but something"
                    + " nearer its " + PassBudgetMs + " ms pass budget: " + worker.Describe());
            });
        }

        //◆ Two shared-worker launches of the shipping entry over ONE root of this case's own making, differing
        //◆ in exactly one input: the accepted MEGA_RECONCILIATION_TIMEOUT_MS. Both receive the same frozen zero
        //◆ IDLE_MS, where the whole stopping rule is "stop on the first complete quiet census", so the lifetime
        //◆ variable is pinned and only the configured pass budget can move the outcome.
        //◆ The root holds this case's own bulk of ordinary folders, none carrying a Commands stream, so each is
        //◆ a healthy absence rather than work and one pass is one enumeration of the whole listing plus one
        //◆ probe per name; the dispatcher re-reads its cut before every native step of that enumeration.
        //◆ With a budget a traversal finishes inside, the worker completes one, certifies the root quiet and
        //◆ exits 0 in less time than one of those budgets alone allows. With the smallest value this setting
        //◆ admits, no traversal completes within the bound this case observes, the worker is therefore still
        //◆ running when its own owned Job is closed, and the folders it never reached stand exactly as they were.
        //◇ The small value's evidential status is comparative, not a platform guarantee: this case states no
        //◇ per-step timing floor and needs none. Development runs of this exact arrangement showed one
        //◇ traversal of these folders costing orders of magnitude more than that value, and a platform that
        //◇ ever finishes one inside it makes this Fact fail rather than be weakened or retried - a worker that
        //◇ stopped there would be a real finding about this arrangement, never a flaky result.
        //◇ The second launch's own timeout is a bounded observation and nothing more: it says that worker was
        //◇ still running at that bound, never that it would never stop; and the exit code after containment is
        //◇ the containment's own rather than a product answer, so neither is read as one.
        [Fact]
        public void RecoverAcceptedEvidence_BoundsOneDispatchPassByItsConfiguredBudget_WhenOnlyThatValueDecidesWhetherOneTraversalCompletes()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                for (int folder = 0; folder < BulkFolders; folder++)
                    Directory.CreateDirectory(Path.Combine(command.DataRoot, BulkFolderPrefix
                        + folder.ToString("D4", CultureInfo.InvariantCulture)));
                //◆ The arrangement this case actually established, read back before either launch, so a short
                //◆  or failed setup is never read as a result about a budget.
                string[] bulk = BulkFolderNames(command.DataRoot);
                Assert.Equal(BulkFolders, bulk.Length);

                string execution = "mega-" + Guid.NewGuid().ToString("N");
                const string Activation = "a1";

                Dictionary<string, string> fitting = command.CompleteEnvironment();
                fitting["MEGA_DISPATCH_WINDOW_ITEMS"] = BulkFolders.ToString(CultureInfo.InvariantCulture);
                fitting["MEGA_RECONCILIATION_TIMEOUT_MS"] = BulkPassBudgetMs.ToString(CultureInfo.InvariantCulture);
                CommandRun completed = command.Run(fitting, BulkCompletedBoundMs, "--mega-shared-worker",
                    command.DataRoot, execution, Activation, FrozenZeroIdle);
                Console.Error.WriteLine("fitting pass budget: " + completed.Describe());

                //◆ One window holds the whole listing, so this worker's first pass is its whole traversal: it
                //◆  completes one, nothing it reached is owed or untrusted, and the frozen zero idle bound then
                //◆  stops it at once. One process answers, so this launch kicked nothing and no second worker
                //◆  took any part of that traversal.
                Assert.True(completed.Launch.NormalCompletion && completed.Launch.SingleProcess,
                    completed.Describe());
                Assert.Equal(0, completed.Launch.ExitCode);
                //◆ And it stopped in less than one of its own pass budgets, so what stopped it was the
                //◆  completed quiet census and not that budget lapsing.
                Assert.True(completed.Launch.ElapsedMs < BulkPassBudgetMs, completed.Describe());

                Dictionary<string, string> spent = command.CompleteEnvironment();
                spent["MEGA_DISPATCH_WINDOW_ITEMS"] = BulkFolders.ToString(CultureInfo.InvariantCulture);
                spent["MEGA_RECONCILIATION_TIMEOUT_MS"] = SpentPassBudgetMs.ToString(CultureInfo.InvariantCulture);
                CommandRun observed = command.Run(spent, BulkObservedBoundMs, "--mega-shared-worker",
                    command.DataRoot, execution, Activation, FrozenZeroIdle);
                Console.Error.WriteLine("spent pass budget: " + observed.Describe());

                //◆ The same root, the same frozen zero idle bound and the same one-window traversal, and this
                //◆  worker was still running when its own bound passed: with the stopping rule pinned, the one
                //◆  changed input is what kept a census from completing.
                //◆ It ran that bound out rather than refusing at once, so the value was accepted by this mode
                //◆  and spent as a pass cut; a value this mode refuses exits 2 before any root is built.
                Assert.True(observed.Launch.TimedOut, observed.Describe());
                Assert.True(observed.Launch.SingleProcess, observed.Describe());
                Assert.True(observed.Launch.ElapsedMs >= BulkObservedBoundMs, observed.Describe());
                //◆ This case's own containment ended it and confirmed that end, so nothing of it outlived this
                //◆  observation.
                Assert.True(observed.Launch.CleanupConfirmed, observed.Describe());
                //◆ Preserved, not reclassified: every folder those lapsed passes never reached stands exactly
                //◆  as this case made it, by the same names in the same order.
                Assert.Equal(bulk, BulkFolderNames(command.DataRoot));
            });
        }

        //◆ The exact owned shared worker of this execution's own root is positively identified - image, mode
        //◆ position, subject root, pid and birth, all revalidated through the handle that ends it - and ended
        //◆ while one frame this execution produced is held open, with its break as the positive witness that a
        //◆ real native read was held. Before that death the record carries one accepted job with no progress row
        //◆ and no output at all, and the held frame is one of that job's own recorded inputs, so nothing encoded
        //◆ stood when the worker died.
        //◆ A separate real --mega-recover process then kicks one fresh worker, whose whole created cohort is
        //◆ observed: that replacement runtime completes the same retained job exactly once, its own identity row
        //◆ names the exact process this case watched, the original authored rows keep their admission
        //◆ identities, results and effect issuance, and no process of that cohort is a browser although the
        //◆ browser image stays configured and available to it. The promised frames are reclaimed only after the
        //◆ verified output stands.
        //◆ The qualified selected source then stays honest: the origin serves those exact bytes; the product's
        //◆ own published namespace, read offline as a data root, serves the same bytes yet answers
        //◆ AcceptanceUnknown rather than the origin's Published, so a valid copy is no origin release; and once
        //◆ the origin's own bytes are damaged in place the same read refuses with what it actually observed,
        //◆ writes nothing, leaves the record's accepted binding unchanged and still answers a healthy follow-up.
        //◆ Scope: the damaged source here is this recovery's own qualified output at its own origin. This case
        //◆ claims nothing about a damaged NEIGHBOUR execution met during the same pass, because an untrusted
        //◆ neighbour read keeps a worker sweeping by its own stated law, which cannot coexist with the clean
        //◆ observed completion this cohort is read for.
        //◇ An oplock break attributes no opener, so nothing here claims the held read happened inside the
        //◇ worker's own encode; "before any encoded output stands" is the record's own absence of progress and
        //◇ of any VideoOutput, which is what this case asserts.
        //◇ The no-replay claim rests on complete process accounting, not on an absence of sightings: the live
        //◇ phase's own member observation positively shows the pinned browser image through the very mechanism
        //◇ the recovery cohort is then read with, and Tool___RecoveryProcessAccounting establishes separately
        //◇ that a cohort with any unobserved member cannot support this claim at all.
        //◇ Expected values (rows, page, references, killed exit code, digests) are this case's own; the record
        //◇ is only observed and nothing is ever seeded.
        [Fact]
        public void RecoverAcceptedEvidence_CompletesInAReplacementRuntimeAndRefusesACorruptSelectedSource_WhenTheNamedWorkerDiesBeforeAnyEncodedOutputStands()
        {
            var runnerCase = new StockRunnerCase();
            //◆ The watch's own request, report and child output belong beside this case's other diagnostics, in
            //◆  the one retained root this case owns, which is the folder its own NewFile names.
            string caseRoot = Path.GetDirectoryName(runnerCase.NewFile("recovery-watch-root"));
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            live["MEGA_EVIDENCE_SETTINGS"] = RequiredFailureVideo(runnerCase);
            string held = runnerCase.NewFile("recover-held-payload-report.txt");

            SlimRun run = runnerCase.Run(live,
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", Attempt, "", "ra-invocation-1", Run, Test, "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                //◆ The live cohort is listed while this execution's own session actually holds a browser, so the
                //◆  member observation below is a positive sighting of the pinned image, not a configured hope.
                StockRunnerCase.Step("observe"),
                //◆ Armed on the established session and immediately before the failing row, so the newest
                //◆  already-produced frame lies inside that row's own failure window by its age rather than by
                //◆  winning a race with the window's end.
                StockRunnerCase.Step("hold-payload", held, Run, Test, Attempt),
                //◆ A real continued failure: this page's #greeting text is "Hello Mega", so the expectation is
                //◆  authored wrong on purpose and the FailureVideo its class names is owed.
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup, "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("interrupt-held-worker", held),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            //◆ Eight Slim steps answer; observe, hold-payload and interrupt-held-worker are driver actions.
            Assert.Equal(8, run.Answers.Length);
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution)
                || execution.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
            Assert.StartsWith("Passed: ", run.Answers[3]);
            //◆ The verification really failed rather than being refused, expired or left unestablished.
            Assert.StartsWith(SlimException, run.Answers[4]);
            Assert.Contains("Failed", run.Answers[4]);
            Assert.StartsWith("Passed: ", run.Answers[5]);
            Assert.StartsWith("Released: Failed", run.Answers[6]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            //◆ The positive browser sighting: this run's own listed Job members include the pinned image, so a
            //◆  browser effect of this product is visible to a member listing on this host.
            Assert.NotEmpty(run.Observations);
            Assert.Contains(run.Observations[0].Members,
                member => string.Equals(member.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase));

            //◆ A real native open was held on a frame this exact execution produced, and exactly one owned
            //◆  worker was ended by its revalidated identity with its own observed exit. "break none" and
            //◆  "interrupted none" are refusals to claim a loss and fail here.
            string[] phases = Phases(held);
            string heldFrame = HeldFrame(SinglePhase(phases, "held "), runnerCase.DataRoot, execution);
            Assert.Contains("break observed", phases);
            string interrupted = SinglePhase(phases, "interrupted ");
            Assert.False(interrupted.StartsWith("interrupted none", StringComparison.Ordinal), interrupted);
            ProcessPin killed = Ended(interrupted);
            Assert.Equal("interrupted-exit " + KilledExitCode.ToString(CultureInfo.InvariantCulture),
                SinglePhase(phases, "interrupted-exit "));

            Dictionary<string, string> read = Reading(runnerCase);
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
                //◆ Nothing encoded stood when this worker died: no progress row of any standing was appended
                //◆  for the accepted job, and no video output is indexed at all.
                Assert.Equal(JsonValueKind.Null, entry.GetProperty("progress").ValueKind);
                jobId = entry.GetProperty("job").GetProperty("jobId").GetString();
                Assert.False(string.IsNullOrEmpty(jobId));
                Assert.Equal(0, Roles(answer, "VideoOutput").Count);
                authoredRows = AuthoredRows(answer);
                //◆ The held frame is a source of exactly this accepted job, by the record's own window
                //◆  membership, so the death happened over this job's own promised inputs.
                HeldInput(answer, entry.GetProperty("job"), heldFrame);
                //◆ The killed worker's own identity row already stands publicly, written by that worker
                //◆  itself: the exact pid and birth this case ended, in the worker role.
                JsonElement identity = OwnIdentity(answer, killed, WorkerRole);
                killedIdentity = identity.GetProperty("identity").GetString();
                killedParticipant = identity.GetProperty("participant").GetRawText();
                killedObserved = identity.GetProperty("observed").GetRawText();
                //◆ And nothing has answered about that loss yet, so the later read observes a real transition.
                Assert.Empty(About(answer, killed));
            }
            //◆ The retained source the recovery must read outlived its own worker.
            Assert.True(File.Exists(heldFrame), "the held promised frame did not outlive the killed worker: "
                + heldFrame);

            //◆ The fresh-process recovery route: one real --mega-recover for exactly this binding, in its own
            //◆  watched Job, under this case's ordinary profile with the browser image still configured and
            //◆  available. No manual job request, no seeded fact and no second live execution is used.
            Dictionary<string, string> recovering = runnerCase.CompleteEnvironment();
            WatchedRecovery recovered = RecoveryWatchLaunch.Run(caseRoot, recovering, RecoveryWatchMs,
                "--mega-recover", execution, activation);
            Console.Error.WriteLine("replacement recovery: " + recovered.Describe());

            //◇ As above, the complete-accounting claim belongs to the calibrated console-attached launcher of
            //◇ the local command route, so a windowless composition is refused rather than counted.
            Assert.True(recovered.Launch.LauncherConsoleAttached, recovered.Describe());
            Assert.True(recovered.Launch.NormalCompletion, recovered.Describe());
            Assert.Equal(RecoveryWatch.Settled, recovered.Launch.ExitCode);
            Assert.True(recovered.RecoveryExitCode == 0, recovered.Describe());
            //◆ Every process this recovery created was observed with its own identity and exit facts, and the
            //◆  Job associated no other: only over such a cohort does the browser absence below mean anything.
            Assert.True(CompleteProcessObservation(recovered), recovered.Describe());
            WatchedMember replacement = SharedWorkerMember(recovered);
            string[] vector = replacement.Arguments();
            Assert.Equal(5, vector.Length);
            Assert.Equal(new[] { WorkerLaunchTerms.SharedWorkerMode, runnerCase.DataRoot, execution, activation },
                new[] { vector[1], vector[2], vector[3], vector[4] });
            Assert.Equal(recovered.RecoveryPid, replacement.Parent);
            //◆ One, not zero: a worker that reached any execution discloses its retained record course as owed
            //◆  custody until its own retirement observes both streams closed, which this product answers as 1.
            //◆  That answer reclassifies nothing and is this course's ordinary healthy ending, so the completion
            //◆  asserted below is read from the record and the output, never from an exit code of zero.
            Assert.True(replacement.ExitCode == 1, replacement.Describe());
            //◆ A replacement runtime, not a revived original: this exact pid and birth are not the ended ones.
            ProcessPin successor = new ProcessPin(replacement.Pid, replacement.Created.Value.Ticks);
            Assert.False(successor.Pid == killed.Pid && successor.CreatedTicks == killed.CreatedTicks,
                "the recovery ran in the very process this case ended: " + replacement.Describe());
            //◆ No browser effect was replayed: no member of that complete cohort is the pinned browser, by its
            //◆  own queried image or its own command line, and no process of the runtime image other than this
            //◆  one worker was created at all.
            Assert.DoesNotContain(recovered.Members, member => NamesBrowser(member));
            Assert.Single(recovered.Members.Where(member => member.StartedImage));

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
                //◆ The same original accepted job, completed once, with its own output: a replayed or
                //◆  duplicated attempt would carry a second job, completion or qualified artifact.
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
                Assert.Equal(VideoRules.Mp4V1RuleId,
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

                //◆ No browser effect was replayed in the record either: the original rows keep their own
                //◆  admission identities, standing results and effect issuance attempt.
                Assert.Equal(authoredRows, AuthoredRows(answer));
                //◆ The killed worker's own identity row survived the whole recovery exactly: same durable key,
                //◆  same participant and same first finding time as its own producer wrote them.
                JsonElement preserved = OwnIdentity(answer, killed, WorkerRole);
                Assert.Equal(killedIdentity, preserved.GetProperty("identity").GetString());
                Assert.Equal(killedParticipant, preserved.GetProperty("participant").GetRawText());
                Assert.Equal(killedObserved, preserved.GetProperty("observed").GetRawText());
                //◆ The later owner recorded its own identity, and it is the exact process this case watched:
                //◆  the output above was produced by that replacement runtime and by no other.
                OwnIdentity(answer, successor, WorkerRole);
                //◆ And it answered truthfully about the predecessor it replaced, with no invented cause.
                TruthfulLoss(answer, killed, WorkerRole);
            }

            //◆ The output is an actual file at its own execution-relative name, and the record's whole binding -
            //◆  length and digest both - is checked against those bytes rather than taken from the answer.
            string produced = Produced(runnerCase.DataRoot, execution, relativePath);
            byte[] bytes = File.ReadAllBytes(produced);
            Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture), recordedLength);
            string digest = Digest(bytes);
            Assert.True(string.Equals(digest, recordedSha256, StringComparison.OrdinalIgnoreCase),
                "the recorded digest " + recordedSha256 + " is not the SHA-256 " + digest + " of " + produced);
            //◆ A supported MediaFoundation output, by its own container signature rather than its name.
            Assert.True(bytes.Length > 12, "the encoded output is too small to carry a container: " + produced);
            Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));

            //◆ Reclamation follows the verified completion and nothing else: this execution's own promised
            //◆  frames, present while the job was still owed, are gone once that output stands.
            string frames = Path.Combine(runnerCase.DataRoot, execution.ToLowerInvariant(), "frames");
            Assert.False(File.Exists(heldFrame), "the held promised frame was not reclaimed: " + heldFrame);
            Assert.Empty(Directory.Exists(frames) ? Directory.GetFiles(frames, "frame-*.jpg") : new string[0]);

            //◆ The origin's own public readiness: the terminal is reached with nothing owed, and the original
            //◆  automation outcome is untouched by the later owner - the failure this script produced, still
            //◆  elected from this execution's own ending fact rather than from this case's owned teardown.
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

            //◆ The origin serves exactly those bytes for the recorded binding, whole-digest matched, into one
            //◆  fresh create-new destination: the selected source is readable before anything damages it.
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

            //◆ The product's own published namespace, read offline as a physical data root: its copied pair was
            //◆  taken at the finalized boundary, before the origin appended its publication reports, so this
            //◆  copy carries this execution's whole readable history and payload yet holds no acknowledgement of
            //◆  the origin's release. Its readiness is therefore unknown acceptance and never Published.
            Dictionary<string, string> offline = Reading(runnerCase);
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
            //◆ Valid, not released: the same recorded binding serves byte for byte from that copy too, so its
            //◆  refusal to claim the origin's release is about acceptance alone and not about damaged bytes.
            string offlinePath = runnerCase.NewFile("recovered-output-offline.mp4");
            using (JsonDocument document = EvidenceRead(runnerCase, offline, execution, activation, artifactId,
                representation, qualificationRule, recordedLength, recordedSha256, offlinePath, 0))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Read", answer.GetProperty("status").GetString());
                Assert.True(answer.GetProperty("wholeDigestMatched").GetBoolean());
            }
            Assert.Equal(bytes, File.ReadAllBytes(offlinePath));

            //◆ Now the origin's own selected source is damaged in place, keeping its exact length so only its
            //◆  content differs: the same qualified read must refuse with what it actually observed, publish
            //◆  nothing at all, and leave the accepted record binding exactly as its producer wrote it.
            byte[] damaged = (byte[])bytes.Clone();
            damaged[damaged.Length / 2] = (byte)(damaged[damaged.Length / 2] ^ 0xFF);
            File.WriteAllBytes(produced, damaged);
            string damagedDigest = Digest(damaged);
            //◆ The damage this case actually established: the file on disk still states the accepted length, so
            //◆  only its content differs and the refusal below is about content and not about a short file.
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
                //◆ No bytes were served and no destination was written, and what it observed is stated: the
                //◆  real length and the damaged file's own digest, never the accepted one echoed back.
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("byteCount").ValueKind);
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("output").GetProperty("writeStatus").ValueKind);
                JsonElement content = answer.GetProperty("content");
                Assert.Equal(recordedLength, content.GetProperty("length").GetString());
                Assert.True(string.Equals(damagedDigest, content.GetProperty("sha256").GetString(),
                    StringComparison.OrdinalIgnoreCase), content.GetRawText());
            }
            Assert.False(File.Exists(refusedPath), "a damaged source must never publish its destination");

            //◆ Healthy progress beside that refusal: the same root still answers for this execution, with the
            //◆  one completed job and the one indexed output whose accepted binding is unchanged.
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
        }

        //◆ Whether this watch observed every process its Job ever associated, each with its own established
        //◆  identity and exit: the root and the started recovery are the two the members never include, the
        //◆  membership did not move under the deciding observation, and no member is live, gone or unreadable.
        //◆  A cohort that fails this carries an unobserved process and can support no absence claim at all
        //◆  (Tool___RecoveryProcessAccounting's own calibration).
        private static bool CompleteProcessObservation(WatchedRecovery run)
        {
            return run.Launch.NormalCompletion && !run.Launch.MembershipChanged
                && run.Launch.TotalProcesses == run.Members.Length + 2
                && run.Members.All(member => member.Created.HasValue && member.Parent >= 0
                    && !string.IsNullOrEmpty(member.Image) && !string.IsNullOrEmpty(member.CommandLine)
                    && member.State == "exited" && member.ExitCode.HasValue && member.Exited.HasValue);
        }

        //◆ The one observed member whose own command line names the shared-worker mode at argument one, split
        //◆  by the standard Windows parser: a position compared whole, never text searched for the mode. Any
        //◆  other count is this cohort's own failure to hold exactly one kicked worker.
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

        //◆ Whether an observed member is the pinned browser, by its own queried image or by its command line's
        //◆  own naming of that image, so neither a renamed launcher nor a helper process is overlooked.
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

        //◆ This case's own bulk folders under that root, by its own name prefix and in ordinal order, so a
        //◆  producing owner's private dot namespace beside them is never counted as one of them.
        private static string[] BulkFolderNames(string dataRoot)
        {
            string[] found = Directory.GetDirectories(dataRoot, BulkFolderPrefix + "*");
            for (int at = 0; at < found.Length; at++) found[at] = Path.GetFileName(found[at]);
            Array.Sort(found, StringComparer.Ordinal);
            return found;
        }

        //◆ This case's own deployed settings plus a required FailureVideo for the class a failing
        //◆  VerifyProperty actually produces: AuthoredCommandRules classifies it ContinuationPermitted, whose
        //◆  own trigger class is ContinuedFailure. Every other term, the zero worker idle bound included, stays
        //◆  this profile's own.
        private static string RequiredFailureVideo(StockRunnerCase runnerCase)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            string path = runnerCase.NewFile("evidence-settings-recover-failure-video.txt");
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        //◆ The live profile plus the read-root allowances a review mode requires. The page allowances are this
        //◆  case's own: one complete page must hold the whole execution, so the cardinality claims are made on
        //◆  a page with no continuation rather than on a bounded slice.
        private static Dictionary<string, string> Reading(StockRunnerCase runnerCase)
        {
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            environment["MEGA_REVIEW_MAX_CONCURRENT_READS"] = "4";
            environment["MEGA_REVIEW_PAGE_ITEMS"] = "4096";
            environment["MEGA_REVIEW_PAGE_BYTES"] = "8388608";
            environment["MEGA_REVIEW_SOURCE_PAGE_FACTS"] = "2048";
            environment["MEGA_REVIEW_SOURCE_PAGE_BYTES"] = "65536";
            environment["MEGA_REVIEW_OUTPUT_BUFFER_BYTES"] = "65536";
            environment["MEGA_REVIEW_MAX_OUTPUT_BYTES"] = "33554432";
            return environment;
        }

        //◆ The activation this execution actually recorded, located by its execution alone through one public
        //◆  read; exactly one execution must answer for it.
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

        //◆ One rows read of exactly this execution's own binding, bounded by this case's own page allowance. No
        //◆  availability filter is applied: a rows read establishes availability Unknown for every artifact.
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

        //◆ One qualified payload read of exactly the recorded artifact and binding, into a create-new
        //◆  destination of this case's own, with a byte bound one past the accepted length so the whole file is
        //◆  the range asked for. The expected exit is the caller's own, so a refusal is read as one.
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

        //◆ One whole page: Found alone does not establish completeness, so a null continuation is required
        //◆  before anything below counts rows.
        private static void CompletePage(JsonElement answer)
        {
            Assert.Equal("Found", answer.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
        }

        //◆ The index entries of one role, in page order.
        private static List<JsonElement> Roles(JsonElement answer, string role)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in answer.GetProperty("index").EnumerateArray())
                if (entry.GetProperty("role").GetString() == role) found.Add(entry);
            return found;
        }

        //◆ The one indexed raw input that is this held file, carried by a window this job owns. The recorded
        //◆  relative path is "frames/<name>" (TemporaryFrames), so the name is the exact join; a held frame no
        //◆  window references would not appear here at all.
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

        //◆ Every Participant lifecycle row of this page, in page order. A participant row is a lifecycle fact,
        //◆  so it occupies the timeline entry's lifecycle slot and leaves its command slot null.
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
        //◆  creation FILETIME; no monotonic tick of any clock domain is read here.
        private static bool Names(JsonElement participant, ProcessPin pin)
        {
            if (participant.ValueKind == JsonValueKind.Null) return false;
            return participant.GetProperty("pid").GetInt32() == pin.Pid
                && participant.GetProperty("startTime").GetDateTimeOffset().UtcTicks == pin.CreatedTicks;
        }

        //◆ Every row that is an answer ABOUT that exact process rather than its own identity record, so an
        //◆  identity is never read as an observation of itself.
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

        //◆ The ONE row that is this exact process's own durable identity record: the identity observation of
        //◆  that pid and birth in its boundary's own role, inert by its own recorded shape and carrying no
        //◆  source, because an identity finding is not an exit.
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

        //◆ Inert by its own recorded shape: no command, effect, delivery or closure, so a participant row
        //◆  elects nothing and attributes no cause to the process it names. Its own participantId, its nested
        //◆  role and its boundary must agree, so one kind of process cannot be named in the shape of another.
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

        //◆ The ONE truthful answer this record holds about that exact process after its loss: either an
        //◆  observed exit carrying the occurrence the reading actually established, or a nonpresence carrying
        //◆  no occurrence at all. Those are the only two findings a reader may record.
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
                //◆ A nonpresence is knowledge, not an event: it carries no source, and this case infers no
                //◆  death instant, exit code or cause from it.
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
            //◆ One UTC clock on both sides: a recorded exit cannot precede the birth this case pinned through
            //◆  the handle that ended the process.
            Assert.True(opened.UtcTicks >= pin.CreatedTicks, "the recorded exit occurrence precedes the"
                + " process's own birth, so it is no occurrence of " + pin.Describe() + ": "
                + source.GetRawText());
        }

        //◆ The original authored rows exactly as this page presents them: each row's one admission identity,
        //◆  its standing result and its effect issuance shape, so a later read compares identities and shapes
        //◆  rather than result kinds alone. A second admission identity for a row is a replay whatever result
        //◆  it carries.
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

        //◆ The arrangement's own owned report, read whole after the child ended.
        private static string[] Phases(string path)
        {
            Assert.True(File.Exists(path), "the held-payload arrangement wrote no report: " + path);
            return File.ReadAllLines(path).Where(line => line.Length > 0).ToArray();
        }

        //◆ Exactly one line of that phase, so a repeated or missing phase is not read as the one answer.
        private static string SinglePhase(string[] phases, string prefix)
        {
            string[] matching = phases.Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            Assert.Single(matching);
            return matching[0];
        }

        //◆ The held frame, bound to this execution's own public identity: the arrangement reports the exact
        //◆  path and the execution folder it was found under, and both must be this execution's own frame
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

        //◆ The ended worker, named by an actual pid and birth, so no interruption is claimed from absence.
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

        //◆ An artifact's relative path is execution-relative by its producing contract, so it resolves under
        //◆  one root and that execution's own folder and nowhere else.
        private static string Produced(string root, string execution, string relativePath)
        {
            Assert.False(string.IsNullOrEmpty(relativePath));
            Assert.False(Path.IsPathRooted(relativePath), "an artifact path is relative: " + relativePath);
            string resolved = Path.Combine(root, execution.ToLowerInvariant(), relativePath.Replace('/', '\\'));
            Assert.True(File.Exists(resolved), "the execution-relative artifact names no file: " + resolved);
            return resolved;
        }

        //◆ The payload's own SHA-256 as lowercase hex, the exact form every producer of a content binding
        //◆  writes, computed here from the read bytes alone so a recorded digest is compared with the file.
        private static string Digest(byte[] bytes)
        {
            using (SHA256 hash = SHA256.Create())
                return string.Concat(hash.ComputeHash(bytes)
                    .Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }

        //◆ One exact OS process identity this case pinned itself: its pid and its creation instant as UTC
        //◆  ticks, which is the same basis a recorded ParticipantIdentity carries in StartTime.UtcTicks, so
        //◆  every comparison is exact rather than a tolerance.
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
