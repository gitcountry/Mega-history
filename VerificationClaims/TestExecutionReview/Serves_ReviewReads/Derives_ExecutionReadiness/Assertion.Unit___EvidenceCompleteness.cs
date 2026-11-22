//◆ Scope: Checks pure assessment of promised evidence and unknown coverage.
using System;
using System.Collections.Immutable;
using Xunit;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    public sealed class EvidenceCompletenessTest
    {
        private readonly IEvidenceCompleteness _subject;

        public EvidenceCompletenessTest()
        {
            UnitFactory.Create(out _subject, out _);
        }

        private static ObservationTime At(long tick)
        {
            DateTimeOffset epoch = new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);
            return new ObservationTime("Test", true, tick, tick, Disposition.Observed, epoch, epoch,
                TimeShape.Point, TimeSpan.Zero);
        }

        //◆ BoundInference:
        //◆   From:       A derived window bound.
        //◆   Warrants:   SourceKnown is false while the bound is established in the same domain.
        private static ObservationTime Derived(long tick)
        {
            DateTimeOffset epoch = new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);
            return new ObservationTime("Test", false, tick, tick, Disposition.Observed, epoch, epoch,
                TimeShape.Point, TimeSpan.Zero);
        }

        private static CommandReference Ref(string admissionId, long sequence = 1)
        {
            return new CommandReference("exec-1", admissionId, sequence);
        }

        private static CommandCoverage VerifyCommand(string admissionId, ObjectiveResultKind? result,
            CommandStage stage = CommandStage.Completed, DiagnosticsCollection diagnostics = DiagnosticsCollection.NotApplicable)
        {
            return new CommandCoverage(Ref(admissionId), CommandIntent.VerifyProperty, WaitIntent.NotAWait,
                EffectiveClassification.ContinuationPermitted, stage, UncertaintyKind.None, result,
                ContinuationKind.Continue, 0, diagnostics, At(1));
        }

        private static CommandCoverage FailureCommand(string admissionId, EffectiveClassification classification,
            ObjectiveResultKind result, int? softFailureCount = null)
        {
            return new CommandCoverage(Ref(admissionId), CommandIntent.ActivateTarget, WaitIntent.NotAWait,
                classification, CommandStage.Completed, UncertaintyKind.None, result, ContinuationKind.Continue,
                softFailureCount, DiagnosticsCollection.NotApplicable, At(1));
        }

        private static LifecycleFact Deadline(string admissionId = null, string identity = "lc-deadline")
        {
            return new LifecycleFact(identity, LifecycleFactKind.Deadline, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                admissionId == null ? null : Ref(admissionId), At(1), null, null, OwnClosureScope.None, null,
                null, 1L);
        }

        private static LifecycleFact OriginalBoundaryLoss(string admissionId, BoundaryKind boundary,
            BoundaryObservationKind observation, string identity = "lc-boundary")
        {
            return new LifecycleFact(identity, LifecycleFactKind.BoundaryObservation, boundary, observation,
                ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                admissionId == null ? null : Ref(admissionId), At(1), null, null, OwnClosureScope.None, null,
                null, 1L);
        }

        private static LifecycleFact OwnClosureBoundary(string admissionId, BoundaryKind boundary,
            BoundaryObservationKind observation)
        {
            return new LifecycleFact("lc-ownclosure", LifecycleFactKind.BoundaryObservation, boundary, observation,
                ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                admissionId == null ? null : Ref(admissionId), At(1), null, null, OwnClosureScope.Session, null,
                null, 1L);
        }

        private static GapFact DegradationGap(string identity, GapKind kind, string admissionId = null)
        {
            return new GapFact(identity, "producer-opaque-text", EvidenceSourceKind.FailureVideo, kind, "reason",
                admissionId == null ? null : Ref(admissionId), null, null,
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.EvidenceDegradation), At(1));
        }

        private static EvidenceObligation Obligation(EvidenceSourceKind source, EvidenceRequirement requirement,
            TriggerClass? triggerClass = null)
        {
            return new EvidenceObligation(source, requirement, triggerClass);
        }

        private static FrozenPolicyResolution Policy(params EvidenceObligation[] obligations)
        {
            PolicyTerms terms = new PolicyTerms("v1", ImmutableArray.Create(obligations), null, null, null);
            return new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "digest-1", terms, InvalidSettingsReason.None);
        }

        private static CompletenessFacts Facts(
            FrozenPolicyResolution policy,
            ImmutableArray<CommandCoverage>? commands = null,
            ImmutableArray<WindowCoverage>? windows = null,
            ImmutableArray<StillFact>? stills = null,
            ImmutableArray<JobProgress>? jobProgress = null,
            ImmutableArray<UnassignedDiagnosticCoverage>? unassignedDiagnostics = null,
            ImmutableArray<GapFact>? gaps = null,
            ImmutableArray<LifecycleFact>? lifecycle = null,
            long? resourceSamples = null,
            bool? captureClosed = null,
            bool? sourcesComplete = null,
            int? frozenSoftFailureMaximum = null, bool finalized = false, bool commandsReachedEnd = true)
        {
            return new CompletenessFacts(
                policy,
                commands ?? ImmutableArray<CommandCoverage>.Empty,
                lifecycle ?? ImmutableArray<LifecycleFact>.Empty,
                unassignedDiagnostics ?? ImmutableArray<UnassignedDiagnosticCoverage>.Empty,
                windows ?? ImmutableArray<WindowCoverage>.Empty,
                stills ?? ImmutableArray<StillFact>.Empty,
                ImmutableArray<VideoJob>.Empty,
                jobProgress ?? ImmutableArray<JobProgress>.Empty,
                ImmutableArray<QualifiedArtifact>.Empty,
                gaps ?? ImmutableArray<GapFact>.Empty,
                resourceSamples,
                captureClosed,
                sourcesComplete,
                ObservedEffect.None,
                frozenSoftFailureMaximum, finalized, commandsReachedEnd);
        }

        //◆ Invariant:    The default observer reading uses exact zero counts and no acting tail. Cases that exercise
        //◆               scalars or sequence set them explicitly.
        private static UnassignedDiagnosticCoverage UnassignedDiagnostic(DiagnosticsCollection collection,
            long dropped = 0, long droppedBytes = 0, bool countsExact = true, int callbacksActing = 0,
            long evidenceSequence = 1)
        {
            return new UnassignedDiagnosticCoverage(new ObservedSession("session-1", 1), At(1), collection, null,
                dropped, droppedBytes, countsExact, callbacksActing, evidenceSequence);
        }

        private static GapFact Gap(string identity, GapKind kind, EvidenceSourceKind source,
            EvidenceRequirement requirement, TriggerClass? triggerClass = null)
        {
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use raw Source text unrelated to its typed obligation.
            //◇   Because:    A fold that parses the opaque string instead of using the typed source would fail.
            return new GapFact(identity, "producer-opaque-text", source, kind, "reason", null, null, null,
                new EvidenceObligation(source, requirement, triggerClass), At(1));
        }

        //◆ Invariant:    The browser-frame loss fixture carries an observed envelope and no command or window. Its
        //◆               named obligation supplies association rather than scope.
        private static GapFact SourceLossGap(string identity, GapKind kind, ObservationTime from, ObservationTime to,
            EvidenceObligation namedObligation)
        {
            return new GapFact(identity, nameof(EvidenceSourceKind.BrowserFrames), EvidenceSourceKind.BrowserFrames,
                kind, "the retire stage reported dropped frames", null, null,
                new MissingExtent(from, to,
                    "the observed envelope of this cause's lost frames, not an exact missing interval"),
                namedObligation, At(1));
        }

        //◆ Invariant:    Null origin is unestablished. This fixture carries no command or window. A null obligation
        //◆               models the refusal disclosure.
        private static GapFact UnestablishedOriginGap(string identity, EvidenceObligation namedObligation)
        {
            return new GapFact(identity, "producer-opaque-text", null, GapKind.Missing, "reason", null, null,
                new MissingExtent(At(15), At(25), "reason"), namedObligation, At(1));
        }

        //◆ Invariant:    This unestablished-origin fixture retains an actual command scope.
        private static GapFact MemberBoundStillLossGap(string identity, string admissionId,
            EvidenceRequirement requirement)
        {
            return new GapFact(identity, nameof(EvidenceSourceKind.VerificationStills), null, GapKind.Missing,
                "this verification still was not recordable", Ref(admissionId), null,
                new MissingExtent(At(15), At(15),
                    "the one frame this verification still named, which no record holds"),
                Obligation(EvidenceSourceKind.VerificationStills, requirement), At(1));
        }

        //◆ Invariant:    The successful command's own ending closes the still span. Null leaves it unestablished.
        private static CommandCoverage VerifiedEndingAt(string admissionId, ObservationTime ending)
        {
            return new CommandCoverage(Ref(admissionId), CommandIntent.VerifyProperty, WaitIntent.NotAWait,
                EffectiveClassification.ContinuationPermitted, CommandStage.Completed, UncertaintyKind.None,
                ObjectiveResultKind.Succeeded, ContinuationKind.Continue, 0, DiagnosticsCollection.NotApplicable,
                ending);
        }

        private static StillFact StillAt(string stillId, string admissionId, EvidenceRequirement requirement,
            long tick)
        {
            return new StillFact(stillId, Ref(admissionId),
                Obligation(EvidenceSourceKind.VerificationStills, requirement),
                new FrameReference("frame-" + stillId, "frames/" + stillId + ".jpg", null, null, At(tick),
                    At(tick), FrameRepresentation.Observed, 1L));
        }

        private static ObservationTime Foreign(long tick)
        {
            DateTimeOffset epoch = new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);
            return new ObservationTime("OtherDomain", true, tick, tick, Disposition.Observed, epoch, epoch,
                TimeShape.Point, TimeSpan.Zero);
        }

        private static JobProgress AcceptedEncode(string jobId)
        {
            return new JobProgress(jobId, "attempt-1", JobStanding.Completed, null, null, null,
                new QualifiedArtifact("art-" + jobId, jobId, null, "video", "rule", jobId + ".mp4", null,
                    "digest-" + jobId, At(2)), At(2));
        }

        private static CoverageItem Find(CompletenessAssessment assessment, EvidenceSourceKind source)
        {
            foreach (CoverageItem item in assessment.Items)
                if (item.Source == source)
                    return item;
            return null;
        }

        //◆ Scope:        Distinguish missing or unknown resources from complete coverage without any optional capture
        //◆               promises.
        [Fact]
        public void Assess_RequiresResourceEvidenceForEveryExecution()
        {
            CompletenessAssessment unknownSamples = _subject.Assess(Facts(Policy(), resourceSamples: null,
                captureClosed: true, sourcesComplete: true));
            CoverageItem unknownItem = Find(unknownSamples, EvidenceSourceKind.ResourceSeries);
            Assert.NotNull(unknownItem);
            Assert.Equal(EvidenceRequirement.Required, unknownItem.Requirement);
            Assert.Equal(CoverageStanding.Unknown, unknownItem.Standing);
            Assert.Equal(EvidenceCompleteness.Owed, unknownSamples.Completeness);

            CompletenessAssessment zeroSamples = _subject.Assess(Facts(Policy(), resourceSamples: 0,
                captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Missing, Find(zeroSamples, EvidenceSourceKind.ResourceSeries).Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, zeroSamples.Completeness);

            CompletenessAssessment healthySamples = _subject.Assess(Facts(Policy(), resourceSamples: 3,
                captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(healthySamples, EvidenceSourceKind.ResourceSeries).Standing);
            Assert.Equal(EvidenceCompleteness.Complete, healthySamples.Completeness);
        }

        //◆ Invariant:    Coverage follows frozen policy and preserves required versus optional.
        [Fact]
        public void Assess_DerivesRequiredEvidenceFromFrozenCommandAndWindowFacts()
        {
            ImmutableArray<CommandCoverage> twoSuccesses = ImmutableArray.Create(
                VerifyCommand("c1", ObjectiveResultKind.Succeeded), VerifyCommand("c2", ObjectiveResultKind.Succeeded));

            CompletenessAssessment requiredCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required)),
                commands: twoSuccesses, resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem requiredItem = Find(requiredCase, EvidenceSourceKind.VerificationStills);
            Assert.NotNull(requiredItem);
            Assert.Equal(EvidenceRequirement.Required, requiredItem.Requirement);
            Assert.Equal(2, requiredItem.Expected);
            Assert.Equal(0, requiredItem.Present);
            Assert.Equal(CoverageStanding.Missing, requiredItem.Standing);

            CompletenessAssessment optionalCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional)),
                commands: twoSuccesses, resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem optionalItem = Find(optionalCase, EvidenceSourceKind.VerificationStills);
            Assert.Equal(EvidenceRequirement.Optional, optionalItem.Requirement);
            Assert.Equal(CoverageStanding.Degraded, optionalItem.Standing);

            CompletenessAssessment undeclaredCase = _subject.Assess(Facts(Policy(), commands: twoSuccesses,
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Null(Find(undeclaredCase, EvidenceSourceKind.VerificationStills));
        }

        //◆ Scope:        Keep unknown selected counts, timing and diagnostics distinct from established zero.
        [Fact]
        public void Assess_KeepsUnknownCountsAndClockCoverageDistinctFromZero()
        {
            WindowCoverage unknownWindow = new WindowCoverage("w1", Ref("c1"),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                null, null, null, ImmutableArray<string>.Empty);
            WindowCoverage healthyWindow = new WindowCoverage("w2", Ref("c2"),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                5, At(1), At(3), ImmutableArray.Create("job-1"));
            JobProgress completedJob = new JobProgress("job-1", "attempt-1", JobStanding.Completed, null, null, null,
                new QualifiedArtifact("art-1", "job-1", Ref("c2"), "video", "rule", "out.mp4", null, "digest", At(2)),
                At(2));

            CompletenessAssessment assessment = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure)),
                windows: ImmutableArray.Create(unknownWindow, healthyWindow),
                jobProgress: ImmutableArray.Create(completedJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));

            CoverageItem video = Find(assessment, EvidenceSourceKind.FailureVideo);
            Assert.Equal(2, video.Expected);
            Assert.Equal(1, video.Present);
            Assert.Equal(1, video.Unknown);
            Assert.Equal(CoverageStanding.Unknown, video.Standing);

            CommandCoverage interrupted = VerifyCommand("c3", ObjectiveResultKind.Succeeded,
                diagnostics: DiagnosticsCollection.Interrupted);
            CompletenessAssessment diagnosticsCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)),
                commands: ImmutableArray.Create(interrupted),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem diagnosticsItem = Find(diagnosticsCase, EvidenceSourceKind.BrowserDiagnostics);
            Assert.Equal(1, diagnosticsItem.Expected);
            Assert.Equal(0, diagnosticsItem.Present);
            Assert.Equal(CoverageStanding.Missing, diagnosticsItem.Standing);
        }

        //◆ Scope:        Hold obligation, selected count and completed job fixed while comparing a derived bound with
        //◆               an absent one. SourceKnown alone does not establish whether a bound exists.
        [Fact]
        public void Assess_TreatsADerivedWindowExtentAsEstablished_AndOnlyAnAbsentBoundAsUnknown()
        {
            EvidenceObligation obligation = Obligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            JobProgress completedJob = new JobProgress("job-1", "attempt-1", JobStanding.Completed, null, null, null,
                new QualifiedArtifact("art-1", "job-1", Ref("c1"), "video", "rule", "out.mp4", null, "digest", At(2)),
                At(2));

            WindowCoverage derivedBounds = new WindowCoverage("w1", Ref("c1"), obligation, 5,
                Derived(1), Derived(3), ImmutableArray.Create("job-1"));
            CompletenessAssessment derivedCase = _subject.Assess(Facts(Policy(obligation),
                windows: ImmutableArray.Create(derivedBounds), jobProgress: ImmutableArray.Create(completedJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem derivedVideo = Find(derivedCase, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, derivedVideo.Present);
            Assert.Equal(0, derivedVideo.Unknown);
            Assert.Equal(CoverageStanding.Complete, derivedVideo.Standing);

            WindowCoverage openEnd = new WindowCoverage("w1", Ref("c1"), obligation, 5,
                Derived(1), null, ImmutableArray.Create("job-1"));
            CompletenessAssessment openCase = _subject.Assess(Facts(Policy(obligation),
                windows: ImmutableArray.Create(openEnd), jobProgress: ImmutableArray.Create(completedJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem openVideo = Find(openCase, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, openVideo.Unknown);
            Assert.Equal(CoverageStanding.Unknown, openVideo.Standing);
        }

        //◆ Invariant:    Required video is owed by actual qualifying failures. One same-class command's window cannot
        //◆               cover another command's missing footage.
        [Fact]
        public void Assess_DerivesRequiredVideoFromTheActualQualifyingFailureNotOnlyFromRecordedWindows()
        {
            CommandCoverage blockingFailure = FailureCommand("c1", EffectiveClassification.Blocking,
                ObjectiveResultKind.Failed);
            CompletenessAssessment noWindowAtAll = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure)),
                commands: ImmutableArray.Create(blockingFailure),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem video = Find(noWindowAtAll, EvidenceSourceKind.FailureVideo);
            Assert.NotNull(video);
            Assert.Equal(1, video.Expected);
            Assert.Equal(0, video.Present);
            Assert.Equal(CoverageStanding.Missing, video.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, noWindowAtAll.Completeness);

            CommandCoverage succeeded = FailureCommand("c0", EffectiveClassification.Blocking,
                ObjectiveResultKind.Succeeded);
            CompletenessAssessment healthyOnly = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure)),
                commands: ImmutableArray.Create(succeeded), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            Assert.Null(Find(healthyOnly, EvidenceSourceKind.FailureVideo));

            CommandCoverage failureA = FailureCommand("ca", EffectiveClassification.Blocking, ObjectiveResultKind.Failed);
            CommandCoverage failureB = FailureCommand("cb", EffectiveClassification.Blocking, ObjectiveResultKind.Failed);
            WindowCoverage windowA = new WindowCoverage("w-a", Ref("ca"),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                5, At(1), At(3), ImmutableArray.Create("job-a"));
            JobProgress jobA = new JobProgress("job-a", "a1", JobStanding.Completed, null, null, null,
                new QualifiedArtifact("art-a", "job-a", Ref("ca"), "video", "rule", "a.mp4", null, "da", At(2)), At(2));

            CompletenessAssessment twoFailuresOneWindow = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure)),
                commands: ImmutableArray.Create(failureA, failureB), windows: ImmutableArray.Create(windowA),
                jobProgress: ImmutableArray.Create(jobA), resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem twoCase = Find(twoFailuresOneWindow, EvidenceSourceKind.FailureVideo);
            Assert.Equal(2, twoCase.Expected);
            Assert.Equal(1, twoCase.Present);
            Assert.Equal(1, twoCase.Missing);
            Assert.Equal(CoverageStanding.Missing, twoCase.Standing);
        }

        //◆ Invariant:    Before closure, an absent promised window is Pending and the assessment stays Owed.
        [Fact]
        public void Assess_KeepsAnUnmatchedCauseBeforeClosurePendingNeverMissing()
        {
            CommandCoverage blockingFailure = FailureCommand("c1", EffectiveClassification.Blocking,
                ObjectiveResultKind.Failed);
            CompletenessAssessment openCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure)),
                commands: ImmutableArray.Create(blockingFailure), resourceSamples: 1, captureClosed: false,
                sourcesComplete: false));
            CoverageItem video = Find(openCase, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, video.Expected);
            Assert.Equal(CoverageStanding.Pending, video.Standing);
            Assert.Equal(EvidenceCompleteness.Owed, openCase.Completeness);
        }

        [Fact]
        public void Assess_ReportsTheExcludedFailureClassWithoutChangingTheOtherClassCoverage()
        {
            var commands = ImmutableArray.Create(
                FailureCommand("blocking", EffectiveClassification.Blocking, ObjectiveResultKind.Failed),
                FailureCommand("continued", EffectiveClassification.ContinuationPermitted,
                    ObjectiveResultKind.WaitExpired, softFailureCount: 1));
            FrozenPolicyResolution blockingOnly = Policy(
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure));
            FrozenPolicyResolution continuedOnly = Policy(
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ContinuedFailure));

            CompletenessAssessment afterClosure = _subject.Assess(Facts(blockingOnly, commands: commands,
                resourceSamples: 1, captureClosed: true, sourcesComplete: true, frozenSoftFailureMaximum: 3));
            Assert.Equal(TriggerClass.ContinuedFailure, Assert.Single(afterClosure.FailureVideoPolicyExclusions));
            Assert.Equal(2, afterClosure.Items.Length);
            CoverageItem missing = Find(afterClosure, EvidenceSourceKind.FailureVideo);
            Assert.Equal(TriggerClass.BlockingFailure, missing.TriggerClass);
            Assert.Equal(CoverageStanding.Missing, missing.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, afterClosure.Completeness);

            CompletenessAssessment beforeClosure = _subject.Assess(Facts(continuedOnly, commands: commands,
                resourceSamples: 1, captureClosed: false, sourcesComplete: false, frozenSoftFailureMaximum: 3));
            Assert.Equal(TriggerClass.BlockingFailure, Assert.Single(beforeClosure.FailureVideoPolicyExclusions));
            Assert.Equal(2, beforeClosure.Items.Length);
            CoverageItem pending = Find(beforeClosure, EvidenceSourceKind.FailureVideo);
            Assert.Equal(TriggerClass.ContinuedFailure, pending.TriggerClass);
            Assert.Equal(CoverageStanding.Pending, pending.Standing);
            Assert.Equal(EvidenceCompleteness.Owed, beforeClosure.Completeness);
        }

        [Fact]
        public void Assess_LeavesVideoPolicyExclusionsUnknownWithoutPolicyOrCommandClassification()
        {
            FrozenPolicyResolution noVideo = Policy();
            var blocking = ImmutableArray.Create(FailureCommand("blocking", EffectiveClassification.Blocking,
                ObjectiveResultKind.Failed));
            var permitted = ImmutableArray.Create(FailureCommand("continued", EffectiveClassification.ContinuationPermitted,
                ObjectiveResultKind.Failed, softFailureCount: 1));
            var unavailable = new FrozenPolicyResolution(FrozenPolicyKind.Unavailable, null, null, InvalidSettingsReason.None);

            Assert.True(_subject.Assess(Facts(unavailable, commands: blocking)).FailureVideoPolicyExclusions.IsDefault);
            Assert.True(_subject.Assess(Facts(noVideo, commands: blocking, commandsReachedEnd: false))
                .FailureVideoPolicyExclusions.IsDefault);
            Assert.True(_subject.Assess(Facts(noVideo, commands: permitted)).FailureVideoPolicyExclusions.IsDefault);
            Assert.Empty(_subject.Assess(Facts(noVideo)).FailureVideoPolicyExclusions);

            FrozenPolicyResolution optionalVideo = Policy(Obligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Optional, TriggerClass.BlockingFailure));
            Assert.Empty(_subject.Assess(Facts(optionalVideo, commands: blocking)).FailureVideoPolicyExclusions);
            Assert.Empty(_subject.Assess(Facts(noVideo, commands: permitted, frozenSoftFailureMaximum: 0))
                .FailureVideoPolicyExclusions);
        }

        //◆ Scope:        Compare recorded soft counts below and above the frozen maximum. Withhold the maximum to
        //◆               establish Unknown and prevent a Complete assessment.
        [Fact]
        public void Assess_DerivesContinuedAndThresholdVideoFromTheActualFrozenMaximumAndCannotCompleteWhenItIsUnknown()
        {
            CommandCoverage belowMaximum = FailureCommand("c1", EffectiveClassification.ContinuationPermitted,
                ObjectiveResultKind.Failed, softFailureCount: 1);
            CompletenessAssessment continuedCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ContinuedFailure)),
                commands: ImmutableArray.Create(belowMaximum), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true, frozenSoftFailureMaximum: 3));
            CoverageItem continuedItem = Find(continuedCase, EvidenceSourceKind.FailureVideo);
            Assert.NotNull(continuedItem);
            Assert.Equal(TriggerClass.ContinuedFailure, continuedItem.TriggerClass);
            Assert.Equal(CoverageStanding.Missing, continuedItem.Standing);

            CommandCoverage aboveMaximum = FailureCommand("c2", EffectiveClassification.ContinuationPermitted,
                ObjectiveResultKind.WaitExpired, softFailureCount: 5);
            CompletenessAssessment thresholdCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ContinuationThreshold)),
                commands: ImmutableArray.Create(aboveMaximum), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true, frozenSoftFailureMaximum: 3));
            CoverageItem thresholdItem = Find(thresholdCase, EvidenceSourceKind.FailureVideo);
            Assert.NotNull(thresholdItem);
            Assert.Equal(TriggerClass.ContinuationThreshold, thresholdItem.TriggerClass);
            Assert.Equal(CoverageStanding.Missing, thresholdItem.Standing);

            CommandCoverage unknownMaximum = FailureCommand("c3", EffectiveClassification.ContinuationPermitted,
                ObjectiveResultKind.Failed, softFailureCount: 9);
            CompletenessAssessment unknownCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ContinuedFailure)),
                commands: ImmutableArray.Create(unknownMaximum), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true, frozenSoftFailureMaximum: null));
            CoverageItem unknownItem = Find(unknownCase, EvidenceSourceKind.FailureVideo);
            Assert.NotNull(unknownItem);
            Assert.Equal(CoverageStanding.Unknown, unknownItem.Standing);
            Assert.NotEqual(EvidenceCompleteness.Complete, unknownCase.Completeness);
        }

        //◆ Scope:        Distinguish a recorded deadline and original boundary loss from the same observation within
        //◆               own closure.
        [Fact]
        public void Assess_DerivesDeadlineAndOriginalBoundaryLossFromLifecycleButNeverFromOwnClosure()
        {
            CompletenessAssessment deadlineCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout)),
                lifecycle: ImmutableArray.Create(Deadline()), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            Assert.Equal(CoverageStanding.Missing, Find(deadlineCase, EvidenceSourceKind.FailureVideo).Standing);

            CompletenessAssessment originalLossCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.InterruptionOrBoundaryLoss)),
                lifecycle: ImmutableArray.Create(
                    OriginalBoundaryLoss("c1", BoundaryKind.Chrome, BoundaryObservationKind.Disconnected)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Missing, Find(originalLossCase, EvidenceSourceKind.FailureVideo).Standing);

            CompletenessAssessment ownClosureCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.InterruptionOrBoundaryLoss)),
                lifecycle: ImmutableArray.Create(
                    OwnClosureBoundary("c1", BoundaryKind.Chrome, BoundaryObservationKind.Disconnected)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Null(Find(ownClosureCase, EvidenceSourceKind.FailureVideo));
            Assert.Equal(EvidenceCompleteness.Complete, ownClosureCase.Completeness);
        }

        //◆ Scope:        Keep a named orphan separate from an unmatched cause. Only an unreferenced window leaves
        //◆               the relationship Unknown; a positively linked command retains its own standing.
        //◆ BoundInference:
        //◆   From:       SourcesComplete.
        //◆   Warrants:   Source discovery was complete.
        //◆   LeavesOpen: Whether all required facts were recorded.
        [Fact]
        public void Assess_KeepsNamedWindowSeparateFromAnUnmatchedCause_AndOnlyUnreferencedWindowsLeaveTheJoinUnknown()
        {
            WindowCoverage orphan = new WindowCoverage("w-a", Ref("ca"),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout),
                5, At(1), At(3), ImmutableArray.Create("job-a"));
            JobProgress completedJob = new JobProgress("job-a", "a1", JobStanding.Completed, null, null, null,
                new QualifiedArtifact("art-a", "job-a", Ref("ca"), "video", "rule", "a.mp4", null, "da", At(2)), At(2));

            CompletenessAssessment counterexample = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout)),
                lifecycle: ImmutableArray.Create(Deadline()),
                windows: ImmutableArray.Create(orphan),
                jobProgress: ImmutableArray.Create(completedJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem item = Find(counterexample, EvidenceSourceKind.FailureVideo);
            Assert.NotNull(item);
            Assert.Equal(2, item.Expected);
            Assert.Equal(1, item.Present);
            Assert.Equal(1, item.Missing);
            Assert.Equal(0, item.Unknown);
            Assert.Equal(CoverageStanding.Missing, item.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, counterexample.Completeness);

            WindowCoverage unreferenced = new WindowCoverage("w-unreferenced", null, orphan.Obligation,
                5, At(1), At(3), ImmutableArray.Create("job-a"));
            CompletenessAssessment unknownJoin = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout)),
                lifecycle: ImmutableArray.Create(Deadline()), windows: ImmutableArray.Create(unreferenced),
                jobProgress: ImmutableArray.Create(completedJob), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            CoverageItem unknownItem = Find(unknownJoin, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, unknownItem.Expected);
            Assert.Equal(0, unknownItem.Present);
            Assert.Equal(1, unknownItem.Unknown);
            Assert.Equal(CoverageStanding.Unknown, unknownItem.Standing);
            Assert.Equal(EvidenceCompleteness.Owed, unknownJoin.Completeness);

            CommandCoverage namedFailure = FailureCommand("ca", EffectiveClassification.Blocking, ObjectiveResultKind.Failed);
            WindowCoverage namedWindow = new WindowCoverage("w-named", Ref("ca"),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                5, At(1), At(3), ImmutableArray.Create("job-named"));
            JobProgress namedJob = new JobProgress("job-named", "a2", JobStanding.Completed, null, null, null,
                new QualifiedArtifact("art-n", "job-named", Ref("ca"), "video", "rule", "n.mp4", null, "dn", At(2)), At(2));
            CompletenessAssessment namedMatch = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure)),
                commands: ImmutableArray.Create(namedFailure), windows: ImmutableArray.Create(namedWindow),
                jobProgress: ImmutableArray.Create(namedJob), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            CoverageItem namedItem = Find(namedMatch, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, namedItem.Expected);
            Assert.Equal(1, namedItem.Present);
            Assert.Equal(CoverageStanding.Complete, namedItem.Standing);
        }

        //◆ Scope:        Require both the lifecycle identity match and a completed accepted output. Compare a different
        //◆               recorded cause and an absent legacy reference.
        [Fact]
        public void Assess_CompletesAGlobalCauseOnlyThroughItsOwnRecordedReferenceAndItsAcceptedJob()
        {
            JobProgress acceptedJob = new JobProgress("job-dl", "a1", JobStanding.Completed, null, null, null,
                new QualifiedArtifact("art-dl", "job-dl", null, "video", "rule", "dl.mp4", null, "ddl", At(2)), At(2));

            WindowCoverage referenced = new WindowCoverage("w-dl", null,
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout),
                5, At(1), At(3), ImmutableArray.Create("job-dl"), "lc-deadline");
            CompletenessAssessment matchedCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout)),
                lifecycle: ImmutableArray.Create(Deadline()), windows: ImmutableArray.Create(referenced),
                jobProgress: ImmutableArray.Create(acceptedJob), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            CoverageItem matchedItem = Find(matchedCase, EvidenceSourceKind.FailureVideo);
            Assert.NotNull(matchedItem);
            Assert.Equal(1, matchedItem.Expected);
            Assert.Equal(1, matchedItem.Present);
            Assert.Equal(0, matchedItem.Unknown);
            Assert.Equal(0, matchedItem.Missing);
            Assert.Equal(CoverageStanding.Complete, matchedItem.Standing);
            Assert.Equal(EvidenceCompleteness.Complete, matchedCase.Completeness);

            WindowCoverage otherEvent = new WindowCoverage("w-other", null,
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout),
                5, At(1), At(3), ImmutableArray.Create("job-dl"), "lc-another-boundary");
            CompletenessAssessment wrongReferenceCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout)),
                lifecycle: ImmutableArray.Create(Deadline()), windows: ImmutableArray.Create(otherEvent),
                jobProgress: ImmutableArray.Create(acceptedJob), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            CoverageItem wrongItem = Find(wrongReferenceCase, EvidenceSourceKind.FailureVideo);
            Assert.Equal(2, wrongItem.Expected);
            Assert.Equal(1, wrongItem.Present);
            Assert.Equal(1, wrongItem.Missing);
            Assert.Equal(CoverageStanding.Missing, wrongItem.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, wrongReferenceCase.Completeness);

            WindowCoverage unreferenced = new WindowCoverage("w-old", null,
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout),
                5, At(1), At(3), ImmutableArray.Create("job-dl"));
            CompletenessAssessment oldShapeCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout)),
                lifecycle: ImmutableArray.Create(Deadline()), windows: ImmutableArray.Create(unreferenced),
                jobProgress: ImmutableArray.Create(acceptedJob), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            CoverageItem oldShapeItem = Find(oldShapeCase, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, oldShapeItem.Expected);
            Assert.Equal(0, oldShapeItem.Present);
            Assert.Equal(1, oldShapeItem.Unknown);
            Assert.Equal(CoverageStanding.Unknown, oldShapeItem.Standing);
            Assert.Equal(EvidenceCompleteness.Owed, oldShapeCase.Completeness);

            CompletenessAssessment noJobCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout)),
                lifecycle: ImmutableArray.Create(Deadline()), windows: ImmutableArray.Create(referenced),
                jobProgress: ImmutableArray<JobProgress>.Empty, resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            CoverageItem pendingJob = Find(noJobCase, EvidenceSourceKind.FailureVideo);
            Assert.Equal(0, pendingJob.Present);
            Assert.Equal(0, pendingJob.Missing);
            Assert.Equal(CoverageStanding.Pending, pendingJob.Standing);

            CompletenessAssessment finalizedWithoutOutput = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout)),
                lifecycle: ImmutableArray.Create(Deadline()), windows: ImmutableArray.Create(referenced),
                jobProgress: ImmutableArray<JobProgress>.Empty, resourceSamples: 1, captureClosed: true,
                sourcesComplete: true, finalized: true));
            CoverageItem noJobItem = Find(finalizedWithoutOutput, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, noJobItem.Expected);
            Assert.Equal(0, noJobItem.Present);
            Assert.Equal(1, noJobItem.Missing);
            Assert.Equal(CoverageStanding.Missing, noJobItem.Standing);

            WindowCoverage lossWindow = new WindowCoverage("w-loss", null,
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.InterruptionOrBoundaryLoss),
                5, At(1), At(3), ImmutableArray.Create("job-dl"), "lc-boundary");
            CompletenessAssessment lossCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.InterruptionOrBoundaryLoss)),
                lifecycle: ImmutableArray.Create(
                    OriginalBoundaryLoss(null, BoundaryKind.Chrome, BoundaryObservationKind.ProcessExitObserved)),
                windows: ImmutableArray.Create(lossWindow), jobProgress: ImmutableArray.Create(acceptedJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(lossCase, EvidenceSourceKind.FailureVideo).Standing);
        }

        //◆ Scope:        Use the same literal in different identity namespaces in both directions. Exercise malformed
        //◆               empty and healthy follow-up references.
        [Fact]
        public void Assess_NeverCrossMatchesACommandReferenceWithALifecycleIdentityOfTheSameLiteralText()
        {
            const string Shared = "shared-id";
            JobProgress acceptedJob = new JobProgress("job-x", "a1", JobStanding.Completed, null, null, null,
                new QualifiedArtifact("art-x", "job-x", null, "video", "rule", "x.mp4", null, "dx", At(2)), At(2));

            WindowCoverage commandNamed = new WindowCoverage("w-cmd", Ref(Shared),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout),
                5, At(1), At(3), ImmutableArray.Create("job-x"), "lc-elsewhere");
            CompletenessAssessment lifecycleSide = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout)),
                lifecycle: ImmutableArray.Create(Deadline(identity: Shared)),
                windows: ImmutableArray.Create(commandNamed), jobProgress: ImmutableArray.Create(acceptedJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem lifecycleItem = Find(lifecycleSide, EvidenceSourceKind.FailureVideo);
            Assert.Equal(2, lifecycleItem.Expected);
            Assert.Equal(1, lifecycleItem.Present);
            Assert.Equal(1, lifecycleItem.Missing);
            Assert.Equal(CoverageStanding.Missing, lifecycleItem.Standing);

            WindowCoverage lifecycleNamed = new WindowCoverage("w-lc", null,
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                5, At(1), At(3), ImmutableArray.Create("job-x"), Shared);
            CompletenessAssessment commandSide = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure)),
                commands: ImmutableArray.Create(
                    FailureCommand(Shared, EffectiveClassification.Blocking, ObjectiveResultKind.Failed)),
                windows: ImmutableArray.Create(lifecycleNamed), jobProgress: ImmutableArray.Create(acceptedJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem commandItem = Find(commandSide, EvidenceSourceKind.FailureVideo);
            Assert.Equal(2, commandItem.Expected);
            Assert.Equal(1, commandItem.Present);
            Assert.Equal(1, commandItem.Missing);
            Assert.Equal(CoverageStanding.Missing, commandItem.Standing);

            WindowCoverage malformed = new WindowCoverage("w-empty", null,
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout),
                5, At(1), At(3), ImmutableArray.Create("job-x"), string.Empty);
            CompletenessAssessment malformedCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout)),
                lifecycle: ImmutableArray.Create(Deadline()), windows: ImmutableArray.Create(malformed),
                jobProgress: ImmutableArray.Create(acceptedJob), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            CoverageItem malformedItem = Find(malformedCase, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, malformedItem.Expected);
            Assert.Equal(1, malformedItem.Unknown);
            Assert.Equal(CoverageStanding.Unknown, malformedItem.Standing);

            WindowCoverage healthy = new WindowCoverage("w-ok", null,
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout),
                5, At(1), At(3), ImmutableArray.Create("job-x"), "lc-deadline");
            CompletenessAssessment healthyCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout)),
                lifecycle: ImmutableArray.Create(Deadline()), windows: ImmutableArray.Create(healthy),
                jobProgress: ImmutableArray.Create(acceptedJob), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(healthyCase, EvidenceSourceKind.FailureVideo).Standing);
        }

        //◆ Invariant:    A lifecycle cause may fall back to its own command only when the window records no lifecycle
        //◆               cause.
        [Fact]
        public void Assess_LetsALifecycleCauseFallBackToACommandWindowOnlyWhenThatWindowRecordsNoCauseOfItsOwn()
        {
            JobProgress acceptedJob = new JobProgress("job-k", "a1", JobStanding.Completed, null, null, null,
                new QualifiedArtifact("art-k", "job-k", null, "video", "rule", "k.mp4", null, "dk", At(2)), At(2));
            LifecycleFact causeA = OriginalBoundaryLoss("K", BoundaryKind.Chrome,
                BoundaryObservationKind.Disconnected, identity: "lc-A");

            WindowCoverage foreignCause = new WindowCoverage("w-bk", Ref("K"),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.InterruptionOrBoundaryLoss),
                5, At(1), At(3), ImmutableArray.Create("job-k"), "lc-B");
            CompletenessAssessment borrowedCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.InterruptionOrBoundaryLoss)),
                lifecycle: ImmutableArray.Create(causeA), windows: ImmutableArray.Create(foreignCause),
                jobProgress: ImmutableArray.Create(acceptedJob), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            CoverageItem borrowed = Find(borrowedCase, EvidenceSourceKind.FailureVideo);
            Assert.NotNull(borrowed);
            Assert.Equal(2, borrowed.Expected);
            Assert.Equal(1, borrowed.Present);
            Assert.Equal(1, borrowed.Missing);
            Assert.Equal(CoverageStanding.Missing, borrowed.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, borrowedCase.Completeness);

            WindowCoverage legacyWindow = new WindowCoverage("w-legacy", Ref("K"),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.InterruptionOrBoundaryLoss),
                5, At(1), At(3), ImmutableArray.Create("job-k"));
            CompletenessAssessment legacyCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.InterruptionOrBoundaryLoss)),
                lifecycle: ImmutableArray.Create(causeA), windows: ImmutableArray.Create(legacyWindow),
                jobProgress: ImmutableArray.Create(acceptedJob), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            CoverageItem legacy = Find(legacyCase, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, legacy.Expected);
            Assert.Equal(1, legacy.Present);
            Assert.Equal(0, legacy.Missing);
            Assert.Equal(CoverageStanding.Complete, legacy.Standing);
            Assert.Equal(EvidenceCompleteness.Complete, legacyCase.Completeness);

            WindowCoverage ownCause = new WindowCoverage("w-a", Ref("K"),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.InterruptionOrBoundaryLoss),
                5, At(1), At(3), ImmutableArray.Create("job-k"), "lc-A");
            CompletenessAssessment exactCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.InterruptionOrBoundaryLoss)),
                lifecycle: ImmutableArray.Create(causeA), windows: ImmutableArray.Create(ownCause),
                jobProgress: ImmutableArray.Create(acceptedJob), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            CoverageItem exact = Find(exactCase, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, exact.Expected);
            Assert.Equal(1, exact.Present);
            Assert.Equal(CoverageStanding.Complete, exact.Standing);
            Assert.Equal(EvidenceCompleteness.Complete, exactCase.Completeness);
        }

        //◆ Scope:        Use an original Gap, an Unknown gap and a window's derived shortage to distinguish evidence
        //◆               degradation causes.
        [Fact]
        public void Assess_DerivesEvidenceDegradationFromAnOriginalGapNeverFromAWindowsOwnDerivedShortage()
        {
            CompletenessAssessment gapCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.EvidenceDegradation)),
                gaps: ImmutableArray.Create(DegradationGap("gap-1", GapKind.Missing)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem degraded = Find(gapCase, EvidenceSourceKind.FailureVideo);
            Assert.NotNull(degraded);
            Assert.Equal(1, degraded.Expected);
            Assert.Equal(CoverageStanding.Missing, degraded.Standing);

            CompletenessAssessment unknownGapCase = _subject.Assess(Facts(Policy(),
                gaps: ImmutableArray.Create(DegradationGap("gap-2", GapKind.Unknown)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Null(Find(unknownGapCase, EvidenceSourceKind.FailureVideo));

            WindowCoverage shortWindow = new WindowCoverage("w1", Ref("c1"),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.EvidenceDegradation),
                5, At(1), At(3), ImmutableArray<string>.Empty);
            CompletenessAssessment shortageCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.EvidenceDegradation)),
                windows: ImmutableArray.Create(shortWindow), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            Assert.Equal(1, Find(shortageCase, EvidenceSourceKind.FailureVideo).Expected);
        }

        //◆ Invariant:    Still and merged-job promises remain distinct, and one job's completion cannot satisfy
        //◆               another.
        [Fact]
        public void Assess_DistinguishesPendingMissingDegradedAndCompletePromisedOutputs()
        {
            WindowCoverage satisfied = new WindowCoverage("w1", Ref("c1"),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                5, At(1), At(3), ImmutableArray.Create("job-ok"));
            WindowCoverage unsatisfied = new WindowCoverage("w2", Ref("c2"),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                5, At(1), At(3), ImmutableArray.Create("job-lost"));
            JobProgress okJob = new JobProgress("job-ok", "a1", JobStanding.Completed, null, null, null,
                new QualifiedArtifact("art-1", "job-ok", Ref("c1"), "video", "rule", "ok.mp4", null, "d1", At(2)), At(2));
            JobProgress lostJob = new JobProgress("job-lost", "a2", JobStanding.Irrecoverable, null, null,
                "encode-failed", null, At(2));

            CompletenessAssessment missingCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure)),
                windows: ImmutableArray.Create(satisfied, unsatisfied),
                jobProgress: ImmutableArray.Create(okJob, lostJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem missingVideo = Find(missingCase, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, missingVideo.Present);
            Assert.Equal(1, missingVideo.Missing);
            Assert.Equal(CoverageStanding.Missing, missingVideo.Standing);
            Assert.Equal("Requested footage unknown (1 of 1 produced windows with no established extent list).",
                missingVideo.Reason);

            CompletenessAssessment pendingCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure)),
                windows: ImmutableArray.Create(satisfied),
                jobProgress: ImmutableArray<JobProgress>.Empty,
                resourceSamples: 1, captureClosed: false, sourcesComplete: false));
            CoverageItem pendingVideo = Find(pendingCase, EvidenceSourceKind.FailureVideo);
            Assert.Equal(CoverageStanding.Pending, pendingVideo.Standing);
            Assert.Null(pendingVideo.Reason);

            CompletenessAssessment degradedCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.BlockingFailure)),
                windows: ImmutableArray.Create(unsatisfied),
                jobProgress: ImmutableArray.Create(lostJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Degraded, Find(degradedCase, EvidenceSourceKind.FailureVideo).Standing);

            CompletenessAssessment completeCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure)),
                windows: ImmutableArray.Create(satisfied),
                jobProgress: ImmutableArray.Create(okJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(completeCase, EvidenceSourceKind.FailureVideo).Standing);

            WindowCoverage empty = new WindowCoverage("w1", Ref("c1"), satisfied.Obligation,
                0, At(1), At(3), ImmutableArray.Create("job-ok"));
            CoverageItem emptyVideo = Find(_subject.Assess(Facts(Policy(satisfied.Obligation),
                windows: ImmutableArray.Create(empty), jobProgress: ImmutableArray.Create(okJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true)), EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, emptyVideo.Expected);
            Assert.Equal(0, emptyVideo.Present);
            Assert.Equal(1, emptyVideo.Missing);
            Assert.Equal(CoverageStanding.Missing, emptyVideo.Standing);
            Assert.Null(emptyVideo.Reason);

            EvidenceObligation optional = Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional,
                TriggerClass.BlockingFailure);
            WindowCoverage sharedOutput = new WindowCoverage("w-covered", Ref("c1"), optional,
                5, At(1), At(3), ImmutableArray.Create("job-ok"), null, ImmutableArray<MissingExtent>.Empty);
            WindowCoverage uncovered = new WindowCoverage("w-uncovered", Ref("c2"), optional,
                5, At(1), At(3), ImmutableArray.Create("job-ok"), null,
                ImmutableArray.Create(new MissingExtent(At(1), At(2), "uncovered lead-in")));
            CoverageItem optionalVideo = Find(_subject.Assess(Facts(Policy(optional),
                windows: ImmutableArray.Create(sharedOutput, uncovered), jobProgress: ImmutableArray.Create(okJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true)), EvidenceSourceKind.FailureVideo);
            Assert.Equal(2, optionalVideo.Present);
            Assert.Equal(CoverageStanding.Complete, optionalVideo.Standing);
            Assert.Equal("Requested footage incomplete (1 of 2 produced windows with recorded uncovered intervals). "
                + "Requested interval example: uncovered lead-in",
                optionalVideo.Reason);
        }

        //◆ Scope:        Copy positive end-shortage and reached frame-gap reasons without changing coverage standings.
        [Fact]
        public void Assess_DisclosesTheReceivedWindowEndReasonAndRecordedFrameGapSeparately()
        {
            const string heldReason = "no later image was available for this span; the last selected image stays on screen";
            const string lossReason = "cadence samples were not received";
            EvidenceObligation obligation = Obligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            WindowCoverage window = new WindowCoverage("w-held", Ref("c-held"), obligation, 2, At(1), At(4),
                ImmutableArray.Create("job-held"), null, ImmutableArray.Create(
                    new MissingExtent(At(1), At(2), "uncovered lead-in"),
                    new MissingExtent(At(3), At(4), heldReason)));
            ImmutableArray<CommandCoverage> commands = ImmutableArray.Create(
                FailureCommand("c-held", EffectiveClassification.Blocking, ObjectiveResultKind.Failed));
            ImmutableArray<JobProgress> completed = ImmutableArray.Create(AcceptedEncode("job-held"));
            CoverageItem held = Find(_subject.Assess(Facts(Policy(obligation), commands: commands,
                windows: ImmutableArray.Create(window), jobProgress: completed, resourceSamples: 1,
                captureClosed: true, sourcesComplete: false)), EvidenceSourceKind.FailureVideo);
            Assert.Equal(CoverageStanding.Complete, held.Standing);
            Assert.Equal(1, held.Present);
            Assert.Equal(0, held.Missing);
            Assert.Contains("Requested footage incomplete (1 of 1 produced windows", held.Reason);
            Assert.Contains(heldReason, held.Reason);
            Assert.DoesNotContain("Recorded browser-frame gap:", held.Reason);

            GapFact lost = new GapFact("gap-overlap", "capture", EvidenceSourceKind.BrowserFrames, GapKind.Missing,
                lossReason, null, null, new MissingExtent(At(3), At(4), lossReason), obligation, At(4));
            CoverageItem reached = Find(_subject.Assess(Facts(Policy(obligation), commands: commands,
                windows: ImmutableArray.Create(window), jobProgress: completed, gaps: ImmutableArray.Create(lost),
                resourceSamples: 1, captureClosed: true, sourcesComplete: false)), EvidenceSourceKind.FailureVideo);
            Assert.Equal(CoverageStanding.Missing, reached.Standing);
            Assert.Equal(0, reached.Present);
            Assert.Equal(1, reached.Missing);
            Assert.Contains(heldReason, reached.Reason);
            Assert.Contains("Recorded browser-frame gap: " + lossReason, reached.Reason);

            GapFact outside = new GapFact("gap-outside", "capture", EvidenceSourceKind.BrowserFrames, GapKind.Missing,
                lossReason, null, null, new MissingExtent(At(10), At(20), lossReason), obligation, At(20));
            CoverageItem unrelated = Find(_subject.Assess(Facts(Policy(obligation), commands: commands,
                windows: ImmutableArray.Create(window), jobProgress: completed, gaps: ImmutableArray.Create(outside),
                resourceSamples: 1, captureClosed: true, sourcesComplete: false)), EvidenceSourceKind.FailureVideo);
            Assert.Equal(CoverageStanding.Complete, unrelated.Standing);
            Assert.Contains(heldReason, unrelated.Reason);
            Assert.DoesNotContain(lossReason, unrelated.Reason);
        }

        //◆ Scope:        Vary the standalone observer while Commands is empty. Keep a genuinely observed zero-event
        //◆               control.
        [Fact]
        public void Assess_CountsUnassignedDiagnosticCoverageEvenWithEmptyCommands()
        {
            CompletenessAssessment openCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)),
                unassignedDiagnostics: ImmutableArray.Create(UnassignedDiagnostic(DiagnosticsCollection.NotCollected)),
                resourceSamples: 1, captureClosed: false, sourcesComplete: false));
            CoverageItem openItem = Find(openCase, EvidenceSourceKind.BrowserDiagnostics);
            Assert.Equal(1, openItem.Expected);
            Assert.Equal(0, openItem.Present);
            Assert.Equal(CoverageStanding.Pending, openItem.Standing);

            CompletenessAssessment closedCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)),
                unassignedDiagnostics: ImmutableArray.Create(UnassignedDiagnostic(DiagnosticsCollection.NotCollected)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem closedItem = Find(closedCase, EvidenceSourceKind.BrowserDiagnostics);
            Assert.Equal(CoverageStanding.Missing, closedItem.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, closedCase.Completeness);

            CompletenessAssessment healthyCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)),
                unassignedDiagnostics: ImmutableArray.Create(UnassignedDiagnostic(DiagnosticsCollection.Observed)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(healthyCase, EvidenceSourceKind.BrowserDiagnostics).Standing);
        }

        //◆ Invariant:    Observed alone is insufficient. Known dropped events and inexact zero remain shortfalls.
        [Fact]
        public void Assess_NeverCertifiesTheUnassignedObserverCleanOnKnownLossOrOnAnInexactZero()
        {
            CompletenessAssessment knownLoss = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)),
                unassignedDiagnostics: ImmutableArray.Create(
                    UnassignedDiagnostic(DiagnosticsCollection.Observed, dropped: 37)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem knownLossItem = Find(knownLoss, EvidenceSourceKind.BrowserDiagnostics);
            Assert.Equal(1, knownLossItem.Expected);
            Assert.Equal(0, knownLossItem.Present);
            Assert.Equal(CoverageStanding.Missing, knownLossItem.Standing);

            CompletenessAssessment inexactZero = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)),
                unassignedDiagnostics: ImmutableArray.Create(
                    UnassignedDiagnostic(DiagnosticsCollection.Observed, countsExact: false)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem inexactItem = Find(inexactZero, EvidenceSourceKind.BrowserDiagnostics);
            Assert.Equal(0, inexactItem.Present);
            Assert.Equal(CoverageStanding.Missing, inexactItem.Standing);
        }

        //◆ Scope:        Reverse sequence and array order, drain an older acting gauge, and retain a historical
        //◆               interruption.
        [Fact]
        public void Assess_PicksTheLatestUnassignedRowByEvidenceSequenceAndNeverErasesHistoricalInterruption()
        {
            CompletenessAssessment drained = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)),
                unassignedDiagnostics: ImmutableArray.Create(
                    UnassignedDiagnostic(DiagnosticsCollection.Observed, callbacksActing: 3, evidenceSequence: 1),
                    UnassignedDiagnostic(DiagnosticsCollection.Observed, evidenceSequence: 2)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(drained, EvidenceSourceKind.BrowserDiagnostics).Standing);

            CompletenessAssessment reattached = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)),
                unassignedDiagnostics: ImmutableArray.Create(
                    UnassignedDiagnostic(DiagnosticsCollection.Interrupted, evidenceSequence: 1),
                    UnassignedDiagnostic(DiagnosticsCollection.Observed, evidenceSequence: 2)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Missing, Find(reattached, EvidenceSourceKind.BrowserDiagnostics).Standing);

            CompletenessAssessment orderDiffers = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)),
                unassignedDiagnostics: ImmutableArray.Create(
                    UnassignedDiagnostic(DiagnosticsCollection.Observed, dropped: 9, evidenceSequence: 10),
                    UnassignedDiagnostic(DiagnosticsCollection.Observed, evidenceSequence: 3)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Missing, Find(orderDiffers, EvidenceSourceKind.BrowserDiagnostics).Standing);
        }

        //◆ Scope:        Match gaps by typed obligation even when a series meets its count. An unrelated gap leaves
        //◆               that series Complete. A required Missing gap, an optional Truncated gap and unknown loss
        //◆               establish Missing, Degraded and Unknown, respectively.
        [Fact]
        public void Assess_FoldsTypedGapObligationsIntoMatchingCoverageWithoutContaminatingUnrelatedItems()
        {
            GapFact resourceGap = Gap("gap-1", GapKind.Missing, EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required);
            CompletenessAssessment gapCase = _subject.Assess(Facts(Policy(), gaps: ImmutableArray.Create(resourceGap),
                resourceSamples: 3, captureClosed: true, sourcesComplete: true));
            CoverageItem resourceItem = Find(gapCase, EvidenceSourceKind.ResourceSeries);
            Assert.Equal(3, resourceItem.Present);
            Assert.Equal(CoverageStanding.Missing, resourceItem.Standing);
            Assert.Equal("reason", resourceItem.Reason);
            Assert.Equal(EvidenceCompleteness.Degraded, gapCase.Completeness);

            GapFact unrelatedGap = Gap("gap-2", GapKind.Missing, EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required);
            CompletenessAssessment unrelatedCase = _subject.Assess(Facts(Policy(), gaps: ImmutableArray.Create(unrelatedGap),
                resourceSamples: 3, captureClosed: true, sourcesComplete: true));
            CoverageItem unrelatedResource = Find(unrelatedCase, EvidenceSourceKind.ResourceSeries);
            Assert.Equal(CoverageStanding.Complete, unrelatedResource.Standing);
            Assert.Null(unrelatedResource.Reason);

            CompletenessAssessment optionalCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional)),
                commands: ImmutableArray.Create(VerifyCommand("c1", ObjectiveResultKind.Succeeded)),
                stills: ImmutableArray.Create(new StillFact("s1", Ref("c1"),
                    Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional), null)),
                gaps: ImmutableArray.Create(
                    Gap("gap-3", GapKind.Truncated, EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem optionalStills = Find(optionalCase, EvidenceSourceKind.VerificationStills);
            Assert.Equal(CoverageStanding.Degraded, optionalStills.Standing);
            Assert.Null(optionalStills.Reason);

            CompletenessAssessment unknownGapCase = _subject.Assess(Facts(Policy(),
                gaps: ImmutableArray.Create(
                    Gap("gap-4", GapKind.Unknown, EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required)),
                resourceSamples: 3, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Unknown, Find(unknownGapCase, EvidenceSourceKind.ResourceSeries).Standing);
        }

        //◆ Scope:        A typed resource gap can explain a standing already established by the sample count.
        [Fact]
        public void Assess_PreservesTheReasonWhenResourceGapAndSampleCountAgree()
        {
            GapFact missingGap = Gap("gap-missing", GapKind.Missing, EvidenceSourceKind.ResourceSeries,
                EvidenceRequirement.Required);
            CompletenessAssessment missing = _subject.Assess(Facts(Policy(), gaps: ImmutableArray.Create(missingGap),
                resourceSamples: 0, captureClosed: true, sourcesComplete: true));
            CoverageItem missingResource = Find(missing, EvidenceSourceKind.ResourceSeries);
            Assert.Equal(CoverageStanding.Missing, missingResource.Standing);
            Assert.Equal("reason", missingResource.Reason);

            GapFact unknownGap = Gap("gap-unknown", GapKind.Unknown, EvidenceSourceKind.ResourceSeries,
                EvidenceRequirement.Required);
            CompletenessAssessment unknown = _subject.Assess(Facts(Policy(), gaps: ImmutableArray.Create(unknownGap),
                resourceSamples: null, captureClosed: true, sourcesComplete: true));
            CoverageItem unknownResource = Find(unknown, EvidenceSourceKind.ResourceSeries);
            Assert.Equal(CoverageStanding.Unknown, unknownResource.Standing);
            Assert.Equal("reason", unknownResource.Reason);
        }

        //◆ Scope:        Compare unresolved policy and legitimate no configured coverage over the same resource facts.
        [Fact]
        public void Assess_DistinguishesUnavailablePolicyResolutionFromLegitimateNoConfiguredCoverage()
        {
            FrozenPolicyResolution unavailable = new FrozenPolicyResolution(FrozenPolicyKind.Unavailable, "d", null,
                InvalidSettingsReason.None);
            CompletenessAssessment unavailableCase = _subject.Assess(Facts(unavailable,
                resourceSamples: 3, captureClosed: true, sourcesComplete: true));
            Assert.Equal(EvidenceCompleteness.Owed, unavailableCase.Completeness);
            Assert.Equal(CoverageStanding.Complete, Find(unavailableCase, EvidenceSourceKind.ResourceSeries).Standing);

            FrozenPolicyResolution noConfigured = new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, "d",
                null, InvalidSettingsReason.None);
            CompletenessAssessment legitimateCase = _subject.Assess(Facts(noConfigured,
                resourceSamples: 3, captureClosed: true, sourcesComplete: true));
            Assert.Equal(EvidenceCompleteness.Complete, legitimateCase.Completeness);

            FrozenPolicyResolution resolvedNoTerms = new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "d", null,
                InvalidSettingsReason.None);
            CompletenessAssessment resolvedNoTermsCase = _subject.Assess(Facts(resolvedNoTerms,
                resourceSamples: 3, captureClosed: true, sourcesComplete: true));
            Assert.Equal(EvidenceCompleteness.Owed, resolvedNoTermsCase.Completeness);
        }

        //◆ Scope:
        //◆   Covers:     Hold policy, deadline, window and accepted output fixed while moving the loss envelope. The
        //◆               named obligation differs from the reached consumer.
        //◆   Excludes:   Distinguishing source from receipt ticks, which coincide in this fixture.
        [Fact]
        public void Assess_ScopesAFrameSourceLossByItsActualOverlapWithEachWindowsOwnExtent()
        {
            EvidenceObligation namedFirst = Obligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Optional, TriggerClass.BlockingFailure);
            EvidenceObligation requiredTimeout = Obligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Required, TriggerClass.ExecutionTimeout);
            WindowCoverage timeoutWindow = new WindowCoverage("w-dl", null, requiredTimeout, 5, At(10), At(20),
                ImmutableArray.Create("job-dl"), "lc-deadline");

            CompletenessAssessment knownOverlap = _subject.Assess(Facts(Policy(namedFirst, requiredTimeout),
                lifecycle: ImmutableArray.Create(Deadline()), windows: ImmutableArray.Create(timeoutWindow),
                jobProgress: ImmutableArray.Create(AcceptedEncode("job-dl")),
                gaps: ImmutableArray.Create(
                    SourceLossGap("gap-frames-retire-1", GapKind.Missing, At(15), At(25), namedFirst)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem knownItem = Find(knownOverlap, EvidenceSourceKind.FailureVideo);
            Assert.NotNull(knownItem);
            Assert.Equal(1, knownItem.Expected);
            Assert.Equal(0, knownItem.Present);
            Assert.Equal(1, knownItem.Missing);
            Assert.Equal(CoverageStanding.Missing, knownItem.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, knownOverlap.Completeness);

            //◆ BoundInference:
            //◆   From:       An envelope surrounding the window.
            //◆   Warrants:   No endpoint places a lost sample inside, so the relationship stays unknown.
            CompletenessAssessment possibleOverlap = _subject.Assess(Facts(Policy(namedFirst, requiredTimeout),
                lifecycle: ImmutableArray.Create(Deadline()), windows: ImmutableArray.Create(timeoutWindow),
                jobProgress: ImmutableArray.Create(AcceptedEncode("job-dl")),
                gaps: ImmutableArray.Create(
                    SourceLossGap("gap-frames-retire-2", GapKind.Missing, At(5), At(30), namedFirst)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem possibleItem = Find(possibleOverlap, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, possibleItem.Expected);
            Assert.Equal(0, possibleItem.Present);
            Assert.Equal(0, possibleItem.Missing);
            Assert.Equal(1, possibleItem.Unknown);
            Assert.Equal(CoverageStanding.Unknown, possibleItem.Standing);
            Assert.Equal(EvidenceCompleteness.Owed, possibleOverlap.Completeness);

            CompletenessAssessment foreignDomain = _subject.Assess(Facts(Policy(namedFirst, requiredTimeout),
                lifecycle: ImmutableArray.Create(Deadline()), windows: ImmutableArray.Create(timeoutWindow),
                jobProgress: ImmutableArray.Create(AcceptedEncode("job-dl")),
                gaps: ImmutableArray.Create(
                    SourceLossGap("gap-frames-retire-3", GapKind.Missing, Foreign(15), Foreign(25), namedFirst)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem foreignItem = Find(foreignDomain, EvidenceSourceKind.FailureVideo);
            Assert.Equal(0, foreignItem.Missing);
            Assert.Equal(1, foreignItem.Unknown);
            Assert.Equal(CoverageStanding.Unknown, foreignItem.Standing);

            EvidenceObligation namedRequiredFirst = Obligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            EvidenceObligation optionalTimeout = Obligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Optional, TriggerClass.ExecutionTimeout);
            WindowCoverage optionalWindow = new WindowCoverage("w-opt", null, optionalTimeout, 5, At(10), At(20),
                ImmutableArray.Create("job-opt"), "lc-deadline");
            CompletenessAssessment optionalReach = _subject.Assess(Facts(
                Policy(namedRequiredFirst, optionalTimeout),
                lifecycle: ImmutableArray.Create(Deadline()), windows: ImmutableArray.Create(optionalWindow),
                jobProgress: ImmutableArray.Create(AcceptedEncode("job-opt")),
                gaps: ImmutableArray.Create(
                    SourceLossGap("gap-frames-retire-4", GapKind.Missing, At(15), At(25), namedRequiredFirst)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem optionalItem = Find(optionalReach, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, optionalItem.Missing);
            Assert.Equal(CoverageStanding.Degraded, optionalItem.Standing);
        }

        //◆ Scope:        Compare wholly outside frame loss with overlapping loss at another source. The other source's
        //◆               own item receives its demotion.
        [Fact]
        public void Assess_NeverDemotesAConsumerAFrameSourceLossDidNotActuallyReach()
        {
            EvidenceObligation blocking = Obligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            ImmutableArray<CommandCoverage> blockingFailure = ImmutableArray.Create(
                FailureCommand("cb", EffectiveClassification.Blocking, ObjectiveResultKind.Failed));
            ImmutableArray<WindowCoverage> coveredWindow = ImmutableArray.Create(
                new WindowCoverage("w-cb", Ref("cb"), blocking, 5, At(10), At(20),
                    ImmutableArray.Create("job-cb")));
            ImmutableArray<JobProgress> accepted = ImmutableArray.Create(AcceptedEncode("job-cb"));

            CompletenessAssessment healthy = _subject.Assess(Facts(Policy(blocking), commands: blockingFailure,
                windows: coveredWindow, jobProgress: accepted,
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(healthy, EvidenceSourceKind.FailureVideo).Standing);
            Assert.Equal(EvidenceCompleteness.Complete, healthy.Completeness);

            CompletenessAssessment outsideLoss = _subject.Assess(Facts(Policy(blocking), commands: blockingFailure,
                windows: coveredWindow, jobProgress: accepted,
                gaps: ImmutableArray.Create(
                    SourceLossGap("gap-frames-retire-5", GapKind.Missing, At(30), At(40), blocking)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem outsideItem = Find(outsideLoss, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, outsideItem.Expected);
            Assert.Equal(1, outsideItem.Present);
            Assert.Equal(CoverageStanding.Complete, outsideItem.Standing);
            Assert.Equal(EvidenceCompleteness.Complete, outsideLoss.Completeness);

            CompletenessAssessment unrelatedSource = _subject.Assess(Facts(Policy(blocking),
                commands: blockingFailure, windows: coveredWindow, jobProgress: accepted,
                gaps: ImmutableArray.Create(new GapFact("gap-series-1", "producer-opaque-text",
                    EvidenceSourceKind.ResourceSeries, GapKind.Missing, "reason", null, null,
                    new MissingExtent(At(15), At(25), "reason"),
                    Obligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required), At(1))),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(unrelatedSource, EvidenceSourceKind.FailureVideo).Standing);
            Assert.Equal(CoverageStanding.Missing, Find(unrelatedSource, EvidenceSourceKind.ResourceSeries).Standing);
        }

        //◆ Scope:        Use mixed-policy stills and video to distinguish unestablished origin from an explicitly
        //◆               member-scoped loss, including normalized refusal disclosure.
        [Fact]
        public void Assess_ReachesEveryFrameConsumerConservativelyWhenAFrameLossOriginIsUnestablished()
        {
            EvidenceObligation optionalVideo = Obligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Optional, TriggerClass.BlockingFailure);
            EvidenceObligation requiredStills = Obligation(EvidenceSourceKind.VerificationStills,
                EvidenceRequirement.Required);
            FrozenPolicyResolution mixedPolicy = Policy(optionalVideo, requiredStills);
            ImmutableArray<CommandCoverage> commands = ImmutableArray.Create(
                FailureCommand("cv", EffectiveClassification.Blocking, ObjectiveResultKind.Failed),
                VerifyCommand("cs", ObjectiveResultKind.Succeeded));
            ImmutableArray<WindowCoverage> windows = ImmutableArray.Create(
                new WindowCoverage("w-cv", Ref("cv"), optionalVideo, 5, At(10), At(20),
                    ImmutableArray.Create("job-cv")));
            ImmutableArray<StillFact> stills = ImmutableArray.Create(
                new StillFact("s-cs", Ref("cs"), requiredStills, null));
            ImmutableArray<JobProgress> accepted = ImmutableArray.Create(AcceptedEncode("job-cv"));

            CompletenessAssessment healthy = _subject.Assess(Facts(mixedPolicy, commands: commands,
                windows: windows, stills: stills, jobProgress: accepted,
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(healthy, EvidenceSourceKind.FailureVideo).Standing);
            Assert.Equal(CoverageStanding.Complete, Find(healthy, EvidenceSourceKind.VerificationStills).Standing);
            Assert.Equal(EvidenceCompleteness.Complete, healthy.Completeness);

            CompletenessAssessment unassigned = _subject.Assess(Facts(mixedPolicy, commands: commands,
                windows: windows, stills: stills, jobProgress: accepted,
                gaps: ImmutableArray.Create(UnestablishedOriginGap("gap-legacy-1", optionalVideo)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem unassignedVideo = Find(unassigned, EvidenceSourceKind.FailureVideo);
            Assert.Equal(CoverageStanding.Unknown, unassignedVideo.Standing);
            CoverageItem unassignedStills = Find(unassigned, EvidenceSourceKind.VerificationStills);
            Assert.Equal(1, unassignedStills.Expected);
            Assert.Equal(1, unassignedStills.Present);
            Assert.Equal(CoverageStanding.Unknown, unassignedStills.Standing);
            Assert.Equal(EvidenceCompleteness.Owed, unassigned.Completeness);

            CompletenessAssessment disclosure = _subject.Assess(Facts(mixedPolicy, commands: commands,
                windows: windows, stills: stills, jobProgress: accepted,
                gaps: ImmutableArray.Create(UnestablishedOriginGap("gap-legacy-2", null)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Unknown, Find(disclosure, EvidenceSourceKind.FailureVideo).Standing);
            Assert.Equal(CoverageStanding.Unknown,
                Find(disclosure, EvidenceSourceKind.VerificationStills).Standing);
            Assert.Equal(EvidenceCompleteness.Owed, disclosure.Completeness);

            CompletenessAssessment memberBound = _subject.Assess(Facts(mixedPolicy, commands: commands,
                windows: windows, stills: stills, jobProgress: accepted,
                gaps: ImmutableArray.Create(
                    MemberBoundStillLossGap("gap-still-cs", "cs", EvidenceRequirement.Required)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Missing,
                Find(memberBound, EvidenceSourceKind.VerificationStills).Standing);
            Assert.Equal(CoverageStanding.Complete, Find(memberBound, EvidenceSourceKind.FailureVideo).Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, memberBound.Completeness);
        }

        [Fact]
        public void Assess_SeparatesAVerificationPointImageFromALossInTheCastStream()
        {
            EvidenceObligation required = Obligation(EvidenceSourceKind.VerificationStills,
                EvidenceRequirement.Required);
            CommandReference row = Ref("img");
            var commands = ImmutableArray.Create(VerifiedEndingAt("img", At(20)));
            var loss = ImmutableArray.Create(SourceLossGap("gap-frames", GapKind.Missing, At(15), At(40), required));
            string identity = FrameReference.VerificationImageIdentity(row);
            var point = new FrameReference(identity, FrameReference.VerificationImageRelativePath(identity), null,
                new ObservedSession("session-1", 1), At(25), At(25), FrameRepresentation.Observed, ~row.Sequence);
            var captured = new StillFact("s-img", row, required, point);

            var screenshot = _subject.Assess(Facts(Policy(required), commands: commands,
                stills: ImmutableArray.Create(captured), gaps: loss, resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            var borrowed = _subject.Assess(Facts(Policy(required), commands: commands,
                stills: ImmutableArray.Create(StillAt("s-img", "img", EvidenceRequirement.Required, 10)),
                gaps: loss, resourceSamples: 1, captureClosed: true, sourcesComplete: true));

            Assert.Equal(CoverageStanding.Complete, Find(screenshot, EvidenceSourceKind.VerificationStills).Standing);
            Assert.Equal(CoverageStanding.Missing, Find(borrowed, EvidenceSourceKind.VerificationStills).Standing);
        }

        //◆ Invariant:    An unobserved ending leaves the still span open, but a wholly earlier loss is still outside.
        //◆               An Unknown-kind receipt bracket does not place a source loss.
        [Fact]
        public void Assess_NeverPlacesAFrameLossWhereNoEndingOrObservedSourceExtentIsEstablished()
        {
            EvidenceObligation requiredStills = Obligation(EvidenceSourceKind.VerificationStills,
                EvidenceRequirement.Required);
            ImmutableArray<CommandCoverage> verified = ImmutableArray.Create(VerifiedEndingAt("cs", null));
            ImmutableArray<StillFact> stills = ImmutableArray.Create(
                StillAt("s-cs", "cs", EvidenceRequirement.Required, 10));

            CompletenessAssessment healthy = _subject.Assess(Facts(Policy(requiredStills), commands: verified,
                stills: stills, resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete,
                Find(healthy, EvidenceSourceKind.VerificationStills).Standing);
            Assert.Equal(EvidenceCompleteness.Complete, healthy.Completeness);

            CompletenessAssessment endedBefore = _subject.Assess(Facts(Policy(requiredStills), commands: verified,
                stills: stills, gaps: ImmutableArray.Create(
                    SourceLossGap("gap-frames-early", GapKind.Missing, At(2), At(5), requiredStills)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem earlyStills = Find(endedBefore, EvidenceSourceKind.VerificationStills);
            Assert.Equal(1, earlyStills.Present);
            Assert.Equal(CoverageStanding.Complete, earlyStills.Standing);
            Assert.Equal(EvidenceCompleteness.Complete, endedBefore.Completeness);

            CompletenessAssessment reachesInto = _subject.Assess(Facts(Policy(requiredStills), commands: verified,
                stills: stills, gaps: ImmutableArray.Create(
                    SourceLossGap("gap-frames-late", GapKind.Missing, At(20), At(30), requiredStills)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Unknown,
                Find(reachesInto, EvidenceSourceKind.VerificationStills).Standing);
            Assert.Equal(EvidenceCompleteness.Owed, reachesInto.Completeness);

            EvidenceObligation blocking = Obligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            CompletenessAssessment bracketOnly = _subject.Assess(Facts(Policy(blocking),
                commands: ImmutableArray.Create(
                    FailureCommand("cb", EffectiveClassification.Blocking, ObjectiveResultKind.Failed)),
                windows: ImmutableArray.Create(new WindowCoverage("w-cb", Ref("cb"), blocking, 5, At(10), At(20),
                    ImmutableArray.Create("job-cb"))),
                jobProgress: ImmutableArray.Create(AcceptedEncode("job-cb")),
                gaps: ImmutableArray.Create(
                    SourceLossGap("gap-frames-bracket", GapKind.Unknown, At(30), At(40), blocking)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem bracketVideo = Find(bracketOnly, EvidenceSourceKind.FailureVideo);
            Assert.Equal(0, bracketVideo.Missing);
            Assert.Equal(1, bracketVideo.Unknown);
            Assert.Equal(CoverageStanding.Unknown, bracketVideo.Standing);
        }

        private CoverageItem StillsUnderLoss(EvidenceRequirement requirement, ObservationTime ending, long point,
            GapFact loss, out EvidenceCompleteness overall)
        {
            EvidenceObligation obligation = Obligation(EvidenceSourceKind.VerificationStills, requirement);
            CompletenessAssessment assessment = _subject.Assess(Facts(Policy(obligation),
                commands: ImmutableArray.Create(VerifiedEndingAt("cs", ending)),
                stills: ImmutableArray.Create(StillAt("s-cs", "cs", requirement, point)),
                gaps: loss == null ? ImmutableArray<GapFact>.Empty : ImmutableArray.Create(loss),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            overall = assessment.Completeness;
            return Find(assessment, EvidenceSourceKind.VerificationStills);
        }

        //◆ Scope:        Compare known overlap, idle loss, surrounding envelope and unestablished ending for one still.
        //◆               Use the same lower-bound tick in a window as the inclusive control.
        //◆ Invariant:    A still excludes its selected frame and includes its command ending. A window includes both
        //◆               bounds.
        [Fact]
        public void Assess_ScopesAFrameSourceLossByEachStillsOwnSelectedPointAndItsCommandsEnding()
        {
            EvidenceObligation requiredStills = Obligation(EvidenceSourceKind.VerificationStills,
                EvidenceRequirement.Required);
            EvidenceCompleteness overall;

            CoverageItem healthy = StillsUnderLoss(EvidenceRequirement.Required, At(20), 10, null, out overall);
            Assert.Equal(CoverageStanding.Complete, healthy.Standing);
            Assert.Equal(EvidenceCompleteness.Complete, overall);

            CoverageItem inside = StillsUnderLoss(EvidenceRequirement.Required, At(20), 10,
                SourceLossGap("gap-frames-inside", GapKind.Missing, At(15), At(15), requiredStills), out overall);
            Assert.Equal(1, inside.Expected);
            Assert.Equal(1, inside.Present);
            Assert.Equal(CoverageStanding.Missing, inside.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, overall);

            CoverageItem optional = StillsUnderLoss(EvidenceRequirement.Optional, At(20), 10,
                SourceLossGap("gap-frames-inside", GapKind.Missing, At(15), At(15),
                    Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional)), out overall);
            Assert.Equal(CoverageStanding.Degraded, optional.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, overall);

            CoverageItem afterEnding = StillsUnderLoss(EvidenceRequirement.Required, At(20), 10,
                SourceLossGap("gap-frames-after", GapKind.Missing, At(25), At(30), requiredStills), out overall);
            Assert.Equal(1, afterEnding.Present);
            Assert.Equal(CoverageStanding.Complete, afterEnding.Standing);
            Assert.Equal(EvidenceCompleteness.Complete, overall);

            CoverageItem surrounding = StillsUnderLoss(EvidenceRequirement.Required, At(20), 10,
                SourceLossGap("gap-frames-around", GapKind.Missing, At(5), At(30), requiredStills), out overall);
            Assert.Equal(CoverageStanding.Unknown, surrounding.Standing);
            Assert.Equal(EvidenceCompleteness.Owed, overall);

            CoverageItem atSelectedPoint = StillsUnderLoss(EvidenceRequirement.Required, At(20), 10,
                SourceLossGap("gap-frames-at-point", GapKind.Missing, At(10), At(10), requiredStills), out overall);
            Assert.Equal(CoverageStanding.Complete, atSelectedPoint.Standing);
            Assert.Equal(EvidenceCompleteness.Complete, overall);

            CoverageItem atEnding = StillsUnderLoss(EvidenceRequirement.Required, At(20), 10,
                SourceLossGap("gap-frames-at-end", GapKind.Missing, At(20), At(20), requiredStills), out overall);
            Assert.Equal(CoverageStanding.Missing, atEnding.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, overall);

            CoverageItem noEnding = StillsUnderLoss(EvidenceRequirement.Required, null, 10,
                SourceLossGap("gap-frames-inside", GapKind.Missing, At(15), At(15), requiredStills), out overall);
            Assert.Equal(CoverageStanding.Unknown, noEnding.Standing);
            Assert.Equal(EvidenceCompleteness.Owed, overall);

            EvidenceObligation blocking = Obligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            CompletenessAssessment atWindowFrom = _subject.Assess(Facts(Policy(blocking),
                commands: ImmutableArray.Create(
                    FailureCommand("cb", EffectiveClassification.Blocking, ObjectiveResultKind.Failed)),
                windows: ImmutableArray.Create(new WindowCoverage("w-cb", Ref("cb"), blocking, 5, At(10), At(20),
                    ImmutableArray.Create("job-cb"))),
                jobProgress: ImmutableArray.Create(AcceptedEncode("job-cb")),
                gaps: ImmutableArray.Create(
                    SourceLossGap("gap-frames-at-from", GapKind.Missing, At(10), At(10), blocking)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Missing, Find(atWindowFrom, EvidenceSourceKind.FailureVideo).Standing);
        }
    }
}
