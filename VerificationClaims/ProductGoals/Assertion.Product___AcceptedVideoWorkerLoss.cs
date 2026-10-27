// ◆ Product case for AcceptedVideoWorkerLoss: the victim releases normally while its own shared worker is
//   interrupted at a held frame read, and a later real recovery completes the retained job exactly once.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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

        // [Constraint] Composition: the stock FitSharp runner drives the pinned fixture, whose private host runs an
        //   owned Chrome session under evidence terms that require FailureVideo. One authored verification fails, so
        //   the host accepts its failure window as retained-video work and the job stays Pending while the script
        //   runs. Before the scripted EndExecution the case holds the one published accepted frame's committed payload
        //   open (HeldPayloadWorkerInterruption). The victim then ends normally, and that release is what kicks this
        //   execution's own shared worker (ExecutionLifecycle step 9), which opens the held payload after it has
        //   durably committed Processing.
        // [Constraint] Stimulus, not contract: the held path is composed here from the public execution identity, the
        //   published generation and this case's own configured data root with InventoryStore's current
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
        //   - after the loss the job is still retained with no output and is not Irrecoverable (REQ-028: accepted work
        //     is durable and recoverable, and this course invents no irrecoverable failure), the execution is not
        //     final, and its readiness still names the same pending job;
        //   - the operator's exact recovery completes it: readiness Published, the job Completed with a verified
        //     output, a published VideoOutput item, a terminal on the spine, the recovery Job's worker exit 0 and no
        //     browser process in it;
        //   - the original attempt's automation is preserved verbatim: the three authored command timeline lines read
        //     back byte for byte identical before and after recovery, so recovery neither replayed nor appended
        //     automation, and a repeated exact recovery leaves the sealed rows and overview unchanged: completed once.
        // [Constraint] Proof limits: this establishes interruption after a durable attempt-open at a held payload
        //   read. It does not establish an actively executing codec or frame write (the payload read precedes the
        //   decode, MediaFoundationEncoder's frame Constraint), nor a concurrently live peer execution; both remain
        //   owed. "Playable qualified output" is the product's own verified output and published VideoOutput item read
        //   through shipping views; this case decodes no MP4 itself.
        [Fact]
        public void AcceptedVideoWorkerLoss_RecoversTheRetainedJobExactlyOnce_WhenItsOwnWorkerIsInterruptedAtTheHeldPayloadRead()
        {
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

            SlimRun run = live.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", Attempt, "", "invocation-victim", Run, Test, "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Victim", "1", "Session", "SetOperationTimeout", "\t3000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Victim", "2", "Session", "EstablishSession", live.Page),
                StockRunnerCase.Step("pause", "2000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Victim", "3", "Session", "VerifyProperty", "#greeting\ttext\tGoodbye Victim"),
                StockRunnerCase.Step("pause", "3000"),
                StockRunnerCase.Step("hold-payload", holdPath, Run, Test, Attempt),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("interrupt-held-worker", interruptPath),
                StockRunnerCase.Step("call", "Dispose"));
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(run.Transport == null && run.RunnerExit == "0" && run.Drained, run.Describe());
            Assert.Equal("OK", run.Answers[0]);
            Assert.StartsWith("Passed: ", run.Answers[3]);
            Assert.Contains("__EXCEPTION__", run.Answers[4]);
            Assert.StartsWith("Released: Failed", run.Answers[5]);

            Dictionary<string, string> held = HeldPayloadWorkerInterruption.ReadFields(holdPath);
            Dictionary<string, string> loss = HeldPayloadWorkerInterruption.ReadFields(interruptPath);
            AssertNoFault(held, holdPath);
            AssertNoFault(loss, interruptPath);
            LocatedExecution execution = live.Locate().ByReferences("run " + Run + ", test " + Test + ", attempt " + Attempt);
            Assert.True(execution != null && run.Answers[1] == "Mega " + execution.ExecutionId, run.Describe());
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

            CommandRun after = live.Command("--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
            AssertCompleted(after);
            string[] retained = Lines(after.Output).Where(line => line.StartsWith("job ", StringComparison.Ordinal)).ToArray();
            Assert.True(retained.Length == 1 && retained[0].EndsWith(" output none", StringComparison.Ordinal) && !retained[0].Contains(" Irrecoverable "), after.Describe());
            string[] automation = Lines(after.Output).Where(line => line.StartsWith("timeline command ", StringComparison.Ordinal)).ToArray();
            Assert.Equal(3, automation.Length);
            CommandRun standing = live.Command("--mega-review", "overview", "--execution", execution.ExecutionId, execution.ActivationId);
            AssertCompleted(standing);
            Assert.Contains("final: false", standing.Output);
            Assert.Contains(Lines(standing.Output), line => line.StartsWith("  readiness: TerminalPendingWork", StringComparison.Ordinal) && line.Contains(" job " + Job(retained[0]) + " "));

            // [Constraint] The recovery and every later read run under one publication root short enough for the
            //   publication owner's staging paths. The victim host published nothing; its root stays the case's own.
            string publication = live.NewRetainedPublicationRoot();
            Dictionary<string, string> recovering = live.CompleteEnvironment();
            recovering["MEGA_PUBLICATION_ROOT"] = publication;
            ShippingRuntimeCommand.WithRoots("reads", reads =>
            {
                WatchedRecovery recovery = RecoveryWatchLaunch.Run(live.NewFile(""), recovering, RecoveryBoundMs, "--mega-recover", execution.ExecutionId, execution.ActivationId);
                AssertRecovered(recovery);

                string report = live.NewFile("final-wait.txt");
                CommandRun wait = reads.Run(recovering, ReadBoundMs, "--mega-final-wait", "--report-file", report, "--execution", execution.ExecutionId, execution.ActivationId, "--timeout-seconds", "120", "--poll-ms", "500");
                string waited = File.Exists(report) ? File.ReadAllText(report) : "(no report)";
                Assert.True(wait.Launch.NormalCompletion && wait.Launch.ExitCode == 0 && waited.Contains("readiness: Published"), wait.Describe() + " report: " + waited);

                CommandRun rows = reads.Run(recovering, ReadBoundMs, "--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                AssertCompleted(rows);
                Assert.Contains(Lines(rows.Output), line => line.StartsWith("job " + Job(retained[0]) + " ", StringComparison.Ordinal) &&
                    line.Contains(" Completed output --item-id ") && !line.EndsWith(" output none", StringComparison.Ordinal));
                Assert.Contains(Lines(rows.Output), line => line.StartsWith("index --item-id ", StringComparison.Ordinal) && line.Contains(" payload Present ") && line.Contains(" use VideoOutput "));
                Assert.Equal(automation, Lines(rows.Output).Where(line => line.StartsWith("timeline command ", StringComparison.Ordinal)).ToArray());
                CommandRun overview = reads.Run(recovering, ReadBoundMs, "--mega-review", "overview", "--execution", execution.ExecutionId, execution.ActivationId);
                AssertCompleted(overview);
                Assert.Contains("final: true", overview.Output);
                Assert.Contains("spine: execution " + execution.ExecutionId + ", references ", overview.Output);
                Assert.DoesNotContain(", terminal none,", overview.Output);

                WatchedRecovery again = RecoveryWatchLaunch.Run(live.NewFile(""), recovering, RecoveryBoundMs, "--mega-recover", execution.ExecutionId, execution.ActivationId);
                AssertRecovered(again);
                CommandRun repeatedRows = reads.Run(recovering, ReadBoundMs, "--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                AssertCompleted(repeatedRows);
                Assert.Equal(rows.Output, repeatedRows.Output);
                CommandRun repeatedOverview = reads.Run(recovering, ReadBoundMs, "--mega-review", "overview", "--execution", execution.ExecutionId, execution.ActivationId);
                AssertCompleted(repeatedOverview);
                Assert.Equal(overview.Output, repeatedOverview.Output);
            });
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
    }
}
