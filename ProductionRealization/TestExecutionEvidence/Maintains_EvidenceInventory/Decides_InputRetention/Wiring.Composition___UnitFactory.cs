// ◆ Inert wiring of the input retention rules.
using System;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention
{
    // [Constraint] used only by Maintains_EvidenceInventory's box composition (boundary guard MEGA003); each call
    //   builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IRetentionRules Create()
        {
            return new RetentionRules();
        }
    }
}
