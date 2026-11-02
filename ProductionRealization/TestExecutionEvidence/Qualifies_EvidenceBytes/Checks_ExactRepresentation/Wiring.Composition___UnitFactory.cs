//◆ Construct byte, native image and pure framing qualification.
//◆ Best-known arts: explicit composition; dependency inversion.
//◇ Minimal sufficiency: reuse one pure format rule without another decoder or framework.
using System;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    //◆ used only by Qualifies_EvidenceBytes's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        //◆ the representation qualification with its candidate-byte and decoder Mechanisms, offered twice:
        //◆  for qualification and, to the box composition only, for retiring the decoder's native tail.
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
