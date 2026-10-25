// ◆ Codec and validation of one catalog index entry: the accepted binding and its external references.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    // [Constraint] an entry is a whole digest-checked frame private to this unit; text is raw UTF-16 code units, null
    //   distinct from empty. Decode answers null for anything that is not a valid entry of the expected root and key,
    //   so a torn, foreign or relabelled file is damage, never an item.
    internal static class CatalogEntryFormat
    {
        internal const int MaxEntryBytes = 64 * 1024;
        private const long Magic = 0x5952544e45474547;
        private const int Version = 1;
        private const int HeaderBytes = 8 + 4 + 4 + 32;

        // [Constraint] the key and file name of an execution's entry is the ASCII-lower spelling of its ExecutionId, as
        //   the single-writer authority names it, so every spelling of one execution names one entry. The entry keeps
        //   the committed spelling.
        internal static string KeyOf(ExecutionBinding binding) { return Folded(binding.ExecutionId); }

        private static string Folded(string executionId)
        {
            if (executionId == null) return null;
            char[] folded = new char[executionId.Length];
            for (int i = 0; i < executionId.Length; i++)
            {
                char c = executionId[i];
                folded[i] = c >= 'A' && c <= 'Z' ? (char)(c - 'A' + 'a') : c;
            }
            return new string(folded);
        }

        // [Constraint] two entries are one fact when root and activation are exact, the ExecutionId is equal ignoring
        //   ASCII case and the references are exact, so an alias spelling reads the stored entry.
        internal static bool SameFact(CatalogItem first, CatalogItem second)
        {
            if (first == null || second == null || first.Binding == null || second.Binding == null) return false;
            ExecutionBinding a = first.Binding;
            ExecutionBinding b = second.Binding;
            if (a.Root == null || b.Root == null || !string.Equals(a.Root.Identity, b.Root.Identity) || !string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) || !string.Equals(a.ActivationId, b.ActivationId)) return false;
            ExternalReferences x = first.ExternalReferences;
            ExternalReferences y = second.ExternalReferences;
            if (x == null || y == null) return x == null && y == null;
            return string.Equals(x.Run, y.Run) && string.Equals(x.Test, y.Test) && string.Equals(x.Attempt, y.Attempt);
        }

        internal static byte[] Encode(CatalogItem item)
        {
            byte[] payload;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                ExecutionBinding binding = item.Binding;
                Text(writer, binding.Root == null ? null : binding.Root.Identity);
                Text(writer, binding.ExecutionId);
                Text(writer, binding.ActivationId);
                ExternalReferences references = item.ExternalReferences;
                writer.Write(references == null ? (byte)0 : (byte)1);
                if (references != null)
                {
                    Text(writer, references.Run);
                    Text(writer, references.Test);
                    Text(writer, references.Attempt);
                }
                writer.Flush();
                payload = stream.ToArray();
            }
            byte[] digest;
            using (var sha = new SHA256Managed()) { digest = sha.ComputeHash(payload); }
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                writer.Write(Magic);
                writer.Write(Version);
                writer.Write(payload.Length);
                writer.Write(digest);
                writer.Write(payload);
                writer.Flush();
                return stream.ToArray();
            }
        }

        internal static CatalogItem Decode(byte[] bytes, StorageRoot root, string key)
        {
            if (bytes == null || bytes.Length < HeaderBytes || bytes.Length > MaxEntryBytes || root == null) return null;
            try
            {
                using (var stream = new MemoryStream(bytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    if (reader.ReadInt64() != Magic || reader.ReadInt32() != Version) return null;
                    int length = reader.ReadInt32();
                    if (length != bytes.Length - HeaderBytes) return null;
                    byte[] hash;
                    using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(bytes, HeaderBytes, length); }
                    for (int i = 0; i < 32; i++) if (hash[i] != bytes[16 + i]) return null;
                    for (int i = 0; i < 4; i++) reader.ReadInt64();
                    string identity = ReadText(stream, reader);
                    string executionId = ReadText(stream, reader);
                    string activationId = ReadText(stream, reader);
                    ExternalReferences references = null;
                    byte present = reader.ReadByte();
                    if (present > 1) return null;
                    if (present == 1)
                    {
                        string run = ReadText(stream, reader);
                        string test = ReadText(stream, reader);
                        references = new ExternalReferences(run, test, ReadText(stream, reader));
                    }
                    if (stream.Position != stream.Length) return null;
                    if (!string.Equals(identity, root.Identity) || !string.Equals(Folded(executionId), key)) return null;
                    return new CatalogItem(new ExecutionBinding(root, executionId, activationId), references);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        private static void Text(BinaryWriter writer, string value)
        {
            if (value == null) { writer.Write(-1); return; }
            writer.Write(value.Length);
            for (int i = 0; i < value.Length; i++) writer.Write((ushort)value[i]);
        }

        private static string ReadText(MemoryStream stream, BinaryReader reader)
        {
            int length = reader.ReadInt32();
            if (length == -1) return null;
            if (length < 0 || (long)length * 2 > stream.Length - stream.Position) throw new ArgumentException("text length");
            char[] text = new char[length];
            for (int i = 0; i < length; i++) text[i] = (char)reader.ReadUInt16();
            return new string(text);
        }
    }
}
