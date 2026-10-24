// ◆ Box Observes_HostMachine. Owns readings of the host machine with dispositions: the standing of exact processes,
//   machine and own-process resource samples, and the clock. Hides counter sampling and clock reads. Changes for the
//   observation fields of REQ-015/016/025.
using System;

namespace Mega.TestExecution.Observes_HostMachine
{
    // [Constraint] Does not control any process, choose a sampling cadence or decide what a reading means for a run.
    //   Construction is inert.
    public sealed class HostMachineOptions
    {
        public HostMachineOptions(TimeProvider time) { Time = time; }
        public TimeProvider Time { get; }
    }

    public static class HostMachineBox
    {
        public static IHostObservation Create(HostMachineOptions options)
        {
            return Reads_CountersAndClock.UnitFactory.Create(options.Time);
        }
    }
}
