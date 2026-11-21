//◆ Scope: Checks activation, commits, deadlines, loss attribution and release over scripted collaborators.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Xunit;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    //◆ Scope:
    //◆   Covers:     Real lifecycle activation, commit, loss attribution, timing and release over scripted ports.
    //◆   Excludes:   Physical browser, capture, process and file joins, Record durability and real policy decisions.
    public sealed class RecordedExecutionLifecycleTest
    {
        [Fact]
        public void ObserveBoundary_RetainsTheOriginalRunnerLossDuringAnInFlightEndingAppend()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                ObservationTime loss = LifecycleValues.At(810);
                ProcessRef runner = LifecycleValues.Process(1111);
                ObservationAnswer? answer = null;
                arranged.Record.BeforeLifecycleWrite = fact =>
                {
                    arranged.Record.BeforeLifecycleWrite = null;
                    Assert.NotNull(arranged.Standing.ReadPendingCommit());
                    var first = new BoundaryObservationRequest("invocation-1", arranged.Activation.Binding,
                        BoundaryKind.Runner, BoundaryObservationKind.Disconnected, runner, loss);
                    answer = arranged.Subject.ObserveBoundary(first, CancellationToken.None);
                    Assert.Equal(ObservationAnswer.Ignored,
                        arranged.Subject.ObserveBoundary(first, CancellationToken.None));
                    var distinct = new BoundaryObservationRequest("invocation-1", arranged.Activation.Binding,
                        BoundaryKind.Runner, BoundaryObservationKind.Disconnected, runner, LifecycleValues.At(811));
                    Assert.Equal(ObservationAnswer.Owed,
                        arranged.Subject.ObserveBoundary(distinct, CancellationToken.None));
                    arranged.Record.BeforeLifecycleWrite = next =>
                    {
                        if (next.Observation != BoundaryObservationKind.Disconnected) return;
                        arranged.Record.BeforeLifecycleWrite = null;
                        arranged.Record.Script(FactWriteStatus.Uncertain);
                    };
                };

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.True(answer.HasValue, "The loss callback did not enter the held append.");
                Assert.Equal(ObservationAnswer.Owed, answer.Value);
                arranged.Subject.AdvanceLifecycle();
                arranged.Subject.AdvanceLifecycle();

                var recorded = FindBoundary(arranged, 1111);
                Assert.True(recorded != null, "The original runner loss was absent after the append; observation answered " + answer);
                Assert.Equal(BoundaryObservationKind.Disconnected, recorded.Fact.Observation);
                Assert.Equal(loss.ReceiptTick, recorded.Fact.Observed.ReceiptTick);
                int attempts = 0;
                foreach (LifecycleSubmission submission in arranged.Record.Lifecycles)
                {
                    if (submission.Fact.Identity != recorded.Fact.Identity) continue;
                    Assert.Same(recorded.Fact, submission.Fact);
                    attempts++;
                }
                Assert.Equal(2, attempts);
                Assert.Null(arranged.Standing.ReadOwedRunnerLoss());
                Assert.Equal(0L, arranged.Standing.ReadBoundaryCursor());
            }
        }

        //◆ BoundInference:
        //◆   From:       The bare lifecycle standing and the public End case below.
        //◆   Warrants:   First closure is retained even when its observed time is unestablished, and only the call
        //◆               that performed it reports so.
        [Fact]
        public void CloseAdmission_FreezesItsFirstClosureIncludingAnUnestablishedOne_AndOnlyThatCallReportsIt()
        {
            LifecycleStanding unknownFirst = new LifecycleStanding();
            Assert.True(unknownFirst.CloseAdmission(null));
            Assert.Equal(LifecyclePhase.Ending, unknownFirst.ReadPhase());
            Assert.Null(unknownFirst.ReadAdmissionClosure());
            Assert.False(unknownFirst.CloseAdmission(LifecycleValues.At(70000000L)));
            Assert.Null(unknownFirst.ReadAdmissionClosure());
            Assert.Equal(LifecyclePhase.Ending, unknownFirst.ReadPhase());

            ObservationTime established = LifecycleValues.At(50000000L);
            LifecycleStanding knownFirst = new LifecycleStanding();
            Assert.True(knownFirst.CloseAdmission(established));
            Assert.Same(established, knownFirst.ReadAdmissionClosure());
            Assert.False(knownFirst.CloseAdmission(LifecycleValues.At(70000000L)));
            Assert.Same(established, knownFirst.ReadAdmissionClosure());
            Assert.False(knownFirst.CloseAdmission(null));
            Assert.Same(established, knownFirst.ReadAdmissionClosure());
            Assert.Equal(LifecyclePhase.Ending, knownFirst.ReadPhase());
        }

        //◆ BoundInference:
        //◆   From:       End with an unavailable clock, followed by a healthy retry.
        //◆   Warrants:   The first cutoff remains unestablished while a later clock reading can independently establish
        //◆               the cause and complete release.
        [Fact]
        public void End_HonestlyOwesTerminalOnAnUnknownFirstCutoff_ThenReportsItOnceTheClockAnswers()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));

                arranged.Host.ClockUnavailable = true;
                EndAnswer first = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(EndStatus.Owed, first.Status);
                Assert.Null(first.Terminal);
                Assert.Contains(ReleaseBlocker.TerminalOwed, first.Blockers);
                Assert.Single(arranged.Cleanup.CaptureStopRequests);
                Assert.Null(arranged.Cleanup.CaptureStopRequests[0]);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Read the recovered clock directly before the retry.
                //◇   Because:    A still-unavailable clock could otherwise explain the unchanged cutoff.
                arranged.Host.ClockUnavailable = false;
                Assert.NotNull(arranged.Host.ReadClock());

                EndAnswer second = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(EndStatus.TerminalReported, second.Status);
                Assert.NotNull(second.Terminal);
                Assert.DoesNotContain(ReleaseBlocker.TerminalOwed, second.Blockers);
                Assert.Equal(2, arranged.Cleanup.CaptureStopRequests.Count);
                Assert.Null(arranged.Cleanup.CaptureStopRequests[1]);

                arranged.Subject.AdvanceLifecycle();
                RunRetireAnswer retired = arranged.Subject.Retire(new RunRetireRequest(
                    arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Retired, retired.Status);
            }
        }

        //◆ BoundInference:
        //◆   From:       A Chrome boundary acknowledged with Interrupted before End.
        //◆   Warrants:   Standing retains that receipt immediately. End neither re-elects nor asks policy for the
        //◆               subsequent seal and handoff.
        [Fact]
        public void End_UsesTheAlreadyAcknowledgedTerminalWithoutAnotherOutcomeDecision()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Interrupted, 0, 700, BasisKind.Lifecycle,
                        "chrome-loss")));
                Assert.Equal(ObservationAnswer.Recorded, arranged.Subject.ObserveBoundary(
                    new BoundaryObservationRequest("invocation-1", arranged.Activation.Binding, BoundaryKind.Chrome,
                        BoundaryObservationKind.Disconnected, LifecycleValues.Process(5151), LifecycleValues.At(700)),
                    CancellationToken.None));
                TerminalSnapshot latched = arranged.Record.Latched;
                Assert.NotNull(latched);
                Assert.Same(latched, arranged.Standing.ReadAcceptedTerminal());

                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                int beforeEnd = arranged.Outcomes.Proposals.Count;
                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Null(FindElection(arranged));
                Assert.Equal(beforeEnd, arranged.Outcomes.Proposals.Count);
                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.Same(latched, ended.Terminal);
                Assert.Same(latched, arranged.Standing.ReadAcceptedTerminal());
                Assert.Equal("terminal-1", ended.Terminal.Identity);
                Assert.Equal(TerminalOutcome.Interrupted, ended.Terminal.Outcome);
                Assert.Equal(BasisKind.Lifecycle, ended.Terminal.Basis.Kind);
                Assert.Equal("chrome-loss", ended.Terminal.Basis.FactId);
                Assert.Equal(700L, ended.Terminal.Observed.ReceiptTick);
            }
        }

        //◆ BoundInference:
        //◆   From:       A plain End whose terminal election the Record accepts.
        //◆   Warrants:   From End's entry to the recording seal, Lifecycle reads no Commands state back to learn the
        //◆               terminal.
        [Fact]
        public void End_ElectsTheTerminalWithoutReadingTheCommandsStreamBack()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                int before = arranged.Record.Calls.Count;

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.Same(arranged.Record.Latched, ended.Terminal);
                Assert.Equal(0, CommandsReadsBeforeSeal(arranged, before));
                Assert.Equal(0, arranged.Record.OpenCommandsCalls);
            }
        }

        //◆ BoundInference:
        //◆   From:       An End election answered Uncertain, then the same End retried.
        //◆   Warrants:   The first End invents no terminal. The retry installs the terminal that the Record's
        //◆               converged answer carries and reads no Commands state back.
        [Fact]
        public void End_InstallsTheLatchedTerminalFromTheConvergedRetryOfAnUncertainElection()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                arranged.Record.Script(FactWriteStatus.Uncertain);

                EndAnswer first = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(EndStatus.Owed, first.Status);
                Assert.Null(first.Terminal);
                Assert.Contains(ReleaseBlocker.TerminalOwed, first.Blockers);
                Assert.Null(arranged.Standing.ReadAcceptedTerminal());
                Assert.NotNull(arranged.Standing.ReadPendingCommit());

                int before = arranged.Record.Calls.Count;
                EndAnswer second = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(1, arranged.Record.Calls.GetRange(before, arranged.Record.Calls.Count - before)
                    .FindAll(call => string.Equals(call, "lifecycle")).Count);
                Assert.Equal(0, CommandsReadsBeforeSeal(arranged, before));
                Assert.Equal(EndStatus.TerminalReported, second.Status);
                Assert.NotNull(arranged.Record.Latched);
                Assert.Same(arranged.Record.Latched, second.Terminal);
                Assert.Same(arranged.Record.Latched, arranged.Standing.ReadAcceptedTerminal());
                Assert.Equal("end", second.Terminal.Basis.FactId);
            }
        }

        //◆ BoundInference:
        //◆   From:       An accepted End election that proposes no terminal while none is latched.
        //◆   Warrants:   End keeps the terminal owed and invents none.
        [Fact]
        public void End_KeepsTheTerminalOwedWhenTheAcceptedElectionLatchesNone()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0), null);

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                LifecycleSubmission election = FindElection(arranged);
                Assert.NotNull(election);
                Assert.Null(election.Terminal);
                Assert.Null(arranged.Standing.ReadPendingCommit());
                Assert.Equal(EndStatus.Owed, ended.Status);
                Assert.Null(ended.Terminal);
                Assert.Contains(ReleaseBlocker.TerminalOwed, ended.Blockers);
                Assert.Null(arranged.Standing.ReadAcceptedTerminal());
                Assert.Null(arranged.Record.Latched);
            }
        }

        [Fact]
        public void ObserveBoundary_RetainsTheExactExitUntilAcknowledgedWithoutAnotherCaptureCause()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                ParticipantIdentity participant = arranged.Activation.Runner;
                var runner = new ProcessRef(participant.Pid, participant.StartTime, null);
                ObservationTime observed = LifecycleValues.At(810);
                LifecycleFact retained = null;
                arranged.Record.BeforeLifecycleWrite = fact =>
                {
                    if (fact.Observation != BoundaryObservationKind.ProcessExitObserved) return;
                    arranged.Record.BeforeLifecycleWrite = null;
                    retained = fact;
                    arranged.Record.Script(FactWriteStatus.Uncertain);
                };
                var request = new BoundaryObservationRequest("invocation-1", arranged.Activation.Binding,
                    BoundaryKind.Runner, BoundaryObservationKind.Disconnected, runner, observed, true);

                Assert.Equal(ObservationAnswer.Owed, arranged.Subject.ObserveBoundary(request, CancellationToken.None));
                Assert.NotNull(retained);
                Assert.Same(retained, arranged.Standing.ReadOwedRunnerLoss());
                Assert.False(arranged.Standing.TryCloseRunnerLossAdmission());
                Assert.Equal(LifecycleFactKind.Participant, retained.Kind);
                Assert.Equal(runner.Pid, retained.Participant.Pid);
                Assert.Equal(runner.StartTime, retained.Participant.StartTime);
                Assert.Same(observed, retained.Observed);
                Assert.Null(retained.Source);
                Assert.Equal(BoundaryObservationKind.Disconnected,
                    Assert.Single(arranged.Cleanup.BoundaryCauses).Observation);

                arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                arranged.Subject.AdvanceLifecycle();
                int attempts = 0;
                foreach (LifecycleSubmission submitted in arranged.Record.Lifecycles)
                {
                    if (submitted.Fact.Observation != BoundaryObservationKind.ProcessExitObserved) continue;
                    Assert.Same(retained, submitted.Fact);
                    Assert.Null(submitted.Terminal);
                    attempts++;
                }
                Assert.Equal(2, attempts);
                Assert.Null(arranged.Standing.ReadOwedRunnerLoss());
                Assert.True(arranged.Standing.TryCloseRunnerLossAdmission());
                Assert.DoesNotContain(retained, arranged.Cleanup.BoundaryCauses);
            }
        }

        [Fact]
        public void ObserveBoundary_OnlyTheExactRunnerExitClosesAnActiveExecution_AndLatchesItsCauseBeforeStopping()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Interrupted, 0, 800, BasisKind.Lifecycle, "runner-lost"));
                ParticipantIdentity identity = arranged.Activation.Runner;
                var runner = new ProcessRef(identity.Pid, identity.StartTime, null);
                var disconnected = new BoundaryObservationRequest("invocation-1", arranged.Activation.Binding,
                    BoundaryKind.Runner, BoundaryObservationKind.Disconnected, runner, LifecycleValues.At(810));
                Assert.Equal(ObservationAnswer.Recorded,
                    arranged.Subject.ObserveBoundary(disconnected, CancellationToken.None));
                Assert.Equal(LifecyclePhase.Admitting, arranged.Standing.ReadPhase());

                var otherBirth = new ProcessRef(identity.Pid, identity.StartTime.AddTicks(1), null);
                Assert.Equal(ObservationAnswer.Ignored, arranged.Subject.ObserveBoundary(
                    new BoundaryObservationRequest("invocation-1", arranged.Activation.Binding, BoundaryKind.Runner,
                        BoundaryObservationKind.ProcessExitObserved, otherBirth, LifecycleValues.At(811), true),
                    CancellationToken.None));
                Assert.Equal(LifecyclePhase.Admitting, arranged.Standing.ReadPhase());
                Assert.Empty(arranged.Cleanup.CaptureStopRequests);

                int stopCalls = 0;
                int captureStopsAtRunnerIntervention = -1;
                LifecyclePhase phaseAtStop = LifecyclePhase.Starting;
                LifecycleFact causeAtStop = null;
                arranged.Cleanup.BeforeInterveneAnswer = () =>
                {
                    stopCalls++;
                    captureStopsAtRunnerIntervention = arranged.Cleanup.CaptureStopRequests.Count;
                    phaseAtStop = arranged.Standing.ReadPhase();
                    causeAtStop = arranged.Standing.ReadEndingCause();
                };
                var exited = new BoundaryObservationRequest("invocation-1", arranged.Activation.Binding,
                    BoundaryKind.Runner, BoundaryObservationKind.ProcessExitObserved, runner,
                    LifecycleValues.At(812), true);
                Assert.Equal(ObservationAnswer.Recorded, arranged.Subject.ObserveBoundary(exited, CancellationToken.None));
                Assert.Equal(1, stopCalls);
                Assert.Equal(1, captureStopsAtRunnerIntervention);
                Assert.Equal(LifecyclePhase.Ending, phaseAtStop);
                Assert.Equal(LifecycleFactKind.RunnerLost, causeAtStop.Kind);
                Assert.False(Assert.Single(arranged.Cleanup.FailureTailOffers));
                Assert.Equal(ObservationAnswer.Ignored, arranged.Subject.ObserveBoundary(exited, CancellationToken.None));
                Assert.Equal(1, stopCalls);
                arranged.Subject.AdvanceLifecycle();

                Assert.Equal(TerminalOutcome.Interrupted, arranged.Standing.ReadAcceptedTerminal().Outcome);
                Assert.Equal(BoundaryObservationKind.Disconnected,
                    Assert.Single(arranged.Cleanup.BoundaryCauses).Observation);
            }
        }

        [Fact]
        public void ObserveBoundary_WhenTheOriginalCutAlreadyLapsed_KeepsTheDeadlineCause()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(TimeSpan.FromSeconds(1), 4);
                arranged.Time.Advance(TimeSpan.FromSeconds(2));
                ParticipantIdentity identity = arranged.Activation.Runner;
                var exit = new BoundaryObservationRequest("invocation-1", arranged.Activation.Binding,
                    BoundaryKind.Runner, BoundaryObservationKind.ProcessExitObserved,
                    new ProcessRef(identity.Pid, identity.StartTime, null), LifecycleValues.At(810), true);
                arranged.Subject.ObserveBoundary(exit, CancellationToken.None);

                Assert.Equal(LifecycleFactKind.Deadline, arranged.Standing.ReadEndingCause().Kind);
                Assert.False(Assert.Single(arranged.Cleanup.FailureTailOffers));
            }
        }

        [Fact]
        public void Retire_AfterDefinitivelyRefusedRunnerExit_ClosesTheHealthyRecord()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                arranged.Record.LifecycleRefusalFault = RecordFault.Capacity;
                int exitAttempts = 0;
                arranged.Record.BeforeLifecycleWrite = fact =>
                {
                    if (fact.Observation != BoundaryObservationKind.ProcessExitObserved) return;
                    exitAttempts++;
                    arranged.Record.Script(FactWriteStatus.Refused);
                };
                ParticipantIdentity participant = arranged.Activation.Runner;
                var request = new BoundaryObservationRequest("invocation-1", arranged.Activation.Binding,
                    BoundaryKind.Runner, BoundaryObservationKind.Disconnected,
                    new ProcessRef(participant.Pid, participant.StartTime, null), LifecycleValues.At(810), true);

                arranged.Subject.ObserveBoundary(request, CancellationToken.None);
                arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                arranged.Subject.AdvanceLifecycle();

                RunRetireAnswer retired = arranged.Subject.Retire(new RunRetireRequest(
                    arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Retired, retired.Status);
                Assert.Single(arranged.Record.Handoffs);
                Assert.Single(arranged.Record.Closures);
                Assert.Equal(1, exitAttempts);
                Assert.Equal(BoundaryObservationKind.Disconnected,
                    Assert.Single(arranged.Cleanup.BoundaryCauses).Observation);
            }
        }

        [Fact]
        public void Retire_AfterBusyThenCapacityRefusedRunnerExit_ClosesTheHealthyRecord()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                int exitAttempts = 0;
                arranged.Record.BeforeLifecycleWrite = fact =>
                {
                    if (fact.Observation != BoundaryObservationKind.ProcessExitObserved) return;
                    exitAttempts++;
                    arranged.Record.LifecycleRefusalFault = exitAttempts == 1 ? RecordFault.Busy : RecordFault.Capacity;
                    arranged.Record.Script(FactWriteStatus.Refused);
                };
                ParticipantIdentity participant = arranged.Activation.Runner;
                var request = new BoundaryObservationRequest("invocation-1", arranged.Activation.Binding,
                    BoundaryKind.Runner, BoundaryObservationKind.Disconnected,
                    new ProcessRef(participant.Pid, participant.StartTime, null), LifecycleValues.At(810), true);

                arranged.Subject.ObserveBoundary(request, CancellationToken.None);
                arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                arranged.Subject.AdvanceLifecycle();

                RunRetireAnswer retired = arranged.Subject.Retire(new RunRetireRequest(
                    arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Retired, retired.Status);
                Assert.Single(arranged.Record.Handoffs);
                Assert.Single(arranged.Record.Closures);
                Assert.Equal(2, exitAttempts);
                Assert.Equal(BoundaryObservationKind.Disconnected,
                    Assert.Single(arranged.Cleanup.BoundaryCauses).Observation);
            }
        }

        [Fact]
        public void ObserveBoundary_AfterSealAdmissionDoesNotReopenTheRecordOrPreventRelease()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                var loss = new BoundaryObservationRequest("invocation-1", arranged.Activation.Binding,
                    BoundaryKind.Runner, BoundaryObservationKind.ProcessExitObserved, LifecycleValues.Process(1111),
                    LifecycleValues.At(810), true);
                ObservationAnswer? late = null;
                arranged.Record.BeforeRecordingClose = () =>
                {
                    arranged.Record.BeforeRecordingClose = null;
                    late = arranged.Subject.ObserveBoundary(loss, CancellationToken.None);
                    arranged.Record.Script(FactWriteStatus.Uncertain);
                };

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.True(late.HasValue);
                Assert.Equal(ObservationAnswer.Ignored, late.Value);
                Assert.True(ended.ReleaseOwed);
                Assert.True(arranged.Subject.AdvanceLifecycle().Released);
                Assert.Null(FindBoundary(arranged, 1111));
                Assert.Equal(ObservationAnswer.Ignored, arranged.Subject.ObserveBoundary(loss, CancellationToken.None));
                Assert.Equal(LifecycleFactKind.NormalEnd, arranged.Standing.ReadEndingCause().Kind);
                Assert.Equal(TerminalOutcome.Succeeded, arranged.Standing.ReadAcceptedTerminal().Outcome);
            }
        }

        [Fact]
        public void ObserveBoundary_AdmittedAfterTheDrainPreventsSealingUntilTheLossIsRecorded()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                ObservationAnswer? answer = null;
                arranged.Cleanup.BeforeProcessRetirement = () =>
                {
                    arranged.Cleanup.BeforeProcessRetirement = null;
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Withhold the admitted loss's append acknowledgement.
                    //◇   Because:    The accepted terminal needs no further outcome proposal, while the original
                    //◇               loss must still hold the seal until its own fact is durable.
                    arranged.Record.Script(FactWriteStatus.Uncertain);
                    answer = arranged.Subject.ObserveBoundary(new BoundaryObservationRequest("invocation-1",
                        arranged.Activation.Binding, BoundaryKind.Runner, BoundaryObservationKind.Disconnected,
                        LifecycleValues.Process(1111), LifecycleValues.At(810)), CancellationToken.None);
                };

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(ObservationAnswer.Owed, answer);
                PendingCommandCommit pending = arranged.Standing.ReadPendingCommit();
                Assert.NotNull(pending);
                Assert.Equal(BoundaryKind.Runner, pending.Lifecycle.Boundary);
                Assert.True(ended.ReleaseOwed);
                Assert.Empty(arranged.Record.Closures);
                Assert.True(arranged.Subject.AdvanceLifecycle().Released);
                Assert.NotNull(FindBoundary(arranged, 1111));
                int attempts = 0;
                foreach (LifecycleSubmission submission in arranged.Record.Lifecycles)
                {
                    if (submission.Fact.Participant == null || submission.Fact.Participant.Pid != 1111) continue;
                    attempts++;
                    Assert.Same(pending.Lifecycle, submission.Fact);
                }
                Assert.Equal(2, attempts);
                Assert.Same(ended.Terminal, arranged.Standing.ReadAcceptedTerminal());
                Assert.Single(arranged.Record.Closures);
            }
        }

        private static readonly TimeSpan ExecutionDuration = TimeSpan.FromMinutes(20);
        private static readonly TimeSpan CallerBound = TimeSpan.FromSeconds(30);

        //◆ Scope:
        //◆   Covers:     A predecessor whose exact host is gone and whose settlement owes only an unbound handoff
        //◆               has that owed work handed over once, carrying its own binding and no idle bound, while
        //◆               this activation is refused and acquires nothing. Every other unsettled shape, including
        //◆               a held origin writer, hands nothing over.
        //◆   Excludes:   That a worker was actually launched. The kick port is substituted here; the real
        //◆               request-to-launch is ForegroundWorkerKickUnitTest's own claim.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Vary only the settlement's status and blockers and the predecessor's reported terminal.
        //◇   Because:    Each row is one reason a departed owner's work may not be taken over, and the handover
        //◇               must name the predecessor's own execution rather than this refused activation.
        //◇ CiteReliedOnFact:
        //◇   Source:     LiveReleaseObservation's own answers.
        //◇   Fact:       A predecessor with no exact host identity answers OriginalHostMayStillWrite, never
        //◇               HandoffNotBound, so no row scripts an absent host beside that blocker.
        [Fact]
        public void Activate_HandsTheDepartedPredecessorsOwedWorkOverOnce_AndStillRefusesThisActivation()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                MonotonicCut cut = arranged.CallerCut(CallerBound);
                RunActivationRequest request = new RunActivationRequest("invocation-1",
                    LifecycleValues.References(), false, TimeSpan.Zero, false, 0, LifecycleValues.Process(1111),
                    LifecycleValues.UnreleasedPredecessor(), cut);
                arranged.Host.Settlement = new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None,
                    ImmutableArray.Create(SettlementBlocker.HandoffNotBound));

                RunActivationAnswer refused = arranged.Subject.Activate(request, arranged.Host,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.PredecessorUnsettled, refused.Status);
                Assert.Null(refused.Binding);
                Assert.Equal(RefusalExplanation.None, refused.Refusal);
                Assert.Equal(1, arranged.Host.KickCalls);
                Assert.Equal("exec-previous", arranged.Host.Kicked.Binding.ExecutionId);
                Assert.Equal("activation-previous", arranged.Host.Kicked.Binding.ActivationId);
                Assert.Null(arranged.Host.Kicked.WorkerIdleBound);
                Assert.DoesNotContain("open", arranged.Record.Calls);
                Assert.Empty(arranged.Record.Activations);
                Assert.Null(arranged.Standing.ReadActivation());

                //◆ Invariant:    This owner keeps no record of having handed it over, so a second refused
                //◆               successor hands the same owed work over again.
                Assert.Equal(RunActivationStatus.PredecessorUnsettled,
                    arranged.Subject.Activate(request, arranged.Host, CancellationToken.None).Status);
                Assert.Equal(2, arranged.Host.KickCalls);
            }

            //◆ BoundInference:
            //◆   From:       A single OriginWriterBusy blocker.
            //◆   Warrants:   The retryable refusal, and no handover: a writer that is present is no departed
            //◆               owner, so there is no owed work a later writer could take.
            Refuses(new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None,
                ImmutableArray.Create(SettlementBlocker.OriginWriterBusy)),
                LifecycleValues.UnreleasedPredecessor(), RunActivationStatus.PredecessorWriterBusy);

            foreach (SettlementAnswer unhanded in new[]
                { new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None,
                      ImmutableArray.Create(SettlementBlocker.OriginalHostMayStillWrite)),
                  new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None,
                      ImmutableArray.Create(SettlementBlocker.TerminalNotDurable)),
                  new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None,
                      ImmutableArray.Create(SettlementBlocker.HandoffNotBound,
                          SettlementBlocker.TerminalMismatch)),
                  new SettlementAnswer(SettlementStatus.Unavailable, SettlementBasis.None,
                      ImmutableArray.Create(SettlementBlocker.HandoffNotBound)),
                  new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None,
                      ImmutableArray<SettlementBlocker>.Empty) })
                Refuses(unhanded, LifecycleValues.UnreleasedPredecessor(),
                    RunActivationStatus.PredecessorUnsettled);

            //◆ BoundInference:
            //◆   From:       An unbound handoff beside a predecessor that reported no terminal identity.
            //◆   Warrants:   No handover: without that identity nothing names the terminal a later writer would
            //◆               hand over, and the activation-acknowledgement residue stays outside this fix.
            Refuses(new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None,
                ImmutableArray.Create(SettlementBlocker.HandoffNotBound)),
                LifecycleValues.UnreleasedPredecessor(null, LifecycleValues.Process(2222)),
                RunActivationStatus.PredecessorUnsettled);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give each row its own lifecycle, predecessor and scripted settlement.
        //◇   Because:    A kick counted on a shared subject could come from an earlier row.
        private static void Refuses(SettlementAnswer settled, RunnerPredecessor predecessor,
            RunActivationStatus expected)
        {
            using (LifecycleUnderTest row = new LifecycleUnderTest())
            {
                row.Host.Settlement = settled;
                RunActivationAnswer answer = row.Subject.Activate(new RunActivationRequest("invocation-1",
                    LifecycleValues.References(), false, TimeSpan.Zero, false, 0, LifecycleValues.Process(1111),
                    predecessor, row.CallerCut(CallerBound)), row.Host, CancellationToken.None);
                Assert.Equal(expected, answer.Status);
                Assert.Null(answer.Binding);
                Assert.Equal(0, row.Host.KickCalls);
                Assert.Empty(row.Record.Activations);
            }
        }

        //◆ BoundInference:
        //◆   From:       Scripted predecessor settlement variants.
        //◆   Warrants:   The exact predecessor request reaches the settlement port before record acquisition. Only
        //◆               Settled admits the new course.
        //◆   LeavesOpen: Real successor activation under pending media.
        [Fact]
        public void Activate_RespectsUnreleasedPredecessorAndExactSnapshot()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                MonotonicCut cut = arranged.CallerCut(CallerBound);
                RunActivationRequest request = new RunActivationRequest("invocation-1",
                    LifecycleValues.References(), false, TimeSpan.Zero, false, 0, LifecycleValues.Process(1111),
                    LifecycleValues.UnreleasedPredecessor(), cut);

                arranged.Host.Settlement = new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None,
                    ImmutableArray.Create(SettlementBlocker.OriginalHostMayStillWrite));
                RunActivationAnswer owed = arranged.Subject.Activate(request, arranged.Host,
                    CancellationToken.None);

                Assert.Equal(RunActivationStatus.PredecessorUnsettled, owed.Status);
                Assert.Null(owed.Binding);
                Assert.DoesNotContain("open", arranged.Record.Calls);
                Assert.Empty(arranged.Record.Activations);
                Assert.Null(arranged.Standing.ReadActivation());

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Check predecessor identity and acknowledged standing together.
                //◇   Because:    A wrong binding or dropped acknowledgement could ask about a different execution.
                SettlementRequest asked = Assert.Single(arranged.Host.SettlementRequests);
                Assert.Equal("exec-previous", asked.Execution.ExecutionId);
                Assert.Equal("activation-previous", asked.Execution.ActivationId);
                Assert.Equal("terminal-previous", asked.ExpectedTerminalIdentity);
                Assert.True(asked.ActivationAcknowledged);
                Assert.Equal(2222, asked.OriginalHost.Pid);
                Assert.Equal(cut.EntryTimestamp, asked.Cut.EntryTimestamp);
                Assert.Equal(cut.Bound, asked.Cut.Bound);

                //◆ Invariant:    Expiry and withdrawal stay distinct from a generic unsettled predecessor answer.
                arranged.Host.Settlement = new SettlementAnswer(SettlementStatus.Unavailable,
                    SettlementBasis.None, ImmutableArray<SettlementBlocker>.Empty);
                Assert.Equal(RunActivationStatus.PredecessorUnsettled,
                    arranged.Subject.Activate(request, arranged.Host, CancellationToken.None).Status);

                arranged.Host.Settlement = new SettlementAnswer(SettlementStatus.Expired, SettlementBasis.None,
                    ImmutableArray<SettlementBlocker>.Empty);
                Assert.Equal(RunActivationStatus.Expired,
                    arranged.Subject.Activate(request, arranged.Host, CancellationToken.None).Status);

                arranged.Host.Settlement = new SettlementAnswer(SettlementStatus.Cancelled, SettlementBasis.None,
                    ImmutableArray<SettlementBlocker>.Empty);
                Assert.Equal(RunActivationStatus.Cancelled,
                    arranged.Subject.Activate(request, arranged.Host, CancellationToken.None).Status);

                Assert.Empty(arranged.Record.Activations);
                Assert.Equal(4, arranged.Host.SettlementRequests.Count);
                //◆ Invariant:    None of these shapes names a departed owner, so nothing is handed over.
                Assert.Equal(0, arranged.Host.KickCalls);

                //◆ Invariant:    Out-of-range REQ-021 and REQ-020 overrides refuse before settlement or acquisition.
                int settlementReads = arranged.Host.SettlementRequests.Count;
                RunActivationAnswer tooShort = arranged.Subject.Activate(new RunActivationRequest("invocation-1",
                    LifecycleValues.References(), true, TimeSpan.FromSeconds(19), false, 0,
                    LifecycleValues.Process(1111), null, cut), arranged.Host, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Refused, tooShort.Status);
                Assert.Equal(RefusalExplanation.Invalid, tooShort.Refusal);

                RunActivationAnswer tooManySoftFailures = arranged.Subject.Activate(
                    new RunActivationRequest("invocation-1", LifecycleValues.References(), false, TimeSpan.Zero,
                        true, 5, LifecycleValues.Process(1111), null, cut), arranged.Host,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.Refused, tooManySoftFailures.Status);
                Assert.Equal(RefusalExplanation.Invalid, tooManySoftFailures.Refusal);
                Assert.Equal(settlementReads, arranged.Host.SettlementRequests.Count);
                Assert.Empty(arranged.Record.Calls);

                arranged.Time.Advance(TimeSpan.FromSeconds(3));
                long rawAtActivation = arranged.Time.GetTimestamp();
                arranged.Host.Settlement = new SettlementAnswer(SettlementStatus.Settled,
                    SettlementBasis.Discharged, ImmutableArray<SettlementBlocker>.Empty);
                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null));
                RunActivationAnswer activated = arranged.Subject.Activate(request, arranged.Host,
                    CancellationToken.None);

                Assert.Equal(RunActivationStatus.Activated, activated.Status);
                Assert.Equal(FrozenPolicyKind.NoConfiguredCoverage, activated.Policy);
                ExecutionBinding derived = ExecutionIdentity.BindInvocation(LifecycleValues.Root(),
                    "invocation-1");
                Assert.Equal(derived.ExecutionId, activated.Binding.ExecutionId);
                Assert.Equal(derived.ActivationId, activated.Binding.ActivationId);

                ActivationSnapshot appended = Assert.Single(arranged.Record.Activations);
                Assert.Same(appended, arranged.Standing.ReadActivation());
                Assert.Equal(derived.ExecutionId, appended.Binding.ExecutionId);
                Assert.Equal("invocation-1", appended.InvocationId);
                Assert.Equal("run-1", appended.ExternalReferences.Run);
                Assert.Equal(TimeSpan.FromMinutes(20), appended.Settings.ExecutionDuration);
                Assert.False(appended.Settings.DurationOverridden);
                Assert.Equal(4, appended.Settings.SoftFailureMaximum);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use different nonzero raw and persisted time units.
                //◇   Because:    Neither time coordinate can pass by standing in for the other.
                Assert.Equal(arranged.PersistedTickOf(rawAtActivation), appended.Deadline.ArmedMonotonicTick);
                Assert.NotEqual(0L, appended.Deadline.ArmedMonotonicTick);
                Assert.NotEqual(rawAtActivation, appended.Deadline.ArmedMonotonicTick);
                Assert.Equal(LifecycleValues.ClockDomain, appended.Deadline.ClockDomain);
                Assert.Equal(LifecycleValues.ClockDomain, appended.Activated.ClockDomain);
                MonotonicCut liveCut = arranged.Standing.ReadLiveExecutionCut().Value;
                Assert.Equal(rawAtActivation, liveCut.EntryTimestamp);
                Assert.NotEqual(0L, liveCut.EntryTimestamp);
                Assert.Equal(TimeSpan.FromMinutes(20), liveCut.Bound);
                Assert.Equal(TimeSpan.FromMinutes(20), appended.Deadline.Duration);
                Assert.Equal(1, arranged.Cleanup.CaptureStartCalls);
                //◆ BoundInference:
                //◆   From:       The two owned activities after acknowledgement.
                //◆   Warrants:   One deadline on the original remaining duration and one immediate diagnostic wake. An
                //◆               exact retry creates neither again.
                Assert.Equal(2, arranged.Time.TimerCount);
                Assert.Equal(MonotonicCut.ArmInterval(TimeSpan.FromMinutes(20)),
                    arranged.Time.TimerAt(0).DueTime);
                Assert.Equal(TimeSpan.Zero, arranged.Time.TimerAt(1).DueTime);
                Assert.Equal(LifecyclePhase.Admitting, arranged.Standing.ReadPhase());
                Assert.Equal(4242, appended.Host.Pid);
                Assert.Equal(1111, appended.Runner.Pid);

                RunActivationAnswer again = arranged.Subject.Activate(request, arranged.Host,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.Existing, again.Status);
                Assert.Equal(derived.ExecutionId, again.Binding.ExecutionId);
                Assert.Single(arranged.Record.Activations);
                Assert.Equal(2, arranged.Time.TimerCount);
            }
        }

        [Fact]
        public void End_StopsSourcesAndDecidesAnyFailureTailBeforeIntervene_WhileItsAttemptKeepsProgressOut()
        {
            foreach (bool configuredTail in new[] { false, true })
            using (var arranged = new LifecycleUnderTest())
            {
                if (configuredTail) ActivateFailureTail(arranged);
                else
                {
                    Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                    arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                        LifecycleValues.Summary(0, false, 0),
                        LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                }
                int retiredDuringIntervention = -1;
                int browserStopsDuringIntervention = -1;
                int sourceStopsAtIntervention = -1;
                LifecyclePhase phaseAtIntervention = LifecyclePhase.Starting;
                ObservationTime stopAtIntervention = null;
                arranged.Cleanup.BeforeInterveneAnswer = () =>
                {
                    phaseAtIntervention = arranged.Standing.ReadPhase();
                    sourceStopsAtIntervention = arranged.Cleanup.CaptureStopRequests.Count;
                    if (sourceStopsAtIntervention == 1)
                        stopAtIntervention = arranged.Cleanup.CaptureStopRequests[0];
                    arranged.Subject.AdvanceLifecycle();
                    retiredDuringIntervention = arranged.Cleanup.CaptureRetireCalls;
                    browserStopsDuringIntervention = arranged.Cleanup.BrowserRetireCalls;
                };

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-tail",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(0, retiredDuringIntervention);
                Assert.Equal(0, browserStopsDuringIntervention);
                Assert.Equal(1, sourceStopsAtIntervention);
                Assert.Equal(LifecyclePhase.Ending, phaseAtIntervention);
                Assert.NotNull(stopAtIntervention);
                Assert.Equal(arranged.Standing.ReadAdmissionClosure().ReceiptTick, stopAtIntervention.ReceiptTick);
                Assert.Equal(configuredTail, Assert.Single(arranged.Cleanup.FailureTailOffers));
                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.Equal(1, arranged.Cleanup.BrowserRetireCalls);
            }
        }

        [Fact]
        public void End_LeavesBrowserOpenOnlyForPositiveTailStandingThenForcesStopBeforeBrowserRetirement()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                ActivateFailureTail(arranged);
                arranged.Cleanup.CaptureRetirement = CaptureStanding.FinishingFailureTail;
                var request = new EndRequest(arranged.Activation.Binding, "end-tail",
                    arranged.CallerCut(CallerBound), false);
                EndAnswer first = arranged.Subject.End(request, CancellationToken.None);

                Assert.Equal(EndStatus.TerminalReported, first.Status);
                Assert.True(first.ReleaseOwed);
                Assert.Contains(ReleaseBlocker.CaptureOwed, first.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.BrowserOwed, first.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.CleanupNotObserved, first.Blockers);
                Assert.True(Assert.Single(arranged.Cleanup.FailureTailOffers));
                Assert.Equal(0, arranged.Cleanup.BrowserRetireCalls);
                Assert.Equal(0, arranged.Cleanup.ProcessRetireCalls);

                var release = new AwaitReleaseRequest(arranged.Activation.Binding, first.Terminal.Identity,
                    arranged.CallerCut(CallerBound));
                arranged.Lines.StandingOwed = OwedLineFacts.Refused;
                ReleaseAnswer held = arranged.Subject.AwaitRelease(release, CancellationToken.None);
                Assert.Contains(ReleaseBlocker.CaptureOwed, held.Blockers);
                Assert.Contains(ReleaseBlocker.LineFactRefused, held.Blockers);
                Assert.Equal(0, arranged.Cleanup.BrowserRetireCalls);

                arranged.Lines.StandingOwed = OwedLineFacts.None;
                arranged.Cleanup.CaptureRetirement = CaptureStanding.Owed;
                arranged.Subject.AwaitRelease(release, CancellationToken.None);
                Assert.Equal(new[] { true, false }, arranged.Cleanup.FailureTailOffers.ToArray());
                Assert.Equal(1, arranged.Cleanup.BrowserRetireCalls);
                Assert.Equal(2, arranged.Cleanup.StopsBeforeBrowserRetire);
                Assert.Equal(1, arranged.Cleanup.ProcessRetireCalls);
                arranged.Cleanup.CaptureRetirement = CaptureStanding.Retired;
                arranged.Subject.AdvanceLifecycle();
            }
        }

        [Fact]
        public void End_ExpiredCallerCannotOfferAFailureTail() { EndWithoutTail(expired: true); }

        [Fact]
        public void End_WithdrawnCallerCannotOfferAFailureTail() { EndWithoutTail(expired: false); }

        private static void EndWithoutTail(bool expired)
        {
            using (var arranged = new LifecycleUnderTest())
            using (var withdrawal = new CancellationTokenSource())
            {
                ActivateFailureTail(arranged);
                withdrawal.Cancel();
                MonotonicCut cut = arranged.CallerCut(expired ? TimeSpan.Zero : CallerBound);
                int sourceStopsAtIntervention = -1;
                arranged.Cleanup.BeforeInterveneAnswer = () =>
                    sourceStopsAtIntervention = arranged.Cleanup.CaptureStopRequests.Count;
                EndAnswer end = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-tail", cut,
                    false), withdrawal.Token);
                Assert.Equal(expired ? EndStatus.Expired : EndStatus.Cancelled, end.Status);
                Assert.Equal(1, sourceStopsAtIntervention);
                Assert.False(Assert.Single(arranged.Cleanup.FailureTailOffers));
                Assert.DoesNotContain("lifecycle", arranged.Record.Calls);
                arranged.Subject.AdvanceLifecycle();
            }
        }

        [Fact]
        public void End_RequestsBothStopsAndDisablesItsDeadline_WhenEitherStopCollaboratorThrows()
        {
            foreach (bool captureThrows in new[] { false, true })
            using (var arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Cleanup.CaptureStopThrows = captureThrows;
                if (!captureThrows)
                    arranged.Cleanup.BeforeInterveneAnswer = () =>
                        throw new InvalidOperationException("deliberate intervention failure");
                EndAnswer end = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "stop-fault",
                    arranged.CallerCut(TimeSpan.Zero), false), CancellationToken.None);
                Assert.Equal(EndStatus.Expired, end.Status);
                Assert.Single(arranged.Cleanup.CaptureStopRequests);
                Assert.Equal(1, arranged.Cleanup.InterveneCalls);
                Assert.False(arranged.Time.TimerAt(0).Fire());
                Assert.DoesNotContain("lifecycle", arranged.Record.Calls);
                arranged.Cleanup.CaptureStopThrows = false;
            }
        }

        private static void ActivateFailureTail(LifecycleUnderTest arranged)
        {
            var capture = new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, 400000L,
                TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 400, 8, 8000, 100000000L, 0L,
                TimeSpan.FromSeconds(1), 8, TimeSpan.FromMilliseconds(1500));
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current, ImmutableArray<EvidenceObligation>.Empty,
                capture, null, null);
            arranged.Host.Policy = new PolicyResolutionResult(PolicyResolutionStatus.Resolved, "tail-policy", terms,
                InvalidSettingsReason.None);
            Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
            arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                LifecycleValues.Summary(0, false, 0),
                LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 800, BasisKind.Lifecycle, "end"));
        }

        [Fact]
        public void End_UsesTheFirstLocalClosurePointForCapture_WithoutChangingTheLifecycleObservation()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));

                arranged.Host.ClockIsReceiptOnly = true;
                arranged.Time.Advance(TimeSpan.FromMilliseconds(250));
                var lapsed = new MonotonicCut(arranged.Time.GetTimestamp(), TimeSpan.Zero);
                EndAnswer first = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    lapsed, false), CancellationToken.None);
                Assert.Equal(EndStatus.Expired, first.Status);
                ObservationTime closure = arranged.Standing.ReadAdmissionClosure();
                Assert.False(closure.SourceKnown);

                //◆ Invariant:    Frame ingress compares local receipt points against the cutoff independently of UTC.
                var earlierFrame = new ObservationTime(closure.ClockDomain, true, closure.ReceiptTick - 100,
                    closure.ReceiptTick - 100, Disposition.Unavailable, default(DateTimeOffset),
                    default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
                ObservationTime cutoff = Assert.Single(arranged.Cleanup.CaptureStopRequests);
                Assert.Equal(OccurrenceOrder.Before, ObservedOrder.Compare(earlierFrame, cutoff));
                Assert.Equal(closure.ReceiptTick, cutoff.SourceTick);
                Assert.Equal(closure.UtcDisposition, cutoff.UtcDisposition);
                Assert.Equal(closure.UtcBefore, cutoff.UtcBefore);
                Assert.Equal(closure.UtcAfter, cutoff.UtcAfter);
                Assert.Equal(closure.Precision, cutoff.Precision);

                var laterFrame = new ObservationTime(closure.ClockDomain, true, closure.ReceiptTick + 100,
                    closure.ReceiptTick + 100, Disposition.Unavailable, default(DateTimeOffset),
                    default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
                Assert.Equal(OccurrenceOrder.After, ObservedOrder.Compare(laterFrame, cutoff));
                var foreignFrame = new ObservationTime("foreign", true, earlierFrame.SourceTick,
                    earlierFrame.ReceiptTick, Disposition.Unavailable, default(DateTimeOffset),
                    default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
                Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(foreignFrame, cutoff));

                arranged.Time.Advance(TimeSpan.FromSeconds(1));
                EndAnswer second = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(EndStatus.TerminalReported, second.Status);
                Assert.Equal(2, arranged.Cleanup.CaptureStopRequests.Count);
                Assert.Equal(cutoff.SourceTick, arranged.Cleanup.CaptureStopRequests[1].SourceTick);
                Assert.Same(closure, arranged.Standing.ReadAdmissionClosure());

                arranged.Subject.AdvanceLifecycle();
                RunRetireAnswer retired = arranged.Subject.Retire(new RunRetireRequest(
                    arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Retired, retired.Status);
                Assert.NotEmpty(arranged.Cleanup.CaptureRetireCutoffs);
                Assert.All(arranged.Cleanup.CaptureRetireCutoffs, observed =>
                    Assert.Equal(OccurrenceOrder.Before, ObservedOrder.Compare(earlierFrame, observed)));
            }
        }

        [Fact]
        public void End_StopsSourcesBeforeFallibleRecordIoOrCancellation()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 500, BasisKind.Lifecycle, "end"));

                //◆ BoundInference:
                //◆   From:       A caller both lapsed and withdrawn.
                //◆   Warrants:   All stops were requested before record I/O. The caller answer is elapsed-first
                //◆               Expired.
                CancellationTokenSource withdrawn = new CancellationTokenSource();
                withdrawn.Cancel();
                MonotonicCut lapsed = new MonotonicCut(arranged.Time.GetTimestamp(), TimeSpan.Zero);
                EndAnswer expired = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    lapsed, false), withdrawn.Token);

                Assert.Equal(EndStatus.Expired, expired.Status);
                Assert.True(expired.ReleaseOwed);
                Assert.Equal(1, arranged.Cleanup.InterveneCalls);
                Assert.Single(arranged.Cleanup.CaptureStopRequests);
                Assert.Equal(LifecyclePhase.Ending, arranged.Standing.ReadPhase());
                ObservationTime closure = arranged.Standing.ReadAdmissionClosure();
                Assert.NotNull(closure);
                Assert.Equal(closure, arranged.Cleanup.CaptureStopRequests[0]);
                Assert.DoesNotContain("lifecycle", arranged.Record.Calls);
                Assert.DoesNotContain("close", arranged.Record.Calls);

                arranged.Time.Advance(TimeSpan.FromSeconds(5));
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Script successive unavailable writes across ending passes.
                //◇   Because:    The same exact write remains owed when browser retirement is varied independently.
                arranged.Record.Script(FactWriteStatus.Unavailable, FactWriteStatus.Unavailable,
                    FactWriteStatus.Unavailable);
                EndAnswer owed = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(2, arranged.Cleanup.InterveneCalls);
                Assert.Equal(2, arranged.Cleanup.CaptureStopRequests.Count);
                Assert.Equal(closure, arranged.Standing.ReadAdmissionClosure());
                Assert.Equal(closure, arranged.Cleanup.CaptureStopRequests[1]);
                Assert.Equal(EndStatus.Owed, owed.Status);
                Assert.Null(owed.Terminal);
                Assert.Contains(ReleaseBlocker.TerminalOwed, owed.Blockers);
                Assert.NotNull(arranged.Standing.ReadPendingCommit());

                //◆ BoundInference:
                //◆   From:       A retained writer with a healthy retired browser and empty ledger.
                //◆   Warrants:   Writer debt, without an unobserved browser blocker.
                Assert.Equal(BrowserRetireStatus.Retired, arranged.Cleanup.BrowserRetirement);
                Assert.Empty(arranged.Cleanup.Losses);
                Assert.Contains(ReleaseBlocker.WritersOwed, owed.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.BrowserOwed, owed.Blockers);

                arranged.Cleanup.CaptureStopThrows = true;
                arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(3, arranged.Cleanup.InterveneCalls);
                Assert.Equal(3, arranged.Cleanup.CaptureStopRequests.Count);

                //◆ BoundInference:
                //◆   From:       A retained writer with an independently owed browser join.
                //◆   Warrants:   Both blockers remain visible.
                arranged.Cleanup.CaptureStopThrows = false;
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Owed;
                EndAnswer twin = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Contains(ReleaseBlocker.WritersOwed, twin.Blockers);
                Assert.Contains(ReleaseBlocker.BrowserOwed, twin.Blockers);
                Assert.NotNull(arranged.Standing.ReadPendingCommit());

                //◆ BoundInference:
                //◆   From:       After the exact write is acknowledged.
                //◆   Warrants:   The actual ledger is drained before sealing. An unavailable attribution remains a
                //◆               separate boundary debt.
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Retired;
                arranged.Cleanup.Losses.Add(LifecycleValues.Loss(1, BrowserLossKind.ControlDisconnected, 5301,
                    1400, "session-1", 1));
                arranged.Lines.AttributionThrowsForSequence = 1L;
                Assert.Equal(FactWriteStatus.Committed, arranged.Subject.SettlePendingCommandWrite(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Null(arranged.Standing.ReadPendingCommit());

                ReleaseAnswer boundaryGated = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Owed, boundaryGated.Status);
                Assert.Contains(ReleaseBlocker.BrowserOwed, boundaryGated.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.WritersOwed, boundaryGated.Blockers);
                Assert.Equal(0L, arranged.Standing.ReadBoundaryCursor());
                Assert.NotEqual(LifecyclePhase.Released, arranged.Standing.ReadPhase());

                arranged.Lines.AttributionThrowsForSequence = 0L;
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
                Assert.Equal(1L, arranged.Standing.ReadBoundaryCursor());
                Assert.NotNull(FindBoundary(arranged, 5301));
            }
        }

        //◆ BoundInference:
        //◆   From:       Controlled owned wake delivery after a scripted cleanup hold.
        //◆   Warrants:   Foreground release progresses without another caller once the hold is removed.
        //◆   LeavesOpen: Native elapsed progress or media completion.
        [Fact]
        public void LifecycleProgress_RetriesOwedCleanupWithoutFurtherCallerTraffic()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);

                CommandAdmission admission = LifecycleValues.Admission("line-1", 1, 100,
                    EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText);
                CommandObservations observations = LifecycleValues.Observations("provider-1", 140,
                    LifecycleValues.Session("session-1", 1), true);
                arranged.Outcomes.Script(
                    LifecycleValues.Decision(ContinuationKind.Continue, LifecycleValues.Summary(0, false, 0),
                        null),
                    LifecycleValues.Decision(ContinuationKind.Continue, LifecycleValues.Summary(0, false, 0),
                        null));
                arranged.Lines.StandingAnswer = new LineAnswer(LineStatus.Passed, "line passed",
                    ContinuationKind.Continue, null, TerminalPersistence.NotApplicable);
                arranged.Lines.Submit = (sink, executionCut) =>
                {
                    sink.Admit(admission, executionCut, CancellationToken.None);
                    sink.RecordResult(admission.Reference, null,
                        LifecycleValues.Result(ObjectiveResultKind.Succeeded, observations), executionCut,
                        CancellationToken.None);
                };

                LineAnswer ran = arranged.Subject.Execute(new ExecuteRequest(arranged.Activation.Binding,
                    "request-1", LifecycleValues.Line("line-1", "target-1")), CancellationToken.None);

                Assert.Equal(LineStatus.Passed, ran.Status);
                Assert.Equal(ContinuationKind.Continue, ran.Continuation);
                Assert.Single(arranged.Record.Admitted);
                Assert.Single(arranged.Record.Results);
                Assert.Null(arranged.Standing.ReadPendingCommit());
                Assert.Null(arranged.Standing.ReadAcceptedTerminal());

                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 1, 700, BasisKind.Lifecycle, "end"));
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Owed;

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.NotNull(ended.Terminal);
                Assert.True(ended.ReleaseOwed);
                Assert.Contains(ReleaseBlocker.BrowserOwed, ended.Blockers);
                Assert.NotEqual(LifecyclePhase.Released, arranged.Standing.ReadPhase());

                Assert.Empty(arranged.Record.Handoffs);
                Assert.Empty(arranged.Record.Closures);
                Assert.Equal(0, arranged.Record.CloseCalls);
                int browserCallsAfterEnd = arranged.Cleanup.BrowserRetireCalls;
                Assert.True(arranged.Time.TimerCount > 0);

                int wakes = arranged.Time.FireEnabledTimers();
                Assert.True(wakes > 0);
                Assert.True(arranged.Cleanup.BrowserRetireCalls > browserCallsAfterEnd);
                Assert.NotEqual(LifecyclePhase.Released, arranged.Standing.ReadPhase());

                //◆ BoundInference:
                //◆   From:       An unchanged pass with healthy empty diagnostics.
                //◆   Warrants:   A completed read without progress.
                LifecycleAdvanceAnswer stuck = arranged.Subject.AdvanceLifecycle();
                Assert.False(stuck.Progressed);
                Assert.False(stuck.Released);
                LifecycleAdvanceAnswer stillStuck = arranged.Subject.AdvanceLifecycle();
                Assert.False(stillStuck.Progressed);
                Assert.False(stillStuck.Released);

                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Retired;
                arranged.Time.FireEnabledTimers();

                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
                //◆ BoundInference:
                //◆   From:       The released phase and the recorded calls.
                //◆   Warrants:   One recording closure, handoff, close and kick. The handoff names the accepted
                //◆               terminal. The unconfigured activation leaves the kick’s idle bound absent.
                Assert.Single(arranged.Record.Closures);
                Assert.Single(arranged.Record.Handoffs);
                Assert.Equal(1, arranged.Record.CloseCalls);
                Assert.Equal(1, arranged.Host.KickCalls);
                Assert.Equal(FrozenPolicyKind.NoConfiguredCoverage, arranged.Activation.Policy.Kind);
                Assert.Null(arranged.Host.Kicked.WorkerIdleBound);
                Assert.Equal(ObservedEffect.Observed, arranged.Record.Handoffs[0].ForegroundCleanup);
                Assert.Equal(arranged.Standing.ReadAcceptedTerminal().Basis.FactId,
                    arranged.Record.Handoffs[0].Terminal.FactId);

                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
            }
        }

        //◆ BoundInference:
        //◆   From:       Retire on a live acknowledged execution, then its original deadline wake.
        //◆   Warrants:   The first join request preserves both owned activities. The lapse drives the original ending
        //◆               and release before retirement can complete.
        [Fact]
        public void Retire_KeepsTheOriginalDeadlineAndProgress_UntilTheLapseReleasesTheExecutionItself()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                Assert.True(arranged.Standing.IsActivationAcknowledged());
                Assert.True(arranged.Time.TimerCount > 0);
                Assert.Null(arranged.Standing.ReadAcceptedTerminal());

                RunRetireAnswer early = arranged.Subject.Retire(new RunRetireRequest(
                    arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Owed, early.Status);
                using (var withdrawal = new CancellationTokenSource())
                {
                    withdrawal.Cancel();
                    RunRetireAnswer stopped = arranged.Subject.Retire(
                        new RunRetireRequest(arranged.CallerCut(TimeSpan.Zero)), withdrawal.Token);
                    Assert.Equal(RunRetireStatus.Owed, stopped.Status);
                }
                Assert.False(arranged.Time.AllTimersDisposed());
                Assert.Equal(0, arranged.Cleanup.CaptureRetireCalls);
                Assert.Equal(0, arranged.Cleanup.BrowserRetireCalls);
                Assert.Equal(0, arranged.Cleanup.ProcessRetireCalls);
                Assert.Equal(0, arranged.Record.CloseCalls);
                Assert.Empty(arranged.Record.Handoffs);
                Assert.Empty(arranged.Record.Closures);
                Assert.NotEqual(LifecyclePhase.Released, arranged.Standing.ReadPhase());

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use a bounded series of controlled sweeps.
                //◇   Because:    One sweep can deliver both enabled wakes, so the case need not assume which
                //◇               intermediate phase each sweep exposes.
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Interrupted, 0, 700, BasisKind.Lifecycle, "lapse"));
                MonotonicCut original = arranged.ExecutionCut();
                arranged.Time.Advance(original.Bound + TimeSpan.FromSeconds(1));
                Assert.True(arranged.Time.FireEnabledTimers() > 0);
                arranged.Time.FireEnabledTimers();
                arranged.Time.FireEnabledTimers();

                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
                Assert.NotNull(arranged.Standing.ReadAcceptedTerminal());
                Assert.Single(arranged.Record.Handoffs);
                Assert.Single(arranged.Record.Closures);
                Assert.Contains(arranged.Record.Lifecycles, s => s.Fact.Kind == LifecycleFactKind.Deadline);
                Assert.DoesNotContain(arranged.Record.Lifecycles,
                    s => s.Fact.Kind == LifecycleFactKind.NormalEnd);
                Assert.Equal(original.EntryTimestamp, arranged.ExecutionCut().EntryTimestamp);
                Assert.Equal(original.Bound, arranged.ExecutionCut().Bound);

                RunRetireAnswer joined = arranged.Subject.Retire(new RunRetireRequest(
                    arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Retired, joined.Status);
                Assert.True(arranged.Time.AllTimersDisposed());
                Assert.True(arranged.Cleanup.CaptureRetireCalls > 0);
                Assert.True(arranged.Cleanup.BrowserRetireCalls > 0);
                Assert.True(arranged.Cleanup.ProcessRetireCalls > 0);
            }
        }

        //◆ BoundInference:
        //◆   From:       A failed timer arming followed by recovered timer support.
        //◆   Warrants:   That activation refuses without durability, re-arming or stranding its retirement. A separate
        //◆               healthy startup still activates.
        [Fact]
        public void Activate_AnswersUnavailableAndRetiresPromptly_WhenTheDeadlineCannotBeArmed()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.Time.CreateTimerThrows = true;

                RunActivationAnswer answered = arranged.Activate(null);

                Assert.Equal(RunActivationStatus.Unavailable, answered.Status);
                Assert.False(arranged.Standing.IsActivationAcknowledged());
                Assert.Equal(0, arranged.Cleanup.CaptureStartCalls);
                Assert.Empty(arranged.Record.Activations);
                Assert.Equal(0, arranged.Time.TimerCount);
                MonotonicCut proposed = arranged.ExecutionCut();

                RunActivationAnswer retried = arranged.Activate(null);
                Assert.Equal(RunActivationStatus.Unavailable, retried.Status);
                Assert.False(arranged.Standing.IsActivationAcknowledged());
                Assert.Equal(0, arranged.Cleanup.CaptureStartCalls);
                Assert.Empty(arranged.Record.Activations);
                Assert.Equal(0, arranged.Time.TimerCount);

                arranged.Time.CreateTimerThrows = false;
                RunActivationAnswer healthyRetry = arranged.Activate(null);
                Assert.Equal(RunActivationStatus.Unavailable, healthyRetry.Status);
                Assert.False(arranged.Standing.IsActivationAcknowledged());
                Assert.Equal(0, arranged.Cleanup.CaptureStartCalls);
                Assert.Empty(arranged.Record.Activations);
                Assert.Equal(0, arranged.Time.TimerCount);
                Assert.Equal(proposed.EntryTimestamp, arranged.ExecutionCut().EntryTimestamp);
                Assert.Equal(proposed.Bound, arranged.ExecutionCut().Bound);

                RunRetireAnswer retired = arranged.Subject.Retire(new RunRetireRequest(
                    arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Retired, retired.Status);
                Assert.Equal(1, arranged.Cleanup.CaptureRetireCalls);
                Assert.Equal(1, arranged.Cleanup.BrowserRetireCalls);
                Assert.Equal(1, arranged.Cleanup.ProcessRetireCalls);
                Assert.Equal(1, arranged.Record.CloseCalls);
            }

            using (LifecycleUnderTest healthy = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, healthy.Activate(null).Status);
                Assert.True(healthy.Standing.IsActivationAcknowledged());
                Assert.True(healthy.Time.TimerCount > 0);
                Assert.Single(healthy.Record.Activations);
            }
        }

        //◆ BoundInference:
        //◆   From:       Refused and unknown activation append replies.
        //◆   Warrants:   Retirement of the unused course without an invented terminal or handoff. An unknown append can
        //◆               have landed, unlike a refused one.
        [Fact]
        public void Retire_ClosesAnUnacknowledgedProposalPromptly_WhenTheActivationAppendWasRefusedOrUnknown()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.Record.Script(FactWriteStatus.Refused);
                RunActivationAnswer refused = arranged.Activate(null);
                Assert.Equal(RunActivationStatus.Refused, refused.Status);
                Assert.False(arranged.Standing.IsActivationAcknowledged());
                Assert.Equal(0, arranged.Cleanup.CaptureStartCalls);
                Assert.Empty(arranged.Record.Handoffs);
                Assert.Null(arranged.Standing.ReadAcceptedTerminal());

                RunRetireAnswer retired = arranged.Subject.Retire(new RunRetireRequest(
                    arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Retired, retired.Status);
                Assert.True(arranged.Time.AllTimersDisposed());
                Assert.Equal(1, arranged.Cleanup.CaptureRetireCalls);
                Assert.Equal(1, arranged.Record.CloseCalls);
                Assert.Null(arranged.Standing.ReadAcceptedTerminal());
                Assert.Empty(arranged.Record.Handoffs);
                Assert.Empty(arranged.Record.Closures);

                using (LifecycleUnderTest unknown = new LifecycleUnderTest())
                {
                    unknown.Record.Script(FactWriteStatus.Uncertain);
                    RunActivationAnswer uncertain = unknown.Activate(null);
                    Assert.Equal(RunActivationStatus.Uncertain, uncertain.Status);
                    Assert.False(unknown.Standing.IsActivationAcknowledged());
                    Assert.Equal(0, unknown.Cleanup.CaptureStartCalls);
                    RunRetireAnswer closed = unknown.Subject.Retire(new RunRetireRequest(
                        unknown.CallerCut(CallerBound)), CancellationToken.None);
                    Assert.Equal(RunRetireStatus.Retired, closed.Status);
                    Assert.Null(unknown.Standing.ReadAcceptedTerminal());
                    Assert.Empty(unknown.Record.Handoffs);
                }
            }
        }

        [Fact]
        public void Retire_LeavesTheDeadlineOwnedWhileActivationAppendIsActing()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                RunRetireAnswer during = null;
                arranged.Record.DuringActivationAppend = () =>
                {
                    during = arranged.Subject.Retire(new RunRetireRequest(arranged.CallerCut(CallerBound)),
                        CancellationToken.None);
                };

                RunActivationAnswer activation = arranged.Activate(null);

                Assert.NotNull(during);
                Assert.Equal(RunRetireStatus.Owed, during.Status);
                Assert.False(arranged.Time.AllTimersDisposed());
                Assert.Equal(0, arranged.Record.CloseCalls);
                Assert.Equal(RunActivationStatus.Activated, activation.Status);
                Assert.Equal(1, arranged.Cleanup.CaptureStartCalls);
            }
        }

        [Fact]
        public void DeadlineRetire_ClosesAdmissionAndKeepsAnActingCallbackOwed_WhenLapseAndWithdrawalCoincide()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            using (var withdrawal = new CancellationTokenSource())
            {
                TimeSpan bound = TimeSpan.FromSeconds(1);
                arranged.SeedActivation(bound, 4, false);
                MonotonicCut retirement = arranged.CallerCut(bound);
                withdrawal.Cancel();

                arranged.Deadline.Arm(arranged.ExecutionCut(), () =>
                {
                    RunRetireAnswer direct = arranged.Deadline.Retire(retirement, withdrawal.Token);
                    Assert.True(arranged.Time.TimerAt(0).Disposed);
                    Assert.False(arranged.Time.TimerAt(0).Fire());
                    Assert.Equal(1, arranged.Time.DisposeCount());
                    Assert.Equal(RunRetireStatus.Owed, arranged.Subject.Retire(
                        new RunRetireRequest(retirement), withdrawal.Token).Status);
                    Assert.Equal(1, arranged.Record.CloseCalls);
                    Assert.Equal(RunRetireStatus.Cancelled,
                        arranged.Deadline.Retire(arranged.CallerCut(bound), withdrawal.Token).Status);
                    Assert.Equal(RunRetireStatus.Owed, direct.Status);
                });

                arranged.Time.Advance(bound);
                Assert.True(arranged.Time.TimerAt(0).Fire());
                Assert.Equal(RunRetireStatus.Retired, arranged.Deadline.Retire(retirement, withdrawal.Token).Status);
                Assert.Equal(RunRetireStatus.Retired, arranged.Subject.Retire(
                    new RunRetireRequest(arranged.CallerCut(CallerBound)), CancellationToken.None).Status);
                Assert.Equal(1, arranged.Time.DisposeCount());
            }
        }

        //◆ BoundInference:
        //◆   From:       Early, delayed and withheld deadline wakes and the End control.
        //◆   Warrants:   Expiry follows the original elapsed cut and cannot be restamped. The lifecycle offers the
        //◆               observed cause and the outcome rule elects the outcome.
        [Fact]
        public void Deadline_KeepsOriginalCutWithDelayedOrUndeliveredWake()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                int lapses = 0;
                MonotonicCut executionCut = new MonotonicCut(arranged.Time.GetTimestamp(),
                    TimeSpan.FromSeconds(10));
                arranged.Deadline.Arm(executionCut, () => lapses++);

                arranged.Time.Advance(TimeSpan.FromSeconds(4));
                Assert.Equal(1, arranged.Time.FireEnabledTimers());
                Assert.Equal(0, lapses);

                arranged.Deadline.Arm(new MonotonicCut(arranged.Time.GetTimestamp(), TimeSpan.FromHours(1)),
                    () => lapses += 100);
                Assert.Equal(1, arranged.Time.TimerCount);

                arranged.Time.Advance(TimeSpan.FromSeconds(7));
                arranged.Time.FireEnabledTimers();
                Assert.Equal(1, lapses);
                arranged.Time.FireEnabledTimers();
                Assert.Equal(1, lapses);

                //◆ Invariant:    Stop disables wakes without disposing the deadline's owned timer.
                arranged.Deadline.RequestStop();
                Assert.False(arranged.Time.AllTimersDisposed());
                Assert.Equal(0, arranged.Time.FireEnabledTimers());
                Assert.Equal(RunRetireStatus.Retired,
                    arranged.Deadline.Retire(arranged.CallerCut(CallerBound), CancellationToken.None).Status);
                Assert.True(arranged.Time.AllTimersDisposed());
            }

            using (LifecycleUnderTest undelivered = new LifecycleUnderTest())
            {
                undelivered.SeedActivation(TimeSpan.FromSeconds(1), 4);
                undelivered.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 900, BasisKind.Lifecycle, "deadline"));
                undelivered.Time.Advance(TimeSpan.FromSeconds(3));

                EndAnswer ended = undelivered.Subject.End(new EndRequest(undelivered.Activation.Binding, "end-1",
                    undelivered.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                LifecycleSubmission submitted = Assert.Single(undelivered.Record.Lifecycles);
                Assert.Equal(LifecycleFactKind.Deadline, submitted.Fact.Kind);
                Assert.Equal(LifecycleFactKind.Deadline,
                    undelivered.Standing.ReadEndingCause().Kind);
                ProposalCall proposed = undelivered.EndingProposal();
                Assert.NotNull(proposed);
                Assert.Equal(LifecycleFactKind.Deadline, proposed.PendingLifecycle.Kind);
                Assert.Null(proposed.PendingCommand);
            }

            using (LifecycleUnderTest beforeDeadline = new LifecycleUnderTest())
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     End another course while its original cut is live.
                //◇   Because:    The control distinguishes elapsed-first deadline election from always electing
                //◇               timeout.
                beforeDeadline.SeedActivation(ExecutionDuration, 4);
                beforeDeadline.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 950, BasisKind.Lifecycle, "end"));
                beforeDeadline.Time.Advance(TimeSpan.FromSeconds(3));

                beforeDeadline.Subject.End(new EndRequest(beforeDeadline.Activation.Binding, "end-1",
                    beforeDeadline.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(LifecycleFactKind.NormalEnd,
                    Assert.Single(beforeDeadline.Record.Lifecycles).Fact.Kind);
            }
        }

        //◆ BoundInference:
        //◆   From:       Separate scripted owed cleanup answers after disposal of both owned timers.
        //◆   Warrants:   A stop, disposed timer or timed join cannot establish participant retirement or record close.
        //◆   LeavesOpen: Physical native completion or Commands exclusion release.
        [Fact]
        public void Retire_DoesNotClaimUnjoinedBrowserCaptureOrRecordWorkEnded()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4, false);
                arranged.Cleanup.CaptureRetirement = CaptureStanding.Owed;
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Owed;
                arranged.Cleanup.ProcessRetirement = RetireOwnedStatus.Owed;
                arranged.Record.CommandsClosed = false;
                arranged.Deadline.Arm(arranged.ExecutionCut(), () => { });
                arranged.Progress.RequestAdvance(arranged.Subject);
                Assert.Equal(2, arranged.Time.TimerCount);

                RunRetireAnswer owed = arranged.Subject.Retire(
                    new RunRetireRequest(arranged.CallerCut(CallerBound)), CancellationToken.None);

                Assert.Equal(RunRetireStatus.Owed, owed.Status);
                Assert.Equal(1, arranged.Cleanup.CaptureRetireCalls);
                Assert.Equal(1, arranged.Cleanup.BrowserRetireCalls);
                Assert.Equal(1, arranged.Cleanup.ProcessRetireCalls);
                Assert.Equal(1, arranged.Record.CloseCalls);

                Assert.True(arranged.Time.AllTimersDisposed());
                Assert.Equal(2, arranged.Time.DisposeCount());

                arranged.Cleanup.CaptureRetirement = CaptureStanding.Retired;
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Retired;
                arranged.Cleanup.ProcessRetirement = RetireOwnedStatus.Retired;
                arranged.Record.CommandsClosed = true;

                RunRetireAnswer retired = arranged.Subject.Retire(
                    new RunRetireRequest(arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Retired, retired.Status);

                int disposals = arranged.Time.DisposeCount();
                arranged.Subject.Retire(new RunRetireRequest(arranged.CallerCut(CallerBound)),
                    CancellationToken.None);
                Assert.Equal(disposals, arranged.Time.DisposeCount());
            }
        }

        //◆ BoundInference:
        //◆   From:       A reached catch with known and unestablished clock readings.
        //◆   Warrants:   The original category, phase and step, using catch time when established, with no outcome
        //◆               change.
        [Fact]
        public void Fault_ReportsActualCatchTimeAndUnknownReadingWithoutNewOutcome()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 400, BasisKind.Lifecycle, "end"));
                arranged.Cleanup.BrowserRetireThrows = true;
                arranged.Time.Advance(TimeSpan.FromSeconds(11));

                EndAnswer faulted = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(1, arranged.Cleanup.BrowserRetireCalls);
                Assert.Contains(ReleaseBlocker.LifecycleFault, faulted.Blockers);
                Assert.Contains(ReleaseBlocker.BrowserOwed, faulted.Blockers);
                Assert.Equal(0, arranged.Record.CloseCalls);
                LifecycleFaultObservation observed = faulted.LastFault;
                Assert.NotNull(observed);
                Assert.Equal(LifecycleFaultCategory.InvalidOperation, observed.Category);
                Assert.Equal(LifecycleFaultPhase.Ending, observed.Phase);
                Assert.Equal(LifecycleFaultStep.Cleanup, observed.Step);
                Assert.NotNull(observed.Observed);
                //◆ Invariant:    The catch's persisted timestamp differs from the raw clock units.
                Assert.Equal(arranged.PersistedTickOf(arranged.Time.GetTimestamp()), observed.Observed.SourceTick);
                Assert.NotEqual(arranged.Time.GetTimestamp(), observed.Observed.SourceTick);

                TerminalSnapshot afterFault = arranged.Standing.ReadAcceptedTerminal();
                Assert.NotNull(afterFault);
                Assert.Equal(TerminalOutcome.Succeeded, afterFault.Outcome);

                arranged.Time.Advance(TimeSpan.FromSeconds(7));
                arranged.Host.ClockUnavailable = true;
                ReleaseAnswer unknownTime = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);

                Assert.Equal(ReleaseStatus.Owed, unknownTime.Status);
                Assert.NotNull(unknownTime.LastFault);
                Assert.Equal(LifecycleFaultCategory.InvalidOperation, unknownTime.LastFault.Category);
                Assert.Null(unknownTime.LastFault.Observed);
                Assert.Equal(TerminalOutcome.Succeeded, arranged.Standing.ReadAcceptedTerminal().Outcome);
            }
        }

        //◆ BoundInference:
        //◆   From:       Exact pending command writes through multiple acknowledgement standings.
        //◆   Warrants:   The accepted summary installs once for the same accepted payload and frozen decision. A fresh
        //◆               wait cut cannot change observations.
        [Fact]
        public void Record_UpdatesDecisionAndConstantSummaryOnlyAfterTheSameAcceptedAppend()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                CommandAdmission admission = LifecycleValues.Admission("line-1", 1, 100,
                    EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText);
                MonotonicCut first = arranged.CallerCut(CallerBound);

                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null));
                CommandWriteAnswer admitted = arranged.Subject.Admit(admission, first, CancellationToken.None);

                Assert.Equal(FactWriteStatus.Committed, admitted.Write.Status);
                Assert.NotNull(admitted.Command);
                Assert.Null(arranged.Standing.ReadPendingCommit());
                ProposalCall admissionProposal = Assert.Single(arranged.Outcomes.Proposals);
                Assert.Null(admissionProposal.Facts.PriorCommand);
                Assert.Equal(CommandStage.Admitted, admissionProposal.PendingCommand.Stage);
                Assert.Equal(EffectiveClassification.ContinuationPermitted,
                    admissionProposal.PendingCommand.Classification);
                Assert.Equal(CommandIntent.EnterText, admissionProposal.PendingCommand.Intent);
                Assert.Equal(4, admissionProposal.Facts.SoftFailureMaximum);

                CommandObservations observations = LifecycleValues.Observations("provider-1", 180,
                    LifecycleValues.Session("session-1", 1), true);
                ObjectiveResult failed = LifecycleValues.Result(ObjectiveResultKind.Failed, observations);
                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(1, true, 0), null));
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Withhold acknowledgement on the original and two re-drives.
                //◇   Because:    Later work must still be blocked before the fourth answer accepts.
                arranged.Record.Script(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain,
                    FactWriteStatus.Expired);

                CommandWriteAnswer uncertain = arranged.Subject.RecordResult(admission.Reference, null, failed,
                    first, CancellationToken.None);

                Assert.Equal(FactWriteStatus.Uncertain, uncertain.Write.Status);
                PendingCommandCommit retained = arranged.Standing.ReadPendingCommit();
                Assert.NotNull(retained);
                Assert.Equal(PendingCommandKind.Result, retained.Kind);
                Assert.Same(failed, retained.Result);
                Assert.Equal(0, arranged.Standing.ReadCommandSummary().SoftFailureCount);
                Assert.False(arranged.Standing.ReadCommandSummary().SupportedFailure);
                Assert.Equal(2, arranged.Outcomes.Proposals.Count);
                ResultSubmission firstSubmission = arranged.Record.Results[0];
                Assert.Null(firstSubmission.AttemptId);
                Assert.Equal(ContinuationKind.Continue, firstSubmission.Continuation);
                Assert.Equal(1, firstSubmission.SoftFailureCount);
                Assert.Same(observations, firstSubmission.Result.Observations);

                CommandAdmission later = LifecycleValues.Admission("line-2", 2, 200,
                    EffectiveClassification.Blocking, CommandIntent.ActivateTarget);
                CommandWriteAnswer blocked = arranged.Subject.Admit(later, first, CancellationToken.None);
                Assert.Equal(FactWriteStatus.Uncertain, blocked.Write.Status);
                Assert.Single(arranged.Record.Admitted);
                Assert.Equal(2, arranged.Outcomes.Proposals.Count);
                Assert.Equal(2, arranged.Record.Results.Count);
                AssertSamePayload(firstSubmission, arranged.Record.Results[1]);

                arranged.Time.Advance(TimeSpan.FromSeconds(2));
                MonotonicCut second = arranged.CallerCut(TimeSpan.FromSeconds(10));
                FactWriteStatus expired = arranged.Subject.SettlePendingCommandWrite(second,
                    CancellationToken.None);

                Assert.Equal(FactWriteStatus.Expired, expired);
                Assert.Same(retained, arranged.Standing.ReadPendingCommit());
                Assert.Equal(2, arranged.Outcomes.Proposals.Count);
                Assert.Equal(3, arranged.Record.Results.Count);
                AssertSamePayload(firstSubmission, arranged.Record.Results[2]);
                Assert.NotEqual(firstSubmission.Cut.EntryTimestamp, arranged.Record.Results[2].Cut.EntryTimestamp);
                Assert.Equal(0, arranged.Standing.ReadCommandSummary().SoftFailureCount);

                arranged.Time.Advance(TimeSpan.FromSeconds(3));
                MonotonicCut third = arranged.CallerCut(TimeSpan.FromSeconds(10));
                FactWriteStatus acknowledged = arranged.Subject.SettlePendingCommandWrite(third,
                    CancellationToken.None);

                Assert.Equal(FactWriteStatus.Committed, acknowledged);
                Assert.Null(arranged.Standing.ReadPendingCommit());
                Assert.Equal(1, arranged.Standing.ReadCommandSummary().SoftFailureCount);
                Assert.True(arranged.Standing.ReadCommandSummary().SupportedFailure);
                Assert.Equal(2, arranged.Outcomes.Proposals.Count);
                Assert.Equal(4, arranged.Record.Results.Count);
                AssertSamePayload(firstSubmission, arranged.Record.Results[3]);

                Assert.Equal(new[] { "admit", "result", "result", "result", "result" },
                    arranged.Record.Calls.ToArray());

                //◆ Invariant:    Only that command's own accepted state reaches the next proposal as PriorCommand.
                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(1, true, 1), null));
                arranged.Subject.RecordUncertainty(admission.Reference, null,
                    UncertaintyKind.CompletionUnobserved, observations, third, CancellationToken.None);

                ProposalCall followUp = arranged.Outcomes.Proposals[2];
                Assert.NotNull(followUp.Facts.PriorCommand);
                Assert.Equal("line-1", followUp.Facts.PriorCommand.Command.AdmissionId);
                Assert.Equal(CommandStage.Completed, followUp.Facts.PriorCommand.Stage);
                Assert.Equal(1, followUp.Facts.Commands.SoftFailureCount);
                Assert.Equal(1L, followUp.Facts.AdmittedThroughSequence);
            }
        }

        //◆ BoundInference:
        //◆   From:       A current terminal beside an originally continuing line answer.
        //◆   Warrants:   Only returned control changes to Stop. The cached payload and accepted append stay unchanged.
        [Fact]
        public void Execute_ReturnsCurrentTerminalStopWithoutRewritingOriginalPendingDecision()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                CommandAdmission admission = LifecycleValues.Admission("line-1", 1, 100,
                    EffectiveClassification.Blocking, CommandIntent.ActivateTarget);
                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null));
                arranged.Subject.Admit(admission, arranged.CallerCut(CallerBound), CancellationToken.None);

                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, true, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 1, 300, BasisKind.Command, "line-1")));
                arranged.Subject.RecordResult(admission.Reference, "attempt-1",
                    LifecycleValues.Result(ObjectiveResultKind.Failed, LifecycleValues.Observations("provider-1",
                        300, LifecycleValues.Session("session-1", 1), true)),
                    arranged.CallerCut(CallerBound), CancellationToken.None);

                TerminalSnapshot accepted = arranged.Standing.ReadAcceptedTerminal();
                Assert.NotNull(accepted);
                Assert.Equal(TerminalOutcome.Failed, accepted.Outcome);
                CommandOutcomeSummary installed = arranged.Standing.ReadCommandSummary();
                int appends = arranged.Record.Calls.Count;
                int proposals = arranged.Outcomes.Proposals.Count;

                arranged.Lines.StandingAnswer = new LineAnswer(LineStatus.Passed, "line answer",
                    ContinuationKind.Continue, null, TerminalPersistence.NotApplicable, "accepted read");
                var read = new AuthoredLine("line-2", 7, "ObserveValue", CommandIntent.ObserveValue,
                    WaitIntent.NotAWait, TimeSpan.FromSeconds(10), "target-2", "text",
                    ImmutableArray<string>.Empty, "group-1", "page-1", ImmutableArray<string>.Empty, null,
                    new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty));
                LineAnswer presented = arranged.Subject.Execute(new ExecuteRequest(arranged.Activation.Binding,
                    "request-2", read), CancellationToken.None);

                Assert.Equal(LineStatus.Passed, presented.Status);
                Assert.Equal("line answer", presented.Message);
                Assert.Equal("accepted read", presented.ObservedValue);
                Assert.Equal("accepted read", arranged.Lines.StandingAnswer.ObservedValue);
                Assert.Equal(ContinuationKind.Stop, presented.Continuation);
                Assert.Same(accepted, presented.Terminal);
                Assert.Equal(TerminalPersistence.Durable, presented.Persistence);

                Assert.Equal(appends, arranged.Record.Calls.Count);
                Assert.Equal(proposals, arranged.Outcomes.Proposals.Count);
                Assert.Same(installed, arranged.Standing.ReadCommandSummary());
                Assert.Null(arranged.Standing.ReadPendingCommit());
                Assert.Single(arranged.Lines.Runs);
            }
        }

        //◆ BoundInference:
        //◆   From:       Foreign binding and exact unchanged request at the line port.
        //◆   Warrants:   This unit's binding refusal and full request forwarding.
        //◆   LeavesOpen: Changed authored-payload rejection, owned by the authored-line unit.
        [Fact]
        public void Execute_ReAskRequiresOriginalBindingAndFullAuthoredLine()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Lines.StandingAnswer = new LineAnswer(LineStatus.Passed, null, ContinuationKind.Continue,
                    null, TerminalPersistence.NotApplicable);

                ExecutionBinding foreign = new ExecutionBinding(LifecycleValues.Root(), "exec-other",
                    LifecycleValues.ActivationId);
                LineAnswer refused = arranged.Subject.Execute(new ExecuteRequest(foreign, "request-1",
                    LifecycleValues.Line("line-1", "target-1")), CancellationToken.None);

                Assert.Equal(LineStatus.Refused, refused.Status);
                Assert.Equal(ContinuationKind.Stop, refused.Continuation);
                Assert.Empty(arranged.Lines.Runs);
                Assert.Empty(arranged.Outcomes.Proposals);
                Assert.Empty(arranged.Record.Calls);

                Assert.Equal(LineStatus.Refused, arranged.Subject.Execute(new ExecuteRequest(
                    new ExecutionBinding(LifecycleValues.Root(), LifecycleValues.ExecutionId, "activation-other"),
                    "request-1", LifecycleValues.Line("line-1", "target-1")), CancellationToken.None).Status);
                Assert.Empty(arranged.Lines.Runs);

                AuthoredLine line = LifecycleValues.Line("line-1", "target-1");
                arranged.Subject.Execute(new ExecuteRequest(arranged.Activation.Binding, "request-1", line),
                    CancellationToken.None);

                RunCall ran = Assert.Single(arranged.Lines.Runs);
                Assert.Equal("request-1", ran.RequestId);
                Assert.Same(line, ran.Line);
                Assert.Equal(arranged.ExecutionCut().EntryTimestamp, ran.ExecutionCut.EntryTimestamp);
                Assert.Equal(arranged.ExecutionCut().Bound, ran.ExecutionCut.Bound);
                Assert.NotNull(ran.Arrival);

                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 600, BasisKind.Lifecycle, "end"));
                arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                LineAnswer afterClosure = arranged.Subject.Execute(new ExecuteRequest(arranged.Activation.Binding,
                    "request-2", LifecycleValues.Line("line-2", "target-2")), CancellationToken.None);
                Assert.Equal(LineStatus.Terminal, afterClosure.Status);
                Assert.Equal(ContinuationKind.Stop, afterClosure.Continuation);
                Assert.Single(arranged.Lines.Runs);
            }
        }

        //◆ BoundInference:
        //◆   From:       Successful, failed and unaccepted session endings over exact session occurrences.
        //◆   Warrants:   Only an accepted successful EndSession is remembered for the matching observed session pair.
        [Fact]
        public void EndSession_CachesOnlyAcceptedSuccessForTheExactObservedSession()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                ObservedSession second = LifecycleValues.Session("session-1", 2);

                CommandAdmission uncertainEnd = LifecycleValues.Admission("end-uncertain", 1, 100,
                    EffectiveClassification.Blocking, CommandIntent.EndSession);
                AcceptAdmission(arranged, uncertainEnd);
                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null));
                arranged.Record.Script(FactWriteStatus.Uncertain);
                arranged.Subject.RecordResult(uncertainEnd.Reference, null,
                    LifecycleValues.Result(ObjectiveResultKind.Succeeded,
                        LifecycleValues.Observations("provider-1", 150, second, true)),
                    arranged.CallerCut(CallerBound), CancellationToken.None);
                Assert.Null(arranged.Standing.FindSucceededSessionEnd(second));

                Assert.Equal(FactWriteStatus.Committed,
                    arranged.Subject.SettlePendingCommandWrite(arranged.CallerCut(CallerBound),
                        CancellationToken.None));
                OutcomeCommand remembered = arranged.Standing.FindSucceededSessionEnd(second);
                Assert.NotNull(remembered);
                Assert.Equal(CommandIntent.EndSession, remembered.Intent);
                Assert.Equal("session-1", remembered.Session.SessionId);
                Assert.Equal(2, remembered.Session.Occurrence);

                Assert.Null(arranged.Standing.FindSucceededSessionEnd(LifecycleValues.Session("session-1", 1)));
                Assert.Null(arranged.Standing.FindSucceededSessionEnd(LifecycleValues.Session("session-2", 2)));

                CommandAdmission failedEnd = LifecycleValues.Admission("end-failed", 2, 200,
                    EffectiveClassification.Blocking, CommandIntent.EndSession);
                AcceptAdmission(arranged, failedEnd);
                ObservedSession third = LifecycleValues.Session("session-1", 3);
                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(1, true, 0), null));
                arranged.Subject.RecordResult(failedEnd.Reference, null,
                    LifecycleValues.Result(ObjectiveResultKind.Failed,
                        LifecycleValues.Observations("provider-1", 250, third, true)),
                    arranged.CallerCut(CallerBound), CancellationToken.None);
                Assert.Null(arranged.Standing.FindSucceededSessionEnd(third));

                CommandAdmission ordinary = LifecycleValues.Admission("line-3", 3, 300,
                    EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText);
                AcceptAdmission(arranged, ordinary);
                ObservedSession fourth = LifecycleValues.Session("session-1", 4);
                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(1, true, 0), null));
                arranged.Subject.RecordResult(ordinary.Reference, null,
                    LifecycleValues.Result(ObjectiveResultKind.Succeeded,
                        LifecycleValues.Observations("provider-1", 350, fourth, true)),
                    arranged.CallerCut(CallerBound), CancellationToken.None);
                Assert.Null(arranged.Standing.FindSucceededSessionEnd(fourth));

                //◆ BoundInference:
                //◆   From:       The selected final command's session occurrence without a remembered end.
                //◆   Warrants:   No SessionEndCommand reaches the rule even if another occurrence used the same name.
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(1, true, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 3, 400, BasisKind.Lifecycle, "end"));
                arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                ProposalCall noRememberedEnd = arranged.EndingProposal();
                Assert.NotNull(noRememberedEnd);
                Assert.Equal(LifecycleFactKind.NormalEnd, noRememberedEnd.PendingLifecycle.Kind);
                Assert.Equal("line-3", noRememberedEnd.Facts.PriorCommand.Command.AdmissionId);
                Assert.Null(noRememberedEnd.Facts.SessionEndCommand);
            }

            using (LifecycleUnderTest matching = new LifecycleUnderTest())
            {
                matching.SeedActivation(ExecutionDuration, 4);
                ObservedSession ended = LifecycleValues.Session("session-9", 2);
                CommandAdmission endSession = LifecycleValues.Admission("end-good", 1, 100,
                    EffectiveClassification.Blocking, CommandIntent.EndSession);
                AcceptAdmission(matching, endSession);
                matching.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null));
                matching.Subject.RecordResult(endSession.Reference, null,
                    LifecycleValues.Result(ObjectiveResultKind.Succeeded,
                        LifecycleValues.Observations("provider-1", 160, ended, true)),
                    matching.CallerCut(CallerBound), CancellationToken.None);

                matching.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 1, 400, BasisKind.Lifecycle, "end"));
                matching.Subject.End(new EndRequest(matching.Activation.Binding, "end-1",
                    matching.CallerCut(CallerBound), false), CancellationToken.None);

                ProposalCall ending = matching.EndingProposal();
                Assert.NotNull(ending);
                Assert.NotNull(ending.Facts.SessionEndCommand);
                Assert.Equal("end-good", ending.Facts.SessionEndCommand.Command.AdmissionId);
                Assert.Equal("session-9", ending.Facts.SessionEndCommand.Session.SessionId);
                Assert.Equal(2, ending.Facts.SessionEndCommand.Session.Occurrence);
            }
        }

        private static void AcceptAdmission(LifecycleUnderTest arranged, CommandAdmission admission)
        {
            arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                LifecycleValues.Summary(0, false, 0), null));
            CommandWriteAnswer admitted = arranged.Subject.Admit(admission, arranged.CallerCut(CallerBound),
                CancellationToken.None);
            Assert.Equal(FactWriteStatus.Committed, admitted.Write.Status);
        }

        //◆ Invariant:    Leave the final accepted command Uncertain and no reader issued, so the ending election's
        //◆               exact probe of that command is the read that opens a reader.
        private static void AcceptUncertainCommand(LifecycleUnderTest arranged)
        {
            CommandAdmission admission = LifecycleValues.Admission("line-1", 1, 100,
                EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText);
            AcceptAdmission(arranged, admission);
            arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                LifecycleValues.Summary(0, false, 1), null));
            CommandWriteAnswer uncertain = arranged.Subject.RecordUncertainty(admission.Reference, null,
                UncertaintyKind.CompletionUnobserved, LifecycleValues.Observations("provider-1", 150,
                    LifecycleValues.Session("session-1", 1), false), arranged.CallerCut(CallerBound),
                CancellationToken.None);
            Assert.Equal(FactWriteStatus.Committed, uncertain.Write.Status);
            Assert.Equal(CommandStage.Uncertain, arranged.Standing.ReadLastAcceptedCommand().Stage);
            Assert.Empty(arranged.Record.ReadersIssued);
        }

        //◆ BoundInference:
        //◆   From:       Scripted reader close Owed through another ending pass, then Retired.
        //◆   Warrants:   Retain and re-drive the exact reader. Release waits for its own close and opens no reader over
        //◆               it.
        [Fact]
        public void Reader_KeepsCustodyAndRecordCloseOwedUntilItsCloseEstablishesRetired()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                AcceptUncertainCommand(arranged);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                arranged.Record.ReaderCloses.Enqueue(ReaderCloseStatus.Owed);
                arranged.Record.ReaderCloses.Enqueue(ReaderCloseStatus.Owed);

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.True(ended.ReleaseOwed);
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, ended.Blockers);
                Assert.NotNull(arranged.Standing.ReadOutstandingReader());
                Assert.Single(arranged.Record.ReadersIssued);
                Assert.Equal(1, arranged.Record.ReaderCloseCalls);
                Assert.Equal(0, arranged.Record.CloseCalls);
                Assert.Empty(arranged.Record.Handoffs);

                ReleaseAnswer owed = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Owed, owed.Status);
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, owed.Blockers);
                Assert.NotEqual(LifecyclePhase.Released, arranged.Standing.ReadPhase());
                Assert.Single(arranged.Record.ReadersIssued);
                Assert.Equal(2, arranged.Record.ReaderCloseCalls);
                Assert.Same(arranged.Record.ReadersIssued[0], arranged.Standing.ReadOutstandingReader());

                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
                Assert.Null(arranged.Standing.ReadOutstandingReader());
                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
                Assert.Equal(1, arranged.Record.CloseCalls);
            }
        }

        //◆ BoundInference:
        //◆   From:       Ending requests differing only in the supported-failure report.
        //◆   Warrants:   The proposal's supported-failure bit rises without spending soft allowance or creating an
        //◆               unresolved command.
        //◆   LeavesOpen: The outcome policy's terminal election.
        [Fact]
        public void End_CarriesTheReportedSupportedFailureIntoTheFactsTheTerminalIsElectedFrom()
        {
            foreach (bool reported in new[] { false, true })
                using (LifecycleUnderTest arranged = new LifecycleUnderTest())
                {
                    Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                    arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                        LifecycleValues.Summary(0, false, 0),
                        LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                    arranged.Outcomes.Proposals.Clear();

                    arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                        arranged.CallerCut(CallerBound), reported), CancellationToken.None);

                    Assert.NotEmpty(arranged.Outcomes.Proposals);
                    foreach (ProposalCall call in arranged.Outcomes.Proposals)
                    {
                        Assert.Equal(reported, call.Facts.Commands.SupportedFailure);
                        Assert.Equal(0, call.Facts.Commands.SoftFailureCount);
                        Assert.Equal(0, call.Facts.Commands.UnresolvedWithoutProviderLossCount);
                    }
                    Assert.Equal(reported, arranged.Standing.ReadCommandSummary().SupportedFailure);
                }
        }

        //◆ BoundInference:
        //◆   From:       Paired scripted format and corrupt refusals.
        //◆   Warrants:   Incompatible format remains a distinct explanation. Neither refusal admits, arms or appends
        //◆               the execution.
        //◆   LeavesOpen: Observed damage or recovery success.
        [Fact]
        public void Activate_ExplainsAnIncompatibleRecordFormatRatherThanDamagedBytes()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.Record.OpenAnswer = new RecordOpenAnswer(RecordOpenStatus.Refused, RecordFault.Corrupt,
                    null, null, null, unsupportedFormat: true);
                RunActivationAnswer refused = arranged.Subject.Activate(new RunActivationRequest(
                    "invocation-1", LifecycleValues.References(), false, TimeSpan.Zero, false, 0,
                    LifecycleValues.Process(1111), null, arranged.CallerCut(CallerBound)), arranged.Host,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.Refused, refused.Status);
                Assert.Equal(RefusalExplanation.IncompatibleFormat, refused.Refusal);
                Assert.Equal(0, arranged.Time.TimerCount);
                Assert.Equal(0, arranged.Cleanup.CaptureStartCalls);
                Assert.Empty(arranged.Record.Activations);
                Assert.Null(arranged.Standing.ReadActivation());
            }

            using (LifecycleUnderTest damaged = new LifecycleUnderTest())
            {
                damaged.Record.OpenAnswer = new RecordOpenAnswer(RecordOpenStatus.Refused, RecordFault.Corrupt,
                    null, null, null);
                RunActivationAnswer corrupt = damaged.Subject.Activate(new RunActivationRequest(
                    "invocation-1", LifecycleValues.References(), false, TimeSpan.Zero, false, 0,
                    LifecycleValues.Process(1111), null, damaged.CallerCut(CallerBound)), damaged.Host,
                    CancellationToken.None);
                Assert.Equal(RefusalExplanation.Corrupt, corrupt.Refusal);
            }
        }

        //◆ BoundInference:
        //◆   From:       An existing durable header without this instance's original proposal.
        //◆   Warrants:   Refusal without timer, capture or authored admission, with the acquired course's close driven.
        //◆               A matching clock label grants no live authority.
        [Fact]
        public void Activate_RefusesHistoricalDurableHeaderWithoutThisOwnersOwnOriginal()
        {
            foreach (bool sameRecordedClockLabel in new[] { false, true })
                using (LifecycleUnderTest arranged = new LifecycleUnderTest())
                {
                    long persisted = arranged.PersistedTickOf(arranged.Time.GetTimestamp());
                    ActivationSnapshot historical = sameRecordedClockLabel
                        ? LifecycleValues.Activation(persisted, ExecutionDuration, 4)
                        : LifecycleValues.ForeignDurableActivation(persisted, ExecutionDuration);
                    arranged.Record.OpenAnswer = new RecordOpenAnswer(RecordOpenStatus.Opened, RecordFault.None,
                        historical, arranged.Record.CommandsPrefix(), arranged.Record.EvidencePrefix());

                    RunActivationAnswer refused = arranged.Subject.Activate(new RunActivationRequest(
                        "invocation-1", LifecycleValues.References(), false, TimeSpan.Zero, false, 0,
                        LifecycleValues.Process(1111), null, arranged.CallerCut(CallerBound)), arranged.Host,
                        CancellationToken.None);

                    Assert.Equal(RunActivationStatus.Refused, refused.Status);
                    Assert.Equal(RefusalExplanation.OriginalOwnerEnded, refused.Refusal);
                    Assert.Null(refused.Binding);
                    Assert.Equal(0, arranged.Time.TimerCount);
                    Assert.Equal(0, arranged.Cleanup.CaptureStartCalls);
                    Assert.Empty(arranged.Record.Activations);
                    Assert.Null(arranged.Standing.ReadActivation());
                    Assert.False(arranged.Standing.ReadLiveExecutionCut().HasValue);
                    Assert.False(arranged.Standing.IsActivationAcknowledged());
                    Assert.Equal(LifecyclePhase.Ending, arranged.Standing.ReadPhase());
                    Assert.Equal(1, arranged.Record.CloseCalls);

                    arranged.Lines.StandingAnswer = new LineAnswer(LineStatus.Passed, null,
                        ContinuationKind.Continue, null, TerminalPersistence.NotApplicable);
                    LineAnswer refusedLine = arranged.Subject.Execute(new ExecuteRequest(historical.Binding,
                        "request-1", LifecycleValues.Line("line-1", "target-1")), CancellationToken.None);
                    Assert.Equal(LineStatus.Unestablished, refusedLine.Status);
                    Assert.Empty(arranged.Lines.Runs);
                }
        }

        //◆ BoundInference:
        //◆   From:       Same-instance retry after a scripted lost activation acknowledgement.
        //◆   Warrants:   The exact proposal and original cut survive. Acknowledgement starts capture and progress
        //◆               without a new deadline or policy read.
        [Fact]
        public void Activate_ConfirmsItsOwnPendingActivationWithoutASecondOriginOrDeadline()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.Time.Advance(TimeSpan.FromSeconds(2));
                long rawAtActivation = arranged.Time.GetTimestamp();
                RunActivationRequest request = new RunActivationRequest("invocation-1",
                    LifecycleValues.References(), false, TimeSpan.Zero, false, 0, LifecycleValues.Process(1111),
                    null, arranged.CallerCut(CallerBound));

                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null));
                arranged.Record.Script(FactWriteStatus.Uncertain);
                RunActivationAnswer uncertain = arranged.Subject.Activate(request, arranged.Host,
                    CancellationToken.None);

                //◆ Invariant:    The pending proposal already owns its deadline. Capture waits for confirmation.
                Assert.Equal(RunActivationStatus.Uncertain, uncertain.Status);
                Assert.False(arranged.Standing.IsActivationAcknowledged());
                ActivationSnapshot original = arranged.Standing.ReadActivation();
                Assert.NotNull(original);
                Assert.Equal(rawAtActivation, arranged.Standing.ReadLiveExecutionCut().Value.EntryTimestamp);
                Assert.Equal(1, arranged.Time.TimerCount);
                Assert.Equal(0, arranged.Cleanup.CaptureStartCalls);
                Assert.Equal(1, arranged.Host.PolicyReads);
                PendingCommandCommit pending = arranged.Standing.ReadPendingCommit();
                Assert.NotNull(pending);
                Assert.Same(original, pending.Activation);

                arranged.Lines.StandingAnswer = new LineAnswer(LineStatus.Passed, null, ContinuationKind.Continue,
                    null, TerminalPersistence.NotApplicable);
                Assert.Equal(LineStatus.Unestablished, arranged.Subject.Execute(new ExecuteRequest(
                    original.Binding, "request-1", LifecycleValues.Line("line-1", "target-1")),
                    CancellationToken.None).Status);
                Assert.Empty(arranged.Lines.Runs);

                arranged.Time.Advance(TimeSpan.FromSeconds(4));
                RunActivationAnswer confirmed = arranged.Subject.Activate(request, arranged.Host,
                    CancellationToken.None);

                Assert.Equal(RunActivationStatus.Existing, confirmed.Status);
                Assert.True(arranged.Standing.IsActivationAcknowledged());
                Assert.Same(original, arranged.Standing.ReadActivation());
                Assert.Equal(2, arranged.Record.Activations.Count);
                for (int index = 0; index < arranged.Record.Activations.Count; index++)
                    Assert.Same(original, arranged.Record.Activations[index]);
                Assert.Equal(1L, arranged.Record.CommandsPrefix().LastSequence);
                Assert.Equal(rawAtActivation, arranged.Standing.ReadLiveExecutionCut().Value.EntryTimestamp);
                Assert.Equal(ExecutionDuration, arranged.Standing.ReadLiveExecutionCut().Value.Bound);
                Assert.Equal(2, arranged.Time.TimerCount);
                Assert.Equal(MonotonicCut.ArmInterval(ExecutionDuration), arranged.Time.TimerAt(0).DueTime);
                Assert.Equal(TimeSpan.Zero, arranged.Time.TimerAt(1).DueTime);
                Assert.Equal(1, arranged.Cleanup.CaptureStartCalls);
                Assert.Equal(1, arranged.Host.PolicyReads);
                Assert.Null(arranged.Standing.ReadPendingCommit());

                arranged.Time.Advance(ExecutionDuration);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Deliver only the original deadline wake.
                //◇   Because:    This isolates its elapsed-cut observation from the progress pass it requests.
                Assert.True(arranged.Time.TimerAt(0).Fire());
                Assert.Equal(LifecyclePhase.Ending, arranged.Standing.ReadPhase());
                Assert.Equal(LifecycleFactKind.Deadline, arranged.Standing.ReadEndingCause().Kind);
            }
        }

        [Fact]
        public void Activate_ConflictsOnDifferentInvocationOrChangedMeaning()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                int appends = arranged.Record.Activations.Count;

                RunActivationAnswer otherInvocation = arranged.Subject.Activate(new RunActivationRequest(
                    "invocation-2", LifecycleValues.References(), false, TimeSpan.Zero, false, 0,
                    LifecycleValues.Process(1111), null, arranged.CallerCut(CallerBound)), arranged.Host,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.Refused, otherInvocation.Status);
                Assert.Equal(RefusalExplanation.Conflict, otherInvocation.Refusal);

                RunActivationAnswer changedMeaning = arranged.Subject.Activate(new RunActivationRequest(
                    "invocation-1", LifecycleValues.References(), false, TimeSpan.Zero, false, 0,
                    LifecycleValues.Process(2020), null, arranged.CallerCut(CallerBound)), arranged.Host,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.Refused, changedMeaning.Status);
                Assert.Equal(RefusalExplanation.Conflict, changedMeaning.Refusal);

                Assert.Equal(appends, arranged.Record.Activations.Count);
                Assert.Equal(2, arranged.Time.TimerCount);
                Assert.Equal(1, arranged.Cleanup.CaptureStartCalls);
            }
        }

        //◆ BoundInference:
        //◆   From:       Unestablished persisted coordinates or domain.
        //◆   Warrants:   Activation refuses before append or arming without substituting an origin.
        [Fact]
        public void Activate_ReportsUnavailableWhenCoordinatesCannotBeEstablished()
        {
            using (LifecycleUnderTest missingObservation = new LifecycleUnderTest())
            {
                missingObservation.Host.ObservationUnavailable = true;
                Assert.Equal(RunActivationStatus.Unavailable, missingObservation.Activate(null).Status);
                Assert.Empty(missingObservation.Record.Activations);
                Assert.Equal(0, missingObservation.Time.TimerCount);
                Assert.Null(missingObservation.Standing.ReadActivation());
                Assert.False(missingObservation.Standing.ReadLiveExecutionCut().HasValue);
            }

            using (LifecycleUnderTest missingDomain = new LifecycleUnderTest())
            {
                missingDomain.Host.DomainUnavailable = true;
                Assert.Equal(RunActivationStatus.Unavailable, missingDomain.Activate(null).Status);
                Assert.Empty(missingDomain.Record.Activations);
                Assert.Equal(0, missingDomain.Time.TimerCount);
                Assert.Null(missingDomain.Standing.ReadActivation());
            }
        }

        //◆ BoundInference:
        //◆   From:       A named older-command loss, an unmatched loss and an unavailable read.
        //◆   Warrants:   Each accepted observation keeps exact provenance and uses only its own sequence attribution.
        //◆               An unavailable read keeps admission owed.
        [Fact]
        public void Boundary_AttributesEachLossToItsOwnExactCommandAndKeepsOwedObservationsOwed()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null);

                CommandAdmission older = LifecycleValues.Admission("line-older", 1, 100,
                    EffectiveClassification.Blocking, CommandIntent.ActivateTarget);
                AcceptAdmission(arranged, older);
                CommandAdmission newer = LifecycleValues.Admission("line-newer", 9, 1400,
                    EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText);
                AcceptAdmission(arranged, newer);

                arranged.Cleanup.Losses.Add(LifecycleValues.Loss(4, BrowserLossKind.PageClosed, 5150, 1200,
                    "session-older", 1));
                arranged.Cleanup.Losses.Add(LifecycleValues.Loss(5, BrowserLossKind.ControlDisconnected, 5151,
                    1300, "session-newer", 2));
                arranged.Lines.AttributedBySequence[4L] = older.Reference;

                Assert.Equal(OwedLineFacts.None, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));

                Assert.Contains(4L, arranged.Lines.AttributionAsks);
                Assert.Contains(5L, arranged.Lines.AttributionAsks);

                LifecycleSubmission attributedLoss = FindBoundary(arranged, 5150);
                LifecycleSubmission unattributedLoss = FindBoundary(arranged, 5151);

                Assert.NotNull(attributedLoss.Fact.Command);
                Assert.Equal("line-older", attributedLoss.Fact.Command.AdmissionId);
                Assert.Equal(1L, attributedLoss.Fact.Command.Sequence);
                Assert.Equal("session-older", attributedLoss.Fact.Session.SessionId);
                Assert.Equal(BoundaryKind.PageLifecycle, attributedLoss.Fact.Boundary);
                Assert.Equal(1200L, attributedLoss.Fact.Observed.ReceiptTick);
                Assert.Equal(1205L, attributedLoss.Fact.Source.ReceiptTick);
                Assert.Equal(5150, attributedLoss.Fact.Participant.Pid);
                Assert.Equal(LifecycleValues.Birth, attributedLoss.Fact.Participant.StartTime);

                Assert.Null(unattributedLoss.Fact.Command);
                Assert.Equal("session-newer", unattributedLoss.Fact.Session.SessionId);
                Assert.Equal(BoundaryKind.Chrome, unattributedLoss.Fact.Boundary);
                Assert.Equal(BoundaryObservationKind.Disconnected, unattributedLoss.Fact.Observation);
                Assert.Equal(ObservedEffect.Unknown, unattributedLoss.Fact.Effect);
                Assert.Equal(0, arranged.Cleanup.InterveneCalls);

                //◆ BoundInference:
                //◆   From:       Each original observed loss's own window request.
                //◆   Warrants:   Unknown attribution does not prevent a window that references the exact fact.
                Assert.Equal(2, arranged.Cleanup.BoundaryCauses.Count);
                Assert.Contains(attributedLoss.Fact, arranged.Cleanup.BoundaryCauses);
                Assert.Contains(unattributedLoss.Fact, arranged.Cleanup.BoundaryCauses);

                int recorded = arranged.Record.Lifecycles.Count;
                Assert.Equal(OwedLineFacts.None, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Equal(recorded, arranged.Record.Lifecycles.Count);
                Assert.Equal(5L, arranged.Cleanup.BoundaryReads[arranged.Cleanup.BoundaryReads.Count - 1]);

                arranged.Cleanup.BoundaryReading = BoundaryReadingStatus.Unavailable;
                Assert.Equal(OwedLineFacts.Owed, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                CommandWriteAnswer refusedAdmit = arranged.Subject.Admit(LifecycleValues.Admission("line-blocked",
                    10, 1500, EffectiveClassification.Blocking, CommandIntent.ActivateTarget),
                    arranged.CallerCut(CallerBound), CancellationToken.None);
                Assert.NotEqual(FactWriteStatus.Committed, refusedAdmit.Write.Status);
                Assert.Equal(5L, arranged.Cleanup.BoundaryReads[arranged.Cleanup.BoundaryReads.Count - 1]);
            }
        }

        //◆ BoundInference:
        //◆   From:       Normal end, an exactly attributed cause and an unestablished cause.
        //◆   Warrants:   Use the final command for normal end and the exact attributed command for its cause. No
        //◆               proposal follows an unavailable probe.
        [Fact]
        public void Ending_SelectsAttributedCauseProbeAndKeepsFinalCommandForNormalEnd()
        {
            using (LifecycleUnderTest normal = new LifecycleUnderTest())
            {
                normal.SeedActivation(ExecutionDuration, 4);
                CommandAdmission finalCommand = LifecycleValues.Admission("line-final", 3, 300,
                    EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText);
                AcceptAdmission(normal, finalCommand);
                normal.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 3, 500, BasisKind.Lifecycle, "end"));

                normal.Subject.End(new EndRequest(normal.Activation.Binding, "end-1",
                    normal.CallerCut(CallerBound), false), CancellationToken.None);

                ProposalCall ending = normal.EndingProposal();
                Assert.NotNull(ending);
                Assert.Null(ending.PendingLifecycle.Command);
                Assert.Equal("line-final", ending.Facts.PriorCommand.Command.AdmissionId);
            }

            using (LifecycleUnderTest attributed = new LifecycleUnderTest())
            {
                attributed.SeedActivation(ExecutionDuration, 4);
                attributed.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null);

                CommandAdmission older = LifecycleValues.Admission("line-older", 1, 100,
                    EffectiveClassification.Blocking, CommandIntent.ActivateTarget);
                AcceptAdmission(attributed, older);
                CommandAdmission newer = LifecycleValues.Admission("line-newer", 2, 200,
                    EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText);
                AcceptAdmission(attributed, newer);

                attributed.Cleanup.Losses.Add(LifecycleValues.Loss(7, BrowserLossKind.ControlDisconnected, 5200,
                    1800, "session-older", 1));
                attributed.Lines.AttributedBySequence[7L] = older.Reference;
                Assert.Equal(OwedLineFacts.None, attributed.Subject.SettleKnownLossesBeforeAdmit(
                    attributed.CallerCut(CallerBound), CancellationToken.None));

                LifecycleSubmission loss = FindBoundary(attributed, 5200);
                ProposalCall forLoss = null;
                for (int index = 0; index < attributed.Outcomes.Proposals.Count; index++)
                    if (attributed.Outcomes.Proposals[index].PendingLifecycle == loss.Fact)
                        forLoss = attributed.Outcomes.Proposals[index];
                Assert.NotNull(forLoss);
                Assert.Equal("line-older", forLoss.Facts.PriorCommand.Command.AdmissionId);
                Assert.Equal(1L, forLoss.Facts.PriorCommand.Command.Sequence);
            }

            using (LifecycleUnderTest unestablished = new LifecycleUnderTest())
            {
                unestablished.SeedActivation(ExecutionDuration, 4);
                unestablished.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 900, BasisKind.Lifecycle, "end"));
                unestablished.Cleanup.Losses.Add(LifecycleValues.Loss(3, BrowserLossKind.MemberExited, 5300, 1900,
                    "session-gone", 1));
                unestablished.Lines.AttributedBySequence[3L] = LifecycleValues.Command("line-never-admitted", 44);

                Assert.Equal(OwedLineFacts.Owed, unestablished.Subject.SettleKnownLossesBeforeAdmit(
                    unestablished.CallerCut(CallerBound), CancellationToken.None));

                Assert.Empty(unestablished.Outcomes.Proposals);
                Assert.Null(unestablished.Standing.ReadAcceptedTerminal());
                Assert.Empty(unestablished.Record.Lifecycles);
                //◆ Invariant:    Keep member exit separate from control disconnection and observed stop.
                Assert.Equal(0, unestablished.Cleanup.InterveneCalls);
            }
        }

        [Fact]
        public void AwaitRelease_CarriesTheAcceptedTerminal_WhenEndCouldNotTakeTheAttemptSlot()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 600, BasisKind.Lifecycle, "end"));
                Assert.True(arranged.Standing.TryBeginAttempt());
                try
                {
                    EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "held-end",
                        arranged.CallerCut(CallerBound), false), CancellationToken.None);
                    Assert.Equal(EndStatus.Owed, ended.Status);
                    Assert.Null(ended.Terminal);
                }
                finally { arranged.Standing.EndAttempt(); }

                var request = new AwaitReleaseRequest(arranged.Activation.Binding, null,
                    arranged.CallerCut(CallerBound));
                ReleaseAnswer released = arranged.Subject.AwaitRelease(request, CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                TerminalSnapshot accepted = arranged.Standing.ReadAcceptedTerminal();
                Assert.NotNull(accepted);
                Assert.Equal(TerminalOutcome.Succeeded, accepted.Outcome);
                Assert.Same(accepted, released.Terminal);
                Assert.Same(accepted, arranged.Subject.AwaitRelease(request, CancellationToken.None).Terminal);
            }
        }

        //◆ BoundInference:
        //◆   From:       Controlled ending passes and observed timer re-arms.
        //◆   Warrants:   The caller's pass runs before requesting more progress. Occupied callers name no unobserved
        //◆               writer, and the activity stops only on release.
        [Fact]
        public void EndingScheduling_RequestsProgressAfterItsOwnPassAtTheDeclaredPace()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 600, BasisKind.Lifecycle, "end"));
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Owed;

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.Contains(ReleaseBlocker.BrowserOwed, ended.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.WritersOwed, ended.Blockers);
                Assert.Null(arranged.Standing.ReadPendingCommit());

                ControlledTime.ControlledTimer progress = arranged.Time.TimerAt(0);
                Assert.Equal(1, arranged.Time.TimerCount);
                Assert.Equal(TimeSpan.Zero, progress.AskedAt(0));
                Assert.Equal(0, progress.Fires);

                Assert.Equal(1, arranged.Time.FireEnabledTimers());
                Assert.Equal(1, progress.Fires);
                Assert.Equal(TimeSpan.FromMilliseconds(250), progress.DueTime);
                Assert.Equal(TimeSpan.FromMilliseconds(250), progress.AskedAt(progress.ChangeCount - 1));

                //◆ BoundInference:
                //◆   From:       A caller that cannot take the attempt slot.
                //◆   Warrants:   Release remains owed without a blocker that caller never observed.
                Assert.True(arranged.Standing.TryBeginAttempt());
                try
                {
                    EndAnswer concurrent = arranged.Subject.End(new EndRequest(arranged.Activation.Binding,
                        "end-2", arranged.CallerCut(CallerBound), false), CancellationToken.None);
                    Assert.Equal(EndStatus.Owed, concurrent.Status);
                    Assert.Empty(concurrent.Blockers);
                    ReleaseAnswer concurrentRelease = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                        arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)),
                        CancellationToken.None);
                    Assert.Equal(ReleaseStatus.Owed, concurrentRelease.Status);
                    Assert.Empty(concurrentRelease.Blockers);
                }
                finally { arranged.Standing.EndAttempt(); }

                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Retired;
                arranged.Time.FireEnabledTimers();
                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
                Assert.Equal(1, arranged.Record.CloseCalls);

                int askedAtRelease = progress.ChangeCount;
                arranged.Time.FireEnabledTimers();
                Assert.Equal(askedAtRelease, progress.ChangeCount);
                Assert.Equal(1, arranged.Record.CloseCalls);
                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
            }
        }

        //◆ BoundInference:
        //◆   From:       A line's capture fault notification during the real Execute attempt.
        //◆   Warrants:   The lifecycle sink records catch time and step without reacquiring the attempt slot or
        //◆               changing the line outcome.
        [Fact]
        public void Fault_ClassifiesTheLineCaptureNotificationWithoutReacquiringItsAttemptSlot()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Lines.StandingAnswer = new LineAnswer(LineStatus.Passed, null,
                    ContinuationKind.Continue, null, TerminalPersistence.NotApplicable);
                int before = arranged.Standing.ReadFaultGeneration();
                long catchTick = 0;
                arranged.Lines.Submit = (sink, executionCut) =>
                {
                    arranged.Time.Advance(TimeSpan.FromSeconds(7));
                    catchTick = arranged.PersistedTickOf(arranged.Time.GetTimestamp());
                    sink.RememberFault(new InvalidOperationException("capture boundary failed"),
                        LifecycleFaultStep.CaptureBoundary);
                };
                LineAnswer first = arranged.Subject.Execute(new ExecuteRequest(arranged.Activation.Binding,
                    "request-1", LifecycleValues.Line("line-1", "target-1")), CancellationToken.None);
                Assert.Equal(LineStatus.Passed, first.Status);
                Assert.Equal(ContinuationKind.Continue, first.Continuation);
                Assert.Equal(before + 1, arranged.Standing.ReadFaultGeneration());
                Assert.Null(arranged.Standing.ReadAcceptedTerminal());

                arranged.Lines.Submit = null;
                arranged.Time.Advance(TimeSpan.FromSeconds(3));
                LineAnswer next = arranged.Subject.Execute(new ExecuteRequest(arranged.Activation.Binding,
                    "request-2", LifecycleValues.Line("line-2", "target-2")), CancellationToken.None);
                Assert.Equal(LineStatus.Passed, next.Status);
                Assert.Equal(2, arranged.Lines.Runs.Count);
                Assert.Equal(before + 1, arranged.Standing.ReadFaultGeneration());

                EndAnswer snapshot = arranged.Subject.End(new EndRequest(arranged.Activation.Binding,
                    "end-1", arranged.CallerCut(TimeSpan.Zero), false), CancellationToken.None);
                Assert.Equal(EndStatus.Expired, snapshot.Status);
                Assert.NotNull(snapshot.LastFault);
                Assert.Equal(LifecycleFaultCategory.InvalidOperation, snapshot.LastFault.Category);
                Assert.Equal(LifecycleFaultPhase.Admitting, snapshot.LastFault.Phase);
                Assert.Equal(LifecycleFaultStep.CaptureBoundary, snapshot.LastFault.Step);
                Assert.NotNull(snapshot.LastFault.Observed);
                Assert.Equal(catchTick, snapshot.LastFault.Observed.SourceTick);
                Assert.Null(arranged.Standing.ReadAcceptedTerminal());
            }
        }

        //◆ BoundInference:
        //◆   From:       Controlled overlapping increments and a reached fault during a pass.
        //◆   Warrants:   This standing does not lose either increment and the pass observes the changed generation.
        //◆   LeavesOpen: Native participant cleanup or OS concurrency guarantees.
        [Fact]
        public void Fault_CountsOverlappingRecordedFaultsWithoutLosingOne()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                int generationBefore = arranged.Standing.ReadFaultGeneration();
                Assert.Equal(0, generationBefore);

                const int PerThread = 500;
                Thread other = new Thread(() =>
                {
                    for (int index = 0; index < PerThread; index++) arranged.Standing.CountFault();
                });
                other.Start();
                for (int index = 0; index < PerThread; index++) arranged.Standing.CountFault();
                Assert.True(other.Join(TimeSpan.FromSeconds(30)));

                Assert.Equal(2 * PerThread, arranged.Standing.ReadFaultGeneration());

                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 700, BasisKind.Lifecycle, "end"));
                arranged.Cleanup.BrowserRetireThrows = true;

                EndAnswer faulted = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(1, arranged.Cleanup.BrowserRetireCalls);
                Assert.Contains(ReleaseBlocker.LifecycleFault, faulted.Blockers);
                Assert.True(arranged.Standing.ReadFaultGeneration() > 2 * PerThread);
                Assert.NotEqual(LifecyclePhase.Released, arranged.Standing.ReadPhase());
            }
        }

        //◆ BoundInference:
        //◆   From:       One stop request reaching the scripted Enqueued port before its ending pass.
        //◆   Warrants:   The invocation, lapse observation, observed stop standing and unconfirmed terminal are
        //◆               carried. An admitted notice leaves the durable handoff's delivery standing None.
        //◆   LeavesOpen: Actual runner receipt, first-answer arbitration and transport correlation.
        [Fact]
        public void Deadline_AnswersRunnerTimeoutOnceWithKnownPersistence_AndRecordsNoEstablishedDelivery()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.Host.Policy = LifecycleValues.AdmissionPolicy(TimeSpan.FromMilliseconds(250));
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 1000, BasisKind.Lifecycle, "deadline"));
                arranged.Cleanup.Intervention = BrowserInterveneStatus.NothingOutstanding;

                int sourceStopsAtIntervention = -1;
                int runnerNoticesAtIntervention = -1;
                arranged.Cleanup.BeforeInterveneAnswer = () =>
                {
                    sourceStopsAtIntervention = arranged.Cleanup.CaptureStopRequests.Count;
                    runnerNoticesAtIntervention = arranged.Host.StopRequests.Count;
                };

                arranged.Time.Advance(ExecutionDuration);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Deliver only the deadline wake first.
                //◇   Because:    Observe the notice before the ending can establish a terminal.
                Assert.True(arranged.Time.TimerAt(0).Fire());

                Assert.Equal(1, sourceStopsAtIntervention);
                Assert.Equal(0, runnerNoticesAtIntervention);
                Assert.False(Assert.Single(arranged.Cleanup.FailureTailOffers));

                ScriptStopRequest notified = Assert.Single(arranged.Host.StopRequests);
                Assert.Equal(arranged.Activation.InvocationId, notified.InvocationId);
                Assert.Equal(StopStanding.Observed, notified.Notice.Stop);
                Assert.Equal(TerminalPersistence.Unconfirmed, notified.Notice.Persistence);
                Assert.Null(notified.Notice.Terminal);
                Assert.Equal(arranged.Standing.ReadAdmissionClosure(), notified.Notice.Lapsed);
                Assert.Empty(arranged.Record.Lifecycles);

                arranged.Cleanup.Closure = LifecycleValues.CaptureClosed(1100);
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);

                Assert.Equal(ReleaseStatus.Released, released.Status);
                HandoffFact handoff = Assert.Single(arranged.Record.Handoffs);
                Assert.Equal(TerminalDeliveryStanding.None, handoff.Delivery);
                Assert.NotNull(handoff.Capture);
                Assert.Equal("capture-closed", handoff.Capture.Identity);
                Assert.Single(arranged.Host.StopRequests);

                //◆ BoundInference:
                //◆   From:       The idle bound on the later kick.
                //◆   Warrants:   The value comes from the same frozen activation terms, with no policy re-resolution.
                Assert.Equal(1, arranged.Host.KickCalls);
                Assert.Same(arranged.Activation.Binding, arranged.Host.Kicked.Binding);
                Assert.Equal(FrozenPolicyKind.Resolved, arranged.Activation.Policy.Kind);
                Assert.Equal(arranged.Activation.Policy.Terms.Admission.WorkerIdleBound,
                    arranged.Host.Kicked.WorkerIdleBound);
                Assert.Equal(1, arranged.Host.PolicyReads);
            }
        }

        //◆ BoundInference:
        //◆   From:       The durable handoff after a lapsed deadline whose stop port gave each of its answers.
        //◆   Warrants:   Only ChannelGone records Undeliverable. Enqueued and NoOutstanding keep the standing None.
        //◆   LeavesOpen: What the runner received.
        [Fact]
        public void Deadline_WhoseNoticeFoundNoOutstandingRequest_StillRecordsNoEstablishedDelivery_AndOnlyAGoneChannelIsUndeliverable()
        {
            Assert.Equal(TerminalDeliveryStanding.None, DeliveryRecordedAfterTheDeadline(ScriptStopAnswer.NoOutstanding));
            Assert.Equal(TerminalDeliveryStanding.Undeliverable,
                DeliveryRecordedAfterTheDeadline(ScriptStopAnswer.ChannelGone));
        }

        //◆ Scope:
        //◆   Covers:     One lapsed deadline against the given stop answer, through release, reading the delivery
        //◆               standing the real record course stored on the handoff.
        //◆   Excludes:   The notice's own contents, which the adjacent Enqueued case owns.
        private static TerminalDeliveryStanding DeliveryRecordedAfterTheDeadline(ScriptStopAnswer answered)
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.Host.StopAnswer = answered;
                LapseTheDeadline(arranged, true);
                Assert.Single(arranged.Host.StopRequests);
                Assert.Equal(ReleaseStatus.Released, arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)),
                    CancellationToken.None).Status);
                return Assert.Single(arranged.Record.Handoffs).Delivery;
            }
        }

        //◆ BoundInference:
        //◆   From:       The stop-request count after a lapsed deadline later observed by End, and after an End first
        //◆               to observe it.
        //◆   Warrants:   Exactly one notice is offered either way. The recorded deadline cause and delivery standing
        //◆               survive the later End.
        //◆   LeavesOpen: Which frame the channel would answer, proved in the channel server’s Unit.
        [Fact]
        public void Deadline_OffersTheNoticeOnlyOnTheAdmissionCloseThatPerformedIt_WhetherTheTimerOrEndObservesTheLapse()
        {
            using (LifecycleUnderTest timerFirst = new LifecycleUnderTest())
            {
                LapseTheDeadline(timerFirst, true);
                Assert.Single(timerFirst.Host.StopRequests);
                EndAnswer ended = timerFirst.Subject.End(new EndRequest(timerFirst.Activation.Binding,
                    "end-after-lapse", timerFirst.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Single(timerFirst.Host.StopRequests);
                Assert.NotNull(ended.Terminal);
                Assert.Equal(1, DeadlineCauses(timerFirst));
                Assert.Equal(TerminalDeliveryStanding.None, Assert.Single(timerFirst.Record.Handoffs).Delivery);
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Advance past the duration without firing the deadline's own wake.
            //◇   Because:    An End can reach the lapse first, and that call must still ask the runner once. A fix
            //◇               that only trusted the timer would leave this lapse unreported.
            using (LifecycleUnderTest endFirst = new LifecycleUnderTest())
            {
                LapseTheDeadline(endFirst, false);
                Assert.Empty(endFirst.Host.StopRequests);
                endFirst.Subject.End(new EndRequest(endFirst.Activation.Binding, "end-first-lapse",
                    endFirst.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Single(endFirst.Host.StopRequests);
                Assert.Equal(1, DeadlineCauses(endFirst));
            }
        }

        //◆ Scope:
        //◆   Covers:     An activation whose original cut has really lapsed, with its ending answers scripted and
        //◆               the deadline's own wake delivered only when asked for.
        //◆   Excludes:   Any ending pass; the caller drives that.
        private static void LapseTheDeadline(LifecycleUnderTest arranged, bool fireTheWake)
        {
            arranged.Host.Policy = LifecycleValues.AdmissionPolicy(TimeSpan.FromMilliseconds(250));
            Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
            arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                LifecycleValues.Summary(0, false, 0),
                LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 1000, BasisKind.Lifecycle, "deadline"));
            arranged.Cleanup.Intervention = BrowserInterveneStatus.NothingOutstanding;
            arranged.Cleanup.Closure = LifecycleValues.CaptureClosed(1100);
            arranged.Time.Advance(ExecutionDuration);
            if (fireTheWake) Assert.True(arranged.Time.TimerAt(0).Fire());
        }

        private static int DeadlineCauses(LifecycleUnderTest arranged)
        {
            int found = 0;
            for (int index = 0; index < arranged.Record.Lifecycles.Count; index++)
            {
                LifecycleFact fact = arranged.Record.Lifecycles[index].Fact;
                if (fact != null && fact.Kind == LifecycleFactKind.Deadline) found++;
            }
            return found;
        }

        [Fact]
        public void Ending_DefersNormalTerminalWhileLineFactsAreOwedAndReportsRefusal()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 400, BasisKind.Lifecycle, "end"));
                arranged.Lines.StandingOwed = OwedLineFacts.Owed;

                EndAnswer owed = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Contains(ReleaseBlocker.LineFactsOwed, owed.Blockers);
                Assert.Null(arranged.Standing.ReadAcceptedTerminal());
                Assert.DoesNotContain(arranged.Record.Lifecycles,
                    row => row.Fact.Kind == LifecycleFactKind.NormalEnd);
                Assert.Empty(arranged.Record.Closures);
                Assert.Empty(arranged.Record.Handoffs);
                Assert.DoesNotContain(ReleaseBlocker.LineFactRefused, owed.Blockers);

                arranged.Lines.StandingOwed = OwedLineFacts.Refused;
                ReleaseAnswer refused = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Owed, refused.Status);
                Assert.Contains(ReleaseBlocker.LineFactRefused, refused.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.LineFactsOwed, refused.Blockers);

                arranged.Lines.StandingOwed = OwedLineFacts.None;
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
            }
        }

        [Fact]
        public void Deadline_ElectsTerminalButWaitsForOwedLineFactsBeforeSealAndHandoff()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Lines.StandingOwed = OwedLineFacts.Owed;
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 700, BasisKind.Lifecycle, "lapse"));
                MonotonicCut original = arranged.ExecutionCut();
                arranged.Time.Advance(original.Bound + TimeSpan.FromSeconds(1));
                arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "deadline-end",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                ReleaseAnswer owed = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Owed, owed.Status);
                Assert.Contains(ReleaseBlocker.LineFactsOwed, owed.Blockers);
                Assert.NotNull(arranged.Standing.ReadAcceptedTerminal());
                Assert.Contains(arranged.Record.Lifecycles, row => row.Fact.Kind == LifecycleFactKind.Deadline);
                Assert.Empty(arranged.Record.Closures);
                Assert.Empty(arranged.Record.Handoffs);

                arranged.Lines.StandingOwed = OwedLineFacts.None;
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Single(arranged.Record.Closures);
                Assert.Single(arranged.Record.Handoffs);
            }
        }

        //◆ BoundInference:
        //◆   From:       An occupied commit slot faced by admission, boundary drain and ending.
        //◆   Warrants:   No later producer overwrites or re-proposes over the original payload, observations and
        //◆               decision.
        [Fact]
        public void Pending_IsNeverProposedOverByADrainOrALaterWrite()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use a neutral scripted proposal.
                //◇   Because:    A coincidental terminal election must not mask the occupied-slot case.
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null);
                CommandAdmission admission = LifecycleValues.Admission("line-1", 1, 100,
                    EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText);
                AcceptAdmission(arranged, admission);

                CommandObservations observations = LifecycleValues.Observations("provider-1", 180,
                    LifecycleValues.Session("session-1", 1), true);
                ObjectiveResult failed = LifecycleValues.Result(ObjectiveResultKind.Failed, observations);
                ExecutionDecision frozen = LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(1, true, 0), null);
                arranged.Outcomes.Script(frozen);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Hold the original append and both re-drives unacknowledged.
                //◇   Because:    The ending must encounter the same occupied slot as the competing admission.
                arranged.Record.Script(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain,
                    FactWriteStatus.Uncertain);
                arranged.Subject.RecordResult(admission.Reference, null, failed,
                    arranged.CallerCut(CallerBound), CancellationToken.None);

                PendingCommandCommit retained = arranged.Standing.ReadPendingCommit();
                Assert.NotNull(retained);
                Assert.Same(failed, retained.Result);
                Assert.Same(frozen, retained.Decision);
                int proposals = arranged.Outcomes.Proposals.Count;

                arranged.Cleanup.Losses.Add(LifecycleValues.Loss(2, BrowserLossKind.ControlDisconnected, 5100,
                    1200, "session-1", 1));
                CommandWriteAnswer blockedAdmit = arranged.Subject.Admit(LifecycleValues.Admission("line-2", 2,
                    200, EffectiveClassification.Blocking, CommandIntent.ActivateTarget),
                    arranged.CallerCut(CallerBound), CancellationToken.None);

                Assert.NotEqual(FactWriteStatus.Committed, blockedAdmit.Write.Status);
                Assert.Same(retained, arranged.Standing.ReadPendingCommit());
                Assert.Same(failed, arranged.Standing.ReadPendingCommit().Result);
                Assert.Same(observations, arranged.Standing.ReadPendingCommit().Result.Observations);
                Assert.Same(frozen, arranged.Standing.ReadPendingCommit().Decision);
                Assert.Equal(proposals, arranged.Outcomes.Proposals.Count);
                Assert.Empty(arranged.Record.Lifecycles);
                Assert.Single(arranged.Record.Admitted);

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Contains(ReleaseBlocker.WritersOwed, ended.Blockers);
                Assert.Same(retained, arranged.Standing.ReadPendingCommit());
                Assert.Same(frozen, arranged.Standing.ReadPendingCommit().Decision);
                Assert.Equal(proposals, arranged.Outcomes.Proposals.Count);

                Assert.Equal(FactWriteStatus.Committed, arranged.Subject.SettlePendingCommandWrite(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Null(arranged.Standing.ReadPendingCommit());
                Assert.Equal(1, arranged.Standing.ReadCommandSummary().SoftFailureCount);
                Assert.Equal(OwedLineFacts.None, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Single(arranged.Record.Lifecycles);
            }
        }

        [Fact]
        public void Boundary_StopsAtItsFirstUnacceptedAppendAndAdvancesThatLossOnAcknowledgement()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null);
                arranged.Cleanup.Losses.Add(LifecycleValues.Loss(1, BrowserLossKind.ControlDisconnected, 5101,
                    1100, "session-1", 1));
                arranged.Cleanup.Losses.Add(LifecycleValues.Loss(2, BrowserLossKind.MemberExited, 5102, 1150,
                    "session-1", 1));
                arranged.Record.Script(FactWriteStatus.Uncertain);

                //◆ BoundInference:
                //◆   From:       First loss append unknown with another loss already retained.
                //◆   Warrants:   The drain stops before the later loss. It already requested the exact first fact's
                //◆               window.
                Assert.Equal(OwedLineFacts.Owed, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                PendingCommandCommit retained = arranged.Standing.ReadPendingCommit();
                Assert.NotNull(retained);
                Assert.Equal(1L, retained.BoundarySequence);
                Assert.Equal(0L, arranged.Standing.ReadBoundaryCursor());
                Assert.Equal(1, arranged.Outcomes.Proposals.Count);
                Assert.Single(arranged.Record.Lifecycles);

                LifecycleFact askedForLoss = Assert.Single(arranged.Cleanup.BoundaryCauses);
                Assert.Same(retained.Lifecycle, askedForLoss);
                Assert.Null(askedForLoss.Command);
                Assert.Equal(1, CountJournal(arranged, "boundary"));

                Assert.Equal(OwedLineFacts.Owed, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Equal(1, arranged.Outcomes.Proposals.Count);
                Assert.Same(retained, arranged.Standing.ReadPendingCommit());
                Assert.Single(arranged.Cleanup.BoundaryCauses);

                //◆ BoundInference:
                //◆   From:       Acknowledgement of the exact retained first loss.
                //◆   Warrants:   Only that sequence advances and its original decision and window are not re-proposed.
                Assert.Equal(FactWriteStatus.Committed, arranged.Subject.SettlePendingCommandWrite(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Equal(1L, arranged.Standing.ReadBoundaryCursor());
                Assert.Null(arranged.Standing.ReadPendingCommit());
                Assert.Same(askedForLoss, arranged.Record.Lifecycles[arranged.Record.Lifecycles.Count - 1].Fact);
                Assert.Single(arranged.Cleanup.BoundaryCauses);

                Assert.Equal(OwedLineFacts.None, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Equal(1L, arranged.Cleanup.BoundaryReads[arranged.Cleanup.BoundaryReads.Count - 1]);
                Assert.Equal(2L, arranged.Standing.ReadBoundaryCursor());
                Assert.NotNull(FindBoundary(arranged, 5101));
                Assert.NotNull(FindBoundary(arranged, 5102));
                Assert.Equal(2, arranged.Outcomes.Proposals.Count);
                //◆ Invariant:    Keep member exit, control disconnect and page stop distinct.
                Assert.Equal(BoundaryObservationKind.ProcessExitObserved, FindBoundary(arranged, 5102)
                    .Fact.Observation);
                Assert.Equal(BoundaryKind.Chrome, FindBoundary(arranged, 5102).Fact.Boundary);
                Assert.Equal(BoundaryObservationKind.Disconnected, FindBoundary(arranged, 5101).Fact.Observation);
            }
        }

        [Fact]
        public void Reader_TreatsReadWithoutReaderAsUnavailableAndRetainsANonReadReader()
        {
            using (LifecycleUnderTest readWithoutReader = new LifecycleUnderTest())
            {
                readWithoutReader.SeedActivation(ExecutionDuration, 4);
                CommandAdmission admission = LifecycleValues.Admission("line-1", 1, 100,
                    EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText);
                AcceptAdmission(readWithoutReader, admission);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Clear the local accepted command state.
                //◇   Because:    The result must reach the named prefix probe.
                readWithoutReader.Record.OpenCommandsWithoutReader = true;
                CommandReference other = LifecycleValues.Command("line-other", 7);

                int proposals = readWithoutReader.Outcomes.Proposals.Count;
                CommandWriteAnswer owed = readWithoutReader.Subject.RecordResult(other, null,
                    LifecycleValues.Result(ObjectiveResultKind.Succeeded, LifecycleValues.Observations(
                        "provider-1", 200, LifecycleValues.Session("session-1", 1), true)),
                    readWithoutReader.CallerCut(CallerBound), CancellationToken.None);

                //◆ BoundInference:
                //◆   From:       Read without a returned reader.
                //◆   Warrants:   Unavailable result without custody or a new decision. A later complete empty read can
                //◆               establish absence.
                Assert.Equal(FactWriteStatus.Uncertain, owed.Write.Status);
                Assert.NotEqual(RecordFault.PrerequisiteMissing, owed.Write.Fault);
                Assert.Equal(proposals, readWithoutReader.Outcomes.Proposals.Count);
                Assert.Null(readWithoutReader.Standing.ReadOutstandingReader());
                Assert.True(readWithoutReader.Standing.TryClaimReader());
                readWithoutReader.Standing.ReleaseUnusedReaderClaim();

                readWithoutReader.Record.OpenCommandsWithoutReader = false;
                CommandWriteAnswer refused = readWithoutReader.Subject.RecordResult(other, null,
                    LifecycleValues.Result(ObjectiveResultKind.Succeeded, LifecycleValues.Observations(
                        "provider-1", 210, LifecycleValues.Session("session-1", 1), true)),
                    readWithoutReader.CallerCut(CallerBound), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, refused.Write.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, refused.Write.Fault);
            }

            using (LifecycleUnderTest nonReadWithReader = new LifecycleUnderTest())
            {
                nonReadWithReader.SeedActivation(ExecutionDuration, 4);
                AcceptUncertainCommand(nonReadWithReader);
                nonReadWithReader.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                //◆ BoundInference:
                //◆   From:       Non-Read with a returned reader.
                //◆   Warrants:   Retain the exact reader, drive its close and permit no other read before observed
                //◆               Retired.
                nonReadWithReader.Record.OpenCommandsStatus = RecordReadStatus.Incomplete;
                nonReadWithReader.Record.ReaderCloses.Enqueue(ReaderCloseStatus.Owed);
                int beforeEnd = nonReadWithReader.Record.Calls.Count;

                EndAnswer ended = nonReadWithReader.Subject.End(new EndRequest(
                    nonReadWithReader.Activation.Binding, "end-1", nonReadWithReader.CallerCut(CallerBound), false),
                    CancellationToken.None);

                //◆ BoundInference:
                //◆   From:       The one reader opened by the election's exact probe of the Uncertain final command.
                //◆   Warrants:   Its close is owed, so no later probe in this pass opens a replacement reader.
                Assert.Equal(new[] { "read-activation", "open-commands", "lifecycle" },
                    CallsFrom(nonReadWithReader, beforeEnd));
                Assert.Single(nonReadWithReader.Record.ReadersIssued);
                Assert.Equal(1, nonReadWithReader.Record.ReaderCloseCalls);
                Assert.Same(nonReadWithReader.Record.ReadersIssued[0],
                    nonReadWithReader.Standing.ReadOutstandingReader());
                Assert.False(nonReadWithReader.Standing.TryClaimReader());
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, ended.Blockers);
                Assert.Equal(0, nonReadWithReader.Record.CloseCalls);

                nonReadWithReader.Record.OpenCommandsStatus = RecordReadStatus.Read;
                int beforeRelease = nonReadWithReader.Record.Calls.Count;
                ReleaseAnswer released = nonReadWithReader.Subject.AwaitRelease(new AwaitReleaseRequest(
                    nonReadWithReader.Activation.Binding, null, nonReadWithReader.CallerCut(CallerBound)),
                    CancellationToken.None);
                Assert.Null(nonReadWithReader.Standing.ReadOutstandingReader());
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Equal(1, nonReadWithReader.Record.CloseCalls);
                //◆ BoundInference:
                //◆   From:       The releasing pass after the retained reader's retried close observed Retired.
                //◆   Warrants:   Seal and handoff need no new outcome probe. Only the original reader's two close
                //◆               attempts remain.
                Assert.Equal(new[] { "close-recording", "handoff", "close" },
                    CallsFrom(nonReadWithReader, beforeRelease));
                Assert.Single(nonReadWithReader.Record.ReadersIssued);
                Assert.Equal(2, nonReadWithReader.Record.ReaderCloseCalls);
            }
        }

        [Fact]
        public void Boundary_KeepsUnavailableAttributionOwedAndRecordsNormalNullAsUnknown()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null);
                arranged.Cleanup.Losses.Add(LifecycleValues.Loss(1, BrowserLossKind.PageClosed, 5201, 1300,
                    "session-1", 1));
                arranged.Lines.AttributionThrowsForSequence = 1L;

                int faultsBefore = arranged.Standing.ReadFaultGeneration();
                Assert.Equal(OwedLineFacts.Owed, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));

                //◆ BoundInference:
                //◆   From:       Reached attribution throw compared with a successful null.
                //◆   Warrants:   The throw leaves cursor and append owed. Null records unknown attribution while
                //◆               preserving the loss.
                Assert.Contains(1L, arranged.Lines.AttributionAsks);
                Assert.True(arranged.Standing.ReadFaultGeneration() > faultsBefore);
                Assert.Empty(arranged.Record.Lifecycles);
                Assert.Empty(arranged.Outcomes.Proposals);
                Assert.Equal(0L, arranged.Standing.ReadBoundaryCursor());
                Assert.Null(arranged.Standing.ReadPendingCommit());

                arranged.Lines.AttributionThrowsForSequence = 0L;
                Assert.Equal(OwedLineFacts.None, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));

                LifecycleSubmission unknown = FindBoundary(arranged, 5201);
                Assert.NotNull(unknown);
                Assert.Null(unknown.Fact.Command);
                Assert.Equal(1300L, unknown.Fact.Observed.ReceiptTick);
                Assert.Equal(1305L, unknown.Fact.Source.ReceiptTick);
                Assert.Equal(5201, unknown.Fact.Participant.Pid);
                Assert.Equal(LifecycleValues.Birth, unknown.Fact.Participant.StartTime);
                Assert.Equal("session-1", unknown.Fact.Session.SessionId);
                Assert.Equal(BoundaryKind.PageLifecycle, unknown.Fact.Boundary);
                Assert.Equal(BoundaryObservationKind.StopObserved, unknown.Fact.Observation);
                Assert.Equal(ObservedEffect.Unknown, unknown.Fact.Effect);
                Assert.Equal(1L, arranged.Standing.ReadBoundaryCursor());

                //◆ Invariant:    A later command cause remains its own fact. It does not rewrite the immutable earlier
                //◆               loss.
                CommandAdmission later = LifecycleValues.Admission("line-later", 5, 1400,
                    EffectiveClassification.Blocking, CommandIntent.ActivateTarget);
                AcceptAdmission(arranged, later);
                arranged.Cleanup.Losses.Add(LifecycleValues.Loss(2, BrowserLossKind.ControlDisconnected, 5202,
                    1500, "session-1", 1));
                arranged.Lines.AttributedBySequence[2L] = later.Reference;
                Assert.Equal(OwedLineFacts.None, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));

                Assert.Null(FindBoundary(arranged, 5201).Fact.Command);
                Assert.Equal("line-later", FindBoundary(arranged, 5202).Fact.Command.AdmissionId);
            }
        }

        [Fact]
        public void End_KeepsRunnerLossAdmissionOpenUntilItsFinalBrowserReadIsAcknowledged()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0), LifecycleValues.Proposal(TerminalOutcome.Succeeded,
                        1, 800, BasisKind.Lifecycle, "normal-ending"));
                arranged.Cleanup.BeforeProcessRetirement = () =>
                {
                    arranged.Cleanup.BeforeProcessRetirement = null;
                    arranged.Cleanup.BoundaryReading = BoundaryReadingStatus.Unavailable;
                };

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.True(ended.ReleaseOwed);
                Assert.Contains(ReleaseBlocker.BrowserOwed, ended.Blockers);
                Assert.Empty(arranged.Record.Closures);
                TerminalSnapshot accepted = ended.Terminal;
                Assert.NotNull(accepted);
                int admittedWindows = arranged.Cleanup.AdmittedBoundaryCauses.Count;
                ObservationTime received = arranged.Host.ReadClock().Observed;
                var runner = LifecycleValues.Process(1111);

                Assert.Equal(ObservationAnswer.Recorded, arranged.Subject.ObserveBoundary(
                    new BoundaryObservationRequest("invocation-1", arranged.Activation.Binding,
                        BoundaryKind.Runner, BoundaryObservationKind.Disconnected, runner, received),
                    CancellationToken.None));
                Assert.Equal(ObservationAnswer.Recorded, arranged.Subject.ObserveBoundary(
                    new BoundaryObservationRequest("invocation-1", arranged.Activation.Binding,
                        BoundaryKind.Runner, BoundaryObservationKind.ProcessExitObserved, runner, received, true),
                    CancellationToken.None));
                int runnerFacts = 0;
                foreach (LifecycleSubmission submission in arranged.Record.Lifecycles)
                    if (submission.Fact.Participant != null && submission.Fact.Participant.Pid == runner.Pid)
                        runnerFacts++;
                Assert.Equal(2, runnerFacts);
                Assert.Empty(arranged.Record.Closures);
                Assert.Same(accepted, arranged.Standing.ReadAcceptedTerminal());

                arranged.Cleanup.BoundaryReading = BoundaryReadingStatus.Read;
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, accepted.Identity, arranged.CallerCut(CallerBound)),
                    CancellationToken.None);

                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Same(accepted, arranged.Standing.ReadAcceptedTerminal());
                Assert.True(arranged.Record.Calls.LastIndexOf("lifecycle")
                    < arranged.Record.Calls.IndexOf("close-recording"));
                Assert.Equal(admittedWindows, arranged.Cleanup.AdmittedBoundaryCauses.Count);
            }
        }

        [Fact]
        public void End_KeepsTheSealOwedUntilItsPostRetirementBoundaryReadAnswers()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0), LifecycleValues.Proposal(TerminalOutcome.Succeeded,
                        1, 800, BasisKind.Lifecycle, "normal-ending"));
                arranged.Cleanup.BeforeProcessRetirement = () =>
                {
                    arranged.Cleanup.BeforeProcessRetirement = null;
                    arranged.Cleanup.Losses.Add(LifecycleValues.Loss(7, BrowserLossKind.ControlDisconnected,
                        5307, 1700, "session-late", 1));
                    arranged.Cleanup.BoundaryReading = BoundaryReadingStatus.Unavailable;
                };

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.True(ended.ReleaseOwed);
                Assert.Contains(ReleaseBlocker.BrowserOwed, ended.Blockers);
                Assert.Empty(arranged.Record.Closures);
                Assert.Empty(arranged.Record.Handoffs);
                Assert.Equal(0, arranged.Record.CloseCalls);
                Assert.Equal(0L, arranged.Standing.ReadBoundaryCursor());
                TerminalSnapshot accepted = arranged.Standing.ReadAcceptedTerminal();
                Assert.NotNull(accepted);
                int admittedWindows = arranged.Cleanup.AdmittedBoundaryCauses.Count;

                arranged.Cleanup.BoundaryReading = BoundaryReadingStatus.Read;
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, accepted.Identity, arranged.CallerCut(CallerBound)),
                    CancellationToken.None);

                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Equal(7L, arranged.Standing.ReadBoundaryCursor());
                Assert.NotNull(FindBoundary(arranged, 5307));
                Assert.Same(accepted, arranged.Standing.ReadAcceptedTerminal());
                Assert.Equal(admittedWindows, arranged.Cleanup.AdmittedBoundaryCauses.Count);
            }
        }

        [Fact]
        public void End_RetainsTheExactLateLossUntilAcknowledgement_AndAdmitsNoWindowAfterCaptureRetires()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0), LifecycleValues.Proposal(TerminalOutcome.Succeeded,
                        1, 800, BasisKind.Lifecycle, "normal-ending"));
                arranged.Cleanup.BeforeProcessRetirement = () =>
                {
                    arranged.Cleanup.BeforeProcessRetirement = null;
                    arranged.Cleanup.Losses.Add(LifecycleValues.Loss(7, BrowserLossKind.ControlDisconnected,
                        5307, 1700, "session-late", 1));
                    arranged.Record.Script(FactWriteStatus.Uncertain);
                };

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.True(ended.ReleaseOwed);
                Assert.Empty(arranged.Record.Closures);
                Assert.Empty(arranged.Record.Handoffs);
                Assert.Equal(0, arranged.Record.CloseCalls);
                PendingCommandCommit retained = arranged.Standing.ReadPendingCommit();
                Assert.NotNull(retained);
                Assert.Equal(7L, retained.BoundarySequence);
                Assert.Null(retained.Decision);
                Assert.Equal(0L, arranged.Standing.ReadBoundaryCursor());
                LifecycleFact original = retained.Lifecycle;
                TerminalSnapshot accepted = arranged.Standing.ReadAcceptedTerminal();
                int admittedWindows = arranged.Cleanup.AdmittedBoundaryCauses.Count;
                arranged.Cleanup.Losses.Add(LifecycleValues.Loss(8, BrowserLossKind.MemberExited,
                    5308, 1800, "session-late", 1));

                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, accepted.Identity, arranged.CallerCut(CallerBound)),
                    CancellationToken.None);

                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Null(arranged.Standing.ReadPendingCommit());
                Assert.Equal(8L, arranged.Standing.ReadBoundaryCursor());
                Assert.Same(original, FindBoundary(arranged, 5307).Fact);
                Assert.NotNull(FindBoundary(arranged, 5308));
                Assert.Same(accepted, arranged.Standing.ReadAcceptedTerminal());
                Assert.Equal(admittedWindows, arranged.Cleanup.AdmittedBoundaryCauses.Count);
            }
        }

        [Fact]
        public void End_ReportsAKickFaultWithoutHoldingTheAcceptedHandoffOpen()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 901, BasisKind.Lifecycle, "end"));
                arranged.Host.KickFailure = new InvalidOperationException("the launch thread did not start");
                ExecutionBinding binding = arranged.Activation.Binding;
                CancellationToken token = CancellationToken.None;

                EndAnswer ended = arranged.Subject.End(new EndRequest(binding, "end-1",
                    arranged.CallerCut(CallerBound), false), token);

                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.Equal(TerminalOutcome.Succeeded, ended.Terminal.Outcome);
                Assert.Empty(ended.Blockers);
                Assert.False(ended.ReleaseOwed);
                Assert.Equal(LifecycleFaultStep.Kick, ended.LastFault.Step);
                Assert.Equal(1, arranged.Record.CloseCalls);
                Assert.Single(arranged.Record.Handoffs);

                ReleaseAnswer retried = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(binding,
                    ended.Terminal.Identity, arranged.CallerCut(CallerBound)), token);
                Assert.Equal(ReleaseStatus.Released, retried.Status);
                Assert.Equal(1, arranged.Record.CloseCalls);
                Assert.Single(arranged.Record.Handoffs);
            }
        }

        //◆ BoundInference:
        //◆   From:       A release already observed, then a request naming another terminal.
        //◆   Warrants:   Refused. The unnamed request and the accepted terminal's own name stay Released, and no ask
        //◆               repeats the close, the seal or the handoff.
        [Fact]
        public void AwaitRelease_RefusesAnotherNamedTerminalAfterRelease()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 901, BasisKind.Lifecycle, "end"));
                ExecutionBinding binding = arranged.Activation.Binding;
                CancellationToken token = CancellationToken.None;

                EndAnswer ended = arranged.Subject.End(new EndRequest(binding, "end-1",
                    arranged.CallerCut(CallerBound), false), token);
                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.Empty(ended.Blockers);
                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
                string accepted = ended.Terminal.Identity;
                string another = accepted + "-another";

                ReleaseAnswer foreign = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(binding, another,
                    arranged.CallerCut(CallerBound)), token);
                Assert.Equal(ReleaseStatus.Refused, foreign.Status);
                Assert.Empty(foreign.Blockers);

                Assert.Equal(ReleaseStatus.Released, arranged.Subject.AwaitRelease(new AwaitReleaseRequest(binding,
                    accepted, arranged.CallerCut(CallerBound)), token).Status);
                Assert.Equal(ReleaseStatus.Released, arranged.Subject.AwaitRelease(new AwaitReleaseRequest(binding,
                    null, arranged.CallerCut(CallerBound)), token).Status);
                Assert.Equal(1, arranged.Record.CloseCalls);
                Assert.Single(arranged.Record.Closures);
                Assert.Single(arranged.Record.Handoffs);
            }
        }

        //◆ BoundInference:
        //◆   From:       A request naming a terminal while none is accepted, whose own pass installs another one and
        //◆               reaches release.
        //◆   Warrants:   Refused, with the execution released under the terminal the Record acknowledged. The same
        //◆               name stays Refused. The unnamed request and the accepted name are Released without a second
        //◆               close, seal, handoff or participant retirement.
        [Fact]
        public void AwaitRelease_RefusesAnotherNamedTerminalWhenItsOwnPassInstallsTheAcceptedOne()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                ExecutionBinding binding = EndWithTheNormalTerminalStillOwed(arranged);
                CancellationToken token = CancellationToken.None;

                arranged.Lines.StandingOwed = OwedLineFacts.None;
                ReleaseAnswer foreign = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(binding,
                    "terminal-never-accepted", arranged.CallerCut(CallerBound)), token);

                TerminalSnapshot installed = arranged.Standing.ReadAcceptedTerminal();
                Assert.NotNull(installed);
                Assert.NotEqual("terminal-never-accepted", installed.Identity);
                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
                Assert.Equal(ReleaseStatus.Refused, foreign.Status);
                Assert.Empty(foreign.Blockers);
                int browserRetirements = arranged.Cleanup.BrowserRetireCalls;
                int processRetirements = arranged.Cleanup.ProcessRetireCalls;
                int captureRetirements = arranged.Cleanup.CaptureRetireCalls;

                Assert.Equal(ReleaseStatus.Refused, arranged.Subject.AwaitRelease(new AwaitReleaseRequest(binding,
                    "terminal-never-accepted", arranged.CallerCut(CallerBound)), token).Status);
                Assert.Equal(ReleaseStatus.Released, arranged.Subject.AwaitRelease(new AwaitReleaseRequest(binding,
                    null, arranged.CallerCut(CallerBound)), token).Status);
                Assert.Equal(ReleaseStatus.Released, arranged.Subject.AwaitRelease(new AwaitReleaseRequest(binding,
                    installed.Identity, arranged.CallerCut(CallerBound)), token).Status);
                Assert.Same(installed, arranged.Standing.ReadAcceptedTerminal());
                Assert.Equal(1, arranged.Record.CloseCalls);
                Assert.Single(arranged.Record.Closures);
                Assert.Single(arranged.Record.Handoffs);
                Assert.Equal(browserRetirements, arranged.Cleanup.BrowserRetireCalls);
                Assert.Equal(processRetirements, arranged.Cleanup.ProcessRetireCalls);
                Assert.Equal(captureRetirements, arranged.Cleanup.CaptureRetireCalls);
            }
        }

        //◆ BoundInference:
        //◆   From:       A request naming, before this owner holds any terminal, the one its own pass then installs.
        //◆   Warrants:   Released. A name is compared only with an accepted terminal, so naming the winner early
        //◆               still makes progress.
        [Fact]
        public void AwaitRelease_ReleasesTheNamedTerminalItsOwnPassInstalls()
        {
            string winner;
            using (var rehearsal = new LifecycleUnderTest())
            {
                ExecutionBinding rehearsed = EndWithTheNormalTerminalStillOwed(rehearsal);
                rehearsal.Lines.StandingOwed = OwedLineFacts.None;
                Assert.Equal(ReleaseStatus.Released, rehearsal.Subject.AwaitRelease(new AwaitReleaseRequest(
                    rehearsed, null, rehearsal.CallerCut(CallerBound)), CancellationToken.None).Status);
                winner = rehearsal.Standing.ReadAcceptedTerminal().Identity;
            }

            using (var arranged = new LifecycleUnderTest())
            {
                ExecutionBinding binding = EndWithTheNormalTerminalStillOwed(arranged);
                arranged.Lines.StandingOwed = OwedLineFacts.None;

                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(binding, winner,
                    arranged.CallerCut(CallerBound)), CancellationToken.None);

                Assert.Equal(winner, arranged.Standing.ReadAcceptedTerminal().Identity);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
                Assert.Equal(1, arranged.Record.CloseCalls);
                Assert.Single(arranged.Record.Handoffs);
            }
        }

        //◆ Scope:        Leaves a normal End owed on its line facts, so admission is closed and no terminal is
        //◆               accepted yet.
        private static ExecutionBinding EndWithTheNormalTerminalStillOwed(LifecycleUnderTest arranged)
        {
            arranged.SeedActivation(ExecutionDuration, 4);
            arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                LifecycleValues.Summary(0, false, 0),
                LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 400, BasisKind.Lifecycle, "end"));
            arranged.Lines.StandingOwed = OwedLineFacts.Owed;
            EndAnswer owed = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                arranged.CallerCut(CallerBound), false), CancellationToken.None);
            Assert.Contains(ReleaseBlocker.LineFactsOwed, owed.Blockers);
            Assert.Null(arranged.Standing.ReadAcceptedTerminal());
            Assert.Equal(LifecyclePhase.Ending, arranged.Standing.ReadPhase());
            return arranged.Activation.Binding;
        }

        [Fact]
        public void AwaitRelease_RequiresJoinedCaptureAndExactEvidenceFailureBeforeCommandsOnlyRelease()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 902, BasisKind.Lifecycle, "end"));
                arranged.Cleanup.CaptureRetirement = CaptureStanding.Degraded;
                arranged.Cleanup.CaptureRetirementFault = RecordFault.Unestablished;
                ExecutionBinding binding = arranged.Activation.Binding;
                CancellationToken token = CancellationToken.None;
                EndAnswer end = arranged.Subject.End(new EndRequest(binding, "end-1",
                    arranged.CallerCut(CallerBound), true), token);
                Assert.Equal(TerminalOutcome.Failed, end.Terminal.Outcome);
                Assert.Contains(ReleaseBlocker.CaptureOwed, end.Blockers);
                Assert.Empty(arranged.Record.Handoffs);
                Assert.Equal(0, arranged.Record.CloseCalls);

                var request = new AwaitReleaseRequest(binding, end.Terminal.Identity,
                    arranged.CallerCut(CallerBound));
                arranged.Evidence.EvidenceEndUnestablished = true;
                arranged.Cleanup.CaptureRetirement = CaptureStanding.Owed;
                Assert.Contains(ReleaseBlocker.CaptureOwed, arranged.Subject.AwaitRelease(request, token).Blockers);
                Assert.Empty(arranged.Record.Handoffs);

                arranged.Cleanup.CaptureRetirement = CaptureStanding.Degraded;
                Assert.True(arranged.Standing.TryBeginDiagnostics());
                try
                {
                    Assert.Equal(ReleaseStatus.Owed, arranged.Subject.AwaitRelease(request, token).Status);
                    Assert.Empty(arranged.Record.Handoffs);
                    Assert.Equal(0, arranged.Record.CloseCalls);
                }
                finally { arranged.Standing.EndDiagnostics(); }

                arranged.Record.CommandsClosed = false;
                ReleaseAnswer closeOwed = arranged.Subject.AwaitRelease(request, token);
                Assert.Equal(ReleaseStatus.Owed, closeOwed.Status);
                Assert.Null(closeOwed.Terminal);
                Assert.Equal(ReleaseBlocker.RecordCloseOwed, Assert.Single(closeOwed.Blockers));
                HandoffFact handoff = Assert.Single(arranged.Record.Handoffs);
                Assert.Equal(end.Terminal.Basis.FactId, handoff.Terminal.FactId);
                Assert.Equal(ObservedEffect.Observed, handoff.ForegroundCleanup);
                Assert.Null(handoff.Capture);
                Assert.Null(handoff.Evidence);
                Assert.Equal(RecordFault.Unestablished, handoff.EvidenceFault);
                Assert.Equal(1, arranged.Record.CloseCalls);

                bool diagnosticsEntered = false;
                arranged.Record.BeforeHandleClose = () =>
                {
                    diagnosticsEntered = arranged.Standing.TryBeginDiagnostics();
                    if (diagnosticsEntered) arranged.Standing.EndDiagnostics();
                    ((ILineFactRecording)arranged.Subject).RememberFault(
                        new InvalidOperationException("late capture stop observation"),
                        LifecycleFaultStep.CaptureBoundary);
                };
                arranged.Record.CommandsClosed = true;
                ReleaseAnswer released = arranged.Subject.AwaitRelease(request, token);
                arranged.Record.BeforeHandleClose = null;
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.False(diagnosticsEntered);
                Assert.Equal(LifecycleFaultStep.CaptureBoundary, released.LastFault.Step);
                Assert.Equal(2, arranged.Record.CloseCalls);
                Assert.Single(arranged.Record.Handoffs);
                arranged.Evidence.EvidenceEndUnestablished = false;
                int captureCalls = arranged.Cleanup.CaptureRetireCalls;
                int diagnosticReads = arranged.Cleanup.DiagnosticReads.Count;

                EndAnswer repeated = arranged.Subject.End(new EndRequest(binding, "end-repeat",
                    arranged.CallerCut(CallerBound), false), token);
                Assert.Empty(repeated.Blockers);
                Assert.Equal(end.Terminal.Identity, repeated.Terminal.Identity);
                arranged.Subject.AdvanceLifecycle();
                Assert.Equal(RunRetireStatus.Retired, arranged.Subject.Retire(
                    new RunRetireRequest(arranged.CallerCut(CallerBound)), token).Status);
                Assert.Equal(captureCalls, arranged.Cleanup.CaptureRetireCalls);
                Assert.Equal(diagnosticReads, arranged.Cleanup.DiagnosticReads.Count);
            }
        }

        //◆ Scope:
        //◆   Covers:     A Commands-only fault on the combined history read, with an accepted or lost handoff
        //◆               acknowledgement and one owed Record close, beside a healthy read control.
        //◆   Excludes:   The Evidence result Record selects. The Record unit owns the stored row.
        [Fact]
        public void AwaitRelease_ClosesTheRecordAfterADelegatedHandoff_WithoutAskingForTheRecordSources()
        {
            var cases = new[]
            {
                (ReadFault: RecordFault.IoFailure, LostAcknowledgment: false),
                (ReadFault: RecordFault.IoFailure, LostAcknowledgment: true),
                (ReadFault: RecordFault.None, LostAcknowledgment: false)
            };
            foreach (var course in cases)
            {
                using (LifecycleUnderTest arranged = new LifecycleUnderTest())
                {
                    arranged.SeedActivation(ExecutionDuration, 4);
                    arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                        LifecycleValues.Summary(0, false, 0),
                        LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 900, BasisKind.Lifecycle, "end"));
                    arranged.Record.CommandsClosed = false;
                    arranged.Record.EvidenceClosed = true;
                    arranged.Record.LoseNextHandoffAcknowledgment = course.LostAcknowledgment;
                    arranged.Record.CommandsReadFault = course.ReadFault;

                    EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                        arranged.CallerCut(CallerBound), true), CancellationToken.None);
                    Assert.Equal(EndStatus.TerminalReported, ended.Status);
                    Assert.Equal(TerminalOutcome.Failed, ended.Terminal.Outcome);
                    //◆ BoundInference:
                    //◆   From:       A submitted handoff with no Evidence extent and fault None, and no source read.
                    //◆   Warrants:   The caller delegated the Evidence selection to Record and copied no read fault.
                    HandoffFact submitted = Assert.Single(arranged.Record.Handoffs);
                    Assert.Null(submitted.Evidence);
                    Assert.Equal(RecordFault.None, submitted.EvidenceFault);
                    Assert.DoesNotContain("read-sources", arranged.Record.Calls);

                    if (course.LostAcknowledgment)
                    {
                        Assert.Contains(ReleaseBlocker.WritersOwed, ended.Blockers);
                        Assert.Contains(ReleaseBlocker.HandoffOwed, ended.Blockers);
                        Assert.Equal(0, arranged.Record.CloseCalls);

                        ReleaseAnswer firstClose = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                            arranged.Activation.Binding, ended.Terminal.Identity, arranged.CallerCut(CallerBound)),
                            CancellationToken.None);
                        Assert.Equal(ReleaseStatus.Owed, firstClose.Status);
                        Assert.Equal(ReleaseBlocker.RecordCloseOwed, Assert.Single(firstClose.Blockers));
                        Assert.Equal(2, arranged.Record.Handoffs.Count);
                        Assert.Same(submitted, arranged.Record.Handoffs[1]);
                    }
                    else
                    {
                        Assert.Equal(ReleaseBlocker.RecordCloseOwed, Assert.Single(ended.Blockers));
                    }
                    Assert.Equal(1, arranged.Record.CloseCalls);

                    arranged.Record.CommandsClosed = true;
                    ReleaseAnswer retry = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                        arranged.Activation.Binding, ended.Terminal.Identity, arranged.CallerCut(CallerBound)),
                        CancellationToken.None);

                    Assert.True(retry.Status == ReleaseStatus.Released && arranged.Record.CloseCalls == 2,
                        "history read " + course.ReadFault + ": release=" + retry.Status + ", blockers="
                        + string.Join(",", retry.Blockers) + ", close calls=" + arranged.Record.CloseCalls);
                    Assert.Equal(course.LostAcknowledgment ? 2 : 1, arranged.Record.Handoffs.Count);
                    Assert.DoesNotContain("read-sources", arranged.Record.Calls);
                }
            }
        }

        [Fact]
        public void LineReaderDebt_BecomesRecordCloseOwedWithoutBlockingHealthyAdmission()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 1, 900, BasisKind.Lifecycle, "end"));
                arranged.Lines.StandingOwed = OwedLineFacts.ReaderOwed;

                //◆ BoundInference:
                //◆   From:       Reader close owed after all line facts settle.
                //◆   Warrants:   Otherwise healthy admission proceeds, while release reports RecordCloseOwed. Separate
                //◆               unsettled facts still gate admission.
                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null));
                CommandWriteAnswer admitted = arranged.Subject.Admit(LifecycleValues.Admission("line-1", 1, 100,
                    EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText),
                    arranged.CallerCut(CallerBound), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, admitted.Write.Status);

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, ended.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.LineFactsOwed, ended.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.LineFactRefused, ended.Blockers);
                Assert.True(ended.ReleaseOwed);
                Assert.Equal(0, arranged.Record.CloseCalls);
                Assert.Empty(arranged.Record.Handoffs);

                ReleaseAnswer owed = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Owed, owed.Status);
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, owed.Blockers);
                Assert.NotEqual(LifecyclePhase.Released, arranged.Standing.ReadPhase());

                arranged.Lines.StandingOwed = OwedLineFacts.None;
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
                Assert.Equal(1, arranged.Record.CloseCalls);

                Assert.Equal(OwedLineFacts.None, arranged.Lines.StandingOwed);
                arranged.Lines.StandingOwed = OwedLineFacts.Owed;
                Assert.NotEqual(OwedLineFacts.None, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
            }
        }

        //◆ BoundInference:
        //◆   From:       A controlled original deadline wake followed by ending passes.
        //◆   Warrants:   Request stop first, then ask for the original cause's window before capture retirement. After
        //◆               the first window and terminal are accepted, later passes do not ask again.
        //◆   LeavesOpen: Actual retained footage.
        [Fact]
        public void Deadline_RecordsItsBoundaryWindowAfterSourceStopAndBeforeRetirement()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                Assert.Equal(TimeSpan.FromMinutes(20), arranged.Activation.Settings.ExecutionDuration);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 1200, BasisKind.Lifecycle, "deadline"));
                arranged.Record.CommandsClosed = false;

                arranged.Time.Advance(TimeSpan.FromMinutes(20));
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Deliver the deadline timer alone.
                //◇   Because:    Delivering every enabled wake would run the ending before its own work could be
                //◇               isolated.
                Assert.True(arranged.Time.TimerAt(0).Fire());

                Assert.Equal(new[] { "start", "stop" }, arranged.Cleanup.CaptureJournal.ToArray());
                Assert.Empty(arranged.Cleanup.BoundaryCauses);
                Assert.Equal(0, arranged.Cleanup.CaptureRetireCalls);
                LifecycleFact cause = arranged.Standing.ReadEndingCause();
                Assert.NotNull(cause);
                Assert.Equal(LifecycleFactKind.Deadline, cause.Kind);

                Assert.True(arranged.Time.FireEnabledTimers() > 0);

                Assert.Equal(new[] { "start", "stop", "boundary", "retire" },
                    arranged.Cleanup.CaptureJournal.GetRange(0, 4).ToArray());
                LifecycleFact asked = Assert.Single(arranged.Cleanup.BoundaryCauses);
                Assert.Same(cause, asked);
                Assert.Same(arranged.Standing.ReadAdmissionClosure(), asked.Observed);
                Assert.Null(asked.Command);
                Assert.Equal(1, arranged.Cleanup.BoundaryCuts.Count);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Check both cuts against the arranged clock.
                //◇   Because:    A nonzero timestamp alone cannot distinguish the new ending budget from the already
                //◇               elapsed execution cut.
                MonotonicCut executionCut = arranged.ExecutionCut();
                Assert.True(executionCut.Lapsed(arranged.Time.GetElapsedTime(executionCut.EntryTimestamp)));
                MonotonicCut receivedCut = arranged.Cleanup.BoundaryCuts[0];
                Assert.False(receivedCut.Lapsed(arranged.Time.GetElapsedTime(receivedCut.EntryTimestamp)));

                Assert.Equal(1, arranged.Cleanup.CaptureRetireCalls);
                ReleaseAnswer owed = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Owed, owed.Status);
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, owed.Blockers);
                Assert.Same(cause, arranged.Standing.ReadEndingCause());
                Assert.Single(arranged.Cleanup.BoundaryCauses);
                Assert.Equal(1, CountJournal(arranged, "boundary"));

                arranged.Record.CommandsClosed = true;
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
                Assert.Single(arranged.Cleanup.BoundaryCauses);
                Assert.Equal(1, CountJournal(arranged, "boundary"));
            }
        }

        //◆ BoundInference:
        //◆   From:       A normal end with no window request.
        //◆   Warrants:   That absence does not block release.
        [Fact]
        public void NormalEnd_RequestsNoExecutionBoundaryFootage()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 700, BasisKind.Lifecycle, "end"));

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.Equal(LifecycleFactKind.NormalEnd, arranged.Standing.ReadEndingCause().Kind);
                Assert.Empty(arranged.Cleanup.BoundaryCauses);
                Assert.Equal(0, CountJournal(arranged, "boundary"));
                Assert.Empty(ended.Blockers);
                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
            }
        }

        [Fact]
        public void SessionDiagnostics_DrainIdleConsoleDuringTheRunAndAcknowledgeOnlyWhatIsDurable()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                //◆ BoundInference:
                //◆   From:       Scripted callbacks while execution is live and idle.
                //◆   Warrants:   The owned pace preserves their session, original observations and observer coverage
                //◆               without touching Commands.
                Assert.Equal(LifecyclePhase.Admitting, arranged.Standing.ReadPhase());
                Assert.Empty(arranged.Lines.Runs);

                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(1, "session-1", 1,
                    "console.error", "idle boom", 400));
                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(2, "session-1", 1,
                    "pageerror", "late throw", 450));

                Assert.True(arranged.Time.TimerAt(1).Fire());

                UnassignedDiagnostics batch = Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(2, batch.Diagnostics.Length);
                Assert.Equal("console.error", batch.Diagnostics[0].Kind);
                Assert.Equal("idle boom", batch.Diagnostics[0].Message);
                Assert.Equal(LifecycleValues.At(400).ReceiptTick, batch.Diagnostics[0].Observed.ReceiptTick);
                Assert.Equal("pageerror", batch.Diagnostics[1].Kind);
                Assert.Equal(LifecycleValues.At(450).ReceiptTick, batch.Diagnostics[1].Observed.ReceiptTick);
                Assert.Equal("session-1", batch.Session.SessionId);
                Assert.Equal(1, batch.Session.Occurrence);
                Assert.Equal(DiagnosticsCollection.Observed, batch.Collection);
                Assert.Equal(2L, batch.Received);
                Assert.Equal(0L, batch.Dropped);
                Assert.Equal(0L, batch.DroppedBytes);
                Assert.True(batch.CountsExact);
                Assert.Equal(0, batch.CallbacksActing);
                Assert.Equal(LifecycleValues.At(400).ReceiptTick, batch.Observed.ReceiptTick);

                Assert.Equal(2L, arranged.Standing.ReadDiagnosticsCursor());
                Assert.Null(arranged.Standing.ReadPendingDiagnostics());
                //◆ BoundInference:
                //◆   From:       A pull from zero, then from the acknowledged cursor.
                //◆   Warrants:   The later read tests whole-prefix drain. Only an accepted row permits producer
                //◆               acknowledgement.
                Assert.Equal(new long[] { 0L, 2L }, arranged.Cleanup.DiagnosticReads.ToArray());

                Assert.Null(arranged.Standing.ReadPendingCommit());
                Assert.Empty(arranged.Record.Lifecycles);
                Assert.Equal(0, arranged.Record.CloseCalls);

                Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(new long[] { 0L, 2L, 2L }, arranged.Cleanup.DiagnosticReads.ToArray());
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Arrange A1, B2 and A3 in one reading.
        //◇   Because:    Acknowledging the two A events together would let the producer discard B2 before it was
        //◇               recorded.
        [Fact]
        public void SessionDiagnostics_BatchOneContiguousSessionPrefixWithoutSkippingAnInterleavedSession()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(1, "session-A", 1,
                    "console.log", "a-one", 500));
                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(2, "session-B", 1,
                    "console.log", "b-two", 510));
                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(3, "session-A", 1,
                    "console.log", "a-three", 520));

                Assert.True(arranged.Time.TimerAt(1).Fire());

                Assert.Equal(3, arranged.Evidence.Accepted.Count);
                Assert.Equal("session-A", arranged.Evidence.Accepted[0].Session.SessionId);
                Assert.Equal("a-one", Assert.Single(arranged.Evidence.Accepted[0].Diagnostics).Message);
                Assert.Equal("session-B", arranged.Evidence.Accepted[1].Session.SessionId);
                Assert.Equal("b-two", Assert.Single(arranged.Evidence.Accepted[1].Diagnostics).Message);
                Assert.Equal("session-A", arranged.Evidence.Accepted[2].Session.SessionId);
                Assert.Equal("a-three", Assert.Single(arranged.Evidence.Accepted[2].Diagnostics).Message);
                Assert.Equal(3L, arranged.Standing.ReadDiagnosticsCursor());
                //◆ BoundInference:
                //◆   From:       Three distinct accepted identities in the scripted course.
                //◆   Warrants:   The interleaved prefixes are individually recorded in order before sealing.
                Assert.Equal(3, arranged.Evidence.Stored.Count);
                Assert.Equal(3, new System.Collections.Generic.HashSet<string>(
                    arranged.Evidence.Stored).Count);

                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 600, BasisKind.Lifecycle, "end"));
                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "request-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Null(arranged.Standing.ReadPendingDiagnostics());
                Assert.DoesNotContain(ReleaseBlocker.RecordCloseOwed, ended.Blockers);
                Assert.Single(arranged.Record.Closures);
            }
        }

        [Fact]
        public void SessionDiagnostics_RetryTheExactUnknownBatchAndNeverReleaseItsCursorEarly()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(7, "session-1", 1,
                    "console.warn", "unknown reply", 600));
                arranged.Evidence.Script(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain);

                Assert.True(arranged.Time.TimerAt(1).Fire());

                Assert.Empty(arranged.Evidence.Accepted);
                Assert.Equal(0L, arranged.Standing.ReadDiagnosticsCursor());
                PendingSessionDiagnostics retained = arranged.Standing.ReadPendingDiagnostics();
                Assert.NotNull(retained);
                Assert.Equal(7L, retained.LastSequence);
                UnassignedDiagnostics original = Assert.Single(arranged.Evidence.Submissions);

                //◆ BoundInference:
                //◆   From:       An unknown reply and exact resubmission.
                //◆   Warrants:   The original batch and observations remain owed without another producer read.
                //◆               Acceptance advances only its carried sequence.
                Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Equal(2, arranged.Evidence.Submissions.Count);
                Assert.Same(original, arranged.Evidence.Submissions[1]);
                Assert.Same(retained, arranged.Standing.ReadPendingDiagnostics());
                Assert.Equal(new long[] { 0L }, arranged.Cleanup.DiagnosticReads.ToArray());

                Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Same(original, arranged.Evidence.Submissions[2]);
                Assert.Equal(7L, arranged.Standing.ReadDiagnosticsCursor());
                Assert.Null(arranged.Standing.ReadPendingDiagnostics());
                Assert.Same(original, Assert.Single(arranged.Evidence.Accepted));
            }
        }

        [Fact]
        public void End_AdmitsNoNewDiagnosticsWorkAfterCleanupSpendsItsOriginalCallerCut()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                MonotonicCut caller = arranged.CallerCut(TimeSpan.FromSeconds(1));
                arranged.Cleanup.BeforeProcessRetirement = () =>
                {
                    arranged.Cleanup.BeforeProcessRetirement = null;
                    arranged.Time.Advance(TimeSpan.FromSeconds(2));
                    arranged.Cleanup.ProcessRetirement = RetireOwnedStatus.Expired;
                };

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    caller, false), CancellationToken.None);

                Assert.True(caller.Lapsed(arranged.Time.GetElapsedTime(caller.EntryTimestamp)));
                Assert.NotEmpty(arranged.Cleanup.DiagnosticReads);
                Assert.Empty(arranged.Cleanup.AdmittedDiagnosticCuts);
                Assert.Contains(ReleaseBlocker.CleanupNotObserved, ended.Blockers);
                Assert.Equal(0, arranged.Record.CloseCalls);
            }
        }

        //◆ BoundInference:
        //◆   From:       A scripted Evidence append held in the owned pace while Admit runs.
        //◆   Warrants:   The independent Commands slot still accepts a new admission.
        //◆   LeavesOpen: Terminal election during that hold or native write completion.
        [Fact]
        public void SessionDiagnostics_HeldAppendLeavesTheAuthoredAdmissionSlotAvailable()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(1, "session-1", 1,
                    "console.error", "while a command runs", 700));

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Wait for the append barrier before calling Admit.
                //◇   Because:    The optional write must actually be in flight for the check to discriminate.
                arranged.Evidence.Held.Reset();
                System.Threading.Tasks.Task pass = System.Threading.Tasks.Task.Run(
                    () => arranged.Time.TimerAt(1).Fire());
                Exception primary = null, cleanup = null;
                try
                {
                    Assert.True(arranged.Evidence.Entered.Wait(TimeSpan.FromSeconds(5)));

                    CommandAdmission admission = LifecycleValues.Admission("line-1", 1, 800,
                        EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText);
                    arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                        LifecycleValues.Summary(0, false, 0), null));
                    CommandWriteAnswer admitted = arranged.Subject.Admit(admission,
                        arranged.CallerCut(CallerBound), CancellationToken.None);

                    Assert.Equal(FactWriteStatus.Committed, admitted.Write.Status);
                    Assert.Single(arranged.Record.Admitted);
                    Assert.NotEqual(RecordFault.Busy, admitted.Write.Fault);
                    Assert.Null(arranged.Standing.ReadPendingCommit());
                }
                catch (Exception error) { primary = error; }
                finally
                {
                    arranged.Evidence.Held.Set();
                    try { Assert.True(pass.Wait(TimeSpan.FromSeconds(5)), "the released diagnostics pass did not end"); }
                    catch (Exception error) { cleanup = error; }
                }
                if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
                if (primary != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(primary).Throw();
                if (cleanup != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(cleanup).Throw();
                Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(1L, arranged.Standing.ReadDiagnosticsCursor());
            }
        }

        //◆ BoundInference:
        //◆   From:       An owned diagnostics pass held inside its session read, before any batch is pending, while
        //◆               End runs.
        //◆   Warrants:   End answers without waiting for that pass and seals nothing while its drain is unfinished.
        //◆               The batch is accepted once the read resumes, and release follows.
        //◆   LeavesOpen: Native collection and real Evidence persistence.
        [Fact]
        public void End_NeitherWaitsForNorSealsPastAnOwnedDiagnosticsReadInFlight()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                const string message = "read while End runs";
                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(1, "session-1", 1,
                    "console.error", message, 700));

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Hold the read, not the append.
                //◇   Because:    A held append already leaves a pending batch, which blocks sealing by itself.
                arranged.Cleanup.ReadHeld.Reset();
                System.Threading.Tasks.Task<bool> pass = System.Threading.Tasks.Task.Run(
                    () => arranged.Time.TimerAt(1).Fire());
                System.Threading.Tasks.Task<EndAnswer> ending = null;
                var failures = new List<Exception>();
                try
                {
                    Assert.True(arranged.Cleanup.ReadEntered.Wait(TimeSpan.FromSeconds(5)),
                        "the owned pass never entered its diagnostics read");
                    ending = System.Threading.Tasks.Task.Run(() => arranged.Subject.End(new EndRequest(
                        arranged.Activation.Binding, "end-1", arranged.CallerCut(CallerBound), false),
                        CancellationToken.None));
                    Assert.True(ending.Wait(TimeSpan.FromSeconds(5)), "End waited for the owned diagnostics read");
                    Assert.Equal(EndStatus.TerminalReported, ending.Result.Status);
                    Assert.True(ending.Result.ReleaseOwed, "End released past an unfinished diagnostics drain");
                    Assert.True(arranged.Record.Closures.Count == 0,
                        "End sealed the recording while the owned diagnostics drain was unfinished");
                    Assert.Equal(0, arranged.Record.CloseCalls);
                }
                catch (Exception error) { failures.Add(error); }
                finally
                {
                    arranged.Cleanup.ReadHeld.Set();
                    try { Assert.True(pass.Wait(TimeSpan.FromSeconds(5)), "the released diagnostics read did not end"); }
                    catch (Exception error) { failures.Add(error); }
                    try
                    {
                        if (ending != null)
                            Assert.True(ending.Wait(TimeSpan.FromSeconds(5)), "the ending caller did not join");
                    }
                    catch (Exception error) { failures.Add(error); }
                }
                if (failures.Count == 1)
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failures[0]).Throw();
                if (failures.Count > 1) throw new AggregateException(failures);

                int carried = 0;
                foreach (UnassignedDiagnostics row in arranged.Evidence.Accepted)
                    if (!row.Diagnostics.IsDefault)
                        foreach (ResultDiagnostic each in row.Diagnostics)
                            if (each.Message == message) carried++;
                Assert.Equal(1, carried);
                Assert.Equal(1L, arranged.Standing.ReadDiagnosticsCursor());
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Single(arranged.Record.Closures);
            }
        }

        [Fact]
        public void ProgressRetire_ClosesAdmissionAndKeepsAnActingAppendOwed_WhenLapseAndWithdrawalCoincide()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            using (var withdrawal = new CancellationTokenSource())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(1, "session-1", 1,
                    "console.error", "append awaiting retirement", 700));
                TimeSpan bound = TimeSpan.FromSeconds(1);
                MonotonicCut retirement = arranged.CallerCut(bound);
                ControlledTime.ControlledTimer timer = arranged.Time.TimerAt(1);
                arranged.Evidence.Held.Reset();
                System.Threading.Tasks.Task<bool> pass = System.Threading.Tasks.Task.Run(() => timer.Fire());
                Exception primary = null, cleanup = null;
                try
                {
                    Assert.True(arranged.Evidence.Entered.Wait(TimeSpan.FromSeconds(5)));
                    arranged.Time.Advance(bound);
                    withdrawal.Cancel();

                    RunRetireAnswer direct = arranged.Progress.Retire(retirement, withdrawal.Token);
                    Assert.True(timer.Disposed);
                    Assert.False(timer.Fire());
                    arranged.Progress.RequestAdvance(arranged.Subject);
                    Assert.Equal(2, arranged.Time.TimerCount);
                    Assert.Equal(1, timer.Disposals);
                    Assert.Equal(RunRetireStatus.Cancelled,
                        arranged.Progress.Retire(arranged.CallerCut(bound), withdrawal.Token).Status);
                    Assert.Equal(RunRetireStatus.Owed, direct.Status);
                }
                catch (Exception error) { primary = error; }
                finally
                {
                    arranged.Evidence.Held.Set();
                    try { Assert.True(pass.Wait(TimeSpan.FromSeconds(5)), "the released append did not end"); }
                    catch (Exception error) { cleanup = error; }
                }
                if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
                if (primary != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(primary).Throw();
                if (cleanup != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(cleanup).Throw();

                Assert.True(pass.Result);
                Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(1L, arranged.Standing.ReadDiagnosticsCursor());
                Assert.Equal(RunRetireStatus.Retired, arranged.Progress.Retire(retirement, withdrawal.Token).Status);
                Assert.Equal(1, timer.Disposals);
            }
        }

        //◆ BoundInference:
        //◆   From:       A preloaded interrupted diagnostic tail and an unknown append.
        //◆   Warrants:   Optional debt holds RecordCloseOwed without becoming WritersOwed or preventing terminal
        //◆               election.
        //◆   LeavesOpen: Observed callback arrival during cleanup or a recorded retirement/read order.
        [Fact]
        public void SessionDiagnostics_DrainAfterObservedRetirementAndHoldOnlyTheRecordClose()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 900, BasisKind.Lifecycle, "end"));
                //◆ Invariant:    Script a retained event and interrupted coverage with a callback still acting before
                //◆               End.
                arranged.Cleanup.Retired = true;
                arranged.Cleanup.CallbacksActing = 1;
                arranged.Cleanup.Collection = DiagnosticsCollection.Interrupted;
                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(4, "session-1", 1,
                    "console.error", "during cleanup", 950));
                arranged.Evidence.Script(FactWriteStatus.Uncertain);

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "request-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.NotEmpty(arranged.Evidence.Submissions);
                Assert.NotNull(arranged.Standing.ReadPendingDiagnostics());
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, ended.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.WritersOwed, ended.Blockers);
                Assert.NotNull(arranged.Standing.ReadAcceptedTerminal());
                Assert.DoesNotContain(ReleaseBlocker.TerminalOwed, ended.Blockers);
                Assert.Empty(arranged.Record.Closures);
                Assert.Empty(arranged.Record.Handoffs);
                Assert.Equal(0, arranged.Record.CloseCalls);

                //◆ BoundInference:
                //◆   From:       The later accepted diagnostic row.
                //◆   Warrants:   The script's interrupted span and acting count remain explicit.
                arranged.Time.FireEnabledTimers();
                UnassignedDiagnostics carried = Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(DiagnosticsCollection.Interrupted, carried.Collection);
                Assert.Equal(1, carried.CallbacksActing);
                Assert.Equal(4L, arranged.Standing.ReadDiagnosticsCursor());
            }
        }

        //◆ BoundInference:
        //◆   From:       Counter-only coverage with omissions and no retained events.
        //◆   Warrants:   An observer-wide row with no session, invented time or cursor acknowledgement.
        [Fact]
        public void SessionDiagnostics_RecordTheKnownOmissionWithNoEventsAndNoSessionOrInventedTime()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Cleanup.Received = 9;
                arranged.Cleanup.Dropped = 4;
                arranged.Cleanup.DroppedBytes = 2048;
                arranged.Cleanup.CountsExact = false;
                arranged.Cleanup.CallbacksActing = 2;

                Assert.True(arranged.Time.TimerAt(1).Fire());

                UnassignedDiagnostics row = Assert.Single(arranged.Evidence.Accepted);
                Assert.Empty(row.Diagnostics);
                //◆ Invariant:    Keep observer-wide totals separate from per-session counts.
                Assert.Null(row.Session);
                Assert.Null(row.Observed);
                Assert.Equal(9L, row.Received);
                Assert.Equal(4L, row.Dropped);
                Assert.Equal(2048L, row.DroppedBytes);
                Assert.False(row.CountsExact);
                Assert.Equal(2, row.CallbacksActing);

                Assert.Equal(0L, arranged.Standing.ReadDiagnosticsCursor());
                Assert.Null(arranged.Standing.ReadPendingDiagnostics());
                Assert.Contains("session-diagnostics-coverage", Assert.Single(arranged.Evidence.Stored));
            }
        }

        //◆ BoundInference:
        //◆   From:       Repeated unchanged coverage followed by a changed count.
        //◆   Warrants:   Only initial and changed values produce rows. A completed unchanged read is not new progress.
        [Fact]
        public void SessionDiagnostics_RepeatedUnchangedCoverageWritesNothingFurther()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Cleanup.Dropped = 1;
                arranged.Cleanup.DroppedBytes = 64;

                Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Single(arranged.Evidence.Accepted);
                int submissionsAfterFirst = arranged.Evidence.Submissions.Count;

                for (int wake = 0; wake < 5; wake++) Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(submissionsAfterFirst, arranged.Evidence.Submissions.Count);

                arranged.Cleanup.Dropped = 3;
                Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Equal(2, arranged.Evidence.Accepted.Count);
                Assert.Equal(3L, arranged.Evidence.Accepted[1].Dropped);
                Assert.NotEqual(arranged.Evidence.Stored[0], arranged.Evidence.Stored[1]);

                Assert.Equal(0L, arranged.Standing.ReadDiagnosticsCursor());

                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(1, "session-1", 1,
                    "console.error", "something real", 900));
                LifecycleAdvanceAnswer carried = arranged.Subject.AdvanceLifecycle();
                Assert.True(carried.Progressed);
                Assert.False(carried.Released);
                Assert.Equal(1L, arranged.Standing.ReadDiagnosticsCursor());
                Assert.Equal("something real",
                    Assert.Single(arranged.Evidence.Accepted[2].Diagnostics).Message);
            }
        }

        //◆ BoundInference:
        //◆   From:       The first positively collected zero and later unchanged reads.
        //◆   Warrants:   An initial coverage row distinguishes known zero from a span never read. Unchanged polls add
        //◆               no row or progress.
        [Fact]
        public void SessionDiagnostics_RecordTheFirstExactZeroCoverageThenSuppressOnlyUnchangedRepeats()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                Assert.True(arranged.Time.TimerAt(1).Fire());

                UnassignedDiagnostics zero = Assert.Single(arranged.Evidence.Accepted);
                Assert.Empty(zero.Diagnostics);
                Assert.Null(zero.Session);
                Assert.Equal(DiagnosticsCollection.Observed, zero.Collection);
                Assert.Equal(0L, zero.Received);
                Assert.Equal(0L, zero.Dropped);
                Assert.Equal(0L, zero.DroppedBytes);
                Assert.True(zero.CountsExact);
                Assert.Equal(0, zero.CallbacksActing);
                Assert.Equal(0L, arranged.Standing.ReadDiagnosticsCursor());

                int afterFirst = arranged.Evidence.Submissions.Count;
                for (int wake = 0; wake < 4; wake++) Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(afterFirst, arranged.Evidence.Submissions.Count);
                LifecycleAdvanceAnswer quiet = arranged.Subject.AdvanceLifecycle();
                Assert.False(quiet.Progressed);
                Assert.False(quiet.Released);

                arranged.Cleanup.Dropped = 2;
                arranged.Cleanup.DroppedBytes = 128;
                Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Equal(2, arranged.Evidence.Accepted.Count);
                Assert.Equal(2L, arranged.Evidence.Accepted[1].Dropped);
                Assert.Equal(128L, arranged.Evidence.Accepted[1].DroppedBytes);
                Assert.Equal(0L, arranged.Evidence.Accepted[0].Dropped);
                Assert.Equal(0L, arranged.Evidence.Accepted[0].DroppedBytes);
                Assert.NotEqual(arranged.Evidence.Stored[0], arranged.Evidence.Stored[1]);
            }
        }

        //◆ BoundInference:
        //◆   From:       Unestablished final observer read after accepted coverage.
        //◆   Warrants:   One separate gap states unknown extent and the frozen diagnostics obligation. It invents no
        //◆               lost event, command or window, and accepted disclosure permits seal.
        [Fact]
        public void SessionDiagnostics_DiscloseAFinalUnestablishedObserverReadAsOneUnknownGap()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.Host.Policy = LifecycleValues.DiagnosticsPolicy(EvidenceRequirement.Optional);
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);

                arranged.Cleanup.Dropped = 1;
                Assert.True(arranged.Time.TimerAt(1).Fire());
                UnassignedDiagnostics recorded = Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(1L, recorded.Dropped);

                arranged.Cleanup.DiagnosticsReading = SessionDiagnosticsReadingStatus.Unavailable;
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 1300, BasisKind.Lifecycle, "end"));
                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "request-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                GapFact gap = Assert.Single(arranged.Evidence.AcceptedGaps);
                Assert.Equal(GapKind.Unknown, gap.Kind);
                Assert.Equal("browser-diagnostics-observer", gap.Source);
                Assert.Null(gap.Command);
                Assert.Null(gap.WindowId);
                Assert.NotNull(gap.Extent);
                Assert.Null(gap.Extent.From);
                Assert.Null(gap.Extent.To);
                //◆ Invariant:    The reported requirement comes from the activation's frozen policy.
                Assert.NotNull(gap.Obligation);
                Assert.Equal(EvidenceSourceKind.BrowserDiagnostics, gap.Obligation.Source);
                Assert.Equal(EvidenceRequirement.Optional, gap.Obligation.Requirement);
                Assert.False(gap.Obligation.TriggerClass.HasValue);
                Assert.Equal(1L, Assert.Single(arranged.Evidence.Accepted).Dropped);
                Assert.DoesNotContain(ReleaseBlocker.RecordCloseOwed, ended.Blockers);
                Assert.Single(arranged.Record.Closures);
                Assert.NotNull(arranged.Standing.ReadAcceptedTerminal());
                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.Single(arranged.Record.Lifecycles);

                arranged.Time.FireEnabledTimers();
                Assert.Single(arranged.Evidence.AcceptedGaps);
            }
        }

        [Fact]
        public void SessionDiagnostics_RetryTheExactUnknownGapAndSealNothingWhileItIsOwed()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 1400, BasisKind.Lifecycle, "end"));
                arranged.Cleanup.DiagnosticsReading = SessionDiagnosticsReadingStatus.Unavailable;
                arranged.Evidence.Script(FactWriteStatus.Uncertain, FactWriteStatus.Refused,
                    FactWriteStatus.Uncertain);

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "request-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Empty(arranged.Evidence.AcceptedGaps);
                Assert.NotNull(arranged.Standing.ReadPendingDiagnostics());
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, ended.Blockers);
                Assert.Empty(arranged.Record.Closures);
                Assert.Equal(0, arranged.Record.CloseCalls);
                GapFact first = Assert.Single(arranged.Evidence.Gaps);

                //◆ BoundInference:
                //◆   From:       Unknown and refused replies to the same gap.
                //◆   Warrants:   Retain the original gap, hold close and record it once when accepted.
                arranged.Time.FireEnabledTimers();
                Assert.True(arranged.Evidence.Gaps.Count > 1);
                Assert.All(arranged.Evidence.Gaps, proposed => Assert.Same(first, proposed));
                Assert.Empty(arranged.Evidence.AcceptedGaps);
                Assert.NotNull(arranged.Standing.ReadPendingDiagnostics());
                Assert.Empty(arranged.Record.Closures);

                arranged.Time.FireEnabledTimers();
                Assert.Same(first, Assert.Single(arranged.Evidence.AcceptedGaps));
                Assert.Null(arranged.Standing.ReadPendingDiagnostics());
                //◆ BoundInference:
                //◆   From:       An activation without a diagnostics obligation.
                //◆   Warrants:   The unknown still has its own accepted disclosure without an invented requirement.
                Assert.Null(first.Obligation);
            }
        }

        //◆ BoundInference:
        //◆   From:       Empty and unavailable live polls followed by a delayed event.
        //◆   Warrants:   Neither early poll reports release or stops the pace. The live failure emits no final gap, and
        //◆               the later event gets its own row.
        [Fact]
        public void SessionDiagnostics_EmptyLivePassNeverLatchesReleaseOrStopsThePace()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);

                for (int pass = 0; pass < 3; pass++)
                {
                    LifecycleAdvanceAnswer live = arranged.Subject.AdvanceLifecycle();
                    Assert.False(live.Released);
                }
                Assert.Equal(LifecyclePhase.Admitting, arranged.Standing.ReadPhase());
                Assert.Single(arranged.Evidence.Accepted);

                //◆ Invariant:    An unavailable live poll advances no cursor and emits no final gap.
                arranged.Cleanup.DiagnosticsReading = SessionDiagnosticsReadingStatus.Unavailable;
                Assert.False(arranged.Subject.AdvanceLifecycle().Released);
                Assert.False(arranged.Subject.AdvanceLifecycle().Released);
                Assert.Equal(0L, arranged.Standing.ReadDiagnosticsCursor());
                Assert.Empty(arranged.Evidence.Gaps);
                arranged.Cleanup.DiagnosticsReading = SessionDiagnosticsReadingStatus.Read;

                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(9, "session-1", 1,
                    "console.error", "spoke up late", 1100));
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 1150, BasisKind.Lifecycle, "end"));
                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "request-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.Equal(9L, arranged.Standing.ReadDiagnosticsCursor());

                Assert.Equal(2, arranged.Evidence.Accepted.Count);
                UnassignedDiagnostics firstZero = arranged.Evidence.Accepted[0];
                Assert.Empty(firstZero.Diagnostics);
                Assert.Null(firstZero.Session);
                Assert.Equal(0L, firstZero.Received);
                Assert.Equal(DiagnosticsCollection.Observed, firstZero.Collection);
                UnassignedDiagnostics late = arranged.Evidence.Accepted[1];
                Assert.Equal("spoke up late", Assert.Single(late.Diagnostics).Message);
                Assert.Equal("session-1", late.Session.SessionId);
                Assert.Equal(LifecycleValues.At(1100).ReceiptTick, late.Observed.ReceiptTick);
                Assert.NotEqual(arranged.Evidence.Stored[0], arranged.Evidence.Stored[1]);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Select calls of the same journal kind.
        //◇   Because:    The assertion need not depend on unrelated calls in the list.
        private static int CountJournal(LifecycleUnderTest arranged, string entry)
        {
            int found = 0;
            for (int index = 0; index < arranged.Cleanup.CaptureJournal.Count; index++)
                if (string.Equals(arranged.Cleanup.CaptureJournal[index], entry)) found++;
            return found;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Select the exact recorded participant.
        //◇   Because:    Another observation's drain order cannot change the asserted fact.
        private static LifecycleSubmission FindBoundary(LifecycleUnderTest arranged, int pid)
        {
            for (int index = 0; index < arranged.Record.Lifecycles.Count; index++)
            {
                LifecycleSubmission submitted = arranged.Record.Lifecycles[index];
                if (submitted.Fact.Kind == LifecycleFactKind.BoundaryObservation
                    && submitted.Fact.Participant != null && submitted.Fact.Participant.Pid == pid)
                    return submitted;
            }
            return null;
        }

        private static LifecycleSubmission FindElection(LifecycleUnderTest arranged)
        {
            for (int index = 0; index < arranged.Record.Lifecycles.Count; index++)
                if (arranged.Record.Lifecycles[index].Fact.Kind == LifecycleFactKind.NormalEnd)
                    return arranged.Record.Lifecycles[index];
            return null;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Count Record reads from the given call up to the recording seal.
        //◇   Because:    A read after the seal belongs to the handoff, not the election.
        private static int CommandsReadsBeforeSeal(LifecycleUnderTest arranged, int from)
        {
            int reads = 0;
            for (int index = from; index < arranged.Record.Calls.Count; index++)
            {
                string call = arranged.Record.Calls[index];
                if (string.Equals(call, "close-recording")) break;
                if (string.Equals(call, "read-activation") || string.Equals(call, "open-commands")
                    || string.Equals(call, "read-sources")) reads++;
            }
            return reads;
        }

        [Fact]
        public void End_ReleasesAtAnEligibleBrowserAndAnAcceptedStop_AndEveryLaterAskRepeatsTheRelease()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                StopSucceeded(arranged);
                EarlyArm(arranged);
                ExecutionBinding binding = arranged.Activation.Binding;

                EndAnswer ended = arranged.Subject.End(new EndRequest(binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.False(ended.ReleaseOwed, "an eligible browser and an accepted stop kept the release owed: "
                    + string.Join(",", ended.Blockers));
                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
                AssertEndingFlags(arranged, true);
                Assert.Single(arranged.Record.Handoffs);
                Assert.Equal(1, arranged.Record.CloseCalls);

                var ask = new AwaitReleaseRequest(binding, ended.Terminal.Identity, arranged.CallerCut(CallerBound));
                ReleaseAnswer released = arranged.Subject.AwaitRelease(ask, CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);

                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Retired;
                arranged.Cleanup.ProcessRetirement = RetireOwnedStatus.Retired;
                int browserCalls = arranged.Cleanup.BrowserRetireCalls;
                ReleaseAnswer repeated = arranged.Subject.AwaitRelease(ask, CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, repeated.Status);
                Assert.Empty(repeated.Blockers);
                Assert.Equal(browserCalls, arranged.Cleanup.BrowserRetireCalls);
                Assert.Equal(1, arranged.Record.CloseCalls);
            }
        }

        [Fact]
        public void AwaitRelease_AnEligibleBrowserWithoutAnAcceptedStop_KeepsReleaseOwedOnUnobservedCleanup()
        {
            ReleaseOwedOn(true, false, ReleaseBlocker.CleanupNotObserved, ReleaseBlocker.BrowserOwed);
        }

        [Fact]
        public void AwaitRelease_AnAcceptedStopWithoutAnEligibleBrowser_KeepsReleaseOwedOnTheBrowser()
        {
            ReleaseOwedOn(false, true, ReleaseBlocker.BrowserOwed, ReleaseBlocker.CleanupNotObserved);
        }

        [Fact]
        public void AwaitRelease_AtAnEligibleBrowserAndAnAcceptedStop_AnUnclosedRecordStillKeepsReleaseOwed()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                StopSucceeded(arranged);
                EarlyArm(arranged);
                arranged.Record.CommandsClosed = false;
                ExecutionBinding binding = arranged.Activation.Binding;
                EndAnswer ended = arranged.Subject.End(new EndRequest(binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                var ask = new AwaitReleaseRequest(binding, ended.Terminal.Identity, arranged.CallerCut(CallerBound));

                ReleaseAnswer owed = arranged.Subject.AwaitRelease(ask, CancellationToken.None);

                Assert.Equal(ReleaseStatus.Owed, owed.Status);
                Assert.Equal(ReleaseBlocker.RecordCloseOwed, Assert.Single(owed.Blockers));
                Assert.Single(arranged.Record.Handoffs);

                arranged.Record.CommandsClosed = true;
                ReleaseAnswer released = arranged.Subject.AwaitRelease(ask, CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
            }
        }

        [Fact]
        public void Retire_AfterAnEarlyRelease_KeepsTheFullJoin_AndStaysOwedForAnEligibleBrowserAndAnAcceptedStop()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                StopSucceeded(arranged);
                EarlyArm(arranged);
                arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
                var browser = arranged.Cleanup.BrowserEndingFlags;
                var processes = arranged.Cleanup.ProcessEndingFlags;
                int browserAsks = browser.Count;
                int processAsks = processes.Count;

                RunRetireAnswer owed = arranged.Subject.Retire(
                    new RunRetireRequest(arranged.CallerCut(CallerBound)), CancellationToken.None);

                Assert.Equal(RunRetireStatus.Owed, owed.Status);
                Assert.False(Assert.Single(browser.GetRange(browserAsks, browser.Count - browserAsks)));
                Assert.False(Assert.Single(processes.GetRange(processAsks, processes.Count - processAsks)));
            }
        }

        private static void ReleaseOwedOn(bool eligible, bool accepted, ReleaseBlocker kept, ReleaseBlocker cleared)
        {
            using (var arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                StopSucceeded(arranged);
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Owed;
                arranged.Cleanup.BrowserReleaseEligible = eligible;
                arranged.Cleanup.ProcessRetirement = RetireOwnedStatus.Owed;
                arranged.Cleanup.ProcessStopAccepted = accepted;
                ExecutionBinding binding = arranged.Activation.Binding;
                EndAnswer ended = arranged.Subject.End(new EndRequest(binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                ReleaseAnswer owed = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(binding,
                    ended.Terminal.Identity, arranged.CallerCut(CallerBound)), CancellationToken.None);

                Assert.Equal(ReleaseStatus.Owed, owed.Status);
                Assert.Contains(kept, owed.Blockers);
                Assert.DoesNotContain(cleared, owed.Blockers);
                Assert.Empty(arranged.Record.Handoffs);
                Assert.Equal(0, arranged.Record.CloseCalls);
                Assert.NotEqual(LifecyclePhase.Released, arranged.Standing.ReadPhase());
            }
        }

        private static void StopSucceeded(LifecycleUnderTest arranged)
        {
            arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                LifecycleValues.Summary(0, false, 0),
                LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 903, BasisKind.Lifecycle, "end"));
        }

        private static void EarlyArm(LifecycleUnderTest arranged)
        {
            arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Owed;
            arranged.Cleanup.BrowserReleaseEligible = true;
            arranged.Cleanup.ProcessRetirement = RetireOwnedStatus.Owed;
            arranged.Cleanup.ProcessStopAccepted = true;
        }

        private static void AssertEndingFlags(LifecycleUnderTest arranged, bool ending)
        {
            Assert.NotEmpty(arranged.Cleanup.BrowserEndingFlags);
            Assert.NotEmpty(arranged.Cleanup.ProcessEndingFlags);
            Assert.All(arranged.Cleanup.BrowserEndingFlags, flag => Assert.Equal(ending, flag));
            Assert.All(arranged.Cleanup.ProcessEndingFlags, flag => Assert.Equal(ending, flag));
        }

        private static string[] CallsFrom(LifecycleUnderTest arranged, int from)
        {
            return arranged.Record.Calls.GetRange(from, arranged.Record.Calls.Count - from).ToArray();
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare the whole received payload and decision.
        //◇   Because:    A repeated status alone cannot distinguish an exact retry from changed observations.
        private static void AssertSamePayload(ResultSubmission original, ResultSubmission retried)
        {
            Assert.Equal(original.AttemptId, retried.AttemptId);
            Assert.Same(original.Result, retried.Result);
            Assert.Same(original.Result.Observations, retried.Result.Observations);
            Assert.Equal(original.Continuation, retried.Continuation);
            Assert.Equal(original.SoftFailureCount, retried.SoftFailureCount);
            Assert.Equal(original.Terminal, retried.Terminal);
            Assert.Equal(original.Command.AdmissionId, retried.Command.AdmissionId);
            Assert.Equal(original.Command.Sequence, retried.Command.Sequence);
        }
    }
}
