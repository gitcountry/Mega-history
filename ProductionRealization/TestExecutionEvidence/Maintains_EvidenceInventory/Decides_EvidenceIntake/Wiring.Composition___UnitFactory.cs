//◆ Inert wiring of the evidence intake rules.
using System;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    //◆ used only by Maintains_EvidenceInventory's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IIntakeRules Create()
        {
            return new IntakeRules();
        }
    }
}
