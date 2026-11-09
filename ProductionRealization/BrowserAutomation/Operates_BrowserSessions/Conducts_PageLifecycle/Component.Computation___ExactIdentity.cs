//◆ Scope:        Derive session names and compare exact session and process identities.
//◆ Best-known arts: value identity; ordinal comparison.
//◇ Minimal sufficiency: derived local names; no identity registry.
using System;
using System.Globalization;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal static class ExactIdentity
    {
        //◆ Invariant:    SessionId uses the invariant decimal occurrence after session-, unique within this execution.
        internal static SessionRef Session(string executionId, int occurrence)
        {
            return new SessionRef(executionId, "session-" + occurrence.ToString(CultureInfo.InvariantCulture), occurrence);
        }

        //◆ Invariant:    Session equality folds ASCII case for ExecutionId and uses ordinal SessionId and exact
        //◆               occurrence.
        internal static bool SameSession(SessionRef first, SessionRef second)
        {
            if (first == null || second == null) return false;
            return string.Equals(first.ExecutionId, second.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(first.SessionId, second.SessionId) && first.Occurrence == second.Occurrence;
        }

        //◆ Invariant:    Process identity includes PID, start time and exact owned scope kind and id.
        internal static bool SameMember(ProcessRef first, ProcessRef second)
        {
            if (first == null || second == null || first.Pid != second.Pid || first.StartTime != second.StartTime) return false;
            if (first.Scope == null || second.Scope == null) return first.Scope == null && second.Scope == null;
            return string.Equals(first.Scope.ScopeId, second.Scope.ScopeId) && first.Scope.Kind == second.Scope.Kind;
        }
    }
}
