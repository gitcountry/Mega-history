// ◆ The stock-runner release path with retained Pending video, real channel loss during startup or ending, and
//   the exact killed runner's independently observed exit while its private host ends by its existing deadline.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class NextTestReleaseProductTest
    {
        // [Constraint] Local stock2022.11.13/Slim and shipping Entry, with real Chrome and a fixed zero-start CPU
        //   admission profile. Pending workers are deliberately ended only after the bracketed temporal proof and
        //   ordinary fixture/browser cleanup; this does not prove natural worker exit or completed encoding.
        [global::Xunit.Fact]
        public void NextTestRelease_StartsNextTestOnlyAfterPredecessorReleased()
        {
            _ = nameof(global::Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.IScriptExecution.EndExecution);
            _ = nameof(global::Mega.Automation.RunnerIntegration.Mega);
            var live = new NextTestReleaseCase(true);
            SlimRun run = live.Run();
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(run.Transport == null && run.RunnerExit == "0" && run.Drained, run.Describe());
            Assert.Equal(21, run.Answers.Length);
            Assert.Equal("OK", run.Answers[0]);
            foreach (int index in new[] { 2, 3, 9, 10, 15, 16, 17 }) Assert.StartsWith("Passed: ", run.Answers[index]);
            Assert.Equal("OK", run.Answers[4]);
            Assert.Contains("PredecessorUnsettled", run.Answers[5]);
            Assert.Equal("false", run.Answers[6], true);
            Assert.Equal("/__VOID__/", run.Answers[7]);
            Assert.StartsWith("__EXCEPTION__:", run.Answers[11]);
            Assert.Contains("System.ArgumentException: Terminal: \r\n", run.Answers[11]);
            Assert.StartsWith("Released: Failed", run.Answers[12]);
            Assert.Equal("OK", run.Answers[13]);
            Assert.StartsWith("Released: Succeeded", run.Answers[18]);
            Assert.Equal("/__VOID__/", run.Answers[19]);
            Assert.Equal("/__VOID__/", run.Answers[20]);
            Assert.Equal(live.PolicyHash, live.PolicyHashAfter);

            Dictionary<string, string> workers = NextTestReleaseObservation.ReadFields(live.WorkerPath);
            Assert.False(workers.ContainsKey("fault"), workers.ContainsKey("fault") ? workers["fault"] : run.Describe());
            Assert.Equal("true", workers["tail-prerequisites-established"]);
            Assert.Equal("true", workers["required-product-origins-closed"]);
            Assert.Equal("scripted-after-runner-exit", workers["intervention-scope"]);
            Assert.Equal("true", workers["known-workers-exited"]);
            int unclassified = int.Parse(workers["unclassified-observation-count"], CultureInfo.InvariantCulture);
            Assert.True(unclassified >= 0);
            for (int i = 0; i < unclassified; i++)
            {
                string key = "unclassified-" + i.ToString(CultureInfo.InvariantCulture) + "-";
                Assert.Equal("unclassified", workers[key + "role"]);
                Assert.True(int.Parse(workers[key + "pid"], CultureInfo.InvariantCulture) > 0);
                Assert.True(long.Parse(workers[key + "birth"], CultureInfo.InvariantCulture) > 0);
                Assert.False(string.IsNullOrEmpty(workers[key + "image"]));
                Assert.False(string.IsNullOrEmpty(workers[key + "command"]));
                Assert.Contains(workers[key + "state"], new[] { "live-at-observation", "exited-at-observation" });
                Assert.Equal("observed-current-own-job", workers[key + "membership"]);
                Assert.Equal("false", workers[key + "targeted"]);
                int arguments = int.Parse(workers[key + "argv-count"], CultureInfo.InvariantCulture);
                Assert.True(arguments > 0);
                for (int argument = 0; argument < arguments; argument++)
                    Assert.NotNull(workers[key + "argv-" + argument.ToString(CultureInfo.InvariantCulture)]);
            }

            Dictionary<string, string> before = Checkpoint(live.BeforePath, "before");
            Dictionary<string, string> during = Checkpoint(live.DuringPath, "during");
            Dictionary<string, string> after = Checkpoint(live.AfterPath, "after");
            Assert.Equal("CpuBusy", before["pending-reason"]);
            Assert.Equal("true", before["selected-at-bracket-normal"]);
            Assert.Equal("0", before["selected-at-bracket-exit"]);
            Assert.Contains(before["job"], before["selected-at-bracket"]);
            Assert.Contains(before["input-index-at-bracket"], before["selected-at-bracket"]);
            Assert.StartsWith("index " + before["input-flags"] + " ", before["input-index-at-bracket"]);
            Assert.Matches("(^| )use VideoInput window " + Regex.Escape(before["input-window"]) + "($| )", before["input-index-at-bracket"]);
            Assert.Equal("Mega " + before["execution"], run.Answers[1]);
            Assert.Equal(before["execution"], run.Answers[8]);
            Assert.Equal("Mega " + during["successor"], run.Answers[14]);
            Assert.NotEqual(before["execution"], during["successor"]);
            foreach (Dictionary<string, string> later in new[] { during, after })
            {
                foreach (string key in new[] { "execution", "activation", "job", "input-flags", "input-window", "input-sha", "input-length" })
                    Assert.Equal(before[key], later[key]);
            }

            int first = Array.IndexOf(run.Report, "next-checkpoint before " + ChildText.Encode(live.BeforePath));
            int begin = Array.IndexOf(run.Report, "next-call " + ChildText.Encode("C") + " " + ChildText.Encode("BeginExecution"));
            int middle = Array.IndexOf(run.Report, "next-checkpoint during " + ChildText.Encode(live.DuringPath));
            int end = Array.IndexOf(run.Report, "next-call " + ChildText.Encode("C") + " " + ChildText.Encode("EndExecution"));
            int armed = Array.IndexOf(run.Report, "next-after-runner armed " + ChildText.Encode(live.WorkerPath) + " " + ChildText.Encode(live.AfterPath));
            int runnerExit = Array.IndexOf(run.Report, "runner-exit 0");
            int tail = Array.IndexOf(run.Report, "next-after-runner normal");
            int census = Array.IndexOf(run.Report, "next-worker-census");
            int workersAt = Array.IndexOf(run.Report, "next-workers " + ChildText.Encode(live.WorkerPath));
            int final = Array.IndexOf(run.Report, "next-checkpoint after " + ChildText.Encode(live.AfterPath));
            int tailEnd = Array.IndexOf(run.Report, "next-after-runner completed");
            int drain = Array.IndexOf(run.Report, "drained true 1");
            int[] cRows = run.Report.Select((line, index) => new { line, index })
                .Where(item => item.line == "next-call " + ChildText.Encode("C") + " " + ChildText.Encode("ExecuteAuthoredRow"))
                .Select(item => item.index).ToArray();
            Assert.Equal(3, cRows.Length);
            Assert.True(armed >= 0 && armed < first && first < begin && begin < cRows[1] && cRows[1] < middle && middle < cRows[2] && cRows[2] < end && end < runnerExit && runnerExit < tail && tail < census && census < workersAt && workersAt < final && final < tailEnd && tailEnd < drain, run.Describe());
            Assert.All(run.Report.Select((line, index) => new { line, index }).Where(item => item.line.StartsWith("next-worker-", StringComparison.Ordinal)),
                item => Assert.True(item.index >= census && item.index < workersAt, run.Describe()));
            Assert.All(run.Report.Select((line, index) => new { line, index }).Where(item => item.line.StartsWith("next-contained-observed ", StringComparison.Ordinal)),
                item => Assert.True(item.index > census && item.index < workersAt, run.Describe()));

            int count = int.Parse(workers["worker-count"], CultureInfo.InvariantCulture);
            Assert.True(count > 0 && int.Parse(workers["stimulated-count"], CultureInfo.InvariantCulture) > 0, run.Describe());
            for (int i = 0; i < count; i++)
            {
                string key = "worker-" + i.ToString(CultureInfo.InvariantCulture) + "-";
                Assert.True(int.Parse(workers[key + "pid"], CultureInfo.InvariantCulture) > 0);
                Assert.True(long.Parse(workers[key + "birth"], CultureInfo.InvariantCulture) > 0);
                Assert.Equal("true", workers[key + "exited"]);
                if (workers[key + "stimulated"] == "true") Assert.Equal("9", workers[key + "exit"]);
            }
        }

        private static Dictionary<string, string> Checkpoint(string path, string phase)
        {
            Dictionary<string, string> fields = NextTestReleaseObservation.ReadFields(path);
            Assert.False(fields.ContainsKey("fault"), fields.ContainsKey("fault") ? fields["fault"] : path);
            Assert.Equal(phase, fields["phase"]);
            foreach (string command in new[] { "locate", "overview", "rows", "selected", "evidence" })
            {
                Assert.Equal("true", fields[command + "-normal"]);
                Assert.Equal("0", fields[command + "-exit"]);
            }
            Assert.Contains("overview: Found", fields["overview"]);
            Assert.Contains("final: false", fields["overview"]);
            Assert.Contains("readiness: TerminalPendingWork", fields["overview"]);
            Assert.Contains("pending JobsPending", fields["overview"]);
            Assert.DoesNotContain("pending HandoffNotBound", fields["overview"]);
            Assert.Contains(fields["job"], fields["selected"]);
            Assert.Contains(" BlockingFailure Pending output none", fields["job"]);
            Assert.False(string.IsNullOrEmpty(fields["pending-reason"]));
            string line = Assert.Single(fields["selected"].Split(new[] { "\r\n" }, StringSplitOptions.None)
                .Where(candidate => candidate.StartsWith("index " + fields["input-flags"] + " ", StringComparison.Ordinal)));
            Assert.Equal(line, fields["input-index-line"]);
            Assert.Matches("(^| )use VideoInput window " + Regex.Escape(fields["input-window"]) + "($| )", line);
            Assert.Contains("evidence: Bytes", fields["evidence"]);
            long length = long.Parse(fields["input-length"], CultureInfo.InvariantCulture);
            Assert.True(length > 0);
            Assert.Equal(length, new FileInfo(fields["input-path"]).Length);
            Assert.Equal(fields["input-sha"], NextTestReleaseCase.Hash(fields["input-path"]));
            return fields;
        }

        // [Constraint] Two real runs in one isolated root. The BOOTSTRAP run makes this invocation's own
        //   authority.epoch durable through an actual abandoned admission: a public 20 s duration override is the
        //   shortest the runtime accepts, and holding the evidence-settings file (the calibrated third mode, and
        //   ResolvePolicy's single production reader) past that duration makes the deadline course begin while
        //   ResolvePolicy runs, so TryHoldInputs refuses, no Activate is sent and the answer is Failed. Acquire has
        //   already committed the epoch by then, so the root is left with an execution directory and an epoch and
        //   NO published history. Nothing is fabricated: no factory, reflection, forged epoch, grant or identity,
        //   and the execution identity is discovered from the directory the product itself created.
        // [Constraint] The SUBJECT run is then a genuinely fresh S1 of that same invocation with no accepted
        //   activation anywhere: the calibrated epoch-read hold blocks S1's own ReadEpoch, the client's 10 s
        //   activation budget ends while it is blocked, and the startup-failure exit sends a DECLARED Retire frame
        //   under its own fresh release cut before closing. The server's 30 s request cut is unchanged. No process is
        //   killed. Under the early latch the continued startup answers Failed without activating, so this case
        //   claims NO durable execution, delivery or timestamp witness for S1: that limit is the honest one and the
        //   immediate-latch claim stays owned by source and the controlled Unit cases.
        // [Constraint] Healthy progress is required, not dropped. While the hold still blocks S1, the subject's host
        //   is certainly alive, so a distinct successor must be refused PredecessorUnsettled: that is
        //   ILiveHandoff.ReadSettlement reaching NeverActivated and answering Owed(OriginalHostMayStillWrite). After
        //   the subject's exact original host is established unable to write further (Exited or NotPresent) and a
        //   second definitive absence is read, NeverActivated settles, so a second distinct successor must actually
        //   activate on the SAME runner, run real rows and release. No
        //   lost-reply marker is involved: the subject's own activation began on an open gate, so HoldAfterLostActivation
        //   is never reached, and a decoded PredecessorUnsettled records nothing either.
        [global::Xunit.Fact]
        public void NextTestRelease_KeepsGateClosedUntilAbandonedActivationSettles_WhenRunnerRetiresDuringTheEpochRead()
        {
            _ = nameof(global::Mega.TestExecution.Controls_LiveExecution.IRunControl.ObserveBoundary);
            _ = nameof(global::Mega.Automation.RunnerIntegration.Mega);
            var live = new NextTestChannelLossCase();
            Dictionary<string, string> bootstrapEnvironment = live.StockBudgets();
            Assert.Equal("30000", bootstrapEnvironment["MEGA_EXCHANGE_TIMEOUT_MS"]);
            Assert.Equal("60000", bootstrapEnvironment["MEGA_FIXTURE_ACTIVATE_TIMEOUT_MS"]);
            string[] bootstrapSteps =
            {
                NextTestChannelLossCase.Make("A0"),
                NextTestChannelLossCase.BeginWithDuration("A0", NextTestChannelLossCase.ActivationBootstrapAttempt,
                    NextTestChannelLossCase.ActivationInvocation, NextTestChannelLossCase.ActivationBootstrapTest,
                    NextTestChannelLossCase.ShortestExecutionSeconds),
                NextTestChannelLossCase.Call("A0", "Dispose"),
            };

            SlimRun bootstrap = null;
            Exception primary = null;
            var cleanup = new List<Exception>();
            bool settingsReleased = false;
            bool settingsBroke = false;
            int bootPid = 0;
            long bootBirth = 0;
            string aliveWhileSettingsHeld = null;
            string bootstrapAnswer = null;
            FileOpenOplock settings = live.ArmHold(live.SettingsFile);
            Task<SlimRun> bootstrapRun = live.StartSlim(bootstrapEnvironment, bootstrapSteps);
            try
            {
                string[] started = live.AwaitReport(lines => lines.Any(line => line.StartsWith("runner ", StringComparison.Ordinal)),
                    TimeSpan.FromSeconds(90), "the bootstrap runner identity");
                Assert.True(NextTestChannelLossCase.TryRunner(started, out bootPid, out bootBirth), string.Join(" | ", started));
                settingsBroke = settings.WaitBreak(TimeSpan.FromSeconds(60));
                aliveWhileSettingsHeld = NextTestChannelLossCase.ObserveExact(bootPid, bootBirth);
                // [Constraint] Held strictly longer than the 20 s execution duration the override requested, so the
                //   deadline course certainly begins while ResolvePolicy is still blocked. This is a bounded hold,
                //   never a claim by itself: the proof is the actual break and the runtime's own Failed answer.
                Assert.True(settingsBroke, "the evidence-settings read never broke the hold, so no admission was held at ResolvePolicy");
                NextTestChannelLossCase.WaitPastExecutionDuration();
                settings.Close();
                settingsReleased = true;
                bootstrapAnswer = Answer(live.AwaitReport(lines => NextTestChannelLossCase.Answered(lines, "A0", BeginWithDurationMember),
                    TimeSpan.FromSeconds(120), "the bootstrap's own answer"), "A0", BeginWithDurationMember);
            }
            catch (Exception failure) { primary = failure; }

            if (!settingsReleased) { try { settings.Close(); settingsReleased = true; } catch (Exception failure) { cleanup.Add(failure); } }
            try { bootstrap = bootstrapRun.Result; } catch (Exception failure) { cleanup.Add(failure); }
            Preserve(primary, cleanup, live);
            Assert.NotNull(bootstrap);

            Assert.Equal("live", aliveWhileSettingsHeld);
            Assert.StartsWith("__EXCEPTION__:", bootstrapAnswer);
            Assert.Contains("Mega activation Failed", bootstrapAnswer);
            Assert.Null(bootstrap.Transport);
            Assert.Equal(bootPid, bootstrap.RunnerPid);
            Assert.Equal(bootBirth, bootstrap.RunnerCreatedTicks);
            Assert.Equal("0", bootstrap.RunnerExit);
            Assert.True(bootstrap.Drained, bootstrap.Describe());
            Assert.True(bootstrap.Launch.NormalCompletion && bootstrap.Launch.ExitCode == FixtureEntryChild.Completed, bootstrap.Describe());

            // [Constraint] The bootstrap's actual outcome: a real epoch for a real execution directory the product
            //   created, with NO published history anywhere, and a definitive public absence for that identity.
            string executionDirectory;
            string epochFile = live.DiscoveredEpochFile(out executionDirectory);
            live.RequireNoPublishedHistory(executionDirectory);
            CommandRun absentAfterBootstrap = live.Review("--mega-review", "locate", "--execution", executionDirectory, "--max-items", "20", "--max-bytes", "1048576");
            Assert.True(absentAfterBootstrap.Launch.NormalCompletion, absentAfterBootstrap.Launch.Describe() + " " + absentAfterBootstrap.Error);
            Assert.Contains("items: 0", absentAfterBootstrap.Output);

            // ---- the subject run: a fresh S1 of that same invocation, with its epoch held ----
            Dictionary<string, string> environment = live.ClientBudgets();
            Assert.Equal("30000", environment["MEGA_EXCHANGE_TIMEOUT_MS"]);
            Assert.Equal(NextTestChannelLossCase.ClientBudgetMs, environment["MEGA_FIXTURE_ACTIVATE_TIMEOUT_MS"]);
            string[] steps =
            {
                NextTestChannelLossCase.Make("A1"),
                // [Constraint] The subject declares the shortest public execution duration the runtime accepts, so
                //   the abandoned startup it leaves behind ends by its OWN declared deadline course rather than the
                //   20-minute default. Nothing about the loss is changed: only how long the host it strands holds
                //   the gate before it abandons and exits, which is what the settlement window must cover.
                NextTestChannelLossCase.BeginWithDuration("A1", NextTestChannelLossCase.ActivationAttempt,
                    NextTestChannelLossCase.ActivationInvocation, NextTestChannelLossCase.ActivationTest,
                    NextTestChannelLossCase.ShortestExecutionSeconds),
                // [Constraint] Asked while the hold still blocks S1, so the subject's host is certainly alive and
                //   the refusal can only be Owed(OriginalHostMayStillWrite) relayed as PredecessorUnsettled.
                NextTestChannelLossCase.Make("B1"),
                NextTestChannelLossCase.Begin("B1", NextTestChannelLossCase.ActivationRefusedAttempt,
                    NextTestChannelLossCase.ActivationRefusedInvocation, NextTestChannelLossCase.ActivationRefusedTest),
                NextTestChannelLossCase.Pause(60000),
                NextTestChannelLossCase.Make("C1"),
                NextTestChannelLossCase.Begin("C1", NextTestChannelLossCase.ActivationSuccessorAttempt,
                    NextTestChannelLossCase.ActivationSuccessorInvocation, NextTestChannelLossCase.ActivationSuccessorTest),
                NextTestChannelLossCase.Call("C1", "ExecuteAuthoredRow", "U06 s1 successor", "1", "Session", "EstablishSession", live.Page),
                NextTestChannelLossCase.Call("C1", "ExecuteAuthoredRow", "U06 s1 successor", "2", "Session", "EndSession", ""),
                NextTestChannelLossCase.Call("C1", EndMember),
                NextTestChannelLossCase.Call("A1", "Dispose"),
                NextTestChannelLossCase.Call("B1", "Dispose"),
                NextTestChannelLossCase.Call("C1", "Dispose"),
            };

            SlimRun run = null;
            primary = null;
            cleanup = new List<Exception>();
            bool released = false;
            bool broke = false;
            int runnerPid = 0;
            long runnerBirth = 0;
            string aliveAtBreak = null;
            string aliveAtRefusal = null;
            string subjectAnswer = null;
            string refusedAnswer = null;
            TimeSpan throughRelease = TimeSpan.Zero;
            FileOpenOplock hold = live.ArmHold(epochFile);
            Stopwatch window = Stopwatch.StartNew();
            Task<SlimRun> slim = live.StartSlim(environment, steps);
            try
            {
                string[] started = live.AwaitReport(lines => lines.Any(line => line.StartsWith("runner ", StringComparison.Ordinal)),
                    TimeSpan.FromSeconds(90), "the subject runner identity");
                Assert.True(NextTestChannelLossCase.TryRunner(started, out runnerPid, out runnerBirth), string.Join(" | ", started));
                broke = hold.WaitBreak(TimeSpan.FromSeconds(25));
                aliveAtBreak = NextTestChannelLossCase.ObserveExact(runnerPid, runnerBirth);
                subjectAnswer = Answer(live.AwaitReport(lines => NextTestChannelLossCase.Answered(lines, "A1", BeginWithDurationMember),
                    TimeSpan.FromSeconds(25), "the subject's activation answer"), "A1", BeginWithDurationMember);
                TimeSpan leftOfWindow = TimeSpan.FromMilliseconds(NextTestChannelLossCase.ServerExchangeBoundMs) - window.Elapsed;
                Assert.True(leftOfWindow > TimeSpan.Zero,
                    "the conservative window was already spent before the refused successor answered; elapsed " + window.Elapsed);
                refusedAnswer = Answer(live.AwaitReport(lines => NextTestChannelLossCase.Answered(lines, "B1", BeginMember),
                    leftOfWindow, "the refused successor's answer while the subject's host is alive"), "B1", BeginMember);
                aliveAtRefusal = NextTestChannelLossCase.ObserveExact(runnerPid, runnerBirth);

                hold.Close();
                released = true;
                throughRelease = window.Elapsed;

                Assert.True(broke, "no real competing open broke the held epoch record, so the blocked S1 is unestablished");
                Assert.Equal("live", aliveAtBreak);
                Assert.Equal("live", aliveAtRefusal);
                Assert.True(throughRelease < TimeSpan.FromMilliseconds(NextTestChannelLossCase.ServerExchangeBoundMs),
                    "the conservative bound from before the subject's activation through the hold release is " + throughRelease
                    + ", not below the unchanged server exchange cut");
                Assert.StartsWith("__EXCEPTION__:", subjectAnswer);
                Assert.Contains("Mega activation Expired", subjectAnswer);
                Assert.StartsWith("__EXCEPTION__:", refusedAnswer);
                Assert.Contains("Mega activation PredecessorUnsettled", refusedAnswer);

                // [Constraint] Only after the subject's exact original host exits and a second definitive absence is
                //   read may a distinct successor activate on the SAME runner. A refusal here is a reported
                //   unresolved duty, never a pass.
                string successor = Answer(live.AwaitReport(lines => NextTestChannelLossCase.Answered(lines, "C1", BeginMember),
                    TimeSpan.FromSeconds(240), "the healthy successor's activation after settlement"), "C1", BeginMember);
                Assert.StartsWith("Mega ", successor);
                Assert.StartsWith("Released: ", Answer(live.AwaitReport(lines => NextTestChannelLossCase.Answered(lines, "C1", EndMember),
                    TimeSpan.FromSeconds(240), "the healthy successor's release"), "C1", EndMember));
            }
            catch (Exception failure) { primary = failure; }

            // [Constraint] The hold is released FIRST on every path, then the possibly started Slim activity and its
            //   owned processes are joined independently; the primary failure and every cleanup failure are preserved
            //   together, and a forced or unknown cleanup is never read as healthy product progress.
            if (!released)
            {
                try { hold.Close(); released = true; } catch (Exception failure) { cleanup.Add(failure); }
                throughRelease = window.Elapsed;
            }
            try { run = slim.Result; } catch (Exception failure) { cleanup.Add(failure); }
            Preserve(primary, cleanup, live);
            Assert.NotNull(run);

            Assert.True(released, "the neutral hold was not released");
            Assert.True(settingsReleased, "the bootstrap settings hold was not released");
            Assert.Null(run.Transport);
            Assert.Equal(runnerPid, run.RunnerPid);
            Assert.Equal(runnerBirth, run.RunnerCreatedTicks);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());

            // [Constraint] The subject invocation still has no accepted execution after the whole course: the early
            //   latch let no later startup stage activate it. This is the gate-closed consequence for this Fact, read
            //   publicly after the owned runners exited ordinarily; it is not a NeverActivated settlement claim of
            //   this case's own, which the product itself made when it admitted the healthy successor.
            CommandRun absentAtEnd = live.Review("--mega-review", "locate", "--execution", executionDirectory, "--max-items", "20", "--max-bytes", "1048576");
            Assert.True(absentAtEnd.Launch.NormalCompletion, absentAtEnd.Launch.Describe() + " " + absentAtEnd.Error);
            Assert.Contains("items: 0", absentAtEnd.Output);
        }

        // [Constraint] The injected fault is a real PHYSICAL channel end during an ending store commit that holds the
        //   lifecycle attempt slot. End freezes its normal-end receipt and stops sources first, then its ending
        //   attempt takes the slot and publishes; the held head temporary blocks that publication inside the slot
        //   until the release budget of End's ONE cut ends. Because the Retire frame would then use that same already
        //   ended cut, the transport refuses to submit it and only Close ends the pipe, so the host reads an actual
        //   transport loss rather than a declared Retire. No process is killed and no committed history byte is
        //   altered: the hold is on this case's own empty stale head.tmp candidate, which the store's own
        //   FileMode.Create overwrites.
        // [Constraint] The gate is proved by the runtime's own offered answers, not by a client budget ending. While
        //   the hold still blocks the subject's ending publication, so the subject is certainly unsettled, a real
        //   successor fixture asks the public BeginExecution and must be refused PredecessorUnsettled: that is
        //   ILiveHandoff.ReadSettlement answering other than Settled for the named predecessor, relayed by the
        //   runtime. Only after the hold is released and the subject settles safely may a second, distinct successor
        //   activate on the SAME runner, run real rows and reach an actual durable release. So the gate half claims
        //   exactly this: no successor was admitted while the subject was unsafe, and exactly-permitted progress
        //   followed settlement. Settlement, not OpenAfterRelease, is what admits a successor here.
        // [Constraint] Proof limits this case does NOT claim. The oplock break is generic competing-open
        //   notification: it names no pid and no product callback, so the blocked opener is attributed only by this
        //   case owning the sole other open of a candidate it created itself. The established bracket shows that the
        //   host's loss callback sampled its own clock while the hold existed; it does NOT show that ObserveBoundary
        //   returned Recorded, or finished its latch, before the release, which source and the existing controlled
        //   Unit proofs own. The subject's own End reports only a client-cut expiry, so this case does NOT establish
        //   a declared Refused or Owed release answer for the subject: no public read at this scope expresses one,
        //   and that stays a Unit-scope obligation. The first terminal's normal-end basis is established by the
        //   record's own vocabulary, a published NormalEnd fact with no Deadline fact, because the offline review
        //   text renders a terminal's identity and outcome but not its typed basis; this case claims no timestamp
        //   ordering of normal end against the loss. A lost activation reply for the refused successor is an
        //   unestablished prerequisite and never proof: the refusal must carry the runtime's relayed settlement
        //   message, and a wedged runner would fail the healthy successor's release instead. This is the End slot,
        //   not the Unit's Execute-entry browser-loss store call: that joined product course stays separately
        //   unproved here.
        [global::Xunit.Fact]
        public void NextTestRelease_LatchesChannelLossAndKeepsGateClosed_WhenRunnerChannelLostWhileStoreCallHoldsLifecycleSlot()
        {
            _ = nameof(global::Mega.TestExecution.Controls_LiveExecution.IRunControl.ObserveBoundary);
            _ = nameof(global::Mega.Automation.RunnerIntegration.Mega);
            var live = new NextTestChannelLossCase();
            Dictionary<string, string> environment = live.ClientBudgets();
            Assert.Equal("30000", environment["MEGA_EXCHANGE_TIMEOUT_MS"]);
            Assert.Equal(NextTestChannelLossCase.ClientBudgetMs, environment["MEGA_FIXTURE_RELEASE_TIMEOUT_MS"]);
            string[] steps =
            {
                NextTestChannelLossCase.Make("C"),
                NextTestChannelLossCase.Begin("C", NextTestChannelLossCase.EndAttempt, NextTestChannelLossCase.EndInvocation, NextTestChannelLossCase.EndTest),
                NextTestChannelLossCase.Call("C", "ExecuteAuthoredRow", "U06 end", "1", "Session", "EstablishSession", live.Page),
                NextTestChannelLossCase.Call("C", "ExecuteAuthoredRow", "U06 end", "2", "Session", "ActivateTarget", "#field"),
                StockRunnerCase.Step("observe"),
                NextTestChannelLossCase.Pause(6000),
                NextTestChannelLossCase.Call("C", EndMember),
                // [Constraint] D asks the public Begin while the hold still blocks the subject's ending publication,
                //   so the subject is certainly unsettled and the refusal is the runtime's own answer.
                NextTestChannelLossCase.Make("D"),
                NextTestChannelLossCase.Begin("D", NextTestChannelLossCase.EndRefusedAttempt, NextTestChannelLossCase.EndRefusedInvocation, NextTestChannelLossCase.EndRefusedTest),
                // [Constraint] The parent releases the hold once D has been refused; this bound window is the
                //   subject's own opportunity to settle, never evidence that it did.
                NextTestChannelLossCase.Pause(60000),
                NextTestChannelLossCase.Make("E"),
                NextTestChannelLossCase.Begin("E", NextTestChannelLossCase.EndSuccessorAttempt, NextTestChannelLossCase.EndSuccessorInvocation, NextTestChannelLossCase.EndSuccessorTest),
                NextTestChannelLossCase.Call("E", "ExecuteAuthoredRow", "U06 successor", "1", "Session", "EstablishSession", live.Page),
                NextTestChannelLossCase.Call("E", "ExecuteAuthoredRow", "U06 successor", "2", "Session", "EndSession", ""),
                NextTestChannelLossCase.Call("E", EndMember),
                NextTestChannelLossCase.Call("C", "Dispose"),
                NextTestChannelLossCase.Call("D", "Dispose"),
                NextTestChannelLossCase.Call("E", "Dispose"),
            };

            SlimRun run = null;
            Exception primary = null;
            var cleanup = new List<Exception>();
            bool released = false;
            bool broke = false;
            int runnerPid = 0;
            long runnerBirth = 0;
            string aliveAtBreak = null;
            string aliveAtRefusal = null;
            string aliveAtRead = null;
            string bracket = null;
            string timeline = null;
            string order = null;
            string refused = null;
            TimeSpan throughRelease = TimeSpan.Zero;
            FileOpenOplock hold = null;
            Stopwatch window = null;
            Task<SlimRun> slim = live.StartSlim(environment, steps);
            try
            {
                string[] started = live.AwaitReport(lines => lines.Any(line => line.StartsWith("runner ", StringComparison.Ordinal)),
                    TimeSpan.FromSeconds(90), "the runner identity");
                Assert.True(NextTestChannelLossCase.TryRunner(started, out runnerPid, out runnerBirth), string.Join(" | ", started));
                string activated = Answer(live.AwaitReport(lines => NextTestChannelLossCase.Answered(lines, "C", BeginMember),
                    TimeSpan.FromSeconds(150), "C's activation"), "C", BeginMember);
                Assert.StartsWith("Mega ", activated);

                // [Constraint] The child's own flushed observation marks the rendezvous; the bounded pause that
                //   follows is opportunity to arm only, never evidence that the ending store call occurred. The
                //   subject's identities come from the shipping locate view, never from a binding derived here.
                live.AwaitReport(lines => lines.Any(line => line == "observed"), TimeSpan.FromSeconds(150), "C's pre-end observation");
                LocatedExecution subject = live.Located(live.Locate(), NextTestChannelLossCase.EndTest, NextTestChannelLossCase.EndAttempt);
                Assert.Equal("Mega " + subject.ExecutionId, activated);
                string candidate = live.OwnStaleHeadCandidate(live.PublishedHistoryFolder(subject.ExecutionId));
                hold = live.ArmHold(candidate);
                window = Stopwatch.StartNew();

                broke = hold.WaitBreak(TimeSpan.FromSeconds(25));
                aliveAtBreak = NextTestChannelLossCase.ObserveExact(runnerPid, runnerBirth);
                DateTimeOffset breakAfter = DateTimeOffset.UtcNow;
                string ending = Answer(live.AwaitReport(lines => NextTestChannelLossCase.Answered(lines, "C", EndMember),
                    TimeSpan.FromSeconds(25), "C's EndExecution answer"), "C", EndMember);

                // [Constraint] Still holding, so the subject's ending publication has certainly not completed and the
                //   subject is certainly unsettled: the successor's refusal here can only be the runtime's own
                //   PredecessorUnsettled answer for the named predecessor, never a client budget ending. The wait is
                //   bounded by what is LEFT of the conservative window, so the hold can never outlive that bound to
                //   report a refusal; an exhausted window fails as an unestablished prerequisite instead.
                TimeSpan leftOfWindow = TimeSpan.FromMilliseconds(NextTestChannelLossCase.ServerExchangeBoundMs) - window.Elapsed;
                Assert.True(leftOfWindow > TimeSpan.Zero,
                    "the conservative window was already spent before the refused successor answered; elapsed " + window.Elapsed);
                refused = Answer(live.AwaitReport(lines => NextTestChannelLossCase.Answered(lines, "D", BeginMember),
                    leftOfWindow, "the refused successor's answer while the subject is unsettled"), "D", BeginMember);
                aliveAtRefusal = NextTestChannelLossCase.ObserveExact(runnerPid, runnerBirth);
                DateTimeOffset releaseBefore = DateTimeOffset.UtcNow;

                hold.Close();
                released = true;
                throughRelease = window.Elapsed;

                Assert.True(broke, "no real competing open broke the held head temporary, so the blocked ending store call is unestablished");
                Assert.Equal("live", aliveAtBreak);
                Assert.True(throughRelease < TimeSpan.FromMilliseconds(NextTestChannelLossCase.ServerExchangeBoundMs),
                    "the conservative bound from before the ending send through the hold release is " + throughRelease
                    + ", not below the unchanged server exchange cut");
                Assert.StartsWith("__EXCEPTION__:", ending);
                Assert.Contains("Mega end did not release: Expired", ending);
                Assert.StartsWith("__EXCEPTION__:", refused);
                Assert.Contains("Mega activation PredecessorUnsettled", refused);
                // [Constraint] The refusal must carry the RUNTIME's relayed settlement message, which is what
                //   ILiveHandoff.ReadSettlement answering other than Settled produces. The fixture's own local
                //   lost-reply refusal carries different text, so a lost activation reply can never satisfy this
                //   oracle: it is an unestablished prerequisite, never proof of a closed gate.
                Assert.Contains("the runner's earlier execution is not settled", refused);
                Assert.Equal("live", aliveAtRefusal);

                // [Constraint] The public read runs while the exact same runner is still alive, which excludes the
                //   delivery step's alternative observed-runner-exit producer and leaves the retained channel-loss
                //   observation as the only basis of Undeliverable.
                CommandRun rows = live.Review("--mega-review", "rows", "--execution", subject.ExecutionId, subject.ActivationId, "--max-items", "4368");
                aliveAtRead = NextTestChannelLossCase.ObserveExact(runnerPid, runnerBirth);
                Assert.True(rows.Launch.NormalCompletion && rows.Launch.ExitCode == 0, rows.Launch.Describe() + " " + rows.Error);
                timeline = NextTestChannelLossObservation.DescribeLifecycle(rows.Output);
                string normalEnd = NextTestChannelLossObservation.LifecycleLine(rows.Output, "NormalEnd");
                string delivery = NextTestChannelLossObservation.LifecycleLine(rows.Output, "TerminalDelivery");
                Assert.NotNull(normalEnd);
                Assert.NotNull(delivery);
                Assert.Null(NextTestChannelLossObservation.LifecycleLine(rows.Output, "Deadline"));
                Assert.Equal("Undeliverable", NextTestChannelLossObservation.Field(delivery, "delivery"));
                Assert.Equal("None", NextTestChannelLossObservation.Field(delivery, "boundary"));
                Assert.Equal("None", NextTestChannelLossObservation.Field(delivery, "observation"));
                ObservationTime observed = NextTestChannelLossObservation.Observation(delivery);
                bracket = NextTestChannelLossObservation.Bracket(
                    NextTestChannelLossCase.Bracket(breakAfter, breakAfter), observed,
                    NextTestChannelLossCase.Bracket(releaseBefore, releaseBefore));
                // [Constraint] This receipt-only normal-end sample is explicitly SourceKnown false with UTC
                //   Unavailable, and receipt ticks are never occurrence time, so the shipping ObservedOrder's
                //   declared answer against the loss observation is Unordered. That is asserted as the contract's
                //   own answer; no ordering is forced, no receipt tick is compared and no public UTC is invented.
                //   First-terminal election and ordering stay owned by Assertion.Unit___ExecutionLifecycleEnding.cs:441
                //   Losses_ReceivedBeforeTheReceiptPrecedeNormalEnd_AndTheEndingsOwnExitsAppendAfterIt.
                OccurrenceOrder normalEndAgainstLoss = ObservedOrder.Compare(NextTestChannelLossObservation.Observation(normalEnd), observed);
                order = "" + normalEndAgainstLoss;
                Assert.Equal(OccurrenceOrder.Unordered, normalEndAgainstLoss);
                Assert.Equal("live", aliveAtRead);
                Assert.DoesNotContain(TimelineText.Lifecycles(rows.Output), fact => fact.Kind == "BoundaryObservation" &&
                    fact.Fact["boundary"].Value == "Runner" &&
                    (fact.Fact["observation"].Value == "ProcessExitObserved" || fact.Fact["observation"].Value == "ProcessNotPresent"));
                Assert.Equal(NextTestChannelLossObservation.Established, bracket);

                CommandRun overview = live.Review("--mega-review", "overview", "--execution", subject.ExecutionId, subject.ActivationId);
                Assert.True(overview.Launch.NormalCompletion && overview.Launch.ExitCode == 0, overview.Launch.Describe() + " " + overview.Error);
                Assert.Contains("live summary (not final): execution ", overview.Output);
                Assert.DoesNotContain(", terminal none", overview.Output);

                // [Constraint] Only after the hold is released and the subject settles safely may a second, distinct
                //   successor activate on the SAME runner, run real rows and reach an actual durable release. A
                //   refusal here is a reported unresolved duty, never a pass, and it is a different invocation from
                //   the refused one, so permitted progress can never be confused with the refusal above.
                string successor = Answer(live.AwaitReport(lines => NextTestChannelLossCase.Answered(lines, "E", BeginMember),
                    TimeSpan.FromSeconds(240), "the healthy successor's activation after settlement"), "E", BeginMember);
                Assert.StartsWith("Mega ", successor);
                Assert.NotEqual(activated, successor);
                Assert.StartsWith("Released: ", Answer(live.AwaitReport(lines => NextTestChannelLossCase.Answered(lines, "E", EndMember),
                    TimeSpan.FromSeconds(240), "the healthy successor's release"), "E", EndMember));
            }
            catch (Exception failure) { primary = failure; }

            // [Constraint] The hold is released FIRST on every path, then the possibly started Slim activity and its
            //   owned processes are joined independently; the primary failure and every cleanup failure are preserved
            //   together, and a forced or unknown cleanup is never read as healthy product progress.
            if (hold != null && !released)
            {
                try { hold.Close(); released = true; } catch (Exception failure) { cleanup.Add(failure); }
                throughRelease = window == null ? TimeSpan.Zero : window.Elapsed;
            }
            try { run = slim.Result; } catch (Exception failure) { cleanup.Add(failure); }
            Preserve(primary, cleanup, live);
            Assert.NotNull(run);

            Assert.True(released, "the neutral hold was not released");
            Assert.Null(run.Transport);
            // [Constraint] The runner's ordinary exit is established by its OWNING process, not by a later lookup.
            //   SlimSteps starts the runner as its own Process, reports pid and creation ticks through that same
            //   owned handle, and only writes runner-exit after that handle's own WaitForExit returns, with the code
            //   read from it ("none" when the wait did not establish an exit). Binding that receipt's exact pid and
            //   birth to the identity observed live throughout the fault closes the lifetime without ever reopening
            //   the pid: a fresh post-exit lookup cannot prove exit and must stay Unknown, so absence is never read
            //   as success.
            Assert.Equal(runnerPid, run.RunnerPid);
            Assert.Equal(runnerBirth, run.RunnerCreatedTicks);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.Equal(NextTestChannelLossObservation.Established, bracket);
            Assert.Equal("Unordered", order);
            Assert.False(string.IsNullOrEmpty(timeline));
            Assert.Contains("Mega activation PredecessorUnsettled", refused);
        }

        // [Constraint] Literal parser control only: no product/native principal is started. The display prefix's
        //   unquoted domain and all nine finding values are separate from the fact's quoted source time. Keeping
        //   the original line and refusing a synthetic fact-observed key preserves the real shipping grammar.
        [global::Xunit.Fact]
        public void LifecycleRowsParserControl_RetainsNinePrefixFindingFields_SeparateFromFactSource()
        {
            string[] finding = { "prefix-domain", "true", "41", "43", "Observed", "2026-10-28T21:02:25.0000001+00:00",
                "2026-10-28T21:02:25.0000002+00:00", "Interval", "7" };
            string[] source = { "source-domain", "false", "0", "53", "Unavailable", "0001-01-01T00:00:00.0000000+00:00",
                "0001-01-01T00:00:00.0000000+00:00", "Point", "11" };
            string line = "timeline lifecycle literal-prefix BoundaryObservation revision 3 observed " + string.Join(" ", finding) +
                " identity \"literal-prefix\" boundary Runner observation ProcessExitObserved effect None delivery None" +
                " participant-id none participant ( pid 123 start-ticks 639288181236010679 start-offset-ticks 0 role \"Runner\" )" +
                " command none source \"source-domain\" " + string.Join(" ", source.Skip(1)) +
                " own-closure-began none closure-scope None closure-target none session none authority-end none";
            TimelineLifecycle parsed = Assert.Single(TimelineText.Lifecycles(line));
            Assert.Equal("literal-prefix", parsed.Identity);
            Assert.Equal("BoundaryObservation", parsed.Kind);
            Assert.Equal("time", parsed.Observed.Kind);
            Assert.Equal(finding, parsed.Observed.TimeFields);
            Assert.Equal(source, parsed.Fact["source"].TimeFields);
            Assert.Equal(line, parsed.Line);
            Assert.False(parsed.Fact.Pairs.ContainsKey("observed"));
            Assert.Throws<KeyNotFoundException>(() => parsed.Fact["observed"]);
        }

        // [Constraint] Managed parser control over the actual LiveAuthorityEnded producer shape. Empty domain is a
        //   canonical raw prefix field; opaque nonempty "false" must remain a domain, never a boolean-field guess.
        //   Preserve all nine finding/source values, complete line and strict fact identity; start no principal.
        [global::Xunit.Fact]
        public void LifecycleRowsParserControl_PreservesEmptyAndOpaqueDomains_InLiveAuthorityEndedPrefix()
        {
            foreach (string domain in new[] { "", "mega-clock-literal", "false" })
            {
                string[] finding = { domain, "false", "0", "0", "Observed", "2026-10-28T22:32:03.1891022+00:00",
                    "2026-10-28T22:32:03.1891022+00:00", "Interval", "1" };
                string[] source = { "", "false", "0", "0", "Unavailable", "0001-01-01T00:00:00.0000000+00:00",
                    "0001-01-01T00:00:00.0000000+00:00", "Point", "1" };
                string time = "\"\" " + string.Join(" ", source.Skip(1));
                string line = "timeline lifecycle live-authority-ended:1:2 BoundaryObservation revision 11 observed " +
                    string.Join(" ", finding) + " identity \"live-authority-ended:1:2\" boundary RuntimeHost observation LiveAuthorityEnded" +
                    " effect Unknown delivery None participant-id none participant none command none source " + time +
                    " own-closure-began " + time + " closure-scope None closure-target none session none" +
                    " authority-end ( original-epoch 1 superseding-epoch 2 )";
                TimelineLifecycle parsed = Assert.Single(TimelineText.Lifecycles(line));
                Assert.Equal("live-authority-ended:1:2", parsed.Identity);
                Assert.Equal(parsed.Identity, parsed.Fact["identity"].Value);
                Assert.Equal("LiveAuthorityEnded", parsed.Fact["observation"].Value);
                Assert.Equal(finding, parsed.Observed.TimeFields);
                Assert.Equal(source, parsed.Fact["source"].TimeFields);
                Assert.Equal(source, parsed.Fact["own-closure-began"].TimeFields);
                Assert.Equal("2", parsed.Fact["authority-end"]["superseding-epoch"].Value);
                Assert.Equal(line, parsed.Line);
                Assert.False(parsed.Fact.Pairs.ContainsKey("observed"));
                Assert.Throws<FormatException>(() => TimelineText.Lifecycles(line.Replace(" identity ", " wrong-identity ")));
            }
        }

        // [Constraint] The driver retains its existing runner Process handle at the marker, so the live private
        //   host can independently find that exact exited process. PrivateHostLaunch uses ProcessContainment.None;
        //   the surviving driver's outer Job still owns the host. No dead owner is asked to write its own finding.
        //   The existing 20-second duration elects Deadline; channel loss remains Undeliverable independently of the
        //   neutral OS finding. Releasing the marker precedes joining the script and its ordinary Job drain.
        [global::Xunit.Fact]
        public void RunnerProcessLoss_PersistsExactExit_WhileItsLiveHostEndsByTheExistingDeadline()
        {
            var live = new StockRunnerCase();
            string marker = live.NewFile("runner-pin-release.txt");
            string nonce = Guid.NewGuid().ToString("N");
            var announced = new TaskCompletionSource<string>();
            Task<SlimRun> running = Task.Run(() => live.Run(live.CompleteEnvironment(), path => announced.SetResult(path),
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", BeginWithDurationMember, "attempt-runner-exit", "", "invocation-runner-exit",
                    "runner-exit", "script-runner-exit", "", "", "", "20"),
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("kill-runner"),
                StockRunnerCase.Step("observe-clock", "runner-pin-ready"),
                StockRunnerCase.Step("await-marker", marker, nonce, "90000")));
            SlimRun run = null;
            TimelineLifecycle exited = null;
            LocatedExecution execution = null;
            StockRunnerProgress progress = null;
            Exception primary = null;
            var failures = new List<Exception>();
            try
            {
                Assert.True(announced.Task.Wait(30000), "the owned Slim launch did not announce its report");
                var ready = Stopwatch.StartNew();
                do
                {
                    progress = StockRunnerProgress.Read(announced.Task.Result);
                    if (progress.ClockLabels.Contains("runner-pin-ready")) break;
                    if (running.IsCompleted) Assert.True(false, "the script ended before retaining its killed runner: " + running.Result.Describe());
                    Thread.Sleep(100);
                } while (ready.ElapsedMilliseconds < 90000);
                Assert.Contains("runner-pin-ready", progress.ClockLabels);
                Assert.True(progress.RunnerPid > 0 && progress.RunnerCreatedTicks > 0);
                Assert.Single(progress.Observations.Single().Members.Where(member =>
                    string.Equals(member.Image, ShippingRuntimeCommand.ExecutablePath, StringComparison.OrdinalIgnoreCase)));
                execution = live.Locate().ByReferences("run runner-exit, test script-runner-exit, attempt attempt-runner-exit");
                Assert.NotNull(execution);
                ShippingRuntimeCommand.WithRoots("runner-reads", reads =>
                {
                    var finding = Stopwatch.StartNew();
                    string last = "";
                    do
                    {
                        int remaining = 90000 - (int)finding.ElapsedMilliseconds;
                        if (remaining <= 0) break;
                        CommandRun rows = reads.Run(live.CompleteEnvironment(), Math.Min(30000, remaining), "--mega-review", "rows",
                            "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                        Assert.True(rows.Launch.NormalCompletion && rows.Launch.ExitCode == 0, rows.Describe());
                        last = rows.Output;
                        TimelineLifecycle[] facts = TimelineText.Lifecycles(last).ToArray();
                        exited = facts.SingleOrDefault(fact => fact.Kind == "BoundaryObservation" &&
                            fact.Fact["boundary"].Value == "Runner" && fact.Fact["observation"].Value == "ProcessExitObserved");
                        if (exited != null && facts.Any(fact => fact.Kind == "Deadline") && facts.Any(fact =>
                            fact.Kind == "TerminalDelivery" && fact.Fact["delivery"].Value == "Undeliverable")) break;
                        Thread.Sleep(100);
                    } while (finding.ElapsedMilliseconds < 90000);
                    Assert.NotNull(exited);
                    TimelineLifecycle[] found = TimelineText.Lifecycles(last).ToArray();
                    TimelineLifecycle deadline = Assert.Single(found.Where(fact => fact.Kind == "Deadline"));
                    Assert.Contains(found, fact => fact.Kind == "TerminalDelivery" && fact.Fact["delivery"].Value == "Undeliverable");
                    Assert.DoesNotContain(found, fact => fact.Kind == "Participant" && !fact.Fact["participant"].IsNone &&
                        fact.Fact["participant"]["pid"].Value == progress.RunnerPid.ToString(CultureInfo.InvariantCulture) &&
                        long.Parse(fact.Fact["participant"]["start-ticks"].Value, CultureInfo.InvariantCulture) -
                        long.Parse(fact.Fact["participant"]["start-offset-ticks"].Value, CultureInfo.InvariantCulture) == progress.RunnerCreatedTicks);
                    TimelineNode process = exited.Fact["participant"];
                    Assert.Equal(progress.RunnerPid.ToString(CultureInfo.InvariantCulture), process["pid"].Value);
                    Assert.Equal(progress.RunnerCreatedTicks, long.Parse(process["start-ticks"].Value, CultureInfo.InvariantCulture) -
                        long.Parse(process["start-offset-ticks"].Value, CultureInfo.InvariantCulture));
                    Assert.Equal("Runner", process["role"].Value);
                    Assert.Equal("None", exited.Fact["effect"].Value);
                    Assert.Equal("None", exited.Fact["delivery"].Value);
                    Assert.Equal("None", exited.Fact["closure-scope"].Value);
                    Assert.True(exited.Fact["participant-id"].IsNone && exited.Fact["command"].IsNone && exited.Fact["authority-end"].IsNone);
                    Assert.Equal(ValueDigest.Of(ImmutableArray.Create(execution.ExecutionId.ToLowerInvariant(), "process-observation", "Runner",
                        process["pid"].Value, progress.RunnerCreatedTicks.ToString(CultureInfo.InvariantCulture), "ProcessExitObserved")), exited.Identity);
                    Assert.Equal(9, exited.Fact["source"].TimeFields.Length);
                    Assert.Equal(9, exited.Observed.TimeFields.Length);
                    Assert.Equal("Observed", exited.Fact["source"].TimeFields[4]);
                    Assert.Equal("false", exited.Fact["source"].TimeFields[1]);
                    Assert.Equal("Interval", exited.Fact["source"].TimeFields[7]);
                    Assert.Equal(exited.Observed.TimeFields[0], exited.Fact["source"].TimeFields[0]);
                    Assert.Equal(exited.Observed.TimeFields[3], exited.Fact["source"].TimeFields[3]);
                    CommandRun overview = reads.Run(live.CompleteEnvironment(), 30000, "--mega-review", "overview", "--format", "json",
                        "--execution", execution.ExecutionId, execution.ActivationId);
                    Assert.True(overview.Launch.NormalCompletion && overview.Launch.ExitCode == 0, overview.Describe());
                    using (JsonDocument json = JsonDocument.Parse(overview.Output))
                    {
                        JsonElement terminal = json.RootElement.GetProperty("answer").GetProperty("overview").GetProperty("spine").GetProperty("terminal");
                        Assert.Equal("Failed", terminal.GetProperty("outcome").GetString());
                        Assert.Equal("Lifecycle", terminal.GetProperty("basis").GetProperty("kind").GetString());
                        Assert.Equal(deadline.Identity, terminal.GetProperty("basis").GetProperty("factId").GetString());
                        Assert.NotEqual(exited.Identity, terminal.GetProperty("basis").GetProperty("factId").GetString());
                    }
                });
            }
            catch (Exception failure) { primary = failure; }
            // [Constraint] Release first, then join even when a prerequisite failed. Neither task completion nor a
            //   forced Job cleanup substitutes for the positive artifact and native-exit checks below.
            try { File.WriteAllText(marker, nonce, new UTF8Encoding(false)); } catch (Exception failure) { failures.Add(failure); }
            try
            {
                run = running.GetAwaiter().GetResult();
                Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed && run.Drained, run.Describe());
            }
            catch (Exception failure) { failures.Add(failure); }
            if (primary != null) failures.Insert(0, primary);
            if (failures.Count != 0) throw new AggregateException("runner-exit course or owned cleanup failed", failures);
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed && run.Drained, run.Describe());
            Assert.Null(run.Transport);
            Assert.Equal("9", run.RunnerExit);
            Assert.Equal(2, run.Answers.Length);
            Assert.Equal("OK", run.Answers[0]);
            Assert.Equal("Mega " + execution.ExecutionId, run.Answers[1]);
            Assert.NotNull(run.Killed);
            Assert.Equal(progress.RunnerPid, run.Killed.Pid);
            Assert.Equal(progress.RunnerCreatedTicks, run.Killed.CreatedTicks);
            Assert.Null(run.Killed.Refusal);
            Assert.Equal(9, run.Killed.ExitCode);
            long occurrence = long.Parse(Assert.Single(run.Report.Where(line => line.StartsWith("runner-exit-occurrence ", StringComparison.Ordinal)))
                .Substring("runner-exit-occurrence ".Length), CultureInfo.InvariantCulture);
            Assert.Equal(occurrence, DateTimeOffset.ParseExact(exited.Fact["source"].TimeFields[5],
                "yyyy-MM-dd\\THH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture).UtcTicks);
            Assert.True(DateTimeOffset.ParseExact(exited.Fact["source"].TimeFields[6],
                "yyyy-MM-dd\\THH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture).UtcTicks > occurrence);
            CommandRun repeated = live.Command("--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
            Assert.True(repeated.Launch.NormalCompletion && repeated.Launch.ExitCode == 0, repeated.Describe());
            Assert.Equal(exited.Line, TimelineText.Lifecycles(repeated.Output).Single(fact => fact.Identity == exited.Identity).Line);
        }

        // [Constraint] The public fixture members these cases drive, resolved from the shipping type instead of
        //   spelled again at each reader. A reader that names a member the script never called would wait for an
        //   announcement that cannot arrive and fail as a timeout, so resolving the name here makes a renamed or
        //   swapped member a compile error at the consumer rather than a run-time wait.
        private const string BeginMember = nameof(global::Mega.Automation.RunnerIntegration.Mega.BeginExecution);
        private const string BeginWithDurationMember = nameof(global::Mega.Automation.RunnerIntegration.Mega.BeginExecutionWithDuration);
        private const string EndMember = nameof(global::Mega.Automation.RunnerIntegration.Mega.EndExecution);

        // [Constraint] The child's reported answer for a call it had already announced on that exact instance and
        //   method. The announcement must exist and must be followed by an answer, so no other instance's or
        //   method's answer is ever read in its place.
        private static string Answer(string[] lines, string instance, string method)
        {
            int call = Array.IndexOf(lines, "next-call " + ChildText.Encode(instance) + " " + ChildText.Encode(method));
            Assert.True(call >= 0, "the child never announced " + instance + "." + method + ": " + string.Join(" | ", lines));
            for (int at = call + 1; at < lines.Length; at++)
                if (lines[at].StartsWith("answer ", StringComparison.Ordinal)) return ChildText.Decode(lines[at].Substring("answer ".Length));
            throw new InvalidDataException("the child announced " + instance + "." + method + " but reported no answer: " + string.Join(" | ", lines));
        }

        // [Constraint] Preserves the primary failure together with every cleanup failure and this case's attempted
        //   ownership, so no uncertainty is dropped and no cleanup failure silently replaces the real one.
        private static void Preserve(Exception primary, List<Exception> cleanup, NextTestChannelLossCase live)
        {
            if (primary == null && cleanup.Count == 0) return;
            var all = new List<Exception>();
            if (primary != null) all.Add(primary);
            all.AddRange(cleanup);
            throw new AggregateException("the U06 channel-loss case failed; attempted ownership: "
                + string.Join(" | ", live.AttemptedOwnership), all);
        }
    }
}
