//◆ Inert wiring of the owned-process handles: the native host Mechanism, one registry, the acquisition slot and the
//◆  scope-cleanup activity.
using System;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ used only by Controls_OwnedProcesses's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        //◆ the owned processes with their native host Mechanism, one registry, the one acquisition slot and
        //◆  the one scope-cleanup activity, offered as control, as read and as the independent launch, and the slot
        //◆  (which joins the cleanup) as the root-only retirement. Construction starts no activity.
        public static void Create(TimeProvider time, string independentImage, out IOwnedProcessControl control, out IOwnedProcessRead read, out IIndependentLaunch independent, out IOwnedProcessesRetirement retirement)
        {
            var host = new NativeProcessHost(time);
            var registry = new OwnedProcessRegistry();
            var cleanup = new ScopeCleanup(host, registry, time);
            var slot = new AcquisitionSlot(host, registry, time, cleanup);
            var processes = new OwnedProcesses(host, slot, cleanup, registry, time, independentImage);
            control = processes;
            read = processes;
            independent = processes;
            retirement = slot;
        }
    }
}
