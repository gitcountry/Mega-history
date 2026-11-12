//◆ Scope: Construct the shared pure JPEG framing capability exported on the qualifier API.
namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_JpegFraming
{
    public static class UnitFactory
    {
        public static IJpegFramingRules Create()
        {
            return new JpegFraming();
        }
    }
}
