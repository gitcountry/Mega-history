// ◆ The fixed cadence schedule of one series: due indices from the first tick, never from an earlier tick's end.
using System;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    // [Constraint] due index k is at t0 + k x cadence; every elapsed value is measured from t0 on the series' clock.
    //   Precondition: cadence is positive.
    internal static class CadenceSchedule
    {
        // [Constraint] whether due index `index` is representable as a TimeSpan from t0.
        internal static bool Representable(long index, TimeSpan cadence)
        {
            return index >= 0 && index <= long.MaxValue / cadence.Ticks;
        }

        // [Constraint] the elapsed time of due index `index` (Representable first).
        internal static TimeSpan DueOf(long index, TimeSpan cadence)
        {
            return new TimeSpan(index * cadence.Ticks);
        }

        // [Constraint] the latest due index reached at `elapsed`: the one a tick admitted now samples.
        internal static long Reached(TimeSpan elapsed, TimeSpan cadence)
        {
            return elapsed.Ticks < 0 ? 0 : elapsed.Ticks / cadence.Ticks;
        }

        // [Constraint] the next due index after tick `tick` ended at `finished`: due times that arrived while it acted
        //   (up to and including `finished`) are passed over, so they become missed at the next tick.
        internal static long NextAfter(long tick, TimeSpan finished, TimeSpan cadence)
        {
            long arrived = Reached(finished, cadence);
            return arrived > tick ? arrived + 1 : tick + 1;
        }

        // [Constraint] the last due index strictly before `closed`; -1 when none (a due time at the close is no gap).
        internal static long LastBefore(TimeSpan closed, TimeSpan cadence)
        {
            return closed <= TimeSpan.Zero ? -1 : (closed.Ticks - 1) / cadence.Ticks;
        }
    }
}
