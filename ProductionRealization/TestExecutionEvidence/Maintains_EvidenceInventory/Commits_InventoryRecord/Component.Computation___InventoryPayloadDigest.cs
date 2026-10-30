// ◆ Exact immutable candidate-byte digest; the caller admits this one bounded candidate copy before the call.
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static partial class InventoryFormat
    {
        internal static string ImmutableSha256(ImmutableArray<byte> bytes)
        {
            if (bytes.IsDefault) return null;
            byte[] copy = new byte[bytes.Length];
            for (int i = 0; i < copy.Length; i++) copy[i] = bytes[i];
            return Sha256Hex(copy);
        }
    }
}
