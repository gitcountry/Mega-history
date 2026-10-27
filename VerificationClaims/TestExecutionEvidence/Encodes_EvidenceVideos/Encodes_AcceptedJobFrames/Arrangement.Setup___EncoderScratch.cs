// ◆ Real-effects arrangement for MediaFoundationEncoder: an owned scratch root, the actual encoder over a scripted
//   payload read, real JPEG frames written by System.Drawing, and jobs built from them; retired and removed at the end.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] The scratch root is a fresh GUID directory under the process TEMP. Dispose releases any held read,
    //   retires the encoder (its owner thread tears Media Foundation down) and requires Retired before deleting the
    //   root, so no native call is left acting on a deleted file; a failed retirement is reported, never hidden.
    internal sealed class EncoderScratchSetup : IDisposable
    {
        internal const string Domain = "mega-clock-encoder";
        internal const string Execution = "exec-encoder";
        private static readonly TimeSpan RetireBound = TimeSpan.FromSeconds(60);
        private readonly List<byte[]> _frames = new List<byte[]>();
        private bool _retainEvidence;

        // [Constraint] Profile probes retain this one setup's root after native retirement, including failed output;
        //   the Fact prints the exact path. This does not change any native cleanup or retirement requirement.
        internal void RetainEvidence() { _retainEvidence = true; }

        // [Constraint] Rooted-relative challenge paths resolve inside this setup under the present current drive.
        //   Both CWD and TEMP must be on that drive; no process-global current directory is changed.
        internal string DriveRelativeLeaf(string leaf)
        {
            string current = Path.GetFullPath(Environment.CurrentDirectory).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            string drive = Path.GetPathRoot(Root);
            if (!string.Equals(drive, Path.GetPathRoot(current), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("the relative-path challenge requires CWD and TEMP on the same drive");
            string relative = Uri.UnescapeDataString(new Uri(current).MakeRelativeUri(new Uri(Path.Combine(Root, leaf))).ToString());
            return drive.TrimEnd('\\', '/') + relative.Replace('/', Path.DirectorySeparatorChar);
        }

        internal EncoderScratchSetup()
        {
            Root = Path.Combine(Path.GetTempPath(), "mega-encoder-scratch-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            Binding = new ExecutionBinding(new StorageRoot(Path.Combine(Root, "storage")), Execution, "activation-1");
            Evidence = new ScriptedEvidenceRead(Binding);
            Encoder = new MediaFoundationEncoder(Path.Combine(Root, "scratch"), Evidence, TimeProvider.System);
        }

        internal string Root { get; }
        internal ExecutionBinding Binding { get; }
        internal ScriptedEvidenceRead Evidence { get; }
        internal MediaFoundationEncoder Encoder { get; }

        internal string Locator(string name) { return Path.Combine(Root, "scratch", Execution, name + ".mp4"); }

        internal static VideoSpecification Video() { return new VideoSpecification(320, 200, 4, 300000, 50000000, 64, 64000000, 4); }

        // [Constraint] Writes a real JPEG of a solid colour at the given size, stores it under `itemId` and returns its
        //   reference (length and SHA-256 of the exact bytes).
        internal EvidenceReference Image(string itemId, int width, int height, Color color)
        {
            byte[] bytes = Jpeg(width, height, color);
            Evidence.Store(itemId, bytes);
            return Reference(itemId, bytes);
        }

        internal static EvidenceReference Reference(string itemId, byte[] bytes)
        {
            using (var sha = new SHA256Managed())
                return new EvidenceReference(Execution, itemId, 1, "g1", bytes.Length, Hex(sha.ComputeHash(bytes)));
        }

        internal static byte[] Jpeg(int width, int height, Color color)
        {
            using (var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                using (Graphics graphics = Graphics.FromImage(bitmap)) graphics.Clear(color);
                using (var stream = new MemoryStream())
                {
                    bitmap.Save(stream, ImageFormat.Jpeg);
                    return stream.ToArray();
                }
            }
        }

        internal static JobFrame Frame(EvidenceReference item, long receipt, bool held)
        {
            return new JobFrame(item, new SourceOccurrence("occ-" + item.ItemId + "-" + receipt, null, Point(receipt), held, new ContentBinding(item.Length, item.Sha256)));
        }

        internal static JobWindow Window(string id, long from, long to, params JobFrame[] frames)
        {
            return new JobWindow(id, Point(from), Point(to), false, ImmutableArray.Create(frames), ImmutableArray<EvidenceGap>.Empty);
        }

        // [Constraint] A window whose two bounds carry the given Precision (100 ns units) and no Missing extent.
        internal static JobWindow WindowWithPrecision(string id, long from, long to, long precision, params JobFrame[] frames)
        {
            var start = new ObservationTime(Domain, true, from, from, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(precision));
            var end = new ObservationTime(Domain, true, to, to, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(precision));
            return new JobWindow(id, start, end, false, ImmutableArray.Create(frames), ImmutableArray<EvidenceGap>.Empty);
        }

        internal static JobWindow Window(string id, long from, long to, ImmutableArray<EvidenceGap> missing, params JobFrame[] frames)
        {
            return new JobWindow(id, Point(from), Point(to), false, ImmutableArray.Create(frames), missing);
        }

        // [Constraint] One missing-footage extent of a window: known (both ends SourceKnown) or unestablished.
        internal static EvidenceGap Missing(string gapId, long from, long to, bool known)
        {
            var obligation = new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            var start = new ObservationTime(Domain, known, from, from, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            var end = new ObservationTime(Domain, known, to, to, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            return new EvidenceGap(gapId, obligation, EvidenceRequirement.Required, GapKind.CaptureMissing, "window", start, end, "test extent");
        }

        internal EncodeJob Job(string jobId, params JobWindow[] windows)
        {
            return Job(jobId, Video(), windows);
        }

        internal EncodeJob Job(string jobId, VideoSpecification video, params JobWindow[] windows)
        {
            return Job(jobId, video, Capture(640, 400, 196608), windows);
        }

        internal EncodeJob Job(string jobId, VideoSpecification video, CaptureTerms capture, params JobWindow[] windows)
        {
            return new EncodeJob(Binding, new JobRef(Execution, jobId, "trigger-" + jobId, 7), ImmutableArray.Create(windows), video, capture, Locator(jobId));
        }

        // [Constraint] A frozen capture profile whose frame size and JPEG byte bound are the given ones; the other
        //   terms are the product profile's and are not read by the encoder.
        internal static CaptureTerms Capture(int frameWidth, int frameHeight, long maxJpegBytes)
        {
            return new CaptureTerms(TimeSpan.FromMilliseconds(250), frameWidth, frameHeight, 55, maxJpegBytes, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 1616, 50000000, 0, TimeSpan.FromSeconds(1), 64);
        }

        // [Constraint] The product size/bitrate (960x600,700000bit/s), default4fps or a case's accepted rate override.
        internal static VideoSpecification ProductVideo(int fps = 4) { return new VideoSpecification(960, 600, fps, 700000, 100663296, 64, 64000000, 4); }

        // [Constraint] Gap-only windows of the given durations (100 ns), each starting where the previous ended, so
        //   no Between segment is added and each window is exactly one sample.
        internal static JobWindow[] Durations(params long[] durations)
        {
            var windows = new JobWindow[durations.Length];
            long at = 1000000;
            for (int i = 0; i < durations.Length; i++)
            {
                windows[i] = Window("w" + i, at, at + durations[i]);
                at += durations[i];
            }
            return windows;
        }

        internal static ObservationTime Point(long tick)
        {
            return new ObservationTime(Domain, true, tick, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal static MonotonicCut Cut(TimeSpan bound) { return new MonotonicCut(TimeProvider.System.GetTimestamp(), bound); }

        // [Constraint] Begins, writes every interval in slices of at most a second, and finalizes, each under its own
        //   generous cut; returns the session's last outcome.
        internal EncodeOutcome EncodeWhole(EncodeJob job)
        {
            IEncodeSession session;
            EncodeStatus begun = Encoder.Begin(job, Cut(TimeSpan.FromSeconds(30)), CancellationToken.None, out session);
            if (begun != EncodeStatus.Started) throw new InvalidOperationException("Begin answered " + begun);
            for (int round = 0; round < 1000; round++)
            {
                EncodeSlice slice = session.EncodeFor(TimeSpan.FromSeconds(1), Cut(TimeSpan.FromSeconds(30)), CancellationToken.None);
                if (slice.Status != EncodeStatus.Started) throw new InvalidOperationException("EncodeFor answered " + slice.Status);
                if (slice.AllFramesWritten) return session.Finalize(Cut(TimeSpan.FromSeconds(30)), CancellationToken.None);
            }
            throw new InvalidOperationException("the encode did not finish in 1000 slices");
        }

        // [Constraint] This host's actual free-disk call (GetDiskFreeSpaceExW, the call the real host reader makes) for
        //   a directory: Observed bytes free to the caller when it succeeds, Unavailable when it fails (a directory that
        //   does not exist answers ERROR_PATH_NOT_FOUND).
        internal static Measured<long> FreeDisk(string directory)
        {
            ulong free, total, totalFree;
            return GetDiskFreeSpaceEx(directory, out free, out total, out totalFree) ? new Measured<long>(Disposition.Observed, (long)free) : new Measured<long>(Disposition.Unavailable, 0);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetDiskFreeSpaceExW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetDiskFreeSpaceEx(string directory, out ulong freeToCaller, out ulong total, out ulong totalFree);

        internal static string Hex(byte[] digest)
        {
            var text = new StringBuilder(digest.Length * 2);
            foreach (byte b in digest) text.Append(b.ToString("x2"));
            return text.ToString();
        }

        public void Dispose()
        {
            Evidence.Release();
            EncoderRetirement retired = Encoder.Retire(Cut(RetireBound), CancellationToken.None);
            if (retired.Status != EncoderRetirementStatus.Retired) throw new InvalidOperationException("the encoder did not retire: " + retired.Status);
            if (!_retainEvidence) Directory.Delete(Root, true);
        }
    }
}
