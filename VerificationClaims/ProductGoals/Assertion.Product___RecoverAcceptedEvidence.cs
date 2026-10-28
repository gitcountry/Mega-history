// ◆ Product cases for RecoverAcceptedEvidence: the named runtime killed before encoding and completed by exact
//   recovery, the shipping shared-worker start, and the recovery kick's native worker launch, all through the EXE.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class RecoverAcceptedEvidenceProductTest
    {
        private const string WorkerMode = "--mega-shared-worker";
        private const int RefusalBoundMs = 30000;
        // [Constraint] An absent kicked binding selects the 60000-ms operational linger, so a healthy worker runs at
        //   least that long before its final census and exit.
        private const int WorkerBoundMs = 240000;

        // [Constraint] The recovery watch's bound: the worker reconciles, encodes, seals and publishes one short job.
        private const int RecoveryBoundMs = 300000;
        private const int ReadBoundMs = 180000;

        // [Constraint] C14 over the shipping path: the stock FitSharp runner drives the pinned fixture, whose private
        //   host (the named runtime) runs an owned Chrome session under evidence terms that request FailureVideo for
        //   the failure classes. One verification fails, so the host accepts its failure window as retained-video work.
        //   The case then kills that exact host (its pid and creation time, observed in the Job) before any encode, and
        //   the host's owned Job ends its Chrome with it.
        // [Constraint] After the driver/runner owners drain, one independent exact native query fixes this course's
        //   physical branch before recovery: valid87/different birth means NotPresent; same birth needs signalled
        //   exit with known UTC/code, then the fixture retains that own query pin through the product finding.
        //   Alive/unknown refuses. No sleep/retry or product-output choice; only the branch actually selected can
        //   establish its shipping coverage. The other branch remains owed. Both keep the host-killed scenario.
        // [Constraint] Validated pre-encoding boundary: after the kill and before recovery, the shipping rows read is
        //   not final and holds exactly one job, of the failed verification's ContinuedFailure trigger, Pending with
        //   no output. The work was accepted and nothing encoded it.
        // [Constraint] Replacement runtime: the operator's exact recovery (the shipping EXE in recovery mode under the
        //   recovery-watch Job root) kicks the shared worker, which reconciles as the later writer, encodes the job,
        //   seals and publishes.
        // [Constraint] Oracle:
        //   - the final wait reads Published. That needs the bound handoff, and the later writer binds it only after
        //     it recorded its recovered Cleanup Observed (an Unknown one stops its attempt owed). So the participants
        //     that ended with the killed host were established absent, never left Unknown;
        //   - the sealed rows hold that job Completed with a verified output and exactly the three authored commands;
        //   - the spine carries a terminal;
        //   - the recovery Job ran the worker to exit 0 and never a Chrome process: recovery replays no browser
        //     effect;
        //   - a repeated exact recovery is admitted, its worker exits 0 without a Chrome process, and the sealed
        //     rows and final overview read back byte for byte unchanged: nothing is replayed or appended.
        [Fact]
        public void RecoverAcceptedEvidence_CompletesInReplacementRuntime_WhenNamedRuntimeKilledBeforeEncoding()
        {
            _ = nameof(global::Mega.TestExecution.Runs_RuntimeCommands.RuntimeHostComposition.CreateLiveHost);
            var live = new StockRunnerCase();
            var terms = new List<string>(StockRunnerCase.EvidenceSettings.Where(line => line != "end"));
            terms.Add("obligation=FailureVideo,Required,ContinuedFailure");
            terms.Add("obligation=FailureVideo,Required,BlockingFailure");
            terms.Add("obligation=FailureVideo,Required,ContinuationThreshold");
            terms.Add("end");
            File.WriteAllText(live.SettingsFile, string.Join("\n", terms) + "\n", new UTF8Encoding(false));

            SlimRun run = live.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "attempt-K", "", "invocation-K", "runner-K", "script-K", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Recovery", "1", "Session", "SetOperationTimeout", "\t3000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Recovery", "2", "Session", "EstablishSession", live.Page),
                StockRunnerCase.Step("pause", "2000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Recovery", "3", "Session", "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                StockRunnerCase.Step("pause", "3000"),
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("kill-host", ShippingRuntimeCommand.ExecutablePath),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(run.Transport == null && run.RunnerExit == "0" && run.Drained, run.Describe());
            Assert.Equal("OK", run.Answers[0]);
            Assert.StartsWith("Passed: ", run.Answers[3]);
            Assert.DoesNotContain("Released", run.Answers[5]);
            SlimMember host = run.Observations.Single().Members.Single(m => string.Equals(m.Image, ShippingRuntimeCommand.ExecutablePath, StringComparison.OrdinalIgnoreCase));
            Assert.True(run.Killed != null && run.Killed.Refusal == null && run.Killed.Pid == host.Pid && run.Killed.CreatedTicks == host.CreatedTicks && run.Killed.ExitCode == 9, run.Describe());
            Exception primary = null;
            var failures = new List<Exception>();
            var physical = SlimSteps.ClosedIdentityWitness.Read(host.Pid, host.CreatedTicks);
            try
            {
                string branch = physical.Refusal != null ? "Unknown" : physical.IsAbsent ? "NotPresent" : "Exited";
                string witness = "branch=" + branch + "\npid=" + host.Pid.ToString(CultureInfo.InvariantCulture) +
                    "\nbirth=" + host.CreatedTicks.ToString(CultureInfo.InvariantCulture) + "\nwitness=" + physical.Describe() +
                    "\nNotPresent shipping coverage=" + (physical.Refusal == null && physical.IsAbsent ? "selected; assertion pending" : "OWED; branch not selected") + "\n";
                File.WriteAllText(live.NewFile("host-physical-witness.txt"), witness, new UTF8Encoding(false));
                Console.Error.WriteLine("host physical witness: " + witness.Replace("\n", "; "));
                Assert.True(physical.Refusal == null, "the host physical prerequisite was not established: " + physical.Describe());
                string expectedObservation = physical.IsAbsent ? "ProcessNotPresent" : "ProcessExitObserved";
                if (!physical.IsAbsent) Assert.Equal((uint?)9, physical.ExitCode);

                LocatedExecution execution = live.Locate().ByReferences("run runner-K, test script-K, attempt attempt-K");
                Assert.True(execution != null && run.Answers[1] == "Mega " + execution.ExecutionId, run.Describe());
                CommandRun before = live.Command("--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                string[] pending = before.Output.Split(new[] { "\r\n" }, StringSplitOptions.None).Where(l => l.StartsWith("job ", StringComparison.Ordinal)).ToArray();
                AssertCompleted(before);
                Assert.True(before.Output.Contains("final: false") && pending.Length == 1 && pending[0].EndsWith(" ContinuedFailure Pending output none", StringComparison.Ordinal), before.Describe());
                TimelineLifecycle association = HostProcess(before.Output, execution.ExecutionId, host.Pid, host.CreatedTicks, "ProcessIdentityObserved");

                // [Constraint] The recovery and every later read run under one publication root short enough for the
                //   publication owner's staging paths. The live host published nothing; its root stays the case's own.
                string publication = live.NewRetainedPublicationRoot();
                Dictionary<string, string> recovering = live.CompleteEnvironment();
                recovering["MEGA_PUBLICATION_ROOT"] = publication;
                ShippingRuntimeCommand.WithRoots("reads", reads =>
                {
                    WatchedRecovery recovery = RecoveryWatchLaunch.Run(live.NewFile(""), recovering, RecoveryBoundMs, "--mega-recover", execution.ExecutionId, execution.ActivationId);
                    Assert.True(recovery.Launch.NormalCompletion && recovery.Launch.ExitCode == RecoveryWatch.Settled && recovery.RecoveryExitCode == 0, recovery.Describe());
                    Assert.Contains("mega: kick retired: finished attempts 1; last attempt disposition Launched, creation Created", recovery.Output);
                    WatchedMember worker = recovery.Members.Single(m => m.StartedImage);
                    Assert.True(worker.Parent == recovery.RecoveryPid && worker.ExitCode == 0, recovery.Describe());
                    Assert.True(CompleteProcessObservation(recovery), recovery.Describe());
                    Assert.DoesNotContain(recovery.Members, m => string.Equals(m.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase));

                    string report = live.NewFile("final-wait.txt");
                    CommandRun wait = reads.Run(recovering, ReadBoundMs, "--mega-final-wait", "--report-file", report, "--execution", execution.ExecutionId, execution.ActivationId, "--timeout-seconds", "120", "--poll-ms", "500");
                    string waited = File.Exists(report) ? File.ReadAllText(report) : "(no report)";
                    Assert.True(wait.Launch.NormalCompletion && wait.Launch.ExitCode == 0 && waited.Contains("readiness: Published"), wait.Describe() + " report: " + waited);
                    CommandRun rows = reads.Run(recovering, ReadBoundMs, "--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                    AssertCompleted(rows);
                    string[] lines = rows.Output.Split(new[] { "\r\n" }, StringSplitOptions.None);
                    Assert.Equal(3, lines.Count(l => l.StartsWith("timeline command ", StringComparison.Ordinal)));
                    // [Constraint] The expectation was fixed by the independent witness before recovery, never by rows.
                    TimelineLifecycle found = HostProcess(rows.Output, execution.ExecutionId, host.Pid, host.CreatedTicks, expectedObservation);
                    string[] source = found.Fact["source"].TimeFields;
                    Assert.Equal("false", source[1]);
                    if (physical.IsAbsent) Assert.Equal("Unavailable", source[4]);
                    else
                    {
                        Assert.Equal("Observed", source[4]);
                        Assert.Equal("Interval", source[7]);
                        long lower = DateTimeOffset.ParseExact(source[5], "yyyy-MM-dd\\THH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture).UtcTicks;
                        long upper = DateTimeOffset.ParseExact(source[6], "yyyy-MM-dd\\THH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture).UtcTicks;
                        Assert.Equal(physical.ExitUtcTicks, lower);
                        Assert.True(upper > lower);
                    }
                    Assert.Equal(association.Line, TimelineText.Lifecycles(rows.Output).Single(f => f.Identity == association.Identity).Line);
                    Assert.Contains(lines, l => l.StartsWith("job ", StringComparison.Ordinal) && l.Contains(" Completed output ") && !l.EndsWith(" output none", StringComparison.Ordinal));
                    CommandRun overview = reads.Run(recovering, ReadBoundMs, "--mega-review", "overview", "--execution", execution.ExecutionId, execution.ActivationId);
                    AssertCompleted(overview);
                    Assert.Contains("final: true", overview.Output);
                    Assert.Contains("spine: execution " + execution.ExecutionId + ", references ", overview.Output);
                    Assert.DoesNotContain(", terminal none,", overview.Output);

                    WatchedRecovery again = RecoveryWatchLaunch.Run(live.NewFile(""), recovering, RecoveryBoundMs, "--mega-recover", execution.ExecutionId, execution.ActivationId);
                    Assert.True(again.Launch.NormalCompletion && again.Launch.ExitCode == RecoveryWatch.Settled && again.RecoveryExitCode == 0, again.Describe());
                    WatchedMember repeated = again.Members.Single(m => m.StartedImage);
                    Assert.True(repeated.Parent == again.RecoveryPid && repeated.ExitCode == 0, again.Describe());
                    Assert.True(CompleteProcessObservation(again), again.Describe());
                    Assert.DoesNotContain(again.Members, m => string.Equals(m.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase));
                    CommandRun repeatedRows = reads.Run(recovering, ReadBoundMs, "--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                    AssertCompleted(repeatedRows);
                    Assert.Equal(rows.Output, repeatedRows.Output);
                    CommandRun repeatedOverview = reads.Run(recovering, ReadBoundMs, "--mega-review", "overview", "--execution", execution.ExecutionId, execution.ActivationId);
                    AssertCompleted(repeatedOverview);
                    Assert.Equal(overview.Output, repeatedOverview.Output);
                });
            }
            catch (Exception failure) { primary = failure; }
            // [Constraint] The fixture pin closes after every assertion/setup path; preserve its release error with
            //   the original failure. An absent witness owns no pin; neither disposal nor own drain claims absence.
            try { physical.Dispose(); } catch (Exception failure) { failures.Add(failure); }
            if (primary != null) failures.Insert(0, primary);
            if (failures.Count != 0) throw new AggregateException("host recovery course or physical-witness cleanup failed", failures);
        }

        // [Constraint] Managed fixture boundary control only: malformed input must not turn OpenProcess error87 into
        //   a known-absence claim or supply an exit. These arguments stop before a native query; no physical branch,
        //   product principal or shipping coverage is established by this control.
        [Fact]
        public void ClosedHostWitnessControl_RefusesMalformedIdentity_WithoutClaimingAbsenceOrExit()
        {
            var inputs = new[]
            {
                new KeyValuePair<int, long>(0, 639288202508091145L),
                new KeyValuePair<int, long>(-1, 639288202508091145L),
                new KeyValuePair<int, long>(1, 0),
                new KeyValuePair<int, long>(1, long.MaxValue),
            };
            foreach (var input in inputs)
                using (var witness = SlimSteps.ClosedIdentityWitness.Read(input.Key, input.Value))
                {
                    Assert.NotNull(witness.Refusal);
                    Assert.False(witness.IsAbsent);
                    Assert.Null(witness.ExitCode);
                    Assert.Equal(0, witness.ExitUtcTicks);
                }
        }

        private static TimelineLifecycle HostProcess(string rows, string execution, int pid, long birth, string observation)
        {
            TimelineLifecycle[] facts = TimelineText.Lifecycles(rows).ToArray();
            Assert.DoesNotContain(facts, f => f.Kind == "Participant" && !f.Fact["participant"].IsNone &&
                f.Fact["participant"]["pid"].Value == pid.ToString(CultureInfo.InvariantCulture) &&
                long.Parse(f.Fact["participant"]["start-ticks"].Value, CultureInfo.InvariantCulture) -
                long.Parse(f.Fact["participant"]["start-offset-ticks"].Value, CultureInfo.InvariantCulture) == birth);
            TimelineLifecycle found = Assert.Single(facts.Where(f => f.Kind == "BoundaryObservation" &&
                f.Fact["boundary"].Value == "RuntimeHost" && f.Fact["observation"].Value == observation &&
                !f.Fact["participant"].IsNone && f.Fact["participant"]["pid"].Value == pid.ToString(CultureInfo.InvariantCulture)));
            TimelineNode process = found.Fact["participant"];
            Assert.Equal(birth, long.Parse(process["start-ticks"].Value, CultureInfo.InvariantCulture) - long.Parse(process["start-offset-ticks"].Value, CultureInfo.InvariantCulture));
            Assert.Equal("RuntimeHost", process["role"].Value);
            Assert.Equal("None", found.Fact["effect"].Value);
            Assert.Equal("None", found.Fact["delivery"].Value);
            Assert.Equal("None", found.Fact["closure-scope"].Value);
            Assert.True(found.Fact["participant-id"].IsNone && found.Fact["command"].IsNone && found.Fact["authority-end"].IsNone);
            Assert.Equal(ValueDigest.Of(ImmutableArray.Create(execution.ToLowerInvariant(), "process-observation", "RuntimeHost",
                pid.ToString(CultureInfo.InvariantCulture), birth.ToString(CultureInfo.InvariantCulture), observation)), found.Identity);
            Assert.Equal(9, found.Observed.TimeFields.Length);
            Assert.Equal(9, found.Fact["source"].TimeFields.Length);
            if (observation != "ProcessIdentityObserved")
            {
                Assert.Equal(found.Observed.TimeFields[0], found.Fact["source"].TimeFields[0]);
                Assert.Equal(found.Observed.TimeFields[3], found.Fact["source"].TimeFields[3]);
            }
            return found;
        }

        // [Constraint] Cumulative Job creation accounting includes even children which ended before the watch's first
        //   listing. Every creation must be accounted by the watch, the started root, or a fully identified member.
        //   Unknown/missed members cannot substantiate a no-browser-replay claim; command output never replaces exit.
        private static bool CompleteProcessObservation(WatchedRecovery run)
        {
            return run.Launch.NormalCompletion && !run.Launch.MembershipChanged &&
                run.Launch.TotalProcesses == run.Members.Length + 2 &&
                run.Members.All(m => m.Created.HasValue && m.Parent >= 0 && !string.IsNullOrEmpty(m.Image) && !string.IsNullOrEmpty(m.CommandLine) &&
                    m.State == "exited" && m.ExitCode.HasValue && m.Exited.HasValue);
        }

        private static void AssertCompleted(CommandRun run)
        {
            Assert.True(run.Launch.NormalCompletion && !run.Launch.MembershipChanged && run.Launch.ExitCode == 0, run.Describe());
        }

        // [Constraint] The inner ordinary command must end before its parent ends, hence before RecoveryWatch begins
        //   listing. The generic Job still counts it. This actual missed-child challenge makes incomplete process
        //   observation explicit, while the old absence-of-Chrome-in-observed-arguments condition remains true.
        //   Both command images are explicit; the child's echo establishes its body ran without relying on PATH.
        [Fact]
        public void RecoveryWatch_MissedShortLivedChildCannotProveNoReplay_EvenWhenObservedArgumentsNameNoBrowser()
        {
            ShippingRuntimeCommand.WithRoots("watch-calibration", command =>
            {
                string image = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "System32", "cmd.exe");
                WatchedRecovery watched = RecoveryWatchLaunch.RunImage(command.Root, command.CompleteEnvironment(), RefusalBoundMs,
                    image, "/d", "/c", image, "/d", "/c", "echo", "mega-recovery-missed-child");
                Console.Error.WriteLine("missed-child calibration: " + watched.Describe());
                Assert.True(watched.Launch.NormalCompletion && watched.Launch.ExitCode == RecoveryWatch.Settled && watched.RecoveryExitCode == 0, watched.Describe());
                Assert.Contains("mega-recovery-missed-child", watched.Output);
                Assert.DoesNotContain(watched.Members, m => m.CommandLine != null && m.CommandLine.IndexOf(PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase) >= 0);
                Assert.True(watched.Launch.TotalProcesses > watched.Members.Length + 2, watched.Describe());
                Assert.False(CompleteProcessObservation(watched), watched.Describe());
            });
        }

        // [Constraint] shared-worker startup over the actual executable with a literal vector whose root holds a space.
        //   The vector crosses this Setup's standard argument quoting, not the kick's formatter or the process owner's
        //   native quoting (carried by RecoverAcceptedEvidenceLaunchObligationsProductTest). The layout/refusal rule is
        //   WorkerLaunchTerms'. RunDispatchRequest.Kicked is observed through its effects: the configured root's
        //   dispatch exclusion child appears and the absent kicked binding selects the disclosed operational linger.
        [Fact]
        public void RecoverAcceptedEvidence_StartsTheSharedWorker_ForTheExactKickedVector()
        {
            ShippingRuntimeCommand.WithRoots("mega data\\root", command =>
            {
                Assert.Contains(" ", command.DataRoot);
                CommandRun run = command.Run(command.CompleteEnvironment(), WorkerBoundMs, WorkerMode, command.DataRoot, "execution-1", "activation-1");
                AssertIdleWorker(run, command);
            });
        }

        [Fact]
        public void RecoverAcceptedEvidence_RefusesTheSharedWorkerStart_WhenTheVectorIsMalformed()
        {
            ShippingRuntimeCommand.WithRoots("mega data\\root", command =>
            {
                Dictionary<string, string> environment = command.CompleteEnvironment();
                string root = command.DataRoot;
                AssertRefused(command, environment, "exactly the mode", WorkerMode, root, "execution-1");
                AssertRefused(command, environment, "exactly the mode", WorkerMode, root, "execution-1", "activation-1", "extra");
                AssertRefused(command, environment, "nonempty", WorkerMode, "", "execution-1", "activation-1");
                AssertRefused(command, environment, "nonempty", WorkerMode, root, "", "activation-1");
                AssertRefused(command, environment, "nonempty", WorkerMode, root, "execution-1", "");
                AssertRefused(command, environment, "unknown mode", "--mega-shared-workers", root, "execution-1", "activation-1");
                AssertRefused(command, environment, "root differs", WorkerMode, root.ToUpperInvariant() == root ? root.ToLowerInvariant() : root.ToUpperInvariant(), "execution-1", "activation-1");
                AssertRefused(command, environment, "root differs", WorkerMode, root + "\\", "execution-1", "activation-1");
                AssertRefused(command, environment, "root differs", WorkerMode, Path.Combine(command.Root, "other"), "execution-1", "activation-1");
                // [Constraint] No fallback dispatch ran: the healthy worker's dispatch exclusion child is absent.
                Assert.False(Directory.Exists(Path.Combine(command.DataRoot, ".dispatch-exclusion")));
            });
        }

        // [Constraint] Observable at the shipping boundary: a missing or non-positive-finite budget refuses startup and
        //   a configured one starts the worker. That the configured value reaches every reconciliation attempt
        //   unchanged
        //   has no shipping observable; it is the dispatch owner's (WorkDispatchBoxTest's two-budget case and
        //   DispatchLoop's unit case), over the Entry's unchanged forwarding into RunDispatchRequest.
        [Fact]
        public void RecoverAcceptedEvidence_TakesTheReconciliationBudget_FromTheWorkersTypedConfiguration()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                Dictionary<string, string> absent = command.CompleteEnvironment();
                absent.Remove("MEGA_RECONCILIATION_TIMEOUT_MS");
                AssertRefused(command, absent, "MEGA_RECONCILIATION_TIMEOUT_MS is missing", WorkerMode, command.DataRoot, "execution-1", "activation-1");
                foreach (string budget in new[] { "0", "-1", "infinite", "922337203685478" })
                {
                    Dictionary<string, string> malformed = command.CompleteEnvironment();
                    malformed["MEGA_RECONCILIATION_TIMEOUT_MS"] = budget;
                    AssertRefused(command, malformed, "MEGA_RECONCILIATION_TIMEOUT_MS is not a positive finite", WorkerMode, command.DataRoot, "execution-1", "activation-1");
                }
                Assert.False(Directory.Exists(Path.Combine(command.DataRoot, ".dispatch-exclusion")));
                Dictionary<string, string> configured = command.CompleteEnvironment();
                configured["MEGA_RECONCILIATION_TIMEOUT_MS"] = "7000";
                configured.Remove("MEGA_RUNTIME_EXECUTABLE");
                configured["MEGA_WORKER_LAUNCH_TIMEOUT_MS"] = "ignored malformed setting";
                AssertIdleWorker(command.Run(configured, WorkerBoundMs, WorkerMode, command.DataRoot, "execution-2", "activation-2"), command);
            });
        }

        private static void AssertIdleWorker(CommandRun run, ShippingRuntimeCommand command)
        {
            Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess && run.Launch.ExitCode == 0, run.Describe());
            Assert.DoesNotContain("mega: refused:", run.Output);
            Assert.Contains("worker linger 60000 ms, origin OperationalDefault", run.Output);
            Assert.Contains("dispatch ended Idle", run.Output);
            Assert.True(run.Launch.ElapsedMs >= 60000, run.Describe());
            Assert.True(Directory.Exists(Path.Combine(command.DataRoot, ".dispatch-exclusion")), run.Describe());
        }

        private static void AssertRefused(ShippingRuntimeCommand command, IDictionary<string, string> environment, string reason, params string[] arguments)
        {
            CommandRun run = command.Run(environment, RefusalBoundMs, arguments);
            Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess && run.Launch.ExitCode == 2, "[" + string.Join("|", arguments) + "] " + run.Describe());
            Assert.True(run.Output.Contains("mega: refused:") && run.Output.Contains(reason), "[" + string.Join("|", arguments) + "] expected " + reason + ": " + run.Describe());
        }
    }

    // [Constraint] The shipping obligation of the kick's worker launch, over the actual executable in recovery mode; a
    //   direct Setup-launched worker does not prove it.
    public sealed class RecoverAcceptedEvidenceLaunchObligationsProductTest
    {
        private const string RecoverMode = "--mega-recover";
        private const string WorkerMode = "--mega-shared-worker";
        // [Constraint] An absent kicked record selects the 60000-ms operational linger, so the kicked worker runs at
        //   least that long before its final census and exit.
        private const int WatchBoundMs = 200000;

        // [Constraint] Shipping and I1 intent over the actual executable and the process owner's native quoting,
        //   with literal expected vectors, never ones generated by the kick's formatter; the SO kick's substitute Fact
        //   is not this proof. The layout and refusal rule are WorkerLaunchTerms'.
        // [Constraint] The literal vector [--mega-shared-worker, <case root>\mega data\root, execution-1,
        //   activation-1] (a root with a space) is the expectation. Recovery runs as a child of the recovery-watch Job
        //   root, so the worker its kick launches is a member of the same owned Job and is observed to its end, never
        //   ended by the case. Observed: recovery's admitted kick and its launched, created attempt; exactly one worker
        //   started by recovery from the configured image, whose raw command line splits to exactly that vector; its
        //   exit 0 (a refused vector exits 2) after the absent binding's operational linger; the dispatch exclusion
        //   child; and the kicked-first reconciliation's acquisition of execution-1, whose directory segment under the
        //   data root (ExecutionBinding's rule) is the only execution folder there: an absent record is never
        //   census-selected, so only the kicked binding reaches the authority.
        //   The activation id has no durable effect for an absent record; its arrival is observed in the vector only.
        [Fact]
        public void RecoverAcceptedEvidence_RoundTripsTheLiteralKickedVector_ThroughTheNativeKickWorkerLaunch()
        {
            _ = nameof(global::Mega.TestExecution.Runs_RuntimeCommands.RuntimeHostComposition.CreateRecovery);
            ShippingRuntimeCommand.WithRoots("mega data\\root", command =>
            {
                string[] expected = { WorkerMode, Path.Combine(command.Root, "mega data", "root"), "execution-1", "activation-1" };
                Assert.Contains(" ", expected[1]);
                WatchedRecovery run = RecoveryWatchLaunch.Run(command.Root, command.CompleteEnvironment(), WatchBoundMs, RecoverMode, "execution-1", "activation-1");

                Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == RecoveryWatch.Settled, run.Describe());
                Assert.True(run.RecoveryExitCode == 0, run.Describe());
                Assert.Contains("mega: recovery kick admission Enqueued", run.Output);
                Assert.Contains("mega: kick retired: finished attempts 1; last attempt disposition Launched, creation Created", run.Output);
                Assert.DoesNotContain("mega: refused:", run.Output);
                Assert.All(run.Members, member => Assert.True(member.State == "exited" || member.State == "gone", run.Describe()));
                WatchedMember[] workers = Array.FindAll(run.Members, member => member.StartedImage);
                Assert.True(workers.Length == 1 && workers[0].Parent == run.RecoveryPid, run.Describe());
                WatchedMember worker = workers[0];
                string[] vector = worker.Arguments();
                Assert.True(vector != null && vector.Length == 5, run.Describe());
                Assert.Equal(ShippingRuntimeCommand.ExecutablePath, vector[0], StringComparer.OrdinalIgnoreCase);
                Assert.Equal(expected, new ArraySegment<string>(vector, 1, 4));
                Assert.True(worker.ExitCode == 0, run.Describe());
                Assert.True(worker.Created.HasValue && worker.Exited.HasValue && (worker.Exited.Value - worker.Created.Value).TotalMilliseconds >= 60000, run.Describe());

                Assert.True(Directory.Exists(Path.Combine(command.DataRoot, ".dispatch-exclusion")), run.Describe());
                Assert.Equal(new[] { "execution-1" }, Array.FindAll(Array.ConvertAll(Directory.GetDirectories(command.DataRoot), Path.GetFileName), leaf => leaf[0] != '.'));
            });
        }
    }
}
