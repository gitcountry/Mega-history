//◆ Scope: Checks the pass-boundary release of a pending course whose live writer bound its own handoff.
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
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    //◆ Scope:
    //◆   Covers:     A worker on a course whose live writer already closed its recording and bound its own
    //◆               handoff gives that course back at a qualifying pass boundary, while the video job is
    //◆               still pending. The real release observer reads the origin's own file: discharged before
    //◆               any pass, busy while a pass holds it, discharged again after the boundary. A pass inside
    //◆               its media call keeps the course busy until that boundary, and a retained media attempt
    //◆               keeps its binding and its attempt across the reopen.
    //◆   Excludes:   A real native encode, a settled course's kept writer, and any materialization or
    //◆               publication claim.
    public sealed class LiveHandoffRelinquishmentTest
    {
        private const long MaximumRowBytes = 256 * 1024;
        private const string WindowId = "window-live-ending";
        private const string Cause = "deadline-live-ending";
        private const string ClockDomain = "box-clock-1";
        private static readonly TimeSpan Budget = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan JoinBound = TimeSpan.FromSeconds(120);

        //◆ Scope:
        //◆   Covers:     With no self identity no attempt is named, so the released pass holds nothing and
        //◆               discloses no custody, and recovery binds no handoff of its own.
        //◆   Excludes:   The media surface, which this composition never reaches.
        [Fact]
        public void Recovery_GivesTheLiveHandedOffCourseBackAtThePassBoundary_WhileItsOwnVideoJobIsStillPending()
        {
            Run("live-released", false, course =>
            {
                TerminalSnapshot terminal = TerminalOf(course);
                Discharged(course, terminal, "before any recovery pass");

                ReconcileAnswer first = Reconciled(course);
                PendingWithCustody(first);
                Assert.Contains(ReconcilePending.FinalizationOwed, first.Pending);
                WriterBusy(course, terminal);

                ReconcileAnswer second = Reconciled(course);
                Assert.Equal(ReconcileStatus.Pending, second.Status);
                Assert.Contains(ReconcilePending.JobsPending, second.Pending);
                Discharged(course, terminal, "after the second pass's own boundary");
                Assert.False(second.NativeCustodyOwed);
                Assert.Empty(course.Recovery.ReadRetainedBindings());
                Assert.Empty(course.Media.Asked);

                HandoffFact live = Assert.Single(HandoffsOf(course));
                Assert.Equal("handoff-of-the-live-ending", live.Identity);
                Assert.Single(JobsOf(course));
                Assert.Empty(ProgressOf(course));
            });
        }

        //◆ Scope:
        //◆   Covers:     While a pass is inside its synchronous media call the course stays really busy. When
        //◆               that call answers a native tail the pass still gives the course back at its boundary:
        //◆               the binding stays retained, its custody is disclosed, and the next encode names the
        //◆               same attempt and scratch locator on the reopened course.
        //◆   Excludes:   A real encode. Only the media answers and the call's duration are scripted.
        [Fact]
        public void Recovery_GivesTheLiveHandedOffCourseBackAndKeepsItsRetainedAttempt_WhileThatAttemptsNativeTailIsPending()
        {
            Run("live-held", true, course =>
            {
                TerminalSnapshot terminal = TerminalOf(course);

                ReconcileAnswer first = Reconciled(course);
                PendingWithCustody(first);
                WriterBusy(course, terminal);

                course.Media.HoldNext();
                Task<ReconcileAnswer> pass = Task.Run(() => Reconciled(course));
                bool joined;
                try
                {
                    Assert.True(course.Media.AwaitEntered(JoinBound), "the second pass never entered its media call");
                    //◆ BoundInference:
                    //◆   From:       OriginWriterBusy while the pass is inside its media call.
                    //◆   Warrants:   No boundary, and so no release, is reached while a media call owns the pass.
                    WriterBusy(course, terminal);
                }
                finally
                {
                    course.Media.Release();
                    joined = pass.Wait(JoinBound);
                }
                Assert.True(joined, "the second pass did not return after its media call was released");
                ReconcileAnswer second = pass.Result;
                Assert.Equal(ReconcileStatus.Pending, second.Status);
                Assert.Contains(ReconcilePending.JobsPending, second.Pending);
                Discharged(course, terminal, "after the second pass's own boundary");
                //◆ BoundInference:
                //◆   From:       Discharged while this execution stays retained.
                //◆   Warrants:   The boundary closed the course, and the attempt it kept is native custody.
                Assert.True(second.NativeCustodyOwed);
                Assert.Equal(course.Binding.ExecutionId,
                    Assert.Single(course.Recovery.ReadRetainedBindings()).ExecutionId);
                int asked = course.Media.Asked.Count;
                Assert.True(asked > 0, "no pass asked the media port for this execution's job");
                ProcessVideoRequest before = course.Media.Asked[asked - 1];

                ReconcileAnswer third = Reconciled(course);
                Assert.Equal(ReconcileStatus.Pending, third.Status);
                Assert.Equal(asked + 1, course.Media.Asked.Count);
                ProcessVideoRequest after = course.Media.Asked[asked];
                Assert.Equal(before.AttemptId, after.AttemptId);
                Assert.Equal(before.ScratchLocator, after.ScratchLocator);
                Discharged(course, terminal, "after the third pass's own boundary");
                Assert.Empty(ProgressOf(course));
            });
        }

        //◆ Scope:        Share one live-ended origin, one worker and one observer between the cases, which differ
        //◆               only in whether the worker's own identity is established.
        private static void Run(string name, bool selfNamed, Action<HandedOffCourse> body)
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", name + "-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-" + name + "-" + Token());
            var producers = new List<IRecordControl>();
            var media = new HeldNativeTail();
            IRecovery recovery = null;
            try
            {
                ExecutionFactsOffer record = LiveEnded(root, binding, producers);
                recovery = Worker(root, rootPath, Path.Combine(owned, "published"), media, selfNamed);
                body(new HandedOffCourse(root, binding, record, recovery, Observer(record, binding), media));
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(recovery, producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(recovery, producers));
        }

        private sealed class HandedOffCourse
        {
            internal HandedOffCourse(StorageRoot root, ExecutionBinding binding, ExecutionFactsOffer record,
                IRecovery recovery, ILiveHandoff observer, HeldNativeTail media)
            {
                Root = root;
                Binding = binding;
                Record = record;
                Recovery = recovery;
                Observer = observer;
                Media = media;
            }

            internal StorageRoot Root { get; }
            internal ExecutionBinding Binding { get; }
            internal ExecutionFactsOffer Record { get; }
            internal IRecovery Recovery { get; }
            internal ILiveHandoff Observer { get; }
            internal HeldNativeTail Media { get; }
        }

        //◆ Scope:
        //◆   Covers:     Build, through the public Record offers alone, the ending a live host leaves: its
        //◆               latched terminal, one accepted window and its capture closure, its recording closure
        //◆               and its own handoff on the same basis, then both streams released.
        //◆   Excludes:   Jobs, recovery rows and fault injection.
        private static ExecutionFactsOffer LiveEnded(StorageRoot root, ExecutionBinding binding,
            List<IRecordControl> producers)
        {
            ExecutionFactsOffer producer = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            producers.Add(producer.Control);
            RecordOpenAnswer opened = producer.Control.Open(binding, RecordOpenPurpose.Live, Cut(),
                CancellationToken.None);
            Assert.True(opened.Status == RecordOpenStatus.Opened, "the producer's open answered " + opened.Status);
            ActivationSnapshot activation = Activation(binding);
            Committed("activate", producer.Commands.Activate(activation, Cut(), CancellationToken.None));
            var basis = new TerminalBasis(BasisKind.Lifecycle, Cause);
            Committed("lifecycle", producer.Commands.RecordLifecycle(BoundaryCause(),
                new TerminalProposal(TerminalOutcome.Failed, 1L, Observed(70000000L), basis), Cut(),
                CancellationToken.None));
            Committed("window", producer.Capture.RecordWindow(Window(), Cut(), CancellationToken.None));
            var captured = new CaptureClosure("cc-live-ending", 1L, Observed(700L), CaptureClosureReason.Deadline,
                ImmutableArray.Create(WindowId), ImmutableArray<string>.Empty, ImmutableArray<string>.Empty);
            Committed("close capture", producer.Capture.CloseCapture(captured, Cut(), CancellationToken.None));
            Committed("close recording", producer.Commands.CloseRecording(
                new RecordingClosure("rc-live-ending", basis, Observed(80000000L)), Cut(), CancellationToken.None));
            Committed("bind handoff", producer.Commands.BindHandoff(new HandoffFact("handoff-of-the-live-ending",
                basis, ObservedEffect.Observed, TerminalDeliveryStanding.Delivered, captured, null, RecordFault.None,
                activation.Host, Observed(70000000L)), Cut(), CancellationToken.None));
            RecordCloseAnswer closed = producer.Control.Close(Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                "the producer did not release both streams: " + closed.Fault);
            return producer;
        }

        //◆ Scope:
        //◆   Covers:     Compose public recovery over the real Record, union and frame cleanup, with an
        //◆               established completeness assessment and a real destination, which a pass needs to
        //◆               reach its materialization arm.
        //◆   Excludes:   Qualification, native retirements and host readings, which stay unstarted or
        //◆               unestablished.
        private static IRecovery Worker(StorageRoot root, string rootPath, string destination,
            HeldNativeTail media, bool selfNamed)
        {
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            var options = new WorkerOptions(root, rootPath, 16, destination, TimeProvider.System);
            WorkerObligationsOffer worker = ExecutionObligationsBox.CreateWorker(options, facts.Courses, facts.Read,
                facts.Outcome, CaptureBox.CreateWindowUnion(),
                CaptureBox.CreateCleanup(new CaptureOptions(root, TimeProvider.System)), media,
                new UnstartedVideoRetirement(), new UnstartedQualification(),
                new UnstartedQualificationRetirement(), new AssessedCompleteness(), new WorkerSelf(selfNamed),
                new NoHostReading());
            Assert.NotNull(worker.Recovery);
            return worker.Recovery;
        }

        //◆ Scope:        Compose the real release observer through the public foreground offer, over this
        //◆               execution's own record read and a reading of its recorded activation host.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Supply a launch port that creates nothing.
        //◇   Because:    That offer also builds a kick, which no case here asks for.
        private static ILiveHandoff Observer(ExecutionFactsOffer record, ExecutionBinding binding)
        {
            LiveObligationsOffer live = ExecutionObligationsBox.CreateLive(Budget, TimeProvider.System,
                record.Read, new HostNotPresent(StagedHost(binding)), new UnlaunchedWorker());
            Assert.NotNull(live.Handoff);
            return live.Handoff;
        }

        private static ReconcileAnswer Reconciled(HandedOffCourse course)
        {
            return course.Recovery.ReconcileExecution(new ReconcileRequest(course.Binding, Cut()),
                CancellationToken.None);
        }

        private static void PendingWithCustody(ReconcileAnswer answer)
        {
            Assert.NotNull(answer);
            Assert.True(answer.Status == ReconcileStatus.Pending && answer.NativeCustodyOwed,
                "the pass answered " + answer.Status + ", NativeCustodyOwed=" + answer.NativeCustodyOwed + ": "
                    + answer.Reason);
        }

        //◆ BoundInference:
        //◆   From:       OriginWriterBusy after the exact host is NotPresent.
        //◆   Warrants:   A present holder of the origin's own Commands file, here this worker's pass.
        private static void WriterBusy(HandedOffCourse course, TerminalSnapshot terminal)
        {
            SettlementAnswer held = course.Observer.ReadSettlement(Settlement(course.Binding, terminal.Identity),
                CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, held.Status);
            Assert.Equal(SettlementBlocker.OriginWriterBusy, Assert.Single(held.Blockers));
        }

        //◆ BoundInference:
        //◆   From:       Settled and Discharged over the real origin file.
        //◆   Warrants:   The originating runner is free at this point of the course.
        private static void Discharged(HandedOffCourse course, TerminalSnapshot terminal, string when)
        {
            SettlementAnswer read = course.Observer.ReadSettlement(Settlement(course.Binding, terminal.Identity),
                CancellationToken.None);
            Assert.True(read.Status == SettlementStatus.Settled && read.Basis == SettlementBasis.Discharged,
                "the release observer " + when + " answered " + read.Status + "/" + read.Basis + " with blockers ["
                    + string.Join(", ", read.Blockers) + "]");
        }

        //◆ Invariant:    The one identity a release observation of this execution may be taken about is the
        //◆               activation host its own producer recorded.
        private static ProcessRef StagedHost(ExecutionBinding binding)
        {
            return new ProcessRef(4120, Moment(8), new OwnedScope(binding.ExecutionId, OwnedScopeKind.Execution));
        }

        private static SettlementRequest Settlement(ExecutionBinding binding, string terminalIdentity)
        {
            return new SettlementRequest(binding, terminalIdentity, true, StagedHost(binding), Cut());
        }

        //◆ Invariant:    Reads every command row in appended order through the record's own source read and
        //◆               commands reader, and observes that reader's own release.
        private static List<RecordedCommand> CommandRows(HandedOffCourse course)
        {
            SourceRead sources = course.Record.Read.ReadSources(course.Root, course.Binding, Cut(),
                CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read, "the record's source read answered "
                + sources.Status);
            var rows = new List<RecordedCommand>();
            ICommandFactReader reader;
            RecordReadStatus opened = course.Record.Read.OpenCommands(course.Root, sources.Commands, out reader,
                Cut(), CancellationToken.None);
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

        private static HandoffFact[] HandoffsOf(HandedOffCourse course)
        {
            var found = new List<HandoffFact>();
            foreach (RecordedCommand row in CommandRows(course))
                if (row.Kind == CommandFactKind.Handoff && row.Handoff != null) found.Add(row.Handoff);
            return found.ToArray();
        }

        private static TerminalSnapshot TerminalOf(HandedOffCourse course)
        {
            foreach (RecordedCommand row in CommandRows(course))
                if (row.Terminal != null) return row.Terminal;
            throw new InvalidOperationException("this execution's prefix latched no terminal at all");
        }

        //◆ Scope:        Read this execution's real Evidence rows in appended order through the actual source read
        //◆               and cursor, and observe cursor release.
        private static List<RecordedEvidence> EvidenceRows(HandedOffCourse course)
        {
            SourceRead sources = course.Record.Read.ReadSources(course.Root, course.Binding, Cut(),
                CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read, "the record's source read answered "
                + sources.Status);
            var rows = new List<RecordedEvidence>();
            if (sources.Evidence == null) return rows;
            RecordReadStatus opened = course.Record.Read.OpenEvidence(course.Root, sources.Evidence,
                out IEvidenceFactReader reader, out _, out _, Cut(), CancellationToken.None);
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

        private static VideoJob[] JobsOf(HandedOffCourse course)
        {
            var found = new List<VideoJob>();
            foreach (RecordedEvidence row in EvidenceRows(course))
                if (row.Kind == EvidenceFactKind.Job && row.Job != null) found.Add(row.Job);
            return found.ToArray();
        }

        private static JobProgress[] ProgressOf(HandedOffCourse course)
        {
            var found = new List<JobProgress>();
            foreach (RecordedEvidence row in EvidenceRows(course))
                if (row.Kind == EvidenceFactKind.JobProgress && row.JobProgress != null) found.Add(row.JobProgress);
            return found.ToArray();
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Retire recovery, then close each producer course. Attempt each owner independently and
        //◆               report outstanding custody.
        private static List<string> Cleanup(IRecovery recovery, List<IRecordControl> producers)
        {
            var failures = new List<string>();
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

        //◆ Invariant:    Anything owed keeps the tree and fails, so leftover native custody is never reported as
        //◆               clean.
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

        //◆ Invariant:    A named worker keeps one fixed PID and birth, so its attempt key can be compared across
        //◆               passes. An unnamed one establishes no self, so no attempt is ever named.
        private sealed class WorkerSelf : IOwnedProcessRead
        {
            private readonly bool _named;

            internal WorkerSelf(bool named) { _named = named; }

            public OwnedMembers ReadMembers(OwnedScope scope)
            {
                return new OwnedMembers(_named ? new ProcessRef(7304, Moment(7), scope) : null,
                    ImmutableArray<ProcessRef>.Empty);
            }
        }

        //◆ BoundInference:
        //◆   From:       Established with Owed completeness.
        //◆   Warrants:   A pass may reach its materialization gate. Materialization remains owed.
        private sealed class AssessedCompleteness : IEvidenceCompleteness
        {
            public CompletenessAssessment Assess(CompletenessFacts facts)
            {
                return new CompletenessAssessment(EvidenceCompleteness.Owed,
                    ImmutableArray<CoverageItem>.Empty, true);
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

        private sealed class NoHostReading : IHostObservation
        {
            public ClockReading ReadClock() { return null; }

            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
                CancellationToken cancellation)
            {
                return new ObserveProcessesResult(ReadingStatus.Unavailable, ImmutableArray<ProcessStanding>.Empty);
            }

            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            {
                throw new InvalidOperationException("this claim samples no machine");
            }
        }

        //◆ BoundInference:
        //◆   From:       NotPresent for exactly the identity asked about.
        //◆   Warrants:   The authorized absence the release observer requires before its exclusive reread.
        //◆   LeavesOpen: Whether this process exited and what its exit code was.
        private sealed class HostNotPresent : IHostObservation
        {
            private readonly ProcessRef _host;

            internal HostNotPresent(ProcessRef host) { _host = host; }

            public ClockReading ReadClock() { return null; }

            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
                CancellationToken cancellation)
            {
                return new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.Create(
                    new ProcessStanding(_host, ProcessState.NotPresent,
                        new Measured<int>(Disposition.Unavailable, 0), Observed(5000L), Observed(5000L))));
            }

            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            {
                throw new InvalidOperationException("this claim samples no machine");
            }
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
            return new ActivationSnapshot(binding, "invocation-live-ending",
                new ExternalReferences("run-live-ending", "SuiteBox.LiveEnding", "attempt-1"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, false),
                new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest-live-ending", terms,
                    InvalidSettingsReason.None),
                new DeadlineCoordinates(880000000L, ClockDomain, TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(4120, Moment(8), "runtime-host"),
                new ParticipantIdentity(915, Moment(8), "runner"),
                Observed(12000000L), 1L, "meaning-live-ending");
        }

        private static LifecycleFact BoundaryCause()
        {
            return new LifecycleFact(Cause, LifecycleFactKind.Deadline, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                null, Observed(70000000L), null, null, OwnClosureScope.None, null, null, 1L);
        }

        //◆ BoundInference:
        //◆   From:       An arranged boundary window with an explicitly empty frame set.
        //◆   Warrants:   An established window with no reclaimable frames.
        private static WindowFact Window()
        {
            return new WindowFact(WindowId, null, TriggerClass.ExecutionTimeout, Video(), "profile-digest-live",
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
