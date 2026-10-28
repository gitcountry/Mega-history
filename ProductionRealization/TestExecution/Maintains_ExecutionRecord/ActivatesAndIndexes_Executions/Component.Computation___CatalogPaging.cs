// ◆ Ordinal key order, continuation binding, Partial for listed faults and a complete clean traversal; no counts, no
//   memory.
using System;
using System.Collections.Immutable;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal static class CatalogPaging
    {
        // [Constraint] a continuation whose root, selector or limits differ from the request is Refused. An Unreadable
        //   or Oversize entry, or Read bytes that fail entry validation, makes the page Partial with its key in
        //   DamagedKeys and clears CleanSoFar. A byte or item bound is an ordinary Page with a continuation, never
        //   Partial. TraversalComplete only when the traversal started from the first key, every page so far was clean,
        //   this page is clean and its listing reached the end.
        // [Constraint] a selector keeps the items whose execution id equals its non-null ExecutionId, ignoring ASCII
        //   case, and whose external references equal each of its non-null reference fields; a damaged key is
        //   disclosed whatever the selector. A listing that reached the end returns no continuation.
        internal static EnumerateResult Page(EnumerateRequest request, CatalogRead read)
        {
            if (read.Status == CatalogListingStatus.Expired) return Empty(EnumerateStatus.Expired);
            if (read.Status == CatalogListingStatus.Unavailable) return Empty(EnumerateStatus.Unavailable);
            CatalogContinuation previous = request.Continuation;
            bool fromStart = previous == null || previous.FromStart;
            bool cleanSoFar = previous == null || previous.CleanSoFar;
            int count = read.Status == CatalogListingStatus.IndexAbsent || read.Entries.IsDefault ? 0 : read.Entries.Length;
            bool reachedEnd = read.Status == CatalogListingStatus.IndexAbsent || read.ReachedEnd;
            CatalogItem[] decoded = new CatalogItem[count];
            int kept = 0;
            int damaged = 0;
            for (int i = 0; i < count; i++)
            {
                CatalogEntryObservation entry = read.Entries[i];
                decoded[i] = entry.Outcome == CatalogEntryOutcome.Read ? CatalogEntryFormat.Decode(entry.Bytes, request.Root, entry.Key) : null;
                if (decoded[i] == null) damaged++;
                else if (Selected(request.Selector, decoded[i])) kept++;
            }
            CatalogItem[] items = new CatalogItem[kept];
            string[] damagedKeys = new string[damaged];
            int nextItem = 0;
            int nextDamaged = 0;
            for (int i = 0; i < count; i++)
            {
                if (decoded[i] == null) damagedKeys[nextDamaged++] = read.Entries[i].Key;
                else if (Selected(request.Selector, decoded[i])) items[nextItem++] = decoded[i];
            }
            bool clean = damaged == 0;
            string lastKey = count > 0 ? read.Entries[count - 1].Key : previous == null ? null : previous.AfterKey;
            CatalogContinuation next = reachedEnd ? null : new CatalogContinuation(request.Root, request.Selector, lastKey, request.MaxItems, request.MaxBytes, fromStart, cleanSoFar && clean);
            return new EnumerateResult(clean ? EnumerateStatus.Page : EnumerateStatus.Partial, ImmutableArray.Create(items), fromStart && cleanSoFar && clean && reachedEnd, next, ImmutableArray.Create(damagedKeys));
        }

        internal static bool ContinuationMatches(EnumerateRequest request)
        {
            CatalogContinuation continuation = request.Continuation;
            if (continuation == null) return true;
            if (continuation.Root == null || request.Root == null || !string.Equals(continuation.Root.Identity, request.Root.Identity)) return false;
            if (continuation.MaxItems != request.MaxItems || continuation.MaxBytes != request.MaxBytes) return false;
            return SameSelector(continuation.Selector, request.Selector);
        }

        private static bool Selected(ExecutionSelector selector, CatalogItem item)
        {
            if (selector == null) return true;
            if (selector.ExecutionId != null && !string.Equals(selector.ExecutionId, item.Binding.ExecutionId, StringComparison.OrdinalIgnoreCase)) return false;
            ExternalReferences wanted = selector.ExternalReferences;
            if (wanted == null) return true;
            ExternalReferences actual = item.ExternalReferences;
            if (actual == null) return wanted.Run == null && wanted.Test == null && wanted.Attempt == null;
            return (wanted.Run == null || string.Equals(wanted.Run, actual.Run)) && (wanted.Test == null || string.Equals(wanted.Test, actual.Test)) && (wanted.Attempt == null || string.Equals(wanted.Attempt, actual.Attempt));
        }

        private static bool SameSelector(ExecutionSelector first, ExecutionSelector second)
        {
            if (first == null || second == null) return first == null && second == null;
            if (!string.Equals(first.ExecutionId, second.ExecutionId, StringComparison.OrdinalIgnoreCase)) return false;
            ExternalReferences a = first.ExternalReferences;
            ExternalReferences b = second.ExternalReferences;
            if (a == null || b == null) return a == null && b == null;
            return string.Equals(a.Run, b.Run) && string.Equals(a.Test, b.Test) && string.Equals(a.Attempt, b.Attempt);
        }

        private static EnumerateResult Empty(EnumerateStatus status)
        {
            return new EnumerateResult(status, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty);
        }
    }
}
