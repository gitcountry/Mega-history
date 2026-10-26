// ◆ Frame ids, content bindings, execution identity and clock precision for the buffer.
using System.Collections.Immutable;
using System.Security.Cryptography;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal static class FrameIdentity
    {
        // [Constraint] "f" and the arrival ordinal as 19 zero-padded invariant digits, so ordinal and text order agree.
        internal static string FrameId(long ordinal)
        {
            var text = new char[20];
            text[0] = 'f';
            long rest = ordinal < 0 ? 0 : ordinal;
            for (int i = 19; i >= 1; i--)
            {
                text[i] = (char)('0' + (int)(rest % 10));
                rest /= 10;
            }
            return new string(text);
        }

        // [Constraint] ContentBinding of exactly these bytes: their length and lowercase-hex SHA-256; null for missing
        //   bytes.
        internal static ContentBinding Bind(ImmutableArray<byte> bytes)
        {
            if (bytes.IsDefault) return null;
            var copy = new byte[bytes.Length];
            for (int i = 0; i < copy.Length; i++) copy[i] = bytes[i];
            byte[] hash;
            using (var sha = new SHA256Managed())
            {
                hash = sha.ComputeHash(copy);
            }
            const string Digits = "0123456789abcdef";
            var hex = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                hex[2 * i] = Digits[hash[i] >> 4];
                hex[2 * i + 1] = Digits[hash[i] & 0xF];
            }
            return new ContentBinding(copy.Length, new string(hex));
        }

        internal static bool Matches(ImmutableArray<byte> bytes, ContentBinding binding)
        {
            if (binding == null || bytes.IsDefault || bytes.Length != binding.Length) return false;
            ContentBinding actual = Bind(bytes);
            return string.Equals(actual.Sha256, binding.Sha256);
        }

        // [Constraint] ExecutionBinding's rule: ids differing only in ASCII letter case are one execution.
        internal static bool SameExecutionId(string first, string second)
        {
            if (first == null || second == null || first.Length != second.Length) return false;
            for (int i = 0; i < first.Length; i++)
            {
                char a = first[i], b = second[i];
                if (a >= 'a' && a <= 'z') a = (char)(a - 32);
                if (b >= 'a' && b <= 'z') b = (char)(b - 32);
                if (a != b) return false;
            }
            return true;
        }

        // [Constraint] one execution binding: an equal storage root identity, ExecutionId (as above) and ActivationId.
        internal static bool SameExecution(ExecutionBinding first, ExecutionBinding second)
        {
            if (first == null || second == null || first.Root == null || second.Root == null) return false;
            return SameExecutionId(first.ExecutionId, second.ExecutionId) && string.Equals(first.Root.Identity, second.Root.Identity) && string.Equals(first.ActivationId, second.ActivationId);
        }

        // [Constraint] the binding's temporary key: ValueDigest.Of(["temporary-frames", Root.Identity, ExecutionId with
        //   ASCII letters upper-cased, ActivationId]), so bindings equal under SameExecution share it and any other
        //   differs; null for an incomplete binding (no root identity, ExecutionId or ActivationId).
        internal static string BindingKey(ExecutionBinding binding)
        {
            if (binding == null || binding.Root == null || string.IsNullOrEmpty(binding.Root.Identity) || string.IsNullOrEmpty(binding.ExecutionId) || string.IsNullOrEmpty(binding.ActivationId)) return null;
            var id = new char[binding.ExecutionId.Length];
            for (int i = 0; i < id.Length; i++)
            {
                char c = binding.ExecutionId[i];
                id[i] = c >= 'a' && c <= 'z' ? (char)(c - 32) : c;
            }
            return ValueDigest.Of(ImmutableArray.Create("temporary-frames", binding.Root.Identity, new string(id), binding.ActivationId));
        }

        // [Constraint] ObservedDuration's floor: never finer than max(1 unit, 1 / timestampFrequency), rounded up.
        internal static long PrecisionUnits(long timestampFrequency)
        {
            if (timestampFrequency <= 0) return 1;
            long units = 10000000L / timestampFrequency;
            if (10000000L % timestampFrequency != 0) units++;
            return units < 1 ? 1 : units;
        }
    }
}
