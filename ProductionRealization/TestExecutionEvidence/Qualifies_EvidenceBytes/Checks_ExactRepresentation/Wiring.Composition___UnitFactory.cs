//◆ Scope:        Construct byte, native image and pure framing qualification.
//◆ Best-known arts: explicit composition; dependency inversion.
//◇ Minimal sufficiency: reuse one pure format rule without another decoder or framework.
using System;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public static class UnitFactory
    {
        //◆ Scope:
        //◆   Owns:       One qualification and native-tail retirement owner shared by both offers.
        //◆   Excludes:   Only box composition receives the retirement offer here.
        public static void Create(string allowedCandidateRoot, IJpegFramingRules jpeg, TimeProvider time,
            out IRepresentationQualification qualification, out IQualificationRetirement retirement)
        {
            var representation = new RepresentationQualification(new CandidateBytes(allowedCandidateRoot, time),
                new DecodedImage(time), jpeg, time);
            qualification = representation;
            retirement = representation;
        }
    }
}
