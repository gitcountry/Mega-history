// ◆ Unit cases for the command-stage decisions over closed values: closure, retry, binding and uncertainty. Fresh
//   admission is owed.
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    // [Constraint] Owed: Admit of a fresh command (sequence, identity, cut, bound) and a retry of Admit by meaning.
    //   Expectations come from the ICommandRules Constraints and PRODUCT REQ-021/036/042. Refusal words other than
    //   RecordingClosed and OperationMismatch, the admission identity and revision values, and the outcome of a later
    //   different result on an established command are deliberately not asserted. No store, gate, clock or ambient
    //   service.
    public sealed class Decides_CommandTransitionsUnitTest
    {
        private readonly ICommandRules rules = new CommandStages();

        private static void AssertRefused(CommandDecision decision, RefusalExplanation why)
        {
            Assert.Equal(DecisionKind.Refused, decision.Kind);
            Assert.Equal(why, decision.Refusal);
            Assert.Null(decision.Proposal);
            Assert.Null(decision.Existing);
        }

        private static void AssertNoChange(CommandDecision decision, CommandFact existing)
        {
            Assert.Equal(DecisionKind.NoChange, decision.Kind);
            Assert.Same(existing, decision.Existing);
            Assert.Null(decision.Proposal);
        }

        [Fact]
        public void Admit_RefusesRecordingClosed_WhenTheRecordingIsClosed()
        {
            CommandFact fact = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);

            CommandDecision decision = rules.Admit(CommandValues.View(fact, recordingClosed: true), CommandValues.OpenCut(),
                CommandValues.Meaning(CommandIntent.Navigate), EffectiveClassification.Blocking, CommandValues.Time(2));

            AssertRefused(decision, RefusalExplanation.RecordingClosed);
        }

        [Fact]
        public void Issue_RefusesRecordingClosed_WhereAnOpenRecordingProposesTheSameIssue()
        {
            CommandFact fact = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            OperationBinding actual = CommandValues.Binding(CommandIntent.Navigate);

            CommandDecision open = rules.Issue(CommandValues.View(fact), CommandValues.OpenCut(), CommandValues.Reference(), CommandValues.Attempt, EffectReason.First, null, actual);
            CommandDecision closed = rules.Issue(CommandValues.View(fact, recordingClosed: true), CommandValues.OpenCut(), CommandValues.Reference(), CommandValues.Attempt, EffectReason.First, null, actual);

            Assert.Equal(DecisionKind.Proposed, open.Kind);
            AssertRefused(closed, RefusalExplanation.RecordingClosed);
        }

        [Fact]
        public void Complete_RefusesRecordingClosed_WhereAnOpenRecordingProposesTheSameResult()
        {
            CommandFact fact = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);
            ObjectiveResult result = CommandValues.Result(ObjectiveResultKind.Succeeded);

            CommandDecision open = rules.Complete(CommandValues.View(fact), CommandValues.Reference(), CommandValues.Attempt, result);
            CommandDecision closed = rules.Complete(CommandValues.View(fact, recordingClosed: true), CommandValues.Reference(), CommandValues.Attempt, result);

            Assert.Equal(DecisionKind.Proposed, open.Kind);
            AssertRefused(closed, RefusalExplanation.RecordingClosed);
        }

        [Fact]
        public void MarkUncertain_RefusesRecordingClosed_WhereAnOpenRecordingProposesTheSameUncertainty()
        {
            CommandFact fact = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);

            CommandDecision open = rules.MarkUncertain(CommandValues.View(fact), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.DeliveryUnconfirmed);
            CommandDecision closed = rules.MarkUncertain(CommandValues.View(fact, recordingClosed: true), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.DeliveryUnconfirmed);

            Assert.Equal(DecisionKind.Proposed, open.Kind);
            AssertRefused(closed, RefusalExplanation.RecordingClosed);
        }

        [Fact]
        public void Operations_AnswerNoChangeWithTheExistingFact_ForAnExactRetryAfterRecordingClosed()
        {
            ObjectiveResult first = CommandValues.Result(ObjectiveResultKind.Succeeded);
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, first);
            CommandFact uncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.CompletionUnobserved);
            CommandsView closedCompleted = CommandValues.View(completed, recordingClosed: true);
            CommandsView closedUncertain = CommandValues.View(uncertain, recordingClosed: true);

            AssertNoChange(rules.Complete(closedCompleted, CommandValues.Reference(), CommandValues.Attempt, first), completed);
            AssertNoChange(rules.MarkUncertain(closedUncertain, CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved), uncertain);
            AssertNoChange(rules.Issue(closedCompleted, CommandValues.OpenCut(), CommandValues.Reference(), CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate)), completed);
        }

        [Fact]
        public void Issue_ProposesIssued_ForAFreshAttemptWithMatchingBinding()
        {
            CommandFact admitted = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);

            CommandDecision decision = rules.Issue(CommandValues.View(admitted), CommandValues.OpenCut(), CommandValues.Reference(),
                CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate));

            Assert.Equal(DecisionKind.Proposed, decision.Kind);
            Assert.Equal(RefusalExplanation.None, decision.Refusal);
            CommandFact issued = decision.Proposal.Replacement;
            Assert.Equal(CommandStage.Issued, issued.Stage);
            Assert.Equal("attempt-1", issued.Issuance.AttemptId);
            Assert.Equal(EffectReason.First, issued.Issuance.Reason);
            Assert.Same(admitted.Admission, issued.Admission);
            Assert.Null(issued.Result);
            Assert.Equal(7, decision.Proposal.NewHighWater);
        }

        [Fact]
        public void Issue_RefusesOperationMismatch_WhenTheActualIntentDiffers()
        {
            CommandFact admitted = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);

            CommandDecision decision = rules.Issue(CommandValues.View(admitted), CommandValues.OpenCut(), CommandValues.Reference(),
                CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.ActivateTarget));

            AssertRefused(decision, RefusalExplanation.OperationMismatch);
        }

        [Fact]
        public void Issue_RefusesOperationMismatch_WhenTheActualSessionDiffers()
        {
            CommandFact admitted = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);

            CommandDecision decision = rules.Issue(CommandValues.View(admitted), CommandValues.OpenCut(), CommandValues.Reference(),
                CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate, session: "session-2"));

            AssertRefused(decision, RefusalExplanation.OperationMismatch);
        }

        [Fact]
        public void Issue_RefusesOperationMismatch_WhenTheActualAuthoredTargetDiffers()
        {
            CommandFact admitted = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);

            CommandDecision decision = rules.Issue(CommandValues.View(admitted), CommandValues.OpenCut(), CommandValues.Reference(),
                CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate, target: "target-2"));

            AssertRefused(decision, RefusalExplanation.OperationMismatch);
        }

        [Fact]
        public void Issue_RefusesOperationMismatch_WhenTheActualProtectedInputDigestDiffers()
        {
            CommandFact admitted = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);

            CommandDecision decision = rules.Issue(CommandValues.View(admitted), CommandValues.OpenCut(), CommandValues.Reference(),
                CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate, digest: "digest-2"));

            AssertRefused(decision, RefusalExplanation.OperationMismatch);
        }

        [Fact]
        public void Issue_ProposesARepeatAttempt_OnlyWithARecordedJustification()
        {
            CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, "attempt-1");
            OperationBinding actual = CommandValues.Binding(CommandIntent.Navigate);

            CommandDecision proven = rules.Issue(CommandValues.View(issued), CommandValues.OpenCut(), CommandValues.Reference(), "attempt-2", EffectReason.ProvenIdempotent, "navigation to a fixed address is idempotent", actual);
            CommandDecision conclusive = rules.Issue(CommandValues.View(issued), CommandValues.OpenCut(), CommandValues.Reference(), "attempt-2", EffectReason.ConclusiveBeforeEffect, "refused before any effect", actual);
            CommandDecision unjustifiedNull = rules.Issue(CommandValues.View(issued), CommandValues.OpenCut(), CommandValues.Reference(), "attempt-2", EffectReason.ProvenIdempotent, null, actual);
            CommandDecision unjustifiedEmpty = rules.Issue(CommandValues.View(issued), CommandValues.OpenCut(), CommandValues.Reference(), "attempt-2", EffectReason.ConclusiveBeforeEffect, "", actual);

            Assert.Equal(DecisionKind.Proposed, proven.Kind);
            Assert.Equal("attempt-2", proven.Proposal.Replacement.Issuance.AttemptId);
            Assert.Equal(EffectReason.ProvenIdempotent, proven.Proposal.Replacement.Issuance.Reason);
            Assert.Equal("navigation to a fixed address is idempotent", proven.Proposal.Replacement.Issuance.Justification);
            Assert.Equal(DecisionKind.Proposed, conclusive.Kind);
            Assert.Equal(EffectReason.ConclusiveBeforeEffect, conclusive.Proposal.Replacement.Issuance.Reason);
            Assert.NotEqual(DecisionKind.Proposed, unjustifiedNull.Kind);
            Assert.Null(unjustifiedNull.Proposal);
            Assert.NotEqual(DecisionKind.Proposed, unjustifiedEmpty.Kind);
            Assert.Null(unjustifiedEmpty.Proposal);
        }

        [Fact]
        public void Issue_AnswersNoChangeWithTheExistingFact_ForAnExactRetryOfAnEstablishedResult()
        {
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));

            CommandDecision decision = rules.Issue(CommandValues.View(completed), CommandValues.OpenCut(), CommandValues.Reference(),
                CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate));

            AssertNoChange(decision, completed);
        }

        [Fact]
        public void Issue_NeverReissues_AfterAnEstablishedUncertainty_EvenWithAJustification()
        {
            CommandFact uncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.DeliveryUnconfirmed);

            CommandDecision same = rules.Issue(CommandValues.View(uncertain), CommandValues.OpenCut(), CommandValues.Reference(),
                CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate));
            CommandDecision justified = rules.Issue(CommandValues.View(uncertain), CommandValues.OpenCut(), CommandValues.Reference(),
                "attempt-2", EffectReason.ProvenIdempotent, "idempotent by construction", CommandValues.Binding(CommandIntent.Navigate));

            AssertNoChange(same, uncertain);
            Assert.NotEqual(DecisionKind.Proposed, justified.Kind);
            Assert.Null(justified.Proposal);
        }

        [Fact]
        public void Issue_NeverRepeatsASameAttempt_ThatIsAlreadyIssued()
        {
            CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);

            CommandDecision decision = rules.Issue(CommandValues.View(issued), CommandValues.OpenCut(), CommandValues.Reference(),
                CommandValues.Attempt, EffectReason.ProvenIdempotent, "justified but the same attempt", CommandValues.Binding(CommandIntent.Navigate));

            Assert.NotEqual(DecisionKind.Proposed, decision.Kind);
            Assert.Null(decision.Proposal);
        }

        [Fact]
        public void Complete_ProposesCompleted_KeepingIssuanceContinuationAndCount()
        {
            CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);
            ObjectiveResult result = CommandValues.Result(ObjectiveResultKind.Failed);

            CommandDecision decision = rules.Complete(CommandValues.View(issued), CommandValues.Reference(), CommandValues.Attempt, result);

            Assert.Equal(DecisionKind.Proposed, decision.Kind);
            CommandFact completed = decision.Proposal.Replacement;
            Assert.Equal(CommandStage.Completed, completed.Stage);
            Assert.Same(result, completed.Result);
            Assert.Same(issued.Issuance, completed.Issuance);
            Assert.Same(issued.Admission, completed.Admission);
            Assert.Equal(ContinuationKind.Stop, completed.Continuation);
            Assert.Equal(3, completed.SoftFailureCount);
            Assert.Equal(7, decision.Proposal.NewHighWater);
        }

        [Fact]
        public void Complete_AnswersNoChangeWithTheExistingFact_ForAnExactRetryOfTheEstablishedResult()
        {
            ObjectiveResult first = CommandValues.Result(ObjectiveResultKind.Succeeded);
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, first);

            CommandDecision decision = rules.Complete(CommandValues.View(completed), CommandValues.Reference(), CommandValues.Attempt, first);

            AssertNoChange(decision, completed);
            Assert.Same(first, decision.Existing.Result);
        }

        [Fact]
        public void Complete_DoesNotReplaceAnEstablishedResult_WhenADifferentResultArrives()
        {
            ObjectiveResult first = CommandValues.Result(ObjectiveResultKind.Succeeded);
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, first);

            CommandDecision decision = rules.Complete(CommandValues.View(completed), CommandValues.Reference(), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Failed));

            Assert.NotEqual(DecisionKind.Proposed, decision.Kind);
            Assert.Null(decision.Proposal);
        }

        [Fact]
        public void Complete_ProposesCompletedWithNoIssuance_ForIntentsThatNeedNoProviderEffect()
        {
            CommandIntent[] noEffect = { CommandIntent.SetOperationTimeout, CommandIntent.ResetOperationTimeout, CommandIntent.VerifyProperty, CommandIntent.VerifyCollection, CommandIntent.WaitCondition };
            foreach (CommandIntent intent in noEffect)
            {
                CommandFact admitted = CommandValues.Fact(intent, CommandStage.Admitted);

                CommandDecision decision = rules.Complete(CommandValues.View(admitted), CommandValues.Reference(), null, CommandValues.Result(ObjectiveResultKind.Succeeded));

                Assert.True(DecisionKind.Proposed == decision.Kind, intent + " completes without issuance");
                Assert.Equal(CommandStage.Completed, decision.Proposal.Replacement.Stage);
                Assert.Null(decision.Proposal.Replacement.Issuance);
            }
        }

        [Fact]
        public void Complete_DoesNotComplete_AnEffectCommandThatWasNeverIssued()
        {
            CommandIntent[] effect = { CommandIntent.EstablishSession, CommandIntent.EndSession, CommandIntent.Navigate, CommandIntent.ConfigureViewport, CommandIntent.ActivateTarget, CommandIntent.EnterText, CommandIntent.SelectOption };
            foreach (CommandIntent intent in effect)
            {
                CommandFact admitted = CommandValues.Fact(intent, CommandStage.Admitted);

                CommandDecision decision = rules.Complete(CommandValues.View(admitted), CommandValues.Reference(), null, CommandValues.Result(ObjectiveResultKind.Succeeded));

                Assert.True(DecisionKind.Proposed != decision.Kind, intent + " has no issuance to complete");
                Assert.Null(decision.Proposal);
            }
        }

        [Fact]
        public void MarkUncertain_ProposesTheTypedUncertainty_OfAnIssuedAttempt()
        {
            UncertaintyKind[] kinds = { UncertaintyKind.DeliveryUnconfirmed, UncertaintyKind.CompletionUnobserved, UncertaintyKind.ProviderLost };
            foreach (UncertaintyKind kind in kinds)
            {
                CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);

                CommandDecision decision = rules.MarkUncertain(CommandValues.View(issued), CommandValues.Reference(), CommandValues.Attempt, kind);

                Assert.Equal(DecisionKind.Proposed, decision.Kind);
                Assert.Equal(CommandStage.Uncertain, decision.Proposal.Replacement.Stage);
                Assert.Equal(kind, decision.Proposal.Replacement.Uncertainty);
                Assert.Same(issued.Issuance, decision.Proposal.Replacement.Issuance);
                Assert.Null(decision.Proposal.Replacement.Result);
            }
        }

        [Fact]
        public void MarkUncertain_AnswersNoChangeWithTheExistingFact_ForAnExactRetryOfTheEstablishedUncertainty()
        {
            CommandFact uncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.ProviderLost);

            AssertNoChange(rules.MarkUncertain(CommandValues.View(uncertain), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.ProviderLost), uncertain);
        }

        [Fact]
        public void MarkUncertain_NeverTurnsAnEstablishedResultIntoUncertainty()
        {
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));

            CommandDecision decision = rules.MarkUncertain(CommandValues.View(completed), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.DeliveryUnconfirmed);

            Assert.NotEqual(DecisionKind.Proposed, decision.Kind);
            Assert.Null(decision.Proposal);
        }

        [Fact]
        public void Issue_NeverIssues_ForIntentsThatNeedNoProviderEffect()
        {
            CommandIntent[] noEffect = { CommandIntent.SetOperationTimeout, CommandIntent.ResetOperationTimeout, CommandIntent.VerifyProperty, CommandIntent.VerifyCollection, CommandIntent.WaitCondition };
            foreach (CommandIntent intent in noEffect)
            {
                CommandFact admitted = CommandValues.Fact(intent, CommandStage.Admitted);

                CommandDecision decision = rules.Issue(CommandValues.View(admitted), CommandValues.OpenCut(), CommandValues.Reference(),
                    CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(intent));

                Assert.True(DecisionKind.Proposed != decision.Kind, intent + " needs no provider effect, so it is never issued");
                Assert.Null(decision.Proposal);
            }
        }

        [Fact]
        public void Operations_RefuseRecordingClosed_ForACommandTheRecordNeverAdmitted()
        {
            CommandFact known = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);
            CommandsView closed = CommandValues.View(known, recordingClosed: true);
            CommandReference unknown = new CommandReference(CommandValues.ExecutionId, "adm-99", 99);
            CommandReference foreign = new CommandReference("exec-2", CommandValues.AdmissionId, 7);
            CommandReference[] references = { unknown, foreign };
            foreach (CommandReference reference in references)
            {
                AssertRefused(rules.Issue(closed, CommandValues.OpenCut(), reference, CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate)), RefusalExplanation.RecordingClosed);
                AssertRefused(rules.Complete(closed, reference, CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded)), RefusalExplanation.RecordingClosed);
                AssertRefused(rules.MarkUncertain(closed, reference, CommandValues.Attempt, UncertaintyKind.DeliveryUnconfirmed), RefusalExplanation.RecordingClosed);
            }
        }

        [Fact]
        public void Issue_DoesNotProposeARepeatAttempt_WhoseReasonIsNeitherIdempotentNorConclusivelyBeforeEffect()
        {
            CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, "attempt-1");

            CommandDecision decision = rules.Issue(CommandValues.View(issued), CommandValues.OpenCut(), CommandValues.Reference(),
                "attempt-2", EffectReason.First, "a justification text alone does not make a repeat safe", CommandValues.Binding(CommandIntent.Navigate));

            Assert.NotEqual(DecisionKind.Proposed, decision.Kind);
            Assert.Null(decision.Proposal);
        }
    }
}
