//◆ Declares owed current native startup admission, refusal and final-report meaning.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: Native path admission avoids deleted private per-store path quotas.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class RuntimeCommandStartupProductTest
    {
        //◆ Mode-selected native inputs refuse before source work; healthy follow-up progresses. Final exits
        //◆ preserve0/1/2/3 distinctions.
        [Fact]
        public void RuntimeCommand_RefusesWithExit2BeforeAnyRoot_WhenTheModeOrItsArgumentsAreMalformed()
        { throw new System.NotImplementedException(); }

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

        //◆ At the actual finite staged-output cap, compare a deliberately undersized refusal (zero bytes on
        //◆ stdout, owned stage removed) with a healthy follow-up call under the ordinary bound. This claim was
        //◆ first declared in RuntimeReviewFormattingCooperationTest, which cannot launch the real EXE from its
        //◆ own project (no reference to Runs_RuntimeCommands.Entry.csproj); that Fact stays owed, untouched,
        //◆ until a reviewed replacement is accepted here.
        [Fact]
        public void OfflineReview_RespectsExactWholeStageBoundAndRefusesWithoutPartialStdout()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                Dictionary<string, string> tiny = command.CompleteEnvironment();
                tiny["MEGA_REVIEW_MAX_OUTPUT_BYTES"] = "1";
                CommandRun refused = command.Run(tiny, 30000,
                    "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(refused.Launch.NormalCompletion && refused.Launch.SingleProcess, refused.Describe());
                Assert.Equal(2, refused.Launch.ExitCode);
                Assert.Equal("", refused.Output);

                CommandRun healthy = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(healthy.Launch.NormalCompletion && healthy.Launch.SingleProcess, healthy.Describe());
                Assert.Equal(0, healthy.Launch.ExitCode);
                Assert.Contains("items: 0", healthy.Output);
            });
        }

        [Fact]
        public void RuntimeCommand_RefusesMalformedExecutionIds_BeforeAnyRecoveryDispatchWaitOrRead()
        { throw new System.NotImplementedException(); }

        [Fact]
        public void RuntimeCommand_RefusesMalformedOutputPaths_BeforeTheWaitOrEvidenceRead()
        { throw new System.NotImplementedException(); }

        //◇ Two independent missing-setting shapes: a classic numeric budget, and this freeze's new
        //◇ OperatorStageRoot (the standard TEMP variable), both refused before any root construction.
        [Fact]
        public void RuntimeCommand_RefusesWithExit2_WhenAModeRequiredSettingIsMissingOrNotAPositiveFiniteValue()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                Dictionary<string, string> missingReadBudget = command.CompleteEnvironment();
                missingReadBudget.Remove("MEGA_OPERATOR_READ_TIMEOUT_MS");
                CommandRun first = command.Run(missingReadBudget, 30000,
                    "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(first.Launch.NormalCompletion && first.Launch.SingleProcess, first.Describe());
                Assert.Equal(2, first.Launch.ExitCode);

                Dictionary<string, string> missingTemp = command.CompleteEnvironment();
                missingTemp.Remove("TEMP");
                CommandRun second = command.Run(missingTemp, 30000,
                    "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(second.Launch.NormalCompletion && second.Launch.SingleProcess, second.Describe());
                Assert.Equal(2, second.Launch.ExitCode);
            });
        }

        //◇ A relative MEGA_DATA_ROOT is refused by StartupPaths.Admit before any read; a NUL-bearing value
        //◇ cannot be carried through a real Win32 environment block at all (CONVENTIONS: that boundary is
        //◇ the OS's own, not this process's), so only the relative-path shape is exercised here.
        [Fact]
        public void RuntimeCommand_RefusesWithExit2_WhenAConfiguredPathIsNotAnExistingLocalPhysicalPath()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                Dictionary<string, string> relative = command.CompleteEnvironment();
                relative["MEGA_DATA_ROOT"] = "relative\\data";
                CommandRun run = command.Run(relative, 30000,
                    "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(2, run.Launch.ExitCode);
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
                Dictionary<string, string> environment = command.CompleteEnvironment();
                //◆ Startup admits the evidence-settings location by existence only; its content is never read
                //◆ on this course, because no activation occurs, so this placeholder claims no valid policy.
                string settings = environment["MEGA_EVIDENCE_SETTINGS"];
                Directory.CreateDirectory(Path.GetDirectoryName(settings));
                File.WriteAllBytes(settings, new byte[0]);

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
            });
        }

        [Fact]
        public void FinalWait_RunsToItsReport_WhenTheOperatorReadBudgetIsNotConfigured()
        { throw new System.NotImplementedException(); }

        [Fact]
        public void FinalWait_ReportsUnavailableSelectionWhenBindingIsAbsentFromPhysicalDiscovery()
        { throw new System.NotImplementedException(); }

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
        //◆ pinned stock FitSharp runner starts the real fixture, the fixture starts this shipping EXE as the
        //◆ private live host, the host's authenticated server serves that exact runner, and the course runs
        //◆ activate, authored rows against the case's own local page, end with its foreground release, and then
        //◆ a second test on the same runner. The two activations must carry different execution identities, so
        //◆ the next test is a new execution rather than an adopted one, every authored row answers Passed with
        //◆ no detail, and both ends must actually answer Released. Dispose answers void per its documented
        //◆ idempotent-retire contract, so cleanup is required explicitly rather than inferred from a clean exit
        //◆ code. The runner exits normally and the owned Job drains, so no host, browser or worker is left.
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
    }
}
