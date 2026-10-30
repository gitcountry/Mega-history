// ◆ The text grammar of operator command values: signed Int64 decimals and the declared ExecutionId spelling.
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static class OperatorArgumentText
    {
        // [Constraint] An optional '-' then ASCII digits; a value beyond Int64 is null, never wrapped.
        internal static long? Signed(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            bool negative = text[0] == '-';
            int first = negative ? 1 : 0;
            if (first == text.Length) return null;
            long value = 0;
            for (int i = first; i < text.Length; i++)
            {
                char c = text[i];
                if (c < '0' || c > '9') return null;
                int digit = c - '0';
                if (negative ? value < (long.MinValue + digit) / 10 : value > (long.MaxValue - digit) / 10) return null;
                value = negative ? value * 10 - digit : value * 10 + digit;
            }
            return value;
        }

        // [Constraint] ExecutionBinding's declared ExecutionId: 1 to 96 ASCII letters, digits, '-', '_' or '.', not
        //   starting or ending with '.', and no reserved Windows device name (LocalPathText) before its first '.'.
        internal static bool ExecutionId(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 96 || text[0] == '.' || text[text.Length - 1] == '.') return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.')) return false;
            }
            return LocalPathText.SafeLeaf(text);
        }
    }
}
