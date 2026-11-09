//◆ Scope: Check held recovery custody and progress of independent bindings or eligible siblings.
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
    //◆ Scope:
    //◆   Covers:     Observe independent recovery progress beside a held course, and exact sibling admission after a
    //◆               session-ended answer.
    //◆   Excludes:   Missed or Busy kick discovery, native encoder ending and the killed-owner Product course.
    public sealed class RecordedWorkRecoveryTest
    {
        private const long MaximumRowBytes = 256 * 1024;
        private const string WindowId = "window-held-course";
        private const string Cause = "deadline-held-course";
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
        private static readonly TimeSpan BreakBound = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);
        private static readonly TimeSpan ProgressBound = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan JoinBound = TimeSpan.FromSeconds(120);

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
                    new ReconcileRequest(held, Cut()), CancellationToken.None), TaskCreationOptions.LongRunning);
                Assert.True(hold.WaitBreak(BreakBound), "no real open reached A's held Commands file " + heldPath);
                Assert.False(heldPass.Wait(Quiet), "A's held recovery pass already returned");
                //◆ BoundInference:
                //◆   From:       The oplock break, A's unreturned pass and its competing Busy answer. B returns and
                //◆               its Record contains the expected job while A is still held.
                //◆   Warrants:   A's exact course stays occupied while B progresses independently.
                ReconcileAnswer competing = recovery.ReconcileExecution(new ReconcileRequest(held, Cut()),
                    CancellationToken.None);
                Assert.Equal(ReconcileStatus.Busy, competing.Status);
                Assert.True(competing.NativeCustodyOwed);

                ReconcileAnswer healthyAnswer = null;
                healthyPass = Task.Factory.StartNew(() => healthyAnswer = subject.ReconcileExecution(
                    new ReconcileRequest(healthy, Cut()), CancellationToken.None), TaskCreationOptions.LongRunning);
                Assert.True(healthyPass.Wait(ProgressBound),
                    "B's recovery did not return within " + ProgressBound + " while A's open was held");
                PendingWithCustody("B", healthyAnswer);
                Assert.Equal(WindowId, Assert.Single(Assert.Single(JobsOf(healthyRecord, root, healthy)).WindowIds));

                Assert.False(heldPass.Wait(Quiet), "A's held recovery pass returned before its hold was released");
                string[] retained = Executions(recovery.ReadRetainedBindings());
                Assert.Equal(2, retained.Length);
                Assert.Contains(held.ExecutionId, retained);
                Assert.Contains(healthy.ExecutionId, retained);

                hold.Close();
                hold = null;
                Assert.True(heldPass.Wait(JoinBound), "A's recovery pass did not return after its hold was released");
                PendingWithCustody("A", heldAnswer);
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
        //◆               sibling completes in the same pass, while an independent execution progresses on a later page.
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
                Assert.True(first.NativeCustodyOwed);
                Assert.Empty(prepared.Media.Asked);
                VideoJob[] jobs = JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target);
                Assert.Equal(2, jobs.Length);
                string ended = JobNaming(jobs, FirstWindowId);
                string sibling = JobNaming(jobs, SecondWindowId);
                Assert.Empty(JobsOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));
                prepared.Media.Ends(prepared.Target, ended, VideoPendingReason.AttemptEnded,
                    CleanupOutcome.Removed);

                DispatchSummary second = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, second.Standing);
                Assert.True(second.NativeCustodyOwed);
                Assert.True(prepared.Media.Asked.Count == 2, "the sibling job of this same execution was not"
                    + " asked on the pass that ended the first attempt: " + prepared.Media.Asked.Count
                    + " media request(s), the pass answered " + second.Standing + " over " + second.Visited
                    + " execution(s)");
                Assert.Equal(new[] { ended, sibling }, AskedJobs(prepared.Media));
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Assert execution identity alongside both JobIds.
                //◇   Because:    The later-page execution's first job shares the ended job's ID.
                Assert.Equal(prepared.Target.ExecutionId, prepared.Media.Asked[0].Binding.ExecutionId);
                Assert.Equal(prepared.Target.ExecutionId, prepared.Media.Asked[1].Binding.ExecutionId);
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
                Assert.True(second.TraversalComplete);

                Swept(prepared);
                Assert.Equal(3, prepared.Media.Asked.Count);
                Assert.Equal(ended, prepared.Media.Asked[2].Job.JobId);
                Assert.Equal(prepared.Media.Asked[0].AttemptId, prepared.Media.Asked[2].AttemptId);
                Assert.Equal(prepared.Media.Asked[0].ScratchLocator, prepared.Media.Asked[2].ScratchLocator);
                Assert.Single(ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target));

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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read the exact invocation-derived binding identities and choose their roles by ordinal order.
        //◇   Because:    The real folder cursor must put the independent execution on a later page.
        //◆ Invariant:    Keep the exclusion directory a sibling of the storage root so the dispatcher cannot enumerate
        //◆               its lock files as execution folders.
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

        //◆ Invariant:    Kick the two-job target on each bounded pass. Actual dispatch attempts it before the page and
        //◆               skips its duplicate inside the page.
        private static DispatchSummary Swept(TwoJobRoot prepared)
        {
            DispatchSummary summary = prepared.Worker.Dispatch.RunDispatch(
                new RunDispatchRequest(prepared.Target, Cut()), CancellationToken.None);
            Assert.NotNull(summary);
            return summary;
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
