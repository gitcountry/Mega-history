//◆ Checks current native startup admission, refusal and final-report meaning.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: Native path admission avoids deleted private per-store path quotas.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class RuntimeCommandStartupProductTest
    {
        //◆ Mode-selected native inputs refuse before source work; healthy follow-up progresses. Final exits
        //◆ preserve0/1/2/3 distinctions.
        //◆ Each refusal names its own reason on standard error as one bounded line under the invalid-invocation
        //◆ category, while standard output stays empty, so a reader learns which boundary refused and why
        //◆ without any machine-readable answer changing; the healthy follow-up writes nothing to that stream.
        //◇ No arguments and an unknown reserved mode both fail RuntimeArguments.Parse itself, before any root,
        //◇ so this needs no Live/Review/Worker unit to actually run; nothing new appears under the data root.
        //◇ The unknown-mode case also carries the no-echo law: the refused flag is this case's own value, so its
        //◇ absence from the line is a real witness that no argument vector reaches the diagnostic.
        [Fact]
        public void RuntimeCommand_RefusesWithExit2BeforeAnyRoot_WhenTheModeOrItsArgumentsAreMalformed()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                const string UnknownMode = "--mega-unknown-mode";
                string[] before = Directory.GetFileSystemEntries(command.DataRoot, "*", SearchOption.AllDirectories);

                CommandRun noMode = command.Run(command.CompleteEnvironment(), 30000);
                Assert.True(noMode.Launch.NormalCompletion && noMode.Launch.SingleProcess, noMode.Describe());
                Assert.Equal(2, noMode.Launch.ExitCode);
                Assert.Equal("", noMode.Output);
                Assert.Equal("invalid invocation: no runtime mode was selected", noMode.Error.Trim());

                CommandRun unknownMode = command.Run(command.CompleteEnvironment(), 30000, UnknownMode);
                Assert.True(unknownMode.Launch.NormalCompletion && unknownMode.Launch.SingleProcess, unknownMode.Describe());
                Assert.Equal(2, unknownMode.Launch.ExitCode);
                Assert.Equal("", unknownMode.Output);
                Assert.Equal("invalid invocation: unknown reserved mode", unknownMode.Error.Trim());
                Assert.DoesNotContain(UnknownMode, unknownMode.Error, StringComparison.Ordinal);

                string[] after = Directory.GetFileSystemEntries(command.DataRoot, "*", SearchOption.AllDirectories);
                Assert.Equal(before, after);

                CommandRun healthy = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(healthy.Launch.NormalCompletion && healthy.Launch.SingleProcess, healthy.Describe());
                Assert.Equal(0, healthy.Launch.ExitCode);
                Assert.Contains("items: 0", healthy.Output);
                Assert.Equal("", healthy.Error);
            });
        }

        //◆ None of these is a deployment input any more: the runtime image and the evidence policy are derived
        //◆ from this program's own stage layout, and the other 24 are its own internal profile. Every one of the
        //◆ retired names is set here to a value that WOULD have been accepted-and-wrong or refused outright while
        //◆ it was read - a nonexistent image, a nonexistent policy file, zero and over-range numbers - and the
        //◆ recovery kick still starts, drains and exits 0. So no retired name is aliased, translated, honoured as
        //◆ a legacy override or reachable by any expert route: a stale deployment script cannot steer this
        //◆ program, and the one actually supplied input (the data root) is still what it runs on.
        //◇ The launched worker's own argument vector is asserted where that cohort is owned
        //◇ (RecoverAcceptedEvidence's real kick), so the derived value is proved there rather than twice.
        [Fact]
        public void RuntimeCommand_KicksRecoveryIgnoringEveryRetiredInput_NamingTheImageItAlreadyRuns()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                Dictionary<string, string> ignored = command.CompleteEnvironment();
                foreach (string retired in RetiredInputs)
                    Assert.False(ignored.ContainsKey(retired), retired + " is still part of a complete environment");
                ignored["MEGA_RUNTIME_EXECUTABLE"] = Path.Combine(command.Root, "no-such-build", "Mega.Other.exe");
                ignored["MEGA_EVIDENCE_SETTINGS"] = Path.Combine(command.Root, "no-such-policy.settings");
                //◆ Zero and past-range values: a reader would have refused these with exit 2 before any root, so
                //◆  a successful drain is positive evidence that nothing read them.
                foreach (string zeroed in new[] { "MEGA_RECONCILIATION_TIMEOUT_MS", "MEGA_RETIRE_ATTEMPT_TIMEOUT_MS",
                    "MEGA_RECORD_MAX_ROW_BYTES", "MEGA_DISPATCH_WINDOW_ITEMS", "MEGA_CHANNEL_MAX_FRAME_BYTES" })
                    ignored[zeroed] = "0";
                foreach (string past in new[] { "MEGA_REVIEW_PAGE_ITEMS", "MEGA_REVIEW_MAX_OUTPUT_BYTES",
                    "MEGA_OPERATOR_READ_TIMEOUT_MS", "MEGA_REPORT_WRITE_TIMEOUT_MS" })
                    ignored[past] = "2147483648";
                WatchedRecovery kicked = RecoveryWatchLaunch.Run(command.Root, ignored, RecoveryDrainMs,
                    "--mega-recover", "mega-" + Guid.NewGuid().ToString("N"), "a1");
                Assert.True(kicked.Launch.LauncherConsoleAttached, kicked.Describe());
                Assert.True(kicked.Launch.NormalCompletion, kicked.Describe());
                Assert.Equal(RecoveryWatch.Settled, kicked.Launch.ExitCode);
                Assert.True(kicked.RecoveryExitCode == 0, kicked.Describe());
            });
        }

        //◆ The complete retired surface, named here so a name quietly returning to a complete environment fails
        //◆  the loop above rather than passing unnoticed. The fixture's own five budgets are retired with it but
        //◆  belong to the runner process, so they are asserted at the fixture entry instead.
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

        private const int RecoveryDrainMs = 180000;

        //◇ A locate --after token missing the required "N:" prefix is rejected by RuntimeArguments.Parse
        //◇ itself, before any root or read, so this needs no Locate unit (still owed) to actually run.
        [Fact]
        public void OfflineReview_RefusesWithExit2BeforeAnyRead_WhenTheViewOrItsFieldsAreMalformed()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                CommandRun run = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "locate", "--after", "not-a-token", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(2, run.Launch.ExitCode);
            });
        }

        //◆ A real empty data root, through the whole composed ReviewRoot/ReviewOutput pipeline for the first
        //◆ time: Page status, zero items, the actual printed "items: 0" line a plain reader can trust.
        [Fact]
        public void OfflineReview_LocatesNoExecution_InAnEmptyDataRoot()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                CommandRun run = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(0, run.Launch.ExitCode);
                Assert.Contains("items: 0", run.Output);
            });
        }

        //◆ The literal empty-locate document, byte for byte, with no stage left behind: the whole stdout is that
        //◆ exact text and the operator stage root the run was given is as empty after it as before.
        //◇ The output ceiling this case once refused at (one byte below the document's own length) has no
        //◇  public flag now and no owner test project to relocate into; --max-items/--max-bytes bound the page,
        //◇  not the output. The whole-output ceiling obligation is named at ProfileMaximumOutputBytes.
        [Fact]
        public void OfflineReview_PublishesTheExactWholeDocumentAndLeavesNoStage()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                const string Expected = "view: locate\nentryExit: 0\nstatus: Page\nitems: 0\n"
                    + "traversalComplete: true\nafter: none\n";
                Dictionary<string, string> environment = command.CompleteEnvironment();
                Assert.Empty(Directory.GetFileSystemEntries(environment["TEMP"]));
                CommandRun healthy = command.Run(environment, 30000,
                    "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(healthy.Launch.NormalCompletion && healthy.Launch.SingleProcess, healthy.Describe());
                Assert.Equal(0, healthy.Launch.ExitCode);
                Assert.Equal(Expected, healthy.Output);
                Assert.Empty(Directory.GetFileSystemEntries(environment["TEMP"]));
            });
        }

        //◇ An empty EXECUTION/ACTIVATION fails Parse itself for Recovery, SharedWorker and FinalWait, and an
        //◇ empty --execution value fails Review's own flag handling before the while loop finishes; none
        //◇ reaches its kick, dispatch, wait or read. A valid ROOT isolates the id shape from the SharedWorker's
        //◇ own separate origin-equality refusal.
        [Fact]
        public void RuntimeCommand_RefusesMalformedExecutionIds_BeforeAnyRecoveryDispatchWaitOrRead()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string[] before = Directory.GetFileSystemEntries(command.DataRoot, "*", SearchOption.AllDirectories);

                CommandRun recovery = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-recover", "", "a1");
                Assert.True(recovery.Launch.NormalCompletion && recovery.Launch.SingleProcess, recovery.Describe());
                Assert.Equal(2, recovery.Launch.ExitCode);

                CommandRun worker = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-shared-worker", command.DataRoot, "", "a1");
                Assert.True(worker.Launch.NormalCompletion && worker.Launch.SingleProcess, worker.Describe());
                Assert.Equal(2, worker.Launch.ExitCode);

                string[] after = Directory.GetFileSystemEntries(command.DataRoot, "*", SearchOption.AllDirectories);
                Assert.Equal(before, after);

                CommandRun review = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "rows", "--execution", "", "--activation", "a1",
                    "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(review.Launch.NormalCompletion && review.Launch.SingleProcess, review.Describe());
                Assert.Equal(2, review.Launch.ExitCode);
                Assert.Equal("", review.Output);

                string report = Path.Combine(command.Root, "malformed-ids-report.txt");
                CommandRun wait = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-final-wait", "--report-file", report, "--execution", "", "a1",
                    "--timeout-seconds", "0", "--poll-ms", "50");
                Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
                Assert.Equal(2, wait.Launch.ExitCode);
                Assert.False(File.Exists(report));

                string healthyReport = Path.Combine(command.Root, "malformed-ids-healthy-report.txt");
                CommandRun healthy = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-final-wait", "--empty", "--report-file", healthyReport,
                    "--timeout-seconds", "0", "--poll-ms", "50");
                Assert.True(healthy.Launch.NormalCompletion && healthy.Launch.SingleProcess, healthy.Describe());
                Assert.Equal(0, healthy.Launch.ExitCode);
                Assert.True(File.Exists(healthyReport));
            });
        }

        //◇ A relative --report-file and a relative --out-file both fail Parse's own LooksAbsolute check before
        //◇ the loop finishes, so neither ever reaches FinalWait's own report write or Review's evidence read.
        [Fact]
        public void RuntimeCommand_RefusesMalformedOutputPaths_BeforeTheWaitOrEvidenceRead()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string relativeReport = Path.Combine("relative", "report.txt");
                CommandRun wait = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-final-wait", "--empty", "--report-file", relativeReport,
                    "--timeout-seconds", "0", "--poll-ms", "50");
                Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
                Assert.Equal(2, wait.Launch.ExitCode);
                Assert.False(File.Exists(Path.Combine(command.Root, relativeReport)));

                string relativeOut = Path.Combine("relative", "out.bin");
                CommandRun evidence = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "evidence", "--out-file", relativeOut);
                Assert.True(evidence.Launch.NormalCompletion && evidence.Launch.SingleProcess, evidence.Describe());
                Assert.Equal(2, evidence.Launch.ExitCode);
                Assert.Equal("", evidence.Output);
                Assert.False(File.Exists(Path.Combine(command.Root, relativeOut)));

                string healthyReport = Path.Combine(command.Root, "malformed-output-path-healthy-report.txt");
                CommandRun healthy = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-final-wait", "--empty", "--report-file", healthyReport,
                    "--timeout-seconds", "0", "--poll-ms", "50");
                Assert.True(healthy.Launch.NormalCompletion && healthy.Launch.SingleProcess, healthy.Describe());
                Assert.Equal(0, healthy.Launch.ExitCode);
                Assert.True(File.Exists(healthyReport));
            });
        }

        //◆ Review refuses a missing REQUIRED INPUT before reading, publishing no partial answer, and reads with
        //◆ the healthy environment. The inputs are the three external names plus the standard process TEMP;
        //◆ TEMP is the one exercised here because a review mode needs it for its own operator staging and a
        //◆ complete environment can be built without it, while removing a storage destination is already the
        //◆ separate path-admission refusal below.
        //◇ MEGA_REVIEW_PAGE_ITEMS and MEGA_OPERATOR_READ_TIMEOUT_MS are no longer read, so there is no value
        //◇  left to malform; those rows retire with the capability rather than refuse for a different reason.
        [Fact]
        public void Review_RefusesAMissingRequiredInput_ThenReadsWithTheHealthyEnvironment()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                Dictionary<string, string> read = command.CompleteEnvironment();
                read.Remove("TEMP");
                CommandRun refused = command.Run(read, 30000, "--mega-review", "locate", "--format", "json");
                Assert.True(refused.Launch.NormalCompletion && refused.Launch.SingleProcess, refused.Describe());
                Assert.True(refused.Launch.ExitCode == 2, refused.Describe());
                Assert.True(string.IsNullOrEmpty(refused.Output), refused.Describe());
                //◆ Which input was missing, by name, under the deployment-refused category: the absence itself is
                //◆  the reason, so an admission refusing for any other cause would fail this case.
                Assert.Equal("deployment refused: TEMP is missing", refused.Error.Trim());

                CommandRun healthy = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "locate", "--format", "json");
                Assert.True(healthy.Launch.NormalCompletion && healthy.Launch.SingleProcess, healthy.Describe());
                Assert.True(healthy.Launch.ExitCode == 0, healthy.Describe());
                Assert.Equal("", healthy.Error);
                using (JsonDocument document = JsonDocument.Parse(healthy.Output))
                    Assert.Empty(document.RootElement.GetProperty("answer").GetProperty("items").EnumerateArray());
            });
        }

        //◆ The deployment-refused category names the setting and the admission sentence that actually refused,
        //◆ so this case now discriminates WHICH path law rejected the value rather than exit 2 alone, and the
        //◆ same command with the healthy environment still reads.
        //◇ A relative MEGA_DATA_ROOT is refused by StartupPaths.Admit before any read; a NUL-bearing value
        //◇ cannot be carried through a real Win32 environment block at all (CONVENTIONS: that boundary is
        //◇ the OS's own, not this process's), so only the relative-path shape is exercised here.
        //◇ The refused value itself is this case's own text and is deliberately absent from the line: a
        //◇ configured path is never echoed, only the name of the setting that held it.
        [Fact]
        public void RuntimeCommand_RefusesWithExit2_WhenAConfiguredPathIsNotAnExistingLocalPhysicalPath()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                const string RelativeValue = "relative\\data";
                Dictionary<string, string> relative = command.CompleteEnvironment();
                relative["MEGA_DATA_ROOT"] = RelativeValue;
                CommandRun run = command.Run(relative, 30000,
                    "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(2, run.Launch.ExitCode);
                Assert.Equal("", run.Output);
                Assert.Equal("deployment refused: MEGA_DATA_ROOT is not an existing local physical path: "
                    + "the configured path is not a local, drive-rooted path", run.Error.Trim());
                Assert.DoesNotContain(RelativeValue, run.Error, StringComparison.Ordinal);

                CommandRun healthy = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(healthy.Launch.NormalCompletion && healthy.Launch.SingleProcess, healthy.Describe());
                Assert.Equal(0, healthy.Launch.ExitCode);
                Assert.Contains("items: 0", healthy.Output);
                Assert.Equal("", healthy.Error);
            });
        }

        //◆ The real shipping live host, composed for real (one producing clock context, one record course, one
        //◆ owned-process ledger, the browser and capture owners and the authenticated server) against a runner
        //◆ that never connects: this process's own identity is the expected peer, so the identity is a true one
        //◆ and no stand-in principal is involved, but nothing ever dials the endpoint.
        //◆ The exchange budget therefore elapses with no peer served, and the host answers 1 only after its own
        //◆ exit course joined every setup resource it had constructed: a normal single-process completion, never
        //◆ a crash, a hang past the budget or a fabricated 0.
        //◇ This is the unused-admission branch of the corrected exit ordering: the server closes its admission
        //◇ atomically on the first observation, so the siblings are joined in that same pass instead of waiting
        //◇ for a peer that will never arrive. The served branch, where a healthy connection must keep those same
        //◇ siblings unretired, needs a real connecting runner and is prepared but not claimed here.
        [Fact]
        public void LiveHost_ExitsOneAfterOwnedRetirement_WhenNoAuthenticatedPeerArrivesWithinTheExchangeBudget()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                //◆ Live requires the active evidence policy, which the runtime derives from the stage its own
                //◆ package sits in rather than from any value. So this case takes a private staged copy of that
                //◆ package: the default policy published beside that stage is its own, and running in place
                //◆ would instead name a file beside this build's output that every case here would share.
                //◇ Startup admits that location by existence only; no activation occurs on this course, so its
                //◇ content is still never read, and this claims nothing about policy resolution.
                command.StagePrivateRuntimePackage();
                Assert.True(File.Exists(command.DerivedSettingsFile), command.DerivedSettingsFile);
                Dictionary<string, string> environment = command.CompleteEnvironment();

                Process self = Process.GetCurrentProcess();
                CommandRun run = command.Run(environment, 60000,
                    "mega-" + Guid.NewGuid().ToString("N"),
                    self.Id.ToString(CultureInfo.InvariantCulture),
                    self.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture),
                    new string('a', 64));
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(1, run.Launch.ExitCode);
            });
        }

        //◆ The shared worker's ROOT argument must equal the configured canonical origin root before any
        //◆ dispatch (COMMAND-LINE.md). Both paths here exist and are admitted, so this refusal is the equality
        //◆ itself rather than a path admission: the publication root is a real local directory of this case and
        //◆ is still not this worker's data root, and the CLI never overrides the configured one.
        [Fact]
        public void SharedWorker_RefusesWithExit2BeforeAnyDispatch_WhenRootIsNotTheConfiguredOriginRoot()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                CommandRun run = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-shared-worker", command.PublicationRoot, "mega-" + Guid.NewGuid().ToString("N"), "a1");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(2, run.Launch.ExitCode);
            });
        }

        //◆ Malformed worker arguments refuse before dispatch touches the configured data root.
        [Fact]
        public void SharedWorker_RefusesBeforeDispatch_WhenArgumentCountOrIdleIsInvalid()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string[] before = Directory.GetFileSystemEntries(command.DataRoot, "*", SearchOption.AllDirectories);
                string execution = "mega-" + Guid.NewGuid().ToString("N");

                CommandRun missingActivation = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-shared-worker", command.DataRoot, execution);
                Assert.True(missingActivation.Launch.NormalCompletion && missingActivation.Launch.SingleProcess,
                    missingActivation.Describe());
                Assert.Equal(2, missingActivation.Launch.ExitCode);

                CommandRun invalidIdle = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-shared-worker", command.DataRoot, execution, "a1", "-1");
                Assert.True(invalidIdle.Launch.NormalCompletion && invalidIdle.Launch.SingleProcess,
                    invalidIdle.Describe());
                Assert.Equal(2, invalidIdle.Launch.ExitCode);
                Assert.Equal(before, Directory.GetFileSystemEntries(command.DataRoot, "*", SearchOption.AllDirectories));
            });
        }

        //◆ The real shipping worker root, composed for real (one producing clock context, one record course, one
        //◆ owned-process ledger, the later-writer recovery, the bounded dispatcher and the encoder and qualifier
        //◆ recovery needs) over an empty data root, with a frozen zero IDLE_MS: it takes its own Run exclusion,
        //◆ attempts the kicked folder that does not exist, completes one bounded forward traversal that reaches
        //◆ nothing still owed, and only then stops, because Idle with a complete traversal and no pending work
        //◆ is the whole idle condition. It answers 0 after its exit course joined every owner it constructed,
        //◆ the dispatcher's own Run and Waiter handles included, as a normal single-process completion.
        //◇ No execution folder exists, so no reconcile, encode, qualification or publication is reached: this
        //◇ claims a drained empty root and the owned retirement of a producing worker, nothing about recovery of
        //◇ real work. A kicked target that is simply absent is a healthy absence, never a refusal.
        [Fact]
        public void SharedWorker_DrainsAnEmptyDataRootAndRetiresItsOwnExclusions_WhenTheFrozenIdleBoundIsZero()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                CommandRun run = command.Run(command.CompleteEnvironment(), 60000,
                    "--mega-shared-worker", command.DataRoot, "mega-" + Guid.NewGuid().ToString("N"), "a1", "0");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(0, run.Launch.ExitCode);
            });
        }

        //◆ The inactivity bound is an actual clock over whole censuses of the root, not a per-page flag. This
        //◆ root needs several bounded traversal pages (the window is one folder per pass, and the root holds
        //◆ more folders than that), and the configured idle bound is positive, so the worker can only stop by
        //◆ keeping its clock across the clean pages that did not reach the end of the listing and then
        //◆ completing a whole quiet traversal. A worker that restarted the clock on every incomplete page
        //◆ could never reach a positive bound at all and would still be sweeping when this run's bound ends.
        //◇ The extra folders carry no Commands stream, so each is a healthy absence rather than work: this
        //◇ case claims a paged quiet census and a real elapsed idle bound, nothing about recovering anything.
        [Fact]
        public void SharedWorker_IdlesOutAfterAPositiveInactivityBound_WhenItsQuietRootNeedsSeveralTraversalPages()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                for (int folder = 0; folder < 4; folder++)
                    Directory.CreateDirectory(Path.Combine(command.DataRoot, "mega-quiet-" + folder));
                Dictionary<string, string> onePerPage = command.CompleteEnvironment();
                onePerPage["MEGA_DISPATCH_WINDOW_ITEMS"] = "1";
                CommandRun run = command.Run(onePerPage, 60000,
                    "--mega-shared-worker", command.DataRoot, "mega-" + Guid.NewGuid().ToString("N"), "a1", "500");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(0, run.Launch.ExitCode);
            });
        }

        //◆ The actual shipping worker, launched once over a real staged crash state: an execution whose own
        //◆ owner finalized its record and departed before writing its first publication row. The worker
        //◆ recovers that STAGED state — this case did not kill the original process and claims nothing about
        //◆ killing one — publishes the finalized row's own accepted pair, binds the handoff its dead owner
        //◆ never bound, and gives the origin's Commands writer back when its exit course retires the course.
        //◆ The exit code is RECORDED, not wished for: a Settled reconcile still discloses the native custody it
        //◆ held while it acted, the worker latches that disclosure for the whole drain, and its entry maps a
        //◆ latched disclosure to exit 1. That is the separately tracked worker-latch defect, and exit 1 is NOT
        //◆ a healthy worker exit. Any agreed final course that requires a healthy code stays red on it.
        //◆ A timeout or a forced cleanup never passes here: normal single-process completion inside the bound
        //◆ is asserted before any outcome of the run is read.
        //◇ One substitution, and only one: the host observation the settlement rests on is this case's own
        //◇ reader answering that no process holds the staged activation's exact identity. The real operating
        //◇ system reading of a process identity is WindowsCounters' own claim, and a real reading of a
        //◇ fabricated identity would answer the same absence without establishing anything more. Everything
        //◇ else here is the shipping EXE, the real Record box, the real publication and the real observer.
        //◇ The staging is sample-only on purpose: a resource sample establishes a real Evidence stream and a
        //◇ non-null prefix, which is what the publication arm needs, while leaving no capture closure and so no
        //◇ job. A closed capture with no durable Job row is refused at the post-finalization seal and is this
        //◇ freeze's separately recorded Record shape, not this case's subject.
        [Fact]
        public void SharedWorker_PublishesAndDischargesAStagedCrashState_WhenItsOwnerFinalizedBeforeItsFirstPublicationRow()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var seed = new RecordedExecutionSeed(command.DataRoot,
                    "invocation-crash-" + Guid.NewGuid().ToString("N"));
                Assert.Equal(RecordOpenStatus.Opened, seed.Open().Status);
                Assert.Equal(FactWriteStatus.Committed, seed.Activate().Status);
                var basis = new TerminalBasis(BasisKind.Lifecycle, "cause-crash-window");
                var cause = new LifecycleFact("cause-crash-window", LifecycleFactKind.Deadline, BoundaryKind.None,
                    BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                    null, seed.Observed(70000000L), null, null, OwnClosureScope.None, null, null, 1L);
                Assert.Equal(FactWriteStatus.Committed, seed.RecordLifecycle(cause,
                    new TerminalProposal(TerminalOutcome.Failed, 1L, seed.Observed(70000000L), basis)).Status);
                Assert.Equal(FactWriteStatus.Committed, seed.RecordSample(Sample(seed)).Status);
                Assert.Equal(FactWriteStatus.Committed, seed.CloseRecording(
                    new RecordingClosure("rc-crash-window", basis, seed.Observed(80000000L))).Status);
                SourceRead staged = seed.ReadSources();
                Assert.Equal(RecordReadStatus.Read, staged.Status);
                Assert.NotNull(staged.Evidence);
                Assert.Equal(FactWriteStatus.Committed, seed.Finalize(new FinalizedFact("final-crash-window",
                    basis, staged.Evidence, EvidenceCompleteness.Owed, ObservedEffect.Unknown,
                    seed.Observed(90000000L))).Status);
                RecordCloseAnswer departed = seed.Close();
                Assert.True(departed.CommandsClosed && departed.EvidenceClosed, "the staged owner did not"
                    + " release both streams: " + departed.Fault);

                //◆ The staged crash state, read back before the worker runs: finalized with its own bound
                //◆ Evidence extent, and no publication and no handoff of any kind.
                SourceRead before = seed.ReadSources();
                Assert.NotNull(before.Finalized);
                Assert.NotNull(before.Finalized.Evidence);
                Assert.NotNull(before.FinalizedCommands);
                Assert.Empty(RowsOf(seed, CommandFactKind.Publication));
                Assert.Empty(RowsOf(seed, CommandFactKind.Handoff));

                //◆ The real worker, for this exact binding, under this case's own bound and a frozen zero
                //◆ IDLE_MS so one complete census is the whole drain.
                CommandRun run = command.Run(command.CompleteEnvironment(), 120000,
                    "--mega-shared-worker", command.DataRoot, seed.Binding.ExecutionId,
                    seed.Binding.ActivationId, "0");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                //◆ The actual exit code of this actual process, named for the defect it is.
                Assert.True(run.Launch.ExitCode == 1, "the shared worker exited " + run.Launch.ExitCode
                    + "; exit 1 is the tracked custody-latch defect and is not a healthy exit, and any other"
                    + " code means this run did not take the course this claim describes: " + run.Describe());

                //◆ The exact expected published pair, each row naming the FINALIZED row's own two extents, read
                //◆ back through the record's own file and reader.
                RecordedCommand[] published = RowsOf(seed, CommandFactKind.Publication);
                Assert.Equal(2, published.Length);
                PublicationFact local = Published(published, PublicationScope.Local);
                PublicationFact configured = Published(published, PublicationScope.Configured);
                Assert.Equal("recovered-published-local-" + seed.Binding.ExecutionId, local.Identity);
                Assert.Equal("recovered-published-configured-" + seed.Binding.ExecutionId, configured.Identity);
                Assert.Equal(PublicationStanding.Verified, local.Standing);
                Assert.Equal(PublicationStanding.Verified, configured.Standing);
                Assert.Equal(command.PublicationRoot, configured.Destination);
                foreach (RecordedCommand row in published)
                {
                    Assert.Equal(before.FinalizedCommands.End, row.Publication.Commands.End);
                    Assert.Equal(before.FinalizedCommands.ChainDigest, row.Publication.Commands.ChainDigest);
                    Assert.Equal(before.Finalized.Evidence.End, row.Publication.Evidence.End);
                    Assert.Equal(before.Finalized.Evidence.ChainDigest, row.Publication.Evidence.ChainDigest);
                }

                //◆ The finalization is exactly as it stood, and the handoff this worker bound is in the
                //◆ operational tail, claiming no Evidence extent of its own.
                SourceRead after = seed.ReadSources();
                Assert.Equal(before.Finalized.Identity, after.Finalized.Identity);
                Assert.Equal(before.Finalized.Evidence.End, after.Finalized.Evidence.End);
                Assert.Equal(before.FinalizedCommands.End, after.FinalizedCommands.End);
                RecordedCommand handoffRow = Assert.Single(RowsOf(seed, CommandFactKind.Handoff));
                HandoffFact handoff = handoffRow.Handoff;
                Assert.Equal("recovered-handoff-" + seed.Binding.ExecutionId, handoff.Identity);
                Assert.Null(handoff.Evidence);
                Assert.Equal(RecordFault.Unestablished, handoff.EvidenceFault);

                //◆ The origin's writer exclusion, observed INDEPENDENTLY after that process exited: no writer
                //◆ holds this execution's own Commands file any more, and the handoff is readable there.
                ReleaseRead release = seed.ReleasedHandoff();
                Assert.Equal(ReleaseReadStatus.WriterExcluded, release.Status);
                Assert.NotNull(release.Handoff);

                //◆ And the matching settlement, through the real release observer over that same real record:
                //◆ the predecessor this runner would be refused for is discharged.
                ILiveHandoff observer = Mega.TestExecution.Settles_ExecutionObligations.Observes_LiveRelease
                    .UnitFactory.Create(seed.Read, new DepartedHostReading(seed.Host));
                SettlementAnswer settled = observer.ReadSettlement(new SettlementRequest(seed.Binding,
                    handoff.Terminal.FactId, true, seed.Host, seed.Cut()), CancellationToken.None);
                Assert.Equal(SettlementStatus.Settled, settled.Status);
                Assert.Equal(SettlementBasis.Discharged, settled.Basis);
                Assert.Empty(settled.Blockers);
            });
        }

        //◆ One resource sample of this seed's own series, with only the readings a sampler establishes and the
        //◆ rest declared unavailable. It establishes a real Evidence stream; it closes no capture.
        private static ResourceSample Sample(RecordedExecutionSeed seed)
        {
            return new ResourceSample("tick-crash-window-1",
                new Measured<double>(Disposition.Unavailable, 0.0),
                new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero),
                new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero),
                new Measured<long>(Disposition.Unavailable, 0L),
                new Measured<long>(Disposition.Unavailable, 0L),
                new Measured<long>(Disposition.Unavailable, 0L),
                ImmutableArray<ProcessResources>.Empty, seed.Observed(60000000L));
        }

        //◆ The command rows of that exact kind this execution's real stream now holds, in appended order.
        private static RecordedCommand[] RowsOf(RecordedExecutionSeed seed, CommandFactKind kind)
        {
            var found = new List<RecordedCommand>();
            foreach (RecordedCommand row in seed.CommandRows())
                if (row.Kind == kind) found.Add(row);
            return found.ToArray();
        }

        //◆ The one publication row of that scope, named by the scope it belongs to rather than by the order the
        //◆ walk happened to return.
        private static PublicationFact Published(RecordedCommand[] rows, PublicationScope scope)
        {
            var named = new List<PublicationFact>();
            for (int at = 0; at < rows.Length; at++)
                if (rows[at].Publication != null && rows[at].Publication.Scope == scope)
                    named.Add(rows[at].Publication);
            return Assert.Single(named);
        }

        //◆ This case's own reading of exactly the identity it is asked about, answering that no process holds
        //◆ it now. NotPresent is the authorized absence the release observer requires; it is never an exit, and
        //◆ the exit code and occurrence stay unestablished because this reading established neither.
        //◇ The real operating-system reading of a process identity is WindowsCounters' own claim. This reader
        //◇ establishes nothing about this machine and is the one substitution in this case.
        private sealed class DepartedHostReading : IHostObservation
        {
            private readonly ProcessRef _host;

            internal DepartedHostReading(ProcessRef host) { _host = host; }

            public ClockReading ReadClock() { return null; }

            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
                CancellationToken cancellation)
            {
                var unestablished = new ObservationTime(null, false, 0L, 0L, Disposition.Unavailable,
                    default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
                return new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.Create(
                    new ProcessStanding(_host, ProcessState.NotPresent,
                        new Measured<int>(Disposition.Unavailable, 0), unestablished, unestablished)));
            }

            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            {
                throw new InvalidOperationException("this claim samples no machine");
            }
        }

        //◆ Real PublishFile through the whole FinalWait pipeline: a fresh report is created (never a parent,
        //◆ never adopting an existing name), carries the exact COMMAND-LINE.md exit line, and a second call
        //◆ at the same path is refused (CreateNew's own AlreadyExists) rather than silently overwriting it.
        [Fact]
        public void FinalWait_WritesANewReportAndRefusesToOverwriteIt_WhenTheSelectionIsExplicitlyEmpty()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string report = Path.Combine(command.Root, "final-wait-report.txt");
                CommandRun first = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-final-wait", "--empty", "--report-file", report,
                    "--timeout-seconds", "0", "--poll-ms", "50");
                Assert.True(first.Launch.NormalCompletion && first.Launch.SingleProcess, first.Describe());
                Assert.Equal(0, first.Launch.ExitCode);
                Assert.True(File.Exists(report));
                string original = File.ReadAllText(report);
                Assert.Contains("exit: Ready (0)", original);

                CommandRun second = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-final-wait", "--empty", "--report-file", report,
                    "--timeout-seconds", "0", "--poll-ms", "50");
                Assert.True(second.Launch.NormalCompletion && second.Launch.SingleProcess, second.Describe());
                Assert.Equal(2, second.Launch.ExitCode);
                Assert.Equal(original, File.ReadAllText(report));
                Assert.Empty(Directory.GetFiles(command.Root, "*.mega-partial"));
            });
        }

        [Fact]
        public void FinalWait_RunsToItsReport_WhenTheReviewOnlyBudgetIsMissingMalformedOrOverflowing()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                foreach (string value in new[] { null, "bad", "922337203685478" })
                {
                    Dictionary<string, string> environment = command.CompleteEnvironment();
                    if (value == null) environment.Remove("MEGA_OPERATOR_READ_TIMEOUT_MS");
                    else environment["MEGA_OPERATOR_READ_TIMEOUT_MS"] = value;
                    string report = Path.Combine(command.Root, "review-budget-" + (value ?? "missing") + ".txt");
                    CommandRun run = command.Run(environment, 30000,
                        "--mega-final-wait", "--empty", "--report-file", report,
                        "--timeout-seconds", "0", "--poll-ms", "50");
                    Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                    Assert.True(run.Launch.ExitCode == 0, run.Describe());
                    Assert.Contains("exit: Ready (0)", File.ReadAllText(report));
                }
            });
        }

        [Fact]
        public void Review_ReadsWithAnOverflowingWorkerOnlyDispatchLimit()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                Dictionary<string, string> environment = command.CompleteEnvironment();
                environment["MEGA_DISPATCH_WINDOW_ITEMS"] = "2147483648";
                CommandRun run = command.Run(environment, 30000, "--mega-review", "locate", "--format", "json");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess && run.Launch.ExitCode == 0,
                    run.Describe());
                using (JsonDocument document = JsonDocument.Parse(run.Output))
                    Assert.Empty(document.RootElement.GetProperty("answer").GetProperty("items").EnumerateArray());
            });
        }

        //◆ A selected execution absent from a real empty physical root reads Commands Absent, so the actual
        //◆ readiness assessor answers NotLocated; FinalWait's own invalid-outranks-pending precedence then
        //◆ reports exit2, never a fabricated Ready or an unbounded wait for work that cannot exist.
        //◇ The budget must be live for that structural invalidity to stand: an already-ended cut downgrades it
        //◇ to pending instead. NotLocated settles on the first read, so no round is ever waited out.
        [Fact]
        public void FinalWait_ReportsUnavailableSelectionWhenBindingIsAbsentFromPhysicalDiscovery()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string report = Path.Combine(command.Root, "absent-selection-report.txt");
                CommandRun run = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-final-wait", "--report-file", report,
                    "--execution", "mega-absent-execution", "mega-absent-activation",
                    "--timeout-seconds", "5", "--poll-ms", "50");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                //◆ The report is the only artifact naming the readiness this case claims, and the owned roots
                //◆ are removed when this body ends, so it is read and asserted before any exit.
                Assert.True(File.Exists(report));
                string text = File.ReadAllText(report);
                Assert.Contains("selected: 1", text);
                Assert.Contains("0: NotLocated", text);
                Assert.Contains("exit: InvalidOrReportFailure (2)", text);
                Assert.Equal(2, run.Launch.ExitCode);
            });
        }

        //◆ Real native valid target, actual invalid target and healthy follow-up replace the private SRB numeric quota.
        //◆ PublishFile never creates a missing parent directory; that native refusal is Unavailable (exit2),
        //◆ never a fabricated success, and a later valid target still writes cleanly afterward.
        [Fact]
        public void RuntimeCommand_AdmitsValidNativePublicationTargetAndRefusesInvalidTargetWithHealthyFollowup()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string valid = Path.Combine(command.Root, "valid-report.txt");
                CommandRun admitted = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-final-wait", "--empty", "--report-file", valid,
                    "--timeout-seconds", "0", "--poll-ms", "50");
                Assert.True(admitted.Launch.NormalCompletion && admitted.Launch.SingleProcess, admitted.Describe());
                Assert.Equal(0, admitted.Launch.ExitCode);
                Assert.True(File.Exists(valid));

                string invalid = Path.Combine(command.Root, "missing-parent", "report.txt");
                CommandRun refused = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-final-wait", "--empty", "--report-file", invalid,
                    "--timeout-seconds", "0", "--poll-ms", "50");
                Assert.True(refused.Launch.NormalCompletion && refused.Launch.SingleProcess, refused.Describe());
                Assert.Equal(2, refused.Launch.ExitCode);
                Assert.False(File.Exists(invalid));

                string followup = Path.Combine(command.Root, "healthy-followup-report.txt");
                CommandRun healthy = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-final-wait", "--empty", "--report-file", followup,
                    "--timeout-seconds", "0", "--poll-ms", "50");
                Assert.True(healthy.Launch.NormalCompletion && healthy.Launch.SingleProcess, healthy.Describe());
                Assert.Equal(0, healthy.Launch.ExitCode);
                Assert.True(File.Exists(followup));
            });
        }

        private const string CoursePage = "RuntimeStartupHealthyCourse";
        private const string CourseGroup = "Startup";
        private const string SlimException = "__EXCEPTION__:";
        private const string Void = "/__VOID__/";
        //◆ A successful EstablishSession/VerifyProperty/EndSession carries no detail text (the fixture's
        //◆  Message is null on an established, non-degraded, non-Unobservable outcome), so its status-plus-
        //◆  message wire answer is exactly "Passed: ".
        private const string PassedRow = "Passed: ";

        //◆ The healthy course this startup owner is responsible for, end to end through real processes: the
        //◆ pinned stock FitSharp runner starts the real fixture, which starts this shipping EXE as the
        //◆ private live host whose authenticated server serves that exact runner, across activation,
        //◆ authored rows and a foreground release, then a second test on the same runner as a new
        //◆ execution, not an adopted one. Dispose answers void per its documented idempotent-retire
        //◆ contract, so cleanup is required explicitly rather than inferred from a clean exit code; the
        //◆ runner exits normally and the owned Job drains, so no host, browser or worker is left.
        //◇ Every value asserted here is independent of the product: the identities and positions come from this
        //◇ case's own authored steps, and the page's own text is this case's own file, so nothing is read back
        //◇ from what the runtime chose to report.
        [Fact]
        public void ShippingHost_ServesTheStockRunnerThroughActivateExecuteEndAndRelease_ThenTheNextTest()
        {
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "rs-attempt-1", "", "rs-invocation-1",
                    "rs-runner-1", "rs-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup, "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "rs-attempt-2", "", "rs-invocation-2",
                    "rs-runner-2", "rs-script-2", "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup, "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(15, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            string first = run.Answers[2];
            string second = run.Answers[10];
            Assert.False(string.IsNullOrEmpty(first) || first.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
            Assert.False(string.IsNullOrEmpty(second) || second.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
            Assert.NotEqual(first, second);

            //◆ The first execution's three authored rows each actually passed; a row that failed or refused
            //◆  would have latched the fixture and stopped every later row, never reaching EndExecution.
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.Equal(PassedRow, run.Answers[4]);
            Assert.Equal(PassedRow, run.Answers[5]);
            Assert.StartsWith("Released:", run.Answers[6]);
            Assert.Equal(Void, run.Answers[7]);

            //◆ The second execution's two authored rows each actually passed, by the same witness.
            Assert.Equal(PassedRow, run.Answers[11]);
            Assert.Equal(PassedRow, run.Answers[12]);
            Assert.StartsWith("Released:", run.Answers[13]);
            Assert.Equal(Void, run.Answers[14]);
        }

        //◆ The one refusal line both junction cases below must present: the deployment-refused category, the
        //◆ setting that held the value, and the reparse-chain admission sentence itself. Written here, from the
        //◆ laws those cases claim, rather than read back from whatever the program chose to print.
        private const string ReparseRefusal = "deployment refused: MEGA_DATA_ROOT is not an existing local "
            + "physical path: the configured path has a reparse point in its directory chain";

        //◆ A real local junction AT the configured MEGA_DATA_ROOT itself is refused with exit 2: the intended
        //◆ reason is that StartupPaths.Admit's own root-outward walk finds the ReparsePoint attribute at the
        //◆ target itself, the first and only level it ever reaches here, before admitting it as plain.
        //◇ Proof scope: this and the next case are real positive counterexamples that a reparse point
        //◇  anywhere in the admitted chain is refused, through the real EXE (StartupPaths is internal, so
        //◇  this owner's existing idiom is used rather than a friend grant or a new test project). Each now
        //◇  reads back the reparse-chain sentence itself, so the refusal is identified by its own reason and
        //◇  not by exit 2 alone - a different path law refusing instead would fail this case. What the pair
        //◇  still does not discriminate is the root-outward ORDER the production fix establishes: both
        //◇  arrangements name no ancestor beyond the junction level itself, so a leaf-first walk over the same
        //◇  chain would reach and report the identical ReparsePoint with the identical sentence. That order
        //◇  distinction needs a redirecting, non-terminal ancestor with its own observable side effect, which
        //◇  this suite does not attempt to fabricate.
        [Fact]
        public void RuntimeCommand_RefusesWithExit2_WhenMegaDataRootIsAReparsePointItself()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string real = Path.Combine(command.Root, "real-data");
                string link = Path.Combine(command.Root, "link-data");
                Directory.CreateDirectory(real);
                try
                {
                    CreateJunction(link, real);
                    Dictionary<string, string> environment = command.CompleteEnvironment();
                    environment["MEGA_DATA_ROOT"] = link;
                    CommandRun run = command.Run(environment, 30000,
                        "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                    Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                    Assert.Equal(2, run.Launch.ExitCode);
                    Assert.Equal(ReparseRefusal, run.Error.Trim());
                }
                finally { if (Directory.Exists(link)) Directory.Delete(link, false); }
            });
        }

        //◆ A plain directory UNDER a reparsed ancestor - the configured MEGA_DATA_ROOT itself is an ordinary
        //◆ directory, with no ReparsePoint attribute of its own - is refused the same way: the intended reason
        //◆ is that StartupPaths.Admit's root-outward walk reaches and flags its reparsed parent before the
        //◆ walk ever gets to probe this plain leaf.
        [Fact]
        public void RuntimeCommand_RefusesWithExit2_WhenMegaDataRootIsAPlainDirectoryUnderAReparsedAncestor()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string real = Path.Combine(command.Root, "real-parent");
                string link = Path.Combine(command.Root, "link-parent");
                string nested = Path.Combine(link, "data-leaf");
                Directory.CreateDirectory(real);
                try
                {
                    CreateJunction(link, real);
                    Directory.CreateDirectory(nested);
                    Dictionary<string, string> environment = command.CompleteEnvironment();
                    environment["MEGA_DATA_ROOT"] = nested;
                    CommandRun run = command.Run(environment, 30000,
                        "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                    Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                    Assert.Equal(2, run.Launch.ExitCode);
                    Assert.Equal(ReparseRefusal, run.Error.Trim());
                }
                finally { if (Directory.Exists(link)) Directory.Delete(link, false); }
            });
        }

        //◆ One real local junction, the same technique BrowserAutomation's own ProfileStorage already uses
        //◆ for its sibling reparse check (fresh code here, not a cross-box fixture import): no admin
        //◆ privilege or symlink right is needed for a junction, so this needs no install or privilege change.
        private const int StimulusTimeoutMs = 10000;
        private static void CreateJunction(string link, string target)
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                "/d /c mklink /J \"" + link + "\" \"" + target + "\"")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (Process child = Process.Start(start))
            {
                if (child == null) throw new InvalidOperationException("junction stimulus did not start");
                if (!child.WaitForExit(StimulusTimeoutMs))
                {
                    //◆ Kill only requests termination; it neither waits for nor confirms the exit, and neither
                    //◆ does the using block's own Dispose below. Join with the same bounded wait already used
                    //◆ above so this helper never claims the child is gone without having actually observed
                    //◆ it - whatever that join finds, the timeout already decided is the one failure reported.
                    child.Kill();
                    child.WaitForExit(StimulusTimeoutMs);
                    throw new TimeoutException("junction stimulus timed out");
                }
                if (child.ExitCode != 0) throw new InvalidOperationException("junction stimulus failed");
            }
            if ((File.GetAttributes(link) & FileAttributes.ReparsePoint) == 0)
                throw new InvalidOperationException("junction stimulus was not established");
        }
    }
}
