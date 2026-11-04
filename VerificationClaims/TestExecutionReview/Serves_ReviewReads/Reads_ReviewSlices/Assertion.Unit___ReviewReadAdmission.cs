//◆ Holds the aggregate metadata bound, keyset continuation, derived trigger and reader-custody claims of one read.
//◆ Best-known arts: boundary-value testing; explicit resource lifetime.
//◇ Minimal sufficiency: Output page size cannot replace a bound on the actual retained metadata fold.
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
        //◆ The frozen allowance these scenarios record, so a boundary expectation is a literal, not a restatement.
        private const int FrozenSoftFailureMaximum = 2;

        //◆ Use the actual finite configured metadata limit; a tiny returned page cannot hide an oversized fold.
        [Fact]
        public void ReadReview_AdmitsHealthyFoldAndRefusesAggregateMetadataBeyondConfiguredProfile()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));

            //◆ An activation row precedes the admitted results, as production records them; it belongs to the
            //◆ overview, so the fold must skip it without charging. Two observed source-loss gaps each also yield
            //◆ one derived degradation trigger.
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
            //◆ The real composition is used, so the real qualified-payload owner is wired: a rows read that fetched
            //◆ an unrequested payload would reach its owed Read and fail here.
            UnitFactory.Create(ReviewFacts.Root(), healthySource, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(2, 64, 20, 65536, 2, 1024), TimeProvider.System, out healthyRead, out healthyRetirement);

            ReviewFilter unconstrained = ReviewFacts.Unconstrained();
            ReviewSlice healthy = healthyRead.ReadReview(
                new ReadReviewRequest(binding, unconstrained, 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, healthy.Status);
            Assert.Equal(ReviewFault.None, healthy.Fault);
            Assert.Null(healthy.After);
            //◆ Both sources were read whole and every group is established, so nothing is owed in the reason.
            Assert.Null(healthy.Reason);
            //◆ A timeline position is that stream's own immutable sequence, not a derived coordinate.
            Assert.Equal(5, healthy.Timeline.Length);
            Assert.Equal(1L, healthy.Timeline[0].Position);
            Assert.Equal("adm-1", healthy.Timeline[0].Command.Admission.Reference.AdmissionId);
            Assert.Equal(3L, healthy.Timeline[2].Position);
            Assert.Equal(2, healthy.Gaps.Length);
            Assert.Equal("gap-0", healthy.Gaps[0].Identity);
            Assert.Equal("gap-2", healthy.Gaps[1].Identity);
            //◆ A recorded JobId names an encoded output; without one the artifact is an accepted still. Neither row
            //◆ claims the bytes are still on disk, because nothing was stat'ed.
            Assert.Equal(2, healthy.Index.Length);
            Assert.Equal(ArtifactRole.VideoOutput, healthy.Index[0].Role);
            Assert.Equal(ArtifactRole.AdmittedStill, healthy.Index[1].Role);
            Assert.Equal(ArtifactAvailability.Unknown, healthy.Index[0].Availability);
            Assert.Equal("sha-art-1", healthy.Index[0].Artifact.Content.Sha256);
            Assert.Equal(0, healthy.Jobs.Length);
            //◆ One trigger per observed source-loss gap, named by its own source coordinate and keeping the gap's
            //◆ recorded keys. Nothing else in this stream qualifies.
            Assert.Equal(2, healthy.Triggers.Length);
            Assert.Equal("E:0", healthy.Triggers[0].Identity);
            Assert.Equal("E:2", healthy.Triggers[1].Identity);
            Assert.Equal(TriggerClass.EvidenceDegradation, healthy.Triggers[0].Class);
            Assert.Equal("gap-0", healthy.Triggers[0].GapIds[0]);
            Assert.Equal("window-01", healthy.Triggers[0].WindowIds[0]);
            Assert.Equal(0L, healthy.UnknownExcluded);
            //◆ The answer is bound to the exact prefixes the record returned, with the non-ASCII digest unchanged.
            Assert.Equal("commands-source-01", healthy.Source.Commands.SourceId);
            Assert.Equal("chain-commands-é", healthy.Source.Commands.ChainDigest);
            Assert.Equal("evidence-source-01", healthy.Source.Evidence.SourceId);
            Assert.False(healthy.Source.Final);
            Assert.Same(unconstrained, healthy.Applied);

            //◆ One reader at a time, each closed, and every page asked for no more than the configured source page.
            Assert.False(healthySource.Stacked);
            Assert.Equal(1, healthySource.CommandOpens);
            Assert.Equal(1, healthySource.EvidenceOpens);
            Assert.Equal(2, healthySource.Closes);
            Assert.Equal(1, healthySource.SourceReads);
            Assert.True(healthySource.LargestFactsAsked <= 2);
            Assert.True(healthySource.LargestBytesAsked <= 1024);
            Assert.True(healthySource.TotalBytesAsked <= 65536);

            //◆ Now the oversized fold: eight artifacts, no timeline rows, and a filter constraining availability to
            //◆ a value no fact establishes, so every candidate is materialized, charged and excluded.
            CountedRecordSource foldSource = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 512, 3), ReviewFacts.Evidence(binding, 8192, 7),
                ImmutableArray.Create(ReviewFacts.Activation(0), ReviewFacts.Activation(1),
                    ReviewFacts.Activation(2), ReviewFacts.Activation(3)),
                ImmutableArray.Create(ReviewFacts.Artifact(0, "art-0", "job-0"), ReviewFacts.Artifact(1, "art-1", "job-1"),
                    ReviewFacts.Artifact(2, "art-2", "job-2"), ReviewFacts.Artifact(3, "art-3", "job-3"),
                    ReviewFacts.Artifact(4, "art-4", "job-4"), ReviewFacts.Artifact(5, "art-5", "job-5"),
                    ReviewFacts.Artifact(6, "art-6", "job-6"), ReviewFacts.Artifact(7, "art-7", "job-7")),
                FactBytes);
            IReviewRead boundedRead;
            IReviewRetirement boundedRetirement;
            UnitFactory.Create(ReviewFacts.Root(), foldSource, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 3, 2, 65536, 4, 1024), TimeProvider.System, out boundedRead, out boundedRetirement);

            ReviewFilter retainedOnly = ReviewFacts.RetainedOnly();
            ReviewSlice refused = boundedRead.ReadReview(
                new ReadReviewRequest(binding, retainedOnly, 2, 65536, null, cut), CancellationToken.None);

            //◆ Capacity exhaustion is Unavailable/Capacity with no usable rows and nothing established, not a
            //◆ truncated success. The page this request would have returned was empty, and that cannot excuse the
            //◆ oversized fold.
            Assert.Equal(ReviewStatus.Unavailable, refused.Status);
            Assert.Equal(ReviewFault.Capacity, refused.Fault);
            Assert.True(refused.Index.IsDefault);
            Assert.True(refused.Timeline.IsDefault);
            Assert.True(refused.Jobs.IsDefault);
            Assert.True(refused.Triggers.IsDefault);
            Assert.True(refused.Gaps.IsDefault);
            Assert.Equal(0L, refused.UnknownExcluded);
            //◆ It still names where to resume, so a fold budget smaller than the excluded run cannot make this
            //◆ position permanently unreadable.
            Assert.NotNull(refused.After);
            Assert.Equal(2, foldSource.Closes);
            Assert.False(foldSource.Stacked);

            //◆ Fed back, the refusal advances: a second refusal names a strictly later position, and the course
            //◆ reaches a page that is not truncated at all.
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

            //◆ The single admitted slot was released throughout, so a read with a filter that matches progresses:
            //◆ two rows within the same fold budget, and a continuation for the rest.
            ReviewSlice followUp = boundedRead.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.Unconstrained(), 2, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, followUp.Status);
            Assert.Equal(2, followUp.Index.Length);
            Assert.Equal("art-0", followUp.Index[0].Identity);
            Assert.Equal("art-1", followUp.Index[1].Identity);
            Assert.NotNull(followUp.After);
            Assert.False(foldSource.Stacked);
        }

        //◆ Each trigger is a derived view of one qualifying recorded row and nothing else becomes one. Both sides of
        //◆ the frozen allowance, an unrecorded failure time, a neutral classification, a succeeded result, an own
        //◆ closure, an encoder exit, an unconfirmed observation, an ordinary cleanup row, the three gap kinds that
        //◆ establish no original loss, a deferred job and a derived per-window shortage are all controls here.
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
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 128, 64, 262144, 8, 8192), TimeProvider.System, out read, out retirement);

            ReviewSlice slice = read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.Unconstrained(), 64, 262144, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, slice.Status);
            Assert.Null(slice.Reason);
            Assert.Null(slice.After);
            //◆ Twelve timeline rows (the activation row is not one), five gap rows, two job rows and the one frame
            //◆ of the shortage window: every raw row is still its own group's row and only some are triggers.
            Assert.Equal(12, slice.Timeline.Length);
            Assert.Equal(5, slice.Gaps.Length);
            Assert.Equal(2, slice.Jobs.Length);
            Assert.Equal(1, slice.Index.Length);

            Assert.Equal(10, slice.Triggers.Length);
            Assert.Equal(new List<string> { "C:1", "C:2", "C:3", "C:6", "C:7", "C:8", "E:0", "E:3", "E:4", "E:5" },
                Identities(slice.Triggers));
            Assert.Equal(TriggerClass.BlockingFailure, slice.Triggers[0].Class);
            //◆ Equal to the frozen maximum is still within the allowance; one more crosses it.
            Assert.Equal(TriggerClass.ContinuedFailure, slice.Triggers[1].Class);
            Assert.Equal(TriggerClass.ContinuationThreshold, slice.Triggers[2].Class);
            Assert.Equal(TriggerClass.ExecutionTimeout, slice.Triggers[4].Class);
            Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, slice.Triggers[5].Class);
            Assert.Equal(TriggerClass.EvidenceDegradation, slice.Triggers[6].Class);
            Assert.Equal(TriggerClass.EvidenceDegradation, slice.Triggers[9].Class);

            //◆ The observed time is the result's own observation, never the admission start, and never invented.
            Assert.Equal("adm-1", slice.Triggers[0].Command.AdmissionId);
            Assert.Equal(1L + ReviewFacts.ObservationOffset, slice.Triggers[0].Observed.SourceTick);
            Assert.Null(slice.Triggers[3].Observed);
            //◆ A lifecycle trigger keeps that row's recorded identity and its own observation.
            Assert.Equal("lc-7", slice.Triggers[4].LifecycleIdentity);
            Assert.Equal(7L + ReviewFacts.LifecycleOffset, slice.Triggers[4].Observed.SourceTick);
            Assert.Equal("lc-8", slice.Triggers[5].LifecycleIdentity);
            //◆ A gap trigger keeps the gap's own identity and recorded window key; a job trigger keeps the job key
            //◆ and claims no command attribution.
            Assert.Equal("gap-0", slice.Triggers[6].GapIds[0]);
            Assert.Equal("window-01", slice.Triggers[6].WindowIds[0]);
            Assert.Equal("job-5", slice.Triggers[9].JobIds[0]);
            Assert.Null(slice.Triggers[9].Command);
            //◆ Links no recorded key established stay unestablished rather than guessed from coexistence.
            Assert.True(slice.Triggers[0].WindowIds.IsDefault);
            Assert.True(slice.Triggers[5].GapIds.IsDefault);

            //◆ A trigger filter is honoured, not silently ignored: naming one derived identity selects that row.
            ReviewSlice selected = read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.TriggersNamed("C:3"), 64, 262144, null, cut), CancellationToken.None);
            Assert.Equal(1, selected.Triggers.Length);
            Assert.Equal("C:3", selected.Triggers[0].Identity);
        }

        //◆ Without a recorded frozen allowance a continuation-permitted failure stays unclassified and is disclosed;
        //◆ no default allowance is assumed. A blocking failure in the same stream needs no allowance and still
        //◆ classifies, so the absence costs only what it must.
        [Fact]
        public void ReadReview_LeavesAContinuationPermittedFailureUnclassifiedWithNoRecordedFrozenMaximum()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            //◆ A stream with no activation row is a faulted source, not a healthy one, so the case says so.
            CountedRecordSource source = new CountedRecordSource(
                ReviewFacts.Commands(binding, 4096, 1), ReviewFacts.Evidence(binding, 2048, 0),
                ImmutableArray.Create(
                    ReviewFacts.FailedResult(0, "adm-0", EffectiveClassification.ContinuationPermitted, 1, true),
                    ReviewFacts.FailedResult(1, "adm-1", EffectiveClassification.Blocking, 0, true)),
                ImmutableArray.Create(ReviewFacts.Gap(0, "gap-0")),
                FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 0, -1);
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 20, 65536, 4, 1024), TimeProvider.System, out read, out retirement);

            ReviewSlice slice = read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.Unconstrained(), 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Partial, slice.Status);
            Assert.Equal(ReviewFault.Incomplete, slice.Fault);
            Assert.Equal(2, slice.Timeline.Length);
            Assert.Contains("frozen soft-failure maximum", slice.Reason);
            Assert.Equal(1, slice.Triggers.Length);
            Assert.Equal("C:1", slice.Triggers[0].Identity);
            Assert.Equal(TriggerClass.BlockingFailure, slice.Triggers[0].Class);
            //◆ The Evidence source was never reached, so its groups are unknown rather than empty.
            Assert.True(slice.Gaps.IsDefault);
            Assert.Equal(0, source.EvidenceOpens);
        }

        //◆ Every row is delivered exactly once, in source order, across both streams, through a window wider than
        //◆ the page and through a gap row whose derived trigger is its own item, under a fold budget smaller than
        //◆ that window. A constant continuation, a wrong within-fact ordinal or a skipped first Evidence row all
        //◆ break the totals, the per-group order or the termination.
        [Fact]
        public void ReadReview_PagesEveryRowOnceThroughFedBackContinuationsAcrossBothStreamsAndAWideWindow()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            //◆ Non-contiguous sequences, independently assigned: a served count could not stand in for them.
            CountedRecordSource source = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 4096, 9), ReviewFacts.Evidence(binding, 8192, 11),
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                    ReviewFacts.Result(4, "adm-4"), ReviewFacts.Result(9, "adm-9")),
                ImmutableArray.Create(ReviewFacts.Gap(2, "gap-2"), ReviewFacts.Window(5, "win-5", 7),
                    ReviewFacts.Artifact(11, "art-11", "job-11")),
                FactBytes);
            IReviewRead read;
            IReviewRetirement retirement;
            //◆ Four retained fold entries over a seven-frame window: the configuration that previously wedged.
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
            //◆ Each page closed every reader it opened.
            Assert.Equal(source.CommandOpens + source.EvidenceOpens, source.Closes);

            //◆ The supported window size: 404 frames must not defeat a two-row page, and the second page must
            //◆ continue at the exact next frame rather than restart the fact.
            CountedRecordSource wide = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 512, 0), ReviewFacts.Evidence(binding, 1048576, 0),
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum)),
                ImmutableArray.Create(ReviewFacts.Window(0, "win-big", ReviewFacts.MaximumFramesPerWindow)),
                FactBytes);
            IReviewRead wideRead;
            IReviewRetirement wideRetirement;
            UnitFactory.Create(ReviewFacts.Root(), wide, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 4, 2, 65536, 2, 1024), TimeProvider.System, out wideRead, out wideRetirement);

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

        //◆ A bound source page whose cut ended keeps the rows it folded and the exact position to resume from, so a
        //◆ fresh budget continues the same immutable prefix instead of losing it. The retry also shows the frozen
        //◆ allowance surviving a continuation: the same forward pass delivers the activation row again.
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
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 20, 65536, 2, 1024), TimeProvider.System, out read, out retirement);

            ReviewFilter filter = ReviewFacts.Unconstrained();
            ReviewSlice expired = read.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Expired, expired.Status);
            Assert.Equal(1, expired.Timeline.Length);
            Assert.Equal("adm-1", expired.Timeline[0].Command.Admission.Reference.AdmissionId);
            //◆ The resume position is retained rather than silently lost with the cut.
            Assert.NotNull(expired.After);

            ReviewSlice retry = read.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, expired.After, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, retry.Status);
            Assert.Null(retry.After);
            //◆ Exactly the rows the expired page did not deliver, with no row repeated.
            Assert.Equal(2, retry.Timeline.Length);
            Assert.Equal("adm-2", retry.Timeline[0].Command.Admission.Reference.AdmissionId);
            Assert.Equal("adm-3", retry.Timeline[1].Command.Admission.Reference.AdmissionId);
            Assert.Equal(1, retry.Gaps.Length);
            //◆ The activation row the retry walked past supplied the allowance, so the continuation-permitted
            //◆ failure classifies without a second activation read.
            Assert.Equal(2, retry.Triggers.Length);
            Assert.Equal("C:2", retry.Triggers[0].Identity);
            Assert.Equal(TriggerClass.ContinuedFailure, retry.Triggers[0].Class);
            Assert.Equal("E:0", retry.Triggers[1].Identity);
        }

        //◆ A continuation binds to exactly the source pair, filter and keyset shape it was formed under; anything
        //◆ else is refused rather than floated forward onto other data.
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

            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(),
                CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes),
                new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 2, 65536, 2, 1024), TimeProvider.System, out read, out retirement);
            ReviewSlice page = read.ReadReview(
                new ReadReviewRequest(binding, filter, 2, 65536, null, cut), CancellationToken.None);
            Assert.NotNull(page.After);

            //◆ Positive control first: the token it actually issued is accepted and advances.
            ReviewSlice accepted = read.ReadReview(
                new ReadReviewRequest(binding, filter, 2, 65536, page.After, cut), CancellationToken.None);
            Assert.NotEqual(ReviewStatus.Unavailable, accepted.Status);
            Assert.Equal("adm-3", accepted.Timeline[0].Command.Admission.Reference.AdmissionId);

            //◆ Another filter over the same sources.
            Refused(read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.VideoOutputOnly(), 2, 65536, page.After, cut), CancellationToken.None));

            //◆ A rewritten chain digest on the same stream: the original is changed, so the token cannot bind.
            IReviewRead changedRead;
            IReviewRetirement changedRetirement;
            UnitFactory.Create(ReviewFacts.Root(),
                CountedRecordSource.Healthy(ReviewFacts.WithOtherDigest(commands), evidence, commandFacts, evidenceFacts, FactBytes),
                new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 2, 65536, 2, 1024), TimeProvider.System, out changedRead, out changedRetirement);
            Refused(changedRead.ReadReview(
                new ReadReviewRequest(binding, filter, 2, 65536, page.After, cut), CancellationToken.None));

            //◆ Malformed keyset shapes: a fourth field, a nondigit, a missing field and an empty position.
            Refused(read.ReadReview(new ReadReviewRequest(binding, filter, 2, 65536, page.After + "|9", cut), CancellationToken.None));
            Refused(read.ReadReview(new ReadReviewRequest(binding, filter, 2, 65536, page.After + "x", cut), CancellationToken.None));
            Refused(read.ReadReview(new ReadReviewRequest(binding, filter, 2, 65536,
                page.After.Substring(0, page.After.LastIndexOf('|')), cut), CancellationToken.None));
            Refused(read.ReadReview(new ReadReviewRequest(binding, filter, 2, 65536, "not-a-continuation", cut), CancellationToken.None));
        }

        //◆ Damage beside a readable Commands prefix keeps the Commands rows, and the Evidence groups it never read
        //◆ come back unknown rather than as established empty ones. The owner keeps serving afterwards.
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

            //◆ An incomplete tail reported beside a usable Commands prefix.
            CountedRecordSource damaged = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 0, -1);
            IReviewRead damagedRead;
            IReviewRetirement damagedRetirement;
            UnitFactory.Create(ReviewFacts.Root(), damaged, new UnconsultedAssessments(), new UnconsultedAssessments(),
                limits, TimeProvider.System, out damagedRead, out damagedRetirement);
            ReviewSlice tail = damagedRead.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Partial, tail.Status);
            Assert.Equal(ReviewFault.Incomplete, tail.Fault);
            Assert.Equal(2, tail.Timeline.Length);
            Assert.True(tail.Index.IsDefault);
            Assert.True(tail.Jobs.IsDefault);
            Assert.True(tail.Gaps.IsDefault);
            //◆ No command row here qualifies, and the unread Evidence is named rather than read as "no triggers".
            Assert.Equal(0, tail.Triggers.Length);
            Assert.Contains("Evidence", tail.Reason);
            Assert.Equal(0, damaged.EvidenceOpens);
            Assert.Equal(1, damaged.Closes);

            //◆ An unreadable Evidence stream that still hands back a live handle: the status is reported and that
            //◆ handle's custody is honored anyway.
            CountedRecordSource unavailable = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.None, false, 0, -1);
            IReviewRead unavailableRead;
            IReviewRetirement unavailableRetirement;
            UnitFactory.Create(ReviewFacts.Root(), unavailable, new UnconsultedAssessments(), new UnconsultedAssessments(),
                limits, TimeProvider.System, out unavailableRead, out unavailableRetirement);
            ReviewSlice lost = unavailableRead.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Partial, lost.Status);
            Assert.Equal(2, lost.Timeline.Length);
            Assert.True(lost.Index.IsDefault);
            Assert.Equal(1, unavailable.EvidenceOpens);
            Assert.Equal(2, unavailable.Closes);

            //◆ Healthy follow-up on the same owner: the slot was released and the usable rows come back again.
            ReviewSlice again = unavailableRead.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Partial, again.Status);
            Assert.Equal(2, again.Timeline.Length);
            Assert.Equal("adm-1", again.Timeline[0].Command.Admission.Reference.AdmissionId);
            Assert.Equal(2, unavailable.CommandOpens);
            Assert.False(unavailable.Stacked);
        }

        //◆ The symmetric case: a continuation that resumes past Commands entirely (because an earlier page
        //◆ already delivered every one of its rows and filled exactly on the last one) must still return the
        //◆ Evidence session diagnostics row this exact page genuinely folds, never withhold it merely because
        //◆ Commands was not touched THIS page. Combined completeness is a separate, honestly-reported question
        //◆ (the first page's own Reason names the Evidence it has not yet reached); it is never answered by
        //◆ discarding a row a stream actually established.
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
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 2, 65536, 8, 8192), TimeProvider.System, out read, out retirement);

            //◆ Commands' own two timeline rows fill this 2-item page exactly as its own stream reaches a clean
            //◆ End, so Evidence is never opened this page: the known Commands rows still come back, and the
            //◆ unopened Evidence is named rather than read as an established empty source.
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

            //◆ The fed-back continuation resumes directly into Evidence: Commands is not reopened, and the one
            //◆ genuinely-folded session diagnostics row comes back known, correctly attributed by Stream, with
            //◆ every other group now actually established too (nothing left unread).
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

        //◆ A filter dimension constrains only the groups whose rows carry that member. Every assertion below names
        //◆ UnknownExcluded as well as row counts, because that one number distinguishes an unknown applicable
        //◆ member from a known nonmatch and must not absorb an inapplicable dimension.
        [Fact]
        public void ReadReview_AppliesEachFilterDimensionOnlyToTheGroupsWhoseRowsCarryIt()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            //◆ Five timeline rows whose own sessions are recorded through all three members by kind, one of them
            //◆ not recorded at all; three gaps with a named window, a different window and none; two index rows of
            //◆ different roles; one job. No command row qualifies as a trigger, so the four triggers are the three
            //◆ gaps and the irrecoverable job. The diagnostics row is now its own Evidence fact, after the job,
            //◆ so it shares no sequence with any Commands row.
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
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 128, 64, 262144, 8, 8192), TimeProvider.System, out read, out retirement);

            //◆ Roles reaches the index alone. The other four groups keep their related rows — a trigger retained
            //◆ under an index-only constraint is the regression this case exists to prevent. The still row is a
            //◆ known nonmatch, so nothing is counted.
            ReviewSlice byRole = read.ReadReview(new ReadReviewRequest(binding,
                ReviewFacts.RolesNamed(ArtifactRole.VideoOutput), 64, 262144, null, cut), CancellationToken.None);
            Assert.Equal(1, byRole.Index.Length);
            Assert.Equal("art-3", byRole.Index[0].Identity);
            Assert.Equal(5, byRole.Timeline.Length);
            Assert.Equal(3, byRole.Gaps.Length);
            Assert.Equal(1, byRole.Jobs.Length);
            Assert.Equal(4, byRole.Triggers.Length);
            Assert.Equal(0L, byRole.UnknownExcluded);

            //◆ Windows reaches the index, the triggers and a gap's own recorded WindowId. The named gap is kept, a
            //◆ different recorded window is a known nonmatch, and a gap with no recorded window is counted. Both
            //◆ index rows and the two triggers with no established window are counted: one plus two plus two.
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

            //◆ Sessions reaches the index and a timeline row's own recorded session, by row kind: the command row's
            //◆ own result observations, the lifecycle row's own session, the diagnostics row's own session. The row
            //◆ that recorded none is counted; the two recording another session are known nonmatches. Gaps, jobs
            //◆ and triggers are untouched.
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

            //◆ GapsOnly is the one group selector: the other four groups are read and select nothing, which is not
            //◆ the same as being unread, and nothing is counted.
            ReviewSlice onlyGaps = read.ReadReview(new ReadReviewRequest(binding,
                ReviewFacts.OnlyGaps(), 64, 262144, null, cut), CancellationToken.None);
            Assert.Equal(3, onlyGaps.Gaps.Length);
            Assert.Equal(0, onlyGaps.Timeline.Length);
            Assert.Equal(0, onlyGaps.Index.Length);
            Assert.Equal(0, onlyGaps.Jobs.Length);
            Assert.Equal(0, onlyGaps.Triggers.Length);
            Assert.Equal(0L, onlyGaps.UnknownExcluded);

            //◆ And the bounded continuation still holds under that selector.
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

        //◆ A Commands timeline row and an Evidence session diagnostics row can share one numeric Position, because
        //◆ each stream counts its own sequence from the same zero. The two must still read back as two distinct
        //◆ rows, each correctly attributed to its OWN stream by TimelineEntry.Stream, never merged or mistaken for
        //◆ one another: no row's own Command/Diagnostics member is ever read off the other stream's row.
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
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 128, 64, 262144, 8, 8192), TimeProvider.System, out read, out retirement);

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

        //◆ A bound source page that cannot fit one fact in the configured source page is capacity exhaustion: no
        //◆ usable partial rows even though rows had already been folded, and no continuation, because the same
        //◆ configured page would refuse the same fact. The work stays bounded and the owner stays healthy.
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

            //◆ Independent positive control first: the same facts and the same configuration, with no fact whose
            //◆ recorded extent exceeds the page, read whole. So what follows is caused by the extent, not the shape.
            IReviewRead controlRead;
            IReviewRetirement controlRetirement;
            UnitFactory.Create(ReviewFacts.Root(),
                CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes),
                new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 20, 65536, 2, 1024), TimeProvider.System, out controlRead, out controlRetirement);
            ReviewSlice control = controlRead.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, control.Status);
            Assert.Equal(3, control.Timeline.Length);
            Assert.Equal(1, control.Gaps.Length);
            Assert.Equal(1, control.Triggers.Length);

            //◆ Now one fact whose recorded extent no 1024-byte source page can fit, reached after a row was already
            //◆ folded from the first page.
            CountedRecordSource refusing = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.None, true, 0, 2);
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), refusing, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 20, 65536, 2, 1024), TimeProvider.System, out read, out retirement);

            ReviewSlice refused = read.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Unavailable, refused.Status);
            Assert.Equal(ReviewFault.Capacity, refused.Fault);
            //◆ The row folded before the refusal is not handed back as a usable partial result.
            Assert.True(refused.Timeline.IsDefault);
            Assert.True(refused.Index.IsDefault);
            Assert.True(refused.Jobs.IsDefault);
            Assert.True(refused.Triggers.IsDefault);
            Assert.True(refused.Gaps.IsDefault);
            Assert.Equal(0L, refused.UnknownExcluded);
            //◆ No continuation is minted, because this configured page cannot make progress on that fact.
            Assert.Null(refused.After);
            //◆ Bounded: the ask never exceeded the configured source page and the budget was never exceeded in
            //◆ total, so no retry loop and no growing allocation stood behind that refusal.
            Assert.True(refusing.LargestBytesAsked <= 1024);
            Assert.True(refusing.TotalBytesAsked <= 65536);
            Assert.Equal(1, refusing.Closes);
            Assert.Equal(0, refusing.EvidenceOpens);
            Assert.False(refusing.Stacked);

            //◆ Healthy afterwards: the slot was released, the refusal repeats honestly rather than wedging into a
            //◆ different state, and every reader it opened was closed.
            ReviewSlice again = read.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, again.Status);
            Assert.Equal(ReviewFault.Capacity, again.Fault);
            Assert.Equal(2, refusing.CommandOpens);
            Assert.Equal(2, refusing.Closes);
            Assert.False(refusing.Stacked);

            //◆ And the fact itself is readable under a source page that fits it, so the refusal was a configured
            //◆ bound honestly reported, not a lost row.
            CountedRecordSource roomy = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.None, true, 0, 2);
            IReviewRead roomyRead;
            IReviewRetirement roomyRetirement;
            UnitFactory.Create(ReviewFacts.Root(), roomy, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 20, 2097152, 2, 524288), TimeProvider.System, out roomyRead, out roomyRetirement);
            ReviewSlice fitted = roomyRead.ReadReview(
                new ReadReviewRequest(binding, filter, 20, 2097152, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, fitted.Status);
            Assert.Equal(3, fitted.Timeline.Length);
            Assert.Equal(1, fitted.Gaps.Length);
        }

        //◆ A page's byte allowance bounds that admitted page, not the replay of a discarded prefix. So a course over
        //◆ a prefix longer than one allowance still reaches its end: the allowance caps how much each page admits,
        //◆ never how far the course can page. Run over a divisible allowance, which previously repeated one
        //◆ continuation forever, and over a non-divisible one, which previously dead-ended blaming the configured
        //◆ source page. Both must deliver the same rows, each exactly once, and terminate.
        [Fact]
        public void ReadReview_PagesPastAPrefixLongerThanOnePageByteAllowance()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            //◆ Ten command facts and three gap facts: more than two asks of two facts can reach, so later pages
            //◆ must replay a prefix wider than one whole allowance to get to their own first row.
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
            //◆ Two facts and 1024 bytes per source page, against recorded extents of 256: the item and fold bounds
            //◆ are deliberately generous so the byte allowance is the only thing shaping each page.
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 128, 64, 65536, 2, 1024), TimeProvider.System, out read, out retirement);

            List<string> expectedTimeline = new List<string>();
            for (int sequence = 1; sequence <= 9; sequence++) expectedTimeline.Add("adm-" + sequence.ToString(CultureInfo.InvariantCulture));
            List<string> expectedGaps = new List<string> { "gap-0", "gap-1", "gap-2" };
            List<string> expectedTriggers = new List<string> { "E:0", "E:1", "E:2" };

            //◆ An exact-multiple source page must advance its resume point without returning unchanged input.
            List<string> divisible = Course(read, binding, ReviewFacts.Unconstrained(), 64, 2048, cut);
            Assert.Equal(15, divisible.Count);
            Assert.Equal(expectedTimeline, Only(divisible, "T:"));
            Assert.Equal(expectedGaps, Only(divisible, "G:"));
            Assert.Equal(expectedTriggers, Only(divisible, "X:"));

            //◆ A remainder smaller than one fact must preserve groups and continuation, not be mistaken for
            //◆ a configured source page too small to hold one fact.
            List<string> remainder = Course(read, binding, ReviewFacts.Unconstrained(), 64, 2300, cut);
            Assert.Equal(divisible, remainder);

            Assert.False(source.Stacked);
            Assert.Equal(source.CommandOpens + source.EvidenceOpens, source.Closes);
        }

        //◆ Retired requires the actual native payload tail to end, not merely a requested stop or elapsed wait.
        //◆ Over a real file: a range's own handle is released by its own close, so retirement joins an ended
        //◆ custody and only then answers Retired; afterwards no further range is admitted, and a repeated
        //◆ retirement does not re-open anything. The owned root's confirmed removal is the independent evidence
        //◆ that no handle remained, since Windows refuses to delete a folder holding an open file.
        //◇ The unreturned-close branch is not exercised here: forcing a real close not to return would mean
        //◇ inducing an OS stall, which this case will not do. The Owed-then-Retired progression under a
        //◇ controlled hold is proved for the retained record reader by its own Fact above, on a controlled
        //◇ subject that is labelled as one; this Fact is the native half it could not reach.
        [Fact]
        public void Retire_RemainsOwedUntilQualifiedPayloadNativeCustodyEnds()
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

                //◆ The native custody of that range actually ended with its own close, so this is a joined
                //◆ custody rather than a stop request reported as ended work.
                ReaderCloseAnswer retired = payloads.Retire(cut, CancellationToken.None);
                Assert.Equal(ReaderCloseStatus.Retired, retired.Status);
                Assert.Equal(RecordFault.None, retired.Fault);

                //◆ No further range starts once this owner is retired: a later open would hide custody that
                //◆ retirement has already promised to have joined.
                PayloadRead afterwards = payloads.Read(root.Physical, root.Binding, PayloadPath, accepted, 0L, 4096L,
                    cut, CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Refused, afterwards.Status);
                Assert.Null(afterwards.Bytes);

                //◆ Drained stays drained, and a repeated retirement neither re-opens nor re-answers Owed.
                Assert.Equal(ReaderCloseStatus.Retired, payloads.Retire(cut, CancellationToken.None).Status);
            });
        }

        //◆ Managed scope only: a controlled Commands reader answers Owed, so the handle stays retained and each
        //◆ retirement asks that same reader again until it actually answers Retired. This is the retained-handle
        //◆ protocol, not proof about a real file: the native tail belongs to the owed Fact above.
        [Fact]
        public void Retire_RetriesAControlledRetainedReaderCloseUntilItActuallyReportsRetired()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            //◆ Two Owed answers: the close during the read, then the first retirement's retry.
            CountedRecordSource source = new CountedRecordSource(
                ReviewFacts.Commands(binding, 512, 2), ReviewFacts.Evidence(binding, 512, 0),
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum),
                    ReviewFacts.Result(1, "adm-1"), ReviewFacts.Result(2, "adm-2")),
                ImmutableArray.Create(ReviewFacts.Gap(0, "gap-0")),
                FactBytes, 2, RecordReadStatus.Read, RecordFault.None, true, 0, -1);
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 64, 20, 65536, 4, 1024), TimeProvider.System, out read, out retirement);

            //◆ The rows are valid, but the read cannot claim a clean close, so it is Partial with an I/O fault, and
            //◆ the Evidence groups it never reached stay unknown rather than empty.
            ReviewSlice slice = read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.Unconstrained(), 20, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Partial, slice.Status);
            Assert.Equal(ReviewFault.IoFailure, slice.Fault);
            Assert.Equal(2, slice.Timeline.Length);
            Assert.True(slice.Index.IsDefault);
            Assert.True(slice.Jobs.IsDefault);
            Assert.True(slice.Gaps.IsDefault);
            Assert.Equal(1, source.CommandCloseAttempts);
            //◆ The Evidence reader is never opened while the Commands close is owed: no stacked open.
            Assert.Equal(0, source.EvidenceOpens);
            Assert.False(source.Stacked);

            //◆ No further read is admitted while that handle is retained.
            ReviewSlice blocked = read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.Unconstrained(), 20, 65536, null, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Refused, blocked.Status);
            Assert.Equal(ReviewFault.Capacity, blocked.Fault);
            Assert.Equal(1, source.CommandOpens);

            //◆ First retirement retries the retained handle; it is still Owed, so retirement is Owed, not Retired.
            ReaderCloseAnswer first = retirement.Retire(cut, CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Owed, first.Status);
            Assert.Equal(2, source.CommandCloseAttempts);

            //◆ The same handle is asked once more and now reports Retired, so retirement drains for real.
            ReaderCloseAnswer second = retirement.Retire(cut, CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, second.Status);
            Assert.Equal(3, source.CommandCloseAttempts);

            //◆ Drained stays drained: a further retirement asks no released handle again.
            ReaderCloseAnswer third = retirement.Retire(cut, CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, third.Status);
            Assert.Equal(3, source.CommandCloseAttempts);
        }

        //◆ Accepted membership alone establishes unfinished work after a complete fixed-prefix read.
        [Fact]
        public void OpenReview_ReportsAnAcceptedJobWithoutProgressAsPending()
        {
            CheckAcceptedJobStanding(evidenceCloseOwed: false);
        }

        //◆ A complete read establishes job membership even while the reader's own close remains owed.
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
                job, null, null, null, null);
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
            Assert.Equal("accepted; no progress recorded", pending.Reason);
            Assert.Equal(evidenceCloseOwed ? 1 : 2, source.Closes);
            Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(cut, CancellationToken.None).Status);
            Assert.Equal(2, source.Closes);
        }


        //◆ The overview binds the exact fixed pair and charges one fold entry per recorded entity: repeated history
        //◆ for one entity charges nothing more, and an aggregate category charges nothing at all.
        [Fact]
        public void OpenReview_BindsBothFixedPrefixesAndChargesOneEntryPerRecordedEntity()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 4096, 3);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 2048, 3);

            //◆ Seven scanned rows over exactly four recorded entities: two admissions whose result history repeats,
            //◆ two jobs whose progress history repeats, and one resource sample that is a tally and no entity at all.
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
            //◆ Four retained entries is exactly the entity count: a per-row charge would need six and overflow here.
            UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments,
                new ReviewReadLimits(2, 4, 64, 65536, 8, 4096), TimeProvider.System, out read, out retirement);

            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, answer.Status);
            Assert.Equal(ReviewFault.None, answer.Fault);
            Assert.Null(answer.Reason);
            Assert.False(answer.Final);
            Assert.NotNull(answer.Overview);

            //◆ The exact bound pair: both prefixes, field by field, as the record reported them.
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

            //◆ The activation row is overview material, not a timeline row, so three results are three rows.
            Assert.Equal(3L, answer.Overview.Counts.Timeline);
            Assert.Equal(0L, answer.Overview.Counts.Index);
            Assert.Equal(0L, answer.Overview.Counts.Jobs);
            Assert.Equal(0L, answer.Overview.Counts.Gaps);
            //◆ Three conclusive command failures and one irrecoverable job standing.
            Assert.Equal(4L, answer.Overview.Counts.Triggers);
            Assert.Equal(4L, answer.Overview.Counts.FailureItems);
            Assert.NotNull(answer.Overview.Activation);
            Assert.Equal("invocation-01", answer.Overview.Activation.InvocationId);

            //◆ What the fold actually retained: one coverage entry per admission and one progress entry per job,
            //◆ across three result rows and three progress rows. This is the per-entity promise, measured.
            Assert.Equal(1, assessments.Assessments);
            Assert.Equal(1, assessments.Derivations);
            Assert.Equal(2, assessments.Assessed.Commands.Length);
            Assert.Equal(2, assessments.Assessed.JobProgress.Length);
            //◆ The resource samples are a constant-space tally, and an actually observed one is established as one.
            Assert.Equal(1L, assessments.Assessed.ResourceSamples);
            //◆ This activation records no frozen policy, so the policy reaching the assessment is unknown, not empty.
            Assert.Null(assessments.Assessed.Policy);
            Assert.True(assessments.Assessed.SourcesComplete);
            Assert.Equal(RecordReadStatus.Read, assessments.Derived.CommandsStatus);
            Assert.Equal(RecordReadStatus.Read, assessments.Derived.EvidenceStatus);

            //◆ A job is pending by its latest recorded standing: job-1 ended irrecoverable and job-2 is still owed.
            Assert.Equal(1, answer.Readiness.PendingJobs.Length);
            Assert.Equal("job-2", answer.Readiness.PendingJobs[0].JobId);
            Assert.Equal(JobStanding.Pending, answer.Readiness.PendingJobs[0].Standing);
            //◆ The overview publishes the assessment the port answered, not a second verdict computed here.
            Assert.Same(answer.Readiness.Completeness, answer.Overview.Completeness);

            //◆ The overview's own first failure page is whole here, so it states the total and offers no next page.
            Assert.Equal(ReviewStatus.Found, answer.FailureItems.Status);
            Assert.Equal(4L, answer.FailureItems.Total);
            Assert.Equal(4, answer.FailureItems.Items.Length);
            Assert.Null(answer.FailureItems.After);

            //◆ One bounded pass: the pair is resolved once, each reader is closed, and no source page exceeded the
            //◆ configured bounds. Nothing was replayed and no paged rows read was called in a loop.
            Assert.Equal(1, source.SourceReads);
            Assert.Equal(1, source.CommandOpens);
            Assert.Equal(1, source.EvidenceOpens);
            Assert.Equal(2, source.Closes);
            Assert.False(source.Stacked);
            Assert.InRange(source.LargestFactsAsked, 1, 8);
            Assert.InRange(source.LargestBytesAsked, 1, 4096);

            //◆ The discriminating counterexample: the same rows with one entry less must overflow, so this budget is
            //◆ actually charged per entity rather than being wide enough to make the claim vacuous.
            CountedRecordSource tight = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            IReviewRead tightRead;
            IReviewRetirement tightRetirement;
            UnitFactory.Create(ReviewFacts.Root(), tight, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 3, 64, 65536, 8, 4096), TimeProvider.System, out tightRead, out tightRetirement);

            ReviewAnswer overflowed = tightRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, overflowed.Status);
            Assert.Equal(ReviewFault.Capacity, overflowed.Fault);
            //◆ No truncated success: nothing established is offered beside a capacity refusal.
            Assert.Null(overflowed.Overview);
            Assert.Null(overflowed.Readiness);
            Assert.Null(overflowed.FailureItems);
        }

        //◆ ROOT-DIAGNOSTICS-COMPLETENESS-RULING44's source mapping, through the real fold rather than the pure
        //◆ assessor: the compact row the overview actually assesses carries this fact's own scalars and its
        //◆ own persisted Evidence sequence, not an invented one.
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
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments,
                new ReviewReadLimits(2, 4, 64, 65536, 8, 4096), TimeProvider.System, out read, out retirement);

            read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);

            Assert.Equal(1, assessments.Assessed.UnassignedDiagnostics.Length);
            UnassignedDiagnosticCoverage mapped = assessments.Assessed.UnassignedDiagnostics[0];
            Assert.Equal(DiagnosticsCollection.Observed, mapped.Collection);
            //◆ The fixture's own nonzero Dropped/DroppedBytes/CountsExact/CallbacksActing, read straight from
            //◆ the real UnassignedDiagnostics fact, never recomputed or defaulted.
            Assert.Equal(6L, mapped.Dropped);
            Assert.Equal(2048L, mapped.DroppedBytes);
            Assert.True(mapped.CountsExact);
            Assert.Equal(1, mapped.CallbacksActing);
            //◆ The row's own persisted Evidence sequence, not a newly authored ordinal.
            Assert.Equal(7L, mapped.EvidenceSequence);
        }

        //◆ Twenty items is a full page, never a complete case: the overview states the source's own total and a
        //◆ continuation, and the later page advances over the same fixed original without missing an item.
        [Fact]
        public void OpenReview_PagesTheFirstTwentyFailuresWithTheActualTotalAndAnAdvancingContinuation()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 8192, 25);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 0, 0);

            //◆ Twenty-five conclusive failures at sequences one to twenty-five, each its own admission.
            List<RecordedCommand> rows = new List<RecordedCommand>();
            rows.Add(ReviewFacts.Activation(0, FrozenSoftFailureMaximum));
            for (int i = 1; i <= 25; i++)
                rows.Add(ReviewFacts.FailedResult(i, "adm-" + i.ToString(CultureInfo.InvariantCulture),
                    EffectiveClassification.Blocking, 0, true));

            CountedRecordSource source = CountedRecordSource.Healthy(commands, evidence,
                ImmutableArray.Create(rows.ToArray()), ImmutableArray.Create<RecordedEvidence>(), FactBytes);
            RecordedAssessments assessments = new RecordedAssessments();
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments,
                new ReviewReadLimits(2, 64, 64, 65536, 32, 16384), TimeProvider.System, out read, out retirement);

            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, answer.Status);
            //◆ The page is the overview's own fixed bound of twenty; the total is the whole source's count.
            Assert.Equal(20, answer.FailureItems.Items.Length);
            Assert.Equal(25L, answer.FailureItems.Total);
            Assert.Equal(25L, answer.Overview.Counts.FailureItems);
            Assert.NotNull(answer.FailureItems.After);
            Assert.Equal("adm-1", answer.FailureItems.Items[0].Command.AdmissionId);
            Assert.Equal("adm-20", answer.FailureItems.Items[19].Command.AdmissionId);
            Assert.Equal("command-failed", answer.FailureItems.Items[0].Kind);

            //◆ The next page binds the original selection the overview reported and advances past exactly what the
            //◆ first page took: the five remaining items, with the same independent total.
            ReviewFailureItemsPage next = read.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                answer.Overview.Source, 64, 65536, answer.FailureItems.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, next.Status);
            Assert.Equal(ReviewFault.None, next.Fault);
            Assert.Equal(5, next.Items.Length);
            Assert.Equal(25L, next.Total);
            Assert.Null(next.After);
            Assert.Equal("adm-21", next.Items[0].Command.AdmissionId);
            Assert.Equal("adm-25", next.Items[4].Command.AdmissionId);

            //◆ Every one of the twenty-five is taken exactly once across the two pages.
            Assert.Equal(25, answer.FailureItems.Items.Length + next.Items.Length);

            //◆ A continuation naming a different pair never floats forward onto other bytes, even when the read
            //◆ root still holds a readable source.
            ReviewFailureItemsPage changed = read.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                new ReviewSource(ReviewFacts.WithOtherDigest(commands), evidence, false), 64, 65536,
                answer.FailureItems.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, changed.Status);
            Assert.Equal(ReviewFault.Changed, changed.Fault);
            Assert.True(changed.Items.IsDefault);
            Assert.Null(changed.Total);

            //◆ A rows position names the rows view, so it can never be spent as a failure-items position.
            ReviewSlice rowsPage = read.ReadReview(
                new ReadReviewRequest(binding, ReviewFacts.Unconstrained(), 4, 65536, null, cut), CancellationToken.None);
            Assert.NotNull(rowsPage.After);
            ReviewFailureItemsPage crossed = read.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                answer.Overview.Source, 64, 65536, rowsPage.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, crossed.Status);
            Assert.Equal(ReviewFault.Changed, crossed.Fault);
            Assert.True(crossed.Items.IsDefault);
        }

        //◆ A failure page must reach its resume position across a replayed prefix longer than one page allowance.
        //◆ The allowance is a reservation over this page's own new ground, not a measure of the reads it performs.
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

            //◆ Twenty-six facts of 256 bytes each: the prefix the second page must replay to reach item twenty-one
            //◆ is twenty-one facts, or 5376 bytes, well past the 3072 that page is allowed to spend.
            CountedRecordSource opening = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            IReviewRead openRead;
            IReviewRetirement openRetirement;
            UnitFactory.Create(ReviewFacts.Root(), opening, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 64, 64, 65536, 4, 1024), TimeProvider.System, out openRead, out openRetirement);

            ReviewAnswer answer = openRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, answer.Status);
            Assert.Equal(20, answer.FailureItems.Items.Length);
            Assert.Equal(25L, answer.FailureItems.Total);
            Assert.NotNull(answer.FailureItems.After);

            //◆ A fresh consumer over the same fixed pair, because a continuation binds the prefixes and not a
            //◆ retained reader: its own counters then measure this one resumed page and nothing before it.
            CountedRecordSource resuming = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            IReviewRead resumeRead;
            IReviewRetirement resumeRetirement;
            UnitFactory.Create(ReviewFacts.Root(), resuming, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 64, 64, 3072, 4, 1024), TimeProvider.System, out resumeRead, out resumeRetirement);

            ReviewFailureItemsPage next = resumeRead.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                answer.Overview.Source, 64, 3072, answer.FailureItems.After, cut), CancellationToken.None);

            //◆ The whole remainder, with the whole pair's own total: charging the replay would have exhausted this
            //◆ allowance inside the prefix and answered no items, no total and no further position at all.
            Assert.Equal(ReviewStatus.Found, next.Status);
            Assert.Equal(ReviewFault.None, next.Fault);
            Assert.Equal(5, next.Items.Length);
            Assert.Equal(25L, next.Total);
            Assert.Null(next.After);
            Assert.Equal("adm-21", next.Items[0].Command.AdmissionId);
            Assert.Equal("adm-25", next.Items[4].Command.AdmissionId);

            //◆ Reservation against actual reads, stated plainly: this page completed while asking the readers for
            //◆ far more than its own allowance, because only an ask that reached new ground was charged.
            Assert.True(resuming.TotalBytesAsked > 3072,
                "the resumed page asked only " + resuming.TotalBytesAsked + " bytes, so no prefix was replayed");
            //◆ Still one bounded transient source page at a time, one resolve, one reader per stream, all closed.
            Assert.InRange(resuming.LargestBytesAsked, 1, 1024);
            Assert.InRange(resuming.LargestFactsAsked, 1, 4);
            Assert.Equal(1, resuming.SourceReads);
            Assert.Equal(1, resuming.CommandOpens);
            Assert.False(resuming.Stacked);
            Assert.Equal(resuming.CommandOpens + resuming.EvidenceOpens, resuming.Closes);

            //◆ The other side of the same law: an allowance that cannot fit even one fact reaches no new ground, so
            //◆ it offers no page, no total and no continuation. An After here would replay this prefix forever.
            CountedRecordSource starved = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            IReviewRead starvedRead;
            IReviewRetirement starvedRetirement;
            UnitFactory.Create(ReviewFacts.Root(), starved, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 64, 64, 65536, 4, 1024), TimeProvider.System, out starvedRead, out starvedRetirement);

            ReviewFailureItemsPage stalled = starvedRead.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                answer.Overview.Source, 64, 128, answer.FailureItems.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, stalled.Status);
            Assert.Equal(ReviewFault.Capacity, stalled.Fault);
            Assert.True(stalled.Items.IsDefault);
            Assert.Null(stalled.Total);
            Assert.Null(stalled.After);
            Assert.Equal(starved.CommandOpens + starved.EvidenceOpens, starved.Closes);

            //◆ A failure page answers items, a total and a position, none of which needs a retained entity. With an
            //◆ entry budget of one, the overview over this very source must refuse while the failure page must not.
            CountedRecordSource narrow = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            IReviewRead narrowRead;
            IReviewRetirement narrowRetirement;
            UnitFactory.Create(ReviewFacts.Root(), narrow, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 1, 64, 65536, 4, 1024), TimeProvider.System, out narrowRead, out narrowRetirement);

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

        //◆ A page that reaches no ground past its cursor offers no position, but the reason it was short is the
        //◆ source's own: a lapsed cut, reported damage and an unjoined reader close each keep their own truth.
        [Fact]
        public void ReadFailureItems_ReportsTheActualCauseWhenAStalledPageOffersNoPosition()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 1024, 0);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 2048, 3);
            //◆ Every failure of this execution is an Evidence row, so a cursor into its second page names an
            //◆ Evidence address and the whole Commands pass that precedes it is pure replay.
            ImmutableArray<RecordedCommand> commandFacts = ImmutableArray.Create(
                ReviewFacts.Activation(0, FrozenSoftFailureMaximum));
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(
                ReviewFacts.ResourceGap(0, "g-0"), ReviewFacts.ResourceGap(1, "g-1"),
                ReviewFacts.ResourceGap(2, "g-2"), ReviewFacts.ResourceGap(3, "g-3"));

            CountedRecordSource opening = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            IReviewRead openRead;
            IReviewRetirement openRetirement;
            UnitFactory.Create(ReviewFacts.Root(), opening, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 16, 2, 65536, 8, 4096), TimeProvider.System, out openRead, out openRetirement);
            ReviewAnswer answer = openRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, answer.Status);
            Assert.Equal(2, answer.FailureItems.Items.Length);
            Assert.Equal(4L, answer.FailureItems.Total);
            Assert.NotNull(answer.FailureItems.After);
            ReviewSource original = answer.Overview.Source;

            //◆ A lapsed cut during that replay. The page is short because time ran out, not because its byte
            //◆ allowance was too small, so a caller must not be invited to retry with a larger one.
            CountedRecordSource lapsing = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.None, true, 1, -1);
            ReviewFailureItemsPage lapsed = Stalled(lapsing, binding, original, answer.FailureItems.After, cut, 2);
            Assert.Equal(ReviewStatus.Expired, lapsed.Status);
            Assert.Equal(ReviewFault.None, lapsed.Fault);
            Assert.Contains("Expired", lapsed.Reason, StringComparison.Ordinal);
            Assert.Equal(1, lapsing.Closes);
            Assert.Equal(0, lapsing.EvidenceOpens);

            //◆ Damage the source itself reported beside a readable Commands prefix keeps the damage fault.
            CountedRecordSource damaged = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Incomplete, RecordFault.IncompleteTail, true, 0, -1);
            ReviewFailureItemsPage incomplete = Stalled(damaged, binding, original, answer.FailureItems.After, cut, 2);
            Assert.Equal(ReviewStatus.Unavailable, incomplete.Status);
            Assert.Equal(ReviewFault.Incomplete, incomplete.Fault);
            Assert.Equal(1, damaged.Closes);

            //◆ The disclosure this unit owns: the Commands reader never confirmed its close, so its native custody
            //◆ is retained to retirement. One concurrent slot, so the retained handle is what blocks the next read.
            CountedRecordSource owing = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 1, RecordReadStatus.Read, RecordFault.None, true, 0, -1);
            IReviewRead owingRead;
            IReviewRetirement owingRetirement;
            UnitFactory.Create(ReviewFacts.Root(), owing, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 16, 64, 65536, 8, 4096), TimeProvider.System, out owingRead, out owingRetirement);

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

            //◆ Actual retained custody, not a counter: the next read is refused while that handle is held, and
            //◆ retirement asks the very same handle again until it answers released.
            ReviewFailureItemsPage blocked = owingRead.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                original, 64, 65536, answer.FailureItems.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Refused, blocked.Status);
            Assert.Equal(ReviewFault.Capacity, blocked.Fault);
            Assert.Equal(1, owing.CommandOpens);

            ReaderCloseAnswer retired = owingRetirement.Retire(cut, CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, retired.Status);
            Assert.Equal(2, owing.CommandCloseAttempts);

            //◆ Healthy recovery through a fresh reader over the same fixed pair and the same original cursor: the
            //◆ remaining two failures and the whole pair's own total, so nothing was consumed or lost.
            CountedRecordSource healthy = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            IReviewRead healthyRead;
            IReviewRetirement healthyRetirement;
            UnitFactory.Create(ReviewFacts.Root(), healthy, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(1, 16, 64, 65536, 8, 4096), TimeProvider.System, out healthyRead, out healthyRetirement);
            ReviewFailureItemsPage recovered = healthyRead.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                original, 64, 65536, answer.FailureItems.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, recovered.Status);
            Assert.Equal(ReviewFault.None, recovered.Fault);
            Assert.Equal(2, recovered.Items.Length);
            Assert.Equal(4L, recovered.Total);
            Assert.Null(recovered.After);
            //◆ Exactly the two the first page did not take, by their own recorded observation, so the cursor
            //◆ advanced over the replayed Evidence prefix without repeating or losing a row.
            Assert.Equal("required-evidence-gap", recovered.Items[0].Kind);
            Assert.Equal(2L, recovered.Items[0].Observed.SourceTick);
            Assert.Equal(3L, recovered.Items[1].Observed.SourceTick);
            Assert.Equal(0L, answer.FailureItems.Items[0].Observed.SourceTick);
            Assert.Equal(1L, answer.FailureItems.Items[1].Observed.SourceTick);
            Assert.Equal(healthy.CommandOpens + healthy.EvidenceOpens, healthy.Closes);
        }

        //◆ One stalled failure page over a controlled source. The assessment ports must never be consulted by a
        //◆ failure page, so being asked at all fails here; nothing established is nothing offered, by construction.
        private static ReviewFailureItemsPage Stalled(CountedRecordSource source, ExecutionBinding binding,
            ReviewSource original, string after, MonotonicCut cut, int pageItems)
        {
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(2, 16, pageItems, 65536, 8, 4096), TimeProvider.System, out read, out retirement);
            ReviewFailureItemsPage page = read.ReadFailureItems(
                new ReadReviewFailureItemsRequest(binding, original, 64, 65536, after, cut), CancellationToken.None);
            Assert.True(page.Items.IsDefault, "a page that established nothing offered an item list");
            Assert.Null(page.Total);
            Assert.Null(page.After);
            Assert.NotNull(page.Reason);
            return page;
        }

        //◆ The overview supplies the actual recorded terminal, the unresolved policy and the required resource gap
        //◆ to the assessment exactly as recorded. Zero observed samples is an established zero, not an unknown.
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
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments,
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out read, out retirement);

            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, answer.Status);

            //◆ The recorded terminal is carried exactly, with its own basis, and nothing about it is derived here.
            Assert.NotNull(answer.Overview.Terminal);
            Assert.Equal("terminal-adm-1", answer.Overview.Terminal.Identity);
            Assert.Equal(TerminalOutcome.Failed, answer.Overview.Terminal.Outcome);
            Assert.Same(answer.Overview.Terminal, assessments.Derived.Terminal);

            //◆ The execution-wide required gap reaches the assessment as the recorded observation it is, against
            //◆ the resource obligation every run owes.
            Assert.Equal(1, assessments.Assessed.Gaps.Length);
            Assert.Equal("gap-res", assessments.Assessed.Gaps[0].Identity);
            Assert.Equal(EvidenceRequirement.Required, assessments.Assessed.Gaps[0].Obligation.Requirement);
            Assert.Equal(EvidenceSourceKind.ResourceSeries, assessments.Assessed.Gaps[0].Obligation.Source);
            //◆ The whole Evidence prefix was read and held no sample, so zero is established; the frozen policy was
            //◆ never recorded, so it stays unknown. A read that confused the two would show it here.
            Assert.Equal(0L, assessments.Assessed.ResourceSamples);
            Assert.Null(assessments.Assessed.Policy);
            //◆ A required gap is a failure item of this execution, so an overview cannot read green past it.
            Assert.Equal(1L, answer.Overview.Counts.Gaps);
            Assert.Equal(2L, answer.Overview.Counts.FailureItems);
            Assert.Equal("required-evidence-gap", answer.FailureItems.Items[1].Kind);

            //◆ The actual recorded activation's own frozen soft-failure allowance reaches the assessment exactly,
            //◆ carried from the one source this fold actually read: not an inferred count, not a default of four.
            Assert.Equal(FrozenSoftFailureMaximum, assessments.Assessed.FrozenSoftFailureMaximum);

            //◆ The other side: an activation recorded with no settings leaves the allowance unestablished, which
            //◆ must reach the assessment as null and never as a guessed default or an inference from this read's
            //◆ own observed command count.
            CountedRecordSource noSettings = CountedRecordSource.Healthy(
                ReviewFacts.Commands(binding, 512, 0), ReviewFacts.Evidence(binding, 0, 0),
                ImmutableArray.Create(ReviewFacts.ActivationWithoutSettings(0)), ImmutableArray.Create<RecordedEvidence>(), FactBytes);
            RecordedAssessments unknownAssessments = new RecordedAssessments();
            IReviewRead unknownRead;
            IReviewRetirement unknownRetirement;
            UnitFactory.Create(ReviewFacts.Root(), noSettings, unknownAssessments, unknownAssessments,
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out unknownRead, out unknownRetirement);
            ReviewAnswer unknownAnswer = unknownRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, unknownAnswer.Status);
            Assert.NotNull(unknownAnswer.Overview.Activation);
            Assert.Null(unknownAssessments.Assessed.FrozenSoftFailureMaximum);
        }

        //◆ A publication report is a standing about one exact source pair, and the record's own writer refuses one
        //◆ naming anything but its finalized pair. The row's stated pair is payload the frame walk does not
        //◆ authenticate, so a provider serving a report that names a DIFFERENT pair must not have it folded into
        //◆ this selection's standing: that would forge a Verified publication for a pair nobody published.
        [Fact]
        public void OpenReview_FoldsOnlyAPublicationReportNamingThisSelectionsOwnStablePair()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 2048, 2);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 1024, 0);

            //◆ A finalized selection whose stable pair is exactly commands/evidence, carrying two reports: the
            //◆ local one names that pair, the configured one names a pair this selection never bound.
            CountedRecordSource source = new CountedRecordSource(commands, evidence,
                ImmutableArray.Create(ReviewFacts.Activation(0),
                    ReviewFacts.Publication(1, PublicationScope.Local, PublicationStanding.Verified,
                        commands, evidence),
                    ReviewFacts.Publication(2, PublicationScope.Configured, PublicationStanding.Verified,
                        ReviewFacts.WithOtherDigest(commands), evidence)),
                ImmutableArray.Create<RecordedEvidence>(), FactBytes, 0, RecordReadStatus.Read, RecordFault.None,
                true, 0, -1, ReviewFacts.Finalized(evidence), commands);
            RecordedAssessments assessments = new RecordedAssessments();
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments,
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out read, out retirement);

            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, answer.Status);
            Assert.True(answer.Overview.Source.Final, "a finalized source was not selected as final");

            //◆ The matching report is this selection's own standing and is folded.
            Assert.NotNull(answer.Overview.LocalPublication);
            Assert.Equal(PublicationStanding.Verified, answer.Overview.LocalPublication.Standing);
            //◆ The mismatched one is left unestablished rather than reported as a verified configured copy, and
            //◆ the readiness facts carry that same absence rather than a borrowed standing.
            Assert.Null(answer.Overview.ConfiguredPublication);
            Assert.Null(assessments.Derived.ConfiguredPublication);
            Assert.NotNull(assessments.Derived.LocalPublication);
        }

        //◆ Producer-join regression: a positively Absent execution has no fold to tell its two streams apart, so
        //◆ this read's own Standing() mirrors ONE source answer into both. The sibling unit's Derive() depends on
        //◆ that exact mirroring to ever reach its own NotLocated branch, instead of being intercepted first by an
        //◆ Evidence-missing check -- this proves the real producer actually supplies the shape that dependency
        //◆ needs, not a hand-reconstructed stand-in for it.
        [Fact]
        public void OpenReview_MirrorsOneAbsentSourceAnswerIntoBothStreamsWithNoFold()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            //◆ No Commands prefix and no Evidence prefix at all: the real shape of an execution never found,
            //◆ matching BoxRecordSource's own Absent answer at Box scope.
            CountedRecordSource absent = new CountedRecordSource(null, null,
                ImmutableArray<RecordedCommand>.Empty, ImmutableArray<RecordedEvidence>.Empty, FactBytes, 0,
                RecordReadStatus.Absent, RecordFault.Missing, true, 0, -1);
            RecordedAssessments assessments = new RecordedAssessments();
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), absent, assessments, assessments,
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out read, out retirement);

            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);

            //◆ No fold ever ran -- no Open* call was ever reached -- so nothing established a sweep, and the
            //◆ facts the sibling unit's classifier actually receives are the one source answer mirrored twice.
            Assert.Equal(ReviewStatus.Absent, answer.Status);
            Assert.Equal(0, absent.CommandOpens);
            Assert.Equal(0, absent.EvidenceOpens);
            Assert.NotNull(assessments.Derived);
            Assert.Equal(RecordReadStatus.Absent, assessments.Derived.CommandsStatus);
            Assert.Equal(RecordFault.Missing, assessments.Derived.CommandsFault);
            Assert.Equal(RecordReadStatus.Absent, assessments.Derived.EvidenceStatus);
            Assert.Equal(RecordFault.Missing, assessments.Derived.EvidenceFault);
        }

        //◆ Each way a bound source page can end short answers with its own classification and no partial overview,
        //◆ and every reader this read opened is closed before it answers.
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

            //◆ Cancelled before the first page is folded: the reader was already acquired, so it must still close.
            CountedRecordSource cancelledSource = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            IReviewRead cancelledRead;
            IReviewRetirement cancelledRetirement;
            UnitFactory.Create(ReviewFacts.Root(), cancelledSource, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out cancelledRead, out cancelledRetirement);
            CancellationTokenSource cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            ReviewAnswer stopped = cancelledRead.OpenReview(new OpenReviewRequest(binding, cut), cancelled.Token);
            Assert.Equal(ReviewStatus.Cancelled, stopped.Status);
            Assert.Null(stopped.Overview);
            Assert.Null(stopped.FailureItems);
            Assert.NotNull(stopped.Reason);
            //◆ The unavailable reading is still disclosed through the readiness port rather than being silent.
            Assert.NotNull(stopped.Readiness);
            Assert.Equal(cancelledSource.CommandOpens + cancelledSource.EvidenceOpens, cancelledSource.Closes);

            //◆ A lapsed source page is not an end of source: it stops the fold and offers no overview.
            CountedRecordSource lapsedSource = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.None, true, 1, -1);
            IReviewRead lapsedRead;
            IReviewRetirement lapsedRetirement;
            UnitFactory.Create(ReviewFacts.Root(), lapsedSource, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out lapsedRead, out lapsedRetirement);
            ReviewAnswer lapsed = lapsedRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Expired, lapsed.Status);
            Assert.Null(lapsed.Overview);
            Assert.Null(lapsed.FailureItems);
            Assert.Equal(lapsedSource.CommandOpens + lapsedSource.EvidenceOpens, lapsedSource.Closes);

            //◆ A fact wider than a whole source page can never be delivered, so the fold cannot reach the end of
            //◆ the pair: capacity, with no count and no coverage offered as a partial one.
            CountedRecordSource oversizedSource = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 0, RecordReadStatus.Read, RecordFault.None, true, 0, 2);
            IReviewRead oversizedRead;
            IReviewRetirement oversizedRetirement;
            UnitFactory.Create(ReviewFacts.Root(), oversizedSource, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(2, 16, 64, 65536, 8, 1024), TimeProvider.System, out oversizedRead, out oversizedRetirement);
            ReviewAnswer oversized = oversizedRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, oversized.Status);
            Assert.Equal(ReviewFault.Capacity, oversized.Fault);
            Assert.Null(oversized.Overview);
            Assert.Null(oversized.Readiness);
            Assert.Null(oversized.FailureItems);
            Assert.Equal(oversizedSource.CommandOpens + oversizedSource.EvidenceOpens, oversizedSource.Closes);
        }

        //◆ An unobserved reader close is retained custody, not a clean read: the overview it folded is Partial, no
        //◆ further read is admitted, retirement drains the handle and a fresh consumer then reads the same bytes.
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
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(ReviewFacts.ResourceSample(0));

            //◆ One owed close: the Commands reader answers Owed during the read and Retired on the first retry.
            CountedRecordSource source = new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts,
                FactBytes, 1, RecordReadStatus.Read, RecordFault.None, true, 0, -1);
            RecordedAssessments assessments = new RecordedAssessments();
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments,
                new ReviewReadLimits(1, 16, 64, 65536, 8, 4096), TimeProvider.System, out read, out retirement);

            ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Partial, answer.Status);
            Assert.Equal(ReviewFault.IoFailure, answer.Fault);
            //◆ What Commands folded is real and is still offered; the two failures it holds are not withheld.
            Assert.NotNull(answer.Overview);
            Assert.Equal(2L, answer.Overview.Counts.Timeline);
            Assert.Equal(2, answer.FailureItems.Items.Length);
            //◆ The Evidence prefix exists but was never reached, so readiness is told unestablished, not read: the
            //◆ sample it holds was not counted and must not look like an observed zero either.
            Assert.Equal(RecordReadStatus.Unavailable, assessments.Derived.EvidenceStatus);
            Assert.Equal(RecordFault.Unestablished, assessments.Derived.EvidenceFault);
            Assert.Equal(0, source.EvidenceOpens);
            Assert.False(source.Stacked);

            //◆ No further read is admitted while that handle is retained.
            ReviewAnswer blocked = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Refused, blocked.Status);
            Assert.Equal(ReviewFault.Capacity, blocked.Fault);
            Assert.Null(blocked.Overview);
            Assert.Equal(1, source.CommandOpens);

            //◆ Retirement asks that same retained handle again, and it now actually reports released.
            ReaderCloseAnswer retired = retirement.Retire(cut, CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, retired.Status);
            Assert.Equal(2, source.CommandCloseAttempts);

            //◆ Healthy next use: a fresh consumer over the same fixed pair reads it whole and cleanly, so the first
            //◆ consumer's owed custody did not consume the source.
            CountedRecordSource healthy = CountedRecordSource.Healthy(commands, evidence, commandFacts, evidenceFacts, FactBytes);
            IReviewRead nextRead;
            IReviewRetirement nextRetirement;
            UnitFactory.Create(ReviewFacts.Root(), healthy, new RecordedAssessments(), new RecordedAssessments(),
                new ReviewReadLimits(1, 16, 64, 65536, 8, 4096), TimeProvider.System, out nextRead, out nextRetirement);
            ReviewAnswer clean = nextRead.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, clean.Status);
            Assert.Equal(2L, clean.Overview.Counts.Timeline);
            Assert.Equal(2L, clean.FailureItems.Total);
            Assert.Equal(healthy.CommandOpens + healthy.EvidenceOpens, healthy.Closes);
        }

        //◆ A series page returns the recorded samples and the observed gaps of the exact bound pair under one
        //◆ shared item bound, and its continuation advances over both kinds without repeating or losing one. The
        //◆ position names the series view, so it can never be spent as a failure-items position.
        [Fact]
        public void ReadSeries_PagesTheRecordedSamplesAndObservedGapsOfTheExactBoundSourceOnce()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 512, 0);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 2048, 3);
            //◆ Three recorded readings with one observed gap between them, so a page bound of two must split the
            //◆ series across both kinds rather than taking one kind first.
            ImmutableArray<RecordedEvidence> evidenceFacts = ImmutableArray.Create(
                ReviewFacts.ResourceSample(0), ReviewFacts.ResourceGap(1, "g-1"),
                ReviewFacts.ResourceSample(2), ReviewFacts.ResourceSample(3));

            CountedRecordSource source = CountedRecordSource.Healthy(commands, evidence,
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum)), evidenceFacts, FactBytes);
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(2, 16, 2, 65536, 8, 4096), TimeProvider.System, out read, out retirement);

            ReviewSource original = new ReviewSource(commands, evidence, false);
            SeriesAnswer first = read.ReadSeries(
                new ReadSeriesRequest(binding, original, 64, 65536, null, cut), CancellationToken.None);
            Assert.True(first.Status == ReviewStatus.Found,
                "the first series page answered " + first.Status + "/" + first.Fault + ": " + first.Reason);
            //◆ The two kinds share the one bound: the reading and the gap that precede the bound being reached.
            Assert.Equal(1, first.Samples.Length);
            Assert.Equal(1, first.Gaps.Length);
            Assert.Equal("tick-0", first.Samples[0].TickId);
            Assert.Equal("g-1", first.Gaps[0].Identity);
            Assert.NotNull(first.After);
            //◆ The exact bound pair, field by field, is what this page was taken from.
            Assert.Equal(commands.ChainDigest, first.Source.Commands.ChainDigest);
            Assert.Equal(evidence.ChainDigest, first.Source.Evidence.ChainDigest);
            Assert.Equal(evidence.LastSequence, first.Source.Evidence.LastSequence);

            SeriesAnswer next = read.ReadSeries(
                new ReadSeriesRequest(binding, original, 64, 65536, first.After, cut), CancellationToken.None);
            Assert.True(next.Status == ReviewStatus.Found,
                "the fed-back series page answered " + next.Status + "/" + next.Fault + ": " + next.Reason);
            //◆ Exactly the remainder, each reading once, and the gap already taken is not taken again.
            Assert.Equal(2, next.Samples.Length);
            Assert.Equal(0, next.Gaps.Length);
            Assert.Equal("tick-2", next.Samples[0].TickId);
            Assert.Equal("tick-3", next.Samples[1].TickId);
            Assert.Null(next.After);
            Assert.Equal(first.Source.Evidence.ChainDigest, next.Source.Evidence.ChainDigest);

            //◆ A series position names its own view, so a failure-items read refuses it rather than paging over
            //◆ someone else's coordinates.
            ReviewFailureItemsPage crossed = read.ReadFailureItems(new ReadReviewFailureItemsRequest(binding,
                original, 64, 65536, first.After, cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Unavailable, crossed.Status);
            Assert.Equal(ReviewFault.Changed, crossed.Fault);
            Assert.True(crossed.Items.IsDefault);

            //◆ A continuation naming another pair never floats a series forward onto other bytes.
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

        //◆ Only an artifact this source actually accepted, under the exact binding it accepted, is a candidate for
        //◆ bytes. A raw input frame is refused without touching the source at all; an unrecorded identity is
        //◆ Absent only after a wholly readable pair said so; and an invalid range is refused before anything is
        //◆ admitted or allocated. An artifact's SourceDigest is never accepted for its output's content digest.
        [Fact]
        public void ReadEvidence_AcceptsOnlyARecordedQualifiedArtifactUnderItsOwnExactContentBinding()
        {
            ExecutionBinding binding = ReviewFacts.Binding();
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            RecordPrefix commands = ReviewFacts.Commands(binding, 512, 0);
            RecordPrefix evidence = ReviewFacts.Evidence(binding, 1024, 0);
            //◆ One accepted mp4 output: content binding 1024 bytes of "sha-art-1", encoded from "source-art-1".
            CountedRecordSource source = CountedRecordSource.Healthy(commands, evidence,
                ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum)),
                ImmutableArray.Create(ReviewFacts.Artifact(0, "art-1", "job-1")), FactBytes);
            IReviewRead read;
            IReviewRetirement retirement;
            UnitFactory.Create(ReviewFacts.Root(), source, new UnconsultedAssessments(), new UnconsultedAssessments(),
                new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System, out read, out retirement);
            ContentBinding accepted = new ContentBinding(1024, "sha-art-1");

            //◆ A raw video input frame is producer scratch: visibly unqualified, and refused before the source is
            //◆ even resolved, so no reader is opened and no file could be served as a stand-in for real footage.
            ReviewEvidenceAnswer raw = read.ReadEvidence(new ReviewEvidenceRequest(
                Artifact(binding, ArtifactRole.VideoInput, "art-1", accepted), 0L, 4096L, cut),
                CancellationToken.None);
            Assert.Equal(PayloadReadStatus.Unqualified, raw.Status);
            Assert.True(raw.Bytes.IsDefault);
            Assert.NotNull(raw.Reason);
            Assert.Equal(0, source.SourceReads);

            //◆ An invalid range is refused before admission takes a slot or anything is allocated, and both
            //◆ coordinates travel as the Int64 the request states.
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

            //◆ The artifact's own SourceDigest binds the frames it was encoded from. Offering it as the output's
            //◆ content digest is a different artifact's claim and is refused, never read.
            ReviewEvidenceAnswer sourceDigest = read.ReadEvidence(new ReviewEvidenceRequest(
                Artifact(binding, ArtifactRole.VideoOutput, "art-1", new ContentBinding(1024, "source-art-1")),
                0L, 4096L, cut), CancellationToken.None);
            Assert.Equal(PayloadReadStatus.Changed, sourceDigest.Status);
            Assert.Equal(ReviewFault.Changed, sourceDigest.Fault);
            Assert.True(sourceDigest.Bytes.IsDefault);
            Assert.Null(sourceDigest.Content);
            Assert.Null(sourceDigest.WholeDigestMatched);

            //◆ The right digest at the wrong length is equally not this accepted artifact.
            ReviewEvidenceAnswer wrongLength = read.ReadEvidence(new ReviewEvidenceRequest(
                Artifact(binding, ArtifactRole.VideoOutput, "art-1", new ContentBinding(999, "sha-art-1")),
                0L, 4096L, cut), CancellationToken.None);
            Assert.Equal(PayloadReadStatus.Changed, wrongLength.Status);

            //◆ An offset past the accepted length names no part of this artifact.
            ReviewEvidenceAnswer past = read.ReadEvidence(new ReviewEvidenceRequest(
                Artifact(binding, ArtifactRole.VideoOutput, "art-1", accepted), 2048L, 4096L, cut),
                CancellationToken.None);
            Assert.Equal(PayloadReadStatus.Refused, past.Status);
            Assert.Equal(ReviewFault.Invalid, past.Fault);

            //◆ Absent is the actual answer that a wholly readable pair recorded no such identity, never a source
            //◆ or file failure wearing an absence. Healthy after every refusal above, with every reader closed.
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

        //◆ The one path that needs the owned range reader, end to end over a real file: an accepted artifact's
        //◆ actual bytes, its observed binding and its actual whole-file knowledge, then the same artifact's
        //◆ mid-range, where no whole file was held and the knowledge is honestly unestablished.
        [Fact]
        public void ReadEvidence_ReadsTheAcceptedQualifiedBytesOfARetainedArtifact()
        {
            new QualifiedPayloadRoot("read-evidence-bytes").Run(root =>
            {
                byte[] payload = QualifiedPayloadRoot.Pattern(64);
                ContentBinding accepted = root.WritePayload(PayloadPath, payload);
                //◆ The record's accepted artifact names this file's own address and its own binding, so the read
                //◆ verifies against what was recorded rather than against anything this case asserts twice.
                CountedRecordSource source = CountedRecordSource.Healthy(
                    ReviewFacts.Commands(root.Binding, 512, 0), ReviewFacts.Evidence(root.Binding, 1024, 0),
                    ImmutableArray.Create(ReviewFacts.Activation(0, FrozenSoftFailureMaximum)),
                    ImmutableArray.Create(ReviewFacts.ArtifactAt(0, "art-1", PayloadPath, accepted)), FactBytes);
                //◆ The real payload owner over the real physical root, composed directly through this unit's own
                //◆ friend route: no foreign Composition and no factory overload exists to inject a stand-in.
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
                //◆ This call held the entire accepted length, so the whole-file answer is actual knowledge.
                Assert.True(whole.WholeDigestMatched);
                Assert.NotNull(whole.Content);
                Assert.Equal(accepted.Length, whole.Content.Length);
                Assert.Equal(accepted.Sha256, whole.Content.Sha256);

                //◆ A middle range returns only the requested bytes after verifying the accepted whole digest.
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

                //◆ Both ranges closed their own handle, so retirement joins an ended custody and the owned root
                //◆ below removes cleanly, which is itself the evidence no handle was left open.
                ReaderCloseAnswer retired = retrieval.Retire(cut, CancellationToken.None);
                Assert.Equal(ReaderCloseStatus.Retired, retired.Status);
                Assert.Equal(source.CommandOpens + source.EvidenceOpens, source.Closes);
            });
        }

        //◆ The owned range reader refuses an address it must not form and content that is not the accepted
        //◆ artifact, before it reads any byte of it, and stays healthy afterwards. Every refusal here is decided
        //◆ on this unit's own resolved address, never by trusting the caller's path.
        [Fact]
        public void QualifiedPayloadFiles_RefusesAnEscapingForeignChangedOrLapsedRangeBeforeServingAnyByte()
        {
            new QualifiedPayloadRoot("payload-refusals").Run(root =>
            {
                byte[] payload = QualifiedPayloadRoot.Pattern(32);
                ContentBinding accepted = root.WritePayload(PayloadPath, payload);
                QualifiedPayloadFiles payloads = new QualifiedPayloadFiles(TimeProvider.System);
                MonotonicCut cut = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromMinutes(2));

                //◆ A relative path climbing out of the execution folder is refused on its own text, so no full
                //◆ path is ever formed for it and nothing outside the supplied root can be opened.
                Assert.Equal(PayloadReadStatus.Refused, payloads.Read(root.Physical, root.Binding,
                    "..\\outside.mp4", accepted, 0L, 4096L, cut, CancellationToken.None).Status);
                //◆ A rooted path names its own volume and is never joined beneath this root.
                Assert.Equal(PayloadReadStatus.Refused, payloads.Read(root.Physical, root.Binding,
                    "C:\\Windows\\System32\\drivers\\etc\\hosts", accepted, 0L, 4096L, cut,
                    CancellationToken.None).Status);
                //◆ A foreign execution identity carrying a separator is refused as a name, so it can never become
                //◆ a folder beside this execution's own.
                ExecutionBinding foreign = new ExecutionBinding(root.Binding.Root, "..\\other", "act-1");
                Assert.Equal(PayloadReadStatus.Refused, payloads.Read(root.Physical, foreign,
                    PayloadPath, accepted, 0L, 4096L, cut, CancellationToken.None).Status);

                //◆ A path that names nothing is that payload's absence. An absence is never reported for a
                //◆ permission or device failure, and never as an empty healthy artifact.
                PayloadRead missing = payloads.Read(root.Physical, root.Binding, "evidence/not-written.mp4",
                    accepted, 0L, 4096L, cut, CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Absent, missing.Status);
                Assert.Null(missing.Bytes);

                //◆ The accepted length is part of the artifact's identity: another length is not it, and the
                //◆ length actually observed still travels as the real knowledge it is.
                PayloadRead otherLength = payloads.Read(root.Physical, root.Binding, PayloadPath,
                    new ContentBinding(999, accepted.Sha256), 0L, 4096L, cut, CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Changed, otherLength.Status);
                Assert.Null(otherLength.Bytes);
                Assert.NotNull(otherLength.Actual);
                Assert.Equal(payload.Length, otherLength.Actual.Length);
                Assert.Null(otherLength.Actual.Sha256);

                //◆ The right length with another digest is this path's bytes but not this artifact's: the whole
                //◆ file was actually hashed, so the disagreement is stated as false and no byte is served.
                PayloadRead otherDigest = payloads.Read(root.Physical, root.Binding, PayloadPath,
                    new ContentBinding(payload.Length, QualifiedPayloadRoot.Sha256Hex(QualifiedPayloadRoot.Pattern(31))),
                    0L, 4096L, cut, CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Changed, otherDigest.Status);
                Assert.Null(otherDigest.Bytes);
                Assert.False(otherDigest.WholeDigestMatched);
                Assert.Equal(accepted.Sha256, otherDigest.Actual.Sha256);

                //◆ Damage beyond the slice still invalidates the artifact's accepted whole digest.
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

                //◆ A spent cut is read before anything is opened: asked for a path that does not exist, a lapsed
                //◆ call answers Expired rather than the Absent it would have discovered by opening it.
                MonotonicCut lapsed = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero);
                Assert.Equal(PayloadReadStatus.Expired, payloads.Read(root.Physical, root.Binding,
                    "evidence/not-written.mp4", accepted, 0L, 4096L, lapsed, CancellationToken.None).Status);
                //◆ A withdrawn call is distinguished from a lapsed one on the same unopened path.
                using (CancellationTokenSource withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    Assert.Equal(PayloadReadStatus.Cancelled, payloads.Read(root.Physical, root.Binding,
                        "evidence/not-written.mp4", accepted, 0L, 4096L, cut, withdrawn.Token).Status);
                }

                //◆ Healthy after every refusal above: the real accepted payload still reads whole, so none of
                //◆ those answers wedged this owner or leaked a handle, and retirement then joins an ended custody.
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

        private sealed class AdvancingReadClock : TimeProvider
        {
            private long timestamp;
            public override long TimestampFrequency => 1000;
            public override long GetTimestamp() => timestamp++;
        }

        //◆ One real payload file beneath one isolated physical read root, addressed as every retained payload is.
        private const string PayloadPath = "evidence/art-1.mp4";

        //◆ One artifact reference of this execution, naming the identity and the content binding a caller claims.
        private static ArtifactReference Artifact(ExecutionBinding binding, ArtifactRole role, string identity,
            ContentBinding content)
        {
            return new ArtifactReference(binding, role, identity, "video/mp4", "mp4-baseline-v1", content);
        }

        //◆ Feed every continuation back until the read reports none, collecting each page's established rows with a
        //◆ group tag. The iteration bound and the per-page row cap are the test's own: a constant or stalled token
        //◆ exhausts the bound, and an empty page fails before any total is compared. Per-group order is source
        //◆ order, so the expectations below do not depend on where the page boundaries fell.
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
