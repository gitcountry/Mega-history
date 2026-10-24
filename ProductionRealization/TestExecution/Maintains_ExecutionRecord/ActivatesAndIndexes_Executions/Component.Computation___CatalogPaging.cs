// ◆ Ordinal key order, continuation binding, Partial for listed faults and a complete clean traversal; no counts, no
//   memory.
using System;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal static class CatalogPaging
    {
        // [Constraint] a continuation whose root, selector or limits differ from the request is Refused. An Unreadable
        //   or Oversize entry, or Read bytes that fail entry validation, makes the page Partial with its key in
        //   DamagedKeys and clears CleanSoFar. A byte or item bound is an ordinary Page with a continuation, never
        //   Partial. TraversalComplete only when the traversal started from the first key, every page so far was clean,
        //   this page is clean and its listing reached the end.
        internal static EnumerateResult Page(EnumerateRequest request, CatalogRead read) { throw new NotImplementedException(); }
    }
}
