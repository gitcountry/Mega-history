//◆ Scope: Recognizes one authored JSON value by the RFC 8259 grammar, with bounded nesting.
namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls
{
    //◆ Invariant:    Exactly one JSON value, optionally surrounded by JSON whitespace, with at most MaximumDepth
    //◆               nested arrays and objects. A string holds no raw control character, and each escape is one of
    //◆               the eight single-character forms or u with four hex digits. A number has no plus sign, leading
    //◆               zero, bare point or empty exponent. Repeated member names are the provider's to refuse.
    internal static class JsonLiteral
    {
        internal const int MaximumDepth = 16;

        internal static bool Is(string text)
        {
            if (text == null) return false;
            int end = Space(text, Value(text, Space(text, 0), 0));
            return end == text.Length;
        }

        //◆ BoundInference:
        //◆   From:       A nonnegative answer from Value, Composite, Text, Number or Word.
        //◆   Warrants:   The index just past the value that starts at the given index. Negative means no value.
        private static int Value(string text, int at, int depth)
        {
            if (at < 0 || at >= text.Length) return -1;
            char unit = text[at];
            if (unit == '{' || unit == '[') return depth < MaximumDepth ? Composite(text, at, depth + 1) : -1;
            if (unit == '"') return Text(text, at);
            if (unit == '-' || unit >= '0' && unit <= '9') return Number(text, at);
            if (unit == 't') return Word(text, at, "true");
            if (unit == 'f') return Word(text, at, "false");
            return unit == 'n' ? Word(text, at, "null") : -1;
        }

        private static int Composite(string text, int at, int depth)
        {
            char close = text[at] == '{' ? '}' : ']';
            at = Space(text, at + 1);
            if (at < text.Length && text[at] == close) return at + 1;
            while (true)
            {
                if (close == '}')
                {
                    if (at >= text.Length || text[at] != '"') return -1;
                    at = Space(text, Text(text, at));
                    if (at < 0 || at >= text.Length || text[at] != ':') return -1;
                    at = Space(text, at + 1);
                }
                at = Space(text, Value(text, at, depth));
                if (at < 0 || at >= text.Length) return -1;
                if (text[at] == close) return at + 1;
                if (text[at] != ',') return -1;
                at = Space(text, at + 1);
            }
        }

        private static int Text(string text, int at)
        {
            for (at++; at < text.Length; at++)
            {
                char unit = text[at];
                if (unit == '"') return at + 1;
                if (unit < ' ') return -1;
                if (unit != '\\') continue;
                if (++at >= text.Length) return -1;
                unit = text[at];
                if (unit == 'u')
                {
                    for (int digit = 0; digit < 4; digit++)
                        if (++at >= text.Length || !Hex(text[at])) return -1;
                }
                else if (unit != '"' && unit != '\\' && unit != '/' && unit != 'b' && unit != 'f' && unit != 'n'
                    && unit != 'r' && unit != 't') return -1;
            }
            return -1;
        }

        private static int Number(string text, int at)
        {
            if (text[at] == '-') at++;
            if (at < text.Length && text[at] == '0') at++;
            else at = Digits(text, at);
            if (at >= 0 && at < text.Length && text[at] == '.') at = Digits(text, at + 1);
            if (at >= 0 && at < text.Length && (text[at] == 'e' || text[at] == 'E'))
            {
                at++;
                if (at < text.Length && (text[at] == '+' || text[at] == '-')) at++;
                at = Digits(text, at);
            }
            return at;
        }

        //◆ BoundInference:
        //◆   From:       A nonnegative answer.
        //◆   Warrants:   The index just past one or more ASCII digits starting at the given index. Negative means
        //◆               no digit is there.
        private static int Digits(string text, int at)
        {
            int start = at;
            while (at < text.Length && text[at] >= '0' && text[at] <= '9') at++;
            return at > start ? at : -1;
        }

        private static int Word(string text, int at, string word)
        {
            if (text.Length - at < word.Length) return -1;
            for (int each = 0; each < word.Length; each++)
                if (text[at + each] != word[each]) return -1;
            return at + word.Length;
        }

        private static int Space(string text, int at)
        {
            if (at < 0) return at;
            while (at < text.Length && (text[at] == ' ' || text[at] == '\t' || text[at] == '\n' || text[at] == '\r'))
                at++;
            return at;
        }

        private static bool Hex(char unit)
        {
            return unit >= '0' && unit <= '9' || unit >= 'a' && unit <= 'f' || unit >= 'A' && unit <= 'F';
        }
    }
}
