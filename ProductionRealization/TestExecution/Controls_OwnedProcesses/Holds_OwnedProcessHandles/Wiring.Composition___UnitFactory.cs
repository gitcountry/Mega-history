// ◆ Construction surface of unit Holds_OwnedProcessHandles (box Controls_OwnedProcesses): inert wiring of its own
//   components and Adapters.
using System;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] used only by Controls_OwnedProcesses's box composition (boundary guard MEGA003); each call builds
    //   new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the owned processes with their native host Adapter, one registry and the one acquisition slot,
        //   offered as control, as read and as the independent launch, and the slot as the root-only retirement.
        //   Construction starts no activity.
        public static void Create(TimeProvider time, string independentImage, out IOwnedProcessControl control, out IOwnedProcessRead read, out IIndependentLaunch independent, out IOwnedProcessesRetirement retirement)
        {
            var host = new NativeProcessHost(time);
            var registry = new OwnedProcessRegistry();
            var slot = new AcquisitionSlot(host, registry, time);
            var processes = new OwnedProcesses(host, slot, registry, time, independentImage);
            control = processes;
            read = processes;
            independent = processes;
            retirement = slot;
        }
    }
}
