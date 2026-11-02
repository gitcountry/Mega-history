//◆ Binds the exact source prefixes and the Timeline/Index/Jobs/Triggers/Gaps facts a real record returns at Box scope.
//◆ Best-known arts: public contract testing; independent field and byte oracles.
//◇ Minimal sufficiency: Chosen pages and exact byte ranges need no bundle catalog or query engine.
using System;
using System.Threading;
using System.Collections.Immutable;
using Xunit;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    public sealed class BoundReviewReadsTest
    {
        //◆ MaximumPageBytes exceeds SourcePageBytes (8:1, the proven ratio SourceBoundFinalWaitTest's own ReadReview
        //◆  limits already carry): several source asks must fit inside one accepted page, never exactly one.
        private static ReviewReadLimits Limits() { return new ReviewReadLimits(2, 64, 50, 8 * 65536, 16, 65536); }
        private static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)); }
        private static ObservationTime Observed(long tick)
        {
            return new ObservationTime("host-monotonic", true, tick, tick + 1, Disposition.Absent,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }
        private static ReviewFilter Unconstrained()
        {
            return new ReviewFilter(0, 0, default(ImmutableArray<ArtifactRole>), false, null, null,
                default(ImmutableArray<ArtifactAvailability>), default(ImmutableArray<string>),
                default(ImmutableArray<string>), default(ImmutableArray<string>));
        }
        //◆ One minimal, actually bound Activation row, matching the shape every real prefix starts with: a real
        //◆  ActivationSnapshot naming this exact case's own binding, never a malformed Activation-kind row with
        //◆  no Activation at all. Policy/deadline/host/runner stay the genuinely unestablished null they are;
        //◆  nothing here is asserted on directly.
        private static RecordedCommand ActivationRow(ExecutionBinding binding)
        {
            ActivationSnapshot activation = new ActivationSnapshot(binding, "invocation-01", null,
                new LifecycleSettings(TimeSpan.FromMinutes(5), false, 3, false), null, null, null, null,
                Observed(0), 0, "meaning-01");
            return new RecordedCommand(0, CommandFactKind.Activation, activation, null, null, null, null, null, null, null, null, null);
        }
        private static RecordedCommand SucceededResult(string executionId, long sequence, string admissionId)
        {
            CommandReference reference = new CommandReference(executionId, admissionId, sequence);
            CommandAdmission admission = new CommandAdmission(reference, null, EffectiveClassification.Neutral, Observed(sequence), sequence);
            CommandFact command = new CommandFact(admission, CommandStage.Completed, null,
                new ObjectiveResult(ObjectiveResultKind.Succeeded, null), UncertaintyKind.None, null,
                ContinuationKind.Continue, 0, sequence);
            return new RecordedCommand(sequence, CommandFactKind.Result, null, command, null, null, null, null, null, null, null, null);
        }

        //◆ Accept an exact copied pair at a separate physical read root with the origin unavailable.
        //◆ Original execution binding/digests remain exact; no newer-source substitute.
        //◆ Composing the box over the origin root instead of the one selected physical copy is refused, never
        //◆ silently served through the wrong root.
        [Fact]
        public void OpenReview_BindsExactExecutionAndCommandsEvidencePrefixes()
        {
            new LocateWaitRoot("open-review-binding").Run(root =>
            {
                //◆ A real, empty folder under the physical read root, exactly as a copied package would hold it:
                //◆  this box answers through the typed record substitute below, never by reading this folder.
                root.Folder("exec-copied-01");
                //◆ The binding's own Root names the origin -- genuinely unavailable, never read -- while the
                //◆  physical copy actually supplied to this box is a separate, real, owned folder.
                StorageRoot originRoot = new StorageRoot("origin-unavailable-é");
                ExecutionBinding binding = new ExecutionBinding(originRoot, "exec-copied-01", "act-01");
                BoxRecordSource record = new BoxRecordSource();
                RecordPrefix commands = new RecordPrefix(binding, RecordStream.Commands, "origin-commands-01", 4096, 0, "chain-commands-é");
                RecordPrefix evidence = new RecordPrefix(binding, RecordStream.Evidence, "origin-evidence-01", 2048, 0, "chain-evidence-é");
                record.SetSource(binding.ExecutionId, root.Physical, commands, evidence);
                //◆ Three rows against a SourcePageFacts of two, so the overview sweep must actually ask this
                //◆  source more than once to reach its own End -- never a profile that starves on the first ask.
                record.SetCommandRows(commands, ActivationRow(binding),
                    SucceededResult(binding.ExecutionId, 1, "adm-1"), SucceededResult(binding.ExecutionId, 2, "adm-2"));
                //◆ The declared Evidence prefix needs its own real row too, or this faithful substitute
                //◆  correctly refuses the configured-but-unregistered prefix as Unavailable rather than
                //◆  inventing a healthy empty record. One minimal Gap is coherent recorded metadata here, not a
                //◆  physical-copy byte proof against the declared End.
                EvidenceObligation evidenceObligation = new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Optional, null);
                GapFact evidenceGap = new GapFact("gap-0", "resource", GapKind.Unknown, "no original source loss established",
                    null, null, new MissingExtent(Observed(0), Observed(1), "no samples"), evidenceObligation, Observed(0));
                record.SetEvidenceRows(evidence,
                    new RecordedEvidence(0, EvidenceFactKind.Gap, null, null, null, null, evidenceGap, null, null, null, null, null));
                ReviewReadLimits limits = new ReviewReadLimits(2, 64, 50, 8 * 65536, 2, 65536);

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, limits, TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);
                ReviewAnswer opened = offer.Review.OpenReview(new OpenReviewRequest(binding, Cut()), CancellationToken.None);

                Assert.Equal(ReviewStatus.Found, opened.Status);
                Assert.Equal(ReviewFault.None, opened.Fault);
                Assert.NotNull(opened.Overview);
                //◆ The exact copied-root source: this physical read root never saw the original write, yet the
                //◆  bound prefixes and their non-ASCII digests are the exact values this read root carries, never
                //◆  a newer substitute minted because the origin is unavailable here.
                Assert.Same(commands, opened.Overview.Source.Commands);
                Assert.Equal("origin-commands-01", opened.Overview.Source.Commands.SourceId);
                Assert.Equal("chain-commands-é", opened.Overview.Source.Commands.ChainDigest);
                Assert.Equal(4096L, opened.Overview.Source.Commands.End);
                Assert.Same(binding, opened.Overview.Source.Commands.Binding);
                Assert.Same(evidence, opened.Overview.Source.Evidence);
                Assert.Equal("origin-evidence-01", opened.Overview.Source.Evidence.SourceId);
                Assert.Equal("chain-evidence-é", opened.Overview.Source.Evidence.ChainDigest);
                Assert.False(opened.Overview.Source.Final);

                //◆ The same execution and typed source, composed over the origin root instead of the one
                //◆  configured physical copy: the substitute's own root observation refuses it outright.
                ReviewReadsOffer wrongRootOffer = ReviewReadsBox.Create(originRoot, record, limits, TimeProvider.System);
                root.RegisterRetirements(wrongRootOffer.Retirements);
                ReviewAnswer wrongRoot = wrongRootOffer.Review.OpenReview(new OpenReviewRequest(binding, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Refused, wrongRoot.Status);
                Assert.Equal(ReviewFault.Invalid, wrongRoot.Fault);
                Assert.Null(wrongRoot.Overview);
            });
        }

        //◆ Independently assert Timeline, Index, Jobs, Triggers and Gaps with their actual linkage.
        [Fact]
        public void ReadReview_PreservesTimelineIndexJobsTriggersAndGaps()
        {
            new LocateWaitRoot("review-five-groups").Run(root =>
            {
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-five-groups", "act-01");
                BoxRecordSource record = new BoxRecordSource();
                RecordPrefix commands = new RecordPrefix(binding, RecordStream.Commands, "commands-01", 4096, 3, "chain-c-01");
                RecordPrefix evidence = new RecordPrefix(binding, RecordStream.Evidence, "evidence-01", 4096, 5, "chain-e-01");
                record.SetSource(binding.ExecutionId, root.Physical, commands, evidence);

                RecordedCommand succeeded = SucceededResult(binding.ExecutionId, 1, "adm-1");

                CommandReference failedRef = new CommandReference(binding.ExecutionId, "adm-2", 2);
                CommandAdmission failedAdmission = new CommandAdmission(failedRef, null, EffectiveClassification.Blocking, Observed(2), 2);
                RecordedCommand failed = new RecordedCommand(2, CommandFactKind.Result, null,
                    new CommandFact(failedAdmission, CommandStage.Completed, null,
                        new ObjectiveResult(ObjectiveResultKind.Failed, null), UncertaintyKind.None, null,
                        ContinuationKind.Stop, 0, 2),
                    null, null, null, null, null, null, null, null);

                LifecycleFact lifecycle = new LifecycleFact("life-1", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                    BoundaryObservationKind.Disconnected, ObservedEffect.Observed, TerminalDeliveryStanding.None, null, null, null,
                    Observed(203), Observed(3), null, OwnClosureScope.None, null, null, 3);
                RecordedCommand lifecycleRow = new RecordedCommand(3, CommandFactKind.Lifecycle, null, null, lifecycle,
                    null, null, null, null, null, null, null);

                record.SetCommandRows(commands, ActivationRow(binding), succeeded, failed, lifecycleRow);

                EvidenceObligation gapObligation = new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.BlockingFailure);
                GapFact gap = new GapFact("gap-1", "capture", GapKind.Missing, "frames were not observed", null, "window-01",
                    new MissingExtent(Observed(0), Observed(2), "no frames"), gapObligation, Observed(0));
                RecordedEvidence gapRow = new RecordedEvidence(0, EvidenceFactKind.Gap, null, null, null, null, gap, null, null, null, null, null);

                QualifiedArtifact videoArtifact = new QualifiedArtifact("art-1", "job-1", null, "video/mp4", "mp4-baseline-v1",
                    "evidence/art-1.mp4", new ContentBinding(1024, "sha-art-1"), "source-art-1", Observed(1));
                RecordedEvidence artifactRow = new RecordedEvidence(1, EvidenceFactKind.QualifiedArtifact, null, null, null, null, null,
                    null, null, videoArtifact, null, null);

                FrameReference stillFrame = new FrameReference("still-1-frame", "stills/still-1.jpg", new ContentBinding(512, "sha-still-1"),
                    null, Observed(2), Observed(2), FrameRepresentation.Observed, 2);
                StillFact still = new StillFact("still-1", null, null, stillFrame);
                RecordedEvidence stillRow = new RecordedEvidence(2, EvidenceFactKind.Still, null, null, still, null, null, null, null, null, null, null);

                FrameReference windowFrame = new FrameReference("window-01-f0", "frames/window-01-f0.jpg", new ContentBinding(2048, "sha-window-01-f0"),
                    null, Observed(3), Observed(3), FrameRepresentation.Observed, 0);
                WindowFact window = new WindowFact("window-01", null, TriggerClass.BlockingFailure, null, "profile-01",
                    Observed(3), Observed(13), false, Observed(8), ImmutableArray.Create(windowFrame), ImmutableArray.Create<MissingExtent>());
                RecordedEvidence windowRow = new RecordedEvidence(3, EvidenceFactKind.Window, null, window, null, null, null, null, null, null, null, null);

                VideoJob job = new VideoJob("job-1", "profile-01", "host-monotonic", 0, 100, ImmutableArray.Create("window-01"));
                RecordedEvidence jobRow = new RecordedEvidence(4, EvidenceFactKind.Job, null, null, null, null, null, job, null, null, null, null);

                JobProgress progress = new JobProgress("job-2", "attempt-01", JobStanding.Irrecoverable, null, null,
                    "recorded standing", null, Observed(105));
                RecordedEvidence progressRow = new RecordedEvidence(5, EvidenceFactKind.JobProgress, null, null, null, null, null,
                    null, progress, null, null, null);

                record.SetEvidenceRows(evidence, gapRow, artifactRow, stillRow, windowRow, jobRow, progressRow);

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);
                ReviewSlice slice = offer.Review.ReadReview(
                    new ReadReviewRequest(binding, Unconstrained(), 50, 1 << 20, null, Cut()), CancellationToken.None);

                Assert.Equal(ReviewStatus.Found, slice.Status);
                Assert.Equal(ReviewFault.None, slice.Fault);
                Assert.Null(slice.Reason);
                Assert.Equal(0L, slice.UnknownExcluded);

                Assert.Equal(3, slice.Timeline.Length);
                Assert.Equal(1L, slice.Timeline[0].Position);
                Assert.Equal("adm-1", slice.Timeline[0].Command.Admission.Reference.AdmissionId);
                Assert.Equal(2L, slice.Timeline[1].Position);
                Assert.Equal(ObjectiveResultKind.Failed, slice.Timeline[1].Command.Result.Kind);
                Assert.Equal(3L, slice.Timeline[2].Position);
                Assert.Equal("life-1", slice.Timeline[2].Lifecycle.Identity);
                Assert.Null(slice.Timeline[2].Command);

                //◆ A recorded JobId names an encoded output; without one the artifact is an accepted still, and
                //◆  neither claims the bytes are still on disk, since nothing was stat'ed. A window's own raw
                //◆  frame is visibly unqualified metadata, never a fallback for a failed qualification.
                Assert.Equal(3, slice.Index.Length);
                Assert.Equal(ArtifactRole.VideoOutput, slice.Index[0].Role);
                Assert.Equal("art-1", slice.Index[0].Identity);
                Assert.Equal("job-1", slice.Index[0].JobIds[0]);
                Assert.Equal(ArtifactAvailability.Unknown, slice.Index[0].Availability);
                Assert.Equal(ArtifactRole.AdmittedStill, slice.Index[1].Role);
                Assert.Equal("still-1", slice.Index[1].Identity);
                Assert.Equal(ArtifactAvailability.Unqualified, slice.Index[1].Availability);
                Assert.Equal(ArtifactRole.VideoInput, slice.Index[2].Role);
                Assert.Equal("window-01-f0", slice.Index[2].Identity);
                Assert.Equal(ArtifactAvailability.Unqualified, slice.Index[2].Availability);
                Assert.Equal("window-01", slice.Index[2].WindowIds[0]);

                Assert.Equal(2, slice.Jobs.Length);
                Assert.Equal("job-1", slice.Jobs[0].Job.JobId);
                Assert.Null(slice.Jobs[0].Progress);
                Assert.Null(slice.Jobs[1].Job);
                Assert.Equal("job-2", slice.Jobs[1].Progress.JobId);
                Assert.Equal(JobStanding.Irrecoverable, slice.Jobs[1].Progress.Standing);

                //◆ One derived trigger per qualifying Commands or Evidence row, named by its own source
                //◆  coordinate, own category and own linkage.
                Assert.Equal(4, slice.Triggers.Length);
                Assert.Equal("C:2", slice.Triggers[0].Identity);
                Assert.Equal(TriggerClass.BlockingFailure, slice.Triggers[0].Class);
                //◆ A Result-sourced trigger carries the real admission reference it was derived from.
                Assert.Equal("adm-2", slice.Triggers[0].Command.AdmissionId);
                Assert.Equal("C:3", slice.Triggers[1].Identity);
                Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, slice.Triggers[1].Class);
                //◆ A Lifecycle-sourced trigger carries exactly the command this row itself recorded -- here none.
                Assert.Null(slice.Triggers[1].Command);
                Assert.Equal("E:0", slice.Triggers[2].Identity);
                Assert.Equal(TriggerClass.EvidenceDegradation, slice.Triggers[2].Class);
                Assert.Equal("gap-1", slice.Triggers[2].GapIds[0]);
                Assert.Equal("window-01", slice.Triggers[2].WindowIds[0]);
                Assert.Equal("E:5", slice.Triggers[3].Identity);
                Assert.Equal(TriggerClass.EvidenceDegradation, slice.Triggers[3].Class);
                Assert.Equal("job-2", slice.Triggers[3].JobIds[0]);

                //◆ The recorded Gap's own window link and reason survive unchanged; a derived shortage belongs
                //◆  to the overview, never to this group.
                Assert.Equal(1, slice.Gaps.Length);
                Assert.Equal("gap-1", slice.Gaps[0].Identity);
                Assert.Equal("window-01", slice.Gaps[0].WindowId);
                Assert.Equal(GapKind.Missing, slice.Gaps[0].Kind);
            });
        }

        //◆ Changed/missing original input cannot float to a newer prefix; no skip or duplicate at page boundaries.
        [Fact]
        public void ReadReview_ContinuationBindsOriginalPrefixesFilterAndPosition()
        {
            new LocateWaitRoot("review-continuation").Run(root =>
            {
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-continuation", "act-01");
                BoxRecordSource record = new BoxRecordSource();
                //◆ No Evidence prefix at all: a lazy, genuinely absent Evidence source, which keeps every page's
                //◆  own Commands-only fold fully established regardless of where the Commands fold is truncated.
                RecordPrefix commands = new RecordPrefix(binding, RecordStream.Commands, "commands-01", 4096, 5, "chain-c-01");
                record.SetSource(binding.ExecutionId, root.Physical, commands, null);

                RecordedCommand[] results = new RecordedCommand[5];
                for (int i = 0; i < 5; i++)
                    results[i] = SucceededResult(binding.ExecutionId, i + 1, "adm-" + (i + 1));
                record.SetCommandRows(commands, ActivationRow(binding), results[0], results[1], results[2], results[3], results[4]);

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);
                ReviewFilter filter = Unconstrained();

                ReviewSlice first = offer.Review.ReadReview(
                    new ReadReviewRequest(binding, filter, 2, 1 << 20, null, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, first.Status);
                Assert.Equal(ReviewFault.None, first.Fault);
                Assert.Equal(2, first.Timeline.Length);
                Assert.Equal(1L, first.Timeline[0].Position);
                Assert.Equal(2L, first.Timeline[1].Position);
                Assert.NotNull(first.After);

                ReviewSlice second = offer.Review.ReadReview(
                    new ReadReviewRequest(binding, filter, 2, 1 << 20, first.After, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, second.Status);
                Assert.Equal(2, second.Timeline.Length);
                Assert.Equal(3L, second.Timeline[0].Position);
                Assert.Equal(4L, second.Timeline[1].Position);
                Assert.NotNull(second.After);
                Assert.NotEqual(first.After, second.After);

                ReviewSlice third = offer.Review.ReadReview(
                    new ReadReviewRequest(binding, filter, 2, 1 << 20, second.After, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, third.Status);
                Assert.Equal(1, third.Timeline.Length);
                Assert.Equal(5L, third.Timeline[0].Position);
                //◆ Every row landed exactly once across the three pages: no skip and no repeated position.
                Assert.Null(third.After);

                //◆ A continuation named under one filter cannot float onto a differently selected read.
                ReviewFilter changedFilter = new ReviewFilter(0, 0, default(ImmutableArray<ArtifactRole>), true, null, null,
                    default(ImmutableArray<ArtifactAvailability>), default(ImmutableArray<string>),
                    default(ImmutableArray<string>), default(ImmutableArray<string>));
                ReviewSlice crossed = offer.Review.ReadReview(
                    new ReadReviewRequest(binding, changedFilter, 2, 1 << 20, first.After, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Unavailable, crossed.Status);
                Assert.Equal(ReviewFault.Changed, crossed.Fault);
            });
        }

        //◆ A constrained unknown is excluded and counted, not inferred absent; unconstrained fields stay visible.
        [Fact]
        public void ReadReview_CountsUnknownConstrainedFieldsWithoutCallingThemNoMatches()
        {
            new LocateWaitRoot("review-unknown-counts").Run(root =>
            {
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-unknown-counts", "act-01");
                BoxRecordSource record = new BoxRecordSource();
                RecordPrefix commands = new RecordPrefix(binding, RecordStream.Commands, "commands-01", 4096, 2, "chain-c-01");
                RecordPrefix evidence = new RecordPrefix(binding, RecordStream.Evidence, "evidence-01", 4096, 3, "chain-e-01");
                record.SetSource(binding.ExecutionId, root.Physical, commands, evidence);

                LifecycleFact matchLifecycle = new LifecycleFact("life-match", LifecycleFactKind.Cleanup, BoundaryKind.None,
                    BoundaryObservationKind.None, ObservedEffect.Observed, TerminalDeliveryStanding.None, null, null, null,
                    Observed(201), Observed(1), null, OwnClosureScope.None, null, new ObservedSession("sess-match", 1), 1);
                RecordedCommand matchRow = new RecordedCommand(1, CommandFactKind.Lifecycle, null, null, matchLifecycle,
                    null, null, null, null, null, null, null);

                LifecycleFact otherLifecycle = new LifecycleFact("life-other", LifecycleFactKind.Cleanup, BoundaryKind.None,
                    BoundaryObservationKind.None, ObservedEffect.Observed, TerminalDeliveryStanding.None, null, null, null,
                    Observed(202), Observed(2), null, OwnClosureScope.None, null, new ObservedSession("sess-other", 1), 2);
                RecordedCommand otherRow = new RecordedCommand(2, CommandFactKind.Lifecycle, null, null, otherLifecycle,
                    null, null, null, null, null, null, null);

                CommandReference unsessionedRef = new CommandReference(binding.ExecutionId, "adm-3", 3);
                CommandAdmission unsessionedAdmission = new CommandAdmission(unsessionedRef, null, EffectiveClassification.Neutral, Observed(3), 3);
                RecordedCommand unsessionedRow = new RecordedCommand(3, CommandFactKind.Result, null,
                    new CommandFact(unsessionedAdmission, CommandStage.Completed, null,
                        new ObjectiveResult(ObjectiveResultKind.Succeeded, null), UncertaintyKind.None, null,
                        ContinuationKind.Continue, 0, 3),
                    null, null, null, null, null, null, null, null);

                record.SetCommandRows(commands, ActivationRow(binding), matchRow, otherRow, unsessionedRow);

                //◆ A still's own frame carries no session at all: always this dimension's own constrained
                //◆  unknown, excluded and counted, never a known nonmatch and never inferred absent.
                FrameReference unsessionedFrame = new FrameReference("still-1-frame", "stills/still-1.jpg",
                    new ContentBinding(512, "sha-still-1"), null, Observed(0), Observed(0), FrameRepresentation.Observed, 0);
                StillFact still = new StillFact("still-1", null, null, unsessionedFrame);
                RecordedEvidence stillRow = new RecordedEvidence(0, EvidenceFactKind.Still, null, null, still, null, null, null, null, null, null, null);

                FrameReference matchFrame = new FrameReference("win-match-f0", "frames/win-match-f0.jpg",
                    new ContentBinding(2048, "sha-win-match-f0"), new ObservedSession("sess-match", 1), Observed(1), Observed(1),
                    FrameRepresentation.Observed, 0);
                WindowFact matchWindow = new WindowFact("win-match", null, TriggerClass.BlockingFailure, null, "profile-01",
                    Observed(1), Observed(11), false, Observed(5), ImmutableArray.Create(matchFrame), ImmutableArray.Create<MissingExtent>());
                RecordedEvidence matchWindowRow = new RecordedEvidence(1, EvidenceFactKind.Window, null, matchWindow, null, null, null, null, null, null, null, null);

                FrameReference otherFrame = new FrameReference("win-other-f0", "frames/win-other-f0.jpg",
                    new ContentBinding(2048, "sha-win-other-f0"), new ObservedSession("sess-other", 1), Observed(2), Observed(2),
                    FrameRepresentation.Observed, 0);
                WindowFact otherWindow = new WindowFact("win-other", null, TriggerClass.BlockingFailure, null, "profile-01",
                    Observed(2), Observed(12), false, Observed(6), ImmutableArray.Create(otherFrame), ImmutableArray.Create<MissingExtent>());
                RecordedEvidence otherWindowRow = new RecordedEvidence(2, EvidenceFactKind.Window, null, otherWindow, null, null, null, null, null, null, null, null);

                EvidenceObligation gapObligation = new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null);
                GapFact gap = new GapFact("gap-ctx", "resource", GapKind.Missing, "no interval was sampled", null, null,
                    new MissingExtent(Observed(3), Observed(5), "no samples"), gapObligation, Observed(3));
                RecordedEvidence gapRow = new RecordedEvidence(3, EvidenceFactKind.Gap, null, null, null, null, gap, null, null, null, null, null);

                record.SetEvidenceRows(evidence, stillRow, matchWindowRow, otherWindowRow, gapRow);

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);
                ReviewFilter sessionFilter = new ReviewFilter(0, 0, default(ImmutableArray<ArtifactRole>), false, null, null,
                    default(ImmutableArray<ArtifactAvailability>), default(ImmutableArray<string>),
                    default(ImmutableArray<string>), ImmutableArray.Create("sess-match"));
                ReviewSlice slice = offer.Review.ReadReview(
                    new ReadReviewRequest(binding, sessionFilter, 50, 1 << 20, null, Cut()), CancellationToken.None);

                Assert.Equal(ReviewStatus.Found, slice.Status);
                Assert.Equal(ReviewFault.None, slice.Fault);
                //◆ Exactly two constrained unknowns were excluded and counted: the result with no recorded session
                //◆  and the still whose own frame carries none -- never conflated with the known "sess-other"
                //◆  nonmatch, which is excluded but never counted.
                Assert.Equal(2L, slice.UnknownExcluded);

                Assert.Equal(1, slice.Timeline.Length);
                Assert.Equal("life-match", slice.Timeline[0].Lifecycle.Identity);

                Assert.Equal(1, slice.Index.Length);
                Assert.Equal("win-match-f0", slice.Index[0].Identity);
                Assert.Equal("sess-match", slice.Index[0].RawFrame.Session.SessionId);

                //◆ Gaps and its own derived trigger carry no session dimension at all: the filter leaves this
                //◆  group, and its real category, fully visible as context.
                Assert.Equal(1, slice.Gaps.Length);
                Assert.Equal("gap-ctx", slice.Gaps[0].Identity);
                Assert.Equal(1, slice.Triggers.Length);
                Assert.Equal(TriggerClass.EvidenceDegradation, slice.Triggers[0].Class);
                Assert.Equal(0, slice.Jobs.Length);
            });
        }

        //◆ PID reuse, close/loss context and unassigned diagnostics cannot acquire a fabricated command owner.
        [Fact]
        public void ReadReview_PreservesProcessBirthSessionAndMissingResourceReadings()
        {
            new LocateWaitRoot("review-process-birth").Run(root =>
            {
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-process-birth", "act-01");
                BoxRecordSource record = new BoxRecordSource();
                RecordPrefix commands = new RecordPrefix(binding, RecordStream.Commands, "commands-01", 4096, 2, "chain-c-01");
                RecordPrefix evidence = new RecordPrefix(binding, RecordStream.Evidence, "evidence-01", 4096, 1, "chain-e-01");
                record.SetSource(binding.ExecutionId, root.Physical, commands, evidence);

                DateTimeOffset firstBirth = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
                DateTimeOffset secondBirth = firstBirth.AddMinutes(5);
                //◆ The same OS pid, reused by a later, actually distinguishable process: its own later birth time,
                //◆  not the pid alone, is what keeps the two observations apart.
                const int reusedPid = 4242;

                ParticipantIdentity firstProcess = new ParticipantIdentity(reusedPid, firstBirth, "Chrome");
                LifecycleFact firstBoundary = new LifecycleFact("boundary-1", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                    BoundaryObservationKind.Disconnected, ObservedEffect.Observed, TerminalDeliveryStanding.None, "browser-slot-1",
                    firstProcess, null, Observed(201), Observed(1), null, OwnClosureScope.None, null, null, 1);
                RecordedCommand firstRow = new RecordedCommand(1, CommandFactKind.Lifecycle, null, null, firstBoundary,
                    null, null, null, null, null, null, null);

                ParticipantIdentity secondProcess = new ParticipantIdentity(reusedPid, secondBirth, "Chrome");
                LifecycleFact secondBoundary = new LifecycleFact("boundary-2", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                    BoundaryObservationKind.Disconnected, ObservedEffect.Observed, TerminalDeliveryStanding.None, "browser-slot-2",
                    secondProcess, null, Observed(202), Observed(2), null, OwnClosureScope.None, null, null, 2);
                RecordedCommand secondRow = new RecordedCommand(2, CommandFactKind.Lifecycle, null, null, secondBoundary,
                    null, null, null, null, null, null, null);

                record.SetCommandRows(commands, ActivationRow(binding), firstRow, secondRow);

                //◆ Truly unassigned: no session and no command ever travels with this row.
                UnassignedDiagnostics diagnostics = new UnassignedDiagnostics("diag-1", null, default(ImmutableArray<ResultDiagnostic>),
                    DiagnosticsCollection.Observed, 41L, 6L, 2048L, true, 1, Observed(0));
                RecordedEvidence diagnosticsRow = new RecordedEvidence(0, EvidenceFactKind.SessionDiagnostics, null, null, null, null,
                    null, null, null, null, null, null, diagnostics);

                //◆ A recorded resource-series loss: real provenance (source/kind/reason), not a measured zero.
                EvidenceObligation resourceObligation = new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null);
                GapFact resourceGap = new GapFact("res-gap-1", "resource", GapKind.Missing, "no interval was sampled", null, null,
                    new MissingExtent(Observed(1), Observed(3), "no samples"), resourceObligation, Observed(1));
                RecordedEvidence resourceGapRow = new RecordedEvidence(1, EvidenceFactKind.Gap, null, null, null, null, resourceGap,
                    null, null, null, null, null);

                record.SetEvidenceRows(evidence, diagnosticsRow, resourceGapRow);

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);
                ReviewSlice slice = offer.Review.ReadReview(
                    new ReadReviewRequest(binding, Unconstrained(), 50, 1 << 20, null, Cut()), CancellationToken.None);

                Assert.Equal(ReviewStatus.Found, slice.Status);
                Assert.Equal(ReviewFault.None, slice.Fault);
                Assert.Equal(0L, slice.UnknownExcluded);

                Assert.Equal(3, slice.Timeline.Length);
                Assert.Equal(reusedPid, slice.Timeline[0].Lifecycle.Participant.Pid);
                Assert.Equal(firstBirth, slice.Timeline[0].Lifecycle.Participant.StartTime);
                Assert.Equal(reusedPid, slice.Timeline[1].Lifecycle.Participant.Pid);
                Assert.Equal(secondBirth, slice.Timeline[1].Lifecycle.Participant.StartTime);
                //◆ Reuse is told apart by birth time, never collapsed into one observation.
                Assert.NotEqual(slice.Timeline[0].Lifecycle.Participant.StartTime, slice.Timeline[1].Lifecycle.Participant.StartTime);
                Assert.Null(slice.Timeline[2].Lifecycle);
                Assert.Null(slice.Timeline[2].Command);
                Assert.NotNull(slice.Timeline[2].Diagnostics);
                Assert.Null(slice.Timeline[2].Diagnostics.Session);
                Assert.Equal("diag-1", slice.Timeline[2].Diagnostics.Identity);

                //◆ No boundary loss and no resource gap ever acquires a fabricated command owner.
                Assert.Equal(3, slice.Triggers.Length);
                Assert.Null(slice.Triggers[0].Command);
                Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, slice.Triggers[0].Class);
                Assert.Null(slice.Triggers[1].Command);
                Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, slice.Triggers[1].Class);
                Assert.Null(slice.Triggers[2].Command);
                Assert.Equal(TriggerClass.EvidenceDegradation, slice.Triggers[2].Class);
                Assert.Equal("res-gap-1", slice.Triggers[2].GapIds[0]);

                Assert.Equal(1, slice.Gaps.Length);
                Assert.Equal("res-gap-1", slice.Gaps[0].Identity);
                Assert.Equal("resource", slice.Gaps[0].Source);
                Assert.Equal(GapKind.Missing, slice.Gaps[0].Kind);
                Assert.Equal("no interval was sampled", slice.Gaps[0].Reason);
                Assert.Equal(0, slice.Index.Length);
                Assert.Equal(0, slice.Jobs.Length);
            });
        }

        //◆ Missing readings and partial traversal are not measured zero; held timing retains actual provenance.
        [Fact]
        public void ReadSeries_PreservesClockDomainCoverageAndUnknownSampleCount()
        { throw new System.NotImplementedException(); }

        //◆ Raw frame metadata is visibly unqualified; a failed qualification cannot fall back to raw bytes.
        [Fact]
        public void ReadEvidence_ReturnsOnlyAcceptedQualifiedStillOrMp4Bytes()
        { throw new System.NotImplementedException(); }

        //◆ Changed/truncated/missing bytes fail honestly; full payload allocation is not needed for a small range.
        [Fact]
        public void ReadEvidence_BindsExactSourceDigestOffsetAndRequestedRange()
        { throw new System.NotImplementedException(); }

        //◆ A green overview must not hide supported command failures or irrecoverable/missing required evidence.
        [Fact]
        public void ReadFailureItems_PreservesRequiredItemsAcrossFilteringAndPagination()
        { throw new System.NotImplementedException(); }

    }
}
