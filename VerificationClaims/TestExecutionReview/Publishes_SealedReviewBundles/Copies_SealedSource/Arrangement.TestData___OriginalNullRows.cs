// ◆ Independently authored MBND foundation/kind1/version1 presence/count grammar; no product encoder or EI reply.
using System.IO;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal static class OriginalNullRows
    {
        internal const string ManifestDigest = "null-row-seal";
        internal static EvidenceReference Item(string identity)
        { return new EvidenceReference("x", identity, 3, "g", 0, SealedSourceValues.Sha(new byte[0])); }

        internal static byte[] Foundation()
        {
            using (var bytes = new MemoryStream())
            using (var writer = new BinaryWriter(bytes))
            {
                writer.Write(new byte[] { (byte)'M', (byte)'B', (byte)'N', (byte)'D', 1 }); writer.Write(1);
                writer.Write(true); writer.Write((int)ContentKind.Success); writer.Write(false); // original missing spine; no coverage count follows it
                Count(writer, 1); writer.Write(false); // one original null timeline slot
                Count(writer, 4);
                Index(writer, "uses-missing", null); Index(writer, "uses-empty", 0); Index(writer, "uses-null", 1);
                writer.Write(false); // one original null index slot, with no item or use-array body
                Count(writer, 1); writer.Write(false); // Jobs: present, one null member
                Count(writer, 1); writer.Write(false); // Triggers: present, one null member
                Count(writer, 1); writer.Write(false); // Gaps: present, one null member
                Text(writer, ManifestDigest); writer.Flush(); return bytes.ToArray();
            }
        }
        private static void Index(BinaryWriter writer, string identity, int? uses)
        {
            writer.Write(true); EvidenceReference item = Item(identity);
            writer.Write(true); Text(writer, item.ExecutionId); Text(writer, item.ItemId); writer.Write(item.InventoryRevision);
            Text(writer, item.Generation); writer.Write(item.Length); Text(writer, item.Sha256);
            writer.Write(false); writer.Write(false); // producer and occurrence absent in these original rows
            Count(writer, uses); if (uses == 1) writer.Write(false); // a known original [null] use set
            writer.Write((int)SealedPayload.Retired); writer.Write(false);
        }
        private static void Count(BinaryWriter writer, int? value)
        { writer.Write(value.HasValue); if (value.HasValue) writer.Write(value.Value); }
        private static void Text(BinaryWriter writer, string value)
        { writer.Write(true); writer.Write(value.Length); foreach (char unit in value) writer.Write((ushort)unit); }
    }
}
