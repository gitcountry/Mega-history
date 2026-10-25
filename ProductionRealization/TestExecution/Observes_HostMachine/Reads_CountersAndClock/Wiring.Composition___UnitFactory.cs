// ◆ Construction surface of unit Reads_CountersAndClock (box Observes_HostMachine): inert wiring of its own components
//   and Adapters.
using System;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    // [Constraint] used only by Observes_HostMachine's box composition (boundary guard MEGA003); each call builds new
    //   instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the host observation with its Windows counters Adapter, in the producing clock context of time
        //   and context.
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
