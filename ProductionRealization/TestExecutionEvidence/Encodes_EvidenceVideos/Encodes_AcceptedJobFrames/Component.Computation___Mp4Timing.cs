// ◆ The sample timing an MPEG-4 'moov' box declares for its first video track, read from the box bytes alone.
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class Mp4Timing
    {
        // [Constraint] The first video track ('hdlr' vide): the media timescale from 'mdhd', sample durations from
        //   'stts', composition offsets from 'ctts' and the first edit's media time from 'elst'. Each sample's
        //   presentation is its decode time plus its offset minus that media time. At most `limit` samples are
        //   expanded. Found false when the boxes are absent, truncated or inconsistent.
        internal static Mp4Samples Read(byte[] moov, int limit)
        {
            var none = new Mp4Samples(false, 0, default(ImmutableArray<long>), default(ImmutableArray<long>));
            if (moov == null || limit < 0) return none;
            int at = 0;
            while (at < moov.Length)
            {
                Mp4Box box = Box(moov, at, moov.Length);
                if (!box.Found) return none;
                if (box.Type == "trak")
                {
                    Mp4Samples track = Track(moov, box.Body, box.End, limit);
                    if (track.Found) return track;
                }
                at = box.End;
            }
            return none;
        }

        private static Mp4Samples Track(byte[] file, int trak, int trakEnd, int limit)
        {
            var none = new Mp4Samples(false, 0, default(ImmutableArray<long>), default(ImmutableArray<long>));
            Mp4Box mdia = Find(file, trak, trakEnd, "mdia");
            if (!mdia.Found) return none;
            Mp4Box hdlr = Find(file, mdia.Body, mdia.End, "hdlr");
            if (!hdlr.Found || hdlr.End - hdlr.Body < 12 || Ascii(file, hdlr.Body + 8) != "vide") return none;
            Mp4Box mdhd = Find(file, mdia.Body, mdia.End, "mdhd");
            if (!mdhd.Found) return none;
            long timescale;
            if (file[mdhd.Body] == 1)
            {
                if (mdhd.End - mdhd.Body < 24) return none;
                timescale = U32(file, mdhd.Body + 20);
            }
            else
            {
                if (mdhd.End - mdhd.Body < 16) return none;
                timescale = U32(file, mdhd.Body + 12);
            }
            if (timescale <= 0) return none;
            Mp4Box minf = Find(file, mdia.Body, mdia.End, "minf");
            Mp4Box stbl = minf.Found ? Find(file, minf.Body, minf.End, "stbl") : minf;
            Mp4Box stts = stbl.Found ? Find(file, stbl.Body, stbl.End, "stts") : stbl;
            if (!stts.Found || stts.End - stts.Body < 8) return none;
            long mediaTime = 0;
            Mp4Box edts = Find(file, trak, trakEnd, "edts");
            Mp4Box elst = edts.Found ? Find(file, edts.Body, edts.End, "elst") : edts;
            if (elst.Found && elst.End - elst.Body >= 8 && U32(file, elst.Body + 4) >= 1)
            {
                if (file[elst.Body] == 1)
                {
                    if (elst.End - elst.Body < 24) return none;
                    mediaTime = (U32(file, elst.Body + 16) << 32) | U32(file, elst.Body + 20);
                }
                else
                {
                    if (elst.End - elst.Body < 16) return none;
                    mediaTime = (int)U32(file, elst.Body + 12);
                }
                if (mediaTime < 0) mediaTime = 0;
            }
            long entries = U32(file, stts.Body + 4);
            if (8 + entries * 8 > stts.End - stts.Body) return none;
            Mp4Box ctts = Find(file, stbl.Body, stbl.End, "ctts");
            bool hasOffsets = ctts.Found && ctts.End - ctts.Body >= 8;
            long offsetEntries = hasOffsets ? U32(file, ctts.Body + 4) : 0;
            if (hasOffsets && 8 + offsetEntries * 8 > ctts.End - ctts.Body) return none;
            long available = 0;
            for (long e = 0; e < entries && available < limit; e++) available += U32(file, stts.Body + 8 + (int)e * 8);
            int count = (int)(available < limit ? available : limit);
            var presentations = new long[count];
            var durations = new long[count];
            int filled = 0;
            long decodeTime = 0;
            int offsetEntry = 0;
            long offsetLeft = hasOffsets && offsetEntries > 0 ? U32(file, ctts.Body + 8) : 0;
            for (long e = 0; e < entries && filled < count; e++)
            {
                long run = U32(file, stts.Body + 8 + (int)e * 8);
                long delta = U32(file, stts.Body + 12 + (int)e * 8);
                for (long s = 0; s < run && filled < count; s++)
                {
                    long offset = 0;
                    if (hasOffsets)
                    {
                        while (offsetLeft == 0 && offsetEntry + 1 < offsetEntries)
                        {
                            offsetEntry++;
                            offsetLeft = U32(file, ctts.Body + 8 + offsetEntry * 8);
                        }
                        if (offsetLeft == 0) return none;
                        offset = file[ctts.Body] == 1 ? (int)U32(file, ctts.Body + 12 + offsetEntry * 8) : U32(file, ctts.Body + 12 + offsetEntry * 8);
                        offsetLeft--;
                    }
                    presentations[filled] = decodeTime + offset - mediaTime;
                    durations[filled] = delta;
                    filled++;
                    decodeTime += delta;
                }
            }
            return new Mp4Samples(true, timescale, ImmutableArray.Create(presentations), ImmutableArray.Create(durations));
        }

        // [Constraint] the first child box of `type` within [from, to): its body start (after the 8- or 16-byte
        //   header; a full box's version and flags stay in the body) and end.
        private static Mp4Box Find(byte[] file, int from, int to, string type)
        {
            int at = from;
            while (at < to)
            {
                Mp4Box box = Box(file, at, to);
                if (!box.Found || box.Type == type) return box;
                at = box.End;
            }
            return new Mp4Box(false, null, 0, 0);
        }

        private static Mp4Box Box(byte[] file, int at, int limit)
        {
            if (limit - at < 8) return new Mp4Box(false, null, 0, 0);
            long size = U32(file, at);
            string type = Ascii(file, at + 4);
            int header = 8;
            if (size == 1)
            {
                if (limit - at < 16) return new Mp4Box(false, null, 0, 0);
                size = (U32(file, at + 8) << 32) | U32(file, at + 12);
                header = 16;
            }
            else if (size == 0) size = limit - at;
            if (size < header || size > limit - at) return new Mp4Box(false, null, 0, 0);
            return new Mp4Box(true, type, at + header, (int)(at + size));
        }

        private static long U32(byte[] file, int at)
        {
            if (at < 0 || at + 4 > file.Length) return 0;
            return ((long)file[at] << 24) | ((long)file[at + 1] << 16) | ((long)file[at + 2] << 8) | file[at + 3];
        }

        private static string Ascii(byte[] file, int at)
        {
            if (at < 0 || at + 4 > file.Length) return "";
            return new string(new[] { (char)file[at], (char)file[at + 1], (char)file[at + 2], (char)file[at + 3] });
        }
    }
}
