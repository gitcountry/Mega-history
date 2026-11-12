//◆ Scope: Construct byte, native image and pure framing qualification.
using System;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public static class UnitFactory
    {
        //◆ Scope:        Share one qualification and native-tail retirement owner across both offers to box
        //◆               composition.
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
