// ◆ Hand-built ISO BMFF box corpora for the admitted MP4 layout and its defects; byte arrays only.
using System;
using System.Collections.Generic;
using System.Text;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class Mp4Layout
    {
        internal static byte[] Box(string type, params byte[][] parts)
        {
            byte[] payload = Concat(parts);
            return Concat(BigEndian32((uint)(8 + payload.Length)), Ascii(type), payload);
        }

        // [Constraint] the 64-bit form: size field 1, then the whole box length in 8 bytes.
        internal static byte[] LargeBox(string type, params byte[][] parts)
        {
            byte[] payload = Concat(parts);
            ulong total = (ulong)(16 + payload.Length);
            return Concat(BigEndian32(1), Ascii(type), BigEndian32((uint)(total >> 32)), BigEndian32((uint)total), payload);
        }

        // [Constraint] a raw header with any declared size, followed by the given payload as is.
        internal static byte[] RawBox(uint declaredSize, string type, byte[] payload)
        {
            return Concat(BigEndian32(declaredSize), Ascii(type), payload);
        }

        internal static byte[] Ftyp() { return Box("ftyp", Ascii("isom"), BigEndian32(512), Ascii("isom"), Ascii("avc1")); }
        internal static byte[] Mdat() { return Box("mdat", new byte[] { 0, 0, 0, 2, 0x09, 0xF0 }); }
        internal static byte[] Mvhd() { return Box("mvhd", new byte[100]); }

        // [Constraint] widthFixed/heightFixed are raw 16.16 values; Pixels(n) gives a whole number of pixels.
        internal static byte[] Tkhd(int version, uint widthFixed, uint heightFixed)
        {
            int size = version == 1 ? 96 : 84;
            int at = version == 1 ? 88 : 76;
            byte[] payload = new byte[size];
            payload[0] = (byte)version;
            payload[3] = 0x03;
            Array.Copy(BigEndian32(widthFixed), 0, payload, at, 4);
            Array.Copy(BigEndian32(heightFixed), 0, payload, at + 4, 4);
            return Box("tkhd", payload);
        }

        internal static uint Pixels(int whole) { return (uint)whole << 16; }

        internal static byte[] Trak(params byte[][] children) { return Box("trak", children); }
        internal static byte[] Moov(params byte[][] children) { return Box("moov", children); }

        internal static byte[] VideoMoov(int width, int height)
        {
            return Moov(Mvhd(), Trak(Tkhd(0, Pixels(width), Pixels(height)), Box("mdia", new byte[24])));
        }

        // [Constraint] the admitted shape: ftyp, mdat, then moov with one mvhd and one video trak.
        internal static byte[] Admitted(int width, int height)
        {
            return Concat(Ftyp(), Mdat(), VideoMoov(width, height));
        }

        internal static byte[] Concat(params byte[][] parts)
        {
            var all = new List<byte>();
            foreach (byte[] part in parts) all.AddRange(part);
            return all.ToArray();
        }

        internal static byte[] BigEndian32(uint value)
        {
            return new[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value };
        }

        internal static byte[] Ascii(string text) { return Encoding.ASCII.GetBytes(text); }
    }
}
