//◆ Scope:        Encodes neutral driver values with explicit null and whole-value round trips.
//◆ Best-known arts: round-trip serialization; explicit null separation.
//◇ Minimal sufficiency: One fixed field grammar avoids a serializer framework.
using System;

namespace Mega.Tests.ProductGoals
{
    //◆ Invariant:    Encode null as ~ and other values as base64 over raw little-endian UTF-16 units. Separate fields
    //◆               by one space. Empty text, separators, tabs and unpaired surrogates round-trip unchanged.
    internal static class ChildText
    {
        internal static string Encode(string value)
        {
            if (value == null) return "~";
            var units = new byte[value.Length * 2];
            for (int i = 0; i < value.Length; i++)
            {
                units[2 * i] = (byte)(value[i] & 0xFF);
                units[2 * i + 1] = (byte)(value[i] >> 8);
            }
            return Convert.ToBase64String(units);
        }

        internal static string Decode(string field)
        {
            if (field == "~") return null;
            byte[] units = Convert.FromBase64String(field);
            var text = new char[units.Length / 2];
            for (int i = 0; i < text.Length; i++) text[i] = (char)(units[2 * i] | (units[2 * i + 1] << 8));
            return new string(text);
        }
    }
}
