//◆ Declares owed predecessor release and honest runner/channel-loss gate behavior.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One actual runner and native gate need no replacement-runner scheduler.
using System;
using System.Globalization;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class NextTestReleaseProductTest
    {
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

        //◆ Hold an actual original activation/Commands boundary before positively observed channel/runner retirement.
        //◆ Gate stays closed until genuine settlement; no seeded history or invented activation terminal closes the
        //◆ gap.
        [Fact]
        public void NextTestRelease_KeepsGateClosedUntilAbandonedActivationActuallySettles()
        { throw new System.NotImplementedException(); }

        //◆ Real ending I/O hold establishes loss in strict post-break/pre-release UTC brackets with exact runner alive.
        //◆ Keep Undeliverable/unknown facts honest; actual release permits a healthy same-runner successor.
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
            Assert.Equal(2, run.Answers.Length);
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
        }

        //◆ The exact exit code this case's own kill stimulus asks for, as the owned-runner kill reports it.
        private const int KilledExitCode = 9;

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
