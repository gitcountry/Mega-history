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
                // [Constraint] the final false is the original missing spine; no coverage count follows it
                writer.Write(true); writer.Write((int)ContentKind.Success); writer.Write(false);
                // [Constraint] the false after the count of 1 is one original null timeline slot
                Count(writer, 1); writer.Write(false);
                Count(writer, 4);
                Index(writer, "uses-missing", null); Index(writer, "uses-empty", 0); Index(writer, "uses-null", 1);
                // [Constraint] one original null index slot, with no item or use-array body
                writer.Write(false);
                // [Constraint] Jobs, Triggers and Gaps: each present with one null member
                Count(writer, 1); writer.Write(false);
                Count(writer, 1); writer.Write(false);
                Count(writer, 1); writer.Write(false);
                Text(writer, ManifestDigest); writer.Flush(); return bytes.ToArray();
            }
        }
        private static void Index(BinaryWriter writer, string identity, int? uses)
        {
            writer.Write(true); EvidenceReference item = Item(identity);
            writer.Write(true); Text(writer, item.ExecutionId); Text(writer, item.ItemId); writer.Write(item.InventoryRevision);
            Text(writer, item.Generation); writer.Write(item.Length); Text(writer, item.Sha256);
            // [Constraint] both falses: producer and occurrence absent in these original rows
            writer.Write(false); writer.Write(false);
            // [Constraint] the false written when uses == 1 is a known original [null] use set
            Count(writer, uses); if (uses == 1) writer.Write(false);
            writer.Write((int)SealedPayload.Retired); writer.Write(false);
        }
        private static void Count(BinaryWriter writer, int? value)
        { writer.Write(value.HasValue); if (value.HasValue) writer.Write(value.Value); }
        private static void Text(BinaryWriter writer, string value)
        { writer.Write(true); writer.Write(value.Length); foreach (char unit in value) writer.Write((ushort)unit); }
    }
}
