// ◆ Box Observes_HostMachine. Owns readings of the host machine with dispositions: the standing of exact processes,
//   machine and own-process resource samples, and the clock. Hides counter sampling and clock reads. Changes for the
//   observation fields of REQ-015/016/025.
using System;

namespace Mega.TestExecution.Observes_HostMachine
{
    // [Constraint] Does not control any process, choose a sampling cadence or decide what a reading means for a run.
    //   Construction is inert and draws no randomness.
    // [Constraint] Time is the process's one TimeProvider and ClockContext the namespace its entry acquired once for it
    //   through CreateClockContextSource().Acquire(), never configuration, environment, an inherited argument or a
    //   label. Together they are one producing clock context: readings of Time are in its ClockDomain. An empty
    //   ClockContext was never acquired and Create refuses it. Once-per-entry acquisition is the entry's duty and is
    //   not enforced here: a non-empty context is accepted whatever its origin, and RequireOneClock compares the
    //   owners' TimeProviders, not their contexts.
    public sealed class HostMachineOptions
    {
        public HostMachineOptions(TimeProvider time, Guid clockContext) { Time = time; ClockContext = clockContext; }
        public TimeProvider Time { get; }
        public Guid ClockContext { get; }
    }

    public static class HostMachineBox
    {
        // [Constraint] fails at construction (ArgumentException) when ClockContext is empty: an unacquired context is
        //   an ordinary startup failure.
        public static IHostObservation Create(HostMachineOptions options)
        {
            return Reads_CountersAndClock.UnitFactory.Create(options.Time, options.ClockContext);
        }

        // [Constraint] the one acquisition path for a process entry: construction is inert; the returned source draws a
        //   fresh namespace on each Acquire, which the entry calls once with its one TimeProvider.
        public static IClockContextSource CreateClockContextSource()
        {
            return Reads_CountersAndClock.UnitFactory.CreateClockContextSource();
        }
    }
}
