//◆ Scope:        Decode MP4 into NV12 samples with provider-negotiated geometry for independent observation.
//◆ Best-known arts: round-trip oracle; real Media Foundation decoding; documented 2D-buffer contiguous copy.
//◇ Minimal sufficiency: one owned reader and the standard buffer APIs; no media abstraction or format inference.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Invariant:    A decoded frame set reports the delivered coded size, stride, chroma offset and visible origin. A
    //◆               case cannot infer those values from buffer length or from the type before the first sample.
    internal sealed class DecodedNv12
    {
        internal DecodedNv12(List<byte[]> frames, int codedWidth, int codedHeight, int stride, long chromaAt,
            int visibleLeft, int visibleTop, int visibleWidth, int visibleHeight,
            bool apertureReported, bool contiguousCopy, string observed)
        {
            Frames = frames;
            CodedWidth = codedWidth;
            CodedHeight = codedHeight;
            Stride = stride;
            ChromaAt = chromaAt;
            VisibleLeft = visibleLeft;
            VisibleTop = visibleTop;
            VisibleWidth = visibleWidth;
            VisibleHeight = visibleHeight;
            ApertureReported = apertureReported;
            ContiguousCopy = contiguousCopy;
            Observed = observed;
        }

        internal List<byte[]> Frames { get; }
        internal int CodedWidth { get; }
        internal int CodedHeight { get; }
        internal int Stride { get; }
        internal long ChromaAt { get; }
        //◆ Meaning:
        //◆   From:       The reported minimum display aperture, or MF_E_ATTRIBUTENOTFOUND.
        //◆   Warrants:   A reported aperture defines its visible origin and extent. A genuinely absent aperture uses
        //◆               the whole coded frame.
        //◆   Excludes:   Fallback for an invalid or unrepresentable reported aperture.
        internal int VisibleLeft { get; }
        internal int VisibleTop { get; }
        internal int VisibleWidth { get; }
        internal int VisibleHeight { get; }
        internal bool ApertureReported { get; }
        //◆ Meaning:
        //◆   From:       The contiguous-copy flag.
        //◆   Warrants:   IMF2DBuffer.ContiguousCopyTo supplied unpadded bytes when true. Otherwise the buffer offered
        //◆               no 2D interface and the negotiated stride applies.
        internal bool ContiguousCopy { get; }
        internal string Observed { get; }

        //◆ Invariant:    Luma coordinates are relative to the reported visible origin and use the actual stride.
        internal double Luma(byte[] frame, int x0, int x1, int y0, int y1)
        {
            long sum = 0;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++) sum += frame[(long)(VisibleTop + y) * Stride + VisibleLeft + x];
            return (double)sum / ((x1 - x0) * (y1 - y0));
        }

        //◆ Invariant:    U is component 0 and V is component 1. Each chroma sample covers 2 x 2 luma pixels in the
        //◆               visible region, addressed by actual plane offset and stride.
        internal double Chroma(byte[] frame, int component, int c0, int c1, int r0, int r1)
        {
            long sum = 0;
            for (int r = r0; r < r1; r++)
                for (int c = c0; c < c1; c++)
                    sum += frame[ChromaAt + (long)(VisibleTop / 2 + r) * Stride + (VisibleLeft / 2 + c) * 2 + component];
            return (double)sum / ((c1 - c0) * (r1 - r0));
        }
    }

    //◆ Scope:        Independently decode using this arrangement's own MFStartup, reader and cleanup on the calling
    //◆               thread.

    //◆ Duty:
    //◆   Actor:      The independent reader.
    //◆   Do:         Read the current type at the first delivered sample and every reported change, including a change
    //◆               without a sample. Release a superseded type as it is replaced.

    //◆ Invariant:    Use ContiguousCopyTo when available; otherwise require the reported default stride. Never infer
    //◆               the layout or accept an arbitrary buffer prefix by length alone.

    //◆ Duty:
    //◆   Actor:      The independent reader.
    //◆   Do:         Report geometry failure with the actual sample flags, coded size, format origin, stride, buffer
    //◆               pitch, aperture and contiguous length.
    internal sealed class IndependentNv12Decoder
    {
        private const int MfVersion = 0x00020070;
        private const uint FirstVideoStream = 0xFFFFFFFC;
        private const uint AllStreams = 0xFFFFFFFE;
        private const uint StreamError = 0x1;
        private const uint EndOfStream = 0x2;
        private const uint NativeMediaTypeChanged = 0x10;
        private const uint CurrentMediaTypeChanged = 0x20;
        private static readonly Guid MajorTypeKey = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
        private static readonly Guid SubtypeKey = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        private static readonly Guid FrameSizeKey = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");
        private static readonly Guid DefaultStrideKey = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
        private static readonly Guid DisplayApertureKey = new Guid("d7388766-18fe-48c6-a177-ee894867c8c4");
        private static readonly Guid Video = new Guid("73646976-0000-0010-8000-00AA00389B71");
        private static readonly Guid Nv12 = new Guid("3231564E-0000-0010-8000-00AA00389B71");

        private const int AttributeNotFound = unchecked((int)0xC00D36E6);

        private bool _started;
        private IMFSourceReader _reader;
        private IMFMediaType _requested;
        private IMFMediaType _current;
        private readonly List<string> _faults = new List<string>(4);
        private readonly List<object> _retained = new List<object>(2);
        private bool _currentAttempted, _requestedAttempted, _readerAttempted, _shutdownAttempted;

        private bool _formatEstablished;
        private string _formatSource = "never established";
        private int _codedWidth, _codedHeight;
        private int _declaredStride, _strideResult;
        private bool _apertureReported;
        private int _apertureResult;
        private bool _apertureFractional;
        private int _visibleLeft, _visibleTop, _visibleWidth, _visibleHeight;

        internal DecodedNv12 Decode(string path, int limit)
        {
            Check(MFStartup(MfVersion, 0), "MFStartup");
            _started = true;
            Check(MFCreateSourceReaderFromURL(path, IntPtr.Zero, out _reader), "MFCreateSourceReaderFromURL");
            Check(_reader.SetStreamSelection(AllStreams, false), "SetStreamSelection(all)");
            Check(_reader.SetStreamSelection(FirstVideoStream, true), "SetStreamSelection(video)");
            Check(MFCreateMediaType(out _requested), "MFCreateMediaType");
            Guid majorKey = MajorTypeKey, subtypeKey = SubtypeKey, major = Video, subtype = Nv12;
            Check(_requested.SetGUID(ref majorKey, ref major), "SetGUID(major)");
            Check(_requested.SetGUID(ref subtypeKey, ref subtype), "SetGUID(subtype)");
            Check(_reader.SetCurrentMediaType(FirstVideoStream, IntPtr.Zero, _requested), "SetCurrentMediaType");

            var frames = new List<byte[]>();
            bool contiguousCopy = false;
            int stride = 0;
            long chromaAt = 0;
            int collectedWidth = 0, collectedHeight = 0, collectedStride = 0;
            bool collectedApertureReported = false;
            int collectedVisibleLeft = 0, collectedVisibleTop = 0, collectedVisibleWidth = 0, collectedVisibleHeight = 0;
            uint flags = 0;
            while (frames.Count < limit)
            {
                uint actual;
                long timestamp;
                IMFSample sample;
                Check(_reader.ReadSample(FirstVideoStream, 0, out actual, out flags, out timestamp, out sample), "ReadSample");
                if (sample != null)
                {
                    //◆ Invariant:    A delivered sample enters custody before flag or format handling. The one finally
                    //◆               releases it once even when those checks fail.
                    IMFMediaBuffer buffer = null;
                    try
                    {
                        if ((flags & StreamError) != 0)
                            throw new InvalidOperationException("the source reader reported a stream error; "
                                + Facts(flags, -1));
                        if ((flags & CurrentMediaTypeChanged) != 0 || !_formatEstablished)
                        {
                            QueryFormat((flags & CurrentMediaTypeChanged) != 0
                                ? "asked again after MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED"
                                : "asked at the first delivered sample");
                            RequireCompatibleLayout(collectedWidth, collectedHeight, collectedStride,
                                collectedApertureReported, collectedVisibleLeft, collectedVisibleTop,
                                collectedVisibleWidth, collectedVisibleHeight, collectedStride, flags);
                        }
                        Check(sample.ConvertToContiguousBuffer(out buffer), "ConvertToContiguousBuffer");
                        var planar = buffer as IMF2DBuffer;
                        if (planar != null)
                        {
                            int length;
                            Check(planar.GetContiguousLength(out length), "GetContiguousLength");
                            long wanted = (long)_codedWidth * _codedHeight * 3 / 2;
                            if (length != wanted)
                                throw new InvalidOperationException("the decoder's contiguous length is "
                                    + length.ToString(CultureInfo.InvariantCulture) + ", not the "
                                    + wanted.ToString(CultureInfo.InvariantCulture)
                                    + " bytes its own current coded frame needs; " + Facts(flags, length));
                            var frame = new byte[length];
                            Check(planar.ContiguousCopyTo(frame, length), "ContiguousCopyTo");
                            frames.Add(frame);
                            contiguousCopy = true;
                            //◆ Meaning:
                            //◆   From:       A contiguous copy.
                            //◆   Warrants:   One unpadded coded frame whose luma pitch equals coded width and whose
                            //◆               chroma follows the luma plane.
                            stride = _codedWidth;
                            chromaAt = (long)_codedWidth * _codedHeight;
                        }
                        else
                        {
                            if (_strideResult < 0)
                                throw new InvalidOperationException("this buffer offers no IMF2DBuffer and the "
                                    + "current type reports no usable MF_MT_DEFAULT_STRIDE, so its row layout is "
                                    + "unestablished; " + Facts(flags, -1));
                            //◇ Reason:
                            //◇   Choice:     Refuse negative stride.
                            //◇   Because:    It addresses bottom-up rows, which this fixed oracle cannot measure
                            //◇               without representing the orientation.
                            if (_declaredStride < 0)
                                throw new InvalidOperationException("the reported stride is negative, so this "
                                    + "buffer's rows run bottom-up, which this oracle does not represent; "
                                    + Facts(flags, -1));
                            int rowPitch = _declaredStride;
                            if (rowPitch < _codedWidth)
                                throw new InvalidOperationException("the reported stride is narrower than the "
                                    + "current coded luma row; " + Facts(flags, -1));
                            IntPtr data;
                            int max, current;
                            Check(buffer.Lock(out data, out max, out current), "Lock");
                            bool unlockEstablished = false;
                            try
                            {
                                long needed = (long)rowPitch * _codedHeight * 3 / 2;
                                if (current != needed)
                                    throw new InvalidOperationException("the locked buffer holds "
                                        + current.ToString(CultureInfo.InvariantCulture) + " bytes, not the "
                                        + needed.ToString(CultureInfo.InvariantCulture)
                                        + " its reported stride and current coded height require; "
                                        + Facts(flags, current));
                                var frame = new byte[current];
                                Marshal.Copy(data, frame, 0, current);
                                frames.Add(frame);
                                stride = rowPitch;
                                chromaAt = (long)rowPitch * _codedHeight;
                            }
                            finally
                            {
                                //◆ Duty:
                                //◆   Actor:      The independent reader.
                                //◆   Do:         Attempt the matching unlock once even after primary failure. A failed
                                //◆               or thrown unlock retains the buffer in unresolved custody. Report it
                                //◆               beside the primary and never replay the unlock.
                                try
                                {
                                    int unlocked = buffer.Unlock();
                                    if (unlocked < 0) _faults.Add("decoder buffer Unlock returned 0x"
                                        + unlocked.ToString("x8", CultureInfo.InvariantCulture));
                                    else unlockEstablished = true;
                                }
                                catch (Exception failure)
                                {
                                    _faults.Add("decoder buffer Unlock threw: " + failure.Message);
                                }
                                if (!unlockEstablished) _retained.Add(buffer);
                            }
                        }
                    }
                    finally
                    {
                        if (!_retained.Contains(buffer)) ReleaseIndependent(buffer, "decoded buffer");
                        ReleaseIndependent(sample, "decoded sample");
                    }
                    if (collectedWidth == 0)
                    {
                        collectedWidth = _codedWidth;
                        collectedHeight = _codedHeight;
                        collectedStride = stride;
                        collectedApertureReported = _apertureReported;
                        collectedVisibleLeft = _visibleLeft;
                        collectedVisibleTop = _visibleTop;
                        collectedVisibleWidth = _visibleWidth;
                        collectedVisibleHeight = _visibleHeight;
                    }
                    else
                        RequireCompatibleLayout(collectedWidth, collectedHeight, collectedStride,
                            collectedApertureReported, collectedVisibleLeft, collectedVisibleTop,
                            collectedVisibleWidth, collectedVisibleHeight, stride, flags);
                }
                else
                {
                    if ((flags & StreamError) != 0)
                        throw new InvalidOperationException("the source reader reported a stream error; "
                            + Facts(flags, -1));
                    if ((flags & CurrentMediaTypeChanged) != 0)
                    {
                        QueryFormat("asked again after MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED");
                        RequireCompatibleLayout(collectedWidth, collectedHeight, collectedStride,
                            collectedApertureReported, collectedVisibleLeft, collectedVisibleTop,
                            collectedVisibleWidth, collectedVisibleHeight, collectedStride, flags);
                    }
                }
                if ((flags & EndOfStream) != 0) break;
            }
            if (stride == 0) { stride = _codedWidth; chromaAt = (long)_codedWidth * _codedHeight; }
            string observed = Facts(flags, -1)
                + (contiguousCopy ? "; bytes from IMF2DBuffer.ContiguousCopyTo"
                                  : frames.Count == 0 ? "; no sample delivered" : "; bytes from a locked buffer")
                + "; returned stride " + stride.ToString(CultureInfo.InvariantCulture)
                + "; chroma plane at " + chromaAt.ToString(CultureInfo.InvariantCulture);
            return new DecodedNv12(frames, _codedWidth, _codedHeight, stride, chromaAt,
                _visibleLeft, _visibleTop, _visibleWidth, _visibleHeight, _apertureReported, contiguousCopy, observed);
        }

        //◆ Duty:
        //◆   Actor:      The independent reader.
        //◆   Do:         Query the currently delivered type and record the geometry and its source. Refuse unavailable,
        //◆               malformed, fractional, out-of-frame or odd aperture geometry. Only MF_E_ATTRIBUTENOTFOUND
        //◆               permits coded-frame fallback.
        private void QueryFormat(string source)
        {
            ReleaseIndependent(_current, "superseded current media type");
            _current = null;
            Check(_reader.GetCurrentMediaType(FirstVideoStream, out _current), "GetCurrentMediaType");
            Guid frameSizeKey = FrameSizeKey;
            long packed;
            Check(_current.GetUINT64(ref frameSizeKey, out packed), "GetUINT64(MF_MT_FRAME_SIZE)");
            _codedWidth = (int)(packed >> 32);
            _codedHeight = (int)(packed & 0xFFFFFFFFL);
            Guid strideKey = DefaultStrideKey;
            _strideResult = _current.GetUINT32(ref strideKey, out _declaredStride);
            if (_strideResult < 0) _declaredStride = 0;
            _formatSource = source;
            _formatEstablished = true;
            if (_codedWidth < 1 || _codedHeight < 1)
                throw new InvalidOperationException("the decoder reported a coded frame of "
                    + _codedWidth.ToString(CultureInfo.InvariantCulture) + " x "
                    + _codedHeight.ToString(CultureInfo.InvariantCulture) + "; " + Facts(0, -1));

            _apertureReported = false;
            _apertureFractional = false;
            _visibleLeft = 0;
            _visibleTop = 0;
            _visibleWidth = _codedWidth;
            _visibleHeight = _codedHeight;
            Guid apertureKey = DisplayApertureKey;
            var area = new byte[16];
            int areaSize;
            _apertureResult = _current.GetBlob(ref apertureKey, area, area.Length, out areaSize);
            if (_apertureResult == AttributeNotFound)
            {
                return;
            }
            if (_apertureResult < 0)
                throw new InvalidOperationException("the minimum display aperture query is unavailable, "
                    + "which this oracle does not treat as absence; " + Facts(0, -1));
            if (areaSize < 16)
                throw new InvalidOperationException("the minimum display aperture blob is "
                    + areaSize.ToString(CultureInfo.InvariantCulture) + " bytes, not the 16 an MFVideoArea "
                    + "needs; " + Facts(0, -1));
            //◇ Assumption:
            //◇   Source:     Media Foundation MFVideoArea layout.
            //◇   Fact:       Each offset contains a 16-bit fraction and then a 16-bit integer. Two 32-bit dimensions
            //◇               follow. Visible origin can be inside the coded frame.
            int leftFraction = BitConverter.ToUInt16(area, 0);
            int topFraction = BitConverter.ToUInt16(area, 4);
            int left = BitConverter.ToInt16(area, 2);
            int top = BitConverter.ToInt16(area, 6);
            int areaWidth = BitConverter.ToInt32(area, 8);
            int areaHeight = BitConverter.ToInt32(area, 12);
            _apertureFractional = leftFraction != 0 || topFraction != 0;
            if (_apertureFractional)
                throw new InvalidOperationException("the minimum display aperture has a fractional origin, "
                    + "which this oracle does not represent; " + Facts(0, -1));
            if (left < 0 || top < 0 || areaWidth <= 0 || areaHeight <= 0
                || left + areaWidth > _codedWidth || top + areaHeight > _codedHeight)
                throw new InvalidOperationException("the minimum display aperture does not describe a region "
                    + "inside its own coded frame; " + Facts(0, -1));
            //◇ Reason:
            //◇   Choice:     Reject an odd visible origin.
            //◇   Because:    Chroma addressing would floor to an adjacent luma pair without interpolation.
            if ((left & 1) != 0 || (top & 1) != 0)
                throw new InvalidOperationException("the minimum display aperture origin ("
                    + left.ToString(CultureInfo.InvariantCulture) + ","
                    + top.ToString(CultureInfo.InvariantCulture)
                    + ") is odd, which this oracle's chroma addressing cannot represent; " + Facts(0, -1));
            _visibleLeft = left;
            _visibleTop = top;
            _visibleWidth = areaWidth;
            _visibleHeight = areaHeight;
            _apertureReported = true;
        }

        //◆ Invariant:    Once a frame is collected, all later observations must agree on coded size, stride, aperture
        //◆               presence and visible region. Check on each type change and actual sample stride. With no new
        //◆               sample, compare using the already collected stride.
        private void RequireCompatibleLayout(int collectedWidth, int collectedHeight, int collectedStride,
            bool collectedApertureReported, int collectedVisibleLeft, int collectedVisibleTop,
            int collectedVisibleWidth, int collectedVisibleHeight, int stride, uint flags)
        {
            if (collectedWidth == 0) return;
            if (collectedWidth == _codedWidth && collectedHeight == _codedHeight && collectedStride == stride
                && collectedApertureReported == _apertureReported && collectedVisibleLeft == _visibleLeft
                && collectedVisibleTop == _visibleTop && collectedVisibleWidth == _visibleWidth
                && collectedVisibleHeight == _visibleHeight)
                return;
            throw new InvalidOperationException("the decoder changed its layout part way through this set: "
                + "frame(s) were already collected at " + collectedWidth.ToString(CultureInfo.InvariantCulture)
                + "x" + collectedHeight.ToString(CultureInfo.InvariantCulture) + " stride "
                + collectedStride.ToString(CultureInfo.InvariantCulture) + "; " + Facts(flags, -1));
        }

        private string Facts(uint flags, long contiguousLength)
        {
            string names = string.Empty;
            if ((flags & StreamError) != 0) names += " ERROR";
            if ((flags & EndOfStream) != 0) names += " ENDOFSTREAM";
            if ((flags & NativeMediaTypeChanged) != 0) names += " NATIVEMEDIATYPECHANGED";
            if ((flags & CurrentMediaTypeChanged) != 0) names += " CURRENTMEDIATYPECHANGED";
            return "ReadSample flags 0x" + flags.ToString("x8", CultureInfo.InvariantCulture)
                + (names.Length == 0 ? string.Empty : " (" + names.Trim() + ")")
                + "; current coded size " + _codedWidth.ToString(CultureInfo.InvariantCulture) + "x"
                + _codedHeight.ToString(CultureInfo.InvariantCulture)
                + "; format " + _formatSource
                + "; MF_MT_DEFAULT_STRIDE " + (_strideResult >= 0
                    ? _declaredStride.ToString(CultureInfo.InvariantCulture)
                    : Missing(_strideResult))
                + "; aperture " + (_apertureReported
                    ? _visibleWidth.ToString(CultureInfo.InvariantCulture) + "x"
                        + _visibleHeight.ToString(CultureInfo.InvariantCulture) + " at "
                        + _visibleLeft.ToString(CultureInfo.InvariantCulture) + ","
                        + _visibleTop.ToString(CultureInfo.InvariantCulture)
                    : _apertureFractional ? "reported with a fractional origin, which is unsupported here"
                        : Missing(_apertureResult))
                + "; contiguous length " + (contiguousLength >= 0
                    ? contiguousLength.ToString(CultureInfo.InvariantCulture) : "not read");
        }

        //◆ Meaning:
        //◆   From:       MF_E_ATTRIBUTENOTFOUND from an attribute query.
        //◆   Warrants:   The current type omits the attribute. Any other failure establishes only an unavailable query.
        private static string Missing(int hresult)
        {
            return (hresult == AttributeNotFound ? "absent" : "unavailable")
                + " (0x" + hresult.ToString("x8", CultureInfo.InvariantCulture) + ")";
        }

        //◆ Duty:
        //◆   Actor:      The independent reader.
        //◆   Do:         Attempt every owned release and platform shutdown once, even if another fails. Retain an
        //◆               unestablished release without replay and report the cleanup evidence alongside the primary
        //◆               failure.
        internal string[] Release()
        {
            if (!_currentAttempted) { _currentAttempted = true; ReleaseIndependent(_current, "current media type"); _current = null; }
            if (!_requestedAttempted) { _requestedAttempted = true; ReleaseIndependent(_requested, "requested media type"); _requested = null; }
            if (!_readerAttempted) { _readerAttempted = true; ReleaseIndependent(_reader, "source reader"); _reader = null; }
            if (_started && !_shutdownAttempted)
            {
                _shutdownAttempted = true;
                try
                {
                    int shutdown = MFShutdown();
                    if (shutdown < 0) _faults.Add("independent decoder MFShutdown returned 0x"
                        + shutdown.ToString("x8", CultureInfo.InvariantCulture));
                    else _started = false;
                }
                catch (Exception failure)
                {
                    _faults.Add("independent decoder MFShutdown threw: " + failure.Message);
                }
            }
            return _faults.ToArray();
        }

        //◆ Meaning:
        //◆   From:       Unsettled decoder custody.
        //◆   Warrants:   A reference or started platform whose release remains unestablished. The arrangement keeps the
        //◆               decoder registered.
        internal bool Unsettled()
        {
            return _retained.Count != 0 || _started || _current != null || _requested != null || _reader != null;
        }

        private void ReleaseIndependent(object reference, string what)
        {
            if (reference == null) return;
            try { Marshal.ReleaseComObject(reference); }
            catch (Exception failure)
            {
                _faults.Add("independent decoder could not release its " + what + ": " + failure.Message);
                _retained.Add(reference);
            }
        }

        private static void Check(int hresult, string call)
        {
            if (hresult < 0) throw new COMException(call + " failed", hresult);
        }

        [DllImport("mfplat.dll", ExactSpelling = true)]
        private static extern int MFStartup(int version, int flags);

        [DllImport("mfplat.dll", ExactSpelling = true)]
        private static extern int MFShutdown();

        [DllImport("mfplat.dll", ExactSpelling = true)]
        private static extern int MFCreateMediaType(out IMFMediaType type);

        [DllImport("mfreadwrite.dll", ExactSpelling = true)]
        private static extern int MFCreateSourceReaderFromURL([MarshalAs(UnmanagedType.LPWStr)] string url, IntPtr attributes, out IMFSourceReader reader);

        //◇ Assumption:
        //◇   Source:     SDK vtable declarations in mfobjects.h and mfreadwrite.h.
        //◇   Fact:       Slot order is fixed. Uncalled declarations preserve slot order.
        [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFMediaType
        {
            [PreserveSig] int GetItem(); [PreserveSig] int GetItemType(); [PreserveSig] int CompareItem(); [PreserveSig] int Compare();
            [PreserveSig] int GetUINT32(ref Guid key, out int value);
            [PreserveSig] int GetUINT64(ref Guid key, out long value);
            [PreserveSig] int GetDouble(); [PreserveSig] int GetGUID();
            [PreserveSig] int GetStringLength(); [PreserveSig] int GetString(); [PreserveSig] int GetAllocatedString(); [PreserveSig] int GetBlobSize();
            [PreserveSig] int GetBlob(ref Guid key, [Out, MarshalAs(UnmanagedType.LPArray)] byte[] buffer, int bufferSize, out int blobSize);
            [PreserveSig] int GetAllocatedBlob(); [PreserveSig] int GetUnknown(); [PreserveSig] int SetItem();
            [PreserveSig] int DeleteItem(); [PreserveSig] int DeleteAllItems(); [PreserveSig] int SetUINT32(); [PreserveSig] int SetUINT64();
            [PreserveSig] int SetDouble();
            [PreserveSig] int SetGUID(ref Guid key, ref Guid value);
            [PreserveSig] int SetString(); [PreserveSig] int SetBlob(); [PreserveSig] int SetUnknown(); [PreserveSig] int LockStore();
            [PreserveSig] int UnlockStore(); [PreserveSig] int GetCount(); [PreserveSig] int GetItemByIndex(); [PreserveSig] int CopyAllItems();
            [PreserveSig] int GetMajorType(); [PreserveSig] int IsCompressedFormat(); [PreserveSig] int IsEqual(); [PreserveSig] int GetRepresentation();
            [PreserveSig] int FreeRepresentation();
        }

        [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFSample
        {
            [PreserveSig] int GetItem(); [PreserveSig] int GetItemType(); [PreserveSig] int CompareItem(); [PreserveSig] int Compare();
            [PreserveSig] int GetUINT32(); [PreserveSig] int GetUINT64(); [PreserveSig] int GetDouble(); [PreserveSig] int GetGUID();
            [PreserveSig] int GetStringLength(); [PreserveSig] int GetString(); [PreserveSig] int GetAllocatedString(); [PreserveSig] int GetBlobSize();
            [PreserveSig] int GetBlob(); [PreserveSig] int GetAllocatedBlob(); [PreserveSig] int GetUnknown(); [PreserveSig] int SetItem();
            [PreserveSig] int DeleteItem(); [PreserveSig] int DeleteAllItems(); [PreserveSig] int SetUINT32(); [PreserveSig] int SetUINT64();
            [PreserveSig] int SetDouble(); [PreserveSig] int SetGUID(); [PreserveSig] int SetString(); [PreserveSig] int SetBlob();
            [PreserveSig] int SetUnknown(); [PreserveSig] int LockStore(); [PreserveSig] int UnlockStore(); [PreserveSig] int GetCount();
            [PreserveSig] int GetItemByIndex(); [PreserveSig] int CopyAllItems();
            [PreserveSig] int GetSampleFlags(); [PreserveSig] int SetSampleFlags(); [PreserveSig] int GetSampleTime(); [PreserveSig] int SetSampleTime();
            [PreserveSig] int GetSampleDuration(); [PreserveSig] int SetSampleDuration(); [PreserveSig] int GetBufferCount(); [PreserveSig] int GetBufferByIndex();
            [PreserveSig] int ConvertToContiguousBuffer(out IMFMediaBuffer buffer);
            [PreserveSig] int AddBuffer(); [PreserveSig] int RemoveBufferByIndex(); [PreserveSig] int RemoveAllBuffers(); [PreserveSig] int GetTotalLength();
            [PreserveSig] int CopyToBuffer();
        }

        [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFMediaBuffer
        {
            [PreserveSig] int Lock(out IntPtr buffer, out int maxLength, out int currentLength);
            [PreserveSig] int Unlock();
            [PreserveSig] int GetCurrentLength();
            [PreserveSig] int SetCurrentLength(int length);
            [PreserveSig] int GetMaxLength();
        }

        //◇ Assumption:
        //◇   Source:     IMF2DBuffer in mfobjects.h.
        //◇   Fact:       ContiguousCopyTo yields one unpadded coded frame. Other slots are declared for vtable order.
        [ComImport, Guid("7DC9D5F9-9ED9-44ec-9BBF-0600BB589FBB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMF2DBuffer
        {
            [PreserveSig] int Lock2D(out IntPtr scanline0, out int pitch);
            [PreserveSig] int Unlock2D();
            [PreserveSig] int GetScanline0AndPitch(out IntPtr scanline0, out int pitch);
            [PreserveSig] int IsContiguousFormat([MarshalAs(UnmanagedType.Bool)] out bool contiguous);
            [PreserveSig] int GetContiguousLength(out int length);
            [PreserveSig] int ContiguousCopyTo([Out, MarshalAs(UnmanagedType.LPArray)] byte[] destination, int destinationLength);
            [PreserveSig] int ContiguousCopyFrom();
        }

        [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFSourceReader
        {
            [PreserveSig] int GetStreamSelection();
            [PreserveSig] int SetStreamSelection(uint streamIndex, [MarshalAs(UnmanagedType.Bool)] bool selected);
            [PreserveSig] int GetNativeMediaType();
            [PreserveSig] int GetCurrentMediaType(uint streamIndex, out IMFMediaType mediaType);
            [PreserveSig] int SetCurrentMediaType(uint streamIndex, IntPtr reserved, IMFMediaType mediaType);
            [PreserveSig] int SetCurrentPosition();
            [PreserveSig] int ReadSample(uint streamIndex, uint controlFlags, out uint actualStreamIndex, out uint streamFlags, out long timestamp, out IMFSample sample);
            [PreserveSig] int Flush(); [PreserveSig] int GetServiceForStream(); [PreserveSig] int GetPresentationAttribute();
        }
    }
}
