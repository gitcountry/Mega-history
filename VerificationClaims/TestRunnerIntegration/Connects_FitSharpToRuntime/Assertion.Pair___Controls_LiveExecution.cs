//◆ Checks the real fixture-to-lifecycle numeric refusal and predecessor preservation over the authenticated pipe.
//◆ Best-known arts: caller/provider integration testing; positive and negative probe calibration.
//◇ Minimal sufficiency: two real public principals need no grant/epoch compatibility fixture.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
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
        private const string OverFrame = "inv-pair-live-overframe";
        private const string BadVocabulary = "inv-pair-live-authoring";
        private const string Quiet = "inv-pair-live-quiet";
        private const string ClockOutage = "inv-pair-live-clockoutage";
        private const string AfterOutage = "inv-pair-live-afteroutage";

        private static ScriptActivateRequest Activation(string invocation, string durationOverride)
        {
            return new ScriptActivateRequest(invocation,
                new ExternalReferences("run-pair-live", "test-pair-live", "1"), durationOverride, null, Budget, Budget);
        }

        //◆ One launched private host per fixture, as the runner actually launches them: each owns its own real
        //◆  record course and its own real lifecycle, so a predecessor's release is read at the predecessor's
        //◆  own root and never at the successor's.
        //◆ arrangeClock, when a case supplies one, wraps the host's own REAL observation; every other port stays
        //◆  exactly what this host builds.
        private static LivePairHost Host(List<LivePairHost> hosts, string name,
            Func<IHostObservation, IHostObservation> arrangeClock = null)
        {
            var host = new LivePairHost(name, ChannelPairing.SelfIdentity(), TimeProvider.System,
                arrangeClock: arrangeClock);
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

        [Fact]
        public void EndExecution_ReleasesSuccessorAfterDurableDisclosureOfConflictingCaptureGap()
        {
            ProveCaptureGapDisclosure(false);
        }

        [Fact]
        public void EndExecution_RefusesSuccessorWhileCaptureGapDisclosureRemainsOwed()
        {
            ProveCaptureGapDisclosure(true);
        }

        private static void ProveCaptureGapDisclosure(bool withhold)
        {
            const string gapId = "gap-frames-Provider-Ordinary";
            const string disclosureId = "capture-gap-disclosure:" + gapId;
            WithheldDisclosure disclosure = null;
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            try
            {
                ChannelPairings.With(pairings =>
                {
                    RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                    var opened = new LivePairHost("capture-gap", ChannelPairing.SelfIdentity(), TimeProvider.System,
                        new ProviderLossOnRetirement(),
                        record => disclosure = new WithheldDisclosure(record, disclosureId));
                    hosts.Add(opened);
                    if (!withhold) disclosure.Enable();
                    ChannelPairing first = pairings.Create(runner, opened.Served);
                    Assert.Equal(StartRuntimeStatus.Started, first.Start().Status);
                    AssertTheRuntimeActivated(first.Fixture.Activate(Activation(Opening, null),
                        CancellationToken.None), opened, Opening);
                    ActivationSnapshot activation = opened.ReadCommandFacts(Opening, requireComplete: true)
                        .Single(fact => fact.Kind == CommandFactKind.Activation).Activation;
                    var conflicting = new GapFact(gapId, "BrowserFrames", EvidenceSourceKind.BrowserFrames,
                        GapKind.Withdrawn, "different content", null, null, null, null, activation.Activated);
                    FactWriteAnswer seededWrite = null;
                    bool answered = SpinWait.SpinUntil(() =>
                    {
                        seededWrite = opened.CaptureFacts.RecordGap(conflicting, opened.Cut(), CancellationToken.None);
                        return seededWrite.Fault != RecordFault.Busy;
                    }, TimeSpan.FromSeconds(3));
                    Assert.True(answered && seededWrite.Status == FactWriteStatus.Committed,
                        "Could not seed the conflicting gap: " + seededWrite?.Status + "/" + seededWrite?.Fault);

                    ScriptEndAnswer end = first.Fixture.EndExecution(
                        new ScriptEndRequest(withhold ? TimeSpan.FromSeconds(3) : Budget), CancellationToken.None);
                    var commands = opened.ReadCommandFacts(Opening, requireComplete: true);
                    var evidence = opened.ReadEvidenceFacts(Opening);
                    GapFact seeded = evidence.Single(row => row.Gap?.Identity == gapId).Gap;
                    Assert.Equal(conflicting.Kind, seeded.Kind);
                    Assert.Equal(conflicting.Source, seeded.Source);
                    Assert.Equal(conflicting.Reason, seeded.Reason);
                    TerminalSnapshot terminal = commands.First(fact => fact.Terminal != null).Terminal;
                    Assert.Equal(TerminalOutcome.Succeeded, terminal.Outcome);
                    if (withhold)
                    {
                        try
                        {
                            Assert.True(disclosure.Withheld.IsSet);
                            Assert.Equal(ScriptEndStatus.Expired, end.Status);
                            Assert.Contains(nameof(ReleaseBlocker.CaptureOwed), end.Message);
                            Assert.DoesNotContain(commands, fact => fact.Kind == CommandFactKind.Handoff);
                            Assert.DoesNotContain(evidence, row => row.Gap?.Identity == disclosureId
                                || row.Kind == EvidenceFactKind.CaptureClosed);
                            LivePairHost held = Host(hosts, "capture-gap-blocked");
                            ChannelPairing blocked = pairings.Create(runner, held.Served);
                            Assert.Equal(StartRuntimeStatus.Started, blocked.Start().Status);
                            Assert.Equal(ScriptActivateStatus.PredecessorUnsettled,
                                blocked.Fixture.Activate(Activation(Blocked, null), CancellationToken.None).Status);
                            Assert.Equal(0, held.Opens.OpenCalls);
                        }
                        finally
                        {
                            disclosure.Enable();
                            var request = new AwaitReleaseRequest(activation.Binding, terminal.Basis.FactId, opened.Cut());
                            Assert.Equal(ReleaseStatus.Released, opened.Served.AwaitRelease(request, CancellationToken.None).Status);
                        }
                        return;
                    }

                    Assert.True(end.Status == ScriptEndStatus.Released, end.Message);
                    Assert.False(disclosure.Withheld.IsSet);
                    Assert.Single(evidence.Where(row => row.Gap?.Identity == disclosureId));
                    CaptureClosure closure = evidence.Single(row => row.Kind == EvidenceFactKind.CaptureClosed).CaptureClosed;
                    Assert.DoesNotContain(gapId, closure.GapIds);
                    Assert.Contains(disclosureId, closure.GapIds);
                    HandoffFact handoff = commands.Single(fact => fact.Kind == CommandFactKind.Handoff).Handoff;
                    Assert.Equal(terminal.Basis.FactId, handoff.Terminal.FactId);
                    Assert.Equal(closure.Identity, handoff.Capture.Identity);

                    LivePairHost admitted = Host(hosts, "capture-gap-successor");
                    ChannelPairing next = pairings.Create(runner, admitted.Served);
                    Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
                    AssertTheRuntimeActivated(next.Fixture.Activate(Activation(Successor, null),
                        CancellationToken.None), admitted, Successor);
                    Assert.Equal(PredecessorStanding.None, admitted.Served.Activations.Single().Predecessor.Standing);
                    Assert.Equal(ScriptEndStatus.Released,
                        next.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
                });
            }
            catch (Exception error) { primary = error; }
            try { DisposeHosts(hosts, primary); }
            finally { disclosure?.Dispose(); }
        }

        //◆ A real pipe break reaches the live lifecycle while its ending Record call is held at the port.
        //◆ Hold and release are test-side. Native write latency and shipping process timing are separate.
        [Fact]
        public void EndExecution_KeepsThePredecessorUnreleased_WhenTheChannelBreaksDuringTheEndingRecordCall()
        {
            using (var entered = new ManualResetEventSlim())
            using (var lossObserved = new ManualResetEventSlim())
            using (var forward = new ManualResetEventSlim())
            {
                var hosts = new List<LivePairHost>();
                Exception primary = null;
                try
                {
                    ChannelPairings.With(pairings =>
                    {
                        RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                        BoundaryObservationRequest loss = null;
                        ObservationAnswer observed = default;
                        string endingIdentity = null;
                        var original = new LivePairHost("held-ending", ChannelPairing.SelfIdentity(), TimeProvider.System,
                            beforeLifecycleWrite: fact =>
                            {
                                if (fact.Kind != LifecycleFactKind.NormalEnd) return;
                                endingIdentity = fact.Identity;
                                entered.Set();
                                if (!forward.Wait(Budget)) throw new TimeoutException("Ending Record hold did not release");
                            },
                            observeBoundary: (request, answer) =>
                            {
                                if (request.Boundary != BoundaryKind.Runner || request.Observation != BoundaryObservationKind.Disconnected)
                                    return;
                                loss = request;
                                observed = answer;
                                lossObserved.Set();
                            });
                        hosts.Add(original);

                        ChannelPairing first = pairings.Create(runner, original.Served, original.Clock);
                        Assert.Equal(StartRuntimeStatus.Started, first.Start().Status);
                        AssertTheRuntimeActivated(first.Fixture.Activate(Activation(Opening, null),
                            CancellationToken.None), original, Opening);
                        ExecutionBinding binding = original.Binding(Opening);
                        Task<ScriptEndAnswer> ending = Task.Run(() => first.Fixture.EndExecution(
                            new ScriptEndRequest(TimeSpan.FromSeconds(3)), CancellationToken.None));
                        try
                        {
                            Assert.True(entered.Wait(Budget), "End never reached its Record port");
                            Assert.True(lossObserved.Wait(Budget), "The live server did not observe loss during the hold");
                            Assert.True(ending.Wait(Budget), "The fixture End did not return");
                            Assert.Equal(ScriptEndStatus.Expired, ending.Result.Status);
                            Assert.Contains(ending.Result.Message, new[]
                            {
                                "the channel exchange expired; the outcome is unknown",
                                "the release budget ended before AwaitRelease",
                            });
                            Assert.False(ending.Result.OutcomeKnown);
                            Assert.Equal(ObservationAnswer.Owed, observed);
                            Assert.Equal(Opening, loss.InvocationId);
                            Assert.Equal(binding.ExecutionId, loss.Binding.ExecutionId);
                            Assert.Equal(binding.ActivationId, loss.Binding.ActivationId);
                            Assert.False(loss.RunnerExitObserved);
                            ReleaseAnswer heldRelease = original.Served.AwaitRelease(
                                new AwaitReleaseRequest(binding, null, original.Cut()), CancellationToken.None);
                            Assert.Equal(ReleaseStatus.Owed, heldRelease.Status);
                            Assert.Empty(heldRelease.Blockers);

                            LivePairHost blocked = Host(hosts, "held-ending-successor");
                            ChannelPairing next = pairings.Create(runner, blocked.Served);
                            Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
                            Assert.Equal(ScriptActivateStatus.PredecessorUnsettled,
                                next.Fixture.Activate(Activation(Blocked, null), CancellationToken.None).Status);
                            Assert.Equal(0, blocked.Opens.OpenCalls);
                        }
                        finally
                        {
                            forward.Set();
                            if (!ending.Wait(Budget)) throw new TimeoutException("The fixture End activity did not join");
                        }

                        ReleaseAnswer release = null;
                        Assert.True(SpinWait.SpinUntil(() =>
                        {
                            release = original.Served.AwaitRelease(new AwaitReleaseRequest(binding, null, original.Cut()),
                                CancellationToken.None);
                            return release.Status == ReleaseStatus.Released;
                        }, Budget), "The original lifecycle did not release after the held Record call returned");
                        var facts = original.ReadCommandFacts(Opening, requireComplete: true);
                        LifecycleFact ended = facts.Single(fact => fact.Lifecycle?.Identity == endingIdentity).Lifecycle;
                        LifecycleFact disconnected = facts.Single(fact => fact.Lifecycle?.Observation
                            == BoundaryObservationKind.Disconnected).Lifecycle;
                        Assert.Equal(loss.Participant.Pid, disconnected.Participant.Pid);
                        Assert.Equal(loss.Participant.StartTime, disconnected.Participant.StartTime);
                        Assert.Equal(loss.Observed.ReceiptTick, disconnected.Observed.ReceiptTick);
                        Assert.True(facts.IndexOf(facts.Single(fact => fact.Lifecycle == ended))
                            < facts.IndexOf(facts.Single(fact => fact.Lifecycle == disconnected)));
                    });
                }
                catch (Exception error) { primary = error; }
                DisposeHosts(hosts, primary);
            }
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
            DisposeHosts(hosts, primary);
        }

        //◆ The real fixture, the real authenticated pipe, the real codec and the real lifecycle, over three courses
        //◆ of one runner. The discriminating one authors a row of valid supported vocabulary whose protected value
        //◆ makes its encoded line exceed the transport frame: the fixture refuses it before sending, so the
        //◆ runtime never sees it, records no admission and no conclusion for it, and no browser effect exists to
        //◆ invent. That execution ran no supported operation to completion and MUST NOT end Succeeded: End carries
        //◆ this caller's own supported-completion witness and the real lifecycle elects Failed for its normal end.
        //◆ Beside it, malformed authoring is refused by the fixture and leaves the runtime truthfully Succeeded,
        //◆ and a course that authored nothing is Succeeded too, so the witness is neither missed nor set by any
        //◆ stop. Each course releases its own predecessor, which is why the runner admits the next one.
        //◇ The witness is read off the exact EndRequest the real server decoded, not off a value handed to the
        //◇ lifecycle directly, so this reaches the actual fixture producer and not a rehearsal of the bit.
        [Fact]
        public void EndExecution_ElectsFailed_WhenASupportedRowsCompletionWasNeverEstablished()
        {
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            try
            {
                ChannelPairings.With(pairings =>
                {
                    RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();

                    //◆ A supported EnterText whose value alone needs more than the frame bound, twice over: the
                    //◆ line carries it as the protected value and again among the authored fields.
                    var authored = new string('x', ChannelPairing.MaxFrameBytes);
                    LivePairHost unsent = Host(hosts, "overframe");
                    ChannelPairing overFramePairing = pairings.Create(runner, unsent.Served);
                    Assert.Equal(StartRuntimeStatus.Started, overFramePairing.Start().Status);
                    ScriptActivateAnswer running =
                        overFramePairing.Fixture.Activate(Activation(OverFrame, null), CancellationToken.None);
                    AssertTheRuntimeActivated(running, unsent, OverFrame);

                    ScriptRowAnswer refusedRow = overFramePairing.Fixture.Execute(
                        Row(ImmutableArray.Create("EnterText", "#name", authored)), CancellationToken.None);
                    Assert.True(refusedRow.Status == ScriptRowStatus.Refused && !refusedRow.ContinueScript,
                        OverFrame + " was not refused before dispatch: " + refusedRow.Status + " "
                            + refusedRow.Message);
                    Assert.Equal("Refused: the line cannot be encoded within the frame bound", refusedRow.Message);

                    ScriptEndAnswer failed =
                        overFramePairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(failed.Status == ScriptEndStatus.Released, OverFrame + " was not released: end="
                        + failed.Status + " message=" + failed.Message + " " + Course(unsent));
                    //◆ The witness crossed the real wire on this execution's own End.
                    Assert.True(unsent.Served.Ends.Single().SupportedCompletionFailed,
                        OverFrame + " ended without reporting its unestablished supported completion: "
                            + Course(unsent));
                    //◆ And the real lifecycle elected Failed from it, rather than a clean normal end.
                    Assert.True(failed.OutcomeKnown && failed.Outcome == TerminalOutcome.Failed,
                        OverFrame + " did not end Failed: known=" + failed.OutcomeKnown + " outcome="
                            + failed.Outcome + " " + Course(unsent));
                    //◆ The operation itself stays honest: nothing was admitted, issued or concluded for it, so the
                    //◆ Failed terminal rests on the unestablished completion and on no invented effect.
                    AssertNoOperationWasRecorded(unsent, OverFrame);

                    //◆ Malformed authoring: refused by the fixture, never sent, and NOT a runtime failure.
                    LivePairHost authoring = Host(hosts, "authoring");
                    ChannelPairing authoringPairing = pairings.Create(runner, authoring.Served);
                    Assert.Equal(StartRuntimeStatus.Started, authoringPairing.Start().Status);
                    AssertTheRuntimeActivated(
                        authoringPairing.Fixture.Activate(Activation(BadVocabulary, null), CancellationToken.None),
                        authoring, BadVocabulary);
                    ScriptRowAnswer malformedRow = authoringPairing.Fixture.Execute(
                        Row(ImmutableArray.Create("NotACommand", "#name")), CancellationToken.None);
                    Assert.Equal(ScriptRowStatus.Refused, malformedRow.Status);
                    Assert.Equal("Refused: unsupported command NotACommand", malformedRow.Message);
                    ScriptEndAnswer authoringEnd =
                        authoringPairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(authoringEnd.Status == ScriptEndStatus.Released, BadVocabulary
                        + " was not released: end=" + authoringEnd.Status + " " + Course(authoring));
                    Assert.False(authoring.Served.Ends.Single().SupportedCompletionFailed,
                        BadVocabulary + " reported a runtime completion failure for an authoring fault");
                    Assert.True(authoringEnd.OutcomeKnown && authoringEnd.Outcome == TerminalOutcome.Succeeded,
                        BadVocabulary + " invented a runtime failure: outcome=" + authoringEnd.Outcome + " "
                            + Course(authoring));
                    AssertNoOperationWasRecorded(authoring, BadVocabulary);

                    //◆ A course that authored nothing at all still ends Succeeded, so neither the End itself nor a
                    //◆ stopped script is what sets the witness.
                    LivePairHost quiet = Host(hosts, "quiet");
                    ChannelPairing quietPairing = pairings.Create(runner, quiet.Served);
                    Assert.Equal(StartRuntimeStatus.Started, quietPairing.Start().Status);
                    AssertTheRuntimeActivated(
                        quietPairing.Fixture.Activate(Activation(Quiet, null), CancellationToken.None), quiet, Quiet);
                    ScriptEndAnswer quietEnd =
                        quietPairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(quietEnd.Status == ScriptEndStatus.Released, Quiet + " was not released: end="
                        + quietEnd.Status + " " + Course(quiet));
                    Assert.False(quiet.Served.Ends.Single().SupportedCompletionFailed,
                        Quiet + " reported a completion failure with no authored row at all");
                    Assert.True(quietEnd.OutcomeKnown && quietEnd.Outcome == TerminalOutcome.Succeeded,
                        Quiet + " did not end Succeeded: outcome=" + quietEnd.Outcome + " " + Course(quiet));
                });
            }
            catch (Exception error) { primary = error; }
            DisposeHosts(hosts, primary);
        }

        //◆ The whole join for a completion the RUNTIME itself could not establish, over the real fixture, the real
        //◆ authenticated pipe, the real codec and the real lifecycle. The host observation is the real one with its
        //◆ clock reading withheld for the span of one Execute: the lifecycle then takes its own pre-line answer,
        //◆ which states Unestablished before the row is admitted, so that row reaches no admission, no issuance,
        //◆ no result and no uncertainty, and no runtime fact anywhere can carry its failure.
        //◆ The execution must NOT end Succeeded. End carries this caller's witness, the real lifecycle elects
        //◆ Failed from it, that terminal is immutable under a second End, and the row is never sent again.
        //◆ Then a healthy successor on the same runner activates, ends Succeeded and proves the outage poisoned
        //◆ neither the runner gate nor the next execution.
        //◇ The withheld span is declared around the one Execute call rather than counted, and the host records
        //◇ that it actually withheld a reading, so the case rests on the outage covering that operation and not on
        //◇ which read it happened to be. No sleep, no production hook and no scripted runtime answer.
        //◇ Only the clock read at the pre-line gate is reachable here: this execution activated normally, so its
        //◇ live cut and acknowledgement are present, and nothing is pending, which is why the Unestablished answer
        //◇ is attributable to the withheld reading alone.
        [Fact]
        public void EndExecution_ElectsFailedImmutably_WhenTheRuntimeCouldNotEstablishASupportedRowsCompletion()
        {
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            try
            {
                ChannelPairings.With(pairings =>
                {
                    RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();

                    HeldClockHost held = null;
                    LivePairHost outage = Host(hosts, "clockoutage", real => held = new HeldClockHost(real));
                    ChannelPairing outagePairing = pairings.Create(runner, outage.Served);
                    Assert.Equal(StartRuntimeStatus.Started, outagePairing.Start().Status);
                    AssertTheRuntimeActivated(
                        outagePairing.Fixture.Activate(Activation(ClockOutage, null), CancellationToken.None),
                        outage, ClockOutage);
                    Assert.NotNull(held);

                    held.Withholding = true;
                    ScriptRowAnswer unestablished;
                    try
                    {
                        unestablished = outagePairing.Fixture.Execute(
                            Row(ImmutableArray.Create("EnterText", "#name", "Ada")), CancellationToken.None);
                    }
                    finally { held.Withholding = false; }
                    Assert.True(held.WithheldReads > 0,
                        ClockOutage + " never reached a withheld reading, so its answer proves nothing");
                    Assert.True(unestablished.Status == ScriptRowStatus.Unestablished
                        && !unestablished.ContinueScript, ClockOutage
                        + " did not answer an unestablished completion: " + unestablished.Status + " "
                        + unestablished.Message);
                    Assert.Equal(1, outage.Served.Executes.Count);

                    ScriptEndAnswer failed =
                        outagePairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(failed.Status == ScriptEndStatus.Released, ClockOutage + " was not released: end="
                        + failed.Status + " message=" + failed.Message + " " + Course(outage));
                    Assert.True(outage.Served.Ends.Single().SupportedCompletionFailed,
                        ClockOutage + " ended without reporting the completion the runtime could not establish: "
                            + Course(outage));
                    Assert.True(failed.OutcomeKnown && failed.Outcome == TerminalOutcome.Failed,
                        ClockOutage + " did not end Failed: known=" + failed.OutcomeKnown + " outcome="
                            + failed.Outcome + " " + Course(outage));
                    //◆ The row itself stays honest: it was never admitted, issued, concluded or left uncertain,
                    //◆ so the Failed terminal rests on the unestablished completion and on no invented effect.
                    AssertNoOperationWasRecorded(outage, ClockOutage);

                    //◆ The decided terminal is immutable against a LATER end that reports no failure at all: asked
                    //◆ again at the real run control with the witness false, this execution still answers the
                    //◆ Failed terminal it already elected, and still ran no operation.
                    EndAnswer reasked = outage.Served.End(new EndRequest(outage.Binding(ClockOutage),
                        "pair-reask-" + ClockOutage, outage.Cut(), false), CancellationToken.None);
                    Assert.True(reasked.Terminal != null && reasked.Terminal.Outcome == TerminalOutcome.Failed,
                        ClockOutage + " did not keep its Failed terminal on a later end reporting no failure: "
                            + reasked.Status + "/" + (reasked.Terminal == null
                                ? "no terminal" : reasked.Terminal.Outcome.ToString()));
                    Assert.Equal(1, outage.Served.Executes.Count);
                    AssertNoOperationWasRecorded(outage, ClockOutage);

                    //◆ The next execution of the same runner is unaffected: it activates, authors nothing and ends
                    //◆ Succeeded, so neither the gate nor the witness carried across the outage.
                    LivePairHost healthy = Host(hosts, "afteroutage");
                    ChannelPairing healthyPairing = pairings.Create(runner, healthy.Served);
                    Assert.Equal(StartRuntimeStatus.Started, healthyPairing.Start().Status);
                    AssertTheRuntimeActivated(
                        healthyPairing.Fixture.Activate(Activation(AfterOutage, null), CancellationToken.None),
                        healthy, AfterOutage);
                    ScriptEndAnswer next =
                        healthyPairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(next.Status == ScriptEndStatus.Released, AfterOutage + " was not released: end="
                        + next.Status + " " + Course(healthy));
                    Assert.False(healthy.Served.Ends.Single().SupportedCompletionFailed,
                        AfterOutage + " inherited a completion failure from the previous execution");
                    Assert.True(next.OutcomeKnown && next.Outcome == TerminalOutcome.Succeeded,
                        AfterOutage + " did not end Succeeded: outcome=" + next.Outcome + " " + Course(healthy));
                });
            }
            catch (Exception error) { primary = error; }
            DisposeHosts(hosts, primary);
        }

        //◆ One authored row under this case's own budget, with the cells exactly as a script supplies them.
        private static ScriptRowRequest Row(ImmutableArray<string> cells)
        {
            return new ScriptRowRequest(4, cells, "group-pair-live", "page-pair-live", Budget);
        }

        //◆ No admission, issuance, conclusion or uncertainty stands for any authored operation of this execution,
        //◆ so nothing claims the refused row ran and nothing claims a browser effect for it.
        private static void AssertNoOperationWasRecorded(LivePairHost host, string invocation)
        {
            ImmutableArray<RecordedCommand> accepted = host.ReadCommandFacts(invocation);
            foreach (RecordedCommand fact in accepted)
                Assert.True(fact.Kind != CommandFactKind.Admission && fact.Kind != CommandFactKind.Issuance
                    && fact.Kind != CommandFactKind.Result && fact.Kind != CommandFactKind.Uncertainty,
                    invocation + " recorded " + fact.Kind + " for an operation that was never sent");
        }

        private static void DisposeHosts(List<LivePairHost> hosts, Exception primary)
        {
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
