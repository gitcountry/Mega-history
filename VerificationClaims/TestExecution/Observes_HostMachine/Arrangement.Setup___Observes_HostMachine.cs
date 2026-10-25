// ◆ Composes this box through its public factory on the process's real clock; the box owns no resource to clean up.
using System;
using System.Diagnostics;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecution.Observes_HostMachine
{
    // [Constraint] each Compose is a fresh box over TimeProvider.System; Own names the test process by its exact PID
    //   and start time as .NET reads them, an oracle independent of the box.
    internal static class ObservesHostMachineSetup
    {
        internal static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);

        internal static IHostObservation Compose() { return HostMachineBox.Create(new HostMachineOptions(TimeProvider.System)); }

        internal static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), Bound); }

        internal static ProcessRef Own()
        {
            using (Process self = Process.GetCurrentProcess())
                return new ProcessRef(self.Id, new DateTimeOffset(self.StartTime.ToUniversalTime(), TimeSpan.Zero), new OwnedScope("h1-box", OwnedScopeKind.Execution));
        }
    }
}
