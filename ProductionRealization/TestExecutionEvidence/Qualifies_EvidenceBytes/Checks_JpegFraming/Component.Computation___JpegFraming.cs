//◆ Scope: Inspect the bounded JPEG frame markers and declared dimensions without I/O or native allocation.
//◆ Best-known arts: functional core; validation before allocation; bounded parsing.
//◇ Minimal sufficiency: one framing rule serves capture and encoding; still decoding remains separately qualified.
namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_JpegFraming
{
    internal sealed class JpegFraming : IJpegFramingRules
    {
        private const byte MarkerPrefix = 0xFF;
        private const byte Soi = 0xD8;
        private const byte Eoi = 0xD9;
        private const byte Sos = 0xDA;
        private const byte Tem = 0x01;
        private const byte Rst0 = 0xD0;
        private const byte Rst7 = 0xD7;
        private const byte Sof0 = 0xC0;
        private const byte Sof15 = 0xCF;
        private const byte Dht = 0xC4;
        private const byte Jpg = 0xC8;
        private const byte Dac = 0xCC;

        public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
        {
            if (bytes == null || bytes.Length == 0) return Refuse(QualificationRefusal.Truncated);
            if (bytes.Length < 2 || bytes[0] != MarkerPrefix || bytes[1] != Soi) return Refuse(QualificationRefusal.Malformed);
            bool dimensionsKnown = false;
            int width = 0;
            int height = 0;
            int pos = 2;
            while (pos < bytes.Length)
            {
                if (bytes[pos] != MarkerPrefix) return Refuse(QualificationRefusal.Malformed);
                //◇ CiteReliedOnFact:
                //◇   Source:     T.81 B.1.1.3.
                //◇   Fact:       A run of 0xFF fill bytes may precede the following marker code.
                while (pos < bytes.Length && bytes[pos] == MarkerPrefix) pos++;
                if (pos >= bytes.Length) return Refuse(QualificationRefusal.Truncated);
                byte code = bytes[pos];
                pos++;
                //◇ CiteReliedOnFact:
                //◇   Source:     T.81 B.1.1.3.
                //◇   Fact:       TEM and restart markers carry no length field or payload.
                if (code == Tem || (code >= Rst0 && code <= Rst7)) continue;
                if (code == Eoi) break;
                if (pos + 1 >= bytes.Length) return Refuse(QualificationRefusal.Truncated);
                int segmentLength = (bytes[pos] << 8) | bytes[pos + 1];
                if (segmentLength < 2) return Refuse(QualificationRefusal.Malformed);
                int payloadStart = pos + 2;
                int payloadLength = segmentLength - 2;
                if (payloadStart + payloadLength > bytes.Length) return Refuse(QualificationRefusal.Truncated);
                bool frameHeader = code >= Sof0 && code <= Sof15 && code != Dht && code != Jpg && code != Dac;
                if (frameHeader && !dimensionsKnown)
                {
                    if (payloadLength < 5) return Refuse(QualificationRefusal.Truncated);
                    height = (bytes[payloadStart + 1] << 8) | bytes[payloadStart + 2];
                    width = (bytes[payloadStart + 3] << 8) | bytes[payloadStart + 4];
                    if (width > bounds.MaxWidth || height > bounds.MaxHeight) return Refuse(QualificationRefusal.OverBound);
                    dimensionsKnown = true;
                }
                pos = payloadStart + payloadLength;
                if (code == Sos) break;
            }
            if (!EndsWithEoi(bytes)) return Refuse(QualificationRefusal.Truncated);
            return new JpegFrameCheck(QualificationRefusal.None, dimensionsKnown, width, height);
        }

        private static bool EndsWithEoi(byte[] bytes)
        {
            int last = bytes.Length - 1;
            return last >= 1 && bytes[last - 1] == MarkerPrefix && bytes[last] == Eoi;
        }

        private static JpegFrameCheck Refuse(QualificationRefusal refusal)
        {
            return new JpegFrameCheck(refusal, false, 0, 0);
        }
    }
}
