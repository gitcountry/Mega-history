//◆ Scope: Select a declared level by name or longest complete path prefix and identify when a cost reason is owed.
using System;
using System.Collections.Immutable;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal static class CatalogueLevels
    {
        internal static CatalogueLevel Select(string path, ImmutableArray<CatalogueLevel> levels)
        {
            CatalogueLevel selected = null;
            foreach (CatalogueLevel level in levels)
            {
                bool match = level.Prefix.Length == 0 || string.Equals(path, level.Prefix, StringComparison.Ordinal)
                    || path != null && (level.Prefix.EndsWith("/", StringComparison.Ordinal)
                        ? path.StartsWith(level.Prefix, StringComparison.Ordinal)
                        : path.StartsWith(level.Prefix + "/", StringComparison.Ordinal));
                if (match && (selected == null || selected.Prefix.Length < level.Prefix.Length)) selected = level;
            }
            return selected;
        }

        internal static CatalogueLevel Named(string name, ImmutableArray<CatalogueLevel> levels)
        {
            foreach (CatalogueLevel level in levels)
                if (string.Equals(name, level.Name, StringComparison.Ordinal)) return level;
            return null;
        }

        internal static bool NeedsReason(CatalogueLevel level, ImmutableArray<CatalogueLevel> levels)
        {
            if (level == null || level.Cost == 0) return false;
            foreach (CatalogueLevel other in levels) if (other.Cost > level.Cost) return false;
            return true;
        }
    }
}
