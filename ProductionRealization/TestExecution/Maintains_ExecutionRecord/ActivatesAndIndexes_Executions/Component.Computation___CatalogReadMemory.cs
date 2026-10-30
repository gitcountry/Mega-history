//◆ Logical owned-graph charges for one catalog request, qualified provider window and decoded output overlap.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal static class CatalogReadMemory
    {
        private const long ObjectBytes = 64;
        private const long ReferenceBytes = 8;
        private const int ProviderNameChars = 260;

        //◆ conservative logical envelopes, not measured CLR heap sizes.
        //◇ The fixed workspace includes 64 wrappers, one 4096-byte FileStream buffer, and SHA256's hash/block/schedule
        //◇  arrays. Per row includes 16 object/string/array headers and nine reference-array overlaps; five raw lengths
        //◇  cover retained bytes, decoded strings, a ReadText char array and the ASCII-fold char-array/string pair
        //◇  before validation.
        private const long Workspace = 64 * ObjectBytes + 4096 + ObjectBytes + 32 + 64 + 256 + 3 * ObjectBytes;
        private const long RowHeaders = 16 * ObjectBytes + 9 * ReferenceBytes;

        internal static long? Request(EnumerateRequest request, StorageRoot configuredRoot)
        {
            long bytes = 0;
            try
            {
                checked
                {
                    bytes = 16 * ObjectBytes + Text(configuredRoot == null ? null : configuredRoot.Identity)
                        + Text(request.Root.Identity) + Selector(request.Selector);
                    CatalogContinuation previous = request.Continuation;
                    if (previous != null)
                        bytes += Text(previous.Root == null ? null : previous.Root.Identity)
                            + Text(previous.AfterKey) + Selector(previous.Selector);
                }
                return bytes;
            }
            catch (OverflowException) { return null; }
        }

        internal static long? Store(int rootChars, int window, long maxBytes)
        {
            long bytes = 0;
            if (rootChars < 0 || window < 1 || window == int.MaxValue || maxBytes < 1) return null;
            try
            {
                checked
                {
                    long folder = (long)rootChars + 10;
                    long raw = Math.Min(maxBytes, (long)window * CatalogEntryFormat.MaxEntryBytes);
                    bytes = Workspace + 9 * ObjectBytes + ReferenceBytes + window * RowHeaders + 5 * raw
                        + TextChars((long)rootChars + 1) + TextChars(folder) + TextChars(7)
                        + 2 * TextChars(folder + 1 + ProviderNameChars)
                        + 4 * TextChars(ProviderNameChars) + TextChars(ProviderNameChars + 6)
                        + TextChars(folder + 1 + ProviderNameChars + 6)
                        + ((long)window + 1) * TextChars(ProviderNameChars);
                }
                return bytes;
            }
            catch (OverflowException) { return null; }
        }

        internal static long? Page(CatalogRead read)
        {
            long bytes = 0;
            if (read == null) return null;
            try
            {
                checked
                {
                    int count = read.Entries.IsDefault ? 0 : read.Entries.Length;
                    bytes = Workspace + 9 * ObjectBytes + count * RowHeaders;
                    for (int i = 0; i < count; i++)
                    {
                        CatalogEntryObservation entry = read.Entries[i];
                        if (entry == null) return null;
                        bytes += Text(entry.Key) + (entry.Bytes == null ? 0 : 5L * entry.Bytes.Length);
                    }
                }
                return bytes;
            }
            catch (OverflowException) { return null; }
        }

        private static long Selector(ExecutionSelector selector)
        {
            if (selector == null) return 0;
            ExternalReferences references = selector.ExternalReferences;
            return checked(Text(selector.ExecutionId) + (references == null ? 0 :
                Text(references.Run) + Text(references.Test) + Text(references.Attempt)));
        }

        private static long Text(string text) { return text == null ? 0 : TextChars(text.Length); }
        private static long TextChars(long chars) { return checked(ObjectBytes + 2 * chars); }
    }
}
