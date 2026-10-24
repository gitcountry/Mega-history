// ◆ The directory name one execution's authority files use under the storage root, or none for an unusable id.
using System;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] An execution id is usable only as one plain directory segment: 1 to 96 ASCII letters, digits, '-',
    //   '_' or '.', neither starting nor ending with '.', and not a reserved Windows device name (CON, PRN, AUX, NUL,
    //   COM0-9, LPT0-9) before its first '.'. Anything else is refused, never escaped, so no id can leave the root.
    // [Constraint] Letters fold to lower case because NTFS compares names without case: ids differing only in case
    //   name one lock file, so they are one execution for the exclusion and for the ledger alike.
    internal static class ExecutionDirectory
    {
        internal const int MaximumLength = 96;

        internal static string Name(string executionId)
        {
            if (string.IsNullOrEmpty(executionId) || executionId.Length > MaximumLength) return null;
            char[] folded = new char[executionId.Length];
            for (int i = 0; i < executionId.Length; i++)
            {
                char c = executionId[i];
                if (c >= 'A' && c <= 'Z') c = (char)(c - 'A' + 'a');
                else if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-' || c == '_' || c == '.')) return null;
                folded[i] = c;
            }
            if (folded[0] == '.' || folded[folded.Length - 1] == '.') return null;
            string name = new string(folded);
            return Reserved(name) ? null : name;
        }

        private static bool Reserved(string name)
        {
            int stem = name.Length;
            for (int i = 0; i < name.Length; i++)
            {
                if (name[i] == '.') { stem = i; break; }
            }
            if (stem == 3) return name.StartsWith("con", StringComparison.Ordinal) || name.StartsWith("prn", StringComparison.Ordinal) || name.StartsWith("aux", StringComparison.Ordinal) || name.StartsWith("nul", StringComparison.Ordinal);
            if (stem == 4 && name[3] >= '0' && name[3] <= '9') return name.StartsWith("com", StringComparison.Ordinal) || name.StartsWith("lpt", StringComparison.Ordinal);
            return false;
        }
    }
}
