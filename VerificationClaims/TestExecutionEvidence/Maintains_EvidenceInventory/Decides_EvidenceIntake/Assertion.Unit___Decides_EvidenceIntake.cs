// ◆ Unit cases for the intake decisions over closed values: producer registration and retirement, candidate identity,
//   frozen requirement, qualification binding and bounds, and gap recording.
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    // [Constraint] Expectations come from the IIntakeRules Constraints (identity by occurrence, owner-frozen
    //   requirement, fence by retirement, the admitted JPEG uses and bounds, REQ-045 reserve priority) and the box
    //   Constraints. No store, gate, clock or ambient service.
    public sealed class Decides_EvidenceIntakeUnitTest
    {
        private readonly IIntakeRules rules = new IntakeRules();

        private static void AssertRefused(IntakeDecision decision, EvidenceRefusal why)
        {
            Assert.Equal(IntakeDecisionKind.Refused, decision.Kind);
            Assert.Equal(why, decision.Refusal);
            Assert.Null(decision.Proposal);
        }

        private static void AssertRefused(RetirementDecision decision, EvidenceRefusal why)
        {
            Assert.Equal(RetirementDecisionKind.Refused, decision.Kind);
            Assert.Equal(why, decision.Refusal);
            Assert.Null(decision.Proposal);
        }

        private static ImmutableArray<ProducerSummary> One(ProducerSummary producer) { return ImmutableArray.Create(producer); }

        [Fact]
        public void Register_ProposesTheProducerRegistered_WhenItIsNew()
        {
            IntakeDecision decision = rules.Register(IntakeValues.View(ImmutableArray<ProducerSummary>.Empty), IntakeValues.Producer());

            Assert.Equal(IntakeDecisionKind.Proposed, decision.Kind);
            Assert.Equal(ProducerStanding.Registered, decision.Proposal.Producer.Standing);
            Assert.Equal("capture", decision.Proposal.Producer.Producer.ProducerId);
            Assert.Null(decision.Proposal.Producer.RetiredBy);
            Assert.Null(decision.Proposal.Item);
        }

        [Fact]
        public void Register_AnswersExisting_WhenTheSameProducerIsRegistered()
        {
            ProducerSummary recorded = IntakeValues.Registered();

            IntakeDecision decision = rules.Register(IntakeValues.View(One(recorded)), IntakeValues.Producer());

            Assert.Equal(IntakeDecisionKind.NoChange, decision.Kind);
            Assert.Same(recorded, decision.Proposal.Producer);
        }

        [Fact]
        public void Register_RefusesProducerRetired_WhenThatProducerIsRetired()
        {
            AssertRefused(rules.Register(IntakeValues.View(One(IntakeValues.Retired())), IntakeValues.Producer()), EvidenceRefusal.ProducerRetired);
        }

        [Fact]
        public void Register_ProposesANewProducer_WhenOnlyTheGenerationDiffersFromARetiredOne()
        {
            IntakeDecision decision = rules.Register(IntakeValues.View(One(IntakeValues.Retired())), IntakeValues.Producer(generation: 2));

            Assert.Equal(IntakeDecisionKind.Proposed, decision.Kind);
            Assert.Equal(2, decision.Proposal.Producer.Producer.Generation);
        }

        [Fact]
        public void Register_RefusesForeign_WhenTheProducerNamesAnotherExecution()
        {
            AssertRefused(rules.Register(IntakeValues.View(ImmutableArray<ProducerSummary>.Empty), IntakeValues.Producer(execution: "exec-2")), EvidenceRefusal.Foreign);
        }

        [Fact]
        public void Register_RefusesHandoffBound_WhenANewProducerArrivesAfterTheHandoff()
        {
            AssertRefused(rules.Register(IntakeValues.View(ImmutableArray<ProducerSummary>.Empty, handoffBound: true), IntakeValues.Producer()), EvidenceRefusal.HandoffBound);
        }

        [Fact]
        public void Retire_ProposesRetirementWithOnlyTheUnrecordedGapsAndTheRequesterPurpose_WhenRegistered()
        {
            EvidenceGap recorded = IntakeValues.Gap("gap-1");
            EvidenceGap fresh = IntakeValues.Gap("gap-2");
            var view = new ProducerRetirementView(IntakeValues.ExecutionId, 5, IntakeValues.Registered(), ImmutableArray.Create(recorded), GrantPurpose.Recovery);

            RetirementDecision decision = rules.Retire(view, IntakeValues.Producer(), ImmutableArray.Create(IntakeValues.Gap("gap-1"), fresh));

            Assert.Equal(RetirementDecisionKind.Proposed, decision.Kind);
            Assert.Equal(GrantPurpose.Recovery, decision.Proposal.RetiredBy);
            Assert.Single(decision.Proposal.NewGaps);
            Assert.Equal("gap-2", decision.Proposal.NewGaps[0].GapId);
        }

        [Fact]
        public void Retire_AnswersExistingWithoutAProposal_WhenRetiredAndEveryFinalGapIsRecordedEqual()
        {
            var view = new ProducerRetirementView(IntakeValues.ExecutionId, 5, IntakeValues.Retired(by: GrantPurpose.Recovery), ImmutableArray.Create(IntakeValues.Gap("gap-1")), GrantPurpose.Live);

            RetirementDecision decision = rules.Retire(view, IntakeValues.Producer(), ImmutableArray.Create(IntakeValues.Gap("gap-1")));

            Assert.Equal(RetirementDecisionKind.Existing, decision.Kind);
            Assert.Null(decision.Proposal);
        }

        [Fact]
        public void Retire_RefusesConflict_WhenARecordedGapIdArrivesWithDifferentContent()
        {
            var view = new ProducerRetirementView(IntakeValues.ExecutionId, 5, IntakeValues.Registered(), ImmutableArray.Create(IntakeValues.Gap("gap-1")), GrantPurpose.Live);

            AssertRefused(rules.Retire(view, IntakeValues.Producer(), ImmutableArray.Create(IntakeValues.Gap("gap-1", diagnostics: "changed"))), EvidenceRefusal.Conflict);
        }

        [Fact]
        public void Retire_RefusesConflict_WhenAGapIsNewAfterRetirement()
        {
            var view = new ProducerRetirementView(IntakeValues.ExecutionId, 5, IntakeValues.Retired(), ImmutableArray<EvidenceGap>.Empty, GrantPurpose.Live);

            AssertRefused(rules.Retire(view, IntakeValues.Producer(), ImmutableArray.Create(IntakeValues.Gap("gap-9"))), EvidenceRefusal.Conflict);
        }

        [Fact]
        public void Retire_ProposesRetirement_WhenTheProducerNeverRegistered_SoALateRegistrationIsFenced()
        {
            var view = new ProducerRetirementView(IntakeValues.ExecutionId, 5, null, ImmutableArray<EvidenceGap>.Empty, GrantPurpose.Live);

            RetirementDecision decision = rules.Retire(view, IntakeValues.Producer(), ImmutableArray.Create(IntakeValues.Gap("gap-1")));
            IntakeDecision late = rules.Register(IntakeValues.View(One(new ProducerSummary(decision.Proposal.Producer, ProducerStanding.Retired, decision.Proposal.RetiredBy))), IntakeValues.Producer());

            Assert.Equal(RetirementDecisionKind.Proposed, decision.Kind);
            Assert.Single(decision.Proposal.NewGaps);
            Assert.Equal(GrantPurpose.Live, decision.Proposal.RetiredBy);
            AssertRefused(late, EvidenceRefusal.ProducerRetired);
        }

        [Fact]
        public void Retire_RefusesInvalid_WhenTheFinalGapsAreMissingOrOneIdRepeatsWithOtherContent()
        {
            var view = new ProducerRetirementView(IntakeValues.ExecutionId, 5, IntakeValues.Registered(), ImmutableArray<EvidenceGap>.Empty, GrantPurpose.Live);

            AssertRefused(rules.Retire(view, IntakeValues.Producer(), default(ImmutableArray<EvidenceGap>)), EvidenceRefusal.Invalid);
            AssertRefused(rules.Retire(view, IntakeValues.Producer(), ImmutableArray.Create(IntakeValues.Gap("gap-1"), IntakeValues.Gap("gap-1", diagnostics: "other"))), EvidenceRefusal.Invalid);
        }

        [Fact]
        public void Retire_ProposesRetirementWithNoGaps_WhenTheFinalGapsArePresentButEmpty_OrOneIdRepeatsEqually()
        {
            var view = new ProducerRetirementView(IntakeValues.ExecutionId, 5, IntakeValues.Registered(), ImmutableArray<EvidenceGap>.Empty, GrantPurpose.Live);

            RetirementDecision empty = rules.Retire(view, IntakeValues.Producer(), ImmutableArray<EvidenceGap>.Empty);
            RetirementDecision repeated = rules.Retire(view, IntakeValues.Producer(), ImmutableArray.Create(IntakeValues.Gap("gap-1"), IntakeValues.Gap("gap-1")));

            Assert.Equal(RetirementDecisionKind.Proposed, empty.Kind);
            Assert.Empty(empty.Proposal.NewGaps);
            Assert.Equal(RetirementDecisionKind.Proposed, repeated.Kind);
            Assert.Single(repeated.Proposal.NewGaps);
        }

        [Fact]
        public void Accept_ProposesANewItemWithTheFrozenRequirement_WhenTheOccurrenceIsNew()
        {
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()), acceptedBytes: 300, acceptedFrames: 3);

            IntakeDecision decision = rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window()), IntakeValues.Qualified());

            Assert.Equal(IntakeDecisionKind.Proposed, decision.Kind);
            Assert.Equal(EvidenceRequirement.Required, decision.Requirement);
            Assert.True(decision.Proposal.NewPayload);
            ItemSummary item = decision.Proposal.Item;
            Assert.Equal("item-1", item.Item.ItemId);
            Assert.Equal(6, item.Item.InventoryRevision);
            Assert.Equal("item-1-r6", item.Item.Generation);
            Assert.Equal(IntakeValues.Length, item.Item.Length);
            Assert.Equal(IntakeValues.Sha, item.Item.Sha256);
            Assert.Equal("frame-1", item.Occurrence.OccurrenceId);
            Assert.Single(item.Uses);
            Assert.Equal(EvidenceRequirement.Required, item.Uses[0].Requirement);
            Assert.Equal("w-1", item.Uses[0].WindowId);
            Assert.False(item.RetirementMarked);
        }

        [Fact]
        public void Accept_AnswersExistingForTheSameItem_WhenTheOccurrenceAndUseAreAlreadyRecorded()
        {
            ItemSummary recorded = IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Window(), EvidenceRequirement.Required)));
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(recorded));

            IntakeDecision decision = rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window()), IntakeValues.Qualified());

            Assert.Equal(IntakeDecisionKind.NoChange, decision.Kind);
            Assert.Same(recorded, decision.Proposal.Item);
            Assert.False(decision.Proposal.NewPayload);
            Assert.Equal(EvidenceRequirement.Required, decision.Requirement);
        }

        [Fact]
        public void Accept_AppendsTheUseWithoutAPayload_WhenARecordedOccurrenceServesAnotherWindowOrAStill()
        {
            ItemSummary recorded = IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Window(), EvidenceRequirement.Required)));
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(recorded), acceptedBytes: 100, acceptedFrames: 1);

            IntakeDecision window = rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window("w-2", TriggerClass.ContinuedFailure)), IntakeValues.Qualified());
            IntakeDecision still = rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still()), IntakeValues.Qualified());

            Assert.Equal(IntakeDecisionKind.Proposed, window.Kind);
            Assert.False(window.Proposal.NewPayload);
            Assert.Same(recorded.Item, window.Proposal.Item.Item);
            Assert.Equal(2, window.Proposal.Item.Uses.Length);
            Assert.Equal("w-1", window.Proposal.Item.Uses[0].WindowId);
            Assert.Equal(EvidenceRequirement.Optional, window.Proposal.Item.Uses[1].Requirement);
            Assert.Equal(EvidenceRequirement.Optional, window.Requirement);
            Assert.Equal(IntakeDecisionKind.Proposed, still.Kind);
            Assert.False(still.Proposal.NewPayload);
            Assert.Equal(ItemRole.AdmittedStill, still.Proposal.Item.Uses[1].Role);
            Assert.Equal(EvidenceRequirement.Required, still.Requirement);
        }

        [Fact]
        public void Accept_RefusesConflict_WhenTheRecordedOccurrenceIdArrivesWithAnyOtherImmutableFact()
        {
            ItemSummary recorded = IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Window(), EvidenceRequirement.Required)));
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(recorded));
            PolicyTerms terms = IntakeValues.Terms();

            AssertRefused(rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence(sha: IntakeValues.OtherSha), IntakeValues.Window("w-2")), IntakeValues.Qualified(sha: IntakeValues.OtherSha)), EvidenceRefusal.Conflict);
            AssertRefused(rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence(tick: 11), IntakeValues.Window("w-2")), IntakeValues.Qualified()), EvidenceRefusal.Conflict);
            AssertRefused(rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence(held: true), IntakeValues.Window("w-2")), IntakeValues.Qualified()), EvidenceRefusal.Conflict);
            AssertRefused(rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence(session: "s-2"), IntakeValues.Window("w-2")), IntakeValues.Qualified()), EvidenceRefusal.Conflict);
        }

        [Fact]
        public void Accept_ProposesASecondItem_WhenEqualBytesArriveAsAnotherOccurrence()
        {
            ItemSummary recorded = IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Window(), EvidenceRequirement.Required)));
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(recorded), acceptedBytes: 100, acceptedFrames: 1);

            IntakeDecision decision = rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence("frame-2", tick: 20, held: true), IntakeValues.Window()), IntakeValues.Qualified());

            Assert.Equal(IntakeDecisionKind.Proposed, decision.Kind);
            Assert.True(decision.Proposal.NewPayload);
            Assert.Equal("item-2", decision.Proposal.Item.Item.ItemId);
            Assert.True(decision.Proposal.Item.Occurrence.Held);
        }

        [Fact]
        public void Accept_RefusesInputRetired_WhenANewUseNamesAnOccurrenceMarkedOrDeleted()
        {
            ImmutableArray<ItemUse> uses = ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Window(), EvidenceRequirement.Required));
            IntakeView marked = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(IntakeValues.Item("item-1", IntakeValues.Occurrence(), uses, marked: true)));
            IntakeView deleted = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(IntakeValues.Item("item-1", IntakeValues.Occurrence(), uses, deleted: true)));

            AssertRefused(rules.Accept(marked, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still()), IntakeValues.Qualified()), EvidenceRefusal.InputRetired);
            AssertRefused(rules.Accept(deleted, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still()), IntakeValues.Qualified()), EvidenceRefusal.InputRetired);
        }

        [Fact]
        public void Accept_RefusesProducerRetiredForNewWork_ButAnswersAnEqualRetryExisting_AfterRetirement()
        {
            ItemSummary recorded = IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Window(), EvidenceRequirement.Required)));
            IntakeView view = IntakeValues.View(One(IntakeValues.Retired()), ImmutableArray.Create(recorded));
            PolicyTerms terms = IntakeValues.Terms();

            IntakeDecision retry = rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window()), IntakeValues.Qualified());

            Assert.Equal(IntakeDecisionKind.NoChange, retry.Kind);
            AssertRefused(rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window("w-2")), IntakeValues.Qualified()), EvidenceRefusal.ProducerRetired);
            AssertRefused(rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence("frame-2"), IntakeValues.Window()), IntakeValues.Qualified()), EvidenceRefusal.ProducerRetired);
        }

        [Fact]
        public void Accept_RefusesInvalid_WhenTheProducerIsUnregistered_AndForeign_WhenItNamesAnotherExecution()
        {
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()));

            AssertRefused(rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window(), IntakeValues.Producer(generation: 2)), IntakeValues.Qualified()), EvidenceRefusal.Invalid);
            AssertRefused(rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window(), IntakeValues.Producer(execution: "exec-2")), IntakeValues.Qualified()), EvidenceRefusal.Foreign);
        }

        [Fact]
        public void Accept_RefusesQualificationRefused_WhenTheQualificationIsAbsentOrBindsOtherBytes()
        {
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()));
            CandidateRequest request = IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window());
            PolicyTerms terms = IntakeValues.Terms();

            AssertRefused(rules.Accept(view, terms, request, null), EvidenceRefusal.QualificationRefused);
            AssertRefused(rules.Accept(view, terms, request, IntakeValues.Qualified(sha: IntakeValues.OtherSha)), EvidenceRefusal.QualificationRefused);
            AssertRefused(rules.Accept(view, terms, request, IntakeValues.Qualified(length: IntakeValues.Length + 1)), EvidenceRefusal.QualificationRefused);
            AssertRefused(rules.Accept(view, terms, request, IntakeValues.Qualified(kind: Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.RepresentationKind.Mp4)), EvidenceRefusal.QualificationRefused);
        }

        [Fact]
        public void Accept_RefusesInvalid_WhenTheUseHasNoFrozenObligation_AndUsesThePerRunStill_WhenNoClassIsNamed()
        {
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()));
            PolicyTerms terms = IntakeValues.Terms();

            AssertRefused(rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window(triggerClass: TriggerClass.ExecutionTimeout)), IntakeValues.Qualified()), EvidenceRefusal.Invalid);
            AssertRefused(rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still(TriggerClass.ContinuedFailure)), IntakeValues.Qualified()), EvidenceRefusal.Invalid);
            IntakeDecision perRun = rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still()), IntakeValues.Qualified());
            IntakeDecision classed = rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still(TriggerClass.BlockingFailure)), IntakeValues.Qualified());

            Assert.Equal(EvidenceRequirement.Required, perRun.Requirement);
            Assert.Equal(EvidenceRequirement.Optional, classed.Requirement);
        }

        [Fact]
        public void Accept_RefusesInvalid_ForTextDiagnosticLifecycleAndOutputIntake()
        {
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()));
            PolicyTerms terms = IntakeValues.Terms();
            SourceOccurrence occurrence = IntakeValues.Occurrence();

            AssertRefused(rules.Accept(view, terms, IntakeValues.Candidate(occurrence, IntakeValues.Window(), kind: CandidateKind.Utf8Text), IntakeValues.Qualified()), EvidenceRefusal.Invalid);
            AssertRefused(rules.Accept(view, terms, IntakeValues.Candidate(occurrence, new ItemUse(ItemRole.Diagnostic, EvidenceRequirement.Optional, null, "", null)), IntakeValues.Qualified()), EvidenceRefusal.Invalid);
            AssertRefused(rules.Accept(view, terms, IntakeValues.Candidate(occurrence, new ItemUse(ItemRole.Lifecycle, EvidenceRequirement.Optional, null, "", null)), IntakeValues.Qualified()), EvidenceRefusal.Invalid);
            AssertRefused(rules.Accept(view, terms, IntakeValues.Candidate(occurrence, new ItemUse(ItemRole.VideoOutput, EvidenceRequirement.Optional, null, "w-1", TriggerClass.BlockingFailure), kind: CandidateKind.Mp4), IntakeValues.Qualified(kind: Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.RepresentationKind.Mp4)), EvidenceRefusal.Invalid);
        }

        [Fact]
        public void Accept_RefusesOverBound_AtTheExecutionFrameBound_AndAcceptsJustBelowIt()
        {
            PolicyTerms terms = IntakeValues.Terms(maxExecutionFrames: 4);
            CandidateRequest request = IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window());

            Assert.Equal(IntakeDecisionKind.Proposed, rules.Accept(IntakeValues.View(One(IntakeValues.Registered()), acceptedFrames: 3), terms, request, IntakeValues.Qualified()).Kind);
            AssertRefused(rules.Accept(IntakeValues.View(One(IntakeValues.Registered()), acceptedFrames: 4), terms, request, IntakeValues.Qualified()), EvidenceRefusal.OverBound);
        }

        [Fact]
        public void Accept_KeepsTheRequiredReserveFromOptionalWork_AndRefusesAnyWorkPastTheByteBound()
        {
            PolicyTerms terms = IntakeValues.Terms(evidenceByteBound: 1000, reserve: 100);
            CandidateRequest required = IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window());
            CandidateRequest optional = IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window(triggerClass: TriggerClass.ContinuedFailure));

            Assert.Equal(IntakeDecisionKind.Proposed, rules.Accept(IntakeValues.View(One(IntakeValues.Registered()), acceptedBytes: 900), terms, required, IntakeValues.Qualified()).Kind);
            AssertRefused(rules.Accept(IntakeValues.View(One(IntakeValues.Registered()), acceptedBytes: 901), terms, required, IntakeValues.Qualified()), EvidenceRefusal.OverBound);
            Assert.Equal(IntakeDecisionKind.Proposed, rules.Accept(IntakeValues.View(One(IntakeValues.Registered()), acceptedBytes: 800), terms, optional, IntakeValues.Qualified()).Kind);
            AssertRefused(rules.Accept(IntakeValues.View(One(IntakeValues.Registered()), acceptedBytes: 801), terms, optional, IntakeValues.Qualified()), EvidenceRefusal.OverBound);
        }

        [Fact]
        public void Accept_RefusesOverBound_WhenOneJpegExceedsTheFrozenPayloadBound_AndAcceptsOneExactlyAtIt()
        {
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()));
            CandidateRequest request = IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window());

            AssertRefused(rules.Accept(view, IntakeValues.Terms(maxJpegBytes: IntakeValues.Length - 1), request, IntakeValues.Qualified()), EvidenceRefusal.OverBound);
            Assert.Equal(IntakeDecisionKind.Proposed, rules.Accept(view, IntakeValues.Terms(maxJpegBytes: IntakeValues.Length), request, IntakeValues.Qualified()).Kind);
        }

        [Fact]
        public void Accept_RefusesOverBound_WhenAnItemAlreadyServesTheFrozenWindowCount_AndConflictForARepeatedWindow()
        {
            ImmutableArray<ItemUse> two = ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Window("w-1"), EvidenceRequirement.Required), IntakeValues.Owned(IntakeValues.Window("w-2"), EvidenceRequirement.Required));
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(IntakeValues.Item("item-1", IntakeValues.Occurrence(), two)));

            AssertRefused(rules.Accept(view, IntakeValues.Terms(maxWindows: 2), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window("w-3")), IntakeValues.Qualified()), EvidenceRefusal.OverBound);
            Assert.Equal(IntakeDecisionKind.Proposed, rules.Accept(view, IntakeValues.Terms(maxWindows: 3), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window("w-3")), IntakeValues.Qualified()).Kind);
            AssertRefused(rules.Accept(view, IntakeValues.Terms(maxWindows: 3), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window("w-2", TriggerClass.ContinuedFailure)), IntakeValues.Qualified()), EvidenceRefusal.Conflict);
        }

        [Fact]
        public void Gap_ProposesANewGap_AnswersExistingWhenEqual_AndRefusesConflictWhenChanged()
        {
            IntakeView empty = IntakeValues.View(One(IntakeValues.Registered()));
            IntakeView recorded = IntakeValues.View(One(IntakeValues.Registered()), gaps: ImmutableArray.Create(IntakeValues.Gap("gap-1")));

            IntakeDecision fresh = rules.Gap(empty, IntakeValues.Producer(), IntakeValues.Gap("gap-1"));

            Assert.Equal(IntakeDecisionKind.Proposed, fresh.Kind);
            Assert.Equal("gap-1", fresh.Proposal.Gap.GapId);
            Assert.Equal(IntakeDecisionKind.NoChange, rules.Gap(recorded, IntakeValues.Producer(), IntakeValues.Gap("gap-1")).Kind);
            AssertRefused(rules.Gap(recorded, IntakeValues.Producer(), IntakeValues.Gap("gap-1", kind: GapKind.SourceNeverStarted)), EvidenceRefusal.Conflict);
        }

        [Fact]
        public void Gap_RefusesProducerRetired_AfterRetirement_AndInvalid_ForAnUnregisteredProducer()
        {
            AssertRefused(rules.Gap(IntakeValues.View(One(IntakeValues.Retired())), IntakeValues.Producer(), IntakeValues.Gap("gap-2")), EvidenceRefusal.ProducerRetired);
            AssertRefused(rules.Gap(IntakeValues.View(ImmutableArray<ProducerSummary>.Empty), IntakeValues.Producer(), IntakeValues.Gap("gap-2")), EvidenceRefusal.Invalid);
        }

        [Fact]
        public void Accept_RefusesInvalid_WhenAStillNamesAWindow_SoWindowStringsNeverMultiplyAStill()
        {
            ItemSummary recorded = IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Still(), EvidenceRequirement.Required)));
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(recorded));
            PolicyTerms terms = IntakeValues.Terms();

            for (int i = 0; i < 3; i++)
            {
                AssertRefused(rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still(windowId: "junk-" + i)), IntakeValues.Qualified()), EvidenceRefusal.Invalid);
            }
            AssertRefused(rules.Accept(IntakeValues.View(One(IntakeValues.Registered())), terms, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still(windowId: "w-1")), IntakeValues.Qualified()), EvidenceRefusal.Invalid);
            Assert.Equal(IntakeDecisionKind.NoChange, rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still()), IntakeValues.Qualified()).Kind);
            Assert.Equal(IntakeDecisionKind.NoChange, rules.Accept(view, terms, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still(windowId: null)), IntakeValues.Qualified()).Kind);
        }

        [Fact]
        public void Accept_AddsOneUsePerCommand_ForStillsOfDifferentCommands_AndAnswersEachRetryExisting()
        {
            ItemSummary recorded = IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Still(command: 3), EvidenceRequirement.Required)));
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(recorded));

            IntakeDecision other = rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still(command: 4)), IntakeValues.Qualified());
            IntakeView both = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(other.Proposal.Item));

            Assert.Equal(IntakeDecisionKind.Proposed, other.Kind);
            Assert.Equal(2, other.Proposal.Item.Uses.Length);
            Assert.Equal(4, other.Proposal.Item.Uses[1].Command.Sequence);
            Assert.Equal(IntakeDecisionKind.NoChange, rules.Accept(both, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still(command: 3)), IntakeValues.Qualified()).Kind);
            Assert.Equal(IntakeDecisionKind.NoChange, rules.Accept(both, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still(command: 4)), IntakeValues.Qualified()).Kind);
        }

        [Fact]
        public void Accept_KeepsAPerRunAndAClassedStillAsTwoUses_WithTheirOwnFrozenRequirements()
        {
            ItemSummary recorded = IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Still(), EvidenceRequirement.Required)));
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(recorded));

            IntakeDecision classed = rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still(TriggerClass.BlockingFailure)), IntakeValues.Qualified());

            Assert.Equal(IntakeDecisionKind.Proposed, classed.Kind);
            Assert.Equal(EvidenceRequirement.Required, classed.Proposal.Item.Uses[0].Requirement);
            Assert.Equal(EvidenceRequirement.Optional, classed.Proposal.Item.Uses[1].Requirement);
            Assert.Equal(TriggerClass.BlockingFailure, classed.Proposal.Item.Uses[1].TriggerClass);
        }

        [Fact]
        public void Accept_CountsOnlyWindowUsesAgainstTheFrozenWindowCount()
        {
            ItemUse still = IntakeValues.Owned(IntakeValues.Still(), EvidenceRequirement.Required);
            ItemUse w1 = IntakeValues.Owned(IntakeValues.Window("w-1"), EvidenceRequirement.Required);
            ItemUse w2 = IntakeValues.Owned(IntakeValues.Window("w-2"), EvidenceRequirement.Required);
            PolicyTerms terms = IntakeValues.Terms(maxWindows: 2);
            IntakeView stillAndOne = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(still, w1))));
            IntakeView twoWindows = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(w1, w2))));

            Assert.Equal(IntakeDecisionKind.Proposed, rules.Accept(stillAndOne, terms, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window("w-2")), IntakeValues.Qualified()).Kind);
            Assert.Equal(IntakeDecisionKind.Proposed, rules.Accept(twoWindows, terms, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still()), IntakeValues.Qualified()).Kind);
            AssertRefused(rules.Accept(twoWindows, terms, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window("w-3")), IntakeValues.Qualified()), EvidenceRefusal.OverBound);
        }

        [Fact]
        public void Accept_RefusesOverBound_ForAFirstWindowUse_WhenNoWindowIsFrozen_AndAcceptsItWhenOneIs()
        {
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()));
            CandidateRequest request = IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window());

            AssertRefused(rules.Accept(view, IntakeValues.Terms(maxWindows: 0), request, IntakeValues.Qualified()), EvidenceRefusal.OverBound);
            Assert.Equal(IntakeDecisionKind.Proposed, rules.Accept(view, IntakeValues.Terms(maxWindows: 1), request, IntakeValues.Qualified()).Kind);
        }

        [Fact]
        public void Accept_AdmitsANewStill_WhenNoWindowIsFrozen_BecauseOnlyWindowUsesCountAgainstTheWindowBound()
        {
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()));

            IntakeDecision still = rules.Accept(view, IntakeValues.Terms(maxWindows: 0), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still()), IntakeValues.Qualified());

            Assert.Equal(IntakeDecisionKind.Proposed, still.Kind);
            Assert.True(still.Proposal.NewPayload);
        }

        [Fact]
        public void Accept_AnswersExisting_ForAnEqualRetryOnAnItemMarkedOrDeletedForRetirement()
        {
            ImmutableArray<ItemUse> uses = ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Window(), EvidenceRequirement.Required));
            IntakeView marked = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(IntakeValues.Item("item-1", IntakeValues.Occurrence(), uses, marked: true)));
            IntakeView deleted = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(IntakeValues.Item("item-1", IntakeValues.Occurrence(), uses, deleted: true)));

            Assert.Equal(IntakeDecisionKind.NoChange, rules.Accept(marked, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window()), IntakeValues.Qualified()).Kind);
            Assert.Equal(IntakeDecisionKind.NoChange, rules.Accept(deleted, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window()), IntakeValues.Qualified()).Kind);
        }

        [Fact]
        public void Retire_RefusesInvalid_WhenTheRecordedSummaryNamesAnotherProducer()
        {
            var view = new ProducerRetirementView(IntakeValues.ExecutionId, 5, IntakeValues.Registered(IntakeValues.Producer(generation: 2)), ImmutableArray<EvidenceGap>.Empty, GrantPurpose.Live);

            AssertRefused(rules.Retire(view, IntakeValues.Producer(), ImmutableArray<EvidenceGap>.Empty), EvidenceRefusal.Invalid);
        }

        [Fact]
        public void Accept_RefusesForeign_WhenTheUseNamesACommandOfAnotherExecution_AndAcceptsItsOwnExecutionsCommand()
        {
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()));
            var foreign = new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Optional, new Mega.TestExecution.Maintains_ExecutionRecord.CommandReference("exec-2", "adm-3", 3), "w-1", TriggerClass.BlockingFailure);

            AssertRefused(rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), foreign), IntakeValues.Qualified()), EvidenceRefusal.Foreign);
            Assert.Equal(IntakeDecisionKind.Proposed, rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window()), IntakeValues.Qualified()).Kind);
        }

        [Fact]
        public void Accept_RefusesInvalid_ForAVideoInputWithoutATriggerClassOrAWindow()
        {
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()));
            var noClass = new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Optional, IntakeValues.Command(), "w-1", null);
            var noWindow = new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Optional, IntakeValues.Command(), "", TriggerClass.BlockingFailure);

            AssertRefused(rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), noClass), IntakeValues.Qualified()), EvidenceRefusal.Invalid);
            AssertRefused(rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), noWindow), IntakeValues.Qualified()), EvidenceRefusal.Invalid);
        }

        [Fact]
        public void Accept_RefusesConflict_WhenARecordedOccurrenceArrivesWithOnlyAnotherBindingLength()
        {
            ItemSummary recorded = IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Window(), EvidenceRequirement.Required)));
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(recorded));

            AssertRefused(rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(length: IntakeValues.Length + 1), IntakeValues.Window("w-2")), IntakeValues.Qualified(length: IntakeValues.Length + 1)), EvidenceRefusal.Conflict);
        }

        [Fact]
        public void Accept_RefusesProducerRetired_AfterTheHandoff_BecauseBindingItRequiresEveryProducerRetired()
        {
            IntakeView view = IntakeValues.View(One(IntakeValues.Retired()), handoffBound: true);

            AssertRefused(rules.Accept(view, IntakeValues.Terms(), IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window()), IntakeValues.Qualified()), EvidenceRefusal.ProducerRetired);
        }

        [Fact]
        public void Recorded_NamesTheRecordedItemAndItsRecordedRequirement_ForAnExactRetry_WithoutTermsOrQualification()
        {
            ItemSummary recorded = IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Window(), EvidenceRequirement.Required)));
            ItemSummary still = IntakeValues.Item("item-2", IntakeValues.Occurrence("frame-2"), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Still(), EvidenceRequirement.Optional)));
            IntakeView retired = IntakeValues.View(One(IntakeValues.Retired()), ImmutableArray.Create(recorded, still));

            IntakeDecision window = rules.Recorded(retired, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window()));
            IntakeDecision admitted = rules.Recorded(retired, IntakeValues.Candidate(IntakeValues.Occurrence("frame-2"), IntakeValues.Still(windowId: null)));

            Assert.Equal(IntakeDecisionKind.NoChange, window.Kind);
            Assert.Same(recorded, window.Proposal.Item);
            Assert.False(window.Proposal.NewPayload);
            Assert.Equal(EvidenceRequirement.Required, window.Requirement);
            Assert.Same(still, admitted.Proposal.Item);
            Assert.Equal(EvidenceRequirement.Optional, admitted.Requirement);
            Assert.Equal(IntakeDecisionKind.NoChange, rules.Recorded(retired, IntakeValues.Candidate(IntakeValues.Occurrence("frame-2"), IntakeValues.Still(windowId: ""))).Kind);
            Assert.Null(rules.Recorded(retired, IntakeValues.Candidate(IntakeValues.Occurrence("frame-2"), IntakeValues.Still(windowId: "junk-1"))));
        }

        [Fact]
        public void Recorded_IsNull_ForANewOccurrenceOtherContentANewUseAnotherProducerOrAnInvalidRequest()
        {
            ItemSummary recorded = IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Window(), EvidenceRequirement.Required)));
            IntakeView view = IntakeValues.View(One(IntakeValues.Registered()), ImmutableArray.Create(recorded));

            Assert.Null(rules.Recorded(view, IntakeValues.Candidate(IntakeValues.Occurrence("frame-9"), IntakeValues.Window())));
            Assert.Null(rules.Recorded(view, IntakeValues.Candidate(IntakeValues.Occurrence(sha: "other"), IntakeValues.Window())));
            Assert.Null(rules.Recorded(view, IntakeValues.Candidate(IntakeValues.Occurrence(tick: 11), IntakeValues.Window())));
            Assert.Null(rules.Recorded(view, IntakeValues.Candidate(IntakeValues.Occurrence(held: true), IntakeValues.Window())));
            Assert.Null(rules.Recorded(view, IntakeValues.Candidate(IntakeValues.Occurrence(session: "s-2"), IntakeValues.Window())));
            Assert.Null(rules.Recorded(view, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window("w-2"))));
            Assert.Null(rules.Recorded(view, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window(triggerClass: TriggerClass.ContinuedFailure))));
            Assert.Null(rules.Recorded(view, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Still())));
            Assert.Null(rules.Recorded(view, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window(), IntakeValues.Producer(2))));
            Assert.Null(rules.Recorded(view, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window(), kind: CandidateKind.Mp4)));
            Assert.Null(rules.Recorded(view, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window(), IntakeValues.Producer(execution: "exec-other"))));
            Assert.Equal(IntakeDecisionKind.NoChange, rules.Recorded(view, IntakeValues.Candidate(IntakeValues.Occurrence(), IntakeValues.Window())).Kind);
        }

        [Fact]
        public void ExecutionIdAliases_NameTheRecordedProducerAndCommand_InAcceptRecordedGapAndRegistration()
        {
            ItemSummary recorded = IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Window(), EvidenceRequirement.Required)));
            IntakeView aliasView = new IntakeView("EXEC-1", 5, One(IntakeValues.Registered()), ImmutableArray.Create(recorded), 0, 0, false, ImmutableArray<EvidenceGap>.Empty);
            ProducerRef aliasProducer = IntakeValues.Producer(execution: "EXEC-1");
            var aliasUse = new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Optional, new CommandReference("Exec-1", "adm-3", 3), "w-1", TriggerClass.BlockingFailure);
            CandidateRequest aliasRequest = IntakeValues.Candidate(IntakeValues.Occurrence(), aliasUse, aliasProducer);

            IntakeDecision accept = rules.Accept(aliasView, IntakeValues.Terms(), aliasRequest, IntakeValues.Qualified());
            IntakeDecision retry = rules.Recorded(aliasView, aliasRequest);
            IntakeDecision register = rules.Register(aliasView, aliasProducer);
            IntakeDecision gap = rules.Gap(aliasView, aliasProducer, IntakeValues.Gap("gap-9"));

            Assert.Equal(IntakeDecisionKind.NoChange, accept.Kind);
            Assert.Same(recorded, accept.Proposal.Item);
            Assert.Same(recorded, retry.Proposal.Item);
            Assert.Equal(IntakeDecisionKind.NoChange, register.Kind);
            Assert.Equal(IntakeDecisionKind.Proposed, gap.Kind);
            AssertRefused(rules.Gap(aliasView, IntakeValues.Producer(execution: "exec-2"), IntakeValues.Gap("gap-9")), EvidenceRefusal.Foreign);
            Assert.Null(rules.Recorded(aliasView, IntakeValues.Candidate(IntakeValues.Occurrence(), new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Optional, new CommandReference("EXEC-1", "ADM-3", 3), "w-1", TriggerClass.BlockingFailure), aliasProducer)));
        }

        [Fact]
        public void AnAliasSpelledRequest_MatchesAViewSpelledAsRecorded_InRegisterAcceptRecordedGapAndRetire()
        {
            ItemSummary recorded = IntakeValues.Item("item-1", IntakeValues.Occurrence(), ImmutableArray.Create(IntakeValues.Owned(IntakeValues.Window(), EvidenceRequirement.Required)));
            var view = new IntakeView(IntakeValues.ExecutionId, 5, One(IntakeValues.Registered()), ImmutableArray.Create(recorded), 0, 0, false, ImmutableArray<EvidenceGap>.Empty);
            var retirement = new ProducerRetirementView(IntakeValues.ExecutionId, 5, IntakeValues.Registered(), ImmutableArray<EvidenceGap>.Empty, GrantPurpose.Live);
            ProducerRef alias = IntakeValues.Producer(execution: "EXEC-1");
            var aliasUse = new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Optional, new CommandReference("EXEC-1", "adm-3", 3), "w-1", TriggerClass.BlockingFailure);
            CandidateRequest request = IntakeValues.Candidate(IntakeValues.Occurrence(), aliasUse, alias);

            Assert.Equal(IntakeDecisionKind.NoChange, rules.Register(view, alias).Kind);
            Assert.Equal(IntakeDecisionKind.NoChange, rules.Accept(view, IntakeValues.Terms(), request, IntakeValues.Qualified()).Kind);
            Assert.Same(recorded, rules.Recorded(view, request).Proposal.Item);
            Assert.Equal(IntakeDecisionKind.Proposed, rules.Gap(view, alias, IntakeValues.Gap("gap-9")).Kind);
            Assert.Equal(RetirementDecisionKind.Proposed, rules.Retire(retirement, alias, ImmutableArray<EvidenceGap>.Empty).Kind);
        }
        [Fact]
        public void Samples_ProposesARegisteredSamplersBatch_RequiredWithItsCount_AndRefusesEveryOtherCase()
        {
            var sampler = new ProducerRef(IntakeValues.ExecutionId, "sampler", EvidenceSourceKind.ResourceSeries, 1);
            var alias = new ProducerRef("EXEC-1", "sampler", EvidenceSourceKind.ResourceSeries, 1);
            IntakeView view = IntakeValues.View(ImmutableArray.Create(IntakeValues.Registered(sampler), IntakeValues.Registered()));

            IntakeDecision proposed = rules.Samples(view, sampler, null, 3);
            IntakeDecision viaAlias = rules.Samples(view, alias, null, 1);

            Assert.Equal(IntakeDecisionKind.Proposed, proposed.Kind);
            Assert.Equal(3, proposed.Proposal.Samples);
            Assert.Equal(EvidenceRequirement.Required, proposed.Requirement);
            Assert.Same(view.Producers[0], proposed.Proposal.Producer);
            Assert.Equal(IntakeDecisionKind.Proposed, viaAlias.Kind);
            AssertRefused(rules.Samples(view, sampler, null, 0), EvidenceRefusal.Invalid);
            AssertRefused(rules.Samples(view, IntakeValues.Producer(), null, 1), EvidenceRefusal.Invalid);
            AssertRefused(rules.Samples(view, new ProducerRef(IntakeValues.ExecutionId, "sampler", EvidenceSourceKind.ResourceSeries, 2), null, 1), EvidenceRefusal.Invalid);
            AssertRefused(rules.Samples(view, new ProducerRef("exec-2", "sampler", EvidenceSourceKind.ResourceSeries, 1), null, 1), EvidenceRefusal.Foreign);
            AssertRefused(rules.Samples(IntakeValues.View(One(IntakeValues.Retired(sampler))), sampler, null, 1), EvidenceRefusal.ProducerRetired);
            AssertRefused(rules.Samples(view, null, null, 1), EvidenceRefusal.Invalid);
        }
    }
}
