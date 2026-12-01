//◆ Scope: Constructs Windows observation and clock-context sources without starting activity.
using System;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    public static class UnitFactory
    {
        public static IHostObservation Create(TimeProvider time, Guid context, bool usePreciseUtc = false)
        {
            return new HostObservation(new WindowsCounters(time, context, usePreciseUtc), time);
        }

        public static IClockContextSource CreateClockContextSource()
        {
            return new ClockContextSource();
        }
    }
}
