//◆ Renders bytes as lowercase hex text, and the SHA-256 of bytes as that same text.
//◆ Best-known arts: base-16 content-identity text; collision-resistant content identity.
//◇ Minimal sufficiency: one fixed lowercase spelling; no casing, separator or prefix option.
using System.Security.Cryptography;

namespace Mega.SharedPrimitives.Computes_ValueDigests
{
    public static class HexText
    {
        //◆ Two lowercase hex characters per byte, high nibble first, in the given order, and nothing else; an
        //◆  empty array renders as the empty string.
        //◆ Precondition: the owning operation refuses a missing array before calling; one that reaches this
        //◆  call is a caller defect. A caller that answers for a missing array keeps that at its own call site.
        public static string Of(byte[] bytes)
        {
            const string Digits = "0123456789abcdef";
            char[] hex = new char[bytes.Length * 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                hex[2 * i] = Digits[bytes[i] >> 4];
                hex[2 * i + 1] = Digits[bytes[i] & 0xF];
            }
            return new string(hex);
        }

        //◆ SHA-256 over exactly the bytes given, as this file's hex: 64 lowercase characters.
        //◆ Precondition: as Of, a missing array is a caller defect.
        public static string Sha256Of(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed())
            {
                hash = sha.ComputeHash(bytes);
            }
            return Of(hash);
        }
    }
}
