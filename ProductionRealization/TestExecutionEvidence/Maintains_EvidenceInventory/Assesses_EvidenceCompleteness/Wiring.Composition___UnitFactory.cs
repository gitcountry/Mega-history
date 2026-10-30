// ◆ Construction surface of unit Assesses_EvidenceCompleteness (box Maintains_EvidenceInventory): inert wiring of its
//   own components and Adapters.
using System;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    // [Constraint] used only by Maintains_EvidenceInventory's box composition, its own unit test and the unit test of
    //   Commits_InventoryRecord through Create, whose every offer that unit's factory receives (boundary guard
    //   MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the obligation rules.
        public static IObligationRules Create()
        {
            return new ObligationRules();
        }
    }
}
