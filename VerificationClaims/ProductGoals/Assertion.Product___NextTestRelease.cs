//◆ Declares owed predecessor release and honest runner/channel-loss gate behavior.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One actual runner and native gate need no replacement-runner scheduler.
using System;
using System.Collections.Generic;
using System.Globalization;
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

        //◆ The whole first line of the ArgumentException a Slim exception answer carries (FitSharp prints
        //◆  "<type>: <message>" then the stack on the next line); null for any other answer.
        private static string Thrown(string answer)
        {
            const string Marker = "System.ArgumentException: ";
            int at = answer.StartsWith(SlimException, StringComparison.Ordinal) ? answer.IndexOf(Marker, StringComparison.Ordinal) : -1;
            if (at < 0) return null;
            string text = answer.Substring(at + Marker.Length);
            int end = text.IndexOf("\r\n", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end);
        }

        //◆ Calibrate real PredecessorUnsettled before the origin's own release, then execute a healthy successor
        //◆ on the same runner; real original-cut holds retain exact loss timing. Pending video stays independent;
        //◆ origin exclusion, not an unlocked source copy, proves release.
        [Fact]
        public void NextTestRelease_StartsNextTestOnlyAfterPredecessorReleased()
        {
            //◇ Zero authored rows: this claims the activation/predecessor/release/cleanup sequence over three
            //◇ real private hosts of one real stock runner, never a command or provider outcome.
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

            //◆ The origin's own real activation names a durable execution before anything else is asked.
            string originExecutionId = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(originExecutionId) || originExecutionId.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());

            //◆ The second real private host's own activation, over the same runner while the origin's own
            //◆  execution/Commands boundary is still open, is positively refused: never a seeded or invented
            //◆  settlement, and never a silent success.
            string blocked = run.Answers[4];
            Assert.StartsWith(SlimException, blocked);
            Assert.Equal("Mega activation PredecessorUnsettled: the runner's earlier execution is not settled", Thrown(blocked));

            //◆ The rejected host's own channel and process are bounded by this Fact's own cleanup, through the
            //◆  fixture's documented idempotent-retire contract (Retired answers void; a later Dispose is a new
            //◆  Retire), not only by the case's owning Job at teardown.
            Assert.Equal(Void, run.Answers[5]);

            //◆ Only the origin's own real End/AwaitRelease course, over its own exact binding, opens the gate.
            Assert.StartsWith("Released:", run.Answers[6]);
            Assert.Equal(Void, run.Answers[7]);

            //◆ The healthy successor's own real activation, after that release, names a fresh durable execution
            //◆  distinct from the origin's: the next test, never an adopted one.
            string successorExecutionId = run.Answers[10];
            Assert.False(string.IsNullOrEmpty(successorExecutionId) || successorExecutionId.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());
            Assert.NotEqual(originExecutionId, successorExecutionId);
            Assert.StartsWith("Released:", run.Answers[11]);
            Assert.Equal(Void, run.Answers[12]);
        }

        //◆ One real retirement of an acknowledged activation: its own channel loss is latched against the exact
        //◆ runner, its own course then ends by its own deadline and its host actually exits, and the same runner
        //◆ still refuses a later invocation because the gate holds no End-reported terminal identity. A fresh
        //◆ runner on the same root proceeds, so the refusal is the predecessor gate and not a spoiled root.
        //◇ Retirement is not settlement, and this case exists to keep those apart: Dispose maps to the
        //◇ abandonment exit (IScriptExecution.Retire), which closes the channel and retires the launch but
        //◇ records no terminal with the gate, because only EndExecution's own End answer does that. So nothing
        //◇ here seeds history or invents an activation terminal to close that gap, and nothing weakens the
        //◇ identity comparison that refuses two absent identities.
        //◇ The opening arm lives in StartsNextTestOnlyAfterPredecessorReleased above, where a real release does
        //◇ admit a same-runner successor; the two together are what discriminate, so this one is not a gate that
        //◇ could never open.
        //◆ Claimed here: the latched loss, the elected terminal and the gate's refusal. NOT claimed: any
        //◆ readiness or publication standing, because finalization runs off the release path (REQ-017) and is
        //◆ not what this gate reads.
        [Fact]
        public void NextTestRelease_LatchesTheRunnerChannelLossAndKeepsTheSameRunnerRefused_WhenTheRetiredActivationsOwnCourseEndedWithNoReportedTerminal()
        {
            //◇ Zero authored rows and no browser: this claims the loss/terminal/gate sequence over two real
            //◇ private hosts of one real stock runner, never a command, provider or evidence outcome.
            var runnerCase = new StockRunnerCase();
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            //◆ This case's own retirement budget, the one term it changes. The abandonment exit joins the launch
            //◆  it published, and that join cannot succeed while the host it launched is still live, so a budget
            //◆  far shorter than the activation's own duration makes the owed answer below this case's own
            //◆  arranged outcome rather than a race against the host's ending.
            live["MEGA_FIXTURE_RETIRE_TIMEOUT_MS"] = RetireBudgetMs;

            SlimRun run = runnerCase.Run(live,
                StockRunnerCase.Step("make-as", "a"),
                //◆ The shortest duration the product accepts, so the deadline that ends this execution is a
                //◆  value this case chose rather than one read back, and the 20-minute default would outlive the
                //◆  whole run. It is also what separates the loss below from the ending by many seconds.
                StockRunnerCase.Step("call-as", "a", "BeginExecutionWithDuration", RetiredAttempt, "",
                    "ntl-invocation-1", Runner, RetiredTest, "", "", "", DurationSeconds),
                StockRunnerCase.Step("call-as", "a", "ExecutionIdentity"),
                //◆ The abandonment exit, and the only stimulus of the channel loss asserted below: no End and no
                //◆  AwaitRelease is ever sent on this fixture, so no terminal identity can reach the gate.
                StockRunnerCase.Step("call-as", "a", "Dispose"),
                //◆ Selected and pinned while this execution's host is the only member of this child's Job
                //◆  running the shipping image under the runner, which is true until the second fixture below
                //◆  starts its own, then waited on that one handle so a reused pid is never read as this exit.
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, HostExitBoundMs),
                StockRunnerCase.Step("make-as", "b"),
                StockRunnerCase.Step("call-as", "b", "BeginExecution", RefusedAttempt, "", "ntl-invocation-2",
                    Runner, RefusedTest, "", "", ""));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Null(run.Transport);
            //◆ Six Slim steps answer; await-host-exit is a driver observation and answers nothing.
            Assert.Equal(6, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);

            //◆ The retired host's own real activation named a durable execution before anything else was asked.
            Assert.StartsWith("Mega ", run.Answers[1]);
            string executionId = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(executionId)
                || executionId.StartsWith(SlimException, StringComparison.Ordinal), run.Describe());

            //◆ The abandonment exit answered honestly: its channel closed, but the launch it published could not
            //◆  be joined within this case's own budget, because the host serving that live execution had not
            //◆  ended. It is a refusal carrying that exact owed standing, never a claimed clean retirement.
            Assert.StartsWith(SlimException, run.Answers[3]);
            Assert.Equal("Mega fixture retirement is owed: Owed", Thrown(run.Answers[3]));

            //◆ The later invocation's own activation, over the same runner after that retirement, is positively
            //◆  refused for the one honest reason: the runner's earlier execution is not settled. Never a seeded
            //◆  or invented settlement, and never a silent success.
            Assert.StartsWith(SlimException, run.Answers[5]);
            Assert.Equal("Mega activation PredecessorUnsettled: the runner's earlier execution is not settled",
                Thrown(run.Answers[5]));

            //◆ That exact host ended by itself, signalled on the handle this case pinned: an actually observed
            //◆  exit with its own code, never an absence read as one. No kill was ever sent.
            string[] hostExit = HostExit(run);
            Assert.Equal("exited", hostExit[3]);
            Assert.NotNull(hostExit[4]);
            Assert.Null(hostExit[5]);
            //◆ Nothing of this case's own course is left running, so the host's end was complete and the worker
            //◆  its own release kicked finished and exited by itself.
            Assert.True(run.Drained, run.Describe());

            Dictionary<string, string> read = Reading(runnerCase);
            int activationHostPid;
            long activationHostCreatedTicks;
            string activation = Activation(runnerCase, read, executionId, out activationHostPid,
                out activationHostCreatedTicks);
            //◆ The process whose exit was observed IS the host this execution's own public activation names, so
            //◆  the ending below belongs to this execution and not to another process of the same image.
            Assert.Equal(activationHostPid.ToString(CultureInfo.InvariantCulture), hostExit[0]);
            Assert.Equal(activationHostCreatedTicks.ToString(CultureInfo.InvariantCulture), hostExit[1]);

            string deadlineIdentity;
            DateTimeOffset lostAfter;
            DateTimeOffset deadlineBefore;
            using (JsonDocument document = Rows(runnerCase, read, executionId, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);

                //◆ The one latched channel loss of this execution: a boundary observation at the runner
                //◆  boundary, disconnected, naming the EXACT runner this child started by pid and birth. The
                //◆  runner was alive across it and went on serving this same script, so this row is a channel
                //◆  loss and never a process death.
                //◆ Its shape is the drained-observation producer's own: no command is attributed, the effect
                //◆  stays Unknown and no delivery is claimed, so the row elects nothing by itself.
                JsonElement lost = OnlyLifecycle(answer, "BoundaryObservation", "Runner", "Disconnected");
                Assert.Equal("Unknown", lost.GetProperty("effect").GetString());
                Assert.Equal("None", lost.GetProperty("delivery").GetString());
                Assert.Equal(JsonValueKind.Null, lost.GetProperty("command").ValueKind);
                Assert.Equal("runner", lost.GetProperty("participantId").GetString());
                JsonElement participant = lost.GetProperty("participant");
                Assert.NotEqual(JsonValueKind.Null, participant.ValueKind);
                Assert.Equal(run.RunnerPid, participant.GetProperty("pid").GetInt32());
                Assert.Equal(run.RunnerCreatedTicks,
                    participant.GetProperty("startTime").GetDateTimeOffset().UtcTicks);

                //◆ And the one recorded deadline of this execution, which is the only ending cause this course
                //◆  ever had.
                Assert.DoesNotContain(answer.GetProperty("timeline").EnumerateArray(), entry =>
                {
                    JsonElement fact = entry.GetProperty("lifecycle");
                    return fact.ValueKind != JsonValueKind.Null
                        && fact.GetProperty("kind").GetString() == "Participant"
                        && fact.GetProperty("boundary").GetString() == "Runner"
                        && fact.GetProperty("observation").GetString() == "ProcessExitObserved";
                });
                JsonElement deadline = OnlyLifecycle(answer, "Deadline", null, null);
                deadlineIdentity = deadline.GetProperty("identity").GetString();
                Assert.False(string.IsNullOrEmpty(deadlineIdentity), deadline.GetRawText());

                lostAfter = ObservedUtcAfter(lost);
                deadlineBefore = ObservedUtcBefore(deadline);
            }

            //◆ The loss is recorded strictly before the ending, in the record's OWN observed UTC and in no clock
            //◆  of this case's. The two are disjoint by this case's own arrangement rather than by luck: the
            //◆  retirement that caused the loss answers within its own budget while the ending cannot arrive
            //◆  before the chosen duration, which is more than six times that budget.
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
                //◆ This execution's own course did end, and the cause it ended on is its deadline: the one
                //◆  shared outcome authority elects Failed from a recorded deadline, on a Lifecycle basis naming
                //◆  that exact deadline fact. So the latched channel loss elected nothing at all, which is the
                //◆  alternative this cross-check exists to exclude.
                Assert.Equal("Failed", terminal.GetProperty("outcome").GetString());
                JsonElement basis = terminal.GetProperty("basis");
                Assert.Equal("Lifecycle", basis.GetProperty("kind").GetString());
                Assert.Equal(deadlineIdentity, basis.GetProperty("factId").GetString());
            }

            //◆ So the predecessor's own course is over and its host is gone, and the gate still refused above.
            //◆  The one thing it never received is the predecessor's own End-reported terminal identity, which
            //◆  only an EndExecution answer supplies, and this fixture sent none.
            //◆ A fresh runner process over this SAME data root, under the same deployed profile, then runs a
            //◆  healthy execution through to its own release: the refusal above is this runner's own predecessor
            //◆  gate, not a root the retirement spoiled and not a configuration that refuses everything.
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
            //◆ A fresh durable execution, never the refused one adopted and never the retired one resumed.
            Assert.NotEqual(executionId, freshExecutionId);
            //◆ Its own real End/AwaitRelease course released, and its own retirement then answered clean.
            Assert.StartsWith("Released:", fresh.Answers[3]);
            Assert.Equal(Void, fresh.Answers[4]);
            Assert.Equal("0", fresh.RunnerExit);
            Assert.True(fresh.Drained, fresh.Describe());
        }

        //◆ Real ending I/O hold establishes loss in strict post-break/pre-release UTC brackets with exact runner alive.
        //◆ Keep Undeliverable/unknown facts honest; actual release permits a healthy same-runner successor.
        //◆ Owed, and still owed after the latch case above: that case establishes the real shipping loss, its
        //◆  exact runner, its recorded pre-ending bracket and the gate's standing, and deliberately claims
        //◆  NOTHING about the lifecycle slot. This case's own distinguishing condition is the slot: the loss must
        //◆  arrive while a store call actually holds it.
        //◆ Coverage limit, by source: the store call in the ending pass appends through a record handle opened
        //◆  once at activation and retained for the whole course, so no conflicting-open hold can block it, and
        //◆  the oplock facility grants only on a file it alone has open, which that retained writer excludes. A
        //◆  produced-frame hold and a lapsed budget are therefore not this witness. The slot-held claim needs a
        //◆  blockable record port, which belongs to a controlled unit arrangement over the lifecycle owner; the
        //◆  real-loss half must not be read as having discharged it.
        [Fact]
        public void NextTestRelease_LatchesChannelLossAndKeepsGateClosed_WhenRunnerChannelLostWhileStoreCallHoldsLifecycleSlot()
        { throw new System.NotImplementedException(); }

        //◆ Pin the exact runner before real death; preserve birth/exit and unknown tail through the original host
        //◆ deadline.
        //◆ Absence is not observed exit; no fresh deadline or fabricated NormalEnd replaces the loss.
        [Fact]
        public void RunnerProcessLoss_PersistsExactExit_WhileItsLiveHostEndsByTheExistingDeadline()
        {
            //◇ Zero authored rows and no browser: this claims the runner's own death and its live host's own
            //◇ ending, never a command, provider or evidence outcome.
            //◆ The activation carries this case's own 20-second duration, the shortest the product accepts, so
            //◆ the existing deadline is a value this case chose rather than one read back from the runtime, and
            //◆ the product's own 20-minute default would outlive this whole run.
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                //◆ These two marks bracket the whole activation, so the product's own arming instant lies
                //◆  between them and its deadline cannot fire before 20 s less that measured span.
                StockRunnerCase.Step("observe-clock", "activating"),
                StockRunnerCase.Step("call", "BeginExecutionWithDuration", "rl-attempt-1", "", "rl-invocation-1",
                    "rl-runner-1", "rl-script-1", "", "", "", "20"),
                StockRunnerCase.Step("observe-clock", "activated"),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("observe-clock", "pinned"),
                //◇ Real time between the activation and the kill, so an end at the original deadline and an end
                //◇ at a deadline re-armed on the loss fall in disjoint windows; the witness is the pinned handle's
                //◇ own observed exit below, never this wait.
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

            //◆ The exact runner was pinned by pid and birth before it died, and its death is its own observed
            //◆ exit: the same birth at the kill, this stimulus's own exit code, and a real exit occurrence after
            //◆ that birth. No fixture End, release or bye was ever sent, so nothing asked the host to stop.
            Assert.NotNull(run.Killed);
            Assert.Null(run.Killed.Refusal);
            Assert.Equal(run.RunnerPid, run.Killed.Pid);
            Assert.Equal(run.RunnerCreatedTicks, run.Killed.CreatedTicks);
            Assert.Equal(KilledExitCode, run.Killed.ExitCode);
            Assert.Equal("9", run.RunnerExit);
            long exitOccurrence = RunnerExitOccurrence(run);
            Assert.True(exitOccurrence > run.RunnerCreatedTicks, run.Describe());

            //◆ Its live host, the one owned member running this case's own shipping image, was pinned alive while
            //◆ the execution was still live, and one whole argument of its launch is the exact pid of the runner
            //◆ it was started to serve.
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

            //◆ The host armed its own deadline inside that bracketed activation, so measured from the activated
            //◆ mark the earliest its 20 seconds can arrive is 20 s less the whole span of the call. The span is
            //◆ required small, so this floor stays at the deadline rather than short of it.
            Assert.True(activationSpan <= 2000, "the activation spanned " + activationSpan
                + " ms, too wide to bound its own deadline tightly: " + run.Describe());
            double deadlineFloor = 20000 - activationSpan;

            //◆ Both the live pin and the runner's death fall strictly before that floor, so the execution was
            //◆ still live when its runner died and the host's own deadline had not yet arrived.
            Assert.True(toPinned < deadlineFloor, "the host was pinned " + toPinned + " ms after activation: " + run.Describe());
            Assert.True(toRunnerDead >= 10000 && toRunnerDead < deadlineFloor,
                "the runner died " + toRunnerDead + " ms after activation: " + run.Describe());

            //◆ That exact host then ended by itself, signalled on the handle this case pinned, with no kill, no
            //◆ channel and no caller: an actually observed exit, never an absence read as one.
            string[] hostExit = HostExit(run);
            Assert.Equal("exited", hostExit[3]);
            Assert.Equal(host.Pid.ToString(CultureInfo.InvariantCulture), hostExit[0]);
            Assert.Equal(host.CreatedTicks.ToString(CultureInfo.InvariantCulture), hostExit[1]);
            Assert.NotNull(hostExit[4]);
            Assert.Null(hostExit[5]);

            //◆ The end is its original deadline's own: not before that deadline can arrive at all, and strictly
            //◆ earlier than a deadline re-armed at the loss could allow, which is the one alternative this
            //◆ bracket exists to exclude.
            Assert.True(toHostSettled >= deadlineFloor,
                "the host ended " + toHostSettled + " ms after activation, before its own deadline could arrive at "
                    + deadlineFloor + " ms, so with the loss at " + toRunnerDead
                    + " ms that end can only be loss-driven: " + run.Describe());
            Assert.True(toHostSettled < toRunnerDead + 20000,
                "the host ended " + toHostSettled + " ms after activation, no earlier than a deadline re-armed at "
                    + "the loss at " + toRunnerDead + " ms would allow: " + run.Describe());

            //◆ Nothing of this case's own course is left running: the owned Job drained to the child alone before
            //◆ it reported, so the host's end was complete and not merely begun.
            Assert.True(run.Drained, run.Describe());
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution) || execution.StartsWith(SlimException, StringComparison.Ordinal));
            Dictionary<string, string> read = Reading(runnerCase);
            string activation = Activation(runnerCase, read, execution, out int recordedPid, out long recordedBirth);
            Assert.Equal(host.Pid, recordedPid);
            Assert.Equal(host.CreatedTicks, recordedBirth);
            var exitUtc = new DateTimeOffset(exitOccurrence, TimeSpan.Zero);
            string evidencePrefix;
            using (JsonDocument document = Rows(runnerCase, read, execution, activation))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                CompletePage(answer);
                evidencePrefix = answer.GetProperty("source").GetProperty("evidence").GetRawText();
                JsonElement disconnect = OnlyLifecycle(answer, "BoundaryObservation", "Runner", "Disconnected");
                JsonElement participant = disconnect.GetProperty("participant");
                Assert.Equal(run.RunnerPid, participant.GetProperty("pid").GetInt32());
                Assert.Equal(run.RunnerCreatedTicks, participant.GetProperty("startTime").GetDateTimeOffset().UtcTicks);
                JsonElement exit = OnlyLifecycle(answer, "Participant", "Runner", "ProcessExitObserved");
                JsonElement exitedRunner = exit.GetProperty("participant");
                Assert.Equal(run.RunnerPid, exitedRunner.GetProperty("pid").GetInt32());
                Assert.Equal(run.RunnerCreatedTicks, exitedRunner.GetProperty("startTime").GetDateTimeOffset().UtcTicks);
                JsonElement deadline = OnlyLifecycle(answer, "Deadline", null, null);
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

            //◇ The host keeps sampling across its runner's death. Its own readings and the independently
            //◇ observed exit establish temporal coverage. The external runner is not an owned counter row.
            CommandRun series = runnerCase.Command(read, "--mega-review", "series", "--execution", execution,
                "--activation", activation, "--format", "json", "--max-items", "500", "--max-bytes", "1048576");
            Assert.True(series.Launch.NormalCompletion && series.Launch.SingleProcess, series.Describe());
            Assert.Equal(0, series.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(series.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                string status = answer.GetProperty("status").GetString();
                Assert.True(status == "Found" || status == "Partial", "series status: " + status);
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                Assert.Equal(evidencePrefix, answer.GetProperty("source").GetProperty("evidence").GetRawText());
                bool beforeExit = false;
                bool afterExit = false;
                foreach (JsonElement sample in answer.GetProperty("samples").EnumerateArray())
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
        }

        //◆ The exact exit code this case's own kill stimulus asks for, as the owned-runner kill reports it.
        private const int KilledExitCode = 9;

        //◆ The latch case's own authored values. The three label triples are caller labels only, distinct per
        //◆  fixture; the actual binding is the execution identity the fixture answers and the activation the
        //◆  record holds. The duration is the shortest the product accepts and the retirement budget is far
        //◆  shorter than it, which is what makes that retirement answer owed while the host is still live. The
        //◆  host-exit bound covers the remainder of that duration with headroom and never sets it.
        private const string Runner = "ntl-runner-1";
        private const string RetiredAttempt = "ntl-attempt-retired";
        private const string RetiredTest = "ntl-script-retired";
        private const string RefusedAttempt = "ntl-attempt-refused";
        private const string RefusedTest = "ntl-script-refused";
        private const string FreshAttempt = "ntl-attempt-fresh";
        private const string FreshTest = "ntl-script-fresh";
        private const string DurationSeconds = "20";
        private const string RetireBudgetMs = "3000";
        private const string HostExitBoundMs = "45000";

        //◆ The live profile plus the read-root allowances a review mode requires, which
        //◆  StockRunnerCase.CompleteEnvironment() does not carry (COMMAND-LINE.md). The page allowances are this
        //◆  case's own: one complete page must hold this whole execution, whose record carries only an
        //◆  activation, a latched loss, an ending and its sealing facts, so the cardinality claims are made on a
        //◆  page with no continuation rather than on a bounded slice.
        private static Dictionary<string, string> Reading(StockRunnerCase runnerCase)
        {
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            environment["MEGA_REVIEW_MAX_CONCURRENT_READS"] = "4";
            environment["MEGA_REVIEW_PAGE_ITEMS"] = "512";
            environment["MEGA_REVIEW_PAGE_BYTES"] = "1048576";
            environment["MEGA_REVIEW_SOURCE_PAGE_FACTS"] = "2048";
            environment["MEGA_REVIEW_SOURCE_PAGE_BYTES"] = "65536";
            environment["MEGA_REVIEW_OUTPUT_BUFFER_BYTES"] = "65536";
            environment["MEGA_REVIEW_MAX_OUTPUT_BYTES"] = "8388608";
            return environment;
        }

        //◆ The activation this execution actually recorded, located by its execution alone, together with the
        //◆  exact runtime host that activation itself names. Both come from one public read of one binding.
        //◆ A live activation always names the host process that opened it, so an absent or unestablished host
        //◆  identity here is a real failure rather than a tolerated absence.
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

        //◆ One rows read of exactly this execution's own binding, bounded by this case's own page allowance.
        private static JsonDocument Rows(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation)
        {
            CommandRun rows = runnerCase.Command(read, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--format", "json", "--max-items", "500",
                "--max-bytes", "1048576");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            return JsonDocument.Parse(rows.Output);
        }

        //◆ One whole page: Found alone does not establish completeness, so a null continuation is required
        //◆  before anything below counts rows.
        private static void CompletePage(JsonElement answer)
        {
            Assert.Equal("Found", answer.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
        }

        //◆ The ONE lifecycle row of this page of that kind and, when they are named, that boundary and
        //◆  observation. A different count is this record's own failure to hold one such row rather than a row
        //◆  this case may choose between, so a second latched loss or a second ending fails here.
        private static JsonElement OnlyLifecycle(JsonElement answer, string kind, string boundary,
            string observation)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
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

        //◆ The close of this row's own actually observed UTC interval, refusing anything the producer did not
        //◆  establish: an unavailable or inferred disposition is no occurrence to order by.
        private static DateTimeOffset ObservedUtcAfter(JsonElement lifecycle)
        {
            return Observed(lifecycle).GetProperty("utcAfter").GetDateTimeOffset();
        }

        //◆ The open of that same interval, used where this case needs the earliest instant a row can name.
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

        //◆ The one owned member whose image is this case's own shipping runtime; a different count is this
        //◆  observation's own failure rather than a host identity.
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

        //◆ The owned runner's own exit occurrence in UTC ticks, which the kill step reports unencoded beside its
        //◆  pinned identity.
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

        //◆ The six decoded fields of the one host-exit observation: pid, creation UTC ticks, waited
        //◆  milliseconds, standing, exit code and reason, each null exactly where the step reported none.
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
