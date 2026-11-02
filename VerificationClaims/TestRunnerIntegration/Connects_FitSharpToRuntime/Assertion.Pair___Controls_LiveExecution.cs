//◆ Checks the real fixture-to-lifecycle numeric refusal and predecessor preservation over the authenticated pipe.
//◆ Best-known arts: caller/provider integration testing; positive and negative probe calibration.
//◇ Minimal sufficiency: two real public principals need no grant/epoch compatibility fixture.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    public sealed class Controls_LiveExecutionPairTest
    {
        private static readonly TimeSpan Budget = ChannelPairing.Budget;
        private const string Opening = "inv-pair-live-opening";
        private const string Malformed = "inv-pair-live-malformed";
        private const string Blocked = "inv-pair-live-blocked";
        private const string Successor = "inv-pair-live-successor";

        private static ScriptActivateRequest Activation(string invocation, string durationOverride)
        {
            return new ScriptActivateRequest(invocation,
                new ExternalReferences("run-pair-live", "test-pair-live", "1"), durationOverride, null, Budget, Budget);
        }

        //◆ One launched private host per fixture, as the runner actually launches them: each owns its own real
        //◆  record course and its own real lifecycle, so a predecessor's release is read at the predecessor's
        //◆  own root and never at the successor's.
        private static LivePairHost Host(List<LivePairHost> hosts, string name)
        {
            var host = new LivePairHost(name, ChannelPairing.SelfIdentity(), TimeProvider.System);
            hosts.Add(host);
            return host;
        }

        //◆ What the witnesses hold, named in a refusal's own message.
        private static string Course(LivePairHost host)
        {
            List<RunActivationAnswer> answers = host.Served.ActivationAnswers;
            return "root=" + host.Root.Identity + " dispatches=" + host.Served.ActivateCalls
                + " first=" + (answers.Count == 0 ? "none" : answers[0].Status.ToString())
                + " last=" + (answers.Count == 0 ? "none" : answers[answers.Count - 1].Status.ToString())
                + " opens=" + host.Opens.OpenCalls + " settlementAsks=" + host.Handoff.Asked.Count
                + " captureStarts=" + host.Neighbours.CaptureStarts;
        }

        //◆ One dispatch, the runtime's own Activated answer, then the fixture's. A red names the stage reached, so
        //◆  a budget that lapsed before any dispatch, a dispatched prerequisite refusal the fixture re-asked, and a
        //◆  real activation are never read for one another.
        private static void AssertTheRuntimeActivated(ScriptActivateAnswer answer, LivePairHost host, string invocation)
        {
            Assert.True(host.Served.ActivateCalls == 1 && host.Served.ActivationAnswers.Count == 1
                && host.Served.ActivationAnswers[0].Status == RunActivationStatus.Activated
                && answer.Status == ScriptActivateStatus.Activated,
                invocation + " did not activate: fixture=" + answer.Status + " message=" + answer.Message + " "
                    + Course(host));
        }

        //◆ Real fixture/codec/gate, authenticated pipe and lifecycle; other neighbours stay local.
        //◆ A valid twin reaches Record.Open. Invalid numeric duration reaches no open/activation/capture.
        //◆ Keep the exact acknowledged predecessor until its release is established, then allow a healthy successor.
        //◆ This Pair does not claim stock-runner execution, durable storage or observed native host death.
        [Fact]
        public void Activate_RefusesInvalidDurationBeforeRecordOpenAndKeepsPredecessorUntilHealthyRelease()
        {
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            try
            {
                ChannelPairings.With(pairings =>
                {
                    RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();

                    //◆ The opening fixture activates for real, so the lifecycle derives its binding and opens the
                    //◆  record course for exactly that execution, with no predecessor to settle.
                    LivePairHost opened = Host(hosts, "opening");
                    ChannelPairing openingPairing = pairings.Create(runner, opened.Served);
                    Assert.Equal(StartRuntimeStatus.Started, openingPairing.Start().Status);
                    ExecutionBinding openingBinding = opened.Binding(Opening);
                    ScriptActivateAnswer activated =
                        openingPairing.Fixture.Activate(Activation(Opening, null), CancellationToken.None);
                    AssertTheRuntimeActivated(activated, opened, Opening);
                    Assert.Equal(openingBinding.ExecutionId, activated.ExecutionId);
                    Assert.Equal(openingBinding.ExecutionId, opened.Opens.Opened.Single().ExecutionId);
                    Assert.Equal(openingBinding.ActivationId, opened.Opens.Opened.Single().ActivationId);
                    RunActivationRequest openingRequest = opened.Served.Activations.Single();
                    Assert.Equal(Opening, openingRequest.InvocationId);
                    Assert.Equal(PredecessorStanding.None, openingRequest.Predecessor.Standing);
                    Assert.Empty(opened.Handoff.Asked);

                    //◆ The malformed numeric duration of the runner's next fixture is refused inside that fixture:
                    //◆  nothing is dispatched, so its own host opens no record course and starts no capture.
                    LivePairHost unreached = Host(hosts, "malformed");
                    ChannelPairing malformedPairing = pairings.Create(runner, unreached.Served);
                    Assert.Equal(StartRuntimeStatus.Started, malformedPairing.Start().Status);
                    ScriptActivateAnswer refused =
                        malformedPairing.Fixture.Activate(Activation(Malformed, "7.5"), CancellationToken.None);
                    Assert.Equal(ScriptActivateStatus.Failed, refused.Status);
                    Assert.Equal("malformed DurationOverride", refused.Message);
                    Assert.Null(refused.ExecutionId);
                    Assert.True(unreached.Served.ActivateCalls == 0 && unreached.Opens.OpenCalls == 0
                        && unreached.Neighbours.CaptureStarts == 0 && unreached.Handoff.Asked.Count == 0,
                        Malformed + " reached its runtime: " + Course(unreached));

                    //◆ The next valid fixture carries the exact acknowledged predecessor the malformed one could
                    //◆  not disturb, and its own lifecycle refuses it: the predecessor gate precedes acquisition,
                    //◆  so this activation opens no record course of its own.
                    LivePairHost held = Host(hosts, "blocked");
                    ChannelPairing blockedPairing = pairings.Create(runner, held.Served);
                    Assert.Equal(StartRuntimeStatus.Started, blockedPairing.Start().Status);
                    ScriptActivateAnswer unsettled =
                        blockedPairing.Fixture.Activate(Activation(Blocked, null), CancellationToken.None);
                    Assert.True(held.Served.ActivateCalls == 1 && held.Served.ActivationAnswers.Count == 1
                        && held.Served.ActivationAnswers[0].Status == RunActivationStatus.PredecessorUnsettled
                        && unsettled.Status == ScriptActivateStatus.PredecessorUnsettled,
                        Blocked + " was not refused for its predecessor: fixture=" + unsettled.Status
                            + " message=" + unsettled.Message + " " + Course(held));
                    Assert.Equal("the runner's earlier execution is not settled", unsettled.Message);
                    Assert.Null(unsettled.ExecutionId);
                    RunnerPredecessor named = held.Served.Activations.Single().Predecessor;
                    Assert.Equal(PredecessorStanding.Unreleased, named.Standing);
                    Assert.Equal(Opening, named.InvocationId);
                    Assert.Equal(openingBinding.ExecutionId, named.Execution.ExecutionId);
                    Assert.Equal(openingBinding.ActivationId, named.Execution.ActivationId);
                    Assert.True(named.ActivationAcknowledged);
                    Assert.Equal(0, held.Opens.OpenCalls);
                    Assert.Equal(0, held.Neighbours.CaptureStarts);
                    //◆ The settlement it consulted was asked about the predecessor's own execution and answered
                    //◆  Owed, because this process is that predecessor's original host and has not exited. No
                    //◆  neighbour here claims a settlement, which is why only the course below can release it.
                    SettlementRequest asked = held.Handoff.Asked.Single();
                    Assert.Equal(openingBinding.ExecutionId, asked.Execution.ExecutionId);
                    Assert.Equal(opened.Root.Identity, asked.Execution.Root.Identity);
                    Assert.True(asked.ActivationAcknowledged);

                    //◆ Only the predecessor's own end and release course settles it: the real lifecycle reports its
                    //◆  terminal, the release answers Released and the released handoff is among its accepted facts.
                    ScriptEndAnswer released =
                        openingPairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(released.Status == ScriptEndStatus.Released, Opening + " was not released: end="
                        + released.Status + " message=" + released.Message + " " + Course(opened));
                    Assert.Single(opened.Served.Ends);
                    Assert.NotEmpty(opened.Served.Releases);
                    ImmutableArray<RecordedCommand> accepted = opened.ReadCommandFacts(Opening);
                    Assert.True(accepted.Any(fact => fact.Kind == CommandFactKind.Handoff),
                        Opening + " has no durable released handoff among " + accepted.Length
                            + " accepted facts at root=" + opened.Root.Identity);

                    //◆ Then, and only then, the healthy successor proceeds: it carries no predecessor, consults no
                    //◆  settlement and opens the record course for its own derived execution.
                    LivePairHost admitted = Host(hosts, "successor");
                    ChannelPairing successorPairing = pairings.Create(runner, admitted.Served);
                    Assert.Equal(StartRuntimeStatus.Started, successorPairing.Start().Status);
                    ExecutionBinding successorBinding = admitted.Binding(Successor);
                    ScriptActivateAnswer proceeded =
                        successorPairing.Fixture.Activate(Activation(Successor, null), CancellationToken.None);
                    AssertTheRuntimeActivated(proceeded, admitted, Successor);
                    Assert.Equal(successorBinding.ExecutionId, proceeded.ExecutionId);
                    RunnerPredecessor cleared = admitted.Served.Activations.Single().Predecessor;
                    Assert.Equal(PredecessorStanding.None, cleared.Standing);
                    Assert.Null(cleared.InvocationId);
                    Assert.Empty(admitted.Handoff.Asked);
                    Assert.Equal(successorBinding.ExecutionId, admitted.Opens.Opened.Single().ExecutionId);

                    //◇ The successor ends its own course too, so every host this case launched is left releasable.
                    ScriptEndAnswer successorEnd =
                        successorPairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(successorEnd.Status == ScriptEndStatus.Released, Successor + " was not released: end="
                        + successorEnd.Status + " message=" + successorEnd.Message + " " + Course(admitted));

                    //◆ Across the whole runner exactly two of the four fixtures reached a record course, and no
                    //◆  late frame added one after its own refusal.
                    Assert.Equal(1, opened.Opens.OpenCalls);
                    Assert.Equal(0, unreached.Opens.OpenCalls);
                    Assert.Equal(0, held.Opens.OpenCalls);
                    Assert.Equal(1, admitted.Opens.OpenCalls);
                    Assert.Equal(0, unreached.Served.ActivateCalls);
                });
            }
            catch (Exception error) { primary = error; }
            var errors = new List<Exception>();
            for (int index = hosts.Count - 1; index >= 0; --index)
            {
                try { hosts[index].Dispose(); }
                catch (Exception error) { errors.Add(error); }
            }
            if (errors.Count != 0)
            {
                if (primary != null) errors.Insert(0, primary);
                throw new AggregateException("live pair host retirement did not complete", errors);
            }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }
    }
}
