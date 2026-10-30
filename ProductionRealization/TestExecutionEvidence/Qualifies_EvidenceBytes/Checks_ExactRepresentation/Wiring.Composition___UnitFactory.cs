//◆ Inert wiring of exact-representation qualification with its candidate-byte reader and platform decoder.
using System;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    //◆ used only by Qualifies_EvidenceBytes's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        //◆ the representation qualification with its candidate-byte and decoder Mechanisms, offered twice:
        //◆  for qualification and, to the box composition only, for retiring the decoder's native tail.
        public static void Create(string allowedCandidateRoot, TimeProvider time, out IRepresentationQualification qualification, out IQualificationRetirement retirement)
        {
            RepresentationQualification unit = new RepresentationQualification(new CandidateBytes(allowedCandidateRoot, time), new DecodedImage(time), time);
            qualification = unit;
            retirement = unit;
        }
    }
}
