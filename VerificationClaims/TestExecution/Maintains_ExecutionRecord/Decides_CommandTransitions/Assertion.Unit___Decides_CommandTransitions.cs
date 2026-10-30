// ◆ Unit cases for the command-stage decisions over closed values: admission, closure, retry, binding, result and
//   uncertainty.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    // [Constraint] Expectations come from the ICommandRules Constraints and PRODUCT REQ-021/036/042. A refusal word is
    //   asserted only where those Constraints state it; otherwise only Kind Refused is asserted. The proposed
    //   revision (view revision + 1) pins implemented behaviour that is not contractual: the history writer stamps
    //   the committed revision. No store, gate, clock or ambient service.
    public sealed class Decides_CommandTransitionsUnitTest
    {
        private readonly ICommandRules rules = new CommandStages();

        [Fact]
        public void Admit_RequiresAnExplicitSelector_AndDoesNotTreatHistoricalUnknownAsNone()
        {
            ProtectedCommandMeaning none = CommandValues.Meaning(CommandIntent.Navigate);
            ProtectedCommandMeaning unknown = Selecting(none, null);
            var empty = new CommandsView(CommandValues.ExecutionId, 0, true, 0, 0, 100, false, 0, null, null, false);
            AssertRefused(rules.Admit(empty, CommandValues.OpenCut(), unknown, EffectiveClassification.Blocking, CommandValues.Time(1)), RefusalExplanation.Invalid);
            Assert.Equal(DecisionKind.Proposed, rules.Admit(empty, CommandValues.OpenCut(), none, EffectiveClassification.Blocking, CommandValues.Time(1)).Kind);
            var historical = new CommandFact(new CommandAdmission(CommandValues.Reference(), unknown, EffectiveClassification.Blocking, CommandValues.Time(1), 1),
                CommandStage.Admitted, null, null, UncertaintyKind.None, null, ContinuationKind.Continue, 0, 1);
            AssertRefused(rules.Admit(CommandValues.View(historical), CommandValues.OpenCut(), none, EffectiveClassification.Blocking, CommandValues.Time(2)), RefusalExplanation.Conflict);
        }

        [Fact]
        public void Admit_ExactRetryIncludesSelectorKindKeyAndColumnOrder_EvenWithTheSameRawFieldsAndDigest()
        {
            ProtectedCommandMeaning source = CommandValues.Meaning(CommandIntent.VerifyCollection);
            var selected = new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "", ImmutableArray.Create("Name", "Total"));
            ProtectedCommandMeaning original = Selecting(source, selected);
            var existing = new CommandFact(new CommandAdmission(CommandValues.Reference(), original, EffectiveClassification.ContinuationPermitted, CommandValues.Time(1), 1),
                CommandStage.Admitted, null, null, UncertaintyKind.None, null, ContinuationKind.Continue, 0, 1);
            AssertNoChange(rules.Admit(CommandValues.View(existing), CommandValues.OpenCut(), Selecting(source,
                new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "", ImmutableArray.Create("Name", "Total"))), EffectiveClassification.ContinuationPermitted, CommandValues.Time(2)), existing);
            foreach (BrowserReadSelection other in new[] {
                new BrowserReadSelection(BrowserReadKind.TableRow, "Other key", "", ImmutableArray.Create("Name", "Total")),
                new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "", ImmutableArray.Create("Total", "Name")),
                new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "", ImmutableArray.Create("Name")) })
                AssertRefused(rules.Admit(CommandValues.View(existing), CommandValues.OpenCut(), Selecting(source, other), EffectiveClassification.ContinuationPermitted, CommandValues.Time(2)), RefusalExplanation.Conflict);
            ProtectedCommandMeaning text = CommandValues.Meaning(CommandIntent.VerifyProperty);
            var property = new CommandFact(new CommandAdmission(CommandValues.Reference(), text, EffectiveClassification.ContinuationPermitted, CommandValues.Time(1), 1),
                CommandStage.Admitted, null, null, UncertaintyKind.None, null, ContinuationKind.Continue, 0, 1);
            AssertRefused(rules.Admit(CommandValues.View(property), CommandValues.OpenCut(), Selecting(text,
                new BrowserReadSelection(BrowserReadKind.ControlValue, null, null, ImmutableArray<string>.Empty)), EffectiveClassification.ContinuationPermitted, CommandValues.Time(2)), RefusalExplanation.Conflict);
        }

        private static ProtectedCommandMeaning Selecting(ProtectedCommandMeaning value, BrowserReadSelection selection)
        {
            return new ProtectedCommandMeaning(value.AuthoredId, value.Row, value.Intent, value.OriginalCommand, value.OriginalTarget, value.Group, value.SessionId, value.ProtectedInputDigest,
                value.WaitIntent, value.Page, value.OriginalFields, value.CollectionRowKey, value.EffectiveTimeout, value.TimeoutSource, selection);
        }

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
                CommandValues.Meaning(CommandIntent.Navigate, authoredId: "line-8"), EffectiveClassification.Blocking, CommandValues.Time(2));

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

            CommandDecision open = rules.MarkUncertain(CommandValues.View(fact), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.DeliveryUnconfirmed, null);
            CommandDecision closed = rules.MarkUncertain(CommandValues.View(fact, recordingClosed: true), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.DeliveryUnconfirmed, null);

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
            AssertNoChange(rules.MarkUncertain(closedUncertain, CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, null), uncertain);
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
        public void Complete_RefusesConflict_WhenADifferentResultArrivesForAnEstablishedResult()
        {
            ObjectiveResult first = CommandValues.Result(ObjectiveResultKind.Succeeded);
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, first);

            CommandDecision decision = rules.Complete(CommandValues.View(completed), CommandValues.Reference(), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Failed));

            AssertRefused(decision, RefusalExplanation.Conflict);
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

                CommandDecision decision = rules.MarkUncertain(CommandValues.View(issued), CommandValues.Reference(), CommandValues.Attempt, kind, null);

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

            AssertNoChange(rules.MarkUncertain(CommandValues.View(uncertain), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.ProviderLost, null), uncertain);
        }

        [Fact]
        public void MarkUncertain_ReturnsTheExistingResult_ForAValidSameAttemptRequestOnACompletedCommand()
        {
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));

            CommandDecision decision = rules.MarkUncertain(CommandValues.View(completed), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.DeliveryUnconfirmed, null);

            AssertNoChange(decision, completed);
            Assert.Equal(CommandStage.Completed, decision.Existing.Stage);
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
                AssertRefused(rules.MarkUncertain(closed, reference, CommandValues.Attempt, UncertaintyKind.DeliveryUnconfirmed, null), RefusalExplanation.RecordingClosed);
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

        private static CommandsView ViewOf(int bound, params CommandFact[] facts)
        {
            int maximum = 0;
            foreach (CommandFact fact in facts) maximum = Math.Max(maximum, fact.SoftFailureCount);
            CommandFact candidate = facts.Length == 0 ? null : facts[0];
            return new CommandsView(CommandValues.ExecutionId, 9, true, facts.Length, 7, bound, false, maximum,
                candidate, candidate == null ? null : candidate.Admission.Reference.AdmissionId, candidate != null);
        }

        // [Constraint] Complete aggregates are independent of the one retained candidate and of high water.
        //   The fixture declares counts/counter inputs directly; neither is inferred from a fitted array.
        [Fact]
        public void Admit_UsesTheCompleteDistinctCountAndCounter_WithoutRetainingOtherPayloads()
        {
            ProtectedCommandMeaning fresh = CommandValues.Meaning(CommandIntent.Navigate, authoredId: "fresh");
            var atBound = new CommandsView(CommandValues.ExecutionId, 9, true, 500, 2, 500, false, 17, null, null, false);
            AssertRefused(rules.Admit(atBound, CommandValues.OpenCut(), fresh, EffectiveClassification.Blocking,
                CommandValues.Time(2)), RefusalExplanation.CommandLimitReached);
            var sparse = new CommandsView(CommandValues.ExecutionId, 9, true, 1, 9000, 2, false, 17, null, null, false);
            CommandDecision admitted = rules.Admit(sparse, CommandValues.OpenCut(), fresh, EffectiveClassification.Blocking, CommandValues.Time(2));
            Assert.Equal(DecisionKind.Proposed, admitted.Kind);
            Assert.Equal(9001, admitted.Proposal.Replacement.Admission.Reference.Sequence);
            Assert.Equal(17, admitted.Proposal.Replacement.SoftFailureCount);
        }

        [Fact]
        public void MissingExactReference_UsesOnlyTheMembershipOfItsActualAdmissionProbe()
        {
            var known = new CommandsView(CommandValues.ExecutionId, 9, true, 1, 7, 100, false, 0, null, CommandValues.AdmissionId, true);
            AssertRefused(rules.Issue(known, CommandValues.OpenCut(), CommandValues.Reference(), CommandValues.Attempt,
                EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate)), RefusalExplanation.Foreign);
            var unknown = new CommandsView(CommandValues.ExecutionId, 9, true, 1, 7, 100, false, 0, null, "other-admission", false);
            AssertRefused(rules.Issue(unknown, CommandValues.OpenCut(), new CommandReference(CommandValues.ExecutionId, "other-admission", 7),
                CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate)), RefusalExplanation.Invalid);
            var candidate = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            var partial = new CommandsView(CommandValues.ExecutionId, 9, false, 1, 7, 100, false, 3, candidate, CommandValues.AdmissionId, true);
            CommandOperationsRefuse(partial);
        }

        [Fact]
        public void Admit_ProposesTheNextSequenceWithAnExecutionScopedIdentity_ForANewAuthoredLine()
        {
            CommandFact existing = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            ProtectedCommandMeaning meaning = CommandValues.Meaning(CommandIntent.VerifyProperty, authoredId: "line-8");
            ObservationTime started = CommandValues.Time(2);

            CommandDecision decision = rules.Admit(CommandValues.View(existing), CommandValues.OpenCut(), meaning, EffectiveClassification.ContinuationPermitted, started);

            Assert.Equal(DecisionKind.Proposed, decision.Kind);
            Assert.Equal(8, decision.Proposal.NewHighWater);
            CommandFact admitted = decision.Proposal.Replacement;
            Assert.Equal("exec-1", admitted.Admission.Reference.ExecutionId);
            Assert.Equal("adm-8", admitted.Admission.Reference.AdmissionId);
            Assert.Equal(8, admitted.Admission.Reference.Sequence);
            Assert.Same(meaning, admitted.Admission.Meaning);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, admitted.Admission.Classification);
            Assert.Same(started, admitted.Admission.Started);
            Assert.Equal(CommandStage.Admitted, admitted.Stage);
            Assert.Null(admitted.Issuance);
            Assert.Null(admitted.Result);
            Assert.Equal(UncertaintyKind.None, admitted.Uncertainty);
            Assert.Equal(ContinuationKind.Continue, admitted.Continuation);
            Assert.Equal(3, admitted.SoftFailureCount);
            Assert.Equal(10, admitted.Revision);
            Assert.Equal(10, admitted.Admission.Revision);
        }

        [Fact]
        public void Admit_AnswersNoChangeWithoutANewSlot_ForAnExactRetryByMeaning()
        {
            CommandFact existing = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            CommandsView atBound = ViewOf(1, existing);

            CommandDecision decision = rules.Admit(atBound, CommandValues.OpenCut(), CommandValues.Meaning(CommandIntent.Navigate), EffectiveClassification.Blocking, CommandValues.Time(2));

            AssertNoChange(decision, existing);
        }

        [Fact]
        public void Admit_RefusesConflict_WhenTheSameAuthoredIdCarriesAnyChangedMeaningOrClassification()
        {
            CommandFact existing = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            ProtectedCommandMeaning[] changed =
            {
                CommandValues.Meaning(CommandIntent.Navigate, row: 8),
                CommandValues.Meaning(CommandIntent.ActivateTarget),
                CommandValues.Meaning(CommandIntent.Navigate, command: "other"),
                CommandValues.Meaning(CommandIntent.Navigate, target: "target-2"),
                CommandValues.Meaning(CommandIntent.Navigate, group: "group-2"),
                CommandValues.Meaning(CommandIntent.Navigate, session: "session-2"),
                CommandValues.Meaning(CommandIntent.Navigate, digest: "digest-2"),
                CommandValues.Meaning(CommandIntent.Navigate, wait: WaitIntent.Neutral),
                CommandValues.Meaning(CommandIntent.Navigate, page: "page-2"),
                CommandValues.Meaning(CommandIntent.Navigate, field: "field-1"),
                CommandValues.Meaning(CommandIntent.Navigate, rowKey: "row-1"),
                CommandValues.Meaning(CommandIntent.Navigate, timeoutSeconds: 11),
                CommandValues.Meaning(CommandIntent.Navigate, timeoutSource: "set"),
            };
            foreach (ProtectedCommandMeaning meaning in changed)
            {
                AssertRefused(rules.Admit(CommandValues.View(existing), CommandValues.OpenCut(), meaning, EffectiveClassification.Blocking, CommandValues.Time(2)), RefusalExplanation.Conflict);
            }
            AssertRefused(rules.Admit(CommandValues.View(existing), CommandValues.OpenCut(), CommandValues.Meaning(CommandIntent.Navigate), EffectiveClassification.ContinuationPermitted, CommandValues.Time(2)), RefusalExplanation.Conflict);
        }

        [Fact]
        public void Admit_RefusesCommandLimitReached_ForANewAdmissionAtTheBound_AndProposesBelowIt()
        {
            CommandFact existing = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            ProtectedCommandMeaning fresh = CommandValues.Meaning(CommandIntent.Navigate, authoredId: "line-8");

            CommandDecision atBound = rules.Admit(ViewOf(1, existing), CommandValues.OpenCut(), fresh, EffectiveClassification.Blocking, CommandValues.Time(2));
            CommandDecision belowBound = rules.Admit(ViewOf(2, existing), CommandValues.OpenCut(), fresh, EffectiveClassification.Blocking, CommandValues.Time(2));

            AssertRefused(atBound, RefusalExplanation.CommandLimitReached);
            Assert.Equal(DecisionKind.Proposed, belowBound.Kind);
        }

        [Fact]
        public void Admit_RefusesInvalid_WhenTheBoundIsZeroOrNegative_NeverUnlimited()
        {
            CommandFact existing = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            ProtectedCommandMeaning fresh = CommandValues.Meaning(CommandIntent.Navigate, authoredId: "line-8");
            int[] bounds = { 0, -1, int.MinValue };
            foreach (int bound in bounds)
            {
                AssertRefused(rules.Admit(ViewOf(bound, existing), CommandValues.OpenCut(), fresh, EffectiveClassification.Blocking, CommandValues.Time(2)), RefusalExplanation.Invalid);
            }
        }

        [Fact]
        public void Admit_RefusesNewWork_AfterATerminal_WithClosedNotRecordingClosed()
        {
            CommandFact existing = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            CommandFact issuedFact = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);
            ProtectedCommandMeaning fresh = CommandValues.Meaning(CommandIntent.Navigate, authoredId: "line-8");

            CommandDecision admit = rules.Admit(CommandValues.View(existing), CommandValues.TerminalCut(), fresh, EffectiveClassification.Blocking, CommandValues.Time(2));
            CommandDecision issue = rules.Issue(CommandValues.View(existing), CommandValues.TerminalCut(), CommandValues.Reference(), CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate));
            CommandDecision retry = rules.Issue(CommandValues.View(issuedFact), CommandValues.TerminalCut(), CommandValues.Reference(), CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate));

            AssertRefused(admit, RefusalExplanation.Closed);
            AssertRefused(issue, RefusalExplanation.Closed);
            AssertNoChange(retry, issuedFact);
        }

        [Fact]
        public void Admit_RefusesWithoutProposing_WhenTheSequenceOrRevisionCouldWrap()
        {
            CommandFact existing = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            ProtectedCommandMeaning fresh = CommandValues.Meaning(CommandIntent.Navigate, authoredId: "line-8");

            CommandDecision sequence = rules.Admit(CommandValues.View(existing, highWater: long.MaxValue), CommandValues.OpenCut(), fresh, EffectiveClassification.Blocking, CommandValues.Time(2));
            CommandDecision revision = rules.Admit(CommandValues.View(existing, revision: long.MaxValue), CommandValues.OpenCut(), fresh, EffectiveClassification.Blocking, CommandValues.Time(2));

            Assert.Equal(DecisionKind.Refused, sequence.Kind);
            Assert.Equal(DecisionKind.Refused, revision.Kind);
        }

        [Fact]
        public void Issue_RefusesOperationMismatch_EvenForAnEstablishedOrSameAttemptRetry()
        {
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));
            CommandFact uncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.ProviderLost);
            CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);
            CommandFact[] facts = { completed, uncertain, issued };
            foreach (CommandFact fact in facts)
            {
                CommandDecision decision = rules.Issue(CommandValues.View(fact), CommandValues.OpenCut(), CommandValues.Reference(),
                    CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate, session: "session-2"));

                AssertRefused(decision, RefusalExplanation.OperationMismatch);
            }
        }

        [Fact]
        public void Issue_RefusesWithoutAnExistingAnswer_ForAnotherAttemptOnAnEstablishedCommand()
        {
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));
            CommandFact uncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.ProviderLost);
            CommandFact[] facts = { completed, uncertain };
            foreach (CommandFact fact in facts)
            {
                CommandDecision decision = rules.Issue(CommandValues.View(fact), CommandValues.OpenCut(), CommandValues.Reference(),
                    "attempt-2", EffectReason.ProvenIdempotent, "idempotent", CommandValues.Binding(CommandIntent.Navigate));

                Assert.Equal(DecisionKind.Refused, decision.Kind);
                Assert.Null(decision.Existing);
                Assert.Null(decision.Proposal);
            }
        }

        [Fact]
        public void Operations_RefuseWithoutAnExistingAnswer_WhenTheReferenceNamesAnotherExecutionSequenceOrAdmission()
        {
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));
            CommandsView view = CommandValues.View(completed);
            CommandReference[] references =
            {
                new CommandReference("exec-2", CommandValues.AdmissionId, 7),
                new CommandReference(CommandValues.ExecutionId, CommandValues.AdmissionId, 8),
                new CommandReference(CommandValues.ExecutionId, "adm-9", 7),
                null,
            };
            foreach (CommandReference reference in references)
            {
                CommandDecision issue = rules.Issue(view, CommandValues.OpenCut(), reference, CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate));
                CommandDecision complete = rules.Complete(view, reference, CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));
                CommandDecision uncertain = rules.MarkUncertain(view, reference, CommandValues.Attempt, UncertaintyKind.ProviderLost, null);

                CommandDecision[] decisions = { issue, complete, uncertain };
                foreach (CommandDecision decision in decisions)
                {
                    Assert.Equal(DecisionKind.Refused, decision.Kind);
                    Assert.Null(decision.Existing);
                }
            }
        }

        [Fact]
        public void Complete_AnswersNoChangeForAnEqualRebuiltResult_AndRefusesConflictForAnyDifference()
        {
            ObjectiveResult first = CommandValues.Result(ObjectiveResultKind.Failed, "code", polls: 2);
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, first);
            CommandsView view = CommandValues.View(completed);

            AssertNoChange(rules.Complete(view, CommandValues.Reference(), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Failed, "code", polls: 2)), completed);
            AssertRefused(rules.Complete(view, CommandValues.Reference(), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded, "code", polls: 2)), RefusalExplanation.Conflict);
            AssertRefused(rules.Complete(view, CommandValues.Reference(), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Failed, "other", polls: 2)), RefusalExplanation.Conflict);
            AssertRefused(rules.Complete(view, CommandValues.Reference(), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Failed, "code", polls: 1)), RefusalExplanation.Conflict);
        }

        [Fact]
        public void Complete_RefusesWithoutAnExistingAnswer_ForAnotherAttemptOnACompletedCommand()
        {
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));

            CommandDecision decision = rules.Complete(CommandValues.View(completed), CommandValues.Reference(), "attempt-2", CommandValues.Result(ObjectiveResultKind.Succeeded));

            Assert.Equal(DecisionKind.Refused, decision.Kind);
            Assert.Null(decision.Existing);
        }

        [Fact]
        public void Complete_RefusesInvalid_ForANoEffectCommandCarryingAnAttempt()
        {
            CommandFact admitted = CommandValues.Fact(CommandIntent.VerifyProperty, CommandStage.Admitted);

            CommandDecision decision = rules.Complete(CommandValues.View(admitted), CommandValues.Reference(), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));

            AssertRefused(decision, RefusalExplanation.Invalid);
        }

        [Fact]
        public void MarkUncertain_RefusesConflict_WhenARecordedUncertaintyIsRetriedWithAnotherKind()
        {
            CommandFact uncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.ProviderLost);

            CommandDecision decision = rules.MarkUncertain(CommandValues.View(uncertain), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.DeliveryUnconfirmed, null);

            AssertRefused(decision, RefusalExplanation.Conflict);
        }

        [Fact]
        public void MarkUncertain_RefusesInvalid_ForKindNoneAndForACommandNeverIssued()
        {
            CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);
            CommandFact admitted = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);

            AssertRefused(rules.MarkUncertain(CommandValues.View(issued), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.None, null), RefusalExplanation.Invalid);
            AssertRefused(rules.MarkUncertain(CommandValues.View(admitted), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.ProviderLost, null), RefusalExplanation.Invalid);
        }

        [Fact]
        public void MarkUncertain_RefusesWithoutAnExistingAnswer_ForAnotherAttempt()
        {
            CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));
            CommandFact[] facts = { issued, completed };
            foreach (CommandFact fact in facts)
            {
                CommandDecision decision = rules.MarkUncertain(CommandValues.View(fact), CommandValues.Reference(), "attempt-2", UncertaintyKind.ProviderLost, null);

                Assert.Equal(DecisionKind.Refused, decision.Kind);
                Assert.Null(decision.Existing);
            }
        }

        [Fact]
        public void Operations_RefuseInvalid_WhenTheCommittedViewIsUnestablished()
        {
            CommandsView missing = new CommandsView(CommandValues.ExecutionId, 9, false, 0, 7, 100, false, 0, null, null, false);
            CommandOperationsRefuse(missing);
        }

        private void CommandOperationsRefuse(CommandsView missing)
        {
            AssertRefused(rules.Admit(missing, CommandValues.OpenCut(), CommandValues.Meaning(CommandIntent.Navigate), EffectiveClassification.Blocking, CommandValues.Time(2)), RefusalExplanation.Invalid);
            AssertRefused(rules.Issue(missing, CommandValues.OpenCut(), CommandValues.Reference(), CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate)), RefusalExplanation.Invalid);
            AssertRefused(rules.Complete(missing, CommandValues.Reference(), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded)), RefusalExplanation.Invalid);
            AssertRefused(rules.MarkUncertain(missing, CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.ProviderLost, null), RefusalExplanation.Invalid);
        }

        [Fact]
        public void Complete_RefusesConflictNotNoChange_ForTheSameAttemptOnAnUncertainCommand_WhileRecordingIsOpen()
        {
            CommandFact uncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.CompletionUnobserved);

            CommandDecision decision = rules.Complete(CommandValues.View(uncertain), CommandValues.Reference(), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));

            AssertRefused(decision, RefusalExplanation.Conflict);
        }

        [Fact]
        public void Complete_RefusesRecordingClosed_ForTheSameAttemptOnAnUncertainCommand_AfterRecordingCloses()
        {
            CommandFact uncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.CompletionUnobserved);

            CommandDecision decision = rules.Complete(CommandValues.View(uncertain, recordingClosed: true), CommandValues.Reference(), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));

            AssertRefused(decision, RefusalExplanation.RecordingClosed);
        }

        [Fact]
        public void Complete_RefusesForeign_ForAnotherAttemptOnAnUncertainCommand_OpenOrClosed()
        {
            CommandFact uncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.CompletionUnobserved);
            bool[] closed = { false, true };
            foreach (bool recordingClosed in closed)
            {
                CommandDecision decision = rules.Complete(CommandValues.View(uncertain, recordingClosed: recordingClosed), CommandValues.Reference(), "attempt-2", CommandValues.Result(ObjectiveResultKind.Succeeded));

                AssertRefused(decision, RefusalExplanation.Foreign);
            }
        }

        [Fact]
        public void Admit_AnswersNoChangeForAnExactRetry_AfterClosureAfterATerminalAndAtTheBound()
        {
            CommandFact existing = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            ProtectedCommandMeaning same = CommandValues.Meaning(CommandIntent.Navigate);

            AssertNoChange(rules.Admit(CommandValues.View(existing, recordingClosed: true), CommandValues.OpenCut(), same, EffectiveClassification.Blocking, CommandValues.Time(2)), existing);
            AssertNoChange(rules.Admit(CommandValues.View(existing), CommandValues.TerminalCut(), same, EffectiveClassification.Blocking, CommandValues.Time(2)), existing);
            AssertNoChange(rules.Admit(CommandValues.View(existing, recordingClosed: true, bound: 1), CommandValues.TerminalCut(), same, EffectiveClassification.Blocking, CommandValues.Time(2)), existing);
        }

        [Fact]
        public void Admit_TreatsAuthoredIdsOrdinally_AndRefusesAMeaningWithAMissingFieldsArray()
        {
            CommandFact existing = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            ProtectedCommandMeaning otherCase = CommandValues.Meaning(CommandIntent.Navigate, authoredId: "LINE-7");
            ProtectedCommandMeaning missingFields = new ProtectedCommandMeaning("line-8", 8, CommandIntent.Navigate, "cmd", "target-1", "group", "session-1", "digest-1",
                WaitIntent.NotAWait, "page", default(ImmutableArray<string>), "", System.TimeSpan.FromSeconds(10), "default", BrowserReadSelection.None);

            CommandDecision caseOnly = rules.Admit(CommandValues.View(existing), CommandValues.OpenCut(), otherCase, EffectiveClassification.Blocking, CommandValues.Time(2));
            CommandDecision missing = rules.Admit(CommandValues.View(existing), CommandValues.OpenCut(), missingFields, EffectiveClassification.Blocking, CommandValues.Time(2));

            Assert.Equal(DecisionKind.Proposed, caseOnly.Kind);
            AssertRefused(missing, RefusalExplanation.Invalid);
        }

        [Fact]
        public void Complete_AnswersNoChangeForAnEqualRebuiltResult_WhateverItsNestedContent()
        {
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, new RichResult().Build());

            CommandDecision decision = rules.Complete(CommandValues.View(completed), CommandValues.Reference(), CommandValues.Attempt, new RichResult().Build());

            AssertNoChange(decision, completed);
        }

        [Fact]
        public void Complete_RefusesConflict_WhenAnySingleObjectiveResultFieldDiffers()
        {
            Dictionary<string, Action<RichResult>> changes = ObservationChanges();
            changes.Add("Kind", r => r.Kind = ObjectiveResultKind.WaitExpired);
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, new RichResult().Build());
            CommandsView view = CommandValues.View(completed);
            foreach (KeyValuePair<string, Action<RichResult>> change in changes)
            {
                RichResult changed = new RichResult();
                change.Value(changed);

                CommandDecision decision = rules.Complete(view, CommandValues.Reference(), CommandValues.Attempt, changed.Build());

                Assert.True(DecisionKind.Refused == decision.Kind && RefusalExplanation.Conflict == decision.Refusal, change.Key + " differs, so the first result stands and the second is a Conflict");
            }
        }

        // [Constraint] one change per observation field, each making an otherwise equal value differ.
        private static Dictionary<string, Action<RichResult>> ObservationChanges()
        {
            return new Dictionary<string, Action<RichResult>>
            {
                { "EffectObserved", r => r.EffectObserved = false },
                { "CompletionObserved", r => r.CompletionObserved = false },
                { "ProviderCode", r => r.ProviderCode = "other" },
                { "DiagnosticsCollection", r => r.Collection = DiagnosticsCollection.Interrupted },
                { "Elapsed", r => r.Elapsed = TimeSpan.FromSeconds(2) },
                { "Elapsed absent", r => r.Elapsed = null },
                { "Elapsed zero", r => r.Elapsed = TimeSpan.Zero },
                { "Observed", r => r.ObservedTick = 7 },
                { "EffectStarted time", r => r.EffectStartedTick = 5 },
                { "EffectStarted missing", r => r.HasEffectStarted = false },
                { "Session missing", r => r.HasSession = false },
                { "Session id", r => r.SessionId = "s2" },
                { "Session occurrence", r => r.Occurrence = 2 },
                { "Details missing", r => r.HasDetail = false },
                { "Detail identity", r => r.DetailIdentity = "d2" },
                { "Detail parent", r => r.DetailParent = "p2" },
                { "Detail stage", r => r.DetailStage = "other" },
                { "Detail observation", r => r.DetailObservation = Disposition.Absent },
                { "Detail observed", r => r.DetailTick = 12 },
                { "Cells missing", r => r.HasCell = false },
                { "Cell row", r => r.CellRow = 2 },
                { "Cell column", r => r.CellColumn = "other" },
                { "Cell expected", r => r.CellExpected = "other" },
                { "Cell observation", r => r.CellObservation = Disposition.Unavailable },
                { "Cell observed", r => r.CellObserved = "other" },
                { "Cell matcher", r => r.CellMatcher = "other" },
                { "Cell matched", r => r.CellMatched = true },
                { "Diagnostics missing", r => r.HasDiagnostic = false },
                { "Diagnostic kind", r => r.DiagnosticKind = "script" },
                { "Diagnostic message", r => r.DiagnosticMessage = "other" },
                { "Diagnostic omitted bytes", r => r.DiagnosticOmitted = 5 },
                { "Diagnostic observed", r => r.DiagnosticTick = 13 },
                { "Polls missing", r => r.HasPoll = false },
                { "Poll index", r => r.PollIndex = 1 },
                { "Poll satisfied", r => r.PollSatisfied = false },
                { "Poll observed", r => r.PollTick = 14 },
                { "Details default", r => { r.HasDetail = false; r.DetailsMissing = true; } },
                { "Diagnostics default", r => { r.HasDiagnostic = false; r.DiagnosticsMissing = true; } },
                { "Polls default", r => { r.HasPoll = false; r.PollsMissing = true; } },
            };
        }

        [Fact]
        public void Proposals_StampTheNextRevision_OnIssueCompleteAndMarkUncertain()
        {
            CommandFact admitted = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);

            CommandDecision issue = rules.Issue(CommandValues.View(admitted), CommandValues.OpenCut(), CommandValues.Reference(), CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate));
            CommandDecision complete = rules.Complete(CommandValues.View(issued), CommandValues.Reference(), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));
            CommandDecision uncertain = rules.MarkUncertain(CommandValues.View(issued), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.ProviderLost, null);

            Assert.Equal(10, issue.Proposal.Replacement.Revision);
            Assert.Equal(10, issue.Proposal.Replacement.Issuance.IssuedRevision);
            Assert.Equal(10, complete.Proposal.Replacement.Revision);
            Assert.Equal(10, uncertain.Proposal.Replacement.Revision);
        }

        [Fact]
        public void Operations_RefuseWithoutProposing_WhenTheNextRevisionWouldWrap()
        {
            CommandFact admitted = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);
            CommandFact noEffect = CommandValues.Fact(CommandIntent.VerifyProperty, CommandStage.Admitted);

            CommandDecision issue = rules.Issue(CommandValues.View(admitted, revision: long.MaxValue), CommandValues.OpenCut(), CommandValues.Reference(), CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate));
            CommandDecision complete = rules.Complete(CommandValues.View(issued, revision: long.MaxValue), CommandValues.Reference(), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded));
            CommandDecision completeNoEffect = rules.Complete(CommandValues.View(noEffect, revision: long.MaxValue), CommandValues.Reference(), null, CommandValues.Result(ObjectiveResultKind.Succeeded));
            CommandDecision uncertain = rules.MarkUncertain(CommandValues.View(issued, revision: long.MaxValue), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.ProviderLost, null);

            CommandDecision[] decisions = { issue, complete, completeNoEffect, uncertain };
            foreach (CommandDecision decision in decisions)
            {
                Assert.Equal(DecisionKind.Refused, decision.Kind);
                Assert.Null(decision.Proposal);
            }
        }

        [Fact]
        public void MarkUncertain_RefusesInvalid_ForACompletedCommandThatWasNeverIssued()
        {
            CommandIntent[] noEffect = { CommandIntent.SetOperationTimeout, CommandIntent.ResetOperationTimeout, CommandIntent.VerifyProperty, CommandIntent.VerifyCollection, CommandIntent.WaitCondition };
            foreach (CommandIntent intent in noEffect)
            {
                CommandFact completed = CommandValues.Fact(intent, CommandStage.Completed, null, CommandValues.Result(ObjectiveResultKind.Succeeded));

                CommandDecision decision = rules.MarkUncertain(CommandValues.View(completed), CommandValues.Reference(), null, UncertaintyKind.ProviderLost, null);

                AssertRefused(decision, RefusalExplanation.Invalid);
            }
        }

        [Fact]
        public void Complete_ProposesAnUnobservableResultWithANullAttempt_ForCommandsThatHaveNoIssuance()
        {
            CommandIntent[] noEffect = { CommandIntent.SetOperationTimeout, CommandIntent.ResetOperationTimeout, CommandIntent.VerifyProperty, CommandIntent.VerifyCollection, CommandIntent.WaitCondition };
            foreach (CommandIntent intent in noEffect)
            {
                CommandFact admitted = CommandValues.Fact(intent, CommandStage.Admitted);

                CommandDecision decision = rules.Complete(CommandValues.View(admitted), CommandValues.Reference(), null, CommandValues.Result(ObjectiveResultKind.Unobservable));

                Assert.True(DecisionKind.Proposed == decision.Kind, intent + " completes with its explicit Unobservable result");
                Assert.Equal(ObjectiveResultKind.Unobservable, decision.Proposal.Replacement.Result.Kind);
                Assert.Null(decision.Proposal.Replacement.Issuance);
            }
        }

        // [Constraint] ExecutionBinding declares ids that differ only in ASCII letter case to be one execution, so a
        //   command reference spelled with the alias names the recorded command; the admission id stays exact.
        [Fact]
        public void Operations_ResolveACommandReferenceUnderAnAliasExecutionId_AsTheSameCommand()
        {
            CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, new RichResult().Build());
            foreach (string alias in new[] { "EXEC-1", "Exec-1" })
            {
                CommandReference reference = new CommandReference(alias, CommandValues.AdmissionId, 7);

                AssertNoChange(rules.Issue(CommandValues.View(issued), CommandValues.OpenCut(), reference, CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.Navigate)), issued);
                Assert.Equal(DecisionKind.Proposed, rules.Complete(CommandValues.View(issued), reference, CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded)).Kind);
                Assert.Equal(DecisionKind.Proposed, rules.MarkUncertain(CommandValues.View(issued), reference, CommandValues.Attempt, UncertaintyKind.ProviderLost, null).Kind);
                AssertNoChange(rules.Complete(CommandValues.View(completed), reference, CommandValues.Attempt, new RichResult().Build()), completed);
            }
        }

        [Fact]
        public void Operations_KeepADifferentExecutionIdForeign_AndTheAdmissionIdExact()
        {
            CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);
            CommandsView view = CommandValues.View(issued);

            AssertRefused(rules.Complete(view, new CommandReference("exec-2", CommandValues.AdmissionId, 7), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded)), RefusalExplanation.Foreign);
            AssertRefused(rules.Complete(view, new CommandReference("EXEC-1", "ADM-7", 7), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded)), RefusalExplanation.Invalid);
            AssertRefused(rules.Complete(view, new CommandReference("exec-\u0131", CommandValues.AdmissionId, 7), CommandValues.Attempt, CommandValues.Result(ObjectiveResultKind.Succeeded)), RefusalExplanation.Foreign);
        }

        [Fact]
        public void Admit_StampsTheNewReferenceWithTheViewsStoredSpelling_NotAFoldedOne()
        {
            CommandFact existing = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted);
            CommandsView view = new CommandsView("Exec-1", 9, true, 1, 7, 100, false, existing.SoftFailureCount,
                existing, existing.Admission.Reference.AdmissionId, true);

            CommandDecision decision = rules.Admit(view, CommandValues.OpenCut(), CommandValues.Meaning(CommandIntent.Navigate, authoredId: "line-8"), EffectiveClassification.Blocking, CommandValues.Time(2));

            Assert.Equal("Exec-1", decision.Proposal.Replacement.Admission.Reference.ExecutionId);
            Assert.Equal("adm-8", decision.Proposal.Replacement.Admission.Reference.AdmissionId);
        }

        // [Constraint] the narrow read-only route: an Admitted verification or wait (WaitCondition, VerifyProperty,
        //   VerifyCollection) with a null attempt and ProviderLost becomes Uncertain with no issuance and no result;
        //   the continuation, count and revision stamping follow the other transitions.
        [Fact]
        public void MarkUncertain_ProposesProviderLostWithNoIssuance_ForAnAdmittedReadOnlyBrowserCommand()
        {
            CommandIntent[] readOnly = { CommandIntent.WaitCondition, CommandIntent.VerifyProperty, CommandIntent.VerifyCollection };
            foreach (CommandIntent intent in readOnly)
            {
                CommandFact admitted = CommandValues.Fact(intent, CommandStage.Admitted);

                CommandDecision decision = rules.MarkUncertain(CommandValues.View(admitted), CommandValues.Reference(), null, UncertaintyKind.ProviderLost, null);

                Assert.Equal(DecisionKind.Proposed, decision.Kind);
                CommandFact proposed = decision.Proposal.Replacement;
                Assert.Equal(CommandStage.Uncertain, proposed.Stage);
                Assert.Equal(UncertaintyKind.ProviderLost, proposed.Uncertainty);
                Assert.Null(proposed.Issuance);
                Assert.Null(proposed.Result);
                Assert.Same(admitted.Admission, proposed.Admission);
                Assert.Equal(admitted.Continuation, proposed.Continuation);
                Assert.Equal(admitted.SoftFailureCount, proposed.SoftFailureCount);
                Assert.Equal(10, proposed.Revision);
            }
        }

        // [Constraint] everything outside that route stays refused: another kind, an attempt, a state-changing
        //   or local-configuration intent, and a closed recording.
        [Fact]
        public void MarkUncertain_RefusesTheReadOnlyRoute_ForOtherKindsAttemptsIntentsAndAClosedRecording()
        {
            CommandIntent[] readOnly = { CommandIntent.WaitCondition, CommandIntent.VerifyProperty, CommandIntent.VerifyCollection };
            foreach (CommandIntent intent in readOnly)
            {
                CommandFact admitted = CommandValues.Fact(intent, CommandStage.Admitted);

                AssertRefused(rules.MarkUncertain(CommandValues.View(admitted), CommandValues.Reference(), null, UncertaintyKind.DeliveryUnconfirmed, null), RefusalExplanation.Invalid);
                AssertRefused(rules.MarkUncertain(CommandValues.View(admitted), CommandValues.Reference(), null, UncertaintyKind.CompletionUnobserved, null), RefusalExplanation.Invalid);
                AssertRefused(rules.MarkUncertain(CommandValues.View(admitted), CommandValues.Reference(), null, UncertaintyKind.None, null), RefusalExplanation.Invalid);
                AssertRefused(rules.MarkUncertain(CommandValues.View(admitted), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.ProviderLost, null), RefusalExplanation.Invalid);
                AssertRefused(rules.MarkUncertain(CommandValues.View(admitted, recordingClosed: true), CommandValues.Reference(), null, UncertaintyKind.ProviderLost, null), RefusalExplanation.RecordingClosed);
            }
            CommandIntent[] others = { CommandIntent.Navigate, CommandIntent.EstablishSession, CommandIntent.EndSession, CommandIntent.EnterText, CommandIntent.SetOperationTimeout, CommandIntent.ResetOperationTimeout };
            foreach (CommandIntent intent in others)
            {
                CommandFact admitted = CommandValues.Fact(intent, CommandStage.Admitted);

                AssertRefused(rules.MarkUncertain(CommandValues.View(admitted), CommandValues.Reference(), null, UncertaintyKind.ProviderLost, null), RefusalExplanation.Invalid);
            }
        }

        // [Constraint] an established read-only uncertainty: the exact retry is NoChange with the fact, another
        //   kind is Refused(Conflict), another attempt Refused(Foreign); it gains no result and is never replayed
        //   (a completion is Refused(Conflict), an issuance Refused(Invalid)), and a first Completed result keeps its
        //   result against a later uncertainty.
        [Fact]
        public void MarkUncertain_KeepsAReadOnlyProviderLost_AsFirstEstablished_WithoutReplayOrResult()
        {
            CommandFact uncertain = CommandValues.Fact(CommandIntent.VerifyProperty, CommandStage.Uncertain, null, null, UncertaintyKind.ProviderLost);
            CommandsView view = CommandValues.View(uncertain);

            AssertNoChange(rules.MarkUncertain(view, CommandValues.Reference(), null, UncertaintyKind.ProviderLost, null), uncertain);
            AssertRefused(rules.MarkUncertain(view, CommandValues.Reference(), null, UncertaintyKind.DeliveryUnconfirmed, null), RefusalExplanation.Conflict);
            AssertRefused(rules.MarkUncertain(view, CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.ProviderLost, null), RefusalExplanation.Foreign);
            AssertRefused(rules.Complete(view, CommandValues.Reference(), null, CommandValues.Result(ObjectiveResultKind.Succeeded)), RefusalExplanation.Conflict);
            AssertRefused(rules.Issue(view, CommandValues.OpenCut(), CommandValues.Reference(), CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(CommandIntent.VerifyProperty)), RefusalExplanation.Invalid);
            CommandFact completed = CommandValues.Fact(CommandIntent.VerifyProperty, CommandStage.Completed, null, CommandValues.Result(ObjectiveResultKind.Succeeded));
            AssertRefused(rules.MarkUncertain(CommandValues.View(completed), CommandValues.Reference(), null, UncertaintyKind.ProviderLost, null), RefusalExplanation.Invalid);
        }

        // [Constraint] REQ-036/022: an issued command's uncertainty keeps the observations its unknown response
        //   returned, exactly the value given, and no result; a request that returned none keeps none (null, never
        //   empty-filled).
        [Fact]
        public void MarkUncertain_KeepsTheReturnedObservations_WithAnIssuedUncertainty_AndNoneWhenNoneReturned()
        {
            CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);
            CommandObservations returned = new RichResult().BuildObservations();

            CommandDecision kept = rules.MarkUncertain(CommandValues.View(issued), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, returned);
            CommandDecision none = rules.MarkUncertain(CommandValues.View(issued), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.DeliveryUnconfirmed, null);

            Assert.Equal(DecisionKind.Proposed, kept.Kind);
            Assert.Equal(CommandStage.Uncertain, kept.Proposal.Replacement.Stage);
            Assert.Same(returned, kept.Proposal.Replacement.Observations);
            Assert.Null(kept.Proposal.Replacement.Result);
            Assert.Same(issued.Issuance, kept.Proposal.Replacement.Issuance);
            Assert.Equal(DecisionKind.Proposed, none.Kind);
            Assert.Null(none.Proposal.Replacement.Observations);
        }

        // [Constraint] exact retry of an established uncertainty compares its observations too: an equal rebuilt value
        //   (missing arrays included) is NoChange with the existing fact, while any single changed observation, a
        //   missing array against an observed empty one, or none against some (either way) is Refused(Conflict).
        [Fact]
        public void MarkUncertain_AnswersNoChangeForEqualObservations_AndConflictForAnyChangedOne()
        {
            RichResult sparse = new RichResult { HasDetail = false, DetailsMissing = true, HasDiagnostic = false, HasPoll = false, PollsMissing = true };
            CommandFact uncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.CompletionUnobserved, observations: new RichResult().BuildObservations());
            CommandFact sparseUncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.CompletionUnobserved, observations: sparse.BuildObservations());
            CommandFact withoutAny = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.CompletionUnobserved);

            AssertNoChange(rules.MarkUncertain(CommandValues.View(uncertain), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, new RichResult().BuildObservations()), uncertain);
            AssertNoChange(rules.MarkUncertain(CommandValues.View(sparseUncertain), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, sparse.BuildObservations()), sparseUncertain);
            AssertNoChange(rules.MarkUncertain(CommandValues.View(withoutAny), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, null), withoutAny);
            foreach (KeyValuePair<string, Action<RichResult>> change in ObservationChanges())
            {
                RichResult changed = new RichResult();
                change.Value(changed);

                CommandDecision decision = rules.MarkUncertain(CommandValues.View(uncertain), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, changed.BuildObservations());

                Assert.True(DecisionKind.Refused == decision.Kind && RefusalExplanation.Conflict == decision.Refusal, change.Key + " differs, so the stored uncertainty stands and the retry is a Conflict");
            }
            RichResult emptied = new RichResult { HasDetail = false, HasDiagnostic = false, HasPoll = false, PollsMissing = true };
            AssertRefused(rules.MarkUncertain(CommandValues.View(sparseUncertain), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, emptied.BuildObservations()), RefusalExplanation.Conflict);
            AssertRefused(rules.MarkUncertain(CommandValues.View(uncertain), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, null), RefusalExplanation.Conflict);
            AssertRefused(rules.MarkUncertain(CommandValues.View(withoutAny), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, new RichResult().BuildObservations()), RefusalExplanation.Conflict);
        }

        // [Constraint] a read-only browser command's returned unknown or withdrawn response is kept as
        //   Uncertain(CompletionUnobserved) with no attempt, issuance or result, and claims no loss (not ProviderLost),
        //   no observability verdict (no Unobservable result) and no success. It is first-established like the other
        //   uncertainties: exact retry NoChange, a changed payload or kind Conflict, an attempt Foreign, and a later
        //   completion Conflict.
        [Fact]
        public void MarkUncertain_KeepsAReturnedReadOnlyUnknown_AsCompletionUnobserved_WithoutLossIssuanceOrResult()
        {
            CommandIntent[] readOnly = { CommandIntent.WaitCondition, CommandIntent.VerifyProperty, CommandIntent.VerifyCollection };
            foreach (CommandIntent intent in readOnly)
            {
                CommandFact admitted = CommandValues.Fact(intent, CommandStage.Admitted);
                CommandObservations returned = new RichResult().BuildObservations();

                CommandDecision decision = rules.MarkUncertain(CommandValues.View(admitted), CommandValues.Reference(), null, UncertaintyKind.CompletionUnobserved, returned);

                Assert.Equal(DecisionKind.Proposed, decision.Kind);
                CommandFact proposed = decision.Proposal.Replacement;
                Assert.Equal(CommandStage.Uncertain, proposed.Stage);
                Assert.Equal(UncertaintyKind.CompletionUnobserved, proposed.Uncertainty);
                Assert.Null(proposed.Issuance);
                Assert.Null(proposed.Result);
                Assert.Same(returned, proposed.Observations);
                Assert.Equal(admitted.Continuation, proposed.Continuation);
                Assert.Equal(admitted.SoftFailureCount, proposed.SoftFailureCount);

                CommandsView view = CommandValues.View(proposed);
                AssertNoChange(rules.MarkUncertain(view, CommandValues.Reference(), null, UncertaintyKind.CompletionUnobserved, new RichResult().BuildObservations()), proposed);
                AssertRefused(rules.MarkUncertain(view, CommandValues.Reference(), null, UncertaintyKind.CompletionUnobserved, new RichResult { PollSatisfied = false }.BuildObservations()), RefusalExplanation.Conflict);
                AssertRefused(rules.MarkUncertain(view, CommandValues.Reference(), null, UncertaintyKind.ProviderLost, returned), RefusalExplanation.Conflict);
                AssertRefused(rules.MarkUncertain(view, CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, returned), RefusalExplanation.Foreign);
                AssertRefused(rules.Complete(view, CommandValues.Reference(), null, CommandValues.Result(ObjectiveResultKind.Succeeded)), RefusalExplanation.Conflict);
            }
        }

        // [Constraint] the CompletionUnobserved route's limits: an actually absent response is not empty-filled, so
        //   CompletionUnobserved with no observations stays Refused(Invalid) and the command stays Admitted; a local
        //   setting is no browser operation (Refused(Invalid) with observations too); a Completed read-only command
        //   keeps its result.
        [Fact]
        public void MarkUncertain_RefusesAReadOnlyCompletionUnobserved_WithNoResponse_ForLocalSettings_AndAfterCompletion()
        {
            CommandObservations returned = new RichResult().BuildObservations();
            AssertRefused(rules.MarkUncertain(CommandValues.View(CommandValues.Fact(CommandIntent.VerifyCollection, CommandStage.Admitted)), CommandValues.Reference(), null, UncertaintyKind.CompletionUnobserved, null), RefusalExplanation.Invalid);
            foreach (CommandIntent local in new[] { CommandIntent.SetOperationTimeout, CommandIntent.ResetOperationTimeout })
                AssertRefused(rules.MarkUncertain(CommandValues.View(CommandValues.Fact(local, CommandStage.Admitted)), CommandValues.Reference(), null, UncertaintyKind.CompletionUnobserved, returned), RefusalExplanation.Invalid);
            CommandFact completed = CommandValues.Fact(CommandIntent.WaitCondition, CommandStage.Completed, null, CommandValues.Result(ObjectiveResultKind.WaitExpired));
            AssertRefused(rules.MarkUncertain(CommandValues.View(completed), CommandValues.Reference(), null, UncertaintyKind.CompletionUnobserved, returned), RefusalExplanation.Invalid);
        }

        // [Constraint] the narrow pre-issuance route: an Admitted state-changing command (actions and session lines)
        //   that conclusively failed before issuance completes Failed with a null attempt and no issuance;
        //   continuation, count and revision follow the other transitions. It is then first-established (exact retry
        //   NoChange, a changed payload Conflict, an attempt Foreign) and grants no effect permission (Issue is
        //   Refused(Invalid)).
        [Fact]
        public void Complete_RecordsAPreIssuanceFailure_WithNoAttemptOrIssuance_AndGrantsNoEffect()
        {
            CommandIntent[] stateChanging = { CommandIntent.Navigate, CommandIntent.ActivateTarget, CommandIntent.EnterText, CommandIntent.SelectOption, CommandIntent.ConfigureViewport, CommandIntent.EstablishSession, CommandIntent.EndSession };
            foreach (CommandIntent intent in stateChanging)
            {
                CommandFact admitted = CommandValues.Fact(intent, CommandStage.Admitted);
                ObjectiveResult failed = CommandValues.PreIssuance(ObjectiveResultKind.Failed);

                CommandDecision decision = rules.Complete(CommandValues.View(admitted), CommandValues.Reference(), null, failed);

                Assert.True(DecisionKind.Proposed == decision.Kind, intent + " pre-issuance Failed is proposed");
                CommandFact proposed = decision.Proposal.Replacement;
                Assert.Equal(CommandStage.Completed, proposed.Stage);
                Assert.Null(proposed.Issuance);
                Assert.Same(failed, proposed.Result);
                Assert.Null(proposed.Observations);
                Assert.Equal(admitted.Continuation, proposed.Continuation);
                Assert.Equal(admitted.SoftFailureCount, proposed.SoftFailureCount);
                Assert.Equal(10, proposed.Revision);

                CommandsView view = CommandValues.View(proposed);
                AssertNoChange(rules.Complete(view, CommandValues.Reference(), null, CommandValues.PreIssuance(ObjectiveResultKind.Failed)), proposed);
                AssertRefused(rules.Complete(view, CommandValues.Reference(), null, CommandValues.PreIssuance(ObjectiveResultKind.Succeeded)), RefusalExplanation.Conflict);
                AssertRefused(rules.Complete(view, CommandValues.Reference(), CommandValues.Attempt, CommandValues.PreIssuance(ObjectiveResultKind.Failed)), RefusalExplanation.Foreign);
                AssertRefused(rules.Issue(view, CommandValues.OpenCut(), CommandValues.Reference(), CommandValues.Attempt, EffectReason.First, null, CommandValues.Binding(intent)), RefusalExplanation.Invalid);
            }
        }

        // [Constraint] the pre-issuance route's guards: success, a wait expiry or an unobservability verdict never
        //   completes a state-changing command without issuance, and a reported provider start, delivery or completion
        //   contradicts "before issuance": each is Refused(Invalid) and the command stays Admitted. An attempt on an
        //   Admitted command is Refused(Invalid) and a closed recording Refused(RecordingClosed).
        [Fact]
        public void Complete_RefusesTheNoIssuanceRoute_ForSuccessOrAReportedStartDeliveryOrCompletion()
        {
            CommandsView view = CommandValues.View(CommandValues.Fact(CommandIntent.ActivateTarget, CommandStage.Admitted));
            foreach (ObjectiveResultKind kind in new[] { ObjectiveResultKind.Succeeded, ObjectiveResultKind.WaitExpired, ObjectiveResultKind.Unobservable })
                AssertRefused(rules.Complete(view, CommandValues.Reference(), null, CommandValues.PreIssuance(kind)), RefusalExplanation.Invalid);
            AssertRefused(rules.Complete(view, CommandValues.Reference(), null, CommandValues.PreIssuance(ObjectiveResultKind.Failed, started: true)), RefusalExplanation.Invalid);
            AssertRefused(rules.Complete(view, CommandValues.Reference(), null, CommandValues.PreIssuance(ObjectiveResultKind.Failed, delivered: true)), RefusalExplanation.Invalid);
            AssertRefused(rules.Complete(view, CommandValues.Reference(), null, CommandValues.PreIssuance(ObjectiveResultKind.Failed, completed: true)), RefusalExplanation.Invalid);
            AssertRefused(rules.Complete(view, CommandValues.Reference(), CommandValues.Attempt, CommandValues.PreIssuance(ObjectiveResultKind.Failed)), RefusalExplanation.Invalid);
            AssertRefused(rules.Complete(CommandValues.View(CommandValues.Fact(CommandIntent.ActivateTarget, CommandStage.Admitted), recordingClosed: true), CommandValues.Reference(), null, CommandValues.PreIssuance(ObjectiveResultKind.Failed)), RefusalExplanation.RecordingClosed);
        }

        // [Constraint] the pre-issuance route's neighbours: a null attempt never settles an issuance that landed
        //   (Issued), an established result or an uncertainty (each Refused(Foreign), the issued attempt is required);
        //   the issued attempt still completes its own Failed; ordinary read-only completion with a null attempt is
        //   unchanged.
        [Fact]
        public void Complete_KeepsIssuedCompletedAndUncertainNeighbours_AgainstANullAttempt()
        {
            ObjectiveResult failed = CommandValues.PreIssuance(ObjectiveResultKind.Failed);
            CommandFact issued = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt);
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, CommandValues.PreIssuance(ObjectiveResultKind.Failed));
            CommandFact uncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.DeliveryUnconfirmed);

            AssertRefused(rules.Complete(CommandValues.View(issued), CommandValues.Reference(), null, failed), RefusalExplanation.Foreign);
            AssertRefused(rules.Complete(CommandValues.View(completed), CommandValues.Reference(), null, failed), RefusalExplanation.Foreign);
            AssertRefused(rules.Complete(CommandValues.View(uncertain), CommandValues.Reference(), null, failed), RefusalExplanation.Foreign);
            Assert.Equal(DecisionKind.Proposed, rules.Complete(CommandValues.View(issued), CommandValues.Reference(), CommandValues.Attempt, failed).Kind);
            Assert.Equal(DecisionKind.Proposed, rules.Complete(CommandValues.View(CommandValues.Fact(CommandIntent.VerifyProperty, CommandStage.Admitted)), CommandValues.Reference(), null, CommandValues.Result(ObjectiveResultKind.Succeeded)).Kind);
        }

        // [Constraint] exact retry is total over every value the codecs keep: a payload with a null element in its
        //   details, cells, diagnostics and polls is NoChange against an equal rebuilt one (result and uncertainty),
        //   and the same payload with a real element where the null was is Refused(Conflict), never an exception.
        [Fact]
        public void ExactRetry_IsTotalOverNullElements_AndAChangedNullElementIsAConflict()
        {
            CommandFact completed = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, new RichResult { Second = true }.Build());
            CommandFact uncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.CompletionUnobserved, observations: new RichResult { Second = true }.BuildObservations());

            AssertNoChange(rules.Complete(CommandValues.View(completed), CommandValues.Reference(), CommandValues.Attempt, new RichResult { Second = true }.Build()), completed);
            AssertNoChange(rules.MarkUncertain(CommandValues.View(uncertain), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, new RichResult { Second = true }.BuildObservations()), uncertain);
            AssertRefused(rules.Complete(CommandValues.View(completed), CommandValues.Reference(), CommandValues.Attempt, new RichResult { Second = true, SecondIsNull = false }.Build()), RefusalExplanation.Conflict);
            AssertRefused(rules.MarkUncertain(CommandValues.View(uncertain), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, new RichResult { Second = true, SecondIsNull = false }.BuildObservations()), RefusalExplanation.Conflict);
            AssertRefused(rules.MarkUncertain(CommandValues.View(uncertain), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, new RichResult().BuildObservations()), RefusalExplanation.Conflict);
        }

        // [Constraint] an absent Elapsed (no duration from the retained coordinates) and a measured zero are different
        //   observations: each retries exactly against itself and conflicts with the other, for a result and for an
        //   uncertainty alike.
        [Fact]
        public void ExactRetry_KeepsAnAbsentElapsedDistinctFromAMeasuredZero()
        {
            CommandFact absentResult = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, new RichResult { Elapsed = null }.Build());
            CommandFact zeroResult = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Completed, CommandValues.Attempt, new RichResult { Elapsed = TimeSpan.Zero }.Build());
            CommandFact absentUncertain = CommandValues.Fact(CommandIntent.Navigate, CommandStage.Uncertain, CommandValues.Attempt, null, UncertaintyKind.CompletionUnobserved, observations: new RichResult { Elapsed = null }.BuildObservations());

            AssertNoChange(rules.Complete(CommandValues.View(absentResult), CommandValues.Reference(), CommandValues.Attempt, new RichResult { Elapsed = null }.Build()), absentResult);
            AssertNoChange(rules.Complete(CommandValues.View(zeroResult), CommandValues.Reference(), CommandValues.Attempt, new RichResult { Elapsed = TimeSpan.Zero }.Build()), zeroResult);
            AssertRefused(rules.Complete(CommandValues.View(absentResult), CommandValues.Reference(), CommandValues.Attempt, new RichResult { Elapsed = TimeSpan.Zero }.Build()), RefusalExplanation.Conflict);
            AssertRefused(rules.Complete(CommandValues.View(zeroResult), CommandValues.Reference(), CommandValues.Attempt, new RichResult { Elapsed = null }.Build()), RefusalExplanation.Conflict);
            AssertNoChange(rules.MarkUncertain(CommandValues.View(absentUncertain), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, new RichResult { Elapsed = null }.BuildObservations()), absentUncertain);
            AssertRefused(rules.MarkUncertain(CommandValues.View(absentUncertain), CommandValues.Reference(), CommandValues.Attempt, UncertaintyKind.CompletionUnobserved, new RichResult { Elapsed = TimeSpan.Zero }.BuildObservations()), RefusalExplanation.Conflict);
        }

        // [Constraint] a recorded result always carries its observations: one without them is Refused(Invalid) on
        //   every route (issued, read-only and pre-issuance), never stored.
        [Fact]
        public void Complete_RefusesInvalid_ForAResultWithoutObservations()
        {
            var bare = new ObjectiveResult(ObjectiveResultKind.Failed, null);
            AssertRefused(rules.Complete(CommandValues.View(CommandValues.Fact(CommandIntent.Navigate, CommandStage.Issued, CommandValues.Attempt)), CommandValues.Reference(), CommandValues.Attempt, bare), RefusalExplanation.Invalid);
            AssertRefused(rules.Complete(CommandValues.View(CommandValues.Fact(CommandIntent.VerifyProperty, CommandStage.Admitted)), CommandValues.Reference(), null, bare), RefusalExplanation.Invalid);
            AssertRefused(rules.Complete(CommandValues.View(CommandValues.Fact(CommandIntent.Navigate, CommandStage.Admitted)), CommandValues.Reference(), null, bare), RefusalExplanation.Invalid);
        }
    }
}
