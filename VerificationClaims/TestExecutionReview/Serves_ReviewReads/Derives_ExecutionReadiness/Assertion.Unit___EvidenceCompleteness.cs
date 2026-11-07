//◆ Declares owed pure assessment of promised evidence and unknown coverage.
//◆ Best-known arts: decision-table testing; independent expected values.
//◇ Minimal sufficiency: One assessment serves Worker and Review without a finalization cycle.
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

        //◆ The ordinary shape of a derived window bound: an established reading of the same domain whose value the
        //◆ producer computed rather than read from the source, which is what SourceKnown false states.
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

        //◆ A command qualifying as a video-trigger cause by its own actual result and classification, never
        //◆ by an assumed intent or stage; a null softFailureCount states that this row never established one.
        private static CommandCoverage FailureCommand(string admissionId, EffectiveClassification classification,
            ObjectiveResultKind result, int? softFailureCount = null)
        {
            return new CommandCoverage(Ref(admissionId), CommandIntent.ActivateTarget, WaitIntent.NotAWait,
                classification, CommandStage.Completed, UncertaintyKind.None, result, ContinuationKind.Continue,
                softFailureCount, DiagnosticsCollection.NotApplicable, At(1));
        }

        //◆ A recorded deadline: the execution timeout cause, with no established command association unless
        //◆ one is supplied. Its own identity is the already-owned one a window may reference.
        private static LifecycleFact Deadline(string admissionId = null, string identity = "lc-deadline")
        {
            return new LifecycleFact(identity, LifecycleFactKind.Deadline, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                admissionId == null ? null : Ref(admissionId), At(1), null, null, OwnClosureScope.None, null,
                null, 1L);
        }

        //◆ A genuine original source loss: no own closure scope, a qualifying boundary and a confirmed
        //◆ disconnection/exit observation.
        private static LifecycleFact OriginalBoundaryLoss(string admissionId, BoundaryKind boundary,
            BoundaryObservationKind observation, string identity = "lc-boundary")
        {
            return new LifecycleFact(identity, LifecycleFactKind.BoundaryObservation, boundary, observation,
                ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                admissionId == null ? null : Ref(admissionId), At(1), null, null, OwnClosureScope.None, null,
                null, 1L);
        }

        //◆ The same boundary/observation, but under this execution's own closure scope: never a source loss.
        private static LifecycleFact OwnClosureBoundary(string admissionId, BoundaryKind boundary,
            BoundaryObservationKind observation)
        {
            return new LifecycleFact("lc-ownclosure", LifecycleFactKind.BoundaryObservation, boundary, observation,
                ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                admissionId == null ? null : Ref(admissionId), At(1), null, null, OwnClosureScope.Session, null,
                null, 1L);
        }

        //◆ An original observed evidence-loss Gap, with or without an established command association.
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
            int? frozenSoftFailureMaximum = null, bool finalized = false)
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
                frozenSoftFailureMaximum, finalized);
        }

        //◆ A genuinely clean reading by default -- exact counts, zero loss, no acting tail -- so every existing
        //◆  caller that only varies Collection keeps its own exact prior meaning; a case that exercises the
        //◆  five scalars or EvidenceSequence directly supplies its own explicit values below.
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
            //◆ The raw Source string is deliberately unrelated to the obligation's typed source: the fold must
            //◆ key off typed values, never parse this opaque text. The typed origin is the source this producer
            //◆ actually observed the degradation at, which here is the same source the obligation declares.
            return new GapFact(identity, "producer-opaque-text", source, kind, "reason", null, null, null,
                new EvidenceObligation(source, requirement, triggerClass), At(1));
        }

        //◆ One actually observed browser-frame source loss, in the shape CaptureLifecycle's own FrameLossGap
        //◆ writes today: no Command and no WindowId, and the observed envelope of the lost frames as its
        //◆ extent -- a bracket, never an exact missing interval. Its Obligation is whichever frame-consuming
        //◆ rule that producer happened to name first, which is an association, never the scope of the loss.
        private static GapFact SourceLossGap(string identity, GapKind kind, ObservationTime from, ObservationTime to,
            EvidenceObligation namedObligation)
        {
            return new GapFact(identity, nameof(EvidenceSourceKind.BrowserFrames), EvidenceSourceKind.BrowserFrames,
                kind, "the retire stage reported dropped frames", null, null,
                new MissingExtent(from, to,
                    "the observed envelope of this cause's lost frames, not an exact missing interval"),
                namedObligation, At(1));
        }

        //◆ A loss read back from a stream that recorded no origin: null is unestablished, never a particular
        //◆ source and never an absence of observation, and no Command or WindowId scopes it to one member. A
        //◆ null namedObligation is the normalized disclosure of a refused loss, which carries neither.
        private static GapFact UnestablishedOriginGap(string identity, EvidenceObligation namedObligation)
        {
            return new GapFact(identity, "producer-opaque-text", null, GapKind.Missing, "reason", null, null,
                new MissingExtent(At(15), At(25), "reason"), namedObligation, At(1));
        }

        //◆ The same unestablished origin, but a loss the old shape did bind to one member: StillLossGap's own
        //◆ actual Command. That member scope is established and stays exactly its own.
        private static GapFact MemberBoundStillLossGap(string identity, string admissionId,
            EvidenceRequirement requirement)
        {
            return new GapFact(identity, nameof(EvidenceSourceKind.VerificationStills), null, GapKind.Missing,
                "this verification still was not recordable", Ref(admissionId), null,
                new MissingExtent(At(15), At(15),
                    "the one frame this verification still named, which no record holds"),
                Obligation(EvidenceSourceKind.VerificationStills, requirement), At(1));
        }

        //◆ A successful verification whose own ending observation is the supplied one. A still's span closes at
        //◆ its own command's ending, so that ending comes from this actual CommandCoverage and nothing stands
        //◆ in for it; null is the real unestablished shape a command with no actual observation leaves.
        private static CommandCoverage VerifiedEndingAt(string admissionId, ObservationTime ending)
        {
            return new CommandCoverage(Ref(admissionId), CommandIntent.VerifyProperty, WaitIntent.NotAWait,
                EffectiveClassification.ContinuationPermitted, CommandStage.Completed, UncertaintyKind.None,
                ObjectiveResultKind.Succeeded, ContinuationKind.Continue, 0, DiagnosticsCollection.NotApplicable,
                ending);
        }

        //◆ A still whose own selected frame point is established; that point opens its span, which its own
        //◆ command's ending closes.
        private static StillFact StillAt(string stillId, string admissionId, EvidenceRequirement requirement,
            long tick)
        {
            return new StillFact(stillId, Ref(admissionId),
                Obligation(EvidenceSourceKind.VerificationStills, requirement),
                new FrameReference("frame-" + stillId, "frames/" + stillId + ".jpg", null, null, At(tick),
                    At(tick), FrameRepresentation.Observed, 1L));
        }

        //◆ A reading of another producing clock: its ticks are never comparable with the Test domain's.
        private static ObservationTime Foreign(long tick)
        {
            DateTimeOffset epoch = new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);
            return new ObservationTime("OtherDomain", true, tick, tick, Disposition.Observed, epoch, epoch,
                TimeShape.Point, TimeSpan.Zero);
        }

        //◆ One accepted encode, so a window below completes on its own terms unless a loss reaches it.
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

        //◆ Missing/unknown samples remain distinct from complete coverage even when no video or still was promised.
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

        //◆ Required/optional distinctions and successful-verification coverage follow frozen policy, not live settings.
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

            //◆ No declared obligation means nothing was promised; the source is not assessed at all.
            CompletenessAssessment undeclaredCase = _subject.Assess(Facts(Policy(), commands: twoSuccesses,
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Null(Find(undeclaredCase, EvidenceSourceKind.VerificationStills));
        }

        //◆ Missing selected-frame counts, timing or diagnostic collection never become complete empty evidence.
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
            //◆ The unresolved window is never silently averaged away by the healthy one.
            Assert.Equal(CoverageStanding.Unknown, video.Standing);

            //◆ A command whose diagnostics were attempted but not collected is a shortfall, never a complete zero.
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

        //◆ A window's carried bounds decide whether its extent was established, and SourceKnown does not: a bound
        //◆ a producer derived rather than read from its source is still an established bound, so an ordinary
        //◆ derived window keeps its completed coverage. Only an absent bound is unestablished.
        //◆ Distinguishing: the two cases differ in the bounds alone -- same obligation, same selected count, same
        //◆ completed job -- so a standing that followed SourceKnown, or ignored absence, would show here.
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

        //◆ Expectation comes from the actual qualifying failure, never only from what already has a recorded
        //◆ window: a closed capture with resources covered and a known required Blocking failure, but no
        //◆ appended window at all, must report Missing rather than the old false Complete. One command's own
        //◆ recorded window must also never cover a distinct command's own absent one of the same class.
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

            //◆ A successful command of the same class never qualifies: success stays unasked.
            CommandCoverage succeeded = FailureCommand("c0", EffectiveClassification.Blocking,
                ObjectiveResultKind.Succeeded);
            CompletenessAssessment healthyOnly = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure)),
                commands: ImmutableArray.Create(succeeded), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            Assert.Null(Find(healthyOnly, EvidenceSourceKind.FailureVideo));

            //◆ Two distinct same-class failures; only commandA's own window was ever recorded. commandB's
            //◆ absent footage must surface as its own Missing, never silently covered by commandA's window.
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

        //◆ An absent cause before closure is Pending, never a premature Missing; the overall answer stays
        //◆ Owed, never a falsely Complete or Degraded verdict on still-running work.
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

        //◆ ContinuedFailure and ContinuationThreshold are both supported now, discriminated only by the
        //◆ actual frozen soft maximum against the actual recorded soft count -- never a guessed or default
        //◆ threshold. A ContinuationPermitted failure whose maximum or count is unestablished names neither
        //◆ class and cannot report Complete; it discloses Unknown instead.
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

            //◆ No frozen maximum at all: this failure names neither class, and the obligated class it might
            //◆ belong to reports Unknown rather than an invented default allowance or a false Complete.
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

        //◆ A recorded deadline is the execution timeout; a genuine original Runner/Chrome disconnection is an
        //◆ interruption/boundary loss; the identical boundary and observation under this execution's OWN
        //◆ closure scope is neither and must never be reported as a lost source.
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

            //◆ Own closure never invents a lost source: no InterruptionOrBoundaryLoss cause, no item, no
            //◆ false shortfall.
            CompletenessAssessment ownClosureCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.InterruptionOrBoundaryLoss)),
                lifecycle: ImmutableArray.Create(
                    OwnClosureBoundary("c1", BoundaryKind.Chrome, BoundaryObservationKind.Disconnected)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Null(Find(ownClosureCase, EvidenceSourceKind.FailureVideo));
            Assert.Equal(EvidenceCompleteness.Complete, ownClosureCase.Completeness);
        }

        //◆ Same class is not a causal link: an unattributed cause (no established command association) must
        //◆ never borrow a named orphan window's own standing, because nothing in the source ties a
        //◆ non-command cause's identity to a window's. SourcesComplete says the bound prefixes were read,
        //◆ never that every promised fact was recorded, so the counterexample's Complete would hide a real
        //◆ absence. Interim safety: Unknown for the unestablished relation, never a guessed Complete and
        //◆ never a fabricated Missing. Explicit named (command-identity) matching is unaffected and still
        //◆ reports Complete for a genuine causal match.
        [Fact]
        public void Assess_NeverLetsAnUnattributedCauseBorrowANamedOrphanWindowsOwnStanding()
        {
            //◆ The deadline's own footage was never established; w-a is named to "ca", a command with no
            //◆ qualifying cause at all. Expected stays 1 (one cause, claiming the one window so it is not
            //◆ double-counted), but that claim proves nothing about causation.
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
            Assert.Equal(1, item.Expected);
            Assert.Equal(0, item.Present);
            Assert.Equal(1, item.Unknown);
            Assert.Equal(CoverageStanding.Unknown, item.Standing);
            Assert.Equal(EvidenceCompleteness.Owed, counterexample.Completeness);

            //◆ A genuine causal match through an actual command identity is unaffected by this fix.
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

        //◆ A completed job and a window of the right class are not enough: a global cause completes only when
        //◆ a window actually records that cause's own LifecycleFact.Identity. Another event's reference leaves
        //◆ this cause's own footage Missing after closure rather than borrowing by class or time, and a window
        //◆ recording no reference at all is the one genuinely unestablished relation, still honestly Unknown.
        [Fact]
        public void Assess_CompletesAGlobalCauseOnlyThroughItsOwnRecordedReferenceAndItsAcceptedJob()
        {
            JobProgress acceptedJob = new JobProgress("job-dl", "a1", JobStanding.Completed, null, null, null,
                new QualifiedArtifact("art-dl", "job-dl", null, "video", "rule", "dl.mp4", null, "ddl", At(2)), At(2));

            //◆ The window records this deadline's own identity and its job was actually accepted: the one shape
            //◆ that may complete. The deadline established no command association at all, which is exactly the
            //◆ case that previously had no honest route to Complete.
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

            //◆ The same accepted job and class, but the window records a different event's reference. That
            //◆ window still counts on its own; it may not cover this deadline, whose footage is Missing.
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

            //◆ The old window shape, recording no reference at all: whether it is this deadline's footage is
            //◆ genuinely unestablished, so the existing safety answer is kept exactly -- Unknown, never a
            //◆ borrowed Complete and never a fabricated Missing.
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

            //◆ The reference alone is not the promise: the same matched window whose job was never accepted is
            //◆ pending before finalization and missing after it. Complete needs both the reference and the output.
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

            //◆ An original boundary loss qualifies through its own identity on the same terms as a deadline.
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

        //◆ The two reference namespaces are compared only against their own kind, so two different events that
        //◆ happen to share one literal id string can never satisfy each other in either direction. A malformed
        //◆ empty reference establishes nothing rather than matching or faulting, and a healthy reference read
        //◆ straight afterwards still completes.
        [Fact]
        public void Assess_NeverCrossMatchesACommandReferenceWithALifecycleIdentityOfTheSameLiteralText()
        {
            const string Shared = "shared-id";
            JobProgress acceptedJob = new JobProgress("job-x", "a1", JobStanding.Completed, null, null, null,
                new QualifiedArtifact("art-x", "job-x", null, "video", "rule", "x.mp4", null, "dx", At(2)), At(2));

            //◆ A lifecycle cause whose own identity is the shared text, against a window that records that same
            //◆ text as a COMMAND reference and names another event in its own lifecycle reference. Reading the
            //◆ command string as a lifecycle identity would wrongly complete this cause.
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

            //◆ The same collision the other way: a command cause whose admission id is the shared text, against
            //◆ a window that records that text only as a lifecycle identity and names no command at all.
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

            //◆ A malformed empty reference establishes nothing: it is the unestablished relation, not a match
            //◆ against a cause whose own identity is also unestablished, and not a fault.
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

            //◆ Healthy follows malformed: the very next read of a properly referenced window still completes,
            //◆ so the guard above refuses a bad reference without wedging into permanent Unknown.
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

        //◆ A lifecycle cause that also carries a command association may still reach a window through that
        //◆ actual CommandReference, but only a window recording no cause of its own. A window positively naming
        //◆ another event has already said whose footage it is, and sharing a command is not grounds to take it:
        //◆ that cause's own footage is Missing and the window counts on its own.
        [Fact]
        public void Assess_LetsALifecycleCauseFallBackToACommandWindowOnlyWhenThatWindowRecordsNoCauseOfItsOwn()
        {
            //◆ One accepted completed encode, so every window below could complete on its own terms and the
            //◆ answers differ only by which cause may claim which window.
            JobProgress acceptedJob = new JobProgress("job-k", "a1", JobStanding.Completed, null, null, null,
                new QualifiedArtifact("art-k", "job-k", null, "video", "rule", "k.mp4", null, "dk", At(2)), At(2));
            LifecycleFact causeA = OriginalBoundaryLoss("K", BoundaryKind.Chrome,
                BoundaryObservationKind.Disconnected, identity: "lc-A");

            //◆ The decisive one: cause A owns command K, and the only same-class window names command K while
            //◆ recording that its own cause is B. There is no B cause at all, so nothing else claims that
            //◆ window -- and cause A still may not, because the window is established as another event's.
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

            //◆ The legacy counterpart, which must keep working: the same cause and the same command, against a
            //◆ window from before a window could carry its cause. It contradicts nothing, so the actual command
            //◆ association is still the established link and this footage completes.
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

            //◆ And the healthy exact match, which the identity route takes first: the window records this very
            //◆ cause, so no fallback is consulted at all.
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

        //◆ EvidenceDegradation is supported from an original observed Gap; a recorded window is never recursively
        //◆ treated as a second source gap or a second cause.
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

            //◆ An Unknown-kind gap establishes no original degradation at all.
            CompletenessAssessment unknownGapCase = _subject.Assess(Facts(Policy(),
                gaps: ImmutableArray.Create(DegradationGap("gap-2", GapKind.Unknown)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Null(Find(unknownGapCase, EvidenceSourceKind.FailureVideo));

            //◆ One already-recorded window of this class and no Gap at all: expected stays exactly one (the
            //◆ window itself), never a phantom second cause derived from the window.
            WindowCoverage shortWindow = new WindowCoverage("w1", Ref("c1"),
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.EvidenceDegradation),
                5, At(1), At(3), ImmutableArray<string>.Empty);
            CompletenessAssessment shortageCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.EvidenceDegradation)),
                windows: ImmutableArray.Create(shortWindow), resourceSamples: 1, captureClosed: true,
                sourcesComplete: true));
            Assert.Equal(1, Find(shortageCase, EvidenceSourceKind.FailureVideo).Expected);
        }

        //◆ Stills and merged jobs retain separate promises; one completed job cannot satisfy another.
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

            //◆ job-ok's completion for w1 must never satisfy w2's own, separate promise.
            CompletenessAssessment missingCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure)),
                windows: ImmutableArray.Create(satisfied, unsatisfied),
                jobProgress: ImmutableArray.Create(okJob, lostJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            CoverageItem missingVideo = Find(missingCase, EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, missingVideo.Present);
            Assert.Equal(1, missingVideo.Missing);
            Assert.Equal(CoverageStanding.Missing, missingVideo.Standing);

            //◆ Not yet closed: the same shortfall is Pending, not a definitive Missing.
            CompletenessAssessment pendingCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure)),
                windows: ImmutableArray.Create(satisfied),
                jobProgress: ImmutableArray<JobProgress>.Empty,
                resourceSamples: 1, captureClosed: false, sourcesComplete: false));
            CoverageItem pendingVideo = Find(pendingCase, EvidenceSourceKind.FailureVideo);
            Assert.Equal(CoverageStanding.Pending, pendingVideo.Standing);

            //◆ Optional's own shortfall degrades rather than blocking as Missing.
            CompletenessAssessment degradedCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.BlockingFailure)),
                windows: ImmutableArray.Create(unsatisfied),
                jobProgress: ImmutableArray.Create(lostJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Degraded, Find(degradedCase, EvidenceSourceKind.FailureVideo).Standing);

            //◆ A genuinely satisfied window completes.
            CompletenessAssessment completeCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure)),
                windows: ImmutableArray.Create(satisfied),
                jobProgress: ImmutableArray.Create(okJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(completeCase, EvidenceSourceKind.FailureVideo).Standing);

            //◆ A completed artifact cannot satisfy a required window that selected zero source frames.
            WindowCoverage empty = new WindowCoverage("w1", Ref("c1"), satisfied.Obligation,
                0, At(1), At(3), ImmutableArray.Create("job-ok"));
            CoverageItem emptyVideo = Find(_subject.Assess(Facts(Policy(satisfied.Obligation),
                windows: ImmutableArray.Create(empty), jobProgress: ImmutableArray.Create(okJob),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true)), EvidenceSourceKind.FailureVideo);
            Assert.Equal(1, emptyVideo.Expected);
            Assert.Equal(0, emptyVideo.Present);
            Assert.Equal(1, emptyVideo.Missing);
            Assert.Equal(CoverageStanding.Missing, emptyVideo.Standing);
        }

        //◆ Worker can derive completeness before finalization; Review derives the same result from the same facts.
        [Fact]
        public void Assess_DoesNotRequireFinalizedToComputeItsOwnFinalizationInput()
        {
            CompletenessFacts facts = Facts(
                Policy(Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required)),
                commands: ImmutableArray.Create(VerifyCommand("c1", ObjectiveResultKind.Succeeded)),
                resourceSamples: 4, captureClosed: true, sourcesComplete: true);

            //◆ Two independent callers (Worker pre-finalization, Review post-finalization) share the exact same
            //◆ typed facts -- there is no Finalized input anywhere on CompletenessFacts to vary between them.
            CompletenessAssessment fromWorker = _subject.Assess(facts);
            CompletenessAssessment fromReview = _subject.Assess(facts);

            Assert.Equal(fromWorker.Completeness, fromReview.Completeness);
            Assert.Equal(fromWorker.Established, fromReview.Established);
            Assert.Equal(fromWorker.Items.Length, fromReview.Items.Length);
            for (int at = 0; at < fromWorker.Items.Length; at++)
            {
                Assert.Equal(fromWorker.Items[at].Source, fromReview.Items[at].Source);
                Assert.Equal(fromWorker.Items[at].Standing, fromReview.Items[at].Standing);
            }
        }

        //◆ A required BrowserDiagnostics obligation also counts the standalone unassigned-diagnostic coverage
        //◆ row; an empty Commands array can never make a real collection loss vanish.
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

            //◆ A healthy, actually-observed unassigned row still completes: the fix counts it, not blanket-penalizes.
            //◆ This is also the genuine clean zero: exact counts, no loss, no acting tail, zero recorded
            //◆ diagnostics -- an empty batch, honestly, not a shortfall.
            CompletenessAssessment healthyCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)),
                unassignedDiagnostics: ImmutableArray.Create(UnassignedDiagnostic(DiagnosticsCollection.Observed)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(healthyCase, EvidenceSourceKind.BrowserDiagnostics).Standing);
        }

        //◆ ROOT-DIAGNOSTICS-COMPLETENESS-RULING44: an Observed collection alone never certifies clean. A known,
        //◆ nonzero Dropped count and an inexact (CountsExact=false) reading of all-zero counters both remain
        //◆ not-present, even though neither carries a Collection of Interrupted/NotCollected.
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

        //◆ ROOT-DIAGNOSTICS-COMPLETENESS-RULING44: the latest applicable row is found by its own EvidenceSequence,
        //◆ never by array position, and a historical Interrupted/NotCollected reading is never erased by a
        //◆ later clean one.
        [Fact]
        public void Assess_PicksTheLatestUnassignedRowByEvidenceSequenceAndNeverErasesHistoricalInterruption()
        {
            //◆ An earlier acting tail (CallbacksActing=3) fully drains by the later, higher-sequence reading:
            //◆ the tail is not permanently Owed.
            CompletenessAssessment drained = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)),
                unassignedDiagnostics: ImmutableArray.Create(
                    UnassignedDiagnostic(DiagnosticsCollection.Observed, callbacksActing: 3, evidenceSequence: 1),
                    UnassignedDiagnostic(DiagnosticsCollection.Observed, evidenceSequence: 2)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(drained, EvidenceSourceKind.BrowserDiagnostics).Standing);

            //◆ A historical interruption, reattached by a later clean reading: the deficit persists.
            CompletenessAssessment reattached = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)),
                unassignedDiagnostics: ImmutableArray.Create(
                    UnassignedDiagnostic(DiagnosticsCollection.Interrupted, evidenceSequence: 1),
                    UnassignedDiagnostic(DiagnosticsCollection.Observed, evidenceSequence: 2)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Missing, Find(reattached, EvidenceSourceKind.BrowserDiagnostics).Standing);

            //◆ First-appearance array order differs from sequence order: array[0] is the actually LATER, dirty
            //◆ reading (sequence 10, a known drop); array[1] is the actually EARLIER, clean reading (sequence
            //◆ 3). Resolving by array position (wrongly treating the last element as latest) would certify
            //◆ clean; resolving by EvidenceSequence correctly does not.
            CompletenessAssessment orderDiffers = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required)),
                unassignedDiagnostics: ImmutableArray.Create(
                    UnassignedDiagnostic(DiagnosticsCollection.Observed, dropped: 9, evidenceSequence: 10),
                    UnassignedDiagnostic(DiagnosticsCollection.Observed, evidenceSequence: 3)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Missing, Find(orderDiffers, EvidenceSourceKind.BrowserDiagnostics).Standing);
        }

        //◆ A typed resource-series Gap, read through its own Obligation, demotes a numerically healthy sample
        //◆ count; an unrelated-source Gap never cross-contaminates another item's standing, and loss kind and
        //◆ requirement still discriminate Missing from Degraded from Unknown.
        [Fact]
        public void Assess_FoldsTypedGapObligationsIntoMatchingCoverageWithoutContaminatingUnrelatedItems()
        {
            GapFact resourceGap = Gap("gap-1", GapKind.Missing, EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required);
            CompletenessAssessment gapCase = _subject.Assess(Facts(Policy(), gaps: ImmutableArray.Create(resourceGap),
                resourceSamples: 3, captureClosed: true, sourcesComplete: true));
            CoverageItem resourceItem = Find(gapCase, EvidenceSourceKind.ResourceSeries);
            Assert.Equal(3, resourceItem.Present);
            Assert.Equal(CoverageStanding.Missing, resourceItem.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, gapCase.Completeness);

            //◆ A Gap obligated against a different source never demotes ResourceSeries' own healthy standing.
            GapFact unrelatedGap = Gap("gap-2", GapKind.Missing, EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required);
            CompletenessAssessment unrelatedCase = _subject.Assess(Facts(Policy(), gaps: ImmutableArray.Create(unrelatedGap),
                resourceSamples: 3, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(unrelatedCase, EvidenceSourceKind.ResourceSeries).Standing);

            //◆ An Optional obligation's own matching Gap degrades rather than blocking, discriminating from Required.
            CompletenessAssessment optionalCase = _subject.Assess(Facts(
                Policy(Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional)),
                commands: ImmutableArray.Create(VerifyCommand("c1", ObjectiveResultKind.Succeeded)),
                stills: ImmutableArray.Create(new StillFact("s1", Ref("c1"),
                    Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional), null)),
                gaps: ImmutableArray.Create(
                    Gap("gap-3", GapKind.Truncated, EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Degraded, Find(optionalCase, EvidenceSourceKind.VerificationStills).Standing);

            //◆ Unknown-kind loss carries unknown metadata; it must never masquerade as a known Missing demotion.
            CompletenessAssessment unknownGapCase = _subject.Assess(Facts(Policy(),
                gaps: ImmutableArray.Create(
                    Gap("gap-4", GapKind.Unknown, EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required)),
                resourceSamples: 3, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Unknown, Find(unknownGapCase, EvidenceSourceKind.ResourceSeries).Standing);
        }

        //◆ An unresolved policy means true coverage is unknown and must report Owed, never an invented "nothing
        //◆ owed" Complete; a genuine NoConfiguredCoverage policy over the same resource facts legitimately completes.
        [Fact]
        public void Assess_DistinguishesUnavailablePolicyResolutionFromLegitimateNoConfiguredCoverage()
        {
            FrozenPolicyResolution unavailable = new FrozenPolicyResolution(FrozenPolicyKind.Unavailable, "d", null,
                InvalidSettingsReason.None);
            CompletenessAssessment unavailableCase = _subject.Assess(Facts(unavailable,
                resourceSamples: 3, captureClosed: true, sourcesComplete: true));
            Assert.Equal(EvidenceCompleteness.Owed, unavailableCase.Completeness);
            //◆ The individually-computed item is healthy; only the unresolved policy makes the overall answer Owed.
            Assert.Equal(CoverageStanding.Complete, Find(unavailableCase, EvidenceSourceKind.ResourceSeries).Standing);

            FrozenPolicyResolution noConfigured = new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, "d",
                null, InvalidSettingsReason.None);
            CompletenessAssessment legitimateCase = _subject.Assess(Facts(noConfigured,
                resourceSamples: 3, captureClosed: true, sourcesComplete: true));
            Assert.Equal(EvidenceCompleteness.Complete, legitimateCase.Completeness);

            //◆ Resolved but missing Terms is its own unknown state, never an invented empty-obligation Complete.
            FrozenPolicyResolution resolvedNoTerms = new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "d", null,
                InvalidSettingsReason.None);
            CompletenessAssessment resolvedNoTermsCase = _subject.Assess(Facts(resolvedNoTerms,
                resourceSamples: 3, captureClosed: true, sourcesComplete: true));
            Assert.Equal(EvidenceCompleteness.Owed, resolvedNoTermsCase.Completeness);
        }

        //◆ A browser-frame source loss is not one member's own missing evidence: it is scoped by where its
        //◆ observed extent falls against each frame consumer's own recorded extent, and the obligation its
        //◆ producer happened to name first is no part of that judgment.
        //◆ Distinguishing: every case shares one policy shape, one deadline cause, one referenced window and
        //◆ one accepted encode, and differs only in the loss envelope -- so an answer that followed the named
        //◆ obligation, or ignored the extent, shows here.
        //◇ Each reading carries the same source and receipt tick, so no case silently pins which of the two
        //◇ coordinates the comparison is made on; that remains the owner's choice.
        [Fact]
        public void Assess_ScopesAFrameSourceLossByItsActualOverlapWithEachWindowsOwnExtent()
        {
            EvidenceObligation namedFirst = Obligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Optional, TriggerClass.BlockingFailure);
            EvidenceObligation requiredTimeout = Obligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Required, TriggerClass.ExecutionTimeout);
            //◆ The reached consumer is deliberately NOT the rule the loss names: that is the ordinary mixed
            //◆ policy in which the first-named association is simply the wrong scope.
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

            //◆ The envelope surrounds the whole window without an endpoint inside it: lost samples certainly
            //◆ fell in that span, but whether any fell inside this window is exactly what is unestablished.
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

            //◆ The same endpoint-inside arithmetic, read on another clock domain: the ticks are incomparable,
            //◆ so no overlap is established in either direction and the honest answer stays Unknown.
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

            //◆ A reached OPTIONAL consumer is scaled by its own requirement, exactly as a counted shortfall is:
            //◆ the same known overlap degrades rather than blocking, so reach does not promote severity either.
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

        //◆ The other direction of the same rule, and the one this slice must not break. An ordinary idle span
        //◆ outside the window demotes nothing even when the loss names that very window's own obligation, and
        //◆ a loss observed at an unrelated source demotes nothing even when its extent overlaps -- it lands on
        //◆ its own item instead, which separates "correctly ignored here" from "silently misrouted".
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

            //◆ Frames were lost wholly after this window ended, which is the ordinary idle case: the window's
            //◆ own footage is untouched, and the obligation the loss names is not grounds to demote it.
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

            //◆ An overlapping loss observed at the resource series: the window is a frame consumer and this
            //◆ loss is not a frame loss, so reach by extent alone must not touch it. The series item carries
            //◆ the demotion, which is where that producer's own observation belongs.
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

        //◆ When the origin of a frame loss is unestablished, no extent arithmetic can place it: the loss may
        //◆ have fed EVERY frame consumer. It is never confined to the single obligation the old producer
        //◆ happened to name, which under a mixed policy can be the optional video while the same frames fed
        //◆ the required stills; and the normalized disclosure of a refused loss, carrying neither an origin
        //◆ nor an obligation, must not read as nothing observed at all.
        //◇ The accepted cost is a false Unknown for some old unassigned rows; that is preferred to a false
        //◇ Complete, and the only alternative is classifying on the opaque Source text.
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

            //◆ The healthy control: both frame consumers are genuinely satisfied, so each answer below is the
            //◆ loss's own effect and not a shortfall this arrangement already had.
            CompletenessAssessment healthy = _subject.Assess(Facts(mixedPolicy, commands: commands,
                windows: windows, stills: stills, jobProgress: accepted,
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Complete, Find(healthy, EvidenceSourceKind.FailureVideo).Standing);
            Assert.Equal(CoverageStanding.Complete, Find(healthy, EvidenceSourceKind.VerificationStills).Standing);
            Assert.Equal(EvidenceCompleteness.Complete, healthy.Completeness);

            //◆ One unassigned loss with no origin, naming only the optional video. The required stills it may
            //◆ equally have fed cannot stay Complete on that arbitrary association.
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

            //◆ The disclosure of a refused frame loss: no origin and no obligation either. It is still an
            //◆ observed loss, so it reaches both consumers on the same conservative terms.
            CompletenessAssessment disclosure = _subject.Assess(Facts(mixedPolicy, commands: commands,
                windows: windows, stills: stills, jobProgress: accepted,
                gaps: ImmutableArray.Create(UnestablishedOriginGap("gap-legacy-2", null)),
                resourceSamples: 1, captureClosed: true, sourcesComplete: true));
            Assert.Equal(CoverageStanding.Unknown, Find(disclosure, EvidenceSourceKind.FailureVideo).Standing);
            Assert.Equal(CoverageStanding.Unknown,
                Find(disclosure, EvidenceSourceKind.VerificationStills).Standing);
            Assert.Equal(EvidenceCompleteness.Owed, disclosure.Completeness);

            //◆ The member-bound counterpart, which must keep its own exact meaning: the same missing origin,
            //◆ but a still loss that named its actual command. Its scope is established, so that still is
            //◆ Missing and the unrelated video stays Complete -- the conservative rule above is for genuinely
            //◆ unscoped rows only.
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

        //◆ Two coordinates that can genuinely be missing, and must not be invented when they are. A command
        //◆ that observed no ending of its own leaves its still's span open at the top, so a loss at or after
        //◆ the selected point cannot be placed in it -- while one whose envelope ended before that point lies
        //◆ outside the span whatever the ending would have been. And an Unknown-kind loss carries its reports'
        //◆ receipt bracket rather than an observed source envelope, so where that bracket sits establishes
        //◆ nothing in either direction.
        //◇ A null Observed is the actual shape a command with no observation leaves, which is the only case
        //◇ the two producers ever disagreed about; an established ending is the ordinary case and belongs to
        //◇ the decided interval rule instead.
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

            //◆ The same extent that leaves a window Complete as a known envelope leaves it unestablished as an
            //◆ Unknown-kind bracket: only the kind differs between this case and the idle-loss control.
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

        //◆ One execution whose only promised evidence is a verification still: its own command carries the
        //◆ ending that closes the still's span, and the one supplied loss is the only thing that can move the
        //◆ answer. A null loss is the healthy control.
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

        //◆ A verification still's span is (its own selected frame point, its own command's ending], taken from
        //◆ that command's actual recorded Observed. A known loss placed inside it is that still's own loss,
        //◆ scaled by the requirement exactly as a counted shortfall is; one wholly after the ending does not
        //◆ reach it at all; a surrounding envelope places no lost sample inside it; and only an ending that was
        //◆ never observed leaves the span open and the relation unestablished.
        //◆ The lower bound is open and the upper bound closed, which is the still's own rule and not the
        //◆ window's inclusive [From, To] -- the last case compares the identical tick against a window to keep
        //◆ the two member kinds from collapsing into one shared interval law.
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

            //◆ The same placed loss against an optional promise degrades rather than blocking: reach is scaled
            //◆ by the item's own requirement and never promotes severity.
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

            //◆ The selected point itself is outside the span: that frame is the one this still kept, so losing
            //◆ samples up to it took nothing from it.
            CoverageItem atSelectedPoint = StillsUnderLoss(EvidenceRequirement.Required, At(20), 10,
                SourceLossGap("gap-frames-at-point", GapKind.Missing, At(10), At(10), requiredStills), out overall);
            Assert.Equal(CoverageStanding.Complete, atSelectedPoint.Standing);
            Assert.Equal(EvidenceCompleteness.Complete, overall);

            //◆ The ending itself is inside it: a sample lost at the ending is a sample the still's own span
            //◆ covered.
            CoverageItem atEnding = StillsUnderLoss(EvidenceRequirement.Required, At(20), 10,
                SourceLossGap("gap-frames-at-end", GapKind.Missing, At(20), At(20), requiredStills), out overall);
            Assert.Equal(CoverageStanding.Missing, atEnding.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, overall);

            //◆ The decisive pair: the identical loss and still, differing only in whether that command ever
            //◆ observed an ending. Unestablished is Unknown, never the known Missing above.
            CoverageItem noEnding = StillsUnderLoss(EvidenceRequirement.Required, null, 10,
                SourceLossGap("gap-frames-inside", GapKind.Missing, At(15), At(15), requiredStills), out overall);
            Assert.Equal(CoverageStanding.Unknown, noEnding.Standing);
            Assert.Equal(EvidenceCompleteness.Owed, overall);

            //◆ A window's own From is inclusive, so the same tick that left the still untouched is this
            //◆ window's own lost sample.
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
