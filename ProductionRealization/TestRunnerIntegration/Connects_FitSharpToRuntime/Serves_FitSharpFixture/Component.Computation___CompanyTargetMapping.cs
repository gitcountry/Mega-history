//◆ Maps authored company widget identities and option text to literal-safe browser targets.
//◆ Best-known arts: anti-corruption boundary; literal-safe query construction.
//◇ Minimal sufficiency: fixed ID and option predicates; Browser owns strict effect selection.
namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ Computation: BuildTestIdTarget reconstructs the company LocatorBuilder's own id (pageName, then
    //◆  "-"+type if type is non-empty, then "-"+identifier if identifier is non-empty) and returns the fixed
    //◆  testId/data-testid/data-automation-id/id predicate, carved by the real NotHidden guard
    //◆  (ancestor-or-self, with the scrollbar-hidden carve-out), exactly as the company source resolves it --
    //◆  except the id is quoted safely for XPath, a disclosed fix for the original's unescaped string
    //◆  interpolation, never a silent truncation or a different element.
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
            if (!string.IsNullOrEmpty(type)) id = id + "-" + type;
            if (!string.IsNullOrEmpty(identifier)) id = id + "-" + identifier;
            string literal = XPathLiteral(id);
            return "//*[(@testId=" + literal + " or @data-testid=" + literal + " or @data-automation-id=" + literal
                + " or @id=" + literal + ") and " + NotHidden + "]";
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
            string folded = "translate(normalize-space(.), '" + AsciiUpper + "', '" + AsciiLower + "')";
            string wanted = "translate(" + XPathLiteral(value) + ", '" + AsciiUpper + "', '" + AsciiLower + "')";
            string compare = partial ? "contains(" + folded + ", " + wanted + ")" : folded + " = " + wanted;
            return DropDownScope + compare + "]]";
        }

        //◆ The company grid's own row/column predicates (CommonLocators.cs Grid.row/Grid.column), unchanged
        //◆  from the real source: a placeholder-excluded tbody row, then a show-in-sm-cell-excluded td, each
        //◆  addressed by its own one-based position. Reused verbatim rather than narrowed to a named direct
        //◆  axis: the real Dayforce DOM's exact grid-root-to-tbody shape is not commissioned here, so this
        //◆  does not assert a structure beyond what the company's own locator already asserts.
        private const string GridRowAxis = "//tbody//tr[not(contains(@class,'placeholder'))]";
        private const string GridColumnAxis = "//td[not(contains(@class,'show-in-sm-cell'))]";
        //◆ The grid's own loading marker (CommonLocators.cs Waits["LoadingCell"]), scoped under this one
        //◆  grid root exactly as HWaitForGridFinishLoading scopes it, folded into the one authored target so
        //◆  Mega's existing poll-until-resolved loop waits it out inside the row's own single cut -- no new
        //◆  wait step, no second effect.
        private const string LoadingMarker = "//*[@*[contains(.,'loading-cell')]]";
        //◆ The company's own inner-clickable-descendant predicate (CommonLocators.cs Grid.cellGetClickable),
        //◆  minus its trailing [1]: that bracket is PFBN's own first-match-wins, which this slice does not
        //◆  reproduce (Raised in the owning report).
        private const string ClickableDescendant =
            "/descendant-or-self::*[@*[contains(.,'lickable') or contains(.,'moreVert') or " +
            "contains(.,'LinkButton') or contains(.,'input') or " +
            "contains(.,'checkbox-base-module__evrCheckbox')] or self::button or @type='button']";

        //◆ Precondition: pageName/gridName non-empty, row/column each a canonical positive one-based decimal
        //◆  (Refusal). The cell itself is already unique by construction (one fixed row position, then one
        //◆  fixed column position, under one grid already required unique below) -- the only real ambiguity
        //◆  left is the cell's own inner clickable candidates, so this is the one place strict refusal is
        //◆  actually needed. Returns the union of "the one clickable descendant, when exactly one qualifies"
        //◆  and "the cell itself, when none do": a genuine tie (two or more qualifying descendants, including
        //◆  one reached through a nested widget's own cell content) makes BOTH branches empty, so the whole
        //◆  target resolves to zero matches -- Mega's existing poll-then-refuse path, never a guessed [1] and
        //◆  never a click reaching through to nested cell content.
        internal static string BuildGridCellClickTarget(string pageName, string gridName, string row, string column)
        {
            string grid = BuildTestIdTarget(pageName, "Grid", gridName);
            string cell = "(" + grid + GridRowAxis + ")[" + row + "]" + GridColumnAxis + "[" + column + "]"
                + "[count(" + grid + ")=1]"
                + "[not(" + grid + LoadingMarker + ")]";
            string clickable = cell + ClickableDescendant;
            return "(" + clickable + "[count(" + clickable + ")=1]) | (" + cell + "[count(" + clickable + ")=0])";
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
