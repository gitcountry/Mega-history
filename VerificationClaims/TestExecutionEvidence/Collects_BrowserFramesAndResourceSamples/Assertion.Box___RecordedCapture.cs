//◆ Scope: Check frozen capture startup and later-writer cleanup against exact promised frame membership.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Runtime.ExceptionServices;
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Choose frozen bounds and cadence apart from their defaults.
        //◇   Because:    The observed frame request and timer arming distinguish the declared activation from a default
        //◇               or later one.
        //◆ Scope:
        //◆   Covers:     The assembled capture start under the supplied activation.
        //◆   Excludes:   Startup before authorized browser dispatch, which Host and Cooperation own.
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
            CaptureOffer offer = CaptureBox.Create(new CaptureOptions(binding.Root, clock), new RetainingRecord(),
                stream, new ScriptedHost(), new ScriptedOwnedRead(), new UnreachedJpegRules());

            bool retired = false;
            try
            {
                CaptureAnswer started = offer.Control.StartCapture(activation, Cut(), Cut(),
                    CancellationToken.None);
                Assert.True(started != null && started.Standing == CaptureStanding.Started,
                    "StartCapture answered " + (started == null ? "no result"
                        : started.Standing + "/" + started.Fault + ": " + started.Reason));
                StartFramesRequest request = Assert.Single(stream.Started);
                Assert.Same(binding, request.Binding);
                Assert.Equal(400000L, request.Bounds.MaxBytes);
                Assert.Equal(1280, request.Bounds.MaxWidth);
                Assert.Equal(720, request.Bounds.MaxHeight);
                Assert.Equal(TimeSpan.FromMilliseconds(250), request.Bounds.Cadence);
                Assert.Equal(70, request.Bounds.JpegQuality);
                Assert.NotNull(Assert.Single(stream.Sinks));
                Assert.Equal(TimeSpan.FromMilliseconds(1500), Assert.Single(clock.Armed));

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
                //◆ Duty:
                //◆   Actor:      This case.
                //◆   Do:         Retire its sources on failure and preserve the primary assertion.
                if (!retired)
                {
                    try { offer.Control.StopCaptureSources(Observed(89999999L)); } catch { }
                    try { offer.Control.RetireCapture(Terminal(), Observed(89999999L), Cut(), CancellationToken.None); }
                    catch { }
                }
            }
        }

        //◆ Scope:
        //◆   Covers:     The assembled capture and its own resource series over one contained storage failure of a
        //◆               sample append: the real admission protocol, the real series custody, the appended gap and
        //◆               the actual closure.
        //◆   Excludes:   Real counters and disk, which the host observation port owns, and frame capture, which
        //◆               this activation does not request.
        //◆ BoundInference:
        //◆   From:       A healthy first tick, then a second tick whose append throws the declared operational
        //◆               storage exception on every submission the series offered, then retirement.
        //◆   Warrants:   The real protocol answers that offer Owed with no write answer, so the series keeps the
        //◆               interval's custody unknown and discloses it as unknown rather than as a missed interval,
        //◆               while the accepted first reading opens the next CPU interval and the retried value and cut
        //◆               stay the exact originals.
        //◆   LeavesOpen: Whether the late retried append landed before or after the gap was composed; the series
        //◆               never observed an acceptance for it, which is why unknown is what it discloses.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     End the storage failure before retirement.
        //◇   Because:    The case can then reach an actual Retired closure, and the gap it asserts is the series'
        //◇               own disclosure rather than a consequence of a blocked retirement.
        [Fact]
        public void SampleAdmission_DisclosesUnknownCustody_WhenTheRealAppendOfOneTickKeepsFailing()
        {
            var binding = new ExecutionBinding(new StorageRoot("root-recorded-capture-series"),
                "exec-series-" + Guid.NewGuid().ToString("N"), "activation-series");
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current,
                ImmutableArray.Create(new EvidenceObligation(EvidenceSourceKind.ResourceSeries,
                    EvidenceRequirement.Required, null)),
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, 400000L,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 400, 50, 8000, 100000000L, 0L,
                    TimeSpan.FromSeconds(1), 64),
                new VideoSpecification(960, 600, 4, 700000, 300000000L),
                new AdmissionTerms(55, 85, "mega-video", TimeSpan.FromSeconds(30)));
            ActivationSnapshot activation = Activation(binding,
                new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest-series", terms,
                    InvalidSettingsReason.None));
            var scope = new OwnedScope(binding.ExecutionId, OwnedScopeKind.Execution);
            var self = new ProcessRef(4120, Moment(11), scope);
            var clock = new ArmingClock();
            var record = new RetainingRecord();
            var host = new ScriptedHost { Receipt = 500000000L, Reading = Reading(self, 37.5) };
            var own = new ScriptedOwnedRead { Members = new OwnedMembers(self, ImmutableArray<ProcessRef>.Empty) };
            CaptureOffer offer = CaptureBox.Create(new CaptureOptions(binding.Root, clock), record,
                new StartRecordingStream(), host, own, new UnreachedJpegRules());

            Composed(offer.Control, () => record.FailingTick = null, () =>
            {
                Assert.Equal(CaptureStanding.Started,
                    offer.Control.StartCapture(activation, Cut(), Cut(), CancellationToken.None).Standing);
                Assert.Equal(TimeSpan.FromSeconds(1), Assert.Single(clock.Armed));

                clock.Advance(TimeSpan.FromSeconds(1));
                Assert.True(clock.Deliver(), "the series armed no live timer for the first tick");
                ResourceSample healthy = Assert.Single(record.Samples);
                Assert.Equal("tick-1", healthy.TickId);
                //◆ BoundInference:
                //◆   From:       The own row of the accepted sample.
                //◆   Warrants:   The series carried the activation's host participant for the process this port
                //◆               reported as its own, rather than minting an identity.
                Assert.Equal(4120, Assert.Single(healthy.Own).Process.Pid);
                Assert.Equal("runtime-host", Assert.Single(healthy.Own).Process.Role);
                Assert.Null(Assert.Single(host.Requests).Previous);

                record.FailingTick = "tick-2";
                clock.Advance(TimeSpan.FromSeconds(1));
                Assert.True(clock.Deliver(), "the series armed no live timer for the second tick");
                Assert.Equal(2, record.Samples.Count);
                Assert.Equal("tick-2", record.Samples[1].TickId);
                Assert.Equal(1, record.Thrown);
                //◆ BoundInference:
                //◆   From:       The second reading's predecessor.
                //◆   Warrants:   Only the accepted first reading opened the next CPU interval.
                Assert.Same(host.Reading, host.Requests[1].Previous);

                record.FailingTick = null;
                ObservationTime cutoff = Observed(80000000L);
                CaptureAnswer closed = offer.Control.RetireCapture(Terminal(), cutoff, Cut(),
                    CancellationToken.None);
                Assert.True(closed != null && closed.Standing == CaptureStanding.Retired,
                    "RetireCapture answered " + (closed == null ? "no result"
                        : closed.Standing + "/" + closed.Fault + ": " + closed.Reason));

                //◆ BoundInference:
                //◆   From:       The third submission of the second tick.
                //◆   Warrants:   The retry carried the exact original value and its own original cut, with no
                //◆               substitute payload and no fresh budget.
                Assert.Equal(3, record.Samples.Count);
                Assert.Same(record.Samples[1], record.Samples[2]);
                Assert.Equal(record.SampleCuts[1].EntryTimestamp, record.SampleCuts[2].EntryTimestamp);
                Assert.Equal(record.SampleCuts[1].Bound, record.SampleCuts[2].Bound);

                GapFact gap = Assert.Single(record.Gaps);
                Assert.Equal(GapKind.Unknown, gap.Kind);
                Assert.Contains("samples of unknown custody 1", gap.Reason);
                Assert.DoesNotContain("missed intervals", gap.Reason);
                Assert.Equal("resource-gap-" + binding.ExecutionId, gap.Identity);
                Assert.Equal(EvidenceSourceKind.ResourceSeries, gap.Origin);
                Assert.NotNull(gap.Extent.From);
                CaptureClosure closure = Assert.Single(record.Closures);
                Assert.Equal<string>(new string[] { gap.Identity }, closure.GapIds);
                Assert.Equal(1, clock.Disposals);
            });
        }

        //◆ Duty:
        //◆   Actor:      A case that composed real capture sources.
        //◆   Do:         Prepare cleanup, ask for the source stop and the retirement on every exit, observe the
        //◆               actual retirement answer, and report a thrown stage or a non-Retired answer together with
        //◆               any primary failure. Attempt and report the second stage even when the first one failed.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Report both failures from here rather than asserting the retirement in a finally block.
        //◇   Because:    A finally assertion replaces the primary failure with its own, and an empty catch hides a
        //◇               thrown or Owed retirement of real sources exactly on the path this cleanup exists for.
        //◇               These ports are controlled, so an unobserved answer here is lost evidence, not noise.
        private static void Composed(ICaptureControl control, Action beforeCleanup, Action body)
        {
            Exception primary = null;
            try { body(); }
            catch (Exception failure) { primary = failure; }
            var failures = new List<string>();
            try { beforeCleanup(); }
            catch (Exception failure) { failures.Add("preparing the cleanup failed: " + failure.Message); }
            try { control.StopCaptureSources(Observed(89999999L)); }
            catch (Exception failure) { failures.Add("stopping the sources failed: " + failure.Message); }
            try
            {
                CaptureAnswer closed = control.RetireCapture(Terminal(), Observed(89999999L), Cut(),
                    CancellationToken.None);
                if (closed == null || closed.Standing != CaptureStanding.Retired)
                    failures.Add("the capture answered " + (closed == null ? "no retirement result"
                        : closed.Standing + "/" + closed.Fault + ": " + closed.Reason));
            }
            catch (Exception failure) { failures.Add("retiring the capture failed: " + failure.Message); }
            if (failures.Count > 0)
            {
                var unconfirmed = new InvalidOperationException(
                    "Owned capture cleanup was not confirmed: " + string.Join("; ", failures));
                if (primary != null)
                    throw new AggregateException("the case failed and its cleanup was not confirmed", primary,
                        unconfirmed);
                throw unconfirmed;
            }
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Rethrow through ExceptionDispatchInfo.
            //◇   Because:    The runner keeps the primary failure's original stack.
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        //◆ Scope:        One machine reading whose own row is this execution's own process, with independently
        //◆               chosen nonzero values so a normalized or derived quantity fails the case.
        private static MachineSample Reading(ProcessRef self, double cpuPercent)
        {
            var own = ImmutableArray.Create(new OwnProcessSample(self,
                new Measured<double>(Disposition.Observed, 12.5),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromMilliseconds(2345)),
                new Measured<long>(Disposition.Observed, 734003200L),
                new Measured<long>(Disposition.Observed, 51200L),
                new Measured<long>(Disposition.Unavailable, -7L)));
            return new MachineSample(new Measured<double>(Disposition.Observed, cpuPercent),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromMilliseconds(8750)),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromMilliseconds(32000)),
                new Measured<long>(Disposition.Observed, 6442450944L),
                new Measured<long>(Disposition.Observed, 2147483648L),
                new Measured<long>(Disposition.Unavailable, -1L), own, Observed(200000L));
        }

        //◆ BoundInference:
        //◆   From:       The unknown and exact promised membership cases.
        //◆   Warrants:   Unknown membership refuses removal. The supplied set keeps its named frame, removes the
        //◆               unpromised frame, and keeps unrelated files and the execution folder.
        //◆   LeavesOpen: Byte equality, live protection or prior native retirement. The later writer owns prior
        //◆               retirement.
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

            //◆ Duty:
            //◆   Actor:      This case.
            //◆   Do:         Retain its owned files on assertion failure.
            Directory.Delete(owned, true);
        }

        [Fact]
        public void RemoveUnpromisedFrames_RefusesTheSameExecutionNameFromAnotherStorageRoot()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mega-recorded-capture", Guid.NewGuid().ToString("N"));
            var root = new StorageRoot(Path.Combine(owned, "owned"));
            var otherRoot = new StorageRoot(Path.Combine(owned, "foreign"));
            const string executionId = "exec-shared-name";
            string ownedFrames = Path.Combine(root.Identity, executionId, "frames");
            string foreignFrames = Path.Combine(otherRoot.Identity, executionId, "frames");
            Directory.CreateDirectory(ownedFrames);
            Directory.CreateDirectory(foreignFrames);
            string ownedFrame = Path.Combine(ownedFrames, "frame-000000000001.jpg");
            string foreignFrame = Path.Combine(foreignFrames, "frame-000000000001.jpg");
            File.WriteAllBytes(ownedFrame, new byte[] { 1 });
            File.WriteAllBytes(foreignFrame, new byte[] { 2 });

            ActivationSnapshot foreign = Activation(new ExecutionBinding(otherRoot, executionId, "activation-cleanup"),
                new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null,
                    InvalidSettingsReason.None));
            ITemporaryFrameCleanup cleanup = CaptureBox.CreateCleanup(new CaptureOptions(root, TimeProvider.System));
            CaptureAnswer swept = cleanup.RemoveUnpromisedFrames(foreign, ImmutableArray<FrameReference>.Empty,
                Cut(), CancellationToken.None);

            Assert.True(File.Exists(foreignFrame), foreignFrame);
            Assert.True(File.Exists(ownedFrame), ownedFrame);
            Assert.Equal(CaptureStanding.Refused, swept.Standing);
            Assert.Equal(RecordFault.ForeignBinding, swept.Fault);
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

        //◆ Scope:        System time with a case-controlled offset, the recorded arming requests, and one armed
        //◆               callback a case may deliver deliberately.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Move this clock and deliver the wake from the case instead of waiting for a due time.
        //◇   Because:    The activity's own cadence arithmetic decides which tick is due, so a case establishes the
        //◇               elapsed time and then delivers. No sleep and no real timer is involved, and a case that
        //◇               asks for no delivery receives none.
        private sealed class ArmingClock : TimeProvider
        {
            internal readonly List<TimeSpan> Armed = new List<TimeSpan>();
            private readonly object _gate = new object();
            private long _offset;
            private DeliverableTimer _timer;

            public override long GetTimestamp()
            {
                lock (_gate) { return base.GetTimestamp() + _offset; }
            }

            //◆ Duty:
            //◆   Actor:      The case.
            //◆   Do:         Advance this clock before each delivery so the activity sees that interval as elapsed.
            internal void Advance(TimeSpan span)
            {
                long units = (long)(span.Ticks * (TimestampFrequency / (double)TimeSpan.TicksPerSecond));
                lock (_gate) { _offset += units; }
            }

            //◆ BoundInference:
            //◆   From:       A true delivery.
            //◆   Warrants:   The callback the activity armed ran to completion on this thread. False means no live
            //◆               armed timer stood, so nothing was invoked.
            internal bool Deliver()
            {
                DeliverableTimer armed;
                lock (_gate) { armed = _timer; }
                return armed != null && armed.Fire();
            }

            internal int Disposals
            {
                get { lock (_gate) { return _timer == null ? 0 : _timer.Disposals; } }
            }

            public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime,
                TimeSpan period)
            {
                var armed = new DeliverableTimer(callback, state);
                lock (_gate)
                {
                    Armed.Add(dueTime);
                    _timer = armed;
                }
                return armed;
            }
        }

        //◆ Scope:        One armed callback that runs only when a case delivers it and never after disposal.
        private sealed class DeliverableTimer : ITimer
        {
            private readonly TimerCallback _callback;
            private readonly object _state;
            private readonly object _gate = new object();
            private bool _disposed;
            private int _disposals;

            internal DeliverableTimer(TimerCallback callback, object state)
            {
                _callback = callback;
                _state = state;
            }

            internal int Disposals { get { lock (_gate) { return _disposals; } } }

            internal bool Fire()
            {
                lock (_gate) { if (_disposed) return false; }
                _callback(_state);
                return true;
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                lock (_gate) { return !_disposed; }
            }

            public void Dispose()
            {
                lock (_gate)
                {
                    _disposed = true;
                    _disposals++;
                }
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return default(ValueTask);
            }
        }

        //◆ Scope:
        //◆   Covers:     Record the frame start request and sink, and answer retirement with no observed loss.
        //◆   Excludes:   Actual frame delivery.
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

            public bool TryReadFirstFrameActivity(ExecutionBinding binding, out ObservationTime first)
            { first = null; return false; }

            public FrameAdmissionSnapshot ReadAdmission(ExecutionBinding binding) { return new FrameAdmissionSnapshot(0L, false); }

            public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
            {
                return new FrameRetireAnswer(FrameRetireStatus.Retired, 0L, 0L, FrameOwedStage.None,
                    ImmutableArray<FrameLoss>.Empty);
            }
        }

        //◆ Scope:
        //◆   Covers:     Retain every submitted value and its cut, answer committed, and fail one named sample row
        //◆               with the declared operational storage exception when a case asks.
        //◆   Excludes:   Any admission answer: the capture protocol decides what a contained storage failure means.
        private sealed class RetainingRecord : IRecordCapture
        {
            internal readonly List<ResourceSample> Samples = new List<ResourceSample>();
            internal readonly List<MonotonicCut> SampleCuts = new List<MonotonicCut>();
            internal readonly List<GapFact> Gaps = new List<GapFact>();
            internal readonly List<CaptureClosure> Closures = new List<CaptureClosure>();

            //◆ Duty:
            //◆   When:       A case names a tick identity here.
            //◆   Actor:      This port.
            //◆   Do:         Retain the submission, then throw the declared operational storage exception for that
            //◆               row only, as a real storage failure of one append does.
            internal string FailingTick { get; set; }

            internal int Thrown { get; private set; }

            public FactWriteAnswer RecordWindow(WindowFact window, MonotonicCut cut, CancellationToken cancellation)
            { return Committed(); }
            public FactWriteAnswer RecordStill(StillFact still, MonotonicCut cut, CancellationToken cancellation)
            { return Committed(); }

            public FactWriteAnswer RecordSample(ResourceSample sample, MonotonicCut cut,
                CancellationToken cancellation)
            {
                Samples.Add(sample);
                SampleCuts.Add(cut);
                if (sample != null && sample.TickId == FailingTick)
                {
                    Thrown++;
                    throw new IOException("this case's storage failure at the sample append of " + sample.TickId);
                }
                return Committed();
            }

            public bool IsEvidenceEndUnestablished() { return false; }

            public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
            {
                Gaps.Add(gap);
                return Committed();
            }

            public FactWriteAnswer RecordSessionDiagnostics(UnassignedDiagnostics diagnostics, MonotonicCut cut,
                CancellationToken cancellation)
            { return Committed(); }

            public FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut,
                CancellationToken cancellation)
            {
                Closures.Add(closure);
                return Committed();
            }

            private static FactWriteAnswer Committed()
            { return new FactWriteAnswer(FactWriteStatus.Committed, RecordFault.None, null); }
        }

        //◆ Scope:
        //◆   Covers:     One scripted machine reading and clock observation, with the requests this port received.
        //◆   Excludes:   Real counters, disk and process identity, and any process-lifecycle observation.
        private sealed class ScriptedHost : IHostObservation
        {
            internal readonly List<MachineSampleRequest> Requests = new List<MachineSampleRequest>();
            internal MachineSample Reading { get; set; }
            internal long Receipt { get; set; }

            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
                CancellationToken cancellation)
            { throw new NotSupportedException("capture never observes processes"); }

            //◆ BoundInference:
            //◆   From:       An unset reading.
            //◆   Warrants:   The port answers unavailable, as it did before any case scripted one.
            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            {
                Requests.Add(request);
                MachineSample reading = Reading;
                return reading == null
                    ? new MachineSampleResult(ReadingStatus.Unavailable, null)
                    : new MachineSampleResult(ReadingStatus.Found, reading);
            }

            public ClockReading ReadClock()
            {
                if (Receipt == 0L) return null;
                Receipt += 1000L;
                return new ClockReading(Receipt, Observed(Receipt));
            }
        }

        //◆ BoundInference:
        //◆   From:       Unset membership.
        //◆   Warrants:   No case delivered a series wake, so this port is unreached and says so.
        private sealed class ScriptedOwnedRead : IOwnedProcessRead
        {
            internal OwnedMembers Members { get; set; }

            public OwnedMembers ReadMembers(OwnedScope scope)
            {
                if (Members == null) throw new NotSupportedException("no series wake is delivered in this case");
                return Members;
            }
        }

        private sealed class UnreachedJpegRules : IJpegFramingRules
        {
            public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
            { throw new NotSupportedException("no frame byte is offered in this case"); }
        }
    }
}
