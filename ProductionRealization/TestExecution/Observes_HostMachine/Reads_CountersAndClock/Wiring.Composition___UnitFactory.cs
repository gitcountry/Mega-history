// ◆ Inert construction of the host observation over Windows counters, and of the clock-context source.
using System;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    public static class UnitFactory
    {
        public static IHostObservation Create(TimeProvider time, Guid context)
        {
            return new HostObservation(new WindowsCounters(time, context), time);
        }

        public static IClockContextSource CreateClockContextSource()
        {
            return new ClockContextSource();
        }
    }
}
