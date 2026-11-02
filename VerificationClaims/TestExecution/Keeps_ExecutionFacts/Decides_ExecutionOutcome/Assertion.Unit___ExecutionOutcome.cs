//◆ Declares owed pure outcome precedence shared by live and recovered execution.
//◆ Best-known arts: decision-table testing; independent expected values.
//◇ Minimal sufficiency: One policy owner replaces duplicated live/recovery outcome classifiers.
using System;
using System.Collections.Immutable;
using Xunit;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Keeps_ExecutionFacts.Decides_ExecutionOutcome;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Decides_ExecutionOutcome
{
    public sealed class ExecutionOutcomeTest
    {
        private readonly IExecutionOutcomeRules _subject = UnitFactory.Create();

        //◆ The shared projection carries the accepted fact's own stage, classification, intent and uncertainty,
        //◆ and takes its observation from the result's observations when the fact completed with them.
        [Fact]
        public void ProjectAccepted_CarriesTheAcceptedFactsOwnStateAndResultObservations()
        {
            ObservedSession session = new ObservedSession("session-1", 2);
            CommandObservations observations = Observations(session, At(90));
            CommandFact fact = Accepted(CommandStage.Completed, EffectiveClassification.ContinuationPermitted,
                UncertaintyKind.None, new ObjectiveResult(ObjectiveResultKind.Failed, observations), null, At(10));

            OutcomeCommand projected = _subject.ProjectAccepted(fact);

            Assert.NotNull(projected);
            Assert.Equal("admission-1", projected.Command.AdmissionId);
            Assert.Equal(CommandIntent.EnterText, projected.Intent);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, projected.Classification);
            Assert.Equal(CommandStage.Completed, projected.Stage);
            Assert.Equal(ObjectiveResultKind.Failed, projected.Result);
            Assert.Equal(UncertaintyKind.None, projected.Uncertainty);
            //◆ The result's own session and observation time, not the admission's.
            Assert.Same(session, projected.Session);
            Assert.Equal(90L, projected.Observed.SourceTick);
        }

        //◆ An uncertain fact that completed no result is projected from its own retained observations.
        [Fact]
        public void ProjectAccepted_TakesAnUncertainFactsOwnRetainedObservations()
        {
            ObservedSession session = new ObservedSession("session-2", 1);
            CommandFact fact = Accepted(CommandStage.Issued, EffectiveClassification.Blocking,
                UncertaintyKind.DeliveryUnconfirmed, null, Observations(session, At(70)), At(10));

            OutcomeCommand projected = _subject.ProjectAccepted(fact);

            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, projected.Uncertainty);
            Assert.Null(projected.Result);
            Assert.Same(session, projected.Session);
            Assert.Equal(70L, projected.Observed.SourceTick);
        }

        //◆ An admitted fact has only its admission time: no session, no result and no substituted observation.
        [Fact]
        public void ProjectAccepted_UsesTheAdmissionTime_WhenNoObservationWasRecorded()
        {
            CommandFact fact = Accepted(CommandStage.Admitted, EffectiveClassification.ContinuationPermitted,
                UncertaintyKind.None, null, null, At(10));

            OutcomeCommand projected = _subject.ProjectAccepted(fact);

            Assert.Null(projected.Result);
            Assert.Null(projected.Session);
            Assert.Equal(10L, projected.Observed.SourceTick);
        }

        //◆ Nothing is projected where there is no accepted admission reference or authored meaning to project
        //◆ from: no intent, classification or time is invented for a fact that carries none.
        [Fact]
        public void ProjectAccepted_ProjectsNothing_WithoutAnAcceptedReferenceAndMeaning()
        {
            IExecutionOutcomeRules rules = _subject;
            Assert.Null(rules.ProjectAccepted(null));
            Assert.Null(rules.ProjectAccepted(new CommandFact(null, CommandStage.Admitted, null, null,
                UncertaintyKind.None, null, ContinuationKind.Continue, 0, 1)));
            Assert.Null(rules.ProjectAccepted(new CommandFact(
                new CommandAdmission(null, Meaning(), EffectiveClassification.ContinuationPermitted, At(10), 1),
                CommandStage.Admitted, null, null, UncertaintyKind.None, null, ContinuationKind.Continue, 0, 1)));
            Assert.Null(rules.ProjectAccepted(new CommandFact(
                new CommandAdmission(new CommandReference("exec-outcome-1", "admission-1", 1), null,
                    EffectiveClassification.ContinuationPermitted, At(10), 1),
                CommandStage.Admitted, null, null, UncertaintyKind.None, null, ContinuationKind.Continue, 0, 1)));
        }

        private static CommandFact Accepted(CommandStage stage, EffectiveClassification classification,
            UncertaintyKind uncertainty, ObjectiveResult result, CommandObservations observations,
            ObservationTime started)
        {
            return new CommandFact(
                new CommandAdmission(new CommandReference("exec-outcome-1", "admission-1", 1), Meaning(), classification, started, 1),
                stage, null, result, uncertainty, observations, ContinuationKind.Continue, 0, 1);
        }

        private static ProtectedCommandMeaning Meaning()
        {
            return new ProtectedCommandMeaning("authored-1", 14, CommandIntent.EnterText, "enter text", "target",
                "group-A", "session-1", "input-digest-9", WaitIntent.NotAWait, "LoginPage",
                ImmutableArray<string>.Empty, null, TimeSpan.FromSeconds(30), "authored", null);
        }

        private static CommandObservations Observations(ObservedSession session, ObservationTime observed)
        {
            return new CommandObservations(null, ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotApplicable,
                ImmutableArray<ResultPoll>.Empty, session, null, false, false, null, observed);
        }

        private static ObservationTime At(long tick)
        {
            DateTimeOffset epoch = new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);
            return new ObservationTime("Test", true, tick, tick, Disposition.Observed,
                epoch, epoch, TimeShape.Point, TimeSpan.Zero);
        }

        private static OutcomeCommand MakeCommand(string admissionId, EffectiveClassification classification,
            CommandStage stage, ObjectiveResultKind? result,
            UncertaintyKind uncertainty = UncertaintyKind.None, long sequence = 1, long tick = 1)
        {
            return new OutcomeCommand(
                new CommandReference("exec-1", admissionId, sequence),
                CommandIntent.VerifyProperty,
                classification,
                stage,
                result,
                uncertainty,
                new ObservedSession("session-1", 1),
                At(tick));
        }

        private static CommandOutcomeSummary MakeSummary(int softFailureCount = 0, bool supportedFailure = false,
            int unresolvedWithoutProviderLossCount = 0)
        {
            return new CommandOutcomeSummary(softFailureCount, supportedFailure, unresolvedWithoutProviderLossCount);
        }

        private static OutcomeFacts MakeFacts(CommandOutcomeSummary commands, OutcomeCommand priorCommand = null,
            OutcomeCommand sessionEndCommand = null, TerminalSnapshot acceptedTerminal = null,
            long admittedThroughSequence = 10, int softFailureMaximum = 4)
        {
            return new OutcomeFacts(commands, priorCommand, sessionEndCommand, acceptedTerminal,
                admittedThroughSequence, softFailureMaximum);
        }

        private static LifecycleFact MakeLifecycle(string identity, LifecycleFactKind kind, long tick = 1)
        {
            return new LifecycleFact(identity, kind, BoundaryKind.None, BoundaryObservationKind.None,
                ObservedEffect.None, TerminalDeliveryStanding.None, null, null, null, At(tick), At(tick), At(tick),
                OwnClosureScope.None, null, new ObservedSession("session-1", 1), 1);
        }

        private static TerminalSnapshot MakeAcceptedTerminal(TerminalOutcome outcome, long admittedThroughSequence,
            string factId, long tick = 1)
        {
            return new TerminalSnapshot("exec-1", outcome, admittedThroughSequence, 1, At(tick),
                new TerminalBasis(BasisKind.Lifecycle, factId));
        }

        //◆ Expected precedence comes from PRODUCT and literal input facts, never the rule under test.
        [Fact]
        public void Propose_PreservesAcceptedTerminalAcrossLaterNormalEndAndFailure()
        {
            TerminalSnapshot accepted = MakeAcceptedTerminal(TerminalOutcome.Succeeded, 5, "end-1");
            OutcomeFacts facts = MakeFacts(MakeSummary(), acceptedTerminal: accepted);

            ExecutionDecision afterLaterNormalEnd = _subject.Propose(facts, null,
                MakeLifecycle("end-2", LifecycleFactKind.NormalEnd, 9));
            Assert.Equal(TerminalOutcome.Succeeded, afterLaterNormalEnd.Terminal.Outcome);
            Assert.Equal(5, afterLaterNormalEnd.Terminal.AdmittedThroughSequence);
            Assert.Equal("end-1", afterLaterNormalEnd.Terminal.Basis.FactId);
            Assert.Equal(ContinuationKind.Stop, afterLaterNormalEnd.Continuation);

            //◆ Above the admitted frontier: a command that was never admitted when the terminal was decided
            //◆ is not a new counted command; the summary stays exactly as already accepted.
            OutcomeCommand neverAdmittedFailure = MakeCommand("late-cmd", EffectiveClassification.Blocking,
                CommandStage.Completed, ObjectiveResultKind.Failed, sequence: 99);
            ExecutionDecision afterNeverAdmittedFailure = _subject.Propose(facts, neverAdmittedFailure, null);
            Assert.Equal(TerminalOutcome.Succeeded, afterNeverAdmittedFailure.Terminal.Outcome);
            Assert.Equal("end-1", afterNeverAdmittedFailure.Terminal.Basis.FactId);
            Assert.Equal(0, afterNeverAdmittedFailure.NextCommands.SoftFailureCount);
            Assert.False(afterNeverAdmittedFailure.NextCommands.SupportedFailure);

            //◆ At and below the admitted frontier: an already-admitted command's real late-arriving result is
            //◆ an actual accepted transition and installs its soft/supported/unresolved contribution exactly
            //◆ once; the earlier terminal outcome/basis/observed/frontier stays immutable.
            TerminalSnapshot failedDeadline = MakeAcceptedTerminal(TerminalOutcome.Failed, 5, "deadline-1", tick: 20);
            foreach (long admittedSequence in new[] { 5L, 1L })
            {
                OutcomeCommand priorUncertain = MakeCommand("admitted-cmd", EffectiveClassification.ContinuationPermitted,
                    CommandStage.Uncertain, null, UncertaintyKind.DeliveryUnconfirmed, sequence: admittedSequence);
                OutcomeCommand confirmedFailure = MakeCommand("admitted-cmd", EffectiveClassification.ContinuationPermitted,
                    CommandStage.Completed, ObjectiveResultKind.Failed, sequence: admittedSequence);
                OutcomeFacts deadlineFacts = MakeFacts(MakeSummary(unresolvedWithoutProviderLossCount: 1),
                    priorCommand: priorUncertain, acceptedTerminal: failedDeadline);

                ExecutionDecision decision = _subject.Propose(deadlineFacts, confirmedFailure, null);

                Assert.Equal(TerminalOutcome.Failed, decision.Terminal.Outcome);
                Assert.Equal(5, decision.Terminal.AdmittedThroughSequence);
                Assert.Equal("deadline-1", decision.Terminal.Basis.FactId);
                Assert.Equal(20, decision.Terminal.Observed.SourceTick);
                Assert.Equal(ContinuationKind.Stop, decision.Continuation);
                Assert.Equal(1, decision.NextCommands.SoftFailureCount);
                Assert.True(decision.NextCommands.SupportedFailure);
                Assert.Equal(0, decision.NextCommands.UnresolvedWithoutProviderLossCount);
            }
        }

        //◆ NormalEnd distinguishes clean success, unresolved-command failure and required provider-loss interruption.
        //◆ Evidence status is not a pure input.
        [Fact]
        public void Propose_DistinguishesCleanIncompleteAndProviderLostNormalEnd()
        {
            LifecycleFact normalEnd = MakeLifecycle("end-1", LifecycleFactKind.NormalEnd);

            OutcomeCommand cleanPrior = MakeCommand("c1", EffectiveClassification.ContinuationPermitted,
                CommandStage.Completed, ObjectiveResultKind.Succeeded);
            OutcomeFacts cleanFacts = MakeFacts(MakeSummary(), priorCommand: cleanPrior);
            ExecutionDecision clean = _subject.Propose(cleanFacts, null, normalEnd);
            Assert.Equal(TerminalOutcome.Succeeded, clean.Terminal.Outcome);

            OutcomeCommand undelivered = MakeCommand("c2", EffectiveClassification.ContinuationPermitted,
                CommandStage.Uncertain, null, UncertaintyKind.DeliveryUnconfirmed);
            OutcomeFacts incompleteFacts = MakeFacts(MakeSummary(), priorCommand: undelivered);
            ExecutionDecision incomplete = _subject.Propose(incompleteFacts, null, normalEnd);
            Assert.Equal(TerminalOutcome.Failed, incomplete.Terminal.Outcome);

            OutcomeCommand providerLost = MakeCommand("c3", EffectiveClassification.ContinuationPermitted,
                CommandStage.Uncertain, null, UncertaintyKind.ProviderLost);
            OutcomeFacts providerLostFacts = MakeFacts(MakeSummary(), priorCommand: providerLost);
            ExecutionDecision interrupted = _subject.Propose(providerLostFacts, null, normalEnd);
            Assert.Equal(TerminalOutcome.Interrupted, interrupted.Terminal.Outcome);
        }

        //◆ An older distinct command's unresolved delivery/completion survives in the real folded aggregate
        //◆ across a later distinct command's own healthy first state; NormalEnd must fail from that aggregate
        //◆ alone even though the selected final probes are healthy, and succeed once that exact older
        //◆ command's own prior state resolves to Completed/Succeeded and removes its contribution.
        [Fact]
        public void Propose_AtNormalEndUsesAggregateUnresolvedCountNotJustFinalProbes()
        {
            foreach (UncertaintyKind unresolvedKind in
                new[] { UncertaintyKind.DeliveryUnconfirmed, UncertaintyKind.CompletionUnobserved })
            {
                OutcomeCommand olderUnknown = MakeCommand("older-unknown", EffectiveClassification.ContinuationPermitted,
                    CommandStage.Uncertain, null, unresolvedKind, sequence: 1);
                CommandOutcomeSummary afterOlderUnknown = _subject.ObserveAccepted(MakeSummary(), null, olderUnknown);
                Assert.Equal(1, afterOlderUnknown.UnresolvedWithoutProviderLossCount);

                OutcomeCommand laterHealthy = MakeCommand("later-healthy", EffectiveClassification.ContinuationPermitted,
                    CommandStage.Completed, ObjectiveResultKind.Succeeded, sequence: 2);
                CommandOutcomeSummary afterLaterHealthy = _subject.ObserveAccepted(afterOlderUnknown, null, laterHealthy);
                Assert.Equal(1, afterLaterHealthy.UnresolvedWithoutProviderLossCount);

                OutcomeFacts stillUnresolvedFacts = MakeFacts(afterLaterHealthy, priorCommand: laterHealthy,
                    sessionEndCommand: laterHealthy);
                ExecutionDecision stillUnresolved = _subject.Propose(stillUnresolvedFacts, null,
                    MakeLifecycle("end-1", LifecycleFactKind.NormalEnd));
                Assert.Equal(TerminalOutcome.Failed, stillUnresolved.Terminal.Outcome);

                OutcomeCommand olderResolved = MakeCommand("older-unknown", EffectiveClassification.ContinuationPermitted,
                    CommandStage.Completed, ObjectiveResultKind.Succeeded, sequence: 1);
                CommandOutcomeSummary afterOlderResolved = _subject.ObserveAccepted(afterLaterHealthy, olderUnknown,
                    olderResolved);
                Assert.Equal(0, afterOlderResolved.UnresolvedWithoutProviderLossCount);

                OutcomeFacts resolvedFacts = MakeFacts(afterOlderResolved, priorCommand: olderResolved,
                    sessionEndCommand: olderResolved);
                ExecutionDecision resolved = _subject.Propose(resolvedFacts, null,
                    MakeLifecycle("end-2", LifecycleFactKind.NormalEnd));
                Assert.Equal(TerminalOutcome.Succeeded, resolved.Terminal.Outcome);
            }
        }

        //◆ Assert continuation/count/terminal at zero/below/at/above the maximum, including uncertain facts.
        //◆ Neutral WaitExpired adds no soft failure; verification expiry follows its effective classification.
        [Fact]
        public void Propose_ReturnsContinuationSoftCountAndTerminalAtSoftMaximumBoundaries()
        {
            OutcomeCommand softFailure = MakeCommand("new-soft", EffectiveClassification.ContinuationPermitted,
                CommandStage.Completed, ObjectiveResultKind.Failed, sequence: 50);

            ExecutionDecision zeroMaximum = _subject.Propose(
                MakeFacts(MakeSummary(0), softFailureMaximum: 0), softFailure, null);
            Assert.Equal(ContinuationKind.Stop, zeroMaximum.Continuation);
            Assert.Equal(TerminalOutcome.Failed, zeroMaximum.Terminal.Outcome);

            ExecutionDecision belowMaximum = _subject.Propose(
                MakeFacts(MakeSummary(1), softFailureMaximum: 4), softFailure, null);
            Assert.Equal(ContinuationKind.Continue, belowMaximum.Continuation);
            Assert.Null(belowMaximum.Terminal);
            Assert.Equal(2, belowMaximum.NextCommands.SoftFailureCount);

            ExecutionDecision atMaximum = _subject.Propose(
                MakeFacts(MakeSummary(3), softFailureMaximum: 4), softFailure, null);
            Assert.Equal(ContinuationKind.Continue, atMaximum.Continuation);
            Assert.Null(atMaximum.Terminal);
            Assert.Equal(4, atMaximum.NextCommands.SoftFailureCount);

            ExecutionDecision aboveMaximum = _subject.Propose(
                MakeFacts(MakeSummary(4), softFailureMaximum: 4), softFailure, null);
            Assert.Equal(ContinuationKind.Stop, aboveMaximum.Continuation);
            Assert.Equal(TerminalOutcome.Failed, aboveMaximum.Terminal.Outcome);
            Assert.Equal(5, aboveMaximum.NextCommands.SoftFailureCount);

            OutcomeCommand neutralWaitExpired = MakeCommand("wait-neutral", EffectiveClassification.Neutral,
                CommandStage.Completed, ObjectiveResultKind.WaitExpired, sequence: 51);
            ExecutionDecision neutralAtMaximum = _subject.Propose(
                MakeFacts(MakeSummary(4), softFailureMaximum: 4), neutralWaitExpired, null);
            Assert.Equal(ContinuationKind.Continue, neutralAtMaximum.Continuation);
            Assert.Equal(4, neutralAtMaximum.NextCommands.SoftFailureCount);
            Assert.False(neutralAtMaximum.NextCommands.SupportedFailure);

            OutcomeCommand verificationWaitExpired = MakeCommand("wait-verification",
                EffectiveClassification.ContinuationPermitted, CommandStage.Completed,
                ObjectiveResultKind.WaitExpired, sequence: 52);
            ExecutionDecision verificationAtMaximum = _subject.Propose(
                MakeFacts(MakeSummary(4), softFailureMaximum: 4), verificationWaitExpired, null);
            Assert.Equal(ContinuationKind.Stop, verificationAtMaximum.Continuation);
            Assert.Equal(TerminalOutcome.Failed, verificationAtMaximum.Terminal.Outcome);

            OutcomeCommand stillUncertain = MakeCommand("still-uncertain", EffectiveClassification.ContinuationPermitted,
                CommandStage.Uncertain, null, UncertaintyKind.DeliveryUnconfirmed, sequence: 53);
            ExecutionDecision uncertainAtMaximum = _subject.Propose(
                MakeFacts(MakeSummary(4), softFailureMaximum: 4), stillUncertain, null);
            Assert.Equal(ContinuationKind.Continue, uncertainAtMaximum.Continuation);
            Assert.Equal(4, uncertainAtMaximum.NextCommands.SoftFailureCount);
        }

        //◆ Reads the already-folded Commands.SupportedFailure flag; it never reclassifies raw Uncertainty
        //◆ (ProviderLost, CompletionUnobserved or an unaffected probe) into a supported failure itself.
        [Fact]
        public void HasSupportedFailure_ReadsAlreadyFoldedSummaryWithoutReclassifyingUncertainty()
        {
            OutcomeCommand providerLost = MakeCommand("c1", EffectiveClassification.ContinuationPermitted,
                CommandStage.Uncertain, null, UncertaintyKind.ProviderLost);
            Assert.False(_subject.HasSupportedFailure(MakeFacts(MakeSummary(supportedFailure: false),
                priorCommand: providerLost)));

            OutcomeCommand completionUnobserved = MakeCommand("c2", EffectiveClassification.ContinuationPermitted,
                CommandStage.Uncertain, null, UncertaintyKind.CompletionUnobserved);
            Assert.False(_subject.HasSupportedFailure(MakeFacts(MakeSummary(supportedFailure: false),
                priorCommand: completionUnobserved)));

            OutcomeCommand clean = MakeCommand("c3", EffectiveClassification.ContinuationPermitted,
                CommandStage.Completed, ObjectiveResultKind.Succeeded);
            Assert.False(_subject.HasSupportedFailure(MakeFacts(MakeSummary(supportedFailure: false),
                priorCommand: clean, sessionEndCommand: clean)));

            Assert.True(_subject.HasSupportedFailure(MakeFacts(MakeSummary(supportedFailure: true),
                priorCommand: providerLost)));
        }

        //◆ LiveOwnershipEnded fails with a supported failure, otherwise interrupts; it never implies NormalEnd.
        [Fact]
        public void Propose_UsesSupportedFailureOrInterruptedAtLiveOwnershipEnded()
        {
            LifecycleFact liveOwnershipEnded = MakeLifecycle("loss-1", LifecycleFactKind.LiveOwnershipEnded);

            ExecutionDecision establishedFailure = _subject.Propose(MakeFacts(MakeSummary(supportedFailure: true)),
                null, liveOwnershipEnded);
            Assert.Equal(TerminalOutcome.Failed, establishedFailure.Terminal.Outcome);

            ExecutionDecision noOrdinaryOutcome = _subject.Propose(MakeFacts(MakeSummary(supportedFailure: false)),
                null, liveOwnershipEnded);
            Assert.Equal(TerminalOutcome.Interrupted, noOrdinaryOutcome.Terminal.Outcome);

            OutcomeCommand undelivered = MakeCommand("c1", EffectiveClassification.ContinuationPermitted,
                CommandStage.Uncertain, null, UncertaintyKind.DeliveryUnconfirmed);
            ExecutionDecision doesNotApplyNormalEndRule = _subject.Propose(
                MakeFacts(MakeSummary(supportedFailure: false), priorCommand: undelivered), null,
                liveOwnershipEnded);
            Assert.Equal(TerminalOutcome.Interrupted, doesNotApplyNormalEndRule.Terminal.Outcome);
        }

        //◆ The same supported command failure remains Failed through normal-end and recovery boundary causes.
        [Fact]
        public void Propose_KeepsSupportedFailureAcrossLiveAndRecoveryCauses()
        {
            OutcomeFacts facts = MakeFacts(MakeSummary(supportedFailure: true));

            ExecutionDecision live = _subject.Propose(facts, null,
                MakeLifecycle("end-1", LifecycleFactKind.NormalEnd));
            Assert.Equal(TerminalOutcome.Failed, live.Terminal.Outcome);

            ExecutionDecision recovery = _subject.Propose(facts, null,
                MakeLifecycle("loss-1", LifecycleFactKind.LiveOwnershipEnded));
            Assert.Equal(TerminalOutcome.Failed, recovery.Terminal.Outcome);
        }

        //◆ Pending cause is not accepted history yet; its decision must already include that same command.
        [Fact]
        public void Propose_AccountsForPendingCommandBeforeItsAtomicAppend()
        {
            //◆ PriorCommand is this exact pending command's own previous accepted state, or null for its
            //◆ first accepted state -- four earlier distinct commands already contributed the prior count 4.
            OutcomeFacts facts = MakeFacts(MakeSummary(softFailureCount: 4, supportedFailure: false),
                priorCommand: null, softFailureMaximum: 4);

            OutcomeCommand pendingFifthFailure = MakeCommand("c-new", EffectiveClassification.ContinuationPermitted,
                CommandStage.Completed, ObjectiveResultKind.Failed, sequence: 6);

            ExecutionDecision decision = _subject.Propose(facts, pendingFifthFailure, null);

            Assert.Equal(ContinuationKind.Stop, decision.Continuation);
            Assert.Equal(TerminalOutcome.Failed, decision.Terminal.Outcome);
            Assert.Equal(5, decision.NextCommands.SoftFailureCount);
            Assert.True(decision.NextCommands.SupportedFailure);
        }

        //◆ A pending cause is included before append; Deadline is Failed even with otherwise healthy facts.
        //◆ An already accepted terminal still wins.
        [Fact]
        public void Propose_AccountsForPendingLifecycleBeforeItsAtomicAppend()
        {
            OutcomeCommand healthy = MakeCommand("c1", EffectiveClassification.ContinuationPermitted,
                CommandStage.Completed, ObjectiveResultKind.Succeeded);
            OutcomeFacts healthyFacts = MakeFacts(MakeSummary(), priorCommand: healthy, sessionEndCommand: healthy);
            LifecycleFact deadline = MakeLifecycle("deadline-1", LifecycleFactKind.Deadline);

            ExecutionDecision fromHealthy = _subject.Propose(healthyFacts, null, deadline);
            Assert.Equal(TerminalOutcome.Failed, fromHealthy.Terminal.Outcome);

            TerminalSnapshot acceptedSucceeded = MakeAcceptedTerminal(TerminalOutcome.Succeeded, 7, "end-1");
            OutcomeFacts alreadyTerminalFacts = MakeFacts(MakeSummary(), acceptedTerminal: acceptedSucceeded);
            ExecutionDecision fromAlreadyTerminal = _subject.Propose(alreadyTerminalFacts, null, deadline);
            Assert.Equal(TerminalOutcome.Succeeded, fromAlreadyTerminal.Terminal.Outcome);
        }

        //◆ Fold real accepted transitions; an unchanged accepted state must not increment soft/failed totals again.
        [Fact]
        public void ObserveAccepted_DoesNotRecountUnchangedAcceptedState()
        {
            CommandOutcomeSummary prior = MakeSummary(softFailureCount: 2, supportedFailure: true);
            OutcomeCommand previous = MakeCommand("c1", EffectiveClassification.ContinuationPermitted,
                CommandStage.Completed, ObjectiveResultKind.Failed, sequence: 3);
            OutcomeCommand accepted = MakeCommand("c1", EffectiveClassification.ContinuationPermitted,
                CommandStage.Completed, ObjectiveResultKind.Failed, sequence: 3);

            CommandOutcomeSummary result = _subject.ObserveAccepted(prior, previous, accepted);

            Assert.Equal(2, result.SoftFailureCount);
            Assert.True(result.SupportedFailure);
            Assert.Equal(0, result.UnresolvedWithoutProviderLossCount);
        }

        //◆ A forward recovery fold produces the same constant summary without retaining command history payloads.
        [Fact]
        public void ObserveAccepted_FoldsRecoveryForwardIntoConstantSummary()
        {
            CommandOutcomeSummary afterFirstSuccess = _subject.ObserveAccepted(MakeSummary(), null,
                MakeCommand("c1", EffectiveClassification.ContinuationPermitted, CommandStage.Completed,
                    ObjectiveResultKind.Succeeded, sequence: 1));
            Assert.Equal(0, afterFirstSuccess.SoftFailureCount);
            Assert.False(afterFirstSuccess.SupportedFailure);

            CommandOutcomeSummary afterSoftFailure = _subject.ObserveAccepted(afterFirstSuccess, null,
                MakeCommand("c2", EffectiveClassification.ContinuationPermitted, CommandStage.Completed,
                    ObjectiveResultKind.Failed, sequence: 2));
            Assert.Equal(1, afterSoftFailure.SoftFailureCount);
            Assert.True(afterSoftFailure.SupportedFailure);

            CommandOutcomeSummary afterBlockingFailure = _subject.ObserveAccepted(afterSoftFailure, null,
                MakeCommand("c3", EffectiveClassification.Blocking, CommandStage.Completed,
                    ObjectiveResultKind.Failed, sequence: 3));

            Assert.Equal(1, afterBlockingFailure.SoftFailureCount);
            Assert.True(afterBlockingFailure.SupportedFailure);
            Assert.Equal(0, afterBlockingFailure.UnresolvedWithoutProviderLossCount);

            //◆ Five distinct, equally-shaped commands each use null (their own first accepted state), never a
            //◆ different command's state; the forward fold counts every one and crosses the default maximum
            //◆ on the fifth instead of coincidentally collapsing same-shaped but unrelated failures.
            CommandOutcomeSummary distinctForwardFold = MakeSummary();
            for (int index = 1; index <= 5; index++)
            {
                distinctForwardFold = _subject.ObserveAccepted(distinctForwardFold, null,
                    MakeCommand("distinct-" + index, EffectiveClassification.ContinuationPermitted,
                        CommandStage.Completed, ObjectiveResultKind.Failed, sequence: index));
                Assert.Equal(index, distinctForwardFold.SoftFailureCount);
            }
            Assert.True(distinctForwardFold.SupportedFailure);
            Assert.Equal(5, distinctForwardFold.SoftFailureCount);
        }
    }
}


