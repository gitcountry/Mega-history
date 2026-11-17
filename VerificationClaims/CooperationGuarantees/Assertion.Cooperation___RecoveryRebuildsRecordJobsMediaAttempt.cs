//◆ Scope: Checks how recovery passes share and keep each course's one media attempt through the real Record.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;
namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:        Checks how recovery passes share and keep each course's one media attempt through the real
    //◆               Record: one worker qualifies two executions' stills in turn, a completed job's held
    //◆               verification is collected and frees the encoder whatever became of its shared input, and a
    //◆               still's artifact or gap whose write went unacknowledged is written again, exactly, on a course
    //◆               held until that write is accepted or definitively rejected.
    public sealed partial class RecoveryRebuildsRecordJobsCooperationTest
    {
        private const string StillId = "still-recovered-1";
        private const string StillPath = "frames/still-recovered-1.jpg";
        private const int TurnRounds = 12;
        private const string OtherProfileDigest = "profile-digest-coop-other";
        private const int SharedPasses = 24;

        //◆ Scope:
        //◆   Covers:     One worker over the real Record and the real qualifier, passing over two executions of one
        //◆               root in turn. Each has one accepted window with one eligible frame and one still of its own
        //◆               JPEG bytes. Both seal and Review answers Ready for both; each job is encoded once, each
        //◆               eligible frame is reclaimed and each still's file stays.
        //◆   Excludes:   Native encoding and a real owner process: the encoder and host readings are controlled.
        //◆ BoundInference:
        //◆   From:       Each still ask returning only once no other still's decode acts, so the other execution's
        //◆               decode has finished before this one is submitted.
        //◆   Warrants:   A finished decode is collected by its own execution's next pass although the other still's
        //◆               decode was submitted after it finished.
        [Fact]
        public void Recovery_QualifiesAndFinalizesBothExecutionsStills_WhenOneWorkerPassesOverThemInTurn()
        {
            new ReadSelectionRecordCourse("RecoveryQualifiesTwoStills").Run(course => course.Sibling().Run(sibling =>
            {
                ExecutionFactsOffer facts = course.Records();
                ExecutionFactsOffer siblingFacts = sibling.Records();
                string firstInput;
                string secondInput;
                string firstStill = Stilled(course, facts, Color.DarkSlateBlue, 48, 32, out firstInput);
                string secondStill = Stilled(sibling, siblingFacts, Color.Goldenrod, 40, 24, out secondInput);
                var encoder = new ControlledEncoder(new byte[] { 6, 6, 6, 6, 6, 6, 6, 6 });
                EvidenceBytesOffer bytes = EvidenceBytesBox.Create(
                    new EvidenceBytesOptions(course.RootPath, course.Clock), EvidenceBytesBox.CreateJpegRules());
                IRecovery recovery = Spine(course, facts, encoder, qualifier: new AsksAgainWhileBusy(bytes.Qualification),
                    qualifierRetirement: bytes.Retirement);
                ReconcileAnswer retired = null;
                try
                {
                    var answered = new System.Collections.Generic.List<string>();
                    ReconcileStatus first = ReconcileStatus.Pending;
                    ReconcileStatus second = ReconcileStatus.Pending;
                    for (int round = 0; round < TurnRounds
                        && (first != ReconcileStatus.Settled || second != ReconcileStatus.Settled); round++)
                    {
                        if (first != ReconcileStatus.Settled) first = Turn(recovery, course, answered);
                        if (second != ReconcileStatus.Settled) second = Turn(recovery, sibling, answered);
                    }
                    Assert.True(first == ReconcileStatus.Settled && second == ReconcileStatus.Settled,
                        "both executions did not settle within " + TurnRounds + " rounds: "
                            + string.Join(" | ", answered));
                    Finished(course, facts, encoder, firstStill, firstInput);
                    Finished(sibling, siblingFacts, encoder, secondStill, secondInput);
                    Assert.Equal(2, encoder.Wrote.Count);

                    ReviewReadsOffer reviews = course.Reviews(facts.Read);
                    foreach (ExecutionBinding binding in new[] { course.Binding, sibling.Binding })
                    {
                        ReviewAnswer review = reviews.Review.OpenReview(new OpenReviewRequest(binding, course.Cut()),
                            CancellationToken.None);
                        Assert.Equal(ReviewStatus.Found, review.Status);
                        Assert.True(review.Final);
                        Assert.DoesNotContain(PendingWorkReason.FinalizeOwed, review.Readiness.Pending);
                        Assert.DoesNotContain(PendingWorkReason.JobsPending, review.Readiness.Pending);
                    }
                    FinalWaitAnswer waited = reviews.Wait.Wait(new FinalWaitRequest(
                        ImmutableArray.Create(course.Binding, sibling.Binding), TimeSpan.FromSeconds(2),
                        TimeSpan.FromMilliseconds(50)), CancellationToken.None);
                    Assert.Equal(FinalWaitExit.Ready, waited.Exit);
                }
                finally { retired = recovery.Retire(course.Cut(), CancellationToken.None); }
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            }));
        }

        private static ReconcileStatus Turn(IRecovery recovery, ReadSelectionRecordCourse course,
            System.Collections.Generic.List<string> answered)
        {
            ReconcileAnswer answer = recovery.ReconcileExecution(
                new ReconcileRequest(course.Binding, null, course.Cut()), CancellationToken.None);
            answered.Add(course.Binding.ExecutionId.Substring(0, 6) + ":" + answer.Status + ": " + answer.Reason);
            Assert.True(answer.Status == ReconcileStatus.Pending || answer.Status == ReconcileStatus.Settled,
                "a pass answered " + answer.Status + "/" + Pending(answer) + ": " + string.Join(" | ", answered));
            return answer.Status;
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Write one execution's closed capture: one accepted window over one eligible frame, and one
        //◆               still whose own JPEG of the given fill and size sits under that execution's folder. Answer
        //◆               the still's path and give the frame's.
        private static string Stilled(ReadSelectionRecordCourse course, ExecutionFactsOffer facts, Color fill,
            int width, int height, out string input)
        {
            FrameReference frame = Eligible(course, out input);
            string path = Published(course, StillPath);
            using (var surface = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                using (Graphics canvas = Graphics.FromImage(surface))
                using (var brush = new SolidBrush(fill))
                    canvas.FillRectangle(brush, 0, 0, width, height);
                surface.Save(path, ImageFormat.Jpeg);
            }
            var still = new StillFact(StillId, null, null, new FrameReference(StillId, StillPath,
                ControlledEncoder.Binding(File.ReadAllBytes(path)), null, course.Observed(300L),
                course.Observed(300L), FrameRepresentation.Observed, 2L));
            WriteClosedCaptureWith(course, facts, still, Overlapping(course, WindowId, 100L, 600L,
                ImmutableArray.Create(frame)));
            return path;
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Check one settled execution: its sealed prefix, its one job encoded once and completed, its
        //◆               still qualified as an artifact of its exact bytes, its eligible frame reclaimed with one
        //◆               absence, and its still's file kept.
        private static void Finished(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            ControlledEncoder encoder, string still, string input)
        {
            SourceRead settled = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            Assert.NotNull(settled.Finalized);
            Assert.Equal(settled.Evidence.ChainDigest, settled.Finalized.Evidence.ChainDigest);
            string own = Path.DirectorySeparatorChar + course.Binding.ExecutionId.ToLowerInvariant()
                + Path.DirectorySeparatorChar;
            Assert.Single(encoder.Wrote, scratch => scratch.IndexOf(own, StringComparison.OrdinalIgnoreCase) >= 0);
            JobProgress completed = Assert.Single(PersistedProgress(course, facts));
            Assert.Equal(JobStanding.Completed, completed.Standing);
            QualifiedArtifact kept = Assert.Single(PersistedArtifacts(course, facts), row => row.JobId == null);
            Assert.Equal(StillPath, kept.RelativePath);
            Assert.Equal(ControlledEncoder.Binding(File.ReadAllBytes(still)).Sha256, kept.Content.Sha256);
            AssertRecoveredStillSelection(course, facts, kept, File.ReadAllBytes(still));
            InputAbsence absence = Assert.Single(PersistedAbsences(course, facts));
            Assert.Equal(Disposition.Absent, absence.Absence);
            Assert.Equal(HeldFrameId, absence.FrameId);
            Assert.Equal(completed.JobId, absence.CompletedJobId);
            Assert.False(File.Exists(input), "the eligible frame still stands at " + input);
            Assert.True(File.Exists(still), "the still's own file is gone from " + still);
        }

        //◆ Scope:
        //◆   Covers:     Review's exact role, representation and rule selection of the still Recovery qualified and
        //◆               committed through the real Record, followed by retrieval of its actual bytes.
        //◆   Excludes:   A payload-I/O count, which only the Review owner's controlled port can observe.
        private static void AssertRecoveredStillSelection(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            QualifiedArtifact kept, byte[] expected)
        {
            Assert.True(string.IsNullOrEmpty(kept.JobId));
            ReviewReadsOffer review = course.Reviews(facts.Read);
            var wrong = new[]
            {
                new ArtifactReference(course.Binding, ArtifactRole.VideoOutput, kept.ArtifactId,
                    kept.Representation, kept.QualificationRule, kept.Content),
                new ArtifactReference(course.Binding, ArtifactRole.AdmittedStill, kept.ArtifactId,
                    kept.Representation + "-foreign", kept.QualificationRule, kept.Content),
                new ArtifactReference(course.Binding, ArtifactRole.AdmittedStill, kept.ArtifactId,
                    kept.Representation, kept.QualificationRule + "-foreign", kept.Content),
            };
            foreach (ArtifactReference reference in wrong)
            {
                ReviewEvidenceAnswer refused = review.Review.ReadEvidence(new ReviewEvidenceRequest(reference,
                    0L, expected.LongLength + 1L, course.Cut()), CancellationToken.None);
                Assert.Equal(PayloadReadStatus.Changed, refused.Status);
                Assert.Equal(ReviewFault.Changed, refused.Fault);
                Assert.True(refused.Bytes.IsDefault);
                Assert.Null(refused.Content);
                Assert.Null(refused.WholeDigestMatched);
            }

            var exact = new ArtifactReference(course.Binding, ArtifactRole.AdmittedStill, kept.ArtifactId,
                kept.Representation, kept.QualificationRule, kept.Content);
            ReviewEvidenceAnswer healthy = review.Review.ReadEvidence(new ReviewEvidenceRequest(exact, 0L,
                expected.LongLength + 1L, course.Cut()), CancellationToken.None);
            Assert.Equal(PayloadReadStatus.Read, healthy.Status);
            Assert.Equal(ReviewFault.None, healthy.Fault);
            Assert.Equal<byte>(expected, healthy.Bytes);
            Assert.Equal(expected.LongLength, healthy.Content.Length);
            Assert.Equal(kept.Content.Sha256, healthy.Content.Sha256);
            Assert.True(healthy.WholeDigestMatched);
        }

        //◆ Scope:
        //◆   Covers:     One worker over the real Record passing over two executions of one root. The first has two
        //◆               completed jobs, from two profiles, whose windows share their one eligible frame; the other
        //◆               has one job still to encode. Both executions' media go through one control that keeps an
        //◆               admitted verification's answer for that exact request, as the encoder does. The shared frame
        //◆               is removed once, by the job whose verification was delivered first; each job's verification
        //◆               is delivered once; the control ends holding nothing; and the other execution, answered Busy
        //◆               while an answer was kept, encodes and settles.
        //◆   Excludes:   Native encoding and decoding and a real owner process: media and host readings are
        //◆               controlled.
        [Fact]
        public void Recovery_RemovesASharedInputOnlyAfterItsOwnVerification_AndFreesTheEncoderForAnotherExecution()
        {
            new ReadSelectionRecordCourse("RecoverySharedInputEncoder").Run(course => course.Sibling().Run(sibling =>
            {
                ExecutionFactsOffer facts = course.Records();
                ExecutionFactsOffer siblingFacts = sibling.Records();
                string shared = SharedByTwoProfiles(course, facts);
                string own;
                WriteClosedCapture(sibling, siblingFacts, Overlapping(sibling, WindowId, 100L, 600L,
                    ImmutableArray.Create(Eligible(sibling, out own))));
                var delivery = new OneDelivery(course.RootPath);
                IRecovery recovery = Spine(course, facts, delivery);
                ReconcileAnswer retired = null;
                try
                {
                    var answered = new List<string>();
                    ReconcileStatus first = ReconcileStatus.Pending;
                    ReconcileStatus second = ReconcileStatus.Pending;
                    for (int pass = 0; pass < SharedPasses && delivery.Kept == null; pass++)
                        first = Turn(recovery, course, answered);
                    Assert.True(delivery.Kept != null, "no verification of a shared-input job was admitted: "
                        + string.Join(" | ", answered));
                    for (int pass = 0; pass < SharedPasses && delivery.Count("busy", sibling.Binding, null) == 0;
                        pass++)
                        second = Turn(recovery, sibling, answered);
                    Assert.True(delivery.Count("busy", sibling.Binding, null) != 0, "the other execution's media were"
                        + " never answered Busy while an answer was kept: " + string.Join(" | ", answered));
                    for (int round = 0; round < SharedPasses
                        && (first != ReconcileStatus.Settled || second != ReconcileStatus.Settled); round++)
                    {
                        if (first != ReconcileStatus.Settled) first = Turn(recovery, course, answered);
                        if (second != ReconcileStatus.Settled) second = Turn(recovery, sibling, answered);
                    }
                    Assert.True(first == ReconcileStatus.Settled && second == ReconcileStatus.Settled,
                        "both executions did not settle within " + SharedPasses + " rounds: "
                            + string.Join(" | ", answered) + "; media: " + delivery.Seen());
                    VerifiedBeforeRemoval(course, facts, delivery, shared);
                    Assert.Equal(JobStanding.Completed,
                        Assert.Single(PersistedProgress(sibling, siblingFacts)).Standing);
                    Assert.False(File.Exists(own), "the other execution's eligible frame still stands at " + own);
                }
                finally { retired = recovery.Retire(course.Cut(), CancellationToken.None); }
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            }));
        }

        //◆ Scope:
        //◆   Covers:     One worker over the real Record and one execution whose two completed jobs, from two
        //◆               profiles, share their one eligible frame, with media through the same delivery control. The
        //◆               pass that removes the frame, after the first job's verification was delivered, also admits
        //◆               the other job's verification: that job still reads the pass's starting fold and takes the
        //◆               freed attempt. Every later fold holds the frame's absence, yet that verification is
        //◆               delivered on a later pass, the control ends holding nothing and the execution settles.
        //◆   Excludes:   Native encoding and decoding and a real owner process: media and host readings are
        //◆               controlled.
        [Fact]
        public void Recovery_CollectsTheOtherJobsHeldVerification_AfterTheirSharedInputIsRemovedOnThatSamePass()
        {
            new ReadSelectionRecordCourse("RecoverySharedInputLaterVerification").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                string shared = SharedByTwoProfiles(course, facts);
                var delivery = new OneDelivery(course.RootPath);
                IRecovery recovery = Spine(course, facts, delivery);
                ReconcileAnswer retired = null;
                try
                {
                    var answered = new List<string>();
                    ReconcileStatus reached = ReconcileStatus.Pending;
                    int removedOn = -1;
                    for (int pass = 1; pass <= SharedPasses && reached != ReconcileStatus.Settled; pass++)
                    {
                        delivery.Pass = pass;
                        reached = Turn(recovery, course, answered);
                        if (removedOn < 0 && PersistedAbsences(course, facts).Length != 0) removedOn = pass;
                    }
                    Assert.True(removedOn > 0, "the shared frame was never removed: " + string.Join(" | ", answered));
                    string remover = Assert.Single(PersistedAbsences(course, facts)).CompletedJobId;
                    string other = Assert.Single(PersistedProgress(course, facts), row => row.JobId != remover).JobId;
                    int verified = delivery.At("delivered", course.Binding, remover);
                    Assert.True(verified > 0 && verified < removedOn, "job " + remover + " removed the shared frame on"
                        + " pass " + removedOn + " with no verification of its own delivered before it: "
                        + delivery.Seen());
                    Assert.True(delivery.At("admitted", course.Binding, other) == removedOn, "job " + other + "'s"
                        + " verification was not admitted on the pass that removed the frame: " + delivery.Seen());
                    Assert.True(delivery.At("delivered", course.Binding, other) > removedOn, "job " + other + "'s"
                        + " verification, admitted as the frame was removed, was never delivered: " + delivery.Seen());
                    Assert.True(reached == ReconcileStatus.Settled, "the execution did not settle within "
                        + SharedPasses + " passes: " + string.Join(" | ", answered));
                    VerifiedBeforeRemoval(course, facts, delivery, shared);
                }
                finally { retired = recovery.Retire(course.Cut(), CancellationToken.None); }
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            });
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Write one execution's closed capture: two accepted windows, of two profiles, over the same
        //◆               one eligible frame, so the window union keeps two jobs that share it. Answer that frame's
        //◆               path.
        private static string SharedByTwoProfiles(ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            string input;
            ImmutableArray<FrameReference> shared = ImmutableArray.Create(Eligible(course, out input));
            WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L, shared),
                new WindowFact(OverlappedId, null, TriggerClass.ExecutionTimeout,
                    course.VideoObligation(TriggerClass.ExecutionTimeout), OtherProfileDigest, course.Observed(150L),
                    course.Observed(500L), false, course.Observed(150L), shared, ImmutableArray<MissingExtent>.Empty,
                    Cause));
            return input;
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Check one settled execution of two completed jobs sharing one frame: the frame removed once,
        //◆               by the job whose verification was delivered first; each job's verification delivered exactly
        //◆               once; and nothing kept by the delivery control.
        private static void VerifiedBeforeRemoval(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            OneDelivery delivery, string shared)
        {
            InputAbsence absence = Assert.Single(PersistedAbsences(course, facts));
            Assert.Equal(HeldFrameId, absence.FrameId);
            Assert.Equal(Disposition.Absent, absence.Absence);
            Assert.False(File.Exists(shared), "the shared eligible frame still stands at " + shared);
            Assert.True(string.Equals(delivery.FirstDelivered(course.Binding), absence.CompletedJobId,
                StringComparison.Ordinal), "the shared frame was removed by job " + absence.CompletedJobId
                    + ", not by the job whose verification was delivered first: " + delivery.Seen());
            JobProgress[] completed = PersistedProgress(course, facts);
            Assert.Equal(2, completed.Length);
            foreach (JobProgress job in completed)
            {
                Assert.Equal(JobStanding.Completed, job.Standing);
                Assert.True(delivery.Count("delivered", course.Binding, job.JobId) == 1, "job " + job.JobId
                    + "'s verification was not delivered exactly once: " + delivery.Seen());
            }
            Assert.True(delivery.Kept == null, "the delivery control still keeps an answer: " + delivery.Seen());
        }

        //◆ Scope:
        //◆   Covers:     The encoder's admission and release of its one native delivery, for every execution of the
        //◆               root. A verification asked while nothing is kept reads the bytes standing at its published
        //◆               path, keeps that answer for its exact execution, job, attempt and path, and answers Pending
        //◆               with a native tail. Only that exact request asked again collects it, as Verified. While an
        //◆               answer is kept, every other verification and every encode is answered Busy. An encode asked
        //◆               while nothing is kept writes the controlled bytes at once.
        //◆   Excludes:   Native decoding and MP4 judgement, a delivery whose cut ends before it is collected, and the
        //◆               encoder's attempt slot beyond the kept answer.
        private sealed class OneDelivery : IVideoProcessing
        {
            private readonly string _root;
            private readonly ControlledEncoder _encodes = new ControlledEncoder(new byte[] { 7, 7, 7, 7, 7, 7, 7, 7 });
            private readonly List<Event> _events = new List<Event>();
            private string _standing;
            private ContentBinding _bytes;

            internal OneDelivery(string root) { _root = root; }

            internal int Pass { get; set; }
            internal VideoVerificationRequest Kept { get; private set; }

            public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
            {
                if (Kept != null) return Occupied(request.Binding, request.Job);
                return _encodes.ProcessVideo(request, cancellation);
            }

            public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request,
                CancellationToken cancellation)
            {
                if (Kept != null && !Exact(Kept, request)) return Occupied(request.Binding, request.Job);
                if (Kept != null)
                {
                    Kept = null;
                    _events.Add(new Event("delivered", request.Binding, request.Job, Pass));
                    return new VideoProcessingAnswer(VideoProcessingStatus.Verified,
                        new VerifiedVideoCandidate(_standing, _bytes), VideoPendingReason.None, null, null);
                }
                _standing = Path.Combine(_root, request.Binding.ExecutionId.ToLowerInvariant(),
                    request.OutputRelativePath.Replace('/', Path.DirectorySeparatorChar));
                _bytes = ControlledEncoder.Binding(File.ReadAllBytes(_standing));
                Kept = request;
                _events.Add(new Event("admitted", request.Binding, request.Job, Pass));
                return new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, VideoPendingReason.NativeTail,
                    null, null);
            }

            //◆ Scope:        The case's own reading of what this control admitted, delivered and refused.
            internal int Count(string what, ExecutionBinding binding, string jobId)
            {
                int found = 0;
                foreach (Event seen in _events)
                    if (seen.Is(what, binding, jobId)) found++;
                return found;
            }

            internal int At(string what, ExecutionBinding binding, string jobId)
            {
                foreach (Event seen in _events)
                    if (seen.Is(what, binding, jobId)) return seen.Pass;
                return -1;
            }

            internal string FirstDelivered(ExecutionBinding binding)
            {
                foreach (Event seen in _events)
                    if (seen.Is("delivered", binding, null)) return seen.Job;
                return null;
            }

            internal string Seen()
            {
                var told = new List<string>();
                foreach (Event seen in _events)
                    told.Add(seen.What + " " + seen.Execution.Substring(0, 6) + "/" + seen.Job + "@" + seen.Pass);
                return told.Count == 0 ? "nothing asked" : string.Join(", ", told);
            }

            private VideoProcessingAnswer Occupied(ExecutionBinding binding, VideoJob job)
            {
                _events.Add(new Event("busy", binding, job, Pass));
                return new VideoProcessingAnswer(VideoProcessingStatus.Busy, null, VideoPendingReason.EncoderBusy,
                    null, null);
            }

            private static bool Exact(VideoVerificationRequest kept, VideoVerificationRequest asked)
            {
                return asked != null && asked.Binding != null && asked.Job != null
                    && string.Equals(kept.Binding.ExecutionId, asked.Binding.ExecutionId, StringComparison.Ordinal)
                    && string.Equals(kept.Job.JobId, asked.Job.JobId, StringComparison.Ordinal)
                    && string.Equals(kept.AttemptId, asked.AttemptId, StringComparison.Ordinal)
                    && string.Equals(kept.OutputRelativePath, asked.OutputRelativePath, StringComparison.Ordinal);
            }

            private sealed class Event
            {
                internal Event(string what, ExecutionBinding binding, VideoJob job, int pass)
                {
                    What = what;
                    Execution = binding.ExecutionId;
                    Job = job == null ? null : job.JobId;
                    Pass = pass;
                }

                internal string What { get; }
                internal string Execution { get; }
                internal string Job { get; }
                internal int Pass { get; }

                internal bool Is(string what, ExecutionBinding binding, string jobId)
                {
                    return string.Equals(What, what, StringComparison.Ordinal)
                        && string.Equals(Execution, binding.ExecutionId, StringComparison.Ordinal)
                        && (jobId == null || string.Equals(Job, jobId, StringComparison.Ordinal));
                }
            }
        }

        //◆ Scope:
        //◆   Covers:     One worker over the real Record and the real qualifier, and one execution with one still
        //◆               whose qualified artifact's first write answers Uncertain after the real record committed it.
        //◆               The course stays owned, the worker clock moves on, and the same artifact is written again
        //◆               before anything else for that still: the record answers Existing, no second qualification
        //◆               is asked, the one artifact row carries the first observation and the execution settles.
        //◆   Excludes:   Native encoding and a real owner process: the encoder and host readings are controlled.
        [Fact]
        public void Recovery_WritesTheSameStillArtifactAgainOnItsCourse_WhenItsLandedAcknowledgementIsLost()
        {
            Assert.Equal(FactWriteStatus.Existing, LostStillWrite("RecoveryLandedStillArtifact", true, 48));
        }

        //◆ Scope:
        //◆   Covers:     The same execution, whose still artifact's first write answers Uncertain without reaching
        //◆               the real record. The same artifact is written again and the record answers Committed.
        //◆   Excludes:   Native encoding and a real owner process: the encoder and host readings are controlled.
        [Fact]
        public void Recovery_WritesTheSameStillArtifactAgainOnItsCourse_WhenItsUnlandedAcknowledgementIsLost()
        {
            Assert.Equal(FactWriteStatus.Committed, LostStillWrite("RecoveryUnlandedStillArtifact", false, 48));
        }

        //◆ Scope:
        //◆   Covers:     The same execution with a still wider than the frozen frame width, which the real qualifier
        //◆               refuses as over its bound, so recovery authors a gap. That gap's first write answers
        //◆               Uncertain without reaching the real record, and the worker clock then moves on. The same gap,
        //◆               of the first observation, is written again and committed, with no second qualification.
        //◆   Excludes:   Native encoding and a real owner process: the encoder and host readings are controlled.
        [Fact]
        public void Recovery_WritesTheSameStillGapAgainOnItsCourse_WhenItsAcknowledgementIsLostAndTheClockMoves()
        {
            Assert.Equal(FactWriteStatus.Committed, LostStillWrite("RecoveryUnlandedStillGap", false, 1300));
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Drive one execution with one still of the given width to its settlement while the first
        //◆               write of that still's artifact or gap answers Uncertain. Check that the course stays owned at
        //◆               that answer, then move the worker clock on, and check that no qualification is asked after
        //◆               the loss and that every later write and the one durable row carry the first authored
        //◆               observation. Answer the status of the write that followed the lost one.
        private static FactWriteStatus LostStillWrite(string caseName, bool lands, int width)
        {
            FactWriteStatus retried = FactWriteStatus.Unavailable;
            new ReadSelectionRecordCourse(caseName).Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                string input;
                Stilled(course, facts, Color.SeaGreen, width, 24, out input);
                var lost = new LostStillAcknowledgement(facts.Courses, lands ? "L" : "U");
                var clock = new MovedHostClock(new ControlledHostClock(course.Activation().Host));
                EvidenceBytesOffer bytes = EvidenceBytesBox.Create(
                    new EvidenceBytesOptions(course.RootPath, course.Clock), EvidenceBytesBox.CreateJpegRules());
                var qualifier = new CountedQualification(bytes.Qualification);
                IRecovery recovery = Spine(course, facts, new ControlledEncoder(new byte[] { 8, 8, 8, 8, 8, 8, 8, 8 }),
                    courses: lost, qualifier: qualifier, qualifierRetirement: bytes.Retirement, host: clock);
                ReconcileAnswer retired = null;
                try
                {
                    var answered = new List<string>();
                    int asked = -1;
                    ReconcileStatus reached = ReconcileStatus.Pending;
                    for (int pass = 0; pass < SharedPasses && reached != ReconcileStatus.Settled; pass++)
                    {
                        ReconcileAnswer answer = recovery.ReconcileExecution(
                            new ReconcileRequest(course.Binding, null, course.Cut()), CancellationToken.None);
                        reached = answer.Status;
                        answered.Add(answer.Status + ": " + answer.Reason);
                        if (asked < 0 && lost.Written.Count != 0)
                        {
                            Assert.True(reached == ReconcileStatus.Unavailable, "the pass whose still write answered"
                                + " Uncertain answered " + reached + ": " + answer.Reason);
                            Owned(course, facts);
                            asked = qualifier.Asks;
                            clock.Ahead = TimeSpan.FromMinutes(5);
                            continue;
                        }
                        Assert.True(reached == ReconcileStatus.Pending || reached == ReconcileStatus.Settled,
                            "a pass answered " + reached + ": " + string.Join(" | ", answered));
                    }
                    Assert.True(asked >= 0, "no write of the still was made: " + string.Join(" | ", answered));
                    Assert.True(reached == ReconcileStatus.Settled, "the execution did not settle within "
                        + SharedPasses + " passes: " + string.Join(" | ", answered));
                    Assert.True(qualifier.Asks == asked, "the still was qualified again after its write was lost: "
                        + asked + " asks before the loss, " + qualifier.Asks + " in all");
                    Assert.Equal(2, lost.Written.Count);
                    ObservationTime first = lost.Written[0];
                    Assert.True(SameObservation(first, lost.Written[1]), "the still's write after the loss carried"
                        + " another observation than its first");
                    ObservationTime durable = width > 1280
                        ? Assert.Single(PersistedRows(course, facts), row => row.Gap != null
                            && row.Gap.Origin == EvidenceSourceKind.VerificationStills).Gap.Observed
                        : Assert.Single(PersistedArtifacts(course, facts), row => row.JobId == null).Observed;
                    Assert.True(SameObservation(first, durable), "the durable still row carries another observation"
                        + " than the first one authored");
                    retried = lost.Retried;
                }
                finally { retired = recovery.Retire(course.Cut(), CancellationToken.None); }
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            });
            return retried;
        }

        //◆ Scope:
        //◆   Covers:     One worker over the real Record and the real qualifier, passing over two executions with one
        //◆               still each. A rival artifact of the same identity and a later observation is committed first,
        //◆               so the real record answers Conflict to the first execution's first still write and to the
        //◆               second execution's exact retry after its first write went unacknowledged. Each rejection is
        //◆               answered as it came and gives its course back, the unacknowledged write keeps its course,
        //◆               and the second execution's still is asked once the first course is given back. Only the
        //◆               rival rows stand, and both executions settle.
        //◆   Excludes:   Native encoding and a real owner process: the encoder and host readings are controlled. An
        //◆               append the real record leaves with Evidence unestablished, after which a write again on the
        //◆               same course may never answer Committed or Existing. That Record recovery obligation is shared
        //◆               with the video artifact and completion pair.
        [Fact]
        public void Recovery_GivesAStillsCourseBack_WhenTheRecordRejectsItsFirstWriteOrItsExactRetry()
        {
            new ReadSelectionRecordCourse("RecoveryRejectedStill").Run(course => course.Sibling().Run(sibling =>
            {
                ExecutionFactsOffer facts = course.Records();
                ExecutionFactsOffer siblingFacts = sibling.Records();
                string input;
                Stilled(course, facts, Color.Firebrick, 48, 32, out input);
                Stilled(sibling, siblingFacts, Color.Teal, 40, 24, out input);
                var rivals = new LostStillAcknowledgement(facts.Courses, "RUR");
                EvidenceBytesOffer bytes = EvidenceBytesBox.Create(
                    new EvidenceBytesOptions(course.RootPath, course.Clock), EvidenceBytesBox.CreateJpegRules());
                var qualifier = new CountedQualification(bytes.Qualification);
                IRecovery recovery = Spine(course, facts, new ControlledEncoder(new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 }),
                    courses: rivals, qualifier: qualifier, qualifierRetirement: bytes.Retirement);
                ReconcileAnswer retired = null;
                try
                {
                    var answered = new List<string>();
                    ReconcileAnswer first = Until(recovery, course, rivals, 1, answered);
                    Assert.True(first.Status == ReconcileStatus.Refused, "the pass whose first still write was"
                        + " rejected answered " + first.Status + ": " + first.Reason);
                    Owned(course, facts, false);
                    int asked = qualifier.Asks;
                    ReconcileAnswer lost = Until(recovery, sibling, rivals, 2, answered);
                    Assert.True(qualifier.Asks > asked, "the other execution's still was not asked after the first"
                        + " course was given back: " + string.Join(" | ", answered));
                    Assert.True(lost.Status == ReconcileStatus.Unavailable, "the pass whose still write answered"
                        + " Uncertain answered " + lost.Status + ": " + lost.Reason);
                    Owned(sibling, siblingFacts, true);
                    ReconcileAnswer retried = Until(recovery, sibling, rivals, 3, answered);
                    Assert.True(retried.Status == ReconcileStatus.Refused, "the pass whose exact retry was rejected"
                        + " answered " + retried.Status + ": " + retried.Reason);
                    Owned(sibling, siblingFacts, false);
                    Assert.Equal(new[]
                        { FactWriteStatus.Conflict, FactWriteStatus.Uncertain, FactWriteStatus.Conflict },
                        rivals.Answered);
                    Assert.True(SameObservation(rivals.Written[1], rivals.Written[2]), "the retry carried another"
                        + " observation than the write it repeats");

                    ReconcileStatus one = ReconcileStatus.Pending;
                    ReconcileStatus two = ReconcileStatus.Pending;
                    for (int round = 0; round < TurnRounds
                        && (one != ReconcileStatus.Settled || two != ReconcileStatus.Settled); round++)
                    {
                        if (one != ReconcileStatus.Settled) one = Turn(recovery, course, answered);
                        if (two != ReconcileStatus.Settled) two = Turn(recovery, sibling, answered);
                    }
                    Assert.True(one == ReconcileStatus.Settled && two == ReconcileStatus.Settled,
                        "both executions did not settle within " + TurnRounds + " rounds: "
                            + string.Join(" | ", answered));
                    Assert.Equal(3, rivals.Written.Count);
                    Assert.True(SameObservation(rivals.Rivals[0], Assert.Single(PersistedArtifacts(course, facts),
                        row => row.JobId == null).Observed), "the first execution's still row is not the rival's");
                    Assert.True(SameObservation(rivals.Rivals[1], Assert.Single(PersistedArtifacts(sibling,
                        siblingFacts), row => row.JobId == null).Observed), "the second execution's still row is not"
                        + " the rival's");
                }
                finally { retired = recovery.Retire(course.Cut(), CancellationToken.None); }
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            }));
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Pass over one execution until the still writes made reach the given count, and answer the
        //◆               pass that made the last of them.
        private static ReconcileAnswer Until(IRecovery recovery, ReadSelectionRecordCourse course,
            LostStillAcknowledgement writes, int count, List<string> answered)
        {
            for (int pass = 0; pass < SharedPasses; pass++)
            {
                ReconcileAnswer answer = recovery.ReconcileExecution(
                    new ReconcileRequest(course.Binding, null, course.Cut()), CancellationToken.None);
                answered.Add(course.Binding.ExecutionId.Substring(0, 6) + ":" + answer.Status + ": " + answer.Reason);
                if (writes.Written.Count >= count) return answer;
            }
            Assert.True(false, "still write " + count + " was not made within " + SharedPasses + " passes: "
                + string.Join(" | ", answered));
            return null;
        }

        //◆ BoundInference:
        //◆   From:       The origin's own deny-writer read answering Busy, or WriterExcluded.
        //◆   Warrants:   A writer still holds this execution's record course, or none does.
        private static void Owned(ReadSelectionRecordCourse course, ExecutionFactsOffer facts, bool held = true)
        {
            SourceRead sources = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read,
                "the record's own source read answered " + sources.Status + "/" + sources.Fault);
            ReleaseRead exclusion = facts.Read.ReadReleasedHandoff(course.Binding, sources.Commands,
                course.Cut(), CancellationToken.None);
            ReleaseReadStatus expected = held ? ReleaseReadStatus.Busy : ReleaseReadStatus.WriterExcluded;
            Assert.True(exclusion.Status == expected, (held ? "the course was given back while its still write stood"
                + " unacknowledged" : "the course was not shown given back after its still write was rejected")
                + ": the origin's deny-writer read answered " + exclusion.Status);
        }

        private static bool SameObservation(ObservationTime first, ObservationTime other)
        {
            return first != null && other != null
                && string.Equals(first.ClockDomain, other.ClockDomain, StringComparison.Ordinal)
                && first.ReceiptTick == other.ReceiptTick && first.UtcBefore == other.UtcBefore
                && first.UtcAfter == other.UtcAfter;
        }

        //◆ Scope:
        //◆   Covers:     The real course factory and work port, except that each still artifact or still gap written
        //◆               through them follows the case's script, one letter per write in order. L answers Uncertain
        //◆               after the real record committed it, U answers Uncertain without asking the real record, and
        //◆               R first commits a rival artifact of the same identity and a later observation, then asks the
        //◆               real record. Later writes reach it untouched. Each still write's observation, each rival's,
        //◆               each answer given and the real answer to the second write are kept for the case.
        //◆   Excludes:   Every other call and stream, which reach the real course untouched.
        private sealed class LostStillAcknowledgement : IRecordCourseFactory
        {
            private readonly IRecordCourseFactory _real;
            private readonly string _script;

            internal LostStillAcknowledgement(IRecordCourseFactory real, string script)
            {
                _real = real;
                _script = script;
            }

            internal List<ObservationTime> Written { get; } = new List<ObservationTime>();
            internal List<ObservationTime> Rivals { get; } = new List<ObservationTime>();
            internal List<FactWriteStatus> Answered { get; } = new List<FactWriteStatus>();
            internal FactWriteStatus Retried { get; private set; } = FactWriteStatus.Unavailable;

            public void Create(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                out IRecordWork work)
            {
                IRecordWork real;
                _real.Create(out control, out commands, out capture, out real);
                work = real == null ? null : new LosingWork(this, real);
            }

            private FactWriteAnswer Write(ObservationTime observed, Func<FactWriteAnswer> write,
                Func<QualifiedArtifact> rival, Func<QualifiedArtifact, FactWriteAnswer> record)
            {
                Written.Add(observed);
                char step = Written.Count <= _script.Length ? _script[Written.Count - 1] : '-';
                if (step == 'L' || step == 'U')
                {
                    if (step == 'L') Committed("the still write whose acknowledgement is lost", write());
                    Answered.Add(FactWriteStatus.Uncertain);
                    return new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.Unestablished, null);
                }
                if (step == 'R')
                {
                    if (rival == null) throw new InvalidOperationException("no rival is scripted for a still gap");
                    QualifiedArtifact made = rival();
                    Rivals.Add(made.Observed);
                    Committed("the rival still write", record(made));
                }
                FactWriteAnswer answer = write();
                Answered.Add(answer.Status);
                if (Written.Count == 2) Retried = answer.Status;
                return answer;
            }

            private sealed class LosingWork : IRecordWork
            {
                private readonly LostStillAcknowledgement _gate;
                private readonly IRecordWork _real;

                internal LosingWork(LostStillAcknowledgement gate, IRecordWork real) { _gate = gate; _real = real; }

                public FactWriteAnswer RecordArtifact(QualifiedArtifact artifact, MonotonicCut cut,
                    CancellationToken cancellation)
                {
                    if (artifact == null || artifact.JobId != null)
                        return _real.RecordArtifact(artifact, cut, cancellation);
                    return _gate.Write(artifact.Observed, () => _real.RecordArtifact(artifact, cut, cancellation),
                        () => Rival(artifact), made => _real.RecordArtifact(made, cut, cancellation));
                }

                public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
                {
                    if (gap == null || gap.Origin != EvidenceSourceKind.VerificationStills)
                        return _real.RecordGap(gap, cut, cancellation);
                    return _gate.Write(gap.Observed, () => _real.RecordGap(gap, cut, cancellation), null, null);
                }

                //◆ Scope:        The same artifact observed one second later, which the record answers by its whole
                //◆               payload under the same identity.
                private static QualifiedArtifact Rival(QualifiedArtifact artifact)
                {
                    ObservationTime at = artifact.Observed;
                    return new QualifiedArtifact(artifact.ArtifactId, artifact.JobId, artifact.Command,
                        artifact.Representation, artifact.QualificationRule, artifact.RelativePath, artifact.Content,
                        artifact.SourceDigest, new ObservationTime(at.ClockDomain, at.SourceKnown, at.SourceTick,
                            at.ReceiptTick, at.UtcDisposition, at.UtcBefore + TimeSpan.FromSeconds(1),
                            at.UtcAfter + TimeSpan.FromSeconds(1), at.Shape, at.Precision));
                }

                public FactWriteAnswer RecordProgress(JobProgress progress, MonotonicCut cut,
                    CancellationToken cancellation)
                { return _real.RecordProgress(progress, cut, cancellation); }

                public FactWriteAnswer RecordAbsence(InputAbsence absence, MonotonicCut cut,
                    CancellationToken cancellation)
                { return _real.RecordAbsence(absence, cut, cancellation); }

                public RecordOpenStatus EstablishExistingEvidence(MonotonicCut cut, CancellationToken cancellation,
                    out RecordFault fault)
                { return _real.EstablishExistingEvidence(cut, cancellation, out fault); }

                public FactWriteAnswer RecordRecoveredLifecycle(LifecycleFact fact, TerminalProposal terminal,
                    MonotonicCut cut, CancellationToken cancellation)
                { return _real.RecordRecoveredLifecycle(fact, terminal, cut, cancellation); }

                public FactWriteAnswer CloseRecoveredRecording(RecordingClosure closure, MonotonicCut cut,
                    CancellationToken cancellation)
                { return _real.CloseRecoveredRecording(closure, cut, cancellation); }

                public FactWriteAnswer CloseRecoveredCapture(CaptureClosure closure, MonotonicCut cut,
                    CancellationToken cancellation)
                { return _real.CloseRecoveredCapture(closure, cut, cancellation); }

                public FactWriteAnswer DefineRecoveredJob(VideoJob job, MonotonicCut cut,
                    CancellationToken cancellation)
                { return _real.DefineRecoveredJob(job, cut, cancellation); }

                public FactWriteAnswer BindRecoveredHandoff(HandoffFact handoff, MonotonicCut cut,
                    CancellationToken cancellation)
                { return _real.BindRecoveredHandoff(handoff, cut, cancellation); }

                public FactWriteAnswer Finalize(FinalizedFact finalized, MonotonicCut cut,
                    CancellationToken cancellation)
                { return _real.Finalize(finalized, cut, cancellation); }

                public FactWriteAnswer RecordPublication(PublicationFact publication, MonotonicCut cut,
                    CancellationToken cancellation)
                { return _real.RecordPublication(publication, cut, cancellation); }

                public SourceRead CopyStablePrefixes(RecordPrefix commands, RecordPrefix evidence, StorageRoot stage,
                    MonotonicCut cut, CancellationToken cancellation)
                { return _real.CopyStablePrefixes(commands, evidence, stage, cut, cancellation); }
            }
        }

        //◆ Scope:        The real qualifier, with a count of the asks that reach it.
        private sealed class CountedQualification : IRepresentationQualification
        {
            private readonly IRepresentationQualification _real;

            internal CountedQualification(IRepresentationQualification real) { _real = real; }

            internal int Asks { get; private set; }

            public QualificationResult QualifyRepresentation(QualificationRequest request,
                CancellationToken cancellation)
            {
                Asks++;
                return _real.QualifyRepresentation(request, cancellation);
            }
        }

        //◆ Scope:
        //◆   Covers:     The controlled host readings, with the worker clock's reading moved on by the case.
        //◆   Excludes:   Any process or machine reading of its own, which reach the controlled host unchanged.
        private sealed class MovedHostClock : IHostObservation
        {
            private readonly ControlledHostClock _host;

            internal MovedHostClock(ControlledHostClock host) { _host = host; }

            internal TimeSpan Ahead { get; set; }

            public ClockReading ReadClock()
            {
                ClockReading read = _host.ReadClock();
                ObservationTime at = read.Observed;
                return new ClockReading(read.Timestamp, new ObservationTime(at.ClockDomain, at.SourceKnown,
                    at.SourceTick, at.ReceiptTick, at.UtcDisposition, at.UtcBefore + Ahead, at.UtcAfter + Ahead,
                    at.Shape, at.Precision));
            }

            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
                CancellationToken cancellation)
            { return _host.ObserveProcesses(request, cancellation); }

            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            { return _host.SampleMachine(request, cancellation); }
        }
    }
}
