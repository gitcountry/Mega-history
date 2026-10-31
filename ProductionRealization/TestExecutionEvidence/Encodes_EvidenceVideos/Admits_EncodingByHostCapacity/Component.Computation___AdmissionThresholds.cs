//◆ Decides encoding admission from unknown, disk and CPU observations in that order.
//◆ Best-known arts: pure decision table; hysteresis.
//◇ Minimal sufficiency: one sample and declared thresholds; no predictive resource model.
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Observes_HostMachine;

using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    internal static class AdmissionThresholds
    {
        internal static AdmissionDecision Decide(MachineSample sample, AdmissionTerms terms, long maxOutputBytes, bool running)
        {
            if (sample == null || terms == null || maxOutputBytes < 0) return Defer(VideoPendingReason.Unknown);
            Measured<double> cpu = sample.CpuPercent;
            Measured<long> disk = sample.FreeDiskBytes;
            if (cpu.Disposition != Disposition.Observed || disk.Disposition != Disposition.Observed) return Defer(VideoPendingReason.Unknown);
            double percent = cpu.Value;
            //◆ a NaN, negative or above-100 share is not a busy share of the machine
            //◆  (MachineSample.CpuPercent is 0..100), nor is a negative free-byte count: unknown, never a start.
            if (!(percent >= 0.0 && percent <= 100.0) || disk.Value < 0) return Defer(VideoPendingReason.Unknown);
            if (disk.Value < maxOutputBytes) return Defer(VideoPendingReason.Disk);
            if (running) return percent < terms.PauseAtCpuPercent ? new AdmissionDecision(AdmissionDecisionKind.Continue, VideoPendingReason.None) : new AdmissionDecision(AdmissionDecisionKind.Pause, VideoPendingReason.Cpu);
            return percent < terms.StartBelowCpuPercent ? new AdmissionDecision(AdmissionDecisionKind.Start, VideoPendingReason.None) : Defer(VideoPendingReason.Cpu);
        }

        private static AdmissionDecision Defer(VideoPendingReason reason)
        {
            return new AdmissionDecision(AdmissionDecisionKind.Defer, reason);
        }
    }
}
