// ◆ Technical root Support: one product-neutral digest of an ordered list of values, so the record (which keeps only
//   the digest) and the browser (which receives the values) compare the same thing.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.Support.Integrity
{
    public static class ValueDigest
    {
        // [Constraint] SHA-256, as lowercase hex, over: the value count (int32 little endian), then per value a
        //   presence byte (0 null,
        //   1 present) and, when present, its UTF-16 code-unit length (int32 little endian) and raw UTF-16LE code
        //   units. Unpaired surrogates, null, empty, order and boundaries all stay distinct; no replacement fallback. A
        //   default (missing) array is refused by the owning operation before this is called.
        public static string Of(ImmutableArray<string> values) { throw new NotImplementedException(); }
    }
}
