//◆ Proves assembled capture start under one frozen snapshot and later-writer cleanup of exact promised frames.
//◆ Best-known arts: public contract testing; actual resource observations.
//◇ Minimal sufficiency: the public box over controlled received ports and real owned files; no harness.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    public sealed class RecordedCaptureTest
    {
        private const string ClockDomain = "clock-domain-recorded-capture";

        //◆ Supply the declared frozen activation snapshot; capture binds that exact identity and policy.
        //◆ Actual start/protection before authorized browser dispatch is a Host/Cooperation obligation.
        //◆ Expected bounds and cadence are this case's own frozen terms, chosen apart from every default, so
        //◆  a source started from another snapshot, a default or a later start would read differently.
        [Fact]
        public void StartCapture_BindsExactSnapshotAndStartsSourcesUnderFrozenPolicy()
        {
            var binding = new ExecutionBinding(new StorageRoot("root-recorded-capture-start"),
                "exec-start-" + Guid.NewGuid().ToString("N"), "activation-start");
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current,
                ImmutableArray.Create(new EvidenceObligation(EvidenceSourceKind.FailureVideo,
                    EvidenceRequirement.Required, TriggerClass.BlockingFailure)),
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, 400000L,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 400, 50, 8000, 100000000L, 0L,
                    TimeSpan.FromMilliseconds(1500), 64),
                new VideoSpecification(960, 600, 4, 700000, 300000000L),
                new AdmissionTerms(55, 85, "mega-video", TimeSpan.FromSeconds(30)));
            ActivationSnapshot activation = Activation(binding,
                new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest-start", terms,
                    InvalidSettingsReason.None));
            var clock = new ArmingClock();
            var stream = new StartRecordingStream();
            CaptureOffer offer = CaptureBox.Create(new CaptureOptions(binding.Root, clock), new AcceptingRecord(),
                stream, new UnavailableHost(), new UnreachedOwnedRead(), new UnreachedJpegRules());

            bool retired = false;
            try
            {
                CaptureAnswer started = offer.Control.StartCapture(activation, Cut(), Cut(),
                    CancellationToken.None);
                Assert.True(started != null && started.Standing == CaptureStanding.Started,
                    "StartCapture answered " + (started == null ? "no result"
                        : started.Standing + "/" + started.Fault + ": " + started.Reason));
                //◆ The frame source runs for exactly this snapshot's binding under its frozen bounds, fed into
                //◆  the box's own pool sink.
                StartFramesRequest request = Assert.Single(stream.Started);
                Assert.Same(binding, request.Binding);
                Assert.Equal(400000L, request.Bounds.MaxBytes);
                Assert.Equal(1280, request.Bounds.MaxWidth);
                Assert.Equal(720, request.Bounds.MaxHeight);
                Assert.Equal(TimeSpan.FromMilliseconds(250), request.Bounds.Cadence);
                Assert.Equal(70, request.Bounds.JpegQuality);
                Assert.NotNull(Assert.Single(stream.Sinks));
                //◆ The real resource series armed its one wake at the frozen 1.5 s cadence, not the 1 s default.
                Assert.Equal(TimeSpan.FromMilliseconds(1500), Assert.Single(clock.Armed));

                //◆ The policy stays frozen: another snapshot cannot rebind or restart either source.
                ActivationSnapshot other = Activation(new ExecutionBinding(binding.Root,
                        "exec-other-" + Guid.NewGuid().ToString("N"), "activation-other"),
                    new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null,
                        InvalidSettingsReason.None));
                Assert.Equal(CaptureStanding.Refused,
                    offer.Control.StartCapture(other, Cut(), Cut(), CancellationToken.None).Standing);
                Assert.Single(stream.Started);
                Assert.Single(clock.Armed);

                ObservationTime cutoff = Observed(80000000L);
                Assert.Equal(CaptureStanding.StopRequested, offer.Control.StopCaptureSources(cutoff).Standing);
                CaptureAnswer closed = offer.Control.RetireCapture(Terminal(), cutoff, Cut(),
                    CancellationToken.None);
                Assert.True(closed != null && closed.Standing == CaptureStanding.Retired,
                    "RetireCapture answered " + (closed == null ? "no result"
                        : closed.Standing + "/" + closed.Fault + ": " + closed.Reason));
                retired = true;
            }
            finally
            {
                //◆ A failed assertion still retires this case's own sources; the primary failure travels.
                if (!retired)
                {
                    try { offer.Control.StopCaptureSources(Observed(89999999L)); } catch { }
                    try { offer.Control.RetireCapture(Terminal(), Observed(89999999L), Cut(), CancellationToken.None); }
                    catch { }
                }
            }
        }

        //◆ Promised, protected, uncertain and retained-still bytes survive; never delete the whole execution
        //◆ folder.
        //◆ The caller's exact promised membership is the whole retention rule at this offer: an unknown
        //◆  membership removes nothing, and a known one removes only this execution's unpromised frame files.
        //◇ Prior native retirement is the later writer's obligation here: this offer composes no live pool,
        //◇ so the live pool's own refusal before retirement belongs to that unit, not to this case.
        [Fact]
        public void RemoveUnpromisedFrames_KeepsExactPromisedMembershipAndTheExecutionFolder()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mega-recorded-capture", Guid.NewGuid().ToString("N"));
            var root = new StorageRoot(owned);
            var binding = new ExecutionBinding(root, "exec-cleanup-" + Guid.NewGuid().ToString("N"),
                "activation-cleanup");
            string execution = Path.Combine(owned, binding.ExecutionId.ToLowerInvariant());
            string frames = Path.Combine(execution, "frames");
            Directory.CreateDirectory(frames);
            string promisedFile = Path.Combine(frames, "frame-0001.jpg");
            string unpromisedFile = Path.Combine(frames, "frame-0002.jpg");
            string otherInFrames = Path.Combine(frames, "notes.txt");
            string otherInExecution = Path.Combine(execution, "record.bin");
            foreach (string file in new[] { promisedFile, unpromisedFile, otherInFrames, otherInExecution })
                File.WriteAllBytes(file, new byte[] { 1, 2, 3 });
            ActivationSnapshot activation = Activation(binding,
                new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null,
                    InvalidSettingsReason.None));
            ITemporaryFrameCleanup cleanup = CaptureBox.CreateCleanup(new CaptureOptions(root, TimeProvider.System));

            CaptureAnswer unknown = cleanup.RemoveUnpromisedFrames(activation, default(ImmutableArray<FrameReference>),
                Cut(), CancellationToken.None);
            Assert.Equal(CaptureStanding.Refused, unknown.Standing);
            Assert.True(File.Exists(unpromisedFile), unpromisedFile);

            FrameReference promised = new FrameReference("frame-0001", "frames/frame-0001.jpg",
                new ContentBinding(3L, "digest-1"), new ObservedSession("session-1", 1), Observed(1000L),
                Observed(1000L), FrameRepresentation.Observed, 1L);
            CaptureAnswer swept = cleanup.RemoveUnpromisedFrames(activation, ImmutableArray.Create(promised), Cut(),
                CancellationToken.None);
            Assert.True(swept.Standing == CaptureStanding.Retired,
                "RemoveUnpromisedFrames answered " + swept.Standing + "/" + swept.Fault + ": " + swept.Reason);
            Assert.True(File.Exists(promisedFile), promisedFile);
            Assert.False(File.Exists(unpromisedFile), unpromisedFile);
            Assert.True(File.Exists(otherInFrames), otherInFrames);
            Assert.True(File.Exists(otherInExecution), otherInExecution);

            //◆ Removed only after every assertion passed, so a failure leaves the owned files at this path.
            Directory.Delete(owned, true);
        }

        private static ActivationSnapshot Activation(ExecutionBinding binding, FrozenPolicyResolution policy)
        {
            return new ActivationSnapshot(binding, "invocation-1",
                new ExternalReferences("run-7", "SuiteA.PageB", "attempt-2"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, true), policy,
                new DeadlineCoordinates(880000000L, ClockDomain, TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(4120, Moment(11), "runtime-host"),
                new ParticipantIdentity(915, Moment(3), "runner"), Observed(500000L), 1L, "meaning-digest-1");
        }

        private static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromMinutes(2));
        }

        private static ObservationTime Observed(long tick)
        {
            return new ObservationTime(ClockDomain, true, tick, tick, Disposition.Observed, Moment(11), Moment(12),
                TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        private static DateTimeOffset Moment(int hour)
        {
            return new DateTimeOffset(2026, 10, 31, hour, 15, 0, 0, TimeSpan.FromHours(1));
        }

        private static TerminalSnapshot Terminal()
        {
            return new TerminalSnapshot("terminal-start", TerminalOutcome.Failed, 0L, 1L, Observed(81000000L),
                new TerminalBasis(BasisKind.Lifecycle, "lifecycle-start"));
        }

        //◆ System time, except each requested timer is recorded and never fires, so no wake can sample.
        private sealed class ArmingClock : TimeProvider
        {
            internal readonly List<TimeSpan> Armed = new List<TimeSpan>();

            public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime,
                TimeSpan period)
            {
                lock (Armed) Armed.Add(dueTime);
                return new SilentTimer();
            }
        }

        private sealed class SilentTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) { return true; }
            public void Dispose() { }
            public ValueTask DisposeAsync() { return default(ValueTask); }
        }

        //◆ Records each start request and its sink; delivers no frame and retires with no observed loss.
        private sealed class StartRecordingStream : IFrameStreamControl
        {
            internal readonly List<StartFramesRequest> Started = new List<StartFramesRequest>();
            internal readonly List<IFrameSink> Sinks = new List<IFrameSink>();

            public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink,
                CancellationToken cancellation)
            {
                Started.Add(request);
                Sinks.Add(sink);
                return new FrameControlAnswer(FrameControlStatus.Started, default(BrowserRefusal));
            }

            public long ReadAdmitted(ExecutionBinding binding) { return 0L; }

            public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
            {
                return new FrameRetireAnswer(FrameRetireStatus.Retired, 0L, 0L, FrameOwedStage.None,
                    ImmutableArray<FrameLoss>.Empty);
            }
        }

        private sealed class AcceptingRecord : IRecordCapture
        {
            public FactWriteAnswer RecordWindow(WindowFact window, MonotonicCut cut, CancellationToken cancellation)
            { return Committed(); }
            public FactWriteAnswer RecordStill(StillFact still, MonotonicCut cut, CancellationToken cancellation)
            { return Committed(); }
            public FactWriteAnswer RecordSample(ResourceSample sample, MonotonicCut cut, CancellationToken cancellation)
            { return Committed(); }
            public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
            { return Committed(); }
            public FactWriteAnswer RecordSessionDiagnostics(UnassignedDiagnostics diagnostics, MonotonicCut cut,
                CancellationToken cancellation)
            { return Committed(); }
            public FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut, CancellationToken cancellation)
            { return Committed(); }
            public FactWriteAnswer DefineJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
            { return Committed(); }

            private static FactWriteAnswer Committed()
            { return new FactWriteAnswer(FactWriteStatus.Committed, RecordFault.None, null); }
        }

        //◆ The contract's own honest answers for readings not established; no wake reaches them here.
        private sealed class UnavailableHost : IHostObservation
        {
            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
                CancellationToken cancellation)
            { throw new NotSupportedException("capture never observes processes"); }
            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            { return new MachineSampleResult(ReadingStatus.Unavailable, null); }
            public ClockReading ReadClock() { return null; }
        }

        private sealed class UnreachedOwnedRead : IOwnedProcessRead
        {
            public OwnedMembers ReadMembers(OwnedScope scope)
            { throw new NotSupportedException("no series wake is delivered in this case"); }
        }

        private sealed class UnreachedJpegRules : IJpegFramingRules
        {
            public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
            { throw new NotSupportedException("no frame byte is offered in this case"); }
        }
    }
}
