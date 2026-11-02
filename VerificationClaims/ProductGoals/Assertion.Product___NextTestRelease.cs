//◆ Declares owed predecessor release and honest runner/channel-loss gate behavior.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One actual runner and native gate need no replacement-runner scheduler.
using System;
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
        { throw new System.NotImplementedException(); }

    }
}
