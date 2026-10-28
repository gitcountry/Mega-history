// ◆ Unit cases for classification, soft-failure continuation and terminal election over closed values: results,
//   normal end, deadline, boundary loss, lost live authority, closure and the one-terminal rule.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    // [Constraint] Decision expectations come from the IOutcomeRules and IClassification Constraints and PRODUCT
    //   REQ-019/020/021/023/042/047; a refusal word is asserted only where those Constraints state it.
    //   AdmittedThroughSequence follows the TerminalSnapshot declaration. SourceKnown false, an empty ClockDomain and
    //   UTC Unavailable on the built recovery fact follow the OnLiveAuthorityEnded Guarantee. The terminal and fact
    //   identity forms, the proposed revisions and the zero ticks and one-tick Precision of the Unavailable time pin
    //   implemented TerminalElection behaviour that is not contractual. No store, gate, clock or ambient service.
    // [Constraint] Owed (necessary versus expected loss; PRODUCT REQ-015/019/042; the IOutcomeRules, CommandOutcome and
    //   LifecycleFact Constraints), over closed OutcomeCommandInputs values and facts carrying Session and Command. The
    //   producer records a command's own facts before any loss that names it, so each fact's Command resolves to a
    //   committed command:
    //   1. An established required-boundary loss whose Command is an Uncertain, Admitted or Issued command (any
    //      classification, a Neutral wait included, which stays unfinished with no result) or a non-Neutral Completed
    //      Unobservable one elects Interrupted with the loss as basis, for each required boundary and observation.
    //      Twins, each Appended with the fact unchanged and no election: the same loss with Command null; with a
    //      Command that resolves to no committed command; with a Command naming a Succeeded command or a Completed
    //      Neutral WaitExpired or Unobservable one; an Unknown or Ambiguous observation naming an unfinished command.
    //   2. A known failed result (also a Neutral Failed, a non-Neutral WaitExpired, a recorded Deadline) plus a loss
    //      elects Failed with the loss as basis, whatever else is unfinished or named; a terminal already elected is
    //      kept and the loss is appended after it. A fact under one Identity whose Session or Command differs
    //      (missing, other id, other occurrence, other Sequence) is Refused(Conflict); an equal one is NoChange.
    //   3. Sequential sessions: a stop whose Session is exactly the EndedSession of a Succeeded EndSession line is
    //      Appended with the fact unchanged, even when its Command names an unfinished line of another session; the
    //      other occurrence, a null Session, a RuntimeHost one and a stop of the current session elect only through a
    //      resolved Command. Closure twins: ClosureScope and ClosureTarget naming that session, and OwnClosureBegan
    //      before, after or absent, change nothing. A stop recorded while an EndSession line is unfinished elects only
    //      if it names that line as its Command.
    //   4. NormalEnd after a recorded unattributed or expected loss follows only the command rules, so it can be
    //      Succeeded; the fact is not an input.
    //   5. OnLiveAuthorityEnded elects Failed with a supported failure and otherwise Interrupted for every command
    //      view, including a clean one, a closed recording and a recorded unattributed loss; Succeeded only with a
    //      committed NormalEnd fact in the events.
    //   R1 (Root, 261): a command's own Uncertain (ProviderLost) fact prevents it at NormalEnd without any coincident
    //   earlier loss; a loss with nothing outstanding stays unattributed and elects nothing.
    public sealed class Decides_ContinuationAndExecutionOutcomeUnitTest
    {
        private readonly IClassification classification = new Classification();
        private readonly OutcomeCase outcomes = new OutcomeCase(new TerminalElection());

        // [Constraint] participant membership is complete for the exact proposed key, including its admitted null
        //   form. A mismatched probe cannot establish absence and append a duplicate under another identity.
        [Fact]
        public void ParticipantMembership_RefusesAMismatchedProbe_AndKeepsExactAndNullProbeRetriesIdempotent()
        {
            IOutcomeRules rules = new TerminalElection();
            var process = new ParticipantIdentity(7301, new DateTimeOffset(639285076800000000L, TimeSpan.Zero), "Runner");
            LifecycleFact proposed = OutcomeValues.Fact("retry-new-identity", LifecycleFactKind.Participant, participant: process);
            var commands = new CommandOutcomeView(true, null, 0, false, false, false, false, null, null);
            foreach (ParticipantIdentity probe in new[] { null, new ParticipantIdentity(process.Pid, process.StartTime.AddTicks(1), process.Role) })
            foreach (bool recorded in new[] { false, true })
            {
                var wrong = new EndingView("exec-1", 10, 4, true, null, null, false, probe, recorded, null, null);
                EndingDecision answer = rules.OnLifecycle(wrong, commands, proposed, GrantPurpose.Live);
                Assert.Equal(EndingDecisionKind.Refused, answer.Kind);
                Assert.Equal(RefusalExplanation.Invalid, answer.Refusal);
                Assert.Null(answer.Proposal);
            }
            var exact = new EndingView("exec-1", 10, 4, true, null, null, false, process, true, null, null);
            Assert.Equal(EndingDecisionKind.NoChange, rules.OnLifecycle(exact, commands, proposed, GrantPurpose.Live).Kind);
            var missing = new EndingView("exec-1", 10, 4, true, null, null, false, null, true, null, null);
            Assert.Equal(EndingDecisionKind.NoChange, rules.OnLifecycle(missing, commands,
                OutcomeValues.Fact("null-participant", LifecycleFactKind.Participant), GrantPurpose.Live).Kind);
        }

        // [Constraint] the complete latest-command fold counts prior failures excluding the proposed result's
        //   actual sequence, and keeps its scalar policy facts separate from raw stored counters/high water.
        [Fact]
        public void CompactDispositionFold_UsesActualStagesAndTheExcludedSequence_AndDoesNotEstablishItsOwnCompleteness()
        {
            IOutcomeRules rules = new TerminalElection();
            CommandOutcomeView view = new CommandOutcomeView(false, 9001, 0, false, false, false, false, null, null);
            view = rules.ObserveCommand(view, new CommandDisposition(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Failed, 777, UncertaintyKind.None));
            view = rules.ObserveCommand(view, new CommandDisposition(9001, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.WaitExpired, 888, UncertaintyKind.None));
            view = rules.ObserveCommand(view, new CommandDisposition(42, EffectiveClassification.Neutral, CommandStage.Uncertain, ObjectiveResultKind.Failed, 999, UncertaintyKind.ProviderLost));
            Assert.False(view.Established);
            Assert.Equal(1, view.PriorSoftFailureCount);
            Assert.True(view.SelectedCompleted);
            Assert.True(view.SupportedFailure);
            Assert.False(view.UnresolvedWithoutProviderLoss);
            Assert.True(view.Prevented);
            EndingView ending = new EndingView("exec-1", 10, 9001, true, null, null, false, null, false, null, null);
            Assert.Equal(RefusalExplanation.Invalid, rules.OnResult(ending, view, OutcomeValues.Admission(9001, EffectiveClassification.Blocking), OutcomeValues.Result(ObjectiveResultKind.Failed), OutcomeValues.Settings(4)).Refusal);
            CommandOutcomeView complete = new CommandOutcomeView(true, 42, view.PriorSoftFailureCount, view.SelectedCompleted, view.SupportedFailure, view.UnresolvedWithoutProviderLoss, view.Prevented, null, null);
            Assert.Equal(RefusalExplanation.Invalid, rules.OnResult(ending, complete, OutcomeValues.Admission(9001, EffectiveClassification.Blocking), OutcomeValues.Result(ObjectiveResultKind.Failed), OutcomeValues.Settings(4)).Refusal);
        }

        // [Constraint] neutral process facts are never an established control loss or a new terminal basis; the
        //   existing actual control-loss cases remain positive comparators.
        [Fact]
        public void NeutralProcessObservations_AppendWithoutElectingAnOutcome()
        {
            foreach (BoundaryKind boundary in new[] { BoundaryKind.Runner, BoundaryKind.RuntimeHost, BoundaryKind.Encoder })
            foreach (BoundaryObservationKind observation in new[] { BoundaryObservationKind.ProcessIdentityObserved, BoundaryObservationKind.ProcessExitObserved, BoundaryObservationKind.ProcessNotPresent })
            {
                LifecycleFact fact = OutcomeValues.Fact("neutral", LifecycleFactKind.BoundaryObservation, boundary, observation);
                EndingDecision decision = outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(), fact, GrantPurpose.Live);
                Assert.Equal(EndingDecisionKind.Proposed, decision.Kind);
                Assert.Null(decision.Proposal.Elected);
                Assert.Same(fact, decision.Proposal.Appended);
            }
        }

        private static void AssertElected(EndingDecision decision, TerminalOutcome outcome, LifecycleFact basis)
        {
            Assert.Equal(EndingDecisionKind.Proposed, decision.Kind);
            Assert.NotNull(decision.Proposal.Elected);
            Assert.Equal(outcome, decision.Proposal.Elected.Outcome);
            Assert.Equal(BasisKind.Lifecycle, decision.Proposal.Elected.Basis.Kind);
            Assert.Equal(basis.Identity, decision.Proposal.Elected.Basis.FactId);
            Assert.Equal(basis.Identity, decision.Proposal.Appended.Identity);
            Assert.Equal(basis.Kind, decision.Proposal.Appended.Kind);
        }

        private static void AssertAppendedOnly(EndingDecision decision, LifecycleFact fact)
        {
            Assert.Equal(EndingDecisionKind.Proposed, decision.Kind);
            Assert.Equal(fact.Identity, decision.Proposal.Appended.Identity);
            Assert.Equal(fact.Kind, decision.Proposal.Appended.Kind);
            Assert.Null(decision.Proposal.Elected);
        }

        [Fact]
        public void Classify_ReturnsBlocking_ForSessionHardActionAndTimeoutSettingOperations()
        {
            CommandIntent[] blocking = { CommandIntent.EstablishSession, CommandIntent.EndSession, CommandIntent.Navigate, CommandIntent.ConfigureViewport, CommandIntent.ActivateTarget, CommandIntent.EnterText, CommandIntent.SelectOption, CommandIntent.SetOperationTimeout, CommandIntent.ResetOperationTimeout };
            foreach (CommandIntent intent in blocking)
            {
                ClassificationDecision decision = classification.Classify(OutcomeValues.Meaning(intent));

                Assert.True(decision.Accepted, intent + " is a supported operation");
                Assert.True(EffectiveClassification.Blocking == decision.Classification, intent + " blocks authored work when it fails");
            }
        }

        [Fact]
        public void Classify_ReturnsContinuationPermitted_ForVerificationsAndVerificationOnlyWaits()
        {
            ClassificationDecision property = classification.Classify(OutcomeValues.Meaning(CommandIntent.VerifyProperty));
            ClassificationDecision collection = classification.Classify(OutcomeValues.Meaning(CommandIntent.VerifyCollection));
            ClassificationDecision wait = classification.Classify(OutcomeValues.Meaning(CommandIntent.WaitCondition, WaitIntent.Verification));

            Assert.True(property.Accepted && collection.Accepted && wait.Accepted);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, property.Classification);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, collection.Classification);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, wait.Classification);
        }

        [Fact]
        public void Classify_ReturnsNeutral_ForAStandaloneWait()
        {
            ClassificationDecision decision = classification.Classify(OutcomeValues.Meaning(CommandIntent.WaitCondition, WaitIntent.Neutral));

            Assert.True(decision.Accepted);
            Assert.Equal(EffectiveClassification.Neutral, decision.Classification);
        }

        [Fact]
        public void OnLifecycle_ElectsFailedNeverInterrupted_ForTheExecutionDeadline()
        {
            LifecycleFact deadline = OutcomeValues.Fact("deadline-1", LifecycleFactKind.Deadline);
            OutcomeCommandInputs[] histories =
            {
                OutcomeValues.Commands(),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed)),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Unobservable)),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Issued)),
            };
            foreach (OutcomeCommandInputs history in histories)
            {
                EndingDecision decision = outcomes.OnLifecycle(OutcomeValues.Ending(), history, deadline, GrantPurpose.Live);

                AssertElected(decision, TerminalOutcome.Failed, deadline);
            }
        }

        [Fact]
        public void OnLifecycle_ElectsSucceeded_WhenNormalEndFindsEveryCommandSucceeded()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            OutcomeCommandInputs history = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed),
                OutcomeValues.Command(2, EffectiveClassification.ContinuationPermitted, CommandStage.Completed));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), history, end, GrantPurpose.Live), TerminalOutcome.Succeeded, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(), end, GrantPurpose.Live), TerminalOutcome.Succeeded, end);
        }

        [Fact]
        public void OnLifecycle_ElectsFailed_WhenNormalEndFindsAContinuedSoftFailure()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            OutcomeCommandInputs history = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Failed, 1),
                OutcomeValues.Command(2, EffectiveClassification.Blocking, CommandStage.Completed));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), history, end, GrantPurpose.Live), TerminalOutcome.Failed, end);
        }

        // [Constraint] IOutcomeRules counts a recorded Deadline as a supported failure at NormalEnd; no OutcomeEndingInputs
        //   precondition excludes that event when there is no terminal yet.
        [Fact]
        public void OnLifecycle_ElectsFailedAtNormalEnd_WhenARecordedDeadlineIsTheOnlySupportedFailure()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            LifecycleFact deadline = OutcomeValues.Fact("deadline-1", LifecycleFactKind.Deadline);
            OutcomeCommandInputs succeeded = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed));
            OutcomeCommandInputs prevented = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Uncertain,
                    uncertainty: UncertaintyKind.ProviderLost));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), succeeded, end, GrantPurpose.Live),
                TerminalOutcome.Succeeded, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), prevented, end, GrantPurpose.Live),
                TerminalOutcome.Interrupted, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(null, deadline), succeeded, end, GrantPurpose.Live),
                TerminalOutcome.Failed, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(null, deadline), prevented, end, GrantPurpose.Live),
                TerminalOutcome.Failed, end);
        }

        [Fact]
        public void OnLifecycle_ElectsFailed_WhenNormalEndFindsAnIssuedCommandWithoutAnEstablishedResult()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            OutcomeCommandInputs issued = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed),
                OutcomeValues.Command(2, EffectiveClassification.ContinuationPermitted, CommandStage.Issued));
            OutcomeCommandInputs uncertain = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Uncertain));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), issued, end, GrantPurpose.Live), TerminalOutcome.Failed, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), uncertain, end, GrantPurpose.Live), TerminalOutcome.Failed, end);
        }

        [Fact]
        public void OnLifecycle_ElectsInterrupted_WhenNormalEndFindsOnlyALostRequiredObservation()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            OutcomeCommandInputs history = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed),
                OutcomeValues.Command(2, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Unobservable));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), history, end, GrantPurpose.Live), TerminalOutcome.Interrupted, end);
        }

        [Fact]
        public void OnLifecycle_KeepsFailedPrecedence_WhenALostObservationAccompaniesAnObservedMismatch()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            OutcomeCommandInputs history = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Unobservable),
                OutcomeValues.Command(2, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Failed, 1));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), history, end, GrantPurpose.Live), TerminalOutcome.Failed, end);
        }

        [Fact]
        public void OnLifecycle_CountsAWaitExpiryAsFailure_ExceptForANeutralStandaloneWait()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            OutcomeCommandInputs neutral = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.WaitExpired));
            OutcomeCommandInputs verification = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.WaitExpired, 1));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), neutral, end, GrantPurpose.Live), TerminalOutcome.Succeeded, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), verification, end, GrantPurpose.Live), TerminalOutcome.Failed, end);
        }

        [Fact]
        public void OnLifecycle_NeverReplacesAnExistingTerminal_ForNormalEndOrDeadline()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            LifecycleFact deadline = OutcomeValues.Fact("deadline-1", LifecycleFactKind.Deadline);
            TerminalSnapshot existing = OutcomeValues.Terminal(TerminalOutcome.Interrupted);
            OutcomeCommandInputs history = OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed));

            EndingDecision afterEnd = outcomes.OnLifecycle(OutcomeValues.Ending(existing), history, end, GrantPurpose.Live);
            EndingDecision afterDeadline = outcomes.OnLifecycle(OutcomeValues.Ending(existing), history, deadline, GrantPurpose.Live);

            AssertAppendedOnly(afterEnd, end);
            AssertAppendedOnly(afterDeadline, deadline);
        }

        [Fact]
        public void OnLifecycle_ElectsNothing_ForARunnerOrEncoderBoundaryObservation()
        {
            BoundaryKind[] boundaries = { BoundaryKind.Runner, BoundaryKind.Encoder };
            foreach (BoundaryKind boundary in boundaries)
            {
                LifecycleFact seen = OutcomeValues.Fact("boundary-" + boundary, LifecycleFactKind.BoundaryObservation, boundary, BoundaryObservationKind.Disconnected, ObservedEffect.Unknown);

                EndingDecision decision = outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(), seen, GrantPurpose.Live);

                AssertAppendedOnly(decision, seen);
            }
        }

        [Fact]
        public void OnLifecycle_RefusesInvalid_ForACallerSuppliedLiveAuthorityEnded()
        {
            LifecycleFact supplied = OutcomeValues.Fact("supplied-1", LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost, BoundaryObservationKind.LiveAuthorityEnded, ObservedEffect.Unknown);

            EndingDecision live = outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(), supplied, GrantPurpose.Live);
            EndingDecision recovery = outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(), supplied, GrantPurpose.Recovery);

            Assert.Equal(EndingDecisionKind.Refused, live.Kind);
            Assert.Equal(RefusalExplanation.Invalid, live.Refusal);
            Assert.Null(live.Proposal);
            Assert.Equal(EndingDecisionKind.Refused, recovery.Kind);
            Assert.Equal(RefusalExplanation.Invalid, recovery.Refusal);
            Assert.Null(recovery.Proposal);
        }

        [Fact]
        public void OnLifecycle_AnswersNoChange_ForAParticipantAlreadyRecordedByExactIdentity()
        {
            DateTimeOffset started = new DateTimeOffset(2026, 10, 24, 11, 0, 0, TimeSpan.Zero);
            LifecycleFact recorded = OutcomeValues.Fact("participant-1", LifecycleFactKind.Participant, participant: new ParticipantIdentity(100, started, "Chrome"));
            LifecycleFact again = OutcomeValues.Fact("participant-2", LifecycleFactKind.Participant, participant: new ParticipantIdentity(100, started, "Chrome"));
            LifecycleFact reusedPid = OutcomeValues.Fact("participant-3", LifecycleFactKind.Participant, participant: new ParticipantIdentity(100, started.AddSeconds(5), "Chrome"));
            OutcomeEndingInputs ending = OutcomeValues.Ending(null, recorded);

            EndingDecision duplicate = outcomes.OnLifecycle(ending, OutcomeValues.Commands(), again, GrantPurpose.Live);
            EndingDecision other = outcomes.OnLifecycle(ending, OutcomeValues.Commands(), reusedPid, GrantPurpose.Live);

            Assert.Equal(EndingDecisionKind.NoChange, duplicate.Kind);
            Assert.Null(duplicate.Proposal);
            AssertAppendedOnly(other, reusedPid);
        }

        [Fact]
        public void OnLifecycle_AnswersNoChange_ForACleanupEqualInEffectToTheLastRecordedCleanup()
        {
            LifecycleFact observedOnce = OutcomeValues.Fact("cleanup-1", LifecycleFactKind.Cleanup, effect: ObservedEffect.Observed);
            LifecycleFact failed = OutcomeValues.Fact("cleanup-2", LifecycleFactKind.Cleanup, effect: ObservedEffect.Failed);
            LifecycleFact observedAgain = OutcomeValues.Fact("cleanup-3", LifecycleFactKind.Cleanup, effect: ObservedEffect.Observed);
            LifecycleFact failedAgain = OutcomeValues.Fact("cleanup-4", LifecycleFactKind.Cleanup, effect: ObservedEffect.Failed);
            OutcomeEndingInputs ending = OutcomeValues.Ending(null, observedOnce, failed);

            EndingDecision repeatOfLast = outcomes.OnLifecycle(ending, OutcomeValues.Commands(), failedAgain, GrantPurpose.Live);
            EndingDecision repeatOfEarlier = outcomes.OnLifecycle(ending, OutcomeValues.Commands(), observedAgain, GrantPurpose.Live);

            Assert.Equal(EndingDecisionKind.NoChange, repeatOfLast.Kind);
            Assert.Null(repeatOfLast.Proposal);
            AssertAppendedOnly(repeatOfEarlier, observedAgain);
        }

        [Fact]
        public void OnLifecycle_AnswersNoChangeForEqualClosureContext_AndConflictWhenScopeTargetOrTimeChanged()
        {
            ObservedSession first = new ObservedSession("session-1", 1);
            ObservationTime began = OutcomeValues.Time(40);
            LifecycleFact recorded = OutcomeValues.Fact("close-1", LifecycleFactKind.Intervention, scope: OwnClosureScope.Session, target: first, closureBegan: began);
            OutcomeEndingInputs ending = OutcomeValues.Ending(null, recorded);
            LifecycleFact equal = OutcomeValues.Fact("close-1", LifecycleFactKind.Intervention, scope: OwnClosureScope.Session, target: new ObservedSession("session-1", 1), closureBegan: OutcomeValues.Time(40));
            LifecycleFact otherScope = OutcomeValues.Fact("close-1", LifecycleFactKind.Intervention, scope: OwnClosureScope.Execution, target: null, closureBegan: began);
            LifecycleFact otherOccurrence = OutcomeValues.Fact("close-1", LifecycleFactKind.Intervention, scope: OwnClosureScope.Session, target: new ObservedSession("session-1", 2), closureBegan: began);
            LifecycleFact otherSession = OutcomeValues.Fact("close-1", LifecycleFactKind.Intervention, scope: OwnClosureScope.Session, target: new ObservedSession("session-2", 1), closureBegan: began);
            LifecycleFact otherTime = OutcomeValues.Fact("close-1", LifecycleFactKind.Intervention, scope: OwnClosureScope.Session, target: first, closureBegan: OutcomeValues.Time(41));
            LifecycleFact unavailableTime = OutcomeValues.Fact("close-1", LifecycleFactKind.Intervention, scope: OwnClosureScope.Session, target: first, closureBegan: OutcomeValues.UnavailableTime());

            Assert.Equal(EndingDecisionKind.NoChange, outcomes.OnLifecycle(ending, OutcomeValues.Commands(), equal, GrantPurpose.Live).Kind);
            LifecycleFact[] changed = { otherScope, otherOccurrence, otherSession, otherTime, unavailableTime };
            foreach (LifecycleFact change in changed)
            {
                EndingDecision decision = outcomes.OnLifecycle(ending, OutcomeValues.Commands(), change, GrantPurpose.Live);

                Assert.Equal(EndingDecisionKind.Refused, decision.Kind);
                Assert.Equal(RefusalExplanation.Conflict, decision.Refusal);
                Assert.Null(decision.Proposal);
            }
        }

        [Fact]
        public void OnLiveAuthorityEnded_ElectsInterrupted_NotSucceeded_WhenNothingEstablishesAFailure()
        {
            LiveTenureView tenure = OutcomeValues.Tenure(3, 4, GrantPurpose.Recovery);
            OutcomeCommandInputs[] histories =
            {
                OutcomeValues.Commands(),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Issued)),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Uncertain)),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed)),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.WaitExpired)),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Unobservable)),
            };
            foreach (OutcomeCommandInputs history in histories)
            {
                EndingDecision decision = outcomes.OnLiveAuthorityEnded(OutcomeValues.Ending(), history, tenure);

                Assert.Equal(EndingDecisionKind.Proposed, decision.Kind);
                Assert.Equal(TerminalOutcome.Interrupted, decision.Proposal.Elected.Outcome);
            }
        }

        [Fact]
        public void OnLiveAuthorityEnded_ElectsFailed_WhenCommittedFactsEstablishASupportedFailure()
        {
            LiveTenureView tenure = OutcomeValues.Tenure(3, 4, GrantPurpose.Recovery);
            LifecycleFact deadline = OutcomeValues.Fact("deadline-1", LifecycleFactKind.Deadline);
            EndingDecision failedResult = outcomes.OnLiveAuthorityEnded(OutcomeValues.Ending(), OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed),
                OutcomeValues.Command(2, EffectiveClassification.Blocking, CommandStage.Completed, ObjectiveResultKind.Failed)), tenure);
            EndingDecision softFailure = outcomes.OnLiveAuthorityEnded(OutcomeValues.Ending(), OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Failed, 1)), tenure);
            EndingDecision verificationExpiry = outcomes.OnLiveAuthorityEnded(OutcomeValues.Ending(), OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.WaitExpired, 1)), tenure);
            EndingDecision deadlineFact = outcomes.OnLiveAuthorityEnded(OutcomeValues.Ending(null, deadline), OutcomeValues.Commands(), tenure);

            Assert.Equal(TerminalOutcome.Failed, failedResult.Proposal.Elected.Outcome);
            Assert.Equal(TerminalOutcome.Failed, softFailure.Proposal.Elected.Outcome);
            Assert.Equal(TerminalOutcome.Failed, verificationExpiry.Proposal.Elected.Outcome);
            Assert.Equal(TerminalOutcome.Failed, deadlineFact.Proposal.Elected.Outcome);
        }

        [Fact]
        public void OnLiveAuthorityEnded_AppendsTheLiveAuthorityEndedFactAsBasis_WithBothEpochsAndCauseUnknown()
        {
            LiveTenureView tenure = OutcomeValues.Tenure(3, 5, GrantPurpose.Recovery);

            EndingDecision decision = outcomes.OnLiveAuthorityEnded(OutcomeValues.Ending(), OutcomeValues.Commands(), tenure);

            LifecycleFact appended = decision.Proposal.Appended;
            Assert.Equal(LifecycleFactKind.BoundaryObservation, appended.Kind);
            Assert.Equal(BoundaryKind.RuntimeHost, appended.Boundary);
            Assert.Equal(BoundaryObservationKind.LiveAuthorityEnded, appended.Observation);
            Assert.Equal(ObservedEffect.Unknown, appended.Effect);
            Assert.Equal(tenure.Established.ClockDomain, appended.Observed.ClockDomain);
            Assert.Equal(tenure.Established.ReceiptTick, appended.Observed.ReceiptTick);
            Assert.Equal(3, appended.AuthorityEnd.OriginalEpoch);
            Assert.Equal(5, appended.AuthorityEnd.SupersedingEpoch);
            Assert.Equal(BasisKind.Lifecycle, decision.Proposal.Elected.Basis.Kind);
            Assert.Equal(Disposition.Unavailable, appended.Source.UtcDisposition);
            Assert.Equal(appended.Identity, decision.Proposal.Elected.Basis.FactId);
            Assert.Equal("live-authority-ended:3:5", appended.Identity);
            Assert.Equal(11, appended.Revision);
            Assert.False(appended.Source.SourceKnown);
            Assert.Equal("", appended.Source.ClockDomain);
            Assert.True(appended.Source.Precision.Ticks >= 1);
            Assert.False(appended.OwnClosureBegan.SourceKnown);
            Assert.Equal(Disposition.Unavailable, appended.OwnClosureBegan.UtcDisposition);
            Assert.True(appended.OwnClosureBegan.Precision.Ticks >= 1);
            Assert.Equal(OwnClosureScope.None, appended.ClosureScope);
        }

        [Fact]
        public void OnLiveAuthorityEnded_RefusesUnsupportedLoss_ForAGrantThatIsNotRecoveryOrNotAboveLiveEpoch()
        {
            LiveTenureView[] unsupported =
            {
                OutcomeValues.Tenure(3, 4, GrantPurpose.Live),
                OutcomeValues.Tenure(3, 3, GrantPurpose.Recovery),
                OutcomeValues.Tenure(3, 2, GrantPurpose.Recovery),
            };
            foreach (LiveTenureView tenure in unsupported)
            {
                EndingDecision decision = outcomes.OnLiveAuthorityEnded(OutcomeValues.Ending(), OutcomeValues.Commands(), tenure);

                Assert.Equal(EndingDecisionKind.Refused, decision.Kind);
                Assert.Equal(RefusalExplanation.UnsupportedLoss, decision.Refusal);
                Assert.Null(decision.Proposal);
            }
        }

        [Fact]
        public void OnLiveAuthorityEnded_AnswersNoChangeAndElectsNothing_WhenATerminalExists()
        {
            TerminalSnapshot existing = OutcomeValues.Terminal(TerminalOutcome.Succeeded);
            LiveTenureView tenure = OutcomeValues.Tenure(3, 4, GrantPurpose.Recovery);

            EndingDecision decision = outcomes.OnLiveAuthorityEnded(OutcomeValues.Ending(existing), OutcomeValues.Commands(), tenure);

            Assert.Equal(EndingDecisionKind.NoChange, decision.Kind);
            Assert.Null(decision.Proposal);
        }

        // [Constraint] Builds the committed history before a command: priorSoftFailures failed verifications (each
        //   preceded by a success when interleaved) and then this command, still Admitted, at sequence 100.
        private static OutcomeCommandInputs History(int priorSoftFailures, bool interleaveSuccess = false)
        {
            CommandOutcome[] outcomes = new CommandOutcome[(interleaveSuccess ? 2 * priorSoftFailures : priorSoftFailures) + 1];
            int at = 0;
            for (int i = 1; i <= priorSoftFailures; i++)
            {
                if (interleaveSuccess)
                {
                    at++;
                    outcomes[at - 1] = OutcomeValues.Command(at, EffectiveClassification.ContinuationPermitted, CommandStage.Completed);
                }
                at++;
                outcomes[at - 1] = OutcomeValues.Command(at, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Failed, i);
            }
            outcomes[at] = OutcomeValues.Command(100, EffectiveClassification.ContinuationPermitted, CommandStage.Admitted);
            return OutcomeValues.Commands(outcomes);
        }

        private EndingDecision Result(OutcomeCommandInputs history, EffectiveClassification classification, ObjectiveResultKind kind, int softMaximum, TerminalSnapshot terminal = null)
        {
            return outcomes.OnResult(OutcomeValues.Ending(terminal), history, OutcomeValues.Admission(100, classification), OutcomeValues.Result(kind), OutcomeValues.Settings(softMaximum));
        }

        [Fact]
        public void OnResult_ContinuesThroughTheFirstFourSoftFailuresAndStopsWithFailedAtTheFifth_ByDefault()
        {
            for (int prior = 0; prior < 4; prior++)
            {
                EndingDecision allowed = Result(History(prior), EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Failed, 4);

                Assert.True(ContinuationKind.Continue == allowed.Continuation, "soft failure " + (prior + 1) + " of 4 continues");
                Assert.Null(OutcomeValues.Elected(allowed));
                Assert.Equal(prior + 1, allowed.SoftFailureCount);
            }

            EndingDecision fifth = Result(History(4), EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Failed, 4);

            Assert.Equal(ContinuationKind.Stop, fifth.Continuation);
            Assert.Equal(5, fifth.SoftFailureCount);
            Assert.Equal(EndingDecisionKind.Proposed, fifth.Kind);
            Assert.Equal(TerminalOutcome.Failed, fifth.Proposal.Elected.Outcome);
            Assert.Equal(BasisKind.Command, fifth.Proposal.Elected.Basis.Kind);
            Assert.Equal("adm-100", fifth.Proposal.Elected.Basis.FactId);
        }

        [Fact]
        public void OnResult_StopsAtFailureNPlusOne_ForEveryOverrideFromZeroThroughFour()
        {
            for (int maximum = 0; maximum <= 4; maximum++)
            {
                EndingDecision beyond = Result(History(maximum), EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Failed, maximum);

                Assert.True(ContinuationKind.Stop == beyond.Continuation && OutcomeValues.Elected(beyond) == TerminalOutcome.Failed, "failure " + (maximum + 1) + " stops with maximum " + maximum);
                if (maximum == 0) continue;
                EndingDecision atMaximum = Result(History(maximum - 1), EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Failed, maximum);
                Assert.True(ContinuationKind.Continue == atMaximum.Continuation && OutcomeValues.Elected(atMaximum) == null, "failure " + maximum + " of " + maximum + " continues");
            }
        }

        [Fact]
        public void OnResult_StopsImmediatelyWithFailed_ForABlockingFailure()
        {
            EndingDecision decision = Result(History(0), EffectiveClassification.Blocking, ObjectiveResultKind.Failed, 4);

            Assert.Equal(ContinuationKind.Stop, decision.Continuation);
            Assert.Equal(TerminalOutcome.Failed, decision.Proposal.Elected.Outcome);
            Assert.Equal(BasisKind.Command, decision.Proposal.Elected.Basis.Kind);
            Assert.Equal("adm-100", decision.Proposal.Elected.Basis.FactId);
        }

        [Fact]
        public void OnResult_CountsAVerificationOnlyWaitExpiry_AsASoftFailure()
        {
            EndingDecision zero = Result(History(0), EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.WaitExpired, 0);
            EndingDecision allowed = Result(History(0), EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.WaitExpired, 4);

            Assert.Equal(TerminalOutcome.Failed, zero.Proposal.Elected.Outcome);
            Assert.Equal(ContinuationKind.Continue, allowed.Continuation);
            Assert.Null(OutcomeValues.Elected(allowed));
        }

        [Fact]
        public void OnResult_DoesNotCountANeutralStandaloneWaitExpiry_AndNeverStopsForIt()
        {
            CommandOutcome[] expired = new CommandOutcome[6];
            for (int i = 0; i < 5; i++) expired[i] = OutcomeValues.Command(i + 1, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.WaitExpired);
            expired[5] = OutcomeValues.Command(100, EffectiveClassification.Neutral, CommandStage.Admitted);
            OutcomeCommandInputs history = OutcomeValues.Commands(expired);

            EndingDecision neutralExpiry = Result(history, EffectiveClassification.Neutral, ObjectiveResultKind.WaitExpired, 0);
            EndingDecision metCondition = Result(history, EffectiveClassification.Neutral, ObjectiveResultKind.Succeeded, 0);
            EndingDecision firstSoft = Result(history, EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Failed, 1);

            Assert.Equal(ContinuationKind.Continue, neutralExpiry.Continuation);
            Assert.Null(OutcomeValues.Elected(neutralExpiry));
            Assert.Equal(ContinuationKind.Continue, metCondition.Continuation);
            Assert.Null(OutcomeValues.Elected(metCondition));
            Assert.Equal(ContinuationKind.Continue, firstSoft.Continuation);
            Assert.Null(OutcomeValues.Elected(firstSoft));
        }

        [Fact]
        public void OnResult_KeepsOneCounterForTheExecution_WhenSuccessesSeparateTheSoftFailures()
        {
            EndingDecision fifth = Result(History(4, interleaveSuccess: true), EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Failed, 4);
            EndingDecision success = Result(History(4, interleaveSuccess: true), EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Succeeded, 4);

            Assert.Equal(TerminalOutcome.Failed, fifth.Proposal.Elected.Outcome);
            Assert.Equal(ContinuationKind.Continue, success.Continuation);
            Assert.Null(OutcomeValues.Elected(success));
        }

        [Fact]
        public void OnResult_ContinuesWithoutElecting_ForASuccessAndForALostRequiredObservation()
        {
            EffectiveClassification[] classes = { EffectiveClassification.Blocking, EffectiveClassification.ContinuationPermitted };
            foreach (EffectiveClassification cls in classes)
            {
                EndingDecision success = Result(History(4), cls, ObjectiveResultKind.Succeeded, 0);

                Assert.True(ContinuationKind.Continue == success.Continuation, "a success on " + cls + " continues");
                Assert.True(OutcomeValues.Elected(success) == null, "a success on " + cls + " elects nothing");
            }

            EndingDecision lost = Result(History(4), EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Unobservable, 0);

            Assert.Equal(ContinuationKind.Continue, lost.Continuation);
            Assert.Null(OutcomeValues.Elected(lost));
        }

        [Fact]
        public void OnResult_NeverReplacesAnExistingTerminal()
        {
            TerminalSnapshot existing = OutcomeValues.Terminal(TerminalOutcome.Interrupted);

            EndingDecision blocking = Result(History(0), EffectiveClassification.Blocking, ObjectiveResultKind.Failed, 4, existing);
            EndingDecision soft = Result(History(4), EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Failed, 4, existing);

            Assert.Null(OutcomeValues.Elected(blocking));
            Assert.Equal(ContinuationKind.Stop, blocking.Continuation);
            Assert.Equal(0, blocking.SoftFailureCount);
            Assert.Null(OutcomeValues.Elected(soft));
            Assert.Equal(ContinuationKind.Stop, soft.Continuation);
            Assert.Equal(5, soft.SoftFailureCount);
        }

        [Fact]
        public void OnLifecycle_ElectsSucceeded_WhenOnlyANeutralStandaloneWaitLostItsObservation()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            OutcomeCommandInputs alone = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.Unobservable));
            OutcomeCommandInputs withSuccess = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed),
                OutcomeValues.Command(2, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.Unobservable));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), alone, end, GrantPurpose.Live), TerminalOutcome.Succeeded, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), withSuccess, end, GrantPurpose.Live), TerminalOutcome.Succeeded, end);
        }

        [Fact]
        public void OnLifecycle_ElectsInterrupted_WhenAVerificationWaitLostItsObservation_ButNotItsNeutralCounterpart()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            OutcomeCommandInputs verification = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Unobservable));
            OutcomeCommandInputs both = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.Unobservable),
                OutcomeValues.Command(2, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Unobservable));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), verification, end, GrantPurpose.Live), TerminalOutcome.Interrupted, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), both, end, GrantPurpose.Live), TerminalOutcome.Interrupted, end);
        }

        [Fact]
        public void OnLiveAuthorityEnded_AnswersNoChange_ForAnExistingTerminal_WhateverTheGrant()
        {
            TerminalSnapshot existing = OutcomeValues.Terminal(TerminalOutcome.Failed);
            LiveTenureView[] unsupported =
            {
                OutcomeValues.Tenure(3, 4, GrantPurpose.Live),
                OutcomeValues.Tenure(3, 3, GrantPurpose.Recovery),
                OutcomeValues.Tenure(3, 2, GrantPurpose.Recovery),
            };
            foreach (LiveTenureView tenure in unsupported)
            {
                EndingDecision decision = outcomes.OnLiveAuthorityEnded(OutcomeValues.Ending(existing), OutcomeValues.Commands(), tenure);

                Assert.Equal(EndingDecisionKind.NoChange, decision.Kind);
                Assert.Equal(RefusalExplanation.None, decision.Refusal);
                Assert.Null(decision.Proposal);
            }
        }

        [Fact]
        public void Classify_Rejects_AnUnsupportedIntentAndWaitIntentPair()
        {
            ProtectedCommandMeaning[] unsupported =
            {
                OutcomeValues.Meaning(CommandIntent.WaitCondition, WaitIntent.NotAWait),
                OutcomeValues.Meaning(CommandIntent.Navigate, WaitIntent.Neutral),
                OutcomeValues.Meaning(CommandIntent.Navigate, WaitIntent.Verification),
                OutcomeValues.Meaning(CommandIntent.VerifyProperty, WaitIntent.Verification),
                OutcomeValues.Meaning(CommandIntent.VerifyCollection, WaitIntent.Neutral),
                OutcomeValues.Meaning(CommandIntent.SetOperationTimeout, WaitIntent.Neutral),
                OutcomeValues.Meaning((CommandIntent)99, WaitIntent.NotAWait),
            };
            foreach (ProtectedCommandMeaning meaning in unsupported)
            {
                Assert.False(classification.Classify(meaning).Accepted, meaning.Intent + " with " + meaning.WaitIntent + " is rejected");
            }
        }

        [Fact]
        public void OnLifecycle_ElectsFailed_WhenNormalEndFindsAnAdmittedLineThatNeverFinished()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            OutcomeCommandInputs history = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed),
                OutcomeValues.Command(2, EffectiveClassification.Blocking, CommandStage.Admitted));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), history, end, GrantPurpose.Live), TerminalOutcome.Failed, end);
        }

        private static readonly BoundaryKind[] RequiredBoundaries = { BoundaryKind.RuntimeHost, BoundaryKind.Chrome, BoundaryKind.PageLifecycle };
        private static readonly BoundaryObservationKind[] EstablishedLosses = { BoundaryObservationKind.Disconnected, BoundaryObservationKind.StopObserved };

        private static CommandReference Reference(long sequence, string executionId = "exec-1", string admissionId = null)
        {
            return new CommandReference(executionId, admissionId ?? "adm-" + sequence, sequence);
        }

        private static LifecycleFact LossNaming(string identity, BoundaryKind boundary, BoundaryObservationKind observation, CommandReference command, ObservedSession session = null)
        {
            return OutcomeValues.Fact(identity, LifecycleFactKind.BoundaryObservation, boundary, observation, ObservedEffect.Unknown, session: session, command: command);
        }

        // [Constraint] the necessary loss: an established loss of each required boundary elects Interrupted, with the
        //   loss as basis, when its Command resolves by the whole reference to a committed command that is Admitted,
        //   Issued or Uncertain (a Neutral wait and any uncertainty kind included, because the owning box
        //   attributed the loss to it) or a non-Neutral command Completed Unobservable.
        [Fact]
        public void OnLifecycle_ElectsInterrupted_ForAnEstablishedLossNamingAPreventedCommand()
        {
            CommandOutcome[] prevented =
            {
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Uncertain, uncertainty: UncertaintyKind.ProviderLost),
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Uncertain, uncertainty: UncertaintyKind.ProviderLost),
                OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Uncertain, uncertainty: UncertaintyKind.ProviderLost),
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Uncertain, uncertainty: UncertaintyKind.DeliveryUnconfirmed),
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Issued),
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Admitted),
                OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Admitted),
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Unobservable),
            };
            foreach (CommandOutcome command in prevented)
            {
                foreach (BoundaryKind boundary in RequiredBoundaries)
                {
                    foreach (BoundaryObservationKind observation in EstablishedLosses)
                    {
                        LifecycleFact loss = LossNaming("loss-" + boundary + "-" + observation, boundary, observation, Reference(1));

                        AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(command), loss, GrantPurpose.Live), TerminalOutcome.Interrupted, loss);
                    }
                }
            }
        }

        // [Constraint] the negative twins, each appended with the fact unchanged and no election: no Command, a Command
        //   that names a foreign execution or a wrong admission with the same sequence or an unknown sequence, a
        //   command that is Succeeded or Completed Neutral (WaitExpired or Unobservable), and an Unknown or Ambiguous
        //   observation naming an unfinished command. Nothing borrows the one local unfinished command.
        [Fact]
        public void OnLifecycle_AppendsWithoutElecting_ALossThatDoesNotResolveToAPreventedCommand()
        {
            OutcomeCommandInputs unfinished = OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Issued));
            foreach (BoundaryKind boundary in RequiredBoundaries)
            {
                foreach (BoundaryObservationKind observation in EstablishedLosses)
                {
                    CommandReference[] unresolved = { null, Reference(1, "exec-2"), Reference(1, admissionId: "adm-9"), Reference(2) };
                    foreach (CommandReference command in unresolved)
                    {
                        LifecycleFact loss = LossNaming("loss-unresolved", boundary, observation, command);

                        AssertAppendedOnly(outcomes.OnLifecycle(OutcomeValues.Ending(), unfinished, loss, GrantPurpose.Live), loss);
                    }
                    CommandOutcome[] established =
                    {
                        OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed, ObjectiveResultKind.Succeeded),
                        OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.WaitExpired),
                        OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.Unobservable),
                    };
                    foreach (CommandOutcome command in established)
                    {
                        LifecycleFact loss = LossNaming("loss-established", boundary, observation, Reference(1));

                        AssertAppendedOnly(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(command), loss, GrantPurpose.Live), loss);
                    }
                }
                foreach (BoundaryObservationKind unknown in new[] { BoundaryObservationKind.Unknown, BoundaryObservationKind.Ambiguous })
                {
                    LifecycleFact loss = LossNaming("loss-unknown", boundary, unknown, Reference(1));

                    AssertAppendedOnly(outcomes.OnLifecycle(OutcomeValues.Ending(), unfinished, loss, GrantPurpose.Live), loss);
                }
            }
        }

        // [Constraint] the execution id of the reference is compared by the ASCII-case rule only: the same command
        //   under an alias spelling resolves, while the admission id and sequence stay exact.
        [Fact]
        public void OnLifecycle_ResolvesTheCommandReference_ByTheExecutionCaseRule_AndExactAdmissionAndSequence()
        {
            OutcomeCommandInputs unfinished = OutcomeValues.Commands(OutcomeValues.Command(3, EffectiveClassification.Blocking, CommandStage.Issued));
            LifecycleFact alias = LossNaming("loss-alias", BoundaryKind.Chrome, BoundaryObservationKind.Disconnected, Reference(3, "EXEC-1"));
            LifecycleFact upperAdmission = LossNaming("loss-admission", BoundaryKind.Chrome, BoundaryObservationKind.Disconnected, Reference(3, admissionId: "ADM-3"));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), unfinished, alias, GrantPurpose.Live), TerminalOutcome.Interrupted, alias);
            AssertAppendedOnly(outcomes.OnLifecycle(OutcomeValues.Ending(), unfinished, upperAdmission, GrantPurpose.Live), upperAdmission);
        }

        // [Constraint] precedence: a supported failure (a Completed Failed result or a recorded Deadline) elects Failed
        //   even when the loss names a prevented command; an existing terminal is kept, the loss appended and the
        //   outcome unchanged.
        [Fact]
        public void OnLifecycle_KeepsKnownFailureThenDeadlineThenExistingTerminal_AheadOfANamedPreventedCommand()
        {
            CommandOutcome prevented = OutcomeValues.Command(2, EffectiveClassification.Blocking, CommandStage.Uncertain, uncertainty: UncertaintyKind.ProviderLost);
            CommandOutcome failed = OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Failed, 1);
            LifecycleFact loss = LossNaming("loss-1", BoundaryKind.Chrome, BoundaryObservationKind.Disconnected, Reference(2));
            LifecycleFact deadline = OutcomeValues.Fact("deadline-1", LifecycleFactKind.Deadline);

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(failed, prevented), loss, GrantPurpose.Live), TerminalOutcome.Failed, loss);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(null, deadline), OutcomeValues.Commands(prevented), loss, GrantPurpose.Live), TerminalOutcome.Failed, loss);
            EndingDecision kept = outcomes.OnLifecycle(OutcomeValues.EndingClosed(OutcomeValues.Terminal(TerminalOutcome.Succeeded)), OutcomeValues.Commands(prevented), loss, GrantPurpose.Live);

            AssertAppendedOnly(kept, loss);
            Assert.Equal(ContinuationKind.Stop, kept.Continuation);
        }

        // [Constraint] an expected stop: the fact's Session is exactly the EndedSession of a Succeeded EndSession. It
        //   is appended even when its Command names an unfinished line; another occurrence, no Session, or the runtime
        //   host elect through the named command, and closure context changes nothing.
        [Fact]
        public void OnLifecycle_AppendsAnExpectedStop_AndElectsForEveryOtherSession()
        {
            var main2 = new ObservedSession("main", 2);
            OutcomeCommandInputs view = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed, ObjectiveResultKind.Succeeded, endedSession: main2),
                OutcomeValues.Command(2, EffectiveClassification.Blocking, CommandStage.Issued));
            LifecycleFact expected = LossNaming("loss-expected", BoundaryKind.PageLifecycle, BoundaryObservationKind.StopObserved, Reference(2), main2);
            LifecycleFact otherOccurrence = LossNaming("loss-occurrence", BoundaryKind.PageLifecycle, BoundaryObservationKind.StopObserved, Reference(2), new ObservedSession("main", 3));
            LifecycleFact otherId = LossNaming("loss-id", BoundaryKind.PageLifecycle, BoundaryObservationKind.StopObserved, Reference(2), new ObservedSession("other", 2));
            LifecycleFact noSession = LossNaming("loss-none", BoundaryKind.PageLifecycle, BoundaryObservationKind.StopObserved, Reference(2));
            LifecycleFact host = LossNaming("loss-host", BoundaryKind.RuntimeHost, BoundaryObservationKind.StopObserved, Reference(2), main2);

            AssertAppendedOnly(outcomes.OnLifecycle(OutcomeValues.Ending(), view, expected, GrantPurpose.Live), expected);
            foreach (LifecycleFact loss in new[] { otherOccurrence, otherId, noSession, host })
            {
                AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), view, loss, GrantPurpose.Live), TerminalOutcome.Interrupted, loss);
            }
        }

        // [Constraint] a supported failure or recorded Deadline outranks an expected stop of the exact ended session;
        //   the same loss without either failure is appended and permits continuation.
        [Fact]
        public void OnLifecycle_ElectsFailedForASupportedFailureOrDeadline_AheadOfAnExpectedStop()
        {
            ObservedSession ended = new ObservedSession("main", 2);
            CommandOutcome stopped = OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed,
                ObjectiveResultKind.Succeeded, endedSession: ended);
            CommandOutcome unfinished = OutcomeValues.Command(2, EffectiveClassification.Blocking, CommandStage.Issued);
            CommandOutcome failed = OutcomeValues.Command(3, EffectiveClassification.ContinuationPermitted,
                CommandStage.Completed, ObjectiveResultKind.Failed, 1);
            LifecycleFact loss = LossNaming("loss-expected", BoundaryKind.PageLifecycle,
                BoundaryObservationKind.StopObserved, Reference(2), ended);
            LifecycleFact deadline = OutcomeValues.Fact("deadline-1", LifecycleFactKind.Deadline);
            OutcomeCommandInputs healthy = OutcomeValues.Commands(stopped, unfinished);

            EndingDecision appended = outcomes.OnLifecycle(OutcomeValues.Ending(), healthy, loss, GrantPurpose.Live);

            AssertAppendedOnly(appended, loss);
            Assert.Equal(ContinuationKind.Continue, appended.Continuation);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(stopped, unfinished, failed),
                loss, GrantPurpose.Live), TerminalOutcome.Failed, loss);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(null, deadline), healthy, loss, GrantPurpose.Live),
                TerminalOutcome.Failed, loss);
        }

        // [Constraint] a recorded loss, unattributed or naming a Succeeded command, is not an input at NormalEnd.
        //   Succeeded and Completed Neutral lines stay Succeeded; adding ProviderLost gives Interrupted with or without
        //   that earlier loss, based on the command's own stored fact.
        [Fact]
        public void OnLifecycle_AtNormalEnd_IgnoresAnEarlierLoss_WhenOnlyCompletedCleanCommandsRemain()
        {
            ObservedSession ended = new ObservedSession("main", 2);
            CommandOutcome succeeded = OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed,
                ObjectiveResultKind.Succeeded, endedSession: ended);
            CommandOutcome expired = OutcomeValues.Command(2, EffectiveClassification.Neutral, CommandStage.Completed,
                ObjectiveResultKind.WaitExpired);
            CommandOutcome unobservable = OutcomeValues.Command(3, EffectiveClassification.Neutral, CommandStage.Completed,
                ObjectiveResultKind.Unobservable);
            CommandOutcome lost = OutcomeValues.Command(4, EffectiveClassification.ContinuationPermitted,
                CommandStage.Uncertain, uncertainty: UncertaintyKind.ProviderLost);
            OutcomeCommandInputs clean = OutcomeValues.Commands(succeeded, expired, unobservable);
            OutcomeCommandInputs prevented = OutcomeValues.Commands(succeeded, expired, unobservable, lost);
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            LifecycleFact[] earlierLosses =
            {
                LossNaming("loss-unattributed", BoundaryKind.Chrome, BoundaryObservationKind.Disconnected, null),
                LossNaming("loss-succeeded", BoundaryKind.PageLifecycle, BoundaryObservationKind.StopObserved,
                    Reference(1), ended),
            };

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), clean, end, GrantPurpose.Live),
                TerminalOutcome.Succeeded, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), prevented, end, GrantPurpose.Live),
                TerminalOutcome.Interrupted, end);
            foreach (LifecycleFact loss in earlierLosses)
            {
                AssertAppendedOnly(outcomes.OnLifecycle(OutcomeValues.Ending(), clean, loss, GrantPurpose.Live), loss);
                AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(null, loss), clean, end, GrantPurpose.Live),
                    TerminalOutcome.Succeeded, end);
                AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(null, loss), prevented, end, GrantPurpose.Live),
                    TerminalOutcome.Interrupted, end);
            }
        }

        // [Constraint] NormalEnd, R1: a command whose own stored fact is Uncertain(ProviderLost) elects Interrupted
        //   whether or not any loss was recorded before it (the result is the same with an unattributed earlier loss
        //   and with none, and none is searched for). Ordinary unknown delivery (another kind, Issued, Admitted) stays
        //   Failed, as does ProviderLost beside another ordinary unfinished command or a supported failure; Completed
        //   Neutral expiry or Unobservable stays Succeeded.
        [Fact]
        public void OnLifecycle_AtNormalEnd_ElectsInterruptedForProviderLostAlone_AndFailedForOrdinaryUnknownDelivery()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            LifecycleFact priorLoss = LossNaming("loss-prior", BoundaryKind.Chrome, BoundaryObservationKind.StopObserved, null);
            CommandOutcome lost = OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Uncertain, uncertainty: UncertaintyKind.ProviderLost);
            CommandOutcome lostNeutral = OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Uncertain, uncertainty: UncertaintyKind.ProviderLost);

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(lost), end, GrantPurpose.Live), TerminalOutcome.Interrupted, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(null, priorLoss), OutcomeValues.Commands(lost), end, GrantPurpose.Live), TerminalOutcome.Interrupted, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(lostNeutral), end, GrantPurpose.Live), TerminalOutcome.Interrupted, end);
            CommandOutcome[] ordinary =
            {
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Uncertain, uncertainty: UncertaintyKind.DeliveryUnconfirmed),
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Uncertain, uncertainty: UncertaintyKind.CompletionUnobserved),
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Issued),
                OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Admitted),
            };
            foreach (CommandOutcome command in ordinary)
            {
                AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(null, priorLoss), OutcomeValues.Commands(command), end, GrantPurpose.Live), TerminalOutcome.Failed, end);
            }
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(lost, OutcomeValues.Command(2, EffectiveClassification.Blocking, CommandStage.Issued)), end, GrantPurpose.Live), TerminalOutcome.Failed, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(lost, OutcomeValues.Command(2, EffectiveClassification.Blocking, CommandStage.Completed, ObjectiveResultKind.Failed)), end, GrantPurpose.Live), TerminalOutcome.Failed, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.WaitExpired)), end, GrantPurpose.Live), TerminalOutcome.Succeeded, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.Unobservable)), end, GrantPurpose.Live), TerminalOutcome.Succeeded, end);
        }

        [Fact]
        public void OnLifecycle_RecordsWithoutElecting_AnUnknownOrAmbiguousBoundaryObservationAndAnyBoundaryUnderARecoveryGrant()
        {
            BoundaryObservationKind[] notEstablished = { BoundaryObservationKind.None, BoundaryObservationKind.Unknown, BoundaryObservationKind.Ambiguous };
            foreach (BoundaryObservationKind observation in notEstablished)
            {
                LifecycleFact seen = OutcomeValues.Fact("seen-" + observation, LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost, observation, ObservedEffect.Unknown);

                AssertAppendedOnly(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(), seen, GrantPurpose.Live), seen);
            }
            LifecycleFact lost = OutcomeValues.Fact("lost-1", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Disconnected, ObservedEffect.Unknown);

            AssertAppendedOnly(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(), lost, GrantPurpose.Recovery), lost);
        }

        [Fact]
        public void OnLifecycle_RecordsARequiredBoundaryLossWithoutReElecting_WhenATerminalExists()
        {
            LifecycleFact lost = OutcomeValues.Fact("lost-1", LifecycleFactKind.BoundaryObservation, BoundaryKind.PageLifecycle, BoundaryObservationKind.StopObserved, ObservedEffect.Unknown);

            EndingDecision decision = outcomes.OnLifecycle(OutcomeValues.Ending(OutcomeValues.Terminal(TerminalOutcome.Succeeded)), OutcomeValues.Commands(), lost, GrantPurpose.Live);

            AssertAppendedOnly(decision, lost);
        }

        [Fact]
        public void OnLifecycle_RefusesAFreshNormalEndOrDeadline_UnderARecoveryGrant()
        {
            LifecycleFact[] invented =
            {
                OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd),
                OutcomeValues.Fact("deadline-1", LifecycleFactKind.Deadline),
            };
            foreach (LifecycleFact fact in invented)
            {
                EndingDecision decision = outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(), fact, GrantPurpose.Recovery);

                Assert.Equal(EndingDecisionKind.Refused, decision.Kind);
                Assert.Null(decision.Proposal);
            }
        }

        [Fact]
        public void OnLifecycle_RefusesConflict_WhenARecordedIdentityCarriesAnyChangedContent()
        {
            LifecycleFact recorded = OutcomeValues.Fact("fact-1", LifecycleFactKind.Cleanup, effect: ObservedEffect.Observed);
            OutcomeEndingInputs ending = OutcomeValues.Ending(null, recorded);
            LifecycleFact equal = OutcomeValues.Fact("fact-1", LifecycleFactKind.Cleanup, effect: ObservedEffect.Observed);
            LifecycleFact otherKind = OutcomeValues.Fact("fact-1", LifecycleFactKind.Intervention, effect: ObservedEffect.Observed);
            LifecycleFact otherEffect = OutcomeValues.Fact("fact-1", LifecycleFactKind.Cleanup, effect: ObservedEffect.Failed);
            LifecycleFact otherTime = OutcomeValues.Fact("fact-1", LifecycleFactKind.Cleanup, effect: ObservedEffect.Observed, observedTick: 70);
            LifecycleFact otherObservation = OutcomeValues.Fact("fact-1", LifecycleFactKind.Cleanup, BoundaryKind.None, BoundaryObservationKind.Unknown, ObservedEffect.Observed);

            Assert.Equal(EndingDecisionKind.NoChange, outcomes.OnLifecycle(ending, OutcomeValues.Commands(), equal, GrantPurpose.Live).Kind);
            LifecycleFact[] changed = { otherKind, otherEffect, otherTime, otherObservation };
            foreach (LifecycleFact change in changed)
            {
                EndingDecision decision = outcomes.OnLifecycle(ending, OutcomeValues.Commands(), change, GrantPurpose.Live);

                Assert.Equal(EndingDecisionKind.Refused, decision.Kind);
                Assert.Equal(RefusalExplanation.Conflict, decision.Refusal);
                Assert.Null(decision.Proposal);
            }
        }

        [Fact]
        public void OnResult_StopsWithFailedWithoutUsingTheCounter_ForANeutralFailedResult()
        {
            EndingDecision decision = Result(History(0), EffectiveClassification.Neutral, ObjectiveResultKind.Failed, 4);

            Assert.Equal(ContinuationKind.Stop, decision.Continuation);
            Assert.Equal(TerminalOutcome.Failed, decision.Proposal.Elected.Outcome);
            Assert.Equal(BasisKind.Command, decision.Proposal.Elected.Basis.Kind);
            Assert.Equal(0, decision.SoftFailureCount);
        }

        [Fact]
        public void OnResult_DoesNotCountABlockingFailure_AndKeepsTheCumulativeCountOfEarlierSoftFailures()
        {
            EndingDecision decision = Result(History(3), EffectiveClassification.Blocking, ObjectiveResultKind.Failed, 4);

            Assert.Equal(TerminalOutcome.Failed, decision.Proposal.Elected.Outcome);
            Assert.Equal(3, decision.SoftFailureCount);
        }

        [Fact]
        public void OnResult_CountsAnExactRetryOnce_WhenTheCommandIsAlreadyCompletedInTheView()
        {
            OutcomeCommandInputs counted = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Failed, 1),
                OutcomeValues.Command(100, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Failed, 2));

            EndingDecision firstDecision = Result(History(1), EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Failed, 4);
            EndingDecision retry = Result(counted, EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Failed, 4);

            Assert.Equal(2, firstDecision.SoftFailureCount);
            Assert.Equal(2, retry.SoftFailureCount);
            Assert.Equal(ContinuationKind.Continue, retry.Continuation);
        }

        [Fact]
        public void OnResult_RefusesRecordingClosed_ForANewResult_ButNotForAnExactRetry()
        {
            OutcomeCommandInputs fresh = History(0);
            OutcomeCommandInputs retried = OutcomeValues.Commands(OutcomeValues.Command(100, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Failed, 1));

            EndingDecision refused = outcomes.OnResult(OutcomeValues.EndingClosed(null), fresh, OutcomeValues.Admission(100, EffectiveClassification.ContinuationPermitted), OutcomeValues.Result(ObjectiveResultKind.Failed), OutcomeValues.Settings(4));
            EndingDecision retry = outcomes.OnResult(OutcomeValues.EndingClosed(null), retried, OutcomeValues.Admission(100, EffectiveClassification.ContinuationPermitted), OutcomeValues.Result(ObjectiveResultKind.Failed), OutcomeValues.Settings(4));

            Assert.Equal(EndingDecisionKind.Refused, refused.Kind);
            Assert.Equal(RefusalExplanation.RecordingClosed, refused.Refusal);
            Assert.NotEqual(EndingDecisionKind.Refused, retry.Kind);
            Assert.Equal(1, retry.SoftFailureCount);
        }

        [Fact]
        public void Election_StampsTheTerminalFromTheEnding_WithTheSuppliedObservationTime()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd, observedTick: 77);

            EndingDecision byLifecycle = outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(), end, GrantPurpose.Live);
            EndingDecision byResult = Result(History(0), EffectiveClassification.Blocking, ObjectiveResultKind.Failed, 4);

            TerminalSnapshot lifecycleTerminal = byLifecycle.Proposal.Elected;
            Assert.Equal("terminal-exec-1", lifecycleTerminal.Identity);
            Assert.Equal(11, lifecycleTerminal.Revision);
            Assert.Equal(77, lifecycleTerminal.Observed.ReceiptTick);
            TerminalSnapshot resultTerminal = byResult.Proposal.Elected;
            Assert.Equal("terminal-exec-1", resultTerminal.Identity);
            Assert.Equal(11, resultTerminal.Revision);
            Assert.Equal(6, resultTerminal.Observed.ReceiptTick);
        }

        [Fact]
        public void OnRecordingClosed_ProposesTheClosureAtTheNextRevision_OnlyAfterTheTerminal()
        {
            ObservationTime observed = OutcomeValues.Time(88);

            EndingDecision proposed = outcomes.OnRecordingClosed(OutcomeValues.Ending(OutcomeValues.Terminal(TerminalOutcome.Failed)), observed);
            EndingDecision beforeTerminal = outcomes.OnRecordingClosed(OutcomeValues.Ending(), observed);

            Assert.Equal(EndingDecisionKind.Proposed, proposed.Kind);
            Assert.Equal(11, proposed.Proposal.Closure.Revision);
            Assert.Equal(88, proposed.Proposal.Closure.Observed.ReceiptTick);
            Assert.Null(proposed.Proposal.Appended);
            Assert.Null(proposed.Proposal.Elected);
            Assert.Equal(EndingDecisionKind.Refused, beforeTerminal.Kind);
            Assert.Equal(RefusalExplanation.Invalid, beforeTerminal.Refusal);
        }

        [Fact]
        public void OnRecordingClosed_AnswersNoChange_WhenTheClosureIsAlreadyRecorded()
        {
            EndingDecision decision = outcomes.OnRecordingClosed(OutcomeValues.EndingClosed(OutcomeValues.Terminal(TerminalOutcome.Failed)), OutcomeValues.Time(99));

            Assert.Equal(EndingDecisionKind.NoChange, decision.Kind);
            Assert.Null(decision.Proposal);
        }

        [Fact]
        public void Operations_RefuseInvalid_WhenTheCompleteInputsAreUnestablished()
        {
            OutcomeEndingInputs missingEvents = new OutcomeEndingInputs("exec-1", 10, 4, default(ImmutableArray<LifecycleFact>), null, null);
            OutcomeCommandInputs missingCommands = new OutcomeCommandInputs(default(ImmutableArray<CommandOutcome>));
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            LiveTenureView tenure = OutcomeValues.Tenure(3, 4, GrantPurpose.Recovery);

            EndingDecision[] decisions =
            {
                outcomes.OnLifecycle(missingEvents, OutcomeValues.Commands(), end, GrantPurpose.Live),
                outcomes.OnLifecycle(OutcomeValues.Ending(), missingCommands, end, GrantPurpose.Live),
                outcomes.OnLiveAuthorityEnded(missingEvents, OutcomeValues.Commands(), tenure),
                outcomes.OnLiveAuthorityEnded(OutcomeValues.Ending(), missingCommands, tenure),
                outcomes.OnResult(OutcomeValues.Ending(), missingCommands, OutcomeValues.Admission(100, EffectiveClassification.Blocking), OutcomeValues.Result(ObjectiveResultKind.Failed), OutcomeValues.Settings(4)),
            };
            foreach (EndingDecision decision in decisions)
            {
                Assert.Equal(EndingDecisionKind.Refused, decision.Kind);
                Assert.Equal(RefusalExplanation.Invalid, decision.Refusal);
                Assert.Null(decision.Proposal);
            }
        }

        private static OutcomeCommandInputs HistoryOf(params ObjectiveResultKind[] priors)
        {
            CommandOutcome[] outcomes = new CommandOutcome[priors.Length + 1];
            for (int i = 0; i < priors.Length; i++)
            {
                outcomes[i] = OutcomeValues.Command(i + 1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, priors[i]);
            }
            outcomes[priors.Length] = OutcomeValues.Command(100, EffectiveClassification.ContinuationPermitted, CommandStage.Admitted);
            return OutcomeValues.Commands(outcomes);
        }

        [Fact]
        public void OnResult_CountsPriorVerificationWaitExpiriesInTheCumulativeCounter_WithFailuresAndSuccessesInterleaved()
        {
            OutcomeCommandInputs mixed = HistoryOf(ObjectiveResultKind.Failed, ObjectiveResultKind.WaitExpired, ObjectiveResultKind.Succeeded, ObjectiveResultKind.WaitExpired, ObjectiveResultKind.Failed);
            OutcomeCommandInputs expiriesOnly = HistoryOf(ObjectiveResultKind.WaitExpired, ObjectiveResultKind.WaitExpired, ObjectiveResultKind.WaitExpired, ObjectiveResultKind.WaitExpired);

            EndingDecision fifthFailed = Result(mixed, EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Failed, 4);
            EndingDecision fifthExpiry = Result(expiriesOnly, EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.WaitExpired, 4);
            EndingDecision fourthOfFour = Result(HistoryOf(ObjectiveResultKind.WaitExpired, ObjectiveResultKind.Failed, ObjectiveResultKind.WaitExpired), EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.WaitExpired, 4);

            Assert.Equal(ContinuationKind.Stop, fifthFailed.Continuation);
            Assert.Equal(TerminalOutcome.Failed, fifthFailed.Proposal.Elected.Outcome);
            Assert.Equal(5, fifthFailed.SoftFailureCount);
            Assert.Equal(TerminalOutcome.Failed, fifthExpiry.Proposal.Elected.Outcome);
            Assert.Equal(5, fifthExpiry.SoftFailureCount);
            Assert.Equal(ContinuationKind.Continue, fourthOfFour.Continuation);
            Assert.Equal(4, fourthOfFour.SoftFailureCount);
        }

        [Fact]
        public void OnResult_DoesNotAddANeutralWaitExpiryToFourEarlierMixedSoftFailures()
        {
            OutcomeCommandInputs four = HistoryOf(ObjectiveResultKind.Failed, ObjectiveResultKind.WaitExpired, ObjectiveResultKind.Failed, ObjectiveResultKind.WaitExpired);

            EndingDecision decision = Result(four, EffectiveClassification.Neutral, ObjectiveResultKind.WaitExpired, 4);

            Assert.Equal(ContinuationKind.Continue, decision.Continuation);
            Assert.Null(OutcomeValues.Elected(decision));
            Assert.Equal(4, decision.SoftFailureCount);
        }

        [Fact]
        public void OnLifecycle_AppendsLaterFacts_AfterCommandRecordingCloses()
        {
            LifecycleFact cleanup = OutcomeValues.Fact("cleanup-9", LifecycleFactKind.Cleanup, effect: ObservedEffect.Observed);
            LifecycleFact intervention = OutcomeValues.Fact("intervention-9", LifecycleFactKind.Intervention, effect: ObservedEffect.Unknown);
            LifecycleFact participant = OutcomeValues.Fact("participant-9", LifecycleFactKind.Participant, participant: new ParticipantIdentity(200, new DateTimeOffset(2026, 10, 24, 11, 0, 0, TimeSpan.Zero), "Chrome"));
            LifecycleFact loss = OutcomeValues.Fact("loss-9", LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost, BoundaryObservationKind.Disconnected, ObservedEffect.Unknown);
            LifecycleFact[] facts = { cleanup, intervention, participant, loss };
            foreach (LifecycleFact fact in facts)
            {
                AssertAppendedOnly(outcomes.OnLifecycle(OutcomeValues.EndingClosed(OutcomeValues.Terminal(TerminalOutcome.Failed)), OutcomeValues.Commands(), fact, GrantPurpose.Live), fact);
            }
            LifecycleFact[] nonElecting = { cleanup, intervention, participant };
            foreach (LifecycleFact fact in nonElecting)
            {
                AssertAppendedOnly(outcomes.OnLifecycle(OutcomeValues.EndingClosed(null), OutcomeValues.Commands(), fact, GrantPurpose.Live), fact);
            }
        }

        [Fact]
        public void OnLifecycle_AnswersNoChange_ForEqualContentAndConflict_WhenAnySingleFieldOfARecordedIdentityDiffers()
        {
            Dictionary<string, Action<FactSpec>> changes = new Dictionary<string, Action<FactSpec>>
            {
                { "Kind", s => s.Kind = LifecycleFactKind.Cleanup },
                { "Boundary", s => s.Boundary = BoundaryKind.PageLifecycle },
                { "Observation", s => s.Observation = BoundaryObservationKind.Ambiguous },
                { "Effect", s => s.Effect = ObservedEffect.Failed },
                { "Delivery", s => s.Delivery = TerminalDeliveryStanding.Delivered },
                { "ParticipantId", s => s.ParticipantId = "participant-2" },
                { "Participant missing", s => s.HasParticipant = false },
                { "Participant pid", s => s.Pid = 101 },
                { "Participant start time", s => s.Started = s.Started.AddSeconds(1) },
                { "Participant role", s => s.Role = "BrowserMember" },
                { "Command missing", s => s.HasCommand = false },
                { "Command execution", s => s.CommandExecution = "exec-2" },
                { "Command admission", s => s.CommandAdmission = "adm-2" },
                { "Command sequence", s => s.CommandSequence = 2 },
                { "Observed time", s => s.ObservedTick = 70 },
                { "Source time", s => { s.SourceKnown = true; s.SourceTick = 5; } },
                { "OwnClosureBegan time", s => { s.ClosureBeganKnown = true; s.ClosureBeganTick = 5; } },
                { "ClosureScope", s => s.Scope = OwnClosureScope.Execution },
                { "ClosureTarget missing", s => s.HasTarget = false },
                { "ClosureTarget id", s => s.TargetId = "session-2" },
                { "ClosureTarget occurrence", s => s.TargetOccurrence = 2 },
                { "Session missing", s => s.HasSession = false },
                { "Session id", s => s.SessionId = "session-4" },
                { "Session occurrence", s => s.SessionOccurrence = 3 },
                { "AuthorityEnd missing", s => s.HasEnd = false },
                { "AuthorityEnd original epoch", s => s.OriginalEpoch = 4 },
                { "AuthorityEnd superseding epoch", s => s.SupersedingEpoch = 6 },
            };
            OutcomeEndingInputs ending = OutcomeValues.Ending(null, new FactSpec().Build());

            FactSpec stamped = new FactSpec();
            stamped.Revision = 99;
            Assert.Equal(EndingDecisionKind.NoChange, outcomes.OnLifecycle(ending, OutcomeValues.Commands(), new FactSpec().Build(), GrantPurpose.Live).Kind);
            Assert.Equal(EndingDecisionKind.NoChange, outcomes.OnLifecycle(ending, OutcomeValues.Commands(), stamped.Build(), GrantPurpose.Live).Kind);
            foreach (KeyValuePair<string, Action<FactSpec>> change in changes)
            {
                FactSpec changed = new FactSpec();
                change.Value(changed);

                EndingDecision decision = outcomes.OnLifecycle(ending, OutcomeValues.Commands(), changed.Build(), GrantPurpose.Live);

                Assert.True(EndingDecisionKind.Refused == decision.Kind && RefusalExplanation.Conflict == decision.Refusal, change.Key + " differs, so the same Identity is a Conflict");
            }
        }

        [Fact]
        public void OnLifecycle_RecordsAParticipantOfTheSameProcessWithAnotherRole_UnderAnotherIdentity()
        {
            DateTimeOffset started = new DateTimeOffset(2026, 10, 24, 11, 0, 0, TimeSpan.Zero);
            LifecycleFact recorded = OutcomeValues.Fact("participant-1", LifecycleFactKind.Participant, participant: new ParticipantIdentity(100, started, "Chrome"));
            LifecycleFact otherRole = OutcomeValues.Fact("participant-2", LifecycleFactKind.Participant, participant: new ParticipantIdentity(100, started, "BrowserMember"));

            AssertAppendedOnly(outcomes.OnLifecycle(OutcomeValues.Ending(null, recorded), OutcomeValues.Commands(), otherRole, GrantPurpose.Live), otherRole);
        }

        [Fact]
        public void OnLifecycle_AnswersNoChange_ForAnExactRetryOfARecordedNormalEndOrDeadline_UnderARecoveryGrant()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            LifecycleFact deadline = OutcomeValues.Fact("deadline-1", LifecycleFactKind.Deadline);
            OutcomeEndingInputs ending = OutcomeValues.Ending(OutcomeValues.Terminal(TerminalOutcome.Failed), end, deadline);

            Assert.Equal(EndingDecisionKind.NoChange, outcomes.OnLifecycle(ending, OutcomeValues.Commands(), OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd), GrantPurpose.Recovery).Kind);
            Assert.Equal(EndingDecisionKind.NoChange, outcomes.OnLifecycle(ending, OutcomeValues.Commands(), OutcomeValues.Fact("deadline-1", LifecycleFactKind.Deadline), GrantPurpose.Recovery).Kind);
        }

        [Fact]
        public void NeutralFailedCommand_CountsAsAnObservedFailure_AtNormalEndAndAtRecovery()
        {
            OutcomeCommandInputs history = OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.Failed));
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), history, end, GrantPurpose.Live), TerminalOutcome.Failed, end);
            Assert.Equal(TerminalOutcome.Failed, outcomes.OnLiveAuthorityEnded(OutcomeValues.Ending(), history, OutcomeValues.Tenure(3, 4, GrantPurpose.Recovery)).Proposal.Elected.Outcome);
        }

        [Fact]
        public void Election_RecordsTheCommittedHighWaterAsAdmittedThroughSequence_InclusiveAndZeroWhenNone()
        {
            long[] marks = { 0, 1, 4, 10000 };
            foreach (long mark in marks)
            {
                OutcomeEndingInputs ending = new OutcomeEndingInputs("exec-1", 10, mark, ImmutableArray<LifecycleFact>.Empty, null, null);
                LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
                LifecycleFact deadline = OutcomeValues.Fact("deadline-1", LifecycleFactKind.Deadline);
                LifecycleFact loss = OutcomeValues.Fact("loss-1", LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost, BoundaryObservationKind.Disconnected, ObservedEffect.Unknown, command: new CommandReference("exec-1", "adm-1", 1));
                OutcomeCommandInputs lossHistory = OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Issued));
                EndingDecision[] elections =
                {
                    outcomes.OnLifecycle(ending, OutcomeValues.Commands(), end, GrantPurpose.Live),
                    outcomes.OnLifecycle(ending, OutcomeValues.Commands(), deadline, GrantPurpose.Live),
                    outcomes.OnLifecycle(ending, lossHistory, loss, GrantPurpose.Live),
                    outcomes.OnLiveAuthorityEnded(ending, OutcomeValues.Commands(), OutcomeValues.Tenure(3, 4, GrantPurpose.Recovery)),
                    outcomes.OnResult(ending, History(0), OutcomeValues.Admission(100, EffectiveClassification.Blocking), OutcomeValues.Result(ObjectiveResultKind.Failed), OutcomeValues.Settings(4)),
                };
                foreach (EndingDecision election in elections)
                {
                    Assert.Equal(mark, election.Proposal.Elected.AdmittedThroughSequence);
                }
            }
        }

        [Fact]
        public void Election_LeavesAFrozenTerminalUnmoved_WhenLaterCompletionsAndFactsArrive()
        {
            TerminalSnapshot frozen = OutcomeValues.Terminal(TerminalOutcome.Failed);
            OutcomeEndingInputs ending = OutcomeValues.Ending(frozen);
            LifecycleFact later = OutcomeValues.Fact("end-2", LifecycleFactKind.NormalEnd);

            EndingDecision completion = Result(History(0), EffectiveClassification.Blocking, ObjectiveResultKind.Failed, 4, frozen);
            EndingDecision lifecycle = outcomes.OnLifecycle(ending, OutcomeValues.Commands(), later, GrantPurpose.Live);
            EndingDecision lost = outcomes.OnLiveAuthorityEnded(ending, OutcomeValues.Commands(), OutcomeValues.Tenure(3, 4, GrantPurpose.Recovery));

            Assert.Null(OutcomeValues.Elected(completion));
            Assert.Null(OutcomeValues.Elected(lifecycle));
            Assert.Null(OutcomeValues.Elected(lost));
            Assert.Equal(4, frozen.AdmittedThroughSequence);
        }

        // [Constraint] ExecutionBinding declares ids that differ only in ASCII letter case to be one execution, so the
        //   terminal identity derived from it is the lower spelling and a fact naming the command under an alias id is
        //   the same fact; the admission id stays exact.
        [Fact]
        public void Election_NamesTheTerminalByTheLowerExecutionId_WhateverSpellingTheEndingCarries()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            foreach (string spelling in new[] { "exec-1", "EXEC-1", "Exec-1" })
            {
                OutcomeEndingInputs ending = new OutcomeEndingInputs(spelling, 10, 4, ImmutableArray<LifecycleFact>.Empty, null, null);

                Assert.Equal("terminal-exec-1", outcomes.OnLifecycle(ending, OutcomeValues.Commands(), end, GrantPurpose.Live).Proposal.Elected.Identity);
                Assert.Equal("terminal-exec-1", outcomes.OnResult(ending, History(0), OutcomeValues.Admission(100, EffectiveClassification.Blocking), OutcomeValues.Result(ObjectiveResultKind.Failed), OutcomeValues.Settings(4)).Proposal.Elected.Identity);
            }
        }

        [Fact]
        public void OnLifecycle_TreatsAFactNamingTheSameCommandUnderAnAliasExecutionIdAsEqual_AndOthersAsChanged()
        {
            OutcomeEndingInputs ending = OutcomeValues.Ending(null, new FactSpec().Build());
            FactSpec alias = new FactSpec();
            alias.CommandExecution = "EXEC-1";
            FactSpec otherExecution = new FactSpec();
            otherExecution.CommandExecution = "exec-2";
            FactSpec otherAdmission = new FactSpec();
            otherAdmission.CommandAdmission = "ADM-1";

            Assert.Equal(EndingDecisionKind.NoChange, outcomes.OnLifecycle(ending, OutcomeValues.Commands(), alias.Build(), GrantPurpose.Live).Kind);
            Assert.Equal(RefusalExplanation.Conflict, outcomes.OnLifecycle(ending, OutcomeValues.Commands(), otherExecution.Build(), GrantPurpose.Live).Refusal);
            Assert.Equal(RefusalExplanation.Conflict, outcomes.OnLifecycle(ending, OutcomeValues.Commands(), otherAdmission.Build(), GrantPurpose.Live).Refusal);
        }

        // [Constraint] the terminal identity folds exactly the ASCII capitals: the edge letters A and Z fold, and a
        //   non-ASCII letter such as the Kelvin sign or dotted capital I is left as it is.
        [Fact]
        public void Election_FoldsTheEdgeLettersAAndZ_AndLeavesOtherCharactersAlone()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            string[][] cases = { new[] { "AZ-1", "terminal-az-1" }, new[] { "aZ-Zz", "terminal-az-zz" }, new[] { "ZA.A_Z", "terminal-za.a_z" }, new[] { "x-\u212A", "terminal-x-\u212A" }, new[] { "x-\u0130", "terminal-x-\u0130" } };
            foreach (string[] c in cases)
            {
                OutcomeEndingInputs ending = new OutcomeEndingInputs(c[0], 10, 4, ImmutableArray<LifecycleFact>.Empty, null, null);
                Assert.Equal(c[1], outcomes.OnLifecycle(ending, OutcomeValues.Commands(), end, GrantPurpose.Live).Proposal.Elected.Identity);
            }
        }
    }
}
