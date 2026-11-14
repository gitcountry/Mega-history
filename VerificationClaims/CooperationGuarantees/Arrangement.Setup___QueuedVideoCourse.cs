//◆ Scope: Owns the native video box and authored inputs, and reads Evidence for video and recovery cases.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Covers:     Video claims over actual stored JPEGs, real framing and the native video box.
    //◆   Excludes:   Measured capacity, observed scenario time, a live browser and a scheduler.
    internal sealed class QueuedVideoMedia : IDisposable, IHostObservation
    {
        internal const string Domain = "mega-clock-queuedvideo";
        internal const string ProfileDigest = "profile-queued-video";
        internal const string FirstRelative = "frames/frame-1.jpg";
        internal const string SecondRelative = "frames/frame-2.jpg";
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Match authored JPEGs to the frozen 320 × 200 capture extent.
        //◇   Because:    Framing should admit the real source shape before byte-ceiling refusal.
        private const int FrameWidth = 320;
        private const int FrameHeight = 200;
        private const int FramesPerSecond = 4;
        private const int TargetBitsPerSecond = 200000;
        private const long MaxJpegBytes = 196608;
        //◆ Invariant:    Two frames span one window with the midpoint at 1250000, giving both samples represented time.
        private const long WindowFromTick = 0L;
        private const long SecondFrameTick = 1250000L;
        private const long WindowToTick = 2500000L;
        private static readonly TimeSpan AskCeiling = TimeSpan.FromMinutes(1);

        private readonly string _scratchRoot;
        private readonly long _maxVideoBytes;
        private readonly TimeProvider _time;
        private EvidenceVideosOffer _offer;
        private bool _settled;

        private QueuedVideoMedia(string scratchRoot, long maxVideoBytes, TimeProvider time,
            string firstFramePath, string secondFramePath, ContentBinding firstAuthored,
            ContentBinding secondAuthored)
        {
            _scratchRoot = scratchRoot;
            _maxVideoBytes = maxVideoBytes;
            _time = time;
            FirstFramePath = firstFramePath;
            SecondFramePath = secondFramePath;
            FirstAuthored = firstAuthored;
            SecondAuthored = secondAuthored;
        }

        internal IVideoProcessing Processing { get { return _offer.Processing; } }
        internal IVideoRetirement Retirement { get { return _offer.Retirement; } }
        internal string FirstFramePath { get; }
        internal string SecondFramePath { get; }

        //◆ BoundInference:
        //◆   From:       Bindings measured at write time.
        //◆   Warrants:   A later read can establish that accepted input bytes survived.
        internal ContentBinding FirstAuthored { get; }
        internal ContentBinding SecondAuthored { get; }

        internal VideoSpecification Specification
        {
            get { return new VideoSpecification(FrameWidth, FrameHeight, FramesPerSecond, TargetBitsPerSecond, _maxVideoBytes); }
        }

        internal CaptureTerms Capture
        {
            get
            {
                return new CaptureTerms(TimeSpan.FromMilliseconds(250), FrameWidth, FrameHeight, 55, MaxJpegBytes,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368L, 2097152L,
                    TimeSpan.FromSeconds(30), 10000);
            }
        }

        //◆ Invariant:    Keeps the ordinary start and pause admission thresholds of 90 and 95.
        internal AdmissionTerms Admission
        {
            get { return new AdmissionTerms(90, 95, "mega-encoder-queuedvideo", TimeSpan.FromSeconds(60)); }
        }

        internal static QueuedVideoMedia Compose(ReadSelectionRecordCourse course, long maxVideoBytes,
            string scratchRoot = null)
        {
            string executionFolder = Path.Combine(course.RootPath, course.Binding.ExecutionId.ToLowerInvariant());
            string frames = Path.Combine(executionFolder, "frames");
            scratchRoot = scratchRoot ?? Path.Combine(course.OwnedRoot, "scratch");
            string exclusion = Path.Combine(course.OwnedRoot, "exclusion");
            Directory.CreateDirectory(frames);
            Directory.CreateDirectory(scratchRoot);
            Directory.CreateDirectory(exclusion);
            string firstPath = Path.Combine(frames, "frame-1.jpg");
            string secondPath = Path.Combine(frames, "frame-2.jpg");
            ContentBinding first = WriteJpeg(firstPath, Color.DarkSlateBlue);
            ContentBinding second = WriteJpeg(secondPath, Color.Goldenrod);
            var media = new QueuedVideoMedia(scratchRoot, maxVideoBytes, course.Clock, firstPath, secondPath,
                first, second);
            var options = new EvidenceVideosOptions(course.Root, scratchRoot, exclusion, course.Clock);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use the public qualifier framing rule.
            //◇   Because:    The fixture needs the native box to consume the same production shape as the recorded
            //◇               window.
            media._offer = EvidenceVideosBox.Create(options, media, EvidenceBytesBox.CreateJpegRules());
            return media;
        }

        //◆ Duty:
        //◆   Actor:      This fixture
        //◆   Do:         Attempt native retirement even if the case body fails. Keep a primary failure beside any
        //◆               cleanup failure.
        internal static void Run(ReadSelectionRecordCourse course, long maxVideoBytes,
            Action<QueuedVideoMedia> body, string scratchRoot = null)
        {
            QueuedVideoMedia media = Compose(course, maxVideoBytes, scratchRoot);
            Exception primary = null;
            Exception cleanup = null;
            try { body(media); }
            catch (Exception failure) { primary = failure; }
            try { media.Settle(); }
            catch (Exception failure) { cleanup = failure; }
            if (primary != null && cleanup != null)
                throw new AggregateException("the queued-video assertion failed and its native owner was not "
                    + "retired", primary, cleanup);
            if (primary != null)
                throw new InvalidOperationException("the queued-video assertion failed; its native owner was "
                    + "retired afterwards", primary);
            if (cleanup != null) throw cleanup;
        }

        internal WindowFact Window(string windowId, CommandReference command)
        {
            ImmutableArray<FrameReference> frames = ImmutableArray.Create(
                Frame("frame-occurrence-1", FirstRelative, FirstAuthored, WindowFromTick, 1),
                Frame("frame-occurrence-2", SecondRelative, SecondAuthored, SecondFrameTick, 2));
            return new WindowFact(windowId, command, TriggerClass.BlockingFailure,
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure),
                ProfileDigest, Point(WindowFromTick), Point(WindowToTick), false, Point(WindowFromTick), frames,
                ImmutableArray<MissingExtent>.Empty);
        }

        //◆ Invariant:    Record activation and the native request use the same frozen profile.
        internal ActivationSnapshot Activation(ExecutionBinding binding)
        {
            ImmutableArray<EvidenceObligation> obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure));
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current, obligations, Capture, Specification,
                Admission);
            return new ActivationSnapshot(binding, "invocation-queuedvideo-1",
                new ExternalReferences("run-queuedvideo-1", "SuiteCoop.QueuedVideoNextTest", "attempt-1"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, false),
                new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest-queuedvideo", terms,
                    InvalidSettingsReason.None),
                new DeadlineCoordinates(880000000L, Domain, TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(4120, Moment(8), "runtime-host"),
                new ParticipantIdentity(915, Moment(8), "runner"),
                Point(12000000L), 1L, "meaning-queuedvideo");
        }

        internal ProcessVideoRequest Request(ExecutionBinding binding, VideoJob job,
            ImmutableArray<WindowFact> windows, string attemptId, MonotonicCut cut)
        {
            //◆ BoundInference:
            //◆   From:       Empty source-loss input.
            //◆   Warrants:   The authored course has established no observed source loss.
            return new ProcessVideoRequest(binding, job, windows, ImmutableArray<MissingExtent>.Empty,
                Specification, Capture, Admission, attemptId, ScratchLocator(attemptId), cut);
        }

        //◆ Duty:
        //◆   Actor:      The case, as the caller the offer answers at once.
        //◆   Do:         Ask the same encode again while it answers that its native step still acts, and return the
        //◆               first other answer. A real-time ceiling turns a step that never answers into a failed case
        //◆               rather than a hung run.
        internal VideoProcessingAnswer Encoded(ProcessVideoRequest request)
        {
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                VideoProcessingAnswer answer = Processing.ProcessVideo(request, CancellationToken.None);
                if (answer == null || answer.Status != VideoProcessingStatus.Pending
                    || answer.Pending != VideoPendingReason.NativeTail)
                    return answer;
                if (watch.Elapsed > AskCeiling)
                    throw new TimeoutException("the offer answered NativeTail for longer than the case's ceiling");
                Thread.Sleep(2);
            }
        }

        internal string ScratchLocator(string attemptId)
        {
            return Path.Combine(_scratchRoot, attemptId + ".mp4");
        }

        internal static ContentBinding Standing(string path)
        {
            return File.Exists(path) ? Binding(File.ReadAllBytes(path)) : null;
        }

        //◆ BoundInference:
        //◆   From:       Native retirement's returned standing.
        //◆   Warrants:   The caller can judge release from the answer.
        internal VideoRetirementStatus Retire(MonotonicCut cut)
        {
            VideoRetirement retirement = _offer.Retirement.Retire(cut, CancellationToken.None);
            VideoRetirementStatus status = retirement == null ? VideoRetirementStatus.Owed : retirement.Status;
            if (status == VideoRetirementStatus.Retired) _settled = true;
            return status;
        }

        //◆ Duty:
        //◆   Actor:      The direct fixture holder
        //◆   Do:         Attempt retirement with a fresh fixture budget and surface an unconfirmed outcome.
        internal void Settle()
        {
            if (_settled || _offer == null) return;
            VideoRetirementStatus status = Retire(new MonotonicCut(_time.GetTimestamp(),
                TimeSpan.FromSeconds(60)));
            if (status != VideoRetirementStatus.Retired)
                throw new InvalidOperationException("this case's real native video owner answered " + status
                    + " and still holds its own native work");
        }

        public void Dispose() { Settle(); }

        //◆ Invariant:    Declared capacity admits the attempt below the start threshold, isolating output size from
        //◆               host-load refusal.
        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            var sample = new MachineSample(new Measured<double>(Disposition.Observed, 7.0),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(10)),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(40)),
                new Measured<long>(Disposition.Observed, 4294967296L),
                new Measured<long>(Disposition.Observed, 2147483648L),
                new Measured<long>(Disposition.Observed, 8589934592L),
                ImmutableArray<OwnProcessSample>.Empty, Point(0L));
            return new MachineSampleResult(ReadingStatus.Found, sample);
        }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
            CancellationToken cancellation)
        {
            throw new InvalidOperationException("the video box observes no process through this port");
        }

        public ClockReading ReadClock()
        {
            throw new InvalidOperationException("the video box reads no clock through this port");
        }

        private static ContentBinding WriteJpeg(string path, Color fill)
        {
            using (var surface = new Bitmap(FrameWidth, FrameHeight, PixelFormat.Format24bppRgb))
            {
                using (Graphics canvas = Graphics.FromImage(surface))
                using (var brush = new SolidBrush(fill))
                    canvas.FillRectangle(brush, 0, 0, FrameWidth, FrameHeight);
                surface.Save(path, ImageFormat.Jpeg);
            }
            return Binding(File.ReadAllBytes(path));
        }

        private static ContentBinding Binding(byte[] bytes)
        {
            var text = new StringBuilder(64);
            using (var hash = new SHA256Managed())
                foreach (byte unit in hash.ComputeHash(bytes)) text.Append(unit.ToString("x2"));
            return new ContentBinding(bytes.Length, text.ToString());
        }

        private static FrameReference Frame(string identity, string relativePath, ContentBinding content,
            long tick, long sequence)
        {
            return new FrameReference(identity, relativePath, content, null, Point(tick), Point(tick),
                FrameRepresentation.Observed, sequence);
        }

        //◆ Invariant:    The fixture receipt uses the exact coordinate in its named clock domain.
        private static ObservationTime Point(long tick)
        {
            return new ObservationTime(Domain, true, tick, tick, Disposition.Observed, Moment(9), Moment(10),
                TimeShape.Point, TimeSpan.FromTicks(1));
        }

        private static DateTimeOffset Moment(int hour)
        {
            return new DateTimeOffset(2026, 11, 2, hour, 30, 0, 0, TimeSpan.Zero);
        }

        //◆ Scope:        Walks the real Evidence prefix once and returns the observed statuses and rows.
        internal static RecordedEvidenceRead ReadEvidence(ReadSelectionRecordCourse course,
            ExecutionFactsOffer facts)
        {
            var read = new RecordedEvidenceRead();
            SourceRead sources = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            read.SourceStatus = sources.Status;
            read.SourceFault = sources.Fault;
            read.Rows = ImmutableArray<RecordedEvidence>.Empty;
            if (sources.Evidence == null) return read;
            IEvidenceFactReader reader;
            read.OpenStatus = facts.Read.OpenEvidence(course.Root, sources.Evidence, out reader, out _, out _, course.Cut(),
                CancellationToken.None);
            if (read.OpenStatus != RecordReadStatus.Read || reader == null) return read;
            var rows = new List<RecordedEvidence>();
            try
            {
                while (true)
                {
                    EvidencePage page = reader.ReadNext(1, sources.Evidence.End, course.Cut(),
                        CancellationToken.None);
                    if (page == null || page.Facts.IsDefault) break;
                    read.EndStatus = page.Status;
                    for (int at = 0; at < page.Facts.Length; at++)
                        if (page.Facts[at] != null) rows.Add(page.Facts[at]);
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                ReaderCloseAnswer released = reader.Close(course.Cut(), CancellationToken.None);
                read.CloseStatus = released == null ? ReaderCloseStatus.Owed : released.Status;
                read.CloseFault = released == null ? (object)"the reader established no close answer" : released.Fault;
                read.Rows = ImmutableArray.Create(rows.ToArray());
            }
            return read;
        }
    }

    internal sealed class RecordedEvidenceRead
    {
        internal RecordReadStatus SourceStatus;
        internal RecordFault SourceFault;
        internal RecordReadStatus OpenStatus;
        internal RecordReadStatus? EndStatus;
        internal ReaderCloseStatus CloseStatus;
        internal object CloseFault;
        internal ImmutableArray<RecordedEvidence> Rows;
    }
}
