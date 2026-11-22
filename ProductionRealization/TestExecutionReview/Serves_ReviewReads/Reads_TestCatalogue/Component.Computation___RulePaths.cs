//◆ Scope: Resolve three declared ordinal token selections into a canonical rule path without guessing names.
using System;
using System.Collections.Immutable;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal static class RulePaths
    {
        internal enum Resolution { Resolved, OutsidePrefix, Invalid }

        internal static Resolution Resolve(ImmutableArray<string> tokens, ImmutableArray<string> prefix,
            ImmutableArray<int> parts, out string rule, out string reason)
        { throw new NotImplementedException(); }
    }
}
