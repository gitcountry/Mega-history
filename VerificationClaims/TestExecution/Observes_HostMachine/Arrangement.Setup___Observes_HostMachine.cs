//◆ Scope: Composes the public observation box on this process's real clock.
//◆ Best-known arts: composition-root testing.
//◇ Minimal sufficiency: the box owns no live resource requiring teardown.
using System;
using System.Diagnostics;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecution.Observes_HostMachine
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Read the test identity through .NET.
    //◇   Because:    The expected process identity is independent of the observation box.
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
