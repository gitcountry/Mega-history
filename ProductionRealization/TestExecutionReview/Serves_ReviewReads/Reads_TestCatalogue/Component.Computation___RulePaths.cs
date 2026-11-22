//◆ Scope: Resolve declared ordinal rule selections and disclose tests outside their selected prefix.
using System;
using System.Collections.Immutable;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal static class RulePaths
    {
        internal static string OutsideScopeReason(int count)
        { return count == 0 ? null : "tests outside the declared prefix: " + count.ToString(System.Globalization.CultureInfo.InvariantCulture); }
        internal static RuleResolution Resolve(ImmutableArray<string> tokens, ImmutableArray<string> prefix,
            ImmutableArray<int> parts)
        {
            if (tokens.IsDefault || prefix.IsDefault || parts.IsDefault || parts.Length != 3)
                return new RuleResolution(RuleResolutionStatus.Invalid, null,
                    "a rule needs input tokens, a declared prefix and exactly three selections");
            foreach (string part in prefix)
                if (string.IsNullOrEmpty(part))
                    return new RuleResolution(RuleResolutionStatus.Invalid, null, "the prefix needs nonempty literal tokens");
            if (prefix.Length > tokens.Length)
                return new RuleResolution(RuleResolutionStatus.OutsidePrefix, null, "the test is outside the declared prefix");
            for (int at = 0; at < prefix.Length; at++)
                if (!string.Equals(prefix[at], tokens[at], StringComparison.Ordinal))
                    return new RuleResolution(RuleResolutionStatus.OutsidePrefix, null, "the test is outside the declared prefix");

            int count = tokens.Length - prefix.Length;
            var selected = new string[3];
            for (int at = 0; at < selected.Length; at++)
            {
                int index = parts[at] < 0 ? count + parts[at] : parts[at];
                if (index < 0 || index >= count)
                    return new RuleResolution(RuleResolutionStatus.Invalid, null, "a rule selection is outside the remaining tokens");
                string part = tokens[prefix.Length + index];
                if (!PascalSegment(part))
                    return new RuleResolution(RuleResolutionStatus.Invalid, null, "each rule segment must be ASCII PascalCase letters and digits");
                selected[at] = part;
            }
            return new RuleResolution(RuleResolutionStatus.Resolved, selected[0] + "/" + selected[1] + "/" + selected[2], null);
        }

        private static bool PascalSegment(string text)
        {
            if (string.IsNullOrEmpty(text) || text[0] < 'A' || text[0] > 'Z') return false;
            for (int at = 1; at < text.Length; at++)
            {
                char value = text[at];
                if ((value < 'A' || value > 'Z') && (value < 'a' || value > 'z') && (value < '0' || value > '9'))
                    return false;
            }
            return true;
        }
    }
}
