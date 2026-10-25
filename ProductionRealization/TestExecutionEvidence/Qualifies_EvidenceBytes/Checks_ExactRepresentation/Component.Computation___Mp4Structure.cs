// ◆ The layout Mega's own encoder writes, walked no deeper than that layout; no generic MP4 validation.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class Mp4Structure
    {
        private const uint Ftyp = 0x66747970;
        private const uint Moov = 0x6D6F6F76;
        private const uint Mdat = 0x6D646174;
        private const uint Free = 0x66726565;
        private const uint Skip = 0x736B6970;
        private const uint Mvhd = 0x6D766864;
        private const uint Trak = 0x7472616B;
        private const uint Tkhd = 0x746B6864;

        // [Constraint] a candidate layout, not yet confirmed against the real encoder's output, so the Mp4 rule is not
        //   accepted. After RequestShape and ExactBinding, first defect left to right:
        //   - top level: boxes tile the bytes exactly; the first is ftyp with at least 8 payload bytes; exactly one
        //     moov and one mdat in either order; free and skip are allowed. Another type, a second ftyp, moov or mdat,
        //     or a size-0 box (the unfinalized form) is UnsupportedLayout; a header or box past the end, or bytes
        //     ending without moov or mdat, is Truncated; a size smaller than its header is Malformed;
        //   - moov: children tile it, any child overrunning it is Malformed; exactly one mvhd and one trak, else
        //     UnsupportedLayout; that trak likewise holds exactly one tkhd; other children are walked for tiling only;
        //   - tkhd: version 0 (84 payload bytes) or 1 (96); another version, a longer box, a 16.16 dimension with a
        //     fraction, or a zero dimension is UnsupportedLayout; a shorter box is Malformed; a dimension above
        //     Bounds.MaxWidth or MaxHeight is OverBound. mdat content is not examined.
        internal static QualificationResult Decide(CandidateRead read, QualificationRequest request)
        {
            QualificationResult refused = RequestShape.Check(request, RepresentationKind.Mp4);
            if (refused != null) return refused;
            QualificationResult unbound = ExactBinding.Check(read, request);
            if (unbound != null) return unbound;
            byte[] bytes = read.Bytes;

            long at = 0;
            int boxes = 0;
            int movies = 0;
            int data = 0;
            Mp4Box movie = null;
            while (at < bytes.Length)
            {
                Mp4Box box = ReadBox(bytes, at, bytes.Length);
                if (box.Read == Mp4BoxRead.Short) return QualificationAnswer.Refused(QualificationRefusal.Truncated);
                if (box.Read == Mp4BoxRead.Undersized) return QualificationAnswer.Refused(QualificationRefusal.Malformed);
                if (box.Read == Mp4BoxRead.ToEnd) return QualificationAnswer.Refused(QualificationRefusal.UnsupportedLayout);
                if (boxes == 0)
                {
                    if (box.Type != Ftyp) return QualificationAnswer.Refused(QualificationRefusal.UnsupportedLayout);
                    if (box.End - box.Payload < 8) return QualificationAnswer.Refused(QualificationRefusal.Malformed);
                }
                else if (box.Type == Moov)
                {
                    movies++;
                    if (movies > 1) return QualificationAnswer.Refused(QualificationRefusal.UnsupportedLayout);
                    movie = box;
                }
                else if (box.Type == Mdat)
                {
                    data++;
                    if (data > 1) return QualificationAnswer.Refused(QualificationRefusal.UnsupportedLayout);
                }
                else if (box.Type != Free && box.Type != Skip)
                {
                    return QualificationAnswer.Refused(QualificationRefusal.UnsupportedLayout);
                }
                boxes++;
                at = box.End;
            }
            if (movies == 0 || data == 0) return QualificationAnswer.Refused(QualificationRefusal.Truncated);

            int headers = 0;
            int tracks = 0;
            Mp4Box track = null;
            for (at = movie.Payload; at < movie.End;)
            {
                Mp4Box child = ReadBox(bytes, at, movie.End);
                if (child.Read != Mp4BoxRead.Whole) return QualificationAnswer.Refused(QualificationRefusal.Malformed);
                if (child.Type == Mvhd) headers++;
                if (child.Type == Trak)
                {
                    tracks++;
                    track = child;
                }
                at = child.End;
            }
            if (headers != 1 || tracks != 1) return QualificationAnswer.Refused(QualificationRefusal.UnsupportedLayout);

            int trackHeaders = 0;
            Mp4Box trackHeader = null;
            for (at = track.Payload; at < track.End;)
            {
                Mp4Box child = ReadBox(bytes, at, track.End);
                if (child.Read != Mp4BoxRead.Whole) return QualificationAnswer.Refused(QualificationRefusal.Malformed);
                if (child.Type == Tkhd)
                {
                    trackHeaders++;
                    trackHeader = child;
                }
                at = child.End;
            }
            if (trackHeaders != 1) return QualificationAnswer.Refused(QualificationRefusal.UnsupportedLayout);

            long size = trackHeader.End - trackHeader.Payload;
            if (size < 4) return QualificationAnswer.Refused(QualificationRefusal.Malformed);
            int version = bytes[trackHeader.Payload];
            long expected;
            long dimensions;
            if (version == 0)
            {
                expected = 84;
                dimensions = 76;
            }
            else if (version == 1)
            {
                expected = 96;
                dimensions = 88;
            }
            else
            {
                return QualificationAnswer.Refused(QualificationRefusal.UnsupportedLayout);
            }
            if (size < expected) return QualificationAnswer.Refused(QualificationRefusal.Malformed);
            if (size > expected) return QualificationAnswer.Refused(QualificationRefusal.UnsupportedLayout);
            uint width = BigEndian32(bytes, trackHeader.Payload + dimensions);
            uint height = BigEndian32(bytes, trackHeader.Payload + dimensions + 4);
            if ((width & 0xFFFF) != 0 || (height & 0xFFFF) != 0) return QualificationAnswer.Refused(QualificationRefusal.UnsupportedLayout);
            int pixelsWide = (int)(width >> 16);
            int pixelsHigh = (int)(height >> 16);
            if (pixelsWide == 0 || pixelsHigh == 0) return QualificationAnswer.Refused(QualificationRefusal.UnsupportedLayout);
            if (pixelsWide > request.Bounds.MaxWidth || pixelsHigh > request.Bounds.MaxHeight) return QualificationAnswer.Refused(QualificationRefusal.OverBound);
            return QualificationAnswer.Qualified(request, read.Length, pixelsWide, pixelsHigh);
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

        private static uint BigEndian32(byte[] bytes, long at)
        {
            return ((uint)bytes[at] << 24) | ((uint)bytes[at + 1] << 16) | ((uint)bytes[at + 2] << 8) | bytes[at + 3];
        }
    }
}
