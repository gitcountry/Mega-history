//◆ Composes the public observation box on this process's real clock.
//◆ Best-known arts: composition-root testing.
//◇ Minimal sufficiency: the box owns no live resource requiring teardown.
using System;
using System.Diagnostics;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecution.Observes_HostMachine
{
    //◆ Options acquires one producing clock context through the box's own acquisition path, as a process entry does,
    //◆  with TimeProvider.System; each Compose is a fresh box over a fresh context. Own names the test process by its
    //◆  exact PID and start time as .NET reads them.
    //◇ That .NET reading is an oracle independent of the box.
    internal static class ObservesHostMachineSetup
    {
        internal static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);

        internal static HostMachineOptions Options() { return new HostMachineOptions(TimeProvider.System, HostMachineBox.CreateClockContextSource().Acquire()); }

        internal static IHostObservation Compose() { return HostMachineBox.Create(Options()); }

        internal static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), Bound); }

        internal static ProcessRef Own()
        {
            using (Process self = Process.GetCurrentProcess())
                return new ProcessRef(self.Id, new DateTimeOffset(self.StartTime.ToUniversalTime(), TimeSpan.Zero), new OwnedScope("h1-box", OwnedScopeKind.Execution));
        }
    }
}
