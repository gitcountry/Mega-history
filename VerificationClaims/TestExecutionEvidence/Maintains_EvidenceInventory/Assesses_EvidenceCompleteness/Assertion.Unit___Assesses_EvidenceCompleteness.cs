// ◆ Own-unit cases for the released single-source, single-instance and pure seal decisions.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness.ObligationValues;
namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    // [Constraint] Fixtures supply qualified rows. Actual streaming/order/dedup and authenticated native descriptors
    //   remain committer controls; this suite does not reconstruct a whole inventory or implement that traversal.
    public sealed class Assesses_EvidenceCompletenessUnitTest
    {
        private readonly IObligationRules rules = new ObligationRules();
        private static FrozenPolicyResolution Video(EvidenceRequirement r = EvidenceRequirement.Required, TriggerClass c = TriggerClass.BlockingFailure)
        { return Resolved(Obligation(EvidenceSourceKind.FailureVideo, r, c)); }
        private static CommandFact Failed(int n = 1) { return Fact(n, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Blocking); }
        private static FrozenPolicyResolution AllClasses()
        { return Resolved(Enum.GetValues(typeof(TriggerClass)).Cast<TriggerClass>().Select(c => Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, c)).ToArray()); }
        private TriggerDecision Triggered(TriggerSourceView s, FrozenPolicyResolution p, params JobSummary[] jobs)
        {
            CoverageFold fold = null;
            foreach (JobSummary j in jobs) fold = rules.CombineCoverage(fold, rules.AssessJobCoverage(new JobCoverageView(s.Inventory, j, Retired(EvidenceSourceKind.BrowserFrames), true, Reports(), true)));
            return rules.Trigger(s, new TriggerRelations(s.Inventory, s.History, ImmutableArray.Create(jobs.Select(j => j.Job).ToArray()), true, fold), p);
        }
        private static ObligationInstanceView One(EvidenceObligation o, CommandFact command = null, TriggerDecision trigger = null,
            bool? still = false, EvidenceReference parent = null, ItemUse use = null, bool? lifecycle = false, LifecycleFact fact = null,
            bool? producer = true, ProducerSummary registered = null, SampleSeriesReference series = null, bool complete = true,
            InventoryReadPin inventory = null, ExecutionHistoryPin history = null)
        { return new ObligationInstanceView(inventory ?? Inventory, history ?? History, o, command, trigger, complete, still, parent, use, lifecycle, fact,
            producer, registered ?? (producer == true ? Retired(EvidenceSourceKind.ResourceSeries) : null), series); }
        private static SealCensus Census(bool bound = true, bool? jobs = true, bool? producers = true, bool? payloads = true,
            bool? required = false, bool? instances = true, SampleSeriesReference series = null, SeriesAssessment assessment = SeriesAssessment.Present,
            bool complete = true, InventoryReadPin inventory = null, ExecutionHistoryPin history = null)
        { return new SealCensus(inventory ?? Inventory, history ?? History, bound ? Bound() : null,
            new SealedSourceCounts(0, 0, 0, 0, 0, 0), series, assessment, complete, producers, jobs, payloads, required, instances); }
        private SealEntryDecision Entry(ItemSummary item, PayloadAssessment assessment = PayloadAssessment.Present, bool? required = false,
            bool? hasUse = false, bool? allVideo = false, bool? pins = false, bool? verified = false, EvidenceReference check = null)
        { return rules.SealEntry(new SealEntryView(Inventory, item, new PayloadCheck(check ?? item.Item, assessment), true, required, hasUse, allVideo, pins, verified)); }
        private CoverageJobAssessment Coverage(JobSummary job, ProducerSummary producer = null, bool? present = true,
            ImmutableArray<EvidenceGap> reports = default(ImmutableArray<EvidenceGap>))
        { return rules.AssessJobCoverage(new JobCoverageView(Inventory, job, producer ?? (present == true ? Retired(EvidenceSourceKind.BrowserFrames) : null), present, reports.IsDefault ? Reports() : reports, true)); }
        private TriggerDecision Covered(FrozenPolicyResolution policy, CoverageJobAssessment assessment, JobSummary job)
        { return rules.Trigger(Source(Failed()), new TriggerRelations(Inventory, History, ImmutableArray.Create(job.Job), true, rules.CombineCoverage(null, assessment)), policy); }
        private static EvidenceObligation Diagnostics(TriggerClass? c = null) { return Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required, c); }
        private static EvidenceObligation Stills(TriggerClass? c = null) { return Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required, c); }

        [Fact]
        public void NeutralProcessObservations_AddNoTriggerOrCompletenessDuty_UnderEveryTriggerClass()
        {
            var p = AllClasses();
            foreach (BoundaryKind boundary in new[] { BoundaryKind.Runner, BoundaryKind.RuntimeHost, BoundaryKind.Encoder })
            foreach (BoundaryObservationKind observation in new[] { BoundaryObservationKind.ProcessIdentityObserved, BoundaryObservationKind.ProcessExitObserved, BoundaryObservationKind.ProcessNotPresent })
                Assert.Null(Triggered(Source(Event("neutral", LifecycleFactKind.BoundaryObservation, boundary, observation)), p).Trigger);
            Assert.NotNull(Triggered(Source(Event("loss", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Disconnected)), p).Trigger);
            Assert.Single(rules.Expected(Unresolved(FrozenPolicyKind.Unavailable)));
        }
        [Fact]
        public void Expected_IsTheRequiredBaselineAlone_WithoutResolvedTerms_AndOneObligationPerKeyWithThem()
        {
            foreach (FrozenPolicyKind kind in new[] { FrozenPolicyKind.NoConfiguredCoverage, FrozenPolicyKind.Invalid, FrozenPolicyKind.Unavailable })
            { var baseline = Assert.Single(rules.Expected(Unresolved(kind))); Assert.Equal(EvidenceRequirement.Required, baseline.Requirement); Assert.Equal(EvidenceSourceKind.ResourceSeries, baseline.Source); }
            var a = Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.BlockingFailure); var b = Diagnostics();
            var expected = rules.Expected(Resolved(Obligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Optional), a, b,
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure)));
            Assert.Equal(3, expected.Length); Assert.Same(a, expected[1]); Assert.Same(b, expected[2]);
        }
        [Fact]
        public void Triggers_ClassifyEachSupportedFailureByItsContinuation_AndNothingElse()
        {
            var facts = new[] { Fact(1, ObjectiveResultKind.Failed), Failed(2), Fact(3, ObjectiveResultKind.WaitExpired, ContinuationKind.Stop, softFailures: 5),
                Fact(4, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Neutral), Fact(5, ObjectiveResultKind.WaitExpired, classification: EffectiveClassification.Neutral),
                Fact(6, ObjectiveResultKind.Succeeded), Fact(7, ObjectiveResultKind.Unobservable), Fact(8, null) };
            var results = facts.Select(f => Triggered(Source(f), AllClasses())).ToArray();
            Assert.Equal(new TriggerClass?[] { TriggerClass.ContinuedFailure, TriggerClass.BlockingFailure, TriggerClass.ContinuationThreshold, TriggerClass.BlockingFailure, null, null, null, null },
                results.Select(r => r.Trigger == null ? (TriggerClass?)null : r.Trigger.TriggerClass));
            Assert.Equal(TriggerId("Command", "adm-1"), results[0].Trigger.TriggerId); Assert.Equal(ContinuationKind.Continue, results[0].Trigger.Continuation);
        }
        [Fact]
        public void Triggers_QualifyDeadlinesBoundaryLossesAndOriginalDegradation_OnlyForClassesTheTermsName()
        {
            var sources = new[] { Source(Event("deadline", LifecycleFactKind.Deadline)), Source(Event("chrome", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Disconnected)),
                Source(Event("encoder", LifecycleFactKind.BoundaryObservation, BoundaryKind.Encoder, BoundaryObservationKind.StopObserved)), Source(Event("unknown", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Unknown)) };
            Assert.Equal(new TriggerClass?[] { TriggerClass.ExecutionTimeout, TriggerClass.InterruptionOrBoundaryLoss, TriggerClass.EvidenceDegradation, null },
                sources.Select(s => Triggered(s, AllClasses()).Trigger).Select(t => t == null ? (TriggerClass?)null : t.TriggerClass));
            Assert.Null(Triggered(sources[1], Video()).Trigger); Assert.Null(Triggered(sources[0], Unresolved(FrozenPolicyKind.Invalid)).Trigger);
        }
        [Fact]
        public void Assess_ZeroJobs_GivesEachFootageTriggerItsFootageGapOfItsOwnRequirement()
        {
            foreach (EvidenceRequirement r in new[] { EvidenceRequirement.Required, EvidenceRequirement.Optional })
            { var p = Video(r); var t = Triggered(Source(Failed()), p); var gap = rules.Assess(One(p.Terms.Obligations[0], Failed(), t), p).Gap;
                Assert.Equal(FootageId(TriggerId("Command", "adm-1")), gap.GapId); Assert.Equal(r, gap.Requirement); Assert.Equal(GapKind.CaptureMissing, gap.Kind); }
        }
        [Fact]
        public void Assess_NamesTheBaselineNeverStarted_UntilASeriesProducerStoredASample()
        {
            var p = Unresolved(FrozenPolicyKind.Unavailable); var o = Assert.Single(rules.Expected(p));
            foreach (var view in new[] { One(o, producer: false, series: Series(3)), One(o, series: Series(0)), One(o) })
                Assert.Equal(Digest(Execution, "source-never-started", "ResourceSeries"), rules.Assess(view, p).Gap.GapId);
            Assert.Null(rules.Assess(One(o, series: Series(1)), p).Gap); Assert.False(rules.Assess(One(o, producer: null, series: Series(1)), p).Established);
        }
        [Fact]
        public void Assess_BrowserDiagnostics_CountsObservedEmptyAsPresent_AndNamesInterruptedUncollectedAndMissingResults()
        {
            var o = Diagnostics(); var p = Resolved(o); Assert.Null(rules.Assess(One(o, Fact(1, ObjectiveResultKind.Succeeded)), p).Gap);
            Assert.Equal("Interrupted", rules.Assess(One(o, Fact(2, ObjectiveResultKind.Succeeded, collection: DiagnosticsCollection.Interrupted)), p).Gap.Stage);
            Assert.Equal("NotCollected", rules.Assess(One(o, Fact(3, ObjectiveResultKind.Succeeded, collection: DiagnosticsCollection.NotCollected)), p).Gap.Stage);
            Assert.Equal("NoResult", rules.Assess(One(o, Fact(4, null)), p).Gap.Stage);
        }
        [Fact]
        public void Assess_BrowserDiagnostics_ReadsAnUncertainCommandsRetainedObservations_WithoutAResult()
        {
            var o = Diagnostics(); var p = Resolved(o); Assert.Null(rules.Assess(One(o, UncertainFact(1, DiagnosticsCollection.Observed)), p).Gap);
            Assert.Equal("Interrupted", rules.Assess(One(o, UncertainFact(2, DiagnosticsCollection.Interrupted)), p).Gap.Stage);
            Assert.Equal("NoResult", rules.Assess(One(o, UncertainFact(3, null)), p).Gap.Stage);
        }
        [Fact]
        public void Assess_BrowserDiagnostics_SelectsTheRetainedObservationsByStage_NeverByAPresentValue()
        {
            var o = Diagnostics(); var p = Resolved(o);
            Assert.Null(rules.Assess(One(o, Holding(1, CommandStage.Completed, DiagnosticsCollection.Observed, DiagnosticsCollection.Interrupted)), p).Gap);
            Assert.Equal("Interrupted", rules.Assess(One(o, Holding(2, CommandStage.Uncertain, DiagnosticsCollection.Observed, DiagnosticsCollection.Interrupted)), p).Gap.Stage);
            Assert.Equal("NoResult", rules.Assess(One(o, Holding(3, CommandStage.Issued, DiagnosticsCollection.Observed, DiagnosticsCollection.Observed)), p).Gap.Stage);
        }
        [Fact]
        public void Assess_VerificationStills_ApplyOnlyToVerificationLines_AndArePresentOnlyForTheExactCommandAndScope()
        {
            var o = Stills(); var p = Resolved(o); var f = Fact(1, ObjectiveResultKind.Succeeded, intent: CommandIntent.VerifyProperty);
            Assert.True(rules.AppliesToInstance(o, f, null, p)); Assert.False(rules.AppliesToInstance(o, Failed(), null, p)); Assert.NotNull(rules.Assess(One(o, f), p).Gap);
            Assert.Null(rules.Assess(One(o, f, still: true, parent: Item("still").Item, use: Still(Command(1), null)), p).Gap);
            Assert.False(rules.Assess(One(o, f, still: true, parent: Item("still").Item, use: Still(Command(2), null)), p).Established);
            Assert.False(rules.Assess(One(o, f, still: true, parent: Item("still").Item, use: Still(Command(1), TriggerClass.BlockingFailure)), p).Established);
            Assert.False(rules.Assess(One(o, f, still: null), p).Established);
        }
        [Fact]
        public void Assess_ClassedLifecycleCoverage_IsPerTrigger_SoTwoTriggersOfOneClassGetDistinctGaps()
        {
            var o = Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Required, TriggerClass.BlockingFailure); var p = Resolved(o);
            var a = Triggered(Source(Failed()), p); var b = Triggered(Source(Failed(2)), p);
            var ga = rules.Assess(One(o, Failed(), a), p).Gap; var gb = rules.Assess(One(o, Failed(2), b), p).Gap;
            Assert.Equal(Digest(Execution, "lifecycle", "BlockingFailure", a.Trigger.TriggerId), ga.GapId); Assert.NotEqual(ga.GapId, gb.GapId);
            Assert.Null(rules.Assess(One(o, Failed(), a, lifecycle: true, fact: Event("witness", LifecycleFactKind.Cleanup, command: Command(1))), p).Gap);
        }
        [Fact]
        public void Assess_PerRunLifecycle_IsMissingOnlyWithoutAnySealedLifecycleFact()
        {
            var o = Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Required); var p = Resolved(o); Assert.NotNull(rules.Assess(One(o), p).Gap);
            Assert.Null(rules.Assess(One(o, lifecycle: true, fact: Event("unknown", LifecycleFactKind.BoundaryObservation)), p).Gap);
            Assert.False(rules.Assess(One(o, lifecycle: null), p).Established);
        }
        [Fact]
        public void Assess_AVerifiedJobOfAnUnrecordedProducer_LeavesItsTriggersCoverageUnestablished_NeverGreen()
        {
            var j = Verified("j", TriggerId("Command", "adm-1"), Window("w")); var t = Covered(Video(), Coverage(j, present: false), j);
            Assert.Equal("Unestablished", t.CoverageGap.Stage); Assert.Null(t.Trigger.FootageGapId);
        }
        [Fact]
        public void Assess_AVerifiedJobOfTheLiveRetiredProducer_WithEmptyMissingAndNoReport_IsAdequate_SoNoGapIsDerived()
        {
            var j = Verified("j", TriggerId("Command", "adm-1"), Window("w")); var t = Covered(Video(), Coverage(j), j);
            Assert.True(t.Established); Assert.Null(t.CoverageGap); Assert.Null(t.Trigger.FootageGapId);
        }
        [Fact]
        public void Assess_KnownWindowMissing_DerivesOneRequiredCoverageGap_LabelledByTheRecordedExtent()
        {
            var j = Verified("j", TriggerId("Command", "adm-1"), Window("w", Missing("m", 120, 130))); var t = Covered(Video(), Coverage(j), j);
            Assert.Equal("RecordedMissing", t.CoverageGap.Stage); Assert.Equal(120, t.CoverageGap.From.SourceTick); Assert.Equal(130, t.CoverageGap.To.SourceTick);
            Assert.Equal(EvidenceRequirement.Required, t.CoverageGap.Requirement); Assert.Equal("unestablished=0;reported-loss=0;recorded-missing=1", t.CoverageGap.Diagnostics);
        }
        [Fact]
        public void Assess_AProducerRetiredByRecoveryOrNotRetired_LeavesCoverageUnestablished_EvenWithNoReport()
        {
            var j = Verified("j", TriggerId("Command", "adm-1"), Window("w"));
            foreach (var producer in new[] { new ProducerSummary(j.Producer, ProducerStanding.Retired, GrantPurpose.Recovery), new ProducerSummary(j.Producer, ProducerStanding.Registered, null) })
                Assert.Equal("Unestablished", Covered(Video(), Coverage(j, producer), j).CoverageGap.Stage);
        }
        [Fact]
        public void Assess_TheProducersOwnFinalReports_AreIrrelevantOutside_AnEnvelopeInside_AndUnestablishedWhenCrossingOrUnknown()
        {
            var j = Verified("j", TriggerId("Command", "adm-1"), Window("w"));
            Assert.Null(Covered(Video(), Coverage(j, reports: Reports(ingress: Loss("Ingress", "Ordinary", Time(1), Time(50)))), j).CoverageGap);
            Assert.Equal("ReportedLoss", Covered(Video(), Coverage(j, reports: Reports(ingress: Loss("Ingress", "Ordinary", Time(120), Time(130)))), j).CoverageGap.Stage);
            Assert.Equal("Unestablished", Covered(Video(), Coverage(j, reports: Reports(ingress: Loss("Ingress", "Ordinary", Time(50), Time(130)))), j).CoverageGap.Stage);
            Assert.Equal("Unestablished", Covered(Video(), Coverage(j, reports: Reports(ingress: Loss("Ingress", "Ordinary", null, null))), j).CoverageGap.Stage);
        }
        [Fact]
        public void Assess_ACompleteReportUnorderedAgainstAWindowBound_LeavesCoverageUnestablished_NeverOutsideOrInside()
        {
            var j = Verified("j", TriggerId("Command", "adm-1"), Window("w"));
            var time = new Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime("other-boot", true, 10, 10,
                Mega.SharedPrimitives.Derives_ObservationTiming.Disposition.Observed, new DateTimeOffset(2026, 10, 25, 2, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 10, 25, 2, 0, 0, TimeSpan.Zero),
                Mega.SharedPrimitives.Derives_ObservationTiming.TimeShape.Interval, TimeSpan.FromTicks(1));
            Assert.Equal("Unestablished", Covered(Video(), Coverage(j, reports: Reports(ingress: Loss("Ingress", "Ordinary", time, time))), j).CoverageGap.Stage);
        }
        [Fact]
        public void Assess_OneAdequateAlternative_AvoidsTheDerivedGap_ButNotAnIndependentRequiredGap()
        {
            var p = Video(); var a = Verified("a", TriggerId("Command", "adm-1"), Window("w", Missing("m", 120, 130))); var b = Verified("b", a.Job.TriggerId, Window("w"));
            var t = Triggered(Source(Failed()), p, a, b); Assert.Null(t.CoverageGap); Assert.Null(t.Trigger.FootageGapId);
            Assert.Equal(Completeness.Incomplete, rules.SealReadiness(Census(required: true), Sealed(p, Settings()), p).Completeness);
        }
        [Fact]
        public void Assess_TheCoverageGap_HasTheTriggersOwnRequirement_AndItsRepresentativeIsDeterministic()
        {
            var j = Verified("j", TriggerId("Command", "adm-1"), Window("w", Missing("z", 150, 160), Missing("a", 120, 130)));
            var t = Covered(Video(EvidenceRequirement.Optional), Coverage(j), j); Assert.Equal(EvidenceRequirement.Optional, t.CoverageGap.Requirement); Assert.Equal(120, t.CoverageGap.From.SourceTick);
        }
        [Fact]
        public void Assess_AnUnfinishedMissingArrayOrAJobWithoutAWindow_LeavesCoverageUnestablished_NeverAdequate()
        {
            var window = new JobWindow("w", Time(100), Time(200), false, ImmutableArray<JobFrame>.Empty, default(ImmutableArray<EvidenceGap>));
            foreach (var j in new[] { Verified("j", TriggerId("Command", "adm-1"), window), Verified("j", TriggerId("Command", "adm-1")) })
                Assert.Equal("Unestablished", Covered(Video(), Coverage(j), j).CoverageGap.Stage);
        }
        [Fact]
        public void Assess_AnotherProducersOrSourcesReport_OrOneMatchingOnlyByText_NeitherAddsNorHidesThisJobsLoss()
        {
            var j = Verified("j", TriggerId("Command", "adm-1"), Window("w", Missing("m", 120, 130)));
            var impostor = new EvidenceGap("not-canonical", Obligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional), EvidenceRequirement.Optional, GapKind.Degraded, "Ingress", Time(120), Time(130), "loss-envelope");
            Assert.False(Coverage(j, reports: Reports(ingress: impostor)).Complete);
            Assert.False(Coverage(j, reports: Reports(ingress: Loss("Ingress", "Ordinary", Time(120), Time(130), 2))).Complete);
            Assert.Equal("RecordedMissing", Covered(Video(), Coverage(j), j).CoverageGap.Stage);
        }
        [Fact]
        public void Assess_AnOptionalTriggersCoverageGap_OnlyDiscloses_AndADiagnosticsOnlyTriggerDerivesNeitherGap()
        {
            var j = Verified("j", TriggerId("Command", "adm-1"), Window("w", Missing("m", 120, 130)));
            Assert.Equal(EvidenceRequirement.Optional, Covered(Video(EvidenceRequirement.Optional), Coverage(j), j).CoverageGap.Requirement);
            var d = Covered(Resolved(Diagnostics(TriggerClass.BlockingFailure)), Coverage(j), j);
            Assert.Null(d.CoverageGap); Assert.Null(d.Trigger.FootageGapId); Assert.Null(d.Trigger.Requirement);
        }
        [Fact]
        public void Assess_TheRepresentativeAmongEqualStates_IsTheOrdinallyFirstJobThenWindow_WhateverTheRecordedOrder()
        {
            var a = Verified("a", TriggerId("Command", "adm-1"), Window("z", Missing("mz", 150, 160)), Window("a", Missing("ma", 120, 130)));
            var z = Verified("z", a.Job.TriggerId, Window("a", Missing("m", 170, 180)));
            Assert.Equal(120, Triggered(Source(Failed()), Video(), z, a).CoverageGap.From.SourceTick);
            Assert.Equal(120, Triggered(Source(Failed()), Video(), a, z).CoverageGap.From.SourceTick);
        }
        [Fact]
        public void SealReadiness_CarriesAVerifiedJobsCoverageGapAndItsTriggerWitness_AndNoneForAnAdequateJob()
        {
            var p = Video(); var j = Verified("j", TriggerId("Command", "adm-1"), Window("w", Missing("m", 120, 130))); var t = Triggered(Source(Failed()), p, j);
            Assert.Same(t.CoverageGap, rules.Assess(One(p.Terms.Obligations[0], Failed(), t), p).Gap); Assert.Equal(t.CoverageGap.GapId, t.Trigger.CoverageGapId);
            Assert.Equal(Completeness.Incomplete, rules.SealReadiness(Census(required: true), Sealed(p, Settings()), p).Completeness);
            Assert.Null(Triggered(Source(Failed()), p, Verified("healthy", j.Job.TriggerId, Window("w"))).CoverageGap);
        }
        [Fact]
        public void HandoffWork_FreezesJobSealPublishAndTemporaryFramesCleanup_AndIsOwedWhileAProducerIsUnretired()
        {
            var a = rules.HandoffWork(new HandoffCensus(Inventory, History, 3, true, true), "terminal-1", false);
            Assert.True(a.Established); Assert.Equal(3, a.Proposal.FrozenJobCount); Assert.NotNull(a.TemporaryFrames);
            Assert.Null(rules.HandoffWork(new HandoffCensus(Inventory, History, 3, true, true), "terminal-1", true).TemporaryFrames);
            Assert.Equal(HandoffOwedReason.ProducersNotRetired, rules.HandoffWork(new HandoffCensus(Inventory, History, 3, false, true), "terminal-1", false).Owed);
            Assert.False(rules.HandoffWork(new HandoffCensus(Inventory, History, null, true, true), "terminal-1", false).Established);
            Assert.False(rules.HandoffWork(new HandoffCensus(Inventory, History, (long)int.MaxValue + 1, true, true), "terminal-1", false).Established);
        }
        [Fact]
        public void SealReadiness_AnswersEveryUnmetPrerequisite_ThenPayloadUnverified_BeforeProposingAnything()
        {
            var p = Video(); Assert.Equal(new[] { SealNotReadyReason.HandoffNotBound, SealNotReadyReason.JobsNotTerminal, SealNotReadyReason.ProducersNotRetired },
                rules.SealReadiness(Census(bound: false, jobs: false, producers: false, payloads: false), Sealed(p, Settings()), p).NotReady);
            var payload = rules.SealReadiness(Census(payloads: false), Sealed(p, Settings()), p); Assert.Null(payload.Completeness);
            Assert.Equal(SealNotReadyReason.PayloadUnverified, Assert.Single(payload.NotReady));
        }
        [Fact]
        public void SealEntry_NamesUnavailablePayloads_AndSealReadinessReturnsOnlyAPureCommitDecision()
        {
            var item = Item("missing"); var absent = Entry(item, PayloadAssessment.ConfirmedAbsent, required: true);
            Assert.Equal(SealedPayload.Unavailable, absent.Entry.Payload); Assert.Equal(EvidenceRequirement.Required, absent.DefectGap.Requirement);
            Assert.Equal(Digest(Execution, "expected-record-missing", "missing"), absent.DefectGap.GapId);
            Assert.Equal(SealedPayload.Retired, Entry(Item("retired", true), PayloadAssessment.ConfirmedAbsent).Entry.Payload);
            Assert.Equal(SealNotReadyReason.PayloadUnverified, Assert.Single(Entry(item, PayloadAssessment.Unreadable).NotReady));
            var p = Unresolved(FrozenPolicyKind.Unavailable); var decision = rules.SealReadiness(Census(), Sealed(p, Settings()), p);
            Assert.Equal(Completeness.Complete, decision.Completeness); Assert.Empty(decision.NotReady); Assert.Null(decision.SeriesDefectGap);
        }
        [Fact]
        public void SealEntry_ReviewCopy_IsFalseOnlyForAnInputEveryUseOfWhichFedAVerifiedTerminalJob()
        {
            var item = Item("input"); Assert.False(Entry(item, required: true, hasUse: true, allVideo: true, pins: false, verified: true).Entry.ReviewCopy);
            Assert.True(Entry(item, hasUse: true, allVideo: true, pins: true, verified: true).Entry.ReviewCopy);
            Assert.True(Entry(item, hasUse: true, allVideo: true, pins: false, verified: false).Entry.ReviewCopy);
            Assert.True(Entry(item, hasUse: true, allVideo: false, pins: false, verified: true).Entry.ReviewCopy);
            Assert.True(Entry(item, hasUse: null, allVideo: null, pins: null, verified: null).Entry.ReviewCopy); Assert.Same(item.UseSummary, Entry(item).Entry.UseSummary);
            Assert.Equal(SealNotReadyReason.SourceUnread, Assert.Single(Entry(item, hasUse: true, allVideo: true, pins: null, verified: true).NotReady));
        }
        [Fact]
        public void Assess_IsIncomplete_ForARecordedRequiredGap_AndCompleteWhenTheRecordedGapIsOptional()
        {
            var p = Resolved(); Assert.Equal(Completeness.Incomplete, rules.SealReadiness(Census(required: true), Sealed(p, Settings()), p).Completeness);
            Assert.Equal(Completeness.Complete, rules.SealReadiness(Census(required: false), Sealed(p, Settings()), p).Completeness);
            Assert.Null(rules.SealReadiness(Census(required: null), Sealed(p, Settings()), p).Completeness);
        }
        [Fact]
        public void Triggers_LeaveOutASupportedFailureOrLifecycleLossOfAClassTheTermsDoNotName()
        {
            var p = Video(); Assert.Null(Triggered(Source(Fact(1, ObjectiveResultKind.Failed)), p).Trigger);
            Assert.Null(Triggered(Source(Event("deadline", LifecycleFactKind.Deadline)), p).Trigger); Assert.NotNull(Triggered(Source(Failed()), p).Trigger);
        }
        [Fact]
        public void Triggers_ClassACountedSoftFailureByTheFrozenMaximum_KeepingItsActualStopAndTheEarlierWinner()
        {
            var terminal = new TerminalSnapshot("terminal", TerminalOutcome.Failed, 0, 10, Time(600), new TerminalBasis(BasisKind.Command, "adm-1"));
            var a = Triggered(Source(Fact(1, ObjectiveResultKind.Failed, ContinuationKind.Stop, softFailures: 4), terminal), AllClasses());
            var b = Triggered(Source(Fact(2, ObjectiveResultKind.Failed, ContinuationKind.Stop, softFailures: 5), terminal), AllClasses());
            Assert.Equal(TriggerClass.ContinuedFailure, a.Trigger.TriggerClass); Assert.True(a.Trigger.Terminal); Assert.Equal(ContinuationKind.Stop, a.Trigger.Continuation);
            Assert.Equal(TriggerClass.ContinuationThreshold, b.Trigger.TriggerClass); Assert.False(b.Trigger.Terminal);
        }
        [Fact]
        public void SealReadiness_WaitsForTheFrozenSettings_AndNeverGuessesAnAllowance()
        {
            var p = Resolved(); var result = rules.SealReadiness(Census(), Sealed(p, null), p);
            Assert.Equal(SealNotReadyReason.SourceUnread, Assert.Single(result.NotReady)); Assert.Null(result.Completeness);
            Assert.Equal(Completeness.Complete, rules.SealReadiness(Census(), Sealed(p, Settings()), p).Completeness);
        }
        [Fact]
        public void Assess_DisclosesEachClassedTriggerWithoutAnEstablishedCommand_AsItsOwnStableGapOfTheObligationRequirement()
        {
            foreach (var o in new[] { Diagnostics(TriggerClass.ExecutionTimeout), Stills(TriggerClass.ExecutionTimeout) })
            {
                var p = Resolved(o); var a = Triggered(Source(Event("d1", LifecycleFactKind.Deadline)), p); var b = Triggered(Source(Event("d2", LifecycleFactKind.Deadline)), p);
                var ga = rules.Assess(One(o, trigger: a), p).Gap; var gb = rules.Assess(One(o, trigger: b), p).Gap;
                Assert.Equal("CommandAssociationUnestablished", ga.Stage); Assert.NotEqual(ga.GapId, gb.GapId); Assert.Equal(o.Requirement, ga.Requirement);
            }
        }
        [Fact]
        public void Assess_GivesNoUnestablishedGapToAClassedTriggerWhoseCommandIsEstablished()
        {
            var o = Diagnostics(TriggerClass.ExecutionTimeout); var p = Resolved(o); var f = Fact(1, ObjectiveResultKind.Succeeded);
            var s = Source(Event("deadline", LifecycleFactKind.Deadline, command: Command(1))); var t = Triggered(s, p);
            Assert.True(rules.AppliesToInstance(o, f, s, p)); Assert.Null(rules.Assess(One(o, f, t), p).Gap);
        }
        [Fact]
        public void DerivedIdentities_UseTheLowerSpellingOfTheExecutionId_AndAliasCommandReferencesMatch()
        {
            var binding = new ExecutionBinding(Binding.Root, "EXEC-1", Binding.ActivationId); var ip = new InventoryReadPin(binding, 5, 500, "inventory-prefix"); var hp = new ExecutionHistoryPin(binding, 9, 900, "history-prefix");
            var f = Failed(); var s = new TriggerSourceView(ip, hp, null, Settings(), TriggerSourceKind.Command, f, null, null, null, true);
            Assert.Equal(TriggerId("Command", "adm-1"), Triggered(s, Video()).Trigger.TriggerId);
            var context = Event("neutral", LifecycleFactKind.BoundaryObservation, BoundaryKind.Runner, BoundaryObservationKind.ProcessIdentityObserved, new CommandReference("EXEC-1", "adm-1", 1));
            Assert.True(rules.RelatesJob(Source(f), Verified("j", TriggerId("Lifecycle", "neutral"), Window("w")), context));
        }
        [Fact]
        public void DerivedGapIdentities_UnderAnAliasView_UseTheLowerSpelling_InEveryFamily()
        {
            var binding = new ExecutionBinding(Binding.Root, "EXEC-1", Binding.ActivationId); var ip = new InventoryReadPin(binding, 5, 500, "inventory-prefix"); var hp = new ExecutionHistoryPin(binding, 9, 900, "history-prefix"); var p = Resolved(Diagnostics());
            Assert.Equal(Digest(Execution, "diagnostics", "adm-1", "run"), rules.Assess(One(Diagnostics(), Fact(1, null), inventory: ip, history: hp), p).Gap.GapId);
            var o = Obligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required);
            Assert.Equal(Digest(Execution, "source-never-started", "ResourceSeries"), rules.Assess(One(o, producer: false, inventory: ip, history: hp), p).Gap.GapId);
            Assert.Equal(Digest(Execution, "lifecycle", "run"), rules.Assess(One(Obligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional), inventory: ip, history: hp), p).Gap.GapId);
            Assert.Equal(Digest(Execution, "series-unavailable", "ResourceSeries"), rules.SealReadiness(Census(inventory: ip, history: hp, series: Series(1), assessment: SeriesAssessment.ConfirmedAbsent), Sealed(p, Settings()), p).SeriesDefectGap.GapId);
        }
        [Fact]
        public void Assess_ClassedDiagnosticsAndStills_ApplyOnlyToTheirOwnClassesCommands_UnderTheClassScope()
        {
            foreach (var o in new[] { Diagnostics(TriggerClass.BlockingFailure), Stills(TriggerClass.BlockingFailure) })
            {
                var p = Resolved(o); var f = Fact(1, ObjectiveResultKind.Failed, ContinuationKind.Stop, EffectiveClassification.Blocking, CommandIntent.VerifyProperty);
                Assert.True(rules.AppliesToInstance(o, f, Source(f), p)); Assert.False(rules.AppliesToInstance(o, f, Source(Failed(2)), p));
                Assert.False(rules.AppliesToInstance(o, f, Source(Event("d", LifecycleFactKind.Deadline, command: Command(1))), p));
                var gap = rules.Assess(One(o, o.Source == EvidenceSourceKind.BrowserDiagnostics ? Fact(1, null) : f, Triggered(Source(f), p)), p).Gap;
                Assert.Equal(o.TriggerClass, gap.Obligation.TriggerClass);
                Assert.Equal(Digest(Execution, o.Source == EvidenceSourceKind.BrowserDiagnostics ? "diagnostics" : "still", "adm-1", "BlockingFailure"), gap.GapId);
            }
        }
        [Fact]
        public void Triggers_ClassEveryInterruptionBoundaryAndEveryEstablishedObservation_AndNothingUnestablished()
        {
            foreach (var boundary in new[] { BoundaryKind.Runner, BoundaryKind.RuntimeHost, BoundaryKind.PageLifecycle, BoundaryKind.Chrome, BoundaryKind.Encoder })
            foreach (var observation in new[] { BoundaryObservationKind.Disconnected, BoundaryObservationKind.StopObserved, BoundaryObservationKind.LiveAuthorityEnded })
                Assert.Equal(boundary == BoundaryKind.Encoder ? TriggerClass.EvidenceDegradation : TriggerClass.InterruptionOrBoundaryLoss,
                    Triggered(Source(Event("event", LifecycleFactKind.BoundaryObservation, boundary, observation)), AllClasses()).Trigger.TriggerClass);
            Assert.Null(Triggered(Source(Event("unknown", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Unknown)), AllClasses()).Trigger);
        }
        [Fact]
        public void Triggers_TakeEachIntakeDegradationKindAsADegradation_AndNoCaptureMissingRecordMissingOrOmittedGap()
        {
            foreach (GapKind kind in Enum.GetValues(typeof(GapKind)))
            {
                var gap = new EvidenceGap("g", Obligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional), EvidenceRequirement.Optional, kind, null, Time(3), null, null);
                bool expected = new[] { GapKind.SourceNeverStarted, GapKind.Degraded, GapKind.ProducerLost, GapKind.DeliveryUnconfirmed, GapKind.CandidateRefused }.Contains(kind);
                Assert.Equal(expected, Triggered(Source(gap), AllClasses()).Trigger != null);
            }
            Assert.NotNull(Triggered(Source(Job("j", "x", JobDisposition.Irrecoverable, null)), AllClasses()).Trigger);
            Assert.Null(Triggered(Source(Job("j", "x", JobDisposition.Pending, null)), AllClasses()).Trigger);
        }
        [Fact]
        public void Triggers_MarkTheTerminalBasisByItsKindAndFactId_AndNeverADegradation()
        {
            var terminal = new TerminalSnapshot("t", TerminalOutcome.Failed, 0, 10, Time(600), new TerminalBasis(BasisKind.Lifecycle, "deadline"));
            Assert.True(Triggered(Source(Event("deadline", LifecycleFactKind.Deadline), terminal), AllClasses()).Trigger.Terminal);
            Assert.False(Triggered(Source(Event("other", LifecycleFactKind.Deadline), terminal), AllClasses()).Trigger.Terminal);
            Assert.False(Triggered(Source(Event("deadline", LifecycleFactKind.BoundaryObservation, BoundaryKind.Encoder, BoundaryObservationKind.Disconnected), terminal), AllClasses()).Trigger.Terminal);
        }
        [Fact]
        public void SealReadiness_JudgesThePinnedSeries_UnreadableNotReady_ConfirmedDefectsOneRequiredGap_AndIgnoresItWithoutAPin()
        {
            var p = Resolved(); var execution = Sealed(p, Settings());
            Assert.Equal(SealNotReadyReason.SourceUnread, Assert.Single(rules.SealReadiness(Census(series: Series(2), assessment: SeriesAssessment.Unreadable), execution, p).NotReady));
            foreach (var assessment in new[] { SeriesAssessment.ConfirmedAbsent, SeriesAssessment.ConfirmedMismatch })
            { var decision = rules.SealReadiness(Census(series: Series(2), assessment: assessment), execution, p); Assert.Equal(Completeness.Incomplete, decision.Completeness);
                Assert.Equal(EvidenceRequirement.Required, decision.SeriesDefectGap.Requirement); Assert.Equal(GapKind.ExpectedRecordMissing, decision.SeriesDefectGap.Kind); }
            Assert.Null(rules.SealReadiness(Census(assessment: SeriesAssessment.ConfirmedAbsent), execution, p).SeriesDefectGap);
        }
        [Fact]
        public void RelatesJob_NeutralLifecycleContextConnectsAdequateJobWithoutCreatingATrigger()
        {
            var p = Video(); var source = Source(Failed()); var neutral = Event("neutral", LifecycleFactKind.BoundaryObservation, BoundaryKind.Runner, BoundaryObservationKind.ProcessIdentityObserved, Command(1));
            var j = Verified("j", TriggerId("Lifecycle", "neutral"), Window("w"));
            Assert.Null(Triggered(Source(neutral), p).Trigger); Assert.False(rules.RelatesJob(source, j, null)); Assert.True(rules.RelatesJob(source, j, neutral));
            Assert.Null(Triggered(source, p, j).CoverageGap); Assert.Null(Triggered(source, p, j).Trigger.FootageGapId);
            Assert.False(rules.RelatesJob(source, j, Event("neutral", LifecycleFactKind.Cleanup, command: new CommandReference(Execution, "adm-1", 2))));
        }
        [Fact]
        public void Qualification_UnknownIncompleteAndForeignPinsNeverBecomeKnownAbsenceOrASeal()
        {
            var p = Video(); var s = Source(Failed()); var foreign = new InventoryReadPin(Binding, Inventory.Revision + 1, Inventory.CommittedEndOffset, Inventory.TailDigest);
            Assert.False(rules.Trigger(s, new TriggerRelations(foreign, History, ImmutableArray<JobRef>.Empty, true, null), p).Established);
            Assert.False(rules.Trigger(s, new TriggerRelations(Inventory, History, ImmutableArray<JobRef>.Empty, false, null), p).Established);
            Assert.False(rules.Assess(One(Diagnostics(), Failed(), complete: false), p).Established);
            Assert.Null(rules.SealReadiness(Census(inventory: foreign, complete: false), Sealed(p, Settings()), p).Completeness);
            var foreignHistory = new ExecutionHistoryPin(Binding, 10, 901, "other"); Assert.Null(rules.SealReadiness(Census(history: foreignHistory), Sealed(p, Settings()), p).Completeness);
            Assert.Equal(Completeness.Complete, rules.SealReadiness(Census(), Sealed(p, Settings(), null), p).Completeness);
        }
        [Fact]
        public void Identity_ExecutionFoldsAsciiOnly_AndAdmissionAndSequenceRemainExact()
        {
            var source = Source(Failed()); var j = Verified("j", TriggerId("Lifecycle", "ctx"), Window("w"));
            Assert.False(rules.RelatesJob(source, j, Event("ctx", LifecycleFactKind.Cleanup, command: new CommandReference(Execution, "ADM-1", 1))));
            Assert.False(rules.RelatesJob(source, j, Event("ctx", LifecycleFactKind.Cleanup, command: new CommandReference("eXEC-1", "adm-1", 2))));
            var f = Failed(); var binding = new ExecutionBinding(Binding.Root, "scope-s", Binding.ActivationId);
            var admission = new CommandAdmission(new CommandReference("scope-s", "adm-1", 1), f.Admission.Meaning, f.Admission.Classification, f.Admission.Started, 1);
            var scoped = new CommandFact(admission, f.Stage, f.Issuance, f.Result, f.Uncertainty, f.Observations, f.Continuation, f.SoftFailureCount, f.Revision);
            var us = new TriggerSourceView(new InventoryReadPin(binding, 5, 500, "i"), new ExecutionHistoryPin(binding, 9, 900, "h"), null, Settings(), TriggerSourceKind.Command, scoped, null, null, null, true);
            var uj = new JobSummary(new JobRef("scope-s", "j", Digest("scope-s", "trigger", "Lifecycle", "ctx"), 3), new ProducerRef("scope-s", "capture", EvidenceSourceKind.BrowserFrames, 1), j.TriggerClass, JobDisposition.Pending, PendingReason.None, null, null, j.Windows, null, null);
            Assert.False(rules.RelatesJob(us, uj, Event("ctx", LifecycleFactKind.Cleanup, command: new CommandReference("scope-\u017F", "adm-1", 1))));
            Assert.True(rules.RelatesJob(us, uj, Event("ctx", LifecycleFactKind.Cleanup, command: new CommandReference("SCOPE-S", "adm-1", 1))));
            Assert.True(rules.RelatesJob(source, j, Event("ctx", LifecycleFactKind.Cleanup, command: new CommandReference("EXEC-1", "adm-1", 1))));
        }
        [Fact]
        public void CoverageFold_UnknownOrForeignInputCannotBorrowAnAdequateAlternative_AndEqualRankKeepsFirst()
        {
            var j = Verified("j", TriggerId("Command", "adm-1"), Window("w")); var adequate = Coverage(j);
            var unknown = rules.AssessJobCoverage(new JobCoverageView(Inventory, j, null, null, Reports(), true));
            var fold = rules.CombineCoverage(rules.CombineCoverage(null, adequate), unknown); Assert.False(fold.Complete);
            Assert.False(rules.Trigger(Source(Failed()), new TriggerRelations(Inventory, History, ImmutableArray.Create(j.Job, new JobRef(Execution, "j2", j.Job.TriggerId, 3)), true, fold), Video()).Established);
            var foreign = new InventoryReadPin(Binding, 6, 600, "other");
            Assert.False(rules.CombineCoverage(rules.CombineCoverage(null, adequate), rules.AssessJobCoverage(new JobCoverageView(foreign, j, Retired(EvidenceSourceKind.BrowserFrames), true, Reports(), true))).Complete);
            var a = Verified("a", j.Job.TriggerId, Window("w", Missing("same", 120, 130))); var b = Verified("a", j.Job.TriggerId, Window("w", Missing("same", 150, 160)));
            var equal = rules.CombineCoverage(rules.CombineCoverage(null, Coverage(a)), Coverage(b)); Assert.Equal(120, equal.Best.From.SourceTick);
        }
        [Fact]
        public void SealEntry_FullPayloadIdentityAndKnownUseRequirementAreNecessaryForAnUnavailableRow()
        {
            var item = Item("i"); var wrong = new EvidenceReference(Execution, "i", 2, "foreign-generation", 10, "sha-i");
            Assert.Equal(SealNotReadyReason.PayloadUnverified, Assert.Single(Entry(item, check: wrong).NotReady));
            Assert.Equal(SealNotReadyReason.SourceUnread, Assert.Single(Entry(item, PayloadAssessment.ConfirmedAbsent, required: null).NotReady));
            Assert.Equal(EvidenceRequirement.Optional, Entry(item, PayloadAssessment.ConfirmedMismatch, required: false).DefectGap.Requirement);
            Assert.Equal(ItemUseSetStanding.Unknown, Entry(item).Entry.UseSummary.Standing); Assert.Null(Entry(item).Entry.UseSummary.Count);
        }
        [Fact]
        public void Coverage_TheFourCanonicalSlotsKeepOrder_AndUnknownMissingIsNotEmpty()
        {
            var j = Verified("j", TriggerId("Command", "adm-1"), Window("w"));
            var slots = new[] { Loss("Provider", "Ordinary", Time(120), Time(130)), Loss("Ingress", "Ordinary", Time(120), Time(130)),
                Loss("Ingress", "Cutoff", Time(120), Time(130)), Loss("TemporaryStorage", "Ordinary", Time(120), Time(130)) };
            for (int i = 0; i < 4; i++)
            { var reports = new EvidenceGap[4]; reports[i] = slots[i]; Assert.Equal("ReportedLoss", Covered(Video(), Coverage(j, reports: ImmutableArray.Create(reports)), j).CoverageGap.Stage); }
            Assert.False(Coverage(j, reports: Reports(provider: slots[1])).Complete);
            Assert.False(rules.AssessJobCoverage(new JobCoverageView(Inventory, j, Retired(EvidenceSourceKind.BrowserFrames), true, default(ImmutableArray<EvidenceGap>), true)).Complete);
            var unknown = new JobWindow("unknown", Time(100), Time(200), false, ImmutableArray<JobFrame>.Empty, ImmutableArray.Create((EvidenceGap)null));
            var u = Verified("j", j.Job.TriggerId, unknown); Assert.Equal("Unestablished", Covered(Video(), Coverage(u), u).CoverageGap.Stage);
            var old = Loss("Ingress", "Ordinary", null, Time(50)); Assert.Null(Covered(Video(), Coverage(j, reports: Reports(ingress: old)), j).CoverageGap);
        }
        [Fact]
        public void CoverageFold_CheckedOverflowNeverBecomesAnExactTallyOrAdequateResult()
        {
            var j = Verified("j", TriggerId("Command", "adm-1"), Window("w", Missing("m", 120, 130)));
            var current = new CoverageFold(Inventory, true, long.MaxValue, true, false, 0, 0, long.MaxValue, null);
            var folded = rules.CombineCoverage(current, Coverage(j)); Assert.False(folded.Complete); Assert.Null(folded.Jobs); Assert.Null(folded.Recorded);
        }
        [Fact]
        public void AppliesToInstance_UsesAllVerificationIntentsAndRetainedStage_WithoutReorderingContexts()
        {
            foreach (var intent in new[] { CommandIntent.VerifyProperty, CommandIntent.VerifyCollection, CommandIntent.WaitCondition })
            {
                var f = Fact(1, ObjectiveResultKind.Succeeded, intent: intent, wait: WaitIntent.Verification);
                Assert.True(rules.AppliesToInstance(Stills(), f, null, Resolved(Stills())));
            }
            Assert.False(rules.AppliesToInstance(Stills(), Fact(1, ObjectiveResultKind.Succeeded, intent: CommandIntent.WaitCondition), null, Resolved(Stills())));
            Assert.False(rules.AppliesToInstance(Diagnostics(), UncertainFact(1, DiagnosticsCollection.NotApplicable), null, Resolved(Diagnostics())));
            var o = Diagnostics(TriggerClass.ExecutionTimeout); var p = Resolved(o); var c1 = Fact(1, null); var c2 = Fact(2, null);
            var s2 = Source(Event("d2", LifecycleFactKind.Deadline, command: Command(2))); var s1 = Source(Event("d1", LifecycleFactKind.Deadline, command: Command(1)));
            Assert.True(rules.AppliesToInstance(o, c2, s2, p)); Assert.False(rules.AppliesToInstance(o, c1, s2, p));
            var g2 = rules.Assess(One(o, c2, Triggered(s2, p)), p).Gap; var g1 = rules.Assess(One(o, c1, Triggered(s1, p)), p).Gap;
            Assert.Equal(Digest(Execution, "diagnostics", "adm-2", "ExecutionTimeout"), g2.GapId);
            Assert.Equal(Digest(Execution, "diagnostics", "adm-1", "ExecutionTimeout"), g1.GapId);
            var duplicateContext = Source(Event("d2-again", LifecycleFactKind.Deadline, command: Command(2)));
            Assert.Equal(g2.GapId, rules.Assess(One(o, c2, Triggered(duplicateContext, p)), p).Gap.GapId);
        }
    }
}



