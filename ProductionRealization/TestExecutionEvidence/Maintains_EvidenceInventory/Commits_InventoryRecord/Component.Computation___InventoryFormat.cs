// ◆ Codec, digests and bounds of the inventory record; decides no evidence outcome.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] encode/decode preserves job producer/class/window Missing, producer RetiredBy, sealed CoverageGapId
    //   and the exact full-producer-keyed gap ids/content/order. Digests and exact-retry equality cover them; absent
    //   fields are never healthy defaults.
    internal static class InventoryFormat
    {
        internal static byte[] Encode(InventoryRecord record) { throw new NotImplementedException(); }
        internal static InventoryRecord Decode(byte[] bytes, ExecutionBinding binding) { throw new NotImplementedException(); }
    }
}
