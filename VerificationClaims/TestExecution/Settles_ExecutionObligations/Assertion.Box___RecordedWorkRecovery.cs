//◆ Scope: Checks real Record recovery, torn Evidence, held custody, handoff and progress of eligible work.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    //◆ Scope:
    //◆   Covers:     Observe independent recovery progress beside a held course, and exact sibling admission after a
    //◆               session-ended answer. Observe too the recovered handoff and the pass-boundary release of the
    //◆               origin's Commands writer, also of a course its live writer handed off and across a held
    //◆               synchronous media call, a retained media attempt crossing that reopen, and publication,
    //◆               settlement and discharge of a record finalized before its first publication row, including
    //◆               one whose retained video is published without a re-encode. The torn Evidence case checks
    //◆               repair against the exact accepted prefix and later release. The cut-back case checks the
    //◆               finalized Record's refusal of a recovered capture closure its visible Evidence lost. The
    //◆               concluded case checks a course given back while its worker lives and swept at retirement.
    //◆   Excludes:   Missed or Busy kick discovery, native encoder ending and the killed-owner Product course.
    public sealed class RecordedWorkRecoveryTest
    {
        private const long MaximumRowBytes = 256 * 1024;
        private const string WindowId = "window-held-course";
        private const string Cause = "deadline-held-course";
        private const string EndCause = "normal-end-concluded";
        private const string ClockDomain = "box-clock-1";
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use two nonoverlapping accepted windows for the sibling scenario.
        //◇   Because:    The real union forms two distinct jobs rather than one merge.
        private const string FirstWindowId = "window-sibling-first";
        private const string SecondWindowId = "window-sibling-second";
        //◆ Scope:
        //◆   Covers:     Supply known bytes at the real WorkFiles scratch locator.
        //◆   Excludes:   MP4 encoding, media framing, decode and qualification.
        private static readonly byte[] KnownBytes = new byte[] { 3, 3, 3, 3, 3, 3, 3, 3 };
        private static readonly TimeSpan Budget = TimeSpan.FromMinutes(2);
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the spent-cut pass a few seconds.
        //◇   Because:    Its open and fold must reach the job definition first, also on a loaded host.
        private static readonly TimeSpan SpentBudget = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan BreakBound = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);
        private static readonly TimeSpan ProgressBound = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan JoinBound = TimeSpan.FromSeconds(120);
        //◇ CiteReliedOnFact:
        //◇   Source:     Windows MAX_PATH, Microsoft file-path limits.
        //◇   Fact:       A full path has at most 259 characters without the long-path opt-in.
        private const int MaximumPathCharacters = 259;

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Run A and B on separate threads and hold A's real recovery Open under a Windows oplock.
        //◇   Because:    A lock held across the whole worker would prevent B's bounded pass from returning. A
        //◇               worker-wide gate would answer B Busy.
        //◆ Scope:
        //◆   Covers:     Use the public worker factory, real Record and shared union. Observe B's own job in its record
        //◆               during A's held Open, and A's job after release.
        //◆   Excludes:   Finalization and publication while a course is held. This composition supplies no established
        //◆               completeness or media answers.
        [Fact]
        public void Recovery_KeepsHeldCourseNativeCustodyWhileHealthyBindingProgresses()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "held-course-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding held = ExecutionIdentity.BindInvocation(root, "invocation-held-" + Token());
            ExecutionBinding healthy = ExecutionIdentity.BindInvocation(root, "invocation-healthy-" + Token());
            var producers = new List<IRecordControl>();
            FileOpenOplock hold = null;
            IRecovery recovery = null;
            Task heldPass = null;
            Task healthyPass = null;
            bool retired = false;
            try
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Locate A's Commands by its unique published prefix length before introducing B.
                //◇   Because:    The case holds its actual file without assuming a filename.
                long heldCommands;
                ExecutionFactsOffer heldRecord = Departed(root, held, producers, out heldCommands);
                string heldPath = SoleFileOfLength(rootPath, heldCommands);
                ExecutionFactsOffer healthyRecord = Departed(root, healthy, producers, out _);
                recovery = Worker(root, rootPath);

                hold = FileOpenOplock.Open(heldPath);
                IRecovery subject = recovery;
                ReconcileAnswer heldAnswer = null;
                heldPass = Task.Factory.StartNew(() => heldAnswer = subject.ReconcileExecution(
                    new ReconcileRequest(held, null, Cut()), CancellationToken.None), TaskCreationOptions.LongRunning);
                Assert.True(hold.WaitBreak(BreakBound), "no real open reached A's held Commands file " + heldPath);
                Assert.False(heldPass.Wait(Quiet), "A's held recovery pass already returned");
                //◆ BoundInference:
                //◆   From:       The oplock break, A's unreturned pass and its competing Busy answer. B returns and
                //◆               its Record contains the expected job while A is still held.
                //◆   Warrants:   A's exact course stays occupied while B progresses independently.
                ReconcileAnswer competing = recovery.ReconcileExecution(new ReconcileRequest(held, null, Cut()),
                    CancellationToken.None);
                Assert.Equal(ReconcileStatus.Busy, competing.Status);
                Assert.True(competing.NativeCustodyOwed);

                ReconcileAnswer healthyAnswer = null;
                healthyPass = Task.Factory.StartNew(() => healthyAnswer = subject.ReconcileExecution(
                    new ReconcileRequest(healthy, null, Cut()), CancellationToken.None),
                    TaskCreationOptions.LongRunning);
                Assert.True(healthyPass.Wait(ProgressBound),
                    "B's recovery did not return within " + ProgressBound + " while A's open was held");
                PendingGivenBack("B", healthyAnswer);
                Assert.Equal(WindowId, Assert.Single(Assert.Single(JobsOf(healthyRecord, root, healthy)).WindowIds));

                Assert.False(heldPass.Wait(Quiet), "A's held recovery pass returned before its hold was released");
                Assert.Equal(new[] { held.ExecutionId }, Executions(recovery.ReadRetainedBindings()));

                hold.Close();
                hold = null;
                Assert.True(heldPass.Wait(JoinBound), "A's recovery pass did not return after its hold was released");
                PendingGivenBack("A", heldAnswer);
                Assert.Equal(WindowId, Assert.Single(Assert.Single(JobsOf(heldRecord, root, held)).WindowIds));
                ReconcileAnswer closed = recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            }
            catch (Exception primary)
            {
                //◆ Duty:
                //◆   Actor:      The case.
                //◆   Do:         Release the hold and join both passes before retiring or closing owners. Keep raw
                //◆               inputs on body failure and report cleanup beside the primary error.
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(hold, new[] { heldPass, healthyPass }, retired ? null : recovery,
                    producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            List<string> unconfirmed = Cleanup(null, new[] { heldPass, healthyPass }, null, producers);
            if (unconfirmed.Count == 0)
            {
                try { Directory.Delete(owned, true); }
                catch (IOException failure) { unconfirmed.Add("owned root removal failed: " + failure.Message); }
                catch (UnauthorizedAccessException failure)
                { unconfirmed.Add("owned root removal failed: " + failure.Message); }
            }
            if (unconfirmed.Count > 0)
                throw new InvalidOperationException("cleanup was not confirmed; owned inputs are retained at " + owned
                    + ": " + string.Join("; ", unconfirmed));
        }

        //◆ Scope:
        //◆   Covers:     Exercise the real dispatcher, recovery, custody, Record, and no-replace publication with
        //◆               scripted media. The ended answer frees only this course's reservation. Its same-execution
        //◆               sibling is asked on the pass that applies that answer and completes on the next, while an
        //◆               independent execution progresses on a later page.
        //◆   Excludes:   A real encode, observed host stamps and a joined Fact spanning real GDI+ refusal and
        //◆               dispatcher release.
        //◆ BoundInference:
        //◆   From:       The ended attempt's later request.
        //◆   Warrants:   The same key and scratch locator are rederived. Its own job remains Pending without
        //◆               completion, artifact or input absence.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use one actual folder item per pass and the real terminal fold.
        //◇   Because:    The kicked target is attempted before its page, the page skips that target and advances only
        //◇               after the page was attempted. Media is reached only after an earlier accepted terminal is
        //◇               folded.
        [Fact]
        public void Recovery_AdmitsASiblingJobAndThenALaterPageExecution_WhenOneAttemptsSessionEndedWithNothingRetained()
        {
            TwoJobRoot prepared = Prepared();
            bool retired = false;
            try
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Select the ended job from the terminal and jobs actually read back from the record.
                //◇   Because:    The script is pinned to accepted identities rather than media request order.
                DispatchSummary first = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, first.Standing);
                Assert.False(first.NativeCustodyOwed);
                Assert.Empty(prepared.Media.Asked);
                VideoJob[] jobs = JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target);
                Assert.Equal(2, jobs.Length);
                string ended = JobNaming(jobs, FirstWindowId);
                string sibling = JobNaming(jobs, SecondWindowId);
                Assert.Empty(JobsOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));
                prepared.Media.Ends(prepared.Target, ended, VideoPendingReason.AttemptEnded,
                    CleanupOutcome.Removed);

                DispatchSummary asking = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, asking.Standing);
                Assert.True(asking.NativeCustodyOwed, "the asking sweep disclosed no custody over "
                    + asking.Visited + " execution(s), complete=" + asking.TraversalComplete);
                Assert.Equal(new[] { ended }, AskedOf(prepared.Media, prepared.Target).ToArray());
                Assert.Empty(ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                DispatchSummary second = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, second.Standing);
                Assert.True(second.NativeCustodyOwed, "the sibling-asking sweep disclosed no custody over "
                    + second.Visited + " execution(s), complete=" + second.TraversalComplete);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Count only this execution's own requests, by execution identity and JobId.
                //◇   Because:    The later-page execution's first job shares the ended job's ID.
                List<ProcessVideoRequest> own = RequestsOf(prepared.Media, prepared.Target);
                Assert.True(own.Count == 2, "the sibling job of this same execution was not"
                    + " asked on the pass that applied the ended attempt: " + own.Count
                    + " media request(s), the pass answered " + second.Standing + " over " + second.Visited
                    + " execution(s)");
                Assert.Equal(new[] { ended, sibling }, AskedOf(prepared.Media, prepared.Target).ToArray());
                Assert.Empty(ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                DispatchSummary completing = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, completing.Standing);
                JobProgress completed = Assert.Single(ProgressOf(prepared.TargetRecord, prepared.Root,
                    prepared.Target));
                Assert.Equal(sibling, completed.JobId);
                Assert.Equal(JobStanding.Completed, completed.Standing);
                QualifiedArtifact artifact = Assert.Single(ArtifactsOf(prepared.TargetRecord, prepared.Root,
                    prepared.Target));
                Assert.Equal(sibling, artifact.JobId);
                Assert.Equal(completed.Output.ArtifactId, artifact.ArtifactId);
                Assert.Equal(Bound(KnownBytes).Sha256, artifact.Content.Sha256);
                string published = Path.Combine(prepared.RootPath, prepared.Target.ExecutionId,
                    artifact.RelativePath);
                Assert.True(File.Exists(published), "the artifact's own relative path must name a published file");
                Assert.Empty(AbsencesOf(prepared.TargetRecord, prepared.Root, prepared.Target));
                Assert.Empty(AbsencesOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));
                Assert.Single(JobsOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));
                Assert.True(asking.TraversalComplete, "the second sweep did not complete its traversal");

                Swept(prepared);
                own = RequestsOf(prepared.Media, prepared.Target);
                Assert.True(own.Count == 3, "this execution's own media requests: "
                    + string.Join(", ", AskedOf(prepared.Media, prepared.Target)));
                Assert.Equal(ended, own[2].Job.JobId);
                Assert.Equal(own[0].AttemptId, own[2].AttemptId);
                Assert.Equal(own[0].ScratchLocator, own[2].ScratchLocator);
                Assert.Single(ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                for (int sweep = 0; sweep < 4
                    && ProgressOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage).Length == 0; sweep++)
                    Swept(prepared);
                JobProgress later = Assert.Single(ProgressOf(prepared.LaterRecord, prepared.Root,
                    prepared.LaterPage));
                Assert.Equal(JobStanding.Completed, later.Standing);
                Assert.Single(ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                Assert.Empty(prepared.Worker.Recovery.ReadRetainedBindings());
                Assert.Equal(ReaderCloseStatus.Retired,
                    prepared.Worker.DispatchRetirement.Retire(Cut(), CancellationToken.None).Status);
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Scope:
        //◆   Covers:     Use the same dispatcher setup with a scripted retained native tail. Observe that the exact
        //◆               attempt key and scratch remain held, the sibling receives no request and neither job records a
        //◆               terminal row.
        //◆   Excludes:   Dispatcher reason text, actual media and later-page execution progress.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the retained-tail control alongside the ended-session case.
        //◇   Because:    A broad release that admitted the sibling for any Pending answer would fail this control.
        [Fact]
        public void Recovery_StartsNoSecondAttemptBesideAnOwedNativeTail_AndKeepsThatExactAttemptSlot()
        {
            TwoJobRoot prepared = Prepared();
            bool retired = false;
            try
            {
                DispatchSummary first = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, first.Standing);
                Assert.Empty(prepared.Media.Asked);
                VideoJob[] jobs = JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target);
                Assert.Equal(2, jobs.Length);
                string owing = JobNaming(jobs, FirstWindowId);
                prepared.Media.Ends(prepared.Target, owing, VideoPendingReason.NativeTail,
                    CleanupOutcome.Remaining);

                DispatchSummary second = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, second.Standing);
                Assert.Equal(new[] { owing }, AskedJobs(prepared.Media));
                Assert.Empty(ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target));
                Assert.Empty(ArtifactsOf(prepared.TargetRecord, prepared.Root, prepared.Target));
                Assert.Empty(AbsencesOf(prepared.TargetRecord, prepared.Root, prepared.Target));
                //◆ BoundInference:
                //◆   From:       WriterExcluded on the origin's own file after this exact pass.
                //◆   Warrants:   An unestablished completeness assessment no longer keeps this course. This
                //◆               pass folded its own ending, appended nothing and asked media for the
                //◆               same retained tail, and gave the course back with its attempt kept.
                Assert.Equal(ReleaseReadStatus.WriterExcluded, Exclusion(prepared).Status);

                Swept(prepared);
                Assert.Equal(2, prepared.Media.Asked.Count);
                Assert.Equal(owing, prepared.Media.Asked[1].Job.JobId);
                Assert.Equal(prepared.Media.Asked[0].AttemptId, prepared.Media.Asked[1].AttemptId);
                Assert.Equal(prepared.Media.Asked[0].ScratchLocator, prepared.Media.Asked[1].ScratchLocator);

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                Assert.Equal(ReaderCloseStatus.Retired,
                    prepared.Worker.DispatchRetirement.Retire(Cut(), CancellationToken.None).Status);
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Scope:
        //◆   Covers:     Each media request of the real dispatcher's passes, probed from inside the media call by
        //◆               the real deny-writer read of both executions' own files, and each job's verified
        //◆               candidate published on a later pass without a second encode.
        //◆   Excludes:   Native encoding and the later page's own progress beyond its probe.
        [Fact]
        public void Recovery_AsksMediaOnlyWhileItHoldsNoCourse_AndPublishesEachVerifiedCandidateWithoutASecondEncode()
        {
            TwoJobRoot prepared = Prepared();
            bool retired = false;
            try
            {
                var probed = new List<string>();
                prepared.Media.Probe = () => probed.Add(
                    Exclusion(prepared, prepared.Target, prepared.TargetRecord).Status + "/"
                    + Exclusion(prepared, prepared.LaterPage, prepared.LaterRecord).Status);
                for (int sweep = 0; sweep < 8 && CompletedOf(prepared) < 2; sweep++) Swept(prepared);

                Assert.NotEmpty(probed);
                foreach (string seen in probed)
                    Assert.True(seen == "WriterExcluded/WriterExcluded", "a media call was made while a course"
                        + " of this worker was held (target/later page): " + string.Join(", ", probed));
                Assert.Equal(2, CompletedOf(prepared));
                Assert.Equal(2, ArtifactsOf(prepared.TargetRecord, prepared.Root, prepared.Target).Length);
                List<string> asked = AskedOf(prepared.Media, prepared.Target);
                Assert.Equal(2, asked.Count);
                Assert.NotEqual(asked[0], asked[1]);

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Scope:
        //◆   Covers:     The media gate across courses: while the kicked target's close is unobserved, the later
        //◆               page's deferred encode is not asked; once that close is confirmed it is.
        //◆   Excludes:   Native encoding and what the target owes beyond its close.
        [Fact]
        public void Recovery_AsksNoMediaWhileAnEarlierCoursesCloseIsUnobserved_AndAsksItOnceThatCloseIsConfirmed()
        {
            RecordReplies replies = null;
            TwoJobRoot prepared = Prepared(courses: real => replies = new RecordReplies(real));
            bool retired = false;
            try
            {
                replies.HoldClose(prepared.Target);
                for (int sweep = 0; sweep < 6; sweep++) Swept(prepared);
                Assert.True(AskedOf(prepared.Media, prepared.LaterPage).Count == 0, "the later page's encoder was"
                    + " asked while the target's course was still held");
                Assert.True(replies.WithheldCloses > 0, "the target's close was never asked");
                Assert.NotEmpty(JobsOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));

                replies.ReleaseClose();
                for (int sweep = 0; sweep < 4 && AskedOf(prepared.Media, prepared.LaterPage).Count == 0; sweep++)
                    Swept(prepared);
                Assert.NotEmpty(AskedOf(prepared.Media, prepared.LaterPage));

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
            }
            catch (Exception primary)
            {
                if (replies != null) replies.ReleaseClose();
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Scope:
        //◆   Covers:     A lost acknowledgement of the first artifact write, landed or not: the retained artifact
        //◆               and completion are written again on a later pass, with no second encode and no
        //◆               verification of the published output.
        //◆   Excludes:   Native encoding and the later page's own progress.
        [Fact]
        public void Recovery_RetriesALostArtifactAcknowledgementThatDidNotLand_WithoutASecondEncode()
        {
            LostArtifactRetried(false);
        }

        [Fact]
        public void Recovery_RetriesALostArtifactAcknowledgementThatLanded_WithoutASecondEncodeOrAVerification()
        {
            LostArtifactRetried(true);
        }

        private static void LostArtifactRetried(bool lands)
        {
            RecordReplies replies = null;
            TwoJobRoot prepared = Prepared(courses: real => replies = new RecordReplies(real));
            bool retired = false;
            try
            {
                Swept(prepared);
                replies.LoseNextArtifact(lands);
                for (int sweep = 0; sweep < 8 && CompletedOf(prepared) < 2; sweep++) Swept(prepared);

                Assert.Equal(1, replies.LostArtifacts);
                List<string> asked = AskedOf(prepared.Media, prepared.Target);
                Assert.True(asked.Count == 2 && asked[0] != asked[1], "each job must be encoded once: "
                    + string.Join(", ", asked));
                Assert.Equal(0, prepared.Media.Verifications);
                Assert.Equal(2, CompletedOf(prepared));
                Assert.Equal(2, ArtifactsOf(prepared.TargetRecord, prepared.Root, prepared.Target).Length);

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Scope:
        //◆   Covers:     A pass that opened its course and ends at its first job definition on an answer other than
        //◆               Pending: a scripted Unavailable write, the real write after the pass's own cut is spent, and
        //◆               the real write after its request is withdrawn. Right after it returns, no native custody is
        //◆               disclosed and the real deny-writer read of the origin's own file acquires its writer
        //◆               exclusion. The next pass reopens, folds afresh and defines both jobs.
        //◆   Excludes:   Media and the later page, which these direct passes never reach.
        [Fact]
        public void Recovery_GivesItsCourseBack_WhenAJobDefinitionAnswersUnavailable()
        {
            GivenBackAtAJobDefinition(ReconcileStatus.Unavailable);
        }

        [Fact]
        public void Recovery_GivesItsCourseBack_WhenItsCutIsSpentBeforeAJobDefinition()
        {
            GivenBackAtAJobDefinition(ReconcileStatus.Expired);
        }

        [Fact]
        public void Recovery_GivesItsCourseBack_WhenItsRequestIsWithdrawnBeforeAJobDefinition()
        {
            GivenBackAtAJobDefinition(ReconcileStatus.Cancelled);
        }

        private static void GivenBackAtAJobDefinition(ReconcileStatus ending)
        {
            RecordReplies replies = null;
            TwoJobRoot prepared = Prepared(courses: real => replies = new RecordReplies(real));
            bool retired = false;
            try
            {
                using (var withdrawn = new CancellationTokenSource())
                {
                    bool reached = false;
                    replies.Defining = asked =>
                    {
                        reached = true;
                        if (ending == ReconcileStatus.Unavailable)
                            return new FactWriteAnswer(FactWriteStatus.Unavailable, RecordFault.Unestablished, null);
                        if (ending == ReconcileStatus.Cancelled) withdrawn.Cancel();
                        else Spent(asked);
                        return null;
                    };
                    var cut = new MonotonicCut(TimeProvider.System.GetTimestamp(),
                        ending == ReconcileStatus.Expired ? SpentBudget : Budget);
                    ReconcileAnswer ended = prepared.Worker.Recovery.ReconcileExecution(
                        new ReconcileRequest(prepared.Target, null, cut), withdrawn.Token);
                    Assert.True(reached, "the pass reached no job definition: " + ended.Status + ": " + ended.Reason);
                    Assert.True(ended.Status == ending && !ended.NativeCustodyOwed, "the pass answered "
                        + ended.Status + ", NativeCustodyOwed=" + ended.NativeCustodyOwed + ": " + ended.Reason);
                }
                Assert.Empty(prepared.Worker.Recovery.ReadRetainedBindings());
                //◆ BoundInference:
                //◆   From:       WriterExcluded on the origin's own file right after a pass that ended on this answer.
                //◆   Warrants:   The pass gave its course back at its own boundary.
                Assert.Equal(ReleaseReadStatus.WriterExcluded, Exclusion(prepared).Status);
                Assert.Empty(JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                ReconcileAnswer reopened = prepared.Worker.Recovery.ReconcileExecution(
                    new ReconcileRequest(prepared.Target, null, Cut()), CancellationToken.None);
                Assert.True(reopened.Status == ReconcileStatus.Pending, "the reopened pass answered "
                    + reopened.Status + ": " + reopened.Reason);
                Assert.Equal(2, JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target).Length);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, Exclusion(prepared).Status);

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Duty:
        //◆   Actor:      The case, inside the pass.
        //◆   Do:         Wait until the pass's own cut has ended, so the real write that follows meets a spent cut.
        private static void Spent(MonotonicCut cut)
        {
            long waiting = TimeProvider.System.GetTimestamp();
            while (cut.End(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp), false) == CutEnd.None)
            {
                if (TimeProvider.System.GetElapsedTime(waiting) > ProgressBound)
                    throw new TimeoutException("the pass's cut did not end within " + ProgressBound);
                Thread.Sleep(10);
            }
        }

        //◆ Scope:
        //◆   Covers:     One worker whose kicked execution keeps a read cursor with an unobserved close, beside a
        //◆               later execution whose video that hold postpones. Its censuses end blocked with nothing
        //◆               pending, also once the read has ended, and its retirement closes the held writer with
        //◆               nothing completed or reclaimed. A later worker composed the supported way then takes both
        //◆               courses, completes their video and reclaims their frames.
        //◆   Excludes:   The worker's process, its exit code and its pacing, which WorkerCourse, ProcessExit and
        //◆               RuntimeCommandEntry own. A real stalled read: the cursor's close is held by the substitute.
        //◇ CiteReliedOnFact:
        //◇   Source:     WorkerCourse.Drain, ProcessExit.AwaitRetirement and RuntimeCommandEntry.RunWorker.
        //◇   Fact:       The case proves the writer was held, is excluded after retirement, the exact video and
        //◇               frames stay owed, and a later composed worker finishes both courses. The worker's exit code 1
        //◇               is traced from the source (WorkerCourse returns Unavailable for a complete trustworthy
        //◇               blocked census with nothing pending; RunWorker waits for ProcessExit in its finally and
        //◇               returns 1 when the drain was Unavailable and every owner's retirement completed without a
        //◇               confirmed retirement failure, which includes owners beyond the two exercised here). It is
        //◇               not a measured process exit.
        [Fact]
        public void Recovery_LeavesAnOwedReadCursorToRetirement_ThenALaterWorkerFinishesBothCourses()
        {
            OwesOneEvidenceClose stalled = null;
            TwoJobRoot prepared = Prepared(reads: inner => stalled = new OwesOneEvidenceClose(inner), framed: true);
            stalled.Hold(prepared.Target);
            bool retired = false;
            WorkerObligationsOffer successor = null;
            bool successorRetired = false;
            try
            {
                string seen;
                Assert.True(Blocked(prepared, 4, out seen), "the first worker's censuses never ended blocked with"
                    + " nothing pending: " + seen);
                Assert.Equal(1, stalled.Owed);
                Assert.Empty(prepared.Media.Asked);
                //◆ BoundInference:
                //◆   From:       A later census still blocked after the stalled read ended, with the kicked
                //◆               execution's writer still held.
                //◆   Warrants:   No ordinary pass closes that cursor. Only retirement does.
                stalled.Ease();
                Assert.True(Blocked(prepared, 1, out seen), "the census after the read ended was not blocked: "
                    + seen);
                Assert.Equal(ReleaseReadStatus.Busy, Exclusion(prepared).Status);

                Assert.Equal(ReaderCloseStatus.Retired,
                    prepared.Worker.DispatchRetirement.Retire(Cut(), CancellationToken.None).Status);
                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.True(closed.Status == ReconcileStatus.Settled && !closed.NativeCustodyOwed,
                    "the first worker's retirement answered " + closed.Status + ": " + closed.Reason);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, Exclusion(prepared).Status);
                Assert.Empty(prepared.Media.Asked);
                //◆ Invariant:    The first worker leaves the accepted video and its frames owed.
                foreach (ExecutionBinding binding in new[] { prepared.Target, prepared.LaterPage })
                {
                    ExecutionFactsOffer record = binding == prepared.Target ? prepared.TargetRecord
                        : prepared.LaterRecord;
                    Assert.Empty(ProgressOf(record, prepared.Root, binding));
                    Assert.Empty(ArtifactsOf(record, prepared.Root, binding));
                    Assert.Empty(AbsencesOf(record, prepared.Root, binding));
                    Assert.Equal(binding == prepared.Target ? 2 : 1, Frames(prepared, binding).Length);
                }

                var media = new EndsOneAttemptThenEncodes();
                successor = Successor(prepared, media);
                for (int at = 0; at < 24 && Completed(prepared) < 3; at++)
                    successor.Dispatch.RunDispatch(new RunDispatchRequest(prepared.Target, Cut()),
                        CancellationToken.None);
                Assert.Equal(3, Completed(prepared));
                Assert.Equal(3, media.Asked.Count);
                for (int at = 0; at < 8 && (Frames(prepared, prepared.Target).Length > 0
                    || Frames(prepared, prepared.LaterPage).Length > 0); at++)
                    successor.Dispatch.RunDispatch(new RunDispatchRequest(prepared.Target, Cut()),
                        CancellationToken.None);
                Assert.Empty(Frames(prepared, prepared.Target));
                Assert.Empty(Frames(prepared, prepared.LaterPage));
                Assert.Equal(2, AbsencesOf(prepared.TargetRecord, prepared.Root, prepared.Target).Length);
                Assert.Single(AbsencesOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));

                List<string> ended = Retired(successor);
                successorRetired = true;
                Assert.True(ended.Count == 0, string.Join("; ", ended));
            }
            catch (Exception primary)
            {
                if (successor != null && !successorRetired) Retired(successor);
                stalled.Ease();
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Sweep whole censuses as WorkerCourse does, and report whether one ended with blocked work,
        //◆               no pending work and no partial or expired page.
        private static bool Blocked(TwoJobRoot prepared, int censuses, out string seen)
        {
            var told = new List<string>();
            for (int census = 0; census < censuses; census++)
            {
                int pending = 0;
                bool blocked = false;
                bool untrusted = false;
                for (int page = 0; page < 8; page++)
                {
                    DispatchSummary pass = Swept(prepared);
                    told.Add(pass.Standing + "/" + pass.Pending + (pass.Partial ? "/partial" : ""));
                    if (pass.Partial || pass.Standing == DispatchStanding.Expired) untrusted = true;
                    pending += pass.Pending;
                    if (pass.Standing == DispatchStanding.Unavailable) blocked = true;
                    if (pass.TraversalComplete) break;
                }
                if (blocked && !untrusted && pending == 0)
                {
                    seen = string.Join(" ", told);
                    return true;
                }
            }
            seen = string.Join(" ", told);
            return false;
        }

        //◆ Scope:
        //◆   Covers:     An owner that departed without binding its handoff gets one durably bound, and the
        //◆               origin's Commands writer is given back at that pass's own boundary with no Retire
        //◆               asked, while this execution's video job is still pending and its prefix unsealed.
        //◆               The real release observer reads the origin's own file for each of the three standings.
        //◆   Excludes:   Any materialization claim, and the media surface entirely: this composition
        //◆               establishes no self identity, so no attempt is named and the encoder, qualifier and
        //◆               host clock stay unestablished.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold no attempt at all.
        //◇   Because:    The entry then holds nothing but its course, which is what lets the released pass
        //◇               truthfully stop disclosing native custody.
        [Fact]
        public void Recovery_BindsTheRecoveredHandoffAndFreesTheStrandedRunnerInOrdinaryProgress_WhileItsOwnVideoJobIsStillPending()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "stranded-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-stranded-" + Token());
            var producers = new List<IRecordControl>();
            IRecovery recovery = null;
            bool retired = false;
            try
            {
                ExecutionFactsOffer record = Departed(root, binding, producers, out _);
                RecordReplies replies = null;
                recovery = Worker(root, rootPath, Path.Combine(owned, "published"),
                    real => replies = new RecordReplies(real));
                ILiveHandoff observer = Observer(record, binding);

                //◆ BoundInference:
                //◆   From:       HandoffNotBound before any recovery course exists.
                //◆   Warrants:   The origin's file is readable and unheld, so the missing handoff alone shuts
                //◆               the gate. That is the stranding this correction addresses.
                Assert.Empty(recovery.ReadRetainedBindings());
                SettlementAnswer unbound = observer.ReadSettlement(Settlement(binding, null), CancellationToken.None);
                Assert.Equal(SettlementStatus.Owed, unbound.Status);
                Assert.Equal(SettlementBlocker.HandoffNotBound, Assert.Single(unbound.Blockers));

                SettlementAnswer held = null;
                replies.Closing = () =>
                {
                    replies.Closing = null;
                    held = observer.ReadSettlement(Settlement(binding, null), CancellationToken.None);
                };
                ReconcileAnswer first = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                PendingGivenBack("the stranded execution", first);
                Assert.Contains(ReconcilePending.FinalizationOwed, first.Pending);
                Assert.Empty(HandoffsOf(record, root, binding));
                Assert.Empty(recovery.ReadRetainedBindings());
                //◆ BoundInference:
                //◆   From:       OriginWriterBusy while this worker's own pass holds that exact file, read
                //◆               just before that pass closes it.
                //◆   Warrants:   The gate names the present holder rather than a host that may still write.
                Assert.NotNull(held);
                Assert.Equal(SettlementStatus.Owed, held.Status);
                Assert.Equal(SettlementBlocker.OriginWriterBusy, Assert.Single(held.Blockers));
                //◆ BoundInference:
                //◆   From:       HandoffNotBound after that pass gave the course back.
                //◆   Warrants:   The first boundary alone does not free the runner; the handoff still has to bind.
                Assert.Equal(SettlementBlocker.HandoffNotBound,
                    Unsettled(observer, Settlement(binding, null)));

                ReconcileAnswer second = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.Equal(ReconcileStatus.Pending, second.Status);
                Assert.Contains(ReconcilePending.JobsPending, second.Pending);
                Assert.False(second.NativeCustodyOwed);
                Assert.Empty(recovery.ReadRetainedBindings());

                //◆ Invariant:    Every field of the one handoff row is either a durable row's value or a fixed
                //◆               unclaimed one.
                TerminalSnapshot terminal = TerminalOf(record, root, binding);
                HandoffFact bound = Assert.Single(HandoffsOf(record, root, binding));
                Assert.Equal("recovered-handoff-" + binding.ExecutionId, bound.Identity);
                Assert.Equal(terminal.Basis.FactId, bound.Terminal.FactId);
                Assert.Equal(terminal.Basis.Kind, bound.Terminal.Kind);
                Assert.Equal(4120, bound.Host.Pid);
                Assert.True(SameInstant(terminal.Observed, bound.Observed),
                    "the handoff must hand over the durable terminal row's own observation");
                Assert.Equal(ObservedEffect.Unknown, bound.ForegroundCleanup);
                Assert.Equal(TerminalDeliveryStanding.None, bound.Delivery);
                Assert.Null(bound.Capture);
                Assert.Null(bound.Evidence);
                Assert.Equal(RecordFault.Unestablished, bound.EvidenceFault);

                SourceRead sources = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Null(sources.Finalized);
                Assert.Empty(ProgressOf(record, root, binding));
                Assert.Single(JobsOf(record, root, binding));

                //◆ BoundInference:
                //◆   From:       Settled and Discharged over the real origin file after that boundary close.
                //◆   Warrants:   The originating runner is free while this execution's own video is pending.
                SettlementAnswer settled = observer.ReadSettlement(
                    Settlement(binding, terminal.Identity), CancellationToken.None);
                Assert.Equal(SettlementStatus.Settled, settled.Status);
                Assert.Equal(SettlementBasis.Discharged, settled.Basis);
                Assert.Empty(settled.Blockers);

                ReconcileAnswer third = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.Equal(ReconcileStatus.Pending, third.Status);
                Assert.Contains(ReconcilePending.JobsPending, third.Pending);
                Assert.Single(HandoffsOf(record, root, binding));
                Assert.Equal(SettlementStatus.Settled, observer.ReadSettlement(
                    Settlement(binding, terminal.Identity), CancellationToken.None).Status);

                ReconcileAnswer closed = recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);

                ActivationRead readable = record.Read.ReadActivation(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, readable.Status);
                Assert.NotNull(readable.Commands);
                string evidencePath = Path.Combine(rootPath, binding.ExecutionId, "evidence.mrf");
                using (var tail = new FileStream(evidencePath, FileMode.Append, FileAccess.Write, FileShare.None))
                    tail.WriteByte(0);
                SourceRead damaged = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Incomplete, damaged.Status);
                Assert.Equal(RecordFault.IncompleteTail, damaged.Fault);
                Assert.Null(damaged.Evidence);
                Assert.NotNull(damaged.Commands);
                Assert.Equal(readable.Commands.End, damaged.Commands.End);
                Assert.Equal(readable.Commands.ChainDigest, damaged.Commands.ChainDigest);

                SettlementAnswer withoutEvidence = observer.ReadSettlement(
                    Settlement(binding, terminal.Identity), CancellationToken.None);
                Assert.Equal(SettlementStatus.Settled, withoutEvidence.Status);
                Assert.Equal(SettlementBasis.Discharged, withoutEvidence.Basis);
                Assert.Empty(withoutEvidence.Blockers);
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], retired ? null : recovery, producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], null, producers));
        }

        //◆ Scope:
        //◆   Covers:     A course whose live writer closed its recording and bound its own handoff is given back
        //◆               at a qualifying pass boundary while its video job is still pending: discharged before any
        //◆               pass, busy while a pass holds it, discharged after the boundary. With no self identity no
        //◆               attempt is named, so the released pass holds nothing, discloses no custody and binds no
        //◆               recovered handoff.
        //◆   Excludes:   The media surface, a settled course's kept writer and any materialization claim.
        [Fact]
        public void Recovery_GivesTheLiveHandedOffCourseBackAtThePassBoundary_WhileItsOwnVideoJobIsStillPending()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "live-released-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-live-" + Token());
            var producers = new List<IRecordControl>();
            IRecovery recovery = null;
            try
            {
                ExecutionFactsOffer record = DepartedAfterTerminal(root, binding, producers, true);
                RecordReplies replies = null;
                recovery = Worker(root, rootPath, Path.Combine(owned, "published"),
                    real => replies = new RecordReplies(real));
                ILiveHandoff observer = Observer(record, binding);
                string terminal = TerminalOf(record, root, binding).Identity;
                Discharged(observer, Settlement(binding, terminal));

                SettlementAnswer inside = null;
                replies.Closing = () =>
                {
                    replies.Closing = null;
                    inside = observer.ReadSettlement(Settlement(binding, terminal), CancellationToken.None);
                };
                ReconcileAnswer first = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                PendingGivenBack("the live-ended execution", first);
                Assert.Contains(ReconcilePending.FinalizationOwed, first.Pending);
                Assert.Equal(SettlementBlocker.OriginWriterBusy, BusyBlocker(inside));
                Discharged(observer, Settlement(binding, terminal));

                ReconcileAnswer second = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.Equal(ReconcileStatus.Pending, second.Status);
                Assert.Contains(ReconcilePending.JobsPending, second.Pending);
                Discharged(observer, Settlement(binding, terminal));
                Assert.False(second.NativeCustodyOwed);
                Assert.Empty(recovery.ReadRetainedBindings());
                Assert.Equal("handoff-live-ending", Assert.Single(HandoffsOf(record, root, binding)).Identity);
                Assert.Single(JobsOf(record, root, binding));
                Assert.Empty(ProgressOf(record, root, binding));
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], recovery, producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], recovery, producers));
        }

        //◆ Scope:
        //◆   Covers:     A pass keeps the live-handed-off course really busy until its boundary and gives it back
        //◆               before its synchronous media call, so that call runs with the course discharged. When it
        //◆               answers a native tail the binding stays retained, its custody is disclosed, and the next
        //◆               encode names the same attempt and scratch locator on the reopened course.
        //◆   Excludes:   A real encode. Only the media answers and the call's duration are scripted.
        [Fact]
        public void Recovery_GivesTheLiveHandedOffCourseBackAndKeepsItsRetainedAttempt_WhileThatAttemptsNativeTailIsPending()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "live-held-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-live-held-" + Token());
            var producers = new List<IRecordControl>();
            var media = new HeldNativeTail();
            IRecovery recovery = null;
            Task<ReconcileAnswer> pass = null;
            try
            {
                ExecutionFactsOffer record = DepartedAfterTerminal(root, binding, producers, true);
                RecordReplies replies = null;
                recovery = Worker(root, rootPath, Path.Combine(owned, "published"), media,
                    real => replies = new RecordReplies(real));
                ILiveHandoff observer = Observer(record, binding);
                string terminal = TerminalOf(record, root, binding).Identity;
                SettlementAnswer inside = null;
                replies.Closing = () =>
                {
                    replies.Closing = null;
                    inside = observer.ReadSettlement(Settlement(binding, terminal), CancellationToken.None);
                };
                PendingWithCustody("the live-ended execution", recovery.ReconcileExecution(
                    new ReconcileRequest(binding, null, Cut()), CancellationToken.None));
                Assert.Equal(SettlementBlocker.OriginWriterBusy, BusyBlocker(inside));
                Discharged(observer, Settlement(binding, terminal));

                media.HoldNext();
                IRecovery subject = recovery;
                pass = Task.Run(() => subject.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None));
                Assert.True(media.AwaitEntered(JoinBound), "the second pass never entered its media call");
                //◆ BoundInference:
                //◆   From:       Discharged while the pass is inside its media call.
                //◆   Warrants:   The pass reached its boundary and gave the course back before it asked media.
                Discharged(observer, Settlement(binding, terminal));
                media.Release();
                Assert.True(pass.Wait(JoinBound), "the second pass did not return after its media call ended");
                ReconcileAnswer second = pass.Result;
                Assert.Equal(ReconcileStatus.Pending, second.Status);
                Assert.Contains(ReconcilePending.JobsPending, second.Pending);
                Discharged(observer, Settlement(binding, terminal));
                //◆ BoundInference:
                //◆   From:       Discharged while this execution stays retained.
                //◆   Warrants:   The boundary closed the course, and the attempt it kept is native custody.
                Assert.True(second.NativeCustodyOwed);
                Assert.Equal(binding.ExecutionId, Assert.Single(recovery.ReadRetainedBindings()).ExecutionId);
                int asked = media.Asked.Count;
                Assert.True(asked > 0, "no pass asked the media port for this execution's job");
                ProcessVideoRequest before = media.Asked[asked - 1];

                ReconcileAnswer third = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.Equal(ReconcileStatus.Pending, third.Status);
                Assert.Equal(asked + 1, media.Asked.Count);
                Assert.Equal(before.AttemptId, media.Asked[asked].AttemptId);
                Assert.Equal(before.ScratchLocator, media.Asked[asked].ScratchLocator);
                Discharged(observer, Settlement(binding, terminal));
                Assert.Empty(ProgressOf(record, root, binding));
            }
            catch (Exception primary)
            {
                //◆ Duty:
                //◆   Actor:      The case.
                //◆   Do:         Release a held media call before joining its pass, then retire and close owners.
                media.Release();
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[] { pass }, recovery, producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], recovery, producers));
        }

        //◆ Scope:
        //◆   Covers:     Real Record and Recovery after a torn Evidence tail. The first pass preserves accepted
        //◆               bytes, and a later pass records the recovered Commands handoff.
        //◆   Excludes:   A killed production process or a native video encode.
        [Fact]
        public void Recovery_RepairsOnlyTheTornEvidenceTail_ThenBindsTheRecoveredHandoff()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "torn-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-torn-" + Token());
            var producers = new List<IRecordControl>();
            IRecovery recovery = null;
            try
            {
                ExecutionFactsOffer record = Departed(root, binding, producers, out _);
                SourceRead accepted = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, accepted.Status);
                Assert.NotNull(accepted.Evidence);
                string evidencePath = SoleFileOfLength(rootPath, accepted.Evidence.End);
                byte[] acceptedBytes = File.ReadAllBytes(evidencePath);
                using (var tail = new FileStream(evidencePath, FileMode.Append, FileAccess.Write, FileShare.None))
                    tail.WriteByte(0);
                SourceRead torn = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Incomplete, torn.Status);
                Assert.Equal(RecordFault.IncompleteTail, torn.Fault);
                Assert.Null(torn.Evidence);
                Assert.Equal(accepted.Commands.ChainDigest, torn.Commands.ChainDigest);

                RecordReplies replies = null;
                recovery = Worker(root, rootPath, Path.Combine(owned, "published"),
                    real => replies = new RecordReplies(real));
                ReleaseRead inside = null;
                replies.Closing = () =>
                {
                    replies.Closing = null;
                    inside = record.Read.ReadReleasedHandoff(binding, accepted.Commands, Cut(),
                        CancellationToken.None);
                };
                ReconcileAnswer repaired = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(repaired.Status == ReconcileStatus.Pending,
                    "the torn-tail pass answered " + repaired.Status + ": " + repaired.Reason);
                Assert.False(repaired.NativeCustodyOwed);
                Assert.True(inside != null && inside.Status == ReleaseReadStatus.Busy, "inside the repair pass the"
                    + " origin's exclusion read answered " + (inside == null ? "nothing" : inside.Status.ToString()));
                SourceRead readback = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, readback.Status);
                Assert.Equal(accepted.Commands.End, readback.Commands.End);
                Assert.Equal(accepted.Commands.ChainDigest, readback.Commands.ChainDigest);
                Assert.Equal(accepted.Evidence.LastSequence, readback.Evidence.LastSequence);
                Assert.Equal(accepted.Evidence.ChainDigest, readback.Evidence.ChainDigest);
                using (var stream = new FileStream(evidencePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new BinaryReader(stream))
                {
                    Assert.Equal(acceptedBytes.LongLength, stream.Length);
                    Assert.Equal<byte>(acceptedBytes, reader.ReadBytes(acceptedBytes.Length));
                }
                ReleaseRead givenBack = record.Read.ReadReleasedHandoff(binding, readback.Commands, Cut(),
                    CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, givenBack.Status);
                Assert.Null(givenBack.Handoff);
                Assert.Empty(HandoffsOf(record, root, binding));

                ReconcileAnswer continued = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.Equal(ReconcileStatus.Pending, continued.Status);
                ReconcileAnswer handed = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.Contains(ReconcilePending.JobsPending, handed.Pending);
                Assert.False(handed.NativeCustodyOwed);
                Assert.Single(HandoffsOf(record, root, binding));
                TerminalSnapshot terminal = TerminalOf(record, root, binding);
                SettlementAnswer settled = Observer(record, binding).ReadSettlement(Settlement(binding,
                    terminal.Identity), CancellationToken.None);
                Assert.Equal(SettlementStatus.Settled, settled.Status);
                Assert.Equal(SettlementBasis.Discharged, settled.Basis);
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], recovery, producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], recovery, producers));
        }

        //◆ Scope:
        //◆   Covers:     A pass that opened its course beside a torn Evidence tail and whose acquisition of the
        //◆               existing Evidence answers Busy. Right after it returns, no native custody is disclosed, the
        //◆               real deny-writer read of the origin's own file acquires its writer exclusion and the torn
        //◆               bytes stand untouched. The next pass reopens, acquires and preserves the accepted prefix.
        //◆   Excludes:   A real competing Evidence holder. The Busy acquisition is scripted.
        [Fact]
        public void Recovery_GivesItsCourseBack_WhenItsEvidenceAcquisitionAnswersBusy_ThenTheNextPassAcquiresIt()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "torn-busy-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-torn-busy-" + Token());
            var producers = new List<IRecordControl>();
            IRecovery recovery = null;
            try
            {
                ExecutionFactsOffer record = Departed(root, binding, producers, out _);
                SourceRead accepted = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, accepted.Status);
                string evidencePath = SoleFileOfLength(rootPath, accepted.Evidence.End);
                using (var tail = new FileStream(evidencePath, FileMode.Append, FileAccess.Write, FileShare.None))
                    tail.WriteByte(0);

                RecordReplies replies = null;
                recovery = Worker(root, rootPath, Path.Combine(owned, "published"),
                    real => replies = new RecordReplies(real));
                replies.Acquisition = RecordOpenStatus.Busy;
                ReconcileAnswer busy = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(busy.Status == ReconcileStatus.Busy && !busy.NativeCustodyOwed, "the busy pass answered "
                    + busy.Status + ", NativeCustodyOwed=" + busy.NativeCustodyOwed + ": " + busy.Reason);
                Assert.Null(replies.Acquisition);
                Assert.Empty(recovery.ReadRetainedBindings());
                //◆ BoundInference:
                //◆   From:       WriterExcluded on the origin's own file right after a pass that ended Busy.
                //◆   Warrants:   The pass gave its course back at its own boundary.
                Assert.Equal(ReleaseReadStatus.WriterExcluded, record.Read.ReadReleasedHandoff(binding,
                    accepted.Commands, Cut(), CancellationToken.None).Status);
                Assert.Equal(accepted.Evidence.End + 1, new FileInfo(evidencePath).Length);

                ReconcileAnswer repaired = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(repaired.Status == ReconcileStatus.Pending,
                    "the reopened pass answered " + repaired.Status + ": " + repaired.Reason);
                SourceRead readback = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, readback.Status);
                Assert.Equal(accepted.Evidence.LastSequence, readback.Evidence.LastSequence);
                Assert.Equal(accepted.Evidence.ChainDigest, readback.Evidence.ChainDigest);
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], recovery, producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], recovery, producers));
        }

        //◆ Scope:
        //◆   Covers:     Real Record and real observer for an original host still alive after its own Record close.
        //◆               Its live handoff discharges it, also after a lost End. While its writer is open, a durable
        //◆               terminal makes the caller retry and no terminal refuses at once. A mismatched terminal, a
        //◆               foreign host and an unacknowledged activation each refuse.
        //◆   Excludes:   A real host process, the stock runner and the fixture's reply. The host reading is
        //◆               arranged.
        [Fact]
        public void Release_DischargesAnOriginalHostStillAliveAfterItsRecordClose_OnlyThroughItsLiveHandoff()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "alive-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-alive-" + Token());
            var producers = new List<IRecordControl>();
            try
            {
                ExecutionFactsOffer producer = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
                producers.Add(producer.Control);
                RecordOpenAnswer opened = producer.Control.Open(binding, RecordOpenPurpose.Live, Cut(),
                    CancellationToken.None);
                Assert.True(opened.Status == RecordOpenStatus.Opened, "the producer's open answered " + opened.Status);
                Committed("activate", producer.Commands.Activate(Activation(binding), Cut(), CancellationToken.None));
                ExecutionFactsOffer successor = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
                ILiveHandoff alive = Observer(successor, StagedHost(binding), ProcessState.Alive);
                Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Unsettled(alive, Settlement(binding, null)));

                var basis = new TerminalBasis(BasisKind.Lifecycle, Cause);
                Committed("terminal", producer.Commands.RecordLifecycle(BoundaryCause(),
                    new TerminalProposal(TerminalOutcome.Failed, 1L, Observed(70000000L), basis), Cut(),
                    CancellationToken.None));
                Assert.Equal(SettlementBlocker.OriginWriterBusy, Unsettled(alive, Settlement(binding, Cause)));

                Committed("recording closure", producer.Commands.CloseRecording(
                    new RecordingClosure("closure-alive", basis, Observed(70000001L)), Cut(), CancellationToken.None));
                Committed("live handoff", producer.Commands.BindHandoff(new HandoffFact("handoff-alive", basis,
                    ObservedEffect.Observed, TerminalDeliveryStanding.Delivered, null, null, RecordFault.None,
                    Activation(binding).Host, Observed(70000002L)), Cut(), CancellationToken.None));
                RecordCloseAnswer closed = producer.Control.Close(Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                    "the producer did not release both streams: " + closed.Fault);

                Discharged(alive, Settlement(binding, Cause));
                Discharged(alive, Settlement(binding, null));
                Assert.Equal(SettlementBlocker.TerminalMismatch,
                    Unsettled(alive, Settlement(binding, "terminal-never-accepted")));
                Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Unsettled(alive,
                    new SettlementRequest(binding, Cause, false, StagedHost(binding), Cut())));
                var foreign = new ProcessRef(4121, Moment(8), new OwnedScope(binding.ExecutionId,
                    OwnedScopeKind.Execution));
                Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite,
                    Unsettled(Observer(successor, foreign, ProcessState.Alive),
                        new SettlementRequest(binding, Cause, true, foreign, Cut())));
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], null, producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], null, producers));
        }

        //◆ Scope:
        //◆   Covers:     A recovered handoff on the real Record, with its Unknown foreground cleanup, keeps an
        //◆               original host that still lives refused, and discharges the same host once it is gone.
        //◆               Before any handoff, a durable accepted terminal with both streams closed leaves the gone
        //◆               host's release owed for the missing handoff alone.
        //◆   Excludes:   Recovery's own pass and its writer tenure. The handoff is bound through the Record's
        //◆               recovery course directly.
        [Fact]
        public void Release_KeepsAnAliveOriginalHostRefused_WhenOnlyARecoveredHandoffWasBound()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "recovered-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-recovered-" + Token());
            var producers = new List<IRecordControl>();
            try
            {
                ExecutionFactsOffer departed = DepartedAfterTerminal(root, binding, producers);
                //◆ Precondition: The real read holds the accepted terminal and no handoff after both streams
                //◆               closed.
                ActivationRead accepted = departed.Read.ReadActivation(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, accepted.Status);
                Assert.NotNull(accepted.AcceptedTerminal);
                Assert.Equal(Cause, accepted.AcceptedTerminal.Basis.FactId);
                Assert.Empty(HandoffsOf(departed, root, binding));
                //◆ BoundInference:
                //◆   From:       HandoffNotBound for the exact gone host and the expected terminal.
                //◆   Warrants:   A durable terminal that matches never stands in for the missing handoff.
                Assert.Equal(SettlementBlocker.HandoffNotBound,
                    Unsettled(Observer(departed, binding), Settlement(binding, Cause)));
                ExecutionFactsOffer recovering = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
                producers.Add(recovering.Control);
                RecordOpenAnswer opened = recovering.Control.Open(binding, RecordOpenPurpose.Recovery, Cut(),
                    CancellationToken.None);
                Assert.True(opened.Status == RecordOpenStatus.Opened, "the recovery open answered " + opened.Status);
                Committed("recovered handoff", recovering.Work.BindRecoveredHandoff(new HandoffFact(
                    "handoff-recovered", new TerminalBasis(BasisKind.Lifecycle, Cause), ObservedEffect.Unknown,
                    TerminalDeliveryStanding.None, null, null, RecordFault.Unestablished, Activation(binding).Host,
                    Observed(70000002L)), Cut(), CancellationToken.None));
                RecordCloseAnswer closed = recovering.Control.Close(Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                    "the recovery course did not release both streams: " + closed.Fault);

                Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Unsettled(
                    Observer(departed, StagedHost(binding), ProcessState.Alive), Settlement(binding, Cause)));
                Discharged(Observer(departed, binding), Settlement(binding, Cause));
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], null, producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], null, producers));
        }

        private static SettlementBlocker Unsettled(ILiveHandoff observer, SettlementRequest request)
        {
            SettlementAnswer answer = observer.ReadSettlement(request, CancellationToken.None);
            Assert.True(answer.Status == SettlementStatus.Owed && !answer.Blockers.IsDefault
                && answer.Blockers.Length == 1, "the release observer answered " + answer.Status + " with "
                    + (answer.Blockers.IsDefault ? 0 : answer.Blockers.Length) + " blockers");
            return answer.Blockers[0];
        }

        //◆ Invariant:    Reads the one blocker of an answer a case took inside a pass, where no assertion may throw.
        private static SettlementBlocker BusyBlocker(SettlementAnswer answer)
        {
            Assert.True(answer != null, "no settlement was read inside the pass");
            Assert.True(answer.Status == SettlementStatus.Owed && !answer.Blockers.IsDefault
                && answer.Blockers.Length == 1, "inside the pass the release observer answered " + answer.Status
                    + " with " + (answer.Blockers.IsDefault ? 0 : answer.Blockers.Length) + " blockers");
            return answer.Blockers[0];
        }

        private static void Discharged(ILiveHandoff observer, SettlementRequest request)
        {
            SettlementAnswer answer = observer.ReadSettlement(request, CancellationToken.None);
            Assert.True(answer.Status == SettlementStatus.Settled && answer.Basis == SettlementBasis.Discharged,
                "the release observer answered " + answer.Status + "/" + answer.Basis + " "
                    + (answer.Blockers.IsDefault ? string.Empty : string.Join(",", answer.Blockers)));
        }

        //◆ Scope:
        //◆   Covers:     A retained attempt crosses this course's own tenure boundary: the next encode carries
        //◆               the same attempt id and scratch locator, and on that reopened course the ended
        //◆               session frees the slot so the sibling is asked on that same pass, then publishes its
        //◆               own bytes and reaches Completed on the next, with nothing terminal recorded for the
        //◆               retained job.
        //◆   Excludes:   A real encode. Only the media answers are scripted.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe the close and the reopen on the origin's own file, and key the media port on
        //◇               execution and job together.
        //◇   Because:    The release uses the control the entry holds after the rebind, so a stale control
        //◇               would answer false and the sibling would never progress. A job id digests profile,
        //◇               clock domain and window ids and never the execution, so job alone cannot key it.
        [Fact]
        public void Recovery_KeepsItsRetainedAttemptAcrossTheBoundaryAndAdmitsTheSiblingOnTheReopenedCourse_WhenThatAttemptsSessionEnds()
        {
            //◆ Precondition: This case alone needs an established completeness assessment, because the
            //◆               releasable materialization arm stands behind that gate. Its coverage is still
            //◆               Owed, so this arrangement claims no finished materialization and no seal.
            RecordReplies replies = null;
            TwoJobRoot prepared = Prepared(new AssessedCompleteness(), real => replies = new RecordReplies(real));
            bool retired = false;
            try
            {
                ReleaseRead inside = null;
                replies.Closing = () =>
                {
                    replies.Closing = null;
                    inside = Exclusion(prepared);
                };
                Swept(prepared);
                VideoJob[] jobs = JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target);
                Assert.Equal(2, jobs.Length);
                string retainedJob = JobNaming(jobs, FirstWindowId);
                string sibling = JobNaming(jobs, SecondWindowId);
                //◆ Invariant:    A writer holds the origin's own Commands file while a pass owns the course, up to
                //◆               its boundary close.
                Assert.True(inside != null && inside.Status == ReleaseReadStatus.Busy, "inside the first pass the"
                    + " origin's exclusion read answered " + (inside == null ? "nothing" : inside.Status.ToString()));
                Assert.Equal(ReleaseReadStatus.WriterExcluded, Exclusion(prepared).Status);

                prepared.Media.Ends(prepared.Target, retainedJob, VideoPendingReason.NativeTail,
                    CleanupOutcome.Remaining);
                DispatchSummary second = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, second.Standing);
                Assert.Equal(new[] { retainedJob }, AskedJobs(prepared.Media));
                //◆ BoundInference:
                //◆   From:       WriterExcluded on the origin's own file while this execution stays retained.
                //◆   Warrants:   The boundary close really happened, and the attempt it kept is native custody.
                ReleaseRead released = Exclusion(prepared);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, released.Status);
                Assert.NotNull(released.Handoff);
                Assert.Contains(prepared.Target.ExecutionId,
                    Executions(prepared.Worker.Recovery.ReadRetainedBindings()));
                Assert.True(second.NativeCustodyOwed);

                prepared.Media.Ends(prepared.Target, retainedJob, VideoPendingReason.AttemptEnded,
                    CleanupOutcome.Removed);
                DispatchSummary reasked = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, reasked.Standing);
                List<ProcessVideoRequest> own = RequestsOf(prepared.Media, prepared.Target);
                Assert.True(own.Count == 2, "this execution's own media requests: "
                    + string.Join(", ", AskedOf(prepared.Media, prepared.Target)));
                Assert.Equal(retainedJob, own[1].Job.JobId);
                Assert.Equal(own[0].AttemptId, own[1].AttemptId);
                Assert.Equal(own[0].ScratchLocator, own[1].ScratchLocator);

                DispatchSummary third = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, third.Standing);
                own = RequestsOf(prepared.Media, prepared.Target);
                Assert.True(own.Count == 3, "the sibling job of this same execution was not"
                    + " asked on the reopened course's pass that applied the ended retained attempt: "
                    + own.Count + " media request(s), the pass answered " + third.Standing);
                Assert.Equal(sibling, own[2].Job.JobId);
                Assert.Empty(ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                Swept(prepared);
                JobProgress completed = Assert.Single(ProgressOf(prepared.TargetRecord, prepared.Root,
                    prepared.Target));
                Assert.Equal(sibling, completed.JobId);
                Assert.Equal(JobStanding.Completed, completed.Standing);
                QualifiedArtifact artifact = Assert.Single(ArtifactsOf(prepared.TargetRecord, prepared.Root,
                    prepared.Target));
                Assert.Equal(sibling, artifact.JobId);
                Assert.Equal(completed.Output.ArtifactId, artifact.ArtifactId);
                Assert.True(File.Exists(Path.Combine(prepared.RootPath, prepared.Target.ExecutionId,
                    artifact.RelativePath)), "the artifact's own relative path must name a published file");
                Assert.Empty(AbsencesOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                Assert.Empty(prepared.Worker.Recovery.ReadRetainedBindings());
                Assert.Equal(ReaderCloseStatus.Retired,
                    prepared.Worker.DispatchRetirement.Retire(Cut(), CancellationToken.None).Status);
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Scope:
        //◆   Covers:     A course reopened over a record finalized before its first publication row publishes
        //◆               the finalized row's own accepted pair, settles, binds the recovered handoff in the
        //◆               operational tail and leaves the finalization exactly as it stood. A fresh recovery
        //◆               converges on that same pair, and the predecessor is discharged after the release.
        //◆   Excludes:   That the shipping Drain reaches this course. The Retire here shows only that this
        //◆               course closes and discharges, so an exclusion observed after a deliberate retire is
        //◆               no base-red oracle. Foreign and changed publications are refused at the Record owner
        //◆               and proven there.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Stage one resource sample and no capture closure.
        //◇   Because:    The sample establishes the real non-null Evidence prefix the publication arm needs,
        //◇               while a closed capture with no durable Job row would instead meet the
        //◇               post-finalization seal, which is a separate Record shape and not this subject.
        [Fact]
        public void Recovery_PublishesTheFinalizedPairAndBindsItsHandoffAndSettles_WhenItsOwnerDiedAfterFinalizingAndBeforeItsFirstPublicationRow()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "crash-window-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            string destination = Path.Combine(owned, "published");
            Directory.CreateDirectory(rootPath);
            Directory.CreateDirectory(destination);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-crash-" + Token());
            var producers = new List<IRecordControl>();
            IRecovery recovery = null;
            IRecovery fresh = null;
            bool retired = false;
            try
            {
                ExecutionFactsOffer record = FinalizedWithoutPublication(root, binding, producers);
                recovery = Worker(root, rootPath, destination);
                ILiveHandoff observer = Observer(record, binding);

                //◆ Invariant:    The staged state is finalized with its own bound Evidence extent and holds no
                //◆               publication and no handoff.
                SourceRead before = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.NotNull(before.Finalized);
                Assert.NotNull(before.Finalized.Evidence);
                Assert.NotNull(before.FinalizedCommands);
                Assert.Empty(PublicationsOf(record, root, binding));
                Assert.Empty(HandoffsOf(record, root, binding));

                ReconcileAnswer settled = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(settled.Status == ReconcileStatus.Settled,
                    "the reopened finalized course answered " + settled.Status + ": " + settled.Reason);
                Assert.Contains("reconciled, finalized and published", settled.Reason);

                //◆ Invariant:    Each of the two published rows names the finalized row's own two extents, read
                //◆               back through the record's own file and reader.
                PublicationFact[] published = PublicationsOf(record, root, binding);
                Assert.Equal(2, published.Length);
                PublicationFact local = Scoped(published, PublicationScope.Local);
                PublicationFact configured = Scoped(published, PublicationScope.Configured);
                Assert.Equal("recovered-published-local-" + binding.ExecutionId, local.Identity);
                Assert.Equal("recovered-published-configured-" + binding.ExecutionId, configured.Identity);
                Assert.Equal(PublicationStanding.Verified, local.Standing);
                Assert.Equal(PublicationStanding.Verified, configured.Standing);
                Assert.Equal(destination, configured.Destination);
                foreach (PublicationFact pair in published)
                {
                    Assert.Equal(before.FinalizedCommands.End, pair.Commands.End);
                    Assert.Equal(before.FinalizedCommands.ChainDigest, pair.Commands.ChainDigest);
                    Assert.Equal(before.Finalized.Evidence.End, pair.Evidence.End);
                    Assert.Equal(before.Finalized.Evidence.ChainDigest, pair.Evidence.ChainDigest);
                }

                //◆ Invariant:    The one recovered handoff sits in the operational tail over an unchanged
                //◆               finalization: same identity, same terminal, same bound Evidence extent.
                HandoffFact bound = Assert.Single(HandoffsOf(record, root, binding));
                Assert.Equal("recovered-handoff-" + binding.ExecutionId, bound.Identity);
                Assert.Null(bound.Evidence);
                Assert.Equal(RecordFault.Unestablished, bound.EvidenceFault);
                SourceRead after = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(before.Finalized.Identity, after.Finalized.Identity);
                Assert.Equal(before.Finalized.Terminal.FactId, after.Finalized.Terminal.FactId);
                Assert.Equal(before.Finalized.Evidence.End, after.Finalized.Evidence.End);
                Assert.Equal(before.Finalized.Evidence.ChainDigest, after.Finalized.Evidence.ChainDigest);
                Assert.Equal(before.FinalizedCommands.End, after.FinalizedCommands.End);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Close the first retained course before any fresh recovery exists.
                //◇   Because:    A second course while this one still owns Commands would test Busy instead of
                //◇               the retry.
                ReconcileAnswer closed = recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                Assert.Empty(recovery.ReadRetainedBindings());

                fresh = Worker(root, rootPath, destination);
                ReconcileAnswer again = fresh.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(again.Status == ReconcileStatus.Settled,
                    "the fresh recovery answered " + again.Status + ": " + again.Reason);
                PublicationFact[] converged = PublicationsOf(record, root, binding);
                Assert.Equal(2, converged.Length);
                Assert.Equal(local.Identity, Scoped(converged, PublicationScope.Local).Identity);
                Assert.Equal(configured.Identity, Scoped(converged, PublicationScope.Configured).Identity);
                Assert.Equal(before.Finalized.Evidence.End,
                    Scoped(converged, PublicationScope.Local).Evidence.End);
                Assert.Single(HandoffsOf(record, root, binding));
                Assert.Equal(ReconcileStatus.Settled, fresh.Retire(Cut(), CancellationToken.None).Status);

                //◆ BoundInference:
                //◆   From:       WriterExcluded plus the bound handoff after a positively observed release.
                //◆   Warrants:   The matching predecessor's settlement is discharged.
                Assert.Equal(ReleaseReadStatus.WriterExcluded, record.Read.ReadReleasedHandoff(binding,
                    after.Commands, Cut(), CancellationToken.None).Status);
                SettlementAnswer discharged = observer.ReadSettlement(
                    Settlement(binding, TerminalOf(record, root, binding).Identity), CancellationToken.None);
                Assert.Equal(SettlementStatus.Settled, discharged.Status);
                Assert.Equal(SettlementBasis.Discharged, discharged.Basis);
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], retired ? null : recovery, producers);
                if (fresh != null && !retired) owed.Add("the fresh recovery's own courses were not retired");
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], null, producers));
        }

        //◆ Scope:
        //◆   Covers:     A recovery with no configured destination encodes, completes and finalizes one video job,
        //◆               then a fresh recovery with a destination publishes that finalized pair and its retained
        //◆               video payload byte for byte, settles, and settles again on a repeat pass, with no encode
        //◆               or output verification requested of its media port. The repeat pass opens no Evidence
        //◆               cursor, asks no assessment and adds no publication.
        //◆   Excludes:   A real encode and a killed owner. The media answers are scripted known bytes.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Reach the finalized-but-unpublished state through the real recovery itself.
        //◇   Because:    Only recovery finalizes, so a record finalized by its own passes is the state a later
        //◇               worker meets; and its retained artifact, unlike a resource sample, is what publication
        //◇               must stage from the Evidence fold.
        //◆ Precondition: The staged payload path, the destination plus its stage, execution and video names,
        //◆               fits the platform path limit the stage admits. The owned root is therefore a short name
        //◆               directly under the temporary directory.
        [Fact]
        public void Recovery_PublishesTheRetainedVideoOfAFinalizedRecordWithoutReencoding_AndSettlesAgainOnARepeatPass()
        {
            string owned = Path.Combine(Path.GetTempPath(), "w" + Token().Substring(0, 6));
            string rootPath = Path.Combine(owned, "o");
            string destination = Path.Combine(owned, "p");
            Directory.CreateDirectory(rootPath);
            Directory.CreateDirectory(destination);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-payload-" + Token());
            var producers = new List<IRecordControl>();
            IRecovery finalizing = null;
            IRecovery publishing = null;
            bool finalizingRetired = false;
            bool publishingRetired = false;
            try
            {
                ExecutionFactsOffer record = DepartedAfterTerminal(root, binding, producers);
                var encoding = new EndsOneAttemptThenEncodes();
                finalizing = Worker(root, rootPath, null, encoding);
                ReconcileAnswer encoded = finalizing.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(encoded.Status == ReconcileStatus.Pending,
                    "the encoding pass answered " + encoded.Status + ": " + encoded.Reason);
                Assert.Single(encoding.Asked);
                ReconcileAnswer applied = finalizing.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(applied.Status == ReconcileStatus.Pending,
                    "the pass applying the encode answered " + applied.Status + ": " + applied.Reason);
                Assert.Single(encoding.Asked);
                ReconcileAnswer sealedOnly = finalizing.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(sealedOnly.Status == ReconcileStatus.Pending
                    && sealedOnly.Pending.Contains(ReconcilePending.PublicationOwed),
                    "the finalizing pass answered " + sealedOnly.Status + ": " + sealedOnly.Reason);
                Assert.Equal(ReconcileStatus.Settled, finalizing.Retire(Cut(), CancellationToken.None).Status);
                finalizingRetired = true;

                //◆ Invariant:    The arranged record is finalized over its retained video and holds no publication.
                SourceRead before = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.NotNull(before.Finalized);
                Assert.NotNull(before.FinalizedCommands);
                Assert.Empty(PublicationsOf(record, root, binding));
                QualifiedArtifact artifact = Assert.Single(ArtifactsOf(record, root, binding));
                Assert.Equal(Bound(KnownBytes).Sha256, artifact.Content.Sha256);
                string execution = binding.ExecutionId.ToLowerInvariant();
                string staged = Path.Combine(destination, ".staging-" + execution, execution,
                    artifact.RelativePath.Replace('/', '\\'));
                Assert.True(staged.Length <= MaximumPathCharacters, "this host's temporary directory makes the"
                    + " staged payload path " + staged.Length + " characters, beyond the platform limit");

                var media = new EndsOneAttemptThenEncodes();
                var assessor = new AssessedCompleteness();
                CountedEvidenceOpens read;
                publishing = Worker(root, rootPath, destination, media, assessor, new NoHostReading(), out read);
                ReconcileAnswer published = publishing.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(published.Status == ReconcileStatus.Settled,
                    "the publishing pass answered " + published.Status + ": " + published.Reason);
                string payload = Path.Combine(destination, binding.ExecutionId.ToLowerInvariant(),
                    artifact.RelativePath.Replace('/', '\\'));
                Assert.True(File.Exists(payload), "the retained video was not published at " + payload);
                Assert.Equal<byte>(KnownBytes, File.ReadAllBytes(payload));
                PublicationFact[] facts = PublicationsOf(record, root, binding);
                Assert.Equal(2, facts.Length);
                foreach (PublicationFact pair in facts)
                {
                    Assert.Equal(PublicationStanding.Verified, pair.Standing);
                    Assert.Equal(before.FinalizedCommands.End, pair.Commands.End);
                    Assert.Equal(before.Finalized.Evidence.End, pair.Evidence.End);
                    Assert.Equal(before.Finalized.Evidence.ChainDigest, pair.Evidence.ChainDigest);
                }
                //◆ Invariant:    The publishing pass itself folded Evidence and was assessed, so both counts are live.
                int opened = read.Opened;
                int assessed = assessor.Asked;
                Assert.True(opened > 0 && assessed > 0, "the publishing pass opened " + opened
                    + " Evidence cursors and asked " + assessed + " assessments");

                ReconcileAnswer again = publishing.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(again.Status == ReconcileStatus.Settled,
                    "the repeat pass answered " + again.Status + ": " + again.Reason);
                Assert.False(again.NativeCustodyOwed);
                Assert.Equal(opened, read.Opened);
                Assert.Equal(assessed, assessor.Asked);
                Assert.Equal(2, PublicationsOf(record, root, binding).Length);
                Assert.Empty(media.Asked);
                Assert.Equal(0, media.Verifications);
                SourceRead after = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(before.Finalized.Identity, after.Finalized.Identity);
                Assert.Equal(before.Finalized.Evidence.End, after.Evidence.End);
                Assert.Equal(before.Finalized.Evidence.ChainDigest, after.Evidence.ChainDigest);
                Assert.Equal(ReconcileStatus.Settled, publishing.Retire(Cut(), CancellationToken.None).Status);
                publishingRetired = true;
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], publishingRetired ? null : publishing,
                    new List<IRecordControl>());
                owed.AddRange(Cleanup(null, new Task[0], finalizingRetired ? null : finalizing, producers));
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], null, producers));
        }

        //◆ Scope:
        //◆   Covers:     A Succeeded execution whose closed capture promised no frame, with no video owed and one
        //◆               frame file it never accepted. The pass that seals its record holds the course up to its
        //◆               boundary, where the release observer reads its writer busy, and gives it back there. The next
        //◆               pass concludes it and gives its course back while this worker's recovery is still alive and
        //◆               unretired: the observer, asked for the exact activation host and accepted terminal, answers
        //◆               Discharged, and no frame has been removed.
        //◆               Retirement then leaves the frames folder with no frame, since none was promised.
        //◆   Excludes:   Promised stills and windows, a real encode, a killed owner and the worker process's own exit.
        [Fact]
        public void Recovery_GivesAConcludedCourseBackWhileItsWorkerLives_AndRetirementLeavesOnlyPromisedFrames()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "concluded-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-concluded-" + Token());
            string frames = Path.Combine(rootPath, binding.ExecutionId.ToLowerInvariant(), "frames");
            var producers = new List<IRecordControl>();
            var media = new EndsOneAttemptThenEncodes();
            IRecovery recovery = null;
            bool retired = false;
            try
            {
                string unpromised = Path.Combine(frames, "frame-unpromised-concluded.jpg");
                ExecutionFactsOffer record = SucceededLeavingAFrame(root, binding, producers, unpromised);
                RecordReplies replies = null;
                recovery = Worker(root, rootPath, Path.Combine(owned, "published"), media,
                    real => replies = new RecordReplies(real));
                ILiveHandoff observer = Observer(record, binding);
                string terminal = TerminalOf(record, root, binding).Identity;
                SettlementAnswer inside = null;
                replies.Closing = () => inside = observer.ReadSettlement(Settlement(binding, terminal),
                    CancellationToken.None);
                ReconcileAnswer sealing = null;
                for (int at = 0; at < 8 && (sealing == null || sealing.Status == ReconcileStatus.Pending); at++)
                    sealing = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                        CancellationToken.None);
                replies.Closing = null;
                Assert.True(sealing.Status == ReconcileStatus.Settled && !sealing.NativeCustodyOwed,
                    "the sealing pass answered " + sealing.Status + ", NativeCustodyOwed="
                        + sealing.NativeCustodyOwed + ": " + sealing.Reason);
                Assert.Empty(media.Asked);
                //◆ BoundInference:
                //◆   From:       OriginWriterBusy inside the pass that sealed the record, just before its boundary
                //◆               close.
                //◆   Warrants:   That pass held its course until its boundary, and gave it back there.
                Assert.Equal(SettlementBlocker.OriginWriterBusy, BusyBlocker(inside));
                Assert.Empty(recovery.ReadRetainedBindings());
                Assert.Equal(ReleaseReadStatus.WriterExcluded, record.Read.ReadReleasedHandoff(binding,
                    record.Read.ReadSources(root, binding, Cut(), CancellationToken.None).Commands, Cut(),
                    CancellationToken.None).Status);

                ReconcileAnswer concluded = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(concluded.Status == ReconcileStatus.Settled,
                    "the concluding pass answered " + concluded.Status + ": " + concluded.Reason);
                Assert.False(concluded.NativeCustodyOwed);
                Assert.Empty(recovery.ReadRetainedBindings());
                //◆ BoundInference:
                //◆   From:       Discharged while this worker's recovery is alive and not retired.
                //◆   Warrants:   The concluding pass closed the course at its boundary, and the frame sweep it
                //◆               still owes does not keep the writer.
                Discharged(observer, Settlement(binding, terminal));
                Assert.True(File.Exists(unpromised), "a frame was removed before this worker retired");

                Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Cut(), CancellationToken.None).Status);
                retired = true;
                Assert.Empty(Directory.GetFiles(frames, "frame-*.jpg"));
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], retired ? null : recovery, producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], null, producers));
        }

        //◆ Scope:
        //◆   Covers:     Recovery closes the capture its lost owner left open, then finalizes and publishes the
        //◆               record. After the origin Evidence is cut back to the row boundary before that closure, a
        //◆               fresh pass folds the shorter visible prefix, asks the real finalized Record for the
        //◆               closure again and reports its refusal. Neither stream grows.
        //◆   Excludes:   A real encode. The media answers are scripted known bytes.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read the owner's recorded host as not present.
        //◇   Because:    Only an exact durable host loss lets recovery close a capture its owner left open.
        [Fact]
        public void Recovery_ReportsTheFinalizedRecordsRefusal_WhenOriginEvidenceIsCutBackBeforeTheRecoveredClosure()
        {
            string owned = Path.Combine(Path.GetTempPath(), "w" + Token().Substring(0, 6));
            string rootPath = Path.Combine(owned, "o");
            string destination = Path.Combine(owned, "p");
            Directory.CreateDirectory(rootPath);
            Directory.CreateDirectory(destination);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-cut-" + Token());
            var producers = new List<IRecordControl>();
            IHostObservation lost = new BoxHostReading(StagedHost(binding), ProcessState.NotPresent);
            IRecovery finishing = null;
            IRecovery fresh = null;
            try
            {
                ExecutionFactsOffer record = DepartedAfterTerminal(root, binding, producers, closeCapture: false);
                long windowEnd = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None).Evidence.End;
                finishing = Worker(root, rootPath, destination, new EndsOneAttemptThenEncodes(),
                    new AssessedCompleteness(), lost, out _);
                ReconcileAnswer pass = null;
                for (int at = 0; at < 8 && (pass == null || pass.Status == ReconcileStatus.Pending); at++)
                    pass = finishing.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                        CancellationToken.None);
                Assert.True(pass.Status == ReconcileStatus.Settled, "the passes ended " + pass.Status + ": "
                    + pass.Reason);
                CaptureClosure recovered = Assert.Single(EvidenceRows(record, root, binding).FindAll(
                    row => row.Kind == EvidenceFactKind.CaptureClosed)).CaptureClosed;
                Assert.Equal(CaptureClosureReason.LostOwner, recovered.Reason);
                Assert.Equal(ReconcileStatus.Settled, finishing.Retire(Cut(), CancellationToken.None).Status);
                finishing = null;

                SourceRead published = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                string evidencePath = SoleFileOfLength(rootPath, published.Evidence.End);
                using (var shortened = new FileStream(evidencePath, FileMode.Open, FileAccess.Write, FileShare.None))
                    shortened.SetLength(windowEnd);

                fresh = Worker(root, rootPath, destination, new EndsOneAttemptThenEncodes(),
                    new AssessedCompleteness(), lost, out _);
                ReconcileAnswer refused = fresh.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(refused.Status == ReconcileStatus.Refused, refused.Status + ": " + refused.Reason);
                Assert.False(refused.NativeCustodyOwed);
                Assert.Empty(fresh.ReadRetainedBindings());
                //◆ BoundInference:
                //◆   From:       WriterExcluded on the origin's own file right after the refused pass.
                //◆   Warrants:   The pass gave its course back at its own boundary.
                Assert.Equal(ReleaseReadStatus.WriterExcluded, record.Read.ReadReleasedHandoff(binding,
                    published.Commands, Cut(), CancellationToken.None).Status);
                Assert.Contains("did not accept the recovered capture closure", refused.Reason);
                Assert.Equal(windowEnd, new FileInfo(evidencePath).Length);
                Assert.Equal(published.Commands.End,
                    record.Read.ReadSources(root, binding, Cut(), CancellationToken.None).Commands.End);
                Assert.Equal(ReconcileStatus.Settled, fresh.Retire(Cut(), CancellationToken.None).Status);
                fresh = null;
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], fresh, new List<IRecordControl>());
                owed.AddRange(Cleanup(null, new Task[0], finishing, producers));
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], null, producers));
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Release the held open, join both passes, then retire recovery and close each producer course.
        //◆               Attempt each owner independently and report outstanding custody.
        private static List<string> Cleanup(FileOpenOplock hold, Task[] passes, IRecovery recovery,
            List<IRecordControl> producers)
        {
            var failures = new List<string>();
            try { if (hold != null) hold.Close(); }
            catch (Exception failure) { failures.Add("native hold release failed: " + failure.Message); }
            foreach (Task pass in passes)
            {
                if (pass == null) continue;
                try
                {
                    if (!pass.Wait(JoinBound)) failures.Add("a recovery pass did not return after the hold ended");
                }
                catch (AggregateException failure) { failures.Add("a recovery pass failed: " + failure.Message); }
            }
            if (recovery != null)
            {
                try
                {
                    ReconcileAnswer retired = recovery.Retire(Cut(), CancellationToken.None);
                    if (retired.Status != ReconcileStatus.Settled)
                        failures.Add("recovery retirement answered " + retired.Status + ": " + retired.Reason);
                }
                catch (Exception failure) { failures.Add("recovery retirement threw: " + failure.Message); }
            }
            foreach (IRecordControl course in producers)
            {
                try
                {
                    RecordCloseAnswer closed = course.Close(Cut(), CancellationToken.None);
                    if (!closed.CommandsClosed || !closed.EvidenceClosed)
                        failures.Add("a producer course close left " + closed.Fault);
                }
                catch (Exception failure) { failures.Add("a producer course close threw: " + failure.Message); }
            }
            return failures;
        }

        //◆ Scope:
        //◆   Covers:     Compose public recovery, the real Record and union, and real selective frame cleanup. Leave
        //◆               media, assessment, process and clock answers unestablished and provide idle native retirement
        //◆               ports.
        //◆   Excludes:   Successful encoding, qualification, assessment, process identity or clock observations.
        private static IRecovery Worker(StorageRoot root, string rootPath)
        {
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            var options = new WorkerOptions(root, rootPath, 16, null, TimeProvider.System);
            WorkerObligationsOffer worker = ExecutionObligationsBox.CreateWorker(options, facts.Courses, facts.Read,
                facts.Outcome, CaptureBox.CreateWindowUnion(),
                CaptureBox.CreateCleanup(new CaptureOptions(root, TimeProvider.System)), new UnstartedEncoder(),
                new UnstartedVideoRetirement(), new UnstartedQualification(),
                new UnstartedQualificationRetirement(), new UnassessedCompleteness(),
                new NoOwnedSelf(), new NoHostReading());
            Assert.NotNull(worker.Recovery);
            return worker.Recovery;
        }

        //◆ Scope:
        //◆   Covers:     The same composition with an established completeness assessment and a real
        //◆               publication destination, which a pass needs to reach its materialization and
        //◆               publication arms at all.
        //◆   Excludes:   Everything the plain overload already excludes.
        private static IRecovery Worker(StorageRoot root, string rootPath, string destination,
            Func<IRecordCourseFactory, IRecordCourseFactory> courses = null)
        {
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            var options = new WorkerOptions(root, rootPath, 16, destination, TimeProvider.System);
            WorkerObligationsOffer worker = ExecutionObligationsBox.CreateWorker(options,
                courses == null ? facts.Courses : courses(facts.Courses), facts.Read,
                facts.Outcome, CaptureBox.CreateWindowUnion(),
                CaptureBox.CreateCleanup(new CaptureOptions(root, TimeProvider.System)), new UnstartedEncoder(),
                new UnstartedVideoRetirement(), new UnstartedQualification(),
                new UnstartedQualificationRetirement(), new AssessedCompleteness(),
                new NoOwnedSelf(), new NoHostReading());
            Assert.NotNull(worker.Recovery);
            return worker.Recovery;
        }

        //◆ Scope:
        //◆   Covers:     The established-assessment composition with the supplied media port and this worker's
        //◆               own fixed identity, which a pass needs to name a media attempt. A null destination
        //◆               leaves publication unconfigured.
        //◆   Excludes:   Real encoding beyond what the supplied media port answers, qualification, native video and
        //◆               qualification retirement, and host readings, which stay unstarted or unestablished.
        private static IRecovery Worker(StorageRoot root, string rootPath, string destination,
            IVideoProcessing media, Func<IRecordCourseFactory, IRecordCourseFactory> courses = null)
        {
            CountedEvidenceOpens read;
            return Worker(root, rootPath, destination, media, new AssessedCompleteness(), new NoHostReading(),
                out read, courses);
        }

        //◆ Scope:
        //◆   Covers:     The supplied-media composition with the supplied assessor and host reading, over the real
        //◆               Record read counted at its Evidence opens, so a case can observe the cursors and
        //◆               assessments its passes ask for.
        //◆   Excludes:   Real encoding beyond what the supplied media port answers, qualification, native video and
        //◆               qualification retirement, and real process observation. A supplied host reading answers
        //◆               only the process state it was given. No production hook is added.
        private static IRecovery Worker(StorageRoot root, string rootPath, string destination,
            IVideoProcessing media, AssessedCompleteness assessor, IHostObservation host,
            out CountedEvidenceOpens read, Func<IRecordCourseFactory, IRecordCourseFactory> courses = null)
        {
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            read = new CountedEvidenceOpens(facts.Read);
            var options = new WorkerOptions(root, rootPath, 16, destination, TimeProvider.System);
            WorkerObligationsOffer worker = ExecutionObligationsBox.CreateWorker(options,
                courses == null ? facts.Courses : courses(facts.Courses), read,
                facts.Outcome, CaptureBox.CreateWindowUnion(),
                CaptureBox.CreateCleanup(new CaptureOptions(root, TimeProvider.System)), media,
                new UnstartedVideoRetirement(), new UnstartedQualification(),
                new UnstartedQualificationRetirement(), assessor,
                new OwnedSelf(), host);
            Assert.NotNull(worker.Recovery);
            return worker.Recovery;
        }

        //◆ Invariant:    Forward every call to the real Record read unchanged. Only count each Evidence open asked.
        private sealed class CountedEvidenceOpens : IRecordRead
        {
            private readonly IRecordRead _inner;

            internal CountedEvidenceOpens(IRecordRead inner)
            {
                _inner = inner;
            }

            internal int Opened { get; private set; }

            public string ExecutionFolderKey(string executionId) { return _inner.ExecutionFolderKey(executionId); }

            public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
                CancellationToken cancellation)
            {
                return _inner.DiscoverActivation(root, executionId, cut, cancellation);
            }

            public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
                CancellationToken cancellation)
            {
                return _inner.ReadActivation(readRoot, binding, cut, cancellation);
            }

            public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
                CancellationToken cancellation)
            {
                return _inner.ReadSources(readRoot, binding, cut, cancellation);
            }

            public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands,
                MonotonicCut cut, CancellationToken cancellation)
            {
                return _inner.ReadReleasedHandoff(binding, commands, cut, cancellation);
            }

            public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix,
                out ICommandFactReader reader, MonotonicCut cut, CancellationToken cancellation)
            {
                return _inner.OpenCommands(readRoot, prefix, out reader, cut, cancellation);
            }

            public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix,
                out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close,
                MonotonicCut cut, CancellationToken cancellation)
            {
                Opened++;
                return _inner.OpenEvidence(readRoot, prefix, out reader, out fault, out close, cut, cancellation);
            }
        }

        //◆ BoundInference:
        //◆   From:       Established with Owed completeness.
        //◆   Warrants:   The assessor’s own scan and probe facts were established, so a pass may reach its
        //◆               materialization gate. Materialization remains owed.
        private sealed class AssessedCompleteness : IEvidenceCompleteness
        {
            internal int Asked { get; private set; }

            public CompletenessAssessment Assess(CompletenessFacts facts)
            {
                Asked++;
                return new CompletenessAssessment(EvidenceCompleteness.Owed,
                    ImmutableArray<CoverageItem>.Empty, true);
            }
        }

        //◆ Scope:        Compose the real release observer through the public foreground offer, over this
        //◆               execution's own record read and a reading of its recorded activation host.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Supply a launch port that creates nothing.
        //◇   Because:    That offer also builds a kick, which no case here asks for, so its honest answer is
        //◇               the refusal of a composition with no independent image.
        private static ILiveHandoff Observer(ExecutionFactsOffer record, ExecutionBinding binding)
        {
            return Observer(record, StagedHost(binding), ProcessState.NotPresent);
        }

        private static ILiveHandoff Observer(ExecutionFactsOffer record, ProcessRef host, ProcessState state)
        {
            LiveObligationsOffer live = ExecutionObligationsBox.CreateLive(Budget, TimeProvider.System,
                record.Read, new BoxHostReading(host, state), new UnlaunchedWorker());
            Assert.NotNull(live.Handoff);
            return live.Handoff;
        }

        //◆ Invariant:    Creates nothing, reports no creation and invents no process identity.
        private sealed class UnlaunchedWorker : IIndependentLaunch
        {
            public IndependentLaunchResult LaunchIndependent(IndependentLaunchRequest request,
                CancellationToken cancellation)
            {
                return new IndependentLaunchResult(IndependentLaunchDisposition.Refused,
                    IndependentCreation.NotCreated, null, 0, OwnedRefusal.InvalidImage);
            }
        }

        //◆ BoundInference:
        //◆   From:       The arranged state for exactly the identity the case stages.
        //◆   Warrants:   NotPresent is the authorized absence the release observer requires. Alive stands for an
        //◆               original host that outlives its own Record close.
        //◆   LeavesOpen: Whether this process exited and what its exit code was.
        private sealed class BoxHostReading : IHostObservation
        {
            private readonly ProcessRef _host;
            private readonly ProcessState _state;

            internal BoxHostReading(ProcessRef host, ProcessState state) { _host = host; _state = state; }

            public ClockReading ReadClock() { return null; }

            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
                CancellationToken cancellation)
            {
                return new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.Create(
                    new ProcessStanding(_host, _state, new Measured<int>(
                        _state == ProcessState.Alive ? Disposition.Absent : Disposition.Unavailable, 0),
                        Observed(5000L), Observed(5000L))));
            }

            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            {
                throw new InvalidOperationException("this claim samples no machine");
            }
        }

        //◆ Invariant:    The one identity a release observation of this execution may be taken about is the
        //◆               activation host its own producer recorded.
        private static ProcessRef StagedHost(ExecutionBinding binding)
        {
            return new ProcessRef(4120, Moment(8),
                new OwnedScope(binding.ExecutionId, OwnedScopeKind.Execution));
        }

        private static SettlementRequest Settlement(ExecutionBinding binding, string terminalIdentity)
        {
            return new SettlementRequest(binding, terminalIdentity, true, StagedHost(binding), Cut());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare the three persisted fields explicitly.
        //◇   Because:    ObservationTime declares no equality of its own. Two absent observations are the
        //◇               same honest absence.
        private static bool SameInstant(ObservationTime held, ObservationTime asked)
        {
            if (held == null || asked == null) return held == null && asked == null;
            return string.Equals(held.ClockDomain, asked.ClockDomain, StringComparison.Ordinal)
                && held.SourceTick == asked.SourceTick && held.ReceiptTick == asked.ReceiptTick;
        }

        private static PublicationFact Scoped(PublicationFact[] published, PublicationScope scope)
        {
            var named = new List<PublicationFact>();
            for (int at = 0; at < published.Length; at++)
                if (published[at].Scope == scope) named.Add(published[at]);
            return Assert.Single(named);
        }

        //◆ Invariant:    Reads every command row in appended order through the record's own source read and
        //◆               commands reader, and observes that reader's own release.
        private static List<RecordedCommand> CommandRows(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            SourceRead sources = facts.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read, "the record's source read answered "
                + sources.Status);
            var rows = new List<RecordedCommand>();
            ICommandFactReader reader;
            RecordReadStatus opened = facts.Read.OpenCommands(root, sources.Commands, out reader, Cut(),
                CancellationToken.None);
            Assert.True(opened == RecordReadStatus.Read, "the record's commands reader answered " + opened);
            try
            {
                while (true)
                {
                    CommandPage page = reader.ReadNext(1, sources.Commands.End, Cut(), CancellationToken.None);
                    if (page == null || page.Facts.IsDefault) break;
                    for (int at = 0; at < page.Facts.Length; at++)
                        if (page.Facts[at] != null) rows.Add(page.Facts[at]);
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                ReaderCloseAnswer released = reader.Close(Cut(), CancellationToken.None);
                Assert.True(released.Status == ReaderCloseStatus.Retired,
                    "this case's commands reader was not released: " + released.Status);
            }
            return rows;
        }

        private static HandoffFact[] HandoffsOf(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            var found = new List<HandoffFact>();
            foreach (RecordedCommand row in CommandRows(facts, root, binding))
                if (row.Kind == CommandFactKind.Handoff && row.Handoff != null) found.Add(row.Handoff);
            return found.ToArray();
        }

        private static PublicationFact[] PublicationsOf(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            var found = new List<PublicationFact>();
            foreach (RecordedCommand row in CommandRows(facts, root, binding))
                if (row.Kind == CommandFactKind.Publication && row.Publication != null)
                    found.Add(row.Publication);
            return found.ToArray();
        }

        private static TerminalSnapshot TerminalOf(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            foreach (RecordedCommand row in CommandRows(facts, root, binding))
                if (row.Terminal != null) return row.Terminal;
            throw new InvalidOperationException("this execution's prefix latched no terminal at all");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Probe the origin's own writer-strict exclusion over the current accepted extent.
        //◇   Because:    A real close and a real hold are then observed rather than counted.
        private static ReleaseRead Exclusion(TwoJobRoot prepared)
        {
            return Exclusion(prepared, prepared.Target, prepared.TargetRecord);
        }

        private static ReleaseRead Exclusion(TwoJobRoot prepared, ExecutionBinding binding,
            ExecutionFactsOffer record)
        {
            SourceRead sources = record.Read.ReadSources(prepared.Root, binding, Cut(), CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read, "the record's source read answered "
                + sources.Status);
            return record.Read.ReadReleasedHandoff(binding, sources.Commands, Cut(), CancellationToken.None);
        }

        private static List<string> AskedOf(EndsOneAttemptThenEncodes media, ExecutionBinding binding)
        {
            var asked = new List<string>();
            for (int i = 0; i < media.Asked.Count; i++)
                if (string.Equals(media.Asked[i].Binding.ExecutionId, binding.ExecutionId, StringComparison.Ordinal))
                    asked.Add(media.Asked[i].Job.JobId);
            return asked;
        }

        private static int CompletedOf(TwoJobRoot prepared)
        {
            int completed = 0;
            foreach (JobProgress row in ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target))
                if (row.Standing == JobStanding.Completed) completed++;
            return completed;
        }

        //◆ Scope:
        //◆   Covers:     Build, through the public Record offers alone, the state an owner leaves when it died
        //◆               after its own finalization and before its first publication row.
        //◆   Excludes:   Fault injection of any kind.
        private static ExecutionFactsOffer FinalizedWithoutPublication(StorageRoot root, ExecutionBinding binding,
            List<IRecordControl> producers)
        {
            ExecutionFactsOffer producer = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            producers.Add(producer.Control);
            RecordOpenAnswer opened = producer.Control.Open(binding, RecordOpenPurpose.Live, Cut(),
                CancellationToken.None);
            Assert.True(opened.Status == RecordOpenStatus.Opened, "the producer's open answered " + opened.Status);
            Committed("activate", producer.Commands.Activate(Activation(binding), Cut(), CancellationToken.None));
            var basis = new TerminalBasis(BasisKind.Lifecycle, Cause);
            Committed("lifecycle", producer.Commands.RecordLifecycle(BoundaryCause(),
                new TerminalProposal(TerminalOutcome.Failed, 1L, Observed(70000000L), basis), Cut(),
                CancellationToken.None));
            Committed("sample", producer.Capture.RecordSample(Sample(), Cut(), CancellationToken.None));
            Committed("close recording", producer.Commands.CloseRecording(
                new RecordingClosure("rc-crash-window", basis, Observed(80000000L)), Cut(),
                CancellationToken.None));
            SourceRead sources = producer.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read, "the producer's source read answered "
                + sources.Status);
            Assert.NotNull(sources.Evidence);
            Committed("finalize", producer.Work.Finalize(new FinalizedFact("final-crash-window", basis,
                sources.Evidence, EvidenceCompleteness.Owed, ObservedEffect.Unknown, Observed(90000000L)),
                Cut(), CancellationToken.None));
            RecordCloseAnswer closed = producer.Control.Close(Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                "the producer did not release both streams: " + closed.Fault);
            return producer;
        }

        //◆ Scope:
        //◆   Covers:     Build, through the public Record offers alone, an owner that latched its own terminal,
        //◆               accepted one window, closed its capture over it unless asked to leave it open, and departed
        //◆               before any job. A live ending also closes its recording and binds its own handoff on the
        //◆               same basis, with its foreground cleanup observed, as a live host does before its Record
        //◆               close.
        //◆   Excludes:   Jobs, recovery rows and fault injection.
        private static ExecutionFactsOffer DepartedAfterTerminal(StorageRoot root, ExecutionBinding binding,
            List<IRecordControl> producers, bool liveEnding = false, bool closeCapture = true)
        {
            ExecutionFactsOffer producer = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            producers.Add(producer.Control);
            RecordOpenAnswer opened = producer.Control.Open(binding, RecordOpenPurpose.Live, Cut(),
                CancellationToken.None);
            Assert.True(opened.Status == RecordOpenStatus.Opened, "the producer's open answered " + opened.Status);
            Committed("activate", producer.Commands.Activate(Activation(binding), Cut(), CancellationToken.None));
            var basis = new TerminalBasis(BasisKind.Lifecycle, Cause);
            Committed("lifecycle", producer.Commands.RecordLifecycle(BoundaryCause(),
                new TerminalProposal(TerminalOutcome.Failed, 1L, Observed(70000000L), basis), Cut(),
                CancellationToken.None));
            Committed("window", producer.Capture.RecordWindow(Window(WindowId, 100L, 600L), Cut(),
                CancellationToken.None));
            var captured = new CaptureClosure("cc-payload", 1L, Observed(700L), CaptureClosureReason.Deadline,
                ImmutableArray.Create(WindowId), ImmutableArray<string>.Empty, ImmutableArray<string>.Empty);
            if (closeCapture)
                Committed("close capture", producer.Capture.CloseCapture(captured, Cut(), CancellationToken.None));
            if (liveEnding)
            {
                Committed("close recording", producer.Commands.CloseRecording(
                    new RecordingClosure("rc-live-ending", basis, Observed(80000000L)), Cut(),
                    CancellationToken.None));
                Committed("live handoff", producer.Commands.BindHandoff(new HandoffFact("handoff-live-ending",
                    basis, ObservedEffect.Observed, TerminalDeliveryStanding.Delivered, captured, null,
                    RecordFault.None, Activation(binding).Host, Observed(70000000L)), Cut(), CancellationToken.None));
            }
            RecordCloseAnswer closed = producer.Control.Close(Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                "the producer did not release both streams: " + closed.Fault);
            return producer;
        }

        //◆ Scope:
        //◆   Covers:     Build, through the public Record offers alone, an owner whose run ended Succeeded and
        //◆               whose capture closed over no window or still, so it promised no frame and owes no video,
        //◆               and which left one frame file it never accepted.
        //◆   Excludes:   Windows, stills, jobs, a recording closure, a handoff and recovery rows.
        private static ExecutionFactsOffer SucceededLeavingAFrame(StorageRoot root, ExecutionBinding binding,
            List<IRecordControl> producers, string frame)
        {
            ExecutionFactsOffer producer = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            producers.Add(producer.Control);
            RecordOpenAnswer opened = producer.Control.Open(binding, RecordOpenPurpose.Live, Cut(),
                CancellationToken.None);
            Assert.True(opened.Status == RecordOpenStatus.Opened, "the producer's open answered " + opened.Status);
            Committed("activate", producer.Commands.Activate(Activation(binding), Cut(), CancellationToken.None));
            Committed("lifecycle", producer.Commands.RecordLifecycle(new LifecycleFact(EndCause,
                LifecycleFactKind.NormalEnd, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None,
                TerminalDeliveryStanding.None, null, null, null, Observed(70000000L), null, null,
                OwnClosureScope.None, null, null, 1L), new TerminalProposal(TerminalOutcome.Succeeded, 1L,
                Observed(70000000L), new TerminalBasis(BasisKind.Lifecycle, EndCause)), Cut(),
                CancellationToken.None));
            Directory.CreateDirectory(Path.GetDirectoryName(frame));
            File.WriteAllBytes(frame, KnownBytes);
            Committed("close capture", producer.Capture.CloseCapture(new CaptureClosure("cc-concluded", 1L,
                Observed(700L), CaptureClosureReason.Ended, ImmutableArray<string>.Empty,
                ImmutableArray<string>.Empty, ImmutableArray<string>.Empty), Cut(), CancellationToken.None));
            RecordCloseAnswer closed = producer.Control.Close(Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                "the producer did not release both streams: " + closed.Fault);
            return producer;
        }

        //◆ Invariant:    Establishes a real Evidence stream and closes no capture. Only the readings a sampler
        //◆               establishes carry a disposition.
        private static ResourceSample Sample()
        {
            return new ResourceSample("tick-crash-window-1",
                new Measured<double>(Disposition.Unavailable, 0.0),
                new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero),
                new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero),
                new Measured<long>(Disposition.Unavailable, 0L),
                new Measured<long>(Disposition.Unavailable, 0L),
                new Measured<long>(Disposition.Unavailable, 0L),
                ImmutableArray<ProcessResources>.Empty, Observed(60000000L));
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Remove its own tree only once every owner confirmed its release. Anything owed keeps
        //◆               the tree and fails, so leftover native custody is never reported as clean.
        private static void Removed(string owned, List<string> unconfirmed)
        {
            if (unconfirmed.Count == 0)
            {
                try { Directory.Delete(owned, true); }
                catch (IOException failure) { unconfirmed.Add("owned root removal failed: " + failure.Message); }
                catch (UnauthorizedAccessException failure)
                { unconfirmed.Add("owned root removal failed: " + failure.Message); }
            }
            if (unconfirmed.Count > 0)
                throw new InvalidOperationException("cleanup was not confirmed; owned inputs are retained at "
                    + owned + ": " + string.Join("; ", unconfirmed));
        }

        //◆ Invariant:    The arranged native retirements own no started media work. Their unestablished processing
        //◆               answers certify no candidate.
        private sealed class UnstartedEncoder : IVideoProcessing
        {
            public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
            {
                return new VideoProcessingAnswer(VideoProcessingStatus.Unavailable, null,
                    VideoPendingReason.Unknown, null, null);
            }

            public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request,
                CancellationToken cancellation)
            {
                return new VideoProcessingAnswer(VideoProcessingStatus.Unavailable, null,
                    VideoPendingReason.Unknown, null, null);
            }
        }

        private sealed class UnstartedQualification : IRepresentationQualification
        {
            public QualificationResult QualifyRepresentation(QualificationRequest request,
                CancellationToken cancellation)
            {
                return new QualificationResult(QualificationStatus.Unavailable, QualificationRefusal.None);
            }
        }

        private sealed class UnstartedVideoRetirement : IVideoRetirement
        {
            public VideoRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
            {
                return new VideoRetirement(VideoRetirementStatus.Retired, null, null, null);
            }
        }

        private sealed class UnstartedQualificationRetirement : IQualificationRetirement
        {
            public QualificationRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
            {
                return QualificationRetirement.Retired;
            }
        }

        private sealed class UnassessedCompleteness : IEvidenceCompleteness
        {
            public CompletenessAssessment Assess(CompletenessFacts facts)
            {
                return new CompletenessAssessment(EvidenceCompleteness.Owed,
                    ImmutableArray<CoverageItem>.Empty, null);
            }
        }

        private sealed class NoOwnedSelf : IOwnedProcessRead
        {
            public OwnedMembers ReadMembers(OwnedScope scope)
            {
                return new OwnedMembers(null, ImmutableArray<ProcessRef>.Empty);
            }
        }

        private sealed class NoHostReading : IHostObservation
        {
            public ClockReading ReadClock() { return null; }

            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
                CancellationToken cancellation)
            {
                return new ObserveProcessesResult(ReadingStatus.Unavailable,
                    ImmutableArray<ProcessStanding>.Empty);
            }

            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            {
                throw new InvalidOperationException("this claim samples no machine");
            }
        }

        //◆ Invariant:    The worker's scripted PID and birth stay fixed so its attempt key can be independently
        //◆               compared across passes.
        private sealed class OwnedSelf : IOwnedProcessRead
        {
            public OwnedMembers ReadMembers(OwnedScope scope)
            {
                return new OwnedMembers(new ProcessRef(7304, Moment(7), scope),
                    ImmutableArray<ProcessRef>.Empty);
            }
        }

        //◆ Scope:
        //◆   Covers:     Write exact known bytes to the real scratch locator and report their binding; script the
        //◆               selected job's reason and scratch disposition. The real WorkFiles publication moves those
        //◆               bytes.
        //◆   Excludes:   Reading frames, encoding, or verifying a media timeline.
        //◆ Invariant:    Only the case chooses the scripted disposition. Its ended-attempt leg establishes scratch
        //◆               absence and its retained-tail leg keeps scratch owed.
        private sealed class EndsOneAttemptThenEncodes : IVideoProcessing
        {
            private readonly List<ProcessVideoRequest> _asked = new List<ProcessVideoRequest>();
            private string _endedExecution;
            private string _ended;
            private VideoPendingReason _reason = VideoPendingReason.Unknown;
            private CleanupOutcome _scratch = CleanupOutcome.Remaining;

            internal IList<ProcessVideoRequest> Asked { get { return _asked; } }

            internal int Verifications { get; private set; }

            //◆ Scope:        Run by the case inside each media call, before that call answers.
            internal Action Probe { get; set; }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Match the ended script on both execution and job ID.
            //◇   Because:    Two executions with the same profile, clock domain and window identifiers can share a job
            //◇               ID.
            internal void Ends(ExecutionBinding binding, string jobId, VideoPendingReason reason,
                CleanupOutcome scratch)
            {
                _endedExecution = binding.ExecutionId;
                _ended = jobId;
                _reason = reason;
                _scratch = scratch;
            }

            public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
            {
                if (request == null || request.Binding == null || request.Job == null
                    || string.IsNullOrEmpty(request.ScratchLocator))
                    return new VideoProcessingAnswer(VideoProcessingStatus.Refused, null,
                        VideoPendingReason.None, null, null);
                this._asked.Add(request);
                Probe?.Invoke();
                if (string.Equals(request.Binding.ExecutionId, _endedExecution, StringComparison.Ordinal)
                    && string.Equals(request.Job.JobId, _ended, StringComparison.Ordinal))
                    return new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, _reason, null, _scratch);
                File.WriteAllBytes(request.ScratchLocator, KnownBytes);
                return new VideoProcessingAnswer(VideoProcessingStatus.Verified,
                    new VerifiedVideoCandidate(request.ScratchLocator, Bound(KnownBytes)),
                    VideoPendingReason.None, null, null);
            }

            //◆ Scope:
            //◆   Covers:     Count read-only output verification requests before eligible deletion. The scripted
            //◆               Unavailable answer withdraws no accepted completion authority.
            //◆   Excludes:   Physical output validation.
            public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request,
                CancellationToken cancellation)
            {
                this.Verifications++;
                Probe?.Invoke();
                return new VideoProcessingAnswer(VideoProcessingStatus.Unavailable, null,
                    VideoPendingReason.Unknown, null, null);
            }
        }

        //◆ Scope:
        //◆   Covers:     Answer every encode Pending on a native tail whose scratch remains, and keep each
        //◆               request so a case can compare the attempt each pass names. A held call signals its
        //◆               entry and answers only once released, or once its own bound ends.
        //◆   Excludes:   Writing any byte, encoding or verifying a media timeline.
        private sealed class HeldNativeTail : IVideoProcessing
        {
            private readonly List<ProcessVideoRequest> _asked = new List<ProcessVideoRequest>();
            private readonly ManualResetEventSlim _released = new ManualResetEventSlim(true);
            private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);

            internal IList<ProcessVideoRequest> Asked { get { return _asked; } }

            internal void HoldNext()
            {
                _entered.Reset();
                _released.Reset();
            }

            internal bool AwaitEntered(TimeSpan bound) { return _entered.Wait(bound); }

            internal void Release() { _released.Set(); }

            public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
            {
                _asked.Add(request);
                _entered.Set();
                _released.Wait(JoinBound);
                return new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, VideoPendingReason.NativeTail,
                    null, CleanupOutcome.Remaining);
            }

            public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request,
                CancellationToken cancellation)
            {
                return new VideoProcessingAnswer(VideoProcessingStatus.Unavailable, null,
                    VideoPendingReason.Unknown, null, null);
            }
        }

        private static ContentBinding Bound(byte[] bytes)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                var text = new char[hash.Length * 2];
                const string digits = "0123456789abcdef";
                for (int i = 0; i < hash.Length; i++)
                {
                    text[2 * i] = digits[hash[i] >> 4];
                    text[2 * i + 1] = digits[hash[i] & 0xF];
                }
                return new ContentBinding(bytes.Length, new string(text));
            }
        }

        //◆ Scope:        Share the real dispatcher scenario for sibling release and the retained-tail control.
        private sealed class TwoJobRoot
        {
            internal TwoJobRoot(string owned, string rootPath, StorageRoot root, ExecutionBinding target,
                ExecutionBinding laterPage, ExecutionFactsOffer targetRecord, ExecutionFactsOffer laterRecord,
                List<IRecordControl> producers, WorkerObligationsOffer worker,
                EndsOneAttemptThenEncodes media)
            {
                Owned = owned;
                RootPath = rootPath;
                Root = root;
                Target = target;
                LaterPage = laterPage;
                TargetRecord = targetRecord;
                LaterRecord = laterRecord;
                Producers = producers;
                Worker = worker;
                Media = media;
            }

            internal string Owned { get; }
            internal string RootPath { get; }
            internal StorageRoot Root { get; }
            internal ExecutionBinding Target { get; }
            internal ExecutionBinding LaterPage { get; }
            internal ExecutionFactsOffer TargetRecord { get; }
            internal ExecutionFactsOffer LaterRecord { get; }
            internal List<IRecordControl> Producers { get; }
            internal WorkerObligationsOffer Worker { get; }
            internal EndsOneAttemptThenEncodes Media { get; }
        }

        //◆ Scope:
        //◆   Covers:     The real record read, except that the first Evidence cursor opened for one named execution
        //◆               answers its close Owed, as a read still acting on its handle would, until the case eases
        //◆               it. After that its close reaches the real cursor.
        //◆   Excludes:   Any other cursor or read, which pass through untouched.
        private sealed class OwesOneEvidenceClose : IRecordRead
        {
            private readonly IRecordRead _real;
            private string _named;
            private volatile bool _stalled = true;

            internal OwesOneEvidenceClose(IRecordRead real) { _real = real; }

            internal int Owed { get; private set; }

            internal void Hold(ExecutionBinding binding) { _named = binding.ExecutionId; }

            internal void Ease() { _stalled = false; }

            public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.DiscoverActivation(root, executionId, cut, cancellation); }

            public string ExecutionFolderKey(string executionId) { return _real.ExecutionFolderKey(executionId); }

            public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.ReadActivation(readRoot, binding, cut, cancellation); }

            public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.ReadSources(readRoot, binding, cut, cancellation); }

            public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.ReadReleasedHandoff(binding, commands, cut, cancellation); }

            public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix,
                out ICommandFactReader reader, MonotonicCut cut, CancellationToken cancellation)
            { return _real.OpenCommands(readRoot, prefix, out reader, cut, cancellation); }

            public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix,
                out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close, MonotonicCut cut,
                CancellationToken cancellation)
            {
                RecordReadStatus status = _real.OpenEvidence(readRoot, prefix, out reader, out fault, out close, cut,
                    cancellation);
                if (reader == null || _named == null || prefix?.Binding == null
                    || !string.Equals(prefix.Binding.ExecutionId, _named, StringComparison.Ordinal))
                    return status;
                _named = null;
                reader = new StalledCursor(this, reader);
                return status;
            }

            private sealed class StalledCursor : IEvidenceFactReader
            {
                private readonly OwesOneEvidenceClose _owner;
                private readonly IEvidenceFactReader _real;

                internal StalledCursor(OwesOneEvidenceClose owner, IEvidenceFactReader real)
                {
                    _owner = owner;
                    _real = real;
                }

                public EvidencePage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut,
                    CancellationToken cancellation)
                { return _real.ReadNext(maximumFacts, maximumBytes, cut, cancellation); }

                public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
                {
                    if (!_owner._stalled) return _real.Close(cut, cancellation);
                    _owner.Owed++;
                    return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.Busy);
                }
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read the exact invocation-derived binding identities and choose their roles by ordinal order.
        //◇   Because:    The real folder cursor must put the independent execution on a later page.
        //◆ Invariant:    Keep the exclusion directory a sibling of the storage root so the dispatcher cannot enumerate
        //◆               its lock files as execution folders.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let one case supply the completeness assessor and default the rest.
        //◇   Because:    Only the case that must reach the materialization gate needs an established
        //◇               assessment. Every other case here is a stronger control without one.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give each window one frame file of known bytes only where a case asks for framed windows.
        //◇   Because:    Only a case that checks frames kept or reclaimed needs real promised inputs.
        private static TwoJobRoot Prepared(IEvidenceCompleteness assessed = null,
            Func<IRecordCourseFactory, IRecordCourseFactory> courses = null,
            Func<IRecordRead, IRecordRead> reads = null, bool framed = false)
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "sibling-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding one = ExecutionIdentity.BindInvocation(root, "invocation-sibling-" + Token());
            ExecutionBinding other = ExecutionIdentity.BindInvocation(root, "invocation-later-" + Token());
            bool oneIsFirst = string.CompareOrdinal(one.ExecutionId, other.ExecutionId) < 0;
            ExecutionBinding target = oneIsFirst ? one : other;
            ExecutionBinding laterPage = oneIsFirst ? other : one;
            var producers = new List<IRecordControl>();
            try
            {
                ExecutionFactsOffer targetRecord = DepartedWithWindows(root, target, producers,
                    framed ? Framed(rootPath, target, FirstWindowId, 100L, 600L, 1L)
                        : Window(FirstWindowId, 100L, 600L),
                    framed ? Framed(rootPath, target, SecondWindowId, 900L, 1400L, 2L)
                        : Window(SecondWindowId, 900L, 1400L));
                ExecutionFactsOffer laterRecord = DepartedWithWindows(root, laterPage, producers,
                    framed ? Framed(rootPath, laterPage, FirstWindowId, 100L, 600L, 1L)
                        : Window(FirstWindowId, 100L, 600L));
                var media = new EndsOneAttemptThenEncodes();
                ExecutionFactsOffer facts = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
                WorkerObligationsOffer worker = Composed(root, owned, facts,
                    courses == null ? facts.Courses : courses(facts.Courses),
                    reads == null ? facts.Read : reads(facts.Read), media, assessed ?? new UnassessedCompleteness());
                Assert.NotNull(worker.Recovery);
                Assert.NotNull(worker.Dispatch);
                return new TwoJobRoot(owned, rootPath, root, target, laterPage, targetRecord, laterRecord,
                    producers, worker, media);
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Closed(producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("this arrangement was not built; its owned inputs are retained at "
                    + owned, errors);
            }
        }

        //◆ Invariant:    Kick the two-job target on each bounded pass. Actual dispatch attempts it before the page and
        //◆               skips its duplicate inside the page.
        private static DispatchSummary Swept(TwoJobRoot prepared)
        {
            DispatchSummary summary = prepared.Worker.Dispatch.RunDispatch(
                new RunDispatchRequest(prepared.Target, Cut()), CancellationToken.None);
            Assert.NotNull(summary);
            return summary;
        }

        //◆ Scope:        Compose one worker through the public worker factory over the shared root, with the
        //◆               exclusion directory beside it.
        private static WorkerObligationsOffer Composed(StorageRoot root, string owned, ExecutionFactsOffer facts,
            IRecordCourseFactory courses, IRecordRead read, EndsOneAttemptThenEncodes media,
            IEvidenceCompleteness assessed)
        {
            var options = new WorkerOptions(root, Path.Combine(owned, "exclusion"), 1, null, TimeProvider.System);
            return ExecutionObligationsBox.CreateWorker(options, courses, read, facts.Outcome,
                CaptureBox.CreateWindowUnion(), CaptureBox.CreateCleanup(new CaptureOptions(root, TimeProvider.System)),
                media, new UnstartedVideoRetirement(), new UnstartedQualification(),
                new UnstartedQualificationRetirement(), assessed, new OwnedSelf(), new NoHostReading());
        }

        //◆ Scope:        A later worker over the same root, composed the same supported way with its own real Record.
        private static WorkerObligationsOffer Successor(TwoJobRoot prepared, EndsOneAttemptThenEncodes media)
        {
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            return Composed(prepared.Root, prepared.Owned, facts, facts.Courses, facts.Read, media,
                new UnassessedCompleteness());
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Write one frame file of known bytes into the execution's own frames folder, and name it as
        //◆               the one accepted frame of an otherwise arranged boundary window.
        private static WindowFact Framed(string rootPath, ExecutionBinding binding, string windowId, long from,
            long to, long sequence)
        {
            string frames = Path.Combine(rootPath, binding.ExecutionId.ToLowerInvariant(), "frames");
            Directory.CreateDirectory(frames);
            File.WriteAllBytes(Path.Combine(frames, "frame-" + windowId + ".jpg"), KnownBytes);
            var frame = new FrameReference("frame-" + windowId, "frames/frame-" + windowId + ".jpg",
                Bound(KnownBytes), null, Observed(from), Observed(from), FrameRepresentation.Observed, sequence);
            return new WindowFact(windowId, null, TriggerClass.ExecutionTimeout, Video(), "profile-digest-held",
                Observed(from), Observed(to), false, Observed(from), ImmutableArray.Create(frame),
                ImmutableArray<MissingExtent>.Empty, Cause);
        }

        private static string[] Frames(TwoJobRoot prepared, ExecutionBinding binding)
        {
            string frames = Path.Combine(prepared.RootPath, binding.ExecutionId.ToLowerInvariant(), "frames");
            return Directory.Exists(frames) ? Directory.GetFiles(frames, "frame-*.jpg") : new string[0];
        }

        private static int Completed(TwoJobRoot prepared)
        {
            int completed = CompletedOf(prepared);
            foreach (JobProgress row in ProgressOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage))
                if (row.Standing == JobStanding.Completed) completed++;
            return completed;
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Retire a later worker's recovery and dispatch and report each observed answer.
        private static List<string> Retired(WorkerObligationsOffer worker)
        {
            var failures = new List<string>();
            try
            {
                ReconcileAnswer closed = worker.Recovery.Retire(Cut(), CancellationToken.None);
                if (closed.Status != ReconcileStatus.Settled)
                    failures.Add("the later worker's recovery retirement answered " + closed.Status + ": "
                        + closed.Reason);
                ReaderCloseAnswer given = worker.DispatchRetirement.Retire(Cut(), CancellationToken.None);
                if (given.Status != ReaderCloseStatus.Retired)
                    failures.Add("the later worker's dispatch retirement answered " + given.Status);
            }
            catch (Exception failure) { failures.Add("the later worker's retirement threw: " + failure.Message); }
            return failures;
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Retire recovery, retire the dispatcher's retained Run and Waiter handles, then close all
        //◆               producer courses and report each observed answer.
        private static List<string> Released(TwoJobRoot prepared, bool retired)
        {
            var failures = new List<string>();
            if (!retired)
            {
                try
                {
                    ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                    if (closed.Status != ReconcileStatus.Settled)
                        failures.Add("recovery retirement answered " + closed.Status + ": " + closed.Reason);
                }
                catch (Exception failure) { failures.Add("recovery retirement threw: " + failure.Message); }
            }
            try
            {
                ReaderCloseAnswer given = prepared.Worker.DispatchRetirement.Retire(Cut(),
                    CancellationToken.None);
                if (given.Status != ReaderCloseStatus.Retired)
                    failures.Add("dispatch retirement answered " + given.Status + "/" + given.Fault);
            }
            catch (Exception failure) { failures.Add("dispatch retirement threw: " + failure.Message); }
            failures.AddRange(Closed(prepared.Producers));
            return failures;
        }

        private static List<string> Closed(List<IRecordControl> producers)
        {
            var failures = new List<string>();
            foreach (IRecordControl course in producers)
            {
                try
                {
                    RecordCloseAnswer closed = course.Close(Cut(), CancellationToken.None);
                    if (!closed.CommandsClosed || !closed.EvidenceClosed)
                        failures.Add("a producer course close left " + closed.Fault);
                }
                catch (Exception failure) { failures.Add("a producer course close threw: " + failure.Message); }
            }
            return failures;
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Report primary and cleanup errors together and retain owned inputs after a body failure.
        private static Exception Reported(TwoJobRoot prepared, bool retired, Exception primary)
        {
            var errors = new List<Exception> { primary };
            List<string> owed = Released(prepared, retired);
            if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
            return new AggregateException("the case failed; its owned inputs are retained at " + prepared.Owned,
                errors);
        }

        //◆ Invariant:    Remove the test's tree only after all owned custody is confirmed released.
        private static void Discarded(TwoJobRoot prepared, bool retired)
        {
            List<string> unconfirmed = Released(prepared, retired);
            if (unconfirmed.Count == 0)
            {
                try { Directory.Delete(prepared.Owned, true); }
                catch (IOException failure) { unconfirmed.Add("owned root removal failed: " + failure.Message); }
                catch (UnauthorizedAccessException failure)
                { unconfirmed.Add("owned root removal failed: " + failure.Message); }
            }
            if (unconfirmed.Count > 0)
                throw new InvalidOperationException("cleanup was not confirmed; owned inputs are retained at "
                    + prepared.Owned + ": " + string.Join("; ", unconfirmed));
        }

        private static string JobNaming(VideoJob[] jobs, string windowId)
        {
            var named = new List<string>();
            for (int at = 0; at < jobs.Length; at++)
                if (!jobs[at].WindowIds.IsDefault && jobs[at].WindowIds.Contains(windowId))
                    named.Add(jobs[at].JobId);
            return Assert.Single(named);
        }

        private static string[] AskedJobs(EndsOneAttemptThenEncodes media)
        {
            var ids = new string[media.Asked.Count];
            for (int at = 0; at < ids.Length; at++) ids[at] = media.Asked[at].Job.JobId;
            return ids;
        }

        //◆ Scope:        Read this execution's real Evidence rows in appended order through the actual source read and
        //◆               cursor, and observe cursor release.
        private static List<RecordedEvidence> EvidenceRows(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            SourceRead sources = facts.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read, "the record's source read answered "
                + sources.Status);
            var rows = new List<RecordedEvidence>();
            if (sources.Evidence == null) return rows;
            RecordReadStatus opened = facts.Read.OpenEvidence(root, sources.Evidence, out IEvidenceFactReader reader,
                out _, out _, Cut(), CancellationToken.None);
            Assert.True(opened == RecordReadStatus.Read, "the record's evidence reader answered " + opened);
            try
            {
                while (true)
                {
                    EvidencePage page = reader.ReadNext(1, sources.Evidence.End, Cut(), CancellationToken.None);
                    if (page == null || page.Facts.IsDefault) break;
                    for (int at = 0; at < page.Facts.Length; at++)
                        if (page.Facts[at] != null) rows.Add(page.Facts[at]);
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                ReaderCloseAnswer released = reader.Close(Cut(), CancellationToken.None);
                Assert.True(released.Status == ReaderCloseStatus.Retired,
                    "this case's evidence reader was not released: " + released.Status);
            }
            return rows;
        }

        private static VideoJob[] JobsOf(ExecutionFactsOffer facts, StorageRoot root, ExecutionBinding binding)
        {
            var found = new List<VideoJob>();
            foreach (RecordedEvidence row in EvidenceRows(facts, root, binding))
                if (row.Kind == EvidenceFactKind.Job && row.Job != null) found.Add(row.Job);
            return found.ToArray();
        }

        private static JobProgress[] ProgressOf(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            var found = new List<JobProgress>();
            foreach (RecordedEvidence row in EvidenceRows(facts, root, binding))
                if (row.Kind == EvidenceFactKind.JobProgress && row.JobProgress != null)
                    found.Add(row.JobProgress);
            return found.ToArray();
        }

        private static QualifiedArtifact[] ArtifactsOf(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            var found = new List<QualifiedArtifact>();
            foreach (RecordedEvidence row in EvidenceRows(facts, root, binding))
                if (row.Kind == EvidenceFactKind.QualifiedArtifact && row.Artifact != null)
                    found.Add(row.Artifact);
            return found.ToArray();
        }

        private static InputAbsence[] AbsencesOf(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            var found = new List<InputAbsence>();
            foreach (RecordedEvidence row in EvidenceRows(facts, root, binding))
                if (row.Kind == EvidenceFactKind.InputAbsence && row.InputAbsence != null)
                    found.Add(row.InputAbsence);
            return found.ToArray();
        }

        //◆ Scope:        Create one real producer with the supplied accepted windows. Record its cause and closure,
        //◆               then release both streams without defining jobs.
        private static ExecutionFactsOffer DepartedWithWindows(StorageRoot root, ExecutionBinding binding,
            List<IRecordControl> producers, params WindowFact[] windows)
        {
            ExecutionFactsOffer producer = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            producers.Add(producer.Control);
            RecordOpenAnswer opened = producer.Control.Open(binding, RecordOpenPurpose.Live, Cut(),
                CancellationToken.None);
            Assert.True(opened.Status == RecordOpenStatus.Opened, "the producer's open answered " + opened.Status);
            Committed("activate", producer.Commands.Activate(Activation(binding), Cut(), CancellationToken.None));
            Committed("lifecycle", producer.Commands.RecordLifecycle(BoundaryCause(), null, Cut(),
                CancellationToken.None));
            var named = new string[windows.Length];
            for (int at = 0; at < windows.Length; at++)
            {
                Committed("window", producer.Capture.RecordWindow(windows[at], Cut(), CancellationToken.None));
                named[at] = windows[at].WindowId;
            }
            Committed("close capture", producer.Capture.CloseCapture(new CaptureClosure("cc-sibling", 1L,
                Observed(700L), CaptureClosureReason.Deadline, ImmutableArray.Create(named),
                ImmutableArray<string>.Empty, ImmutableArray<string>.Empty), Cut(), CancellationToken.None));
            RecordCloseAnswer closed = producer.Control.Close(Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                "the producer did not release both streams: " + closed.Fault);
            return producer;
        }

        //◆ BoundInference:
        //◆   From:       An arranged boundary window with an explicitly empty frame set.
        //◆   Warrants:   An established window with no reclaimable frames.
        private static WindowFact Window(string windowId, long from, long to)
        {
            return new WindowFact(windowId, null, TriggerClass.ExecutionTimeout, Video(), "profile-digest-held",
                Observed(from), Observed(to), false, Observed(from), ImmutableArray<FrameReference>.Empty,
                ImmutableArray<MissingExtent>.Empty, Cause);
        }

        private static ExecutionFactsOffer Departed(StorageRoot root, ExecutionBinding binding,
            List<IRecordControl> producers, out long commandsEnd)
        {
            ExecutionFactsOffer producer = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            producers.Add(producer.Control);
            RecordOpenAnswer opened = producer.Control.Open(binding, RecordOpenPurpose.Live, Cut(),
                CancellationToken.None);
            Assert.True(opened.Status == RecordOpenStatus.Opened, "the producer's open answered " + opened.Status);
            Committed("activate", producer.Commands.Activate(Activation(binding), Cut(), CancellationToken.None));
            Committed("lifecycle", producer.Commands.RecordLifecycle(BoundaryCause(), null, Cut(),
                CancellationToken.None));
            Committed("window", producer.Capture.RecordWindow(Window(WindowId, 100L, 600L), Cut(),
                CancellationToken.None));
            Committed("close capture", producer.Capture.CloseCapture(new CaptureClosure("cc-held-course", 1L,
                Observed(700L), CaptureClosureReason.Deadline, ImmutableArray.Create(WindowId),
                ImmutableArray<string>.Empty, ImmutableArray<string>.Empty), Cut(), CancellationToken.None));
            SourceRead published = producer.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
            Assert.True(published.Status == RecordReadStatus.Read, "the producer's source read answered "
                + published.Status);
            commandsEnd = published.Commands.End;
            RecordCloseAnswer closed = producer.Control.Close(Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                "the producer did not release both streams: " + closed.Fault);
            return producer;
        }

        private static void PendingWithCustody(string execution, ReconcileAnswer answer)
        {
            Assert.NotNull(answer);
            Assert.True(answer.Status == ReconcileStatus.Pending && answer.NativeCustodyOwed,
                execution + "'s pass answered " + answer.Status + ", NativeCustodyOwed=" + answer.NativeCustodyOwed
                    + ": " + answer.Reason);
        }

        //◆ Invariant:    A pending pass that held no attempt gave its course back and discloses no native custody.
        private static void PendingGivenBack(string execution, ReconcileAnswer answer)
        {
            Assert.NotNull(answer);
            Assert.True(answer.Status == ReconcileStatus.Pending && !answer.NativeCustodyOwed,
                execution + "'s pass answered " + answer.Status + ", NativeCustodyOwed=" + answer.NativeCustodyOwed
                    + ": " + answer.Reason);
        }

        private static List<ProcessVideoRequest> RequestsOf(EndsOneAttemptThenEncodes media,
            ExecutionBinding binding)
        {
            var asked = new List<ProcessVideoRequest>();
            for (int i = 0; i < media.Asked.Count; i++)
                if (string.Equals(media.Asked[i].Binding.ExecutionId, binding.ExecutionId, StringComparison.Ordinal))
                    asked.Add(media.Asked[i]);
            return asked;
        }

        //◆ Precondition: Exactly one case-owned file has the published prefix length. An absent or ambiguous match
        //◆               fails the case.
        private static string SoleFileOfLength(string rootPath, long length)
        {
            var matched = new List<string>();
            foreach (string path in Directory.GetFiles(rootPath, "*", SearchOption.AllDirectories))
                if (new FileInfo(path).Length == length) matched.Add(path);
            Assert.Single(matched);
            return matched[0];
        }

        private static string[] Executions(ImmutableArray<ExecutionBinding> bindings)
        {
            var ids = new string[bindings.Length];
            for (int at = 0; at < bindings.Length; at++) ids[at] = bindings[at].ExecutionId;
            return ids;
        }

        private static void Committed(string step, FactWriteAnswer answer)
        {
            Assert.True(answer.Status == FactWriteStatus.Committed,
                "the real record did not commit " + step + ": " + answer.Status + "/" + answer.Fault);
        }

        private static ActivationSnapshot Activation(ExecutionBinding binding)
        {
            PolicyTerms terms = new PolicyTerms(EvidenceSettingsSchema.Current, ImmutableArray.Create(
                    new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                    Video()),
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, 400000L,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368L, 0L,
                    TimeSpan.FromSeconds(5), 64),
                new VideoSpecification(1280, 720, 4, 1200000, 300000000L),
                new AdmissionTerms(55, 85, "mega-video", TimeSpan.FromSeconds(30)));
            return new ActivationSnapshot(binding, "invocation-held-course",
                new ExternalReferences("run-held-course", "SuiteBox.HeldCourse", "attempt-1"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, false),
                new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest-held-course", terms,
                    InvalidSettingsReason.None),
                new DeadlineCoordinates(880000000L, ClockDomain, TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(4120, Moment(8), "runtime-host"),
                new ParticipantIdentity(915, Moment(8), "runner"),
                Observed(12000000L), 1L, "meaning-held-course");
        }

        private static LifecycleFact BoundaryCause()
        {
            return new LifecycleFact(Cause, LifecycleFactKind.Deadline, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                null, Observed(70000000L), null, null, OwnClosureScope.None, null, null, 1L);
        }

        private static EvidenceObligation Video()
        {
            return new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                TriggerClass.ExecutionTimeout);
        }

        private static ObservationTime Observed(long tick)
        {
            return new ObservationTime(ClockDomain, true, tick, tick + 3, Disposition.Observed, Moment(9),
                Moment(10), TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        private static DateTimeOffset Moment(int hour)
        {
            return new DateTimeOffset(2026, 11, 3, hour, 30, 0, 0, TimeSpan.Zero);
        }

        private static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), Budget); }

        private static string Token() { return Guid.NewGuid().ToString("N"); }
    }
}
