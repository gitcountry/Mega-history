//◆ Owns the real Browser, Capture, native video and later-writer owners over one record course's own binding.
//◆ Best-known arts: real-owner composition; owner-confirmed release; interposition without substitution.
//◇ Minimal sufficiency: one owned profile root beside the course's root; no runner child and no scheduler.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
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
    //◆ What is REAL here: the pinned Chrome image and its screencast delivery, the frame ingress queue and its
    //◆  own loss accounting, Capture and its temporary pool, the durable v4 Record, the native encode, its
    //◆  qualification, the later-writer recovery with its no-replace publication and its input reclamation, and
    //◆  the public review. Every one is composed through its own public box factory over the course's own root
    //◆  and binding, so one execution identity runs the whole slice.
    //◆ What this owner DECLARES instead of measuring, for the ENCODER'S capacity port only: one healthy machine
    //◆  reading. A first observation of the real sampler can establish no CPU share at all, so a single-pass
    //◆  encode cannot admit through it without a timed wait. The admission DECISION and the encoder exclusion
    //◆  acting on that reading are the real ones, and nothing here claims real resource admission was proved.
    //◆  Capture's own resource series and the later writer both receive the REAL host observation instead.
    //◆ Lifetime: every native owner is retired from construction onwards. Run attempts the browser, frame,
    //◆  acquisition, video, qualification, recovery and dispatch retirements on every path including a failed
    //◆  body, retains each failure beside the body's, and deletes nothing the course owns.
    internal sealed class CapturedFootageParticipants : IDisposable, IHostObservation
    {
        //◆ The one pinned local proof image, verified by its own SHA-256 before anything is composed; never a
        //◆  system Chrome, a substitute or a download.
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
            //◆ The capacity port is this owner's own declared reading, for the reason stated above; the framing
            //◆  rule and both containment roots are the real ones.
            //◆ The encoder's attempt-scratch SCOPE is this record's own root namespace, which is what the
            //◆  shipping composition supplies and why: WorkFiles names every attempt locator under
            //◆  <root>/<execution>, and the encoder refuses a job whose locator is not under the scope it was
            //◆  given. A separate folder here is not a smaller scope, it is a disjoint one, so no recovery-named
            //◆  attempt could ever be encodable. The qualifier's allowed candidate root is that same root, for
            //◆  the same reason. This composition supplies only roots, and creates and reserves nothing.
            EncoderScratchRoot = course.RootPath;
            _videos = EvidenceVideosBox.Create(new EvidenceVideosOptions(course.Root, EncoderScratchRoot,
                exclusion, course.Clock), this, EvidenceBytesBox.CreateJpegRules());
            _bytes = EvidenceBytesBox.Create(new EvidenceBytesOptions(course.RootPath, course.Clock),
                EvidenceBytesBox.CreateJpegRules());
            var worker = new WorkerOptions(course.Root, _exclusion, TimeSpan.FromSeconds(30), 16,
                TimeSpan.FromSeconds(1), course.PublicationRoot, course.Clock);
            //◆ The later writer receives the real encode, the real qualification, the real shared window union,
            //◆  the real selective input reclamation, this assessor's own real completeness and the real host
            //◆  observation. Nothing on this path is controlled.
            _worker = ExecutionObligationsBox.CreateWorker(worker, Records.Courses, Records.Read, Records.Outcome,
                CaptureBox.CreateWindowUnion(), CaptureBox.CreateCleanup(CaptureOptions()), _videos.Processing,
                _videos.Retirement, _bytes.Qualification, _bytes.Retirement, ReviewReadsBox.CreateCompleteness(),
                owned.Read, realHost);
            Capture = CaptureBox.Create(CaptureOptions(), Records.Capture, Stream, realHost, owned.Read,
                EvidenceBytesBox.CreateJpegRules());
        }

        //◆ The exact scope the encoder was composed with, so a case can witness that a recovery-named attempt
        //◆  could be in scope at all rather than discover an out-of-scope refusal as a status.
        internal string EncoderScratchRoot { get; }

        internal OwnedProcessesOffer Owned { get; }
        internal BrowserSessionsOffer Browser { get; }
        internal OwnedScope Scope { get; }
        internal ExecutionFactsOffer Records { get; }
        internal CaptureOffer Capture { get; }
        internal IRecovery Recovery { get { return _worker.Recovery; } }

        //◆ The interposed stream: the real delivery, with exactly one real offer held before it is forwarded.
        internal HeldDeliveryFrameStream Stream { get; }

        //◆ A page this process serves to itself as a data document and which repaints on its own, so the real
        //◆  screencast keeps producing frames while one delivery is held. No listener, server or asset is used.
        internal static string ChangingPage()
        {
            const string html = "<style>@keyframes m{from{transform:translateX(0)}to{transform:translateX(600px)}}"
                + "#b{width:120px;height:120px;background:#c33;animation:m 1s linear infinite alternate}</style>"
                + "<body style='margin:0;background:#eee'><div id='b'></div></body>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ Composes every real owner over this course's own root and binding, after the image pin is verified.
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
            //◆ ONE real host observation serves the browser, Capture's own resource series and the later writer.
            //◆  The provider stamps every delivered frame from this same clock reading, so the frames, the
            //◆  capture boundaries taken through Now() and the window bounds all carry one clock domain -- which
            //◆  is what lets the real pool select a real frame into a real window at all.
            IHostObservation realHost = HostMachineBox.Create(
                new HostMachineOptions(course.Clock, Guid.NewGuid()));
            BrowserSessionsOffer browser = BrowserSessionsBox.Create(
                new BrowserSessionsOptions(new BrowserLaunchTerms(ChromeImage, profiles, Width, Height),
                    course.Clock), owned.Control, realHost, new IssuingAuthorization());
            return new CapturedFootageParticipants(course, profiles, exclusion, owned, realHost, browser);
        }

        //◆ One real reading of the host clock the provider itself stamps frames from; a reading that establishes
        //◆  no observation is an arrangement failure rather than an invented coordinate.
        internal ObservationTime Now()
        {
            ClockReading reading = _realHost.ReadClock();
            if (reading == null || reading.Observed == null)
                throw new InvalidOperationException("the real host clock established no observation");
            return reading.Observed;
        }

        //◆ Composes, runs the body, then always attempts every owned retirement. A body failure and a cleanup
        //◆  failure are both retained and reported together rather than one replacing the other.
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
            if (primary != null) throw primary;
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

        //◆ This execution's frozen promise: a required failure video for a blocking failure beside the resource
        //◆  series every run owes, the ordinary ten-second lead-in and a real frame cadence, and a video
        //◆  specification matching the browser's own launch extent so the real framing rule reads a
        //◆  representation inside its own bounds.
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

        //◆ The frame cadence and the per-execution frame bound are the ordinary frozen ones. The two-slot
        //◆  ingress queue is the real bound this case's held delivery actually presses against; no bound here is
        //◆  widened or narrowed to manufacture a loss.
        internal CaptureTerms CaptureTerms()
        {
            return new CaptureTerms(TimeSpan.FromMilliseconds(200), Width, Height, 60, 4194304L,
                TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368L, 0L,
                TimeSpan.FromSeconds(5), 64);
        }

        //◆ The absolute path any execution-relative recorded path names under this record's own root: the frame
        //◆  layout the pool writes and the published-output name WorkFiles returns are both resolved this way.
        internal string ExecutionPath(string relativePath)
        {
            return Path.Combine(_course.RootPath, _course.Binding.ExecutionId.ToLowerInvariant(), relativePath);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            var failures = new List<Exception>();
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
            Attempt(failures, "held delivery release", Stream.Release);
            if (failures.Count != 0)
                throw new AggregateException("the captured-footage owners were not all retired", failures);
        }

        internal MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(_course.Clock.GetTimestamp(), bound);
        }

        //◆ One declared healthy capacity for the encoder's own admission port only, for the reason stated on
        //◆  this owner. It measures nothing about this machine.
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

        //◆ The process and clock ports stay the real host's: only the capacity reading above is declared.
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

    //◆ The real frame stream with ONE real delivery held before it is forwarded. It substitutes for nothing:
    //◆  StartFrames, ReadAdmitted and RetireFrames are the real owner's, and every offer reaches the actual
    //◆  Capture sink unchanged and in order. Holding the delivery activity is what the ingress queue's own
    //◆  documented backpressure answers, so the frames lost while it is held are lost by the real two-slot
    //◆  queue at its own bound and reported in its own final summaries.
    //◇ The hold is this case's FAULT, not its observation: nothing is concluded from its duration. The loss is
    //◇ whatever the real producer reports, and a hold that produced none fails the case rather than passing it.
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

        //◆ The real source observation of the one delivery that was held; null while none has been.
        internal ObservationTime HeldAt { get; private set; }

        internal long Forwarded { get { return Interlocked.Read(ref _forwarded); } }

        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink,
            CancellationToken cancellation)
        {
            return _real.StartFrames(request, new HoldingSink(this, sink), cancellation);
        }

        public long ReadAdmitted(ExecutionBinding binding) { return _real.ReadAdmitted(binding); }

        //◆ The real owner's own answer, retained exactly as it was returned and passed on unchanged, so a case
        //◆  can read the typed loss summaries the stream actually published rather than infer them.
        internal FrameRetireAnswer Retirement { get; private set; }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            FrameRetireAnswer answer = _real.RetireFrames(request);
            Retirement = answer;
            return answer;
        }

        //◆ Arms the hold, so the delivery that is held is the first one AFTER this call. Until then every real
        //◆  offer is forwarded at once and retained as ordinary accepted footage.
        //◇ A caller arms this once its own window is protected, so the frames the queue then refuses fall
        //◇ inside that window's extent by construction rather than by relying on the lead-in to cover them.
        internal void ArmHold() { Interlocked.Exchange(ref _armed, 1); }

        //◆ True once a real delivery is actually being held, so a case never assumes its own fault landed.
        internal bool AwaitHeldDelivery(TimeSpan bound) { return _held.Wait(bound); }

        //◆ Releases the held delivery. Idempotent, and called by the owner's cleanup on every path so a held
        //◆  delivery can never outlive the case.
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
