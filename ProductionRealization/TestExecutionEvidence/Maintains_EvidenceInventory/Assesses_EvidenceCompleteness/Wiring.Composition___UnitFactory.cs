//◆ Inert wiring of the evidence-completeness rules.
using System;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    //◆ used only by Maintains_EvidenceInventory's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IObligationRules Create()
        {
            return new ObligationRules();
        }
    }
}
