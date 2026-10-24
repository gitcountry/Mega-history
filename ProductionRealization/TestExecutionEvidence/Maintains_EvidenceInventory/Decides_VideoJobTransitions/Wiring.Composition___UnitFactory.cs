// ◆ Construction surface of unit Decides_VideoJobTransitions (box Maintains_EvidenceInventory): inert wiring of its own
//   components and Adapters.
using System;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions
{
    // [Constraint] used only by Maintains_EvidenceInventory's box composition (boundary guard MEGA003); each call
    //   builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the job rules.
        public static IJobRules Create()
        {
            return new JobRules();
        }
    }
}
