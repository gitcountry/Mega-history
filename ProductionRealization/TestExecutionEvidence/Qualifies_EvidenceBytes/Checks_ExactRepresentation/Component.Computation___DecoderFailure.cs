//◆ Distinguishes definite malformed bytes from unestablished platform decode failures.
//◆ Best-known arts: explicit uncertainty; pure classification.
//◇ Minimal sufficiency: known decoder statuses only; exceptions never prove bad data.
namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class DecoderFailure
    {
        //◇ GDI+ InvalidParameter: the status the platform decoder returns for defective image data
        //◇  (garbage, empty bytes, a cut header, a wrong signature, a zero frame dimension).
        internal const int InvalidParameter = 2;

        //◆ a nonzero GDI+ status: InvalidParameter is a defect of the bytes (Undecodable); any other
        //◆  status (out of memory, generic, internal, access) says nothing about the bytes and is Unavailable, so it
        //◆  can never become a permanent representation refusal.
        internal static ImageDecodeStatus OfStatus(int status)
        {
            return status == InvalidParameter ? ImageDecodeStatus.Undecodable : ImageDecodeStatus.Unavailable;
        }

        //◆ an unexpected exception from a decode step says nothing about the bytes: Unavailable.
        internal static ImageDecodeStatus OfException()
        {
            return ImageDecodeStatus.Unavailable;
        }
    }
}
