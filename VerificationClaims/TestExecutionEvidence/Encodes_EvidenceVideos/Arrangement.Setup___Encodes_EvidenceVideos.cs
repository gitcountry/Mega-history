//◆ Composes the public video box, and owns the real-file native job scenario its cases run.
//◆ Best-known arts: composition-root testing; owned temporary resources; fail-loud collaborator stand-in.
//◇ Minimal sufficiency: one scenario home; no foreign box factory, shared corpus or decoder of its own.
using System;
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

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos
{
    //◆ Compose's own box owns no live resource and its stand-ins fail loud, so the construction case
    //◆  observes that inertness. StartNativeJob's box runs real native work and owns real files, so its
    //◆  scenario releases them only after an actual owner retirement.
    internal static class EncodesEvidenceVideosSetup
    {
        private const string Execution = "exec-nativebox06";
        private const string Activation = "activation-nativebox06";
        private const string JobId = "job-nativebox06";
        private const string AttemptId = "attempt-1";
        private const string WindowId = "window-nativebox06";
        private const string Domain = "mega-clock-nativebox06";
        private const string Profile = "profile-nativebox06";
        private const string Scope = "mega-encoder-nativebox06";
        private const string FirstRelative = "frames/frame-1.jpg";
        private const string SecondRelative = "frames/frame-2.jpg";
        private const int JpegWidth = 160;
        private const int JpegHeight = 100;
        private const long FrameTwoTick = 1250000;
        private const long WindowTo = 2500000;
        private const long MaxVideoBytes = 100663296;

        internal static EvidenceVideosOffer Compose(StorageRoot sourceRoot, string scratchRoot,
            string exclusionDirectory, TimeProvider time)
        {
            var options = new EvidenceVideosOptions(sourceRoot, scratchRoot, exclusionDirectory, time);
            return EvidenceVideosBox.Create(options, new UncalledObservation(), new UncalledJpegRules());
        }

        //◆ One accepted merged job of two real JPEG files, its own scratch and exclusion folders, and the
        //◆  real box over them. Nothing is encoded here: the case drives the actual native course.
        internal static NativeJob StartNativeJob(TimeProvider time)
        {
            string root = Path.Combine(Path.GetTempPath(), "mega-nativebox06-" + Guid.NewGuid().ToString("N"));
            string sourceRoot = Path.Combine(root, "source");
            string frames = Path.Combine(sourceRoot, Execution, "frames");
            string scratchRoot = Path.Combine(root, "scratch");
            string exclusion = Path.Combine(root, "exclusion");
            Directory.CreateDirectory(frames);
            Directory.CreateDirectory(scratchRoot);
            Directory.CreateDirectory(exclusion);

            string firstPath = Path.Combine(frames, "frame-1.jpg");
            string secondPath = Path.Combine(frames, "frame-2.jpg");
            ContentBinding first = WriteJpeg(firstPath, Color.DarkSlateBlue);
            ContentBinding second = WriteJpeg(secondPath, Color.Goldenrod);

            var binding = new ExecutionBinding(new StorageRoot(sourceRoot), Execution, Activation);
            var job = new VideoJob(JobId, Profile, Domain, 0, WindowTo, ImmutableArray.Create(WindowId));
            var specification = new VideoSpecification(320, 200, 4, 200000, MaxVideoBytes);
            string scratchLocator = Path.Combine(scratchRoot, AttemptId + ".mp4");
            var request = new ProcessVideoRequest(binding, job, ImmutableArray.Create(Window(first, second)),
                specification, Capture(), new AdmissionTerms(90, 95, Scope, TimeSpan.FromSeconds(60)),
                AttemptId, scratchLocator, new MonotonicCut(time.GetTimestamp(), TimeSpan.FromSeconds(120)));
            var options = new EvidenceVideosOptions(new StorageRoot(sourceRoot), scratchRoot, exclusion, time);
            EvidenceVideosOffer offer = EvidenceVideosBox.Create(options, new ControlledCapacity(),
                new ControlledFraming());
            return new NativeJob(root, scratchRoot, sourceRoot, firstPath, secondPath, offer, request, time);
        }

        //◆ One real JPEG of this scenario's own stated extent, written by the framework encoder, with the
        //◆  exact binding of the bytes that actually landed: the production read verifies both.
        private static ContentBinding WriteJpeg(string path, Color fill)
        {
            using (var surface = new Bitmap(JpegWidth, JpegHeight, PixelFormat.Format24bppRgb))
            {
                using (Graphics canvas = Graphics.FromImage(surface))
                using (var brush = new SolidBrush(fill))
                    canvas.FillRectangle(brush, 0, 0, JpegWidth, JpegHeight);
                surface.Save(path, ImageFormat.Jpeg);
            }
            byte[] bytes = File.ReadAllBytes(path);
            var text = new StringBuilder(64);
            using (var hash = new SHA256Managed())
                foreach (byte unit in hash.ComputeHash(bytes)) text.Append(unit.ToString("x2"));
            return new ContentBinding(bytes.Length, text.ToString());
        }

        private static WindowFact Window(ContentBinding first, ContentBinding second)
        {
            var obligation = new EvidenceObligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            ImmutableArray<FrameReference> frames = ImmutableArray.Create(
                Frame("occurrence-1", FirstRelative, first, 0, 1),
                Frame("occurrence-2", SecondRelative, second, FrameTwoTick, 2));
            return new WindowFact(WindowId, new CommandReference(Execution, "admission-nativebox06", 1),
                TriggerClass.BlockingFailure, obligation, Profile, Point(0), Point(WindowTo), false,
                Point(0), frames, ImmutableArray<MissingExtent>.Empty);
        }

        private static FrameReference Frame(string identity, string relativePath, ContentBinding content,
            long tick, long sequence)
        {
            return new FrameReference(identity, relativePath, content, null, Point(tick), Point(tick),
                FrameRepresentation.Observed, sequence);
        }

        private static ObservationTime Point(long tick)
        {
            return new ObservationTime(Domain, true, tick, tick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        private static CaptureTerms Capture()
        {
            return new CaptureTerms(TimeSpan.FromMilliseconds(250), 320, 200, 55, 196608,
                TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368, 2097152,
                TimeSpan.FromSeconds(30), 10000);
        }

        //◆ This scenario's own files and the real box over them. It encodes nothing itself: the case owns
        //◆  the course, and this owns only the release that must follow it.
        internal sealed class NativeJob
        {
            private readonly string _root;
            private readonly TimeProvider _time;

            internal NativeJob(string root, string scratchRoot, string sourceRoot, string firstFramePath,
                string secondFramePath, EvidenceVideosOffer offer, ProcessVideoRequest request, TimeProvider time)
            {
                _root = root;
                _time = time;
                ScratchRoot = scratchRoot;
                SourceRoot = sourceRoot;
                FirstFramePath = firstFramePath;
                SecondFramePath = secondFramePath;
                Offer = offer;
                Request = request;
            }

            internal string ScratchRoot { get; }
            internal string SourceRoot { get; }
            internal string FirstFramePath { get; }
            internal string SecondFramePath { get; }
            internal EvidenceVideosOffer Offer { get; }
            internal ProcessVideoRequest Request { get; }
            //◆ False when an established retirement's own removal did not complete, so a leftover tree is
            //◆  reported rather than hidden.
            internal bool TemporaryFilesRemoved { get; private set; }

            //◆ Retires the actual native owner on its own fresh budget, then removes this scenario's files
            //◆  ONLY for an actually joined Retired answer. Owed or Expired leaves every file in place and is
            //◆  returned unchanged, because forcing the delete would report unfinished native work as clean.
            internal VideoRetirementStatus RetireAndRelease()
            {
                var cut = new MonotonicCut(_time.GetTimestamp(), TimeSpan.FromSeconds(60));
                VideoRetirement retirement = Offer.Retirement.Retire(cut, CancellationToken.None);
                VideoRetirementStatus status = retirement == null ? VideoRetirementStatus.Owed : retirement.Status;
                if (status != VideoRetirementStatus.Retired) return status;
                try
                {
                    Directory.Delete(_root, true);
                    TemporaryFilesRemoved = true;
                }
                catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
                {
                    TemporaryFilesRemoved = false;
                }
                return status;
            }
        }

        //◆ One controlled capacity answer this case declares: CPU strictly below the frozen start
        //◆  threshold and free disk above the frozen MaxVideoBytes, so admission starts.
        //◇ Actual OS capacity measurement stays Observes_HostMachine's own claim; this asserts none of it.
        private sealed class ControlledCapacity : IHostObservation
        {
            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            {
                var sample = new MachineSample(new Measured<double>(Disposition.Observed, 7.0),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(10)),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(40)),
                    new Measured<long>(Disposition.Observed, 4294967296),
                    new Measured<long>(Disposition.Observed, 2147483648),
                    new Measured<long>(Disposition.Observed, 8589934592),
                    ImmutableArray<OwnProcessSample>.Empty, Point(0));
                return new MachineSampleResult(ReadingStatus.Found, sample);
            }

            //◆ Zero call sites in the composed video box, established by inspecting EncodingAttempt rather
            //◆  than by timing, so an actual call is a real regression and fails its case loudly.
            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
            { throw new InvalidOperationException("the video box observes no process"); }
            public ClockReading ReadClock()
            { throw new InvalidOperationException("the video box reads no clock through this port"); }
        }

        //◆ One controlled framing answer about the bytes this scenario itself wrote: a real JPEG of the
        //◆  stated extent, refused for nothing.
        //◇ Actual framing qualification of arbitrary bytes stays Qualifies_EvidenceBytes's own claim.
        private sealed class ControlledFraming : IJpegFramingRules
        {
            public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
            { return new JpegFrameCheck(QualificationRefusal.None, true, JpegWidth, JpegHeight); }
        }

        //◆ Every member fails loud: Create stores this port without calling it, so a call here would be
        //◆  an actual regression, not this stand-in inventing a limit the real port lacks.
        private sealed class UncalledObservation : IHostObservation
        {
            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
            { throw new InvalidOperationException("box construction must not observe processes"); }
            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            { throw new InvalidOperationException("box construction must not sample the machine"); }
            public ClockReading ReadClock()
            { throw new InvalidOperationException("box construction must not read the clock"); }
        }

        //◆ Every member fails loud: Create stores this port without calling it.
        private sealed class UncalledJpegRules : IJpegFramingRules
        {
            public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
            { throw new InvalidOperationException("box construction must not inspect any frame"); }
        }
    }
}
