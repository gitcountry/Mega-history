// ◆ Construction surface of unit Holds_OwnedProcessHandles (box Controls_OwnedProcesses): inert wiring of its own
//   components and Adapters.
using System;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] used only by Controls_OwnedProcesses's box composition (boundary guard MEGA003); each call builds
    //   new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the owned processes with their native host Adapter, offered as control, as read and as the
        //   independent launch.
        public static void Create(TimeProvider time, string independentImage, out IOwnedProcessControl control, out IOwnedProcessRead read, out IIndependentLaunch independent)
        {
            OwnedProcesses processes = new OwnedProcesses(new NativeProcessHost(time), time, independentImage);
            control = processes;
            read = processes;
            independent = processes;
        }
    }
}
