//◆ Scope: Derives CPU share from one valid interval of cumulative counters.
//◆ Best-known arts: pure functions; dimensional analysis.
//◇ Minimal sufficiency: compares matched snapshots; no averaging cache.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal static class ResourceInterval
    {
        //◆ Invariant:    Share is the busy or process delta divided by the same machine-capacity delta, capped at 100%.
        //◆ BoundInference:
        //◆   From:       Unavailable.
        //◆   Warrants:   A missing or incomparable sample, a counter reset, or no elapsed capacity.
        //◆ Duty:
        //◆   Actor:      Caller.
        //◆   Do:         Match the previous process sample by PID and creation time before asking for its share.
        internal static Measured<double> Share(string domainBefore, string domainNow, Measured<TimeSpan> partBefore, Measured<TimeSpan> partNow, Measured<TimeSpan> capacityBefore, Measured<TimeSpan> capacityNow)
        {
            var unavailable = new Measured<double>(Disposition.Unavailable, 0);
            if (string.IsNullOrEmpty(domainBefore) || !string.Equals(domainBefore, domainNow)) return unavailable;
            if (partBefore.Disposition != Disposition.Observed || partNow.Disposition != Disposition.Observed || capacityBefore.Disposition != Disposition.Observed || capacityNow.Disposition != Disposition.Observed) return unavailable;
            long part = partNow.Value.Ticks - partBefore.Value.Ticks;
            long capacity = capacityNow.Value.Ticks - capacityBefore.Value.Ticks;
            if (part < 0 || capacity <= 0) return unavailable;
            double share = (double)part / capacity * 100.0;
            return new Measured<double>(Disposition.Observed, share > 100.0 ? 100.0 : share);
        }
    }
}
