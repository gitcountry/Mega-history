//◆ Scope:        Distinguishes definite malformed bytes from unestablished platform decode failures.
//◆ Best-known arts: explicit uncertainty; pure classification.
//◇ Minimal sufficiency: known decoder statuses only; exceptions never prove bad data.
namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class DecoderFailure
    {
        //◇ Assumption:
        //◇   Source:     Observed GDI+ decode failures.
        //◇   Fact:       InvalidParameter was returned for garbage, empty bytes, a cut header, a wrong signature and a
        //◇               zero frame dimension.
        internal const int InvalidParameter = 2;

        //◆ Meaning:
        //◆   From:       A nonzero GDI+ status.
        //◆   Warrants:   InvalidParameter establishes Undecodable. Other failures leave the bytes unestablished.
        internal static ImageDecodeStatus OfStatus(int status)
        {
            return status == InvalidParameter ? ImageDecodeStatus.Undecodable : ImageDecodeStatus.Unavailable;
        }

        //◆ Meaning:
        //◆   From:       An unexpected exception during decode.
        //◆   Warrants:   Unavailable.
        //◆   Excludes:   A defect in the candidate bytes.
        internal static ImageDecodeStatus OfException()
        {
            return ImageDecodeStatus.Unavailable;
        }
    }
}
