// ◆ Product cases for the shipping runtime command EXE: startup refusals, the live host's owned exit without a peer,
//   final-wait create-new reports and empty-root offline locate; other review positives remain unproved.
using System;
using System.Collections.Generic;
using System.IO;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Owed Product Fact OfflineReview_RowsPrintEveryCommandField_OverARealRecord: run the shipping EXE
    //   --mega-review rows over a real published record of a live execution and parse each timeline command line
    //   with CommandFactText's grammar (REQ-022, REQ-038), and each lifecycle line with LifecycleFactText's
    //   (REQ-040). It must assert every field those grammars print against the executed command or the recorded
    //   loss, with exact values (untrimmed, Unicode with a supplementary character, TAB, empty), and an absent value
    //   must print none, never an empty string or a default. The real-path lane replaces this Constraint with that
    //   Fact in its own class.
    public sealed class RuntimeCommandStartupProductTest
    {
        private const string Digest = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        private const int RefusalBoundMs = 30000;
        private const int LiveBoundMs = 90000;

        [Fact]
        public void RuntimeCommand_RefusesWithExit2BeforeAnyRoot_WhenTheModeOrItsArgumentsAreMalformed()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                Dictionary<string, string> environment = command.CompleteEnvironment();
                AssertRefused(command, environment, "no arguments");
                AssertRefused(command, environment, "unknown mode", "--mega-bogus");
                AssertRefused(command, environment, "exactly 4 arguments", "endpoint-a", "1", "1");
                AssertRefused(command, environment, "exactly 4 arguments", "endpoint-a", "1", "1", Digest, "extra");
                AssertRefused(command, environment, "endpoint is empty", "", "1", "1", Digest);
                foreach (string pid in new[] { "0", "01", "2147483648", "-1", "+5", " 5" })
                    AssertRefused(command, environment, "runner PID", "endpoint-a", pid, "1", Digest);
                foreach (string ticks in new[] { "3155378976000000000", "1e5", "01" })
                    AssertRefused(command, environment, "runner start", "endpoint-a", "1", ticks, Digest);
                foreach (string digest in new[] { Digest.ToUpperInvariant(), Digest.Substring(1), Digest + "0", Digest.Substring(1) + "g" })
                    AssertRefused(command, environment, "authentication digest", "endpoint-a", "1", "1", digest);
                AssertRefused(command, environment, "exactly --mega-recover", "--mega-recover", "execution-1");
                AssertRefused(command, environment, "exactly --mega-recover", "--mega-recover", "execution-1", "activation-1", "extra");
                AssertRefused(command, environment, "nonempty", "--mega-recover", "execution-1", "");
                string report = Path.Combine(command.Root, "report.txt");
                AssertRefused(command, environment, "--report-file is required", "--mega-final-wait", "--empty");
                AssertRefused(command, environment, "exactly one of", "--mega-final-wait", "--report-file", report);
                AssertRefused(command, environment, "exactly one of", "--mega-final-wait", "--report-file", report, "--empty", "--execution", "execution-1", "activation-1");
                AssertRefused(command, environment, "duplicate --report-file", "--mega-final-wait", "--report-file", report, "--report-file", report, "--empty");
                AssertRefused(command, environment, "duplicate --empty", "--mega-final-wait", "--report-file", report, "--empty", "--empty");
                AssertRefused(command, environment, "--execution needs", "--mega-final-wait", "--report-file", report, "--execution", "execution-1");
                AssertRefused(command, environment, "--timeout-seconds accepts", "--mega-final-wait", "--report-file", report, "--empty", "--timeout-seconds", "86401");
                AssertRefused(command, environment, "--poll-ms accepts", "--mega-final-wait", "--report-file", report, "--empty", "--poll-ms", "49");
                AssertRefused(command, environment, "--poll-ms accepts", "--mega-final-wait", "--report-file", report, "--empty", "--poll-ms", "10001");
                AssertRefused(command, environment, "unknown final-wait token", "--mega-final-wait", "--report-file", report, "--empty", "--wait");
                Assert.False(File.Exists(report));
            }
        }

        [Fact]
        public void OfflineReview_RefusesWithExit2BeforeAnyRead_WhenTheViewOrItsFieldsAreMalformed()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                Dictionary<string, string> environment = command.CompleteEnvironment();
                string[] binding = { "--execution", "execution-1", "activation-1" };
                string[] time = { "domain-1", "true", "-5", "7", "Observed", "2026-10-26T11:24:24.0850000+00:00", "2026-10-26T11:24:24.0850001-04:30", "Interval", "10" };
                AssertRefused(command, environment, "review needs a VIEW", "--mega-review");
                AssertRefused(command, environment, "unknown review view", "--mega-review", "summary");
                AssertRefused(command, environment, "overview needs --execution", "--mega-review", "overview");
                AssertRefused(command, environment, "unknown overview token", Join(new[] { "--mega-review", "overview" }, binding, new[] { "--max-items", "1" }));
                AssertRefused(command, environment, "--max-items accepts 1 through 20", "--mega-review", "locate", "--max-items", "21", "--max-bytes", "1");
                AssertRefused(command, environment, "--max-bytes accepts", "--mega-review", "locate", "--max-items", "20", "--max-bytes", "0");
                AssertRefused(command, environment, "a resumed page needs", "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1", "--after-key", "k", "--from-start", "true");
                AssertRefused(command, environment, "a resumed page needs", "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1", "--after-key", "k", "--from-start", "True", "--clean-so-far", "false");
                AssertRefused(command, environment, "duplicate --execution", "--mega-review", "locate", "--execution", "a", "--execution", "b", "--max-items", "1", "--max-bytes", "1");
                AssertRefused(command, environment, "--role accepts", Join(new[] { "--mega-review", "rows" }, binding, new[] { "--max-items", "5", "--role", "videoInput" }));
                AssertRefused(command, environment, "--availability accepts", Join(new[] { "--mega-review", "rows" }, binding, new[] { "--max-items", "5", "--availability", "Missing" }));
                AssertRefused(command, environment, "--max-items accepts a positive Int32", Join(new[] { "--mega-review", "rows" }, binding, new[] { "--max-items", "2147483648" }));
                AssertRefused(command, environment, "--captured-from needs", Join(new[] { "--mega-review", "rows" }, binding, new[] { "--max-items", "5", "--captured-from" }, Replace(time, 5, "2026-10-26T11:24:24.085+00:00")));
                AssertRefused(command, environment, "--captured-to needs", Join(new[] { "--mega-review", "rows" }, binding, new[] { "--max-items", "5", "--captured-to" }, Replace(time, 7, "interval")));
                AssertRefused(command, environment, "--captured-to needs 9", Join(new[] { "--mega-review", "rows" }, binding, new[] { "--max-items", "5", "--captured-to", "d", "true", "1" }));
                AssertRefused(command, environment, "exactly one of --live-series", Join(new[] { "--mega-review", "series" }, binding, new[] { "--from-index", "0", "--max-items", "5" }));
                AssertRefused(command, environment, "exactly one of --live-series", Join(new[] { "--mega-review", "series" }, binding, new[] { "--from-index", "0", "--max-items", "5", "--live-series", "--series-count", "1", "--series-sha256", "a", "--series-revision", "1" }));
                AssertRefused(command, environment, "together", Join(new[] { "--mega-review", "series" }, binding, new[] { "--from-index", "0", "--max-items", "5", "--series-count", "1" }));
                AssertRefused(command, environment, "--from-index accepts", Join(new[] { "--mega-review", "series" }, binding, new[] { "--from-index", "-1", "--max-items", "5", "--live-series" }));
                string outFile = Path.Combine(command.Root, "evidence.bin");
                string[] reference = { "--item-id", "item-1", "--inventory-revision", "3", "--generation", "g-1", "--length", "10", "--sha256", new string('a', 64), "--offset", "0", "--out-file", outFile };
                AssertRefused(command, environment, "--max-bytes accepts 1 through 23592960", Join(new[] { "--mega-review", "evidence" }, binding, reference, new[] { "--max-bytes", "23592961" }));
                AssertRefused(command, environment, "--offset accepts", Join(new[] { "--mega-review", "evidence" }, binding, Replace(reference, 11, "-1"), new[] { "--max-bytes", "10" }));
                AssertRefused(command, environment, "evidence needs", Join(new[] { "--mega-review", "evidence" }, binding, new[] { "--max-bytes", "10" }));
                Dictionary<string, string> noOutput = command.CompleteEnvironment();
                noOutput.Remove("MEGA_REPORT_WRITE_TIMEOUT_MS");
                AssertRefused(command, noOutput, "MEGA_REPORT_WRITE_TIMEOUT_MS is missing", Join(new[] { "--mega-review", "evidence" }, binding, reference, new[] { "--max-bytes", "10" }));
                Dictionary<string, string> noRead = command.CompleteEnvironment();
                noRead.Remove("MEGA_OPERATOR_READ_TIMEOUT_MS");
                AssertRefused(command, noRead, "MEGA_OPERATOR_READ_TIMEOUT_MS is missing", Join(new[] { "--mega-review", "overview" }, binding));
                Assert.False(File.Exists(outFile));
            }
        }

        // [Constraint] A real read-only locate over an empty provisioned data root succeeds, including the largest
        //   permitted ExecutionId selector and every optional review budget unset; no published-record read is proved.
        [Fact]
        public void OfflineReview_LocatesNoExecution_InAnEmptyDataRoot()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                Dictionary<string, string> environment = command.CompleteEnvironment();
                environment.Remove("MEGA_REPORT_WRITE_TIMEOUT_MS");
                environment.Remove("MEGA_RETIRE_ATTEMPT_TIMEOUT_MS");
                CommandRun run = command.Run(environment, RefusalBoundMs, "--mega-review", "locate", "--max-items", "20", "--max-bytes", "1048576");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess && run.Launch.ExitCode == 0, run.Describe());
                Assert.Contains("items: 0", run.Output);
                Assert.Contains("continuation: none", run.Output);
                CommandRun boundary = command.Run(environment, RefusalBoundMs, "--mega-review", "locate", "--execution", "A" + new string('x', 92) + "_9z", "--max-items", "20", "--max-bytes", "1048576");
                Assert.True(boundary.Launch.NormalCompletion && boundary.Launch.SingleProcess && boundary.Launch.ExitCode == 0, boundary.Describe());
                Assert.Contains("items: 0", boundary.Output);
            }
        }

        [Fact]
        public void RuntimeCommand_RefusesMalformedExecutionIds_BeforeAnyRecoveryDispatchWaitOrRead()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                Dictionary<string, string> environment = command.CompleteEnvironment();
                string report = Path.Combine(command.Root, "invalid-id.txt");
                foreach (string id in new[] { "../x", "x/y", ".x", "x.", "CON", "nul.txt", "COM0", "LPT9.log", new string('a', 97) })
                {
                    AssertRefused(command, environment, "valid ExecutionId", "--mega-recover", id, "activation-1");
                    AssertRefused(command, environment, "valid ExecutionId", "--mega-shared-worker", command.DataRoot, id, "activation-1");
                    AssertRefused(command, environment, "valid EXECUTION", "--mega-final-wait", "--report-file", report, "--execution", id, "activation-1");
                    AssertRefused(command, environment, "valid ExecutionId", "--mega-review", "locate", "--execution", id, "--max-items", "1", "--max-bytes", "1000");
                    AssertRefused(command, environment, "valid ExecutionId", "--mega-review", "overview", "--execution", id, "activation-1");
                }
                Assert.False(Directory.Exists(Path.Combine(command.DataRoot, ".dispatch-exclusion")));
                Assert.False(File.Exists(report));
            }
        }

        [Fact]
        public void RuntimeCommand_RefusesMalformedOutputPaths_BeforeTheWaitOrEvidenceRead()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                Dictionary<string, string> environment = command.CompleteEnvironment();
                foreach (string path in new[] { "relative.txt", command.Root + "\\", "C:\\", Path.Combine(command.Root, "NUL.txt"), Path.Combine(command.Root, "tail.") })
                {
                    AssertRefused(command, environment, "--report-file must be an absolute local directory and file name", "--mega-final-wait", "--report-file", path, "--execution", "execution-1", "activation-1", "--timeout-seconds", "86400");
                    AssertRefused(command, environment, "--out-file must be an absolute local directory and file name", "--mega-review", "evidence", "--execution", "execution-1", "activation-1", "--item-id", "item-1", "--inventory-revision", "0", "--generation", "generation-1", "--length", "1", "--sha256", new string('a', 64), "--offset", "0", "--max-bytes", "1", "--out-file", path);
                }
            }
        }

        private static string[] Join(params string[][] parts)
        {
            var joined = new List<string>();
            foreach (string[] part in parts) joined.AddRange(part);
            return joined.ToArray();
        }

        private static string[] Replace(string[] values, int index, string value)
        {
            var copy = (string[])values.Clone();
            copy[index] = value;
            return copy;
        }

        // [Constraint] The exactly-permitted counterparts run the live mode, whose absent peer ends in exit 1 after
        //   retirement: 1 proves the deployment was accepted, never a test outcome.
        [Fact]
        public void RuntimeCommand_RefusesWithExit2_WhenAModeRequiredSettingIsMissingOrNotAPositiveFiniteValue()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                string report = Path.Combine(command.Root, "report.txt");
                Dictionary<string, string> missing = command.CompleteEnvironment();
                missing.Remove("MEGA_DATA_ROOT");
                AssertRefused(command, missing, "MEGA_DATA_ROOT is missing", "--mega-final-wait", "--report-file", report, "--empty");
                foreach (string budget in new[] { "0", "-1", "1.5", " 5", "5 ", "1e3", "922337203685478", "99999999999999999999" })
                {
                    Dictionary<string, string> malformed = command.CompleteEnvironment();
                    malformed["MEGA_REPORT_WRITE_TIMEOUT_MS"] = budget;
                    AssertRefused(command, malformed, "MEGA_REPORT_WRITE_TIMEOUT_MS is not a positive finite", "--mega-final-wait", "--report-file", report, "--empty");
                }
                foreach (KeyValuePair<string, string> setting in new[]
                {
                    new KeyValuePair<string, string>("MEGA_CHANNEL_MAX_FRAME_BYTES", "65537"),
                    new KeyValuePair<string, string>("MEGA_CHANNEL_MAX_FRAME_BYTES", "0"),
                    new KeyValuePair<string, string>("MEGA_BROWSER_VIEWPORT_WIDTH", "0"),
                    new KeyValuePair<string, string>("MEGA_EXCHANGE_TIMEOUT_MS", "-5"),
                })
                {
                    Dictionary<string, string> malformed = command.CompleteEnvironment();
                    malformed[setting.Key] = setting.Value;
                    AssertRefused(command, malformed, setting.Key + " is not a positive", "endpoint-a", "1", "1", Digest);
                }
                foreach (string required in new[] { "MEGA_BROWSER_EXECUTABLE", "MEGA_EVIDENCE_SETTINGS", "MEGA_RETIRE_ATTEMPT_TIMEOUT_MS", "MEGA_RUNTIME_EXECUTABLE" })
                {
                    Dictionary<string, string> absent = command.CompleteEnvironment();
                    absent.Remove(required);
                    AssertRefused(command, absent, required, "endpoint-a", "1", "1", Digest);
                }

                Dictionary<string, string> permitted = command.CompleteEnvironment();
                permitted["MEGA_WORKER_LAUNCH_TIMEOUT_MS"] = "922337203685477";
                permitted.Remove("MEGA_RECONCILIATION_TIMEOUT_MS");
                permitted.Remove("MEGA_WORKER_WAITER_TIMEOUT_MS");
                permitted.Remove("MEGA_OPERATOR_READ_TIMEOUT_MS");
                permitted.Remove("MEGA_REPORT_WRITE_TIMEOUT_MS");
                AssertLiveAcceptedWithoutPeer(command, permitted, "endpoint-settings-" + Guid.NewGuid().ToString("N"), "1", "1");
            }
        }

        [Fact]
        public void RuntimeCommand_RefusesWithExit2_WhenAConfiguredPathIsNotAnExistingLocalPhysicalPath()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                string missingDirectory = Path.Combine(command.Root, "absent");
                string absentPublication = command.AbsentShortPath();
                foreach (KeyValuePair<string, string> setting in new[]
                {
                    new KeyValuePair<string, string>("MEGA_DATA_ROOT", "data"),
                    new KeyValuePair<string, string>("MEGA_DATA_ROOT", command.DataRoot + "\\"),
                    new KeyValuePair<string, string>("MEGA_DATA_ROOT", command.DataRoot + "\\.\\"),
                    new KeyValuePair<string, string>("MEGA_DATA_ROOT", "\\\\localhost\\c$\\mega"),
                    new KeyValuePair<string, string>("MEGA_DATA_ROOT", missingDirectory),
                    new KeyValuePair<string, string>("MEGA_PUBLICATION_ROOT", absentPublication),
                    new KeyValuePair<string, string>("MEGA_RUNTIME_EXECUTABLE", command.DataRoot),
                    new KeyValuePair<string, string>("MEGA_BROWSER_EXECUTABLE", Path.Combine(command.Root, "absent.exe")),
                    new KeyValuePair<string, string>("MEGA_EVIDENCE_SETTINGS", "evidence.json"),
                })
                {
                    Dictionary<string, string> environment = command.CompleteEnvironment();
                    environment[setting.Key] = setting.Value;
                    AssertRefused(command, environment, "startup path Invalid for " + setting.Key, "endpoint-a", "1", "1", Digest);
                }
                string bare = Path.Combine(command.Root, "bare");
                Directory.CreateDirectory(bare);
                Dictionary<string, string> noFrames = command.CompleteEnvironment();
                noFrames["MEGA_DATA_ROOT"] = bare;
                AssertRefused(command, noFrames, "startup path Invalid for MEGA_DATA_ROOT\\.frames", "endpoint-a", "1", "1", Digest);
                Assert.False(Directory.Exists(missingDirectory));
                Assert.False(Directory.Exists(absentPublication));
                Assert.Empty(Directory.GetFileSystemEntries(bare));

                // [Constraint] The evidence settings file does not exist: it is a location, not a startup gate.
                Assert.False(File.Exists(command.CompleteEnvironment()["MEGA_EVIDENCE_SETTINGS"]));
                AssertLiveAcceptedWithoutPeer(command, command.CompleteEnvironment(), "endpoint-paths-" + Guid.NewGuid().ToString("N"), "1", "1");
            }
        }

        // [Constraint] The publication box declares the longest publication root a writer can stage into
        //   (PublicationBudget.RootCharacters). A longer, existing root is refused at startup in each producing mode
        //   (live, shared worker, recovery) with the ordinary Invalid refusal naming the setting and the budget;
        //   nothing is started, read or created.
        [Fact]
        public void RuntimeCommand_RefusesWithExit2_WhenAProducingModesPublicationRootExceedsThePublicationPathBudget()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                int budget = PublicationBudget.RootCharacters;
                foreach (int length in new[] { budget + 1, 120 })
                {
                    Dictionary<string, string> environment = command.CompleteEnvironment();
                    string root = command.PublicationRootOfLength(length);
                    Assert.Equal(length, root.Length);
                    environment["MEGA_PUBLICATION_ROOT"] = root;
                    string reason = "startup path Invalid for MEGA_PUBLICATION_ROOT: the root exceeds the publication path budget of " + budget + " characters";
                    AssertRefused(command, environment, reason, "endpoint-a", "1", "1", Digest);
                    AssertRefused(command, environment, reason, "--mega-shared-worker", command.DataRoot, "execution-1", "activation-1");
                    AssertRefused(command, environment, reason, "--mega-recover", "execution-1", "activation-1");
                    Assert.Empty(Directory.GetFileSystemEntries(root));
                }
            }
        }

        // [Constraint] A publication root of exactly the declared budget is accepted by the live host, which then runs
        //   its ordinary no-peer course.
        [Fact]
        public void RuntimeCommand_AcceptsAProducingModesPublicationRootOfExactlyThePublicationPathBudget()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                Dictionary<string, string> environment = command.CompleteEnvironment();
                string root = command.PublicationRootOfLength(PublicationBudget.RootCharacters);
                Assert.Equal(PublicationBudget.RootCharacters, root.Length);
                environment["MEGA_PUBLICATION_ROOT"] = root;
                AssertLiveAcceptedWithoutPeer(command, environment, "endpoint-budget-" + Guid.NewGuid().ToString("N"), "1", "1");
            }
        }

        // [Constraint] The read-only modes apply no writer staging budget: a healthy publication root well above it is
        //   admitted by the final wait and a review locate. Healthy means the platform reads a file nested to a path of
        //   about 250 characters in that root, the shape of a published bundle path, which the case establishes first.
        //   No published bundle is read here; that proof belongs to the real-record Fact.
        [Fact]
        public void ReadOnlyModes_AdmitAHealthyPublicationRoot_AboveThePublicationPathBudget()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                string root = command.PublicationRootOfLength(120);
                string folder = Path.Combine(root, new string('b', 60), new string('c', 50));
                Directory.CreateDirectory(folder);
                string file = Path.Combine(folder, new string('d', 250 - folder.Length - 1));
                Assert.Equal(250, file.Length);
                File.WriteAllBytes(file, new byte[] { 1, 2, 3 });
                Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(file));
                Dictionary<string, string> environment = command.CompleteEnvironment();
                environment["MEGA_PUBLICATION_ROOT"] = root;
                string report = Path.Combine(command.Root, "read-only-long-root.txt");
                CommandRun wait = command.Run(environment, RefusalBoundMs, "--mega-final-wait", "--empty", "--timeout-seconds", "0", "--poll-ms", "50", "--report-file", report);
                Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess && wait.Launch.ExitCode == 0, wait.Describe());
                Assert.DoesNotContain("mega: refused:", wait.Output);
                Assert.Contains("exit: Ready (0)", File.ReadAllText(report));
                CommandRun locate = command.Run(environment, RefusalBoundMs, "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess && locate.Launch.ExitCode == 0, locate.Describe());
                Assert.DoesNotContain("mega: refused:", locate.Output);
                Assert.True(File.Exists(file));
            }
        }

        // [Constraint] Real live composition with no FitSharp peer: StartServing's Accept ends at the exchange budget,
        //   then the process exits only after its ordered retirement. No browser or worker is started, so the Job holds
        //   the one root. The boundary PID, ticks and digest are the largest the grammar admits.
        [Fact]
        public void LiveHost_ExitsOneAfterOwnedRetirement_WhenNoAuthenticatedPeerArrivesWithinTheExchangeBudget()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                CommandRun run = AssertLiveAcceptedWithoutPeer(command, command.CompleteEnvironment(), "endpoint-live-" + Guid.NewGuid().ToString("N"), "2147483647", "3155378975999999999");
                Assert.Contains("live host serving answer", run.Output);
                Assert.DoesNotContain("serving answer Serving", run.Output);
                Assert.True(run.Launch.ElapsedMs >= 1500, run.Describe());
            }
        }

        // [Constraint] The shipping final wait applies IFinalWait's empty-selection rule (0), writes a new report,
        //   and refuses an existing name without changing its bytes.
        [Fact]
        public void FinalWait_WritesANewReportAndRefusesToOverwriteIt_WhenTheSelectionIsExplicitlyEmpty()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                string report = Path.Combine(command.Root, "final wait report.txt");
                CommandRun first = command.Run(command.CompleteEnvironment(), RefusalBoundMs, "--mega-final-wait", "--empty", "--timeout-seconds", "0", "--poll-ms", "50", "--report-file", report);
                Assert.True(first.Launch.NormalCompletion && first.Launch.SingleProcess && first.Launch.ExitCode == 0, first.Describe());
                byte[] written = File.ReadAllBytes(report);
                Assert.Contains("exit: Ready (0)", File.ReadAllText(report));
                CommandRun second = command.Run(command.CompleteEnvironment(), RefusalBoundMs, "--mega-final-wait", "--report-file", report, "--empty", "--timeout-seconds", "86400", "--poll-ms", "10000");
                Assert.True(second.Launch.NormalCompletion && second.Launch.ExitCode == 2, second.Describe());
                Assert.Contains("report not written: AlreadyExists", second.Output);
                Assert.Equal(written, File.ReadAllBytes(report));
            }
        }

        // [Constraint] The final wait reads no read budget: its request carries only its own overall timeout and poll,
        //   so an absent MEGA_OPERATOR_READ_TIMEOUT_MS does not stop it, while a review view still refuses (above).
        [Fact]
        public void FinalWait_RunsToItsReport_WhenTheOperatorReadBudgetIsNotConfigured()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                string report = Path.Combine(command.Root, "no-read-budget.txt");
                Dictionary<string, string> environment = command.CompleteEnvironment();
                environment.Remove("MEGA_OPERATOR_READ_TIMEOUT_MS");
                CommandRun run = command.Run(environment, RefusalBoundMs, "--mega-final-wait", "--empty", "--timeout-seconds", "0", "--poll-ms", "50", "--report-file", report);
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess && run.Launch.ExitCode == 0, run.Describe());
                Assert.DoesNotContain("mega: refused:", run.Output);
                Assert.Contains("exit: Ready (0)", File.ReadAllText(report));
            }
        }

        // [Constraint] IFinalWait: a selected binding a complete clean catalog traversal does not list is NotIndexed,
        //   exit 2. The report is still a new file that renders that readiness; 2 here is not a refusal.
        [Fact]
        public void FinalWait_ReportsNotIndexedAndExits2_WhenTheSelectedBindingIsNotInTheCatalog()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                string report = Path.Combine(command.Root, "not-indexed.txt");
                CommandRun run = command.Run(command.CompleteEnvironment(), RefusalBoundMs, "--mega-final-wait", "--report-file", report, "--execution", "execution-1", "activation-1", "--timeout-seconds", "10", "--poll-ms", "50");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess && run.Launch.ExitCode == 2, run.Describe());
                Assert.DoesNotContain("mega: refused:", run.Output);
                string text = File.ReadAllText(report);
                Assert.Contains("exit: InvalidOrReportFailure (2)", text);
                Assert.Contains("execution execution-1 activation activation-1", text);
                Assert.Contains("readiness: NotIndexed", text);
            }
        }

        private static void AssertRefused(ShippingRuntimeCommand command, IDictionary<string, string> environment, string reason, params string[] arguments)
        {
            CommandRun run = command.Run(environment, RefusalBoundMs, arguments);
            Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess && run.Launch.ExitCode == 2, "[" + string.Join("|", arguments) + "] " + run.Describe());
            Assert.True(run.Output.Contains("mega: refused:") && run.Output.Contains(reason), "[" + string.Join("|", arguments) + "] expected " + reason + ": " + run.Describe());
        }

        private static CommandRun AssertLiveAcceptedWithoutPeer(ShippingRuntimeCommand command, IDictionary<string, string> environment, string endpoint, string pid, string ticks)
        {
            CommandRun run = command.Run(environment, LiveBoundMs, endpoint, pid, ticks, Digest);
            Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess && run.Launch.ExitCode == 1, run.Describe());
            Assert.DoesNotContain("mega: refused:", run.Output);
            return run;
        }
    }
}
