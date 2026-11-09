//◆ Scope:        Renders bytes as lowercase hex text, and the SHA-256 of bytes as that same text.
//◆ Best-known arts: base-16 content-identity text; collision-resistant content identity.
//◇ Minimal sufficiency: one fixed lowercase spelling; no casing, separator or prefix option.
using System.Security.Cryptography;

namespace Mega.SharedPrimitives.Computes_ValueDigests
{
    public static class HexText
    {
        //◆ Precondition: The owning operation refuses a missing byte array before calling.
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

        //◆ Precondition: The owning operation refuses a missing byte array before calling.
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
