//◆ Builds the one company-shaped locator the first vertical's fixed id aliases resolve to.
//◆ Best-known arts: anti-corruption boundary; literal-safe query construction.
//◇ Minimal sufficiency: the one id-attribute predicate needed now; partial-match/Grid/raw-prefix stay out.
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
