//◆ Scope:        Digests an ordered value list without losing nulls, raw code units or field boundaries.
//◆ Best-known arts: canonical encoding; collision-resistant content identity.
//◇ Minimal sufficiency: length-framed raw UTF-16; no general object serializer.
using System;
using System.Collections.Immutable;
using System.Security.Cryptography;

namespace Mega.SharedPrimitives.Computes_ValueDigests
{
    public static class ValueDigest
    {
        //◆ Invariant:    Lowercase SHA-256 hex covers the LE32 count and each 0 null or 1 present tag. Present values
        //◆               carry LE32 code-unit length and raw UTF-16LE.
        //◆ Precondition: The owning operation refuses a default array before calling.
        public static string Of(ImmutableArray<string> values)
        {
            if (values.IsDefault) throw new ArgumentException("A missing value list has no digest.", nameof(values));
            long size = 4;
            for (int i = 0; i < values.Length; i++)
            {
                string value = values[i];
                size += 1;
                if (value != null) size += 4 + 2L * value.Length;
            }
            byte[] canonical = new byte[checked((int)size)];
            int at = 0;
            int count = values.Length;
            canonical[at++] = (byte)count;
            canonical[at++] = (byte)(count >> 8);
            canonical[at++] = (byte)(count >> 16);
            canonical[at++] = (byte)(count >> 24);
            for (int i = 0; i < values.Length; i++)
            {
                string value = values[i];
                if (value == null)
                {
                    canonical[at++] = 0;
                    continue;
                }
                canonical[at++] = 1;
                int length = value.Length;
                canonical[at++] = (byte)length;
                canonical[at++] = (byte)(length >> 8);
                canonical[at++] = (byte)(length >> 16);
                canonical[at++] = (byte)(length >> 24);
                for (int c = 0; c < length; c++)
                {
                    char unit = value[c];
                    canonical[at++] = (byte)unit;
                    canonical[at++] = (byte)(unit >> 8);
                }
            }
            byte[] hash;
            using (var sha = new SHA256Managed())
            {
                hash = sha.ComputeHash(canonical);
            }
            return HexText.Of(hash);
        }
    }
}
