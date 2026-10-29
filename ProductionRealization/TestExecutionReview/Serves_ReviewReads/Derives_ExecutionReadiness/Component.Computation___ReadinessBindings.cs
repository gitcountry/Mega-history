// ◆ Exact read-pin binding comparison under ExecutionBinding's ASCII-only execution-key law.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    internal static class ReadinessBindings
    {
        internal static bool Same(ExecutionBinding a, ExecutionBinding b)
        {
            return a != null && b != null && a.Root != null && b.Root != null &&
                string.Equals(a.Root.Identity, b.Root.Identity, StringComparison.Ordinal) &&
                SameExecution(a.ExecutionId, b.ExecutionId) &&
                string.Equals(a.ActivationId, b.ActivationId, StringComparison.Ordinal);
        }

        private static bool SameExecution(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int at = 0; at < a.Length; at++)
            {
                char left = a[at], right = b[at];
                if (left >= 'A' && left <= 'Z') left = (char)(left + ('a' - 'A'));
                if (right >= 'A' && right <= 'Z') right = (char)(right + ('a' - 'A'));
                if (left != right) return false;
            }
            return true;
        }
    }
}
