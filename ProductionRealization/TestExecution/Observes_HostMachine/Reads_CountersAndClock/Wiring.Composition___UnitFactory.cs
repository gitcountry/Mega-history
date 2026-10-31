//◆ Constructs Windows observation and clock-context sources without starting activity.
//◆ Best-known arts: composition root; explicit clock-domain ownership.
//◇ Minimal sufficiency: one supplied context; no background sampler.
using System;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    //◆ used only by Observes_HostMachine's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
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
