// ◆ Unit cases for Assesses_EvidenceCompleteness: expected obligations, the trigger ledger, completeness for the
//   zero-job seal, the handoff work and seal readiness.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness.ObligationValues;

// [Constraint] Owed: inline lost Held/fresh slot sampled inside a Required window is relevant even with an old image
//   time; unknown original image time does not erase the known local sample point. Late notification of earlier
//   provider loss cannot become absent; complete wholly trailing report irrelevant, crossing/unknown retained and
//   honestly unestablished.
namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    // [Constraint] Owed with the coverage adequacy branch (ObligationRules.CoverageGapId): Optional terminal footage
    //   serving a Required later failed-command trigger remains Required Incomplete when all verified alternatives
    //   have loss/unestablished coverage; healthy eligible alternative avoids a false derived gap; independent
    //   Required gap remains; outside/inside/crossing/unknown extent; own-finalized empty reports versus
    //   ProducerLost; atomic Missing survives restart; stable CoverageGapId, no derived trigger. Owed: canonical full
    //   producer-key summaries round-trip; own Live with no matching report is healthy, own crossing report is
    //   unestablished; another producer/generation's report neither hides nor adds loss; Recovery origin stays
    //   unestablished.
    // [Constraint] Expectations come from the IObligationRules Constraints and the derived identity conventions
    //   declared on ObligationRules; identities are recomputed here with ValueDigest.
    public sealed class Assesses_EvidenceCompletenessUnitTest
    {
        private readonly IObligationRules rules = new ObligationRules();

        private static EvidenceGap GapOf(CompletenessAssessment a, string id) { return a.Gaps.SingleOrDefault(g => g.GapId == id); }

        [Fact]
        public void Expected_IsTheRequiredBaselineAlone_WithoutResolvedTerms_AndOneObligationPerKeyWithThem()
        {
            ImmutableArray<EvidenceObligation> unresolved = rules.Expected(Unresolved(FrozenPolicyKind.NoConfiguredCoverage), History());
            ImmutableArray<EvidenceObligation> resolved = rules.Expected(Resolved(
                Obligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Optional),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.BlockingFailure),
                Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)), History());

            Assert.Single(unresolved);
            Assert.Equal(EvidenceSourceKind.ResourceSeries, unresolved[0].Source);
            Assert.Equal(EvidenceRequirement.Required, unresolved[0].Requirement);
            Assert.Null(unresolved[0].TriggerClass);
            Assert.Equal(3, resolved.Length);
            Assert.Equal(EvidenceRequirement.Required, resolved.Single(o => o.Source == EvidenceSourceKind.ResourceSeries).Requirement);
            Assert.Equal(TriggerClass.BlockingFailure, resolved.Single(o => o.Source == EvidenceSourceKind.FailureVideo).TriggerClass);
        }

        [Fact]
        public void Triggers_ClassifyEachSupportedFailureByItsContinuation_AndNothingElse()
        {
            FrozenPolicyResolution policy = Resolved(
                Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Optional, TriggerClass.ContinuedFailure),
                Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Optional, TriggerClass.BlockingFailure),
                Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Optional, TriggerClass.ContinuationThreshold));
            ObligationHistoryView history = History(
                Fact(1, ObjectiveResultKind.Failed, ContinuationKind.Continue),
                Fact(2, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Blocking),
                Fact(3, ObjectiveResultKind.WaitExpired, ContinuationKind.Stop, EffectiveClassification.ContinuationPermitted, softFailures: 5),
                Fact(4, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Neutral),
                Fact(5, ObjectiveResultKind.WaitExpired, ContinuationKind.Continue, EffectiveClassification.Neutral),
                Fact(6, ObjectiveResultKind.Succeeded),
                Fact(7, ObjectiveResultKind.Unobservable, ContinuationKind.Stop, EffectiveClassification.Blocking),
                Fact(8, null));

            ImmutableArray<TriggerFact> triggers = rules.Triggers(policy, history, View());

            Assert.Equal(new[] { "adm-1", "adm-2", "adm-3", "adm-4" }, triggers.Select(t => t.Source.SourceId));
            Assert.Equal(new[] { TriggerClass.ContinuedFailure, TriggerClass.BlockingFailure, TriggerClass.ContinuationThreshold, TriggerClass.BlockingFailure }, triggers.Select(t => t.TriggerClass));
            Assert.Equal(TriggerId("Command", "adm-1"), triggers[0].TriggerId);
            Assert.Equal(ContinuationKind.Continue, triggers[0].Continuation);
            Assert.Equal(Command(2).AdmissionId, triggers[1].Command.AdmissionId);
            Assert.All(triggers, t => Assert.Null(t.Requirement));
            Assert.All(triggers, t => Assert.Null(t.FootageGapId));
        }

        [Fact]
        public void Triggers_QualifyDeadlinesBoundaryLossesAndOriginalDegradation_OnlyForClassesTheTermsName()
        {
            FrozenPolicyResolution all = Resolved(
                Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.ExecutionTimeout),
                Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.InterruptionOrBoundaryLoss),
                Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.EvidenceDegradation));
            ObligationHistoryView history = History(ImmutableArray<CommandFact>.Empty, ImmutableArray.Create(
                Event("deadline", LifecycleFactKind.Deadline),
                Event("chrome", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Disconnected),
                Event("encoder", LifecycleFactKind.BoundaryObservation, BoundaryKind.Encoder, BoundaryObservationKind.StopObserved),
                Event("unknown", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Unknown),
                Event("cleanup", LifecycleFactKind.Cleanup)),
                new TerminalSnapshot("terminal-1", TerminalOutcome.Failed, 0, 6, Time(600), new TerminalBasis(BasisKind.Lifecycle, "deadline")));
            var lost = new EvidenceGap("gap-lost", Obligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional), EvidenceRequirement.Optional, GapKind.ProducerLost, null, Time(30), null, null);
            var missing = new EvidenceGap("gap-missing", Obligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional), EvidenceRequirement.Optional, GapKind.CaptureMissing, null, Time(31), null, null);
            ObligationView view = View(gaps: ImmutableArray.Create(lost, missing));

            ImmutableArray<TriggerFact> named = rules.Triggers(all, history, view);
            ImmutableArray<TriggerFact> timeoutOnly = rules.Triggers(Resolved(Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.ExecutionTimeout)), history, view);
            ImmutableArray<TriggerFact> unresolved = rules.Triggers(Unresolved(FrozenPolicyKind.Invalid), history, view);

            Assert.Equal(new[] { "deadline", "chrome", "encoder", "gap-lost" }, named.Select(t => t.Source.SourceId));
            Assert.Equal(new[] { TriggerClass.ExecutionTimeout, TriggerClass.InterruptionOrBoundaryLoss, TriggerClass.EvidenceDegradation, TriggerClass.EvidenceDegradation }, named.Select(t => t.TriggerClass));
            Assert.Equal(new[] { true, false, false, false }, named.Select(t => t.Terminal));
            Assert.Equal(TriggerId("EvidenceGap", "gap-lost"), named[3].TriggerId);
            Assert.Equal(Time(30).SourceTick, named[3].Observed.SourceTick);
            Assert.Single(timeoutOnly);
            Assert.Empty(unresolved);
        }

        [Fact]
        public void Assess_ZeroJobs_GivesEachFootageTriggerItsFootageGapOfItsOwnRequirement()
        {
            ObligationHistoryView history = History(Fact(1, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Blocking), Fact(2, ObjectiveResultKind.Failed, ContinuationKind.Continue));
            FrozenPolicyResolution policy = Resolved(
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.ContinuedFailure));
            ObligationView view = View(series: Series(3));

            CompletenessAssessment required = rules.Assess(rules.Expected(policy, history), view, history, policy);
            FrozenPolicyResolution optionalOnly = Resolved(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.ContinuedFailure));
            CompletenessAssessment optional = rules.Assess(rules.Expected(optionalOnly, history), view, history, optionalOnly);

            EvidenceGap blocking = GapOf(required, FootageId(TriggerId("Command", "adm-1")));
            EvidenceGap continued = GapOf(required, FootageId(TriggerId("Command", "adm-2")));
            Assert.Equal(EvidenceRequirement.Required, blocking.Requirement);
            Assert.Equal(GapKind.CaptureMissing, blocking.Kind);
            Assert.Equal(EvidenceRequirement.Optional, continued.Requirement);
            Assert.Equal(Completeness.Incomplete, required.Completeness);
            Assert.Single(optional.Gaps);
            Assert.Equal(Completeness.Complete, optional.Completeness);
        }

        [Fact]
        public void Assess_NamesTheBaselineNeverStarted_UntilASeriesProducerStoredASample()
        {
            FrozenPolicyResolution policy = Unresolved(FrozenPolicyKind.Unavailable);
            string id = Digest(Execution, "source-never-started", "ResourceSeries");
            ObligationView noProducer = View(series: Series(3), producers: ImmutableArray.Create(Retired(EvidenceSourceKind.BrowserFrames)));

            CompletenessAssessment none = rules.Assess(rules.Expected(policy, History()), View(), History(), policy);
            CompletenessAssessment empty = rules.Assess(rules.Expected(policy, History()), View(series: Series(0)), History(), policy);
            CompletenessAssessment unregistered = rules.Assess(rules.Expected(policy, History()), noProducer, History(), policy);
            CompletenessAssessment started = rules.Assess(rules.Expected(policy, History()), View(series: Series(1)), History(), policy);

            Assert.Equal(GapKind.SourceNeverStarted, GapOf(none, id).Kind);
            Assert.Equal(EvidenceRequirement.Required, GapOf(none, id).Requirement);
            Assert.Equal(Completeness.Incomplete, none.Completeness);
            Assert.NotNull(GapOf(empty, id));
            Assert.NotNull(GapOf(unregistered, id));
            Assert.Empty(started.Gaps);
            Assert.Equal(Completeness.Complete, started.Completeness);
        }

        [Fact]
        public void Assess_BrowserDiagnostics_CountsObservedEmptyAsPresent_AndNamesInterruptedUncollectedAndMissingResults()
        {
            FrozenPolicyResolution policy = Resolved(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required));
            ObligationHistoryView history = History(
                Fact(1, ObjectiveResultKind.Succeeded, collection: DiagnosticsCollection.Observed),
                Fact(2, ObjectiveResultKind.Succeeded, collection: DiagnosticsCollection.Interrupted),
                Fact(3, ObjectiveResultKind.Succeeded, collection: DiagnosticsCollection.NotCollected),
                Fact(4, null),
                Fact(5, ObjectiveResultKind.Succeeded, intent: CommandIntent.SetOperationTimeout, collection: DiagnosticsCollection.NotApplicable));

            CompletenessAssessment a = rules.Assess(rules.Expected(policy, history), View(series: Series(1)), history, policy);

            Assert.Null(GapOf(a, Digest(Execution, "diagnostics", "adm-1", "run")));
            Assert.Equal("Interrupted", GapOf(a, Digest(Execution, "diagnostics", "adm-2", "run")).Stage);
            Assert.Equal("NotCollected", GapOf(a, Digest(Execution, "diagnostics", "adm-3", "run")).Stage);
            Assert.Equal("NoResult", GapOf(a, Digest(Execution, "diagnostics", "adm-4", "run")).Stage);
            Assert.Null(GapOf(a, Digest(Execution, "diagnostics", "adm-5", "run")));
            Assert.Equal(3, a.Gaps.Length);
            Assert.Equal(Completeness.Incomplete, a.Completeness);
        }

        // [Constraint] an Uncertain command's own retained observations are read like a result's: an Observed span is
        //   present without any result, an Interrupted one is named with its own observation time, and one that
        //   retained none stays unknown (NoResult), never a healthy default.
        [Fact]
        public void Assess_BrowserDiagnostics_ReadsAnUncertainCommandsRetainedObservations_WithoutAResult()
        {
            FrozenPolicyResolution policy = Resolved(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required));
            ObligationHistoryView history = History(
                UncertainFact(1, DiagnosticsCollection.Observed),
                UncertainFact(2, DiagnosticsCollection.Interrupted),
                UncertainFact(3, null));

            CompletenessAssessment a = rules.Assess(rules.Expected(policy, history), View(series: Series(1)), history, policy);

            Assert.Null(GapOf(a, Digest(Execution, "diagnostics", "adm-1", "run")));
            EvidenceGap interrupted = GapOf(a, Digest(Execution, "diagnostics", "adm-2", "run"));
            Assert.Equal("Interrupted", interrupted.Stage);
            Assert.Equal(Time(22).ReceiptTick, interrupted.From.ReceiptTick);
            Assert.Equal("NoResult", GapOf(a, Digest(Execution, "diagnostics", "adm-3", "run")).Stage);
            Assert.Equal(2, a.Gaps.Length);
            Assert.Equal(Completeness.Incomplete, a.Completeness);
        }

        // [Constraint] the retained observations are selected by the stage, never by a merely present value: an
        //   Uncertain command that also holds a result is read from its own observations, a Completed one that also
        //   holds its own from its result, and an Issued or Admitted one holding both retained none (NoResult).
        [Fact]
        public void Assess_BrowserDiagnostics_SelectsTheRetainedObservationsByStage_NeverByAPresentValue()
        {
            FrozenPolicyResolution policy = Resolved(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required));
            ObligationHistoryView history = History(
                Holding(1, CommandStage.Uncertain, DiagnosticsCollection.Observed, DiagnosticsCollection.Interrupted),
                Holding(2, CommandStage.Completed, DiagnosticsCollection.Observed, DiagnosticsCollection.Interrupted),
                Holding(3, CommandStage.Issued, DiagnosticsCollection.Observed, DiagnosticsCollection.Observed),
                Holding(4, CommandStage.Admitted, DiagnosticsCollection.Observed, DiagnosticsCollection.Observed));

            CompletenessAssessment a = rules.Assess(rules.Expected(policy, history), View(series: Series(1)), history, policy);

            EvidenceGap uncertain = GapOf(a, Digest(Execution, "diagnostics", "adm-1", "run"));
            Assert.Equal("Interrupted", uncertain.Stage);
            Assert.Equal(Time(14).ReceiptTick, uncertain.From.ReceiptTick);
            Assert.Null(GapOf(a, Digest(Execution, "diagnostics", "adm-2", "run")));
            Assert.Equal("NoResult", GapOf(a, Digest(Execution, "diagnostics", "adm-3", "run")).Stage);
            Assert.Equal("NoResult", GapOf(a, Digest(Execution, "diagnostics", "adm-4", "run")).Stage);
            Assert.Equal(3, a.Gaps.Length);
        }

        [Fact]
        public void Assess_VerificationStills_ApplyOnlyToVerificationLines_AndArePresentOnlyForTheExactCommandAndScope()
        {
            FrozenPolicyResolution policy = Resolved(Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required));
            ObligationHistoryView history = History(
                Fact(1, ObjectiveResultKind.Succeeded, intent: CommandIntent.VerifyProperty),
                Fact(2, ObjectiveResultKind.Succeeded, intent: CommandIntent.VerifyCollection),
                Fact(3, ObjectiveResultKind.Succeeded, intent: CommandIntent.WaitCondition, wait: WaitIntent.Verification),
                Fact(4, ObjectiveResultKind.Succeeded, intent: CommandIntent.WaitCondition, wait: WaitIntent.Neutral),
                Fact(5, ObjectiveResultKind.Succeeded, intent: CommandIntent.EnterText));
            ObligationView view = View(series: Series(1), items: ImmutableArray.Create(
                Item("still-1", false, Still(Command(1), null)),
                Item("still-2", false, Still(Command(2), TriggerClass.BlockingFailure))));

            CompletenessAssessment a = rules.Assess(rules.Expected(policy, history), view, history, policy);

            Assert.Null(GapOf(a, Digest(Execution, "still", "adm-1", "run")));
            Assert.NotNull(GapOf(a, Digest(Execution, "still", "adm-2", "run")));
            Assert.NotNull(GapOf(a, Digest(Execution, "still", "adm-3", "run")));
            Assert.Equal(2, a.Gaps.Length);
        }

        [Fact]
        public void Assess_ClassedLifecycleCoverage_IsPerTrigger_SoTwoTriggersOfOneClassGetDistinctGaps()
        {
            FrozenPolicyResolution policy = Resolved(Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Required, TriggerClass.ContinuedFailure));
            ObligationHistoryView history = History(
                ImmutableArray.Create(Fact(1, ObjectiveResultKind.Failed), Fact(2, ObjectiveResultKind.Failed), Fact(3, ObjectiveResultKind.Failed)),
                ImmutableArray.Create(Event("cleanup-1", LifecycleFactKind.Cleanup, command: Command(1))));

            CompletenessAssessment a = rules.Assess(rules.Expected(policy, history), View(series: Series(1)), history, policy);

            string second = Digest(Execution, "lifecycle", "ContinuedFailure", TriggerId("Command", "adm-2"));
            string third = Digest(Execution, "lifecycle", "ContinuedFailure", TriggerId("Command", "adm-3"));
            Assert.Null(GapOf(a, Digest(Execution, "lifecycle", "ContinuedFailure", TriggerId("Command", "adm-1"))));
            Assert.NotNull(GapOf(a, second));
            Assert.NotNull(GapOf(a, third));
            Assert.Equal(2, a.Gaps.Length);
        }

        [Fact]
        public void Assess_PerRunLifecycle_IsMissingOnlyWithoutAnySealedLifecycleFact()
        {
            FrozenPolicyResolution policy = Resolved(Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional));
            ObligationHistoryView without = History();
            ObligationHistoryView with = History(ImmutableArray<CommandFact>.Empty, ImmutableArray.Create(Event("end", LifecycleFactKind.NormalEnd)));

            CompletenessAssessment missing = rules.Assess(rules.Expected(policy, without), View(series: Series(1)), without, policy);
            CompletenessAssessment present = rules.Assess(rules.Expected(policy, with), View(series: Series(1)), with, policy);

            Assert.Equal(EvidenceRequirement.Optional, GapOf(missing, Digest(Execution, "lifecycle", "run")).Requirement);
            Assert.Equal(Completeness.Complete, missing.Completeness);
            Assert.Empty(present.Gaps);
        }

        [Fact]
        public void Assess_ReachesTheOwedCoverageBranch_ForAFootageTriggerWithAVerifiedJob_InsteadOfAnsweringGreen()
        {
            FrozenPolicyResolution policy = Resolved(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure));
            ObligationHistoryView history = History(Fact(1, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Blocking));
            EvidenceReference output = Item("video-1", false, new ItemUse(ItemRole.VideoOutput, EvidenceRequirement.Required, null, null, null)).Item;
            ObligationView verified = View(series: Series(1), jobs: ImmutableArray.Create(Job("job-1", TriggerId("Command", "adm-1"), JobDisposition.Completed, output)));
            ObligationView failed = View(series: Series(1), jobs: ImmutableArray.Create(Job("job-1", TriggerId("Command", "adm-1"), JobDisposition.Irrecoverable, null)));

            CompletenessAssessment noVerified = rules.Assess(rules.Expected(policy, history), failed, history, policy);

            Assert.Throws<NotImplementedException>(() => rules.Assess(rules.Expected(policy, history), verified, history, policy));
            Assert.NotNull(GapOf(noVerified, FootageId(TriggerId("Command", "adm-1"))));
            Assert.Equal(Completeness.Incomplete, noVerified.Completeness);
        }

        [Fact]
        public void HandoffWork_FreezesJobSealPublishAndTemporaryFramesCleanup_AndIsOwedWhileAProducerIsUnretired()
        {
            EvidenceReference frame = Item("frame-1", false, Input(EvidenceRequirement.Required)).Item;
            ObligationView view = View(jobs: ImmutableArray.Create(Job("job-1", "trig-1", JobDisposition.Processing, null, frame), Job("job-2", "trig-2", JobDisposition.Completed, frame, frame)));
            var open = new ProducerSummary(Producer(EvidenceSourceKind.ResourceSeries), ProducerStanding.Registered, null);

            HandoffDecision kept = rules.HandoffWork(view, "terminal-1", false);
            HandoffDecision removed = rules.HandoffWork(View(), "terminal-1", true);
            HandoffDecision owed = rules.HandoffWork(View(producers: ImmutableArray.Create(open)), "terminal-1", true);

            Assert.Equal(new[] { OwedWorkKind.Job, OwedWorkKind.Seal, OwedWorkKind.Publish, OwedWorkKind.Cleanup }, kept.Proposal.Work.Select(w => w.Kind));
            Assert.Equal("job-1", kept.Proposal.Work[0].Job.JobId);
            Assert.Equal("frame-1", kept.Proposal.Work[0].Pins.Single().ItemId);
            Assert.Equal(2, kept.Proposal.FrozenJobCount);
            Assert.Equal("terminal-1", kept.Proposal.TerminalIdentity);
            Assert.Equal(CleanupKind.TemporaryFrames, kept.TemporaryFrames.Kind);
            Assert.Equal(Digest(Execution, "cleanup", "TemporaryFrames"), kept.TemporaryFrames.DutyId);
            Assert.False(kept.TemporaryFrames.Done);
            Assert.Equal(new[] { OwedWorkKind.Seal, OwedWorkKind.Publish }, removed.Proposal.Work.Select(w => w.Kind));
            Assert.Null(removed.TemporaryFrames);
            Assert.Equal(HandoffOwedReason.ProducersNotRetired, owed.Owed);
            Assert.Null(owed.Proposal);
        }

        [Fact]
        public void SealReadiness_AnswersEveryUnmetPrerequisite_ThenPayloadUnverified_BeforeProposingAnything()
        {
            ObligationHistoryView history = History();
            FrozenPolicyResolution policy = Unresolved(FrozenPolicyKind.NoConfiguredCoverage);
            var open = new ProducerSummary(Producer(EvidenceSourceKind.ResourceSeries), ProducerStanding.Registered, null);
            ItemSummary item = Item("frame-1", false, Input(EvidenceRequirement.Optional));
            ObligationView unready = View(producers: ImmutableArray.Create(open), jobs: ImmutableArray.Create(Job("job-1", "trig-1", JobDisposition.Pending, null)));
            ObligationView ready = View(handoff: Bound(), items: ImmutableArray.Create(item));

            SealDecision prerequisites = rules.SealReadiness(unready, ImmutableArray<PayloadCheck>.Empty, SeriesAssessment.Present, Sealed(history), history.Settings, policy);
            SealDecision unreadable = rules.SealReadiness(ready, ImmutableArray.Create(new PayloadCheck(item.Item, PayloadAssessment.Unreadable)), SeriesAssessment.Present, Sealed(history), history.Settings, policy);
            SealDecision unchecked_ = rules.SealReadiness(ready, ImmutableArray<PayloadCheck>.Empty, SeriesAssessment.Present, Sealed(history), history.Settings, policy);

            Assert.Equal(new[] { SealNotReadyReason.HandoffNotBound, SealNotReadyReason.JobsNotTerminal, SealNotReadyReason.ProducersNotRetired }, prerequisites.NotReady);
            Assert.Null(prerequisites.Proposal);
            Assert.Equal(new[] { SealNotReadyReason.PayloadUnverified }, unreadable.NotReady);
            Assert.Null(unreadable.Proposal);
            Assert.Equal(new[] { SealNotReadyReason.PayloadUnverified }, unchecked_.NotReady);
        }

        [Fact]
        public void SealReadiness_ProposesTheWholeManifest_WithUnavailableEntriesNamedAndAPlaceholderDigestAndRevision()
        {
            ObligationHistoryView history = History(Fact(1, ObjectiveResultKind.Succeeded));
            FrozenPolicyResolution policy = Unresolved(FrozenPolicyKind.NoConfiguredCoverage);
            ItemSummary present = Item("present", false, Input(EvidenceRequirement.Optional));
            ItemSummary absent = Item("absent", false, Input(EvidenceRequirement.Required), Input(EvidenceRequirement.Optional));
            ItemSummary mismatched = Item("mismatched", false, Input(EvidenceRequirement.Optional));
            ItemSummary retiring = Item("retiring", true, Input(EvidenceRequirement.Required));
            ObligationView view = View(handoff: Bound(), series: Series(2), items: ImmutableArray.Create(present, absent, mismatched, retiring));
            var checks = ImmutableArray.Create(new PayloadCheck(present.Item, PayloadAssessment.Present), new PayloadCheck(absent.Item, PayloadAssessment.ConfirmedAbsent),
                new PayloadCheck(mismatched.Item, PayloadAssessment.ConfirmedMismatch), new PayloadCheck(retiring.Item, PayloadAssessment.ConfirmedAbsent));

            SealDecision decision = rules.SealReadiness(view, checks, SeriesAssessment.Present, Sealed(history), history.Settings, policy);
            SourceManifest m = decision.Proposal;

            Assert.Empty(decision.NotReady);
            Assert.Null(m.ManifestDigest);
            Assert.Equal(0, m.InventoryRevision);
            Assert.Equal(Execution, m.ExecutionId);
            Assert.Equal(new[] { SealedPayload.Present, SealedPayload.Unavailable, SealedPayload.Unavailable, SealedPayload.Retired }, m.Entries.Select(e => e.Payload));
            EvidenceGap absentGap = m.Gaps.Single(g => g.GapId == Digest(Execution, "expected-record-missing", "absent"));
            EvidenceGap mismatchGap = m.Gaps.Single(g => g.GapId == Digest(Execution, "expected-record-missing", "mismatched"));
            Assert.Equal(EvidenceRequirement.Required, absentGap.Requirement);
            Assert.Equal(GapKind.ExpectedRecordMissing, absentGap.Kind);
            Assert.Equal(EvidenceRequirement.Optional, mismatchGap.Requirement);
            Assert.DoesNotContain(m.Gaps, g => g.GapId == Digest(Execution, "expected-record-missing", "retiring"));
            Assert.Equal(Completeness.Incomplete, m.Completeness);
            Assert.Same(policy, m.Policy);
            Assert.Equal(9, m.Execution.HistoryRevision);
            Assert.Equal(2, m.Series.Count);
            Assert.Empty(m.Triggers);
        }

        [Fact]
        public void SealReadiness_ReviewCopy_IsFalseOnlyForAnInputEveryUseOfWhichFedAVerifiedTerminalJob()
        {
            ObligationHistoryView history = History();
            FrozenPolicyResolution policy = Unresolved(FrozenPolicyKind.NoConfiguredCoverage);
            ItemSummary fed = Item("fed", false, Input(EvidenceRequirement.Required));
            ItemSummary still = Item("still", false, Input(EvidenceRequirement.Optional), Still(Command(1), null));
            ItemSummary unfed = Item("unfed", false, Input(EvidenceRequirement.Optional));
            ItemSummary failedOnly = Item("failed-only", false, Input(EvidenceRequirement.Optional));
            EvidenceReference output = Item("video-1", false, new ItemUse(ItemRole.VideoOutput, EvidenceRequirement.Required, null, null, null)).Item;
            var jobs = ImmutableArray.Create(
                Job("job-1", "trig-1", JobDisposition.Completed, output, fed.Item, still.Item),
                Job("job-2", "trig-2", JobDisposition.Irrecoverable, null, failedOnly.Item));
            ObligationView view = View(handoff: Bound(), series: Series(1), jobs: jobs, items: ImmutableArray.Create(fed, still, unfed, failedOnly));
            var checks = ImmutableArray.Create(fed, still, unfed, failedOnly).Select(i => new PayloadCheck(i.Item, PayloadAssessment.Present)).ToImmutableArray();

            SourceManifest m = rules.SealReadiness(view, checks, SeriesAssessment.Present, Sealed(history), history.Settings, policy).Proposal;

            Assert.Equal(new[] { false, true, true, true }, m.Entries.Select(e => e.ReviewCopy));
            Assert.Equal(new[] { "job-1", "job-2" }, m.Jobs.Select(j => j.Job.JobId));
        }

        [Fact]
        public void Assess_IsIncomplete_ForARecordedRequiredGap_AndCompleteWhenTheRecordedGapIsOptional()
        {
            FrozenPolicyResolution policy = Unresolved(FrozenPolicyKind.NoConfiguredCoverage);
            EvidenceObligation frames = Obligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Required);
            var required = new EvidenceGap("gap-r", frames, EvidenceRequirement.Required, GapKind.CaptureMissing, null, Time(40), null, null);
            var optional = new EvidenceGap("gap-o", frames, EvidenceRequirement.Optional, GapKind.CaptureMissing, null, Time(41), null, null);

            CompletenessAssessment withRequired = rules.Assess(rules.Expected(policy, History()), View(series: Series(1), gaps: ImmutableArray.Create(required)), History(), policy);
            CompletenessAssessment withOptional = rules.Assess(rules.Expected(policy, History()), View(series: Series(1), gaps: ImmutableArray.Create(optional)), History(), policy);

            Assert.Equal(Completeness.Incomplete, withRequired.Completeness);
            Assert.Empty(withRequired.Gaps);
            Assert.Equal(Completeness.Complete, withOptional.Completeness);
        }

        [Fact]
        public void Triggers_LeaveOutASupportedFailureOrLifecycleLossOfAClassTheTermsDoNotName()
        {
            FrozenPolicyResolution policy = Resolved(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Optional, TriggerClass.BlockingFailure));
            ObligationHistoryView history = History(
                ImmutableArray.Create(Fact(1, ObjectiveResultKind.Failed, ContinuationKind.Continue), Fact(2, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Blocking)),
                ImmutableArray.Create(Event("deadline", LifecycleFactKind.Deadline)));

            ImmutableArray<TriggerFact> triggers = rules.Triggers(policy, history, View());

            Assert.Equal(new[] { "adm-2" }, triggers.Select(t => t.Source.SourceId));
        }

        [Fact]
        public void Triggers_ClassACountedSoftFailureByTheFrozenMaximum_KeepingItsActualStopAndTheEarlierWinner()
        {
            FrozenPolicyResolution policy = Resolved(
                Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Optional, TriggerClass.ContinuedFailure),
                Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Optional, TriggerClass.ContinuationThreshold),
                Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Optional, TriggerClass.BlockingFailure));
            var winner = new TerminalSnapshot("terminal-1", TerminalOutcome.Failed, 9, 9, Time(900), new TerminalBasis(BasisKind.Command, "adm-9"));
            ImmutableArray<CommandFact> commands = ImmutableArray.Create(
                Fact(1, ObjectiveResultKind.Failed, ContinuationKind.Continue, softFailures: 2),
                Fact(2, ObjectiveResultKind.Failed, ContinuationKind.Stop, softFailures: 2),
                Fact(3, ObjectiveResultKind.WaitExpired, ContinuationKind.Stop, softFailures: 3),
                Fact(9, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Blocking));

            ImmutableArray<TriggerFact> atTwo = rules.Triggers(policy, History(commands, ImmutableArray<LifecycleFact>.Empty, winner, Settings(2)), View());
            ImmutableArray<TriggerFact> atFour = rules.Triggers(policy, History(commands, ImmutableArray<LifecycleFact>.Empty, winner, Settings(4)), View());
            ImmutableArray<TriggerFact> atOne = rules.Triggers(policy, History(commands, ImmutableArray<LifecycleFact>.Empty, winner, Settings(1)), View());

            Assert.Equal(new[] { TriggerClass.ContinuedFailure, TriggerClass.ContinuedFailure, TriggerClass.ContinuationThreshold, TriggerClass.BlockingFailure }, atTwo.Select(t => t.TriggerClass));
            Assert.Equal(new ContinuationKind?[] { ContinuationKind.Continue, ContinuationKind.Stop, ContinuationKind.Stop, ContinuationKind.Stop }, atTwo.Select(t => t.Continuation));
            Assert.Equal(new[] { false, false, false, true }, atTwo.Select(t => t.Terminal));
            Assert.Equal(new[] { TriggerClass.ContinuedFailure, TriggerClass.ContinuedFailure, TriggerClass.ContinuedFailure, TriggerClass.BlockingFailure }, atFour.Select(t => t.TriggerClass));
            Assert.Equal(new[] { TriggerClass.ContinuationThreshold, TriggerClass.ContinuationThreshold, TriggerClass.ContinuationThreshold, TriggerClass.BlockingFailure }, atOne.Select(t => t.TriggerClass));
        }

        [Fact]
        public void SealReadiness_WaitsForTheFrozenSettings_AndNeverGuessesAnAllowance()
        {
            ObligationHistoryView history = History();
            ItemSummary item = Item("frame-1", false, Input(EvidenceRequirement.Optional));
            ObligationView ready = View(handoff: Bound(), items: ImmutableArray.Create(item));

            SealDecision missing = rules.SealReadiness(ready, ImmutableArray.Create(new PayloadCheck(item.Item, PayloadAssessment.Present)), SeriesAssessment.Present, Sealed(history), null, Unresolved(FrozenPolicyKind.NoConfiguredCoverage));

            Assert.Null(missing.Proposal);
            Assert.Equal(new[] { SealNotReadyReason.SourceUnread }, missing.NotReady);
        }

        [Fact]
        public void Assess_DisclosesEachClassedTriggerWithoutAnEstablishedCommand_AsItsOwnStableGapOfTheObligationRequirement()
        {
            FrozenPolicyResolution required = Resolved(
                Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required, TriggerClass.EvidenceDegradation),
                Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, TriggerClass.EvidenceDegradation));
            FrozenPolicyResolution optional = Resolved(Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, TriggerClass.EvidenceDegradation));
            var lost = new EvidenceGap("gap-lost", Obligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional), EvidenceRequirement.Optional, GapKind.ProducerLost, null, Time(30), null, null);
            var degraded = new EvidenceGap("gap-degraded", Obligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional), EvidenceRequirement.Optional, GapKind.Degraded, null, Time(31), null, null);
            ObligationView view = View(series: Series(1), gaps: ImmutableArray.Create(lost, degraded));
            ObligationHistoryView history = History();

            CompletenessAssessment first = rules.Assess(rules.Expected(required, history), view, history, required);
            CompletenessAssessment repeat = rules.Assess(rules.Expected(required, history), view, history, required);
            CompletenessAssessment onlyOptional = rules.Assess(rules.Expected(optional, history), view, history, optional);
            ObligationView withDisclosures = View(series: Series(1), gaps: ImmutableArray.Create(lost, degraded).AddRange(first.Gaps));

            string lostTrigger = TriggerId("EvidenceGap", "gap-lost");
            string degradedTrigger = TriggerId("EvidenceGap", "gap-degraded");
            EvidenceGap diagnostics = GapOf(first, Digest(Execution, "diagnostics", "command-unestablished", "EvidenceDegradation", lostTrigger));
            Assert.NotNull(GapOf(first, Digest(Execution, "diagnostics", "command-unestablished", "EvidenceDegradation", degradedTrigger)));
            Assert.NotNull(GapOf(first, Digest(Execution, "still", "command-unestablished", "EvidenceDegradation", lostTrigger)));
            Assert.Equal(4, first.Gaps.Length);
            Assert.Equal(GapKind.CaptureMissing, diagnostics.Kind);
            Assert.Equal(EvidenceRequirement.Required, diagnostics.Requirement);
            Assert.Equal("CommandAssociationUnestablished", diagnostics.Stage);
            Assert.Equal("trigger=" + lostTrigger, diagnostics.Diagnostics);
            Assert.Equal(Time(30).SourceTick, diagnostics.From.SourceTick);
            Assert.Null(diagnostics.To);
            Assert.Equal(Completeness.Incomplete, first.Completeness);
            Assert.Equal(first.Gaps.Select(g => g.GapId), repeat.Gaps.Select(g => g.GapId));
            Assert.Equal(2, onlyOptional.Gaps.Length);
            Assert.All(onlyOptional.Gaps, g => Assert.Equal(EvidenceRequirement.Optional, g.Requirement));
            Assert.Equal(Completeness.Complete, onlyOptional.Completeness);
            Assert.Equal(2, rules.Triggers(required, history, withDisclosures).Length);
        }

        [Fact]
        public void Assess_GivesNoUnestablishedGapToAClassedTriggerWhoseCommandIsEstablished()
        {
            FrozenPolicyResolution policy = Resolved(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required, TriggerClass.EvidenceDegradation));
            ObligationHistoryView history = History(
                ImmutableArray.Create(Fact(1, ObjectiveResultKind.Succeeded, collection: DiagnosticsCollection.Observed)),
                ImmutableArray.Create(Event("encoder", LifecycleFactKind.BoundaryObservation, BoundaryKind.Encoder, BoundaryObservationKind.StopObserved, Command(1))));

            CompletenessAssessment assessed = rules.Assess(rules.Expected(policy, history), View(series: Series(1)), history, policy);

            Assert.Equal(Command(1).AdmissionId, rules.Triggers(policy, history, View(series: Series(1))).Single().Command.AdmissionId);
            Assert.Empty(assessed.Gaps);
            Assert.Equal(Completeness.Complete, assessed.Completeness);
        }

        [Fact]
        public void DerivedIdentities_UseTheLowerSpellingOfTheExecutionId_AndAliasCommandReferencesMatch()
        {
            FrozenPolicyResolution policy = Resolved(
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required));
            ObligationHistoryView history = History(Fact(1, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Blocking, CommandIntent.VerifyProperty));
            ItemSummary still = Item("still-1", false, Still(new CommandReference("EXEC-1", "adm-1", 1), null));
            var aliasView = new ObligationView("EXEC-1", 5, ImmutableArray.Create(Retired(EvidenceSourceKind.BrowserFrames), Retired(EvidenceSourceKind.ResourceSeries)),
                ImmutableArray.Create(still), ImmutableArray<EvidenceGap>.Empty, ImmutableArray<JobSummary>.Empty, null, Series(1));

            ImmutableArray<TriggerFact> triggers = rules.Triggers(policy, history, aliasView);
            CompletenessAssessment assessed = rules.Assess(rules.Expected(policy, history), aliasView, history, policy);
            HandoffDecision handoff = rules.HandoffWork(aliasView, "terminal-1", false);

            Assert.Equal(TriggerId("Command", "adm-1"), triggers.Single().TriggerId);
            Assert.Equal(FootageId(TriggerId("Command", "adm-1")), triggers.Single().FootageGapId);
            Assert.Null(GapOf(assessed, Digest(Execution, "still", "adm-1", "run")));
            Assert.Equal(Digest(Execution, "cleanup", "TemporaryFrames"), handoff.TemporaryFrames.DutyId);
            Assert.NotEqual(TriggerId("Command", "ADM-1"), triggers.Single().TriggerId);
        }

        [Fact]
        public void DerivedGapIdentities_UnderAnAliasView_UseTheLowerSpelling_InEveryFamily()
        {
            FrozenPolicyResolution policy = Resolved(
                Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required),
                Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required),
                Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional),
                Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.BlockingFailure),
                Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required, TriggerClass.EvidenceDegradation));
            ObligationHistoryView history = History(Fact(1, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Blocking, CommandIntent.VerifyProperty, collection: DiagnosticsCollection.NotCollected));
            var lost = new EvidenceGap("gap-lost", Obligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional), EvidenceRequirement.Optional, GapKind.ProducerLost, null, Time(30), null, null);
            ItemSummary absent = Item("absent", false, Input(EvidenceRequirement.Required));
            var alias = new ObligationView("EXEC-1", 5, ImmutableArray.Create(Retired(EvidenceSourceKind.BrowserFrames), Retired(EvidenceSourceKind.ResourceSeries)), ImmutableArray.Create(absent),
                ImmutableArray.Create(lost), ImmutableArray<JobSummary>.Empty, Bound(), null);

            CompletenessAssessment a = rules.Assess(rules.Expected(policy, history), alias, history, policy);
            SourceManifest m = rules.SealReadiness(alias, ImmutableArray.Create(new PayloadCheck(absent.Item, PayloadAssessment.ConfirmedAbsent)), SeriesAssessment.Present, Sealed(history), history.Settings, policy).Proposal;

            Assert.NotNull(GapOf(a, Digest(Execution, "source-never-started", "ResourceSeries")));
            Assert.NotNull(GapOf(a, Digest(Execution, "diagnostics", "adm-1", "run")));
            Assert.NotNull(GapOf(a, Digest(Execution, "still", "adm-1", "run")));
            Assert.NotNull(GapOf(a, Digest(Execution, "lifecycle", "run")));
            Assert.NotNull(GapOf(a, Digest(Execution, "lifecycle", "BlockingFailure", TriggerId("Command", "adm-1"))));
            Assert.NotNull(GapOf(a, Digest(Execution, "diagnostics", "command-unestablished", "EvidenceDegradation", TriggerId("EvidenceGap", "gap-lost"))));
            Assert.Contains(m.Gaps, g => g.GapId == Digest(Execution, "expected-record-missing", "absent"));
        }

        [Fact]
        public void Assess_ClassedDiagnosticsAndStills_ApplyOnlyToTheirOwnClassesCommands_UnderTheClassScope()
        {
            FrozenPolicyResolution policy = Resolved(
                Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.ContinuedFailure),
                Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.InterruptionOrBoundaryLoss));
            ObligationHistoryView history = History(
                ImmutableArray.Create(
                    Fact(1, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Blocking, CommandIntent.VerifyProperty, collection: DiagnosticsCollection.NotCollected),
                    Fact(2, ObjectiveResultKind.Failed, ContinuationKind.Continue, EffectiveClassification.ContinuationPermitted, CommandIntent.VerifyProperty, collection: DiagnosticsCollection.NotCollected)),
                ImmutableArray.Create(Event("chrome", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Disconnected)));
            ObligationView view = View(series: Series(1), items: ImmutableArray.Create(Item("input-1", false, Input(EvidenceRequirement.Required))));

            CompletenessAssessment a = rules.Assess(rules.Expected(policy, history), view, history, policy);

            Assert.NotNull(GapOf(a, Digest(Execution, "diagnostics", "adm-1", "BlockingFailure")));
            Assert.NotNull(GapOf(a, Digest(Execution, "still", "adm-1", "BlockingFailure")));
            Assert.Null(GapOf(a, Digest(Execution, "diagnostics", "adm-2", "BlockingFailure")));
            Assert.Null(GapOf(a, Digest(Execution, "still", "adm-2", "BlockingFailure")));
            Assert.NotNull(GapOf(a, Digest(Execution, "lifecycle", "ContinuedFailure", TriggerId("Command", "adm-2"))));
            Assert.Null(GapOf(a, Digest(Execution, "lifecycle", "InterruptionOrBoundaryLoss", TriggerId("Lifecycle", "chrome"))));
            Assert.DoesNotContain(a.Gaps, g => g.Stage == "CommandAssociationUnestablished");
            Assert.Equal(3, a.Gaps.Length);
        }

        [Fact]
        public void Triggers_ClassEveryInterruptionBoundaryAndEveryEstablishedObservation_AndNothingUnestablished()
        {
            FrozenPolicyResolution policy = Resolved(
                Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.InterruptionOrBoundaryLoss),
                Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.EvidenceDegradation));
            ObligationHistoryView history = History(ImmutableArray<CommandFact>.Empty, ImmutableArray.Create(
                Event("runner", LifecycleFactKind.BoundaryObservation, BoundaryKind.Runner, BoundaryObservationKind.Disconnected),
                Event("host", LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost, BoundaryObservationKind.StopObserved),
                Event("page", LifecycleFactKind.BoundaryObservation, BoundaryKind.PageLifecycle, BoundaryObservationKind.LiveAuthorityEnded),
                Event("chrome", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.StopObserved),
                Event("encoder", LifecycleFactKind.BoundaryObservation, BoundaryKind.Encoder, BoundaryObservationKind.LiveAuthorityEnded),
                Event("none", LifecycleFactKind.BoundaryObservation, BoundaryKind.None, BoundaryObservationKind.Disconnected),
                Event("unknown", LifecycleFactKind.BoundaryObservation, BoundaryKind.Runner, BoundaryObservationKind.Unknown),
                Event("ambiguous", LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost, BoundaryObservationKind.Ambiguous)));

            ImmutableArray<TriggerFact> triggers = rules.Triggers(policy, history, View());

            Assert.Equal(new[] { "runner", "host", "page", "chrome", "encoder" }, triggers.Select(t => t.Source.SourceId));
            Assert.Equal(new[] { TriggerClass.InterruptionOrBoundaryLoss, TriggerClass.InterruptionOrBoundaryLoss, TriggerClass.InterruptionOrBoundaryLoss, TriggerClass.InterruptionOrBoundaryLoss,
                TriggerClass.EvidenceDegradation }, triggers.Select(t => t.TriggerClass));
        }

        [Fact]
        public void Triggers_TakeEachIntakeDegradationKindAsADegradation_AndNoCaptureMissingRecordMissingOrOmittedGap()
        {
            FrozenPolicyResolution policy = Resolved(Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.EvidenceDegradation));
            GapKind[] kinds = { GapKind.SourceNeverStarted, GapKind.Degraded, GapKind.CandidateRefused, GapKind.CaptureMissing, GapKind.ExpectedRecordMissing, GapKind.Omitted, GapKind.DeliveryUnconfirmed, GapKind.ProducerLost };
            EvidenceGap[] gaps = new EvidenceGap[kinds.Length];
            for (int i = 0; i < kinds.Length; i++)
                gaps[i] = new EvidenceGap("gap-" + i, Obligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional), EvidenceRequirement.Optional, kinds[i], null, Time(30 + i), null, null);

            ImmutableArray<TriggerFact> triggers = rules.Triggers(policy, History(), View(gaps: ImmutableArray.Create(gaps)));

            Assert.Equal(new[] { "gap-0", "gap-1", "gap-2", "gap-6", "gap-7" }, triggers.Select(t => t.Source.SourceId));
            Assert.All(triggers, t => Assert.Equal(TriggerClass.EvidenceDegradation, t.TriggerClass));
            Assert.All(triggers, t => Assert.Equal(TriggerSourceKind.EvidenceGap, t.Source.Kind));
        }

        [Fact]
        public void Triggers_MarkTheTerminalBasisByItsKindAndFactId_AndNeverADegradation()
        {
            FrozenPolicyResolution policy = Resolved(
                Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.BlockingFailure),
                Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.ExecutionTimeout),
                Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.EvidenceDegradation));
            ImmutableArray<CommandFact> commands = ImmutableArray.Create(Fact(1, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Blocking), Fact(2, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Blocking));
            ImmutableArray<LifecycleFact> events = ImmutableArray.Create(Event("adm-1", LifecycleFactKind.Deadline), Event("encoder", LifecycleFactKind.BoundaryObservation, BoundaryKind.Encoder, BoundaryObservationKind.StopObserved));
            ObligationHistoryView byCommand = History(commands, events, new TerminalSnapshot("terminal-1", TerminalOutcome.Failed, 2, 2, Time(600), new TerminalBasis(BasisKind.Command, "adm-1")));
            ObligationHistoryView byEncoder = History(commands, events, new TerminalSnapshot("terminal-1", TerminalOutcome.Failed, 2, 2, Time(600), new TerminalBasis(BasisKind.Lifecycle, "encoder")));

            ImmutableArray<TriggerFact> command = rules.Triggers(policy, byCommand, View());
            ImmutableArray<TriggerFact> encoder = rules.Triggers(policy, byEncoder, View());

            Assert.Equal(new[] { "adm-1", "adm-2", "adm-1", "encoder" }, command.Select(t => t.Source.SourceId));
            Assert.Equal(new[] { true, false, false, false }, command.Select(t => t.Terminal));
            Assert.Equal(new[] { false, false, false, false }, encoder.Select(t => t.Terminal));
        }

        [Fact]
        public void SealReadiness_JudgesThePinnedSeries_UnreadableNotReady_ConfirmedDefectsOneRequiredGap_AndIgnoresItWithoutAPin()
        {
            ObligationHistoryView history = History(Fact(1, ObjectiveResultKind.Succeeded));
            FrozenPolicyResolution policy = Unresolved(FrozenPolicyKind.NoConfiguredCoverage);
            ObligationView pinned = new ObligationView("EXEC-1", 5, ImmutableArray.Create(Retired(EvidenceSourceKind.BrowserFrames), Retired(EvidenceSourceKind.ResourceSeries)),
                ImmutableArray<ItemSummary>.Empty, ImmutableArray<EvidenceGap>.Empty, ImmutableArray<JobSummary>.Empty, Bound(), Series(2));
            ObligationView unpinned = View(handoff: Bound());
            string id = Digest(Execution, "series-unavailable", "ResourceSeries");

            SealDecision unreadable = rules.SealReadiness(pinned, ImmutableArray<PayloadCheck>.Empty, SeriesAssessment.Unreadable, Sealed(history), history.Settings, policy);
            SourceManifest absent = rules.SealReadiness(pinned, ImmutableArray<PayloadCheck>.Empty, SeriesAssessment.ConfirmedAbsent, Sealed(history), history.Settings, policy).Proposal;
            SourceManifest mismatch = rules.SealReadiness(pinned, ImmutableArray<PayloadCheck>.Empty, SeriesAssessment.ConfirmedMismatch, Sealed(history), history.Settings, policy).Proposal;
            SourceManifest present = rules.SealReadiness(pinned, ImmutableArray<PayloadCheck>.Empty, SeriesAssessment.Present, Sealed(history), history.Settings, policy).Proposal;
            SourceManifest noPin = rules.SealReadiness(unpinned, ImmutableArray<PayloadCheck>.Empty, SeriesAssessment.Unreadable, Sealed(history), history.Settings, policy).Proposal;

            Assert.Null(unreadable.Proposal);
            Assert.Equal(new[] { SealNotReadyReason.SourceUnread }, unreadable.NotReady);
            EvidenceGap gap = absent.Gaps.Single(g => g.GapId == id);
            Assert.Equal(EvidenceRequirement.Required, gap.Requirement);
            Assert.Equal(GapKind.ExpectedRecordMissing, gap.Kind);
            Assert.Equal("ConfirmedAbsent", gap.Stage);
            Assert.Equal(EvidenceSourceKind.ResourceSeries, gap.Obligation.Source);
            Assert.Equal(Completeness.Incomplete, absent.Completeness);
            Assert.Equal(2, absent.Series.Count);
            Assert.Equal("ConfirmedMismatch", mismatch.Gaps.Single(g => g.GapId == id).Stage);
            Assert.Empty(present.Gaps);
            Assert.Equal(Completeness.Complete, present.Completeness);
            Assert.DoesNotContain(noPin.Gaps, g => g.GapId == id);
            Assert.Contains(noPin.Gaps, g => g.GapId == Digest(Execution, "source-never-started", "ResourceSeries"));
        }

        [Fact]
        public void SealReadiness_CarriesEveryRecordedGapIntoTheProposal()
        {
            ObligationHistoryView history = History(Fact(1, ObjectiveResultKind.Succeeded));
            var recorded = new EvidenceGap("gap-recorded", Obligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional), EvidenceRequirement.Optional, GapKind.Omitted, "stage", Time(30), null, "text");
            ObligationView view = View(handoff: Bound(), series: Series(2), gaps: ImmutableArray.Create(recorded));

            SourceManifest m = rules.SealReadiness(view, ImmutableArray<PayloadCheck>.Empty, SeriesAssessment.Present, Sealed(history), history.Settings, Unresolved(FrozenPolicyKind.NoConfiguredCoverage)).Proposal;

            Assert.Same(recorded, m.Gaps.Single(g => g.GapId == "gap-recorded"));
            Assert.Equal(Completeness.Complete, m.Completeness);
        }
    }
}
