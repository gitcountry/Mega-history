// ◆ The admission table of IEncodingAdmission.Decide over one machine sample: unknown, then disk, then CPU.
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    internal static class AdmissionThresholds
    {
        internal static AdmissionDecision Decide(MachineSample sample, AdmissionTerms terms, long maxOutputBytes, bool running)
        {
            if (sample == null || terms == null || maxOutputBytes < 0) return Defer(PendingReason.ResourcesUnknown);
            Measured<double> cpu = sample.CpuPercent;
            Measured<long> disk = sample.FreeDiskBytes;
            if (cpu.Disposition != Disposition.Observed || disk.Disposition != Disposition.Observed) return Defer(PendingReason.ResourcesUnknown);
            double percent = cpu.Value;
            // [Constraint] a NaN, negative or above-100 share is not a busy share of the machine
            //   (MachineSample.CpuPercent is 0..100), nor is a negative free-byte count: unknown, never a start.
            if (!(percent >= 0.0 && percent <= 100.0) || disk.Value < 0) return Defer(PendingReason.ResourcesUnknown);
            if (disk.Value < maxOutputBytes) return Defer(PendingReason.DiskInsufficient);
            if (running) return percent < terms.PauseAtCpuPercent ? new AdmissionDecision(AdmissionDecisionKind.Continue, PendingReason.None) : new AdmissionDecision(AdmissionDecisionKind.Pause, PendingReason.Paused);
            return percent < terms.StartBelowCpuPercent ? new AdmissionDecision(AdmissionDecisionKind.Start, PendingReason.None) : Defer(PendingReason.CpuBusy);
        }

        private static AdmissionDecision Defer(PendingReason reason)
        {
            return new AdmissionDecision(AdmissionDecisionKind.Defer, reason);
        }
    }
}
