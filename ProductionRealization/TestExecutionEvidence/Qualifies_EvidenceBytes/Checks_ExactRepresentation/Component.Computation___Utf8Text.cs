// ◆ Strict bounded UTF-8 text admission.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class Utf8Text
    {
        // [Constraint] after RequestShape and ExactBinding: every byte sequence is well formed per Unicode Table 3-7
        //   (no overlong form, no surrogate, nothing above U+10FFFF). A sequence cut off by the end of the bytes is
        //   Truncated; any other ill-formed byte is Malformed. A BOM and empty text are well formed. Text has no
        //   dimensions: Width and Height are 0 and the image bounds do not apply.
        internal static QualificationResult Decide(CandidateRead read, QualificationRequest request)
        {
            QualificationResult refused = RequestShape.Check(request, RepresentationKind.Utf8Text);
            if (refused != null) return refused;
            QualificationResult unbound = ExactBinding.Check(read, request);
            if (unbound != null) return unbound;
            QualificationRefusal defect = Scan(read.Bytes);
            if (defect != QualificationRefusal.None) return QualificationAnswer.Refused(defect);
            return QualificationAnswer.Qualified(request, read.Length, 0, 0);
        }

        private static QualificationRefusal Scan(byte[] bytes)
        {
            int at = 0;
            while (at < bytes.Length)
            {
                int lead = bytes[at];
                if (lead <= 0x7F)
                {
                    at++;
                    continue;
                }
                int trailing;
                int low = 0x80;
                int high = 0xBF;
                if (lead >= 0xC2 && lead <= 0xDF) trailing = 1;
                else if (lead == 0xE0) { trailing = 2; low = 0xA0; }
                else if (lead >= 0xE1 && lead <= 0xEC) trailing = 2;
                else if (lead == 0xED) { trailing = 2; high = 0x9F; }
                else if (lead == 0xEE || lead == 0xEF) trailing = 2;
                else if (lead == 0xF0) { trailing = 3; low = 0x90; }
                else if (lead >= 0xF1 && lead <= 0xF3) trailing = 3;
                else if (lead == 0xF4) { trailing = 3; high = 0x8F; }
                else return QualificationRefusal.Malformed;
                for (int k = 1; k <= trailing; k++)
                {
                    if (at + k >= bytes.Length) return QualificationRefusal.Truncated;
                    int next = bytes[at + k];
                    int min = k == 1 ? low : 0x80;
                    int max = k == 1 ? high : 0xBF;
                    if (next < min || next > max) return QualificationRefusal.Malformed;
                }
                at += trailing + 1;
            }
            return QualificationRefusal.None;
        }
    }
}
