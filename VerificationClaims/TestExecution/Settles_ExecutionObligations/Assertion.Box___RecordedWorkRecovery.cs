//◆ Proves a held recovery course keeps its custody while an independent binding recovers; locates the rest.
//◆ Best-known arts: public contract testing; OS-level fault injection; exact native ownership.
//◇ Minimal sufficiency: Accepted facts need no durable scheduler, grant store or second job catalog.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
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
    //◆ BoundedWorkDispatchTest owns missed/Busy kick discovery; FactDrivenRecoveryTest and WorkFilesUnitTest own
    //◆ held-course custody, verified completion before selective input removal and crash-convergent publication.
    //◆ RecoverAcceptedEvidenceProductTest owns the real killed-owner course.
    public sealed class RecordedWorkRecoveryTest
    {
        private const long MaximumRowBytes = 256 * 1024;
        private const string WindowId = "window-held-course";
        private const string Cause = "deadline-held-course";
        private const string ClockDomain = "box-clock-1";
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
            var options = new WorkerOptions(root, rootPath, TimeSpan.FromSeconds(30), 16, TimeSpan.FromSeconds(1),
                null, TimeProvider.System);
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
                return new QualificationResult(QualificationStatus.Unavailable, null, QualificationRefusal.None);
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
            IEvidenceFactReader reader;
            RecordReadStatus opened = facts.Read.OpenEvidence(root, sources.Evidence, out reader, out _, out _, Cut(),
                CancellationToken.None);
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
