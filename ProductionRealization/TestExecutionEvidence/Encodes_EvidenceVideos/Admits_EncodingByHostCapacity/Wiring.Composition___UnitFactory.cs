// ◆ Construction surface of unit Admits_EncodingByHostCapacity (box Encodes_EvidenceVideos): inert wiring of its own
//   components and Adapters.
using System;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    // [Constraint] used only by Encodes_EvidenceVideos's box composition, its own unit test and the unit test of
    //   Encodes_AcceptedJobFrames through Create, whose every offer that unit's factory receives (boundary guard
    //   MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the encoding admission with its encoder exclusion Adapter.
        public static IEncodingAdmission Create(string exclusionDirectory, TimeProvider time)
        {
            return new EncodingAdmission(new EncoderExclusion(exclusionDirectory, time));
        }
    }
}
