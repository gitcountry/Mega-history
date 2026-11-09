//◆ Proves a held recovery course keeps its custody while an independent binding recovers; locates the rest.
//◆ Best-known arts: public contract testing; OS-level fault injection; exact native ownership.
//◇ Minimal sufficiency: Accepted facts need no durable scheduler, grant store or second job catalog.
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
    //◆ BoundedWorkDispatchTest owns missed/Busy kick discovery; FactDrivenRecoveryTest owns held-course custody
    //◆ and verified completion; WorkFilesUnitTest owns selective input removal and crash-convergent publication.
    //◆ RecoverAcceptedEvidenceProductTest owns the real killed-owner course.
    public sealed class RecordedWorkRecoveryTest
    {
        private const long MaximumRowBytes = 256 * 1024;
        private const string WindowId = "window-held-course";
        private const string Cause = "deadline-held-course";
        private const string ClockDomain = "box-clock-1";
        //◆ The two non-overlapping accepted windows the sibling-release cases give their two-job execution, so
        //◆ the real shared union forms one job per window instead of merging them.
        private const string FirstWindowId = "window-sibling-first";
        private const string SecondWindowId = "window-sibling-second";
        //◆ The bytes the substituted media port writes at the locator the real WorkFiles named. They are NOT an
        //◆ MP4 and no claim to be one: nothing here decodes, frames or qualifies them.
        private static readonly byte[] KnownBytes = new byte[] { 3, 3, 3, 3, 3, 3, 3, 3 };
        private static readonly TimeSpan Budget = TimeSpan.FromMinutes(2);
        //◆ The break must arrive well inside its wait, a held pass must still be outstanding after its quiet
        //◆ window, the healthy pass gets one bounded opportunity, and the join outlasts the break timeout.
        private static readonly TimeSpan BreakBound = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);
        private static readonly TimeSpan ProgressBound = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan JoinBound = TimeSpan.FromSeconds(120);

        //◆ Actual held I/O on A must not prevent an independent B course from opening and completing supported
        //◆ work. One real recovery, composed through ExecutionObligationsBox.CreateWorker over the real record box
        //◆ and the shared pure union, serves two departed executions of one storage root. A real Windows oplock
        //◆ holds A's own recovery Open inside CreateFile. Meanwhile B, on its own thread, opens its course, folds
        //◆ its evidence and appends its rebuilt job, read back from its record. Released, A does the same.
        //◆ This composition supplies no completeness or media surface, so each pass answers Pending with its
        //◆ finalization owed. Finalization and publication beside a held course are not claimed here.
        //◇ B runs on another thread than A: a gate held across A's pass keeps B from returning within its bound,
        //◇ and a worker-wide refusal answers B Busy. FactDrivenRecovery's same-thread re-entry sees neither a
        //◇ reentrant lock nor B's own completed work.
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
                //◆ A's exact Commands file is the sole file of its own published prefix length while A is this
                //◆ root's only execution, so no file name is assumed. B departs beside it afterwards.
                long heldCommands;
                ExecutionFactsOffer heldRecord = Departed(root, held, producers, out heldCommands);
                string heldPath = SoleFileOfLength(rootPath, heldCommands);
                ExecutionFactsOffer healthyRecord = Departed(root, healthy, producers, out _);
                recovery = Worker(root, rootPath);

                //◆ A's pass reaches its own course Open, whose CreateFile Windows holds. The break is the positive
                //◆ sign that a real open arrived, and the pass is still outstanding after its quiet window.
                hold = FileOpenOplock.Open(heldPath);
                IRecovery subject = recovery;
                ReconcileAnswer heldAnswer = null;
                heldPass = Task.Factory.StartNew(() => heldAnswer = subject.ReconcileExecution(
                    new ReconcileRequest(held, Cut()), CancellationToken.None), TaskCreationOptions.LongRunning);
                Assert.True(hold.WaitBreak(BreakBound), "no real open reached A's held Commands file " + heldPath);
                Assert.False(heldPass.Wait(Quiet), "A's held recovery pass already returned");
                //◆ The semantic rendezvous: that unreturned call still holds A's one pass, so a competing pass of A
                //◆ is refused Busy with its custody disclosed. This attributes the kernel's hold to A's own pass.
                ReconcileAnswer competing = recovery.ReconcileExecution(new ReconcileRequest(held, Cut()),
                    CancellationToken.None);
                Assert.Equal(ReconcileStatus.Busy, competing.Status);
                Assert.True(competing.NativeCustodyOwed);

                //◆ B opens, folds and durably appends its own job while A's open is still inside the kernel.
                ReconcileAnswer healthyAnswer = null;
                healthyPass = Task.Factory.StartNew(() => healthyAnswer = subject.ReconcileExecution(
                    new ReconcileRequest(healthy, Cut()), CancellationToken.None), TaskCreationOptions.LongRunning);
                Assert.True(healthyPass.Wait(ProgressBound),
                    "B's recovery did not return within " + ProgressBound + " while A's open was held");
                PendingWithCustody("B", healthyAnswer);
                Assert.Equal(WindowId, Assert.Single(Assert.Single(Jobs(healthyRecord, root, healthy)).WindowIds));

                //◆ A's custody is kept, neither taken over nor dropped: its pass is still unreturned, and both
                //◆ courses stay retained beside each other.
                Assert.False(heldPass.Wait(Quiet), "A's held recovery pass returned before its hold was released");
                string[] retained = Executions(recovery.ReadRetainedBindings());
                Assert.Equal(2, retained.Length);
                Assert.Contains(held.ExecutionId, retained);
                Assert.Contains(healthy.ExecutionId, retained);

                //◆ Released, A's same pass converges on its own job, and retirement then closes both courses.
                hold.Close();
                hold = null;
                Assert.True(heldPass.Wait(JoinBound), "A's recovery pass did not return after its hold was released");
                PendingWithCustody("A", heldAnswer);
                Assert.Equal(WindowId, Assert.Single(Assert.Single(Jobs(heldRecord, root, held)).WindowIds));
                ReconcileAnswer closed = recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            }
            catch (Exception primary)
            {
                //◆ The body already failed, so its raw inputs are kept and both errors are reported together; the
                //◆ hold is still released and both passes joined before anything is retired or closed.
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

        //◆ One attempt of one execution whose own native session ENDED with nothing of it retained must not go
        //◆ on holding that course's one attempt slot: the SIBLING job of the same execution is encoded and
        //◆ published on that very pass, and a different execution on a LATER folder page progresses on the pass
        //◆ its page comes up. Both run through the real dispatcher, the real recovery, the real custody, the
        //◆ real record and the real no-replace publication.
        //◆ Nothing terminal is recorded for the ended attempt's own job. It gets no completion, no artifact and
        //◆ no input absence, so it stays Pending and its execution stays unfinalized while its sibling's output
        //◆ stands published. That is the whole designed cost, stated here rather than assumed.
        //◆ A later pass asks that job again under the SAME attempt key and the SAME scratch locator, because
        //◆ both are pure derivations of this binding, this job and this worker process rather than values the
        //◆ dropped slot was holding: what is given back is a reservation, and no identity goes with it.
        //◇ The media seam is the one substitution. The port answers one named job of one named execution with
        //◇ the shape the real encoder answers only after an ended session, an established scratch absence and a
        //◇ returned hold, and for every other request writes known bytes where that encoder's output would go.
        //◇ So the publication, the record writes, the custody and the paging are real; the encode is not, and a
        //◇ Verified answer here certifies only that these known bytes were written at the locator the real
        //◇ WorkFiles named.
        //◇ That a REAL provider actually answers this value over a real image-decode refusal is
        //◇ Assertion.Box___VideoProcessing's own claim; no single Fact spans that refusal and this dispatcher.
        //◇ The pass count is the real page and fold shape, not an arrangement convenience: one bounded page per
        //◇ pass at maximumItems 1, the kicked target attempted before the page and skipped inside it, the
        //◇ cursor advancing only on a fully attempted page, and media reachable only on a pass that folds an
        //◇ ALREADY accepted terminal - so each execution spends its first pass recording that terminal.
        [Fact]
        public void Recovery_AdmitsASiblingJobAndThenALaterPageExecution_WhenOneAttemptsSessionEndedWithNothingRetained()
        {
            TwoJobRoot prepared = Prepared();
            bool retired = false;
            try
            {
                //◆ Pass one of the kicked target records the terminal its departed producer never wrote and
                //◆ rebuilds its two jobs. No media is reachable before that terminal is an ACCEPTED fact, which
                //◆ is why the ended-session script below is named against job identities this record already
                //◆ holds rather than against an ask order.
                DispatchSummary first = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, first.Standing);
                Assert.True(first.NativeCustodyOwed);
                Assert.Empty(prepared.Media.Asked);
                VideoJob[] jobs = JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target);
                Assert.Equal(2, jobs.Length);
                string ended = JobNaming(jobs, FirstWindowId);
                string sibling = JobNaming(jobs, SecondWindowId);
                //◆ The later page was not reached at all on this pass: page zero holds only the target, which
                //◆ the sweep skips as the execution it already attempted.
                Assert.Empty(JobsOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));
                prepared.Media.Ends(prepared.Target, ended, VideoPendingReason.AttemptEnded,
                    CleanupOutcome.Removed);

                //◆ Pass two: the first job's attempt ends its own session, and the sibling of that SAME
                //◆ execution takes the freed slot and completes within this one pass.
                DispatchSummary second = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, second.Standing);
                Assert.True(second.NativeCustodyOwed);
                Assert.True(prepared.Media.Asked.Count == 2, "the sibling job of this same execution was not"
                    + " asked on the pass that ended the first attempt: " + prepared.Media.Asked.Count
                    + " media request(s), the pass answered " + second.Standing + " over " + second.Visited
                    + " execution(s)");
                Assert.Equal(new[] { ended, sibling }, AskedJobs(prepared.Media));
                //◆ The sibling's own completion stands, on the artifact of the bytes that were really published
                //◆ to this execution's own folder, and the artifact was recorded before the completion.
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
                //◆ Nothing terminal, and no reclamation, for the ended attempt's own job: the single completion
                //◆ above is the sibling's, and no input absence stands for either execution.
                Assert.Empty(AbsencesOf(prepared.TargetRecord, prepared.Root, prepared.Target));
                Assert.Empty(AbsencesOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));
                //◆ The later-page execution came up on this pass and rebuilt its own job; its media waits for
                //◆ the pass that folds its own accepted terminal, exactly as the target's did.
                Assert.Single(JobsOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));
                Assert.True(second.TraversalComplete);

                //◆ Pass three asks the ended attempt's job again under the SAME rederived key and locator, and
                //◆ does not re-encode the sibling whose own completion already stands.
                Swept(prepared);
                Assert.Equal(3, prepared.Media.Asked.Count);
                Assert.Equal(ended, prepared.Media.Asked[2].Job.JobId);
                Assert.Equal(prepared.Media.Asked[0].AttemptId, prepared.Media.Asked[2].AttemptId);
                Assert.Equal(prepared.Media.Asked[0].ScratchLocator, prepared.Media.Asked[2].ScratchLocator);
                Assert.Single(ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                //◆ Pass four: the different execution's own page comes up again, now with its terminal accepted,
                //◆ and its job encodes and completes while the target's ended job is still pending.
                Swept(prepared);
                JobProgress later = Assert.Single(ProgressOf(prepared.LaterRecord, prepared.Root,
                    prepared.LaterPage));
                Assert.Equal(JobStanding.Completed, later.Standing);
                Assert.Single(ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                //◆ Both owners give their native custody back: the recovery courses and the dispatcher's own
                //◆ Run and Waiter exclusion handles.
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

        //◆ The retention control, on the same arrangement with one changed script: an attempt whose own native
        //◆ tail is still retained keeps this course's one attempt slot, so the sibling job of that same
        //◆ execution is never asked and nothing at all is recorded for either of them. The slot is kept, so a
        //◆ later pass is handed back that exact attempt key and scratch rather than naming a second one.
        //◆ This is what keeps the release narrow: only an ended session with nothing retained frees the slot,
        //◆ and this Fact holds whether or not the release arm exists.
        //◇ The dispatcher gives no reason text back, so the owed sentence this arm produces is not readable
        //◇ here; what is observable, and what this Fact states, is that the second job reached no media request
        //◇ and no row, and that the first job's own key and locator never changed.
        //◇ It states nothing about the later-page execution: three passes are not enough for that execution's
        //◇ own media, and the junction is W1's claim, not this control's.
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
                //◆ An owed native tail keeps its own partial scratch, so the port answers the retained shape
                //◆ rather than an established removal.
                prepared.Media.Ends(prepared.Target, owing, VideoPendingReason.NativeTail,
                    CleanupOutcome.Remaining);

                //◆ Exactly one job of this execution reached the media surface on the pass that found the
                //◆ encoder owing, and the sibling was not asked beside it.
                DispatchSummary second = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, second.Standing);
                Assert.Equal(new[] { owing }, AskedJobs(prepared.Media));
                //◆ Neither job of this execution reached a row of any kind: no completion, no artifact and no
                //◆ absence was recorded for the deferral.
                Assert.Empty(ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target));
                Assert.Empty(ArtifactsOf(prepared.TargetRecord, prepared.Root, prepared.Target));
                Assert.Empty(AbsencesOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                //◆ The slot was never cleared, so the later pass is handed back that exact attempt: the same
                //◆ key and the same scratch locator, and still no second job beside it.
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

        //◆ Owner-first cleanup: the native hold is released first, because a pass may be waiting for it inside the
        //◆ kernel; both passes are joined, recovery retires its courses, and every producer course is closed with
        //◆ its answer observed. Each owner is attempted on its own, and what stays owed is named.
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

        //◆ The real background recovery, through the public worker factory only, over this root with its own real
        //◆ record courses and reader and the shared pure union.
        //◆ The later arms are still not this claim's subject, but construction now requires every collaborator
        //◆ the shipping composition supplies, so each is stated as what it actually is here: the real frame
        //◆ cleanup over this root, which removes only frames no accepted window or retained still promises; the
        //◆ two global native retirements, which own nothing in this claim and so truthfully answer Retired; and
        //◆ an encoder, qualifier, assessor, owned-process reader and host clock whose own standings all stay
        //◆ UNESTABLISHED, so nothing is encoded, certified, assessed, identified or stamped by them.
        //◇ No port here answers a success it did not establish, so none can carry a false green; and none
        //◇ throws, because this composition does legitimately reach its media request once a job is rebuilt —
        //◇ the activation this root's own producer wrote freezes resolved policy terms.
        //◇ The readers and assessor are local ports rather than this box's real public offers because those
        //◇ offers live in Composition projects this test home does not reference, and adding references is not
        //◇ this change's business. Their unestablished answers reproduce exactly what this claim disclosed
        //◇ before, when the same collaborators were passed as null.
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

        //◆ The media surfaces this claim composes without starting any of their native work, and the two global
        //◆  native retirements it owns nothing for. Each answers its own standing truthfully: an unestablished
        //◆  media answer certifies nothing and publishes nothing, and Retired is the honest standing of an owner
        //◆  that never started. None of them can report a success it did not establish.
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

        //◆ An assessment this claim never establishes: no completeness is decided here, so nothing is finalized
        //◆  on one, exactly as this case disclosed when it supplied no assessor at all.
        private sealed class UnassessedCompleteness : IEvidenceCompleteness
        {
            public CompletenessAssessment Assess(CompletenessFacts facts)
            {
                return new CompletenessAssessment(EvidenceCompleteness.Owed,
                    ImmutableArray<CoverageItem>.Empty, null);
            }
        }

        //◆ No self identity established for this scope, so this worker names no producer identity of its own
        //◆  and writes none — the honest absence this claim always had, now from a present reader.
        private sealed class NoOwnedSelf : IOwnedProcessRead
        {
            public OwnedMembers ReadMembers(OwnedScope scope)
            {
                return new OwnedMembers(null, ImmutableArray<ProcessRef>.Empty);
            }
        }

        //◆ No clock reading and no process standing established: a fact this worker authors carries no stamp it
        //◆  did not read, and no participant observation is recorded from an unestablished reading.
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

        //◆ One established self identity for this scope, which is what lets a pass name an attempt of its own
        //◆  at all. The pid and birth are fixed, so the attempt key this process derives is the same on every
        //◆  pass, exactly as the real reader's own constant self identity makes it.
        private sealed class OwnedSelf : IOwnedProcessRead
        {
            public OwnedMembers ReadMembers(OwnedScope scope)
            {
                return new OwnedMembers(new ProcessRef(7304, Moment(7), scope),
                    ImmutableArray<ProcessRef>.Empty);
            }
        }

        //◆ What is real here: the scratch locator the production WorkFiles named, the file this producer
        //◆  actually writes at it, and the content binding of exactly those bytes. The real no-replace
        //◆  publication then moves that real file, so what recovery records names bytes that stand on disk.
        //◆ What is NOT real: the encode. No frame is read and no media timeline is produced, so a Verified
        //◆  answer certifies only that these known bytes were written where the encoder's output would go.
        //◆ The one named job of the one named execution answers the exact shape the real encoder answers for an
        //◆  attempt whose own session reached a terminal ending: Pending with that reason, no verified output, no
        //◆  irrecoverable cause, and the scratch disposition the case states. Every other request is encoded.
        //◇ The scratch disposition is the case's, not derived here: an ended attempt establishes its own
        //◇ absence while an owed native tail keeps its partial file, and a port that chose one for the other
        //◇ would offer a stimulus the real producer never answers.
        private sealed class EndsOneAttemptThenEncodes : IVideoProcessing
        {
            private readonly List<ProcessVideoRequest> _asked = new List<ProcessVideoRequest>();
            private string _endedExecution;
            private string _ended;
            private VideoPendingReason _reason = VideoPendingReason.Unknown;
            private CleanupOutcome _scratch = CleanupOutcome.Remaining;

            //◆ The exact media requests this pass made, in order.
            internal IList<ProcessVideoRequest> Asked { get { return _asked; } }

            internal int Verifications { get; private set; }

            //◆ The ONE job of the ONE execution whose attempt answers an ended session, with the reason and
            //◆  scratch disposition that ending carries, on every call for that pair.
            //◇ Both keys are needed: a job id is a digest of profile, clock domain and window ids and never of
            //◇ the execution, so another execution's same window forms the very same job id.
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
                if (string.Equals(request.Binding.ExecutionId, _endedExecution, StringComparison.Ordinal)
                    && string.Equals(request.Job.JobId, _ended, StringComparison.Ordinal))
                    return new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, _reason, null, _scratch);
                File.WriteAllBytes(request.ScratchLocator, KnownBytes);
                return new VideoProcessingAnswer(VideoProcessingStatus.Verified,
                    new VerifiedVideoCandidate(request.ScratchLocator, Bound(KnownBytes)),
                    VideoPendingReason.None, null, null);
            }

            //◆ Reached only where a deletion would otherwise stand on an accepted output. Unavailable is an
            //◆  UNESTABLISHED answer, so it withdraws no accepted completion's authority and no removal
            //◆  follows from it; the count is the only claim.
            public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request,
                CancellationToken cancellation)
            {
                this.Verifications++;
                return new VideoProcessingAnswer(VideoProcessingStatus.Unavailable, null,
                    VideoPendingReason.Unknown, null, null);
            }
        }

        //◆ The content identity of exactly the bytes this producer wrote, so the record names what stands.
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

        //◆ The one arrangement the sibling-release Fact and its retention control share: a real storage root
        //◆  holding two departed executions, the real worker offer over it, and the media port they script.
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
            //◆ The execution with TWO closed jobs, which is also the kicked target of every pass and, because
            //◆  its own identity is the ordinally smaller one, the only name on page zero.
            internal ExecutionBinding Target { get; }
            //◆ The independent execution with one job, reached only on the pass its own later page comes up.
            internal ExecutionBinding LaterPage { get; }
            internal ExecutionFactsOffer TargetRecord { get; }
            internal ExecutionFactsOffer LaterRecord { get; }
            internal List<IRecordControl> Producers { get; }
            internal WorkerObligationsOffer Worker { get; }
            internal EndsOneAttemptThenEncodes Media { get; }
        }

        //◆ Two real departed executions of one real storage root, the two-job one ordinally first so the real
        //◆  folder paging genuinely puts the other on a LATER page, and the real worker offer over both.
        //◆ The exclusion directory is a SIBLING of the storage root, not the root itself, because this claim
        //◆  drives the dispatcher: its own lock files must not be observable as execution folders.
        //◇ Which binding is which is read from the identities themselves rather than chosen: the ids are
        //◇ digests of their invocations, so the ordinal order the real enumeration pages by is not a name this
        //◇ case can pick, and page zero holding exactly the target is established rather than assumed.
        private static TwoJobRoot Prepared()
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
                //◆ Two non-overlapping windows of one domain and profile, so the real shared union forms TWO
                //◆  jobs of this one execution; the independent execution forms one.
                ExecutionFactsOffer targetRecord = DepartedWithWindows(root, target, producers,
                    Window(FirstWindowId, 100L, 600L), Window(SecondWindowId, 900L, 1400L));
                ExecutionFactsOffer laterRecord = DepartedWithWindows(root, laterPage, producers,
                    Window(FirstWindowId, 100L, 600L));
                var media = new EndsOneAttemptThenEncodes();
                ExecutionFactsOffer facts = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
                var options = new WorkerOptions(root, Path.Combine(owned, "exclusion"), 1, null,
                    TimeProvider.System);
                WorkerObligationsOffer worker = ExecutionObligationsBox.CreateWorker(options, facts.Courses,
                    facts.Read, facts.Outcome, CaptureBox.CreateWindowUnion(),
                    CaptureBox.CreateCleanup(new CaptureOptions(root, TimeProvider.System)), media,
                    new UnstartedVideoRetirement(), new UnstartedQualification(),
                    new UnstartedQualificationRetirement(), new UnassessedCompleteness(),
                    new OwnedSelf(), new NoHostReading());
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

        //◆ One real bounded dispatch pass of this root, with the two-job execution as its kicked target, so the
        //◆  target is attempted before the page and skipped inside it exactly as the shipping worker's is.
        private static DispatchSummary Swept(TwoJobRoot prepared)
        {
            DispatchSummary summary = prepared.Worker.Dispatch.RunDispatch(
                new RunDispatchRequest(prepared.Target, Cut()), CancellationToken.None);
            Assert.NotNull(summary);
            return summary;
        }

        //◆ Owner-first cleanup for the two dispatcher cases: the recovery courses, then the dispatcher's own
        //◆  Run and Waiter exclusion handles, then every producer course with its answer observed.
        //◇ The dispatcher keeps its Run place between passes, so its own retirement is the only call that gives
        //◇ it back and it is attempted whatever the body reached; closing handles already closed is Retired.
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

        //◆ Every producer course closed on its own terms, with what stays owed named rather than swallowed.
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

        //◆ The body already failed, so its raw inputs are kept and both errors are reported together; every
        //◆  owner is still given its chance to hand native custody back first.
        private static Exception Reported(TwoJobRoot prepared, bool retired, Exception primary)
        {
            var errors = new List<Exception> { primary };
            List<string> owed = Released(prepared, retired);
            if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
            return new AggregateException("the case failed; its owned inputs are retained at " + prepared.Owned,
                errors);
        }

        //◆ A passing case releases every owner and only then removes its own tree; an unconfirmed release keeps
        //◆  the tree and fails, so leftover native custody is never reported as clean.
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

        //◆ The JobId of the one rebuilt job whose own window set names that exact window, so a case addresses a
        //◆  job by the window it was built from rather than by a derived identity it would have to reproduce.
        private static string JobNaming(VideoJob[] jobs, string windowId)
        {
            var named = new List<string>();
            for (int at = 0; at < jobs.Length; at++)
                if (!jobs[at].WindowIds.IsDefault && jobs[at].WindowIds.Contains(windowId))
                    named.Add(jobs[at].JobId);
            return Assert.Single(named);
        }

        //◆ The JobIds this media port was asked for, in order.
        private static string[] AskedJobs(EndsOneAttemptThenEncodes media)
        {
            var ids = new string[media.Asked.Count];
            for (int at = 0; at < ids.Length; at++) ids[at] = media.Asked[at].Job.JobId;
            return ids;
        }

        //◆ Every Job, JobProgress, QualifiedArtifact and InputAbsence row this execution's real evidence stream
        //◆  now holds, each read back through the record's own source read and evidence reader in appended
        //◆  order, with that reader's own release observed.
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

        //◆ One real live producer of this execution carrying exactly the accepted windows it was given: it
        //◆  activates, records its own boundary cause and each window, closes its capture over all of them and
        //◆  departs by releasing both streams. It defines no job, so recovery is the first writer to form one.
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

        //◆ One accepted boundary window of this execution's own domain and profile over an exact source
        //◆  interval, promising an established EMPTY frame set so nothing of it is ever reclaimable.
        private static WindowFact Window(string windowId, long from, long to)
        {
            return new WindowFact(windowId, null, TriggerClass.ExecutionTimeout, Video(), "profile-digest-held",
                Observed(from), Observed(to), false, Observed(from), ImmutableArray<FrameReference>.Empty,
                ImmutableArray<MissingExtent>.Empty, Cause);
        }

        //◆ One real live producer of this execution: it activates, records its own boundary cause and one window,
        //◆ closes its capture over exactly that window and departs by releasing both streams. It defines no job, so
        //◆ recovery is the first writer to form one. Its course is tracked before any acquisition.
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
            Committed("window", producer.Capture.RecordWindow(Window(), Cut(), CancellationToken.None));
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

        //◆ One pass that folded and rebuilt truthfully and then answered Pending for the arm this composition
        //◆ omits, with its retained course disclosed. A failure carries the pass's own reason.
        private static void PendingWithCustody(string execution, ReconcileAnswer answer)
        {
            Assert.NotNull(answer);
            Assert.True(answer.Status == ReconcileStatus.Pending && answer.NativeCustodyOwed,
                execution + "'s pass answered " + answer.Status + ", NativeCustodyOwed=" + answer.NativeCustodyOwed
                    + ": " + answer.Reason);
        }

        //◆ Every Job row this execution's real evidence stream now holds, read back through the record's own
        //◆ source read and evidence reader, with that reader's own release observed.
        private static List<VideoJob> Jobs(ExecutionFactsOffer facts, StorageRoot root, ExecutionBinding binding)
        {
            SourceRead sources = facts.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read, "the record's source read answered "
                + sources.Status);
            var jobs = new List<VideoJob>();
            if (sources.Evidence == null) return jobs;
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
                    {
                        RecordedEvidence row = page.Facts[at];
                        if (row != null && row.Kind == EvidenceFactKind.Job && row.Job != null) jobs.Add(row.Job);
                    }
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                ReaderCloseAnswer released = reader.Close(Cut(), CancellationToken.None);
                Assert.True(released.Status == ReaderCloseStatus.Retired,
                    "this case's evidence reader was not released: " + released.Status);
            }
            return jobs;
        }

        //◆ The single file of exactly this length beneath the case's own storage root. The real record created it
        //◆ and the length is its own published prefix end; an absent or ambiguous match fails the case.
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

        //◆ One fully established activation of this execution, owing the per-run resource series and a failure
        //◆ video for an execution timeout, so its closed window forms a job.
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

        //◆ One recorded execution deadline owning no command: the boundary cause the window was observed for.
        private static LifecycleFact BoundaryCause()
        {
            return new LifecycleFact(Cause, LifecycleFactKind.Deadline, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                null, Observed(70000000L), null, null, OwnClosureScope.None, null, null, 1L);
        }

        //◆ One accepted boundary window over an exact source interval, promising an established empty frame set.
        private static WindowFact Window()
        {
            return new WindowFact(WindowId, null, TriggerClass.ExecutionTimeout, Video(), "profile-digest-held",
                Observed(100L), Observed(600L), false, Observed(100L), ImmutableArray<FrameReference>.Empty,
                ImmutableArray<MissingExtent>.Empty, Cause);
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
