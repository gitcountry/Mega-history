// ◆ Request sample graphs and the existing whole-batch writer's bounded copy/validation overlap.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static class InventorySeriesMemory
    {
        private static long Add(long a, long b) { return a > long.MaxValue - b ? long.MaxValue : a + b; }
        private static long Time(ObservationTime time)
        { return time == null ? 0 : Add(128, InventoryReadMemoryCharge.Text(time.ClockDomain)); }
        internal static long Graph(ProducerRef producer, ImmutableArray<MachineSample> samples)
        {
            long bytes = Add(1024, InventoryReadMemoryCharge.Producer(producer));
            if (samples.IsDefault) return bytes;
            bytes = Add(bytes, 32 + 8L * samples.Length);
            foreach (MachineSample sample in samples)
            {
                if (sample == null) continue;
                bytes = Add(bytes, Add(160, Time(sample.Observed)));
                if (sample.Own.IsDefault) continue;
                bytes = Add(bytes, 32 + 8L * sample.Own.Length);
                foreach (OwnProcessSample own in sample.Own)
                {
                    if (own == null) continue;
                    bytes = Add(bytes, 128);
                    if (own.Process == null) continue;
                    bytes = Add(bytes, 64);
                    if (own.Process.Scope != null)
                        bytes = Add(bytes, Add(48, InventoryReadMemoryCharge.Text(own.Process.Scope.ScopeId)));
                }
            }
            return bytes;
        }
        internal static long Peak(ProducerRef producer, ImmutableArray<MachineSample> samples)
        {
            long graph = Graph(producer, samples);
            // [Constraint] the scalar writer's encoded bytes fit this graph: fixed numeric fields fit each row's
            //   object charge, raw UTF16 fits its text charge, and a null slot needs one byte versus eight per ref.
            //   Reserve input + one decoded validation row + six encoded extents for growing body/record streams,
            //   ToArray/content/final arrays and their overlap. This is simultaneous logical admission, not a heap cap.
            return graph > (long.MaxValue - 16384) / 8 ? long.MaxValue : 16384 + 8 * graph;
        }
    }
}
