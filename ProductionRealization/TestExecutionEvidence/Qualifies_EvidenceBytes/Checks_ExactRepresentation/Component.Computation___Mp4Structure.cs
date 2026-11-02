//◆ Checks the single-track H.264 layout emitted by the Media Foundation sink.
//◆ Best-known arts: bounded structural parsing; fail-closed validation.
//◇ Minimal sufficiency: checks the emitted profile; no generic MP4 parser.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class Mp4Structure
    {
        private const uint Ftyp = 0x66747970;
        private const uint Mp42 = 0x6D703432;
        private const uint Moov = 0x6D6F6F76;
        private const uint Mdat = 0x6D646174;
        private const uint Uuid = 0x75756964;
        private const uint Free = 0x66726565;
        private const uint Skip = 0x736B6970;
        private const uint Mvhd = 0x6D766864;
        private const uint Mvex = 0x6D766578;
        private const uint Trak = 0x7472616B;
        private const uint Tkhd = 0x746B6864;
        private const uint Mdia = 0x6D646961;
        private const uint Mdhd = 0x6D646864;
        private const uint Hdlr = 0x68646C72;
        private const uint Vide = 0x76696465;
        private const uint Minf = 0x6D696E66;
        private const uint Vmhd = 0x766D6864;
        private const uint Stbl = 0x7374626C;
        private const uint Stsd = 0x73747364;
        private const uint Avc1 = 0x61766331;
        private const uint AvcC = 0x61766343;
        private const uint Stts = 0x73747473;
        private const uint Stsc = 0x73747363;
        private const uint Stsz = 0x7374737A;
        private const uint Stco = 0x7374636F;
        private const uint Co64 = 0x636F3634;

        //◆ the single-track H.264 layout of the Media Foundation MPEG-4 sink with the video profile's
        //◆  writer settings. Only the boxes named here are entered; every other box is opaque, so the walk's depth
        //◆  and work are fixed whatever is nested inside opaque boxes. After RequestShape and ExactBinding:
        //◆  - top level: boxes tile the bytes exactly. The first is ftyp, major brand mp42, at least 8 payload
        //◆    bytes. Then exactly one mdat and, after it, exactly one moov; uuid, free and skip are opaque. Another
        //◆    type, a second ftyp, moov or mdat, a moov before mdat, another brand, or a size-0 box is
        //◆    UnsupportedLayout (size 0 is outside this profile, not proof of corruption). A header or box running
        //◆    past the end, or bytes that end without moov or mdat, is Truncated. A size smaller than its own header
        //◆    is Malformed;
        //◆  - inside moov: every entered box's children tile it, else Malformed (an overrun, an undersized or a
        //◆    size-0 child). Each required box occurs exactly once, else UnsupportedLayout: mvhd and trak in moov
        //◆    (an mvex, the fragmented form, is UnsupportedLayout); tkhd and mdia in trak; mdhd, hdlr and minf in
        //◆    mdia; vmhd and stbl in minf; stsd, stts, stsc, stsz and exactly one of stco or co64 in stbl;
        //◆  - hdlr: handler vide, else UnsupportedLayout (an audio or other track); under 12 payload bytes is
        //◆    Malformed;
        //◆  - stsd: exactly one entry, which fills it, else Malformed (entry count other than 1 is
        //◆    UnsupportedLayout); the entry is avc1 (another codec is UnsupportedLayout) with its 78-byte visual
        //◆    header (shorter is Malformed) and exactly one avcC; its width and height equal tkhd's, else Malformed;
        //◆  - tkhd: version 0 (84 payload bytes) or 1 (96); another version, a longer box, a 16.16 dimension with
        //◆    a fraction, or a zero dimension is UnsupportedLayout; a shorter box is Malformed;
        //◆  - tables: stts, stsc, stsz, stco and co64 lengths equal their entry counts (computed without overflow),
        //◆    else Malformed; zero samples or zero entries is UnsupportedLayout (no usable media); the samples'
        //◆    total size fits mdat's payload and every chunk's samples lie inside it (ChunkExtents), else Malformed;
        //◆  - dimensions above Bounds.MaxWidth or MaxHeight are OverBound.
        //◆  Sample bytes are not decoded: frame content and timing belong to the encoder's decode-back.
        //◇ The layout is as observed from that sink: moov after mdat. The moov-first option is unobserved, so it is
        //◇  not admitted.
        internal static QualificationResult Decide(CandidateRead read, QualificationRequest request)
        {
            QualificationResult refused = RequestShape.Check(request, RepresentationKind.Mp4);
            if (refused != null) return refused;
            QualificationResult unbound = ExactBinding.Check(read, request);
            if (unbound != null) return unbound;
            byte[] bytes = read.Bytes;

            long at = 0;
            int boxes = 0;
            Mp4Box movie = null;
            Mp4Box data = null;
            while (at < bytes.Length)
            {
                Mp4Box box = ReadBox(bytes, at, bytes.Length);
                if (box.Read == Mp4BoxRead.Short) return Refused(QualificationRefusal.Truncated);
                if (box.Read == Mp4BoxRead.Undersized) return Refused(QualificationRefusal.Malformed);
                if (box.Read == Mp4BoxRead.ToEnd) return Refused(QualificationRefusal.UnsupportedLayout);
                if (boxes == 0)
                {
                    if (box.Type != Ftyp) return Refused(QualificationRefusal.UnsupportedLayout);
                    if (box.End - box.Payload < 8) return Refused(QualificationRefusal.Malformed);
                    if (BigEndian32(bytes, box.Payload) != Mp42) return Refused(QualificationRefusal.UnsupportedLayout);
                }
                else if (box.Type == Moov)
                {
                    if (movie != null) return Refused(QualificationRefusal.UnsupportedLayout);
                    if (data == null) return Refused(QualificationRefusal.UnsupportedLayout);
                    movie = box;
                }
                else if (box.Type == Mdat)
                {
                    if (data != null) return Refused(QualificationRefusal.UnsupportedLayout);
                    data = box;
                }
                else if (box.Type != Uuid && box.Type != Free && box.Type != Skip)
                {
                    return Refused(QualificationRefusal.UnsupportedLayout);
                }
                boxes++;
                at = box.End;
            }
            if (movie == null || data == null) return Refused(QualificationRefusal.Truncated);

            QualificationRefusal layout = Movie(bytes, movie, data);
            if (layout != QualificationRefusal.None) return Refused(layout);
            Mp4Box header = Only(bytes, Only(bytes, movie, Trak), Tkhd);
            int width = Dimension(bytes, header, 0);
            int height = Dimension(bytes, header, 4);
            if (width > request.Bounds.MaxWidth || height > request.Bounds.MaxHeight) return Refused(QualificationRefusal.OverBound);
            return QualificationAnswer.Qualified(request, read.Length, width, height);
        }

        private static QualificationRefusal Movie(byte[] bytes, Mp4Box movie, Mp4Box data)
        {
            if (!Tiles(bytes, movie.Payload, movie.End)) return QualificationRefusal.Malformed;
            if (Count(bytes, movie, Mvex) != 0 || Count(bytes, movie, Mvhd) != 1 || Count(bytes, movie, Trak) != 1) return QualificationRefusal.UnsupportedLayout;
            Mp4Box track = Only(bytes, movie, Trak);
            if (!Tiles(bytes, track.Payload, track.End)) return QualificationRefusal.Malformed;
            if (Count(bytes, track, Tkhd) != 1 || Count(bytes, track, Mdia) != 1) return QualificationRefusal.UnsupportedLayout;
            Mp4Box header = Only(bytes, track, Tkhd);
            QualificationRefusal headerDefect = TrackHeader(bytes, header);
            if (headerDefect != QualificationRefusal.None) return headerDefect;

            Mp4Box media = Only(bytes, track, Mdia);
            if (!Tiles(bytes, media.Payload, media.End)) return QualificationRefusal.Malformed;
            if (Count(bytes, media, Mdhd) != 1 || Count(bytes, media, Hdlr) != 1 || Count(bytes, media, Minf) != 1) return QualificationRefusal.UnsupportedLayout;
            Mp4Box handler = Only(bytes, media, Hdlr);
            if (handler.End - handler.Payload < 12) return QualificationRefusal.Malformed;
            if (BigEndian32(bytes, handler.Payload + 8) != Vide) return QualificationRefusal.UnsupportedLayout;

            Mp4Box information = Only(bytes, media, Minf);
            if (!Tiles(bytes, information.Payload, information.End)) return QualificationRefusal.Malformed;
            if (Count(bytes, information, Vmhd) != 1 || Count(bytes, information, Stbl) != 1) return QualificationRefusal.UnsupportedLayout;

            Mp4Box table = Only(bytes, information, Stbl);
            if (!Tiles(bytes, table.Payload, table.End)) return QualificationRefusal.Malformed;
            if (Count(bytes, table, Stsd) != 1 || Count(bytes, table, Stts) != 1 || Count(bytes, table, Stsc) != 1 || Count(bytes, table, Stsz) != 1) return QualificationRefusal.UnsupportedLayout;
            if (Count(bytes, table, Stco) + Count(bytes, table, Co64) != 1) return QualificationRefusal.UnsupportedLayout;

            QualificationRefusal entryDefect = SampleEntry(bytes, Only(bytes, table, Stsd), header);
            if (entryDefect != QualificationRefusal.None) return entryDefect;
            QualificationRefusal timing = Entries(bytes, Only(bytes, table, Stts), 8);
            if (timing != QualificationRefusal.None) return timing;
            QualificationRefusal chunking = Entries(bytes, Only(bytes, table, Stsc), 12);
            if (chunking != QualificationRefusal.None) return chunking;
            Mp4Box sizeBox = Only(bytes, table, Stsz);
            QualificationRefusal sizes = SampleSizes(bytes, sizeBox, data);
            if (sizes != QualificationRefusal.None) return sizes;
            Mp4Box offsets = Only(bytes, table, Stco);
            long offsetSize = 4;
            if (offsets == null)
            {
                offsets = Only(bytes, table, Co64);
                offsetSize = 8;
            }
            QualificationRefusal offsetShape = Entries(bytes, offsets, offsetSize);
            if (offsetShape != QualificationRefusal.None) return offsetShape;
            return ChunkExtents(bytes, Only(bytes, table, Stsc), sizeBox, offsets, offsetSize, data);
        }

        //◆ the stsc runs assign samples to chunks in order: the first run starts at chunk 1, runs start at
        //◆  strictly increasing chunks no later than the last chunk, each run has at least one sample per chunk and
        //◆  sample description 1, and the chunks consume exactly the stsz sample count. Each chunk starts inside mdat's
        //◆  payload and its samples end at or before mdat's end. Else Malformed. The work is bounded by the table
        //◆  lengths, never by a declared count alone.
        private static QualificationRefusal ChunkExtents(byte[] bytes, Mp4Box runs, Mp4Box sizes, Mp4Box offsets, long offsetSize, Mp4Box data)
        {
            long runCount = BigEndian32(bytes, runs.Payload + 4);
            long chunkCount = BigEndian32(bytes, offsets.Payload + 4);
            long previous = 0;
            for (long run = 0; run < runCount; run++)
            {
                long at = runs.Payload + 8 + run * 12;
                long first = BigEndian32(bytes, at);
                if (run == 0 ? first != 1 : first <= previous) return QualificationRefusal.Malformed;
                if (first > chunkCount || BigEndian32(bytes, at + 4) == 0 || BigEndian32(bytes, at + 8) != 1) return QualificationRefusal.Malformed;
                previous = first;
            }
            long uniform = BigEndian32(bytes, sizes.Payload + 4);
            long sampleCount = BigEndian32(bytes, sizes.Payload + 8);
            long sample = 0;
            long current = 0;
            for (long chunk = 1; chunk <= chunkCount; chunk++)
            {
                while (current + 1 < runCount && BigEndian32(bytes, runs.Payload + 8 + (current + 1) * 12) <= chunk) current++;
                long perChunk = BigEndian32(bytes, runs.Payload + 8 + current * 12 + 4);
                long at = offsets.Payload + 8 + (chunk - 1) * offsetSize;
                ulong start = offsetSize == 8 ? ((ulong)BigEndian32(bytes, at) << 32) | BigEndian32(bytes, at + 4) : BigEndian32(bytes, at);
                if (start < (ulong)data.Payload || start >= (ulong)data.End) return QualificationRefusal.Malformed;
                long end = (long)start;
                for (long k = 0; k < perChunk; k++)
                {
                    if (sample >= sampleCount) return QualificationRefusal.Malformed;
                    end += uniform != 0 ? uniform : BigEndian32(bytes, sizes.Payload + 12 + sample * 4);
                    sample++;
                    if (end > data.End) return QualificationRefusal.Malformed;
                }
            }
            if (sample != sampleCount) return QualificationRefusal.Malformed;
            return QualificationRefusal.None;
        }

        private static QualificationRefusal TrackHeader(byte[] bytes, Mp4Box header)
        {
            long size = header.End - header.Payload;
            if (size < 4) return QualificationRefusal.Malformed;
            int version = bytes[header.Payload];
            if (version != 0 && version != 1) return QualificationRefusal.UnsupportedLayout;
            long expected = version == 0 ? 84 : 96;
            if (size < expected) return QualificationRefusal.Malformed;
            if (size > expected) return QualificationRefusal.UnsupportedLayout;
            uint width = BigEndian32(bytes, DimensionsAt(bytes, header));
            uint height = BigEndian32(bytes, DimensionsAt(bytes, header) + 4);
            if ((width & 0xFFFF) != 0 || (height & 0xFFFF) != 0) return QualificationRefusal.UnsupportedLayout;
            if ((width >> 16) == 0 || (height >> 16) == 0) return QualificationRefusal.UnsupportedLayout;
            return QualificationRefusal.None;
        }

        private static QualificationRefusal SampleEntry(byte[] bytes, Mp4Box description, Mp4Box header)
        {
            if (description.End - description.Payload < 8) return QualificationRefusal.Malformed;
            if (BigEndian32(bytes, description.Payload + 4) != 1) return QualificationRefusal.UnsupportedLayout;
            Mp4Box entry = ReadBox(bytes, description.Payload + 8, description.End);
            if (entry.Read != Mp4BoxRead.Whole || entry.End != description.End) return QualificationRefusal.Malformed;
            if (entry.Type != Avc1) return QualificationRefusal.UnsupportedLayout;
            if (entry.End - entry.Payload < 78) return QualificationRefusal.Malformed;
            if (!Tiles(bytes, entry.Payload + 78, entry.End)) return QualificationRefusal.Malformed;
            if (Count(bytes, entry.Payload + 78, entry.End, AvcC) != 1) return QualificationRefusal.UnsupportedLayout;
            int width = BigEndian16(bytes, entry.Payload + 24);
            int height = BigEndian16(bytes, entry.Payload + 26);
            if (width != Dimension(bytes, header, 0) || height != Dimension(bytes, header, 4)) return QualificationRefusal.Malformed;
            return QualificationRefusal.None;
        }

        //◆ a full box of a 4-byte entry count followed by fixed-size entries.
        private static QualificationRefusal Entries(byte[] bytes, Mp4Box box, long entrySize)
        {
            long size = box.End - box.Payload;
            if (size < 8) return QualificationRefusal.Malformed;
            long count = BigEndian32(bytes, box.Payload + 4);
            if (size != 8 + count * entrySize) return QualificationRefusal.Malformed;
            if (count == 0) return QualificationRefusal.UnsupportedLayout;
            return QualificationRefusal.None;
        }

        private static QualificationRefusal SampleSizes(byte[] bytes, Mp4Box box, Mp4Box data)
        {
            long size = box.End - box.Payload;
            if (size < 12) return QualificationRefusal.Malformed;
            long uniform = BigEndian32(bytes, box.Payload + 4);
            long count = BigEndian32(bytes, box.Payload + 8);
            long capacity = data.End - data.Payload;
            if (size != (uniform == 0 ? 12 + count * 4 : 12)) return QualificationRefusal.Malformed;
            if (count == 0) return QualificationRefusal.UnsupportedLayout;
            if (uniform != 0) return count > capacity / uniform ? QualificationRefusal.Malformed : QualificationRefusal.None;
            long total = 0;
            for (long i = 0; i < count; i++)
            {
                total += BigEndian32(bytes, box.Payload + 12 + i * 4);
                if (total > capacity) return QualificationRefusal.Malformed;
            }
            return QualificationRefusal.None;
        }

        private static long DimensionsAt(byte[] bytes, Mp4Box header)
        {
            return header.Payload + (bytes[header.Payload] == 1 ? 88 : 76);
        }

        //◆ the whole-pixel tkhd width (delta 0) or height (delta 4) of a header TrackHeader accepted.
        private static int Dimension(byte[] bytes, Mp4Box header, int delta)
        {
            return (int)(BigEndian32(bytes, DimensionsAt(bytes, header) + delta) >> 16);
        }

        private static bool Tiles(byte[] bytes, long start, long end)
        {
            for (long at = start; at < end;)
            {
                Mp4Box child = ReadBox(bytes, at, end);
                if (child.Read != Mp4BoxRead.Whole) return false;
                at = child.End;
            }
            return true;
        }

        private static int Count(byte[] bytes, Mp4Box parent, uint type)
        {
            return Count(bytes, parent.Payload, parent.End, type);
        }

        //◆ Precondition: Tiles(start, end).
        private static int Count(byte[] bytes, long start, long end, uint type)
        {
            int count = 0;
            for (long at = start; at < end;)
            {
                Mp4Box child = ReadBox(bytes, at, end);
                if (child.Type == type) count++;
                at = child.End;
            }
            return count;
        }

        //◆ Precondition: the parent's children tile it; the first child of that type, or null.
        private static Mp4Box Only(byte[] bytes, Mp4Box parent, uint type)
        {
            for (long at = parent.Payload; at < parent.End;)
            {
                Mp4Box child = ReadBox(bytes, at, parent.End);
                if (child.Type == type) return child;
                at = child.End;
            }
            return null;
        }

        private static Mp4Box ReadBox(byte[] bytes, long at, long limit)
        {
            long remaining = limit - at;
            if (remaining < 8) return new Mp4Box(Mp4BoxRead.Short, 0, 0, 0);
            uint size = BigEndian32(bytes, at);
            uint type = BigEndian32(bytes, at + 4);
            if (size == 0) return new Mp4Box(Mp4BoxRead.ToEnd, type, 0, 0);
            if (size == 1)
            {
                if (remaining < 16) return new Mp4Box(Mp4BoxRead.Short, type, 0, 0);
                ulong large = ((ulong)BigEndian32(bytes, at + 8) << 32) | BigEndian32(bytes, at + 12);
                if (large < 16) return new Mp4Box(Mp4BoxRead.Undersized, type, 0, 0);
                if (large > (ulong)remaining) return new Mp4Box(Mp4BoxRead.Short, type, 0, 0);
                return new Mp4Box(Mp4BoxRead.Whole, type, at + 16, at + (long)large);
            }
            if (size < 8) return new Mp4Box(Mp4BoxRead.Undersized, type, 0, 0);
            if (size > remaining) return new Mp4Box(Mp4BoxRead.Short, type, 0, 0);
            return new Mp4Box(Mp4BoxRead.Whole, type, at + 8, at + size);
        }

        private static QualificationResult Refused(QualificationRefusal refusal)
        {
            return QualificationAnswer.Refused(refusal);
        }

        private static uint BigEndian32(byte[] bytes, long at)
        {
            return ((uint)bytes[at] << 24) | ((uint)bytes[at + 1] << 16) | ((uint)bytes[at + 2] << 8) | bytes[at + 3];
        }

        private static int BigEndian16(byte[] bytes, long at)
        {
            return (bytes[at] << 8) | bytes[at + 1];
        }
    }
}
