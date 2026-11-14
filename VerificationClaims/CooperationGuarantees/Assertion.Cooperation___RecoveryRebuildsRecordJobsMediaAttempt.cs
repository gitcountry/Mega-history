//◆ Scope: Checks how recovery passes share and keep each course's one media attempt through the real Record.
using System;
using System.Collections.Immutable;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;
namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:        Checks how recovery passes share and keep each course's one media attempt through the real
    //◆               Record: one worker qualifies two executions' stills in turn.
    public sealed partial class RecoveryRebuildsRecordJobsCooperationTest
    {
        private const string StillId = "still-recovered-1";
        private const string StillPath = "frames/still-recovered-1.jpg";
        private const int TurnRounds = 12;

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
            InputAbsence absence = Assert.Single(PersistedAbsences(course, facts));
            Assert.Equal(Disposition.Absent, absence.Absence);
            Assert.Equal(HeldFrameId, absence.FrameId);
            Assert.Equal(completed.JobId, absence.CompletedJobId);
            Assert.False(File.Exists(input), "the eligible frame still stands at " + input);
            Assert.True(File.Exists(still), "the still's own file is gone from " + still);
        }
    }
}
