// ◆ Five concurrent stock-runner executions on one deliberately shared data root: own identity, record, browser and
//   process membership through the shipping entry, and a named peer's own-host loss beside healthy peers and next test.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Composition: five stock FitSharp 2022.11.13 runners, each over stdio Slim in its own owned Job,
    //   each loading the pinned fixture from its own deployed closure, each launching the shipping runtime EXE as its
    //   private host and the pinned Chrome image in that host's owned Job. One MEGA_DATA_ROOT is shared by all of
    //   them on purpose, so they share that root's .catalog, .browser-profiles, .video-scratch and its dispatch and
    //   video exclusions; every other root (case, TEMP, publication, settings, page) stays each runner's own.
    // [Constraint] The five carry the same test reference and the same settings bytes, and differ only in their
    //   invocation identity and their run and attempt references. ActivationIdentity derives the execution and the
    //   activation id as distinct tagged digests of the invocation id alone, so five distinct answered identities
    //   follow from five distinct supplied invocation ids and decide nothing about adoption. They are kept as
    //   end-to-end wiring invariants: each runner's own supplied invocation identity reached a real activation and came
    //   back as that runner's own identity through its fixture answer, the shared catalog and the shipping locate.
    //   What carries the isolation weight is each execution listed, after following any returned continuation to a
    //   completed traversal, under its own references, its own folded-name folder under the shared root, the
    //   absent catalog in each runner's own root, and the disjoint
    //   pids and browser profiles. An actual adoption-refusal oracle would have to vary something the exact-retry rule
    //   decides on, and is not claimed here.
    // [Constraint] One owned native group runs exactly one of these Facts: each builds its own full campaign of five
    //   or six live deployments and its own shared root, so an -Assemblies-only selection would raise eleven
    //   deployments and two shared roots in one invocation. Select one exact -Cases identity per run and do not overlap
    //   the two.
    // [Constraint] The declared terms are StockRunnerCase.EvidenceSettings, which request no FailureVideo and no
    //   VerificationStills. So no recording is accepted, no encoding job exists, and neither the machine-wide
    //   admission exclusion scope these terms name nor the CPU admission thresholds are acquired or consulted on this
    //   course: both belong to encoding admission only. This campaign therefore owns no whole-machine lock.
    // [Constraint] Observed only through each runner's own Slim answers, its own owned Job and the shipping reads of
    //   the shared root. No assertion reads a peer's result for a runner's own claim, and no claim rests on the
    //   absence of a crash.
    public sealed class ConcurrentRunnerIsolationProductTest
    {
        private const int Concurrent = 5;
        private const string Void = "/__VOID__/";
        private const string SharedTest = "script-shared-root";
        private const string SlimException = "__EXCEPTION__:";
        private const string ProfileFlag = "--user-data-dir=";
        private const int Answers = 9;
        private const int Commands = 5;
        private const int Victim = 2;

        // [Constraint] Oracle, for each of the five from its own result only: its Slim child completed normally and
        //   drained to itself, its runner exited 0 and no transport faulted; its nine answers are the fixture's, with
        //   all five authored rows Passed, End returning Released with outcome Succeeded and Dispose returning.
        // [Constraint] Oracle, identity and record: each execution locates on the shared root, after following any
        //   returned continuation to a completed traversal, as the one item under its own run/test/attempt
        //   references with its own activation identity, and owns its own folder under
        //   the shared root by ExecutionBinding's folded-name rule. Each runner's own unshared data root holds no
        //   catalog at all, so the shared root was genuinely the one in force. The pairwise distinctness of the five
        //   execution and activation identities is the wiring invariant above, not an adoption decision.
        // [Constraint] Oracle, browser and process membership: each runner's own observation names its own private
        //   host and exactly one Chrome root, whose profile is its own child of the one shared .browser-profiles root;
        //   the five profiles and the five publication roots are pairwise distinct, and no two runners' observed Job
        //   members share a process identity.
        // [Constraint] Oracle, overlapping useful progress: every execution's own sealed rows print its five commands
        //   Completed, each with a valid Observed started bracket, and the latest of the five "had certainly started"
        //   instants is strictly before the earliest of the five "had certainly not reached its last command"
        //   instants. That one instant lies inside all five executions' own command sequences, so the five were
        //   productively inside their own sequences at the same time. This is an actual overlap of five productive
        //   execution sequences; it is no capacity claim, no universal-clock claim, and no claim that five CPU-bound
        //   operations ran at once — a script's deliberate idle is opportunity, never simultaneous work.
        // [Constraint] The comparison is exactly the relation SharedPrimitives ObservedOrder uses for valid UTC
        //   intervals (first.UtcAfter < second.UtcBefore means Before), applied pairwise to the five, and
        //   ObservedOrder's own Constraint says shape plays no part: nothing here depends on the brackets being
        //   degenerate Points, and because the comparison is strict, touching brackets fail here just as they are
        //   Unordered there. Only recorded UTC brackets are compared. ObservedOrder's tick branch cannot apply to
        //   these observations at all: they carry SourceKnown false under a per-host clock domain, so no raw
        //   cross-domain tick is ever read as an occurrence time.
        // [Constraint] Oracle, settlement under the shared dispatch exclusion: each execution is carried to Published
        //   by the operator's own exact recovery, taken uniformly for all five, and every execution's sealed rows read
        //   back byte for byte unchanged after every other execution's recovery and publication. The readiness each
        //   execution had reached before any recovery is recorded as measured evidence of how far the in-run coalescing
        //   worker got; it is not an oracle here, because which runner's Job-contained worker holds the one shared
        //   dispatch exclusion at which moment is not established by any current contract. The uniform recovery is
        //   what makes that promise reachable, not evidence that it was kept: automatic in-run shared-worker progress
        //   on a shared root stays owed, and so do concurrent capture, frames and video under these no-recording terms.
        [Fact]
        public void ConcurrentStockRunners_ReachFiveOwnIsolatedExecutionsPublishedByUniformOperatorRecovery_WhenOneDataRootIsShared()
        {
            var campaign = new ConcurrentRunnerIsolationCase(Concurrent);
            ConcurrentRun[] runs = campaign.RunAll(Concurrent, index => Script(campaign, index, false));
            foreach (ConcurrentRun run in runs) AssertHealthyRunner(run);

            string[] executions = runs.Select(run => Execution(run)).ToArray();
            Assert.Equal(Concurrent, executions.Distinct(StringComparer.Ordinal).Count());
            var located = new LocatedTraversal[Concurrent];
            for (int i = 0; i < Concurrent; i++)
            {
                located[i] = campaign.Locate(i, executions[i]);
                Assert.True(located[i].CompletedTraversal(executions[i]), located[i].Describe());
                Assert.Equal(References(i), located[i].References);
                Assert.True(Directory.Exists(Path.Combine(campaign.SharedDataRoot, executions[i].ToLowerInvariant())), located[i].Describe());
                Assert.False(Directory.Exists(Path.Combine(campaign.Runner(i).DataRoot, ".catalog")), campaign.Runner(i).DataRoot);
            }
            Assert.Equal(Concurrent, located.Select(one => one.ActivationId).Distinct(StringComparer.Ordinal).Count());
            AssertOwnBrowserAndProcesses(campaign, runs);

            var windows = new ProgressWindow[Concurrent];
            var sealedRows = new CommandRun[Concurrent];
            for (int i = 0; i < Concurrent; i++)
            {
                Console.Error.WriteLine("shared-root readiness before any recovery, runner " + Tag(i) + ": " + located[i].Readiness);
                WatchedRecovery recovery = campaign.Recover(i, executions[i], located[i].ActivationId);
                Assert.True(recovery.Launch.NormalCompletion && recovery.Launch.ExitCode == RecoveryWatch.Settled && recovery.RecoveryExitCode == 0, recovery.Describe());
                Assert.DoesNotContain("mega: refused:", recovery.Output);
                AssertPublished(campaign, i, executions[i], located[i].ActivationId);
                sealedRows[i] = Rows(campaign, i, executions[i], located[i].ActivationId);
                windows[i] = ProgressWindow.Of(sealedRows[i]);
                Assert.True(windows[i].Commands == Commands && windows[i].StagesCompleted && windows[i].Established,
                    windows[i].Describe() + " " + sealedRows[i].Describe());
            }

            DateTimeOffset lastToStart = windows.Max(window => window.StartedBy);
            DateTimeOffset firstToReachItsLast = windows.Min(window => window.LastBegunAt);
            Assert.True(lastToStart < firstToReachItsLast,
                "no instant is inside all five executions' command sequences: " + string.Join(" | ", windows.Select(window => window.Describe())));

            for (int i = 0; i < Concurrent; i++)
            {
                Assert.Equal(sealedRows[i].Output, Rows(campaign, i, executions[i], located[i].ActivationId).Output);
                AssertOwnSucceededSpine(campaign, i, executions[i], located[i].ActivationId, References(i));
            }
        }

        // [Constraint] The same shared root and the same five runners, except that runner c3 alone, from inside its own
        //   Slim child, terminates the one private host of its own Job whose parent is its own runner, by that exact
        //   pid and creation time read again through the handle that terminates it. Nothing is selected by image name
        //   alone, nothing outside that child's own Job is touched, and no peer is stimulated.
        // [Constraint] Oracle, the named victim from its own result: its Slim child still completed normally, drained
        //   and its runner exited 0; the kill names exactly the host its own observation named, with exit code 9; its
        //   rows up to the kill Passed; the first authored row after the kill fails visibly; and from that answer on it
        //   never reports a passed row or a Succeeded release. Its own execution is listed on the shared root under its
        //   own references and owns its own folder there. Its own overview must first be an established read of its own
        //   record — a normally completed command, exit 0 (which is OpenReview's Found), and its own execution named in
        //   whichever of the two shapes OpenReview offers — before the negative that it never reads Succeeded is
        //   allowed to mean anything; a refused or empty read is a failure here, never a silent pass.
        // [Constraint] Oracle, the surviving peers, each from its own result only: four healthy runners exactly as the
        //   shared healthy course requires, with their own execution and activation identities, their own Chrome
        //   profiles under the shared .browser-profiles root, process identities disjoint from every peer and from the
        //   victim, and their own sealed Succeeded spines carried to Published. None of them answered the victim's
        //   execution identity or references. What the peers' own Job-contained workers did or did not discover of the
        //   victim's owed cleanup in the shared catalog is not observed here and is not claimed.
        // [Constraint] Oracle, the next test: a sixth runner started on the same shared root after the five returned
        //   reaches Released with outcome Succeeded and its own published execution, so one peer's own-host loss left
        //   the shared root admitting the next test's own start.
        // [Constraint] Oracle, no contamination by the victim's recovery: the victim's own exact recovery runs last,
        //   and every peer's and the next test's sealed rows read back byte for byte unchanged afterwards.
        [Fact]
        public void ConcurrentStockRunners_KeepSurvivingPeersAndTheNextTestHealthy_WhenOnePeerLosesItsOwnHost()
        {
            var campaign = new ConcurrentRunnerIsolationCase(Concurrent + 1);
            ConcurrentRun[] runs = campaign.RunAll(Concurrent, index => Script(campaign, index, index == Victim));

            ConcurrentRun victim = runs[Victim];
            Assert.True(victim.Failure == null, victim.Describe());
            SlimRun lost = victim.Run;
            Assert.True(lost.Launch.NormalCompletion && lost.Launch.ExitCode == FixtureEntryChild.Completed, victim.Describe());
            Assert.True(lost.Transport == null && lost.RunnerExit == "0" && lost.Drained && lost.Answers.Length == Answers, victim.Describe());
            SlimMember host = lost.Observations.Single().Members.Single(member => string.Equals(member.Image, ShippingRuntimeCommand.ExecutablePath, StringComparison.OrdinalIgnoreCase));
            Assert.True(lost.Killed != null && lost.Killed.Refusal == null && lost.Killed.Pid == host.Pid &&
                lost.Killed.CreatedTicks == host.CreatedTicks && lost.Killed.ExitCode == 9, victim.Describe());
            foreach (string passed in lost.Answers.Skip(2).Take(3)) Assert.StartsWith("Passed: ", passed);
            Assert.StartsWith(SlimException, lost.Answers[5]);
            foreach (string after in lost.Answers.Skip(5))
            {
                Assert.False(after.StartsWith("Passed: ", StringComparison.Ordinal), victim.Describe());
                Assert.False(after.StartsWith("Released: Succeeded", StringComparison.Ordinal), victim.Describe());
            }

            ConcurrentRun[] peers = runs.Where(run => run.Index != Victim).ToArray();
            foreach (ConcurrentRun peer in peers) AssertHealthyRunner(peer);
            ConcurrentRun next = campaign.RunLater(Concurrent, Script(campaign, Concurrent, false));
            AssertHealthyRunner(next);

            ConcurrentRun[] healthy = peers.Concat(new[] { next }).ToArray();
            string victimExecution = Execution(victim);
            string[] executions = healthy.Select(run => Execution(run)).ToArray();
            Assert.Equal(healthy.Length, executions.Distinct(StringComparer.Ordinal).Count());
            Assert.DoesNotContain(victimExecution, executions);
            AssertOwnBrowserAndProcesses(campaign, runs.Concat(new[] { next }).ToArray());

            LocatedTraversal victimListed = campaign.Locate(Victim, victimExecution);
            Assert.True(victimListed.CompletedTraversal(victimExecution), victimListed.Describe());
            Assert.Equal(References(Victim), victimListed.References);
            Assert.True(Directory.Exists(Path.Combine(campaign.SharedDataRoot, victimExecution.ToLowerInvariant())), victimListed.Describe());
            Console.Error.WriteLine("shared-root readiness of the lost-host victim before any recovery: " + victimListed.Readiness);

            var sealedRows = new CommandRun[healthy.Length];
            var activations = new string[healthy.Length];
            for (int i = 0; i < healthy.Length; i++)
            {
                int index = healthy[i].Index;
                LocatedTraversal one = campaign.Locate(index, executions[i]);
                Assert.True(one.CompletedTraversal(executions[i]), one.Describe());
                Assert.Equal(References(index), one.References);
                Assert.NotEqual(victimListed.ActivationId, one.ActivationId);
                activations[i] = one.ActivationId;
                WatchedRecovery recovery = campaign.Recover(index, executions[i], activations[i]);
                Assert.True(recovery.Launch.NormalCompletion && recovery.Launch.ExitCode == RecoveryWatch.Settled && recovery.RecoveryExitCode == 0, recovery.Describe());
                AssertPublished(campaign, index, executions[i], activations[i]);
                sealedRows[i] = Rows(campaign, index, executions[i], activations[i]);
                ProgressWindow window = ProgressWindow.Of(sealedRows[i]);
                Assert.True(window.Commands == Commands && window.StagesCompleted, window.Describe() + " " + sealedRows[i].Describe());
                AssertOwnSucceededSpine(campaign, index, executions[i], activations[i], References(index));
            }

            WatchedRecovery victimRecovery = campaign.Recover(Victim, victimExecution, victimListed.ActivationId);
            Assert.True(victimRecovery.Launch.NormalCompletion && victimRecovery.Launch.ExitCode == RecoveryWatch.Settled, victimRecovery.Describe());
            Assert.DoesNotContain("mega: refused:", victimRecovery.Output);
            CommandRun victimOverview = campaign.Read(Victim, "--mega-review", "overview", "--execution", victimExecution, victimListed.ActivationId);
            Assert.True(victimOverview.Launch.NormalCompletion && victimOverview.Launch.ExitCode == 0, victimOverview.Describe());
            Assert.Contains("overview: Found", victimOverview.Output);
            Assert.True(NamesItsOwnExecution(victimOverview.Output, victimExecution, References(Victim)), victimOverview.Describe());
            Assert.DoesNotContain(" Succeeded, completeness ", victimOverview.Output);
            Console.Error.WriteLine("lost-host victim after its own exact recovery: watch " + victimRecovery.RecoveryExitCode + " overview " + victimOverview.Output);

            for (int i = 0; i < healthy.Length; i++)
                Assert.Equal(sealedRows[i].Output, Rows(campaign, healthy[i].Index, executions[i], activations[i]).Output);
        }

        // [Constraint] One runner's authored script: the shared-root journey of five rows on its own page, with one
        //   observation while its session is open and a deliberate multi-second idle that widens the real window in
        //   which all the sessions are open. The window is not the evidence; the recorded command brackets are. The
        //   victim variant inserts exactly one own-host kill after the third row's idle, so every runner answers the
        //   same nine Slim results and the scripts stay comparable.
        private static string[] Script(ConcurrentRunnerIsolationCase campaign, int index, bool victim)
        {
            string tag = Tag(index);
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "attempt-" + tag, "", "invocation-" + tag, "runner-" + tag, SharedTest, "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Shared", "1", "Session", "SetOperationTimeout", "\t60000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Shared", "2", "Session", "EstablishSession", campaign.Runner(index).Page),
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Shared", "3", "Session", "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("pause", "5000"),
            };
            if (victim) steps.Add(StockRunnerCase.Step("kill-host", ShippingRuntimeCommand.ExecutablePath));
            steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Shared", "4", "Session", "VerifyProperty", "#greeting\ttext\tHello Mega"));
            steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Shared", "5", "Session", "EndSession", ""));
            steps.Add(StockRunnerCase.Step("call", "EndExecution"));
            steps.Add(StockRunnerCase.Step("call", "Dispose"));
            return steps.ToArray();
        }

        private static void AssertHealthyRunner(ConcurrentRun run)
        {
            Assert.True(run.Failure == null, run.Describe());
            SlimRun slim = run.Run;
            Assert.True(slim.Launch.NormalCompletion && slim.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(slim.Transport == null && slim.RunnerExit == "0" && slim.Drained && slim.Answers.Length == Answers, run.Describe());
            Assert.Equal("OK", slim.Answers[0]);
            Assert.StartsWith("Mega ", slim.Answers[1]);
            foreach (string row in slim.Answers.Skip(2).Take(Commands)) Assert.StartsWith("Passed: ", row);
            Assert.StartsWith("Released: Succeeded", slim.Answers[7]);
            Assert.Equal(Void, slim.Answers[8]);
        }

        // [Constraint] Each runner's own observation names its own private host and exactly one Chrome root (the
        //   member of its own Job with the pinned browser image and no --type= child role). The profile is read from
        //   that root's own raw command line.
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
            Assert.Equal(runs.Length, runs.Select(run => campaign.Runner(run.Index).PublicationRoot).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            for (int i = 0; i < runs.Length; i++)
                for (int j = i + 1; j < runs.Length; j++)
                    Assert.Empty(members[i].Intersect(members[j]));
        }

        private static void AssertPublished(ConcurrentRunnerIsolationCase campaign, int index, string execution, string activation)
        {
            string report = campaign.Runner(index).NewFile("final-wait.txt");
            CommandRun wait = campaign.Read(index, "--mega-final-wait", "--report-file", report, "--execution", execution, activation, "--timeout-seconds", "45", "--poll-ms", "500");
            string waited = File.Exists(report) ? File.ReadAllText(report) : "(no report)";
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.ExitCode == 0 && waited.Contains("readiness: Published"), wait.Describe() + " report: " + waited);
        }

        // [Constraint] An established overview read of this execution's own record, in either shape OpenReview offers:
        //   the published spine under its own references, or, before one exists, the live summary labelled not final.
        //   Both name this execution identity, so neither a refused nor an empty read can satisfy this, and both print
        //   "<terminal>, completeness " so a later negative over the terminal covers either shape.
        private static bool NamesItsOwnExecution(string overview, string execution, string references)
        {
            return overview.Contains("spine: execution " + execution + ", references " + references + ", terminal ")
                || overview.Contains("live summary (not final): execution " + execution + ", terminal ");
        }

        private static void AssertOwnSucceededSpine(ConcurrentRunnerIsolationCase campaign, int index, string execution, string activation, string references)
        {
            CommandRun overview = campaign.Read(index, "--mega-review", "overview", "--execution", execution, activation);
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.ExitCode == 0, overview.Describe());
            Assert.Contains("final: true", overview.Output);
            Assert.Contains("spine: execution " + execution + ", references " + references + ", terminal ", overview.Output);
            Assert.Contains(" Succeeded, completeness ", overview.Output);
        }

        private static CommandRun Rows(ConcurrentRunnerIsolationCase campaign, int index, string execution, string activation)
        {
            CommandRun rows = campaign.Read(index, "--mega-review", "rows", "--execution", execution, activation, "--max-items", "100");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.ExitCode == 0, rows.Describe());
            return rows;
        }

        // [Constraint] The execution identity this runner's own fixture answered at its own Begin.
        private static string Execution(ConcurrentRun run)
        {
            string answer = run.Run.Answers[1];
            Assert.StartsWith("Mega ", answer);
            return answer.Substring("Mega ".Length);
        }

        private static string References(int index)
        {
            return "run runner-" + Tag(index) + ", test " + SharedTest + ", attempt attempt-" + Tag(index);
        }

        private static string Tag(int index)
        {
            return "c" + (index + 1).ToString(CultureInfo.InvariantCulture);
        }

        // [Constraint] The profile a Chrome root was launched with, read from its raw command line: the value of
        //   --user-data-dir, quoted when the owned launcher's standard quoting quoted it. A truncated or absent value
        //   fails the shared-profile-root assertion rather than passing silently.
        private static string Profile(string commandLine)
        {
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
    }
}
