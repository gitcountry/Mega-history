//◆ Maps company widget identities, text checks, option text and grid coordinates to literal-safe browser targets.
//◆ Best-known arts: anti-corruption boundary; literal-safe query construction.
//◇ Minimal sufficiency: fixed company predicates; Browser owns strict effect selection.
namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ Company IDs compose page, type and identifier. A leading * selects its literal suffix.
    //◆ A Grid with no identifier uses pageName alone. EVR aliases are refused before mapping.
    //◆ The existing NotHidden guard applies to all supported ID forms, including literal IDs.
    internal static class CompanyTargetMapping
    {
        private const string NotHidden =
            "not(ancestor-or-self::*[@hidden or (contains(@class, 'idden') and " +
            "(not(contains(@class, 'scrollbar-hidden')) or " +
            "contains(substring-before(@class, 'scrollbar-hidden'), 'idden') or " +
            "contains(substring-after(@class, 'scrollbar-hidden'), 'idden')))])";

        //◆ Precondition: pageName is non-empty, and identifier non-empty implies type non-empty (Refusal).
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

        //◆ Precondition: pageName/type/identifier satisfy BuildTestIdTarget's own precondition, and states
        //◆  already resolves through StatePredicate (Refusal, the same resolver). Mirrors the company's
        //◆  own self::*[...] state portion over the existing TestId relation.
        internal static string BuildWidgetStateTarget(string pageName, string type, string identifier, string states)
        {
            return BuildTestIdTarget(pageName, type, identifier) + "/self::*[" + StatePredicate(states) + "]";
        }

        //◆ The closed state alias set, by exact raw cell: the four single tokens, plus the one retained
        //◆  compound Enabled::Unchecked; null for anything else -- a repeated, reordered or otherwise
        //◆  unevidenced compound included -- which is what makes it a refusal (FitSharpVocabulary) rather
        //◆  than a second parsed/composed path. Checked is not offered: retained evidence defines it only
        //◆  as the absence of an explicit Unchecked marker, which this will not certify as a positive
        //◆  checked relation.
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

        //◆ Precondition: value is non-null and not XML-whitespace-only (Refusal). Reconstructs the company
        //◆  dropdown predicate (CommonLocators.cs: role=menu|listbox, descendant-or-self text, ASCII fold)
        //◆  minus its legacy outer [1]: strict live uniqueness decides this target, never a first match.
        //◆  Both sides of the comparison are folded by the browser's own XPath translate(), not a host
        //◆  lowercase step, so the authored value crosses unchanged except for safe XPathLiteral quoting --
        //◆  a real quote or NBSP in it is preserved as data, never stripped or case-folded in C#.
        //◆  No NotHidden guard here: the real PFBN locator carries none, and this slice does not add one.
        internal static string BuildDropDownValueTarget(string value, bool partial)
        {
            return DropDownScope + TextMatch(".", value, partial) + "]]";
        }

        //◆ Eligible bases keep the ID visibility guard. Their own text/value or a descendant can match.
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

        //◆ Precondition: pageName, gridName, row and column are already Refusal-validated (non-empty
        //◆  pageName/gridName; strict positive one-based row/column). One supported table relation: the
        //◆  matched grid itself (self::table) or its one direct table child, positively unique -- an
        //◆  unsupported/ambiguous shape never silently resolves into or past it. Direct tbody/tr/td axes
        //◆  (not descendant) resolve the coordinate past any nested table's own rows/cells. A cell that
        //◆  carries ANY nested table (not(.//table)) never dispatches a click and never falls back to the
        //◆  bare cell -- a physical click on the containing cell could still land on nested content -- so
        //◆  it reaches the strict core's own zero-target refusal instead, same as a genuine tie among the
        //◆  cell's own non-nested candidates (count(clickable)=1 decides that directly, no second/ownership
        //◆  count). The legacy plain-cell fallback applies only when the cell has no nested table and no
        //◆  qualifying clickable descendant.
        internal static string BuildGridCellClickTarget(string pageName, string gridName, string row, string column)
        {
            string grid = BuildTestIdTarget(pageName, "Grid", gridName);
            string table = GridTable(grid);
            string cell = table + GridRowAxis + "[" + row + "]" + GridColumnAxis + "[" + column + "]"
                + GridReadyConditions(grid, table) + NoNestedTable;
            string clickable = cell + ClickableDescendant;
            return "(" + clickable + "[count(" + clickable + ")=1]) | (" + cell + "[count(" + clickable + ")=0])";
        }

        //◆ Selects the unique ready table only when its own direct non-placeholder rows meet the requested count.
        //◇ A missing, loading or ambiguous grid has no qualifying table, even for an expected count of zero.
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

        //◆ One XPath 1.0 string literal for any text, including text that carries both quote characters: an
        //◆  authored id is never assumed free of either one, so this never reproduces the original's bug.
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
