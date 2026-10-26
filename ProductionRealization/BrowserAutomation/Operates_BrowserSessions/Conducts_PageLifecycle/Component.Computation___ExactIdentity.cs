// ◆ The exact identities this unit assigns and compares: a session's id from its ordinal, and exact session and member
//   matching.
using System;
using System.Globalization;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal static class ExactIdentity
    {
        // [Constraint] SessionId is "session-" and the occurrence in invariant decimal digits, so ordinals 1, 2, ...
        //   never repeat an id within the execution.
        internal static SessionRef Session(string executionId, int occurrence)
        {
            return new SessionRef(executionId, "session-" + occurrence.ToString(CultureInfo.InvariantCulture), occurrence);
        }

        // [Constraint] the same exact session: ExecutionId ignoring ASCII letter case (ExecutionBinding's rule),
        //   SessionId ordinal and Occurrence equal.
        internal static bool SameSession(SessionRef first, SessionRef second)
        {
            if (first == null || second == null) return false;
            return string.Equals(first.ExecutionId, second.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(first.SessionId, second.SessionId) && first.Occurrence == second.Occurrence;
        }

        // [Constraint] the same exact process: pid, start time and owned scope (id and kind); never a pid alone.
        internal static bool SameMember(ProcessRef first, ProcessRef second)
        {
            if (first == null || second == null || first.Pid != second.Pid || first.StartTime != second.StartTime) return false;
            if (first.Scope == null || second.Scope == null) return first.Scope == null && second.Scope == null;
            return string.Equals(first.Scope.ScopeId, second.Scope.ScopeId) && first.Scope.Kind == second.Scope.Kind;
        }
    }
}
