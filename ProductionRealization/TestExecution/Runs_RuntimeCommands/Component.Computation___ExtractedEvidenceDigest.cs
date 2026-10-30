// ◆ The SHA-256 check of evidence bytes a review read returned, before they may be handed to an operator output.
using System.Collections.Immutable;
using System.Security.Cryptography;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static class ExtractedEvidenceDigest
    {
        // [Constraint] True only when these bytes' lowercase SHA-256 is exactly expected; missing (default)
        //   bytes never match.
        internal static bool Matches(ImmutableArray<byte> bytes, string expected)
        {
            if (bytes.IsDefault || expected == null) return false;
            var copy = new byte[bytes.Length];
            for (int i = 0; i < copy.Length; i++) copy[i] = bytes[i];
            byte[] digest;
            using (var sha = new SHA256Managed()) digest = sha.ComputeHash(copy);
            if (expected.Length != digest.Length * 2) return false;
            for (int i = 0; i < digest.Length; i++)
                if (expected[i * 2] != Hex(digest[i] >> 4) || expected[i * 2 + 1] != Hex(digest[i] & 15)) return false;
            return true;
        }

        private static char Hex(int nibble)
        {
            return (char)(nibble < 10 ? '0' + nibble : 'a' + nibble - 10);
        }
    }
}
