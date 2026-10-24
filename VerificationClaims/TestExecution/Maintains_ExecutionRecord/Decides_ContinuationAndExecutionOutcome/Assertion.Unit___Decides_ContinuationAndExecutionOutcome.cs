// ◆ Unit cases for classification, soft-failure continuation and terminal election over closed values: normal end,
//   deadline, lost live authority and the one-terminal rule. OnRecordingClosed is owed.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    // [Constraint] Owed: OnRecordingClosed; the SoftFailureCount value; the Neutral-failure and Admitted-at-normal-end
    //   rows; Classification of viewport and timeout settings; Recovery-purpose and required-boundary election.
    //   Expectations come from the contract Constraints and PRODUCT REQ-019/020/021/023/042/047. Not asserted: terminal
    //   CommandCut and identity, revision stamps, the Continuation after an existing terminal, and recovery over an
    //   Issued or Uncertain command. No store, gate, clock or ambient service.
    public sealed class Decides_ContinuationAndExecutionOutcomeUnitTest
    {
        private readonly IClassification classification = new Classification();
        private readonly IOutcomeRules outcomes = new TerminalElection();

        private static void AssertElected(EndingDecision decision, TerminalOutcome outcome, LifecycleFact basis)
        {
            Assert.Equal(EndingDecisionKind.Proposed, decision.Kind);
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
        public void Classify_ReturnsBlocking_ForSessionAndHardActionOperations()
        {
            CommandIntent[] blocking = { CommandIntent.EstablishSession, CommandIntent.EndSession, CommandIntent.Navigate, CommandIntent.ActivateTarget, CommandIntent.EnterText, CommandIntent.SelectOption };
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
            CommandOutcomeView[] histories =
            {
                OutcomeValues.Commands(),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed)),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Unobservable)),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Issued)),
            };
            foreach (CommandOutcomeView history in histories)
            {
                EndingDecision decision = outcomes.OnLifecycle(OutcomeValues.Ending(), history, deadline, GrantPurpose.Live);

                AssertElected(decision, TerminalOutcome.Failed, deadline);
            }
        }

        [Fact]
        public void OnLifecycle_ElectsSucceeded_WhenNormalEndFindsEveryCommandSucceeded()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            CommandOutcomeView history = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed),
                OutcomeValues.Command(2, EffectiveClassification.ContinuationPermitted, CommandStage.Completed));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), history, end, GrantPurpose.Live), TerminalOutcome.Succeeded, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), OutcomeValues.Commands(), end, GrantPurpose.Live), TerminalOutcome.Succeeded, end);
        }

        [Fact]
        public void OnLifecycle_ElectsFailed_WhenNormalEndFindsAContinuedSoftFailure()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            CommandOutcomeView history = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Failed, 1),
                OutcomeValues.Command(2, EffectiveClassification.Blocking, CommandStage.Completed));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), history, end, GrantPurpose.Live), TerminalOutcome.Failed, end);
        }

        [Fact]
        public void OnLifecycle_ElectsFailed_WhenNormalEndFindsAnIssuedCommandWithoutAnEstablishedResult()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            CommandOutcomeView issued = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed),
                OutcomeValues.Command(2, EffectiveClassification.ContinuationPermitted, CommandStage.Issued));
            CommandOutcomeView uncertain = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Uncertain));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), issued, end, GrantPurpose.Live), TerminalOutcome.Failed, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), uncertain, end, GrantPurpose.Live), TerminalOutcome.Failed, end);
        }

        [Fact]
        public void OnLifecycle_ElectsInterrupted_WhenNormalEndFindsOnlyALostRequiredObservation()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            CommandOutcomeView history = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed),
                OutcomeValues.Command(2, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Unobservable));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), history, end, GrantPurpose.Live), TerminalOutcome.Interrupted, end);
        }

        [Fact]
        public void OnLifecycle_KeepsFailedPrecedence_WhenALostObservationAccompaniesAnObservedMismatch()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            CommandOutcomeView history = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Unobservable),
                OutcomeValues.Command(2, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Failed, 1));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), history, end, GrantPurpose.Live), TerminalOutcome.Failed, end);
        }

        [Fact]
        public void OnLifecycle_CountsAWaitExpiryAsFailure_ExceptForANeutralStandaloneWait()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            CommandOutcomeView neutral = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.WaitExpired));
            CommandOutcomeView verification = OutcomeValues.Commands(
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
            CommandOutcomeView history = OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed));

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
            EndingView ending = OutcomeValues.Ending(null, recorded);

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
            EndingView ending = OutcomeValues.Ending(null, observedOnce, failed);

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
            EndingView ending = OutcomeValues.Ending(null, recorded);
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
            CommandOutcomeView[] histories =
            {
                OutcomeValues.Commands(),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed)),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.WaitExpired)),
                OutcomeValues.Commands(OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Unobservable)),
            };
            foreach (CommandOutcomeView history in histories)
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
        private static CommandOutcomeView History(int priorSoftFailures, bool interleaveSuccess = false)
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

        private EndingDecision Result(CommandOutcomeView history, EffectiveClassification classification, ObjectiveResultKind kind, int softMaximum, TerminalSnapshot terminal = null)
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
            }

            EndingDecision fifth = Result(History(4), EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Failed, 4);

            Assert.Equal(ContinuationKind.Stop, fifth.Continuation);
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
            CommandOutcomeView history = OutcomeValues.Commands(expired);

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
            Assert.Null(OutcomeValues.Elected(soft));
        }

        [Fact]
        public void OnLifecycle_ElectsSucceeded_WhenOnlyANeutralStandaloneWaitLostItsObservation()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            CommandOutcomeView alone = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.Unobservable));
            CommandOutcomeView withSuccess = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.Blocking, CommandStage.Completed),
                OutcomeValues.Command(2, EffectiveClassification.Neutral, CommandStage.Completed, ObjectiveResultKind.Unobservable));

            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), alone, end, GrantPurpose.Live), TerminalOutcome.Succeeded, end);
            AssertElected(outcomes.OnLifecycle(OutcomeValues.Ending(), withSuccess, end, GrantPurpose.Live), TerminalOutcome.Succeeded, end);
        }

        [Fact]
        public void OnLifecycle_ElectsInterrupted_WhenAVerificationWaitLostItsObservation_ButNotItsNeutralCounterpart()
        {
            LifecycleFact end = OutcomeValues.Fact("end-1", LifecycleFactKind.NormalEnd);
            CommandOutcomeView verification = OutcomeValues.Commands(
                OutcomeValues.Command(1, EffectiveClassification.ContinuationPermitted, CommandStage.Completed, ObjectiveResultKind.Unobservable));
            CommandOutcomeView both = OutcomeValues.Commands(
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
    }
}
