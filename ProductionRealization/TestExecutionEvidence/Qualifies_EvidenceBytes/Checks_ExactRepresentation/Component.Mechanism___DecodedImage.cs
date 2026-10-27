// ◆ Platform JPEG decoder on its own native owner thread; one outstanding decode; reports measured facts only.
using System;
using System.Runtime.InteropServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    // [Constraint] the platform decoder is GDI+ (gdiplus.dll), driven only from this instance's owner thread: the
    //   thread starts at the first admitted Decode, starts GDI+ there before its first decode, and shuts GDI+ down
    //   there when retirement finds no decode pending; then it ends. A decode creates the image from an in-memory
    //   stream of the exact bytes, reads its raw format and size, and locks its pixels so the decoder processes the
    //   image. A failed step's status is judged by DecoderFailure (only the defective-data status is Undecodable;
    //   any other status, and any unexpected exception, is Unavailable), and the work is always finished. A width or
    //   height beyond Int32 is Undecodable. The facts established are format and dimensions only: GDI+ answers
    //   Decoded for truncated or corrupt entropy data inside an intact SOI/EOI frame, so JPEG integrity rests on
    //   JpegFacts' frame and the producer digest, not on this decode. GDI+ that cannot start, or a missing platform
    //   entry point, is Unavailable. Format names: JpegFacts.DecodedFormat for JPEG, "png", "gif", "bmp", otherwise
    //   "other".
    // [Constraint] Decode checks the original cut and cancellation, elapsed first, before submitting (Expired, or
    //   Unavailable when withdrawn), then waits for the owner thread within the cut; when the cut lapses or the caller
    //   withdraws first it answers Unfinished and the decode keeps the slot until it returns. Retire waits within its
    //   cut for any held decode and the teardown; withdrawal or a lapse while the owner thread still acts answers
    //   Owed; a cut already lapsed on entry establishes nothing (Expired) unless the decoder never started.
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
        private bool _retiring;
        private bool _tornDown;

        internal DecodedImage(TimeProvider time)
        {
            _time = time;
        }

        public ImageDecodeFacts Decode(byte[] bytes, MonotonicCut cut, CancellationToken cancellation)
        {
            Work work;
            lock (_gate)
            {
                if (_retiring) return Facts(ImageDecodeStatus.Unavailable);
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
                work = new Work(bytes);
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
                    _held = null;
                    return work.Result;
                }
            }
        }

        public DecodeRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _retiring = true;
                Monitor.PulseAll(_gate);
                if (_owner == null || _tornDown) return DecodeRetirement.Retired;
                if (cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp))) return DecodeRetirement.Expired;
            }
            using (cancellation.Register(Wake))
            {
                lock (_gate)
                {
                    while (!_tornDown)
                    {
                        TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
                        if (remaining <= TimeSpan.Zero || cancellation.IsCancellationRequested) return DecodeRetirement.Owed;
                        Monitor.Wait(_gate, Bounded(remaining));
                    }
                    return DecodeRetirement.Retired;
                }
            }
        }

        // [Constraint] a wake interval for the remaining cut within Monitor.Wait's range; every wake rechecks elapsed
        //   time first.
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
                if (!tried)
                {
                    tried = true;
                    started = Start(out token);
                }
                ImageDecodeFacts facts = started ? Measure(work.Bytes) : Facts(ImageDecodeStatus.Unavailable);
                lock (_gate)
                {
                    work.Finish(facts);
                    Monitor.PulseAll(_gate);
                }
            }
            if (started) GdiplusShutdown(token);
            lock (_gate)
            {
                _tornDown = true;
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

        private static ImageDecodeFacts Measure(byte[] bytes)
        {
            IntPtr stream = IntPtr.Zero;
            IntPtr image = IntPtr.Zero;
            try
            {
                stream = SHCreateMemStream(bytes, (uint)bytes.Length);
                if (stream == IntPtr.Zero) return Facts(ImageDecodeStatus.Unavailable);
                int status = GdipCreateBitmapFromStream(stream, out image);
                if (status != 0) return Facts(DecoderFailure.OfStatus(status));
                if (image == IntPtr.Zero) return Facts(ImageDecodeStatus.Unavailable);
                Guid raw;
                uint width;
                uint height;
                status = GdipGetImageRawFormat(image, out raw);
                if (status == 0) status = GdipGetImageWidth(image, out width);
                else width = 0;
                if (status == 0) status = GdipGetImageHeight(image, out height);
                else height = 0;
                if (status != 0) return Facts(DecoderFailure.OfStatus(status));
                if (width > int.MaxValue || height > int.MaxValue) return Facts(ImageDecodeStatus.Undecodable);
                var area = new Area { Width = (int)width, Height = (int)height };
                var locked = new Locked();
                status = GdipBitmapLockBits(image, ref area, ImageLockModeRead, PixelFormat32bppArgb, ref locked);
                if (status != 0) return Facts(DecoderFailure.OfStatus(status));
                GdipBitmapUnlockBits(image, ref locked);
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
                if (image != IntPtr.Zero) GdipDisposeImage(image);
                if (stream != IntPtr.Zero) Marshal.Release(stream);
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
            internal Work(byte[] bytes) { Bytes = bytes; }
            internal byte[] Bytes { get; }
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
