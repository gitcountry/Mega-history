// ◆ Five concurrent stock-runner executions, each with a genuine accepted FailureVideo job, on one deliberately
//   shared data root AND one deliberately shared publication root: every one of the five reaches verified
//   published output BEFORE any sixth or later execution ever starts or kicks a worker, with own frame/window/
//   job/output chains kept separate. A healthy sixth execution admitted only afterward is a separate isolation
//   check, never a rescue and never a claim of next-test progress while evidence is owed (that course belongs to
//   the existing NextTestRelease Fact, not duplicated here). No operator recovery and no test-side kick settle
//   any of it.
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
    //   ContinuedFailure FailureVideo job (RescueFreeCohortProgressSettings/Scripts). ConcurrentRunnerIsolationCase
    //   (6, sharedPublicationRoot: true) replaces both MEGA_DATA_ROOT and MEGA_PUBLICATION_ROOT in each runner's
    //   own copy of its environment; every other root (case, TEMP, settings file bytes, page, browser profile,
    //   owned Job) stays each runner's own, exactly as the existing two Facts in
    //   Arrangement.Setup___ConcurrentRunnerIsolationCase.cs still do with their unmodified one-argument
    //   constructor. The sixth runner is started only after every cohort oracle below has already passed.
    // [Constraint] No step in this Fact ever runs --mega-recover or launches the shared-worker executable itself:
    //   every settlement this Fact credits is reached only by the worker ExecutionLifecycle's own release step
    //   kicks (step 9) of the FIVE cohort hosts themselves, observed through ordinary read-only --mega-review and
    //   --mega-final-wait calls taken before the sixth runner exists. A later execution's own ordinary kick could
    //   coalesce onto earlier owed work (a real, separately supported product behavior), so that kick is never
    //   issued until after the cohort's own settlement is independently read; crediting a later kick as the
    //   cohort's own automatic progress is exactly the claim this ordering forecloses, not merely disclaims.
    public sealed class RescueFreeCohortProgressProductTest
    {
        private const int VideoRunners = 5;
        private const string Void = "/__VOID__/";
        private const string SlimException = "__EXCEPTION__:";
        private const string ContinuedFailure = "ContinuedFailure";
        private const string Published = "Published";

        [Fact]
        public void FiveStockRunners_SettleEveryAcceptedVideoBeforeAnySixthExecutionCanKick_OnOneSharedDataAndPublicationRoot_ThenAdmitAHealthyIsolatedExecution()
        {
            var campaign = new ConcurrentRunnerIsolationCase(VideoRunners + 1, true);
            Assert.NotNull(campaign.SharedPublicationRoot);
            for (int i = 0; i < VideoRunners; i++) RescueFreeCohortProgressSettings.ApplyFailureVideoTerms(campaign.Runner(i));

            ConcurrentRun[] runs = campaign.RunAll(VideoRunners, index => RescueFreeCohortProgressScripts.FailingVideoScript(campaign, index));
            foreach (ConcurrentRun run in runs) AssertFailedWithAcceptedVideo(run);

            string[] executions = runs.Select(Execution).ToArray();
            Assert.Equal(VideoRunners, executions.Distinct(StringComparer.Ordinal).Count());
            var located = new LocatedTraversal[VideoRunners];
            for (int i = 0; i < VideoRunners; i++)
            {
                located[i] = campaign.Locate(i, executions[i]);
                Assert.True(located[i].CompletedTraversal(executions[i]), located[i].Describe());
                Assert.Equal(RescueFreeCohortProgressScripts.References(i, RescueFreeCohortProgressScripts.VideoTest), located[i].References);
                Assert.True(Directory.Exists(Path.Combine(campaign.SharedDataRoot, executions[i].ToLowerInvariant())), located[i].Describe());
                Assert.False(Directory.Exists(Path.Combine(campaign.Runner(i).DataRoot, ".catalog")), campaign.Runner(i).DataRoot);
            }
            Assert.Equal(VideoRunners, located.Select(l => l.ActivationId).Distinct(StringComparer.Ordinal).Count());
            AssertOwnBrowserAndProcesses(campaign, runs);

            // The sole no-rescue settlement oracle, read before anything sixth exists: one real public
            // --mega-final-wait over exactly the five cohort tuples. ObligationRules.SealReadiness requires every
            // job terminal before Seal, and Seal precedes Publish, so a Published row here already implies every
            // one of this execution's jobs is terminal; this is not weakened to a directory or Pending check.
            string preNextReport = campaign.Runner(0).NewFile("pre-next-final-wait.txt");
            CommandRun preNextWait = RunFinalWait(campaign, preNextReport, executions, located, "5", "500");
            FinalWaitRows preNext = FinalWaitRows.Parse(File.Exists(preNextReport) ? File.ReadAllText(preNextReport) : "(no report)",
                executions, located.Select(l => l.ActivationId).ToArray());
            Console.Error.WriteLine("pre-next cohort final wait, no sixth execution exists yet: " + preNext.Describe());
            Assert.True(preNextWait.Launch.NormalCompletion, preNextWait.Describe());
            Assert.False(preNext.Malformed, preNext.Describe());
            for (int i = 0; i < VideoRunners; i++)
                Assert.True(preNext.ReadinessAt(i) == Published, "execution " + executions[i] + " did not reach Published before any later execution existed: " + preNext.Describe());
            Assert.True(preNextWait.Launch.ExitCode == 0, "pre-next final wait did not confirm every cohort execution published with no sixth execution and no recovery call: " + preNext.Describe());

            // Every full immutable frame/window/job/output join, per execution, still before any sixth execution:
            // the scenario's own exact job set (exactly one ContinuedFailure job — a second would be a real finding,
            // never silently dropped), its trigger ledger row, the index's own independent record of that same
            // output item under its own VideoOutput use (cross-checked field for field against the job's claim),
            // the job's own real admitted input frames pinned back through a real shipping --window read
            // (SliceRules.JobStates/Pins), and one shipping evidence export whose returned bytes' length and
            // SHA-256 equal the published reference. Exported-byte digest equality is established; independently
            // decoding or playing the MP4 is a distinct, unmade claim.
            var beforeRows = new string[VideoRunners];
            var qualifiedJobIds = new string[VideoRunners];
            var qualifiedItemIds = new string[VideoRunners];
            for (int i = 0; i < VideoRunners; i++)
            {
                CommandRun rowsRun = campaign.Read(i, "--mega-review", "rows", "--execution", executions[i], located[i].ActivationId, "--max-items", "500");
                Assert.True(rowsRun.Launch.NormalCompletion && rowsRun.Launch.ExitCode == 0, rowsRun.Describe());
                beforeRows[i] = rowsRun.Output;

                List<VideoJobRow> accepted = VideoJobRow.Parse(rowsRun.Output)
                    .Where(j => string.Equals(j.ExecutionId, executions[i], StringComparison.OrdinalIgnoreCase) && j.TriggerClass == ContinuedFailure)
                    .ToList();
                Assert.True(accepted.Count == 1, "execution " + executions[i] + " does not list exactly one ContinuedFailure job (the scenario's own exact expected set): " +
                    accepted.Count + " found: " + rowsRun.Output);
                VideoJobRow job = accepted[0];
                Assert.True(job.Disposition == "Completed" && job.HasOutput, "execution " + executions[i] + " job not Completed with a verified output: " + job.Describe());
                qualifiedJobIds[i] = job.QualifiedJobId;
                qualifiedItemIds[i] = job.QualifiedItemId;

                List<TriggerRow> triggers = TriggerRow.Parse(rowsRun.Output).Where(t => t.TriggerId == job.TriggerId).ToList();
                Assert.True(triggers.Count == 1, "execution " + executions[i] + " trigger ledger does not list exactly one row for " + job.TriggerId + ": " + rowsRun.Output);
                Assert.Equal(ContinuedFailure, triggers[0].TriggerClass);

                List<IndexItemRow> outputIndex = IndexItemRow.Parse(rowsRun.Output).Where(x => x.ItemId == job.ItemId).ToList();
                Assert.True(outputIndex.Count == 1, "execution " + executions[i] + " index does not list exactly one entry for item " + job.ItemId + ": " + rowsRun.Output);
                IndexItemRow output = outputIndex[0];
                Assert.True(output.IsVideoOutputUse, "execution " + executions[i] + "'s own output item is not indexed under a VideoOutput use: " + rowsRun.Output);
                Assert.Equal(job.InventoryRevision, output.InventoryRevision);
                Assert.Equal(job.Generation, output.Generation);
                Assert.Equal(job.Length, output.Length);
                Assert.Equal(job.Sha256, output.Sha256);

                // The output item's own VideoOutput use carries no window id (JobRules.Completion:189 — no capture
                // produced the output item itself), so the real frame/window relation is read from the job's own
                // admitted VideoInput frames instead, then confirmed through the one existing public --window
                // filter: SliceRules.JobStates relates a job to the filtered index only via Pins, which walks the
                // job's own Windows/Frames, not the output item's empty WindowId. A job genuinely pinned by its
                // own real window must appear in that filtered read's own job list.
                List<IndexItemRow> inputFrames = IndexItemRow.Parse(rowsRun.Output).Where(x => x.IsVideoInputUse && x.Windows.Count > 0).ToList();
                Assert.True(inputFrames.Count > 0, "execution " + executions[i] + " admits no VideoInput frame with a real window id: " + rowsRun.Output);
                List<string> candidateWindows = inputFrames.SelectMany(x => x.Windows).Distinct(StringComparer.Ordinal).ToList();

                bool pinned = false;
                var windowEvidence = new List<string>();
                foreach (string windowId in candidateWindows)
                {
                    CommandRun windowRun = campaign.Read(i, "--mega-review", "rows", "--execution", executions[i], located[i].ActivationId,
                        "--window", windowId, "--max-items", "500");
                    Assert.True(windowRun.Launch.NormalCompletion && windowRun.Launch.ExitCode == 0, windowRun.Describe());
                    bool jobPinned = VideoJobRow.Parse(windowRun.Output).Any(j => j.QualifiedJobId == job.QualifiedJobId);
                    bool framePresent = IndexItemRow.Parse(windowRun.Output).Any(x => x.IsVideoInputUse && inputFrames.Any(f => f.ItemId == x.ItemId));
                    windowEvidence.Add("window " + windowId + " job-pinned=" + jobPinned + " frame-present=" + framePresent);
                    if (jobPinned && framePresent) { pinned = true; break; }
                }
                Assert.True(pinned, "execution " + executions[i] + "'s own job is not pinned back by any real --window read of its admitted input frames: " +
                    string.Join("; ", windowEvidence) + " | " + rowsRun.Output);

                string outFile = campaign.Runner(i).NewFile("exported-video.mp4");
                CommandRun evidence = campaign.Read(i, "--mega-review", "evidence", "--execution", executions[i], located[i].ActivationId,
                    "--item-id", job.ItemId, "--inventory-revision", job.InventoryRevision, "--generation", job.Generation,
                    "--length", job.Length, "--sha256", job.Sha256, "--offset", "0", "--max-bytes", "23592960", "--out-file", outFile);
                Assert.True(evidence.Launch.NormalCompletion && evidence.Launch.ExitCode == 0, evidence.Describe());
                Assert.True(File.Exists(outFile), outFile);
                byte[] bytes = File.ReadAllBytes(outFile);
                Assert.Equal(long.Parse(job.Length, CultureInfo.InvariantCulture), bytes.LongLength);
                Assert.Equal(job.Sha256, Sha256Hex(bytes), StringComparer.OrdinalIgnoreCase);
            }
            // Own chains stay their own: each execution's job and output identity is read qualified by its own
            // ExecutionId (bare item/job names are execution-scoped per JobRules and are never compared across
            // executions), and the five qualified identities are pairwise distinct.
            Assert.Equal(VideoRunners, qualifiedJobIds.Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(VideoRunners, qualifiedItemIds.Distinct(StringComparer.Ordinal).Count());

            // Only now, with settlement already independently established above, is the publication side's own
            // execution-unique namespace worth recording: a directory appearing here is structural (one rename,
            // never replacing another execution's namespace) and is not itself a success oracle — PublicationStore
            // can hold a failure record, and ObligationRules.SealReadiness alone already decided readiness above.
            for (int i = 0; i < VideoRunners; i++)
                Assert.True(Directory.Exists(Path.Combine(campaign.SharedPublicationRoot, executions[i].ToLowerInvariant())), campaign.SharedPublicationRoot);

            // Post-settlement isolation check only: a healthy sixth execution is admitted on the same shared root
            // after every cohort job is already Published. This is finite release and ordinary isolation, not a
            // claim that a next test progressed while evidence was owed — that overlap belongs to the existing
            // NextTestRelease Fact's own separate, genuinely-Pending-video course.
            ConcurrentRun next = campaign.RunLater(VideoRunners, RescueFreeCohortProgressScripts.HealthyNextScript(campaign, VideoRunners));
            AssertHealthyNextRunner(next);
            string nextExecution = Execution(next);
            Assert.DoesNotContain(nextExecution, executions);
            Assert.True(Directory.Exists(Path.Combine(campaign.SharedPublicationRoot, nextExecution.ToLowerInvariant())), campaign.SharedPublicationRoot);

            // No contamination from the sixth execution: every cohort execution's own sealed rows read back byte
            // for byte identical to the snapshot already taken above, before the sixth execution ever started.
            for (int i = 0; i < VideoRunners; i++)
            {
                CommandRun rowsAfter = campaign.Read(i, "--mega-review", "rows", "--execution", executions[i], located[i].ActivationId, "--max-items", "500");
                Assert.True(rowsAfter.Launch.NormalCompletion && rowsAfter.Launch.ExitCode == 0, rowsAfter.Describe());
                Assert.Equal(beforeRows[i], rowsAfter.Output);

                CommandRun overview = campaign.Read(i, "--mega-review", "overview", "--execution", executions[i], located[i].ActivationId);
                Assert.True(overview.Launch.NormalCompletion && overview.Launch.ExitCode == 0, overview.Describe());
                Assert.Contains("final: true", overview.Output);
                Assert.Contains("spine: execution " + executions[i] + ", references " + RescueFreeCohortProgressScripts.References(i, RescueFreeCohortProgressScripts.VideoTest), overview.Output);
                Assert.Contains(" Failed, completeness ", overview.Output);
            }
        }

        private static CommandRun RunFinalWait(ConcurrentRunnerIsolationCase campaign, string report, string[] executions, LocatedTraversal[] located, string timeoutSeconds, string pollMs)
        {
            var arguments = new List<string> { "--mega-final-wait", "--report-file", report };
            for (int i = 0; i < executions.Length; i++)
            {
                arguments.Add("--execution");
                arguments.Add(executions[i]);
                arguments.Add(located[i].ActivationId);
            }
            arguments.Add("--timeout-seconds");
            arguments.Add(timeoutSeconds);
            arguments.Add("--poll-ms");
            arguments.Add(pollMs);
            return campaign.Read(0, arguments.ToArray());
        }

        // [Constraint] Oracle, per video runner from its own result only: its Slim child completed normally; its
        //   runner exited 0 and no transport faulted; nine answers, the fourth authored row (WaitCondition over a
        //   condition the fixed local page can never satisfy) answers a thrown FailedContinue (REQ-020/023's
        //   continuation-permitted classification), the fifth (EndSession) still Passes, and End returns
        //   Released: Failed (REQ-042: an observed supported-operation failure is failed even when continuation
        //   was permitted) with Dispose returning. Drained (the owned Job returning to this process alone within
        //   SlimSteps' own 60 s bound) is asserted here too, as an ordinary independent inner-cleanup fact distinct
        //   from settlement — it is required to be true, not skipped, because cleanup and settlement are different
        //   checks; it still establishes nothing about whether the video published, which is proved separately
        //   below.
        private static void AssertFailedWithAcceptedVideo(ConcurrentRun run)
        {
            Assert.True(run.Failure == null, run.Describe());
            SlimRun slim = run.Run;
            Assert.True(slim.Launch.NormalCompletion && slim.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(slim.Transport == null && slim.RunnerExit == "0" && slim.Drained && slim.Answers.Length == 9, run.Describe());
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
