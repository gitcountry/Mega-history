// ◆ Conservative complete returned history-header graph, including the original frozen policy and observations.
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static class InventoryHistoryMemory
    {
        private static long Add(long a, long b) { return a > long.MaxValue - b ? long.MaxValue : a + b; }
        private static long Text(string value) { return InventoryReadMemoryCharge.Text(value); }
        private static long Time(ObservationTime value)
        { return value == null ? 0 : Add(128, Text(value.ClockDomain)); }
        internal static long Summary(ExecutionHistoryPin pin, ExecutionSummary summary)
        {
            long bytes = 1024;
            if (pin != null) bytes = Add(bytes, Add(128, Add(InventoryReadMemoryCharge.Binding(pin.Binding), Text(pin.TailDigest))));
            if (summary == null) return bytes;
            ActivationSnapshot activation = summary.Activation;
            if (activation != null)
            {
                bytes = Add(bytes, Add(256, Add(InventoryReadMemoryCharge.Binding(activation.Binding),
                    Add(Text(activation.InvocationId), Add(Text(activation.MeaningDigest), Time(activation.Activated))))));
                ExternalReferences external = activation.ExternalReferences;
                if (external != null) bytes = Add(bytes, Add(80, Add(Text(external.Run), Add(Text(external.Test), Text(external.Attempt)))));
                if (activation.Settings != null) bytes = Add(bytes, 80);
                if (activation.Deadline != null) bytes = Add(bytes, Add(96, Text(activation.Deadline.ClockDomain)));
                bytes = Add(bytes, FrozenPolicyMemory.Charge(activation.Binding, activation.Policy));
            }
            TerminalSnapshot terminal = summary.Terminal;
            if (terminal != null)
            {
                bytes = Add(bytes, Add(128, Add(Text(terminal.Identity), Time(terminal.Observed))));
                if (terminal.Basis != null) bytes = Add(bytes, Add(64, Text(terminal.Basis.FactId)));
            }
            if (summary.RecordingClosure != null) bytes = Add(bytes, Add(80, Time(summary.RecordingClosure.Observed)));
            return bytes;
        }
    }
}
