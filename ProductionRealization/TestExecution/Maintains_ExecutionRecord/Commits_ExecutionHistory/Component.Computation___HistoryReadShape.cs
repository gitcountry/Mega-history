// ◆ Closed read-request validation and exact matching of the existing typed filters; no query language or effects.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal static class HistoryReadShape
    {
        internal static bool Valid(ReadExecutionRequest request)
        {
            if (request == null || request.Binding == null || request.Binding.Root == null || string.IsNullOrEmpty(request.Binding.Root.Identity)
                || string.IsNullOrEmpty(request.Binding.ExecutionId) || string.IsNullOrEmpty(request.Binding.ActivationId) || request.Selection == null
                || request.PageBudget == null || request.WorkBudget == null || request.PageBudget.MaxItems <= 0
                || request.PageBudget.MaxPayloadBytes <= 0 || request.WorkBudget.MaxInputBytes <= 0 || request.WorkBudget.MaxRevisions <= 0) return false;
            if (request.Continuation != null && string.IsNullOrEmpty(request.Continuation.Token)) return false;
            ExecutionReadExpectation expectation = request.Expectation;
            if (expectation != null)
            {
                if (expectation.MinimumRevision < 0) return false;
                ExecutionHistoryPin pin = expectation.ExactPin;
                if (pin != null && (!SameBinding(pin.Binding, request.Binding) || pin.Revision < 0 || pin.CommittedEndOffset < 0
                    || (pin.Revision == 0) != (pin.CommittedEndOffset == 0) || !DigestText(pin.TailDigest))) return false;
            }
            ExecutionReadSelection selection = request.Selection;
            if (selection.Kind < ExecutionReadKind.Summary || selection.Kind > ExecutionReadKind.ParticipantsPage) return false;
            if (selection.Kind == ExecutionReadKind.CommandReference && (selection.Reference == null
                || string.IsNullOrEmpty(selection.Reference.ExecutionId) || string.IsNullOrEmpty(selection.Reference.AdmissionId))) return false;
            if ((selection.Kind == ExecutionReadKind.CommandAuthoredId || selection.Kind == ExecutionReadKind.LifecycleIdentity) && string.IsNullOrEmpty(selection.Identity)) return false;
            if (selection.ParticipantRole.HasValue && (selection.ParticipantRole.Value < ParticipantReadRole.Chrome || selection.ParticipantRole.Value > ParticipantReadRole.SharedVideoWorker)) return false;
            LifecycleReadFilter filter = selection.LifecycleFilter;
            return filter == null || (!filter.Kind.HasValue || filter.Kind.Value >= LifecycleFactKind.NormalEnd && filter.Kind.Value <= LifecycleFactKind.Participant)
                && (!filter.Boundary.HasValue || filter.Boundary.Value >= BoundaryKind.None && filter.Boundary.Value <= BoundaryKind.Encoder)
                && (!filter.Observation.HasValue || filter.Observation.Value >= BoundaryObservationKind.None && filter.Observation.Value <= BoundaryObservationKind.ProcessNotPresent);
        }
        internal static bool HasExpectation(ExecutionReadExpectation expectation)
        { return expectation != null && (expectation.ExactPin != null || expectation.MinimumRevision > 0 || !string.IsNullOrEmpty(expectation.TerminalIdentity)); }
        internal static bool MatchesLifecycle(LifecycleFact fact, LifecycleReadFilter filter)
        { return filter == null || (!filter.Kind.HasValue || fact.Kind == filter.Kind.Value) && (!filter.Boundary.HasValue || fact.Boundary == filter.Boundary.Value) && (!filter.Observation.HasValue || fact.Observation == filter.Observation.Value); }
        internal static bool MatchesRole(string role, ParticipantReadRole filter)
        {
            switch (filter)
            {
                case ParticipantReadRole.Chrome: return string.Equals(role, "Chrome");
                case ParticipantReadRole.BrowserMember: return string.Equals(role, "BrowserMember");
                case ParticipantReadRole.RuntimeHost: return string.Equals(role, "RuntimeHost");
                case ParticipantReadRole.Runner: return string.Equals(role, "Runner");
                default: return string.Equals(role, "SharedVideoWorker");
            }
        }
        internal static bool SameBinding(ExecutionBinding a, ExecutionBinding b)
        {
            return a != null && b != null && a.Root != null && b.Root != null && string.Equals(a.Root.Identity, b.Root.Identity)
                && string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(a.ActivationId, b.ActivationId);
        }
        internal static bool SameReference(CommandReference a, CommandReference b)
        { return a != null && b != null && string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence; }
        internal static bool SamePin(ExecutionHistoryPin a, ExecutionHistoryPin b)
        { return a == null || b == null ? a == null && b == null : SameBinding(a.Binding, b.Binding) && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset && string.Equals(a.TailDigest, b.TailDigest); }
        private static bool DigestText(string text)
        {
            if (text == null || text.Length != 64) return false;
            for (int i = 0; i < text.Length; i++) if (!(text[i] >= '0' && text[i] <= '9' || text[i] >= 'a' && text[i] <= 'f')) return false;
            return true;
        }
    }
}
