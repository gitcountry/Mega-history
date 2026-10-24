// ◆ The invocation's stable binding, exact activation retry versus conflicting reuse, original-tenure versus
//   later-epoch retry, and the frozen meaning digest.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    // [Constraint] IsExactRetry and MeaningDigest use the frozen activation semantic fields, excluding the caller's
    //   process-local operation Cut. A fresh retry bound neither creates fresh meaning nor extends the execution
    //   deadline.
    // [Constraint] the frozen meaning is the invocation id, its external references, the lifecycle settings and the
    //   policy resolution (kind, settings-file digest, schema version, invalid reason): what REQ-033 freezes. The
    //   grant, the observation time, the deadline coordinates and the cut are not meaning, so a retry that carries a
    //   fresh observation or deadline is still exact and changes neither. Resolved terms are fixed by the digested
    //   settings file they were validated from. Digests are SHA-256 lowercase hex over a tagged, length-prefixed
    //   encoding, so null, empty and field boundaries stay distinct.
    internal static class ActivationIdentity
    {
        internal static bool IsExactRetry(ActivationSnapshot existing, ActivateRequest request)
        {
            return existing != null && string.Equals(existing.InvocationId, request.InvocationId) && string.Equals(existing.MeaningDigest, MeaningDigest(request));
        }

        internal static string MeaningDigest(ActivateRequest request)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Text(writer, "mega.activation.meaning.1");
                Text(writer, request.InvocationId);
                ExternalReferences references = request.ExternalReferences;
                writer.Write(references != null);
                if (references != null)
                {
                    Text(writer, references.Run);
                    Text(writer, references.Test);
                    Text(writer, references.Attempt);
                }
                LifecycleSettings settings = request.Settings;
                writer.Write(settings != null);
                if (settings != null)
                {
                    writer.Write(settings.ExecutionDuration.Ticks);
                    writer.Write(settings.DurationOverridden);
                    writer.Write(settings.SoftFailureMaximum);
                    writer.Write(settings.SoftFailureOverridden);
                }
                FrozenPolicyResolution policy = request.Policy;
                writer.Write(policy != null);
                if (policy != null)
                {
                    writer.Write((int)policy.Kind);
                    Text(writer, policy.Digest);
                    writer.Write(policy.Terms != null);
                    if (policy.Terms != null) Text(writer, policy.Terms.SchemaVersion);
                    writer.Write((int)policy.InvalidReason);
                }
                writer.Flush();
                return Hex(stream.ToArray());
            }
        }

        // [Constraint] the execution and activation ids are distinct tagged digests of the invocation id alone, each a
        //   plain 64-character path segment.
        internal static ExecutionBinding Bind(StorageRoot root, string invocationId)
        {
            return new ExecutionBinding(root, IdOf("mega.execution.1", invocationId), IdOf("mega.activation.1", invocationId));
        }

        internal static bool IsOriginalTenure(ActivationSnapshot existing, WriterGrant grant)
        {
            return existing != null && grant != null && existing.LiveEpoch == grant.Epoch;
        }

        private static string IdOf(string tag, string invocationId)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Text(writer, tag);
                Text(writer, invocationId);
                writer.Flush();
                return Hex(stream.ToArray());
            }
        }

        private static void Text(BinaryWriter writer, string value)
        {
            if (value == null) { writer.Write(-1); return; }
            writer.Write(value.Length);
            for (int i = 0; i < value.Length; i++) writer.Write((ushort)value[i]);
        }

        private static string Hex(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(bytes); }
            const string digits = "0123456789abcdef";
            char[] text = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                text[2 * i] = digits[hash[i] >> 4];
                text[2 * i + 1] = digits[hash[i] & 15];
            }
            return new string(text);
        }
    }
}
