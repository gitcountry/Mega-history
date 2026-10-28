// ◆ Five concurrent stock-runner executions, each with a genuine accepted FailureVideo job, on one deliberately
//   shared data root AND one deliberately shared publication root; automatic in-run shared-worker progress to
//   verified published output, own frame/job/output chains kept separate, and a finite release with a healthy
//   next-test start on that same shared root. No operator recovery and no test-side kick settle any of it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Composition: five stock FitSharp runners whose own private hosts each accept one real
    //   ContinuedFailure FailureVideo job (ConcurrentEvidenceProgressSettings/Scripts), plus a sixth healthy runner
    //   started afterward as the next test. ConcurrentRunnerIsolationCase(6, sharedPublicationRoot: true) replaces
    //   both MEGA_DATA_ROOT and MEGA_PUBLICATION_ROOT in each runner's own copy of its environment; every other
    //   root (case, TEMP, publication-irrelevant settings file bytes, page, browser profile, owned Job) stays each
    //   runner's own, exactly as the existing two Facts in Arrangement.Setup___ConcurrentRunnerIsolationCase.cs
    //   still do with their unmodified one-argument constructor.
    // [Constraint] No step in this Fact ever runs --mega-recover or launches the shared-worker executable itself:
    //   every settlement this Fact credits is reached only by the worker ExecutionLifecycle's own release step
    //   kicks (step 9), observed afterward through ordinary read-only --mega-review and --mega-final-wait calls.
    //   SlimRun.Drained (the owned Job emptying within SlimSteps' own 60 s drain bound) is logged for diagnosis
    //   only; it is never treated as proof that any video settled, exactly as instructed: Pending, an admitted
    //   launch attempt and Drain are bookkeeping, not a durable-result oracle. The sole pass/fail oracle for
    //   automatic progress is the final-wait exit code and readiness rows below, which this Fact never weakens.
    public sealed class ConcurrentEvidenceProgressProductTest
    {
        private const int VideoRunners = 5;
        private const string Void = "/__VOID__/";
        private const string SlimException = "__EXCEPTION__:";

        [Fact]
        public void FiveStockRunners_AutomaticallyReachVerifiedAcceptedVideo_OnOneSharedDataAndPublicationRoot_WithAHealthyNextTest()
        {
            var campaign = new ConcurrentRunnerIsolationCase(VideoRunners + 1, true);
            Assert.NotNull(campaign.SharedPublicationRoot);
            for (int i = 0; i < VideoRunners; i++) ConcurrentEvidenceProgressSettings.ApplyFailureVideoTerms(campaign.Runner(i));

            ConcurrentRun[] runs = campaign.RunAll(VideoRunners, index => ConcurrentEvidenceProgressScripts.FailingVideoScript(campaign, index));
            foreach (ConcurrentRun run in runs)
            {
                AssertFailedWithAcceptedVideo(run);
                Console.Error.WriteLine("runner " + run.Index + " own-Job drained: " + run.Run.Drained + " (diagnostic only, not the automatic-progress oracle)");
            }

            string[] executions = runs.Select(Execution).ToArray();
            Assert.Equal(VideoRunners, executions.Distinct(StringComparer.Ordinal).Count());
            var located = new LocatedTraversal[VideoRunners];
            for (int i = 0; i < VideoRunners; i++)
            {
                located[i] = campaign.Locate(i, executions[i]);
                Assert.True(located[i].CompletedTraversal(executions[i]), located[i].Describe());
                Assert.Equal(ConcurrentEvidenceProgressScripts.References(i, ConcurrentEvidenceProgressScripts.VideoTest), located[i].References);
                Assert.True(Directory.Exists(Path.Combine(campaign.SharedDataRoot, executions[i].ToLowerInvariant())), located[i].Describe());
                Assert.False(Directory.Exists(Path.Combine(campaign.Runner(i).DataRoot, ".catalog")), campaign.Runner(i).DataRoot);
                // execution-unique namespace under the ONE shared publication root (REQ-043), not a per-runner physical root.
                Assert.True(Directory.Exists(Path.Combine(campaign.SharedPublicationRoot, executions[i].ToLowerInvariant())), campaign.SharedPublicationRoot);
            }
            Assert.Equal(VideoRunners, located.Select(l => l.ActivationId).Distinct(StringComparer.Ordinal).Count());
            AssertOwnBrowserAndProcesses(campaign, runs);

            // Finite release and a healthy next-test start on the same shared root, started right after the five
            // return; whatever each video job had reached at that instant is real public evidence of owed-or-not
            // state, never forced either way. This sixth runner's own ordinary release still kicks only its own
            // binding (ExecutionLifecycle step 9, exactly as REQ-017 describes for any execution); if that kick's
            // worker's own ordinary census additionally notices earlier owed work still on the shared catalog, that
            // is the next test's own unmodified release path discovering it, not a test-side kick of the shared
            // worker or of another execution's binding. Nothing here calls the shared-worker executable directly.
            ConcurrentRun next = campaign.RunLater(VideoRunners, ConcurrentEvidenceProgressScripts.HealthyNextScript(campaign, VideoRunners));
            AssertHealthyNextRunner(next);
            string nextExecution = Execution(next);
            Assert.DoesNotContain(nextExecution, executions);
            Assert.True(Directory.Exists(Path.Combine(campaign.SharedPublicationRoot, nextExecution.ToLowerInvariant())), campaign.SharedPublicationRoot);

            // The sole automatic-progress oracle: one real public --mega-final-wait over all five executions, no
            // --mega-recover anywhere. A timed-out or non-Published row is this Fact's genuine red, not a rescue.
            string report = campaign.Runner(0).NewFile("shared-evidence-final-wait.txt");
            var waitArguments = new List<string> { "--mega-final-wait", "--report-file", report };
            for (int i = 0; i < VideoRunners; i++)
            {
                waitArguments.Add("--execution");
                waitArguments.Add(executions[i]);
                waitArguments.Add(located[i].ActivationId);
            }
            waitArguments.Add("--timeout-seconds");
            waitArguments.Add("30");
            waitArguments.Add("--poll-ms");
            waitArguments.Add("500");
            CommandRun wait = campaign.Read(0, waitArguments.ToArray());
            string waited = File.Exists(report) ? File.ReadAllText(report) : "(no report)";
            FinalWaitRows rows = FinalWaitRows.Parse(waited, VideoRunners);
            Console.Error.WriteLine("automatic final wait, no recovery called: " + rows.Describe());
            Assert.True(wait.Launch.NormalCompletion, wait.Describe());
            for (int i = 0; i < VideoRunners; i++)
                Assert.True(rows.ReadinessKinds[i] == "Published", "execution " + executions[i] + " did not reach Published automatically: " + rows.Describe());
            Assert.True(wait.Launch.ExitCode == 0, "final wait did not confirm every selected execution published automatically with no recovery call: " + rows.Describe() + " " + wait.Describe());

            // Every full immutable output-reference join, per execution: the rows view's own accepted job and its
            // VerifiedOutput reference, then one shipping evidence export whose returned bytes' own length and
            // SHA-256 equal that published reference. This establishes exported-byte digest equality only; it is
            // not a claim that the MP4 decodes or plays back, which stays a distinct, unmade claim.
            var acceptedItemIds = new string[VideoRunners];
            var acceptedJobIds = new string[VideoRunners];
            for (int i = 0; i < VideoRunners; i++)
            {
                CommandRun rowsRun = campaign.Read(i, "--mega-review", "rows", "--execution", executions[i], located[i].ActivationId, "--max-items", "100");
                Assert.True(rowsRun.Launch.NormalCompletion && rowsRun.Launch.ExitCode == 0, rowsRun.Describe());
                List<VideoJobRow> jobs = VideoJobRow.Parse(rowsRun.Output);
                VideoJobRow accepted = jobs.FirstOrDefault(j => string.Equals(j.ExecutionId, executions[i], StringComparison.OrdinalIgnoreCase) && j.TriggerClass == "ContinuedFailure");
                Assert.True(accepted != null, "execution " + executions[i] + " lists no ContinuedFailure video job: " + rowsRun.Output);
                Assert.True(accepted.Disposition == "Completed" && accepted.HasOutput, "execution " + executions[i] + " job not Completed with a verified output: " + accepted.Describe());
                acceptedItemIds[i] = accepted.ItemId;
                acceptedJobIds[i] = accepted.JobId;

                string outFile = campaign.Runner(i).NewFile("exported-video.mp4");
                CommandRun evidence = campaign.Read(i, "--mega-review", "evidence", "--execution", executions[i], located[i].ActivationId,
                    "--item-id", accepted.ItemId, "--inventory-revision", accepted.InventoryRevision, "--generation", accepted.Generation,
                    "--length", accepted.Length, "--sha256", accepted.Sha256, "--offset", "0", "--max-bytes", "23592960", "--out-file", outFile);
                Assert.True(evidence.Launch.NormalCompletion && evidence.Launch.ExitCode == 0, evidence.Describe());
                Assert.True(File.Exists(outFile), outFile);
                byte[] bytes = File.ReadAllBytes(outFile);
                Assert.Equal(long.Parse(accepted.Length, CultureInfo.InvariantCulture), bytes.LongLength);
                Assert.Equal(accepted.Sha256, Sha256Hex(bytes), StringComparer.OrdinalIgnoreCase);
            }
            // Own frame/job/output chains remain separate: five distinct accepted jobs and five distinct output items,
            // never one video object answering for two executions.
            Assert.Equal(VideoRunners, acceptedJobIds.Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(VideoRunners, acceptedItemIds.Distinct(StringComparer.Ordinal).Count());

            // No contamination from any of this: every execution's own sealed rows and overview read back unchanged.
            for (int i = 0; i < VideoRunners; i++)
            {
                CommandRun overview = campaign.Read(i, "--mega-review", "overview", "--execution", executions[i], located[i].ActivationId);
                Assert.True(overview.Launch.NormalCompletion && overview.Launch.ExitCode == 0, overview.Describe());
                Assert.Contains("final: true", overview.Output);
                Assert.Contains("spine: execution " + executions[i] + ", references " + ConcurrentEvidenceProgressScripts.References(i, ConcurrentEvidenceProgressScripts.VideoTest), overview.Output);
                Assert.Contains(" Failed, completeness ", overview.Output);
            }
        }

        // [Constraint] Oracle, per video runner from its own result only: its Slim child completed normally and
        //   drained to itself; its runner exited 0 and no transport faulted; nine answers, the fourth authored row
        //   (WaitCondition over a condition the fixed local page can never satisfy) answers a thrown FailedContinue
        //   (REQ-020/023's continuation-permitted classification), the fifth (EndSession) still Passes, and End
        //   returns Released: Failed (REQ-042: an observed supported-operation failure is failed even when
        //   continuation was permitted) with Dispose returning. This is the real failed authored row and the real
        //   accepted-video trigger; it asserts nothing about settlement.
        private static void AssertFailedWithAcceptedVideo(ConcurrentRun run)
        {
            Assert.True(run.Failure == null, run.Describe());
            SlimRun slim = run.Run;
            Assert.True(slim.Launch.NormalCompletion && slim.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(slim.Transport == null && slim.RunnerExit == "0" && slim.Answers.Length == 9, run.Describe());
            Assert.Equal("OK", slim.Answers[0]);
            Assert.StartsWith("Mega ", slim.Answers[1]);
            Assert.StartsWith("Passed:", slim.Answers[2]);
            Assert.StartsWith("Passed:", slim.Answers[3]);
            Assert.StartsWith("Passed:", slim.Answers[4]);
            Assert.StartsWith(SlimException, slim.Answers[5]);
            Assert.Contains("FailedContinue:", slim.Answers[5]);
            Assert.StartsWith("Passed:", slim.Answers[6]);
            Assert.StartsWith("Released: Failed", slim.Answers[7]);
            Assert.Equal(Void, slim.Answers[8]);
        }

        private static void AssertHealthyNextRunner(ConcurrentRun run)
        {
            Assert.True(run.Failure == null, run.Describe());
            SlimRun slim = run.Run;
            Assert.True(slim.Launch.NormalCompletion && slim.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(slim.Transport == null && slim.RunnerExit == "0" && slim.Drained && slim.Answers.Length == 8, run.Describe());
            Assert.Equal("OK", slim.Answers[0]);
            Assert.StartsWith("Mega ", slim.Answers[1]);
            foreach (string row in slim.Answers.Skip(2).Take(4)) Assert.StartsWith("Passed: ", row);
            Assert.StartsWith("Released: Succeeded", slim.Answers[6]);
            Assert.Equal(Void, slim.Answers[7]);
        }

        // [Constraint] Each runner's own observation names its own private host and exactly one Chrome root (the
        //   member of its own Job with the pinned browser image and no --type= child role), its profile read from
        //   that root's own raw command line. Mirrors AssertOwnBrowserAndProcesses in
        //   Assertion.Product___ConcurrentRunnerIsolation.cs for this scenario's own five runs.
        private static void AssertOwnBrowserAndProcesses(ConcurrentRunnerIsolationCase campaign, ConcurrentRun[] runs)
        {
            var profiles = new string[runs.Length];
            var members = new HashSet<int>[runs.Length];
            for (int i = 0; i < runs.Length; i++)
            {
                SlimObservation open = runs[i].Run.Observations.Single();
                Assert.Contains(open.Members, member => string.Equals(member.Image, ShippingRuntimeCommand.ExecutablePath, StringComparison.OrdinalIgnoreCase));
                SlimMember chrome = open.Members.Single(member => string.Equals(member.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase) &&
                    member.CommandLine != null && !member.CommandLine.Contains("--type="));
                profiles[i] = Profile(chrome.CommandLine);
                Assert.StartsWith(campaign.SharedBrowserProfiles + "\\", profiles[i], StringComparison.OrdinalIgnoreCase);
                members[i] = new HashSet<int>(open.Members.Select(member => member.Pid));
            }
            Assert.Equal(runs.Length, profiles.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            for (int i = 0; i < runs.Length; i++)
                for (int j = i + 1; j < runs.Length; j++)
                    Assert.Empty(members[i].Intersect(members[j]));
        }

        private static string Execution(ConcurrentRun run)
        {
            string answer = run.Run.Answers[1];
            Assert.StartsWith("Mega ", answer);
            return answer.Substring("Mega ".Length);
        }

        private static string Profile(string commandLine)
        {
            const string ProfileFlag = "--user-data-dir=";
            int at = commandLine.IndexOf(ProfileFlag, StringComparison.Ordinal);
            if (at < 0) return "(no " + ProfileFlag + " in " + commandLine + ")";
            int from = at + ProfileFlag.Length;
            if (from < commandLine.Length && commandLine[from] == '"')
            {
                int close = commandLine.IndexOf('"', from + 1);
                return close < 0 ? commandLine.Substring(from + 1) : commandLine.Substring(from + 1, close - from - 1);
            }
            int end = commandLine.IndexOf(' ', from);
            return end < 0 ? commandLine.Substring(from) : commandLine.Substring(from, end - from);
        }

        private static string Sha256Hex(byte[] bytes)
        {
            using (SHA256 hash = SHA256.Create())
                return string.Concat(hash.ComputeHash(bytes).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }
    }
}
