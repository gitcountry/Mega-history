//◆ Owns one outstanding platform JPEG decode on its native thread.
//◆ Best-known arts: thread affinity; structured resource lifetime.
//◇ Minimal sufficiency: one decode at a time; no decoder pool.
using System;
using System.Runtime.InteropServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    //◆ the platform decoder is GDI+ (gdiplus.dll), driven only from this instance's owner thread: the
    //◆  thread starts at the first admitted Decode, starts GDI+ there before its first decode, and shuts GDI+ down
    //◆  there when retirement finds no decode pending; then it ends. A decode creates the image from an in-memory
    //◆  stream of the exact bytes and reads its raw format and size. A failed step's status or exception is judged
    //◆  by DecoderFailure, and the work is always finished. A width or height beyond Int32 is Undecodable. The facts
    //◆  established are format and dimensions only. GDI+ that cannot start, or a missing platform entry point, is
    //◆  Unavailable. Format names: JpegFacts.DecodedFormat for JPEG, "png", "gif", "bmp", otherwise "other".
    //◆ Each submitted work carries the ORIGINAL cut and token of the call that was admitted, and the owner
    //◆  thread reads them again, elapsed first, before EVERY new native submission it makes: the platform
    //◆  startup, the memory stream, the image creation, each metadata read and the pixel lock. A work whose
    //◆  budget ended while it was queued starts nothing at all; an admitted step that finishes late carries
    //◆  nothing further; a caller still holding the slot authorizes none of it.
    //◆ Admission gates only NEW submissions. Whatever was already acquired is this owner's own to give
    //◆  back, and that release runs whatever the cut says. Each release's own returned status is read, and
    //◆  what the provider refuses to give up is retained exactly as it was left - see _strandedToken.
    //◇ A decode also locks the image's pixels, so the decoder processes the image.
    //◇ GDI+ answers Decoded for truncated or corrupt entropy data inside an intact SOI/EOI frame, so JPEG integrity
    //◇  rests on JpegFacts' frame and the producer digest, not on this decode.
    //◆ Decode checks the original cut and cancellation, elapsed first, before submitting (Expired, or
    //◆  Unavailable when withdrawn), then waits for the owner thread within the cut; when the cut lapses or the caller
    //◆  withdraws first it answers Unfinished and the decode keeps the slot until it returns. Retire waits within its
    //◆  cut for any held decode and the teardown; withdrawal or a lapse while the owner thread still acts answers
    //◆  Owed; a cut already lapsed on entry establishes nothing (Expired) unless the decoder never started.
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
        //◆ The owner thread's own observed termination. Kept so a later retirement needs no second join
        //◆  or release; it does not answer for that call's own cut.
        private bool _joined;
        //◆ What one release actually refused to give up, retained exactly as the provider left it: the
        //◆  startup token, and whatever image or stream still stands beneath it. While the token here is
        //◆  nonzero no decode is admitted, GDI+ is not shut down, no retirement claims Retired, and nothing
        //◆  uncertain is replayed. Only this process ending releases it.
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
                //◆ Unresolved native custody refuses new work for the same reason it refuses shutdown:
                //◆  nothing further is submitted over objects the provider would not give up.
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
                //◆ This call's OWN original cut and token travel with the work, so the owner thread
                //◆  admits every later native submission against the same budget that admitted this one -
                //◆  never against a fresh one, and never on the strength of this caller still waiting.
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
                    _held = null;
                    return work.Result;
                }
            }
        }

        //◆ Never started: nothing native to join, so Retired at once regardless of the cut - the one
        //◆  exception to elapsed-first, because there is nothing here for it to be about.
        //◆ Unresolved native custody: Owed for as long as this process runs, and closing that admission
        //◆  wakes the owner so an idle thread can still end while those resources stay owed.
        //◆ Otherwise this call's own cut is read, elapsed first, whether the owner must still be joined
        //◆  here or its termination is already an established fact: lapsed is Expired, withdrawn is Owed,
        //◆  live is Retired. The kept join spares a second release; it never outranks a budget.
        //◆ Entry-Expired closes no admission, so a later call with a fresh budget can still retire this
        //◆  owner. Any other outcome closes admission (a later Decode answers Unavailable).
        //◆ The first successful Join is rechecked against the SAME cut and token before any terminal,
        //◆  because the bounded wake rounds a part millisecond upward.
        public DecodeRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            Thread owner;
            lock (_gate)
            {
                if (_owner == null)
                {
                    _retiring = true;
                    return DecodeRetirement.Retired;
                }
                if (_strandedToken != IntPtr.Zero)
                {
                    _retiring = true;
                    Monitor.PulseAll(_gate);
                    return DecodeRetirement.Owed;
                }
                CutEnd admitted = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (admitted == CutEnd.Expired) return DecodeRetirement.Expired;
                if (_joined)
                {
                    if (admitted == CutEnd.Withdrawn) return DecodeRetirement.Owed;
                    return DecodeRetirement.Retired;
                }
                owner = _owner;
                _retiring = true;
                Monitor.PulseAll(_gate);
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
                if (stranded) return DecodeRetirement.Owed;
                CutEnd ended = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (ended == CutEnd.Expired) return DecodeRetirement.Expired;
                if (ended == CutEnd.Withdrawn) return DecodeRetirement.Owed;
                return DecodeRetirement.Retired;
            }
        }

        //◆ a wake interval for the remaining cut within Monitor.Wait's range; every wake rechecks elapsed
        //◆  time first.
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
                //◆ The platform startup is itself a native submission, so it is admitted against this
                //◆  work's own original cut and token like every other - a queued work whose budget ended
                //◆  before this thread first ran starts nothing at all.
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
            //◆ GDI+ requires its objects gone before shutdown, so retained custody keeps this token alive
            //◆  deliberately. This thread still ends; what it leaves is owed, not hidden.
            if (started && !Stranded()) GdiplusShutdown(token);
            lock (_gate)
            {
                Monitor.PulseAll(_gate);
            }
        }

        //◆ null while this work's OWN original cut and token still admit a new native submission;
        //◆  otherwise the facts to answer with, elapsed first. It gates only new submissions: cleanup of what
        //◆  is already acquired is this owner's own obligation and runs whatever this answers.
        private ImageDecodeFacts Refused(Work work)
        {
            CutEnd end = work.Cut.End(_time.GetElapsedTime(work.Cut.EntryTimestamp), work.Cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Facts(ImageDecodeStatus.Expired);
            if (end == CutEnd.Withdrawn) return Facts(ImageDecodeStatus.Unavailable);
            return null;
        }

        //◆ Whether this owner still holds something a release actually refused to give up.
        private bool Stranded()
        {
            lock (_gate) return _strandedToken != IntPtr.Zero || _strandedImage != IntPtr.Zero || _strandedStream != IntPtr.Zero;
        }

        //◆ Retains, once, exactly what a refusing release left behind, so it is neither released again on
        //◆  an unknown effect nor quietly dropped. The first such release is the one this owner keeps.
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

        //◆ Every call below that submits NEW native work is preceded by this work's own original cut and
        //◆  token, elapsed first - the memory stream, the image creation, EACH metadata read and the pixel
        //◆  lock - because an admitted step can itself finish late and must not carry the next one.
        //◆ Whatever was acquired is released in Release whatever this answers, cut or no cut.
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

        //◆ Gives back exactly what this decode acquired, in the order the provider's own ownership
        //◆  requires, reading each release's own returned status instead of assuming it:
        //◆  - a nonzero unlock leaves the bits possibly still held, so the image is NOT disposed beneath
        //◆    them and both it and its stream are retained;
        //◆  - a nonzero dispose leaves the image possibly still alive, so the stream the bitmap holds is NOT
        //◆    released beneath it and both are retained;
        //◆  - a release that escapes instead of answering retains whatever still stands at that point.
        //◆ Nothing refused is asked again, and the decode's own facts stay as they were: only retirement
        //◆  speaks for cleanup uncertainty.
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
                    //◆ Established gone, so it is no longer this owner's to retain or report: only what
                    //◆  still stands reaches the record below.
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
            //◆ The ORIGINAL cut and token of the call that was admitted, carried across the queue so the
            //◆  owner thread admits every later native submission against the same budget - never a fresh one.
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
