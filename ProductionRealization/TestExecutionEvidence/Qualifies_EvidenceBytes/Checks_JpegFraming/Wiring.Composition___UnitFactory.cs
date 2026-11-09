//◆ Scope:        Construct the shared pure JPEG framing capability exported on the qualifier API.
//◆ Best-known arts: composition root; dependency inversion; functional core.
//◇ Minimal sufficiency: no native decoder, codec service or foreign concrete unit type is exported.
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
