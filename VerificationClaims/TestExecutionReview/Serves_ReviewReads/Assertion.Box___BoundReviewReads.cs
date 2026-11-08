//◆ Binds the exact source prefixes and the Timeline/Index/Jobs/Triggers/Gaps facts a real record returns at Box scope.
//◆ Best-known arts: public contract testing; independent field and byte oracles.
//◇ Minimal sufficiency: Chosen pages and exact byte ranges need no bundle catalog or query engine.
using System;
using System.Linq;
using System.Text;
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
                GapFact evidenceGap = new GapFact("gap-0", "resource", EvidenceSourceKind.ResourceSeries,
                    GapKind.Unknown, "no original source loss established",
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
                GapFact gap = new GapFact("gap-1", "capture", EvidenceSourceKind.FailureVideo, GapKind.Missing,
                    "frames were not observed", null, "window-01",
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
                GapFact gap = new GapFact("gap-ctx", "resource", EvidenceSourceKind.ResourceSeries, GapKind.Missing,
                    "no interval was sampled", null, null,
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
                GapFact resourceGap = new GapFact("res-gap-1", "resource", EvidenceSourceKind.ResourceSeries,
                    GapKind.Missing, "no interval was sampled", null, null,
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
        {
            new LocateWaitRoot("review-series").Run(root =>
            {
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-series", "act-01");
                BoxRecordSource record = new BoxRecordSource();
                RecordPrefix commands = new RecordPrefix(binding, RecordStream.Commands, "commands-01", 4096, 0, "chain-c-01");
                RecordPrefix evidence = new RecordPrefix(binding, RecordStream.Evidence, "evidence-01", 4096, 1, "chain-e-01");
                record.SetSource(binding.ExecutionId, root.Physical, commands, evidence);
                record.SetCommandRows(commands, ActivationRow(binding));

                //◆ Two genuinely unknown fields (Disposition.Unavailable), never a measured real zero.
                ResourceSample sample = new ResourceSample("tick-1",
                    new Measured<double>(Disposition.Observed, 42.5),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(2)),
                    new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero),
                    new Measured<long>(Disposition.Observed, 2048L),
                    new Measured<long>(Disposition.Observed, 4096L),
                    new Measured<long>(Disposition.Unavailable, 0L),
                    ImmutableArray<ProcessResources>.Empty, Observed(0));
                RecordedEvidence sampleRow = new RecordedEvidence(0, EvidenceFactKind.ResourceSample, null, null, null,
                    sample, null, null, null, null, null, null);

                EvidenceObligation obligation = new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null);
                GapFact gap = new GapFact("gap-series-1", "resource", EvidenceSourceKind.ResourceSeries,
                    GapKind.Missing, "no interval was sampled", null, null,
                    new MissingExtent(Observed(1), Observed(2), "no samples"), obligation, Observed(1));
                RecordedEvidence gapRow = new RecordedEvidence(1, EvidenceFactKind.Gap, null, null, null, null, gap,
                    null, null, null, null, null);

                record.SetEvidenceRows(evidence, sampleRow, gapRow);

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);
                ReviewSource source = new ReviewSource(commands, evidence, false);

                //◆ A one-item page forces the sample and the gap onto separate pages, independently exercising
                //◆  the series' own continuation.
                SeriesAnswer first = offer.Review.ReadSeries(
                    new ReadSeriesRequest(binding, source, 1, 1 << 20, null, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, first.Status);
                Assert.Equal(ReviewFault.None, first.Fault);
                Assert.Equal(1, first.Samples.Length);
                ResourceSample got = first.Samples[0];
                Assert.Equal("tick-1", got.TickId);
                Assert.Equal(Disposition.Observed, got.CpuPercent.Disposition);
                Assert.Equal(42.5, got.CpuPercent.Value);
                Assert.Equal(Disposition.Observed, got.CpuBusyTime.Disposition);
                Assert.Equal(TimeSpan.FromSeconds(2), got.CpuBusyTime.Value);
                Assert.Equal(Disposition.Unavailable, got.CpuCapacityTime.Disposition);
                Assert.Equal(Disposition.Observed, got.MemoryInUseBytes.Disposition);
                Assert.Equal(2048L, got.MemoryInUseBytes.Value);
                Assert.Equal(Disposition.Observed, got.MemoryAvailableBytes.Disposition);
                Assert.Equal(4096L, got.MemoryAvailableBytes.Value);
                Assert.Equal(Disposition.Unavailable, got.FreeDiskBytes.Disposition);
                Assert.Equal(0, got.Own.Length);
                Assert.Equal("host-monotonic", got.Observed.ClockDomain);
                Assert.True(got.Observed.SourceKnown);
                Assert.Equal(0, first.Gaps.Length);
                Assert.NotNull(first.After);

                SeriesAnswer second = offer.Review.ReadSeries(
                    new ReadSeriesRequest(binding, source, 1, 1 << 20, first.After, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, second.Status);
                Assert.Equal(ReviewFault.None, second.Fault);
                Assert.Equal(0, second.Samples.Length);
                //◆ The missing reading is a recorded Gap, not an absent or zeroed sample.
                Assert.Equal(1, second.Gaps.Length);
                Assert.Equal("gap-series-1", second.Gaps[0].Identity);
                Assert.Equal("resource", second.Gaps[0].Source);
                Assert.Equal(GapKind.Missing, second.Gaps[0].Kind);
                Assert.Null(second.After);
            });
        }

        //◆ Raw frame metadata is visibly unqualified; a failed qualification cannot fall back to raw bytes.
        [Fact]
        public void ReadEvidence_ReturnsOnlyAcceptedQualifiedStillOrMp4Bytes()
        {
            new LocateWaitRoot("review-evidence-qualified").Run(root =>
            {
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-evidence-qualified", "act-01");
                BoxRecordSource record = new BoxRecordSource();
                RecordPrefix commands = new RecordPrefix(binding, RecordStream.Commands, "commands-01", 4096, 0, "chain-c-01");
                RecordPrefix evidence = new RecordPrefix(binding, RecordStream.Evidence, "evidence-01", 4096, 1, "chain-e-01");
                record.SetSource(binding.ExecutionId, root.Physical, commands, evidence);
                record.SetCommandRows(commands, ActivationRow(binding));

                byte[] stillBytes = Encoding.ASCII.GetBytes("qualified-still-bytes");
                ContentBinding stillContent = root.WriteArtifact(binding.ExecutionId, "stills/still-1.jpg", stillBytes);
                QualifiedArtifact stillArtifact = new QualifiedArtifact("still-1", null, null, "image/jpeg",
                    "still-baseline-v1", "stills/still-1.jpg", stillContent, "source-still-1", Observed(0));
                RecordedEvidence stillRow = new RecordedEvidence(0, EvidenceFactKind.QualifiedArtifact, null, null, null,
                    null, null, null, null, stillArtifact, null, null);

                //◆ Accepted, but carrying no admitted qualification rule: a failed qualification, never served as
                //◆  if it were raw bytes.
                QualifiedArtifact unqualifiedArtifact = new QualifiedArtifact("unqualified-1", null, null, "image/jpeg",
                    null, null, null, "source-unqualified-1", Observed(1));
                RecordedEvidence unqualifiedRow = new RecordedEvidence(1, EvidenceFactKind.QualifiedArtifact, null, null,
                    null, null, null, null, null, unqualifiedArtifact, null, null);

                record.SetEvidenceRows(evidence, stillRow, unqualifiedRow);

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);

                //◆ A raw video input frame is never served as qualified evidence, refused before any record or
                //◆  file is even touched.
                ArtifactReference rawInput = new ArtifactReference(binding, ArtifactRole.VideoInput, "frame-1",
                    "image/jpeg", "raw", new ContentBinding(4, "irrelevant-digest"));
                ReviewEvidenceAnswer rawAnswer = offer.Review.ReadEvidence(
                    new ReviewEvidenceRequest(rawInput, 0, 1024, Cut()), CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Unqualified, rawAnswer.Status);
                Assert.Equal(ReviewFault.None, rawAnswer.Fault);
                Assert.True(rawAnswer.Bytes.IsDefaultOrEmpty);

                ArtifactReference stillReference = new ArtifactReference(binding, ArtifactRole.AdmittedStill, "still-1",
                    "image/jpeg", "still-baseline-v1", stillContent);
                ReviewEvidenceAnswer stillAnswer = offer.Review.ReadEvidence(
                    new ReviewEvidenceRequest(stillReference, 0, stillContent.Length, Cut()), CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Read, stillAnswer.Status);
                Assert.Equal(ReviewFault.None, stillAnswer.Fault);
                Assert.Equal(stillBytes.Length, stillAnswer.Bytes.Length);
                Assert.Equal(stillBytes, stillAnswer.Bytes.ToArray());
                Assert.True(stillAnswer.WholeDigestMatched == true);

                ArtifactReference unqualifiedReference = new ArtifactReference(binding, ArtifactRole.AdmittedStill,
                    "unqualified-1", "image/jpeg", null, null);
                ReviewEvidenceAnswer unqualifiedAnswer = offer.Review.ReadEvidence(
                    new ReviewEvidenceRequest(unqualifiedReference, 0, 1024, Cut()), CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Unqualified, unqualifiedAnswer.Status);
                Assert.Equal(ReviewFault.None, unqualifiedAnswer.Fault);
                Assert.True(unqualifiedAnswer.Bytes.IsDefaultOrEmpty);
            });
        }

        //◆ Changed/truncated/missing bytes fail honestly; full payload allocation is not needed for a small range.
        [Fact]
        public void ReadEvidence_BindsExactSourceDigestOffsetAndRequestedRange()
        {
            new LocateWaitRoot("review-evidence-range").Run(root =>
            {
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-evidence-range", "act-01");
                BoxRecordSource record = new BoxRecordSource();
                RecordPrefix commands = new RecordPrefix(binding, RecordStream.Commands, "commands-01", 4096, 0, "chain-c-01");
                RecordPrefix evidence = new RecordPrefix(binding, RecordStream.Evidence, "evidence-01", 4096, 2, "chain-e-01");
                record.SetSource(binding.ExecutionId, root.Physical, commands, evidence);
                record.SetCommandRows(commands, ActivationRow(binding));

                byte[] rangeBytes = Encoding.ASCII.GetBytes("0123456789");
                ContentBinding rangeContent = root.WriteArtifact(binding.ExecutionId, "evidence/range-source.mp4", rangeBytes);
                QualifiedArtifact rangeArtifact = new QualifiedArtifact("range-1", "job-1", null, "video/mp4",
                    "mp4-baseline-v1", "evidence/range-source.mp4", rangeContent, "source-range-1", Observed(0));
                RecordedEvidence rangeRow = new RecordedEvidence(0, EvidenceFactKind.QualifiedArtifact, null, null, null,
                    null, null, null, null, rangeArtifact, null, null);

                //◆ Declared 10 bytes, actually only 4 on disk: a real truncation, not a fabricated one.
                byte[] truncatedBytes = Encoding.ASCII.GetBytes("abcd");
                root.WriteArtifact(binding.ExecutionId, "evidence/range-truncated.mp4", truncatedBytes);
                ContentBinding truncatedDeclared = new ContentBinding(10, new string('a', 64));
                QualifiedArtifact truncatedArtifact = new QualifiedArtifact("range-truncated", "job-2", null, "video/mp4",
                    "mp4-baseline-v1", "evidence/range-truncated.mp4", truncatedDeclared, "source-range-truncated", Observed(1));
                RecordedEvidence truncatedRow = new RecordedEvidence(1, EvidenceFactKind.QualifiedArtifact, null, null,
                    null, null, null, null, null, truncatedArtifact, null, null);

                //◆ Accepted and qualified, but no file was ever written at its own relative path.
                ContentBinding missingDeclared = new ContentBinding(5, new string('b', 64));
                QualifiedArtifact missingArtifact = new QualifiedArtifact("range-missing", "job-3", null, "video/mp4",
                    "mp4-baseline-v1", "evidence/range-missing.mp4", missingDeclared, "source-range-missing", Observed(2));
                RecordedEvidence missingRow = new RecordedEvidence(2, EvidenceFactKind.QualifiedArtifact, null, null,
                    null, null, null, null, null, missingArtifact, null, null);

                record.SetEvidenceRows(evidence, rangeRow, truncatedRow, missingRow);

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);

                //◆ A small requested range: exactly the asked-for bytes, never the whole file allocated to answer
                //◆  a 3-byte question, and no whole-file digest is claimed for a partial read.
                ArtifactReference rangeReference = new ArtifactReference(binding, ArtifactRole.VideoOutput, "range-1",
                    "video/mp4", "mp4-baseline-v1", rangeContent);
                ReviewEvidenceAnswer rangeAnswer = offer.Review.ReadEvidence(
                    new ReviewEvidenceRequest(rangeReference, 2, 3, Cut()), CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Read, rangeAnswer.Status);
                Assert.Equal(ReviewFault.None, rangeAnswer.Fault);
                Assert.Equal(3, rangeAnswer.Bytes.Length);
                Assert.Equal(Encoding.ASCII.GetBytes("234"), rangeAnswer.Bytes.ToArray());
                Assert.Equal(2L, rangeAnswer.Offset);
                Assert.True(rangeAnswer.WholeDigestMatched);

                //◆ A requested content binding this source never accepted for that artifact: refused before any
                //◆  file is opened.
                ArtifactReference wrongDigestReference = new ArtifactReference(binding, ArtifactRole.VideoOutput,
                    "range-1", "video/mp4", "mp4-baseline-v1", new ContentBinding(rangeContent.Length, new string('c', 64)));
                ReviewEvidenceAnswer wrongDigestAnswer = offer.Review.ReadEvidence(
                    new ReviewEvidenceRequest(wrongDigestReference, 0, rangeContent.Length, Cut()), CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Changed, wrongDigestAnswer.Status);
                Assert.Equal(ReviewFault.Changed, wrongDigestAnswer.Fault);
                Assert.True(wrongDigestAnswer.Bytes.IsDefaultOrEmpty);

                //◆ Past the accepted length: refused before any file is opened, never a short or clamped read.
                ReviewEvidenceAnswer offsetAnswer = offer.Review.ReadEvidence(
                    new ReviewEvidenceRequest(rangeReference, 999, 10, Cut()), CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Refused, offsetAnswer.Status);
                Assert.Equal(ReviewFault.Invalid, offsetAnswer.Fault);

                //◆ The file actually changed under the accepted length: honestly Changed, with the real observed
                //◆  length and no invented digest.
                ArtifactReference truncatedReference = new ArtifactReference(binding, ArtifactRole.VideoOutput,
                    "range-truncated", "video/mp4", "mp4-baseline-v1", truncatedDeclared);
                ReviewEvidenceAnswer truncatedAnswer = offer.Review.ReadEvidence(
                    new ReviewEvidenceRequest(truncatedReference, 0, 10, Cut()), CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Changed, truncatedAnswer.Status);
                Assert.Equal(ReviewFault.Changed, truncatedAnswer.Fault);
                Assert.Equal(4L, truncatedAnswer.Content.Length);
                Assert.Null(truncatedAnswer.Content.Sha256);

                //◆ Accepted and qualified, but genuinely absent on disk: Absent, never an invented empty file.
                ArtifactReference missingReference = new ArtifactReference(binding, ArtifactRole.VideoOutput,
                    "range-missing", "video/mp4", "mp4-baseline-v1", missingDeclared);
                ReviewEvidenceAnswer missingAnswer = offer.Review.ReadEvidence(
                    new ReviewEvidenceRequest(missingReference, 0, 5, Cut()), CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Absent, missingAnswer.Status);
                Assert.Equal(ReviewFault.Missing, missingAnswer.Fault);
            });
        }

        //◆ A configured source page that cannot hold one stored fact refuses with Capacity and is never retried
        //◆ wider, and it says so rather than presenting a short answer that would read as complete.
        //◆ RELOCATED from Product scope: this was proved by setting MEGA_REVIEW_SOURCE_PAGE_BYTES=1 on a real
        //◆ review command (ReviewTimeline). That value is not an input any more, and the supported profile makes
        //◆ the condition UNREPRESENTABLE on purpose - it derives the source page FROM the accepted record row
        //◆ maximum, so a page below a legal row cannot be configured, and Stage-ShippingFolders independently
        //◆ refuses a profile where that relation fails. The behaviour is still real at this scope, where the
        //◆ limits are constructed directly, so the law is kept here rather than as a Product case that could
        //◆ only ever pass.
        //◇ The boundary is OpenReview, not ReadReview, and the first version of this case asserted the wrong
        //◇  one. Opening builds the overview by sweeping the same source under the same configured page
        //◇  (SweepSource), so a page that cannot hold one fact is refused before any caller reaches a read.
        //◇  Asserting Found at Open and Capacity at Read would have claimed a route the product does not take.
        [Fact]
        public void OpenReview_RefusesWithCapacity_WhenTheConfiguredSourcePageCannotHoldOneFact()
        {
            new LocateWaitRoot("review-source-page-capacity").Run(root =>
            {
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-source-capacity", "act-01");
                BoxRecordSource record = new BoxRecordSource();
                RecordPrefix commands = new RecordPrefix(binding, RecordStream.Commands, "commands-01", 4096, 2, "chain-c-01");
                RecordPrefix evidence = new RecordPrefix(binding, RecordStream.Evidence, "evidence-01", 4096, 2, "chain-e-01");
                record.SetSource(binding.ExecutionId, root.Physical, commands, evidence);
                record.SetCommandRows(commands, ActivationRow(binding), SucceededResult(binding.ExecutionId, 1, "adm-1"));
                //◆ The declared Evidence prefix needs its own real row, or this faithful substitute correctly
                //◆  refuses the configured-but-unregistered prefix as Unavailable - which is a different
                //◆  refusal from the capacity one under test, and is what this case first hit.
                record.SetEvidenceRows(evidence, GapRow());

                //◆ One byte of source page: below any stored fact, so the whole configured page is what cannot
                //◆  hold one, never the caller's own remaining allowance.
                ReviewReadLimits tooSmall = new ReviewReadLimits(2, 64, 50, 8 * 65536, 16, 1);
                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, tooSmall, TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);

                ReviewAnswer opened = offer.Review.OpenReview(new OpenReviewRequest(binding, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Unavailable, opened.Status);
                Assert.Equal(ReviewFault.Capacity, opened.Fault);
                //◆ It names the refusal and presents no overview: an overview with a Found status would be the
                //◆  silent short read this law exists to prevent.
                Assert.False(string.IsNullOrEmpty(opened.Reason));
                Assert.Null(opened.Overview);
            });
        }

        //◆ One minimal recorded Gap: coherent Evidence metadata for a declared prefix, not a physical-copy byte
        //◆  proof against the declared End.
        private static RecordedEvidence GapRow()
        {
            EvidenceObligation obligation = new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Optional, null);
            //◇ This synthetic row's own origin is genuinely unestablished, as its reason states.
            GapFact gap = new GapFact("gap-0", "resource", null, GapKind.Unknown,
                "no original source loss established", null, null,
                new MissingExtent(Observed(0), Observed(1), "no samples"), obligation, Observed(0));
            return new RecordedEvidence(0, EvidenceFactKind.Gap, null, null, null, null, gap, null, null, null, null, null);
        }

        //◆ RESTORES the original Product law (baf9c6d2:Assertion.Product___ReviewTimeline.cs:641-705,
        //◆ OfflineReview_RowsRefusesExcessFoldMetadataAndResumesWithinConfiguredLimit) including the duty a
        //◆ Commands-row relocation could not discriminate: the fold is charged BEFORE the availability filter
        //◆ decides visibility (ProjectArtifact admits the fold at ReviewRetrieval.cs:675, then Keep applies the
        //◆ filter at :677-688), so hidden metadata still costs bounded work. Eight real artifact facts exist;
        //◆ ProjectArtifact always records ArtifactAvailability.Unknown (also asserted above at line 213), and
        //◆ Unknown() excludes an Unknown item from any non-empty Availability filter before Matches ever runs
        //◆ (Component.Computation___ReviewSelection.cs:52,71) - so a Retained selection shows none of them, by
        //◆ the filter alone, never by a small fold happening to starve the page first.
        //◇ Three legs over the EXACT SAME bound source and the SAME eight registered rows: a wide fold with
        //◇  no filter proves the eight rows really exist; the SAME wide fold WITH the Retained filter proves
        //◇  the filter alone hides them in one page; only then does fold 3 with that filter prove the hidden
        //◇  metadata is still charged - refusing pages establish nothing and the cursor strictly advances, and
        //◇  the course still reaches the same healthy, empty-not-default finish, only after a refusal.
        //◇ OpenReview is NOT a ReadReview precondition - each enters admission independently - and a fold-3
        //◇  overview sweep of this source would itself be Unavailable/Capacity by the identical law, so this
        //◇  case never asserts Open at all.
        [Fact]
        public void ReadReview_ChargesHiddenFilteredArtifactMetadataThenAdvancesANonRepeatingCapacityCursor_WhenTheFoldIsSmallerThanTheSource()
        {
            new LocateWaitRoot("review-hidden-artifact-fold").Run(root =>
            {
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-hidden-fold", "act-01");
                BoxRecordSource record = new BoxRecordSource();
                RecordPrefix commands = new RecordPrefix(binding, RecordStream.Commands, "commands-01", 4096, 0, "chain-c-01");
                RecordPrefix evidence = new RecordPrefix(binding, RecordStream.Evidence, "evidence-01", 4096, 7, "chain-e-01");
                record.SetSource(binding.ExecutionId, root.Physical, commands, evidence);
                //◆ Activation costs no fold entry at all (Project only Admits a timeline/trigger kind, and
                //◆  Activation is neither), so the whole fold budget below is spent on the eight artifacts.
                record.SetCommandRows(commands, ActivationRow(binding));
                record.SetEvidenceRows(evidence,
                    ArtifactRow(0), ArtifactRow(1), ArtifactRow(2), ArtifactRow(3),
                    ArtifactRow(4), ArtifactRow(5), ArtifactRow(6), ArtifactRow(7));

                ReviewFilter retainedOnly = new ReviewFilter(0, 0, default(ImmutableArray<ArtifactRole>), false,
                    null, null, ImmutableArray.Create(ArtifactAvailability.Retained),
                    default(ImmutableArray<string>), default(ImmutableArray<string>), default(ImmutableArray<string>));

                ReviewReadLimits wideFold = new ReviewReadLimits(2, 64, 50, 8 * 65536, 16, 65536);
                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, wideFold, TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);

                //◆ Leg 1: the eight rows genuinely exist. No filter, one wide page.
                ReviewSlice allVisible = offer.Review.ReadReview(new ReadReviewRequest(binding, Unconstrained(),
                    50, 8 * 65536, null, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, allVisible.Status);
                Assert.Equal(ReviewFault.None, allVisible.Fault);
                Assert.Equal(8, allVisible.Index.Length);

                //◆ Leg 2: the SAME eight rows, filtered, in one wide page: the filter alone hides every one of
                //◆  them, not a small fold forcing a short page.
                ReviewSlice filteredWide = offer.Review.ReadReview(new ReadReviewRequest(binding, retainedOnly,
                    50, 8 * 65536, null, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, filteredWide.Status);
                Assert.Equal(ReviewFault.None, filteredWide.Fault);
                Assert.False(filteredWide.Index.IsDefault);
                Assert.Empty(filteredWide.Index);

                //◆ Leg 3: the fold-charged, filtered course over the EXACT same bound source and rows, on its
                //◆  own Box so legs 1-2's completed reads leave no state behind.
                ReviewReadLimits smallFold = new ReviewReadLimits(2, 3, 50, 8 * 65536, 16, 65536);
                ReviewReadsOffer smallOffer = ReviewReadsBox.Create(root.Physical, record, smallFold, TimeProvider.System);
                root.RegisterRetirements(smallOffer.Retirements);

                var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
                string after = null;
                bool refusedAtLeastOnce = false;
                for (int page = 0; page < 8; page++)
                {
                    ReviewSlice slice = smallOffer.Review.ReadReview(new ReadReviewRequest(binding, retainedOnly,
                        50, 8 * 65536, after, Cut()), CancellationToken.None);
                    if (slice.Status == ReviewStatus.Found)
                    {
                        Assert.True(refusedAtLeastOnce, "reached Found without any prior capacity refusal");
                        Assert.Equal(ReviewFault.None, slice.Fault);
                        Assert.Null(slice.After);
                        //◆ Established-but-empty, never unestablished: a real, observed, nothing-visible
                        //◆  answer, not the absence a refusing page leaves.
                        Assert.False(slice.Index.IsDefault);
                        Assert.Empty(slice.Index);
                        return;
                    }
                    Assert.Equal(ReviewStatus.Unavailable, slice.Status);
                    Assert.Equal(ReviewFault.Capacity, slice.Fault);
                    //◆ Nothing established: a refusing page returns no usable partial rows at all, hidden or not.
                    Assert.True(slice.Index.IsDefault, "a refusing page must establish nothing");
                    Assert.False(string.IsNullOrEmpty(slice.After));
                    Assert.True(seen.Add(slice.After), "the capacity cursor did not advance");
                    after = slice.After;
                    refusedAtLeastOnce = true;
                }
                Assert.True(false, "the finite folded selection did not finish");
            });
        }

        //◆ One hidden artifact fact: Retained-availability-excluded (ProjectArtifact always records Unknown),
        //◆  real enough to cost a fold entry and to appear in an unfiltered read.
        private static RecordedEvidence ArtifactRow(long sequence)
        {
            string id = "art-hidden-" + sequence;
            QualifiedArtifact artifact = new QualifiedArtifact(id, null, null, "image/jpeg", "jpeg-baseline-v1",
                "stills/" + id + ".jpg", new ContentBinding(512, "sha-" + id), "source-" + id, Observed(sequence));
            return new RecordedEvidence(sequence, EvidenceFactKind.QualifiedArtifact, null, null, null, null,
                null, null, null, artifact, null, null);
        }

        //◆ A green overview must not hide supported command failures or irrecoverable/missing required evidence.
        [Fact]
        public void ReadFailureItems_PreservesRequiredItemsAcrossFilteringAndPagination()
        {
            new LocateWaitRoot("review-failure-items").Run(root =>
            {
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-failure-items", "act-01");
                BoxRecordSource record = new BoxRecordSource();
                RecordPrefix commands = new RecordPrefix(binding, RecordStream.Commands, "commands-01", 4096, 2, "chain-c-01");
                RecordPrefix evidence = new RecordPrefix(binding, RecordStream.Evidence, "evidence-01", 4096, 2, "chain-e-01");
                record.SetSource(binding.ExecutionId, root.Physical, commands, evidence);

                CommandReference failedRef = new CommandReference(binding.ExecutionId, "adm-1", 1);
                CommandAdmission failedAdmission = new CommandAdmission(failedRef, null, EffectiveClassification.Blocking, Observed(1), 1);
                RecordedCommand failedRow = new RecordedCommand(1, CommandFactKind.Result, null,
                    new CommandFact(failedAdmission, CommandStage.Completed, null,
                        new ObjectiveResult(ObjectiveResultKind.Failed, null), UncertaintyKind.None, null,
                        ContinuationKind.Stop, 0, 1),
                    null, null, null, null, null, null, null, null);
                //◆ A healthy conclusion: a negative control that must never itself read as a failure item.
                RecordedCommand succeededRow = SucceededResult(binding.ExecutionId, 2, "adm-2");

                record.SetCommandRows(commands, ActivationRow(binding), failedRow, succeededRow);

                JobProgress progress = new JobProgress("job-1", "attempt-01", JobStanding.Irrecoverable, null, null,
                    "recorded standing", null, Observed(100));
                RecordedEvidence progressRow = new RecordedEvidence(0, EvidenceFactKind.JobProgress, null, null, null,
                    null, null, null, progress, null, null, null);

                EvidenceObligation requiredObligation = new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null);
                GapFact requiredGap = new GapFact("gap-required", "resource", EvidenceSourceKind.ResourceSeries,
                    GapKind.Missing, "no interval was sampled",
                    null, null, new MissingExtent(Observed(1), Observed(2), "no samples"), requiredObligation, Observed(1));
                RecordedEvidence requiredGapRow = new RecordedEvidence(1, EvidenceFactKind.Gap, null, null, null, null,
                    requiredGap, null, null, null, null, null);

                //◆ Optional, not required: a negative control that must never itself read as a failure item.
                EvidenceObligation optionalObligation = new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.BlockingFailure);
                GapFact optionalGap = new GapFact("gap-optional", "capture", EvidenceSourceKind.FailureVideo,
                    GapKind.Missing, "optional footage not observed",
                    null, null, new MissingExtent(Observed(2), Observed(3), "no frames"), optionalObligation, Observed(2));
                RecordedEvidence optionalGapRow = new RecordedEvidence(2, EvidenceFactKind.Gap, null, null, null, null,
                    optionalGap, null, null, null, null, null);

                record.SetEvidenceRows(evidence, progressRow, requiredGapRow, optionalGapRow);

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);
                ReviewSource source = new ReviewSource(commands, evidence, false);

                //◆ Three real failures (a command failure, an irrecoverable job and a required-evidence gap) over
                //◆  a two-item page: none dropped across the pages, and the two negative controls (the healthy
                //◆  result and the optional gap) never appear.
                ReviewFailureItemsPage first = offer.Review.ReadFailureItems(
                    new ReadReviewFailureItemsRequest(binding, source, 2, 1 << 20, null, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, first.Status);
                Assert.Equal(ReviewFault.None, first.Fault);
                Assert.Equal(2, first.Items.Length);
                Assert.Equal(3L, first.Total);
                Assert.Equal("command-failed", first.Items[0].Kind);
                Assert.Equal("adm-1", first.Items[0].Command.AdmissionId);
                Assert.Equal("job-irrecoverable", first.Items[1].Kind);
                Assert.Equal("recorded standing", first.Items[1].Reason);
                Assert.NotNull(first.After);

                ReviewFailureItemsPage second = offer.Review.ReadFailureItems(
                    new ReadReviewFailureItemsRequest(binding, source, 2, 1 << 20, first.After, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, second.Status);
                Assert.Equal(ReviewFault.None, second.Fault);
                Assert.Equal(1, second.Items.Length);
                Assert.Equal(3L, second.Total);
                Assert.Equal("required-evidence-gap", second.Items[0].Kind);
                Assert.Equal("no interval was sampled", second.Items[0].Reason);
                Assert.Null(second.After);
            });
        }

    }
}
