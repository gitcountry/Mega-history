//◆ Scope: Checks observed runner loss and release and locates the owed native ending-store intersection.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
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
        //◆   Covers:     Real acknowledged activation retirement, exact runner-channel loss, deadline terminal and
        //◆               observed host exit, then the same runner's next test admitted on that extent's own terminal
        //◆               and handoff with no reported terminal. That test's host is killed before any terminal or
        //◆               handoff of its own, and the test after it is refused.
        //◆   Excludes:   Readiness or publication (REQ-017), any recovery worker, a terminal durable without its
        //◆               handoff, and a native store hold during channel loss.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the data root's worker exclusion for the whole run.
        //◇   Because:    Both answers must come from the old hosts' own Commands extents. No worker may hold either
        //◇               origin open or bind a recovered handoff for it.
        [Fact]
        public void NextTestRelease_LatchesTheRunnerChannelLossAndReleasesTheSameRunner_WhenTheRetiredActivationsOwnCourseEndedWithNoReportedTerminal()
        {
            var runnerCase = new StockRunnerCase();
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();

            SlimRun run;
            using (WorkerExclusion(runnerCase))
                run = runnerCase.Run(live,
                    StockRunnerCase.Step("make-as", "a"),
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Use 90 authored seconds against the fixture's 60-second retire budget and pin the
                    //◇               host for a further 45-second wait.
                    //◇   Because:    The planned ordering leaves the launch still owed while the host lives and
                    //◇               separates loss from deadline. The 20-minute default would exceed this course.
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
                    //◇   Because:    The exact held handle excludes PID reuse and selection of the later same-image
                    //◇               host.
                    StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, HostExitBoundMs),
                    StockRunnerCase.Step("make-as", "b"),
                    StockRunnerCase.Step("call-as", "b", "BeginExecution", AdmittedAttempt, "", "ntl-invocation-2",
                        Runner, AdmittedTest, "", "", ""),
                    StockRunnerCase.Step("call-as", "b", "ExecutionIdentity"),
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Kill the admitted test's own host before it ends.
                    //◇   Because:    The refusal control needs an extent with neither a terminal nor a handoff.
                    StockRunnerCase.Step("kill-host", runnerCase.RuntimeImage),
                    StockRunnerCase.Step("make-as", "c"),
                    StockRunnerCase.Step("call-as", "c", "BeginExecution", RefusedAttempt, "", "ntl-invocation-3",
                        Runner, RefusedTest, "", "", ""));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Null(run.Transport);
            Assert.Equal(9, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);

            Assert.StartsWith("Mega ", run.Answers[1]);
            string executionId = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(executionId)
                || executionId.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());

            Assert.StartsWith(SlimException, run.Answers[3]);
            Assert.Equal("Mega fixture retirement is owed: Owed", Thrown(run.Answers[3]));

            //◆ BoundInference:
            //◆   From:       The same runner's next activation, answered after the retired host's observed exit.
            //◆   Warrants:   With no reported terminal and no worker, the predecessor settled on its own extent's
            //◆               accepted terminal and handoff.
            Assert.StartsWith("Mega ", run.Answers[5]);
            string admittedId = run.Answers[6];
            Assert.False(string.IsNullOrEmpty(admittedId)
                || admittedId.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
            Assert.NotEqual(executionId, admittedId);

            Assert.StartsWith(SlimException, run.Answers[8]);
            Assert.Equal("Mega activation PredecessorUnsettled: the runner's earlier execution is not settled",
                Thrown(run.Answers[8]));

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

            //◆ Scope:
            //◆   Covers:     The refused test's predecessor: the admitted test's exact host was killed, and its
            //◆               extent holds no terminal, so no handoff, which always names one.
            int admittedHostPid;
            long admittedHostCreatedTicks;
            string admittedActivation = Activation(runnerCase, read, admittedId, out admittedHostPid,
                out admittedHostCreatedTicks);
            Assert.NotNull(run.Killed);
            Assert.Null(run.Killed.Refusal);
            Assert.Equal(admittedHostPid, run.Killed.Pid);
            Assert.Equal(admittedHostCreatedTicks, run.Killed.CreatedTicks);
            Assert.Equal(KilledExitCode, run.Killed.ExitCode);
            CommandRun admitted = runnerCase.Command(read, "--mega-review", "overview", "--execution", admittedId,
                "--activation", admittedActivation, "--format", "json");
            Assert.True(admitted.Launch.NormalCompletion && admitted.Launch.SingleProcess, admitted.Describe());
            Assert.Equal(0, admitted.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(admitted.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal("Running", answer.GetProperty("readiness").GetProperty("kind").GetString());
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("overview").GetProperty("terminal").ValueKind);
            }
        }

        //◆ Scope:
        //◆   Covers:     A real old host whose End reply lapsed under the shortest release budget while its failure
        //◆               tail held the ending, and which still lives after its Record close. The same runner's next
        //◆               test waits through that held ending and then starts.
        //◆   Excludes:   Any recovery worker, the failure video and publication.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Leave the old fixture undisposed until the next test has started, and hold the data root's
        //◇               worker exclusion for the run.
        //◇   Because:    The old host then still serves a connected runner after its Record close, so it cannot
        //◇               retire. The next test settles on that host's own handoff, with no worker holding its origin.
        [Fact]
        public void NextTestRelease_StartsTheSameRunnersNextTest_WhileTheOldHostLivesAfterItsRecordClose_WhenItsEndReplyLapsed()
        {
            StockRunnerCase runnerCase = StockRunnerCase.OwnStage();
            var policy = new List<string>(StockRunnerCase.EvidenceSettings);
            policy.Insert(policy.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            policy.Insert(policy.Count - 1, "failure-tail-ms=" + HeldTailMs);
            File.WriteAllText(runnerCase.SettingsFile, string.Join("\n", policy) + "\n", new UTF8Encoding(false));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Pair the shortest release budget with the longest failure tail.
            //◇   Because:    End then reports its terminal and lapses while the tail still holds the Record open.
            File.WriteAllText(Path.GetDirectoryName(runnerCase.Deployment) + ".fixture.settings",
                "MEGA-FIXTURE-SETTINGS-V1\nrelease-timeout-ms=" + LapsedReleaseMs + "\nend\n");
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();

            SlimRun run;
            using (WorkerExclusion(runnerCase))
                run = runnerCase.Run(live,
                    StockRunnerCase.Step("make-as", "old"),
                    StockRunnerCase.Step("call-as", "old", "BeginExecution", HeldAttempt, "", "ntl-invocation-held",
                        HeldRunner, HeldTest, "", "", ""),
                    StockRunnerCase.Step("call-as", "old", "ExecutionIdentity"),
                    StockRunnerCase.Step("call-as", "old", "ExecuteAuthoredRow", HeldPage, "1", HeldGroup,
                        "EstablishSession", runnerCase.Page),
                    StockRunnerCase.Step("call-as", "old", "ExecuteAuthoredRow", HeldPage, "2", HeldGroup,
                        "SetOperationTimeout", "\t2000"),
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Author the wrong expectation for the page's known greeting.
                    //◇   Because:    A continued failure starts the failure tail that holds the ending.
                    StockRunnerCase.Step("call-as", "old", "ExecuteAuthoredRow", HeldPage, "3", HeldGroup,
                        "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                    StockRunnerCase.Step("call-as", "old", "EndExecution"),
                    StockRunnerCase.Step("make-as", "next"),
                    StockRunnerCase.Step("call-as", "next", "BeginExecution", NextAttempt, "", "ntl-invocation-next",
                        HeldRunner, NextTest, "", "", ""),
                    StockRunnerCase.Step("observe"),
                    StockRunnerCase.Step("call-as", "next", "ExecutionIdentity"),
                    StockRunnerCase.Step("call-as", "next", "EndExecution"),
                    StockRunnerCase.Step("call-as", "next", "Dispose"),
                    StockRunnerCase.Step("call-as", "old", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Null(run.Transport);
            Assert.Equal(13, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            string held = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(held) || held.StartsWith(SlimException, StringComparison.Ordinal),
                run.Describe());
            Assert.StartsWith("Passed: ", run.Answers[3]);
            Assert.StartsWith("Passed: ", run.Answers[4]);
            Assert.StartsWith(SlimException, run.Answers[5]);
            Assert.Contains("Failed", run.Answers[5]);
            //◆ BoundInference:
            //◆   From:       End's own refusal naming its reported outcome and the settings budget.
            //◆   Warrants:   The terminal reached the runner and the release reply did not.
            Assert.StartsWith(SlimException, run.Answers[6]);
            string lapsed = Thrown(run.Answers[6]);
            Assert.StartsWith("Mega end did not release: Failed; release owed (", lapsed);
            Assert.Contains("release timeout " + LapsedReleaseMs + " ms (settings)", lapsed);

            Assert.StartsWith("Mega ", run.Answers[8]);
            string next = run.Answers[9];
            Assert.False(string.IsNullOrEmpty(next) || next.StartsWith(SlimException, StringComparison.Ordinal),
                run.Describe());
            Assert.NotEqual(held, next);
            Assert.StartsWith("Released:", run.Answers[10]);
            Assert.Equal(Void, run.Answers[11]);
            Assert.Equal(Void, run.Answers[12]);

            //◆ BoundInference:
            //◆   From:       The old activation's exact host among the runner's live members after the next test
            //◆               started.
            //◆   Warrants:   That host still lived when the next test was admitted. Its Record had closed, since
            //◆               only writer exclusion at its origin admits a successor.
            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            int heldHostPid;
            long heldHostCreatedTicks;
            Activation(runnerCase, read, held, out heldHostPid, out heldHostCreatedTicks);
            SlimObservation observed = Assert.Single(run.Observations);
            Assert.Contains(observed.Members, member => member.Pid == heldHostPid
                && member.CreatedTicks == heldHostCreatedTicks);
        }

        //◆ Scope:        Keep every worker out of the case's data root while the returned handle stays open.
        private static FileStream WorkerExclusion(StockRunnerCase runnerCase)
        {
            string exclusion = Path.Combine(runnerCase.DataRoot, ".worker-exclusion");
            Directory.CreateDirectory(exclusion);
            return new FileStream(Path.Combine(exclusion, "run.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite,
                FileShare.None);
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
        //◆   Covers:     Observed death of the pinned runner, prompt host retirement and exact durable attribution.
        //◆   Excludes:   Absence as exit, a fabricated NormalEnd or waiting for the original deadline.
        [Fact]
        public void RunnerProcessLoss_PersistsExactExit_AndRetiresItsLiveHostBeforeDeadline()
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
                //◇   Because:    It leaves a separate interval before the deadline. The pinned host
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

            Assert.True(toHostSettled < deadlineFloor && toHostSettled - toRunnerDead <= 5000,
                "the host ended " + (toHostSettled - toRunnerDead) + " ms after exact runner death,"
                    + " which must retire it promptly before the original deadline: " + run.Describe());

            Assert.True(run.Drained, run.Describe());
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution) || execution.StartsWith(SlimException, StringComparison.Ordinal));
            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            string activation = Activation(runnerCase, read, execution, out int recordedPid, out long recordedBirth);
            Assert.Equal(host.Pid, recordedPid);
            Assert.Equal(host.CreatedTicks, recordedBirth);
            var exitUtc = new DateTimeOffset(exitOccurrence, TimeSpan.Zero);
            CommandRun finalWait = runnerCase.Command(read, "--mega-final-wait", "--report-file",
                runnerCase.NewFile("runner-loss-final-wait.txt"), "--execution", execution, activation,
                "--timeout-seconds", "20", "--poll-ms", "500");
            Assert.True(finalWait.Launch.NormalCompletion && finalWait.Launch.SingleProcess, finalWait.Describe());
            Assert.Equal(0, finalWait.Launch.ExitCode);
            string evidencePrefix;
            string endingIdentity;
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
                JsonElement ending = OnlyLifecycle(rows.Timeline, "RunnerLost", "Runner", null);
                endingIdentity = ending.GetProperty("identity").GetString();
                Assert.DoesNotContain(rows.Timeline, row =>
                {
                    JsonElement lifecycle = row.GetProperty("lifecycle");
                    if (lifecycle.ValueKind == JsonValueKind.Null) return false;
                    string kind = lifecycle.GetProperty("kind").GetString();
                    return kind == "Deadline" || kind == "NormalEnd";
                });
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
            //◆   Covers:     Host samples before observed runner death over one pinned Evidence prefix.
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
                    }
                }
                Assert.True(beforeExit, "expected exact host and machine readings before runner exit");
            }
            finally
            {
                foreach (JsonDocument document in pages) document.Dispose();
            }

            CommandRun overview = runnerCase.Command(read, "--mega-review", "overview", "--execution", execution,
                "--activation", activation, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Published", answer.GetProperty("readiness").GetProperty("kind").GetString());
                JsonElement terminal = answer.GetProperty("overview").GetProperty("terminal");
                Assert.Equal("Interrupted", terminal.GetProperty("outcome").GetString());
                Assert.Equal(endingIdentity, terminal.GetProperty("basis").GetProperty("factId").GetString());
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
        private const string AdmittedAttempt = "ntl-attempt-admitted";
        private const string AdmittedTest = "ntl-script-admitted";
        private const string RefusedAttempt = "ntl-attempt-refused";
        private const string RefusedTest = "ntl-script-refused";
        private const string DurationSeconds = "90";
        private const string HostExitBoundMs = "45000";

        //◇ CiteReliedOnFact:
        //◇   Source:     The fixture settings and capture policy grammars.
        //◇   Fact:       5000 ms is the shortest accepted release timeout and 10000 ms the longest failure tail.
        private const int LapsedReleaseMs = 5000;
        private const int HeldTailMs = 10000;
        private const string HeldRunner = "ntl-runner-held";
        private const string HeldAttempt = "ntl-attempt-held";
        private const string HeldTest = "ntl-script-held";
        private const string NextAttempt = "ntl-attempt-next";
        private const string NextTest = "ntl-script-next";
        private const string HeldPage = "NextTestRelease";
        private const string HeldGroup = "Held ending";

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

        private static string[] HostExit(SlimRun run)
        {
            string[] found = null;
            foreach (string line in run.Report)
            {
                if (!line.StartsWith("host-exit ", StringComparison.Ordinal)) continue;
                Assert.Null(found);
                string[] fields = line.Split(' ');
                Assert.Equal(7, fields.Length);
                found = new string[6];
                for (int at = 0; at < found.Length; at++) found[at] = ChildText.Decode(fields[at + 1]);
            }
            Assert.NotNull(found);
            return found;
        }

    }
}
