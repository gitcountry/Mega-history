//◆ Derives CPU share from one valid interval of cumulative counters.
//◆ Best-known arts: pure functions; dimensional analysis.
//◇ Minimal sufficiency: compares matched snapshots; no averaging cache.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal static class ResourceInterval
    {
        //◆ (partNow - partBefore) / (capacityNow - capacityBefore) x 100, clamped to at most 100
        //◆  (measurement skew), never raised. Unavailable when the clock domains differ or are empty, any input is not
        //◆  Observed, either difference is negative (a counter reset) or no capacity elapsed. Machine CPU: part = busy,
        //◆  capacity = machine capacity. Own process: part = its processor time, capacity = the same machine capacity
        //◆  of the same two samples, so both shares cover one interval. The caller matches a process to its previous
        //◆  entry by exact ProcessRef (PID and start time); no match is Unavailable without calling this.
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
