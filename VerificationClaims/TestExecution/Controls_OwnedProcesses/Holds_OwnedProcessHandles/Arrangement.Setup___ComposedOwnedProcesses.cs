//◆ Scope:        Composes registry, cleanup, acquisition slot and ownership over supplied host and clock.
//◆ Best-known arts: composition-root testing; explicit resource ownership.
//◇ Minimal sufficiency: keeps the actual slot for retirement; no duplicate protocol.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    Construction is inert: no port call, timer or thread before a case acts. Processes bounds slot
    //◆               waits by watchdog. Unbounded requires the case's watched caller; RetireAcquisitions remains
    //◆               independently bounded above its cut. Quiesce uses a 10 s product cut plus real-time watchdog
    //◆               cancellation; a stuck activity stays Owed and fails.
    internal sealed class ComposedOwnedProcesses
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan RetirementWatchdog = TimeSpan.FromSeconds(45);

        internal ComposedOwnedProcesses(IProcessHost host, TimeProvider time) : this(host, time, null) { }

        internal ComposedOwnedProcesses(IProcessHost host, TimeProvider time, string independentImage)
        {
            Time = time;
            Registry = new OwnedProcessRegistry();
            Cleanup = new ScopeCleanup(host, Registry, time);
            Slot = new AcquisitionSlot(host, Registry, time, Cleanup);
            Unbounded = new OwnedProcesses(host, Slot, Cleanup, Registry, time, independentImage);
            Processes = new BoundedOwnedProcesses(Unbounded);
        }

        internal TimeProvider Time { get; }
        internal OwnedProcessRegistry Registry { get; }
        internal ScopeCleanup Cleanup { get; }
        internal AcquisitionSlot Slot { get; }
        internal OwnedProcesses Unbounded { get; }
        internal BoundedOwnedProcesses Processes { get; }

        internal AcquisitionRetirementStatus RetireAcquisitions(MonotonicCut cut, CancellationToken cancellation)
        {
            return BoundedCall.Within(() => Slot.Retire(cut, cancellation), "acquisition retirement", RetirementWatchdog);
        }

        internal AcquisitionRetirementStatus Quiesce()
        {
            using (var watchdog = new CancellationTokenSource(Watchdog))
            {
                return RetireAcquisitions(new MonotonicCut(Time.GetTimestamp(), Watchdog), watchdog.Token);
            }
        }
    }
}
