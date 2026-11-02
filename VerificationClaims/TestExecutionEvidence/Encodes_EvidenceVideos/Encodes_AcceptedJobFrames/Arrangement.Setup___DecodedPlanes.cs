//◆ Decodes an MP4 into NV12 samples for independent luma/chroma observations.
//◆ Best-known arts: round-trip oracle; real Media Foundation decoding.
//◇ Minimal sufficiency: reads known sample coordinates; no general media-inspection framework.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Independent of the encoder under test: its own MFStartup/MFShutdown pair on the calling thread, its
    //◆  own reader, every COM object released before returning. A frame is accepted only when the decoder's
    //◆  contiguous buffer is exactly width x height x 3 / 2 bytes (unpadded NV12), otherwise the case fails rather
    //◆  than guessing a stride.
    internal static class DecodedPlanesSetup
    {
        private const int MfVersion = 0x00020070;
        private const uint FirstVideoStream = 0xFFFFFFFC;
        private const uint AllStreams = 0xFFFFFFFE;
        private const uint EndOfStream = 0x2;
        private static readonly Guid MajorTypeKey = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
        private static readonly Guid SubtypeKey = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        private static readonly Guid Video = new Guid("73646976-0000-0010-8000-00AA00389B71");
        private static readonly Guid Nv12 = new Guid("3231564E-0000-0010-8000-00AA00389B71");

        internal static List<byte[]> Frames(string path, int width, int height, int limit)
        {
            Check(MFStartup(MfVersion, 0), "MFStartup");
            var frames = new List<byte[]>();
            IMFSourceReader reader = null;
            IMFMediaType type = null;
            try
            {
                Check(MFCreateSourceReaderFromURL(path, IntPtr.Zero, out reader), "MFCreateSourceReaderFromURL");
                Check(reader.SetStreamSelection(AllStreams, false), "SetStreamSelection(all)");
                Check(reader.SetStreamSelection(FirstVideoStream, true), "SetStreamSelection(video)");
                Check(MFCreateMediaType(out type), "MFCreateMediaType");
                Guid majorKey = MajorTypeKey, subtypeKey = SubtypeKey, major = Video, subtype = Nv12;
                Check(type.SetGUID(ref majorKey, ref major), "SetGUID(major)");
                Check(type.SetGUID(ref subtypeKey, ref subtype), "SetGUID(subtype)");
                Check(reader.SetCurrentMediaType(FirstVideoStream, IntPtr.Zero, type), "SetCurrentMediaType");
                int expected = width * height * 3 / 2;
                while (frames.Count < limit)
                {
                    uint actual, flags;
                    long timestamp;
                    IMFSample sample;
                    Check(reader.ReadSample(FirstVideoStream, 0, out actual, out flags, out timestamp, out sample), "ReadSample");
                    if (sample != null)
                    {
                        IMFMediaBuffer buffer = null;
                        try
                        {
                            Check(sample.ConvertToContiguousBuffer(out buffer), "ConvertToContiguousBuffer");
                            IntPtr data;
                            int max, current;
                            Check(buffer.Lock(out data, out max, out current), "Lock");
                            try
                            {
                                if (current != expected) throw new InvalidOperationException("decoded NV12 frame is " + current + " bytes, not the unpadded " + expected);
                                var frame = new byte[current];
                                Marshal.Copy(data, frame, 0, current);
                                frames.Add(frame);
                            }
                            finally
                            {
                                buffer.Unlock();
                            }
                        }
                        finally
                        {
                            if (buffer != null) Marshal.ReleaseComObject(buffer);
                            Marshal.ReleaseComObject(sample);
                        }
                    }
                    if ((flags & EndOfStream) != 0) break;
                }
                return frames;
            }
            finally
            {
                if (type != null) Marshal.ReleaseComObject(type);
                if (reader != null) Marshal.ReleaseComObject(reader);
                MFShutdown();
            }
        }

        //◆ Mean luma over [x0, x1) x [y0, y1) in luma coordinates.
        internal static double Luma(byte[] frame, int width, int x0, int x1, int y0, int y1)
        {
            long sum = 0;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++) sum += frame[y * width + x];
            return (double)sum / ((x1 - x0) * (y1 - y0));
        }

        //◆ Mean U (component 0) or V (component 1) over chroma rows [r0, r1) and chroma columns [c0, c1),
        //◆  each chroma sample covering 2 x 2 luma pixels.
        internal static double Chroma(byte[] frame, int width, int height, int component, int c0, int c1, int r0, int r1)
        {
            long sum = 0;
            int plane = width * height;
            for (int r = r0; r < r1; r++)
                for (int c = c0; c < c1; c++) sum += frame[plane + r * width + c * 2 + component];
            return (double)sum / ((c1 - c0) * (r1 - r0));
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
            [PreserveSig] int GetUINT32(); [PreserveSig] int GetUINT64(); [PreserveSig] int GetDouble(); [PreserveSig] int GetGUID();
            [PreserveSig] int GetStringLength(); [PreserveSig] int GetString(); [PreserveSig] int GetAllocatedString(); [PreserveSig] int GetBlobSize();
            [PreserveSig] int GetBlob(); [PreserveSig] int GetAllocatedBlob(); [PreserveSig] int GetUnknown(); [PreserveSig] int SetItem();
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

        [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFSourceReader
        {
            [PreserveSig] int GetStreamSelection();
            [PreserveSig] int SetStreamSelection(uint streamIndex, [MarshalAs(UnmanagedType.Bool)] bool selected);
            [PreserveSig] int GetNativeMediaType(); [PreserveSig] int GetCurrentMediaType();
            [PreserveSig] int SetCurrentMediaType(uint streamIndex, IntPtr reserved, IMFMediaType mediaType);
            [PreserveSig] int SetCurrentPosition();
            [PreserveSig] int ReadSample(uint streamIndex, uint controlFlags, out uint actualStreamIndex, out uint streamFlags, out long timestamp, out IMFSample sample);
            [PreserveSig] int Flush(); [PreserveSig] int GetServiceForStream(); [PreserveSig] int GetPresentationAttribute();
        }
    }
}
