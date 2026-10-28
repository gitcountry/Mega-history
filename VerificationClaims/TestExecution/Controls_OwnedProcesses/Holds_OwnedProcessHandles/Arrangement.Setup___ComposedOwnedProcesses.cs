// ◆ The unit's own composition for cases, as UnitFactory wires it: one registry, the scope cleanup, the acquisition
//   slot and OwnedProcesses over the given host and clock, with the slot kept for root retirement. It decides nothing.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] Construction is inert like the product's: no port call, no timer and no thread until a case acts.
    //   Processes bounds every call that can park on the slot by this test's watchdog; Unbounded is for a case that
    //   runs the call on its own watched thread. RetireAcquisitions is the root's acquisition retirement, bounded the
    //   same way above any cut a case gives it; Quiesce gives it a 10 s cut of the clock under test and a real-time
    //   watchdog token, so a stuck activity fails the case as Owed.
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
