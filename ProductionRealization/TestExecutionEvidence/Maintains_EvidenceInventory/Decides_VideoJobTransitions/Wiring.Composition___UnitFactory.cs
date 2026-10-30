// ◆ Inert wiring of the video job transition rules.
using System;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions
{
    // [Constraint] used only by Maintains_EvidenceInventory's box composition (boundary guard MEGA003); each call
    //   builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IJobRules Create()
        {
            return new JobRules();
        }
    }
}
