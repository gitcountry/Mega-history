//◆ Proves this unit's activation gate, commit protocol, terminal election, deadline and foreground release.
//◆ Best-known arts: controlled logical time; explicit resource lifetime.
//◇ Minimal sufficiency: One lifecycle and owned ending activity need no background media supervisor.
using System;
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
    //◆ Composition limit: the record course, outcome rule, authored line and cleanup participants are scripted
    //◆ here, so no file exclusion or flush, no real decision rule and no browser, capture or process join is
    //◆ claimed by any fact below; each of those belongs to its own owner and to Root's Box and Pair gates.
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

        //◆ The admission closure freezes on its FIRST closer, including a closer that established no observation
        //◆ at all: the phase that same closure advances is what makes "closed with nothing established"
        //◆ distinguishable from "never closed", so a later closer carrying a real reading is refused the slot.
        //◇ Driven at this owner's own state, because the gate and the monotonic phase that carry this law are its
        //◇ own; the End course below proves the same freeze through the public operation a caller actually drives.
        //◇ A bare standing is its whole subject here: this law needs no activation, record port or ending pass,
        //◇ and the phase starts before Admitting, so the first closure is the first phase advance.
        [Fact]
        public void CloseAdmission_FreezesItsFirstClosureIncludingAnUnestablishedOne()
        {
            //◆ The unestablished first closure. Reaching Ending is what states that a closure happened at all,
            //◆ and the later real reading must not become this execution's source cutoff.
            LifecycleStanding unknownFirst = new LifecycleStanding();
            unknownFirst.CloseAdmission(null);
            Assert.Equal(LifecyclePhase.Ending, unknownFirst.ReadPhase());
            Assert.Null(unknownFirst.ReadAdmissionClosure());
            unknownFirst.CloseAdmission(LifecycleValues.At(70000000L));
            Assert.Null(unknownFirst.ReadAdmissionClosure());
            Assert.Equal(LifecyclePhase.Ending, unknownFirst.ReadPhase());

            //◆ The same law in the other direction: an established first closure is replaced neither by a later
            //◆ different reading nor by a later unestablished one.
            ObservationTime established = LifecycleValues.At(50000000L);
            LifecycleStanding knownFirst = new LifecycleStanding();
            knownFirst.CloseAdmission(established);
            Assert.Same(established, knownFirst.ReadAdmissionClosure());
            knownFirst.CloseAdmission(LifecycleValues.At(70000000L));
            Assert.Same(established, knownFirst.ReadAdmissionClosure());
            knownFirst.CloseAdmission(null);
            Assert.Same(established, knownFirst.ReadAdmissionClosure());
            Assert.Equal(LifecyclePhase.Ending, knownFirst.ReadPhase());
        }

        //◆ The first End's own clock read establishes nothing, so it carries that honest absence two ways:
        //◆ Capture's stop request receives an unestablished cutoff rather than a fabricated one, AND no
        //◆ terminal can be elected at all, because EnsureEndingCause needs its own real reading to retain an
        //◆ ending cause in the first place -- so TerminalOwed is the honest answer, never TerminalReported.
        //◆ That frozen null admission closure is this execution's own for good: a later, legitimate retry of
        //◆ the same End whose clock now answers for real must still request Capture's stop with that SAME
        //◆ frozen null, never the later reading, even though THAT same later reading is what finally lets a
        //◆ terminal be elected and this execution reach a healthy, joined retirement.
        //◇ End unconditionally requests every source stop ahead of any fallible record I/O, on every call, so
        //◇ a second End is the same admission latch this owner's own deadline-wake path shares, driven
        //◇ through the actual public End operation rather than a private method or a timer guess. The ending
        //◇ cause itself is a separate latch from the admission closure: nothing freezes it on the first,
        //◇ clock-unavailable call, so the second call's own real reading is what first establishes it -- that
        //◇ is healthy progress, not an overwrite of a frozen value.
        [Fact]
        public void End_HonestlyOwesTerminalOnAnUnknownFirstCutoff_ThenReportsItOnceTheClockAnswers()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));

                //◆ The honest first answer: no clock reading means no ending cause can be retained, so the
                //◆ terminal stays unelected and TerminalOwed names exactly why -- never a fabricated success.
                arranged.Host.ClockUnavailable = true;
                EndAnswer first = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(EndStatus.Owed, first.Status);
                Assert.Null(first.Terminal);
                Assert.Contains(ReleaseBlocker.TerminalOwed, first.Blockers);
                //◆ The admission-closure commitment is unconditional and happens before that election gate:
                //◆ Capture's stop already carries the unestablished cutoff even though the whole pass answers
                //◆ Owed for the separate, honest reason above.
                Assert.Single(arranged.Cleanup.CaptureStopRequests);
                Assert.Null(arranged.Cleanup.CaptureStopRequests[0]);

                //◆ Proof the clock can now answer for real, independent of anything End does with it, so the
                //◆ frozen null below is conclusively the latch's own doing and not a clock still unavailable.
                arranged.Host.ClockUnavailable = false;
                Assert.NotNull(arranged.Host.ReadClock());

                EndAnswer second = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(EndStatus.TerminalReported, second.Status);
                Assert.NotNull(second.Terminal);
                Assert.DoesNotContain(ReleaseBlocker.TerminalOwed, second.Blockers);
                //◆ The meaningful bad-latch challenge: a later, now-available reading must still never reach
                //◆ Capture's stop request. Had the admission closure re-read instead of staying frozen, this
                //◆ second entry would be non-null, exactly like the proof just taken above.
                Assert.Equal(2, arranged.Cleanup.CaptureStopRequests.Count);
                Assert.Null(arranged.Cleanup.CaptureStopRequests[1]);

                //◆ Healthy progress, not an always-Owed trap: this execution reaches a real joined retirement
                //◆ once the clock answers, exactly as a normal healthy ending would.
                arranged.Subject.AdvanceLifecycle();
                RunRetireAnswer retired = arranged.Subject.Retire(new RunRetireRequest(
                    arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Retired, retired.Status);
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
                    BoundaryKind.Runner, BoundaryObservationKind.Disconnected, LifecycleValues.Process(1111),
                    LifecycleValues.At(810));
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
                    //◆ This attempt cannot form a commit, so only the admitted loss can hold the seal.
                    arranged.Outcomes.Script((ExecutionDecision)null);
                    answer = arranged.Subject.ObserveBoundary(new BoundaryObservationRequest("invocation-1",
                        arranged.Activation.Binding, BoundaryKind.Runner, BoundaryObservationKind.Disconnected,
                        LifecycleValues.Process(1111), LifecycleValues.At(810)), CancellationToken.None);
                };

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(ObservationAnswer.Owed, answer);
                Assert.Null(arranged.Standing.ReadPendingCommit());
                Assert.True(ended.ReleaseOwed);
                Assert.Empty(arranged.Record.Closures);
                Assert.True(arranged.Subject.AdvanceLifecycle().Released);
                Assert.NotNull(FindBoundary(arranged, 1111));
                Assert.Single(arranged.Record.Closures);
            }
        }

        private static readonly TimeSpan ExecutionDuration = TimeSpan.FromMinutes(20);
        private static readonly TimeSpan CallerBound = TimeSpan.FromSeconds(30);

        //◆ A real released handoff is required; uncertain predecessor reply never becomes a guessed release.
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
                //◆ Settlement precedes acquisition: no record course was opened and no activation was appended.
                Assert.DoesNotContain("open", arranged.Record.Calls);
                Assert.Empty(arranged.Record.Activations);
                Assert.Null(arranged.Standing.ReadActivation());

                //◇ The request the settlement owner receives must be the predecessor's exact facts; a wrong
                //◇ identity or a dropped acknowledgement would let it answer about another execution.
                SettlementRequest asked = Assert.Single(arranged.Host.SettlementRequests);
                Assert.Equal("exec-previous", asked.Execution.ExecutionId);
                Assert.Equal("activation-previous", asked.Execution.ActivationId);
                Assert.Equal("terminal-previous", asked.ExpectedTerminalIdentity);
                Assert.True(asked.ActivationAcknowledged);
                Assert.Equal(2222, asked.OriginalHost.Pid);
                Assert.Equal(cut.EntryTimestamp, asked.Cut.EntryTimestamp);
                Assert.Equal(cut.Bound, asked.Cut.Bound);

                //◆ An unavailable or unknown reply is not a release either, and expiry and withdrawal stay
                //◆ themselves rather than collapsing into the unsettled answer.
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

                //◆ REQ-021 and REQ-020 admission: a representable but out-of-range override is refused Invalid
                //◆ before any settlement read or acquisition, and is never clamped into range.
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

                //◆ A settled predecessor admits the acquisition: the binding comes from the actual shared
                //◆ identity helper, and the appended snapshot is the exact frozen one this unit then holds.
                //◇ The clock is advanced first, so neither the persisted coordinate nor the local raw origin can
                //◇ pass by being zero, and the two carry deliberately different units.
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
                //◆ REQ-021 and REQ-020 defaults are frozen into the snapshot when nothing was overridden.
                Assert.Equal(TimeSpan.FromMinutes(20), appended.Settings.ExecutionDuration);
                Assert.False(appended.Settings.DurationOverridden);
                Assert.Equal(4, appended.Settings.SoftFailureMaximum);
                //◆ Units mapping. The persisted coordinate is this reading's ReceiptTick in persisted 100 ns
                //◆ units of its actual domain; the live cut keeps the same instant's raw TimeProvider timestamp.
                //◆ Both are nonzero and deliberately differ, so neither can stand in for the other.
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
                //◆ Exactly two owned activities after an acknowledged activation, and they are distinguished by
                //◆ what each was armed on, not merely counted: the deadline on the remaining original budget,
                //◆ and the one progress pace whose first wake is immediate so the live diagnostics pull begins
                //◆ at activation instead of waiting out a cadence or deferring to exit.
                Assert.Equal(2, arranged.Time.TimerCount);
                Assert.Equal(MonotonicCut.ArmInterval(TimeSpan.FromMinutes(20)),
                    arranged.Time.TimerAt(0).DueTime);
                Assert.Equal(TimeSpan.Zero, arranged.Time.TimerAt(1).DueTime);
                Assert.Equal(LifecyclePhase.Admitting, arranged.Standing.ReadPhase());
                Assert.Equal(4242, appended.Host.Pid);
                Assert.Equal(1111, appended.Runner.Pid);

                //◆ An accepted activation is never restarted: a repeat answers Existing with the same binding
                //◆ and appends nothing further.
                RunActivationAnswer again = arranged.Subject.Activate(request, arranged.Host,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.Existing, again.Status);
                Assert.Equal(derived.ExecutionId, again.Binding.ExecutionId);
                Assert.Single(arranged.Record.Activations);
                //◆ Neither owned activity is duplicated by the repeat: no second deadline and no second pace.
                Assert.Equal(2, arranged.Time.TimerCount);
            }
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

                //◇ Frame ingress compares represented receipt points without UTC to the local capture cutoff.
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

        //◆ Request stop first; a lapsed cut, cancellation or failing record port cannot postpone it.
        [Fact]
        public void End_StopsSourcesBeforeFallibleRecordIoOrCancellation()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 500, BasisKind.Lifecycle, "end"));

                //◆ A caller whose cut already lapsed and who also withdrew still gets every source stopped, and
                //◆ the record is not written at all, so no stop waited on fallible I/O.
                CancellationTokenSource withdrawn = new CancellationTokenSource();
                withdrawn.Cancel();
                MonotonicCut lapsed = new MonotonicCut(arranged.Time.GetTimestamp(), TimeSpan.Zero);
                EndAnswer expired = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    lapsed, false), withdrawn.Token);

                //◇ Elapsed time is read before cancellation, so a lapsed and withdrawn caller is Expired.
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

                //◆ A second End under a healthy cut still requests every stop, and the first closure's own
                //◆ observation stays the source cutoff: a later caller never restamps it.
                arranged.Time.Advance(TimeSpan.FromSeconds(5));
                //◇ Three unavailable replies: the ending cause's own append and the resubmission each later pass
                //◇ drives, so the same retained write is still this owner's debt when the twin case below runs.
                arranged.Record.Script(FactWriteStatus.Unavailable, FactWriteStatus.Unavailable,
                    FactWriteStatus.Unavailable);
                EndAnswer owed = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(2, arranged.Cleanup.InterveneCalls);
                Assert.Equal(2, arranged.Cleanup.CaptureStopRequests.Count);
                Assert.Equal(closure, arranged.Standing.ReadAdmissionClosure());
                Assert.Equal(closure, arranged.Cleanup.CaptureStopRequests[1]);
                //◆ The failing record port leaves the terminal owed and the write retained; it elects nothing.
                Assert.Equal(EndStatus.Owed, owed.Status);
                Assert.Null(owed.Terminal);
                Assert.Contains(ReleaseBlocker.TerminalOwed, owed.Blockers);
                Assert.NotNull(arranged.Standing.ReadPendingCommit());

                //◆ This owner's own unsettled write is reported as its own debt. With an actually Retired browser
                //◆ and an empty ledger there is no browser-owner problem, so a deferred drain must never be
                //◆ attributed to that owner.
                Assert.Equal(BrowserRetireStatus.Retired, arranged.Cleanup.BrowserRetirement);
                Assert.Empty(arranged.Cleanup.Losses);
                Assert.Contains(ReleaseBlocker.WritersOwed, owed.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.BrowserOwed, owed.Blockers);

                //◆ A stop request that itself fails cannot postpone the remaining stops of the same closure.
                arranged.Cleanup.CaptureStopThrows = true;
                arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(3, arranged.Cleanup.InterveneCalls);
                Assert.Equal(3, arranged.Cleanup.CaptureStopRequests.Count);

                //◆ Twin debts stay independent: an actually owed browser retirement alongside the same unsettled
                //◆ write retains BOTH, so neither conceals the other.
                arranged.Cleanup.CaptureStopThrows = false;
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Owed;
                EndAnswer twin = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Contains(ReleaseBlocker.WritersOwed, twin.Blockers);
                Assert.Contains(ReleaseBlocker.BrowserOwed, twin.Blockers);
                Assert.NotNull(arranged.Standing.ReadPendingCommit());

                //◆ Once that retained write is acknowledged, the actual ledger is drained before anything is
                //◆ sealed or released, and a genuine boundary debt still gates release on its own.
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Retired;
                arranged.Cleanup.Losses.Add(LifecycleValues.Loss(1, BrowserLossKind.ControlDisconnected, 5301,
                    1400, "session-1", 1));
                arranged.Lines.AttributionThrowsForSequence = 1L;
                Assert.Equal(FactWriteStatus.Committed, arranged.Subject.SettlePendingCommandWrite(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Null(arranged.Standing.ReadPendingCommit());

                ReleaseAnswer boundaryGated = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                //◆ An unavailable attribution is owed, not accounted: the ledger debt is now this owner's only
                //◆ remaining boundary problem and it is reported as such, with no writer debt left.
                Assert.Equal(ReleaseStatus.Owed, boundaryGated.Status);
                Assert.Contains(ReleaseBlocker.BrowserOwed, boundaryGated.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.WritersOwed, boundaryGated.Blockers);
                Assert.Equal(0L, arranged.Standing.ReadBoundaryCursor());
                Assert.NotEqual(LifecyclePhase.Released, arranged.Standing.ReadPhase());

                //◆ Healthy progress: once that boundary settles, the drain accounts for it and release follows.
                arranged.Lines.AttributionThrowsForSequence = 0L;
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
                Assert.Equal(1L, arranged.Standing.ReadBoundaryCursor());
                Assert.NotNull(FindBoundary(arranged, 5301));
            }
        }

        //◆ Actual owned wake/pause delivery and healthy recovery after a held boundary are observed.
        [Fact]
        public void LifecycleProgress_RetriesOwedCleanupWithoutFurtherCallerTraffic()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                //◆ The whole healthy foreground course of one execution: a real activation, one admitted command
                //◆ with its recorded outcome, the ending, then release once the held boundary actually joins.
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
                //◆ Establish the held boundary positively: the browser tail is observed owed, not absent.
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Owed;

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.NotNull(ended.Terminal);
                Assert.True(ended.ReleaseOwed);
                Assert.Contains(ReleaseBlocker.BrowserOwed, ended.Blockers);
                Assert.NotEqual(LifecyclePhase.Released, arranged.Standing.ReadPhase());

                //◆ Entering the ending started this unit's own wake, and the sealing facts were not written
                //◆ while a foreground join was still owed.
                Assert.Empty(arranged.Record.Handoffs);
                Assert.Empty(arranged.Record.Closures);
                Assert.Equal(0, arranged.Record.CloseCalls);
                int browserCallsAfterEnd = arranged.Cleanup.BrowserRetireCalls;
                Assert.True(arranged.Time.TimerCount > 0);

                int wakes = arranged.Time.FireEnabledTimers();
                Assert.True(wakes > 0);
                Assert.True(arranged.Cleanup.BrowserRetireCalls > browserCallsAfterEnd);
                Assert.NotEqual(LifecyclePhase.Released, arranged.Standing.ReadPhase());

                //◆ A pass that establishes nothing new reports no progress, so a permanently owed tail can never
                //◆ be read as advancing. Its diagnostics drain completes healthily here, with nothing to carry
                //◆ and its coverage already durable: completing is not advancing.
                LifecycleAdvanceAnswer stuck = arranged.Subject.AdvanceLifecycle();
                Assert.False(stuck.Progressed);
                Assert.False(stuck.Released);
                LifecycleAdvanceAnswer stillStuck = arranged.Subject.AdvanceLifecycle();
                Assert.False(stillStuck.Progressed);
                Assert.False(stillStuck.Released);

                //◆ Healthy recovery: once the boundary is actually joined, the owned activity reaches release by
                //◆ itself and the record course is closed last.
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Retired;
                arranged.Time.FireEnabledTimers();

                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
                //◆ Each sealing fact is appended exactly once, in the order the owners require, with the record
                //◆ course closed last and the owed durable work handed over by one kick.
                Assert.Single(arranged.Record.Closures);
                Assert.Single(arranged.Record.Handoffs);
                Assert.Equal(1, arranged.Record.CloseCalls);
                Assert.Equal(1, arranged.Host.KickCalls);
                //◆ This activation froze no policy terms at all, so the handover carries no idle linger and the
                //◆ worker it launches takes its own documented default: an absent value is handed over absent.
                Assert.Equal(FrozenPolicyKind.NoConfiguredCoverage, arranged.Activation.Policy.Kind);
                Assert.Null(arranged.Host.Kicked.WorkerIdleBound);
                Assert.Equal(ObservedEffect.Observed, arranged.Record.Handoffs[0].ForegroundCleanup);
                Assert.Equal(arranged.Standing.ReadAcceptedTerminal().Basis.FactId,
                    arranged.Record.Handoffs[0].Terminal.FactId);

                //◆ Release is idempotent and needs no further pass once actually observed.
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
            }
        }

        //◆ A retirement request asked while this acknowledged execution has not released joins owners; it never
        //◆ ends one. The one original cut armed before that acknowledgement still owns the ending, so the
        //◆ deadline and the owned progress activity survive the request; the lapse then drives the existing
        //◆ ending, which elects the terminal, and only the attempt after release joins the real owners.
        //◇ Retiring them here left this owner answering Owed on every later attempt, with no owner able to
        //◇ reach a terminal, a release or a closure. The disposed deadline is the decisive witness, because a
        //◇ disposed wake never fires again.
        [Fact]
        public void Retire_KeepsTheOriginalDeadlineAndProgress_UntilTheLapseReleasesTheExecutionItself()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                Assert.True(arranged.Standing.IsActivationAcknowledged());
                Assert.True(arranged.Time.TimerCount > 0);
                Assert.Null(arranged.Standing.ReadAcceptedTerminal());

                //◆ The retirement a lost channel provokes: owed, and nothing of this live course touched.
                RunRetireAnswer early = arranged.Subject.Retire(new RunRetireRequest(
                    arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Owed, early.Status);
                Assert.False(arranged.Time.AllTimersDisposed());
                Assert.Equal(0, arranged.Cleanup.CaptureRetireCalls);
                Assert.Equal(0, arranged.Cleanup.BrowserRetireCalls);
                Assert.Equal(0, arranged.Cleanup.ProcessRetireCalls);
                Assert.Equal(0, arranged.Record.CloseCalls);
                Assert.Empty(arranged.Record.Handoffs);
                Assert.Empty(arranged.Record.Closures);
                Assert.NotEqual(LifecyclePhase.Released, arranged.Standing.ReadPhase());

                //◆ The surviving original cut still ends this execution, through its own owners and with no
                //◆  later caller: the lapse and the owned passes elect the terminal, bind the handoff and seal
                //◆  the closure within a bounded number of sweeps.
                //◇ Which sweep delivers which callback is the clock helper's own business, so no intermediate
                //◇ phase is pinned: one sweep can deliver both the lapse and an already enabled pass.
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
                //◆ The ending this release carries is the deadline's own, so nothing was ended by a caller:
                //◆  no End receipt was ever sent and no normal end was recorded for it.
                Assert.Contains(arranged.Record.Lifecycles, s => s.Fact.Kind == LifecycleFactKind.Deadline);
                Assert.DoesNotContain(arranged.Record.Lifecycles,
                    s => s.Fact.Kind == LifecycleFactKind.NormalEnd);
                //◆ And it ended on the instant the first arming fixed: the retained original cut is unchanged,
                //◆  so no sweep, confirm or retry restamped or extended this execution's duration.
                Assert.Equal(original.EntryTimestamp, arranged.ExecutionCut().EntryTimestamp);
                Assert.Equal(original.Bound, arranged.ExecutionCut().Bound);

                //◆ Only now does retirement join the real owners, so this owner can answer Retired at all.
                RunRetireAnswer joined = arranged.Subject.Retire(new RunRetireRequest(
                    arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Retired, joined.Status);
                Assert.True(arranged.Time.AllTimersDisposed());
                Assert.True(arranged.Cleanup.CaptureRetireCalls > 0);
                Assert.True(arranged.Cleanup.BrowserRetireCalls > 0);
                Assert.True(arranged.Cleanup.ProcessRetireCalls > 0);
            }
        }

        //◆ The deadline owns this execution's ending, so a host that grants no timer admits no execution: the
        //◆ activation answers Unavailable, capture is never started and no activation fact is committed, and
        //◆ the proposal left behind is retired promptly. There is no state in which this owner could only ever
        //◆ answer Owed, which a swallowed arming failure would have created.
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

                //◆ The exact same invocation retried before any retirement is answered by the same definite
                //◆  failure, not confirmed into a live execution: this owner arms once, so a retry has no way
                //◆  to establish the ending its course lost, and it commits nothing and acknowledges nothing.
                RunActivationAnswer retried = arranged.Activate(null);
                Assert.Equal(RunActivationStatus.Unavailable, retried.Status);
                Assert.False(arranged.Standing.IsActivationAcknowledged());
                Assert.Equal(0, arranged.Cleanup.CaptureStartCalls);
                Assert.Empty(arranged.Record.Activations);
                Assert.Equal(0, arranged.Time.TimerCount);

                //◆ The same retry once the host grants timers again answers the same way, because the failure
                //◆  that closed this admission is already definite: a healthy provider reopens no admission,
                //◆  starts no second timer and does not restamp the proposal's own original instant.
                arranged.Time.CreateTimerThrows = false;
                RunActivationAnswer healthyRetry = arranged.Activate(null);
                Assert.Equal(RunActivationStatus.Unavailable, healthyRetry.Status);
                Assert.False(arranged.Standing.IsActivationAcknowledged());
                Assert.Equal(0, arranged.Cleanup.CaptureStartCalls);
                Assert.Empty(arranged.Record.Activations);
                Assert.Equal(0, arranged.Time.TimerCount);
                Assert.Equal(proposed.EntryTimestamp, arranged.ExecutionCut().EntryTimestamp);
                Assert.Equal(proposed.Bound, arranged.ExecutionCut().Bound);

                //◆ Nothing is protected, so the unused resources close on the first attempt, and neither retry
                //◆  stranded that cleanup or made this owner answer Owed instead.
                RunRetireAnswer retired = arranged.Subject.Retire(new RunRetireRequest(
                    arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Retired, retired.Status);
                Assert.Equal(1, arranged.Cleanup.CaptureRetireCalls);
                Assert.Equal(1, arranged.Cleanup.BrowserRetireCalls);
                Assert.Equal(1, arranged.Cleanup.ProcessRetireCalls);
                Assert.Equal(1, arranged.Record.CloseCalls);
            }

            //◆ What was refused is this one course's own admission, so an independent startup on a host that
            //◆ grants timers is admitted exactly as before: the refusal is not a property of the provider.
            using (LifecycleUnderTest healthy = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, healthy.Activate(null).Status);
                Assert.True(healthy.Standing.IsActivationAcknowledged());
                Assert.True(healthy.Time.TimerCount > 0);
                Assert.Single(healthy.Record.Activations);
            }
        }

        //◆ An activation whose own append was refused admitted no authored work, so the proposal it left is not
        //◆ a live execution: retirement closes its unused resources on the first attempt. This owner invents no
        //◆ End, no runner death and no handoff for it, so whatever that append actually established stays the
        //◆ record's to state and a later writer's authority over it is unchanged.
        //◇ A refused append left nothing durable and an unknown one may have left the activation durable; the
        //◇ two answers stay distinct here, and neither licenses a fabricated ending.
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
                //◆ No ending was invented for it: no terminal, no handoff and no recording closure exist.
                Assert.Null(arranged.Standing.ReadAcceptedTerminal());
                Assert.Empty(arranged.Record.Handoffs);
                Assert.Empty(arranged.Record.Closures);

                using (LifecycleUnderTest unknown = new LifecycleUnderTest())
                {
                    unknown.Record.Script(FactWriteStatus.Uncertain);
                    RunActivationAnswer uncertain = unknown.Activate(null);
                    //◆ The distinct answer for an append whose outcome is unknown, not a refusal.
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

        //◆ Read elapsed first; a timer callback is a wake, not the authority for the execution deadline.
        [Fact]
        public void Deadline_KeepsOriginalCutWithDelayedOrUndeliveredWake()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                //◆ The owned deadline itself: an early wake rearms and elects nothing; only an actually elapsed
                //◆ original cut calls its owner, exactly once however many wakes arrive.
                int lapses = 0;
                MonotonicCut executionCut = new MonotonicCut(arranged.Time.GetTimestamp(),
                    TimeSpan.FromSeconds(10));
                arranged.Deadline.Arm(executionCut, () => lapses++);

                arranged.Time.Advance(TimeSpan.FromSeconds(4));
                Assert.Equal(1, arranged.Time.FireEnabledTimers());
                Assert.Equal(0, lapses);

                //◆ A second arming with another cut is ignored: one original execution cut cannot be restamped.
                arranged.Deadline.Arm(new MonotonicCut(arranged.Time.GetTimestamp(), TimeSpan.FromHours(1)),
                    () => lapses += 100);
                Assert.Equal(1, arranged.Time.TimerCount);

                arranged.Time.Advance(TimeSpan.FromSeconds(7));
                arranged.Time.FireEnabledTimers();
                Assert.Equal(1, lapses);
                arranged.Time.FireEnabledTimers();
                Assert.Equal(1, lapses);

                //◆ A stop request disables further wakes without disposing the owned timer, which stays this
                //◆ owner's to dispose and join at its retirement.
                arranged.Deadline.RequestStop();
                Assert.False(arranged.Time.AllTimersDisposed());
                Assert.Equal(0, arranged.Time.FireEnabledTimers());
                Assert.Equal(RunRetireStatus.Retired,
                    arranged.Deadline.Retire(arranged.CallerCut(CallerBound), CancellationToken.None).Status);
                Assert.True(arranged.Time.AllTimersDisposed());
            }

            using (LifecycleUnderTest undelivered = new LifecycleUnderTest())
            {
                //◆ An undelivered wake changes nothing: End reads elapsed time against the one original cut and
                //◆ elects the deadline cause itself, so a lost callback cannot turn a timeout into a normal end.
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
                //◆ The pure rule, not this unit, turns the cause into the outcome: the cause reached Propose.
                ProposalCall proposed = undelivered.EndingProposal();
                Assert.NotNull(proposed);
                Assert.Equal(LifecycleFactKind.Deadline, proposed.PendingLifecycle.Kind);
                Assert.Null(proposed.PendingCommand);
            }

            using (LifecycleUnderTest beforeDeadline = new LifecycleUnderTest())
            {
                //◇ The same End on an unelapsed cut must elect a normal end, which is what makes the deadline
                //◇ assertion above discriminate rather than always reporting a timeout.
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

        //◆ A Stop/Dispose request and a timed Join do not establish native completion or Commands exclusion
        //◆ release.
        [Fact]
        public void Retire_DoesNotClaimUnjoinedBrowserCaptureOrRecordWorkEnded()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                //◆ A proposal whose own append never acknowledged it: no authored work was admitted, so this is
                //◆  the state in which retirement actually joins owners rather than protecting a live course.
                arranged.SeedActivation(ExecutionDuration, 4, false);
                arranged.Cleanup.CaptureRetirement = CaptureStanding.Owed;
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Owed;
                arranged.Cleanup.ProcessRetirement = RetireOwnedStatus.Owed;
                arranged.Record.CommandsClosed = false;
                //◆ Both owned activities are actually running, so retirement has real timers to dispose and
                //◆ callbacks to join rather than nothing at all.
                arranged.Deadline.Arm(arranged.ExecutionCut(), () => { });
                arranged.Progress.RequestAdvance(arranged.Subject);
                Assert.Equal(2, arranged.Time.TimerCount);

                RunRetireAnswer owed = arranged.Subject.Retire(
                    new RunRetireRequest(arranged.CallerCut(CallerBound)), CancellationToken.None);

                //◆ Every owner was actually asked, and an owed answer from any of them refuses the claim.
                Assert.Equal(RunRetireStatus.Owed, owed.Status);
                Assert.Equal(1, arranged.Cleanup.CaptureRetireCalls);
                Assert.Equal(1, arranged.Cleanup.BrowserRetireCalls);
                Assert.Equal(1, arranged.Cleanup.ProcessRetireCalls);
                Assert.Equal(1, arranged.Record.CloseCalls);

                //◆ The owned timers are disposed by the first retirement, and that disposal alone did not make
                //◆ the collaborators' unjoined tails retired.
                Assert.True(arranged.Time.AllTimersDisposed());
                Assert.Equal(2, arranged.Time.DisposeCount());

                arranged.Cleanup.CaptureRetirement = CaptureStanding.Retired;
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Retired;
                arranged.Cleanup.ProcessRetirement = RetireOwnedStatus.Retired;
                arranged.Record.CommandsClosed = true;

                RunRetireAnswer retired = arranged.Subject.Retire(
                    new RunRetireRequest(arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(RunRetireStatus.Retired, retired.Status);

                //◆ Repeated retirement answers current standing and never disposes an owned timer twice.
                int disposals = arranged.Time.DisposeCount();
                arranged.Subject.Retire(new RunRetireRequest(arranged.CallerCut(CallerBound)),
                    CancellationToken.None);
                Assert.Equal(disposals, arranged.Time.DisposeCount());
            }
        }

        //◆ Preserve original exception category, phase and step; a failed catch clock yields unknown time, not
        //◆ stale time.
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

                //◆ The fault entry point was actually reached, and its category, phase and step are the original
                //◆ ones rather than a generic unexpected label.
                Assert.Equal(1, arranged.Cleanup.BrowserRetireCalls);
                Assert.Contains(ReleaseBlocker.LifecycleFault, faulted.Blockers);
                Assert.Contains(ReleaseBlocker.BrowserOwed, faulted.Blockers);
                LifecycleFaultObservation observed = faulted.LastFault;
                Assert.NotNull(observed);
                Assert.Equal(LifecycleFaultCategory.InvalidOperation, observed.Category);
                Assert.Equal(LifecycleFaultPhase.Ending, observed.Phase);
                Assert.Equal(LifecycleFaultStep.Cleanup, observed.Step);
                Assert.NotNull(observed.Observed);
                //◆ The catch's own reading, in persisted 100 ns units, which deliberately differ from the raw
                //◆ TimeProvider units the live cut carries.
                Assert.Equal(arranged.PersistedTickOf(arranged.Time.GetTimestamp()), observed.Observed.SourceTick);
                Assert.NotEqual(arranged.Time.GetTimestamp(), observed.Observed.SourceTick);

                //◆ The fault elected no outcome: the accepted terminal and summary are the ones the accepted
                //◆ append installed, unchanged by the catch.
                TerminalSnapshot afterFault = arranged.Standing.ReadAcceptedTerminal();
                Assert.NotNull(afterFault);
                Assert.Equal(TerminalOutcome.Succeeded, afterFault.Outcome);

                //◆ A catch whose own clock read fails reports unknown time, never the earlier reading.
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

        //◆ One commit owner serializes proposal/append; accepted summary changes only with that same accepted fact.
        //◆ Confirm the exact occupied append on Committed/Existing once; Uncertain cannot install or double-count.
        //◆ Retried payload/decision keep original observations, count and proposal; a fresh wait cut changes none.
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
                //◆ The rule saw the admission's own frozen classification and intent, with no prior state for a
                //◆ command's first accepted state.
                ProposalCall admissionProposal = Assert.Single(arranged.Outcomes.Proposals);
                Assert.Null(admissionProposal.Facts.PriorCommand);
                Assert.Equal(CommandStage.Admitted, admissionProposal.PendingCommand.Stage);
                Assert.Equal(EffectiveClassification.ContinuationPermitted,
                    admissionProposal.PendingCommand.Classification);
                Assert.Equal(CommandIntent.EnterText, admissionProposal.PendingCommand.Intent);
                Assert.Equal(4, admissionProposal.Facts.SoftFailureMaximum);

                //◆ One soft failure, recorded with no stored issuance: the attempt identity the line supplied is
                //◆ passed through exactly, a null one included, and no issuance is fabricated.
                CommandObservations observations = LifecycleValues.Observations("provider-1", 180,
                    LifecycleValues.Session("session-1", 1), true);
                ObjectiveResult failed = LifecycleValues.Result(ObjectiveResultKind.Failed, observations);
                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(1, true, 0), null));
                //◇ Three scripted non-acknowledgements in a row: the first submission, the resubmission a later
                //◇ request drives, and one exact retry that expires. Only the fourth is acknowledged.
                arranged.Record.Script(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain,
                    FactWriteStatus.Expired);

                CommandWriteAnswer uncertain = arranged.Subject.RecordResult(admission.Reference, null, failed,
                    first, CancellationToken.None);

                //◆ An unknown reply installs nothing and retains the exact payload and its frozen decision.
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

                //◆ No later write or admission passes before that slot ends: a new command is answered owed and
                //◆ nothing new is appended or proposed.
                CommandAdmission later = LifecycleValues.Admission("line-2", 2, 200,
                    EffectiveClassification.Blocking, CommandIntent.ActivateTarget);
                CommandWriteAnswer blocked = arranged.Subject.Admit(later, first, CancellationToken.None);
                Assert.Equal(FactWriteStatus.Uncertain, blocked.Write.Status);
                Assert.Single(arranged.Record.Admitted);
                Assert.Equal(2, arranged.Outcomes.Proposals.Count);
                //◆ That later request resubmitted the retained payload rather than proposing anything new.
                Assert.Equal(2, arranged.Record.Results.Count);
                AssertSamePayload(firstSubmission, arranged.Record.Results[1]);

                //◆ An exact retry under a fresh storage wait cut that expires does not disprove the original
                //◆ acceptance: the payload, decision and observations stay retained for a further retry.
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

                //◆ The healthy acknowledgement of that same slot installs the frozen decision exactly once.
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

                //◆ Nothing else reached the record between the first submission and its acknowledgement: the
                //◆ blocked later admission appended nothing of its own.
                Assert.Equal(new[] { "admit", "result", "result", "result", "result" },
                    arranged.Record.Calls.ToArray());

                //◆ A later accepted append of the same command carries that command's own previous accepted
                //◆ state as PriorCommand, never the preceding different authored command.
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

        //◆ Current terminal Stop belongs to the lifecycle response; cached Continue and original append stay unchanged.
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

                //◆ A blocking failure's accepted append latches this execution's terminal.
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

                //◆ The line still answers its own semantic outcome; only the returned control becomes Stop.
                arranged.Lines.StandingAnswer = new LineAnswer(LineStatus.Passed, "line answer",
                    ContinuationKind.Continue, null, TerminalPersistence.NotApplicable);
                LineAnswer presented = arranged.Subject.Execute(new ExecuteRequest(arranged.Activation.Binding,
                    "request-2", LifecycleValues.Line("line-2", "target-2")), CancellationToken.None);

                Assert.Equal(LineStatus.Passed, presented.Status);
                Assert.Equal("line answer", presented.Message);
                Assert.Equal(ContinuationKind.Stop, presented.Continuation);
                Assert.Same(accepted, presented.Terminal);
                Assert.Equal(TerminalPersistence.Durable, presented.Persistence);

                //◆ Nothing was rewritten: no new append, no new proposal and the installed summary is unchanged.
                Assert.Equal(appends, arranged.Record.Calls.Count);
                Assert.Equal(proposals, arranged.Outcomes.Proposals.Count);
                Assert.Same(installed, arranged.Standing.ReadCommandSummary());
                Assert.Null(arranged.Standing.ReadPendingCommit());
                Assert.Single(arranged.Lines.Runs);
            }
        }

        //◆ Reusing the last request ID with a different full authored line/binding conflicts before proposal/effects.
        //◆ Owed at its own owner: that a changed authored payload under the same request ID conflicts is the
        //◆ authored-line owner's promise and is asserted by its own unit facts; this unit proves the foreign
        //◆ binding refusal and the exact unchanged request it hands that owner.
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

                //◆ Refused before any proposal, append or line dispatch.
                Assert.Equal(LineStatus.Refused, refused.Status);
                Assert.Equal(ContinuationKind.Stop, refused.Continuation);
                Assert.Empty(arranged.Lines.Runs);
                Assert.Empty(arranged.Outcomes.Proposals);
                Assert.Empty(arranged.Record.Calls);

                //◆ The same activation id under another execution id is foreign too, so an exact pair is needed.
                Assert.Equal(LineStatus.Refused, arranged.Subject.Execute(new ExecuteRequest(
                    new ExecutionBinding(LifecycleValues.Root(), LifecycleValues.ExecutionId, "activation-other"),
                    "request-1", LifecycleValues.Line("line-1", "target-1")), CancellationToken.None).Status);
                Assert.Empty(arranged.Lines.Runs);

                //◆ The original binding reaches the line owner with the exact request id, the complete authored
                //◆ value and the one original execution cut, which is what lets that owner judge a re-ask.
                AuthoredLine line = LifecycleValues.Line("line-1", "target-1");
                arranged.Subject.Execute(new ExecuteRequest(arranged.Activation.Binding, "request-1", line),
                    CancellationToken.None);

                RunCall ran = Assert.Single(arranged.Lines.Runs);
                Assert.Equal("request-1", ran.RequestId);
                Assert.Same(line, ran.Line);
                Assert.Equal(arranged.ExecutionCut().EntryTimestamp, ran.ExecutionCut.EntryTimestamp);
                Assert.Equal(arranged.ExecutionCut().Bound, ran.ExecutionCut.Bound);
                Assert.NotNull(ran.Arrival);

                //◆ After admission closes, no later line is admitted at all: the current terminal standing is
                //◆ returned instead of a new dispatch.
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

        //◆ Remember only confirmed Succeeded EndSession for its actual observed session pair, never a textual name.
        [Fact]
        public void EndSession_CachesOnlyAcceptedSuccessForTheExactObservedSession()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                ObservedSession second = LifecycleValues.Session("session-1", 2);

                //◆ An unaccepted end is never remembered, however healthy its result looks.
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

                //◇ Clear the retained slot so the next case-local step is its own deliberate arrangement.
                Assert.Equal(FactWriteStatus.Committed,
                    arranged.Subject.SettlePendingCommandWrite(arranged.CallerCut(CallerBound),
                        CancellationToken.None));
                OutcomeCommand remembered = arranged.Standing.FindSucceededSessionEnd(second);
                Assert.NotNull(remembered);
                Assert.Equal(CommandIntent.EndSession, remembered.Intent);
                Assert.Equal("session-1", remembered.Session.SessionId);
                Assert.Equal(2, remembered.Session.Occurrence);

                //◆ The exact observed pair selects it: another occurrence of the same textual name is not it.
                Assert.Null(arranged.Standing.FindSucceededSessionEnd(LifecycleValues.Session("session-1", 1)));
                Assert.Null(arranged.Standing.FindSucceededSessionEnd(LifecycleValues.Session("session-2", 2)));

                //◆ A failed end and a successful non-end command are not remembered as a successful session end.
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

                //◆ At the ending, the remembered successful end of the selected final command's own observed
                //◆ session is the exact SessionEndCommand probe the rule receives: the final command's session
                //◆ here is occurrence 4, which has no remembered successful end, so none is offered.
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
                //◆ The positive pair: when the selected final command's own observed session is the one whose
                //◆ successful end was remembered, that exact remembered end reaches the rule.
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

        //◆ A record reader whose own close did not establish Retired stays this owner's custody: release is owed
        //◆ with a truthful blocker, no second reader is opened over it, and the next pass re-drives that close.
        [Fact]
        public void Reader_KeepsCustodyAndRecordCloseOwedUntilItsCloseEstablishesRetired()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                //◆ Establish the owed close positively: the reader's own close answers Owed, which is a real
                //◆ status of its contract, not an exception and not an absent answer. It stays owed across one
                //◆ further pass, so the retained reference is actually re-driven rather than coincidentally
                //◆ cleared by the very next close.
                arranged.Record.ReaderCloses.Enqueue(ReaderCloseStatus.Owed);
                arranged.Record.ReaderCloses.Enqueue(ReaderCloseStatus.Owed);

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                //◆ The terminal was still elected, and the reader that read it back is retained.
                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.True(ended.ReleaseOwed);
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, ended.Blockers);
                Assert.NotNull(arranged.Standing.ReadOutstandingReader());
                Assert.Single(arranged.Record.ReadersIssued);
                Assert.Equal(1, arranged.Record.ReaderCloseCalls);
                //◆ Nothing claimed the record course closed while a reader still held it.
                Assert.Equal(0, arranged.Record.CloseCalls);
                Assert.Empty(arranged.Record.Handoffs);

                //◆ Release is refused while that custody is held, and no further reader is opened over it.
                ReleaseAnswer owed = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Owed, owed.Status);
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, owed.Blockers);
                Assert.NotEqual(LifecyclePhase.Released, arranged.Standing.ReadPhase());
                Assert.Single(arranged.Record.ReadersIssued);
                //◆ That exact same reader's close was re-driven on the owner's next pass.
                Assert.Equal(2, arranged.Record.ReaderCloseCalls);
                Assert.Same(arranged.Record.ReadersIssued[0], arranged.Standing.ReadOutstandingReader());

                //◆ Healthy release once the reader's own close actually establishes Retired.
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
                Assert.Null(arranged.Standing.ReadOutstandingReader());
                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
                Assert.Equal(1, arranged.Record.CloseCalls);
            }
        }

        //◆ The caller's reported supported-completion failure joins this execution's own accepted command standing
        //◆ before the ending freezes, so the facts the terminal is elected from carry the failures the runtime
        //◆ accepted AND the one its caller observed. It raises the supported-failure fact alone: the counted soft
        //◆ failures and unresolved commands are untouched, so no continuation allowance is spent by the report.
        //◆ Distinguishing: the two ends differ in that one bit alone, and the lifecycle is given no decision rule
        //◆ here, so a report that never reached the policy port, or one that arrived as a counted soft failure,
        //◆ would show in the retained facts. What the rule then elects is the policy owner's own claim.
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

        //◆ A record this build cannot write live is explained as an incompatible format, not as damaged bytes and
        //◆ not as an invalid request: that is the one explanation an operator can act on, because the record is
        //◆ intact and recovery is what completes it. Nothing is armed, admitted or appended by the refusal.
        //◆ Distinguishing: the same refusal status and fault without the format fact must stay Corrupt, so an
        //◆ explanation that followed the fault alone, or overrode every refusal, would show here.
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

        //◆ A durable activation read back from the record is historical evidence, never authority: without this
        //◆ instance's own retained proposal and live cut it starts no timer or capture, admits no authored work
        //◆ and reports the original owner ended, while the custody it did acquire is driven.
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

                    //◆ Even a historical header whose recorded clock label matches this process is not re-armed.
                    Assert.Equal(RunActivationStatus.Refused, refused.Status);
                    Assert.Equal(RefusalExplanation.OriginalOwnerEnded, refused.Refusal);
                    Assert.Null(refused.Binding);
                    Assert.Equal(0, arranged.Time.TimerCount);
                    Assert.Equal(0, arranged.Cleanup.CaptureStartCalls);
                    Assert.Empty(arranged.Record.Activations);
                    Assert.Null(arranged.Standing.ReadActivation());
                    Assert.False(arranged.Standing.ReadLiveExecutionCut().HasValue);
                    Assert.False(arranged.Standing.IsActivationAcknowledged());
                    //◆ Normal admission is closed and the acquired record course was driven closed.
                    Assert.Equal(LifecyclePhase.Ending, arranged.Standing.ReadPhase());
                    Assert.Equal(1, arranged.Record.CloseCalls);

                    //◆ No authored work is admitted against a historical header.
                    arranged.Lines.StandingAnswer = new LineAnswer(LineStatus.Passed, null,
                        ContinuationKind.Continue, null, TerminalPersistence.NotApplicable);
                    LineAnswer refusedLine = arranged.Subject.Execute(new ExecuteRequest(historical.Binding,
                        "request-1", LifecycleValues.Line("line-1", "target-1")), CancellationToken.None);
                    Assert.Equal(LineStatus.Unestablished, refusedLine.Status);
                    Assert.Empty(arranged.Lines.Runs);
                }
        }

        //◆ A same-instance lost acknowledgement is confirmed against the retained original: the original
        //◆ proposal, its live cut, the one timer and the one capture are reused, policy is not re-resolved, the
        //◆ duration is not extended, and exactly one activation reaches the record.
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

                //◆ The acknowledgement is unknown, so the activation is pending, not acknowledged; the deadline
                //◆ is already armed and the exact proposal stays retained. Capture waits for confirmation.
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

                //◆ Authored work is not admitted while the activation is only pending.
                arranged.Lines.StandingAnswer = new LineAnswer(LineStatus.Passed, null, ContinuationKind.Continue,
                    null, TerminalPersistence.NotApplicable);
                Assert.Equal(LineStatus.Unestablished, arranged.Subject.Execute(new ExecuteRequest(
                    original.Binding, "request-1", LifecycleValues.Line("line-1", "target-1")),
                    CancellationToken.None).Status);
                Assert.Empty(arranged.Lines.Runs);

                //◆ The retry confirms that exact retained proposal. Nothing new is proposed, sampled or armed:
                //◆ no new activation payload, no second policy read and no re-armed
                //◆ deadline. Confirmation starts Capture and this owner's progress pace, because this is
                //◆ the point at which the activation finally became durable and the execution live; a late
                //◆ acknowledgement must not leave the live evidence drain unstarted for the whole run.
                arranged.Time.Advance(TimeSpan.FromSeconds(4));
                RunActivationAnswer confirmed = arranged.Subject.Activate(request, arranged.Host,
                    CancellationToken.None);

                Assert.Equal(RunActivationStatus.Existing, confirmed.Status);
                Assert.True(arranged.Standing.IsActivationAcknowledged());
                Assert.Same(original, arranged.Standing.ReadActivation());
                //◆ Every submission was that same retained snapshot, so the retry proposed nothing fresh, and
                //◆ the canonical course accepted exactly one durable activation row for them.
                Assert.Equal(2, arranged.Record.Activations.Count);
                for (int index = 0; index < arranged.Record.Activations.Count; index++)
                    Assert.Same(original, arranged.Record.Activations[index]);
                Assert.Equal(1L, arranged.Record.CommandsPrefix().LastSequence);
                Assert.Equal(rawAtActivation, arranged.Standing.ReadLiveExecutionCut().Value.EntryTimestamp);
                Assert.Equal(ExecutionDuration, arranged.Standing.ReadLiveExecutionCut().Value.Bound);
                //◆ The original deadline timer plus the progress pace this acknowledgement started, and the
                //◆ deadline is still the one armed at the original origin rather than a fresh one.
                Assert.Equal(2, arranged.Time.TimerCount);
                Assert.Equal(MonotonicCut.ArmInterval(ExecutionDuration), arranged.Time.TimerAt(0).DueTime);
                Assert.Equal(TimeSpan.Zero, arranged.Time.TimerAt(1).DueTime);
                Assert.Equal(1, arranged.Cleanup.CaptureStartCalls);
                Assert.Equal(1, arranged.Host.PolicyReads);
                Assert.Null(arranged.Standing.ReadPendingCommit());

                //◆ The local deadline still expires at the original duration from the original origin, however
                //◆ late the acknowledgement arrived: the delay never extended the budget.
                arranged.Time.Advance(ExecutionDuration);
                //◆ The deadline's own wake (timer 0), delivered without the progress pass it then requests.
                Assert.True(arranged.Time.TimerAt(0).Fire());
                Assert.Equal(LifecyclePhase.Ending, arranged.Standing.ReadPhase());
                Assert.Equal(LifecycleFactKind.Deadline, arranged.Standing.ReadEndingCause().Kind);
            }
        }

        //◆ A different invocation, or the same invocation with a changed canonical activation meaning, conflicts
        //◆ even against this owner's own in-memory activation; neither becomes an Existing.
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

                //◆ Same invocation, changed meaning: a different runner identity changes the canonical meaning.
                RunActivationAnswer changedMeaning = arranged.Subject.Activate(new RunActivationRequest(
                    "invocation-1", LifecycleValues.References(), false, TimeSpan.Zero, false, 0,
                    LifecycleValues.Process(2020), null, arranged.CallerCut(CallerBound)), arranged.Host,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.Refused, changedMeaning.Status);
                Assert.Equal(RefusalExplanation.Conflict, changedMeaning.Refusal);

                //◆ A conflict appends nothing and leaves the one original activation and both of this owner's
                //◆ own activities untouched: no third timer, no second deadline and no second progress pace.
                Assert.Equal(appends, arranged.Record.Activations.Count);
                Assert.Equal(2, arranged.Time.TimerCount);
                Assert.Equal(1, arranged.Cleanup.CaptureStartCalls);
            }
        }

        //◆ Coordinates that cannot be established are reported unavailable before the activation is accepted;
        //◆ no domain, origin or default is substituted and nothing is appended or armed.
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

        //◆ Each browser loss is recorded once as its own boundary observation, with its original sequence,
        //◆ times, participant birth identity and session preserved, and attributed only for that exact sequence.
        [Fact]
        public void Boundary_AttributesEachLossToItsOwnExactCommandAndKeepsOwedObservationsOwed()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null);

                //◆ An older command is accepted, then a newer one; the loss attributes to the older one while the
                //◆ newer is the latest admitted command, and a second loss is attributed to nothing at all.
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

                //◆ Attribution was asked for each exact sequence, never for a latest-command shortcut.
                Assert.Contains(4L, arranged.Lines.AttributionAsks);
                Assert.Contains(5L, arranged.Lines.AttributionAsks);

                LifecycleSubmission attributedLoss = FindBoundary(arranged, 5150);
                LifecycleSubmission unattributedLoss = FindBoundary(arranged, 5151);

                //◆ The older loss names its own exact original command and session despite the newer admission.
                Assert.NotNull(attributedLoss.Fact.Command);
                Assert.Equal("line-older", attributedLoss.Fact.Command.AdmissionId);
                Assert.Equal(1L, attributedLoss.Fact.Command.Sequence);
                Assert.Equal("session-older", attributedLoss.Fact.Session.SessionId);
                Assert.Equal(BoundaryKind.PageLifecycle, attributedLoss.Fact.Boundary);
                //◆ Its own received and source times and exact birth identity are preserved, not restamped.
                Assert.Equal(1200L, attributedLoss.Fact.Observed.ReceiptTick);
                Assert.Equal(1205L, attributedLoss.Fact.Source.ReceiptTick);
                Assert.Equal(5150, attributedLoss.Fact.Participant.Pid);
                Assert.Equal(LifecycleValues.Birth, attributedLoss.Fact.Participant.StartTime);

                //◆ An unattributed loss binds to no command at all: not the newest, not the older one.
                Assert.Null(unattributedLoss.Fact.Command);
                Assert.Equal("session-newer", unattributedLoss.Fact.Session.SessionId);
                Assert.Equal(BoundaryKind.Chrome, unattributedLoss.Fact.Boundary);
                //◆ A loss is an observed disconnection, never an observed stop, which only an intervention is.
                Assert.Equal(BoundaryObservationKind.Disconnected, unattributedLoss.Fact.Observation);
                Assert.Equal(ObservedEffect.Unknown, unattributedLoss.Fact.Effect);
                Assert.Equal(0, arranged.Cleanup.InterveneCalls);

                //◆ Both losses got their own evidence window, each naming its own original fact: the known
                //◆ command's loss and the unknown-attribution loss alike, because the window references the
                //◆ fact's identity rather than a command. An unknown attribution withholds no footage.
                Assert.Equal(2, arranged.Cleanup.BoundaryCauses.Count);
                Assert.Contains(attributedLoss.Fact, arranged.Cleanup.BoundaryCauses);
                Assert.Contains(unattributedLoss.Fact, arranged.Cleanup.BoundaryCauses);

                //◆ Accounted observations advance the cursor, so a healthy second drain re-reads nothing.
                int recorded = arranged.Record.Lifecycles.Count;
                Assert.Equal(OwedLineFacts.None, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Equal(recorded, arranged.Record.Lifecycles.Count);
                Assert.Equal(5L, arranged.Cleanup.BoundaryReads[arranged.Cleanup.BoundaryReads.Count - 1]);

                //◆ An unavailable reading is owed, never absent: the cursor does not move and no new command is
                //◆ admitted while it is owed.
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

        //◆ The ending probe follows the actual question: a pending cause that positively names a command selects
        //◆ that exact command, an ordinary normal end still selects the final admitted command, and a cause whose
        //◆ exact probe cannot be established elects no terminal at all.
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

                //◆ No command-bearing cause, so the exact final admitted command stays the selected probe.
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

                //◆ An older command is accepted, then a newer one, and the loss attributes to the older one.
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

                //◆ That cause's own exact command is the selected probe, not the newer admitted command.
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
                //◆ A cause naming a command this owner cannot establish elects nothing: the rule is not asked,
                //◆ so a null-as-absent answer can never become a false success.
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
                //◆ A member exit is an observed process exit, kept distinct from a disconnect and from a stop.
                Assert.Equal(0, unestablished.Cleanup.InterveneCalls);
            }
        }

        //◆ Entering the ending requests future progress only after the caller's own pass, so an immediate
        //◆ background pass cannot win the slot and no writer is reported owed that was never owed.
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

                //◆ The caller ran its own pass and reports only what it observed; no writer was owed.
                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.Contains(ReleaseBlocker.BrowserOwed, ended.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.WritersOwed, ended.Blockers);
                Assert.Null(arranged.Standing.ReadPendingCommit());

                //◆ The ending activity was asked for future progress, at its own declared pace, after that pass.
                ControlledTime.ControlledTimer progress = arranged.Time.TimerAt(0);
                Assert.Equal(1, arranged.Time.TimerCount);
                Assert.Equal(TimeSpan.Zero, progress.AskedAt(0));
                Assert.Equal(0, progress.Fires);

                //◆ Its first wake runs one pass; still owed, so it rearms at the declared pace rather than
                //◆ spinning or stopping.
                Assert.Equal(1, arranged.Time.FireEnabledTimers());
                Assert.Equal(1, progress.Fires);
                Assert.Equal(TimeSpan.FromMilliseconds(250), progress.DueTime);
                Assert.Equal(TimeSpan.FromMilliseconds(250), progress.AskedAt(progress.ChangeCount - 1));

                //◆ A caller that cannot take the slot names no blocker it did not observe.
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

                //◆ Healthy progress once the boundary joins: the activity reaches release by itself.
                arranged.Cleanup.BrowserRetirement = BrowserRetireStatus.Retired;
                arranged.Time.FireEnabledTimers();
                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
                Assert.Equal(1, arranged.Record.CloseCalls);

                //◆ Having released, it stops asking for more progress: a further wake rearms nothing and runs no
                //◆ second ending course.
                int askedAtRelease = progress.ChangeCount;
                arranged.Time.FireEnabledTimers();
                Assert.Equal(askedAtRelease, progress.ChangeCount);
                Assert.Equal(1, arranged.Record.CloseCalls);
                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
            }
        }

        //◆ A line reports a capture fault through the real lifecycle sink while Execute owns its slot.
        //◆ The snapshot carries the catch's time and step without changing the line's outcome or following work.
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

        //◆ The fault generation is counted atomically, so a fault recorded while a pass runs is never lost and a
        //◆ pass that saw one cannot report a clean release.
        //◇ Controlled overlap on this unit's own counter and a reached-fault check; it is not OS concurrency
        //◇ proof, and no native participant is involved.
        [Fact]
        public void Fault_CountsOverlappingRecordedFaultsWithoutLosingOne()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                int generationBefore = arranged.Standing.ReadFaultGeneration();
                Assert.Equal(0, generationBefore);

                //◆ Two threads count faults on the one standing at the same time; every increment survives.
                const int PerThread = 500;
                Thread other = new Thread(() =>
                {
                    for (int index = 0; index < PerThread; index++) arranged.Standing.CountFault();
                });
                other.Start();
                for (int index = 0; index < PerThread; index++) arranged.Standing.CountFault();
                Assert.True(other.Join(TimeSpan.FromSeconds(30)));

                Assert.Equal(2 * PerThread, arranged.Standing.ReadFaultGeneration());

                //◆ The pass reads that same generation, so a fault actually reached during a pass is reported.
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

        //◆ The runner's one timeout response carries the terminal durability actually known at the lapse, and the
        //◆ handoff later states that delivery; a stop request is not a browser boundary observation.
        [Fact]
        public void Deadline_AnswersRunnerTimeoutOnceWithKnownPersistenceAndRecordsItsDelivery()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                //◆ A deployment that configures a worker idle linger, so this activation freezes one and the
                //◆ handover below has an actual value of its own to carry.
                arranged.Host.Policy = LifecycleValues.AdmissionPolicy(TimeSpan.FromMilliseconds(250));
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 1000, BasisKind.Lifecycle, "deadline"));
                arranged.Cleanup.Intervention = BrowserInterveneStatus.NothingOutstanding;

                arranged.Time.Advance(ExecutionDuration);
                //◆ The deadline's own wake only (timer 0, armed before the progress pace), so this notice is
                //◆ observed as the callback made it rather than after a following ending pass.
                Assert.True(arranged.Time.TimerAt(0).Fire());

                //◆ One notice, carrying the lapse observation, the stop standing actually observed and the
                //◆ terminal durability known then, which at the lapse is unconfirmed.
                ScriptStopRequest notified = Assert.Single(arranged.Host.StopRequests);
                Assert.Equal(arranged.Activation.InvocationId, notified.RequestId);
                Assert.Equal(StopStanding.Observed, notified.Notice.Stop);
                Assert.Equal(TerminalPersistence.Unconfirmed, notified.Notice.Persistence);
                Assert.Null(notified.Notice.Terminal);
                Assert.Equal(arranged.Standing.ReadAdmissionClosure(), notified.Notice.Lapsed);
                //◆ A stop request is not a boundary observation: no boundary fact was recorded for it.
                Assert.Empty(arranged.Record.Lifecycles);

                //◆ The ending pass then records that same delivery standing in the handoff.
                arranged.Cleanup.Closure = LifecycleValues.CaptureClosed(1100);
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);

                Assert.Equal(ReleaseStatus.Released, released.Status);
                HandoffFact handoff = Assert.Single(arranged.Record.Handoffs);
                Assert.Equal(TerminalDeliveryStanding.Delivered, handoff.Delivery);
                //◆ The handoff carries the actual capture closure the capture owner answered with.
                Assert.NotNull(handoff.Capture);
                Assert.Equal("capture-closed", handoff.Capture.Identity);
                //◆ One notice only: a later pass does not re-answer the runner's timeout.
                Assert.Single(arranged.Host.StopRequests);

                //◆ The same pass hands the owed durable work over, and that handover carries this activation's
                //◆ own frozen idle linger: the value is read back from the activation this owner retained, so a
                //◆ kick that invented or dropped one could not satisfy it. Nothing resolves settings again here.
                Assert.Equal(1, arranged.Host.KickCalls);
                Assert.Same(arranged.Activation.Binding, arranged.Host.Kicked.Binding);
                Assert.Equal(FrozenPolicyKind.Resolved, arranged.Activation.Policy.Kind);
                Assert.Equal(arranged.Activation.Policy.Terms.Admission.WorkerIdleBound,
                    arranged.Host.Kicked.WorkerIdleBound);
                Assert.Equal(1, arranged.Host.PolicyReads);
            }
        }

        //◆ An owed line blocks normal election and sealing, and refusal has its own release blocker.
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

                //◆ Healthy progress once the line owes nothing: release follows with no line blocker at all.
                arranged.Lines.StandingOwed = OwedLineFacts.None;
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
            }
        }

        //◆ An accepted deadline terminal cannot authorize seal while the authored line is still owed.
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

        //◆ An occupied pending slot is never proposed over, by any producer: the original payload, observations
        //◆ and frozen decision survive, and the rule is not asked for a write that cannot be retained.
        [Fact]
        public void Pending_IsNeverProposedOverByADrainOrALaterWrite()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                //◇ A neutral standing proposal, so no boundary observation can coincidentally elect a terminal
                //◇ and the case stays about the pending slot.
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null);
                CommandAdmission admission = LifecycleValues.Admission("line-1", 1, 100,
                    EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText);
                AcceptAdmission(arranged, admission);

                //◆ Command A's result is retained after an unknown reply, with its own observations and decision.
                CommandObservations observations = LifecycleValues.Observations("provider-1", 180,
                    LifecycleValues.Session("session-1", 1), true);
                ObjectiveResult failed = LifecycleValues.Result(ObjectiveResultKind.Failed, observations);
                ExecutionDecision frozen = LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(1, true, 0), null);
                arranged.Outcomes.Script(frozen);
                //◇ Three unknown replies: the original submission, the resubmission the blocked admission
                //◇ drives, and the one the ending pass drives, so the slot is still occupied when that pass
                //◇ reports its blockers.
                arranged.Record.Script(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain,
                    FactWriteStatus.Uncertain);
                arranged.Subject.RecordResult(admission.Reference, null, failed,
                    arranged.CallerCut(CallerBound), CancellationToken.None);

                PendingCommandCommit retained = arranged.Standing.ReadPendingCommit();
                Assert.NotNull(retained);
                Assert.Same(failed, retained.Result);
                Assert.Same(frozen, retained.Decision);
                int proposals = arranged.Outcomes.Proposals.Count;

                //◆ A boundary loss now arrives. The drain must not propose over that retained command payload.
                arranged.Cleanup.Losses.Add(LifecycleValues.Loss(2, BrowserLossKind.ControlDisconnected, 5100,
                    1200, "session-1", 1));
                CommandWriteAnswer blockedAdmit = arranged.Subject.Admit(LifecycleValues.Admission("line-2", 2,
                    200, EffectiveClassification.Blocking, CommandIntent.ActivateTarget),
                    arranged.CallerCut(CallerBound), CancellationToken.None);

                Assert.NotEqual(FactWriteStatus.Committed, blockedAdmit.Write.Status);
                //◆ The exact original object, its observations and its frozen decision are still the retained
                //◆ ones, and no new proposal was asked for while the slot was occupied.
                Assert.Same(retained, arranged.Standing.ReadPendingCommit());
                Assert.Same(failed, arranged.Standing.ReadPendingCommit().Result);
                Assert.Same(observations, arranged.Standing.ReadPendingCommit().Result.Observations);
                Assert.Same(frozen, arranged.Standing.ReadPendingCommit().Decision);
                Assert.Equal(proposals, arranged.Outcomes.Proposals.Count);
                Assert.Empty(arranged.Record.Lifecycles);
                Assert.Single(arranged.Record.Admitted);

                //◆ The ending pass is equally protected, and reports the writer it actually observed as owed.
                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Contains(ReleaseBlocker.WritersOwed, ended.Blockers);
                Assert.Same(retained, arranged.Standing.ReadPendingCommit());
                Assert.Same(frozen, arranged.Standing.ReadPendingCommit().Decision);
                Assert.Equal(proposals, arranged.Outcomes.Proposals.Count);

                //◆ Healthy progress: once that exact write is acknowledged its own decision installs, and only
                //◆ then does the drain record the waiting boundary observation.
                Assert.Equal(FactWriteStatus.Committed, arranged.Subject.SettlePendingCommandWrite(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Null(arranged.Standing.ReadPendingCommit());
                Assert.Equal(1, arranged.Standing.ReadCommandSummary().SoftFailureCount);
                Assert.Equal(OwedLineFacts.None, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Single(arranged.Record.Lifecycles);
            }
        }

        //◆ A boundary write retained after an unknown reply advances its own loss cursor when it is finally
        //◆ acknowledged, so the next drain neither re-reads that loss nor proposes a second decision for it.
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

                //◆ The first append is unknown, so the drain stops there: the second loss is never proposed over
                //◆ the first retained boundary write.
                Assert.Equal(OwedLineFacts.Owed, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                PendingCommandCommit retained = arranged.Standing.ReadPendingCommit();
                Assert.NotNull(retained);
                Assert.Equal(1L, retained.BoundarySequence);
                Assert.Equal(0L, arranged.Standing.ReadBoundaryCursor());
                Assert.Equal(1, arranged.Outcomes.Proposals.Count);
                Assert.Single(arranged.Record.Lifecycles);

                //◆ That loss's window was asked for before its own command-log append, which answered unknown,
                //◆ and it names the exact original fact the retained write still carries.
                LifecycleFact askedForLoss = Assert.Single(arranged.Cleanup.BoundaryCauses);
                Assert.Same(retained.Lifecycle, askedForLoss);
                Assert.Null(askedForLoss.Command);
                Assert.Equal(1, CountJournal(arranged, "boundary"));

                //◆ A further drain attempt while it is retained proposes nothing at all, and asks for no second
                //◆ window for a loss whose own window was already requested.
                Assert.Equal(OwedLineFacts.Owed, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Equal(1, arranged.Outcomes.Proposals.Count);
                Assert.Same(retained, arranged.Standing.ReadPendingCommit());
                Assert.Single(arranged.Cleanup.BoundaryCauses);

                //◆ Acknowledging that exact retained write advances THAT loss's cursor as part of the
                //◆ acknowledgement, so it is not manufactured into a second proposal.
                Assert.Equal(FactWriteStatus.Committed, arranged.Subject.SettlePendingCommandWrite(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Equal(1L, arranged.Standing.ReadBoundaryCursor());
                Assert.Null(arranged.Standing.ReadPendingCommit());
                //◆ The acknowledgement settled that same original fact, and asked for no further window: the
                //◆ one already recorded keeps its own original membership.
                Assert.Same(askedForLoss, arranged.Record.Lifecycles[arranged.Record.Lifecycles.Count - 1].Fact);
                Assert.Single(arranged.Cleanup.BoundaryCauses);

                //◆ Healthy progress: the next drain reads only after that cursor and accounts for loss 2 alone.
                Assert.Equal(OwedLineFacts.None, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
                Assert.Equal(1L, arranged.Cleanup.BoundaryReads[arranged.Cleanup.BoundaryReads.Count - 1]);
                Assert.Equal(2L, arranged.Standing.ReadBoundaryCursor());
                //◆ Both distinct observations exist as their own facts; loss 1 was resubmitted, not re-decided.
                Assert.NotNull(FindBoundary(arranged, 5101));
                Assert.NotNull(FindBoundary(arranged, 5102));
                //◆ Exactly one proposal per distinct boundary observation, never a second for loss 1.
                Assert.Equal(2, arranged.Outcomes.Proposals.Count);
                //◆ Root's exact mapping: a member exit is an observed process exit, a control loss a
                //◆ disconnection, and a page closure an observed stop of its own page boundary.
                Assert.Equal(BoundaryObservationKind.ProcessExitObserved, FindBoundary(arranged, 5102)
                    .Fact.Observation);
                Assert.Equal(BoundaryKind.Chrome, FindBoundary(arranged, 5102).Fact.Boundary);
                Assert.Equal(BoundaryObservationKind.Disconnected, FindBoundary(arranged, 5101).Fact.Observation);
            }
        }

        //◆ Custody follows the returned reader, not the status. A Read that hands back nothing established
        //◆ nothing, and a non-Read that hands back a reader still leaves this owner holding it.
        [Fact]
        public void Reader_TreatsReadWithoutReaderAsUnavailableAndRetainsANonReadReader()
        {
            using (LifecycleUnderTest readWithoutReader = new LifecycleUnderTest())
            {
                readWithoutReader.SeedActivation(ExecutionDuration, 4);
                CommandAdmission admission = LifecycleValues.Admission("line-1", 1, 100,
                    EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText);
                AcceptAdmission(readWithoutReader, admission);
                //◆ Forget the local accepted state so the result must reach the durable probe.
                readWithoutReader.Record.OpenCommandsWithoutReader = true;
                CommandReference other = LifecycleValues.Command("line-other", 7);

                int proposals = readWithoutReader.Outcomes.Proposals.Count;
                CommandWriteAnswer owed = readWithoutReader.Subject.RecordResult(other, null,
                    LifecycleValues.Result(ObjectiveResultKind.Succeeded, LifecycleValues.Observations(
                        "provider-1", 200, LifecycleValues.Session("session-1", 1), true)),
                    readWithoutReader.CallerCut(CallerBound), CancellationToken.None);

                //◆ Unavailable, never absent: the result is owed for retry rather than refused as if the
                //◆ command did not exist, and no decision was proposed from an unestablished read.
                Assert.Equal(FactWriteStatus.Uncertain, owed.Write.Status);
                Assert.NotEqual(RecordFault.PrerequisiteMissing, owed.Write.Fault);
                Assert.Equal(proposals, readWithoutReader.Outcomes.Proposals.Count);
                //◆ Nothing was handed back, so no custody is held and the next read can still proceed.
                Assert.Null(readWithoutReader.Standing.ReadOutstandingReader());
                Assert.True(readWithoutReader.Standing.TryClaimReader());
                readWithoutReader.Standing.ReleaseUnusedReaderClaim();

                //◆ The same probe answers Absent only when the prefix was actually read whole.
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
                nonReadWithReader.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Succeeded, 0, 800, BasisKind.Lifecycle, "end"));
                //◆ A port that answers Incomplete but still hands back custody; its close is owed once.
                nonReadWithReader.Record.OpenCommandsStatus = RecordReadStatus.Incomplete;
                nonReadWithReader.Record.ReaderCloses.Enqueue(ReaderCloseStatus.Owed);

                EndAnswer ended = nonReadWithReader.Subject.End(new EndRequest(
                    nonReadWithReader.Activation.Binding, "end-1", nonReadWithReader.CallerCut(CallerBound), false),
                    CancellationToken.None);

                //◆ The reader was retained and its close driven even though the acquisition did not answer Read,
                //◆ so the failed acquisition never freed the slot with custody still held.
                Assert.Single(nonReadWithReader.Record.ReadersIssued);
                Assert.Equal(1, nonReadWithReader.Record.ReaderCloseCalls);
                Assert.Same(nonReadWithReader.Record.ReadersIssued[0],
                    nonReadWithReader.Standing.ReadOutstandingReader());
                Assert.False(nonReadWithReader.Standing.TryClaimReader());
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, ended.Blockers);
                Assert.Equal(0, nonReadWithReader.Record.CloseCalls);

                //◆ Healthy retirement: the next pass re-drives that same close, which now establishes Retired,
                //◆ and the owner releases.
                nonReadWithReader.Record.OpenCommandsStatus = RecordReadStatus.Read;
                ReleaseAnswer released = nonReadWithReader.Subject.AwaitRelease(new AwaitReleaseRequest(
                    nonReadWithReader.Activation.Binding, null, nonReadWithReader.CallerCut(CallerBound)),
                    CancellationToken.None);
                //◆ The second reader was opened only after the first was actually retired, never over it.
                Assert.Equal(2, nonReadWithReader.Record.ReadersIssued.Count);
                Assert.Null(nonReadWithReader.Standing.ReadOutstandingReader());
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Equal(1, nonReadWithReader.Record.CloseCalls);
            }
        }

        //◆ Unknown attribution is not absence. An unavailable lookup keeps the loss owed with nothing appended;
        //◆ a normal null records the observation with Command null as explicitly unknown association; a real
        //◆ command is positive attribution. The observation's own facts are valid in every case.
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

                //◆ The throw was actually reached, counted as a fault, and nothing was fabricated or advanced.
                Assert.Contains(1L, arranged.Lines.AttributionAsks);
                Assert.True(arranged.Standing.ReadFaultGeneration() > faultsBefore);
                Assert.Empty(arranged.Record.Lifecycles);
                Assert.Empty(arranged.Outcomes.Proposals);
                Assert.Equal(0L, arranged.Standing.ReadBoundaryCursor());
                Assert.Null(arranged.Standing.ReadPendingCommit());

                //◆ The same loss, now with the lookup available and answering a normal null, is recorded as
                //◆ explicitly unknown attribution while keeping every observed fact of its own.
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

                //◆ A later independently established command cause is its own fact and never retrofits that
                //◆ immutable observation.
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

        //◆ Reader-only debt from the line owner is its own record-reader cleanup: it is reported as the record
        //◆ close this owner may not claim, never as unsettled line facts, it does not hold back an otherwise
        //◆ admissible authored line, and release still waits for that actual cleanup.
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

                //◆ Ordinary healthy admission proceeds: reader cleanup is not an unsettled fact.
                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null));
                CommandWriteAnswer admitted = arranged.Subject.Admit(LifecycleValues.Admission("line-1", 1, 100,
                    EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText),
                    arranged.CallerCut(CallerBound), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, admitted.Write.Status);

                //◆ At the ending it is the record close that is owed, and it is not dressed up as a line fact.
                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "end-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, ended.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.LineFactsOwed, ended.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.LineFactRefused, ended.Blockers);
                Assert.True(ended.ReleaseOwed);
                Assert.Equal(0, arranged.Record.CloseCalls);
                Assert.Empty(arranged.Record.Handoffs);

                //◆ Release waits for that actual cleanup, then follows once the line owes nothing.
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

                //◆ Real fact debt still gates admission, so the mapping did not weaken that gate.
                Assert.Equal(OwedLineFacts.None, arranged.Lines.StandingOwed);
                arranged.Lines.StandingOwed = OwedLineFacts.Owed;
                Assert.NotEqual(OwedLineFacts.None, arranged.Subject.SettleKnownLossesBeforeAdmit(
                    arranged.CallerCut(CallerBound), CancellationToken.None));
            }
        }

        //◆ A lapsed 20-minute deadline is footage this execution owns. Its wake does no fallible work: it only
        //◆ requests the nonblocking source stop and retains the original cause. The ending pass then asks the
        //◆ capture owner for that cause's own window, before retiring capture; here the first ask is accepted
        //◆ and the terminal elects on that same pass, so no later pass asks again for this execution's own
        //◆ reason: the terminal is already accepted, not because a retired capture refuses a repeat ask.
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
                //◆ One more ending pass is needed after capture retires, so the no-reopen law is reached.
                arranged.Record.CommandsClosed = false;

                arranged.Time.Advance(TimeSpan.FromMinutes(20));
                //◆ Exactly the deadline's own wake is delivered here, and deliberately not every enabled timer:
                //◆ the progress pace has been running since activation, so a blanket sweep would deliver the
                //◆ ending pass this callback requests inside the same call and the callback's own work could no
                //◆ longer be observed in isolation. Timer 0 is the deadline, armed before the pace.
                Assert.True(arranged.Time.TimerAt(0).Fire());

                //◆ The wake requested the stop and retained the cause and did nothing fallible: no window was
                //◆ asked for and capture was not retired from inside the callback.
                Assert.Equal(new[] { "start", "stop" }, arranged.Cleanup.CaptureJournal.ToArray());
                Assert.Empty(arranged.Cleanup.BoundaryCauses);
                Assert.Equal(0, arranged.Cleanup.CaptureRetireCalls);
                LifecycleFact cause = arranged.Standing.ReadEndingCause();
                Assert.NotNull(cause);
                Assert.Equal(LifecycleFactKind.Deadline, cause.Kind);

                //◆ The owned ending activity then drives the persisted work.
                Assert.True(arranged.Time.FireEnabledTimers() > 0);

                //◆ Required order within that pass: the stop already requested, then this window, then retirement.
                Assert.Equal(new[] { "start", "stop", "boundary", "retire" },
                    arranged.Cleanup.CaptureJournal.GetRange(0, 4).ToArray());
                //◆ The window names this owner's own original cause, with that cause's own observed time. No
                //◆ command is fabricated, so the command-boundary route is never used for it.
                LifecycleFact asked = Assert.Single(arranged.Cleanup.BoundaryCauses);
                Assert.Same(cause, asked);
                Assert.Same(arranged.Standing.ReadAdmissionClosure(), asked.Observed);
                Assert.Null(asked.Command);
                //◆ The extent is the capture owner's to decide: this producer passes the cause and its own cut
                //◆ and supplies no lead-in, window identity or extent of its own.
                Assert.Equal(1, arranged.Cleanup.BoundaryCuts.Count);
                //◆ The received cut is a genuinely fresh cleanup budget, not a restamped remainder of the
                //◆ already-lapsed 20-minute execution cut: a nonzero timestamp alone would also pass for a cut
                //◆ that quietly carried the expired execution budget through, so the actual elapsed-time
                //◆ relationship against this arranged clock is checked on both, through the same public
                //◆ MonotonicCut.Lapsed/TimeProvider.GetElapsedTime every caller uses.
                MonotonicCut executionCut = arranged.ExecutionCut();
                Assert.True(executionCut.Lapsed(arranged.Time.GetElapsedTime(executionCut.EntryTimestamp)));
                MonotonicCut receivedCut = arranged.Cleanup.BoundaryCuts[0];
                Assert.False(receivedCut.Lapsed(arranged.Time.GetElapsedTime(receivedCut.EntryTimestamp)));

                //◆ Capture is retired and the record close is still owed, so another pass runs.
                Assert.Equal(1, arranged.Cleanup.CaptureRetireCalls);
                ReleaseAnswer owed = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Owed, owed.Status);
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, owed.Blockers);
                //◆ That later pass invented no second cause, and asked for no second window because the
                //◆ terminal this pass elected is already accepted: the whole election block is skipped.
                Assert.Same(cause, arranged.Standing.ReadEndingCause());
                Assert.Single(arranged.Cleanup.BoundaryCauses);
                Assert.Equal(1, CountJournal(arranged, "boundary"));

                //◆ Bounded healthy release, with still no replayed window.
                arranged.Record.CommandsClosed = true;
                ReleaseAnswer released = arranged.Subject.AwaitRelease(new AwaitReleaseRequest(
                    arranged.Activation.Binding, null, arranged.CallerCut(CallerBound)), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
                Assert.Single(arranged.Cleanup.BoundaryCauses);
                Assert.Equal(1, CountJournal(arranged, "boundary"));
            }
        }

        //◆ A healthy normal end is no trigger: this owner asks for no execution-boundary footage for it and
        //◆ invents none, and that absence never blocks the ending or the release.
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
                //◆ The missing window is honest, not a blocker: release still follows.
                Assert.Empty(ended.Blockers);
                Assert.Equal(LifecyclePhase.Released, arranged.Standing.ReadPhase());
            }
        }

        //◆ An execution whose console speaks while no command acts carries those observations into their own
        //◆ Evidence slot during the run, acknowledges them only once durable, and never claims a command owns
        //◆ them. The pace that does it is this owner's one activity, started at activation.
        [Fact]
        public void SessionDiagnostics_DrainIdleConsoleDuringTheRunAndAcknowledgeOnlyWhatIsDurable()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                //◆ Still live and no command has ever run: these callbacks belong to the session's own time.
                Assert.Equal(LifecyclePhase.Admitting, arranged.Standing.ReadPhase());
                Assert.Empty(arranged.Lines.Runs);

                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(1, "session-1", 1,
                    "console.error", "idle boom", 400));
                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(2, "session-1", 1,
                    "pageerror", "late throw", 450));

                //◆ The owned pace, not a caller, performs the pull.
                Assert.True(arranged.Time.TimerAt(1).Fire());

                UnassignedDiagnostics batch = Assert.Single(arranged.Evidence.Accepted);
                //◆ The producer's own kind, text and receipt reading, unchanged, and in its observed order.
                Assert.Equal(2, batch.Diagnostics.Length);
                Assert.Equal("console.error", batch.Diagnostics[0].Kind);
                Assert.Equal("idle boom", batch.Diagnostics[0].Message);
                Assert.Equal(LifecycleValues.At(400).ReceiptTick, batch.Diagnostics[0].Observed.ReceiptTick);
                Assert.Equal("pageerror", batch.Diagnostics[1].Kind);
                Assert.Equal(LifecycleValues.At(450).ReceiptTick, batch.Diagnostics[1].Observed.ReceiptTick);
                //◆ The exact session, and the producer's collection standing, carried as its own fact.
                Assert.Equal("session-1", batch.Session.SessionId);
                Assert.Equal(1, batch.Session.Occurrence);
                Assert.Equal(DiagnosticsCollection.Observed, batch.Collection);
                //◆ The observer's own coverage travels with the events it observed: nothing dropped, totals
                //◆ exact, no callback still acting. These are the observer's execution-wide figures recorded
                //◆ beside this session's events, never counts owned by this session.
                Assert.Equal(2L, batch.Received);
                Assert.Equal(0L, batch.Dropped);
                Assert.Equal(0L, batch.DroppedBytes);
                Assert.True(batch.CountsExact);
                Assert.Equal(0, batch.CallbacksActing);
                //◆ The batch's time is the first carried event's own receipt reading, not a fresh clock read.
                Assert.Equal(LifecycleValues.At(400).ReceiptTick, batch.Observed.ReceiptTick);

                //◆ Only now, and only because the append was durable, is the producer's retention released.
                Assert.Equal(2L, arranged.Standing.ReadDiagnosticsCursor());
                Assert.Null(arranged.Standing.ReadPendingDiagnostics());
                //◆ The pass asked from zero, then from its own acknowledged cursor to confirm the producer was
                //◆ actually drained before reporting so: it never claims a complete drain from one prefix.
                Assert.Equal(new long[] { 0L, 2L }, arranged.Cleanup.DiagnosticReads.ToArray());

                //◆ None of this touched the mandatory Commands course or its one commit slot.
                Assert.Null(arranged.Standing.ReadPendingCommit());
                Assert.Empty(arranged.Record.Lifecycles);
                Assert.Equal(0, arranged.Record.CloseCalls);

                //◆ A later pass reads from the acknowledged cursor and appends nothing again, because both the
                //◆ events and the coverage that reading reports are already durable.
                Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(new long[] { 0L, 2L, 2L }, arranged.Cleanup.DiagnosticReads.ToArray());
            }
        }

        //◆ One batch is one contiguous same-session prefix of the producer's own order. Acknowledging A1 and A3
        //◆ together would release B2 from a retention that never persisted it, so the prefix stops at B2.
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

                //◆ One pass carries all three, in the producer's own order, each as its own row: the pass that
                //◆ must seal cannot be left with B2 and A3 still inside the producer.
                Assert.True(arranged.Time.TimerAt(1).Fire());

                Assert.Equal(3, arranged.Evidence.Accepted.Count);
                //◆ First row: A1 alone. Not A1+A3 with B2 skipped, which would have acknowledged A3 and
                //◆ released B2 from a retention that never persisted it.
                Assert.Equal("session-A", arranged.Evidence.Accepted[0].Session.SessionId);
                Assert.Equal("a-one", Assert.Single(arranged.Evidence.Accepted[0].Diagnostics).Message);
                //◆ Then B2 alone, then A3 on its own: the interleaved session is never stepped over.
                Assert.Equal("session-B", arranged.Evidence.Accepted[1].Session.SessionId);
                Assert.Equal("b-two", Assert.Single(arranged.Evidence.Accepted[1].Diagnostics).Message);
                Assert.Equal("session-A", arranged.Evidence.Accepted[2].Session.SessionId);
                Assert.Equal("a-three", Assert.Single(arranged.Evidence.Accepted[2].Diagnostics).Message);
                Assert.Equal(3L, arranged.Standing.ReadDiagnosticsCursor());
                //◆ Three distinct durable identities, so no event was recorded twice under one of them.
                Assert.Equal(3, arranged.Evidence.Stored.Count);
                Assert.Equal(3, new System.Collections.Generic.HashSet<string>(
                    arranged.Evidence.Stored).Count);

                //◆ The whole producer prefix is durable BEFORE anything is sealed, and the ending agrees: with
                //◆ the ledger drained the record close is no longer owed for diagnostics.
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

        //◆ An unknown or failed append keeps the exact batch retained, moves no cursor, and is retried with the
        //◆ identical identity and payload, which an idempotent record answers Existing. Contiguity survives it.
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

                //◆ Nothing durable, nothing acknowledged, and the exact batch is still held here.
                Assert.Empty(arranged.Evidence.Accepted);
                Assert.Equal(0L, arranged.Standing.ReadDiagnosticsCursor());
                PendingSessionDiagnostics retained = arranged.Standing.ReadPendingDiagnostics();
                Assert.NotNull(retained);
                Assert.Equal(7L, retained.LastSequence);
                UnassignedDiagnostics original = Assert.Single(arranged.Evidence.Submissions);

                //◆ A second unknown reply does not propose anything new: the same reference is resubmitted, so
                //◆ the identity, the carried events and their times are necessarily unchanged.
                Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Equal(2, arranged.Evidence.Submissions.Count);
                Assert.Same(original, arranged.Evidence.Submissions[1]);
                Assert.Same(retained, arranged.Standing.ReadPendingDiagnostics());
                //◆ No fresh read happened while a write was owed, so the producer was never asked to advance.
                Assert.Equal(new long[] { 0L }, arranged.Cleanup.DiagnosticReads.ToArray());

                //◆ The pass that finally lands it acknowledges that exact sequence and nothing beyond it.
                Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Same(original, arranged.Evidence.Submissions[2]);
                Assert.Equal(7L, arranged.Standing.ReadDiagnosticsCursor());
                Assert.Null(arranged.Standing.ReadPendingDiagnostics());
                Assert.Same(original, Assert.Single(arranged.Evidence.Accepted));
            }
        }

        //◆ A held Evidence append is optional work: an authored command admitted while it is in flight still
        //◆ progresses and still commits, because the drain holds no slot that a caller operation needs.
        [Fact]
        public void SessionDiagnostics_HeldAppendNeverBlocksAnAuthoredCommandOrTheTerminalElection()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(1, "session-1", 1,
                    "console.error", "while a command runs", 700));

                //◆ Hold the optional append inside the record, then let the owned pace enter it on its own
                //◆ thread. A real native write that never returns looks exactly like this to this owner.
                arranged.Evidence.Held.Reset();
                System.Threading.Tasks.Task pass = System.Threading.Tasks.Task.Run(
                    () => arranged.Time.TimerAt(1).Fire());
                Assert.True(arranged.Evidence.Entered.Wait(TimeSpan.FromSeconds(5)));

                //◆ With that write still in flight, an authored command is admitted and committed normally.
                CommandAdmission admission = LifecycleValues.Admission("line-1", 1, 800,
                    EffectiveClassification.ContinuationPermitted, CommandIntent.EnterText);
                arranged.Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                    LifecycleValues.Summary(0, false, 0), null));
                CommandWriteAnswer admitted = arranged.Subject.Admit(admission,
                    arranged.CallerCut(CallerBound), CancellationToken.None);

                Assert.Equal(FactWriteStatus.Committed, admitted.Write.Status);
                Assert.Single(arranged.Record.Admitted);
                //◆ Not refused for a conflicting slot, and not left owed by the optional write.
                Assert.NotEqual(RecordFault.Busy, admitted.Write.Fault);
                Assert.Null(arranged.Standing.ReadPendingCommit());

                arranged.Evidence.Held.Set();
                Assert.True(pass.Wait(TimeSpan.FromSeconds(5)));
                Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(1L, arranged.Standing.ReadDiagnosticsCursor());
            }
        }

        //◆ Retirement clears the producer's retention of nothing, so the callbacks received during cleanup are
        //◆ still drained before the recording closure. A retained optional write holds that close, and only the
        //◆ close: it never becomes WritersOwed and never withholds the terminal.
        [Fact]
        public void SessionDiagnostics_DrainAfterObservedRetirementAndHoldOnlyTheRecordClose()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                arranged.SeedActivation(ExecutionDuration, 4);
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 900, BasisKind.Lifecycle, "end"));
                //◆ The callback arrived while cleanup was running, and the producer reports it as retired with
                //◆ a callback still acting: an explicitly unknown tail, which must not become a complete one.
                arranged.Cleanup.Retired = true;
                arranged.Cleanup.CallbacksActing = 1;
                arranged.Cleanup.Collection = DiagnosticsCollection.Interrupted;
                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(4, "session-1", 1,
                    "console.error", "during cleanup", 950));
                arranged.Evidence.Script(FactWriteStatus.Uncertain);

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "request-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                //◆ The pass did drain after retirement was observed, and the unknown reply retained the batch.
                Assert.NotEmpty(arranged.Evidence.Submissions);
                Assert.NotNull(arranged.Standing.ReadPendingDiagnostics());
                //◆ The record close is owed and says so; the optional write is not dressed as a command write.
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, ended.Blockers);
                Assert.DoesNotContain(ReleaseBlocker.WritersOwed, ended.Blockers);
                //◆ The mandatory terminal was still elected: optional evidence gates neither it nor the course.
                Assert.NotNull(arranged.Standing.ReadAcceptedTerminal());
                Assert.DoesNotContain(ReleaseBlocker.TerminalOwed, ended.Blockers);
                //◆ Nothing was sealed or closed over an unacknowledged evidence append.
                Assert.Empty(arranged.Record.Closures);
                Assert.Empty(arranged.Record.Handoffs);
                Assert.Equal(0, arranged.Record.CloseCalls);

                //◆ Once it actually lands, every disclosure the producer gave is what was recorded: the
                //◆ interrupted span, and the callback still acting, so the tail is durably explicit rather
                //◆ than flattened into a clean complete one.
                arranged.Time.FireEnabledTimers();
                UnassignedDiagnostics carried = Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(DiagnosticsCollection.Interrupted, carried.Collection);
                Assert.Equal(1, carried.CallbacksActing);
                Assert.Equal(4L, arranged.Standing.ReadDiagnosticsCursor());
            }
        }

        //◆ An observer that refused console entries has omitted known evidence, and that omission is durable
        //◆ even when it retained no event at all to carry it. The counters are the observer's own, so the row
        //◆ names no session and invents no observation time for an observation it does not report.
        [Fact]
        public void SessionDiagnostics_RecordTheKnownOmissionWithNoEventsAndNoSessionOrInventedTime()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                //◆ Nothing retained, but the observer took 9 callbacks, refused 4 of them worth 2048 bytes,
                //◆ can no longer vouch for its totals, and still has 2 callbacks inside it.
                arranged.Cleanup.Received = 9;
                arranged.Cleanup.Dropped = 4;
                arranged.Cleanup.DroppedBytes = 2048;
                arranged.Cleanup.CountsExact = false;
                arranged.Cleanup.CallbacksActing = 2;

                Assert.True(arranged.Time.TimerAt(1).Fire());

                UnassignedDiagnostics row = Assert.Single(arranged.Evidence.Accepted);
                Assert.Empty(row.Diagnostics);
                //◆ The totals are observer-wide, so attributing them to a session would be a false claim, and
                //◆ no clock was read on behalf of a row that reports no observation of its own.
                Assert.Null(row.Session);
                Assert.Null(row.Observed);
                Assert.Equal(9L, row.Received);
                Assert.Equal(4L, row.Dropped);
                Assert.Equal(2048L, row.DroppedBytes);
                Assert.False(row.CountsExact);
                Assert.Equal(2, row.CallbacksActing);

                //◆ It acknowledged no span, so the producer's retention is not released by it.
                Assert.Equal(0L, arranged.Standing.ReadDiagnosticsCursor());
                Assert.Null(arranged.Standing.ReadPendingDiagnostics());
                //◆ And it is its own identity domain, so it can never collide with an event range row.
                Assert.Contains("session-diagnostics-coverage", Assert.Single(arranged.Evidence.Stored));
            }
        }

        //◆ The owned pace wakes four times a second for a whole execution. An unchanged coverage must therefore
        //◆ write exactly once, not once per wake, and the memo that makes that true holds only the six values.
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

                //◆ Many further wakes with the same unchanged coverage: the producer is read each time, which
                //◆ is how this owner learns nothing changed, and nothing further is ever appended.
                for (int wake = 0; wake < 5; wake++) Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(submissionsAfterFirst, arranged.Evidence.Submissions.Count);

                //◆ A changed count is a new omission and is recorded, under its own distinct identity.
                arranged.Cleanup.Dropped = 3;
                Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Equal(2, arranged.Evidence.Accepted.Count);
                Assert.Equal(3L, arranged.Evidence.Accepted[1].Dropped);
                Assert.NotEqual(arranged.Evidence.Stored[0], arranged.Evidence.Stored[1]);

                //◆ Still no event was ever retained, so no cursor moved for any of it.
                Assert.Equal(0L, arranged.Standing.ReadDiagnosticsCursor());

                //◆ A real new row IS progress, so the distinction is between what was made durable and what
                //◆ merely completed, not between busy and idle passes.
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

        //◆ An execution that collected successfully and saw nothing still has a coverage fact to state. Without
        //◆ the first row a reader cannot tell a positively collected zero from a span never read, so the first
        //◆ coverage is recorded whatever it says, and only unchanged repeats are then suppressed.
        [Fact]
        public void SessionDiagnostics_RecordTheFirstExactZeroCoverageThenSuppressOnlyUnchangedRepeats()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                //◆ Attached, collecting, nothing received, nothing dropped, nothing acting, totals exact: the
                //◆ reading that the old gate suppressed entirely.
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
                //◆ It acknowledged no span, so the producer's retention is untouched by it.
                Assert.Equal(0L, arranged.Standing.ReadDiagnosticsCursor());

                //◆ Repeat unchanged: none. Many further wakes read the producer and append nothing.
                int afterFirst = arranged.Evidence.Submissions.Count;
                for (int wake = 0; wake < 4; wake++) Assert.True(arranged.Time.TimerAt(1).Fire());
                Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(afterFirst, arranged.Evidence.Submissions.Count);
                //◆ Those healthy unchanged polls complete, and completing is not progress: a pass reports
                //◆ advancement only for something it actually made durable, never for a successful no-op.
                LifecycleAdvanceAnswer quiet = arranged.Subject.AdvanceLifecycle();
                Assert.False(quiet.Progressed);
                Assert.False(quiet.Released);

                //◆ Changed counters: written, and the earlier exact row is left exactly as it was rather than
                //◆ being mutated into the later figures.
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

        //◆ A diagnostics observer this owner could not read at the end is its own first-hand observation that
        //◆ the collection is unknown. It is disclosed as one gap, so the record distinguishes it from a coverage
        //◆ that was still current at seal, and nothing is inferred about what was lost.
        [Fact]
        public void SessionDiagnostics_DiscloseAFinalUnestablishedObserverReadAsOneUnknownGap()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                //◆ This activation's own frozen policy declares the per-run diagnostics obligation, which is
                //◆ the only place the gap's requirement may come from.
                arranged.Host.Policy = LifecycleValues.DiagnosticsPolicy(EvidenceRequirement.Optional);
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);

                //◆ A real coverage was already recorded while the observer still answered.
                arranged.Cleanup.Dropped = 1;
                Assert.True(arranged.Time.TimerAt(1).Fire());
                UnassignedDiagnostics recorded = Assert.Single(arranged.Evidence.Accepted);
                Assert.Equal(1L, recorded.Dropped);

                //◆ Then the observer stops answering and the execution ends.
                arranged.Cleanup.DiagnosticsReading = SessionDiagnosticsReadingStatus.Unavailable;
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 1300, BasisKind.Lifecycle, "end"));
                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "request-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                GapFact gap = Assert.Single(arranged.Evidence.AcceptedGaps);
                Assert.Equal(GapKind.Unknown, gap.Kind);
                Assert.Equal("browser-diagnostics-observer", gap.Source);
                //◆ No command and no window, because neither was observed, and no lost-event count is invented.
                Assert.Null(gap.Command);
                Assert.Null(gap.WindowId);
                //◆ The extent is explicitly unknown rather than guessed at.
                Assert.NotNull(gap.Extent);
                Assert.Null(gap.Extent.From);
                Assert.Null(gap.Extent.To);
                //◆ The requirement is the frozen policy's own per-run diagnostics obligation, not one minted
                //◆ here, and it is non-null so the readiness fold can actually raise the standing from it.
                Assert.NotNull(gap.Obligation);
                Assert.Equal(EvidenceSourceKind.BrowserDiagnostics, gap.Obligation.Source);
                Assert.Equal(EvidenceRequirement.Optional, gap.Obligation.Requirement);
                Assert.False(gap.Obligation.TriggerClass.HasValue);
                //◆ The earlier exact coverage row is untouched: the unknown is a new fact beside it.
                Assert.Equal(1L, Assert.Single(arranged.Evidence.Accepted).Dropped);
                //◆ An accepted unknown stops blocking: the recording was sealed and closed.
                Assert.DoesNotContain(ReleaseBlocker.RecordCloseOwed, ended.Blockers);
                Assert.Single(arranged.Record.Closures);
                //◆ It elected nothing: the terminal is the one the rule proposed, and this disclosure went to
                //◆ the Evidence stream without adding any lifecycle fact or asking for a second decision.
                Assert.NotNull(arranged.Standing.ReadAcceptedTerminal());
                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.Single(arranged.Record.Lifecycles);

                //◆ And it is disclosed exactly once, however many further passes meet the same failed read.
                arranged.Time.FireEnabledTimers();
                Assert.Single(arranged.Evidence.AcceptedGaps);
            }
        }

        //◆ The unknown gap shares the one owned pending slot and its acknowledgement rule: a lost reply and a
        //◆ refused append keep the exact gap retained, nothing is sealed over it, and the retry converges on
        //◆ that one row rather than disclosing the same unknown twice.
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
                //◆ The reply is lost, then the append is refused, then lost again, before it finally lands.
                arranged.Evidence.Script(FactWriteStatus.Uncertain, FactWriteStatus.Refused,
                    FactWriteStatus.Uncertain);

                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "request-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);

                //◆ Owed, and the close says so; nothing was sealed over an unacknowledged unknown.
                Assert.Empty(arranged.Evidence.AcceptedGaps);
                Assert.NotNull(arranged.Standing.ReadPendingDiagnostics());
                Assert.Contains(ReleaseBlocker.RecordCloseOwed, ended.Blockers);
                Assert.Empty(arranged.Record.Closures);
                Assert.Equal(0, arranged.Record.CloseCalls);
                GapFact first = Assert.Single(arranged.Evidence.Gaps);

                //◆ The lost and refused replies keep that same exact gap: every later proposal is the same
                //◆ reference, so the identity and every byte are necessarily unchanged, and none was accepted.
                arranged.Time.FireEnabledTimers();
                Assert.True(arranged.Evidence.Gaps.Count > 1);
                Assert.All(arranged.Evidence.Gaps, proposed => Assert.Same(first, proposed));
                Assert.Empty(arranged.Evidence.AcceptedGaps);
                Assert.NotNull(arranged.Standing.ReadPendingDiagnostics());
                Assert.Empty(arranged.Record.Closures);

                //◆ The pass that lands it clears the slot and records exactly one disclosure, not one per try.
                arranged.Time.FireEnabledTimers();
                Assert.Same(first, Assert.Single(arranged.Evidence.AcceptedGaps));
                Assert.Null(arranged.Standing.ReadPendingDiagnostics());
                //◆ A policy declaring no diagnostics obligation leaves the raw unknown durable with none
                //◆ attached: the producer never mints a requirement to make the fold raise a standing.
                Assert.Null(first.Obligation);
            }
        }

        //◆ A live pass that found no console activity is not a release: latching one would stop the owned pace
        //◆ for good and abandon the later idle console, the ending cause and every final join.
        [Fact]
        public void SessionDiagnostics_EmptyLivePassNeverLatchesReleaseOrStopsThePace()
        {
            using (LifecycleUnderTest arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);

                //◆ Many empty live passes: nothing to drain, and nothing is claimed released. The first pass
                //◆ does record the coverage it could establish; the rest add nothing.
                for (int pass = 0; pass < 3; pass++)
                {
                    LifecycleAdvanceAnswer live = arranged.Subject.AdvanceLifecycle();
                    Assert.False(live.Released);
                }
                Assert.Equal(LifecyclePhase.Admitting, arranged.Standing.ReadPhase());
                Assert.Single(arranged.Evidence.Accepted);

                //◆ An unavailable reading is also never a release, and never an absence of events either: it
                //◆ leaves the cursor where it was rather than acknowledging a span it could not read. A live
                //◆ pass emits no gap for it, because the next pass may well read successfully.
                arranged.Cleanup.DiagnosticsReading = SessionDiagnosticsReadingStatus.Unavailable;
                Assert.False(arranged.Subject.AdvanceLifecycle().Released);
                Assert.False(arranged.Subject.AdvanceLifecycle().Released);
                Assert.Equal(0L, arranged.Standing.ReadDiagnosticsCursor());
                Assert.Empty(arranged.Evidence.Gaps);
                arranged.Cleanup.DiagnosticsReading = SessionDiagnosticsReadingStatus.Read;

                //◆ The pace is still this owner's, so a console event arriving long after those empty passes is
                //◆ still carried, and the ending still reaches release by itself.
                arranged.Cleanup.SessionDiagnostics.Add(LifecycleValues.Diagnostic(9, "session-1", 1,
                    "console.error", "spoke up late", 1100));
                arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
                    LifecycleValues.Summary(0, false, 0),
                    LifecycleValues.Proposal(TerminalOutcome.Failed, 0, 1150, BasisKind.Lifecycle, "end"));
                EndAnswer ended = arranged.Subject.End(new EndRequest(arranged.Activation.Binding, "request-1",
                    arranged.CallerCut(CallerBound), false), CancellationToken.None);
                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.Equal(9L, arranged.Standing.ReadDiagnosticsCursor());

                //◆ TWO distinct durable rows, not one. The earlier assertion here expected a single row, which
                //◆ was the pre-correction behaviour where the first exact-zero coverage was suppressed; that
                //◆ premise is stale, not a defect to undo. The first row stays exactly the zero it was, and the
                //◆ late event is its own row, so a reader can tell a collected-zero span from the later speech.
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

        //◇ The capture journal is an ordered list, so a case counts one kind of call without depending on the
        //◇ order of the others.
        private static int CountJournal(LifecycleUnderTest arranged, string entry)
        {
            int found = 0;
            for (int index = 0; index < arranged.Cleanup.CaptureJournal.Count; index++)
                if (string.Equals(arranged.Cleanup.CaptureJournal[index], entry)) found++;
            return found;
        }

        //◇ Boundary facts are selected by the exact participant this owner recorded, so a case never depends on
        //◇ the order in which two observations were drained.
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

        //◇ The retry claim is exactly that the observed payload and frozen decision did not change, so every
        //◇ semantic field the record receives is compared, not only the status.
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
