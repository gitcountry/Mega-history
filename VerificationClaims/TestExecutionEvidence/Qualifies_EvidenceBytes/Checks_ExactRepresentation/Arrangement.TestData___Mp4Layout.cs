// ◆ Hand-built ISO BMFF box corpora shaped like the admitted single-track H.264 layout, and its defects; byte
//   arrays only.
using System;
using System.Collections.Generic;
using System.Text;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class Mp4Layout
    {
        // [Constraint] mdat's payload offset in Admitted: ftyp (24 bytes) then mdat's 8-byte header.
        internal const uint DataPayload = 32;
        internal const int SampleBytes = 6;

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

        internal static byte[] Ftyp() { return Ftyp("mp42"); }
        internal static byte[] Ftyp(string major) { return Box("ftyp", Ascii(major), BigEndian32(0), Ascii("mp41"), Ascii("isom")); }
        internal static byte[] Mdat() { return Box("mdat", new byte[] { 0, 0, 0, 2, 0x09, 0xF0 }); }
        internal static byte[] Mvhd() { return Box("mvhd", new byte[100]); }
        internal static byte[] Mdhd() { return Box("mdhd", new byte[24]); }
        internal static byte[] Vmhd() { return Box("vmhd", new byte[] { 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0 }); }
        internal static byte[] Dinf() { return Box("dinf", Box("dref", BigEndian32(0), BigEndian32(1), Box("url ", BigEndian32(1)))); }

        internal static byte[] Hdlr(string handler)
        {
            return Box("hdlr", BigEndian32(0), BigEndian32(0), Ascii(handler), new byte[12], new byte[] { 0 });
        }

        // [Constraint] widthFixed/heightFixed are raw 16.16 values; Pixels(n) gives a whole number of pixels.
        internal static byte[] Tkhd(int version, uint widthFixed, uint heightFixed)
        {
            int size = version == 1 ? 96 : 84;
            int at = version == 1 ? 88 : 76;
            byte[] payload = new byte[size];
            payload[0] = (byte)version;
            payload[3] = 0x01;
            Array.Copy(BigEndian32(widthFixed), 0, payload, at, 4);
            Array.Copy(BigEndian32(heightFixed), 0, payload, at + 4, 4);
            return Box("tkhd", payload);
        }

        internal static uint Pixels(int whole) { return (uint)whole << 16; }

        // [Constraint] a visual sample entry: the 78-byte header with width at 24 and height at 26, then children.
        internal static byte[] SampleEntry(string type, int width, int height, params byte[][] children)
        {
            byte[] header = new byte[78];
            header[7] = 1;
            header[24] = (byte)(width >> 8);
            header[25] = (byte)width;
            header[26] = (byte)(height >> 8);
            header[27] = (byte)height;
            header[74] = 0x18;
            header[76] = 0xFF;
            header[77] = 0xFF;
            return Box(type, header, Concat(children));
        }

        internal static byte[] AvcC() { return Box("avcC", new byte[] { 1, 0x42, 0xC0, 0x1E, 0xFF, 0xE1, 0, 0 }); }

        internal static byte[] Stsd(uint entries, params byte[][] entryBoxes) { return Box("stsd", BigEndian32(0), BigEndian32(entries), Concat(entryBoxes)); }

        internal static byte[] Stts(uint entries) { return Table("stts", entries, 8); }
        // [Constraint] one stsc run from chunk 1 with samplesPerChunk samples per chunk and sample description 1.
        internal static byte[] Stsc(uint samplesPerChunk) { return StscRuns(1, samplesPerChunk, 1); }

        // [Constraint] stsc runs as consecutive (first chunk, samples per chunk, description) triples.
        internal static byte[] StscRuns(params uint[] triples)
        {
            var parts = new List<byte[]> { BigEndian32(0), BigEndian32((uint)(triples.Length / 3)) };
            foreach (uint value in triples) parts.Add(BigEndian32(value));
            return Box("stsc", parts.ToArray());
        }

        // [Constraint] a full box with entry count `entries` and that many zero-filled fixed-size entries whose first
        //   field is 1.
        internal static byte[] Table(string type, uint entries, int entrySize)
        {
            byte[] body = new byte[entries * entrySize];
            for (int i = 0; i < entries; i++) body[i * entrySize + 3] = 1;
            return Box(type, BigEndian32(0), BigEndian32(entries), body);
        }

        internal static byte[] Stsz(params uint[] sizes)
        {
            var parts = new List<byte[]> { BigEndian32(0), BigEndian32(0), BigEndian32((uint)sizes.Length) };
            foreach (uint size in sizes) parts.Add(BigEndian32(size));
            return Box("stsz", parts.ToArray());
        }

        internal static byte[] StszUniform(uint size, uint count) { return Box("stsz", BigEndian32(0), BigEndian32(size), BigEndian32(count)); }

        internal static byte[] Stco(params uint[] offsets)
        {
            var parts = new List<byte[]> { BigEndian32(0), BigEndian32((uint)offsets.Length) };
            foreach (uint offset in offsets) parts.Add(BigEndian32(offset));
            return Box("stco", parts.ToArray());
        }

        internal static byte[] Co64(params ulong[] offsets)
        {
            var parts = new List<byte[]> { BigEndian32(0), BigEndian32((uint)offsets.Length) };
            foreach (ulong offset in offsets) parts.Add(Concat(BigEndian32((uint)(offset >> 32)), BigEndian32((uint)offset)));
            return Box("co64", parts.ToArray());
        }

        internal static byte[] Stbl(params byte[][] children) { return Box("stbl", children); }
        internal static byte[] Minf(params byte[][] children) { return Box("minf", children); }
        internal static byte[] Mdia(params byte[][] children) { return Box("mdia", children); }
        internal static byte[] Trak(params byte[][] children) { return Box("trak", children); }
        internal static byte[] Moov(params byte[][] children) { return Box("moov", children); }

        internal static byte[] VideoStbl(int width, int height, uint chunkOffset)
        {
            return Stbl(Stsd(1, SampleEntry("avc1", width, height, AvcC())), Stts(1), Stsc(1), Stsz(SampleBytes), Stco(chunkOffset));
        }

        internal static byte[] VideoMdia(byte[] stbl)
        {
            return Mdia(Mdhd(), Hdlr("vide"), Minf(Vmhd(), Dinf(), stbl));
        }

        internal static byte[] VideoTrak(int width, int height, uint chunkOffset)
        {
            return Trak(Tkhd(0, Pixels(width), Pixels(height)), VideoMdia(VideoStbl(width, height, chunkOffset)));
        }

        internal static byte[] VideoMoov(int width, int height, uint chunkOffset)
        {
            return Moov(Mvhd(), VideoTrak(width, height, chunkOffset));
        }

        // [Constraint] the admitted shape: ftyp, mdat, then moov with one mvhd and one complete video trak whose one
        //   chunk starts mdat's payload.
        internal static byte[] Admitted(int width, int height)
        {
            return Concat(Ftyp(), Mdat(), VideoMoov(width, height, DataPayload));
        }

        // [Constraint] Admitted with moov replaced; the caller keeps chunk offsets at DataPayload.
        internal static byte[] WithMoov(byte[] moov) { return Concat(Ftyp(), Mdat(), moov); }

        // [Constraint] Admitted with trak replaced.
        internal static byte[] WithTrak(byte[] trak) { return WithMoov(Moov(Mvhd(), trak)); }

        // [Constraint] Admitted with stbl replaced.
        internal static byte[] WithStbl(byte[] stbl) { return WithTrak(Trak(Tkhd(0, Pixels(960), Pixels(600)), VideoMdia(stbl))); }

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
