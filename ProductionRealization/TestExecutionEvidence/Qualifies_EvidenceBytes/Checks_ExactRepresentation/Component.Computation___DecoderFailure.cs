// ◆ What a failed platform decode step says about the bytes: a data defect, or nothing at all.
namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class DecoderFailure
    {
        // [Constraint] GDI+ InvalidParameter: the status the platform decoder returns for defective image data
        //   (garbage, empty bytes, a cut header, a wrong signature, a zero frame dimension).
        internal const int InvalidParameter = 2;

        // [Constraint] a nonzero GDI+ status: InvalidParameter is a defect of the bytes (Undecodable); any other
        //   status (out of memory, generic, internal, access) says nothing about the bytes and is Unavailable, so it
        //   can never become a permanent representation refusal.
        internal static ImageDecodeStatus OfStatus(int status)
        {
            return status == InvalidParameter ? ImageDecodeStatus.Undecodable : ImageDecodeStatus.Unavailable;
        }

        // [Constraint] an unexpected exception from a decode step says nothing about the bytes: Unavailable.
        internal static ImageDecodeStatus OfException()
        {
            return ImageDecodeStatus.Unavailable;
        }
    }
}
