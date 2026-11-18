//◆ Scope: Composes the public video box, and owns the real-file native job scenario its cases run.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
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
    //◆ Scope:        Compose supplies fail-loud construction ports. StartNativeJob supplies an actual encoder and owns
    //◆               its real files until physical retirement.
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
        private static readonly TimeSpan AskCeiling = TimeSpan.FromMinutes(5);

        internal static EvidenceVideosOffer Compose(StorageRoot sourceRoot, string scratchRoot,
            string exclusionDirectory, TimeProvider time)
        {
            var options = new EvidenceVideosOptions(sourceRoot, scratchRoot, exclusionDirectory, time);
            return EvidenceVideosBox.Create(options, new UncalledObservation(), new UncalledJpegRules());
        }

        //◆ Scope:        Own one accepted two-frame job, its scratch and exclusion folders, and the real public box.
        //◆               The case drives encoding.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     When requested, write an opaque first frame and bind its exact bytes. Keep the second frame as
        //◇               a real JPEG.
        //◇   Because:    The arranged length, digest and framing pass, so any rejection of the first frame comes from
        //◇               the actual image decoder.
        internal static NativeJob StartNativeJob(TimeProvider time, IHostObservation observation = null,
            TimeSpan? sampleCadence = null, long maxVideoBytes = MaxVideoBytes, bool opaqueFirstFrame = false)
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
            ContentBinding first = opaqueFirstFrame ? WriteOpaque(firstPath)
                : WriteJpeg(firstPath, Color.DarkSlateBlue);
            ContentBinding second = WriteJpeg(secondPath, Color.Goldenrod);

            var binding = new ExecutionBinding(new StorageRoot(sourceRoot), Execution, Activation);
            var job = new VideoJob(JobId, Profile, Domain, 0, WindowTo, ImmutableArray.Create(WindowId));
            var specification = new VideoSpecification(320, 200, 4, 200000, maxVideoBytes);
            string scratchLocator = Path.Combine(scratchRoot, AttemptId + ".mp4");
            var request = new ProcessVideoRequest(binding, job, ImmutableArray.Create(Window(first, second)),
                ImmutableArray<MissingExtent>.Empty,
                specification, Capture(sampleCadence), new AdmissionTerms(90, 95, Scope, TimeSpan.FromSeconds(60)),
                AttemptId, scratchLocator, FreshCut(time, TimeSpan.FromSeconds(120)));
            var options = new EvidenceVideosOptions(new StorageRoot(sourceRoot), scratchRoot, exclusion, time);
            EvidenceVideosOffer offer = EvidenceVideosBox.Create(options, observation ?? new ControlledCapacity(),
                new ControlledFraming());
            return new NativeJob(root, scratchRoot, sourceRoot, firstPath, secondPath, offer, request, time);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the foreign request its own execution, activation, job and attempt, and reuse the
        //◇               immutable values the slot does not compare.
        //◇   Because:    A proper slot refusal is attributable to foreign identity before any file is touched.
        internal static ProcessVideoRequest ForeignRequest(NativeJob job, TimeProvider time, string executionId,
            string jobId, string attemptId)
        {
            var binding = new ExecutionBinding(job.Request.Binding.Root, executionId, Activation);
            var foreignJob = new VideoJob(jobId, Profile, Domain, 0, WindowTo, ImmutableArray.Create(WindowId));
            string scratchLocator = Path.Combine(job.ScratchRoot, attemptId + ".mp4");
            return new ProcessVideoRequest(binding, foreignJob, job.Request.Windows, job.Request.Losses,
                job.Request.Specification,
                job.Request.Capture, job.Request.Admission, attemptId, scratchLocator,
                FreshCut(time, TimeSpan.FromSeconds(60)));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the neighboring job new job, attempt and scratch identities within the same execution and
        //◇               name only the real second frame.
        //◇   Because:    The same offer can admit distinct healthy work without asking its decoder to read the opaque
        //◇               frame again.
        internal static ProcessVideoRequest NeighbourRequest(NativeJob job, TimeProvider time, string jobId,
            string attemptId)
        {
            var neighbourJob = new VideoJob(jobId, Profile, Domain, FrameTwoTick, WindowTo,
                ImmutableArray.Create(WindowId));
            ContentBinding second = Bound(File.ReadAllBytes(job.SecondFramePath));
            string scratchLocator = Path.Combine(job.ScratchRoot, attemptId + ".mp4");
            return new ProcessVideoRequest(job.Request.Binding, neighbourJob,
                ImmutableArray.Create(SecondWindow(second)), ImmutableArray<MissingExtent>.Empty,
                job.Request.Specification, job.Request.Capture, job.Request.Admission, attemptId, scratchLocator,
                FreshCut(time, TimeSpan.FromSeconds(120)));
        }

        internal static VideoVerificationRequest Verification(NativeJob job, TimeProvider time,
            string outputRelativePath)
        {
            return new VideoVerificationRequest(job.Request.Binding, job.Request.Job, job.Request.Windows,
                job.Request.Specification, job.Request.Capture, job.Request.AttemptId, outputRelativePath,
                FreshCut(time, TimeSpan.FromSeconds(60)), VideoRules.Mp4V2RuleId);
        }

        //◆ Scope:
        //◆   Covers:     Copy a case-owned output to the selected execution-relative path as a publication arrangement.
        //◆   Excludes:   Exercising actual no-replace publication.
        internal static string PublishCopy(NativeJob job, string relativePath, string producedFile)
        {
            string folder = Path.Combine(job.SourceRoot, job.Request.Binding.ExecutionId.ToLowerInvariant());
            string full = Path.Combine(folder, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.Copy(producedFile, full, true);
            return full;
        }

        private static MonotonicCut FreshCut(TimeProvider time, TimeSpan bound)
        {
            return new MonotonicCut(time.GetTimestamp(), bound);
        }

        private static ContentBinding WriteJpeg(string path, Color fill)
        {
            using (var surface = new Bitmap(JpegWidth, JpegHeight, PixelFormat.Format24bppRgb))
            {
                using (Graphics canvas = Graphics.FromImage(surface))
                using (var brush = new SolidBrush(fill))
                    canvas.FillRectangle(brush, 0, 0, JpegWidth, JpegHeight);
                surface.Save(path, ImageFormat.Jpeg);
            }
            return Bound(File.ReadAllBytes(path));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the same SOI/APP0-plus-filler specimen as the encoder's native case.
        //◇   Because:    The public case then isolates the same real image-provider refusal after the controlled
        //◇               framing seam.
        private static ContentBinding WriteOpaque(string path)
        {
            var bytes = new byte[64];
            bytes[0] = 0xFF;
            bytes[1] = 0xD8;
            bytes[2] = 0xFF;
            bytes[3] = 0xE0;
            for (int i = 4; i < bytes.Length; i++) bytes[i] = 0x7E;
            File.WriteAllBytes(path, bytes);
            return Bound(bytes);
        }

        private static ContentBinding Bound(byte[] bytes)
        {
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

        private static WindowFact SecondWindow(ContentBinding second)
        {
            var obligation = new EvidenceObligation(EvidenceSourceKind.FailureVideo,
                EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            ImmutableArray<FrameReference> frames = ImmutableArray.Create(
                Frame("occurrence-2", SecondRelative, second, FrameTwoTick, 2));
            return new WindowFact(WindowId, new CommandReference(Execution, "admission-nativebox06", 1),
                TriggerClass.BlockingFailure, obligation, Profile, Point(FrameTwoTick), Point(WindowTo), false,
                Point(FrameTwoTick), frames, ImmutableArray<MissingExtent>.Empty);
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

        private static CaptureTerms Capture(TimeSpan? sampleCadence)
        {
            return new CaptureTerms(TimeSpan.FromMilliseconds(250), 320, 200, 55, 196608,
                TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368, 2097152,
                sampleCadence ?? TimeSpan.FromSeconds(30), 10000);
        }

        //◆ Scope:        Own the native scenario and its files through actual retirement. The case drives the course.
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
            internal bool TemporaryFilesRemoved { get; private set; }

            //◆ Duty:
            //◆   Actor:      The scenario owner.
            //◆   Do:         Retire the native owner on a fresh cut. Remove the scenario files only on an actually
            //◆               joined Retired answer. An Owed or Expired answer preserves the files.
            internal VideoRetirementStatus RetireAndRelease()
            {
                VideoRetirement retirement = Offer.Retirement.Retire(FreshCut(_time, TimeSpan.FromSeconds(60)),
                    CancellationToken.None);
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

        //◆ Scope:
        //◆   Covers:     Supply a healthy machine sample or a case-chosen sequence, repeating its last entry.
        //◆   Excludes:   Actual operating-system capacity measurement.
        private sealed class ControlledCapacity : IHostObservation
        {
            private readonly MachineSampleResult[] _answers;
            private int _at;

            internal ControlledCapacity() : this(Sample(7.0)) { }

            internal ControlledCapacity(params MachineSampleResult[] answers)
            {
                _answers = answers != null && answers.Length > 0 ? answers : new[] { Sample(7.0) };
            }

            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            {
                MachineSampleResult next = _answers[_at < _answers.Length ? _at : _answers.Length - 1];
                _at++;
                return next;
            }

            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
            { throw new InvalidOperationException("the video box observes no process"); }
            public ClockReading ReadClock()
            { throw new InvalidOperationException("the video box reads no clock through this port"); }

            internal static MachineSampleResult Sample(double cpuPercent)
            {
                var sample = new MachineSample(new Measured<double>(Disposition.Observed, cpuPercent),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(10)),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(40)),
                    new Measured<long>(Disposition.Observed, 4294967296),
                    new Measured<long>(Disposition.Observed, 2147483648),
                    new Measured<long>(Disposition.Observed, 8589934592),
                    ImmutableArray<OwnProcessSample>.Empty, Point(0));
                return new MachineSampleResult(ReadingStatus.Found, sample);
            }

            internal static MachineSampleResult Unavailable()
            {
                return new MachineSampleResult(ReadingStatus.Unavailable, null);
            }
        }

        //◆ Scope:
        //◆   Covers:     Supply a controlled admitted framing answer for the case's own bytes.
        //◆   Excludes:   JPEG framing-rule correctness.
        private sealed class ControlledFraming : IJpegFramingRules
        {
            public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
            { return new JpegFrameCheck(QualificationRefusal.None, true, JpegWidth, JpegHeight); }
        }

        //◆ Invariant:    Every member fails on invocation. Public Create may only store this collaborator.
        private sealed class UncalledObservation : IHostObservation
        {
            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
            { throw new InvalidOperationException("box construction must not observe processes"); }
            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            { throw new InvalidOperationException("box construction must not sample the machine"); }
            public ClockReading ReadClock()
            { throw new InvalidOperationException("box construction must not read the clock"); }
        }

        //◆ Invariant:    Every member fails on invocation. Public Create may only store this collaborator.
        private sealed class UncalledJpegRules : IJpegFramingRules
        {
            public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
            { throw new InvalidOperationException("box construction must not inspect any frame"); }
        }

        internal static IHostObservation Sequenced(params MachineSampleResult[] answers)
        {
            return new ControlledCapacity(answers);
        }

        internal static MachineSampleResult UnavailableReading()
        {
            return ControlledCapacity.Unavailable();
        }

        internal static MachineSampleResult ReadingAt(double cpuPercent)
        {
            return ControlledCapacity.Sample(cpuPercent);
        }

        //◆ Duty:
        //◆   Actor:      The case, as the caller the offer answers at once.
        //◆   Do:         Ask the same step again while it answers that its native step still acts, and return the
        //◆               first other answer. A real-time ceiling turns a step that never answers into a failed case
        //◆               rather than a hung run.
        internal static VideoProcessingAnswer Asked(Func<VideoProcessingAnswer> ask)
        {
            var watch = Stopwatch.StartNew();
            while (true)
            {
                VideoProcessingAnswer answer = ask();
                if (answer == null || answer.Status != VideoProcessingStatus.Pending
                    || answer.Pending != VideoPendingReason.NativeTail) return answer;
                if (watch.Elapsed > AskCeiling)
                    throw new TimeoutException("the offer answered NativeTail for longer than the case's ceiling");
                Thread.Sleep(2);
            }
        }

        //◆ Scope:
        //◆   Covers:     A healthy machine at every admission read, and a busy one at the read between two slices
        //◆               while the case keeps the pause on.
        //◆   Excludes:   Actual operating-system capacity measurement.
        //◇ CiteReliedOnFact:
        //◇   Source:     EncodingAttempt's processing turn.
        //◇   Fact:       One offered call reads the machine once at admission, and a second time only between two
        //◇               slices of a live session. The case marks each call, so a second read in one call is that
        //◇               between-slice read, however many asks the native steps take.
        internal sealed class SlicePause : IHostObservation
        {
            private int _reads;
            private bool _pausing = true;

            internal void Calling() { _reads = 0; }

            internal void Resume() { _pausing = false; }

            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            {
                _reads++;
                return ControlledCapacity.Sample(_pausing && _reads > 1 ? 96.0 : 7.0);
            }

            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
            { throw new InvalidOperationException("the video box observes no process"); }
            public ClockReading ReadClock()
            { throw new InvalidOperationException("the video box reads no clock through this port"); }
        }

        //◆ Scope:
        //◆   Covers:     The operating-system scheduling level of one thread, read through a handle that thread
        //◆               opened on itself, so the read names that exact thread for as long as the handle is held.
        //◆   Excludes:   The process class, and any thread that did not open its own handle.
        internal sealed class ThreadLevel : IDisposable
        {
            internal const int Normal = 0;
            internal const int Highest = 2;
            private const uint QueryLimitedInformation = 0x0800;
            private IntPtr _handle;

            internal static ThreadLevel OfCurrentThread()
            {
                return new ThreadLevel { _handle = OpenThread(QueryLimitedInformation, false, GetCurrentThreadId()) };
            }

            internal int Read() { return GetThreadPriority(_handle); }

            public void Dispose()
            {
                if (_handle != IntPtr.Zero) CloseHandle(_handle);
                _handle = IntPtr.Zero;
            }

            [DllImport("kernel32.dll", ExactSpelling = true)]
            private static extern uint GetCurrentThreadId();

            [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
            private static extern IntPtr OpenThread(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint id);

            [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
            private static extern int GetThreadPriority(IntPtr thread);

            [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool CloseHandle(IntPtr handle);
        }
    }
}
