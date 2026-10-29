// ◆ Exact derivation-probe equivalence; candidate decisions still compare the full actual stored facts.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal static class HistoryProbe
    {
        internal static long RetainedBytes(HistoryDecisionProbe probe)
        {
            if (probe == null) return 0;
            long bytes = 1024 + TextBytes(probe.AdmissionId) + TextBytes(probe.FactIdentity);
            if (probe.Command != null)
            {
                bytes += TextBytes(probe.Command.Identity);
                CommandReference reference = probe.Command.Reference;
                if (reference != null) bytes += 128 + TextBytes(reference.ExecutionId) + TextBytes(reference.AdmissionId);
            }
            if (probe.Participant != null) bytes += 128 + TextBytes(probe.Participant.Role);
            if (probe.Session != null) bytes += 128 + TextBytes(probe.Session.SessionId);
            return bytes;
        }
        internal static long ProofBytes(WriterGrant grant)
        { return 4096 + 4 * HistoryFormat.RetainedBindingBytes(grant.Binding) + 4 * (TextBytes(grant.Holder) + TextBytes(grant.Fence)); }
        private static long TextBytes(string value) { return value == null ? 0 : 32 + 2L * value.Length; }
        internal static long ReadRetainedBytes(ReadExecutionRequest request)
        {
            long bytes = 2048 + 4 * HistoryFormat.RetainedBindingBytes(request.Binding);
            bytes += RetainedBytes(new HistoryDecisionProbe(request.Selection, null, false, null, null, null, null));
            if (request.Expectation != null)
            {
                bytes += TextBytes(request.Expectation.TerminalIdentity);
                if (request.Expectation.ExactPin != null) bytes += HistoryFormat.RetainedBindingBytes(request.Expectation.ExactPin.Binding) + TextBytes(request.Expectation.ExactPin.TailDigest);
            }
            return bytes;
        }
        internal static bool Same(HistoryDecisionProbe a, HistoryDecisionProbe b)
        {
            if (a == null || b == null) return a == null && b == null;
            return SameSelection(a.Command, b.Command) && string.Equals(a.AdmissionId, b.AdmissionId) && a.LifecycleIdentityRequested == b.LifecycleIdentityRequested
                && string.Equals(a.FactIdentity, b.FactIdentity) && SameProcess(a.Participant, b.Participant)
                && SameSession(a.Session, b.Session) && a.ExcludedSequence == b.ExcludedSequence;
        }
        internal static bool SameSelection(ExecutionReadSelection a, ExecutionReadSelection b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a.Kind != b.Kind || a.Sequence != b.Sequence || !SameReference(a.Reference, b.Reference) || !string.Equals(a.Identity, b.Identity) || a.ParticipantRole != b.ParticipantRole) return false;
            LifecycleReadFilter x = a.LifecycleFilter, y = b.LifecycleFilter;
            return x == null || y == null ? x == null && y == null : x.Kind == y.Kind && x.Boundary == y.Boundary && x.Observation == y.Observation;
        }
        internal static bool SameRead(ReadExecutionRequest a, ReadExecutionRequest b)
        {
            if (!HistoryReadShape.SameBinding(a.Binding, b.Binding) || !SameSelection(a.Selection, b.Selection)
                || a.PageBudget.MaxItems != b.PageBudget.MaxItems || a.PageBudget.MaxPayloadBytes != b.PageBudget.MaxPayloadBytes) return false;
            ExecutionReadExpectation x = a.Expectation, y = b.Expectation;
            return x == null || y == null ? x == null && y == null : x.MinimumRevision == y.MinimumRevision
                && string.Equals(x.TerminalIdentity, y.TerminalIdentity) && HistoryReadShape.SamePin(x.ExactPin, y.ExactPin);
        }
        private static bool SameReference(CommandReference a, CommandReference b)
        { return a == null || b == null ? a == null && b == null : string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence; }
        private static bool SameProcess(ParticipantIdentity a, ParticipantIdentity b)
        { return a == null || b == null ? a == null && b == null : a.Pid == b.Pid && a.StartTime.UtcTicks == b.StartTime.UtcTicks && string.Equals(a.Role, b.Role); }
        private static bool SameSession(ObservedSession a, ObservedSession b)
        { return a == null || b == null ? a == null && b == null : string.Equals(a.SessionId, b.SessionId) && a.Occurrence == b.Occurrence; }
    }
}
