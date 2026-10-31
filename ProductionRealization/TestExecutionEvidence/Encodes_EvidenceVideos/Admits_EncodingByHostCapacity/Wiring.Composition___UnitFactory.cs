//◆ Construct encoding admission over the configured exact encoder exclusion.
//◆ Best-known arts: composition root; explicit resource ownership.
//◇ Minimal sufficiency: one admission rule and native exclusion replace a general resource governor.
using System;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    //◆ used only by Encodes_EvidenceVideos's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IEncodingAdmission Create(string exclusionDirectory, TimeProvider time)
        {
            return new EncodingAdmission(new EncoderExclusion(exclusionDirectory, time));
        }
    }
}
