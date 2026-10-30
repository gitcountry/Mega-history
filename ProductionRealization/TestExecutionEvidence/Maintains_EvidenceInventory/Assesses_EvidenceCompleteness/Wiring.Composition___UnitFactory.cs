// ◆ Inert wiring of the evidence-completeness rules.
using System;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    // [Constraint] used only by Maintains_EvidenceInventory's box composition (boundary guard MEGA003); each call
    //   builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IObligationRules Create()
        {
            return new ObligationRules();
        }
    }
}
