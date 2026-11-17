//◆ Scope: Checks review bounds, continuation, reader custody and native payload admission and verification.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    public sealed class ReviewReadAdmissionTest
    {
        private const long FactBytes = 256;
        private const int FrozenSoftFailureMaximum = 2;

        //◆ Scope:        Count source asks and enforce the configured metadata limit even when the returned page is
        //◆               small.
        [Fact]
        public void ReadReview_AdmitsHealthyFoldAndRefusesAggregateMetadataBeyondConfiguredProfile()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));

            //◆ Invariant:    Activation contributes no timeline entry. Two actual source gaps each yield a derived
            //◆               trigger.
            CountedRecordSource healthySource = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 4096, 5), ReviewFacts.Evidence(binding, 2048, 3),
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                    ReviewFacts.Result(1, "adm-1"), ReviewFacts.Result(2, "adm-2"), ReviewFacts.Result(3, "adm-3"),
                    ReviewFacts.Result(4, "adm-4"), ReviewFacts.Result(5, "adm-5")),
                ImmutableArray.Create(ReviewFacts.Gap(0, "gap-0"), ReviewFacts.Artifact(1, "art-1", "job-1"),
                    ReviewFacts.Gap(2, "gap-2"), ReviewFacts.Artifact(3, "art-3", null)),
                FactBytes);
            IReviewRead healthyRead;
            IReviewRetirement healthyRetirement;
            //◆ Scope:        Use the real composition with a controlled Record source. The payload mechanism is wired,
            //◆               but rows is a metadata-only read.
            UnitFactory.Create(ReviewFacts.Root(), healthySource, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(2, 64, 20, 65536, 2, 1024), TimeProvider.System, out healthyRead, out healthyRetirement);

            ReviewFilter unconstrained = ReviewFacts.Unconstrained();
            ReviewSlice healthy = healthyRead.ReadReview(
                new ReadReviewRequest(binding, unconstrained, 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, healthy.Status);
            Assert.Equal(ReviewFault.None, healthy.Fault);
            Assert.Null(healthy.After);
            Assert.Null(healthy.Reason);
            Assert.Equal(5, healthy.Timeline.Length);
            Assert.Equal(1L, healthy.Timeline[0].Position);
            Assert.Equal("adm-1", healthy.Timeline[0].Command.Admission.Reference.AdmissionId);
            Assert.Equal(3L, healthy.Timeline[2].Position);
            Assert.Equal(2, healthy.Gaps.Length);
            Assert.Equal("gap-0", healthy.Gaps[0].Identity);
            Assert.Equal("gap-2", healthy.Gaps[1].Identity);
            //◆ Invariant:    JobId distinguishes video from still. Recorded metadata leaves physical availability
            //◆               unknown.
            Assert.Equal(2, healthy.Index.Length);
            Assert.Equal(ArtifactRole.VideoOutput, healthy.Index[0].Role);
            Assert.Equal(ArtifactRole.AdmittedStill, healthy.Index[1].Role);
            Assert.Equal(ArtifactAvailability.Unknown, healthy.Index[0].Availability);
            Assert.Equal("sha-art-1", healthy.Index[0].Artifact.Content.Sha256);
            Assert.Equal(0, healthy.Jobs.Length);
            Assert.Equal(2, healthy.Triggers.Length);
            Assert.Equal("E:0", healthy.Triggers[0].Identity);
            Assert.Equal("E:2", healthy.Triggers[1].Identity);
            Assert.Equal(TriggerClass.EvidenceDegradation, healthy.Triggers[0].Class);
            Assert.Equal("gap-0", healthy.Triggers[0].GapIds[0]);
            Assert.Equal("window-01", healthy.Triggers[0].WindowIds[0]);
            Assert.Equal(0L, healthy.UnknownExcluded);
            Assert.Equal("commands-source-01", healthy.Source.Commands.SourceId);
            Assert.Equal("chain-commands-é", healthy.Source.Commands.ChainDigest);
            Assert.Equal("evidence-source-01", healthy.Source.Evidence.SourceId);
            Assert.False(healthy.Source.Final);
            Assert.Same(unconstrained, healthy.Applied);

            Assert.False(healthySource.Stacked);
            Assert.Equal(1, healthySource.CommandOpens);
            Assert.Equal(1, healthySource.EvidenceOpens);
            Assert.Equal(2, healthySource.Closes);
            Assert.Equal(1, healthySource.SourceReads);
            Assert.True(healthySource.LargestFactsAsked <= 2);
            Assert.True(healthySource.LargestBytesAsked <= 1024);
            Assert.True(healthySource.TotalBytesAsked <= 65536);

            //◆ Invariant:    A Retained filter excludes artifacts whose availability is unknown only after they count
            //◆               against the fold.
            CountedRecordSource foldSource = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 512, 3), ReviewFacts.Evidence(binding, 8192, 7),
                ImmutableArray.Create(ReviewFacts.Activation(0), ReviewFacts.Activation(1),
                    ReviewFacts.Activation(2), ReviewFacts.Activation(3)),
                ImmutableArray.Create(ReviewFacts.Artifact(0, "art-0", "job-0"), ReviewFacts.Artifact(1, "art-1", "job-1"),
                    ReviewFacts.Artifact(2, "art-2", "job-2"), ReviewFacts.Artifact(3, "art-3", "job-3"),
                    ReviewFacts.Artifact(4, "art-4", "job-4"), ReviewFacts.Artifact(5, "art-5", "job-5"),
                    ReviewFacts.Artifact(6, "art-6", "job-6"), ReviewFacts.Artifact(7, "art-7", "job-7")),
                FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), foldSource, new UnconsultedAssessments(),
                new UnconsultedAssessments(), new ReviewReadLimits(1, 3, 2, 65536, 4, 1024), TimeProvider.System,
                out IReviewRead boundedRead, out IReviewRetirement boundedRetirement);

            ReviewFilter retainedOnly = ReviewFacts.RetainedOnly();
            ReviewSlice refused = boundedRead.ReadReview(
                new ReadReviewRequest(binding, retainedOnly, 2, 65536, null, cut), CancellationToken.None);

            //◆ BoundInference:
            //◆   From:       Unavailable with Capacity.
            //◆   Warrants:   No partial rows are usable, even when the excluded output would have been empty.
            Assert.Equal(ReviewStatus.Unavailable, refused.Status);
            Assert.Equal(ReviewFault.Capacity, refused.Fault);
            Assert.True(refused.Index.IsDefault);
            Assert.True(refused.Timeline.IsDefault);
            Assert.True(refused.Jobs.IsDefault);
            Assert.True(refused.Triggers.IsDefault);
            Assert.True(refused.Gaps.IsDefault);
            Assert.Equal(0L, refused.UnknownExcluded);
            Assert.NotNull(refused.After);
            Assert.Equal(2, foldSource.Closes);
            Assert.False(foldSource.Stacked);

            ReviewSlice second = boundedRead.ReadReview(
                new ReadReviewRequest(binding, retainedOnly, 2, 65536, refused.After, cut), CancellationToken.None);
            Assert.NotEqual(refused.After, second.After);
            string token = second.After;
            int steps = 0;
            while (token != null && steps < 16)
            {
                ReviewSlice step = boundedRead.ReadReview(
                    new ReadReviewRequest(binding, retainedOnly, 2, 65536, token, cut), CancellationToken.None);
                Assert.NotEqual(token, step.After);
                token = step.After;
                steps++;
            }
            Assert.Null(token);

            ReviewSlice followUp = boundedRead.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.Unconstrained(), 2, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, followUp.Status);
            Assert.Equal(2, followUp.Index.Length);
            Assert.Equal("art-0", followUp.Index[0].Identity);
            Assert.Equal("art-1", followUp.Index[1].Identity);
            Assert.NotNull(followUp.After);
            Assert.False(foldSource.Stacked);
        }

        //◆ Scope:        Exercise each trigger class with independent result, lifecycle, gap and job controls. Include
        //◆               a derived shortage that yields no trigger.
        [Fact]
        public void ReadReview_DerivesEachTriggerClassFromItsQualifyingRecordedSourceRowOnly()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            CountedRecordSource source = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 65536, 12), ReviewFacts.Evidence(binding, 65536, 7),
                ImmutableArray.Create(
                    ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                    ReviewFacts.FailedResult(1, "adm-1", EffectiveClassification.Blocking, 0, true),
                    ReviewFacts.FailedResult(2, "adm-2", EffectiveClassification.ContinuationPermitted, FrozenSoftFailureMaximum, true),
                    ReviewFacts.FailedResult(3, "adm-3", EffectiveClassification.ContinuationPermitted, FrozenSoftFailureMaximum + 1, true),
                    ReviewFacts.FailedResult(4, "adm-4", EffectiveClassification.Neutral, 1, true),
                    ReviewFacts.SucceededResult(5, "adm-5", EffectiveClassification.Blocking),
                    ReviewFacts.FailedResult(6, "adm-6", EffectiveClassification.Blocking, 0, false),
                    ReviewFacts.Lifecycle(7, "lc-7", LifecycleFactKind.Deadline, BoundaryKind.None, BoundaryObservationKind.None, OwnClosureScope.None),
                    ReviewFacts.Lifecycle(8, "lc-8", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Disconnected, OwnClosureScope.None),
                    ReviewFacts.Lifecycle(9, "lc-9", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Disconnected, OwnClosureScope.Execution),
                    ReviewFacts.Lifecycle(10, "lc-10", LifecycleFactKind.BoundaryObservation, BoundaryKind.Encoder, BoundaryObservationKind.ProcessExitObserved, OwnClosureScope.None),
                    ReviewFacts.Lifecycle(11, "lc-11", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Ambiguous, OwnClosureScope.None),
                    ReviewFacts.Lifecycle(12, "lc-12", LifecycleFactKind.Cleanup, BoundaryKind.None, BoundaryObservationKind.None, OwnClosureScope.None)),
                ImmutableArray.Create(
                    ReviewFacts.Gap(0, "gap-0", GapKind.Missing),
                    ReviewFacts.Gap(1, "gap-1", GapKind.Withdrawn),
                    ReviewFacts.Gap(2, "gap-2", GapKind.Unknown),
                    ReviewFacts.Gap(3, "gap-3", GapKind.Truncated),
                    ReviewFacts.Gap(4, "gap-4", GapKind.Unavailable),
                    ReviewFacts.Progress(5, "job-5", JobStanding.Irrecoverable),
                    ReviewFacts.Progress(6, "job-6", JobStanding.Processing),
                    ReviewFacts.WindowWithShortage(7, "win-7", 1)),
                FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 128, 64, 262144, 8, 8192), TimeProvider.System, out IReviewRead read,
                out IReviewRetirement retirement);

            ReviewSlice slice = read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.Unconstrained(), 64, 262144, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, slice.Status);
            Assert.Null(slice.Reason);
            Assert.Null(slice.After);
            Assert.Equal(12, slice.Timeline.Length);
            Assert.Equal(5, slice.Gaps.Length);
            Assert.Equal(2, slice.Jobs.Length);
            Assert.Equal(1, slice.Index.Length);

            Assert.Equal(10, slice.Triggers.Length);
            Assert.Equal(new List<string> { "C:1", "C:2", "C:3", "C:6", "C:7", "C:8", "E:0", "E:3", "E:4", "E:5" },
                Identities(slice.Triggers));
            Assert.Equal(TriggerClass.BlockingFailure, slice.Triggers[0].Class);
            //◆ Invariant:    A count equal to the frozen maximum remains within the allowance.
            Assert.Equal(TriggerClass.ContinuedFailure, slice.Triggers[1].Class);
            Assert.Equal(TriggerClass.ContinuationThreshold, slice.Triggers[2].Class);
            Assert.Equal(TriggerClass.ExecutionTimeout, slice.Triggers[4].Class);
            Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, slice.Triggers[5].Class);
            Assert.Equal(TriggerClass.EvidenceDegradation, slice.Triggers[6].Class);
            Assert.Equal(TriggerClass.EvidenceDegradation, slice.Triggers[9].Class);

            Assert.Equal("adm-1", slice.Triggers[0].Command.AdmissionId);
            Assert.Equal(1L + ReviewFacts.ObservationOffset, slice.Triggers[0].Observed.SourceTick);
            Assert.Null(slice.Triggers[3].Observed);
            Assert.Equal("lc-7", slice.Triggers[4].LifecycleIdentity);
            Assert.Equal(7L + ReviewFacts.LifecycleOffset, slice.Triggers[4].Observed.SourceTick);
            Assert.Equal("lc-8", slice.Triggers[5].LifecycleIdentity);
            Assert.Equal("gap-0", slice.Triggers[6].GapIds[0]);
            Assert.Equal("window-01", slice.Triggers[6].WindowIds[0]);
            Assert.Equal("job-5", slice.Triggers[9].JobIds[0]);
            Assert.Null(slice.Triggers[9].Command);
            Assert.True(slice.Triggers[0].WindowIds.IsDefault);
            Assert.True(slice.Triggers[5].GapIds.IsDefault);

            ReviewSlice selected = read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.TriggersNamed("C:3"), 64, 262144, null, cut), CancellationToken.None);
            Assert.Equal(1, selected.Triggers.Length);
            Assert.Equal("C:3", selected.Triggers[0].Identity);
        }

        //◆ Scope:        Withhold the frozen allowance while keeping a blocking failure as the positive trigger
        //◆               control.
        [Fact]
        public void ReadReview_LeavesAContinuationPermittedFailureUnclassifiedWithNoRecordedFrozenMaximum()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            CountedRecordSource source = new CountedRecordSource(
                ReviewFacts.Commands(binding, 4096, 1), ReviewFacts.Evidence(binding, 2048, 0),
                ImmutableArray.Create(
                    ReviewFacts.FailedResult(0, "adm-0", EffectiveClassification.ContinuationPermitted, 1, true),
                    ReviewFacts.FailedResult(1, "adm-1", EffectiveClassification.Blocking, 0, true)),
                ImmutableArray.Create(ReviewFacts.Gap(0, "gap-0")),
                FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 0, -1);
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 20, 65536, 4, 1024), TimeProvider.System, out IReviewRead read,
                out IReviewRetirement retirement);

            ReviewSlice slice = read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.Unconstrained(), 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Partial, slice.Status);
            Assert.Equal(ReviewFault.Incomplete, slice.Fault);
            Assert.Equal(2, slice.Timeline.Length);
            Assert.Contains("frozen soft-failure maximum", slice.Reason);
            Assert.Equal(1, slice.Triggers.Length);
            Assert.Equal("C:1", slice.Triggers[0].Identity);
            Assert.Equal(TriggerClass.BlockingFailure, slice.Triggers[0].Class);
            Assert.True(slice.Gaps.IsDefault);
            Assert.Equal(0, source.EvidenceOpens);
        }

        //◆ Scope:        Feed back exact cursors over noncontiguous sequences in both streams, a split window and a
        //◆               two-item gap. Check identity, order and termination.
        [Fact]
        public void ReadReview_PagesEveryRowOnceThroughFedBackContinuationsAcrossBothStreamsAndAWideWindow()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            CountedRecordSource source = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 4096, 9), ReviewFacts.Evidence(binding, 8192, 11),
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                    ReviewFacts.Result(4, "adm-4"), ReviewFacts.Result(9, "adm-9")),
                ImmutableArray.Create(ReviewFacts.Gap(2, "gap-2"), ReviewFacts.Window(5, "win-5", 7),
                    ReviewFacts.Artifact(11, "art-11", "job-11")),
                FactBytes);
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 4, 2, 65536, 2, 1024), TimeProvider.System, out read, out retirement);

            List<string> collected = Course(read, binding, ReviewFacts.Unconstrained(), 2, 65536, cut);

            Assert.Equal(12, collected.Count);
            Assert.Equal(new List<string> { "adm-4", "adm-9" }, Only(collected, "T:"));
            Assert.Equal(new List<string> { "gap-2" }, Only(collected, "G:"));
            Assert.Equal(new List<string> { "E:2" }, Only(collected, "X:"));
            List<string> frames = new List<string>();
            for (int ordinal = 0; ordinal < 7; ordinal++) frames.Add(ReviewFacts.FrameIdentity("win-5", ordinal));
            frames.Add("art-11");
            Assert.Equal(frames, Only(collected, "I:"));
            Assert.False(source.Stacked);
            Assert.Equal(source.CommandOpens + source.EvidenceOpens, source.Closes);

            //◆ Invariant:    A large supported window must continue at the exact next frame under a two-item page.
            CountedRecordSource wide = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 512, 0), ReviewFacts.Evidence(binding, 1048576, 0),
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum)),
                ImmutableArray.Create(ReviewFacts.Window(0, "win-big", ReviewFacts.MaximumFramesPerWindow)),
                FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), wide, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 4, 2, 65536, 2, 1024), TimeProvider.System, out IReviewRead wideRead,
                out IReviewRetirement wideRetirement);

            ReviewFilter filter = ReviewFacts.Unconstrained();
            ReviewSlice first = wideRead.ReadReview(
                new ReadReviewRequest(binding, filter, 2, 65536, null, cut), CancellationToken.None);
            Assert.Equal(2, first.Index.Length);
            Assert.Equal(ReviewFacts.FrameIdentity("win-big", 0), first.Index[0].Identity);
            Assert.Equal(ReviewFacts.FrameIdentity("win-big", 1), first.Index[1].Identity);
            Assert.NotNull(first.After);

            ReviewSlice next = wideRead.ReadReview(
                new ReadReviewRequest(binding, filter, 2, 65536, first.After, cut), CancellationToken.None);
            Assert.Equal(2, next.Index.Length);
            Assert.Equal(ReviewFacts.FrameIdentity("win-big", 2), next.Index[0].Identity);
            Assert.Equal(ReviewFacts.FrameIdentity("win-big", 3), next.Index[1].Identity);
            Assert.NotEqual(first.After, next.After);
        }

        //◆ Scope:        Expire a source page after progress and resume under a fresh cut. The Commands replay supplies
        //◆               the same Activation and frozen allowance.
        [Fact]
        public void ReadReview_RetainsTheResumePositionWhenABoundSourcePageEndsOnItsCut()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            CountedRecordSource source = new CountedRecordSource(
                ReviewFacts.Commands(binding, 4096, 3), ReviewFacts.Evidence(binding, 2048, 0),
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                    ReviewFacts.Result(1, "adm-1"),
                    ReviewFacts.FailedResult(2, "adm-2", EffectiveClassification.ContinuationPermitted, 1, true),
                    ReviewFacts.Result(3, "adm-3")),
                ImmutableArray.Create(ReviewFacts.Gap(0, "gap-0")),
                FactBytes, 0, RecordReadStatus.Read, RecordFault.None, true, 1, -1);
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 20, 65536, 2, 1024), TimeProvider.System, out IReviewRead read,
                out IReviewRetirement retirement);

            ReviewFilter filter = ReviewFacts.Unconstrained();
            ReviewSlice expired = read.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Expired, expired.Status);
            Assert.Equal(1, expired.Timeline.Length);
            Assert.Equal("adm-1", expired.Timeline[0].Command.Admission.Reference.AdmissionId);
            Assert.NotNull(expired.After);

            ReviewSlice retry = read.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, expired.After, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, retry.Status);
            Assert.Null(retry.After);
            Assert.Equal(2, retry.Timeline.Length);
            Assert.Equal("adm-2", retry.Timeline[0].Command.Admission.Reference.AdmissionId);
            Assert.Equal("adm-3", retry.Timeline[1].Command.Admission.Reference.AdmissionId);
            Assert.Equal(1, retry.Gaps.Length);
            Assert.Equal(2, retry.Triggers.Length);
            Assert.Equal("C:2", retry.Triggers[0].Identity);
            Assert.Equal(TriggerClass.ContinuedFailure, retry.Triggers[0].Class);
            Assert.Equal("E:0", retry.Triggers[1].Identity);
        }

        //◆ Scope:        Start with an issued advancing cursor and vary its source, filter or malformed position shape
        //◆               independently.
        [Fact]
        public void ReadReview_RefusesAContinuationNamingAnotherSourceFilterOrShape()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 4096, 3);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 2048, 1);
            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                ReviewFacts.Activation(0, FrozenSoftFailureMaximum), ReviewFacts.Result(1, "adm-1"),
                ReviewFacts.Result(2, "adm-2"), ReviewFacts.Result(3, "adm-3"));
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(
                ReviewFacts.Artifact(0, "art-0", "job-0"), ReviewFacts.Artifact(1, "art-1", null));
            ReviewFilter filter = ReviewFacts.Unconstrained();

            UnitFactory.Create(ReviewFacts.Root(), CountedRecordSource.Healthy(commands, evidence, commandFacts,
                evidenceFacts, FactBytes), new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 2, 65536, 2, 1024), TimeProvider.System, out IReviewRead read,
                out IReviewRetirement retirement);
            ReviewSlice page = read.ReadReview(
                new ReadReviewRequest(binding, filter, 2, 65536, null, cut), CancellationToken.None);
            Assert.NotNull(page.After);

            ReviewSlice accepted = read.ReadReview(
                new ReadReviewRequest(binding, filter, 2, 65536, page.After, cut), CancellationToken.None);
            Assert.NotEqual(ReviewStatus.Unavailable, accepted.Status);
            Assert.Equal("adm-3", accepted.Timeline[0].Command.Admission.Reference.AdmissionId);

            Refused(read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.VideoOutputOnly(), 2, 65536, page.After, cut), CancellationToken.None));

            UnitFactory.Create(ReviewFacts.Root(), CountedRecordSource.Healthy(ReviewFacts.WithOtherDigest(commands),
                evidence, commandFacts, evidenceFacts, FactBytes), new UnconsultedAssessments(),
                new UnconsultedAssessments(), new ReviewReadLimits(1, 64, 2, 65536, 2, 1024), TimeProvider.System,
                out IReviewRead changedRead, out IReviewRetirement changedRetirement);
            Refused(changedRead.ReadReview(
                new ReadReviewRequest(binding, filter, 2, 65536, page.After, cut), CancellationToken.None));

            Refused(read.ReadReview(new ReadReviewRequest(binding, filter, 2, 65536, page.After + "|9", cut), CancellationToken.None));
            Refused(read.ReadReview(new ReadReviewRequest(binding, filter, 2, 65536, page.After + "x", cut), CancellationToken.None));
            Refused(read.ReadReview(new ReadReviewRequest(binding, filter, 2, 65536,
                page.After.Substring(0, page.After.LastIndexOf('|')), cut), CancellationToken.None));
            Refused(read.ReadReview(new ReadReviewRequest(binding, filter, 2, 65536, "not-a-continuation", cut), CancellationToken.None));
        }

        //◆ Invariant:    Damage next to usable Commands leaves those rows intact and makes unread Evidence unknown,
        //◆               whether or not the damaged answer still carries an Evidence prefix. Only a complete answer
        //◆               with no prefix establishes the Evidence groups as empty.
        [Fact]
        public void ReadReview_KeepsUsableCommandsAndLeavesUnreadEvidenceUnknownOnADamagedSource()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 4096, 2);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 2048, 0);
            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                ReviewFacts.Result(1, "adm-1"), ReviewFacts.Result(2, "adm-2"));
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(ReviewFacts.Artifact(0, "art-0", "job-0"));
            ReviewFilter filter = ReviewFacts.Unconstrained();
            ReviewReadLimits limits = new ReviewReadLimits(1, 64, 20, 65536, 4, 1024);

            CountedRecordSource damaged = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 0, -1);
            UnitFactory.Create(ReviewFacts.Root(), damaged, new UnconsultedAssessments(), new UnconsultedAssessments(),
                limits, TimeProvider.System, out IReviewRead damagedRead, out IReviewRetirement damagedRetirement);
            ReviewSlice tail = damagedRead.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Partial, tail.Status);
            Assert.Equal(ReviewFault.Incomplete, tail.Fault);
            Assert.Equal(2, tail.Timeline.Length);
            Assert.True(tail.Index.IsDefault);
            Assert.True(tail.Jobs.IsDefault);
            Assert.True(tail.Gaps.IsDefault);
            Assert.Equal(0, tail.Triggers.Length);
            Assert.Contains("Evidence", tail.Reason);
            Assert.Equal(0, damaged.EvidenceOpens);
            Assert.Equal(1, damaged.Closes);

            //◆ Invariant:    A failed Evidence open that returns a handle still owes its retirement.
            CountedRecordSource unavailable = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.None, false, 0, -1);
            UnitFactory.Create(ReviewFacts.Root(), unavailable, new UnconsultedAssessments(),
                new UnconsultedAssessments(), limits, TimeProvider.System, out IReviewRead unavailableRead,
                out IReviewRetirement unavailableRetirement);
            ReviewSlice lost = unavailableRead.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Partial, lost.Status);
            Assert.Equal(2, lost.Timeline.Length);
            Assert.True(lost.Index.IsDefault);
            Assert.Equal(1, unavailable.EvidenceOpens);
            Assert.Equal(2, unavailable.Closes);

            ReviewSlice again = unavailableRead.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Partial, again.Status);
            Assert.Equal(2, again.Timeline.Length);
            Assert.Equal("adm-1", again.Timeline[0].Command.Admission.Reference.AdmissionId);
            Assert.Equal(2, unavailable.CommandOpens);
            Assert.False(unavailable.Stacked);

            //◆ Invariant:    A damaged answer carrying no Evidence prefix leaves those groups uninitialised. A null
            //◆               prefix beside damage is not recorded absence, and the rows read never opened Evidence.
            CountedRecordSource tornPair = new CountedRecordSource(commands, null, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 0, -1);
            UnitFactory.Create(ReviewFacts.Root(), tornPair, new UnconsultedAssessments(),
                new UnconsultedAssessments(), limits, TimeProvider.System, out IReviewRead tornRead,
                out IReviewRetirement tornRetirement);
            ReviewSlice torn = tornRead.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Partial, torn.Status);
            Assert.Equal(ReviewFault.Incomplete, torn.Fault);
            Assert.Equal(2, torn.Timeline.Length);
            Assert.True(torn.Index.IsDefault);
            Assert.True(torn.Jobs.IsDefault);
            Assert.True(torn.Gaps.IsDefault);
            Assert.Contains("Evidence", torn.Reason, StringComparison.Ordinal);
            Assert.Contains("Incomplete", torn.Reason, StringComparison.Ordinal);
            Assert.Equal(0, tornPair.EvidenceOpens);

            //◆ Invariant:    Only a complete answer with no Evidence prefix establishes those groups as empty. That
            //◆               is the Read and Missing pair a never-written stream returns.
            CountedRecordSource unwritten = new CountedRecordSource(commands, null, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.Missing, true, 0, -1);
            UnitFactory.Create(ReviewFacts.Root(), unwritten, new UnconsultedAssessments(),
                new UnconsultedAssessments(), limits, TimeProvider.System, out IReviewRead unwrittenRead,
                out IReviewRetirement unwrittenRetirement);
            ReviewSlice lawful = unwrittenRead.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, lawful.Status);
            Assert.Equal(ReviewFault.None, lawful.Fault);
            Assert.Null(lawful.Reason);
            Assert.Equal(2, lawful.Timeline.Length);
            Assert.False(lawful.Index.IsDefault);
            Assert.Equal(0, lawful.Index.Length);
            Assert.Equal(0, lawful.Jobs.Length);
            Assert.Equal(0, lawful.Gaps.Length);
            Assert.Null(lawful.After);
            Assert.Equal(0, unwritten.EvidenceOpens);
        }

        //◆ Scope:        Resume into Evidence after an earlier page delivered Commands. Keep the established Evidence
        //◆               timeline row without requiring Commands to be reopened.
        [Fact]
        public void ReadReview_KeepsUsableEvidenceTimelineRowsWhenAContinuationResumesPastCommandsEntirely()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 4096, 2);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 2048, 0);
            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                ReviewFacts.Result(1, "adm-1"), ReviewFacts.Result(2, "adm-2"));
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(
                ReviewFacts.SessionDiagnosticsWithSession(0, "diag-0", null));
            ReviewFilter filter = ReviewFacts.Unconstrained();
            CountedRecordSource source = CountedRecordSource.Healthy(commands, evidence, commandFacts,
                evidenceFacts, FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 2, 65536, 8, 8192), TimeProvider.System, out IReviewRead read,
                out IReviewRetirement retirement);

            ReviewSlice first = read.ReadReview(
                new ReadReviewRequest(binding, filter, 2, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Partial, first.Status);
            Assert.Equal(2, first.Timeline.Length);
            Assert.Equal(RecordStream.Commands, first.Timeline[0].Stream);
            Assert.Equal("adm-1", first.Timeline[0].Command.Admission.Reference.AdmissionId);
            Assert.Equal(RecordStream.Commands, first.Timeline[1].Stream);
            Assert.Equal("adm-2", first.Timeline[1].Command.Admission.Reference.AdmissionId);
            Assert.True(first.Index.IsDefault);
            Assert.Contains("Evidence", first.Reason);
            Assert.Equal(0, source.EvidenceOpens);
            Assert.NotNull(first.After);

            ReviewSlice next = read.ReadReview(
                new ReadReviewRequest(binding, filter, 2, 65536, first.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, next.Status);
            Assert.Equal(ReviewFault.None, next.Fault);
            Assert.Null(next.Reason);
            Assert.Equal(1, next.Timeline.Length);
            Assert.Equal(RecordStream.Evidence, next.Timeline[0].Stream);
            Assert.Equal(0L, next.Timeline[0].Position);
            Assert.Null(next.Timeline[0].Command);
            Assert.NotNull(next.Timeline[0].Diagnostics);
            Assert.Equal("diag-0", next.Timeline[0].Diagnostics.Identity);
            Assert.Equal(0, next.Index.Length);
            Assert.Null(next.After);
            Assert.Equal(1, source.CommandOpens);
            Assert.Equal(1, source.EvidenceOpens);
            Assert.False(source.Stacked);
        }

        //◆ Invariant:    UnknownExcluded counts applicable unknowns. Known nonmatches and inapplicable dimensions add
        //◆               nothing.
        [Fact]
        public void ReadReview_AppliesEachFilterDimensionOnlyToTheGroupsWhoseRowsCarryIt()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            CountedRecordSource source = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 65536, 4), ReviewFacts.Evidence(binding, 65536, 6),
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                    ReviewFacts.Result(1, "adm-1"),
                    ReviewFacts.ResultWithSession(2, "adm-2", "sess-A"),
                    ReviewFacts.ResultWithSession(3, "adm-3", "sess-B"),
                    ReviewFacts.LifecycleWithSession(4, "lc-4", "sess-A")),
                ImmutableArray.Create(ReviewFacts.Gap(0, "gap-0"),
                    ReviewFacts.GapInWindow(1, "gap-1", "window-02"),
                    ReviewFacts.GapInWindow(2, "gap-2", null),
                    ReviewFacts.Artifact(3, "art-3", "job-3"),
                    ReviewFacts.Still(4, "still-4"),
                    ReviewFacts.Progress(5, "job-5", JobStanding.Irrecoverable),
                    ReviewFacts.SessionDiagnosticsWithSession(6, "diag-5", "sess-B")),
                FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 128, 64, 262144, 8, 8192), TimeProvider.System, out IReviewRead read,
                out IReviewRetirement retirement);

            ReviewSlice byRole = read.ReadReview(new ReadReviewRequest(binding,
                ReviewFacts.RolesNamed(ArtifactRole.VideoOutput), 64, 262144, null, cut), CancellationToken.None);
            Assert.Equal(1, byRole.Index.Length);
            Assert.Equal("art-3", byRole.Index[0].Identity);
            Assert.Equal(5, byRole.Timeline.Length);
            Assert.Equal(3, byRole.Gaps.Length);
            Assert.Equal(1, byRole.Jobs.Length);
            Assert.Equal(4, byRole.Triggers.Length);
            Assert.Equal(0L, byRole.UnknownExcluded);

            ReviewSlice byWindow = read.ReadReview(new ReadReviewRequest(binding,
                ReviewFacts.WindowsNamed("window-01"), 64, 262144, null, cut), CancellationToken.None);
            Assert.Equal(1, byWindow.Gaps.Length);
            Assert.Equal("gap-0", byWindow.Gaps[0].Identity);
            Assert.Equal(1, byWindow.Triggers.Length);
            Assert.Equal("E:0", byWindow.Triggers[0].Identity);
            Assert.Equal(0, byWindow.Index.Length);
            Assert.Equal(5, byWindow.Timeline.Length);
            Assert.Equal(1, byWindow.Jobs.Length);
            Assert.Equal(5L, byWindow.UnknownExcluded);

            ReviewSlice bySession = read.ReadReview(new ReadReviewRequest(binding,
                ReviewFacts.SessionsNamed("sess-A"), 64, 262144, null, cut), CancellationToken.None);
            Assert.Equal(2, bySession.Timeline.Length);
            Assert.Equal(2L, bySession.Timeline[0].Position);
            Assert.Equal(4L, bySession.Timeline[1].Position);
            Assert.Equal(3, bySession.Gaps.Length);
            Assert.Equal(1, bySession.Jobs.Length);
            Assert.Equal(4, bySession.Triggers.Length);
            Assert.Equal(0, bySession.Index.Length);
            Assert.Equal(3L, bySession.UnknownExcluded);

            ReviewSlice onlyGaps = read.ReadReview(new ReadReviewRequest(binding,
                ReviewFacts.OnlyGaps(), 64, 262144, null, cut), CancellationToken.None);
            Assert.Equal(3, onlyGaps.Gaps.Length);
            Assert.Equal(0, onlyGaps.Timeline.Length);
            Assert.Equal(0, onlyGaps.Index.Length);
            Assert.Equal(0, onlyGaps.Jobs.Length);
            Assert.Equal(0, onlyGaps.Triggers.Length);
            Assert.Equal(0L, onlyGaps.UnknownExcluded);

            ReviewFilter gapsOnly = ReviewFacts.OnlyGaps();
            ReviewSlice firstPage = read.ReadReview(
                new ReadReviewRequest(binding, gapsOnly, 2, 262144, null, cut), CancellationToken.None);
            Assert.Equal(2, firstPage.Gaps.Length);
            Assert.NotNull(firstPage.After);
            ReviewSlice lastPage = read.ReadReview(
                new ReadReviewRequest(binding, gapsOnly, 2, 262144, firstPage.After, cut), CancellationToken.None);
            Assert.Equal(1, lastPage.Gaps.Length);
            Assert.Equal("gap-2", lastPage.Gaps[0].Identity);
            Assert.Null(lastPage.After);
            Assert.False(source.Stacked);
        }

        //◆ Scope:        Give one Commands row and one Evidence diagnostics row the same sequence. Their own streams
        //◆               must disambiguate them.
        [Fact]
        public void ReadReview_IdentifiesTimelineRowsByStreamWhenCommandsAndEvidenceShareTheSameSequenceNumber()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            CountedRecordSource source = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 65536, 0), ReviewFacts.Evidence(binding, 65536, 0),
                ImmutableArray.Create(ReviewFacts.Result(0, "adm-0")),
                ImmutableArray.Create(ReviewFacts.SessionDiagnosticsWithSession(0, "diag-0", null)),
                FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 128, 64, 262144, 8, 8192), TimeProvider.System, out IReviewRead read,
                out IReviewRetirement retirement);

            ReviewSlice slice = read.ReadReview(new ReadReviewRequest(binding, ReviewFacts.Unconstrained(), 64,
                262144, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, slice.Status);
            Assert.Equal(2, slice.Timeline.Length);

            TimelineEntry commandsRow = slice.Timeline[0];
            Assert.Equal(RecordStream.Commands, commandsRow.Stream);
            Assert.Equal(0L, commandsRow.Position);
            Assert.NotNull(commandsRow.Command);
            Assert.Equal("adm-0", commandsRow.Command.Admission.Reference.AdmissionId);
            Assert.Null(commandsRow.Diagnostics);

            TimelineEntry evidenceRow = slice.Timeline[1];
            Assert.Equal(RecordStream.Evidence, evidenceRow.Stream);
            Assert.Equal(0L, evidenceRow.Position);
            Assert.Null(evidenceRow.Command);
            Assert.NotNull(evidenceRow.Diagnostics);
            Assert.Equal("diag-0", evidenceRow.Diagnostics.Identity);
        }

        //◆ Scope:        Refuse an oversized stored fact after earlier rows have folded. Check no usable partial rows
        //◆               or continuation and a healthy follow-up with a larger source page.
        [Fact]
        public void ReadReview_RefusesWithoutPartialRowsOrContinuationWhenASourcePageCannotFitAFact()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                ReviewFacts.Activation(0, FrozenSoftFailureMaximum), ReviewFacts.Result(1, "adm-1"),
                ReviewFacts.Result(2, "adm-2"), ReviewFacts.Result(3, "adm-3"));
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(ReviewFacts.Gap(0, "gap-0"));
            RecordPrefix commands = ReviewFacts.Commands(binding, 4096, 3);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 2048, 0);
            ReviewFilter filter = ReviewFacts.Unconstrained();

            UnitFactory.Create(ReviewFacts.Root(), CountedRecordSource.Healthy(commands, evidence, commandFacts,
                evidenceFacts, FactBytes), new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 20, 65536, 2, 1024), TimeProvider.System, out IReviewRead controlRead,
                out IReviewRetirement controlRetirement);
            ReviewSlice control = controlRead.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, control.Status);
            Assert.Equal(3, control.Timeline.Length);
            Assert.Equal(1, control.Gaps.Length);
            Assert.Equal(1, control.Triggers.Length);

            CountedRecordSource refusing = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.None, true, 0, 2);
            UnitFactory.Create(ReviewFacts.Root(), refusing, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 20, 65536, 2, 1024), TimeProvider.System, out IReviewRead read,
                out IReviewRetirement retirement);

            ReviewSlice refused = read.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Unavailable, refused.Status);
            Assert.Equal(ReviewFault.Capacity, refused.Fault);
            Assert.True(refused.Timeline.IsDefault);
            Assert.True(refused.Index.IsDefault);
            Assert.True(refused.Jobs.IsDefault);
            Assert.True(refused.Triggers.IsDefault);
            Assert.True(refused.Gaps.IsDefault);
            Assert.Equal(0L, refused.UnknownExcluded);
            Assert.Null(refused.After);
            Assert.True(refusing.LargestBytesAsked <= 1024);
            Assert.True(refusing.TotalBytesAsked <= 65536);
            Assert.Equal(1, refusing.Closes);
            Assert.Equal(0, refusing.EvidenceOpens);
            Assert.False(refusing.Stacked);

            ReviewSlice again = read.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, again.Status);
            Assert.Equal(ReviewFault.Capacity, again.Fault);
            Assert.Equal(2, refusing.CommandOpens);
            Assert.Equal(2, refusing.Closes);
            Assert.False(refusing.Stacked);

            CountedRecordSource roomy = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.None, true, 0, 2);
            UnitFactory.Create(ReviewFacts.Root(), roomy, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 20, 2097152, 2, 524288), TimeProvider.System, out IReviewRead roomyRead,
                out IReviewRetirement roomyRetirement);
            ReviewSlice fitted = roomyRead.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 2097152, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, fitted.Status);
            Assert.Equal(3, fitted.Timeline.Length);
            Assert.Equal(1, fitted.Gaps.Length);
        }

        //◆ Scope:        Run exact-multiple and reduced-remainder byte allowances over a prefix wider than either.
        //◆               Replay of discarded ground must not prevent progress.
        [Fact]
        public void ReadReview_PagesPastAPrefixLongerThanOnePageByteAllowance()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            CountedRecordSource source = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 65536, 9), ReviewFacts.Evidence(binding, 65536, 2),
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                    ReviewFacts.Result(1, "adm-1"), ReviewFacts.Result(2, "adm-2"), ReviewFacts.Result(3, "adm-3"),
                    ReviewFacts.Result(4, "adm-4"), ReviewFacts.Result(5, "adm-5"), ReviewFacts.Result(6, "adm-6"),
                    ReviewFacts.Result(7, "adm-7"), ReviewFacts.Result(8, "adm-8"), ReviewFacts.Result(9, "adm-9")),
                ImmutableArray.Create(ReviewFacts.Gap(0, "gap-0"), ReviewFacts.Gap(1, "gap-1"),
                    ReviewFacts.Gap(2, "gap-2")),
                FactBytes);
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 128, 64, 65536, 2, 1024), TimeProvider.System, out read, out retirement);

            List<string> expectedTimeline = new List<string>();
            for (int sequence = 1; sequence <= 9; sequence++) expectedTimeline.Add("adm-" + sequence.ToString(CultureInfo.InvariantCulture));
            List<string> expectedGaps = new List<string> { "gap-0", "gap-1", "gap-2" };
            List<string> expectedTriggers = new List<string> { "E:0", "E:1", "E:2" };

            List<string> divisible = Course(read, binding, ReviewFacts.Unconstrained(), 64, 2048, cut);
            Assert.Equal(15, divisible.Count);
            Assert.Equal(expectedTimeline, Only(divisible, "T:"));
            Assert.Equal(expectedGaps, Only(divisible, "G:"));
            Assert.Equal(expectedTriggers, Only(divisible, "X:"));

            List<string> remainder = Course(read, binding, ReviewFacts.Unconstrained(), 64, 2300, cut);
            Assert.Equal(divisible, remainder);

            Assert.False(source.Stacked);
            Assert.Equal(source.CommandOpens + source.EvidenceOpens, source.Closes);
        }

        //◆ Scope:
        //◆   Covers:     Use real bytes and an ordinary successful native range close. Then check retirement, closed
        //◆               admission and repeated Retired.
        //◆   Excludes:   An Owed native payload close or held payload operation.
        [Fact]
        public void Retire_ClosesAdmissionAfterASuccessfulQualifiedPayloadRange()
        {
            new QualifiedPayloadRoot("payload-retirement").Run(root =>
            {
                byte[] payload = QualifiedPayloadRoot.Pattern(16);
                ContentBinding accepted = root.WritePayload(PayloadPath, payload);
                QualifiedPayloadFiles payloads = new QualifiedPayloadFiles(TimeProvider.System);
                MonotonicCut cut = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromMinutes(2));

                PayloadRead read = payloads.Read(root.Physical, root.Binding, PayloadPath, accepted, 0L, 4096L, cut,
                    CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Read, read.Status);
                Assert.Equal<byte>(payload, read.Bytes);

                ReaderCloseAnswer retired = payloads.Retire(cut, CancellationToken.None);
                Assert.Equal(ReaderCloseStatus.Retired, retired.Status);
                Assert.Equal(RecordFault.None, retired.Fault);

                PayloadRead afterwards = payloads.Read(root.Physical, root.Binding, PayloadPath, accepted, 0L, 4096L,
                    cut, CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Refused, afterwards.Status);
                Assert.Null(afterwards.Bytes);

                Assert.Equal(ReaderCloseStatus.Retired, payloads.Retire(cut, CancellationToken.None).Status);
            });
        }

        //◆ Scope:
        //◆   Covers:     Have one controlled Record reader answer Owed until the exact retained handle is retried and
        //◆               reports Retired.
        //◆   Excludes:   A native file-close proof.
        [Fact]
        public void Retire_RetriesAControlledRetainedReaderCloseUntilItActuallyReportsRetired()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            CountedRecordSource source = new CountedRecordSource(
                ReviewFacts.Commands(binding, 512, 2), ReviewFacts.Evidence(binding, 512, 0),
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                    ReviewFacts.Result(1, "adm-1"), ReviewFacts.Result(2, "adm-2")),
                ImmutableArray.Create(ReviewFacts.Gap(0, "gap-0")),
                FactBytes, 2, RecordReadStatus.Read, RecordFault.None, true, 0, -1);
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 20, 65536, 4, 1024), TimeProvider.System, out IReviewRead read,
                out IReviewRetirement retirement);

            ReviewSlice slice = read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.Unconstrained(), 20, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Partial, slice.Status);
            Assert.Equal(ReviewFault.IoFailure, slice.Fault);
            Assert.Equal(2, slice.Timeline.Length);
            Assert.True(slice.Index.IsDefault);
            Assert.True(slice.Jobs.IsDefault);
            Assert.True(slice.Gaps.IsDefault);
            Assert.Equal(1, source.CommandCloseAttempts);
            Assert.Equal(0, source.EvidenceOpens);
            Assert.False(source.Stacked);

            ReviewSlice blocked = read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.Unconstrained(), 20, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Refused, blocked.Status);
            Assert.Equal(ReviewFault.Capacity, blocked.Fault);
            Assert.Equal(1, source.CommandOpens);

            ReaderCloseAnswer first = retirement.Retire(cut, CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Owed, first.Status);
            Assert.Equal(2, source.CommandCloseAttempts);

            ReaderCloseAnswer second = retirement.Retire(cut, CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, second.Status);
            Assert.Equal(3, source.CommandCloseAttempts);

            ReaderCloseAnswer third = retirement.Retire(cut, CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, third.Status);
            Assert.Equal(3, source.CommandCloseAttempts);
        }

        //◆ BoundInference:
        //◆   From:       An accepted job after a complete read without progress.
        //◆   Warrants:   Its work remains pending.
        [Fact]
        public void OpenReview_ReportsAnAcceptedJobWithoutProgressAsPending()
        {
            CheckAcceptedJobStanding(evidenceCloseOwed: false);
        }

        //◆ Invariant:    A complete Evidence read establishes job membership even while close is owed.
        [Fact]
        public void OpenReview_PreservesAnAcceptedPendingJob_WhenEvidenceReaderCloseIsOwed()
        {
            CheckAcceptedJobStanding(evidenceCloseOwed: true);
        }

        private static void CheckAcceptedJobStanding(bool evidenceCloseOwed)
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 4096, 0);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 2048, 0);
            var job = new VideoJob("job-awaiting-progress", "profile", "clock", 0L, 1L,
                ImmutableArray.Create("window-1"));
            var recorded = new RecordedEvidence(0L, EvidenceFactKind.Job, null, null, null, null, null,
                job, null, null, null);
            var source = new CountedRecordSource(commands, evidence,
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum)),
                ImmutableArray.Create(recorded), FactBytes, 0, RecordReadStatus.Read, RecordFault.None, true, 0, -1,
                evidenceCloseOwed: evidenceCloseOwed);
            var assessments = new RecordedAssessments();
            UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments,
                new ReviewReadLimits(2, 4, 64, 65536, 8, 4096), TimeProvider.System,
                out IReviewRead read, out IReviewRetirement retirement);

            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);

            Assert.Equal(evidenceCloseOwed ? ReviewStatus.Partial : ReviewStatus.Found, answer.Status);
            Assert.Equal(evidenceCloseOwed ? ReviewFault.IoFailure : ReviewFault.None, answer.Fault);
            Assert.Equal(RecordReadStatus.Read, assessments.Derived.EvidenceStatus);
            Assert.Empty(assessments.Assessed.JobProgress);
            PendingJob pending = Assert.Single(assessments.Derived.PendingJobs);
            Assert.Equal(job.JobId, pending.JobId);
            Assert.Equal(JobStanding.Pending, pending.Standing);
            Assert.Equal("accepted; no progress recorded (no encode outcome or delay reason)", pending.Reason);
            Assert.Equal(evidenceCloseOwed ? 1 : 2, source.Closes);
            Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(cut, CancellationToken.None).Status);
            Assert.Equal(2, source.Closes);
        }


        //◆ Scope:        Vary the entry bound over a fixed pair with repeated entity history and a constant-space
        //◆               resource tally.
        [Fact]
        public void OpenReview_BindsBothFixedPrefixesAndChargesOneEntryPerRecordedEntity()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 4096, 3);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 2048, 3);

            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                ReviewFacts.FailedResult(1, "adm-1", EffectiveClassification.ContinuationPermitted, 1, true),
                ReviewFacts.FailedResult(2, "adm-1", EffectiveClassification.ContinuationPermitted, 1, true),
                ReviewFacts.FailedResult(3, "adm-2", EffectiveClassification.Blocking, 0, true));
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(
                ReviewFacts.Progress(0, "job-1", JobStanding.Processing),
                ReviewFacts.Progress(1, "job-1", JobStanding.Irrecoverable),
                ReviewFacts.Progress(2, "job-2", JobStanding.Pending),
                ReviewFacts.ResourceSample(3));

            CountedRecordSource source = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            RecordedAssessments assessments = new RecordedAssessments();
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments,
                new ReviewReadLimits(2, 4, 64, 65536, 8, 4096), TimeProvider.System, out read, out retirement);

            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, answer.Status);
            Assert.Equal(ReviewFault.None, answer.Fault);
            Assert.Null(answer.Reason);
            Assert.False(answer.Final);
            Assert.NotNull(answer.Overview);

            Assert.Equal(commands.SourceId, answer.Overview.Source.Commands.SourceId);
            Assert.Equal(commands.Stream, answer.Overview.Source.Commands.Stream);
            Assert.Equal(commands.End, answer.Overview.Source.Commands.End);
            Assert.Equal(commands.LastSequence, answer.Overview.Source.Commands.LastSequence);
            Assert.Equal(commands.ChainDigest, answer.Overview.Source.Commands.ChainDigest);
            Assert.Equal(evidence.SourceId, answer.Overview.Source.Evidence.SourceId);
            Assert.Equal(evidence.Stream, answer.Overview.Source.Evidence.Stream);
            Assert.Equal(evidence.End, answer.Overview.Source.Evidence.End);
            Assert.Equal(evidence.LastSequence, answer.Overview.Source.Evidence.LastSequence);
            Assert.Equal(evidence.ChainDigest, answer.Overview.Source.Evidence.ChainDigest);

            Assert.Equal(3L, answer.Overview.Counts.Timeline);
            Assert.Equal(0L, answer.Overview.Counts.Index);
            Assert.Equal(0L, answer.Overview.Counts.Jobs);
            Assert.Equal(0L, answer.Overview.Counts.Gaps);
            Assert.Equal(4L, answer.Overview.Counts.Triggers);
            Assert.Equal(4L, answer.Overview.Counts.FailureItems);
            Assert.NotNull(answer.Overview.Activation);
            Assert.Equal("invocation-01", answer.Overview.Activation.InvocationId);

            Assert.Equal(1, assessments.Assessments);
            Assert.Equal(1, assessments.Derivations);
            Assert.Equal(2, assessments.Assessed.Commands.Length);
            Assert.Equal(2, assessments.Assessed.JobProgress.Length);
            Assert.Equal(1L, assessments.Assessed.ResourceSamples);
            Assert.Null(assessments.Assessed.Policy);
            Assert.True(assessments.Assessed.SourcesComplete);
            Assert.Equal(RecordReadStatus.Read, assessments.Derived.CommandsStatus);
            Assert.Equal(RecordReadStatus.Read, assessments.Derived.EvidenceStatus);

            Assert.Equal(1, answer.Readiness.PendingJobs.Length);
            Assert.Equal("job-2", answer.Readiness.PendingJobs[0].JobId);
            Assert.Equal(JobStanding.Pending, answer.Readiness.PendingJobs[0].Standing);
            Assert.Same(answer.Readiness.Completeness, answer.Overview.Completeness);

            Assert.Equal(ReviewStatus.Found, answer.FailureItems.Status);
            Assert.Equal(4L, answer.FailureItems.Total);
            Assert.Equal(4, answer.FailureItems.Items.Length);
            Assert.Null(answer.FailureItems.After);

            Assert.Equal(1, source.SourceReads);
            Assert.Equal(1, source.CommandOpens);
            Assert.Equal(1, source.EvidenceOpens);
            Assert.Equal(2, source.Closes);
            Assert.False(source.Stacked);
            Assert.InRange(source.LargestFactsAsked, 1, 8);
            Assert.InRange(source.LargestBytesAsked, 1, 4096);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Retry the same rows with one less retained-entity slot.
            //◇   Because:    Overflow distinguishes a charge per entity from merely fitting under a loose budget.
            CountedRecordSource tight = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), tight, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 3, 64, 65536, 8, 4096), TimeProvider.System, out IReviewRead tightRead,
                out IReviewRetirement tightRetirement);

            ReviewAnswer overflowed = tightRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, overflowed.Status);
            Assert.Equal(ReviewFault.Capacity, overflowed.Fault);
            Assert.Null(overflowed.Overview);
            Assert.Null(overflowed.Readiness);
            Assert.Null(overflowed.FailureItems);
        }

        //◆ Scope:
        //◆   Covers:     Capture the real fold's compact diagnostics input and check its scalars and persisted
        //◆               sequence.
        //◆   Excludes:   The sibling assessment's classification.
        [Fact]
        public void OpenReview_MapsSessionDiagnosticsIntoTheCompactCoverageRowWithItsOwnScalarsAndSequence()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 4096, 1);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 2048, 1);
            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                ReviewFacts.Activation(0, FrozenSoftFailureMaximum));
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(
                ReviewFacts.SessionDiagnosticsWithSession(7, "diag-7", "sess-A"));
            CountedRecordSource source = CountedRecordSource.Healthy(commands, evidence, commandFacts,
                evidenceFacts, FactBytes);
            RecordedAssessments assessments = new RecordedAssessments();
            UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments, new ReviewReadLimits(2, 4, 64,
                65536, 8, 4096), TimeProvider.System, out IReviewRead read, out IReviewRetirement retirement);

            read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);

            Assert.Equal(1, assessments.Assessed.UnassignedDiagnostics.Length);
            UnassignedDiagnosticCoverage mapped = assessments.Assessed.UnassignedDiagnostics[0];
            Assert.Equal(DiagnosticsCollection.Observed, mapped.Collection);
            Assert.Equal(6L, mapped.Dropped);
            Assert.Equal(2048L, mapped.DroppedBytes);
            Assert.True(mapped.CountsExact);
            Assert.Equal(1, mapped.CallbacksActing);
            Assert.Equal(7L, mapped.EvidenceSequence);
        }

        //◆ Invariant:    A full twenty-item overview page states the source total and continues over the same fixed
        //◆               pair.
        [Fact]
        public void OpenReview_PagesTheFirstTwentyFailuresWithTheActualTotalAndAnAdvancingContinuation()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 8192, 25);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 0, 0);

            List<RecordedCommand> rows = new List<RecordedCommand>();
            rows.Add(ReviewFacts.Activation(0, FrozenSoftFailureMaximum));
            for (int i = 1; i <= 25; i++)
                rows.Add(ReviewFacts.FailedResult(i, "adm-" + i.ToString(CultureInfo.InvariantCulture),
                    EffectiveClassification.Blocking, 0, true));

            CountedRecordSource source = CountedRecordSource.Healthy(commands, evidence,
                ImmutableArray.Create(rows.ToArray()), ImmutableArray.Create<RecordedEvidence>(), FactBytes);
            RecordedAssessments assessments = new RecordedAssessments();
            UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments, new ReviewReadLimits(2, 64, 64,
                65536, 32, 16384), TimeProvider.System, out IReviewRead read, out IReviewRetirement retirement);

            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, answer.Status);
            Assert.Equal(20, answer.FailureItems.Items.Length);
            Assert.Equal(25L, answer.FailureItems.Total);
            Assert.Equal(25L, answer.Overview.Counts.FailureItems);
            Assert.NotNull(answer.FailureItems.After);
            Assert.Equal("adm-1", answer.FailureItems.Items[0].Command.AdmissionId);
            Assert.Equal("adm-20", answer.FailureItems.Items[19].Command.AdmissionId);
            Assert.Equal("command-failed", answer.FailureItems.Items[0].Kind);

            ReviewFailureItemsPage next = read.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                answer.Overview.Source, 64, 65536, answer.FailureItems.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, next.Status);
            Assert.Equal(ReviewFault.None, next.Fault);
            Assert.Equal(5, next.Items.Length);
            Assert.Equal(25L, next.Total);
            Assert.Null(next.After);
            Assert.Equal("adm-21", next.Items[0].Command.AdmissionId);
            Assert.Equal("adm-25", next.Items[4].Command.AdmissionId);

            Assert.Equal(25, answer.FailureItems.Items.Length + next.Items.Length);

            ReviewFailureItemsPage changed = read.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                new ReviewSource(ReviewFacts.WithOtherDigest(commands), evidence, false), 64, 65536,
                answer.FailureItems.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, changed.Status);
            Assert.Equal(ReviewFault.Changed, changed.Fault);
            Assert.True(changed.Items.IsDefault);
            Assert.Null(changed.Total);

            ReviewSlice rowsPage = read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.Unconstrained(), 4, 65536, null, cut), CancellationToken.None);
            Assert.NotNull(rowsPage.After);
            ReviewFailureItemsPage crossed = read.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                answer.Overview.Source, 64, 65536, rowsPage.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, crossed.Status);
            Assert.Equal(ReviewFault.Changed, crossed.Fault);
            Assert.True(crossed.Items.IsDefault);
        }

        //◆ Scope:        Continue a failure page past a replayed prefix wider than the new-ground allowance. Measure
        //◆               source asks separately from allowance.
        [Fact]
        public void ReadFailureItems_PagesPastAPrefixLongerThanOnePageByteAllowance()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 8192, 25);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 0, 0);

            List<RecordedCommand> rows = new List<RecordedCommand>();
            rows.Add(ReviewFacts.Activation(0, FrozenSoftFailureMaximum));
            for (int i = 1; i <= 25; i++)
                rows.Add(ReviewFacts.FailedResult(i, "adm-" + i.ToString(CultureInfo.InvariantCulture),
                    EffectiveClassification.Blocking, 0, true));
            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(rows.ToArray());
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create<RecordedEvidence>();

            CountedRecordSource opening = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), opening, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 64, 64, 65536, 4, 1024), TimeProvider.System, out IReviewRead openRead,
                out IReviewRetirement openRetirement);

            ReviewAnswer answer = openRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, answer.Status);
            Assert.Equal(20, answer.FailureItems.Items.Length);
            Assert.Equal(25L, answer.FailureItems.Total);
            Assert.NotNull(answer.FailureItems.After);

            CountedRecordSource resuming = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), resuming, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 64, 64, 3072, 4, 1024), TimeProvider.System, out IReviewRead resumeRead,
                out IReviewRetirement resumeRetirement);

            ReviewFailureItemsPage next = resumeRead.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                answer.Overview.Source, 64, 3072, answer.FailureItems.After, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, next.Status);
            Assert.Equal(ReviewFault.None, next.Fault);
            Assert.Equal(5, next.Items.Length);
            Assert.Equal(25L, next.Total);
            Assert.Null(next.After);
            Assert.Equal("adm-21", next.Items[0].Command.AdmissionId);
            Assert.Equal("adm-25", next.Items[4].Command.AdmissionId);

            Assert.True(resuming.TotalBytesAsked > 3072,
                "the resumed page asked only " + resuming.TotalBytesAsked + " bytes, so no prefix was replayed");
            Assert.InRange(resuming.LargestBytesAsked, 1, 1024);
            Assert.InRange(resuming.LargestFactsAsked, 1, 4);
            Assert.Equal(1, resuming.SourceReads);
            Assert.Equal(1, resuming.CommandOpens);
            Assert.False(resuming.Stacked);
            Assert.Equal(resuming.CommandOpens + resuming.EvidenceOpens, resuming.Closes);

            //◆ Invariant:    A page that cannot reach any new ground returns no position rather than repeating the same
            //◆               replay.
            CountedRecordSource starved = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), starved, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 64, 64, 65536, 4, 1024), TimeProvider.System, out IReviewRead starvedRead,
                out IReviewRetirement starvedRetirement);

            ReviewFailureItemsPage stalled = starvedRead.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                answer.Overview.Source, 64, 128, answer.FailureItems.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, stalled.Status);
            Assert.Equal(ReviewFault.Capacity, stalled.Fault);
            Assert.True(stalled.Items.IsDefault);
            Assert.Null(stalled.Total);
            Assert.Null(stalled.After);
            Assert.Equal(starved.CommandOpens + starved.EvidenceOpens, starved.Closes);

            //◆ Invariant:    A failure page needs no retained entity budget, even when an overview of the same source
            //◆               refuses on that budget.
            CountedRecordSource narrow = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), narrow, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 1, 64, 65536, 4, 1024), TimeProvider.System, out IReviewRead narrowRead,
                out IReviewRetirement narrowRetirement);

            ReviewAnswer overflowed = narrowRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, overflowed.Status);
            Assert.Equal(ReviewFault.Capacity, overflowed.Fault);

            ReviewFailureItemsPage unbudgeted = narrowRead.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                answer.Overview.Source, 64, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, unbudgeted.Status);
            Assert.Equal(25, unbudgeted.Items.Length);
            Assert.Equal(25L, unbudgeted.Total);
            Assert.Null(unbudgeted.After);
        }

        //◆ Scope:        Keep the actual stop reason when an unadvanced failure page offers no position. Exercise
        //◆               expiry, source damage and retained reader close.
        [Fact]
        public void ReadFailureItems_ReportsTheActualCauseWhenAStalledPageOffersNoPosition()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 1024, 0);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 2048, 3);
            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                ReviewFacts.Activation(0, FrozenSoftFailureMaximum));
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(
                ReviewFacts.ResourceGap(0, "g-0"), ReviewFacts.ResourceGap(1, "g-1"),
                ReviewFacts.ResourceGap(2, "g-2"), ReviewFacts.ResourceGap(3, "g-3"));

            CountedRecordSource opening = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), opening, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 16, 2, 65536, 8, 4096), TimeProvider.System, out IReviewRead openRead,
                out IReviewRetirement openRetirement);
            ReviewAnswer answer = openRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, answer.Status);
            Assert.Equal(2, answer.FailureItems.Items.Length);
            Assert.Equal(4L, answer.FailureItems.Total);
            Assert.NotNull(answer.FailureItems.After);
            ReviewSource original = answer.Overview.Source;

            CountedRecordSource lapsing = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.None, true, 1, -1);
            ReviewFailureItemsPage lapsed = Stalled(lapsing, binding, original, answer.FailureItems.After, cut, 2);
            Assert.Equal(ReviewStatus.Expired, lapsed.Status);
            Assert.Equal(ReviewFault.None, lapsed.Fault);
            Assert.Contains("Expired", lapsed.Reason, StringComparison.Ordinal);
            Assert.Equal(1, lapsing.Closes);
            Assert.Equal(0, lapsing.EvidenceOpens);

            CountedRecordSource damaged = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 0, -1);
            ReviewFailureItemsPage incomplete = Stalled(damaged, binding, original, answer.FailureItems.After, cut, 2);
            Assert.Equal(ReviewStatus.Unavailable, incomplete.Status);
            Assert.Equal(ReviewFault.Incomplete, incomplete.Fault);
            Assert.Equal(1, damaged.Closes);

            CountedRecordSource owing = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 1, RecordReadStatus.Read, RecordFault.None, true, 0, -1);
            UnitFactory.Create(ReviewFacts.Root(), owing, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 16, 64, 65536, 8, 4096), TimeProvider.System, out IReviewRead owingRead,
                out IReviewRetirement owingRetirement);

            ReviewFailureItemsPage owed = owingRead.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                original, 64, 65536, answer.FailureItems.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, owed.Status);
            Assert.Equal(ReviewFault.IoFailure, owed.Fault);
            Assert.Contains("custody", owed.Reason, StringComparison.Ordinal);
            Assert.True(owed.Items.IsDefault);
            Assert.Null(owed.Total);
            Assert.Null(owed.After);
            Assert.Equal(1, owing.CommandCloseAttempts);
            Assert.Equal(0, owing.EvidenceOpens);
            Assert.False(owing.Stacked);

            ReviewFailureItemsPage blocked = owingRead.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                original, 64, 65536, answer.FailureItems.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Refused, blocked.Status);
            Assert.Equal(ReviewFault.Capacity, blocked.Fault);
            Assert.Equal(1, owing.CommandOpens);

            ReaderCloseAnswer retired = owingRetirement.Retire(cut, CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, retired.Status);
            Assert.Equal(2, owing.CommandCloseAttempts);

            CountedRecordSource healthy = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), healthy, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 16, 64, 65536, 8, 4096), TimeProvider.System, out IReviewRead healthyRead,
                out IReviewRetirement healthyRetirement);
            ReviewFailureItemsPage recovered = healthyRead.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                original, 64, 65536, answer.FailureItems.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, recovered.Status);
            Assert.Equal(ReviewFault.None, recovered.Fault);
            Assert.Equal(2, recovered.Items.Length);
            Assert.Equal(4L, recovered.Total);
            Assert.Null(recovered.After);
            Assert.Equal("required-evidence-gap", recovered.Items[0].Kind);
            Assert.Equal(2L, recovered.Items[0].Observed.SourceTick);
            Assert.Equal(3L, recovered.Items[1].Observed.SourceTick);
            Assert.Equal(0L, answer.FailureItems.Items[0].Observed.SourceTick);
            Assert.Equal(1L, answer.FailureItems.Items[1].Observed.SourceTick);
            Assert.Equal(healthy.CommandOpens + healthy.EvidenceOpens, healthy.Closes);
        }

        //◆ Invariant:    A failure page reaching either assessment port fails the case.
        private static ReviewFailureItemsPage Stalled(CountedRecordSource source, ExecutionBinding binding,
            ReviewSource original, string after, MonotonicCut cut, int pageItems)
        {
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(2, 16, pageItems, 65536, 8, 4096), TimeProvider.System, out IReviewRead read,
                out IReviewRetirement retirement);
            ReviewFailureItemsPage page = read.ReadFailureItems(
                new ReadReviewFailureItemsRequest(binding, original, 64, 65536, after, cut), CancellationToken.None);
            Assert.True(page.Items.IsDefault, "a page that established nothing offered an item list");
            Assert.Null(page.Total);
            Assert.Null(page.After);
            Assert.NotNull(page.Reason);
            return page;
        }

        //◆ Scope:
        //◆   Covers:     The failure page of a damaged answer with no Evidence prefix: the first call keeps what
        //◆               Commands established, offers no total and hands back the frontier the Commands fold
        //◆               reached; following that exact token makes no new ground and refuses with the damage.
        //◆   Excludes:   Any new cursor shape. The token is the existing frontier address of the same stopped source.
        [Fact]
        public void ReadFailureItems_OffersTheFrontierWithoutATotalAndThenRefusesNamingTheDamage_WhenNoEvidencePrefixIsReadable()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 2048, 1);
            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                ReviewFacts.FailedResult(1, "adm-1", EffectiveClassification.Blocking, 0, true));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Record an Evidence sample and a required gap that this unreadable prefix cannot reach.
            //◇   Because:    The gap is a further failure item and the sample a further series item, so an
            //◇               established total here would be a concrete false count, not an honest unknown.
            ImmutableArray<RecordedEvidence> unreached = ImmutableArray.Create(
                ReviewFacts.ResourceSample(0), ReviewFacts.ResourceGap(1, "gap-res"));
            ReviewSource bound = new ReviewSource(commands, null, false);
            ReviewReadLimits limits = new ReviewReadLimits(2, 16, 64, 65536, 8, 4096);

            CountedRecordSource failures = new CountedRecordSource(commands, null, commandFacts, unreached,
                FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 0, -1);
            UnitFactory.Create(ReviewFacts.Root(), failures, new UnconsultedAssessments(),
                new UnconsultedAssessments(), limits, TimeProvider.System, out IReviewRead failureRead,
                out IReviewRetirement failureRetirement);

            ReviewFailureItemsPage first = failureRead.ReadFailureItems(
                new ReadReviewFailureItemsRequest(binding, bound, 64, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Partial, first.Status);
            Assert.Equal(ReviewFault.Incomplete, first.Fault);
            Assert.Equal(1, first.Items.Length);
            Assert.Equal("command-failed", first.Items[0].Kind);
            Assert.Null(first.Total);
            Assert.False(string.IsNullOrEmpty(first.After));

            ReviewFailureItemsPage next = failureRead.ReadFailureItems(
                new ReadReviewFailureItemsRequest(binding, bound, 64, 65536, first.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, next.Status);
            Assert.Equal(ReviewFault.Incomplete, next.Fault);
            Assert.True(next.Items.IsDefault);
            Assert.Null(next.Total);
            Assert.Null(next.After);
            Assert.Contains("the fold stopped on the bound source: Incomplete", next.Reason, StringComparison.Ordinal);
            Assert.Contains("no item and no further position are offered", next.Reason, StringComparison.Ordinal);
            Assert.Equal(0, failures.EvidenceOpens);
            Assert.Equal(failures.CommandOpens + failures.EvidenceOpens, failures.Closes);
        }

        //◆ Scope:
        //◆   Covers:     The same first and next law for series on a damaged answer with no Evidence prefix.
        //◆   Excludes:   Any new cursor shape, and any claim that the source holds no sample or gap.
        [Fact]
        public void ReadSeries_OffersTheFrontierAndThenRefusesNamingTheDamage_WhenNoEvidencePrefixIsReadable()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 2048, 1);
            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                ReviewFacts.FailedResult(1, "adm-1", EffectiveClassification.Blocking, 0, true));
            ImmutableArray<RecordedEvidence> unreached = ImmutableArray.Create(
                ReviewFacts.ResourceSample(0), ReviewFacts.ResourceGap(1, "gap-res"));
            ReviewSource bound = new ReviewSource(commands, null, false);
            ReviewReadLimits limits = new ReviewReadLimits(2, 16, 64, 65536, 8, 4096);

            CountedRecordSource series = new CountedRecordSource(commands, null, commandFacts, unreached,
                FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 0, -1);
            UnitFactory.Create(ReviewFacts.Root(), series, new UnconsultedAssessments(), new UnconsultedAssessments(),
                limits, TimeProvider.System, out IReviewRead seriesRead, out IReviewRetirement seriesRetirement);

            //◆ Invariant:    Series items live only in Evidence, so this page delivers none while still naming the
            //◆               frontier. Its empty groups are this page's delivery, not an established empty source.
            SeriesAnswer firstSeries = seriesRead.ReadSeries(
                new ReadSeriesRequest(binding, bound, 64, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Partial, firstSeries.Status);
            Assert.Equal(ReviewFault.Incomplete, firstSeries.Fault);
            Assert.False(firstSeries.Samples.IsDefault);
            Assert.Equal(0, firstSeries.Samples.Length);
            Assert.Equal(0, firstSeries.Gaps.Length);
            Assert.False(string.IsNullOrEmpty(firstSeries.After));

            SeriesAnswer nextSeries = seriesRead.ReadSeries(
                new ReadSeriesRequest(binding, bound, 64, 65536, firstSeries.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, nextSeries.Status);
            Assert.Equal(ReviewFault.Incomplete, nextSeries.Fault);
            Assert.True(nextSeries.Samples.IsDefault);
            Assert.True(nextSeries.Gaps.IsDefault);
            Assert.Null(nextSeries.After);
            Assert.Contains("the fold stopped on the bound source: Incomplete", nextSeries.Reason,
                StringComparison.Ordinal);
            Assert.Equal(0, series.EvidenceOpens);
            Assert.Equal(series.CommandOpens + series.EvidenceOpens, series.Closes);
        }

        //◆ Scope:        Check the fold supplies recorded terminal, unresolved policy and a required resource gap to
        //◆               the assessment port. Preserve established zero samples.
        [Fact]
        public void OpenReview_SuppliesTheActualTerminalUnknownPolicyAndRequiredResourceGapToTheAssessment()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            CountedRecordSource source = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 2048, 1), ReviewFacts.Evidence(binding, 1024, 0),
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                    ReviewFacts.FailedResultWithTerminal(1, "adm-1", TerminalOutcome.Failed)),
                ImmutableArray.Create(ReviewFacts.ResourceGap(0, "gap-res")), FactBytes);
            RecordedAssessments assessments = new RecordedAssessments();
            UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments, new ReviewReadLimits(2, 16, 64,
                65536, 8, 4096), TimeProvider.System, out IReviewRead read, out IReviewRetirement retirement);

            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, answer.Status);

            Assert.NotNull(answer.Overview.Terminal);
            Assert.Equal("terminal-adm-1", answer.Overview.Terminal.Identity);
            Assert.Equal(TerminalOutcome.Failed, answer.Overview.Terminal.Outcome);
            Assert.Same(answer.Overview.Terminal, assessments.Derived.Terminal);

            Assert.Equal(1, assessments.Assessed.Gaps.Length);
            Assert.Equal("gap-res", assessments.Assessed.Gaps[0].Identity);
            Assert.Equal(EvidenceRequirement.Required, assessments.Assessed.Gaps[0].Obligation.Requirement);
            Assert.Equal(EvidenceSourceKind.ResourceSeries, assessments.Assessed.Gaps[0].Obligation.Source);
            Assert.Equal(0L, assessments.Assessed.ResourceSamples);
            Assert.Null(assessments.Assessed.Policy);
            Assert.Equal(1L, answer.Overview.Counts.Gaps);
            Assert.Equal(2L, answer.Overview.Counts.FailureItems);
            Assert.Equal("required-evidence-gap", answer.FailureItems.Items[1].Kind);

            Assert.Equal(FrozenSoftFailureMaximum, assessments.Assessed.FrozenSoftFailureMaximum);

            CountedRecordSource noSettings = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 512, 0), ReviewFacts.Evidence(binding, 0, 0),
                ImmutableArray.Create(ReviewFacts.ActivationWithoutSettings(0)), ImmutableArray.Create<RecordedEvidence>(), FactBytes);
            RecordedAssessments unknownAssessments = new RecordedAssessments();
            UnitFactory.Create(ReviewFacts.Root(), noSettings, unknownAssessments, unknownAssessments,
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out IReviewRead unknownRead,
                out IReviewRetirement unknownRetirement);
            ReviewAnswer unknownAnswer = unknownRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, unknownAnswer.Status);
            Assert.NotNull(unknownAnswer.Overview.Activation);
            Assert.Null(unknownAssessments.Assessed.FrozenSoftFailureMaximum);
        }

        //◆ Scope:        Compare publication matching the finalized pair against a configured report whose
        //◆               Commands prefix differs and a later report in each scope whose Evidence prefix alone
        //◆               differs, then a both-null Evidence pair that still matches on Commands alone.
        [Fact]
        public void OpenReview_FoldsOnlyAPublicationReportNamingThisSelectionsOwnStablePair()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 2048, 2);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 1024, 0);

            CountedRecordSource source = new CountedRecordSource(commands, evidence,
                ImmutableArray.Create(ReviewFacts.Activation(0),
                    ReviewFacts.Publication(1, PublicationScope.Local, PublicationStanding.Verified,
                        commands, evidence),
                    ReviewFacts.Publication(2, PublicationScope.Configured, PublicationStanding.Verified,
                        ReviewFacts.WithOtherDigest(commands), evidence),
                    //◆ Invariant:    A later report sharing the exact Commands prefix but naming a foreign
                    //◆               Evidence prefix neither proves nor fails publication: it is simply excluded,
                    //◆               so it must not overwrite the already-accepted sequence-1 Local report.
                    ReviewFacts.Publication(3, PublicationScope.Local, PublicationStanding.Verified,
                        commands, ReviewFacts.WithOtherDigest(evidence)),
                    ReviewFacts.Publication(4, PublicationScope.Configured, PublicationStanding.Verified,
                        commands, ReviewFacts.WithOtherDigest(evidence))),
                ImmutableArray.Create<RecordedEvidence>(), FactBytes, 0, RecordReadStatus.Read, RecordFault.None,
                true, 0, -1, ReviewFacts.Finalized(evidence), commands);
            RecordedAssessments assessments = new RecordedAssessments();
            UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments, new ReviewReadLimits(2, 16, 64,
                65536, 8, 4096), TimeProvider.System, out IReviewRead read, out IReviewRetirement retirement);

            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, answer.Status);
            Assert.True(answer.Overview.Source.Final, "a finalized source was not selected as final");

            Assert.NotNull(answer.Overview.LocalPublication);
            Assert.Equal(PublicationStanding.Verified, answer.Overview.LocalPublication.Standing);
            //◆ Invariant:    Observed.SourceTick ties the retained report to sequence 1, not the excluded sequence-3
            //◆               report with the foreign Evidence prefix.
            Assert.Equal(91001L, answer.Overview.LocalPublication.Observed.SourceTick);
            Assert.Null(answer.Overview.ConfiguredPublication);
            Assert.Null(assessments.Derived.ConfiguredPublication);
            Assert.NotNull(assessments.Derived.LocalPublication);

            //◆ Scope:        A lawful both-null Evidence finalized pair still matches on its Commands prefix alone.
            CountedRecordSource nullEvidence = new CountedRecordSource(commands, evidence,
                ImmutableArray.Create(ReviewFacts.Activation(0),
                    ReviewFacts.Publication(1, PublicationScope.Local, PublicationStanding.Verified, commands, null)),
                ImmutableArray.Create<RecordedEvidence>(), FactBytes, 0, RecordReadStatus.Read, RecordFault.None,
                true, 0, -1, ReviewFacts.Finalized(null), commands);
            UnitFactory.Create(ReviewFacts.Root(), nullEvidence, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out IReviewRead nullRead,
                out IReviewRetirement nullRetirement);
            ReviewAnswer nullAnswer = nullRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, nullAnswer.Status);
            Assert.NotNull(nullAnswer.Overview.LocalPublication);
            Assert.Equal(PublicationStanding.Verified, nullAnswer.Overview.LocalPublication.Standing);
        }

        //◆ Scope:
        //◆   Covers:     Check the actual retrieval fold sends one absent source standing to both readiness inputs when
        //◆               no stream was opened.
        //◆   Excludes:   The sibling classifier's NotLocated verdict.
        [Fact]
        public void OpenReview_MirrorsOneAbsentSourceAnswerIntoBothStreamsWithNoFold()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            CountedRecordSource absent = new CountedRecordSource(null, null,
                ImmutableArray<RecordedCommand>.Empty, ImmutableArray<RecordedEvidence>.Empty, FactBytes, 0,
                RecordReadStatus.Absent, RecordFault.Missing, true, 0, -1);
            RecordedAssessments assessments = new RecordedAssessments();
            UnitFactory.Create(ReviewFacts.Root(), absent, assessments, assessments, new ReviewReadLimits(2, 16, 64,
                65536, 8, 4096), TimeProvider.System, out IReviewRead read, out IReviewRetirement retirement);

            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Absent, answer.Status);
            Assert.Equal(0, absent.CommandOpens);
            Assert.Equal(0, absent.EvidenceOpens);
            Assert.NotNull(assessments.Derived);
            Assert.Equal(RecordReadStatus.Absent, assessments.Derived.CommandsStatus);
            Assert.Equal(RecordFault.Missing, assessments.Derived.CommandsFault);
            Assert.Equal(RecordReadStatus.Absent, assessments.Derived.EvidenceStatus);
            Assert.Equal(RecordFault.Missing, assessments.Derived.EvidenceFault);
        }

        //◆ Scope:
        //◆   Covers:     A damaged source answer that carries no Evidence prefix: the readiness Evidence standing is
        //◆               that damage, the nested failure total stays unestablished, the folded Commands rows survive,
        //◆               and real capacity exhaustion and an earlier Commands stop keep their precedence.
        //◆   Excludes:   Physical Record bytes. Each aggregate answer used is one this source read returns.
        //◇ CiteReliedOnFact:
        //◇   Source:     ExecutionFactRecord.ReadSources.
        //◇   Fact:       A torn Evidence stream answers Incomplete with IncompleteTail and a null Evidence prefix
        //◇               beside the usable Commands prefix. A stream never written answers Read with Missing.
        [Fact]
        public void OpenReview_ReportsTheDamagedEvidenceStandingWithoutATotal_WhenTheAnswerCarriesNoEvidencePrefix()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 2048, 1);
            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                ReviewFacts.FailedResult(1, "adm-1", EffectiveClassification.Blocking, 0, true));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Keep a required Evidence gap in every arrangement, unreachable while the prefix is null.
            //◇   Because:    It is a second failure item, so a nested total of one would be a concrete false count
            //◇               rather than an honest unknown.
            ImmutableArray<RecordedEvidence> unreached = ImmutableArray.Create(ReviewFacts.ResourceGap(0, "gap-res"));

            CountedRecordSource torn = new CountedRecordSource(commands, null, commandFacts, unreached,
                FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 0, -1);
            RecordedAssessments assessments = new RecordedAssessments();
            UnitFactory.Create(ReviewFacts.Root(), torn, assessments, assessments,
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out IReviewRead read,
                out IReviewRetirement retirement);
            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Partial, answer.Status);
            Assert.Equal(ReviewFault.Incomplete, answer.Fault);
            Assert.Contains("the fold stopped on the bound source: Incomplete", answer.Reason, StringComparison.Ordinal);
            //◆ Invariant:    The damage, not absence, reaches the readiness and completeness inputs.
            Assert.Equal(RecordReadStatus.Incomplete, assessments.Derived.EvidenceStatus);
            Assert.Equal(RecordFault.IncompleteTail, assessments.Derived.EvidenceFault);
            Assert.Equal(RecordReadStatus.Read, assessments.Derived.CommandsStatus);
            Assert.False(assessments.Assessed.SourcesComplete);
            //◆ Invariant:    The folded Commands rows and their failure item survive, and a fold that never read
            //◆               Evidence establishes no whole-source total.
            Assert.NotNull(answer.Overview);
            Assert.Equal(1L, answer.Overview.Counts.Timeline);
            Assert.Equal(1, answer.FailureItems.Items.Length);
            Assert.Equal("command-failed", answer.FailureItems.Items[0].Kind);
            Assert.Null(answer.FailureItems.Total);
            Assert.Equal(1, torn.CommandOpens);
            Assert.Equal(0, torn.EvidenceOpens);
            Assert.Equal(1, torn.Closes);

            //◆ Invariant:    An actually exhausted page allowance still refuses with Capacity on the same damage.
            CountedRecordSource exhausted = new CountedRecordSource(commands, null, commandFacts, unreached,
                FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 0, -1);
            UnitFactory.Create(ReviewFacts.Root(), exhausted, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 16, 64, FactBytes, 8, FactBytes), TimeProvider.System,
                out IReviewRead exhaustedRead, out IReviewRetirement exhaustedRetirement);
            ReviewAnswer capacity = exhaustedRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, capacity.Status);
            Assert.Equal(ReviewFault.Capacity, capacity.Fault);
            Assert.Null(capacity.Overview);
            Assert.Equal(exhausted.CommandOpens + exhausted.EvidenceOpens, exhausted.Closes);

            //◆ Invariant:    A Commands stop observed first keeps the answer's own stop, while the Evidence standing
            //◆               still carries the damage.
            CountedRecordSource lapsing = new CountedRecordSource(commands, null, commandFacts, unreached,
                FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 1, -1);
            RecordedAssessments lapsedAssessments = new RecordedAssessments();
            UnitFactory.Create(ReviewFacts.Root(), lapsing, lapsedAssessments, lapsedAssessments,
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out IReviewRead lapsedRead,
                out IReviewRetirement lapsedRetirement);
            ReviewAnswer lapsed = lapsedRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Expired, lapsed.Status);
            Assert.Null(lapsed.Overview);
            Assert.Equal(RecordReadStatus.Expired, lapsedAssessments.Derived.CommandsStatus);
            Assert.Equal(RecordReadStatus.Incomplete, lapsedAssessments.Derived.EvidenceStatus);
            Assert.Equal(RecordFault.IncompleteTail, lapsedAssessments.Derived.EvidenceFault);

            //◆ Invariant:    The never-written stream keeps recorded absence and its established total.
            CountedRecordSource unwritten = new CountedRecordSource(commands, null, commandFacts, unreached,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.Missing, true, 0, -1);
            RecordedAssessments lawfulAssessments = new RecordedAssessments();
            UnitFactory.Create(ReviewFacts.Root(), unwritten, lawfulAssessments, lawfulAssessments,
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out IReviewRead lawfulRead,
                out IReviewRetirement lawfulRetirement);
            ReviewAnswer lawful = lawfulRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, lawful.Status);
            Assert.Equal(ReviewFault.None, lawful.Fault);
            Assert.Equal(RecordReadStatus.Absent, lawfulAssessments.Derived.EvidenceStatus);
            Assert.Equal(RecordFault.Missing, lawfulAssessments.Derived.EvidenceFault);
            Assert.Equal(1L, lawful.FailureItems.Total);
            Assert.Equal(ReviewStatus.Found, lawful.FailureItems.Status);
            Assert.Equal(0, unwritten.EvidenceOpens);
        }

        //◆ Scope:        Distinguish withdrawal, expiry and source no-fit without a partial overview. Observe all
        //◆               acquired reader closes.
        [Fact]
        public void OpenReview_ClassifiesCancelledLapsedAndOversizedSourcePagesAndClosesEveryReader()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 2048, 3);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 1024, 0);
            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                ReviewFacts.FailedResult(1, "adm-1", EffectiveClassification.Blocking, 0, true),
                ReviewFacts.FailedResult(2, "adm-2", EffectiveClassification.Blocking, 0, true),
                ReviewFacts.FailedResult(3, "adm-3", EffectiveClassification.Blocking, 0, true));
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(ReviewFacts.ResourceSample(0));

            CountedRecordSource cancelledSource = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), cancelledSource, new RecordedAssessments(),
                new RecordedAssessments(), new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System,
                out IReviewRead cancelledRead, out IReviewRetirement cancelledRetirement);
            CancellationTokenSource cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            ReviewAnswer stopped = cancelledRead.OpenReview(new OpenReviewRequest(binding, cut), cancelled.Token);
            Assert.Equal(ReviewStatus.Cancelled, stopped.Status);
            Assert.Null(stopped.Overview);
            Assert.Null(stopped.FailureItems);
            Assert.NotNull(stopped.Reason);
            Assert.NotNull(stopped.Readiness);
            Assert.Equal(cancelledSource.CommandOpens + cancelledSource.EvidenceOpens, cancelledSource.Closes);

            CountedRecordSource lapsedSource = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.None, true, 1, -1);
            UnitFactory.Create(ReviewFacts.Root(), lapsedSource, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out IReviewRead lapsedRead,
                out IReviewRetirement lapsedRetirement);
            ReviewAnswer lapsed = lapsedRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Expired, lapsed.Status);
            Assert.Null(lapsed.Overview);
            Assert.Null(lapsed.FailureItems);
            Assert.Equal(lapsedSource.CommandOpens + lapsedSource.EvidenceOpens, lapsedSource.Closes);

            CountedRecordSource oversizedSource = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.None, true, 0, 2);
            UnitFactory.Create(ReviewFacts.Root(), oversizedSource, new RecordedAssessments(),
                new RecordedAssessments(), new ReviewReadLimits(2, 16, 64, 65536, 8, 1024), TimeProvider.System,
                out IReviewRead oversizedRead, out IReviewRetirement oversizedRetirement);
            ReviewAnswer oversized = oversizedRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, oversized.Status);
            Assert.Equal(ReviewFault.Capacity, oversized.Fault);
            Assert.Null(oversized.Overview);
            Assert.Null(oversized.Readiness);
            Assert.Null(oversized.FailureItems);
            Assert.Equal(oversizedSource.CommandOpens + oversizedSource.EvidenceOpens, oversizedSource.Closes);
        }

        //◆ Scope:        Return a partial overview when Commands close is owed and Evidence is never opened. Check
        //◆               the undiscarded Commands failure rows, the nested failure page's own honest unknown
        //◆               total and matching Partial/IoFailure standing, retained custody, and a healthy fresh
        //◆               consumer whose nested total is established once Evidence is actually read.
        [Fact]
        public void OpenReview_HoldsOwedReaderCustodyAsPartialUntilRetirementAndThenReadsCleanly()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 2048, 2);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 1024, 0);
            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                ReviewFacts.FailedResult(1, "adm-1", EffectiveClassification.Blocking, 0, true),
                ReviewFacts.FailedResult(2, "adm-2", EffectiveClassification.Blocking, 0, true));
            //◆ Invariant:    A required gap in the unread Evidence would be a third failure. Leaving the nested
            //◆               total at the known Commands count of 2 would be a concrete false total, not an
            //◆               honest unknown.
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(
                ReviewFacts.ResourceGap(0, "gap-res"));

            CountedRecordSource source = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 1, RecordReadStatus.Read, RecordFault.None, true, 0, -1);
            RecordedAssessments assessments = new RecordedAssessments();
            UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments, new ReviewReadLimits(1, 16, 64,
                65536, 8, 4096), TimeProvider.System, out IReviewRead read, out IReviewRetirement retirement);

            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Partial, answer.Status);
            Assert.Equal(ReviewFault.IoFailure, answer.Fault);
            Assert.NotNull(answer.Overview);
            Assert.Equal(2L, answer.Overview.Counts.Timeline);
            Assert.Equal(2, answer.FailureItems.Items.Length);
            //◆ Invariant:    The owed Commands custody and the entirely unread Evidence leave the nested page's own
            //◆               standing and total honestly Partial/unknown, even though its two known rows survive.
            Assert.Equal(ReviewStatus.Partial, answer.FailureItems.Status);
            Assert.Equal(ReviewFault.IoFailure, answer.FailureItems.Fault);
            Assert.Null(answer.FailureItems.Total);
            Assert.Equal(RecordReadStatus.Unavailable, assessments.Derived.EvidenceStatus);
            Assert.Equal(RecordFault.Unestablished, assessments.Derived.EvidenceFault);
            Assert.Equal(0, source.EvidenceOpens);
            Assert.False(source.Stacked);

            ReviewAnswer blocked = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Refused, blocked.Status);
            Assert.Equal(ReviewFault.Capacity, blocked.Fault);
            Assert.Null(blocked.Overview);
            Assert.Equal(1, source.CommandOpens);

            ReaderCloseAnswer retired = retirement.Retire(cut, CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, retired.Status);
            Assert.Equal(2, source.CommandCloseAttempts);

            CountedRecordSource healthy = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), healthy, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(1, 16, 64, 65536, 8, 4096), TimeProvider.System, out IReviewRead nextRead,
                out IReviewRetirement nextRetirement);
            ReviewAnswer clean = nextRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, clean.Status);
            Assert.Equal(2L, clean.Overview.Counts.Timeline);
            //◆ Invariant:    Once Evidence is actually read to the end with no owed custody, the nested page's own
            //◆               standing becomes Found and its total covers both streams, including the gap.
            Assert.Equal(ReviewStatus.Found, clean.FailureItems.Status);
            Assert.Equal(3, clean.FailureItems.Items.Length);
            Assert.Equal(3L, clean.FailureItems.Total);
            Assert.Equal(healthy.CommandOpens + healthy.EvidenceOpens, healthy.Closes);
        }

        //◆ Scope:        Page recorded resource samples and gaps of a fixed pair under one shared position. Check
        //◆               cursor refusal across views and sources.
        [Fact]
        public void ReadSeries_PagesTheRecordedSamplesAndObservedGapsOfTheExactBoundSourceOnce()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 512, 0);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 2048, 3);
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(
                ReviewFacts.ResourceSample(0), ReviewFacts.ResourceGap(1, "g-1"),
                ReviewFacts.ResourceSample(2), ReviewFacts.ResourceSample(3));

            CountedRecordSource source = CountedRecordSource.Healthy(commands, evidence,
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum)), evidenceFacts, FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(2, 16, 2, 65536, 8, 4096), TimeProvider.System, out IReviewRead read,
                out IReviewRetirement retirement);

            ReviewSource original = new ReviewSource(commands, evidence, false);
            SeriesAnswer first = read.ReadSeries(
                new ReadSeriesRequest(binding, original, 64, 65536, null, cut), CancellationToken.None);
            Assert.True(first.Status == ReviewStatus.Found,
                "the first series page answered " + first.Status + "/" + first.Fault + ": " + first.Reason);
            Assert.Equal(1, first.Samples.Length);
            Assert.Equal(1, first.Gaps.Length);
            Assert.Equal("tick-0", first.Samples[0].TickId);
            Assert.Equal("g-1", first.Gaps[0].Identity);
            Assert.NotNull(first.After);
            Assert.Equal(commands.ChainDigest, first.Source.Commands.ChainDigest);
            Assert.Equal(evidence.ChainDigest, first.Source.Evidence.ChainDigest);
            Assert.Equal(evidence.LastSequence, first.Source.Evidence.LastSequence);

            SeriesAnswer next = read.ReadSeries(
                new ReadSeriesRequest(binding, original, 64, 65536, first.After, cut), CancellationToken.None);
            Assert.True(next.Status == ReviewStatus.Found,
                "the fed-back series page answered " + next.Status + "/" + next.Fault + ": " + next.Reason);
            Assert.Equal(2, next.Samples.Length);
            Assert.Equal(0, next.Gaps.Length);
            Assert.Equal("tick-2", next.Samples[0].TickId);
            Assert.Equal("tick-3", next.Samples[1].TickId);
            Assert.Null(next.After);
            Assert.Equal(first.Source.Evidence.ChainDigest, next.Source.Evidence.ChainDigest);

            ReviewFailureItemsPage crossed = read.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                original, 64, 65536, first.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, crossed.Status);
            Assert.Equal(ReviewFault.Changed, crossed.Fault);
            Assert.True(crossed.Items.IsDefault);

            SeriesAnswer changed = read.ReadSeries(new ReadSeriesRequest(binding,
                new ReviewSource(ReviewFacts.WithOtherDigest(commands), evidence, false), 64, 65536, first.After, cut),
                CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, changed.Status);
            Assert.Equal(ReviewFault.Changed, changed.Fault);
            Assert.True(changed.Samples.IsDefault);
            Assert.True(changed.Gaps.IsDefault);
            Assert.Null(changed.After);
            Assert.Equal(source.CommandOpens + source.EvidenceOpens, source.Closes);
        }

        //◆ Scope:        Refuse raw inputs and invalid ranges before resolving source. Compare exact accepted length
        //◆               and output digest. Establish absence only after a complete read.
        [Fact]
        public void ReadEvidence_AcceptsOnlyARecordedQualifiedArtifactUnderItsOwnExactContentBinding()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 512, 0);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 1024, 0);
            CountedRecordSource source = CountedRecordSource.Healthy(commands, evidence,
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum)),
                ImmutableArray.Create(ReviewFacts.Artifact(0, "art-1", "job-1")), FactBytes);
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out IReviewRead read,
                out IReviewRetirement retirement);
            ContentBinding accepted = new ContentBinding(1024, "sha-art-1");

            ReviewEvidenceAnswer raw = read.ReadEvidence(new ReviewEvidenceRequest(
                Artifact(binding, ArtifactRole.VideoInput, "art-1", accepted), 0L, 4096L, cut),
                CancellationToken.None);
            Assert.Equal(PayloadReadStatus.Unqualified, raw.Status);
            Assert.True(raw.Bytes.IsDefault);
            Assert.NotNull(raw.Reason);
            Assert.Equal(0, source.SourceReads);

            ReviewEvidenceAnswer negative = read.ReadEvidence(new ReviewEvidenceRequest(
                Artifact(binding, ArtifactRole.VideoOutput, "art-1", accepted), -1L, 4096L, cut),
                CancellationToken.None);
            Assert.Equal(PayloadReadStatus.Refused, negative.Status);
            Assert.Equal(ReviewFault.Invalid, negative.Fault);
            Assert.True(negative.Bytes.IsDefault);
            ReviewEvidenceAnswer noBytes = read.ReadEvidence(new ReviewEvidenceRequest(
                Artifact(binding, ArtifactRole.VideoOutput, "art-1", accepted), 0L, 0L, cut),
                CancellationToken.None);
            Assert.Equal(PayloadReadStatus.Refused, noBytes.Status);
            Assert.Equal(ReviewFault.Invalid, noBytes.Fault);
            Assert.Equal(0, source.SourceReads);

            ReviewEvidenceAnswer sourceDigest = read.ReadEvidence(new ReviewEvidenceRequest(
                Artifact(binding, ArtifactRole.VideoOutput, "art-1", new ContentBinding(1024, "source-art-1")),
                0L, 4096L, cut), CancellationToken.None);
            Assert.Equal(PayloadReadStatus.Changed, sourceDigest.Status);
            Assert.Equal(ReviewFault.Changed, sourceDigest.Fault);
            Assert.True(sourceDigest.Bytes.IsDefault);
            Assert.Null(sourceDigest.Content);
            Assert.Null(sourceDigest.WholeDigestMatched);

            ReviewEvidenceAnswer wrongLength = read.ReadEvidence(new ReviewEvidenceRequest(
                Artifact(binding, ArtifactRole.VideoOutput, "art-1", new ContentBinding(999, "sha-art-1")),
                0L, 4096L, cut), CancellationToken.None);
            Assert.Equal(PayloadReadStatus.Changed, wrongLength.Status);

            ReviewEvidenceAnswer past = read.ReadEvidence(new ReviewEvidenceRequest(
                Artifact(binding, ArtifactRole.VideoOutput, "art-1", accepted), 2048L, 4096L, cut),
                CancellationToken.None);
            Assert.Equal(PayloadReadStatus.Refused, past.Status);
            Assert.Equal(ReviewFault.Invalid, past.Fault);

            ReviewEvidenceAnswer absent = read.ReadEvidence(new ReviewEvidenceRequest(
                Artifact(binding, ArtifactRole.VideoOutput, "art-missing", accepted), 0L, 4096L, cut),
                CancellationToken.None);
            Assert.Equal(PayloadReadStatus.Absent, absent.Status);
            Assert.Equal(ReviewFault.Missing, absent.Fault);
            Assert.True(absent.Bytes.IsDefault);
            Assert.Null(absent.Content);
            Assert.False(source.Stacked);
            Assert.Equal(source.CommandOpens + source.EvidenceOpens, source.Closes);
        }

        //◆ Scope:        Match every accepted metadata dimension before the counted payload port is asked.
        [Fact]
        public void ReadEvidence_RefusesForeignRoleRepresentationAndRuleBeforePayloadIo()
        {
            new QualifiedPayloadRoot("payload-metadata").Run(root =>
            {
                ContentBinding content = new ContentBinding(1, "accepted-output");
                QualifiedArtifact video = new QualifiedArtifact("video-1", "job-1", null, "Mp4",
                    "mp4-mega-encoder-layout-v2", "videos/output.mp4", content, "inputs", null);
                QualifiedArtifact still = new QualifiedArtifact("still-1", null, null, "Jpeg",
                    "jpeg-baseline-v1", "stills/output.jpg", content, "inputs", null);
                CountedRecordSource source = CountedRecordSource.Healthy(
                    ReviewFacts.Commands(root.Binding, 512, 0), ReviewFacts.Evidence(root.Binding, 1024, 1),
                    ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum)),
                    ImmutableArray.Create(
                        new RecordedEvidence(0, EvidenceFactKind.QualifiedArtifact, null, null, null, null,
                            null, null, null, video, null),
                        new RecordedEvidence(1, EvidenceFactKind.QualifiedArtifact, null, null, null, null,
                            null, null, null, still, null)), FactBytes);
                CountedPayloadFiles payloads = new CountedPayloadFiles();
                ReviewReadLimits limits = new ReviewReadLimits(2, 16, 64, 1048576, 8, 65536);
                ReviewRetrieval read = new ReviewRetrieval(root.Physical, source, payloads,
                    new ReadAdmission(limits), new UnconsultedAssessments(), new UnconsultedAssessments(), limits);
                MonotonicCut cut = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromMinutes(2));
                root.RegisterRetirement(() => read.Retire(cut, CancellationToken.None));
                ArtifactReference[] wrong =
                {
                    new ArtifactReference(root.Binding, ArtifactRole.AdmittedStill, video.ArtifactId,
                        video.Representation, video.QualificationRule, content),
                    new ArtifactReference(root.Binding, ArtifactRole.VideoOutput, still.ArtifactId,
                        still.Representation, still.QualificationRule, content),
                    new ArtifactReference(root.Binding, ArtifactRole.VideoOutput, video.ArtifactId,
                        "video/mp4", video.QualificationRule, content),
                    new ArtifactReference(root.Binding, ArtifactRole.VideoOutput, video.ArtifactId,
                        video.Representation, "mp4-mega-encoder-layout-v1", content)
                };
                foreach (ArtifactReference reference in wrong)
                {
                    ReviewEvidenceAnswer answer = read.ReadEvidence(new ReviewEvidenceRequest(reference, 0, 1, cut),
                        CancellationToken.None);
                    Assert.Equal(PayloadReadStatus.Changed, answer.Status);
                    Assert.Equal(ReviewFault.Changed, answer.Fault);
                    Assert.True(answer.Bytes.IsDefault);
                    Assert.Null(answer.Content);
                    Assert.Equal(0, payloads.Reads);
                }
                ReviewSlice rows = read.ReadReview(new ReadReviewRequest(root.Binding, ReviewFacts.Unconstrained(),
                    16, 1048576, null, cut), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, rows.Status);
                Assert.Equal(ReviewFault.None, rows.Fault);
                Assert.False(rows.Index.IsDefault);
                Assert.Equal(2, rows.Index.Length);
                Assert.Equal(ArtifactRole.VideoOutput, rows.Index[0].Role);
                Assert.Equal(ArtifactRole.AdmittedStill, rows.Index[1].Role);
                foreach (IndexEntry entry in rows.Index)
                {
                    QualifiedArtifact accepted = entry.Artifact;
                    ArtifactReference reference = new ArtifactReference(root.Binding, entry.Role, accepted.ArtifactId,
                        accepted.Representation, accepted.QualificationRule, accepted.Content);
                    ReviewEvidenceAnswer answer = read.ReadEvidence(new ReviewEvidenceRequest(reference, 0, 1, cut),
                        CancellationToken.None);
                    Assert.Equal(PayloadReadStatus.Read, answer.Status);
                    Assert.Equal<byte>(new byte[] { 7 }, answer.Bytes);
                }
                Assert.Equal(2, payloads.Reads);
                Assert.Equal(source.CommandOpens + source.EvidenceOpens, source.Closes);
            });
        }

        //◆ Scope:        Read real qualified bytes as a full payload and as a middle slice. Check that both ranges
        //◆               verify the accepted whole-file digest.
        [Fact]
        public void ReadEvidence_ReadsTheAcceptedQualifiedBytesOfARetainedArtifact()
        {
            new QualifiedPayloadRoot("read-evidence-bytes").Run(root =>
            {
                byte[] payload = QualifiedPayloadRoot.Pattern(64);
                ContentBinding accepted = root.WritePayload(PayloadPath, payload);
                CountedRecordSource source = CountedRecordSource.Healthy(
                    ReviewFacts.Commands(root.Binding, 512, 0), ReviewFacts.Evidence(root.Binding, 1024, 0),
                    ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum)),
                    ImmutableArray.Create(ReviewFacts.ArtifactAt(0, "art-1", PayloadPath, accepted)), FactBytes);
                QualifiedPayloadFiles payloads = new QualifiedPayloadFiles(TimeProvider.System);
                ReviewReadLimits limits = new ReviewReadLimits(2, 16, 64, 1048576, 8, 65536);
                ReviewRetrieval retrieval = new ReviewRetrieval(root.Physical, source, payloads,
                    new ReadAdmission(limits), new UnconsultedAssessments(), new UnconsultedAssessments(), limits);
                MonotonicCut cut = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromMinutes(2));

                ReviewEvidenceAnswer whole = retrieval.ReadEvidence(new ReviewEvidenceRequest(
                    Artifact(root.Binding, ArtifactRole.VideoOutput, "art-1", accepted), 0L, 4096L, cut),
                    CancellationToken.None);
                Assert.True(whole.Status == PayloadReadStatus.Read,
                    "the whole-file evidence read answered " + whole.Status + "/" + whole.Fault + ": " + whole.Reason);
                Assert.Equal(ReviewFault.None, whole.Fault);
                Assert.Equal(payload.Length, whole.Bytes.Length);
                Assert.Equal<byte>(payload, whole.Bytes);
                Assert.Equal(0L, whole.Offset);
                Assert.True(whole.WholeDigestMatched);
                Assert.NotNull(whole.Content);
                Assert.Equal(accepted.Length, whole.Content.Length);
                Assert.Equal(accepted.Sha256, whole.Content.Sha256);

                ReviewEvidenceAnswer middle = retrieval.ReadEvidence(new ReviewEvidenceRequest(
                    Artifact(root.Binding, ArtifactRole.VideoOutput, "art-1", accepted), 8L, 4L, cut),
                    CancellationToken.None);
                Assert.True(middle.Status == PayloadReadStatus.Read,
                    "the mid-range evidence read answered " + middle.Status + "/" + middle.Fault);
                Assert.Equal(4, middle.Bytes.Length);
                Assert.Equal((byte)8, middle.Bytes[0]);
                Assert.Equal((byte)11, middle.Bytes[3]);
                Assert.Equal(8L, middle.Offset);
                Assert.True(middle.WholeDigestMatched);
                Assert.NotNull(middle.Content);
                Assert.Equal(accepted.Length, middle.Content.Length);
                Assert.Equal(accepted.Sha256, middle.Content.Sha256);

                ReaderCloseAnswer retired = retrieval.Retire(cut, CancellationToken.None);
                Assert.Equal(ReaderCloseStatus.Retired, retired.Status);
                Assert.Equal(source.CommandOpens + source.EvidenceOpens, source.Closes);
            });
        }

        //◆ Scope:
        //◆   Covers:     Separate damaged Evidence from an unwritten stream at the artifact operation, with the real
        //◆               accepted payload and a complete Commands prefix present in every arrangement.
        //◆   Excludes:   Physical Record bytes; the aggregate answers are the ones Record's own source read returns.
        //◇ CiteReliedOnFact:
        //◇   Source:     ExecutionFactRecord.ReadSources.
        //◇   Fact:       A torn Evidence stream answers Incomplete with IncompleteTail and other committed damage
        //◇               answers Unavailable with its own fault, each carrying a null Evidence prefix beside the
        //◇               usable Commands prefix. A stream that was never written answers Read with Missing.
        [Fact]
        public void ReadEvidence_DisclosesDamagedEvidenceInsteadOfAbsence_WhenTheAggregateSourceReadIsNotRead()
        {
            new QualifiedPayloadRoot("read-evidence-damaged").Run(root =>
            {
                byte[] payload = QualifiedPayloadRoot.Pattern(24);
                ContentBinding accepted = root.WritePayload(PayloadPath, payload);
                RecordPrefix commands = ReviewFacts.Commands(root.Binding, 512, 1);
                RecordPrefix evidence = ReviewFacts.Evidence(root.Binding, 1024, 0);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Keep the recorded artifact row and its real file in the damaged arrangements too.
                //◇   Because:    The defect is answering Absent for an artifact that exists, so an arrangement
                //◇               without it could not tell a correct refusal from a lucky one.
                ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                    ReviewFacts.Activation(0, FrozenSoftFailureMaximum), ReviewFacts.Result(1, "adm-1"));
                ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(
                    ReviewFacts.ArtifactAt(0, "art-1", PayloadPath, accepted));
                ReviewReadLimits limits = new ReviewReadLimits(2, 16, 64, 1048576, 8, 65536);
                MonotonicCut cut = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromMinutes(2));
                ArtifactReference wanted = Artifact(root.Binding, ArtifactRole.VideoOutput, "art-1", accepted);

                //◆ Invariant:    The control establishes that this exact request reaches the real accepted bytes while
                //◆               the aggregate read is whole, and that an established Evidence walk without that
                //◆               identity still answers Absent.
                CountedRecordSource whole = CountedRecordSource.Healthy(commands, evidence, commandFacts,
                    evidenceFacts, FactBytes);
                ReviewRetrieval readable = Retrieval(root, whole, limits);
                ReviewEvidenceAnswer served = readable.ReadEvidence(
                    new ReviewEvidenceRequest(wanted, 0L, 4096L, cut), CancellationToken.None);
                Assert.True(served.Status == PayloadReadStatus.Read,
                    "the control evidence read answered " + served.Status + "/" + served.Fault + ": " + served.Reason);
                Assert.Equal<byte>(payload, served.Bytes);
                ReviewEvidenceAnswer unrecorded = readable.ReadEvidence(new ReviewEvidenceRequest(
                    Artifact(root.Binding, ArtifactRole.VideoOutput, "art-other", accepted), 0L, 4096L, cut),
                    CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Absent, unrecorded.Status);
                Assert.Equal(ReviewFault.Missing, unrecorded.Fault);
                Assert.Equal(whole.CommandOpens + whole.EvidenceOpens, whole.Closes);

                //◆ Invariant:    A torn Evidence stream beside the same usable Commands prefix discloses the tear and
                //◆               submits no payload read, so the present artifact is never reported absent.
                CountedRecordSource torn = new CountedRecordSource(commands, null, commandFacts, evidenceFacts,
                    FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 0, -1);
                ReviewEvidenceAnswer tornAnswer = Retrieval(root, torn, limits).ReadEvidence(
                    new ReviewEvidenceRequest(wanted, 0L, 4096L, cut), CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Unavailable, tornAnswer.Status);
                Assert.Equal(ReviewFault.Incomplete, tornAnswer.Fault);
                Assert.True(tornAnswer.Bytes.IsDefault);
                Assert.Null(tornAnswer.Content);
                Assert.Null(tornAnswer.WholeDigestMatched);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Name the fault in the reason without pinning which refusal produced it.
                //◇   Because:    This case's claim is the disclosed standing and the withheld bytes. The exact
                //◇               stopped-source wording is pinned where the fold's own answers are checked.
                Assert.Contains("Incomplete", tornAnswer.Reason, StringComparison.Ordinal);
                Assert.Equal(0, torn.EvidenceOpens);
                Assert.Equal(torn.CommandOpens + torn.EvidenceOpens, torn.Closes);

                CountedRecordSource corrupt = new CountedRecordSource(commands, null, commandFacts, evidenceFacts,
                    FactBytes, 0, RecordReadStatus.Unavailable, RecordFault.Corrupt, true, 0, -1);
                ReviewEvidenceAnswer corruptAnswer = Retrieval(root, corrupt, limits).ReadEvidence(
                    new ReviewEvidenceRequest(wanted, 0L, 4096L, cut), CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Unavailable, corruptAnswer.Status);
                Assert.Equal(ReviewFault.Corrupt, corruptAnswer.Fault);
                Assert.True(corruptAnswer.Bytes.IsDefault);
                Assert.Null(corruptAnswer.Content);
                Assert.Equal(0, corrupt.EvidenceOpens);

                //◆ Invariant:    An unwritten Evidence stream beside a complete Commands walk still establishes that
                //◆               no artifact of that identity was accepted.
                CountedRecordSource unwritten = new CountedRecordSource(commands, null, commandFacts, evidenceFacts,
                    FactBytes, 0, RecordReadStatus.Read, RecordFault.Missing, true, 0, -1);
                ReviewEvidenceAnswer lazyAbsent = Retrieval(root, unwritten, limits).ReadEvidence(
                    new ReviewEvidenceRequest(wanted, 0L, 4096L, cut), CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Absent, lazyAbsent.Status);
                Assert.Equal(ReviewFault.Missing, lazyAbsent.Fault);
                Assert.True(lazyAbsent.Bytes.IsDefault);
                Assert.Equal(1, unwritten.CommandOpens);
                Assert.Equal(0, unwritten.EvidenceOpens);
                Assert.Equal(1, unwritten.Closes);

                //◆ Invariant:    A final selection naming its own Evidence prefix keeps the refusal it already had
                //◆               under the same aggregate damage.
                CountedRecordSource selected = new CountedRecordSource(commands, null, commandFacts, evidenceFacts,
                    FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 0, -1,
                    ReviewFacts.Finalized(evidence), commands);
                ReviewEvidenceAnswer finalAnswer = Retrieval(root, selected, limits).ReadEvidence(
                    new ReviewEvidenceRequest(wanted, 0L, 4096L, cut), CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Unavailable, finalAnswer.Status);
                Assert.Equal(ReviewFault.Incomplete, finalAnswer.Fault);
                Assert.True(finalAnswer.Bytes.IsDefault);
                Assert.Null(finalAnswer.Content);
            });
        }

        //◆ Scope:        Bind one retrieval to its own admission and the real payload owner at the case's physical
        //◆               read root.
        private static ReviewRetrieval Retrieval(QualifiedPayloadRoot root, IRecordRead source, ReviewReadLimits limits)
        {
            return new ReviewRetrieval(root.Physical, source, new QualifiedPayloadFiles(TimeProvider.System),
                new ReadAdmission(limits), new UnconsultedAssessments(), new UnconsultedAssessments(), limits);
        }

        //◆ Scope:
        //◆   Covers:     Check textual address refusal, changed content and ended cuts, with healthy use afterward.
        //◆   Excludes:   Physical reparse-point resolution or allocation measurement.
        [Fact]
        public void QualifiedPayloadFiles_RefusesAnEscapingForeignChangedOrLapsedRangeBeforeServingAnyByte()
        {
            new QualifiedPayloadRoot("payload-refusals").Run(root =>
            {
                byte[] payload = QualifiedPayloadRoot.Pattern(32);
                ContentBinding accepted = root.WritePayload(PayloadPath, payload);
                QualifiedPayloadFiles payloads = new QualifiedPayloadFiles(TimeProvider.System);
                MonotonicCut cut = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromMinutes(2));

                Assert.Equal(PayloadReadStatus.Refused, payloads.Read(root.Physical, root.Binding,
                    "..\\outside.mp4", accepted, 0L, 4096L, cut, CancellationToken.None).Status);
                Assert.Equal(PayloadReadStatus.Refused, payloads.Read(root.Physical, root.Binding,
                    "C:\\Windows\\System32\\drivers\\etc\\hosts", accepted, 0L, 4096L, cut,
                    CancellationToken.None).Status);
                ExecutionBinding foreign = new ExecutionBinding(root.Binding.Root, "..\\other", "act-1");
                Assert.Equal(PayloadReadStatus.Refused, payloads.Read(root.Physical, foreign,
                    PayloadPath, accepted, 0L, 4096L, cut, CancellationToken.None).Status);

                PayloadRead missing = payloads.Read(root.Physical, root.Binding, "evidence/not-written.mp4",
                    accepted, 0L, 4096L, cut, CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Absent, missing.Status);
                Assert.Null(missing.Bytes);

                PayloadRead otherLength = payloads.Read(root.Physical, root.Binding, PayloadPath,
                    new ContentBinding(999, accepted.Sha256), 0L, 4096L, cut, CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Changed, otherLength.Status);
                Assert.Null(otherLength.Bytes);
                Assert.NotNull(otherLength.Actual);
                Assert.Equal(payload.Length, otherLength.Actual.Length);
                Assert.Null(otherLength.Actual.Sha256);

                PayloadRead otherDigest = payloads.Read(root.Physical, root.Binding, PayloadPath,
                    new ContentBinding(payload.Length, QualifiedPayloadRoot.Sha256Hex(QualifiedPayloadRoot.Pattern(31))),
                    0L, 4096L, cut, CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Changed, otherDigest.Status);
                Assert.Null(otherDigest.Bytes);
                Assert.False(otherDigest.WholeDigestMatched);
                Assert.Equal(accepted.Sha256, otherDigest.Actual.Sha256);

                //◆ Invariant:    Changed bytes outside the returned slice invalidate the same whole-file digest.
                byte[] damaged = (byte[])payload.Clone();
                damaged[damaged.Length - 1] ^= 1;
                try
                {
                    root.WritePayload(PayloadPath, damaged);
                    PayloadRead changedRange = payloads.Read(root.Physical, root.Binding, PayloadPath, accepted,
                        0L, 2L, cut, CancellationToken.None);
                    Assert.Equal(PayloadReadStatus.Changed, changedRange.Status);
                    Assert.Null(changedRange.Bytes);
                    Assert.False(changedRange.WholeDigestMatched);
                    Assert.Equal(QualifiedPayloadRoot.Sha256Hex(damaged), changedRange.Actual.Sha256);
                }
                finally { root.WritePayload(PayloadPath, payload); }

                MonotonicCut lapsed = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero);
                Assert.Equal(PayloadReadStatus.Expired, payloads.Read(root.Physical, root.Binding,
                    "evidence/not-written.mp4", accepted, 0L, 4096L, lapsed, CancellationToken.None).Status);
                using (CancellationTokenSource withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    Assert.Equal(PayloadReadStatus.Cancelled, payloads.Read(root.Physical, root.Binding,
                        "evidence/not-written.mp4", accepted, 0L, 4096L, cut, withdrawn.Token).Status);
                }

                PayloadRead healthy = payloads.Read(root.Physical, root.Binding, PayloadPath, accepted, 0L, 4096L,
                    cut, CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Read, healthy.Status);
                Assert.Equal<byte>(payload, healthy.Bytes);
                Assert.True(healthy.WholeDigestMatched);
                Assert.Equal(ReaderCloseStatus.Retired, payloads.Retire(cut, CancellationToken.None).Status);
            });
        }

        [Fact]
        public void QualifiedPayloadFiles_ExpiresDuringVerificationAndThenServesAVerifiedCrossBlockRange()
        {
            new QualifiedPayloadRoot("payload-verification-cut").Run(root =>
            {
                byte[] payload = QualifiedPayloadRoot.Pattern(3 * 65536);
                ContentBinding accepted = root.WritePayload(PayloadPath, payload);
                var clock = new AdvancingReadClock();
                var payloads = new QualifiedPayloadFiles(clock);

                var shortCut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromMilliseconds(4));
                PayloadRead expired = payloads.Read(root.Physical, root.Binding, PayloadPath, accepted,
                    65535L, 2L, shortCut, CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Expired, expired.Status);
                Assert.Null(expired.Bytes);
                Assert.Null(expired.WholeDigestMatched);

                var ample = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                PayloadRead healthy = payloads.Read(root.Physical, root.Binding, PayloadPath, accepted,
                    65535L, 2L, ample, CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Read, healthy.Status);
                Assert.Equal<byte>(new byte[] { payload[65535], payload[65536] }, healthy.Bytes);
                Assert.True(healthy.WholeDigestMatched);
                Assert.Equal(ReaderCloseStatus.Retired, payloads.Retire(ample, CancellationToken.None).Status);
            });
        }

        //◆ Scope:        Expire upon observed native acquisition before a mismatching length can be returned.
        [Fact]
        public void QualifiedPayloadFiles_AppliesTheOriginalCutAfterAcquireBeforeReadingLength()
        {
            CheckPayloadCut(true);
        }

        //◆ Scope:        Expire upon observed real handle release after successful verification, then read healthily.
        [Fact]
        public void QualifiedPayloadFiles_AppliesTheOriginalCutAfterActualCleanup()
        {
            CheckPayloadCut(false);
        }

        private static void CheckPayloadCut(bool afterAcquire)
        {
            new QualifiedPayloadRoot("payload-acquire-close-cut").Run(root =>
            {
                byte[] bytes = QualifiedPayloadRoot.Pattern(32);
                ContentBinding accepted = root.WritePayload(PayloadPath, bytes);
                PayloadCutClock clock = root.CutClock(PayloadPath);
                QualifiedPayloadFiles payloads = new QualifiedPayloadFiles(clock);
                root.RegisterRetirement(() => payloads.Retire(
                    new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None));
                clock.Arm(afterAcquire, !afterAcquire);
                MonotonicCut cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                ContentBinding requested = afterAcquire
                    ? new ContentBinding(accepted.Length + 1, accepted.Sha256) : accepted;
                PayloadRead expired = payloads.Read(root.Physical, root.Binding, PayloadPath, requested,
                    0, 32, cut, CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Expired, expired.Status);
                Assert.True(clock.SawOpen);
                if (!afterAcquire) Assert.True(clock.SawClose);
                Assert.Null(expired.Bytes);
                Assert.Null(expired.Actual);
                Assert.Null(expired.WholeDigestMatched);

                clock.Arm(false, false);
                MonotonicCut healthyCut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                PayloadRead healthy = payloads.Read(root.Physical, root.Binding, PayloadPath, accepted,
                    0, 32, healthyCut, CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Read, healthy.Status);
                Assert.Equal<byte>(bytes, healthy.Bytes);
                Assert.True(healthy.WholeDigestMatched);
                Assert.Equal(ReaderCloseStatus.Retired, payloads.Retire(healthyCut, CancellationToken.None).Status);
            });
        }

        private sealed class AdvancingReadClock : TimeProvider
        {
            private long timestamp;
            public override long TimestampFrequency => 1000;
            public override long GetTimestamp() => timestamp++;
        }

        private const string PayloadPath = "evidence/art-1.mp4";

        private static ArtifactReference Artifact(ExecutionBinding binding, ArtifactRole role, string identity,
            ContentBinding content)
        {
            return new ArtifactReference(binding, role, identity, "video/mp4", "mp4-baseline-v1", content);
        }

        //◆ Invariant:    Feed back every continuation under an independent iteration limit. Check row caps and
        //◆               per-group order without relying on incidental page boundaries.
        private static List<string> Course(IReviewRead read, ExecutionBinding binding, ReviewFilter filter, int items, long bytes, MonotonicCut cut)
        {
            List<string> collected = new List<string>();
            string token = null;
            for (int page = 0; page < 64; page++)
            {
                ReviewSlice slice = read.ReadReview(
                    new ReadReviewRequest(binding, filter, items, bytes, token, cut), CancellationToken.None);
                Assert.True(slice.Status == ReviewStatus.Found || slice.Status == ReviewStatus.Partial, slice.Reason);
                int before = collected.Count;
                if (!slice.Timeline.IsDefault)
                    for (int i = 0; i < slice.Timeline.Length; i++)
                        collected.Add("T:" + slice.Timeline[i].Command.Admission.Reference.AdmissionId);
                if (!slice.Gaps.IsDefault)
                    for (int i = 0; i < slice.Gaps.Length; i++) collected.Add("G:" + slice.Gaps[i].Identity);
                if (!slice.Index.IsDefault)
                    for (int i = 0; i < slice.Index.Length; i++) collected.Add("I:" + slice.Index[i].Identity);
                if (!slice.Triggers.IsDefault)
                    for (int i = 0; i < slice.Triggers.Length; i++) collected.Add("X:" + slice.Triggers[i].Identity);
                Assert.InRange(collected.Count - before, 1, items);
                if (slice.After == null) return collected;
                Assert.NotEqual(token, slice.After);
                token = slice.After;
            }
            Assert.True(false, "the continuation course did not terminate within its bound");
            return collected;
        }

        private static List<string> Only(List<string> collected, string tag)
        {
            List<string> selected = new List<string>();
            for (int i = 0; i < collected.Count; i++)
                if (collected[i].StartsWith(tag, StringComparison.Ordinal))
                    selected.Add(collected[i].Substring(tag.Length));
            return selected;
        }

        private static List<string> Identities(ImmutableArray<TriggerFact> triggers)
        {
            List<string> identities = new List<string>();
            for (int i = 0; i < triggers.Length; i++) identities.Add(triggers[i].Identity);
            return identities;
        }

        private static void Refused(ReviewSlice slice)
        {
            Assert.Equal(ReviewStatus.Unavailable, slice.Status);
            Assert.Equal(ReviewFault.Changed, slice.Fault);
            Assert.Null(slice.After);
            Assert.True(slice.Timeline.IsDefault);
        }
    }
}
