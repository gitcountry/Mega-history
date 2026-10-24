// ◆ One rule for a CPU share over one interval of cumulative counters; anything that is not one measurable interval is
//   Unavailable.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal static class ResourceInterval
    {
        // [Constraint] (partNow - partBefore) / (capacityNow - capacityBefore) x 100, clamped to at most 100
        //   (measurement skew), never raised. Unavailable when the boot domains differ or are empty, any input is not
        //   Observed, either difference is negative (a counter reset) or no capacity elapsed. Machine CPU: part = busy,
        //   capacity = machine capacity. Own process: part = its processor time, capacity = the same machine capacity
        //   of the same two samples, so both shares cover one interval. The caller matches a process to its previous
        //   entry by exact ProcessRef (PID and start time); no match is Unavailable without calling this.
        internal static Measured<double> Share(string domainBefore, string domainNow, Measured<TimeSpan> partBefore, Measured<TimeSpan> partNow, Measured<TimeSpan> capacityBefore, Measured<TimeSpan> capacityNow) { throw new NotImplementedException(); }
    }
}
