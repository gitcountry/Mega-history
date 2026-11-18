//◆ Scope: Owns the real browser, capture and video fixtures over one bound record.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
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

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Covers:     Pinned Chrome, real ingress and retention, Capture, Record, native video and qualification,
    //◆               and a later writer. A wrapper holds one real frame delivery.
    //◆   Excludes:   Durable authorization and measured encoder capacity. The fixture scripts both inputs.
    internal sealed class CapturedFootageParticipants : IDisposable, IHostObservation
    {
        //◆ Precondition: Verify the local Chrome image by SHA-256 before composing any owner.
        private const string ChromeImage = @"C:\MegaTools\ms-playwright\chromium-1228\chrome-win64\chrome.exe";
        private const string ChromeSha256 =
            "b798f9e53a98d29eb7f36f8c409f905d3184780a04d2bcb56989067194784bd1";
        private const int Width = 800;
        private const int Height = 600;
        internal const string ProfileDigest = "policy-digest-captured-footage";

        private readonly ReadSelectionRecordCourse _course;
        private readonly string _profiles;
        private readonly string _exclusion;
        private readonly IHostObservation _realHost;
        private readonly EvidenceVideosOffer _videos;
        private readonly EvidenceBytesOffer _bytes;
        private readonly WorkerObligationsOffer _worker;
        private ActivationSnapshot _activation;
        private LifecycleFact _normalEnd;
        private TerminalProposal _normalProposal;
        private MonotonicCut? _endingCut;
        private TerminalSnapshot _captureEnding;
        private ObservationTime _captureCutoff;
        private bool _captureRegistered;
        private bool _disposed;

        private CapturedFootageParticipants(ReadSelectionRecordCourse course, string profiles,
            string exclusion, OwnedProcessesOffer owned, IHostObservation realHost, BrowserSessionsOffer browser)
        {
            _course = course;
            _profiles = profiles;
            _exclusion = exclusion;
            _realHost = realHost;
            Owned = owned;
            Browser = browser;
            Scope = new OwnedScope("scope-" + course.Binding.ExecutionId, OwnedScopeKind.Execution);
            Stream = new HeldDeliveryFrameStream(browser.Frames);
            Records = course.Records();
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Declare only the encoder admission capacity.
            //◇   Because:    Host load would make admission variable. Framing and qualification still use the
            //◇               production rule.
            EncoderScratchRoot = course.RootPath;
            _videos = EvidenceVideosBox.Create(new EvidenceVideosOptions(course.Root, EncoderScratchRoot,
                exclusion, course.Clock), this, EvidenceBytesBox.CreateJpegRules());
            _bytes = EvidenceBytesBox.Create(new EvidenceBytesOptions(course.RootPath, course.Clock),
                EvidenceBytesBox.CreateJpegRules());
            var worker = new WorkerOptions(course.Root, _exclusion, 16, course.PublicationRoot, course.Clock);
            _worker = ExecutionObligationsBox.CreateWorker(worker, Records.Courses, Records.Read, Records.Outcome,
                CaptureBox.CreateWindowUnion(), CaptureBox.CreateCleanup(CaptureOptions()), _videos.Processing,
                _videos.Retirement, _bytes.Qualification, _bytes.Retirement, ReviewReadsBox.CreateCompleteness(),
                owned.Read, realHost);
            Capture = CaptureBox.Create(CaptureOptions(), Records.Capture, Stream, realHost, owned.Read,
                EvidenceBytesBox.CreateJpegRules());
        }

        internal string EncoderScratchRoot { get; }

        internal OwnedProcessesOffer Owned { get; }
        internal BrowserSessionsOffer Browser { get; }
        internal OwnedScope Scope { get; }
        internal ExecutionFactsOffer Records { get; }
        internal CaptureOffer Capture { get; }
        internal IRecovery Recovery { get { return _worker.Recovery; } }

        internal HeldDeliveryFrameStream Stream { get; }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a self-repainting data page.
        //◇   Because:    Native screencast traffic continues while a delivery is held.
        internal static string ChangingPage()
        {
            const string html = "<style>@keyframes m{from{transform:translateX(0)}to{transform:translateX(600px)}}"
                + "#b{width:120px;height:120px;background:#c33;animation:m 1s linear infinite alternate}</style>"
                + "<body style='margin:0;background:#eee'><div id='b'></div></body>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        internal static CapturedFootageParticipants Compose(ReadSelectionRecordCourse course)
        {
            string actual = ImageSha256();
            if (actual != ChromeSha256)
                throw new InvalidOperationException("the pinned Chrome image's SHA-256 is " + actual);
            string profiles = Path.Combine(course.OwnedRoot, "profiles");
            string exclusion = Path.Combine(course.OwnedRoot, "exclusion");
            Directory.CreateDirectory(profiles);
            Directory.CreateDirectory(exclusion);
            OwnedProcessesOffer owned = OwnedProcessesBox.Create(
                new OwnedProcessesOptions(course.Clock, null));
            //◆ Invariant:    Browser, Capture resource sampling and the later writer share the real host observation.
            IHostObservation realHost = HostMachineBox.Create(
                new HostMachineOptions(course.Clock, Guid.NewGuid()));
            BrowserSessionsOffer browser = BrowserSessionsBox.Create(
                new BrowserSessionsOptions(new BrowserLaunchTerms(ChromeImage, profiles, Width, Height),
                    course.Clock), owned.Control, realHost, new IssuingAuthorization());
            return new CapturedFootageParticipants(course, profiles, exclusion, owned, realHost, browser);
        }

        //◆ BoundInference:
        //◆   From:       A reading of the same host clock used to stamp frames.
        //◆   Warrants:   A comparable coordinate for the retained window and loss extent. An unestablished read fails
        //◆               setup.
        internal ObservationTime Now()
        {
            ClockReading reading = _realHost.ReadClock();
            if (reading == null || reading.Observed == null)
                throw new InvalidOperationException("the real host clock established no observation");
            return reading.Observed;
        }

        internal CaptureAnswer StartCapture(ActivationSnapshot activation, MonotonicCut startCut,
            MonotonicCut executionCut, CancellationToken cancellation)
        {
            if (_captureRegistered) throw new InvalidOperationException("this capture was already started");
            _activation = activation;
            _captureCutoff = Now();
            _course.OwnCapture(Capture.Control, null, _captureCutoff);
            _captureRegistered = true;
            return Capture.Control.StartCapture(activation, startCut, executionCut, cancellation);
        }

        internal ObservationTime CaptureCutoff { get { return _captureCutoff; } }

        //◆ Scope: The driver stops its direct Capture course through the real ordinary Record/Outcome ending.
        //◆ Invariant: This course admits no automation Commands; browser and Capture inputs are controlled directly.
        //◆            Evidence loss cannot supply an automation-failure summary. Freeze the real stop observation and
        //◆            proposal once, and accept only Record's durable terminal answer, including on a cleanup retry.
        internal TerminalSnapshot EndNormally()
        {
            if (_captureEnding != null) return _captureEnding;
            if (_normalEnd == null)
            {
                ObservationTime observed = Now();
                _normalEnd = new LifecycleFact("captured-footage-normal-end", LifecycleFactKind.NormalEnd,
                    BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None,
                    TerminalDeliveryStanding.None, null, null, null, observed, null, null,
                    OwnClosureScope.None, null, null, 1L);
                _normalProposal = Records.Outcome.Propose(new OutcomeFacts(
                    new CommandOutcomeSummary(0, false, 0), null, null, null, 0L,
                    _activation.Settings.SoftFailureMaximum), null, _normalEnd).Terminal;
                _endingCut = Cut(TimeSpan.FromSeconds(60));
                _captureCutoff = observed;
            }
            FactWriteAnswer accepted = Records.Commands.RecordLifecycle(_normalEnd, _normalProposal,
                _endingCut.Value, CancellationToken.None);
            if (accepted == null || (accepted.Status != FactWriteStatus.Committed
                    && accepted.Status != FactWriteStatus.Existing) || accepted.Terminal == null)
                throw new InvalidOperationException("ordinary ending did not establish an accepted terminal: "
                    + (accepted == null ? "no answer" : accepted.Status + "/" + accepted.Fault));
            _course.CompleteCaptureOwnership(Capture.Control, accepted.Terminal, _captureCutoff);
            _captureEnding = accepted.Terminal;
            return _captureEnding;
        }

        //◆ Duty:
        //◆   When:       After composition or a body failure.
        //◆   Actor:      This fixture
        //◆   Do:         Attempt every owned retirement, retaining body and cleanup failures. Leave the case’s record
        //◆               root to its owner.
        internal static void Run(ReadSelectionRecordCourse course, Action<CapturedFootageParticipants> body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            CapturedFootageParticipants participants = Compose(course);
            Exception primary = null;
            try { body(participants); }
            catch (Exception failure) { primary = failure; }
            Exception cleanup = null;
            try { participants.Dispose(); }
            catch (Exception failure) { cleanup = failure; }
            if (primary != null && cleanup != null)
                throw new AggregateException("the captured-footage body failed and its owners were not all "
                    + "retired", primary, cleanup);
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
            if (cleanup != null) throw cleanup;
        }

        internal CaptureOptions CaptureOptions()
        {
            return new CaptureOptions(_course.Root, _course.Clock);
        }

        internal EffectAttempt Attempt(string attemptId, long sequence)
        {
            return new EffectAttempt(new CommandReference(_course.Binding.ExecutionId, "adm-" + attemptId,
                sequence), attemptId, EffectReason.First, null);
        }

        //◆ Invariant:    The frozen blocking-failure video and resource promises govern the same execution.
        internal ActivationSnapshot Activation()
        {
            ImmutableArray<EvidenceObligation> obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure));
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current, obligations, CaptureTerms(),
                new VideoSpecification(Width, Height, 4, 1200000, 805306368L),
                new AdmissionTerms(90, 95, "mega-encoder-captured-footage", TimeSpan.FromSeconds(60)));
            return new ActivationSnapshot(_course.Binding, "invocation-captured-footage-1",
                new ExternalReferences("run-captured-footage-1", "SuiteCoop.CapturedFootage", "attempt-1"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, false),
                new FrozenPolicyResolution(FrozenPolicyKind.Resolved, ProfileDigest, terms,
                    InvalidSettingsReason.None),
                new DeadlineCoordinates(880000000L, "mega-clock-captured-footage", TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(4120, Moment(8), "runtime-host"),
                new ParticipantIdentity(915, Moment(8), "runner"),
                _course.Observed(12000000L), 1L, "meaning-captured-footage");
        }

        //◆ Invariant:    Uses production frame cadence and the frozen frame bound.
        internal CaptureTerms CaptureTerms()
        {
            return new CaptureTerms(TimeSpan.FromMilliseconds(200), Width, Height, 60, 4194304L,
                TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368L, 0L,
                TimeSpan.FromSeconds(5), 64);
        }

        internal string ExecutionPath(string relativePath)
        {
            return Path.Combine(_course.RootPath, _course.Binding.ExecutionId.ToLowerInvariant(), relativePath);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            var failures = new List<Exception>();
            Attempt(failures, "held delivery release", Stream.Release);
            if (_captureRegistered)
            {
                Attempt(failures, "ordinary ending", () => EndNormally());
                Attempt(failures, "capture stop", () => Capture.Control.StopCaptureSources(_captureCutoff));
            }
            Attempt(failures, "capture retirement", () =>
            {
                CaptureAnswer retired = Capture.Control.RetireCapture(_captureEnding, _captureCutoff,
                    Cut(TimeSpan.FromSeconds(60)), CancellationToken.None);
                if (retired == null || retired.Standing != CaptureStanding.Retired)
                    throw new InvalidOperationException("Capture retirement remains unconfirmed: "
                        + (retired == null ? "no answer" : retired.Standing + "/" + retired.Fault)
                        + "; Record is retained while its producer is unjoined");
            });
            Attempt(failures, "browser retirement", () =>
            {
                BrowserRetireAnswer retired = null;
                DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
                do
                {
                    retired = Browser.Sessions.RetireBrowser(new RetireBrowserRequest(_course.Binding, Scope,
                        Cut(TimeSpan.FromSeconds(5))), CancellationToken.None);
                }
                while ((retired == null || retired.Status != BrowserRetireStatus.Retired)
                    && DateTime.UtcNow < deadline);
                if (retired == null || retired.Status != BrowserRetireStatus.Retired)
                    throw new InvalidOperationException("browser retirement answered "
                        + (retired == null ? "nothing" : retired.Status.ToString()));
            });
            Attempt(failures, "frame retirement", () =>
            {
                ClockReading reading = _realHost.ReadClock();
                if (reading == null || reading.Observed == null)
                    throw new InvalidOperationException("the frame cutoff was not observed");
                FrameRetireAnswer retired = null;
                DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
                do
                {
                    retired = Stream.RetireFrames(new RetireFramesRequest(_course.Binding, reading.Observed));
                    if (retired != null && retired.Status == FrameRetireStatus.Retired) break;
                    Thread.Sleep(50);
                }
                while (DateTime.UtcNow < deadline);
                if (retired == null || retired.Status != FrameRetireStatus.Retired)
                    throw new InvalidOperationException("frame retirement answered "
                        + (retired == null ? "nothing" : retired.Status.ToString()));
            });
            if (_videos != null) Attempt(failures, "video retirement", () =>
            {
                VideoRetirement retired = _videos.Retirement.Retire(Cut(TimeSpan.FromSeconds(60)),
                    CancellationToken.None);
                if (retired == null || retired.Status != VideoRetirementStatus.Retired)
                    throw new InvalidOperationException("the native video owner answered "
                        + (retired == null ? "nothing" : retired.Status.ToString()) + " and still holds");
            });
            if (_bytes != null) Attempt(failures, "qualification retirement", () =>
            {
                QualificationRetirement retired = _bytes.Retirement.Retire(Cut(TimeSpan.FromSeconds(60)),
                    CancellationToken.None);
                if (retired != QualificationRetirement.Retired)
                    throw new InvalidOperationException("qualification retirement answered " + retired);
            });
            Attempt(failures, "recovery retirement", () =>
            {
                ReconcileAnswer retired = _worker.Recovery.Retire(Cut(TimeSpan.FromSeconds(60)),
                    CancellationToken.None);
                if (retired == null || retired.NativeCustodyOwed)
                    throw new InvalidOperationException("recovery retirement left native custody owed: "
                        + (retired == null ? "no answer" : retired.Reason));
            });
            Attempt(failures, "dispatch retirement", () =>
            {
                _worker.DispatchRetirement.Retire(Cut(TimeSpan.FromSeconds(60)), CancellationToken.None);
            });
            Attempt(failures, "acquisition retirement", () =>
            {
                AcquisitionRetirementStatus retired = Owned.Retirement.Retire(Cut(TimeSpan.FromSeconds(60)),
                    CancellationToken.None);
                if (retired != AcquisitionRetirementStatus.Retired)
                    throw new InvalidOperationException("owned-process acquisition retirement answered "
                        + retired);
            });
            if (failures.Count != 0)
                throw new AggregateException("the captured-footage owners were not all retired", failures);
        }

        internal MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(_course.Clock.GetTimestamp(), bound);
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            var sample = new MachineSample(new Measured<double>(Disposition.Observed, 7.0),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(10)),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(40)),
                new Measured<long>(Disposition.Observed, 4294967296L),
                new Measured<long>(Disposition.Observed, 2147483648L),
                new Measured<long>(Disposition.Observed, 8589934592L),
                ImmutableArray<OwnProcessSample>.Empty, _course.Observed(0L));
            return new MachineSampleResult(ReadingStatus.Found, sample);
        }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
            CancellationToken cancellation)
        {
            return _realHost.ObserveProcesses(request, cancellation);
        }

        public ClockReading ReadClock() { return _realHost.ReadClock(); }

        private static void Attempt(List<Exception> failures, string stage, Action cleanup)
        {
            try { cleanup(); }
            catch (Exception failure) { failures.Add(new InvalidOperationException(stage, failure)); }
        }

        private static DateTimeOffset Moment(int hour)
        {
            return new DateTimeOffset(2026, 11, 6, hour, 30, 0, 0, TimeSpan.Zero);
        }

        private static string ImageSha256()
        {
            using (var sha = new SHA256Managed())
            using (FileStream image = File.OpenRead(ChromeImage))
            {
                var text = new StringBuilder(64);
                foreach (byte unit in sha.ComputeHash(image)) text.Append(unit.ToString("x2"));
                return text.ToString();
            }
        }
    }

    //◆ Scope:        Interposes one real frame delivery without altering frame content or forwarded answers.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Hold a real offer to induce loss.
    //◇   Because:    Read the loss from the producer. Hold duration alone does not establish it.
    internal sealed class HeldDeliveryFrameStream : IFrameStreamControl
    {
        private readonly IFrameStreamControl _real;
        private readonly ManualResetEventSlim _held = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim(false);
        private int _armed;
        private int _taken;
        private long _forwarded;

        internal HeldDeliveryFrameStream(IFrameStreamControl real)
        {
            if (real == null) throw new ArgumentNullException(nameof(real));
            _real = real;
        }

        internal ObservationTime HeldAt { get; private set; }

        internal long Forwarded { get { return Interlocked.Read(ref _forwarded); } }

        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink,
            CancellationToken cancellation)
        {
            return _real.StartFrames(request, new HoldingSink(this, sink), cancellation);
        }

        public bool TryReadFirstFrameActivity(ExecutionBinding binding, out ObservationTime first)
        { return _real.TryReadFirstFrameActivity(binding, out first); }

        public long ReadAdmitted(ExecutionBinding binding) { return _real.ReadAdmitted(binding); }

        internal FrameRetireAnswer Retirement { get; private set; }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            FrameRetireAnswer answer = _real.RetireFrames(request);
            Retirement = answer;
            return answer;
        }

        //◆ Invariant:    Once armed, the next real offer is the only one held.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Arm the hold after the window is protected.
        //◇   Because:    The case can then compare the producer loss with that window.
        internal void ArmHold() { Interlocked.Exchange(ref _armed, 1); }

        //◆ BoundInference:
        //◆   From:       Hold confirmation.
        //◆   Warrants:   An actual delivery is blocked.
        internal bool AwaitHeldDelivery(TimeSpan bound) { return _held.Wait(bound); }

        //◆ Duty:
        //◆   Actor:      The fixture
        //◆   Do:         Release the held delivery on every cleanup path. Repeated release is safe.
        internal void Release() { _release.Set(); }

        private sealed class HoldingSink : IFrameSink
        {
            private readonly HeldDeliveryFrameStream _owner;
            private readonly IFrameSink _sink;

            internal HoldingSink(HeldDeliveryFrameStream owner, IFrameSink sink)
            {
                _owner = owner;
                _sink = sink;
            }

            public SinkAnswer Offer(FrameOffer offer)
            {
                if (Volatile.Read(ref _owner._armed) == 1
                    && Interlocked.CompareExchange(ref _owner._taken, 1, 0) == 0)
                {
                    _owner.HeldAt = offer.Source;
                    _owner._held.Set();
                    _owner._release.Wait();
                }
                SinkAnswer answer = _sink.Offer(offer);
                Interlocked.Increment(ref _owner._forwarded);
                return answer;
            }
        }
    }
}
