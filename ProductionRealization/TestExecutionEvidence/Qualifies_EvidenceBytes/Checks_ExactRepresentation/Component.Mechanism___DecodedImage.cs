//◆ Scope: Owns one outstanding platform JPEG decode on its native thread.
//◆ Best-known arts: thread affinity; structured resource lifetime.
//◇ Minimal sufficiency: one decode at a time; no decoder pool.
using System;
using System.Runtime.InteropServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    //◆ Invariant:    The dedicated thread owns GDI+ from startup to retirement and shuts it down only after releasing
    //◆               its acquired objects.
    internal sealed class DecodedImage : IDecodedImage
    {
        private static readonly Guid JpegRaw = new Guid("b96b3cae-0728-11d3-9d7b-0000f81ef32e");
        private static readonly Guid PngRaw = new Guid("b96b3caf-0728-11d3-9d7b-0000f81ef32e");
        private static readonly Guid GifRaw = new Guid("b96b3cb0-0728-11d3-9d7b-0000f81ef32e");
        private static readonly Guid BmpRaw = new Guid("b96b3cab-0728-11d3-9d7b-0000f81ef32e");
        private const uint ImageLockModeRead = 1;
        private const int PixelFormat32bppArgb = 0x26200A;

        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private Thread _owner;
        private Work _pending;
        private Work _held;
        private bool _retiring = false;
        private bool _joined;
        //◆ Invariant:    An unestablished release leaves the owner holding its startup token and any surviving image or
        //◆               stream for the life of the process. That custody prevents new decode, release replay and GDI+
        //◆               shutdown.
        private IntPtr _strandedImage;
        private IntPtr _strandedStream;
        private IntPtr _strandedToken;

        internal DecodedImage(TimeProvider time)
        {
            _time = time;
        }

        public ImageDecodeFacts Decode(byte[] bytes, MonotonicCut cut, CancellationToken cancellation)
        {
            Work work;
            lock (_gate)
            {
                if (_retiring || _strandedToken != IntPtr.Zero) return Facts(ImageDecodeStatus.Unavailable);
                if (_held != null)
                {
                    if (!_held.Done) return Facts(ImageDecodeStatus.Busy);
                    _held = null;
                }
                CutEnd admitted = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (admitted == CutEnd.Expired) return Facts(ImageDecodeStatus.Expired);
                if (admitted == CutEnd.Withdrawn || bytes == null) return Facts(ImageDecodeStatus.Unavailable);
                if (_owner == null)
                {
                    _owner = new Thread(Own) { IsBackground = true, Name = "Mega decoded image owner" };
                    _owner.Start();
                }
                work = new Work(bytes, cut, cancellation);
                _held = work;
                _pending = work;
                Monitor.PulseAll(_gate);
            }
            using (cancellation.Register(Wake))
            {
                lock (_gate)
                {
                    while (!work.Done)
                    {
                        TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
                        if (remaining <= TimeSpan.Zero || cancellation.IsCancellationRequested) return Facts(ImageDecodeStatus.Unfinished);
                        Monitor.Wait(_gate, Bounded(remaining));
                    }
                    //◆ Duty:
                    //◆   Actor:      A decode caller leaving with its own facts.
                    //◆   Do:         Release the slot only while it still holds this call's work. A newer admitted
                    //◆               decode owns it by then, and clearing that would let a third caller past the
                    //◆               one-outstanding-decode gate on Surface.Required___DecodedImage.
                    if (ReferenceEquals(_held, work)) _held = null;
                    return work.Result;
                }
            }
        }

        //◆ Duty:
        //◆   When:       Before this call reads its own cut.
        //◆   Actor:      The decoder's retirement operation.
        //◆   Do:         Close admission and wake the owner, so a lapsed or withdrawn observation describes only the
        //◆               join and custody. IDecodedImage owns that admission promise.
        //◆ BoundInference:
        //◆   From:       Retirement of an owner that never started.
        //◆   Warrants:   Retired regardless of the caller's cut.
        //◆ Duty:
        //◆   Actor:      The decoder's retirement operation.
        //◆   Do:         Report Owed if the wait to join lapses or is withdrawn. After an observed join, recheck this
        //◆               call's cut and token, elapsed first, before reporting Failed for stranded custody or Retired
        //◆               after clean teardown.
        public DecodeRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            Thread owner;
            lock (_gate)
            {
                _retiring = true;
                Monitor.PulseAll(_gate);
                if (_owner == null) return DecodeRetirement.Retired;
                CutEnd admitted = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (admitted == CutEnd.Expired) return DecodeRetirement.Expired;
                if (_joined)
                {
                    if (admitted == CutEnd.Withdrawn) return DecodeRetirement.Owed;
                    return _strandedToken == IntPtr.Zero ? DecodeRetirement.Retired : DecodeRetirement.Failed;
                }
                owner = _owner;
            }
            while (true)
            {
                TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
                if (remaining <= TimeSpan.Zero || cancellation.IsCancellationRequested) return DecodeRetirement.Owed;
                if (!owner.Join(Bounded(remaining))) continue;
                bool stranded;
                lock (_gate)
                {
                    _joined = true;
                    stranded = _strandedToken != IntPtr.Zero;
                }
                CutEnd ended = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (ended == CutEnd.Expired) return DecodeRetirement.Expired;
                if (ended == CutEnd.Withdrawn) return DecodeRetirement.Owed;
                return stranded ? DecodeRetirement.Failed : DecodeRetirement.Retired;
            }
        }

        private static TimeSpan Bounded(TimeSpan remaining)
        {
            TimeSpan interval = MonotonicCut.ArmInterval(remaining);
            TimeSpan longest = TimeSpan.FromMilliseconds(int.MaxValue);
            return interval > longest ? longest : interval;
        }

        private void Wake()
        {
            lock (_gate) Monitor.PulseAll(_gate);
        }

        private void Own()
        {
            IntPtr token = IntPtr.Zero;
            bool started = false;
            bool tried = false;
            while (true)
            {
                Work work;
                lock (_gate)
                {
                    while (_pending == null && !_retiring) Monitor.Wait(_gate);
                    if (_pending == null) break;
                    work = _pending;
                    _pending = null;
                }
                ImageDecodeFacts facts = Refused(work);
                if (facts == null)
                {
                    if (!tried)
                    {
                        tried = true;
                        started = Start(out token);
                    }
                    facts = started ? Measure(work, token) : Facts(ImageDecodeStatus.Unavailable);
                }
                lock (_gate)
                {
                    work.Finish(facts);
                    Monitor.PulseAll(_gate);
                }
            }
            if (started && !Stranded()) GdiplusShutdown(token);
            lock (_gate)
            {
                Monitor.PulseAll(_gate);
            }
        }

        //◆ Duty:
        //◆   When:       Before each new native submission, including platform startup.
        //◆   Actor:      The decoder owner.
        //◆   Do:         Check the work's original cut and token, elapsed first. Cleanup of acquired resources proceeds
        //◆               independently of that check.
        private ImageDecodeFacts Refused(Work work)
        {
            CutEnd end = work.Cut.End(_time.GetElapsedTime(work.Cut.EntryTimestamp), work.Cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Facts(ImageDecodeStatus.Expired);
            if (end == CutEnd.Withdrawn) return Facts(ImageDecodeStatus.Unavailable);
            return null;
        }

        private bool Stranded()
        {
            lock (_gate) return _strandedToken != IntPtr.Zero || _strandedImage != IntPtr.Zero || _strandedStream != IntPtr.Zero;
        }

        private void Strand(IntPtr image, IntPtr stream, IntPtr token)
        {
            lock (_gate)
            {
                if (_strandedToken == IntPtr.Zero)
                {
                    _strandedImage = image;
                    _strandedStream = stream;
                    _strandedToken = token;
                }
                Monitor.PulseAll(_gate);
            }
        }

        private static bool Start(out IntPtr token)
        {
            token = IntPtr.Zero;
            var input = new StartupInput { GdiplusVersion = 1 };
            try
            {
                return GdiplusStartup(out token, ref input, IntPtr.Zero) == 0;
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException)
            {
                return false;
            }
        }

        //◆ BoundInference:
        //◆   From:       GDI+ format and size queries and a successful read-only pixel lock on the exact bytes.
        //◆   Warrants:   Decoded format and dimensions for that candidate.
        //◆   LeavesOpen: Integrity of the JPEG entropy stream.
        //◇ CiteReliedOnFact:
        //◇   Source:     Observed GDI+ behavior with an intact SOI/EOI frame.
        //◇   Fact:       GDI+ can accept truncated or corrupt JPEG entropy data.
        private ImageDecodeFacts Measure(Work work, IntPtr token)
        {
            IntPtr stream = IntPtr.Zero;
            IntPtr image = IntPtr.Zero;
            var locked = new Locked();
            bool holding = false;
            try
            {
                ImageDecodeFacts refused = Refused(work);
                if (refused != null) return refused;
                byte[] bytes = work.Bytes;
                stream = SHCreateMemStream(bytes, (uint)bytes.Length);
                if (stream == IntPtr.Zero) return Facts(ImageDecodeStatus.Unavailable);
                refused = Refused(work);
                if (refused != null) return refused;
                int status = GdipCreateBitmapFromStream(stream, out image);
                if (status != 0) return Facts(DecoderFailure.OfStatus(status));
                if (image == IntPtr.Zero) return Facts(ImageDecodeStatus.Unavailable);
                refused = Refused(work);
                if (refused != null) return refused;
                Guid raw;
                status = GdipGetImageRawFormat(image, out raw);
                if (status != 0) return Facts(DecoderFailure.OfStatus(status));
                refused = Refused(work);
                if (refused != null) return refused;
                uint width;
                status = GdipGetImageWidth(image, out width);
                if (status != 0) return Facts(DecoderFailure.OfStatus(status));
                refused = Refused(work);
                if (refused != null) return refused;
                uint height;
                status = GdipGetImageHeight(image, out height);
                if (status != 0) return Facts(DecoderFailure.OfStatus(status));
                if (width > int.MaxValue || height > int.MaxValue) return Facts(ImageDecodeStatus.Undecodable);
                refused = Refused(work);
                if (refused != null) return refused;
                var area = new Area { Width = (int)width, Height = (int)height };
                status = GdipBitmapLockBits(image, ref area, ImageLockModeRead, PixelFormat32bppArgb, ref locked);
                if (status != 0) return Facts(DecoderFailure.OfStatus(status));
                holding = true;
                return new ImageDecodeFacts(ImageDecodeStatus.Decoded, (int)width, (int)height, FormatName(raw));
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
            {
                return Facts(ImageDecodeStatus.Unavailable);
            }
            catch (Exception)
            {
                return Facts(DecoderFailure.OfException());
            }
            finally
            {
                Release(image, stream, token, holding, ref locked);
            }
        }

        //◆ Duty:
        //◆   Actor:      The decoder owner.
        //◆   Do:         Give back the pixel lock, image and stream in that order, even after the cut. Honor unlock and
        //◆               dispose statuses. If a release fails or escapes, keep the resources that still stand and do
        //◆               not release a dependency beneath them.
        //◆ BoundInference:
        //◆   From:       A decode with an unestablished release.
        //◆   Warrants:   Retirement reports the cleanup uncertainty. The decode's own observed facts remain as
        //◆               established.
        private void Release(IntPtr image, IntPtr stream, IntPtr token, bool holding, ref Locked locked)
        {
            try
            {
                if (holding && GdipBitmapUnlockBits(image, ref locked) != 0)
                {
                    Strand(image, stream, token);
                    return;
                }
                if (image != IntPtr.Zero)
                {
                    if (GdipDisposeImage(image) != 0)
                    {
                        Strand(image, stream, token);
                        return;
                    }
                    image = IntPtr.Zero;
                }
                if (stream != IntPtr.Zero) Marshal.Release(stream);
            }
            catch (Exception)
            {
                Strand(image, stream, token);
            }
        }

        private static string FormatName(Guid raw)
        {
            if (raw == JpegRaw) return JpegFacts.DecodedFormat;
            if (raw == PngRaw) return "png";
            if (raw == GifRaw) return "gif";
            if (raw == BmpRaw) return "bmp";
            return "other";
        }

        private static ImageDecodeFacts Facts(ImageDecodeStatus status)
        {
            return new ImageDecodeFacts(status, 0, 0, null);
        }

        private sealed class Work
        {
            internal Work(byte[] bytes, MonotonicCut cut, CancellationToken cancellation)
            {
                Bytes = bytes;
                Cut = cut;
                Cancellation = cancellation;
            }
            internal byte[] Bytes { get; }
            internal MonotonicCut Cut { get; }
            internal CancellationToken Cancellation { get; }
            internal bool Done { get; private set; }
            internal ImageDecodeFacts Result { get; private set; }

            internal void Finish(ImageDecodeFacts result)
            {
                Result = result;
                Done = true;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct StartupInput
        {
            public uint GdiplusVersion;
            public IntPtr DebugEventCallback;
            public int SuppressBackgroundThread;
            public int SuppressExternalCodecs;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Area
        {
            public int X;
            public int Y;
            public int Width;
            public int Height;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Locked
        {
            public int Width;
            public int Height;
            public int Stride;
            public int PixelFormat;
            public IntPtr Scan0;
            public IntPtr Reserved;
        }

        [DllImport("gdiplus.dll")] private static extern int GdiplusStartup(out IntPtr token, ref StartupInput input, IntPtr output);
        [DllImport("gdiplus.dll")] private static extern void GdiplusShutdown(IntPtr token);
        [DllImport("gdiplus.dll")] private static extern int GdipCreateBitmapFromStream(IntPtr stream, out IntPtr bitmap);
        [DllImport("gdiplus.dll")] private static extern int GdipGetImageRawFormat(IntPtr image, out Guid format);
        [DllImport("gdiplus.dll")] private static extern int GdipGetImageWidth(IntPtr image, out uint width);
        [DllImport("gdiplus.dll")] private static extern int GdipGetImageHeight(IntPtr image, out uint height);
        [DllImport("gdiplus.dll")] private static extern int GdipBitmapLockBits(IntPtr bitmap, ref Area rect, uint flags, int format, ref Locked data);
        [DllImport("gdiplus.dll")] private static extern int GdipBitmapUnlockBits(IntPtr bitmap, ref Locked data);
        [DllImport("gdiplus.dll")] private static extern int GdipDisposeImage(IntPtr image);
        [DllImport("shlwapi.dll")] private static extern IntPtr SHCreateMemStream(byte[] init, uint size);
    }
}
