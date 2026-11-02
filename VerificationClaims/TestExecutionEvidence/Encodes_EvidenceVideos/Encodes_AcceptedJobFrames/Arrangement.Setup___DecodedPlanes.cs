//◆ Decodes an MP4 into NV12 samples, with the geometry the provider actually negotiated, for independent observation.
//◆ Best-known arts: round-trip oracle; real Media Foundation decoding; documented 2D-buffer contiguous copy.
//◇ Minimal sufficiency: one owned reader and the standard buffer APIs; no media abstraction or format inference.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ One independently decoded frame set together with the geometry the decoder ACTUALLY reported for the
    //◆  samples it delivered, so a measurement addresses the bytes that exist rather than the bytes a case hoped
    //◆  for. A provider is entitled to a padded coded frame and to a visible region offset inside it, and it is
    //◆  entitled to resolve that format only as it delivers, so neither the row pitch nor the chroma plane offset
    //◆  nor the visible origin may be guessed from a buffer length or from a format read before the first sample.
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
        //◆ The coded frame the decoder reported for these samples, which may exceed the visible region.
        internal int CodedWidth { get; }
        internal int CodedHeight { get; }
        //◆ Bytes from the start of one luma row to the start of the next, in the returned buffers.
        internal int Stride { get; }
        //◆ Offset of the interleaved chroma plane in the returned buffers.
        internal long ChromaAt { get; }
        //◆ The region the decoder says is actually displayable, as its own origin and extent inside the coded
        //◆  frame, taken from its minimum display aperture when it reports one. ApertureReported false means
        //◆  the type genuinely carries no aperture (MF_E_ATTRIBUTENOTFOUND) and this is the coded frame; an
        //◆  aperture the provider reported but this oracle could not represent is refused outright and never
        //◆  reaches here as a silent false.
        internal int VisibleLeft { get; }
        internal int VisibleTop { get; }
        internal int VisibleWidth { get; }
        internal int VisibleHeight { get; }
        internal bool ApertureReported { get; }
        //◆ True when IMF2DBuffer.ContiguousCopyTo supplied these bytes, which is the documented way to obtain
        //◆  one unpadded frame; false when the buffer offered no 2D interface and the negotiated stride was used.
        internal bool ContiguousCopy { get; }
        //◆ Exactly which fields were read and where the format came from, so an unsupported or surprising
        //◆  provider is disclosed rather than silently worked around.
        internal string Observed { get; }

        //◆ Mean luma over [x0, x1) x [y0, y1) in VISIBLE coordinates: the visible origin the decoder reported
        //◆  is applied, and rows are addressed through the actual stride.
        internal double Luma(byte[] frame, int x0, int x1, int y0, int y1)
        {
            long sum = 0;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++) sum += frame[(long)(VisibleTop + y) * Stride + VisibleLeft + x];
            return (double)sum / ((x1 - x0) * (y1 - y0));
        }

        //◆ Mean U (component 0) or V (component 1) over chroma rows [r0, r1) and chroma columns [c0, c1) of
        //◆  the VISIBLE region, each chroma sample covering 2 x 2 luma pixels, addressed through the actual plane
        //◆  offset and stride.
        internal double Chroma(byte[] frame, int component, int c0, int c1, int r0, int r1)
        {
            long sum = 0;
            for (int r = r0; r < r1; r++)
                for (int c = c0; c < c1; c++)
                    sum += frame[ChromaAt + (long)(VisibleTop / 2 + r) * Stride + (VisibleLeft / 2 + c) * 2 + component];
            return (double)sum / ((c1 - c0) * (r1 - r0));
        }
    }

    //◆ Independent of the encoder under test: its own MFStartup on the calling thread, its own reader, and its
    //◆  own release of every object it acquired.
    //◆ The source reader may resolve or change its current output type as it delivers, and says so with
    //◆  MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED. So no format read before a sample is ever used to interpret
    //◆  that sample's buffer: the current type is asked for again at the first delivered sample and at every
    //◆  reported change, and the superseded type is released as it is replaced.
    //◆ The frame bytes come from IMF2DBuffer.ContiguousCopyTo where the buffer offers it, which is the
    //◆  documented way to take one unpadded frame of the current coded size. Where it does not, the reported
    //◆  MF_MT_DEFAULT_STRIDE is used. Nothing is inferred from a buffer length, no buffer is accepted merely for
    //◆  being large enough, and no prefix is copied as if the chroma plane could not have moved.
    //◆ Every geometry failure carries the ACTUAL facts: the ReadSample flags, the current coded size, where
    //◆  that format came from, the reported default stride, the buffer's own pitch, the aperture with its origin,
    //◆  and the contiguous length. An unsupported geometry fails with those facts rather than being worked around.
    //◆ Release attempts EVERY owned release and the platform shutdown, checks each result, and reports what
    //◆  it observed instead of throwing, so a decode failure and a cleanup failure both survive to the case's own
    //◆  cleanup boundary.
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
        //◆ MF_MT_MINIMUM_DISPLAY_APERTURE, mfapi.h.
        private static readonly Guid DisplayApertureKey = new Guid("d7388766-18fe-48c6-a177-ee894867c8c4");
        private static readonly Guid Video = new Guid("73646976-0000-0010-8000-00AA00389B71");
        private static readonly Guid Nv12 = new Guid("3231564E-0000-0010-8000-00AA00389B71");

        //◆ MF_E_ATTRIBUTENOTFOUND. A query that fails for any other reason is UNAVAILABLE, which is not the
        //◆  same fact as an attribute the type does not carry, and is never reported as absence.
        private const int AttributeNotFound = unchecked((int)0xC00D36E6);

        private bool _started;
        private IMFSourceReader _reader;
        private IMFMediaType _requested;
        private IMFMediaType _current;
        private readonly List<string> _faults = new List<string>(4);
        //◆ References whose release did not establish itself. They are kept, never released again, and
        //◆  reported as unresolved custody, so no uncertain release is replayed and nothing is dropped.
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

            //◆ Deliberately no format read here: what this call accepted is not necessarily what the reader
            //◆  will deliver, and the documented way to learn the delivered format is to ask when it says so.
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
                    //◆ The sample enters ownership HERE, before any error or format processing, so a
                    //◆  stream error or a failed format query cannot escape this scope without releasing it
                    //◆  exactly once, through the one finally below.
                    IMFMediaBuffer buffer = null;
                    try
                    {
                        //◆ An error stops this reader: nothing further is asked of it.
                        if ((flags & StreamError) != 0)
                            throw new InvalidOperationException("the source reader reported a stream error; "
                                + Facts(flags, -1));
                        //◆ The notification is honoured whether or not this format was already known,
                        //◆  because the buffer just delivered belongs to the new format and the old one must
                        //◆  not be used to read it.
                        if ((flags & CurrentMediaTypeChanged) != 0 || !_formatEstablished)
                        {
                            QueryFormat((flags & CurrentMediaTypeChanged) != 0
                                ? "asked again after MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED"
                                : "asked at the first delivered sample");
                            //◆ Refuse an incompatible format as soon as it is learned, before the native
                            //◆  calls below spend any work converting a buffer this set could never accept.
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
                            //◆ A contiguous copy is unpadded for the current coded frame, so its own row
                            //◆  pitch is that frame's width and its chroma plane follows the whole luma plane.
                            stride = _codedWidth;
                            chromaAt = (long)_codedWidth * _codedHeight;
                        }
                        else
                        {
                            //◆ No 2D interface, so the reported stride is the only authority; a provider
                            //◆  that reports neither is disclosed with its facts rather than guessed at.
                            if (_strideResult < 0)
                                throw new InvalidOperationException("this buffer offers no IMF2DBuffer and the "
                                    + "current type reports no usable MF_MT_DEFAULT_STRIDE, so its row layout is "
                                    + "unestablished; " + Facts(flags, -1));
                            //◆ The stride is signed and a negative one means the rows run bottom-up. This
                            //◆  oracle does not represent that orientation, so it refuses it outright rather
                            //◆  than quietly taking its magnitude and reading the frame upside down.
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
                                //◆ The unlock is attempted exactly once, whatever else failed above, because
                                //◆  a locked buffer must always be given its one matching unlock attempt. A
                                //◆  failed or thrown unlock leaves this buffer's lock custody UNRESOLVED: it is
                                //◆  retained in the existing Unsettled ledger instead of being released below,
                                //◆  rather than a release call quietly succeeding over an unknown lock state.
                                //◆  Any primary fault from the try above keeps its place; this is recorded
                                //◆  beside it, never replayed and never in place of it.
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
                    //◆ Every frame this set carries must have ONE layout, because one returned set is read
                    //◆  with one stride, one chroma offset and one visible region. A later format or aperture
                    //◆  change is refused explicitly rather than mixing layouts into the same collection. This
                    //◆  is the same check just made above when the format was learned; establishing it here
                    //◆  the first time is the only thing that check could not yet do, since no frame existed
                    //◆  to supply a real stride.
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
                    //◆ No sample was delivered, so nothing is owned here; the notification is still honoured.
                    if ((flags & StreamError) != 0)
                        throw new InvalidOperationException("the source reader reported a stream error; "
                            + Facts(flags, -1));
                    if ((flags & CurrentMediaTypeChanged) != 0)
                    {
                        QueryFormat("asked again after MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED");
                        //◆ This update carries no new frame, so end-of-stream could follow immediately
                        //◆  and return it describing bytes already collected under the OLD layout. Refuse
                        //◆  an incompatible one here, before that can happen, using the already-collected
                        //◆  stride itself since no new one exists yet - the same check used everywhere else
                        //◆  this layout could change, never a second condition to keep in step with it.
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

        //◆ Asks the reader for the type it is actually delivering now, and replaces this helper's record of
        //◆  the geometry with what that type says. The superseded type is released as it is replaced, so no media
        //◆  type is dropped, and the source of the format is recorded for every later failure message.
        //◆ This FIXED oracle refuses unsupported aperture geometry outright instead of silently treating it
        //◆  as the coded frame: an unavailable query, a malformed blob, a fractional origin, an origin or
        //◆  extent outside the coded frame, and an odd origin (which this oracle's chroma addressing cannot
        //◆  represent without interpolation) are all explicit refusals. Only a genuine
        //◆  MF_E_ATTRIBUTENOTFOUND - the type truly carries no aperture - falls back to the coded frame. A
        //◆  later aperture change within one decoded set is caught by the existing per-set layout comparison.
        private void QueryFormat(string source)
        {
            //◆ One release attempt for the superseded type. If it does not establish itself the reference is
            //◆  kept as unresolved custody and never released again, so the new type can safely replace it here.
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
                //◆ Genuine absence: the type carries no aperture at all, so the coded frame IS the
                //◆  visible region.
                return;
            }
            if (_apertureResult < 0)
                throw new InvalidOperationException("the minimum display aperture query is unavailable, "
                    + "which this oracle does not treat as absence; " + Facts(0, -1));
            if (areaSize < 16)
                throw new InvalidOperationException("the minimum display aperture blob is "
                    + areaSize.ToString(CultureInfo.InvariantCulture) + " bytes, not the 16 an MFVideoArea "
                    + "needs; " + Facts(0, -1));
            //◆ MFVideoArea: OffsetX and OffsetY are each a 16-bit fraction then a 16-bit integer part,
            //◆  then a 32-bit width and height. The ORIGIN matters: the visible region can sit inside the
            //◆  coded frame, so a measurement that ignored it would read padding.
            int leftFraction = BitConverter.ToUInt16(area, 0);
            int topFraction = BitConverter.ToUInt16(area, 4);
            int left = BitConverter.ToInt16(area, 2);
            int top = BitConverter.ToInt16(area, 6);
            int areaWidth = BitConverter.ToInt32(area, 8);
            int areaHeight = BitConverter.ToInt32(area, 12);
            //◆ A fractional origin addresses between samples, which this oracle does not represent.
            _apertureFractional = leftFraction != 0 || topFraction != 0;
            if (_apertureFractional)
                throw new InvalidOperationException("the minimum display aperture has a fractional origin, "
                    + "which this oracle does not represent; " + Facts(0, -1));
            if (left < 0 || top < 0 || areaWidth <= 0 || areaHeight <= 0
                || left + areaWidth > _codedWidth || top + areaHeight > _codedHeight)
                throw new InvalidOperationException("the minimum display aperture does not describe a region "
                    + "inside its own coded frame; " + Facts(0, -1));
            //◆ An odd origin would make the chroma oracle's /2 addressing floor to the wrong luma pair;
            //◆  this oracle has no interpolation, so it refuses rather than silently reading an adjacent
            //◆  chroma sample.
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

        //◆ The one fixed-layout invariant this set enforces, against whatever this owner's current
        //◆  fields now say: once at least one frame has been collected, a coded size, stride,
        //◆  aperture-reported flag or visible region that disagrees with it is refused outright rather
        //◆  than silently applied. Nothing is collected yet the first time this runs for a set
        //◆  (collectedWidth is still 0), so there is nothing to be inconsistent with and it returns.
        //◆ Called at EVERY place the format could just have changed - immediately after a format
        //◆  query on a sample, immediately after one on a sample-less notification, and where a new
        //◆  frame actually supplies its own real stride - using the already-collected stride itself
        //◆  where no new frame exists yet to supply one, so that term can never falsely disagree. One
        //◆  check, never duplicated or allowed to drift between its call sites.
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

        //◆ The actual facts behind any geometry answer or refusal: what the reader said, what format this is
        //◆  and where it came from, what the type reported, and the aperture with its origin. Absent fields
        //◆  carry the HRESULT that made them absent.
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

        //◆ A query that returned MF_E_ATTRIBUTENOTFOUND says the type does not carry that attribute. Any
        //◆  other failure says the query itself did not succeed, which is a different fact and is never reported
        //◆  as absence.
        private static string Missing(int hresult)
        {
            return (hresult == AttributeNotFound ? "absent" : "unavailable")
                + " (0x" + hresult.ToString("x8", CultureInfo.InvariantCulture) + ")";
        }

        //◆ Attempts every owned release ONCE and the platform shutdown once, whatever any earlier one did,
        //◆  and checks each result. Never throws: a decode failure keeps its own place as the primary and these
        //◆  observations reach the case's cleanup boundary beside it.
        //◆ A release that did not establish itself leaves its reference RETAINED and is never attempted
        //◆  again, so an uncertain release is not replayed and this decoder keeps reporting that custody.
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

        //◆ Whether this decoder still holds native custody it could not establish as released: a reference
        //◆  whose release did not succeed, or a platform startup whose shutdown did not succeed. An owning
        //◆  arrangement keeps it registered while this is true.
        internal bool Unsettled()
        {
            return _retained.Count != 0 || _started || _current != null || _requested != null || _reader != null;
        }

        //◆ One attempt. A reference whose release did not establish itself is kept in _retained, so the
        //◆  caller may safely replace its own field while this decoder goes on reporting that custody.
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

        //◆ Vtable slots in the SDK's declaration order (mfobjects.h, mfreadwrite.h).
        //◇ Slots never called are declared only to keep the order.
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

        //◆ The documented 2D buffer (mfobjects.h). ContiguousCopyTo yields one unpadded frame of the current
        //◆  coded size, whatever padding the provider's own layout carries; this oracle uses only that
        //◆  contiguous copy. Lock2D/Unlock2D/GetScanline0AndPitch are declared only to keep the interface's
        //◆  own vtable order.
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
