//◆ Scope: Checks startup admission, owned exit, review output and final reports through the shipping runtime.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class RuntimeCommandStartupProductTest
    {
        //◆ Scope:        Native mode and argument admission before source work, including the Live PID and
        //◆               start-ticks ceilings, the bounded one-line refusal on stderr and a silent healthy
        //◆               follow-up. Preserve separate exit meanings.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use no arguments and an unknown reserved flag with a sentinel value, plus one literal each
        //◇               just over the Live PID and start-ticks ceilings.
        //◇   Because:    All four refuse before root work. Empty stdout and omission of the actual sentinel preserve
        //◇               the diagnostic boundary.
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

                command.StagePrivateRuntimePackage();
                Assert.True(File.Exists(command.DerivedSettingsFile), command.DerivedSettingsFile);

                CommandRun overflowPid = command.Run(command.CompleteEnvironment(), 30000,
                    "ep", "2147483648", "0", new string('a', 64));
                Assert.True(overflowPid.Launch.NormalCompletion && overflowPid.Launch.SingleProcess, overflowPid.Describe());
                Assert.Equal(2, overflowPid.Launch.ExitCode);
                Assert.Equal("", overflowPid.Output);
                Assert.Equal("invalid invocation: the runner PID is not a positive invariant decimal",
                    overflowPid.Error.Trim());

                CommandRun overflowTicks = command.Run(command.CompleteEnvironment(), 30000,
                    "ep", "1", "3155378976000000000", new string('a', 64));
                Assert.True(overflowTicks.Launch.NormalCompletion && overflowTicks.Launch.SingleProcess, overflowTicks.Describe());
                Assert.Equal(2, overflowTicks.Launch.ExitCode);
                Assert.Equal("", overflowTicks.Output);
                Assert.Equal("invalid invocation: the runner start UTC ticks is not an invariant decimal",
                    overflowTicks.Error.Trim());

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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Set retired names to formerly effective or refused values and observe a real kick drain over
        //◇               the supplied root.
        //◇   Because:    An old reader or override would take the wrong image/path or refuse. Exact worker launch
        //◇               arguments remain the separate recovery cohort's proof.
        [Fact]
        public void RuntimeCommand_KicksRecoveryIgnoringFormerImagePolicyAndLimitInputs_NamingTheImageItAlreadyRuns()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                Dictionary<string, string> ignored = command.CompleteEnvironment();
                foreach (string retired in RetiredInputs)
                    Assert.False(ignored.ContainsKey(retired), retired + " is still part of a complete environment");
                ignored["MEGA_RUNTIME_EXECUTABLE"] = Path.Combine(command.Root, "no-such-build", "Mega.Other.exe");
                ignored["MEGA_EVIDENCE_SETTINGS"] = Path.Combine(command.Root, "no-such-policy.settings");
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Omit the required N: prefix from the locate cursor.
        //◇   Because:    The argument layer refuses before any locate or root read.
        [Fact]
        public void OfflineReview_RefusesWithExit2BeforeAnyRead_WhenTheViewOrItsFieldsAreMalformed()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                CommandRun run = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "locate", "--after", "not-a-token", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(2, run.Launch.ExitCode);
                Assert.Equal("", run.Output);
                Assert.Equal("invalid invocation: --after for locate must be \"1:\" or \"0:\" followed by a nonempty folder key",
                    run.Error.Trim());
            });
        }

        //◆ Scope:
        //◆   Covers:     Evidence role is singleton; row roles repeat. Exact parse and deployment refusals differ.
        //◆   Excludes:   An artifact read; the deliberately missing data-root setting stops admitted arguments.
        [Fact]
        public void OfflineReview_EvidenceRoleCannotRepeat_WhileRowRolesRemainRepeatable()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string[] before = Directory.GetFileSystemEntries(command.DataRoot, "*", SearchOption.AllDirectories);
                Dictionary<string, string> environment = command.CompleteEnvironment();
                environment.Remove("MEGA_DATA_ROOT");
                string output = Path.Combine(command.Root, "unused-evidence.bin");
                string[] common = { "--mega-review", "evidence", "--execution", "e", "--activation", "a",
                    "--artifact", "artifact", "--representation", "mp4", "--rule", "qualification-rule",
                    "--length", "1", "--sha256", new string('0', 64), "--out-file", output };
                string[][] suffixes = {
                    new[] { "--role", "VideoOutput" },
                    new[] { "--role", "VideoOutput", "--role", "AdmittedStill" },
                    new[] { "--role", "AdmittedStill", "--role", "AdmittedStill" },
                    new[] { "--role", "VideoOutput", "--artifact", "other" }
                };
                string[] reasons = { "deployment refused: MEGA_DATA_ROOT is missing",
                    "invalid invocation: --role is a singleton flag and cannot repeat",
                    "invalid invocation: --role is a singleton flag and cannot repeat",
                    "invalid invocation: --artifact is a singleton flag and cannot repeat" };
                for (int at = 0; at < suffixes.Length; at++)
                {
                    var arguments = new List<string>(common);
                    arguments.AddRange(suffixes[at]);
                    CommandRun answer = command.Run(environment, 30000, arguments.ToArray());
                    Assert.True(answer.Launch.NormalCompletion && answer.Launch.SingleProcess, answer.Describe());
                    Assert.Equal(2, answer.Launch.ExitCode);
                    Assert.Equal("", answer.Output);
                    Assert.Equal(reasons[at], answer.Error.Trim());
                }
                CommandRun rows = command.Run(environment, 30000, "--mega-review", "rows", "--execution", "e",
                    "--activation", "a", "--role", "VideoOutput", "--role", "AdmittedStill");
                Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
                Assert.Equal(2, rows.Launch.ExitCode);
                Assert.Equal("", rows.Output);
                Assert.Equal("deployment refused: MEGA_DATA_ROOT is missing", rows.Error.Trim());
                Assert.False(File.Exists(output));
                Assert.Equal(before, Directory.GetFileSystemEntries(command.DataRoot, "*", SearchOption.AllDirectories));
            });
        }

        [Fact]
        public void OfflineReview_AcceptsTheMinimumSignedRepresentedTick_AndRefusesTheValueBelowIt()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                Dictionary<string, string> environment = command.CompleteEnvironment();
                CommandRun minimum = command.Run(environment, 30000, "--mega-review", "rows", "--execution",
                    "absent-execution", "--activation", "a1", "--represented-from",
                    "domain:-9223372036854775808", "--format", "json");
                Assert.True(minimum.Launch.NormalCompletion && minimum.Launch.SingleProcess, minimum.Describe());
                Assert.Equal(2, minimum.Launch.ExitCode);
                Assert.Equal("", minimum.Error);
                using (JsonDocument document = JsonDocument.Parse(minimum.Output))
                {
                    JsonElement coordinate = document.RootElement.GetProperty("request").GetProperty("filter")
                        .GetProperty("representedFrom");
                    Assert.Equal("domain", coordinate.GetProperty("clockDomain").GetString());
                    Assert.True(coordinate.GetProperty("sourceKnown").GetBoolean());
                    Assert.Equal("-9223372036854775808", coordinate.GetProperty("sourceTick").GetString());
                    Assert.Equal("Absent", document.RootElement.GetProperty("answer").GetProperty("status")
                        .GetString());
                }

                CommandRun below = command.Run(environment, 30000, "--mega-review", "rows", "--execution",
                    "absent-execution", "--activation", "a1", "--represented-from",
                    "domain:-9223372036854775809", "--format", "json");
                Assert.True(below.Launch.NormalCompletion && below.Launch.SingleProcess, below.Describe());
                Assert.Equal(2, below.Launch.ExitCode);
                Assert.Equal("", below.Output);
                Assert.StartsWith("invalid invocation:", below.Error);
            });
        }

        //◆ Scope:
        //◆   Covers:     An exact empty-locate stdout document, silent stderr and empty operator staging root
        //◆               afterwards.
        //◆   Excludes:   The retired public output-ceiling control. Page bounds do not configure the output writer
        //◆               ceiling.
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
                Assert.Equal("", healthy.Error);
                Assert.Empty(Directory.GetFileSystemEntries(environment["TEMP"]));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use admitted roots with empty execution/activation values across the applicable modes.
        //◇   Because:    This isolates parsing from worker origin-root equality and later dispatch or reads.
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
                Assert.Equal("", recovery.Output);
                Assert.Equal("invalid invocation: the recovery EXECUTION is empty", recovery.Error.Trim());

                CommandRun worker = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-shared-worker", command.DataRoot, "", "a1");
                Assert.True(worker.Launch.NormalCompletion && worker.Launch.SingleProcess, worker.Describe());
                Assert.Equal(2, worker.Launch.ExitCode);
                Assert.Equal("", worker.Output);
                Assert.Equal("invalid invocation: the shared-worker EXECUTION is empty", worker.Error.Trim());

                string[] after = Directory.GetFileSystemEntries(command.DataRoot, "*", SearchOption.AllDirectories);
                Assert.Equal(before, after);

                CommandRun review = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "rows", "--execution", "", "--activation", "a1",
                    "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(review.Launch.NormalCompletion && review.Launch.SingleProcess, review.Describe());
                Assert.Equal(2, review.Launch.ExitCode);
                Assert.Equal("", review.Output);
                Assert.Equal("invalid invocation: --execution requires a nonempty value", review.Error.Trim());

                string report = Path.Combine(command.Root, "malformed-ids-report.txt");
                CommandRun wait = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-final-wait", "--report-file", report, "--execution", "", "a1",
                    "--timeout-seconds", "0", "--poll-ms", "50");
                Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
                Assert.Equal(2, wait.Launch.ExitCode);
                Assert.Equal("", wait.Output);
                Assert.Equal("invalid invocation: --execution requires a nonempty value", wait.Error.Trim());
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use relative report and output paths.
        //◇   Because:    Their argument refusal occurs before FinalWait report staging or Review source work.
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
                Assert.Equal("", wait.Output);
                Assert.Equal("invalid invocation: --report-file must be an absolute path", wait.Error.Trim());
                Assert.False(File.Exists(Path.Combine(command.Root, relativeReport)));

                string relativeOut = Path.Combine("relative", "out.bin");
                CommandRun evidence = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-review", "evidence", "--out-file", relativeOut);
                Assert.True(evidence.Launch.NormalCompletion && evidence.Launch.SingleProcess, evidence.Describe());
                Assert.Equal(2, evidence.Launch.ExitCode);
                Assert.Equal("", evidence.Output);
                Assert.Equal("invalid invocation: --out-file must be an absolute path", evidence.Error.Trim());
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

        //◆ Scope:
        //◆   Covers:     Missing TEMP for Review, no partial answer and a working healthy twin.
        //◆   Excludes:   Retired tuning variables, or every possible missing storage input.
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

        //◆ Scope:
        //◆   Covers:     Relative MEGA_DATA_ROOT refusal with the exact path admission reason and no path echo,
        //◆               followed by a valid read.
        //◆   Excludes:   NUL-bearing environment input, which Win32 cannot carry as one value.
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

        //◇ CiteReliedOnFact:
        //◇   Source:     Contract.Interface___RuntimeCommandLine.md, storage root lengths.
        //◇   Fact:       The line names the setting, its maximum and the observed normalized length, and no path.
        private const string DataRootRefusal = "deployment refused: MEGA_DATA_ROOT must be at most 118 characters"
            + " after normalization for local video work (got 119)";
        private const string PublicationRootRefusal = "deployment refused: MEGA_PUBLICATION_ROOT must be at most 44"
            + " characters after normalization for staged video publication (got 45)";

        //◆ Scope:
        //◆   Covers:     SharedWorker, Recovery and Live refusal of a canonical data root of 119 characters and of a
        //◆               canonical publication root of 45, each beside a root at its own limit: the exact bounded
        //◆               line, exit 2, empty stdout and unchanged roots.
        //◆   Excludes:   Paths beneath an admitted root, which the WorkFiles owner cases establish, and admission at
        //◆               exactly 118 and 44, which the staged crash-state case establishes.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Run the worker refusals first, at a zero idle bound.
        //◇   Because:    Without admission the worker drains and exits 0, so the case fails there before it could
        //◇               launch a recovery worker or wait for a live peer.
        [Fact]
        public void ProducingModes_RefuseAStorageRootOverItsShippingLengthWithExit2_BeforeAnyProducerWork()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string data118 = AtLength(command.DataRootOfLength(118), 118);
                string data119 = AtLength(command.DataRootOfLength(119), 119);
                string publication44 = AtLength(command.PublicationRootOfLength(44), 44);
                string publication45 = AtLength(command.PublicationRootOfLength(45), 45);
                string execution = "mega-" + Guid.NewGuid().ToString("N");
                string digest = new string('a', 64);

                RefusedBeforeProducerWork(command, data119, publication44, DataRootRefusal,
                    "--mega-shared-worker", data119, execution, "a1", "0");
                RefusedBeforeProducerWork(command, data118, publication45, PublicationRootRefusal,
                    "--mega-shared-worker", data118, execution, "a1", "0");
                RefusedBeforeProducerWork(command, data119, publication44, DataRootRefusal,
                    "--mega-recover", execution, "a1");
                RefusedBeforeProducerWork(command, data118, publication45, PublicationRootRefusal,
                    "--mega-recover", execution, "a1");
                RefusedBeforeProducerWork(command, data119, publication44, DataRootRefusal, "ep", "1", "0", digest);
                RefusedBeforeProducerWork(command, data118, publication45, PublicationRootRefusal,
                    "ep", "1", "0", digest);
            });
        }

        //◆ Scope:
        //◆   Covers:     One shipping worker over a 118-character data root and a distinct 44-character publication
        //◆               root, with shipping execution identities, publishing a finalized crash state's Record pair.
        //◆   Excludes:   Video. The staged video at both limits is established at the WorkFiles owner.
        [Fact]
        public void SharedWorker_PublishesAStagedCrashState_WhenItsRootsAreExactlyAtTheirShippingLengths()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string data118 = AtLength(command.DataRootOfLength(118), 118);
                string publication44 = AtLength(command.PublicationRootOfLength(44), 44);
                ExecutionBinding published = PublishAndDischargeStagedCrashState(command, data118, publication44);
                Assert.Equal(64, published.ExecutionId.Length);
                Assert.True(File.Exists(Path.Combine(publication44, published.ExecutionId.ToLowerInvariant(),
                    "commands.mrf")), "the published namespace holds no Commands stream at " + publication44);
            });
        }

        //◆ Scope:
        //◆   Covers:     Admission counts the canonical root: a reducible segment and a trailing separator that make
        //◆               the configured text longer than the limit are admitted. A short 8.3 alias of a 45-character
        //◆               publication root is refused with its normalized length.
        //◆ Precondition:
        //◆   Requires:   The test volume gives the 45-character root a shorter 8.3 alias.
        //◆   By:         ShippingRuntimeCommand.ShortAliasOf fails the arrangement otherwise.
        [Fact]
        public void ProducingModes_CountTheNormalizedStorageRoot_NotItsConfiguredSpelling()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string data118 = AtLength(command.DataRootOfLength(118), 118);
                string publication44 = AtLength(command.PublicationRootOfLength(44), 44);
                string publication45 = AtLength(command.PublicationRootOfLength(45), 45);
                string reducible = data118 + "\\.";
                string separated = publication44 + "\\";
                Assert.True(reducible.Length > 118 && separated.Length > 44, reducible + " | " + separated);

                CommandRun admitted = command.Run(Roots(command, reducible, separated), 60000,
                    "--mega-shared-worker", data118, "mega-" + Guid.NewGuid().ToString("N"), "a1", "0");
                Assert.True(admitted.Launch.NormalCompletion && admitted.Launch.SingleProcess, admitted.Describe());
                Assert.True(admitted.Launch.ExitCode == 0, admitted.Describe());
                Assert.Equal("", admitted.Error);

                string alias = ShippingRuntimeCommand.ShortAliasOf(publication45);
                Assert.True(alias.Length <= 44, alias);
                RefusedBeforeProducerWork(command, command.DataRoot, alias, PublicationRootRefusal,
                    "--mega-shared-worker", command.DataRoot, "mega-" + Guid.NewGuid().ToString("N"), "a1", "0");
            });
        }

        //◆ Scope:
        //◆   Covers:     Review and FinalWait read as before over a 119-character data root and a 45-character
        //◆               publication root.
        [Fact]
        public void ReadOnlyModes_ReadAsBefore_WhenTheStorageRootsExceedTheProducingLengths()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                Dictionary<string, string> overlong = Roots(command,
                    AtLength(command.DataRootOfLength(119), 119), AtLength(command.PublicationRootOfLength(45), 45));
                CommandRun review = command.Run(overlong, 30000,
                    "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(review.Launch.NormalCompletion && review.Launch.SingleProcess, review.Describe());
                Assert.True(review.Launch.ExitCode == 0, review.Describe());
                Assert.Contains("items: 0", review.Output);
                Assert.Equal("", review.Error);

                string report = Path.Combine(command.Root, "overlong-roots-report.txt");
                CommandRun wait = command.Run(overlong, 30000,
                    "--mega-final-wait", "--empty", "--report-file", report, "--timeout-seconds", "0", "--poll-ms", "50");
                Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
                Assert.True(wait.Launch.ExitCode == 0, wait.Describe());
                Assert.Contains("exit: Ready (0)", File.ReadAllText(report));
            });
        }

        //◆ Invariant:    The decisive length is asserted here on the canonical text, not taken from the arrangement.
        private static string AtLength(string root, int length)
        {
            Assert.Equal(length, Path.GetFullPath(root).TrimEnd('\\').Length);
            return root;
        }

        private static Dictionary<string, string> Roots(ShippingRuntimeCommand command, string dataRoot,
            string publicationRoot)
        {
            Dictionary<string, string> environment = command.CompleteEnvironment();
            environment["MEGA_DATA_ROOT"] = dataRoot;
            environment["MEGA_PUBLICATION_ROOT"] = publicationRoot;
            return environment;
        }

        //◆ Invariant:    A refusal leaves both configured roots exactly as they were and names neither path.
        private static void RefusedBeforeProducerWork(ShippingRuntimeCommand command, string dataRoot,
            string publicationRoot, string expected, params string[] arguments)
        {
            string[] dataBefore = Directory.GetFileSystemEntries(dataRoot, "*", SearchOption.AllDirectories);
            string[] publicationBefore = Directory.GetFileSystemEntries(publicationRoot, "*",
                SearchOption.AllDirectories);
            CommandRun run = command.Run(Roots(command, dataRoot, publicationRoot), 30000, arguments);
            Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
            Assert.True(run.Launch.ExitCode == 2, run.Describe());
            Assert.Equal("", run.Output);
            Assert.Equal(expected, run.Error.Trim());
            Assert.DoesNotContain(dataRoot, run.Error, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(publicationRoot, run.Error, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(dataBefore, Directory.GetFileSystemEntries(dataRoot, "*", SearchOption.AllDirectories));
            Assert.Equal(publicationBefore, Directory.GetFileSystemEntries(publicationRoot, "*",
                SearchOption.AllDirectories));
        }

        //◆ Scope:
        //◆   Covers:     The shipping live host with real composition and this process as the expected runner, which
        //◆               never connects. The host exits 1 through the unused admission and joined cleanup route.
        //◆   Excludes:   Retirement of an actually served healthy connection.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the endpoint deliberately undialed.
        //◇   Because:    The course reaches the first unused-admission close instead of waiting for an established
        //◇               peer.
        [Fact]
        public void LiveHost_ExitsOneAfterOwnedRetirement_WhenNoAuthenticatedPeerArrivesWithinTheExchangeBudget()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                //◆ Scope:
                //◆   Covers:     A private stage with the stage-derived active policy path admitted by existence.
                //◆   Excludes:   Content resolution. No activation occurs.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the worker two distinct, existing admitted roots.
        //◇   Because:    The refusal must be exact origin-root inequality rather than a nonexistent or invalid path.
        [Fact]
        public void SharedWorker_RefusesWithExit2BeforeAnyDispatch_WhenRootIsNotTheConfiguredOriginRoot()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string execution = "mega-" + Guid.NewGuid().ToString("N");
                CommandRun run = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-shared-worker", command.PublicationRoot, execution, "a1", "0");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(2, run.Launch.ExitCode);
                Assert.Equal("", run.Output);
                Assert.Equal("", run.Error);
                //◆ BoundInference:
                //◆   From:       Only ROOT changes on the healthy follow-up; the mismatch issues no reason text.
                //◆   Warrants:   The same environment and argument shape admit the configured origin.
                CommandRun healthy = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-shared-worker", command.DataRoot, execution, "a1", "0");
                Assert.True(healthy.Launch.NormalCompletion && healthy.Launch.SingleProcess, healthy.Describe());
                Assert.Equal(0, healthy.Launch.ExitCode);
                Assert.Equal("", healthy.Output);
                Assert.Equal("", healthy.Error);
            });
        }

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
                Assert.Equal("", missingActivation.Output);
                Assert.Equal("invalid invocation: --mega-shared-worker requires ROOT EXECUTION ACTIVATION and an optional IDLE_MS",
                    missingActivation.Error.Trim());

                CommandRun invalidIdle = command.Run(command.CompleteEnvironment(), 30000,
                    "--mega-shared-worker", command.DataRoot, execution, "a1", "-1");
                Assert.True(invalidIdle.Launch.NormalCompletion && invalidIdle.Launch.SingleProcess,
                    invalidIdle.Describe());
                Assert.Equal(2, invalidIdle.Launch.ExitCode);
                Assert.Equal("", invalidIdle.Output);
                Assert.Equal("invalid invocation: the shared-worker IDLE_MS is not a nonnegative invariant decimal",
                    invalidIdle.Error.Trim());
                Assert.Equal(before, Directory.GetFileSystemEntries(command.DataRoot, "*", SearchOption.AllDirectories));
            });
        }

        //◆ Scope:
        //◆   Covers:     An unchanged authenticated unsupported head beside actual publication, handoff and release
        //◆               of healthy work, followed by normal single-process exit 1 at zero idle.
        //◆   Excludes:   Treating other corruption or transient I/O as decisive, and loaded execution timing.
        [Fact]
        public void SharedWorker_PublishesHealthyWorkAndExitsUnavailable_WhenAnotherHeadHasAnUnsupportedVersion()
        {
            ShippingRuntimeCommand.WithRoots("unsupported-worker-head", command =>
            {
                SourceRead before;
                RecordedExecutionSeed seed = StageCrashState(command.DataRoot, out before);
                const string unsupportedId = "mega-unsupported-census";
                string path = CensusCommands(seed.Root, unsupportedId);
                byte[] unsupported = UnsupportedHead(path);
                AssertUnsupportedHead(seed.Root, unsupportedId);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Give this zero-idle worker its own finite watchdog instead of the crash helper's.
                //◇   Because:    Its required exit is unavailable, after healthy work settles, never an idle deadline.
                CommandRun run = command.Run(command.CompleteEnvironment(), 15000,
                    "--mega-shared-worker", command.DataRoot, seed.Binding.ExecutionId,
                    seed.Binding.ActivationId, "0");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(1, run.Launch.ExitCode);
                AssertCrashStatePublished(seed, before, command.PublicationRoot);
                Assert.Equal(unsupported, File.ReadAllBytes(path));
                AssertUnsupportedHead(seed.Root, unsupportedId);
            });
        }

        //◆ Scope:
        //◆   Covers:     Normal single-process exit 0 from the shipping worker on an empty root at zero idle.
        //◆   Excludes:   Counting censuses, directly checking Run/Waiter cleanup or reaching an actual execution.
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

        //◆ Scope:
        //◆   Covers:     First and last page reads across two matching censuses, then normal worker exit at zero idle.
        //◆   Excludes:   An elapsed-time threshold and recovery of an activated execution.
        [Fact]
        public void SharedWorker_CompletesASecondMatchingCensusBeforeExit_WhenIdleBoundIsZero()
        {
            CensusCourse(false);
        }

        //◆ Scope:
        //◆   Covers:     Reset after an unreadable first page and restart after a later change in visited names.
        //◆   Excludes:   A pass expiring on the same page and recovery of an activated execution.
        [Fact]
        public void SharedWorker_RequiresAFreshMatchAfterAnUnreadablePageAndChangedCensus_WhenIdleBoundIsZero()
        {
            CensusCourse(true);
        }

        private static void CensusCourse(bool interruptCensus)
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var root = new StorageRoot(command.DataRoot);
                string firstPath = CensusCommands(root, "mega-census-a");
                string lastPath = CensusCommands(root, "mega-census-z");
                string unreadPath = interruptCensus ? CensusCommands(root, "mega-census-b") : null;
                int quietFolders = interruptCensus ? 62 : 63;
                for (int folder = 0; folder < quietFolders; folder++)
                    Directory.CreateDirectory(Path.Combine(command.DataRoot, "mega-census-m" + folder));

                FileOpenOplock first = null;
                FileOpenOplock last = null;
                FileStream denyRead = null;
                Task<CommandRun> worker = null;
                try
                {
                    first = FileOpenOplock.Open(firstPath);
                    last = FileOpenOplock.Open(lastPath);
                    worker = Task.Factory.StartNew(() => command.Run(command.CompleteEnvironment(), 60000,
                        "--mega-shared-worker", command.DataRoot, "mega-census-absent", "a1", "0"),
                        TaskCreationOptions.LongRunning);
                    int expectedCensuses = interruptCensus ? 5 : 2;
                    for (int census = 1; census <= expectedCensuses; census++)
                    {
                        Assert.True(CensusOpenPrecedesExit(first, worker), "worker exited before first page of census " + census);
                        if (census > 1) last = FileOpenOplock.Open(lastPath);
                        first.Close();
                        Assert.True(CensusOpenPrecedesExit(last, worker), "worker exited before last page of census " + census);
                        if (interruptCensus)
                        {
                            switch (census)
                            {
                                case 1:
                                    denyRead = new FileStream(unreadPath, FileMode.Open, FileAccess.Read, FileShare.None);
                                    break;
                                case 2:
                                    denyRead.Dispose();
                                    denyRead = null;
                                    break;
                                case 3:
                                    Directory.CreateDirectory(Path.Combine(command.DataRoot, "mega-census-y"));
                                    break;
                            }
                        }
                        first = FileOpenOplock.Open(firstPath);
                        last.Close();
                    }
                    Assert.False(CensusOpenPrecedesExit(first, worker), "worker continued after census " + expectedCensuses);
                }
                finally
                {
                    denyRead?.Dispose();
                    first?.Close();
                    last?.Close();
                    if (worker != null)
                    {
                        CommandRun ended = worker.GetAwaiter().GetResult();
                        Assert.True(ended.Launch.CleanupConfirmed && ended.Launch.LiveMembers == 0, ended.Describe());
                    }
                }
            });
        }

        private static string CensusCommands(StorageRoot root, string executionId)
        {
            var time = TimeProvider.System;
            var cut = new MonotonicCut(time.GetTimestamp(), TimeSpan.FromSeconds(10));
            var binding = new ExecutionBinding(root, executionId, "census-activation");
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(time, 1048576L);
            RecordOpenAnswer opened = facts.Control.Open(binding, RecordOpenPurpose.Live, cut, CancellationToken.None);
            RecordCloseAnswer closed = facts.Control.Close(cut, CancellationToken.None);
            Assert.Equal(RecordOpenStatus.Opened, opened.Status);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            Assert.Null(opened.Activation);
            string path = Assert.Single(Directory.GetFiles(Path.Combine(root.Identity, executionId)));
            Assert.Equal(opened.Commands.End, new FileInfo(path).Length);
            return path;
        }

        //◆ Scope:        Change only a head's version digit and authenticate the declared genesis-frame envelope.
        private static byte[] UnsupportedHead(string path)
        {
            byte[] frame = File.ReadAllBytes(path);
            Assert.Equal(0x3146524D, BitConverter.ToInt32(frame, 0));
            int payloadBytes = BitConverter.ToInt32(frame, 4);
            Assert.Equal(0L, BitConverter.ToInt64(frame, 8));
            Assert.Equal(16 + payloadBytes + 32, frame.Length);
            int characters = BitConverter.ToInt32(frame, 21);
            Assert.InRange(characters, 1, (payloadBytes - 9) / 2);
            int digit = 16 + 9 + (characters - 1) * 2;
            Assert.InRange(frame[digit], (byte)'0', (byte)'9');
            Assert.Equal((byte)0, frame[digit + 1]);
            frame[digit] = frame[digit] == (byte)'9' ? (byte)'8' : (byte)'9';
            byte[] chained = new byte[32 + 16 + payloadBytes];
            Buffer.BlockCopy(frame, 0, chained, 32, 16 + payloadBytes);
            using (SHA256 digest = SHA256.Create())
                Buffer.BlockCopy(digest.ComputeHash(chained), 0, frame, 16 + payloadBytes, 32);
            File.WriteAllBytes(path, frame);
            return frame;
        }

        private static void AssertUnsupportedHead(StorageRoot root, string executionId)
        {
            var clock = TimeProvider.System;
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(clock, 1048576L);
            ActivationRead read = facts.Read.DiscoverActivation(root, executionId,
                new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10)), CancellationToken.None);
            Assert.Equal(RecordReadStatus.Unavailable, read.Status);
            Assert.True(read.UnsupportedFormat);
        }

        private static bool CensusOpenPrecedesExit(FileOpenOplock marker, Task<CommandRun> worker)
        {
            Stopwatch watchdog = Stopwatch.StartNew();
            while (watchdog.Elapsed < TimeSpan.FromSeconds(10))
            {
                if (marker.WaitBreak(TimeSpan.FromMilliseconds(20))) return true;
                if (!worker.IsCompleted) continue;
                CommandRun ended = worker.GetAwaiter().GetResult();
                Assert.True(ended.Launch.NormalCompletion && ended.Launch.SingleProcess && ended.Launch.ExitCode == 0,
                    ended.Describe());
                return marker.WaitBreak(TimeSpan.Zero);
            }
            throw new InvalidOperationException("Neither the census marker nor a clean worker exit was observed.");
        }

        //◆ Scope:
        //◆   Covers:     Normal single-process exit 0 where the real fixed 64-item dispatch window cannot hold
        //◆               every quiet folder in one page, so a genuine second page is read, plus a positive 500 ms
        //◆               idle argument reaching a quiet complete census.
        //◆   Excludes:   MEGA_DISPATCH_WINDOW_ITEMS, which this run never sets: the dispatch window is the fixed
        //◆               64-item profile value, not an override. Discriminating a quiet-state reset at an
        //◆               incomplete page from a bypassed idle bound needs a new timing seam and is not proved here.
        [Fact]
        public void SharedWorker_IdlesOutAfterAPositiveInactivityBound_WhenItsQuietRootNeedsSeveralTraversalPages()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                const int QuietFolders = 70;
                for (int folder = 0; folder < QuietFolders; folder++)
                    Directory.CreateDirectory(Path.Combine(command.DataRoot, "mega-quiet-" + folder));
                CommandRun run = command.Run(command.CompleteEnvironment(), 60000,
                    "--mega-shared-worker", command.DataRoot, "mega-" + Guid.NewGuid().ToString("N"), "a1", "500");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(0, run.Launch.ExitCode);
            });
        }

        //◆ Scope:
        //◆   Covers:     One launch of the actual shipping worker over a staged state whose owner finalized
        //◆               its record and departed before its first publication row. The worker publishes the
        //◆               finalized row's own accepted pair, binds the handoff its dead owner never bound, and
        //◆               its exit course retires the course so the origin's Commands writer is released.
        //◆   Excludes:   Killing the original process. Only the post-exit release observer uses a substituted
        //◆               host reading.
        //◆ BoundInference:
        //◆   From:       Worker exit 0 and independently observed writer exclusion after publication and handoff.
        //◆   Warrants:   The earlier custody disclosure did not make the completed shutdown fail.
        //◆ Invariant:    Normal single-process completion inside the bound is asserted before any outcome of
        //◆               the run is read, so no timeout and no forced cleanup can pass.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Stage a sample rather than a window.
        //◇   Because:    The sample establishes the Evidence prefix for publication without introducing a video job.
        [Fact]
        public void SharedWorker_PublishesAndDischargesAStagedCrashState_WhenItsOwnerFinalizedBeforeItsFirstPublicationRow()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
                PublishAndDischargeStagedCrashState(command, command.DataRoot, command.PublicationRoot));
        }

        //◆ Duty:
        //◆   Actor:      Staged crash-state course.
        //◆   Do:         Seed the finalized, departed owner under dataRoot. Launch one shipping worker configured
        //◆               with dataRoot and publicationRoot, then assert its publication, handoff and release.
        private static ExecutionBinding PublishAndDischargeStagedCrashState(ShippingRuntimeCommand command,
            string dataRoot, string publicationRoot)
        {
            SourceRead before;
            RecordedExecutionSeed seed = StageCrashState(dataRoot, out before);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Freeze IDLE_MS at zero for this launch.
            //◇   Because:    The worker can retire on a matching census without an additional idle wait.
            CommandRun run = command.Run(Roots(command, dataRoot, publicationRoot), 120000,
                "--mega-shared-worker", dataRoot, seed.Binding.ExecutionId,
                seed.Binding.ActivationId, "0");
            Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
            AssertCrashStatePublished(seed, before, publicationRoot);
            Assert.True(run.Launch.ExitCode == 0, "the shared worker did not report a clean exit after"
                + " publication, handoff and writer release: " + run.Describe());
            return seed.Binding;
        }

        private static RecordedExecutionSeed StageCrashState(string dataRoot, out SourceRead before)
        {
            var seed = new RecordedExecutionSeed(dataRoot,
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

            //◆ Invariant:    The staged state is finalized with its own bound Evidence extent and holds
            //◆               no publication and no handoff.
            before = seed.ReadSources();
            Assert.NotNull(before.Finalized);
            Assert.NotNull(before.Finalized.Evidence);
            Assert.NotNull(before.FinalizedCommands);
            Assert.Empty(RowsOf(seed, CommandFactKind.Publication));
            Assert.Empty(RowsOf(seed, CommandFactKind.Handoff));
            return seed;
        }

        private static void AssertCrashStatePublished(RecordedExecutionSeed seed, SourceRead before,
            string publicationRoot)
        {
            //◆ Invariant:    Each of the two published rows names the finalized row's own two extents,
            //◆               read back through the record's own file and reader.
            RecordedCommand[] published = RowsOf(seed, CommandFactKind.Publication);
            Assert.Equal(2, published.Length);
            PublicationFact local = Published(published, PublicationScope.Local);
            PublicationFact configured = Published(published, PublicationScope.Configured);
            Assert.Equal("recovered-published-local-" + seed.Binding.ExecutionId, local.Identity);
            Assert.Equal("recovered-published-configured-" + seed.Binding.ExecutionId, configured.Identity);
            Assert.Equal(PublicationStanding.Verified, local.Standing);
            Assert.Equal(PublicationStanding.Verified, configured.Standing);
            Assert.Equal(publicationRoot, configured.Destination);
            foreach (RecordedCommand row in published)
            {
                Assert.Equal(before.FinalizedCommands.End, row.Publication.Commands.End);
                Assert.Equal(before.FinalizedCommands.ChainDigest, row.Publication.Commands.ChainDigest);
                Assert.Equal(before.Finalized.Evidence.End, row.Publication.Evidence.End);
                Assert.Equal(before.Finalized.Evidence.ChainDigest, row.Publication.Evidence.ChainDigest);
            }

            //◆ Invariant:    The finalization stands exactly as it was, and the handoff this worker bound
            //◆               sits in the operational tail claiming no Evidence extent of its own.
            SourceRead after = seed.ReadSources();
            Assert.Equal(before.Finalized.Identity, after.Finalized.Identity);
            Assert.Equal(before.Finalized.Evidence.End, after.Finalized.Evidence.End);
            Assert.Equal(before.FinalizedCommands.End, after.FinalizedCommands.End);
            RecordedCommand handoffRow = Assert.Single(RowsOf(seed, CommandFactKind.Handoff));
            HandoffFact handoff = handoffRow.Handoff;
            Assert.Equal("recovered-handoff-" + seed.Binding.ExecutionId, handoff.Identity);
            Assert.Null(handoff.Evidence);
            Assert.Equal(RecordFault.Unestablished, handoff.EvidenceFault);

            //◆ BoundInference:
            //◆   From:       WriterExcluded observed independently after that process exited.
            //◆   Warrants:   No writer holds this execution's own Commands file, and the handoff is
            //◆               readable there.
            ReleaseRead release = seed.ReleasedHandoff();
            Assert.Equal(ReleaseReadStatus.WriterExcluded, release.Status);
            Assert.NotNull(release.Handoff);

            //◆ BoundInference:
            //◆   From:       Settled and Discharged from the real release observer over that same record.
            //◆   Warrants:   The predecessor a successor would be refused for is settled.
            LiveObligationsOffer live = ExecutionObligationsBox.CreateLive(TimeSpan.FromSeconds(30),
                TimeProvider.System, seed.Read, new DepartedHostReading(seed.Host), new UnlaunchedWorker());
            ILiveHandoff observer = live.Handoff;
            SettlementAnswer settled = observer.ReadSettlement(new SettlementRequest(seed.Binding,
                handoff.Terminal.FactId, true, seed.Host, seed.Cut()), CancellationToken.None);
            Assert.Equal(SettlementStatus.Settled, settled.Status);
            Assert.Equal(SettlementBasis.Discharged, settled.Basis);
            Assert.Empty(settled.Blockers);
        }

        //◆ Invariant:    Establishes a real Evidence stream and closes no capture. Only the readings a
        //◆               sampler establishes carry a disposition.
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

        private static RecordedCommand[] RowsOf(RecordedExecutionSeed seed, CommandFactKind kind)
        {
            var found = new List<RecordedCommand>();
            foreach (RecordedCommand row in seed.CommandRows())
                if (row.Kind == kind) found.Add(row);
            return found.ToArray();
        }

        private static PublicationFact Published(RecordedCommand[] rows, PublicationScope scope)
        {
            var named = new List<PublicationFact>();
            for (int at = 0; at < rows.Length; at++)
                if (rows[at].Publication != null && rows[at].Publication.Scope == scope)
                    named.Add(rows[at].Publication);
            return Assert.Single(named);
        }

        //◆ Invariant:    Creates nothing, reports no creation and invents no process identity.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Supply a launch port that creates nothing.
        //◇   Because:    The public foreground offer also builds a kick, which this case never asks for, so
        //◇               its honest answer is the refusal of a composition with no independent image.
        private sealed class UnlaunchedWorker : IIndependentLaunch
        {
            public IndependentLaunchResult LaunchIndependent(IndependentLaunchRequest request,
                CancellationToken cancellation)
            {
                return new IndependentLaunchResult(IndependentLaunchDisposition.Refused,
                    IndependentCreation.NotCreated, null, 0, OwnedRefusal.InvalidImage);
            }
        }

        //◆ BoundInference:
        //◆   From:       NotPresent for exactly the identity asked about.
        //◆   Warrants:   The authorized absence the release observer requires.
        //◆   LeavesOpen: Whether this process exited and what its exit code was.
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

        //◆ Scope:
        //◆   Covers:     Real FinalWait report creation with exact exit text and a second CreateNew refusal at the same
        //◆               path.
        //◆   Excludes:   Adopting an existing report or creating its parent.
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
        public void FinalWait_RunsToItsReport_WhenTheFormerReadBudgetInputIsMissingMalformedOrOverflowing()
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
        public void Review_ReadsWhileIgnoringAnOverflowingFormerDispatchLimitInput()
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Select an absent execution under a live budget in a real empty root.
        //◇   Because:    NotLocated must outrank pending and answer exit 2. An already-ended cut exercises different
        //◇               precedence.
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
                Assert.True(File.Exists(report));
                string text = File.ReadAllText(report);
                Assert.Contains("selected: 1", text);
                Assert.Contains("0: NotLocated", text);
                Assert.Contains("exit: InvalidOrReportFailure (2)", text);
                Assert.Equal(2, run.Launch.ExitCode);
            });
        }

        //◆ Scope:
        //◆   Covers:     A missing parent producing native Unavailable, with a later healthy report target.
        //◆   Excludes:   The retired numeric path quota.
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
        private const string PassedRow = "Passed: ";

        //◆ Scope:        Pinned stock runner, real fixture and shipping host through authenticated activation, browser
        //◆               rows, foreground release, distinct same-runner successor, explicit void Dispose and drained
        //◆               owned Job.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use exact authored step positions and a local page with independent literal text.
        //◇   Because:    The product's own output cannot supply its expected results.
        [Fact]
        public void ShippingHost_ServesTheStockRunnerThroughActivateExecuteEndAndRelease_ThenTheNextTest()
        {
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "rs-attempt-1", "rs-invocation-1",
                    "rs-runner-1", "rs-script-1"),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup, "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "rs-attempt-2", "rs-invocation-2",
                    "rs-runner-2", "rs-script-2"),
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

            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.Equal(PassedRow, run.Answers[4]);
            Assert.Equal(PassedRow, run.Answers[5]);
            Assert.StartsWith("Released:", run.Answers[6]);
            Assert.Equal(Void, run.Answers[7]);

            Assert.Equal(PassedRow, run.Answers[11]);
            Assert.Equal(PassedRow, run.Answers[12]);
            Assert.StartsWith("Released:", run.Answers[13]);
            Assert.Equal(Void, run.Answers[14]);
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The expected reparse-chain refusal contract.
        //◇   Fact:       The literal checks category, setting and admission reason rather than exit 2 alone.
        private const string ReparseRefusal = "deployment refused: MEGA_DATA_ROOT is not an existing local "
            + "physical path: the configured path has a reparse point in its directory chain";

        //◆ Scope:
        //◆   Covers:     Real junction-at-root and junction-in-ancestor rejections through the shipping entry with the
        //◆               exact reparse-chain reason.
        //◆   Excludes:   Root-outward walk order. A leaf-first implementation could reach the same refusal in these
        //◆               arrangements.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a plain configured leaf under a real junction.
        //◇   Because:    The admission test must check ancestors as well as the selected leaf.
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

        //◇ CiteReliedOnFact:
        //◇   Source:     Windows local junction support in the selected test profile.
        //◇   Fact:       This case creates its own junction without requiring symlink privilege or a cross-box fixture.
        private const int StimulusTimeoutMs = 10000;
        private static void CreateJunction(string link, string target)
        {
            string root = Path.GetDirectoryName(link);
            string token = Guid.NewGuid().ToString("N");
            JobLaunchResult child = JobLaunch.Run(JobLaunch.Quote(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
                + " /d /c mklink /J \"" + link + "\" \"" + target + "\"", root,
                Path.Combine(root, "junction-" + token + ".out"),
                Path.Combine(root, "junction-" + token + ".err"), StimulusTimeoutMs, IntPtr.Zero);
            if (!child.NormalCompletion || child.ExitCode != 0)
                throw new InvalidOperationException("junction stimulus failed: " + child.Describe());
            if ((File.GetAttributes(link) & FileAttributes.ReparsePoint) == 0)
                throw new InvalidOperationException("junction stimulus was not established");
        }
    }
}
