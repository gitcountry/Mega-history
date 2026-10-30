// ◆ Construction surface of unit Decides_EvidenceIntake (box Maintains_EvidenceInventory): inert wiring of its own
//   components and Adapters.
using System;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    // [Constraint] used only by Maintains_EvidenceInventory's box composition, its own unit test and the unit test of a
    //   same-box unit whose factory receives IIntakeRules (boundary guard MEGA003); each call
    //   builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the intake rules.
        public static IIntakeRules Create()
        {
            return new IntakeRules();
        }
    }
}
