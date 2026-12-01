//◆ Scope: Composes exact process, resource and clock observations over Windows counters.
using System;

namespace Mega.TestExecution.Observes_HostMachine
{
    //◆ Invariant:    Construction neither acquires randomness nor chooses process control, cadence or observation
    //◆               policy.
    //◆ Duty:
    //◆   Actor:      Process entry.
    //◆   Do:         Acquire one namespace with CreateClockContextSource().Acquire() for its one TimeProvider.
    public sealed class HostMachineOptions
    {
        public HostMachineOptions(TimeProvider time, Guid clockContext)
        {
            Time = time;
            ClockContext = clockContext;
        }
        public TimeProvider Time { get; }
        public Guid ClockContext { get; }
    }

    public static class HostMachineBox
    {
        //◆ Precondition: Create receives a nonempty acquired context. It rejects an empty value and cannot authenticate
        //◆               origin.
        public static IHostObservation Create(HostMachineOptions options)
        {
            return Reads_CountersAndClock.UnitFactory.Create(options.Time, options.ClockContext);
        }

        public static TimeProvider CreatePreciseTimeProvider(TimeProvider system)
        {
            return Reads_CountersAndClock.UnitFactory.CreatePreciseTimeProvider(system);
        }

        public static IClockContextSource CreateClockContextSource()
        {
            return Reads_CountersAndClock.UnitFactory.CreateClockContextSource();
        }
    }
}
