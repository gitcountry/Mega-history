//◆ Digests an ordered value list without losing nulls, raw code units or field boundaries.
//◆ Best-known arts: canonical encoding; collision-resistant content identity.
//◇ Minimal sufficiency: length-framed raw UTF-16; no general object serializer.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Security.Cryptography;

namespace Mega.SharedPrimitives.Computes_ValueDigests
{
    public static class ValueDigest
    {
        //◆ SHA-256, as lowercase hex, over: the value count (int32 little endian), then per value a
        //◆  presence byte (0 null, 1 present) and, when present, its UTF-16 code-unit length (int32 little endian) and
        //◆  raw UTF-16LE code units. Unpaired surrogates, null, empty, order and boundaries all stay distinct; no
        //◆  replacement fallback.
        //◆ Precondition: the owning operation refuses a default (missing) array before calling; one that
        //◆  reaches this call is a caller defect.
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
            const string Digits = "0123456789abcdef";
            char[] hex = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                hex[2 * i] = Digits[hash[i] >> 4];
                hex[2 * i + 1] = Digits[hash[i] & 0xF];
            }
            return new string(hex);
        }
    }
}
