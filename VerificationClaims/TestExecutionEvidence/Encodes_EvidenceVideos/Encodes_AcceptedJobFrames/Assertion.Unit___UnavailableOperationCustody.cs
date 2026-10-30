// ◆ Nonterminal operation faults and omitted answers preserve the same owned attempt and candidate until joined.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    public sealed class UnavailableOperationCustodyUnitTest
    {
        private static readonly CancellationToken None = CancellationToken.None;

        // [Constraint] Substitute responses prove caller custody and progress, not actual memory depletion.
        [Fact]
        public void SliceAndFinalizeUnavailable_JoinAbandonBeforeKeyedDeferral_ThenFreshHealthyWorkCompletes()
        {
            foreach (bool finalize in new[] { false, true })
            {
                var parts = Primed();
                JobRef job = AttemptParts.Job("exec-a", "job-1");
                if (finalize) parts.Encoder.FinalizeAnswers.Enqueue(EncodeStatus.Unavailable);
                else parts.Encoder.SliceAnswers.Enqueue(EncodeStatus.Unavailable);
                parts.Encoder.AbandonAnswers.Enqueue(EncodeStatus.Unfinished);
                ProcessVideoRequest first = parts.Request(job);
                LapseOnNextAbandon(parts, first);
                Assert.Equal(VideoProcessingStatus.Expired, parts.Attempt.ProcessVideo(first, None).Status);
                AssertExpiredUnkeyedRequest(parts, first);
                Assert.Equal(VideoProcessingStatus.Busy, parts.Attempt.ProcessVideo(parts.Request(AttemptParts.Job("exec-a", "other")), None).Status);
                Assert.Single(parts.Admission.Released());
                Assert.DoesNotContain(parts.Jobs.Requests(), p => p.Kind == ProgressKind.Irrecoverable || p.Kind == ProgressKind.Completed);
                int slices = parts.Encoder.Count("EncodeFor"), finishes = parts.Encoder.Count("Finalize");

                VideoProcessingAnswer joined = parts.Attempt.ProcessVideo(parts.Request(job), None);
                Assert.Equal(VideoProcessingStatus.Pending, joined.Status);
                Assert.Equal(PendingReason.ResourcesUnknown, joined.Pending);
                Assert.Equal(slices, parts.Encoder.Count("EncodeFor"));
                Assert.Equal(finishes, parts.Encoder.Count("Finalize"));
                Assert.Equal(2, parts.Encoder.Count("Abandon"));
                Assert.Same(parts.Jobs.Requests()[0].Opening, parts.Jobs.Requests().Last().Opening);
                Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
                Assert.Equal(2, parts.Encoder.Count("Begin"));
                Assert.NotEqual(parts.Jobs.Requests()[0].Opening.AttemptId,
                    parts.Jobs.Requests().Last(p => p.Kind == ProgressKind.Processing).Opening.AttemptId);
                JobRef other = AttemptParts.Job("exec-a", "other");
                parts.Accept(other);
                Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(other), None).Status);
            }
        }

        [Fact]
        public void FirstUnfinishedOrUnavailableBinding_IsPinnedBeforeKeep_ChangedBytesNeverSubstitute()
        {
            foreach (DecodeBackStatus initial in new[] { DecodeBackStatus.Unfinished, DecodeBackStatus.Unavailable })
            {
                var parts = Primed();
                JobRef job = AttemptParts.Job("exec-a", "job-1");
                parts.Encoder.DecodeAnswers.Enqueue(Observation(initial, 'a'));
                ProcessVideoRequest first = parts.Request(job);
                if (initial == DecodeBackStatus.Unfinished) parts.Encoder.OnDecode = () =>
                {
                    parts.Encoder.OnDecode = null;
                    Lapse(parts, first);
                };
                Assert.Equal(initial == DecodeBackStatus.Unfinished ? VideoProcessingStatus.Expired : VideoProcessingStatus.Unavailable,
                    parts.Attempt.ProcessVideo(first, None).Status);
                Assert.Equal(initial == DecodeBackStatus.Unfinished,
                    first.Cut.Lapsed(parts.Clock.GetElapsedTime(first.Cut.EntryTimestamp)));
                int slices = parts.Encoder.Count("EncodeFor"), finishes = parts.Encoder.Count("Finalize");
                parts.Encoder.DecodeAnswers.Enqueue(Observation(DecodeBackStatus.Decoded, 'b'));
                Assert.Equal(VideoProcessingStatus.Uncertain, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
                Assert.DoesNotContain(parts.Jobs.Requests(), p => p.Kind == ProgressKind.Completed || p.Kind == ProgressKind.Irrecoverable);
                Assert.Equal(1, parts.Encoder.Count("RemoveScratch"));
                Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
                Assert.Equal(1, parts.Encoder.Count("Begin"));
                Assert.Equal(slices, parts.Encoder.Count("EncodeFor"));
                Assert.Equal(finishes, parts.Encoder.Count("Finalize"));
                Assert.Equal(new string('a', 64), parts.Jobs.Requests().Last().Candidate.Binding.Sha256);
            }
        }

        [Fact]
        public void MissingBeginWithSessionSliceFinalizeOrAbandon_OnlyJoinsTheExactSessionBeforeRelease()
        {
            foreach (int mode in new[] { 0, 1, 2, 3 })
            {
                var parts = Primed();
                JobRef job = AttemptParts.Job("exec-a", "job-1");
                if (mode == 0) parts.Encoder.NullBeginWithSession = true;
                if (mode == 1) parts.Encoder.NullSlice = true;
                if (mode == 2) parts.Encoder.NullFinalize = true;
                if (mode == 3)
                {
                    parts.Encoder.SliceAnswers.Enqueue(EncodeStatus.Unavailable);
                    parts.Encoder.NullAbandon = true;
                }
                else parts.Encoder.AbandonAnswers.Enqueue(EncodeStatus.Unfinished);
                ProcessVideoRequest first = parts.Request(job);
                if (mode != 3) LapseOnNextAbandon(parts, first);
                Assert.Equal(mode == 3 ? VideoProcessingStatus.Unavailable : VideoProcessingStatus.Expired,
                    parts.Attempt.ProcessVideo(first, None).Status);
                if (mode != 3) AssertExpiredUnkeyedRequest(parts, first);
                Assert.Equal(VideoProcessingStatus.Busy, parts.Attempt.ProcessVideo(parts.Request(AttemptParts.Job("exec-a", "other")), None).Status);
                Assert.Single(parts.Admission.Released());
                Assert.DoesNotContain(parts.Jobs.Requests(), p => p.Kind == ProgressKind.Irrecoverable || p.Kind == ProgressKind.Completed);
                int slices = parts.Encoder.Count("EncodeFor"), finishes = parts.Encoder.Count("Finalize");
                Assert.Equal(VideoProcessingStatus.Pending, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
                Assert.Equal(1, parts.Encoder.Count("Begin"));
                Assert.Equal(slices, parts.Encoder.Count("EncodeFor"));
                Assert.Equal(finishes, parts.Encoder.Count("Finalize"));
                Assert.Equal(2, parts.Encoder.Count("Abandon"));
                Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            }
        }

        [Fact]
        public void MissingBeginWithoutSession_RetainsTheOriginalOpening_AndMissingDecodeRemainsOwed()
        {
            var parts = Primed();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Encoder.NullBeginWithoutSession = true;
            Assert.Equal(VideoProcessingStatus.Unavailable, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            parts.Encoder.DecodeAnswers.Enqueue(null);
            Assert.Equal(VideoProcessingStatus.Unavailable, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Single(parts.Jobs.Requests(), p => p.Kind == ProgressKind.Processing);
            Assert.Same(parts.Encoder.Begun()[0], parts.Encoder.Begun()[1]);
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Equal(2, parts.Encoder.Count("Begin"));
            Assert.DoesNotContain(parts.Jobs.Requests(), p => p.Kind == ProgressKind.Irrecoverable);
        }

        // [Constraint] A supplied conclusive failure is not a cleanup acknowledgement. The scripted cleanup tail
        //   must join before that failure can enter the existing terminal recorder; no native failure is injected.
        [Fact]
        public void ConclusiveFault_WithUnfinishedCleanup_CannotTerminalizeOrAdmitForeignWorkUntilJoined()
        {
            var parts = Primed();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Encoder.SliceAnswers.Enqueue(EncodeStatus.Failed);
            parts.Encoder.AbandonWaits = 1;
            ProcessVideoRequest first = parts.Request(job);
            LapseOnNextAbandon(parts, first);
            Assert.Equal(VideoProcessingStatus.Expired, parts.Attempt.ProcessVideo(first, None).Status);
            AssertExpiredUnkeyedRequest(parts, first);
            Assert.DoesNotContain(parts.Jobs.Requests(), p => p.Kind == ProgressKind.Irrecoverable);
            Assert.Single(parts.Admission.Released());
            Assert.Equal(VideoProcessingStatus.Busy, parts.Attempt.ProcessVideo(parts.Request(AttemptParts.Job("exec-a", "other")), None).Status);
            Assert.Equal(1, parts.Encoder.Count("RemoveScratch"));
            Assert.Equal(VideoProcessingStatus.Irrecoverable, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Single(parts.Jobs.Requests(), p => p.Kind == ProgressKind.Irrecoverable);
            Assert.Equal(1, parts.Encoder.Count("Begin"));
            Assert.Equal(2, parts.Encoder.Count("Abandon"));
        }

        private static AttemptParts Primed()
        {
            var parts = new AttemptParts();
            // [Constraint] Actual InventoryCommitter rejects an already lapsed progress request before work. These
            //   cases use CancellationToken.None; keep the open-cut default and model that elapsed-first producer
            //   boundary.
            parts.Jobs.OnRecord = request =>
            {
                if (request.Cut.Lapsed(parts.Clock.GetElapsedTime(request.Cut.EntryTimestamp)))
                    parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Expired, CandidateRejection.None));
            };
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            Assert.Equal(PendingReason.NotStarted, parts.Attempt.ProcessVideo(parts.Request(job), None).Pending);
            return parts;
        }

        private static void AssertExpiredUnkeyedRequest(AttemptParts parts, ProcessVideoRequest original)
        {
            ProgressRequest attempted = parts.Jobs.Requests().Last();
            Assert.Equal(ProgressKind.Pending, attempted.Kind);
            Assert.Null(attempted.Opening);
            Assert.Equal(original.Cut.EntryTimestamp, attempted.Cut.EntryTimestamp);
            Assert.Equal(original.Cut.Bound, attempted.Cut.Bound);
            Assert.True(original.Cut.Lapsed(parts.Clock.GetElapsedTime(original.Cut.EntryTimestamp)));
        }

        // [Constraint] Only logical time changes: an Unfinished substitute response must follow the ORIGINAL
        //   caller's cut lapse. Clear the hook before the next independently admitted request.
        private static void LapseOnNextAbandon(AttemptParts parts, ProcessVideoRequest request)
        {
            parts.Encoder.OnAbandon = () =>
            {
                parts.Encoder.OnAbandon = null;
                Lapse(parts, request);
            };
        }

        private static void Lapse(AttemptParts parts, ProcessVideoRequest request)
        {
            ((ManualClock)parts.Clock).Advance(request.Cut.Remaining(parts.Clock.GetElapsedTime(request.Cut.EntryTimestamp))
                + TimeSpan.FromTicks(1));
        }

        private static DecodeBackOutcome Observation(DecodeBackStatus status, char digest)
        {
            return new DecodeBackOutcome(status, status == DecodeBackStatus.Decoded ? 3 : 0,
                new ContentBinding(4096, new string(digest, 64)),
                ImmutableArray.Create(new DecodedSample(0, 1000000), new DecodedSample(1000000, 1000000),
                    new DecodedSample(2000000, 1000000)), 10000000);
        }
    }
}
