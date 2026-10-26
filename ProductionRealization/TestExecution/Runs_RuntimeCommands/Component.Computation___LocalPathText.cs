// ◆ The text shape of a canonical local drive path and of one safe file-name leaf; no filesystem query.
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static class LocalPathText
    {
        // [Constraint] Canonical: a drive letter, ':', '\', then nonempty segments joined by single '\', with no
        //   trailing '\' except the bare drive root. Relative, drive-relative, '/', UNC, device ("\\.\", "\\?\") and
        //   "." or ".." segments are not canonical; every segment is a SafeLeaf.
        internal static bool Canonical(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length < 3) return false;
            char drive = path[0];
            if (!((drive >= 'A' && drive <= 'Z') || (drive >= 'a' && drive <= 'z')) || path[1] != ':' || path[2] != '\\') return false;
            if (path.Length == 3) return true;
            int start = 3;
            for (int i = 3; i <= path.Length; i++)
            {
                if (i < path.Length && path[i] != '\\') continue;
                if (!SafeSegment(path, start, i - start)) return false;
                start = i + 1;
            }
            return true;
        }

        // [Constraint] One leaf: nonempty, no separator or invalid Windows file-name character (control characters and
        //   < > : " / \ | ? *), not "." or "..", no trailing '.' or ' ', and not a reserved device name (CON, PRN, AUX,
        //   NUL, COM0-9, LPT0-9, any case) before its first '.'.
        internal static bool SafeLeaf(string name)
        {
            return !string.IsNullOrEmpty(name) && SafeSegment(name, 0, name.Length);
        }

        private static bool SafeSegment(string text, int start, int length)
        {
            if (length <= 0) return false;
            for (int i = start; i < start + length; i++)
            {
                char c = text[i];
                if (c < ' ' || c == '<' || c == '>' || c == ':' || c == '"' || c == '/' || c == '\\' || c == '|' || c == '?' || c == '*') return false;
            }
            char last = text[start + length - 1];
            if (last == '.' || last == ' ') return false;
            int stem = 0;
            while (stem < length && text[start + stem] != '.') stem++;
            return !Reserved(text, start, stem);
        }

        private static bool Reserved(string text, int start, int length)
        {
            if (length == 3) return Is(text, start, "CON") || Is(text, start, "PRN") || Is(text, start, "AUX") || Is(text, start, "NUL");
            if (length != 4) return false;
            char digit = text[start + 3];
            return (Is(text, start, "COM") || Is(text, start, "LPT")) && digit >= '0' && digit <= '9';
        }

        private static bool Is(string text, int start, string upper)
        {
            for (int i = 0; i < upper.Length; i++)
            {
                char c = text[start + i];
                if (c >= 'a' && c <= 'z') c = (char)(c - 'a' + 'A');
                if (c != upper[i]) return false;
            }
            return true;
        }
    }
}
