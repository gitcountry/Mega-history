//◆ Scope: Construct encoding admission over the configured exact encoder exclusion.
using System;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    public static class UnitFactory
    {
        public static IEncodingAdmission Create(string exclusionDirectory, TimeProvider time)
        {
            return new EncodingAdmission(new EncoderExclusion(exclusionDirectory, time));
        }
    }
}
