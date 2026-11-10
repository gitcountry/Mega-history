//◆ Scope: Checks observed runner loss and release and locates the owed native ending-store intersection.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One actual runner and native gate need no replacement-runner scheduler.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.ProductGoals
{
    public sealed class NextTestReleaseProductTest
    {
        private readonly ITestOutputHelper _output;

        public NextTestReleaseProductTest(ITestOutputHelper output)
        {
            _output = output;
        }

        private const string SlimException = "__EXCEPTION__:";
        private const string Void = "/__VOID__/";

        //◇ CiteReliedOnFact:
        //◇   Source:     Pinned FitSharp exception rendering.
        //◇   Fact:       An ArgumentException's first line carries type and message. The next line begins the stack.
        private static string Thrown(string answer)
        {
            const string Marker = "System.ArgumentException: ";
            int at = answer.StartsWith(SlimException, StringComparison.Ordinal) ? answer.IndexOf(Marker, StringComparison.Ordinal) : -1;
            if (at < 0) return null;
            string text = answer.Substring(at + Marker.Length);
            int end = text.IndexOf("\r\n", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end);
        }

        //◆ Scope:        Real same-runner predecessor refusal before origin release, then a healthy successor. Observe
        //◆               exclusion at the origin.
        [Fact]
        public void NextTestRelease_StartsNextTestOnlyAfterPredecessorReleased()
        {
            //◆ Scope:
            //◆   Covers:     Activation, predecessor, release and cleanup over three private hosts in one stock runner.
            //◆   Excludes:   Any authored command or browser outcome.
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make-as", "a"),
                StockRunnerCase.Step("call-as", "a", "BeginExecution", "ntr-attempt-1", "", "ntr-invocation-1",
                    "ntr-runner-1", "ntr-script-1", "", "", ""),
                StockRunnerCase.Step("call-as", "a", "ExecutionIdentity"),
                StockRunnerCase.Step("make-as", "b"),
                StockRunnerCase.Step("call-as", "b", "BeginExecution", "ntr-attempt-2", "", "ntr-invocation-2",
                    "ntr-runner-2", "ntr-script-2", "", "", ""),
                StockRunnerCase.Step("call-as", "b", "Dispose"),
                StockRunnerCase.Step("call-as", "a", "EndExecution"),
                StockRunnerCase.Step("call-as", "a", "Dispose"),
                StockRunnerCase.Step("make-as", "c"),
                StockRunnerCase.Step("call-as", "c", "BeginExecution", "ntr-attempt-3", "", "ntr-invocation-3",
                    "ntr-runner-3", "ntr-script-3", "", "", ""),
                StockRunnerCase.Step("call-as", "c", "ExecutionIdentity"),
                StockRunnerCase.Step("call-as", "c", "EndExecution"),
                StockRunnerCase.Step("call-as", "c", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(13, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            string originExecutionId = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(originExecutionId) || originExecutionId.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());

            string blocked = run.Answers[4];
            Assert.StartsWith(SlimException, blocked);
            Assert.Equal("Mega activation PredecessorUnsettled: the runner's earlier execution is not settled", Thrown(blocked));

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Dispose the rejected fixture through its own idempotent retirement.
            //◇   Because:    The case needs a fixture-side cleanup observation in addition to teardown Job containment.
            Assert.Equal(Void, run.Answers[5]);

            Assert.StartsWith("Released:", run.Answers[6]);
            Assert.Equal(Void, run.Answers[7]);

            string successorExecutionId = run.Answers[10];
            Assert.False(string.IsNullOrEmpty(successorExecutionId) || successorExecutionId.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
            Assert.NotEqual(originExecutionId, successorExecutionId);
            Assert.StartsWith("Released:", run.Answers[11]);
            Assert.Equal(Void, run.Answers[12]);
        }

        //◆ Scope:
        //◆   Covers:     Release expiry during real profile removal, same-runner predecessor refusal while held,
        //◆               and a fresh fixture's progress after the original host exits and its handoff settles.
        //◆   Excludes:   The reason any unforced company browser retirement ran late.
        [Fact]
        public void NextTestRelease_ExpiresDuringHeldBrowserCleanup_ThenAdmitsASameRunnerSuccessorAfterSettlement()
        {
            ReleaseWithBrowserProfile(holdRemoval: false);
            ReleaseWithBrowserProfile(holdRemoval: true);
        }

        private void ReleaseWithBrowserProfile(bool holdRemoval)
        {
            var runnerCase = new StockRunnerCase();
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            string marker = runnerCase.NewFile("profile-ready.txt");
            string endMarker = runnerCase.NewFile("profile-end-ready.txt");
            string nonce = Guid.NewGuid().ToString("N");
            Task<string> observer = null;
            SlimRun run;
            string profile = null;
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "profile-attempt", "", "profile-invocation",
                    "profile-runner", "profile-script", "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "NextTestRelease", "1", "Browser",
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("observe-clock", "profile-created"),
                StockRunnerCase.Step("await-marker", marker, nonce, "30000"),
                StockRunnerCase.Step("observe-clock", "before-end"),
                StockRunnerCase.Step("await-marker", endMarker, nonce, "30000"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("observe-clock", "after-end")
            };
            if (holdRemoval)
            {
                steps.AddRange(new[]
                {
                    StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "0"),
                    StockRunnerCase.Step("make-as", "blocked"),
                    StockRunnerCase.Step("call-as", "blocked", "BeginExecution", "blocked-attempt", "",
                        "blocked-invocation", "profile-runner", "blocked-script", "", "", ""),
                    StockRunnerCase.Step("call-as", "blocked", "Dispose"),
                    StockRunnerCase.Step("observe-clock", "predecessor-checked"),
                    StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, HostExitBoundMs),
                    StockRunnerCase.Step("make-as", "successor"),
                    StockRunnerCase.Step("call-as", "successor", "BeginExecution", "successor-attempt", "",
                        "successor-invocation", "profile-runner", "successor-script", "", "", ""),
                    StockRunnerCase.Step("call-as", "successor", "ExecutionIdentity"),
                    StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", "NextTestRelease", "1",
                        "Browser", "EstablishSession", runnerCase.Page),
                    StockRunnerCase.Step("call-as", "successor", "EndExecution"),
                    StockRunnerCase.Step("call-as", "successor", "Dispose")
                });
            }
            steps.Add(StockRunnerCase.Step("call", "Dispose"));
            try
            {
                run = runnerCase.Run(environment, report => observer = Task.Run(() => ObserveProfileRemoval(
                    report, environment["TEMP"], marker, endMarker, nonce, holdRemoval)), steps.ToArray());
            }
            finally
            {
                if (observer != null) profile = observer.GetAwaiter().GetResult();
            }

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.Equal(holdRemoval ? 15 : 6, run.Answers.Length);
            Assert.StartsWith("Passed:", run.Answers[3]);
            Assert.Equal(Void, run.Answers[run.Answers.Length - 1]);
            Assert.False(Directory.Exists(profile), "The owned browser profile remained after drain.");

            double elapsedMs = DriverClockObservation.MillisecondsBetween(
                DriverClockObservation.Read(run.Report, "before-end"),
                DriverClockObservation.Read(run.Report, "after-end"));
            if (holdRemoval)
            {
                string answer = Thrown(run.Answers[4]);
                Assert.NotNull(answer);
                Assert.StartsWith("Mega end did not release: Expired: Succeeded:", answer);
                Assert.Contains("BrowserOwed", answer);
                Assert.InRange(elapsedMs, 60000, 66000);
                Assert.Equal("Mega activation PredecessorUnsettled: the runner's earlier execution is not settled",
                    Thrown(run.Answers[6]));
                Assert.Equal(Void, run.Answers[7]);
                Assert.StartsWith("Mega ", run.Answers[9]);
                Assert.NotEqual(run.Answers[2], run.Answers[10]);
                Assert.StartsWith("Passed:", run.Answers[11]);
                Assert.Equal("Released: Succeeded", run.Answers[12]);
                Assert.Equal(Void, run.Answers[13]);
            }
            else
            {
                Assert.Equal("Released: Succeeded", run.Answers[4]);
                Assert.InRange(elapsedMs, 0, 30000);
            }
            _output.WriteLine("Held removal: " + holdRemoval + ". End call ms: " + elapsedMs);

            string execution = run.Answers[2];
            string activation = Activation(runnerCase, environment, execution, out int hostPid,
                out long hostCreatedTicks);
            if (holdRemoval)
            {
                string[] alive = HostExit(run, "running");
                string[] exited = HostExit(run, "exited");
                Assert.Equal(hostPid.ToString(CultureInfo.InvariantCulture), alive[0]);
                Assert.Equal(hostCreatedTicks.ToString(CultureInfo.InvariantCulture), alive[1]);
                Assert.Equal(alive[0], exited[0]);
                Assert.Equal(alive[1], exited[1]);
                Assert.Equal("0", exited[4]);
            }
            string finalReport = runnerCase.NewFile("profile-release-final-wait.txt");
            CommandRun wait = runnerCase.Command(environment, "--mega-final-wait", "--report-file",
                finalReport, "--execution", execution, activation, "--timeout-seconds", "45");
            Assert.True(wait.Launch.NormalCompletion, wait.Describe());
            Assert.Equal(0, wait.Launch.ExitCode);
            Assert.Equal(new[] { "exit: Ready (0)", "selected: 1", "  0: Published" },
                File.ReadAllLines(finalReport));
        }

        private static string ObserveProfileRemoval(string report, string temp, string marker, string endMarker,
            string nonce, bool holdRemoval)
        {
            Assert.True(SpinWait.SpinUntil(() => StockRunnerProgress.Read(report).ClockLabels
                .Contains("profile-created"), TimeSpan.FromSeconds(30)), "The browser setup did not reach its label.");
            string profile = Assert.Single(Directory.GetDirectories(temp, "mega-profile-*", SearchOption.TopDirectoryOnly));
            string sentinel = Path.Combine(profile, "owned-release-sentinel");
            File.WriteAllText(sentinel, "This test owns the native removal hold.");
            using (FileOpenOplock hold = holdRemoval ? FileOpenOplock.Open(sentinel) : null)
            {
                File.WriteAllText(marker, nonce);
                Assert.True(SpinWait.SpinUntil(() => StockRunnerProgress.Read(report).ClockLabels
                    .Contains("before-end"), TimeSpan.FromSeconds(30)), "The runner did not reach End.");
                Assert.False(hold != null && hold.WaitBreak(TimeSpan.Zero), "The profile hold broke before End.");
                File.WriteAllText(endMarker, nonce);
                if (hold == null) return profile;
                Assert.True(hold.WaitBreak(TimeSpan.FromSeconds(30)), "Browser retirement never reached the held file.");
                Assert.True(SpinWait.SpinUntil(() => StockRunnerProgress.Read(report).ClockLabels
                    .Contains("predecessor-checked"), TimeSpan.FromSeconds(75)),
                    "The runner did not reach the successor check while the original profile was held.");
            }
            return profile;
        }

        //◆ Scope:
        //◆   Covers:     Real acknowledged activation retirement, exact runner-channel loss, deadline terminal,
        //◆               observed host exit and continued same-runner predecessor refusal.
        //◆   Excludes:   Readiness or publication (REQ-017), and a native store hold during channel loss.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Run a fresh runner on the same data root and pair with the real same-runner release case
        //◇               above.
        //◇   Because:    The former isolates runner-gate standing from a bad root. The latter shows that actual
        //◇               End/AwaitRelease can open the gate. Dispose supplies no End-reported terminal.
        [Fact]
        public void NextTestRelease_LatchesTheRunnerChannelLossAndKeepsTheSameRunnerRefused_WhenTheRetiredActivationsOwnCourseEndedWithNoReportedTerminal()
        {
            var runnerCase = new StockRunnerCase();
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();

            SlimRun run = runnerCase.Run(live,
                StockRunnerCase.Step("make-as", "a"),
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use 90 authored seconds against the fixture's 60-second retire budget and pin the host
                //◇               for a further 45-second wait.
                //◇   Because:    The planned ordering leaves the launch still owed while the host lives and separates
                //◇               loss from deadline. The 20-minute default would exceed this course.
                StockRunnerCase.Step("call-as", "a", "BeginExecutionWithDuration", RetiredAttempt, "",
                    "ntl-invocation-1", Runner, RetiredTest, "", "", "", DurationSeconds),
                StockRunnerCase.Step("call-as", "a", "ExecutionIdentity"),
                //◇ CiteReliedOnFact:
                //◇   Source:     The case's abandonment stimulus.
                //◇   Fact:       Dispose closes the channel without End or AwaitRelease, so the gate receives no
                //◇               reported terminal identity.
                StockRunnerCase.Step("call-as", "a", "Dispose"),
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Pin the sole shipping host before the second fixture starts.
                //◇   Because:    The exact held handle excludes PID reuse and selection of the later same-image host.
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, HostExitBoundMs),
                StockRunnerCase.Step("make-as", "b"),
                StockRunnerCase.Step("call-as", "b", "BeginExecution", RefusedAttempt, "", "ntl-invocation-2",
                    Runner, RefusedTest, "", "", ""));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Null(run.Transport);
            Assert.Equal(6, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);

            Assert.StartsWith("Mega ", run.Answers[1]);
            string executionId = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(executionId)
                || executionId.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());

            Assert.StartsWith(SlimException, run.Answers[3]);
            Assert.Equal("Mega fixture retirement is owed: Owed", Thrown(run.Answers[3]));

            Assert.StartsWith(SlimException, run.Answers[5]);
            Assert.Equal("Mega activation PredecessorUnsettled: the runner's earlier execution is not settled",
                Thrown(run.Answers[5]));

            //◆ BoundInference:
            //◆   From:       A signal on the exact pinned host handle with its exit code.
            //◆   Warrants:   The exact host exited without intervention. Absence alone establishes no exit.
            string[] hostExit = HostExit(run);
            Assert.Equal("exited", hostExit[3]);
            Assert.NotNull(hostExit[4]);
            Assert.Null(hostExit[5]);
            Assert.True(run.Drained, run.Describe());

            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            int activationHostPid;
            long activationHostCreatedTicks;
            string activation = Activation(runnerCase, read, executionId, out activationHostPid,
                out activationHostCreatedTicks);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Match the observed host to the process named in public activation.
            //◇   Because:    A same-image process cannot stand in for the execution's host.
            Assert.Equal(activationHostPid.ToString(CultureInfo.InvariantCulture), hostExit[0]);
            Assert.Equal(activationHostCreatedTicks.ToString(CultureInfo.InvariantCulture), hostExit[1]);

            string deadlineIdentity;
            DateTimeOffset lostAfter;
            DateTimeOffset deadlineBefore;
            using (RowsView rows = Rows(runnerCase, read, executionId, activation))
            {
                _output.WriteLine("Rows view of {0}: {1} real page(s) [{2}], {3} established row(s).",
                    executionId, rows.Pages, rows.Course, rows.Timeline.Count);

                //◆ Scope:
                //◆   Covers:     One disconnected Runner observation attributed to the exact runner PID and birth. The
                //◆               runner continues serving. The row has no command, Unknown effect and no claimed
                //◆               delivery.
                //◆   Excludes:   Process death or terminal election from the loss alone.
                JsonElement lost = OnlyLifecycle(rows.Timeline, "BoundaryObservation", "Runner", "Disconnected");
                Assert.Equal("Unknown", lost.GetProperty("effect").GetString());
                Assert.Equal("None", lost.GetProperty("delivery").GetString());
                Assert.Equal(JsonValueKind.Null, lost.GetProperty("command").ValueKind);
                Assert.Equal("runner", lost.GetProperty("participantId").GetString());
                JsonElement participant = lost.GetProperty("participant");
                Assert.NotEqual(JsonValueKind.Null, participant.ValueKind);
                Assert.Equal(run.RunnerPid, participant.GetProperty("pid").GetInt32());
                Assert.Equal(run.RunnerCreatedTicks,
                    participant.GetProperty("startTime").GetDateTimeOffset().UtcTicks);

                Assert.DoesNotContain(rows.Timeline, entry =>
                {
                    JsonElement fact = entry.GetProperty("lifecycle");
                    return fact.ValueKind != JsonValueKind.Null
                        && fact.GetProperty("kind").GetString() == "Participant"
                        && fact.GetProperty("boundary").GetString() == "Runner"
                        && fact.GetProperty("observation").GetString() == "ProcessExitObserved";
                });
                JsonElement deadline = OnlyLifecycle(rows.Timeline, "Deadline", null, null);
                deadlineIdentity = deadline.GetProperty("identity").GetString();
                Assert.False(string.IsNullOrEmpty(deadlineIdentity), deadline.GetRawText());

                lostAfter = ObservedUtcAfter(lost);
                deadlineBefore = ObservedUtcBefore(deadline);
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Order loss and ending by the record's own observed UTC intervals.
            //◇   Because:    The arrangement spaces retirement and deadline so their positive chronology can be
            //◇               established without borrowing the case clock.
            Assert.True(lostAfter <= deadlineBefore, "the latched loss at " + lostAfter.ToString("O",
                CultureInfo.InvariantCulture) + " is not recorded before this execution's own ending at "
                + deadlineBefore.ToString("O", CultureInfo.InvariantCulture) + ": " + run.Describe());

            CommandRun overview = runnerCase.Command(read, "--mega-review", "overview", "--execution",
                executionId, "--activation", activation, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                JsonElement terminal = answer.GetProperty("overview").GetProperty("terminal");
                Assert.NotEqual(JsonValueKind.Null, terminal.ValueKind);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Bind the Failed terminal's Lifecycle basis to the exact recorded deadline.
                //◇   Because:    This distinguishes an elected deadline from a loss that only latched.
                Assert.Equal("Failed", terminal.GetProperty("outcome").GetString());
                JsonElement basis = terminal.GetProperty("basis");
                Assert.Equal("Lifecycle", basis.GetProperty("kind").GetString());
                Assert.Equal(deadlineIdentity, basis.GetProperty("factId").GetString());
            }

            SlimRun fresh = runnerCase.Run(live,
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", FreshAttempt, "", "ntl-invocation-3", Runner,
                    FreshTest, "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(fresh.Launch.NormalCompletion, fresh.Describe());
            Assert.Equal(FixtureEntryChild.Completed, fresh.Launch.ExitCode);
            Assert.Null(fresh.Transport);
            Assert.Equal(5, fresh.Answers.Length);
            string freshExecutionId = fresh.Answers[2];
            Assert.False(string.IsNullOrEmpty(freshExecutionId)
                || freshExecutionId.StartsWith(SlimException, StringComparison.Ordinal), fresh.Describe());
            Assert.NotEqual(executionId, freshExecutionId);
            Assert.StartsWith("Released:", fresh.Answers[3]);
            Assert.Equal(Void, fresh.Answers[4]);
            Assert.Equal("0", fresh.RunnerExit);
            Assert.True(fresh.Drained, fresh.Describe());
        }

        //◆ Scope:
        //◆   Covers:     Owed Product proof of channel loss while the real native ending store call holds the
        //◆               lifecycle slot and the exact runner remains alive. It requires strict post-break and
        //◆               pre-release UTC brackets, honest Undeliverable and unknown facts, then a healthy
        //◆               same-runner successor after release.
        //◆   Excludes:   The adjacent native loss tests or the controlled lifecycle-held append alone. The existing
        //◆               conflicting-open oplock cannot hold an append through the writer handle retained from
        //◆               activation.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the exact owed test identity and physical intersection explicit.
        //◇   Because:    A produced-frame hold or a lapsed budget cannot witness the actual ending append. The unit
        //◇               arrangement controls that port, while the neighboring native cases prove a different loss
        //◇               path.
        [Fact]
        public void NextTestRelease_LatchesChannelLossAndKeepsGateClosed_WhenRunnerChannelLostWhileStoreCallHoldsLifecycleSlot()
        { throw new System.NotImplementedException(); }

        //◆ Scope:
        //◆   Covers:     Observed death of the pinned runner, the original host's deadline and honest unknown tail.
        //◆   Excludes:   Absence as exit, a fabricated NormalEnd or an extension from rearming at loss.
        [Fact]
        public void RunnerProcessLoss_PersistsExactExit_WhileItsLiveHostEndsByTheExistingDeadline()
        {
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Bracket the activation between two case clock marks.
                //◇   Because:    The host armed its cut inside that interval, allowing an independent lower bound for
                //◇               deadline expiry.
                StockRunnerCase.Step("observe-clock", "activating"),
                StockRunnerCase.Step("call", "BeginExecutionWithDuration", "rl-attempt-1", "", "rl-invocation-1",
                    "rl-runner-1", "rl-script-1", "", "", "", "20"),
                StockRunnerCase.Step("observe-clock", "activated"),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("observe-clock", "pinned"),
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Allow time between activation and the exact runner kill.
                //◇   Because:    The original-deadline and loss-rearmed exit windows become disjoint. The pinned host
                //◇               exit, not the wait itself, is the witness.
                StockRunnerCase.Step("pause", "12000"),
                StockRunnerCase.Step("kill-runner"),
                StockRunnerCase.Step("observe-clock", "runner-dead"),
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "45000"),
                StockRunnerCase.Step("observe-clock", "host-settled"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Null(run.Transport);
            Assert.Equal(3, run.Answers.Length);
            string activated = run.Answers[1];
            Assert.StartsWith("Mega ", activated);
            Assert.False(activated.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());

            Assert.NotNull(run.Killed);
            Assert.Null(run.Killed.Refusal);
            Assert.Equal(run.RunnerPid, run.Killed.Pid);
            Assert.Equal(run.RunnerCreatedTicks, run.Killed.CreatedTicks);
            Assert.Equal(KilledExitCode, run.Killed.ExitCode);
            Assert.Equal("9", run.RunnerExit);
            long exitOccurrence = RunnerExitOccurrence(run);
            Assert.True(exitOccurrence > run.RunnerCreatedTicks, run.Describe());

            Assert.Single(run.Observations);
            SlimMember host = OnlyHost(run, runnerCase.RuntimeImage);
            Assert.True(host.CreatedTicks > 0, run.Describe());
            Assert.NotNull(host.CommandLine);
            Assert.Contains(run.RunnerPid.ToString(CultureInfo.InvariantCulture), host.CommandLine.Split(' '));

            DriverClockReading activatingAt = DriverClockObservation.Read(run.Report, "activating");
            DriverClockReading activatedAt = DriverClockObservation.Read(run.Report, "activated");
            DriverClockReading pinnedAt = DriverClockObservation.Read(run.Report, "pinned");
            DriverClockReading runnerDeadAt = DriverClockObservation.Read(run.Report, "runner-dead");
            DriverClockReading hostSettledAt = DriverClockObservation.Read(run.Report, "host-settled");
            double activationSpan = DriverClockObservation.MillisecondsBetween(activatingAt, activatedAt);
            double toPinned = DriverClockObservation.MillisecondsBetween(activatedAt, pinnedAt);
            double toRunnerDead = DriverClockObservation.MillisecondsBetween(activatedAt, runnerDeadAt);
            double toHostSettled = DriverClockObservation.MillisecondsBetween(activatedAt, hostSettledAt);

            Assert.True(activationSpan <= 2000, "the activation spanned " + activationSpan
                + " ms, too wide to bound its own deadline tightly: " + run.Describe());
            double deadlineFloor = 20000 - activationSpan;

            Assert.True(toPinned < deadlineFloor, "the host was pinned " + toPinned + " ms after activation: " + run.Describe());
            Assert.True(toRunnerDead >= 10000 && toRunnerDead < deadlineFloor,
                "the runner died " + toRunnerDead + " ms after activation: " + run.Describe());

            string[] hostExit = HostExit(run);
            Assert.Equal("exited", hostExit[3]);
            Assert.Equal(host.Pid.ToString(CultureInfo.InvariantCulture), hostExit[0]);
            Assert.Equal(host.CreatedTicks.ToString(CultureInfo.InvariantCulture), hostExit[1]);
            Assert.NotNull(hostExit[4]);
            Assert.Null(hostExit[5]);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Require observed host exit inside the original deadline bracket and before a loss-rearmed
            //◇               deadline could expire.
            //◇   Because:    It excludes a restart of the execution timer at runner death.
            Assert.True(toHostSettled >= deadlineFloor,
                "the host ended " + toHostSettled + " ms after activation, before its own deadline could arrive at "
                    + deadlineFloor + " ms, so with the loss at " + toRunnerDead
                    + " ms that end can only be loss-driven: " + run.Describe());
            Assert.True(toHostSettled < toRunnerDead + 20000,
                "the host ended " + toHostSettled + " ms after activation, no earlier than a deadline re-armed at "
                    + "the loss at " + toRunnerDead + " ms would allow: " + run.Describe());

            Assert.True(run.Drained, run.Describe());
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution) || execution.StartsWith(SlimException, StringComparison.Ordinal));
            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            string activation = Activation(runnerCase, read, execution, out int recordedPid, out long recordedBirth);
            Assert.Equal(host.Pid, recordedPid);
            Assert.Equal(host.CreatedTicks, recordedBirth);
            var exitUtc = new DateTimeOffset(exitOccurrence, TimeSpan.Zero);
            string evidencePrefix;
            using (RowsView rows = Rows(runnerCase, read, execution, activation))
            {
                _output.WriteLine("Rows view of {0}: {1} real page(s) [{2}], {3} established row(s).",
                    execution, rows.Pages, rows.Course, rows.Timeline.Count);
                evidencePrefix = rows.Evidence;
                JsonElement disconnect = OnlyLifecycle(rows.Timeline, "BoundaryObservation", "Runner", "Disconnected");
                JsonElement participant = disconnect.GetProperty("participant");
                Assert.Equal(run.RunnerPid, participant.GetProperty("pid").GetInt32());
                Assert.Equal(run.RunnerCreatedTicks, participant.GetProperty("startTime").GetDateTimeOffset().UtcTicks);
                JsonElement exit = OnlyLifecycle(rows.Timeline, "Participant", "Runner", "ProcessExitObserved");
                JsonElement exitedRunner = exit.GetProperty("participant");
                Assert.Equal(run.RunnerPid, exitedRunner.GetProperty("pid").GetInt32());
                Assert.Equal(run.RunnerCreatedTicks, exitedRunner.GetProperty("startTime").GetDateTimeOffset().UtcTicks);
                JsonElement deadline = OnlyLifecycle(rows.Timeline, "Deadline", null, null);
                Assert.True(ObservedUtcAfter(disconnect) < ObservedUtcBefore(deadline), disconnect.GetRawText());
                JsonElement source = exit.GetProperty("source");
                Assert.False(source.GetProperty("sourceKnown").GetBoolean());
                Assert.Equal("Observed", source.GetProperty("utcDisposition").GetString());
                Assert.Equal(exitUtc, source.GetProperty("utcBefore").GetDateTimeOffset());
                Assert.Equal("Interval", source.GetProperty("shape").GetString());
                Assert.Equal(ObservedUtcAfter(exit), source.GetProperty("utcAfter").GetDateTimeOffset());
                _output.WriteLine("Runner exit {0:O}; persisted disconnect UTC bracket {1:O} to {2:O}.",
                    exitUtc, ObservedUtcBefore(disconnect), ObservedUtcAfter(disconnect));
            }

            //◆ Scope:
            //◆   Covers:     Host samples before and after observed runner death over one pinned Evidence prefix.
            //◆               Follow Capacity with a progressing cursor until Found/None completes the series.
            //◆   Excludes:   An owned counter row for the external runner. A stalled read cannot establish a whole
            //◆               series.
            const int SeriesPageCeiling = 8;
            var samples = new List<JsonElement>();
            var pages = new List<JsonDocument>();
            try
            {
                string after = null;
                var cursors = new List<string>();
                while (true)
                {
                    var arguments = new List<string> { "--mega-review", "series", "--execution", execution,
                        "--activation", activation, "--format", "json", "--max-items", "500",
                        "--max-bytes", "1048576" };
                    if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                    CommandRun series = runnerCase.Command(read, arguments.ToArray());
                    Assert.True(series.Launch.NormalCompletion && series.Launch.SingleProcess, series.Describe());
                    Assert.Equal(0, series.Launch.ExitCode);
                    JsonDocument document = JsonDocument.Parse(series.Output);
                    pages.Add(document);
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal(evidencePrefix, answer.GetProperty("source").GetProperty("evidence").GetRawText());
                    string status = answer.GetProperty("status").GetString();
                    string fault = answer.GetProperty("fault").GetString();
                    JsonElement established = answer.GetProperty("samples");
                    Assert.Equal(JsonValueKind.Array, established.ValueKind);
                    foreach (JsonElement sample in established.EnumerateArray()) samples.Add(sample);
                    JsonElement continuation = answer.GetProperty("after");
                    if (continuation.ValueKind == JsonValueKind.Null)
                    {
                        Assert.Equal("Found", status);
                        Assert.Equal("None", fault);
                        break;
                    }
                    Assert.True(status == "Found" && fault == "None"
                        || status == "Partial" && fault == "Capacity",
                        "series page answered " + status + "/" + fault + ": "
                            + answer.GetProperty("reason").GetRawText());
                    string next = continuation.GetString();
                    Assert.False(string.IsNullOrEmpty(next), answer.GetRawText());
                    Assert.DoesNotContain(next, cursors);
                    cursors.Add(next);
                    Assert.True(cursors.Count < SeriesPageCeiling, "this series did not complete within "
                        + SeriesPageCeiling + " real pages: " + series.Describe());
                    after = next;
                }
                _output.WriteLine("Series of {0}: {1} real page(s), {2} established sample(s).", execution,
                    pages.Count, samples.Count);

                bool beforeExit = false;
                bool afterExit = false;
                foreach (JsonElement sample in samples)
                {
                    if (sample.GetProperty("cpuPercent").GetProperty("disposition").GetString() != "Observed"
                        || sample.GetProperty("memoryInUseBytes").GetProperty("disposition").GetString() != "Observed"
                        || sample.GetProperty("observed").GetProperty("utcDisposition").GetString() != "Observed") continue;
                    foreach (JsonElement own in sample.GetProperty("own").EnumerateArray())
                    {
                        JsonElement process = own.GetProperty("process");
                        if (process.GetProperty("pid").GetInt32() != host.Pid
                            || process.GetProperty("startTime").GetDateTimeOffset().UtcTicks != host.CreatedTicks) continue;
                        Assert.Equal("runtime-host", process.GetProperty("role").GetString());
                        if (own.GetProperty("processorTime").GetProperty("disposition").GetString() != "Observed"
                            || own.GetProperty("privateBytes").GetProperty("disposition").GetString() != "Observed") continue;
                        beforeExit |= ObservedUtcAfter(sample) < exitUtc;
                        afterExit |= ObservedUtcBefore(sample) > exitUtc;
                    }
                }
                Assert.True(beforeExit && afterExit, "expected exact host and machine readings on both sides of runner exit");
            }
            finally
            {
                foreach (JsonDocument document in pages) document.Dispose();
            }
        }

        private const int KilledExitCode = 9;

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the case a longer authored duration than the fixture's internal retire budget.
        //◇   Because:    The abandonment answers Owed while the exact host is live. The stock Slim watchdog only bounds
        //◇               the arrangement. Independent caller labels do not identify the execution.
        private const string Runner = "ntl-runner-1";
        private const string RetiredAttempt = "ntl-attempt-retired";
        private const string RetiredTest = "ntl-script-retired";
        private const string RefusedAttempt = "ntl-attempt-refused";
        private const string RefusedTest = "ntl-script-refused";
        private const string FreshAttempt = "ntl-attempt-fresh";
        private const string FreshTest = "ntl-script-fresh";
        private const string DurationSeconds = "90";
        private const string HostExitBoundMs = "45000";

        private static string Activation(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, out int hostPid, out long hostCreatedTicks)
        {
            CommandRun locate = runnerCase.Command(read, "--mega-review", "locate", "--execution", execution,
                "--max-items", "2", "--max-bytes", "1048576", "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
            {
                JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                Assert.Equal(1, items.GetArrayLength());
                JsonElement binding = items[0].GetProperty("binding");
                Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                string activation = binding.GetProperty("activationId").GetString();
                Assert.False(string.IsNullOrEmpty(activation), locate.Describe());
                JsonElement host = items[0].GetProperty("activation").GetProperty("host");
                Assert.NotEqual(JsonValueKind.Null, host.ValueKind);
                hostPid = host.GetProperty("pid").GetInt32();
                Assert.True(hostPid > 0, locate.Describe());
                Assert.Equal("runtime-host", host.GetProperty("role").GetString());
                hostCreatedTicks = host.GetProperty("startTime").GetDateTimeOffset().UtcTicks;
                return activation;
            }
        }

        private const string RowsMaximumItems = "500";
        private const string RowsMaximumBytes = "1048576";
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Bound page count separately from product read limits.
        //◇   Because:    A nonadvancing continuation must fail the case instead of hanging it.
        private const int RowsPageCeiling = 8;

        //◆ Scope:        Read every established row in order through real fault-free pages pinned to the same binding
        //◆               and source. Validate established arrays versus unknown null groups, and require nonrepeating
        //◆               nonempty cursors until terminal Found with no continuation.
        private static RowsView Rows(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation)
        {
            var view = new RowsView();
            try
            {
                string after = null;
                var cursors = new List<string>();
                while (true)
                {
                    var arguments = new List<string> { "--mega-review", "rows", "--execution", execution,
                        "--activation", activation, "--format", "json", "--max-items", RowsMaximumItems,
                        "--max-bytes", RowsMaximumBytes };
                    if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                    CommandRun page = runnerCase.Command(read, arguments.ToArray());
                    Assert.True(page.Launch.NormalCompletion && page.Launch.SingleProcess, page.Describe());
                    Assert.Equal(0, page.Launch.ExitCode);
                    JsonElement answer = view.Add(JsonDocument.Parse(page.Output));
                    JsonElement source = answer.GetProperty("source");
                    if (view.Source == null)
                    {
                        view.Source = source.GetRawText();
                        view.Evidence = source.GetProperty("evidence").GetRawText();
                    }
                    else Assert.Equal(view.Source, source.GetRawText());

                    Assert.Equal("None", answer.GetProperty("fault").GetString());
                    string status = answer.GetProperty("status").GetString();
                    int unestablished = Unestablished(answer);
                    if (status == "Found") Assert.Equal(0, unestablished);
                    else
                    {
                        Assert.Equal("Partial", status);
                        Assert.True(unestablished > 0, answer.GetRawText());
                    }
                    JsonElement timeline = answer.GetProperty("timeline");
                    if (timeline.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement entry in timeline.EnumerateArray()) view.Timeline.Add(entry);
                    else Assert.Equal(JsonValueKind.Null, timeline.ValueKind);
                    view.Note(status, answer);

                    JsonElement continuation = answer.GetProperty("after");
                    if (continuation.ValueKind == JsonValueKind.Null)
                    {
                        Assert.Equal("Found", status);
                        return view;
                    }
                    string next = continuation.GetString();
                    Assert.False(string.IsNullOrEmpty(next), answer.GetRawText());
                    Assert.DoesNotContain(next, cursors);
                    cursors.Add(next);
                    Assert.True(cursors.Count < RowsPageCeiling, "this rows view did not complete within "
                        + RowsPageCeiling + " real pages: " + page.Describe());
                    after = next;
                }
            }
            catch
            {
                view.Dispose();
                throw;
            }
        }

        private static readonly string[] RowGroups = { "timeline", "index", "jobs", "triggers", "gaps" };

        private static int Unestablished(JsonElement answer)
        {
            int count = 0;
            foreach (string group in RowGroups)
                if (answer.GetProperty(group).ValueKind == JsonValueKind.Null) count++;
            return count;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the page documents alive while exposing their rows.
        //◇   Because:    Each row references its owning document.
        private sealed class RowsView : IDisposable
        {
            private readonly List<JsonDocument> _pages = new List<JsonDocument>();
            private readonly List<string> _course = new List<string>();
            internal List<JsonElement> Timeline { get; } = new List<JsonElement>();
            internal string Source { get; set; }
            internal string Evidence { get; set; }
            internal int Pages { get { return _pages.Count; } }
            internal string Course { get { return string.Join(", ", _course.ToArray()); } }
            internal JsonElement Add(JsonDocument page)
            {
                _pages.Add(page);
                return page.RootElement.GetProperty("answer");
            }
            internal void Note(string status, JsonElement answer)
            {
                JsonElement timeline = answer.GetProperty("timeline");
                _course.Add(status
                    + (answer.GetProperty("after").ValueKind == JsonValueKind.Null ? " end" : " more")
                    + " " + (timeline.ValueKind == JsonValueKind.Array
                        ? timeline.GetArrayLength().ToString(CultureInfo.InvariantCulture) : "no")
                    + " rows, unknown " + answer.GetProperty("unknownExcluded").GetString());
            }
            public void Dispose()
            {
                foreach (JsonDocument page in _pages) page.Dispose();
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Require exactly one lifecycle observation for the selected kind and boundary.
        //◇   Because:    The case must fail on duplicate loss or ending facts instead of selecting a favorable row.
        private static JsonElement OnlyLifecycle(List<JsonElement> timeline, string kind, string boundary,
            string observation)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in timeline)
            {
                JsonElement lifecycle = entry.GetProperty("lifecycle");
                if (lifecycle.ValueKind == JsonValueKind.Null) continue;
                if (lifecycle.GetProperty("kind").GetString() != kind) continue;
                if (boundary != null && lifecycle.GetProperty("boundary").GetString() != boundary) continue;
                if (observation != null && lifecycle.GetProperty("observation").GetString() != observation)
                    continue;
                found.Add(lifecycle);
            }
            Assert.True(found.Count == 1, "this execution's record holds " + found.Count + " " + kind
                + " lifecycle rows matching boundary " + (boundary ?? "any") + " and observation "
                + (observation ?? "any") + ", so none of them is the one row this claim reads");
            Assert.False(string.IsNullOrEmpty(found[0].GetProperty("identity").GetString()),
                "a lifecycle row was recorded under no identity of its own: " + found[0].GetRawText());
            return found[0];
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The record's observed UTC interval.
        //◇   Fact:       Only an established observed close orders these events. An inferred or unavailable time is
        //◇               insufficient.
        private static DateTimeOffset ObservedUtcAfter(JsonElement lifecycle)
        {
            return Observed(lifecycle).GetProperty("utcAfter").GetDateTimeOffset();
        }

        private static DateTimeOffset ObservedUtcBefore(JsonElement lifecycle)
        {
            return Observed(lifecycle).GetProperty("utcBefore").GetDateTimeOffset();
        }

        private static JsonElement Observed(JsonElement lifecycle)
        {
            JsonElement observed = lifecycle.GetProperty("observed");
            Assert.NotEqual(JsonValueKind.Null, observed.ValueKind);
            Assert.Equal("Observed", observed.GetProperty("utcDisposition").GetString());
            return observed;
        }

        private static SlimMember OnlyHost(SlimRun run, string image)
        {
            SlimMember found = null;
            foreach (SlimMember member in run.Observations[0].Members)
            {
                if (!string.Equals(member.Image, image, StringComparison.OrdinalIgnoreCase)) continue;
                Assert.Null(found);
                found = member;
            }
            Assert.NotNull(found);
            return found;
        }

        private static long RunnerExitOccurrence(SlimRun run)
        {
            const string Line = "runner-exit-occurrence ";
            long found = 0;
            foreach (string line in run.Report)
            {
                if (!line.StartsWith(Line, StringComparison.Ordinal)) continue;
                Assert.Equal(0, found);
                found = long.Parse(line.Substring(Line.Length), NumberStyles.None, CultureInfo.InvariantCulture);
            }
            Assert.True(found > 0, run.Describe());
            return found;
        }

        private static string[] HostExit(SlimRun run, string standing = null)
        {
            string[] found = null;
            foreach (string line in run.Report)
            {
                if (!line.StartsWith("host-exit ", StringComparison.Ordinal)) continue;
                string[] fields = line.Split(' ');
                Assert.Equal(7, fields.Length);
                if (standing != null && ChildText.Decode(fields[4]) != standing) continue;
                Assert.Null(found);
                found = new string[6];
                for (int at = 0; at < found.Length; at++) found[at] = ChildText.Decode(fields[at + 1]);
            }
            Assert.NotNull(found);
            return found;
        }

    }
}
