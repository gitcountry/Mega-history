// ◆ The container facts of one accepted MP4, read from its bytes alone: major brand, first sample entry's code, movie
//   duration and the video track's sample count; a closed value, no resource held.
using System;
using System.Text;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] A minimal ISO box walker for the layout the encoder writes (ftyp, moov with mvhd and
    //   trak/mdia/minf/stbl holding stsd and stsz, mdat). It is a reader for recording facts, not a validator: an
    //   unreadable box leaves its fact at its default (empty code, zero) and never throws for a truncated tail.
    internal sealed class Mp4Facts
    {
        private Mp4Facts() { }

        internal string Brand { get; private set; } = "";
        internal string Codec { get; private set; } = "";
        internal double DurationSeconds { get; private set; }
        internal long Samples { get; private set; }

        internal static Mp4Facts Read(byte[] bytes)
        {
            var facts = new Mp4Facts();
            Walk(bytes, 0, bytes.Length, facts);
            return facts;
        }

        private static void Walk(byte[] bytes, int from, int to, Mp4Facts facts)
        {
            int at = from;
            while (at + 8 <= to)
            {
                long size = U32(bytes, at);
                string type = Encoding.ASCII.GetString(bytes, at + 4, 4);
                int header = 8;
                if (size == 1 && at + 16 <= to) { size = (long)U64(bytes, at + 8); header = 16; }
                else if (size == 0) size = to - at;
                if (size < header || at + size > to) return;
                int body = at + header, end = (int)(at + size);
                switch (type)
                {
                    case "ftyp": if (end - body >= 4) facts.Brand = Encoding.ASCII.GetString(bytes, body, 4); break;
                    case "mvhd": Movie(bytes, body, end, facts); break;
                    case "stsd": if (end - body >= 16) facts.Codec = facts.Codec.Length == 0 ? Encoding.ASCII.GetString(bytes, body + 12, 4) : facts.Codec; break;
                    case "stsz": if (end - body >= 12 && facts.Samples == 0) facts.Samples = U32(bytes, body + 8); break;
                    case "moov": case "trak": case "mdia": case "minf": case "stbl": Walk(bytes, body, end, facts); break;
                }
                at = end;
            }
        }

        private static void Movie(byte[] bytes, int body, int end, Mp4Facts facts)
        {
            if (end - body < 20) return;
            int version = bytes[body];
            if (version == 0 && end - body >= 20)
            {
                long scale = U32(bytes, body + 12), duration = U32(bytes, body + 16);
                if (scale > 0) facts.DurationSeconds = (double)duration / scale;
            }
            else if (version == 1 && end - body >= 32)
            {
                long scale = U32(bytes, body + 20);
                ulong duration = U64(bytes, body + 24);
                if (scale > 0) facts.DurationSeconds = (double)duration / scale;
            }
        }

        private static long U32(byte[] b, int at) { return ((long)b[at] << 24) | ((long)b[at + 1] << 16) | ((long)b[at + 2] << 8) | b[at + 3]; }
        private static ulong U64(byte[] b, int at) { return ((ulong)U32(b, at) << 32) | (ulong)U32(b, at + 4); }
    }
}
