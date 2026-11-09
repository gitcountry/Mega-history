//◆ Scope: Maps company widget IDs, option and widget text, and grid coordinates to literal-safe targets.
//◆ Best-known arts: anti-corruption boundary; literal-safe query construction.
//◇ Minimal sufficiency: fixed company predicates; Browser owns strict effect selection.
namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ Invariant:    Company IDs compose page, type and identifier. Leading * chooses its literal suffix. A Grid with
    //◆               no identifier uses page alone. Refuse EVR aliases before mapping. Keep NotHidden for all admitted
    //◆               ID forms.
    internal static class CompanyTargetMapping
    {
        private const string NotHidden =
            "not(ancestor-or-self::*[@hidden or (contains(@class, 'idden') and " +
            "(not(contains(@class, 'scrollbar-hidden')) or " +
            "contains(substring-before(@class, 'scrollbar-hidden'), 'idden') or " +
            "contains(substring-after(@class, 'scrollbar-hidden'), 'idden')))])";

        //◆ Precondition:
        //◆   Requires:   Nonempty pageName. A nonempty identifier requires a nonempty type.
        //◆   By:         Refusal before mapping.
        internal static string BuildTestIdTarget(string pageName, string type, string identifier)
        {
            string id = pageName;
            if (pageName[0] == '*')
            {
                char[] literalId = new char[pageName.Length - 1];
                for (int at = 0; at < literalId.Length; at++) literalId[at] = pageName[at + 1];
                id = new string(literalId);
            }
            else if (type != "Grid" || !string.IsNullOrEmpty(identifier))
            {
                if (!string.IsNullOrEmpty(type)) id += "-" + type;
                if (!string.IsNullOrEmpty(identifier)) id += "-" + identifier;
            }
            string literal = XPathLiteral(id);
            return "//*[(@testId=" + literal + " or @data-testid=" + literal + " or @data-automation-id=" + literal
                + " or @id=" + literal + ") and " + NotHidden + "]";
        }

        //◆ Precondition:
        //◆   Requires:   An admitted company ID and a state cell resolved by StatePredicate.
        //◆   By:         Refusal uses the same state resolver.
        //◇ CiteReliedOnFact:
        //◇   Source:     The company state selector.
        //◇   Fact:       Its self::*[...] state portion applies over the existing test-ID relation.
        internal static string BuildWidgetStateTarget(string pageName, string type, string identifier, string states)
        {
            return BuildTestIdTarget(pageName, type, identifier) + "/self::*[" + StatePredicate(states) + "]";
        }

        //◆ Invariant:    Accept the four exact single-state tokens and Enabled::Unchecked. Unknown, reordered or
        //◆               repeated compounds return null for refusal.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep Checked outside the supported aliases.
        //◇   Because:    Retained evidence defines it by absence of an explicit Unchecked marker, which cannot
        //◇               establish a positive checked relation.
        internal static string StatePredicate(string states)
        {
            const string enabled = "not(descendant-or-self::*[@*[name()='disabled'] or contains(@aria-disabled, 'true') or contains(@class,'disabled')])";
            const string unchecked_ = "descendant-or-self::*[contains(@checkedstate,'unchecked') or contains(@aria-checked, 'false') or contains(@class,'borderUnchecked') or contains(@class,'unchecked')]";
            if (states == "Enabled") return enabled;
            if (states == "Disabled") return "descendant-or-self::*[@*[name()='disabled'] or contains(@aria-disabled, 'true') or contains(@class,'disabled')]";
            if (states == "Readonly") return "descendant-or-self::*[@*[contains(.,'read-only')]]";
            if (states == "Unchecked") return unchecked_;
            if (states == "Enabled::Unchecked") return enabled + " and " + unchecked_;
            return null;
        }

        private const string AsciiUpper = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const string AsciiLower = "abcdefghijklmnopqrstuvwxyz";
        private const string DropDownScope = "//*[@role='menu' or @role='listbox']//li[descendant-or-self::*[";

        //◆ Precondition:
        //◆   Requires:   A non-null value with more than XML whitespace.
        //◆   By:         Refusal before mapping.
        //◇ CiteReliedOnFact:
        //◇   Source:     CommonLocators.cs.
        //◇   Fact:       The company predicate uses menu/listbox role, descendant-or-self text and ASCII folding
        //◇               without NotHidden.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use XPath translate on both sides, preserve authored literal data, and omit the legacy outer
        //◇               [1].
        //◇   Because:    XPath keeps the comparison's ASCII behavior and the browser must establish strict live
        //◇               uniqueness.
        internal static string BuildDropDownValueTarget(string value, bool partial)
        {
            return DropDownScope + TextMatch(".", value, partial) + "]]";
        }

        //◆ Invariant:    A widget text match keeps the base ID visibility guard and may use the base's own value or
        //◆               text or a descendant match.
        internal static string BuildWidgetTextTarget(string pageName, string type, string identifier,
            string expectedValue, string expectedText, bool partial)
        {
            return BuildTestIdTarget(pageName, type, identifier) + "/descendant-or-self::*["
                + TextMatch("@value", expectedValue, partial) + " or " + TextMatch(".", expectedText, partial) + "]";
        }

        private static string TextMatch(string subject, string expected, bool partial)
        {
            string folded = "translate(normalize-space(" + subject + "), '" + AsciiUpper + "', '" + AsciiLower + "')";
            string wanted = "translate(" + XPathLiteral(expected) + ", '" + AsciiUpper + "', '" + AsciiLower + "')";
            return partial ? "contains(" + folded + ", " + wanted + ")" : folded + " = " + wanted;
        }

        private const string GridRowAxis = "/tbody/tr[not(contains(@class,'placeholder'))]";
        private const string GridColumnAxis = "/td[not(contains(@class,'show-in-sm-cell'))]";
        private const string LoadingMarker = "//*[@*[contains(.,'loading-cell')]]";
        private const string NoNestedTable = "[not(.//table)]";
        private const string ClickableDescendant =
            "/descendant-or-self::*[@*[contains(.,'lickable') or contains(.,'moreVert') or " +
            "contains(.,'LinkButton') or contains(.,'input') or " +
            "contains(.,'checkbox-base-module__evrCheckbox')] or self::button or @type='button']";

        //◆ Precondition:
        //◆   Requires:   Nonempty page and grid names and strict positive one-based row and column.
        //◆   By:         Refusal before mapping.
        //◆ Invariant:    Select exactly one supported table relation, the grid itself or its direct table child, then
        //◆               direct tbody/tr/td coordinates. A nested table in the cell or a tie among clickable
        //◆               descendants leaves no target. Fall back to the bare cell only with no nested table and no
        //◆               qualifying clickable descendant.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Reject a containing cell with any nested table.
        //◇   Because:    A physical click on the containing cell could land on its nested content.
        internal static string BuildGridCellClickTarget(string pageName, string gridName, string row, string column)
        {
            string grid = BuildTestIdTarget(pageName, "Grid", gridName);
            string table = GridTable(grid);
            string cell = table + GridRowAxis + "[" + row + "]" + GridColumnAxis + "[" + column + "]"
                + GridReadyConditions(grid, table) + NoNestedTable;
            string clickable = cell + ClickableDescendant;
            return "(" + clickable + "[count(" + clickable + ")=1]) | (" + cell + "[count(" + clickable + ")=0])";
        }

        //◆ Invariant:    Only a unique ready table can match the count of its own direct non-placeholder rows. A
        //◆               missing, loading or ambiguous grid has no qualifying table, including for expected zero.
        internal static string BuildGridRowCountTarget(string pageName, string gridName, string expectedCount)
        {
            string grid = BuildTestIdTarget(pageName, "Grid", gridName);
            string table = GridTable(grid);
            return table + GridReadyConditions(grid, table) + "[count(." + GridRowAxis + ")=" + expectedCount + "]";
        }

        private static string GridTable(string grid)
        {
            return "(" + grid + "/self::table | " + grid + "/table)";
        }

        private static string GridReadyConditions(string grid, string table)
        {
            return "[count(" + grid + ")=1][count(" + table + ")=1][not(" + grid + LoadingMarker + ")]";
        }

        //◆ Invariant:    Quote the complete text as one XPath 1.0 string literal even when it contains both delimiter
        //◆               characters.
        private static string XPathLiteral(string text)
        {
            bool single = false;
            bool dbl = false;
            for (int at = 0; at < text.Length; at++)
            {
                if (text[at] == '\'') single = true;
                else if (text[at] == '"') dbl = true;
            }
            if (!single) return "'" + text + "'";
            if (!dbl) return "\"" + text + "\"";
            string result = "concat(";
            string piece = "";
            bool first = true;
            for (int at = 0; at < text.Length; at++)
            {
                if (text[at] != '\'') { piece = piece + text[at]; continue; }
                result = first ? result + "'" + piece + "'" : result + ", \"'\", '" + piece + "'";
                piece = "";
                first = false;
            }
            return (first ? result + "'" + piece + "'" : result + ", \"'\", '" + piece + "'") + ")";
        }
    }
}
