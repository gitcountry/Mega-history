//◆ Owns this case's authored JPEG inputs, its frozen profile and the real video box over the record's own root.
//◆ Best-known arts: real-file native scenario; owned temporary resources; owner-confirmed release.
//◇ Minimal sufficiency: one media owner beside the existing record course; no shared corpus and no second root.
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
    //◆ What is real here: the JPEG files are real JPEGs this owner writes with the framework encoder, the box is
    //◆  the public EvidenceVideosBox over the record's OWN storage root, the framing port is the real
    //◆  Checks_JpegFraming rule, and the native encode, its exclusion and its qualification are the real ones.
    //◆ What this owner DECLARES instead of measuring: the machine capacity reading. A first observation of the
    //◆  real sampler can establish no CPU share at all — HostObservation answers UnavailableShare when its
    //◆  request carries no previous sample and "owns no cache or durable state", the only retainer of that
    //◆  previous sample is the consuming attempt's own private field, and ResourceInterval.Share answers
    //◆  Unavailable whenever no machine capacity elapsed between two readings. So a single-pass claim cannot
    //◆  admit through the real sampler without a timed wait. This owner therefore answers SampleMachine itself
    //◆  with one declared healthy capacity, and NOTHING here claims that real resource admission was proved:
    //◆  that stays Observes_HostMachine's own claim. The admission decision and the encoder exclusion acting on
    //◆  this reading are still the real ones.
    //◆ What this owner does NOT claim: the frames are AUTHORED inputs of this case, not browser-captured
    //◆  footage, and this owner encodes nothing itself. The case drives the actual native course and owns every
    //◆  verdict; this owner answers only what it holds and returns each answer unjudged.
    //◆ The frozen profile is this case's own: its capture extent and the authored frames agree, and its maximum
    //◆  output byte ceiling is supplied by the caller so one case may freeze a ceiling a real encode must exceed.
    //◆ Lifetime: the real native owner is retired from construction onwards. Run attempts that retirement on
    //◆  every path, including a failed assertion, and retains the assertion's failure beside the retirement's.
    internal sealed class QueuedVideoMedia : IDisposable, IHostObservation
    {
        internal const string Domain = "mega-clock-queuedvideo";
        internal const string ProfileDigest = "profile-queued-video";
        internal const string FirstRelative = "frames/frame-1.jpg";
        internal const string SecondRelative = "frames/frame-2.jpg";
        //◆ The authored frames and the frozen capture extent are the same 320x200, so the real framing rule
        //◆  reads a representation inside its own bounds rather than refusing one this case invented.
        private const int FrameWidth = 320;
        private const int FrameHeight = 200;
        private const int FramesPerSecond = 4;
        private const int TargetBitsPerSecond = 200000;
        private const long MaxJpegBytes = 196608;
        //◆ Two frames inside one window: the pure timeline splits [0..2500000] at 1250000, so the represented
        //◆  interval count is two and a real decode-back of a healthy encode must find exactly two samples.
        private const long WindowFromTick = 0L;
        private const long SecondFrameTick = 1250000L;
        private const long WindowToTick = 2500000L;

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
        internal string FirstFramePath { get; }
        internal string SecondFramePath { get; }

        //◆ The exact bindings of the bytes that actually landed when this owner wrote them, so a case can hold
        //◆  the inputs to being byte-unchanged afterwards rather than merely present.
        internal ContentBinding FirstAuthored { get; }
        internal ContentBinding SecondAuthored { get; }

        //◆ This case's own frozen video profile, with the caller's output byte ceiling.
        internal VideoSpecification Specification
        {
            get { return new VideoSpecification(FrameWidth, FrameHeight, FramesPerSecond, TargetBitsPerSecond, _maxVideoBytes); }
        }

        //◆ The frozen capture terms the authored frames were written to.
        internal CaptureTerms Capture
        {
            get
            {
                return new CaptureTerms(TimeSpan.FromMilliseconds(250), FrameWidth, FrameHeight, 55, MaxJpegBytes,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368L, 2097152L,
                    TimeSpan.FromSeconds(30), 10000);
            }
        }

        //◆ The ordinary operational admission thresholds (start below 90, pause at 95), so this case runs under
        //◆  a supported profile rather than one widened to admit anything.
        internal AdmissionTerms Admission
        {
            get { return new AdmissionTerms(90, 95, "mega-encoder-queuedvideo", TimeSpan.FromSeconds(60)); }
        }

        //◆ One real video box over the record's own storage root, with this case's own authored frames already
        //◆  standing beneath that root's execution folder, and its own scratch and exclusion folders inside the
        //◆  course's owned root so the course's confirmed cleanup removes them.
        internal static QueuedVideoMedia Compose(ReadSelectionRecordCourse course, long maxVideoBytes)
        {
            string executionFolder = Path.Combine(course.RootPath, course.Binding.ExecutionId.ToLowerInvariant());
            string frames = Path.Combine(executionFolder, "frames");
            string scratchRoot = Path.Combine(course.OwnedRoot, "scratch");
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
            //◆ The real shared framing rule, taken through the already-referenced public qualifier box rather
            //◆  than by reaching into the unit that implements it. The capacity port is this owner's own
            //◆  declared reading, for the reason stated above.
            media._offer = EvidenceVideosBox.Create(options, media, EvidenceBytesBox.CreateJpegRules());
            return media;
        }

        //◆ Composes this owner, runs the case body and then ALWAYS attempts the real native owner's retirement,
        //◆  so a failed assertion can never leave that owner holding. A body failure and a retirement failure
        //◆  are both retained and reported together, in the course's own established shape, and neither is
        //◆  caught and ignored. Nothing of this owner's files is removed here: an unretired native owner leaves
        //◆  the course's own cleanup to retain the whole root for diagnosis.
        internal static void Run(ReadSelectionRecordCourse course, long maxVideoBytes,
            Action<QueuedVideoMedia> body)
        {
            QueuedVideoMedia media = Compose(course, maxVideoBytes);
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

        //◆ One accepted window of this case's own authored frames, naming the command this case admitted, over
        //◆  the exact source interval the frozen profile covers.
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

        //◆ This execution's own activation, carrying the SAME frozen profile the native request is made under,
        //◆  so the record holds the very terms the encode is judged by rather than a second set of values.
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

        //◆ One native request of this attempt over the job the record's own closed capture defined, with this
        //◆  attempt's own scratch locator beneath the owned scratch root.
        internal ProcessVideoRequest Request(ExecutionBinding binding, VideoJob job,
            ImmutableArray<WindowFact> windows, string attemptId, MonotonicCut cut)
        {
            //◆ This course observes no source loss, which is an established answer and the reason the array is
            //◆ empty rather than left unestablished.
            return new ProcessVideoRequest(binding, job, windows, ImmutableArray<MissingExtent>.Empty,
                Specification, Capture, Admission, attemptId, ScratchLocator(attemptId), cut);
        }

        internal string ScratchLocator(string attemptId)
        {
            return Path.Combine(_scratchRoot, attemptId + ".mp4");
        }

        //◆ The actual binding of the bytes standing at a path now, so a case compares content rather than mere
        //◆  existence. Absent returns null, which is a case's own failure to state, not this owner's.
        internal static ContentBinding Standing(string path)
        {
            return File.Exists(path) ? Binding(File.ReadAllBytes(path)) : null;
        }

        //◆ The real native owner's own retirement, answered unjudged so the case states what it must be. A
        //◆  Retired answer settles this owner, so the later safety net neither repeats nor contradicts it.
        internal VideoRetirementStatus Retire(MonotonicCut cut)
        {
            VideoRetirement retirement = _offer.Retirement.Retire(cut, CancellationToken.None);
            VideoRetirementStatus status = retirement == null ? VideoRetirementStatus.Owed : retirement.Status;
            if (status == VideoRetirementStatus.Retired) _settled = true;
            return status;
        }

        //◆ The safety net: retire this owner once, on this owner's own fresh budget, and report an outcome that
        //◆  is not Retired rather than passing over a native owner that still holds.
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

        //◆ One declared healthy capacity of this case's own: a CPU share below the frozen start threshold and
        //◆  free space above any ceiling a case freezes, so the admission DECISION and the encoder exclusion
        //◆  act for real on an established reading. This is not a measurement of this machine and proves
        //◆  nothing about real resource admission.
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

        //◆ Neither member has a call site in the composed video box, established by reading EncodingAttempt's
        //◆  own observation use rather than by timing, so a call here is a real regression and says so.
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
            CancellationToken cancellation)
        {
            throw new InvalidOperationException("the video box observes no process through this port");
        }

        public ClockReading ReadClock()
        {
            throw new InvalidOperationException("the video box reads no clock through this port");
        }

        //◆ One real JPEG of this case's own stated extent, written by the framework encoder, with the exact
        //◆  binding of the bytes that actually landed.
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

        //◆ One established point reading of this case's own clock domain: the receipt coordinate is the exact
        //◆  tick, so the pure timeline this case reasons about is the one the encoder derives.
        private static ObservationTime Point(long tick)
        {
            return new ObservationTime(Domain, true, tick, tick, Disposition.Observed, Moment(9), Moment(10),
                TimeShape.Point, TimeSpan.FromTicks(1));
        }

        private static DateTimeOffset Moment(int hour)
        {
            return new DateTimeOffset(2026, 11, 2, hour, 30, 0, 0, TimeSpan.Zero);
        }

        //◆ One forward walk of this execution's real evidence prefix, returned entirely unjudged: every status
        //◆  and fault travels with the rows so the case states what each one must be. The reader is released on
        //◆  its own terms whatever the walk found.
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

    //◆ One evidence walk's own answers and rows, carrying no verdict of its own.
    internal sealed class RecordedEvidenceRead
    {
        internal RecordReadStatus SourceStatus;
        internal RecordFault SourceFault;
        internal RecordReadStatus OpenStatus;
        internal ReaderCloseStatus CloseStatus;
        internal object CloseFault;
        internal ImmutableArray<RecordedEvidence> Rows;
    }
}
