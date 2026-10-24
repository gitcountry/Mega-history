// ◆ CreateProcess with inheritance disabled or an explicit list of newly created stdio pipes; pins handles and closes
//   each only in Release; decides nothing. No Process.Start shortcut stands in for Create.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] Create and Terminate cover a created process whose start identity cannot be read: Create answers
    //   Created with a null StartTime and the retained handle; Terminate uses that handle.
    // [Constraint] One source and one rounding for Pin and ObserveSelf: the process creation FILETIME, exact to its
    //   100 ns ticks, in UTC.
    internal sealed class NativeProcessHost : IProcessHost
    {
        internal NativeProcessHost(TimeProvider time) { throw new NotImplementedException(); }
        public NativeLaunchOutcome Create(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        // [Constraint] A handle opened for this exact pid, bound to the start time read through that same handle; null
        //   when the cut lapsed or the caller withdrew before the open, or the process cannot be opened or its start
        //   time read (then nothing stays open).
        // [Constraint] SYNCHRONIZE for the exit poll, PROCESS_QUERY_LIMITED_INFORMATION for the start time and exit
        //   code; nothing else.
        public PinnedProcess Pin(int pid, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public NativeExitOutcome Terminate(PinnedProcess process, InterventionKind kind, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        // [Constraint] Zero timeout: an instant poll of the process object's signalled state, never a wait.
        public NativeExitOutcome ObserveExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public void Release(PinnedProcess process) { throw new NotImplementedException(); }
        // [Constraint] The current-process pseudo handle needs no close and issues nothing owed to Release.
        public NativeSelf ObserveSelf() { throw new NotImplementedException(); }
    }
}
